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
        private readonly GameObject namePanel, arrow, optionPanel;
        private readonly Button advance;
        private readonly Button[] choices = new Button[3];

        internal LegacyPlayerCareerQualifierView(Transform parent, Font font, Action<int> move)
        {
            root = Rect("Original Player Career Qualifier Dialogue", parent, Vector2.zero, Vector2.one);
            backdrop = Rect("Original Career Qualifier Scene", root, Vector2.zero, Vector2.one).gameObject.AddComponent<RawImage>();
            backdrop.raycastTarget = false;
            var dialogue = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Room/dialogue", root,
                "Original Career Qualifier Subtitles", font).transform;
            var subtitles = dialogue.Find("SubtitlesGroup");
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

            var input = Rect("Advance Player Career Qualifier Story", root, Vector2.zero, Vector2.one);
            var hit = input.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.canvasRenderer.cullTransparentMesh = false;
            advance = input.gameObject.AddComponent<Button>();
            advance.targetGraphic = hit;
            advance.onClick.AddListener(() => move(0));
            Hide();
        }

        internal void Show(LegacyPlayerCareer career)
        {
            var node = career.Node;
            bool ending = node.action == "QualifierEndingOptions";
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            string scene = node.id switch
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
            text.text = ending ? "" : node.action == "QualifierNextDay" ? "" : career.Substitute(node.text ?? "");
            arrow.SetActive(!ending);
            advance.gameObject.SetActive(!ending);
            optionPanel.SetActive(ending);
            for (int index = 0; index < choices.Length; index++)
            {
                choices[index].gameObject.SetActive(ending);
                if (ending)
                    choices[index].GetComponentInChildren<Text>(true).text = node.choices[index];
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(options);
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