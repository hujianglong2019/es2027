using System;
using UnityEngine;
using UnityEngine.UI;
using Layout = ESportsClub.Club.LegacyOpeningSocialPanel;
using MarketProfile = ESportsClub.Club.LegacyOpeningFreeMarketView;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningContractMarketView
    {
        // A purchase plans a slot. A renewal can change today's lineup without
        // changing the contract. Keep the same cards but separate the actions.
        private RectTransform OpenLineupSheet(bool planning, Action cancel)
        {
            offerControls.interactable = offerControls.blocksRaycasts = false;
            offerControls.alpha = 0;
            swaps.SetAsLastSibling();
            swaps.gameObject.SetActive(true);
            var sheet = MarketProfile.ComparisonShell("Contract Lineup Sheet", swaps, root, font);
            sheet.sizeDelta = new Vector2(1095, 795);
            sheet.localScale = panel.localScale;
            sheet.Find("TabsBg").gameObject.SetActive(false);
            sheet.Find("Title/Text").GetComponent<Text>().text = planning
                ? Localize("预选首发位置", "Plan lineup") : Localize("调整当前阵容", "Adjust lineup");
            LegacyOpeningCareerMenu.Bind(sheet, "Btn_Close", "Dismiss Contract Lineup", cancel.Invoke);
            var card = MarketProfile.LineupCard(sheet, league, date, member.Draft, planning, PositionLabel);
            Layout.Place(card.transform, 32, 74, 265, 128);
            card.transform.localScale = Vector3.one * .88f;
            var role = PositionLabel(member.Draft.Positions[0]);
            var player = member.Draft.PlayerIdentity.Nickname;
            Label("Contract Lineup Player", sheet, Localize($"{player} · 主位置 {role}",
                $"{player} · Primary role: {role}"), 25, .268f, .835f, .791f, .911f);
            Label("Contract Lineup Help", sheet, planning
                ? Localize("确认转会时才扣费并调整阵容。", "Payment and lineup changes happen on confirmation.")
                : Localize("点队员可比较，点右侧安排直接换人。合同不变。",
                    "Select a player to compare or a move to swap now. Contracts stay unchanged."),
                19, .268f, .752f, .791f, .837f).color = new Color32(177, 198, 217, 255);
            LineupAction(sheet, planning ? "Cancel Transfer Plan" : "Adjust Renewed Lineup",
                Localize("取消", "Cancel"), cancel, 888, 101, 173, 54);
            return sheet;
        }

        private void CloseLineupSheet()
        {
            if (!swaps.gameObject.activeSelf) return;
            swaps.gameObject.SetActive(false);
            Clear(swaps);
            offerControls.alpha = 1;
            offerControls.interactable = offerControls.blocksRaycasts = true;
        }

        private Button LineupAction(RectTransform sheet, string key, string caption, Action click,
            float x, float y, float width, float height)
        {
            var button = MarketProfile.FilterAction(sheet, font, "btnReset", key, 0, 1, click);
            Layout.Place(button.transform, x, y, width, height);
            var title = button.GetComponentInChildren<Text>(true);
            title.text = caption;
            title.horizontalOverflow = HorizontalWrapMode.Wrap;
            title.verticalOverflow = VerticalWrapMode.Truncate;
            title.resizeTextMinSize = 12;
            title.resizeTextMaxSize = 19;
            return button;
        }

        private void AddLineupRow(RectTransform sheet, string key, Member other, int currentSlot, int index,
            int count, string caption, bool enabled, Action apply, Action compare = null)
        {
            // Four other starters plus up to five reserves fit without hiding the last option.
            float spacing = Mathf.Min(98, 555f / count);
            float y = 212 + index * spacing;
            float scale = Mathf.Min(compare == null ? .94f : .8f, (spacing - 5) / 70);
            float height = Mathf.Min(64, spacing - 6);
            string lane = currentSlot < 0 ? Localize("替补", "Bench") : StartingRole(currentSlot);
            var row = MarketProfile.LineupRow(sheet, "Lineup Candidate " + index, league, date, other, currentSlot, lane, PositionLabel);
            Layout.Place(row.transform, 32, y + (height - 70 * scale) / 2, 662, 70);
            row.transform.localScale = Vector3.one * scale;
            row.BindProfile(() => (compare ?? apply)());
            row.gameObject.SetActive(true);

            float left = compare == null ? 664 : 573;
            var button = LineupAction(sheet, key, caption, apply, left, y, (compare == null ? 1061 : 925) - left, height);
            button.interactable = enabled;
            if (compare == null) return;
            var review = LineupButton(font, "Compare " + key, sheet, Localize("比较", "Compare"),
                compare, 0, 0, 1, 1);
            Layout.Place(review.transform, 938, y, 123, height);
        }

        private void FitLineupSheet(RectTransform sheet)
        {
            foreach (var label in sheet.GetComponentsInChildren<Text>(true))
                label.font = font;
            MarketProfile.FitLabels(sheet);
        }
    }
}
