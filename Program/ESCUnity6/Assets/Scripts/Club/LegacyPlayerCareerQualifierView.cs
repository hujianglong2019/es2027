using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed class LegacyPlayerCareerQualifierView
    {
        private readonly RectTransform root, options, namePanel;
        private readonly float originalNameWidth, namePadding;
        private readonly RawImage backdrop;
        private readonly Image portrait;
        private readonly Text name, text;
        private readonly GameObject arrow, optionPanel, subtitlesPanel, stressReceipt;
        private readonly CanvasGroup blackout, choiceFade, speechGroup;
        private readonly LegacyPlayerCareerSceneTransition transition;
        private readonly LegacyPlayerCareerDialogueReveal reveal;
        private LegacyPlayerCareer lastCareer;
        private float blackoutTarget, stressTime;
        private readonly Button advance;
        private Text stressAmount, effectTitle;
        private readonly Queue<(string Line, string Title, int Change, int Trait)> trainingCosts = new();
        private LegacyPlayerCareerTraitResult trainingTrait;
        private readonly Button[] choices = new Button[6];
        private readonly Vector2 originalChoiceSize;
        private readonly Font font;
        private LegacyPlayerCareerMapSite trainingRoom;
        private Transform phone, firstBubble, secondBubble;

        internal LegacyPlayerCareerQualifierView(Transform parent, Font font, Action<int> move)
        {
            this.font = font;
            root = Rect("Original Player Career Qualifier Dialogue", parent, Vector2.zero, Vector2.one);
            backdrop = Rect("Original Career Qualifier Scene", root, Vector2.zero, Vector2.one).gameObject.AddComponent<RawImage>();
            backdrop.raycastTarget = false;
            var blackScreen = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Interview/black_screen", root,
                "Original Career Interview Black Screen", font);
            blackout = blackScreen.AddComponent<CanvasGroup>();
            blackout.blocksRaycasts = false;
            blackout.alpha = 0;
            var dialogue = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Room/dialogue", root,
                "Original Career Qualifier Subtitles", font).transform;
            var subtitles = dialogue.Find("SubtitlesGroup");
            subtitlesPanel = subtitles.gameObject;
            speechGroup = subtitles.GetComponent<CanvasGroup>() ?? subtitles.gameObject.AddComponent<CanvasGroup>();
            transition = Rect("Career Scene Transition", root, Vector2.zero, Vector2.one)
                .gameObject.AddComponent<LegacyPlayerCareerSceneTransition>();
            transition.Stop();
            namePanel = (RectTransform)subtitles.Find("NameBG");
            name = namePanel.Find("Name").GetComponent<Text>();
            var plate = namePanel.GetComponent<Image>();
            originalNameWidth = namePanel.rect.width;
            // The name is offset left of centre. Keep the rightmost glyph clear of the sliced sloping end.
            namePadding = 2 * (plate.sprite.border.z / plate.pixelsPerUnit + name.rectTransform.anchoredPosition.x + 2);
            text = subtitles.Find("Speech").GetComponent<Text>();
            reveal = text.gameObject.AddComponent<LegacyPlayerCareerDialogueReveal>();
            text.name = "Player Career Qualifier Line";
            text.supportRichText = false;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            portrait = subtitles.Find("Portrait").GetComponent<Image>();
            arrow = subtitles.Find("WaitInput").gameObject;

            options = (RectTransform)dialogue.Find("DialogueOptionsGroup/Options");
            optionPanel = options.parent.gameObject;
            choiceFade = optionPanel.GetComponent<CanvasGroup>() ?? optionPanel.AddComponent<CanvasGroup>();
            var template = options.Find("Option");
            originalChoiceSize = template.GetComponentInChildren<Text>(true).rectTransform.sizeDelta;
            // Clone before attaching listeners so the copies do not inherit the template's triggers.
            for (int index = 1; index < choices.Length; index++)
                Object.Instantiate(template, options, false);
            for (int index = 0; index < choices.Length; index++)
            {
                int choice = index;
                choices[index] = LegacyPlayerCareerTrainingShopView.Choice(options.GetChild(index),
                    $"Player Career Qualifier Ending Choice {index}", () => move(choice));
            }
            foreach (var graphic in dialogue.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = Array.Exists(choices, button => button.targetGraphic == graphic);

            stressReceipt = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Room/rest_effect", root,
                "Original Career Interview Stress Result", font);
            var value = stressReceipt.transform.Find("Value");
            foreach (Transform section in stressReceipt.transform)
                section.gameObject.SetActive(section == value);
            foreach (var graphic in stressReceipt.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            stressAmount = value.Find("Value").GetComponent<Text>();
            effectTitle = value.Find("Title").GetComponent<Text>();

            var input = Rect("Advance Player Career Qualifier Story", root, Vector2.zero, Vector2.one);
            var hit = input.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.canvasRenderer.cullTransparentMesh = false;
            advance = input.gameObject.AddComponent<Button>();
            advance.targetGraphic = hit;
            advance.onClick.AddListener(() =>
            {
                if (transition.Playing)
                    FinishTransition();
                if (!reveal.Complete())
                    move(0);
            });
            Hide();
        }

        private static string RewardTitle(bool fans, bool experience) => fans
            ? LegacyTitleGameSettings.Localize("粉丝增加", "Fans gained")
            : experience ? LegacyTitleGameSettings.Localize("经验增加", "XP gained")
            : LegacyTitleGameSettings.Localize("压力增加", "Stress increased");

        // StoryStart_002 changes to training room 2 before both coach dialogues. The room
        // has no noon/evening overrides. Keep the free periods and dorm on their own views.
        private static bool ThirdDayCoach(string id) => id is
            "noon3:start" or "noon3:4" or "noon3:6" or "noon3:8" or "evening3:start" or "evening3:4";

        internal static bool UsesStoryDialogue(LegacyPlayerCareer career)
        {
            var node = career.Node;
            if (career.InIntroduction || ThirdDayCoach(node.id))
                return true;
            // PRACTICE.DIALOG.END02 is narration without a speaker or portrait after the first evening scrim.
            // A pending level-up shares its node ID but has its own action. Later days retain outings.
            if (node.action == "CalendarFriendlyClose")
                return !career.HasCalendarDay;
            // The plan, hero, results and any level-up at end03 retain their own input handlers.
            if (node.id.StartsWith("calendar:train:", StringComparison.Ordinal))
                return string.IsNullOrEmpty(node.action);
            return career.CareerDayOffset == 1 && (string.IsNullOrEmpty(node.action) || node.action == "CalendarTrainingAward") &&
                (node.id.StartsWith("calendar:digA:", StringComparison.Ordinal) ||
                 node.id.StartsWith("calendar:digB:", StringComparison.Ordinal));
        }

        private static bool TrainingStory(string id) =>
            id.StartsWith("april:early-training:", StringComparison.Ordinal) ||
            id.StartsWith("april:training:", StringComparison.Ordinal) ||
            id.StartsWith("may:training:", StringComparison.Ordinal);

        // EMCareerActionManager fades to black after START02 and back to the training room
        // after the result and its value/level-up messages. A resume inside a drill is already dark.
        private void TrainingBlackout(LegacyPlayerCareer.StoryNode node)
        {
            string id = node.id;
            if (id is "morning3:start03" or "calendar:train:start03" or "calendar:train:common03" or "april:training:start03")
            {
                blackout.alpha = 0;
                blackoutTarget = 1;
            }
            else if (id is "morning3:end03" or "calendar:train:end03")
            {
                blackout.alpha = 1;
                blackoutTarget = string.IsNullOrEmpty(node.action) ? 0 : 1;
            }
            else if (id is "morning3:end01" or "morning3:end02" or "morning3:stamina" or
                "calendar:train:end01" or "calendar:train:end02" or "calendar:train:stamina" ||
                id.StartsWith("calendar:digB:", StringComparison.Ordinal) ||
                TrainingStory(id) && id.Contains(":exercise:", StringComparison.Ordinal))
                blackout.alpha = blackoutTarget = 1;
        }

        // UICareerTrainResult.Close presents the paid plan in this order. The checkpoint
        // already includes every charge, so reloading only restarts the subtitles.
        private void PrepareTrainingCosts(LegacyPlayerCareer career, string staminaLine)
        {
            var plan = career.ActiveCareerTrainingPlan;
            if (plan.stress != 0)
                trainingCosts.Enqueue((LegacyTitleGameSettings.Localize($"压力增加{plan.stress}。", $"Stress +{plan.stress}."),
                    RewardTitle(false, false), plan.stress, -1));
            trainingCosts.Enqueue((staminaLine, LegacyTitleGameSettings.Localize("行动值减少", "Stamina spent"), -plan.stamina, -1));
            if (plan.fans != 0)
                trainingCosts.Enqueue((LegacyTitleGameSettings.Localize(
                    $"本次训练消耗了 {plan.fans} 名粉丝，还剩 {career.CareerFans} 名。",
                    $"This session cost {plan.fans} fans. You have {career.CareerFans} left."),
                    LegacyTitleGameSettings.Localize("粉丝减少", "Fans lost"), -plan.fans, -1));
            if (plan.roleCharacterAbility != 0)
            {
                string trait = $"<color=#FFCF39>[{career.StatusTrait(plan.roleCharacter).Name}]</color>";
                trainingCosts.Enqueue((LegacyTitleGameSettings.Localize($"社会属性{trait}减少：{plan.roleCharacterAbility}。",
                    $"{trait} decreased by {plan.roleCharacterAbility}."), null, -plan.roleCharacterAbility, plan.roleCharacter));
            }
        }

        internal bool HasTrainingCosts => trainingCosts.Count > 0;

        internal void AdvanceTrainingCost(LegacyPlayerCareer career, Func<bool> finish)
        {
            var paid = trainingCosts.Peek();
            if (trainingCosts.Count == 1)
            {
                // Render the next story node first so its reset cannot hide the last effect.
                if (!finish())
                    return;
            }
            else
            {
                trainingCosts.Dequeue();
                var next = trainingCosts.Peek();
                ShowLine(career, next.Line, next.Trait >= 0);
                reveal.Begin(text);
            }
            if (paid.Trait < 0)
                ShowTrainingValue(paid.Change, paid.Title);
            else
            {
                stressTime = 0;
                stressAmount.transform.parent.gameObject.SetActive(false);
                stressReceipt.SetActive(true);
                trainingTrait ??= new LegacyPlayerCareerTraitResult(stressReceipt.transform.Find("Ability"));
                trainingTrait.Show(career, paid.Trait, paid.Change);
            }
        }

        internal void ShowTrainingValue(int amount, string title = null)
        {
            effectTitle.text = title ?? RewardTitle(false, true);
            stressAmount.text = amount > 0 ? "+" + amount : amount.ToString();
            stressTime = 1.5f;
            stressReceipt.SetActive(true);
        }

        internal void Show(LegacyPlayerCareer career, bool canResume = false)
        {
            stressTime = 0f;
            trainingCosts.Clear();
            trainingTrait?.Hide();
            stressAmount.transform.parent.gameObject.SetActive(true);
            reveal.Complete();
            choiceFade.alpha = 1;
            var node = career.Node;
            if (trainingRoom != null)
                trainingRoom.gameObject.SetActive(false);
            if (UsesStoryDialogue(career))
            {
                ShowStoryDialogue(career, canResume);
                TrainingBlackout(node);
                return;
            }
            if (phone != null)
                phone.gameObject.SetActive(false);
            text.name = "Player Career Qualifier Line";
            bool interview = career.IsInterviewNarrative;
            var april = node as LegacyPlayerCareer.AprilStoryNode;
            bool settlementLevelUp = node.action == LegacyPlayerCareer.SettlementLevelUpAction;
            bool hasChoices = node.choices is { Length: > 0 };
            bool stress = node is LegacyPlayerCareer.InterviewNode { stress: > 0 } || april?.stress == true;
            bool experience = april?.action == "MayExamExperience" || april?.id is "may:live:24" or "may:june:live:24";
            bool fans = april?.id is "may:live:90" or "may:live:105" or "may:june:live:90" or "may:june:live:105";
            if (stress || experience || fans)
                effectTitle.text = RewardTitle(fans, experience);
            if (experience || fans)
                stressAmount.text = "+" + (april.id == "may:june:live:24" ? career.JuneStreamReward : april.award);
            if (stress)
                stressAmount.text = april?.stress == true ? "+20" : "+" + ((LegacyPlayerCareer.InterviewNode)node).stress;
            blackoutTarget = node is LegacyPlayerCareer.InterviewNode { blackout: true } || april?.blackout == true ? 1 : 0;
            if (lastCareer != career || hasChoices || node is not LegacyPlayerCareer.InterviewNode)
                blackout.alpha = blackoutTarget;
            TrainingBlackout(node);
            lastCareer = career;
            advance.name = settlementLevelUp ? "Advance Player Career Settlement Level Up" :
                interview ? "Advance Player Career Interview" : april != null
                ? "Advance Player Career April Story" : "Advance Player Career Qualifier Story";
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            string scene = april != null ? april.scene switch
            {
                2 when TrainingStory(node.id) => "PlayerCareer/FreeTime/club",
                4 => "PlayerCareer/Qualifier/scene_4",
                5 => "PlayerCareer/Qualifier/scene_5",
                7 => "PlayerCareer/Qualifier/scene_7",
                _ => "PlayerCareer/Coach/base"
            } : interview || settlementLevelUp && (career.ResumeLadderAfterAllocation || node.id.EndsWith(":end03", StringComparison.Ordinal) ||
                node.id == "calendar:friendly:close") ? "PlayerCareer/Coach/base" : node.id switch
            {
                var id when id.StartsWith("qualifier:win:noon:", StringComparison.Ordinal) => "PlayerCareer/Qualifier/scene_7",
                var id when id.StartsWith("qualifier:win:base:", StringComparison.Ordinal) => "PlayerCareer/Coach/base",
                var id when id.StartsWith("qualifier:next-", StringComparison.Ordinal) => "PlayerCareer/Qualifier/scene_5",
                _ => "PlayerCareer/Qualifier/scene_4"
            };
            backdrop.texture = Resources.Load<Texture2D>(scene);
            backdrop.uvRect = new Rect(0, 0, 1, 1);
            backdrop.color = backdrop.texture == null ? Color.black : Color.white;
            // UICareerDialogue displays the statement's replacement name for a speaker without an NPC.
            ShowSpeaker(node.actor != 0 ? career.ActorName(node.actor) :
                string.IsNullOrEmpty(april?.replacedName) ? "" : LegacyPlayerCareerView.StoryLine(node.id, april.replacedName));
            string actorArt = node.actor == 16 ? "PlayerCareer/Coach/portrait" : $"PlayerCareer/Qualifier/actor_{node.actor}";
            portrait.sprite = node.actor == 0 ? null : Resources.Load<Sprite>(actorArt);
            portrait.gameObject.SetActive(portrait.sprite != null);
            string prompt = node.text;
            if (hasChoices && node is LegacyPlayerCareer.InterviewNode answers && string.IsNullOrEmpty(prompt))
                prompt = LegacyPlayerCareer.InterviewQuestion(answers);
            string copy = settlementLevelUp ? LegacyTitleGameSettings.Localize(node.text, "Level up!") :
                LegacyPlayerCareerView.StoryLine(node.id, prompt);
            if (node is LegacyPlayerCareer.InterviewNode { stress: > 0 } interviewResult)
            {
                // The value card expires by itself. The original dialogue still waits for input.
                stressTime = 1.5f;
                copy = LegacyTitleGameSettings.Localize(
                    $"压力增加 {interviewResult.stress} 点，上限为 {career.StressLimit:0.#} 点。",
                    $"Stress +{interviewResult.stress} (maximum {career.StressLimit:0.#}).");
            }
            ShowLine(career, copy, node.id == "salary:notice" ||
                node is LegacyPlayerCareer.InterviewNode && !string.IsNullOrEmpty(copy) && !copy.Contains('{') &&
                copy.Contains("<color=", StringComparison.Ordinal));
            stressReceipt.SetActive(stress || experience || fans);
            subtitlesPanel.SetActive(stressTime > 0 || !stress && !experience && !fans &&
                (!hasChoices || !string.IsNullOrEmpty(prompt)));
            arrow.SetActive(!hasChoices || interview);
            advance.gameObject.SetActive(!hasChoices);
            optionPanel.SetActive(hasChoices);
            LayoutChoices(career);
        }

        private void LayoutChoices(LegacyPlayerCareer career, bool canResume = false)
        {
            var node = career.Node;
            bool storyDialogue = UsesStoryDialogue(career);
            bool interview = career.IsInterviewNarrative;
            var april = node as LegacyPlayerCareer.AprilStoryNode;
            bool fitStream = node.action == "AprilLivePerformance" && LegacyTitleGameSettings.English;
            for (int index = 0; index < choices.Length; index++)
            {
                var button = choices[index];
                button.interactable = index != 0 || node.action != "InvitationEndingOptions" || canResume;
                button.name = storyDialogue ? $"Player Career Dialogue Choice {index}" :
                    interview ? $"Player Career Interview Answer {index}" : april != null && node.action != "QualifierEndingOptions"
                    ? $"Player Career April Choice {index}" : $"Player Career Qualifier Ending Choice {index}";
                bool available = index < (node.choices?.Length ?? 0);
                button.gameObject.SetActive(available);
                if (!available)
                    continue;
                LegacyPlayerCareerTrainingShopView.Highlight(button, false);
                // The same six buttons also serve interviews and endings. Inset only the stream
                // captions, leaving the original button graphic and pointer area intact.
                var label = button.GetComponentInChildren<Text>(true);
                label.rectTransform.sizeDelta = fitStream ? originalChoiceSize - new Vector2(48, 0) : originalChoiceSize;
                label.resizeTextForBestFit = fitStream;
                if (fitStream)
                {
                    label.resizeTextMinSize = 30;
                    label.resizeTextMaxSize = label.fontSize;
                }
                // A match ending is already saved. Its first choice rewinds the match day.
                label.text = (node.action, index) switch
                {
                    ("QualifierEndingOptions", 0) => LegacyTitleGameSettings.Localize("回到比赛日早晨", "Restart Match Day"),
                    ("QualifierEndingOptions" or "InvitationEndingOptions", 2) =>
                        LegacyTitleGameSettings.Localize("返回标题画面", "Return to Title"),
                    _ => career.Substitute(LegacyPlayerCareerView.StoryChoice(node.id, index, node.choices[index]))
                };
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(options);
        }

        private void ShowStoryDialogue(LegacyPlayerCareer career, bool canResume)
        {
            var node = career.Node;
            string caption = node.id switch
            {
                "base:32" => "base:30",
                "invite:36" => "invite:34",
                "invite:10" => "invite:8",
                "invite:28" => "invite:26",
                "calendar:digB:12" => "calendar:digB:10",
                _ => node.id
            };
            bool incoming = caption == "invite:8";
            bool ending = node.action == "InvitationEndingOptions";
            bool choosing = node.choices is { Length: > 0 };
            bool blackoutLine = node.id is "invite:end:6" or "invite:end:7" or "invite:end:8" or "invite:end:9" or
                "invite:end:10" or "invite:end:11" or "invite:end:12";
            lastCareer = null;
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            bool map = node.action == "OpenMap";
            bool club = ThirdDayCoach(node.id) || node.id.StartsWith("evening:", StringComparison.Ordinal) ||
                node.id.StartsWith("calendar:", StringComparison.Ordinal) ||
                node.id.StartsWith("morning3:", StringComparison.Ordinal) ||
                node.id.StartsWith("base:", StringComparison.Ordinal) && node.id != "base:2";
            string scene = map ? "FreeTime/map_jidi" : club ? "FreeTime/club" : node.id == "base:2"
                ? "Room/bedroom_afternoon" : "Room/bedroom_evening";
            backdrop.texture = Resources.Load<Texture2D>("PlayerCareer/" + scene);
            backdrop.uvRect = club ? new Rect(0, 0, 1, 1) : LegacyPlayerCareerRoomView.BedroomFrame(backdrop.texture);
            if (map)
                ShowTrainingRoom();
            backdrop.color = Color.white;
            blackout.alpha = blackoutTarget = blackoutLine ? 1 : 0;
            stressReceipt.SetActive(false);
            if (incoming)
                ShowPhone(career);
            else if (phone != null)
                phone.gameObject.SetActive(false);

            subtitlesPanel.SetActive(!ending && !map);
            int actor = node.id switch
            {
                "invite:28" or "invite:36" => 16,
                "base:32" => 25,
                "calendar:digB:12" => 21,
                _ => node.actor
            };
            ShowSpeaker(actor == 0 ? "" : career.ActorName(actor));
            string art = actor == 16 ? "PlayerCareer/Coach/portrait" : $"PlayerCareer/Qualifier/actor_{actor}";
            portrait.sprite = actor == 0 || choosing ? null : Resources.Load<Sprite>(art);
            portrait.gameObject.SetActive(portrait.sprite != null);
            text.name = "Player Career Line";
            string copy = ending || map ? "" : node.action == "CalendarTrainingAward"
                ? LegacyTitleGameSettings.Localize("重试领取训练奖励", "Retry claiming the training reward")
                : LegacyPlayerCareerView.StoryLine(caption, career.IntroductionText(caption));
            if (node.id is "morning3:stamina" or "calendar:train:stamina")
            {
                PrepareTrainingCosts(career, copy);
                copy = trainingCosts.Peek().Line;
            }
            ShowLine(career, copy);
            arrow.SetActive(true);
            advance.name = "Advance Player Career Story";
            advance.gameObject.SetActive(!map && !choosing && node.action is not ("OpenUICreatePlayer" or "OpenUICreateTeam"));
            optionPanel.SetActive(choosing);
            LayoutChoices(career, canResume);
            // Choice prompts retain the previous speech. Do not replay its sound or restart the line.
            if (choosing)
                choiceFade.alpha = 0;
            else if (advance.gameObject.activeSelf && subtitlesPanel.activeSelf)
            {
                // D01_a opens in the bedroom. D01_b changes the time of day;
                // UICareerMainMap enters the training room without an outgoing scene.
                if (node.id is "invite:2" or "base:2" or "base:12")
                {
                    var night = node.id == "base:2" ? Resources.Load<Texture2D>("PlayerCareer/Room/bedroom_evening") : null;
                    speechGroup.alpha = 0;
                    transition.Play(night, night == null ? default : LegacyPlayerCareerRoomView.BedroomFrame(night));
                }
                reveal.Begin(text, transition.Playing);
            }
        }

        private void ShowSpeaker(string speaker)
        {
            name.text = speaker;
            namePanel.gameObject.SetActive(!string.IsNullOrEmpty(speaker));
            // Both stripes are anchored to the right edge of the original left-pivoted plate.
            namePanel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                Mathf.Max(originalNameWidth, Mathf.Ceil(name.preferredWidth + namePadding)));
        }

        private void ShowLine(LegacyPlayerCareer career, string copy, bool allowAuthoredColors = false)
        {
            copy ??= "";
            string line = career.Substitute(copy);
            // Only static cues may contain markup. Save-provided names must remain literal.
            text.supportRichText = allowAuthoredColors;
            if (copy.Contains('{') && !line.Contains('<'))
            {
                string colored = Regex.Replace(copy, @"\{(?:npc:\d+|player|playerteam):(?:name|nickname)\}", "<color=#238BFF>$0</color>");
                if (colored != copy)
                {
                    text.supportRichText = true;
                    line = career.Substitute(colored);
                }
            }
            text.text = line;
        }
        private void ShowTrainingRoom()
        {
            var location = LegacyPlayerCareer.FreeTime.locations.Single(s => s.id == 2);
            if (trainingRoom == null)
            {
                trainingRoom = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/FreeTime/map_site", backdrop.transform,
                    "Visit Original Career Training Room", font).AddComponent<LegacyPlayerCareerMapSite>();
                var icons = Resources.LoadAll<Sprite>("PlayerCareer/CareerUI2").ToDictionary(sprite => sprite.name);
                trainingRoom.Bind(location, icons, () => advance.onClick.Invoke());
            }
            trainingRoom.Show(location, false);
        }
        private void ShowPhone(LegacyPlayerCareer career)
        {
            if (phone == null)
            {
                phone = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Coach/appointment", root,
                    "Original Career Invitation Phone", font).transform;
                phone.SetSiblingIndex(blackout.transform.GetSiblingIndex());
                firstBubble = phone.Find("Appointment/Content/Talk/Item");
                secondBubble = Object.Instantiate(firstBubble, firstBubble.parent, false);
                firstBubble.gameObject.SetActive(true);
                secondBubble.gameObject.SetActive(true);
                var head = Resources.Load<Sprite>("PlayerCareer/Coach/head");
                firstBubble.Find("Icon").GetComponent<Image>().sprite = head;
                secondBubble.Find("Icon").GetComponent<Image>().sprite = head;
                foreach (var graphic in phone.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
            }
            phone.gameObject.SetActive(true);
            var content = phone.Find("Appointment/Content");
            content.Find("Name").GetComponent<Text>().text = career.ActorName(16);
            content.Find("Relation").GetComponent<Text>().text = "0";
            LegacyPlayerCareerCoachView.SetPhoneMessage(firstBubble,
                LegacyPlayerCareerView.StoryLine("phone:2", career.IntroductionText("phone:2")));
            LegacyPlayerCareerCoachView.SetPhoneMessage(secondBubble,
                LegacyPlayerCareerView.StoryLine("phone:4", career.IntroductionText("phone:4")));
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)firstBubble.parent);
        }
        internal void Tick(float delta)
        {
            if (!root.gameObject.activeInHierarchy)
                return;
            if (transition.Playing)
            {
                transition.Tick(delta);
                if (transition.Playing)
                    return;
                speechGroup.alpha = 1;
                reveal.PlayCue();
                return;
            }
            reveal.Tick(delta);
            if (choiceFade.alpha < 1)
                choiceFade.alpha = Mathf.Min(1, choiceFade.alpha + 2 * delta);
            blackout.alpha = Mathf.MoveTowards(blackout.alpha, blackoutTarget, 2 * delta);
            if (stressTime > 0f && (stressTime -= delta) <= 0f)
                stressReceipt.SetActive(false);
            if (trainingTrait?.Visible == true && trainingTrait.Tick(delta))
            {
                trainingTrait.Hide();
                stressReceipt.SetActive(false);
            }
        }

        internal bool TryConfirm()
        {
            if (!advance.gameObject.activeInHierarchy)
                return false;
            advance.onClick.Invoke();
            return true;
        }

        private void FinishTransition()
        {
            transition.Stop();
            speechGroup.alpha = 1;
        }

        internal void Hide()
        {
            FinishTransition();
            root.gameObject.SetActive(false);
        }
    }
}
