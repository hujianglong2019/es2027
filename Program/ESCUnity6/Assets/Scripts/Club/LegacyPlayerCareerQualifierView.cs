using System;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed class LegacyPlayerCareerQualifierView
    {
        private readonly RectTransform root, options;
        private readonly RawImage backdrop;
        private readonly Image portrait;
        private readonly Text name, text;
        private readonly GameObject namePanel, arrow, optionPanel, subtitlesPanel, stressReceipt;
        private readonly CanvasGroup blackout;
        private LegacyPlayerCareer lastCareer;
        private float blackoutTarget;
        private readonly Button advance;
        private Text stressAmount, effectTitle;
        private readonly Button[] choices = new Button[6];

        internal LegacyPlayerCareerQualifierView(Transform parent, Font font, Action<int> move)
        {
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
            namePanel = subtitles.Find("NameBG").gameObject;
            name = namePanel.transform.Find("Name").GetComponent<Text>();
            text = subtitles.Find("Speech").GetComponent<Text>();
            text.name = "Player Career Qualifier Line";
            text.supportRichText = false;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            portrait = subtitles.Find("Portrait").GetComponent<Image>();
            arrow = subtitles.Find("WaitInput").gameObject;

            options = (RectTransform)dialogue.Find("DialogueOptionsGroup/Options");
            optionPanel = options.parent.gameObject;
            var template = options.Find("Option");
            for (int index = 0; index < choices.Length; index++)
            {
                int choice = index;
                var item = index == 0 ? template : Object.Instantiate(template, options, false);
                var button = item.GetComponent<Button>();
                button.name = $"Player Career Qualifier Ending Choice {index}";
                button.onClick.AddListener(() => move(choice));
                choices[index] = button;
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
            advance.onClick.AddListener(() => move(0));
            Hide();
        }

        private static string RewardTitle(bool fans, bool experience) => fans
            ? LegacyTitleGameSettings.Localize("粉丝增加", "Fans gained")
            : experience ? LegacyTitleGameSettings.Localize("经验增加", "XP gained")
            : LegacyTitleGameSettings.Localize("压力增加", "Stress increased");

        internal void Show(LegacyPlayerCareer career)
        {
            var node = career.Node;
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
            if (lastCareer != career || node is not LegacyPlayerCareer.InterviewNode)
                blackout.alpha = blackoutTarget;
            lastCareer = career;
            advance.name = settlementLevelUp ? "Advance Player Career Settlement Level Up" :
                interview ? "Advance Player Career Interview" : april != null
                ? "Advance Player Career April Story" : "Advance Player Career Qualifier Story";
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            string scene = april != null ? april.scene switch
            {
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
            backdrop.color = backdrop.texture == null ? Color.black : Color.white;
            namePanel.SetActive(node.actor != 0);
            name.text = node.actor != 0 ? career.ActorName(node.actor) : "";
            string actorArt = node.actor == 16 ? "PlayerCareer/Coach/portrait" : $"PlayerCareer/Qualifier/actor_{node.actor}";
            portrait.sprite = node.actor == 0 ? null : Resources.Load<Sprite>(actorArt);
            portrait.gameObject.SetActive(portrait.sprite != null);
            // These authored interview cues contain color tags and no save-dependent substitutions.
            text.supportRichText = node.id == "salary:notice" ||
                node is LegacyPlayerCareer.InterviewNode && node.text != null &&
                !node.text.Contains("{", StringComparison.Ordinal) &&
                node.text.Contains("<color=", StringComparison.Ordinal);
            text.text = settlementLevelUp ? LegacyTitleGameSettings.Localize(node.text, "Level up!") :
                career.Substitute(LegacyPlayerCareerView.StoryLine(node.id, node.text));
            stressReceipt.SetActive(stress || experience || fans);
            subtitlesPanel.SetActive(!stress && !experience && !fans && (!hasChoices || !string.IsNullOrEmpty(node.text)));
            arrow.SetActive(!hasChoices);
            advance.gameObject.SetActive(!hasChoices);
            optionPanel.SetActive(hasChoices);
            for (int index = 0; index < choices.Length; index++)
            {
                var button = choices[index];
                button.name = interview ? $"Player Career Interview Answer {index}" : april != null && node.action != "QualifierEndingOptions"
                    ? $"Player Career April Choice {index}" : $"Player Career Qualifier Ending Choice {index}";
                bool available = index < (node.choices?.Length ?? 0);
                button.gameObject.SetActive(available);
                if (available)
                    button.GetComponentInChildren<Text>(true).text = career.Substitute(
                        LegacyPlayerCareerView.StoryChoice(node.id, index, node.choices[index]));
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(options);
        }

        internal void Tick(float delta)
        {
            if (root.gameObject.activeInHierarchy)
                blackout.alpha = Mathf.MoveTowards(blackout.alpha, blackoutTarget, 2 * delta);
        }

        internal bool TryConfirm()
        {
            if (!advance.gameObject.activeInHierarchy)
                return false;
            advance.onClick.Invoke();
            return true;
        }

        internal void Hide() => root.gameObject.SetActive(false);
    }
}
