using System;
using System.Globalization;
using System.IO;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Object = UnityEngine.Object;
using Reward = ESportsClub.Club.LegacyPlayerCareer.ThirdEveningReward;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareerEveningLadderView
    {
        private static readonly string[] Positions = { "上单", "打野", "中单", "射手", "辅助" };
        private static readonly string[] Offer = { "", "遭遇了一场Gank!", "对敌方实施了一次Gank!", "局部战斗爆发了!", "团战爆发了!" };
        private static readonly string[] Controls = { "指挥全队", "专注自身", "敷衍一下" };
        private static readonly string[] EnglishOffers = { "", "You are being ganked!", "Your team starts a gank!", "A skirmish breaks out!", "A teamfight breaks out!" };
        private readonly Action refreshCaptions;
        private readonly GameObject root, picker, dialogue, running, saveRetry;
        private readonly Transform content, rewardItems, template;
        private readonly RectTransform choices;
        private readonly Text goal, score, condition, speech;
        private readonly Button advanceIntro;
        private enum Subtitle { Intro, Encounter, Stamina, Stress, Again, Exhausted }
        private readonly GameObject waitInput, costEffect;
        private readonly Text costTitle, costValue;
        private readonly Action finishTraining;
        private string line;
        private Subtitle subtitle;
        private int lastInput;
        private float lineStart, costUntil;
        private readonly GameObject quickPass;
        private readonly Button start, close, again, finish;
        private readonly Button earlierGoal, laterGoal;
        private readonly ScrollRect rewardScroll;
        private readonly LegacyCareerTalentWindow effectHint;
        private readonly RectTransform itemHint;
        private readonly Text itemDescription;
        private int goalIndex, lastGoal, goalChangedFrame = -1;
        internal Action<Reward, Action> ResearchReward { get; set; }
        private readonly Button[] controls;
        private readonly RectTransform host;
        private readonly Font font;
        private readonly Action returnToCareerMenu;
        private readonly Button saveAutomatic, returnSaved, cancelRetry, retryButton;
        private readonly Text saveMessage;
        private readonly LegacyPlayerCareerTrainingHeroes heroes;
        private LegacyPlayerCareerLadderResultView result;
        private LegacyCareerChessView chess;
        private LegacyPlayerCareer career;
        private LegacyCareerChessBoard board;
        private Action retrySave, cancelSave;
        private bool autoplay, reviewingBattle;
        internal Action SettlementLevelUp { get; set; }

        internal LegacyPlayerCareerEveningLadderView(Transform parent, Font font, Action onClose, Action returnToCareerMenu,
            Action finishTraining)
        {
            this.font = font;
            this.returnToCareerMenu = returnToCareerMenu;
            this.finishTraining = finishTraining;
            host = Rect("Player Career Ladder", parent, Vector2.zero, Vector2.one);
            root = Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/Training/evening_ladder"), host, false);
            root.name = "Original Player Career Evening Ladder";
            foreach (var label in root.GetComponentsInChildren<Text>(true))
                label.font = font;
            content = root.transform.Find("Content");
            // The original title box is 30 px tall, narrower than the fallback font's line height.
            root.transform.Find("Bg/Title").GetComponent<Text>().verticalOverflow = VerticalWrapMode.Overflow;
            goal = TextAt("GoalText/Goal");
            score = TextAt("LadderScoreText/LadderScore");
            score.verticalOverflow = VerticalWrapMode.Overflow;
            rewardItems = content.Find("Scroll View/Viewport/Content");
            template = rewardItems.Find("Item");
            template.gameObject.SetActive(false);
            rewardScroll = content.Find("Scroll View").GetComponent<ScrollRect>();
            rewardScroll.viewport.anchorMin = Vector2.zero;
            rewardScroll.viewport.anchorMax = Vector2.one;
            rewardScroll.viewport.offsetMin = rewardScroll.viewport.offsetMax = Vector2.zero;
            rewardScroll.movementType = ScrollRect.MovementType.Clamped;
            if (!rewardScroll.viewport.GetComponent<Mask>() && !rewardScroll.viewport.GetComponent<RectMask2D>())
                rewardScroll.viewport.gameObject.AddComponent<RectMask2D>();
            content.Find("Image").GetComponent<Image>().sprite = Resources.Load<Sprite>("PlayerCareer/Practice/player_0");
            start = root.transform.Find("BtnConfirm").GetComponent<Button>();
            close = Object.Instantiate(start, start.transform.parent, false);
            var closeRect = (RectTransform)close.transform;
            closeRect.anchoredPosition += Vector2.left * Mathf.Max(270f, closeRect.rect.width + 26f);
            close.name = "Close Player Career Ladder Goals";
            var footer = Resources.Load<GameObject>("PlayerCareer/Practice/receipt_bottom");
            close.transform.Find("Image").GetComponent<Image>().sprite =
                footer.transform.Find("Content/BtnBack/Image").GetComponent<Image>().sprite;
            close.gameObject.SetActive(true);
            close.GetComponentInChildren<Text>(true).text = "返回";
            close.onClick.AddListener(() => { Hide(); onClose(); });
            start.name = "Start Player Career Ladder";
            start.onClick.AddListener(ShowPicker);
            start.GetComponentInChildren<Text>(true).text = "开始";
            start.gameObject.SetActive(true);
            condition = TextAt("CostText");
            LegacyPlayerCareerHeroCatalogView.Fit(condition);
            earlierGoal = GoalButton(-1, "Previous Player Career Ladder Goal");
            laterGoal = GoalButton(1, "Next Player Career Ladder Goal");
            effectHint = new LegacyCareerTalentWindow(content, font, "Player Career Ladder Effect Hint");
            itemHint = (RectTransform)LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Training/item_hint",
                content, "Player Career Ladder Item Hint", font).transform;
            foreach (var hint in new[] { effectHint.Root, itemHint })
            {
                hint.anchorMin = hint.anchorMax = hint.pivot = Vector2.one * .5f;
                hint.anchoredPosition = new Vector2(-524, -285);
                hint.sizeDelta = new Vector2(710, 196);
                foreach (var graphic in hint.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
            }
            var body = (RectTransform)itemHint.Find("ContentDesc");
            body.anchorMin = Vector2.zero;
            body.anchorMax = Vector2.one;
            body.offsetMin = body.offsetMax = Vector2.zero;
            itemDescription = body.Find("Desc").GetComponent<Text>();
            itemDescription.rectTransform.anchorMin = Vector2.zero;
            itemDescription.rectTransform.anchorMax = Vector2.one;
            itemDescription.rectTransform.offsetMin = new Vector2(18, 8);
            itemDescription.rectTransform.offsetMax = new Vector2(-18, -8);
            itemDescription.fontSize = 22;
            itemDescription.alignment = TextAnchor.MiddleLeft;
            LegacyPlayerCareerHeroCatalogView.Fit(itemDescription);

            picker = Rect("Player Career Ladder Hero Picker", host, Vector2.zero, Vector2.one).gameObject;
            heroes = new LegacyPlayerCareerTrainingHeroes(picker.transform, font, null, SelectHero, ShowGoals);
            dialogue = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Room/dialogue", host,
                "Original Player Career Ladder Encounter Offer", font);
            var office = Rect("Ladder Office", dialogue.transform, Vector2.zero, Vector2.one);
            office.SetAsFirstSibling();
            var background = office.gameObject.AddComponent<RawImage>();
            background.texture = Resources.Load<Texture2D>("PlayerCareer/Coach/base");
            background.raycastTarget = false;
            var subtitles = dialogue.transform.Find("SubtitlesGroup");
            subtitles.Find("NameBG").gameObject.SetActive(false);
            subtitles.Find("Portrait").gameObject.SetActive(false);
            waitInput = subtitles.Find("WaitInput").gameObject;
            waitInput.SetActive(false);
            speech = subtitles.Find("Speech").GetComponent<Text>();
            speech.resizeTextForBestFit = true;
            speech.resizeTextMinSize = 18;
            speech.resizeTextMaxSize = speech.fontSize;
            choices = (RectTransform)dialogue.transform.Find("DialogueOptionsGroup/Options");
            var original = choices.Find("Option");
            var options = new[] { original, Object.Instantiate(original, choices, false), Object.Instantiate(original, choices, false) };
            again = Object.Instantiate(original, choices, false).GetComponent<Button>();
            finish = Object.Instantiate(original, choices, false).GetComponent<Button>();
            again.name = "Continue Player Career Ladder Training";
            finish.name = "Finish Player Career Ladder Training";
            again.onClick.AddListener(ShowGoals);
            finish.onClick.AddListener(() => finishTraining());
            controls = new Button[Controls.Length];
            for (int index = 0; index < controls.Length; index++)
            {
                var mode = (LegacyPlayerCareer.LadderControl)(index + 1);
                var option = options[index];
                option.SetSiblingIndex(index);
                var button = option.GetComponent<Button>();
                option.name = $"Player Career Ladder Control {mode}";
                option.GetComponentInChildren<Text>(true).text = Controls[index];
                option.gameObject.SetActive(true);
                button.onClick.AddListener(() => StartBoard(mode));
                controls[index] = button;
            }
            foreach (var graphic in dialogue.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = graphic == again.targetGraphic || graphic == finish.targetGraphic ||
                    Array.Exists(controls, button => button.targetGraphic == graphic);
            var surface = Rect("Advance Player Career Ladder Intro", dialogue.transform, Vector2.zero, Vector2.one);
            var hit = surface.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            advanceIntro = surface.gameObject.AddComponent<Button>();
            advanceIntro.transition = Selectable.Transition.None;
            advanceIntro.targetGraphic = hit;
            advanceIntro.onClick.AddListener(AdvanceIntro);
            costEffect = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Room/rest_effect", dialogue.transform,
                "Original Player Career Ladder Cost", font);
            var value = costEffect.transform.Find("Value");
            foreach (Transform section in costEffect.transform)
                section.gameObject.SetActive(section == value);
            foreach (var graphic in costEffect.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            costTitle = value.Find("Title").GetComponent<Text>();
            costValue = value.Find("Value").GetComponent<Text>();
            dialogue.AddComponent<LegacyCareerChessViewDriver>().Bind(PrintIntro, null, null, null);
            var modal = Rect("Running Player Career Ladder Match", host, Vector2.zero, Vector2.one);
            running = modal.gameObject;
            quickPass = Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/Chess/quick_pass"), modal, false);
            quickPass.name = "DeepBlackBg";
            // QuickPlay only enables the match warning when MobaGame exists.
            quickPass.transform.Find("Content/Warning").gameObject.SetActive(false);
            var automatic = quickPass.transform.Find("Content/Text").GetComponent<Text>();
            automatic.font = font;
            automatic.text = "天梯训练进行中……";
            automatic.raycastTarget = false;
            automatic.resizeTextForBestFit = true;
            automatic.resizeTextMinSize = 16;
            automatic.resizeTextMaxSize = 40;
            automatic.rectTransform.anchorMin = new Vector2(.1f, .88f);
            automatic.rectTransform.anchorMax = new Vector2(.9f, .96f);
            automatic.rectTransform.offsetMin = automatic.rectTransform.offsetMax = Vector2.zero;
            // The exit is specific to the resumable ladder. Use the career menu's
            // quit-to-title control for both the in-progress and already saved states.
            var exit = Resources.Load<RectTransform>("PlayerCareer/FreeTime/setting_panel").Find("Btns/BtnQuitToMain");
            Button ExitButton(Transform parent, string name, string caption, Vector2 min, Vector2 max, Action action)
            {
                var rect = (RectTransform)Object.Instantiate(exit, parent, false);
                rect.name = name;
                rect.anchorMin = min;
                rect.anchorMax = max;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                var button = rect.GetComponent<Button>();
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => action());
                LegacyPlayerCareerInterfaceAudio.Bind(button);
                var label = rect.Find("Text").GetComponent<Text>();
                label.font = font;
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 14;
                label.resizeTextMaxSize = 25;
                label.raycastTarget = false;
                button.targetGraphic.raycastTarget = true;
                label.text = caption;
                rect.gameObject.SetActive(true);
                return button;
            }
            saveAutomatic = ExitButton(modal, "Save Automatic Ladder Progress", "保存并返回",
                new Vector2(.41f, .325f), new Vector2(.59f, .375f), SaveAndReturn);
            modal.gameObject.AddComponent<LegacyCareerChessViewDriver>().Bind(_ => UpdateBattle(), null, null, null);
            returnSaved = ExitButton(host, "Return From Saved Ladder", "",
                new Vector2(.80f, .927f), new Vector2(.98f, .977f), returnToCareerMenu);

            var retry = Rect("Player Career Ladder Save Error", host, Vector2.zero, Vector2.one);
            saveRetry = retry.gameObject;
            saveRetry.AddComponent<Image>().color = Color.black;
            var retryOffice = Object.Instantiate(office, retry, false).GetComponent<RawImage>();
            retryOffice.color = new Color(.63f, .63f, .63f);
            var prompt = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/FreeTime/store_dialogue", retry,
                "Career Ladder Save Dialogue", font).transform;
            var textGroup = prompt.Find("SubtitlesGroup");
            textGroup.Find("NameBG").gameObject.SetActive(false);
            textGroup.Find("Portrait").gameObject.SetActive(false);
            textGroup.Find("WaitInput").gameObject.SetActive(false);
            saveMessage = textGroup.Find("Speech").GetComponent<Text>();
            saveMessage.supportRichText = false;
            saveMessage.resizeTextForBestFit = true;
            saveMessage.resizeTextMinSize = 18;
            saveMessage.resizeTextMaxSize = saveMessage.fontSize;
            var answers = prompt.Find("DialogueOptionsGroup/Options");
            answers.gameObject.SetActive(true);
            var first = answers.Find("Option");
            var second = Object.Instantiate(first, answers, false);
            retryButton = LegacyPlayerCareerTrainingShopView.Choice(first, "Retry Player Career Ladder Save", () => ResolveSave(retrySave));
            cancelRetry = LegacyPlayerCareerTrainingShopView.Choice(second, "Cancel Player Career Ladder Save", () => ResolveSave(cancelSave));
            foreach (var graphic in prompt.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = graphic == retryButton.targetGraphic || graphic == cancelRetry.targetGraphic;
            refreshCaptions = BindCaptions(host.gameObject);
            Hide();
        }

        internal void Show(LegacyPlayerCareer state, bool afterAllocation = false)
        {
            career = state;
            refreshCaptions();
            host.gameObject.SetActive(true);
            host.SetAsLastSibling();
            if (career.PendingLadderResult is { } receipt)
                ShowResult(receipt);
            else if (career.ActiveLadderAttempt.control != LegacyPlayerCareer.LadderControl.None)
                StartBoard(career.ActiveLadderAttempt.control);
            else if (career.HasPendingLadder)
                ShowOffer();
            else if (afterAllocation)
                ShowContinuation();
            else
                ShowGoals();
        }

        private Button GoalButton(int direction, string name)
        {
            var button = Object.Instantiate(start, content, false);
            button.name = name;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => ShowGoal(goalIndex + direction));
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
            rect.anchoredPosition = new Vector2(376 + direction * 380, 344);
            rect.sizeDelta = new Vector2(204, 52);
            rect.Find("Image").gameObject.SetActive(false);
            var caption = button.GetComponentInChildren<Text>(true);
            button.targetGraphic = caption;
            caption.rectTransform.anchoredPosition = Vector2.zero;
            caption.rectTransform.sizeDelta = rect.sizeDelta;
            caption.alignment = TextAnchor.MiddleCenter;
            LegacyPlayerCareerHeroCatalogView.Fit(caption);
            caption.raycastTarget = true;
            return button;
        }

        private void ShowGoals() => OpenGoals(null, -1);

        private void OpenGoals(int? page, int slot)
        {
            ResetPanels();
            root.SetActive(true);
            root.transform.SetAsLastSibling();
            root.transform.Find("Bg/Title").GetComponent<Text>().text = Localize("天梯练习", "Ladder practice");
            score.text = career.LadderScore.ToString(CultureInfo.InvariantCulture);
            TextAt("LadderScoreText").text = Localize("当前天梯积分", "Ladder points");
            TextAt("StressText").text = Localize("当前压力 / 上限", "Stress / Limit");
            TextAt("StressText/StressLimit").text = $"{career.Stress:0.#}/";
            TextAt("StressText/StressLimit/StressCurrent").text = career.StressLimit.ToString(CultureInfo.InvariantCulture);
            TextAt("StaminaText").text = Localize("当前行动力 / 上限", "Stamina / Limit");
            TextAt("StaminaText/StressLimit").text = $"{career.Stamina}/";
            TextAt("StaminaText/StressLimit/StressCurrent").text = LegacyPlayerCareer.Original.startingStamina.ToString(CultureInfo.InvariantCulture);
            string block = career.LadderStartBlock;
            start.interactable = block == null;
            condition.text = Localize($"每局行动力 -{LegacyPlayerCareer.LadderStaminaCost}，压力 +{LegacyPlayerCareer.LadderStressCost}",
                $"Per match: -{LegacyPlayerCareer.LadderStaminaCost} stamina, +{LegacyPlayerCareer.LadderStressCost} stress") +
                (block == null ? "" : "\n" + block);
            ShowGoal(page, slot);
        }

        private void HideRewardHint()
        {
            effectHint.Root.gameObject.SetActive(false);
            itemHint.gameObject.SetActive(false);
        }

        private void ShowGoal(int? index, int selected = -1)
        {
            var earned = career.EarnedLadderGoals;
            lastGoal = earned.Length;
            goalIndex = Mathf.Clamp(index ?? lastGoal, 0, lastGoal);
            goalChangedFrame = Time.frameCount;
            bool claimed = goalIndex < lastGoal;
            var next = claimed ? earned[goalIndex] : career.ActiveLadderGoal;
            earlierGoal.gameObject.SetActive(goalIndex > 0);
            laterGoal.gameObject.SetActive(claimed);
            earlierGoal.GetComponentInChildren<Text>(true).text = Localize("上一档", "Previous goal");
            laterGoal.GetComponentInChildren<Text>(true).text = Localize("下一档", "Next goal");
            TextAt("GoalText").text = claimed ? Localize("已领取", "Claimed") : Localize("下一个目标", "Next goal");
            TextAt("RewardText").text = Localize("目标奖励", "Rewards");
            goal.text = next == null ? Localize("无", "None") : claimed
                ? Localize($"天梯积分 {next.score}", $"{next.score} ladder points")
                : Localize($"天梯积分达到 {next.score}", $"Reach {next.score} points");
            TextAt("RewardEmpty").text = Localize("无", "None");
            content.Find("RewardEmpty").gameObject.SetActive(next == null);
            HideRewardHint();
            foreach (Transform item in rewardItems)
            {
                if (item == template)
                    continue;
                item.gameObject.SetActive(false);
                Object.Destroy(item.gameObject);
            }
            if (next != null)
                for (int i = 0; i < next.rewards.Length; i++)
                {
                    int slot = i;
                    var reward = next.rewards[slot];
                    var item = Object.Instantiate(template, rewardItems, false);
                    bool research = claimed && ResearchReward != null && career.CanResearchLadderReward(reward);
                    var label = item.Find("Text").GetComponent<Text>();
                    label.rectTransform.sizeDelta = new Vector2(400, 54);
                    label.text = reward.Description + (research ? Localize(" · 去研发", " · Research") : "");
                    LegacyPlayerCareerHeroCatalogView.Fit(label);
                    var button = item.Find("Bg").GetComponent<Button>();
                    button.name = $"Player Career Ladder Reward {next.score} {slot}";
                    var hover = button.gameObject.AddComponent<LegacyCareerTalentHint>();
                    hover.Preview = () => Preview(reward);
                    hover.Dismiss = HideRewardHint;
                    button.onClick.AddListener(() =>
                    {
                        Preview(reward);
                        if (research && root.activeInHierarchy && career.CanResearchLadderReward(reward))
                            ResearchReward(reward, () =>
                            {
                                host.gameObject.SetActive(true);
                                host.SetAsLastSibling();
                                OpenGoals(index, slot);
                            });
                    });
                    if (slot == selected)
                        Preview(reward);
                    item.gameObject.SetActive(true);
                }
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)rewardItems);
            rewardScroll.StopMovement();
            rewardScroll.verticalNormalizedPosition = 1;

            void Preview(Reward reward)
            {
                bool skill = reward.kind == LegacyPlayerCareer.ThirdEveningRewardKind.SkillEffect;
                effectHint.Root.gameObject.SetActive(skill);
                itemHint.gameObject.SetActive(!skill);
                string detail = career.LadderRewardDetail(reward, claimed);
                if (skill)
                    effectHint.ShowSkillEffect(reward.Description, detail);
                else
                    itemDescription.text = reward.Description + "\n" + detail;
            }
        }

        internal void Tick(float delta)
        {
            heroes.UpdateShortcuts();
            result?.Tick(delta);
        }

        internal bool TryClose()
        {
            if (!host.gameObject.activeInHierarchy)
                return false;
            if (saveRetry.activeInHierarchy)
            {
                ResolveSave(cancelSave);
                return true;
            }
            if (chess?.TryBack() == true)
                return true;
            if (heroes.IsOpen)
                heroes.Back();
            else if (dialogue.activeInHierarchy && !career.HasPendingLadder)
                finishTraining();
            else if (dialogue.activeInHierarchy)
                returnToCareerMenu();
            else if (result?.IsOpen == true)
                ConfirmResult();
            else if (root.activeInHierarchy && goalIndex != lastGoal)
                ShowGoal(lastGoal);
            else if (close.gameObject.activeInHierarchy)
                close.onClick.Invoke();
            return true;
        }

        internal bool TryConfirm()
        {
            if (!host.gameObject.activeInHierarchy)
                return false;
            if (saveRetry.activeInHierarchy)
                return true;
            if (root.activeInHierarchy && Input.GetKeyDown(KeyCode.Return) &&
                (goalChangedFrame == Time.frameCount || LegacyPlayerCareerTrainingHeroes.HasButtonFocus(root.transform)))
                return true;
            if (advanceIntro.gameObject.activeInHierarchy)
                AdvanceIntro();
            else if (finish.gameObject.activeInHierarchy && lastInput != Time.frameCount)
                (again.gameObject.activeInHierarchy ? again : finish).onClick.Invoke();
            else if (start.gameObject.activeInHierarchy && start.IsInteractable())
                start.onClick.Invoke();
            else if (heroes.IsOpen)
                heroes.TryConfirm();
            return true;
        }

        internal void Hide()
        {
            ResetPanels();
            host.gameObject.SetActive(false);
        }

        private void ResetPanels()
        {
            reviewingBattle = false;
            root.SetActive(false);
            heroes.Hide();
            picker.SetActive(false);
            advanceIntro.gameObject.SetActive(false);
            waitInput.SetActive(false);
            costEffect.SetActive(false);
            dialogue.SetActive(false);
            running.SetActive(false);
            returnSaved.gameObject.SetActive(false);
            saveRetry.SetActive(false);
            retrySave = cancelSave = null;
            result?.Hide();
            chess?.Hide();
        }

        private void ShowPicker()
        {
            if (career.LadderStartBlock != null || career.HasPendingLadder)
                return;
            ResetPanels();
            picker.SetActive(true);
            heroes.Show(career);
        }

        private void SelectHero(int hero) => SaveHero(hero, UnityEngine.Random.Range(1, int.MaxValue));

        private void SaveHero(int hero, int seed)
        {
            try
            {
                if (!career.TrySelectLadderHero(hero, seed))
                    return;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                picker.SetActive(false);
                OfferSaveRetry(Localize("未能保存所选英雄。重试将保留本次匹配。", "Could not save your hero. Retry to keep this matchup."),
                    () => SaveHero(hero, seed), () => picker.SetActive(true), Localize("返回选人", "Back to heroes"));
                return;
            }
            // The encounter has already been saved. The two subtitles only present that
            // draw, so returning from the title or a failed save can resume at the choices.
            ShowSubtitles(Subtitle.Intro);
            ShowSavedExit();
        }

        private void ShowSubtitles(Subtitle first)
        {
            ResetPanels();
            foreach (var button in controls)
                button.gameObject.SetActive(false);
            again.gameObject.SetActive(false);
            finish.gameObject.SetActive(false);
            dialogue.SetActive(true);
            advanceIntro.gameObject.SetActive(true);
            BeginLine(first);
        }

        private void BeginLine(Subtitle step)
        {
            subtitle = step;
            int stamina = LegacyPlayerCareer.LadderStaminaCost, stress = LegacyPlayerCareer.LadderStressCost;
            line = step switch
            {
                Subtitle.Intro => Localize("天梯训练进行中……", "Ladder training in progress…"),
                Subtitle.Encounter => EncounterCaption(),
                Subtitle.Stamina => Localize($"行动值减少 {stamina}。", $"Stamina decreased by {stamina}."),
                Subtitle.Stress => Localize($"压力增加 {stress}。", $"Stress increased by {stress}."),
                Subtitle.Again => Localize("继续天梯练习吗？", "Play another ladder match?"),
                _ => Localize("感觉到非常疲倦，回去休息了。", "You’re exhausted. Time to get some rest.") +
                    "\n" + career.LadderStartBlock
            };
            lineStart = Time.unscaledTime;
            lastInput = Time.frameCount;
            speech.text = "";
            waitInput.SetActive(false);
        }

        private string EncounterCaption() => (English ? EnglishOffers : Offer)[(int)career.ActiveLadderAttempt.kind];

        private void PrintIntro(float delta)
        {
            if (costEffect.activeSelf && Time.unscaledTime >= costUntil)
                costEffect.SetActive(false);
            if (!advanceIntro.gameObject.activeInHierarchy)
                return;
            if (Input.anyKeyDown && !Input.GetMouseButtonDown(0) && !Input.GetKeyDown(KeyCode.Escape))
                AdvanceIntro();
            if (!advanceIntro.gameObject.activeInHierarchy || waitInput.activeSelf)
                return;
            int count = Mathf.Min(line.Length, Mathf.FloorToInt((Time.unscaledTime - lineStart) / .05f));
            if (count > speech.text.Length)
                speech.text = line.Substring(0, count);
            waitInput.SetActive(count == line.Length);
        }

        private void AdvanceIntro()
        {
            if (!advanceIntro.gameObject.activeInHierarchy || lastInput == Time.frameCount)
                return;
            lastInput = Time.frameCount;
            if (!waitInput.activeSelf)
            {
                speech.text = line;
                waitInput.SetActive(true);
            }
            else
            {
                switch (subtitle)
                {
                    case Subtitle.Intro: BeginLine(Subtitle.Encounter); break;
                    case Subtitle.Encounter: ShowChoices(false); break;
                    case Subtitle.Stamina:
                        ShowCost(Localize("行动值减少", "Stamina spent"), -LegacyPlayerCareer.LadderStaminaCost);
                        BeginLine(Subtitle.Stress);
                        break;
                    case Subtitle.Stress:
                        ShowCost(Localize("压力增加", "Stress increased"), LegacyPlayerCareer.LadderStressCost);
                        BeginLine(Subtitle.Again);
                        break;
                    case Subtitle.Again: OfferRematch(); break;
                    case Subtitle.Exhausted: finishTraining(); break;
                }
            }
        }

        private void ShowCost(string title, int amount)
        {
            costTitle.text = title;
            costValue.text = amount.ToString("+0;-0;0", CultureInfo.InvariantCulture);
            costUntil = Time.unscaledTime + 1.5f;
            costEffect.SetActive(true);
        }

        private void ShowOffer() => ShowChoices(true);

        private void ShowChoices(bool resumed)
        {
            ResetPanels();
            again.gameObject.SetActive(false);
            finish.gameObject.SetActive(false);
            foreach (var button in controls)
                button.gameObject.SetActive(true);
            dialogue.SetActive(true);
            var attempt = career.ActiveLadderAttempt;
            string hero = LegacyPlayerCareer.Training.heroes.Single(item => item.id == attempt.hero).DisplayName;
            speech.text = resumed
                ? hero + " · " + EncounterCaption() + Localize("\n请选择指挥方式。", "\nChoose how to play.")
                : EncounterCaption();
            LayoutRebuilder.ForceRebuildLayoutImmediate(choices);
            ShowSavedExit();
        }

        // UICareerLadderResult.OnResultEnd runs after awarding points and any level-up.
        // Costs already belong to the receipt. The subtitles only present them.
        private void ShowContinuation() =>
            ShowSubtitles(career.LadderStartBlock == null ? Subtitle.Stamina : Subtitle.Exhausted);

        private void OfferRematch()
        {
            advanceIntro.gameObject.SetActive(false);
            waitInput.SetActive(false);
            again.gameObject.SetActive(true);
            finish.gameObject.SetActive(true);
            again.GetComponentInChildren<Text>(true).text = Localize("再来一局", "Play again");
            finish.GetComponentInChildren<Text>(true).text = Localize("结束今天的训练", "End the day");
            LayoutRebuilder.ForceRebuildLayoutImmediate(choices);
        }

        // Both the offer and the unclaimed receipt are already committed. Neither can enter coach activities.
        private void ShowSavedExit()
        {
            returnSaved.GetComponentInChildren<Text>(true).text = Localize("已保存 · 返回生涯菜单", "Saved · Career menu");
            returnSaved.transform.SetAsLastSibling();
            returnSaved.gameObject.SetActive(true);
        }

        private void StartBoard(LegacyPlayerCareer.LadderControl control)
        {
            try
            {
                board = career.TryStartLadderBoard(control);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                dialogue.SetActive(false);
                returnSaved.gameObject.SetActive(false);
                OfferSaveRetry(Localize("未能保存指挥方式。战斗尚未开始。", "Could not save your control choice. The battle has not started."),
                    () => StartBoard(control), ShowOffer, Localize("重新选择", "Choose again"));
                return;
            }
            if (board == null)
                return;
            ResetPanels();
            autoplay = control == LegacyPlayerCareer.LadderControl.Automatic;
            running.SetActive(true);
            quickPass.SetActive(autoplay);
            saveAutomatic.gameObject.SetActive(autoplay);
            if (autoplay)
                return;
            ShowBoard();
        }

        private void ShowBoard()
        {
            chess ??= new LegacyCareerChessView(host, font, OpenReceipt, ladder: true);
            chess.SetCareer(career, reviewingBattle);
            chess.SetSaveAction(reviewingBattle ? null : SaveAndReturn);
            var pieces = board.Capture().Pieces;
            chess.Show(board, Localize("蓝方", "Blue"), Localize("红方", "Red"), (side, id) => id == 0 ? career.PlayerNickname :
                LegacyMobaEnglish.LaneNames(Positions)[pieces.First(piece => piece.Side == side && piece.Participant.MemberId == id).Participant.Position], CompleteBoard);
        }

        private void SaveAndReturn()
        {
            try
            {
                if (!career.TrySaveLadderProgress())
                    return;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                running.SetActive(false);
                chess?.Hide();
                OfferSaveRetry(Localize("未能保存战棋进度。可重试或继续本局。", "Could not save battle progress. Retry or resume this battle."),
                    SaveAndReturn, () => StartBoard(career.ActiveLadderAttempt.control), Localize("继续战斗", "Resume battle"));
                return;
            }
            returnToCareerMenu();
        }

        private void UpdateBattle()
        {
            if (autoplay)
                for (int step = 0; step < 256 && !board.IsComplete; step++)
                    if (!board.TryAutoTurn())
                        board.Advance(1f / 60f);
            CompleteBoard();
        }

        private void CompleteBoard()
        {
            try
            {
                if (!career.TryRecordLadderResult(board))
                    return;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                running.SetActive(false);
                chess?.Hide();
                OfferSaveRetry(Localize("未能保存天梯战果。重试将保留本局结果。", "Could not save the ladder result. Retry to keep this outcome."),
                    CompleteBoard);
                return;
            }
            // Persist first. A reload resumes the receipt without replaying or rerolling the battle.
            running.SetActive(false);
            saveRetry.SetActive(false);
            reviewingBattle = true;
            ShowBoard();
        }

        private void OpenReceipt()
        {
            if (reviewingBattle && career.PendingLadderResult is { } receipt)
                ShowResult(receipt);
        }

        private void ShowResult(LegacyPlayerCareer.LadderReceipt receipt)
        {
            ResetPanels();
            result ??= new LegacyPlayerCareerLadderResultView(host, font, ConfirmResult);
            result.Show(career, receipt);
            ShowSavedExit();
        }

        private void ConfirmResult()
        {
            try
            {
                if (!career.TryConfirmLadderResult())
                    return;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                returnSaved.gameObject.SetActive(false);
                result.Hide();
                OfferSaveRetry(Localize("未能保存积分和奖励。本局仍待确认。", "Could not save points and rewards. Confirmation is still pending."),
                    ConfirmResult, () => ShowResult(career.PendingLadderResult.Value), Localize("返回结算", "Back to results"));
                return;
            }
            if (career.HasPendingSettlementAllocation && SettlementLevelUp != null)
                SettlementLevelUp();
            else
                ShowContinuation();
        }

        private void OfferSaveRetry(string message, Action retry, Action cancel = null, string caption = null)
        {
            retrySave = retry;
            cancelSave = cancel;
            saveMessage.text = message;
            cancelRetry.gameObject.SetActive(cancel != null);
            cancelRetry.GetComponentInChildren<Text>(true).text = caption ?? "";
            retryButton.GetComponentInChildren<Text>(true).text = Localize("重试", "Retry");
            saveRetry.transform.SetAsLastSibling();
            saveRetry.SetActive(true);
            LegacyPlayerCareerTrainingShopView.Highlight(retryButton, cancel == null);
            LegacyPlayerCareerTrainingShopView.Highlight(cancelRetry, cancel != null);
            (cancel != null ? cancelRetry : retryButton).Select();
        }

        private void ResolveSave(Action action)
        {
            if (action == null || !saveRetry.activeInHierarchy)
                return;
            saveRetry.SetActive(false);
            retrySave = cancelSave = null;
            action();
        }

        private Text TextAt(string path) => content.Find(path).GetComponent<Text>();
    }
}
