using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    // UIFinanceExpense and UIFinanceExpenseCredit share the same title, columns and balance bar.
    internal static class LegacyOpeningExpenseDialog
    {
        internal static void Show(Transform pane, bool credits = false)
        {
            // Credit dialogs contain two sibling "bg" objects. Use the panel that owns the controls.
            var overlay = pane.parent.gameObject;
            var heading = pane.Find("title").GetComponent<Text>();
            heading.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 800);
            FitLine(heading, 22, 28);

            // Multiple original backgrounds share the name "bg". Resolve their labels by component.
            foreach (var caption in pane.GetComponentsInChildren<Text>(true))
            {
                if (caption.name != "detail" && caption.name != "total") continue;
                caption.text = caption.name == "detail" ? Localize("详情", "Details") : Localize("总计", "Total");
                caption.verticalOverflow = VerticalWrapMode.Overflow;
            }
            var current = pane.Find("current/text").GetComponent<Text>();
            current.text = credits ? Localize("当前信用币", "Credits") : Localize("当前资金", "Balance");
            FitLine(current, 17, 24);
            overlay.transform.SetAsLastSibling();
            overlay.SetActive(true);
            LegacyOpeningModalBackdrop.Show(overlay.transform, .49f);
        }

        internal static void FitLine(Text text, int minimum, int maximum)
        {
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = minimum;
            text.resizeTextMaxSize = maximum;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
        }
    }
}
