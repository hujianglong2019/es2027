using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        // Mail types 100, 101 and 102 share the original Content_Finance body.
        private ScrollRect CreateFinanceMailScroll(RectTransform paper, string contentName, bool monthly = false)
        {
            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image));
            var rect = (RectTransform)viewport.transform;
            rect.SetParent(paper, false);
            FitBody(rect);
            viewport.GetComponent<Image>().color = Color.clear;

            var content = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/mail_content_finance_risk",
                rect, contentName, sender.font).transform;
            if (monthly)
            {
                // Keep all seven pay lines and the total together. Longer copy can still scroll.
                content.GetComponent<VerticalLayoutGroup>().spacing = 12;
                content.Find("information").GetComponent<LayoutElement>().minHeight = 48;
                content.Find("Items/item").GetComponent<LayoutElement>().preferredHeight = 46;
            }
            var scroll = paper.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = rect;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 24;
            return scroll;
        }

        private static void RefreshFinanceMailTitle(ScrollRect scroll) =>
            scroll.content.Find("title/Text").GetComponent<Text>().text =
                LegacyTitleGameSettings.Localize("财政结算", "Finance report");

        private static void ResetFinanceMailScroll(ScrollRect scroll)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1f;
        }

        private Button CreateFinanceMailConfirmation(RectTransform paper, string buttonName, UnityAction confirm)
        {
            var footer = LoadSponsorPart("SponsorMailControls", paper);
            footer.anchorMin = Vector2.zero;
            footer.anchorMax = Vector2.right;
            footer.sizeDelta = new Vector2(0, 50);
            footer.anchoredPosition = new Vector2(0, -50.5f);
            var button = footer.GetComponentInChildren<Button>();
            button.name = buttonName;
            button.onClick.AddListener(confirm);
            return button;
        }

        private static void SetFinanceMailConfirmation(Button button, bool pending)
        {
            button.interactable = pending;
            button.transform.GetChild(0).GetComponent<Text>().text = pending
                ? LegacyTitleGameSettings.Localize("确认", "Confirm") : LegacyTitleGameSettings.Localize("已确认", "Confirmed");
            button.transform.GetChild(1).gameObject.SetActive(pending);
        }

        private static Text SetFinanceLine(Transform line, string name)
        {
            line.Find("title").GetComponent<Text>().text = name;
            return line.Find("value").GetComponent<Text>();
        }

        internal static void SetFinanceAmount(Text target, long value)
        {
            target.text = Money(value);
            target.color = value > 0 ? new Color32(166, 240, 101, 255) : new Color32(253, 110, 110, 255);
        }
    }
}
