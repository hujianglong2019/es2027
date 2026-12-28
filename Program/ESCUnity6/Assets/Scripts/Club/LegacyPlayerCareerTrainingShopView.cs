using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Object = UnityEngine.Object;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed class LegacyPlayerCareerTrainingShopView
    {
        private readonly RectTransform root, options;
        private readonly GameObject arrow;
        private readonly Text title, copy;
        private readonly Button close, forward, accept, decline;
        private readonly Action<LegacyPlayerCareer, LegacyPlayerCareer.TrainingShop> openShop;
        private LegacyPlayerCareer career;
        private LegacyPlayerCareer.TrainingShop shop;
        private string[] lines;
        private Action afterDialogue;
        private int line;

        internal LegacyPlayerCareerTrainingShopView(Transform parent, Font font,
            Action<LegacyPlayerCareer, LegacyPlayerCareer.TrainingShop> openShop)
        {
            this.openShop = openShop;
            root = Rect("Career Training Plan Merchant", parent, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = new Color(.015f, .025f, .036f, .68f);
            var dialogue = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Room/dialogue", root,
                "Career Training Merchant Dialogue", font);
            var subtitles = dialogue.transform.Find("SubtitlesGroup");
            title = subtitles.Find("NameBG/Name").GetComponent<Text>();
            copy = subtitles.Find("Speech").GetComponent<Text>();
            copy.name = "Career Training Merchant Copy";
            copy.supportRichText = false;
            copy.verticalOverflow = VerticalWrapMode.Overflow;
            arrow = subtitles.Find("WaitInput").gameObject;
            options = (RectTransform)dialogue.transform.Find("DialogueOptionsGroup/Options");
            var option = options.Find("Option");
            var alternate = Object.Instantiate(option, options, false);
            accept = Choice(option, "Accept Career Training Merchant", VisitShop);
            decline = Choice(alternate, "Decline Career Training Merchant", () => StartDialogue(new[] { shop.decline }, Hide));
            foreach (var graphic in dialogue.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = graphic == accept.targetGraphic || graphic == decline.targetGraphic;

            var input = Rect("Advance Career Training Merchant", root, Vector2.zero, Vector2.one);
            var hit = input.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.canvasRenderer.cullTransparentMesh = false;
            forward = input.gameObject.AddComponent<Button>();
            forward.targetGraphic = hit;
            forward.onClick.AddListener(ShowDialogueLine);

            var original = Resources.Load<GameObject>("PlayerCareer/FreeTime/UICareerStore");
            var back = (RectTransform)Object.Instantiate(original.transform.Find("Btn/BtnBack"), root, false);
            back.anchorMin = back.anchorMax = back.pivot = Vector2.one;
            back.anchoredPosition = new Vector2(-12, -12);
            back.gameObject.SetActive(true);
            close = back.GetComponent<Button>();
            close.name = "Close Career Training Shop";
            close.GetComponentInChildren<Text>(true).font = font;
            close.onClick.AddListener(Hide);
            Hide();
        }

        internal static Button Choice(Transform item, string name, Action action)
        {
            var button = item.GetComponent<Button>();
            button.name = name;
            button.onClick.AddListener(() => action());
            var trigger = item.gameObject.AddComponent<EventTrigger>();
            Bind(EventTriggerType.PointerEnter, () =>
            {
                if (button.navigation.mode == Navigation.Mode.Explicit)
                    button.Select();
                Highlight(button, true);
            });
            Bind(EventTriggerType.PointerExit, () => Highlight(button,
                EventSystem.current != null && EventSystem.current.currentSelectedGameObject == button.gameObject));
            Bind(EventTriggerType.Select, () => Highlight(button, true));
            Bind(EventTriggerType.Deselect, () => Highlight(button, false));
            return button;

            void Bind(EventTriggerType type, Action update)
            {
                var entry = new EventTrigger.Entry { eventID = type };
                entry.callback.AddListener(_ => update());
                trigger.triggers.Add(entry);
            }
        }

        // Original UICareerDialogueOption uses the upper rule and text opacity for selection.
        internal static void Highlight(Button button, bool selected)
        {
            button.transform.Find("select/Image").GetComponent<Image>().color = selected
                ? new Color32(43, 184, 170, 255) : new Color32(178, 178, 178, 255);
            button.GetComponentInChildren<Text>(true).color = new Color32(255, 255, 255, (byte)(selected ? 255 : 166));
        }

        internal void Show(LegacyPlayerCareer state, LegacyPlayerCareer.TrainingShop merchant)
        {
            career = state;
            shop = merchant;
            close.GetComponentInChildren<Text>(true).text = Localize("关闭", "Close");
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            StartDialogue(shop.greeting, ShowChoices);
        }

        internal bool IsOpen => root.gameObject.activeInHierarchy;

        internal void Hide() => root.gameObject.SetActive(false);

        internal bool TryClose()
        {
            if (!root.gameObject.activeSelf)
                return false;
            Hide();
            return true;
        }

        private void StartDialogue(string[] text, Action next)
        {
            lines = text;
            afterDialogue = next;
            line = 0;
            arrow.SetActive(true);
            options.parent.gameObject.SetActive(false);
            title.text = shop.MerchantName;
            forward.gameObject.SetActive(true);
            ShowDialogueLine();
        }

        private void ShowDialogueLine()
        {
            if (line == lines.Length)
                afterDialogue();
            else
                copy.text = career.Substitute(shop.DialogueLine(lines, line++));
        }

        private void ShowChoices()
        {
            forward.gameObject.SetActive(false);
            arrow.SetActive(false);
            options.parent.gameObject.SetActive(true);
            Highlight(accept, false);
            Highlight(decline, false);
            accept.GetComponentInChildren<Text>().text = Localize(shop.choices[0], "Show me");
            decline.GetComponentInChildren<Text>().text = Localize(shop.choices[1], "No thanks");
            LayoutRebuilder.ForceRebuildLayoutImmediate(options);
        }

        private void VisitShop()
        {
            if (!career.CanTradeForTraining(shop))
                StartDialogue(shop.refused, Hide);
            else
                StartDialogue(shop.approved, OpenStock);
        }

        private void OpenStock()
        {
            if (shop.goods.All(item => career.IsTrainingOfferSold(item.id)))
            {
                copy.text = Localize("这个月的计划你都拿到了，呵呵……", "You've got all my plans for this month. Heh heh…");
                afterDialogue = Hide;
                return;
            }
            Hide();
            openShop(career, shop);
        }
    }
}
