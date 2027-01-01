using System;
using UnityEngine;
using UnityEngine.UI;
using Layout = ESportsClub.Club.LegacyOpeningSocialPanel;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningFreeMarketView
    {
        // Contract management and free signings use the same original roster art.
        internal static LegacyRosterCard LineupCard(Transform sheet, LegacyOpeningLeague league, DateTime date,
            LegacyStarterRoster.Starter draft, bool planning, Func<string, string> positionName)
        {
            var template = Resources.Load<GameObject>("UI/Club/team_init").transform.Find("Player/Players/Player");
            var incoming = UnityEngine.Object.Instantiate(template.GetComponent<LegacyRosterCard>(), sheet, false);
            incoming.name = "Incoming Reserve Card";
            incoming.Show(draft, date, league.RatingMagnification, positionName);
            LegacyOpeningRoleTags.Bind(incoming.transform.Find("Position/Position"), draft.Positions, positionName, profile: true);
            // Signing terms can be opened for an unscouted prospect.
            if (planning) incoming.transform.Find("Overall").gameObject.SetActive(false);
            incoming.SelectionButton.gameObject.SetActive(false);
            incoming.gameObject.SetActive(true);
            return incoming;
        }

        internal static LegacyOpeningMobaTacticsRow LineupRow(Transform sheet, string name,
            LegacyOpeningLeague league, DateTime date, Member outgoing, int slot, string lane,
            Func<string, string> positionName)
        {
            bool fps = league.GameType == LegacyOpeningConfig.Game.FPS;
            var rowTemplate = Resources.Load<GameObject>("UI/Club/moba_tactics").transform.Find("Player/Item")
                .GetComponent<LegacyOpeningMobaTacticsRow>();
            var row = UnityEngine.Object.Instantiate(rowTemplate, sheet, false);
            row.name = name;
            row.Change.gameObject.SetActive(false);
            row.Show(outgoing.Draft, date, league.RatingMagnification, lane, positionName,
                slot >= 0 && RoleWarning(outgoing.Draft, slot, fps).Length != 0, league.TeamMoraleAdjustment(outgoing.Id));
            // The MOBA tag wraps "Entry Fragger" behind the endurance bar. Keep the
            // original badge stack and let secondary roles fan out on hover.
            var tags = row.transform.Find("person/Position");
            foreach (RectTransform badge in tags)
            {
                badge.sizeDelta = new Vector2(112, 23);
                badge.anchoredPosition += Vector2.right * 14;
                badge.Find("Text").GetComponent<Text>().verticalOverflow = VerticalWrapMode.Truncate;
            }
            ((RectTransform)row.transform.Find("person/overall")).anchoredPosition += Vector2.right * 26;
            LegacyOpeningRoleTags.Bind(tags, outgoing.Draft.Positions, positionName, profile: true);
            var mood = league.GetPlayerCardEmotion(outgoing.Id);
            row.transform.Find("person/Emotion").GetComponent<Image>().sprite =
                LegacyOpeningPlayerCardArt.EmotionIcon(mood.Mood, mood.Discontent, mood.Angry);
            return row;
        }

        // The offer and receipt share the same picker. Only the receipt can change the live lineup.
        private void ShowSlots(LegacyStarterRoster.Starter draft, Member reserve, Action<int, Member> selectSlot)
        {
            bool planning = reserve == null;
            CloseSlots();
            chooseSlot = selectSlot;
            marketControls.interactable = false;
            var sheet = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/business_publicity_shell",
                slotPicker, "Original Reserve Lineup", font).transform;
            sheet.anchoredPosition = Vector2.zero;
            sheet.sizeDelta = new Vector2(1095, 795);
            sheet.localScale = shell.localScale;
            sheet.Find("TabsBg").gameObject.SetActive(false);
            sheet.Find("Time").gameObject.SetActive(false);
            sheet.Find("Title/Text").GetComponent<Text>().text = planning
                ? Localize("预选首发位置", "Plan lineup") : Localize("调整首发", "Change lineup");
            bool Active() => chooseSlot == selectSlot && slotComparison == null && sheet != null && sheet.gameObject.activeInHierarchy;
            void Cancel()
            {
                if (Active()) CloseSlots();
            }
            LegacyOpeningCareerMenu.Bind(sheet, "Btn_Close", "Dismiss Reserve Slot", Cancel);
            string PositionName(string role) => InvestigationRole(league, role);
            string name = draft.PlayerIdentity.Nickname;
            var incoming = LineupCard(sheet, league, date, draft, planning, PositionName);
            Layout.Place(incoming.transform, 32, 78, 265, 128);
            string preferred = Role(draft);
            var title = Label("Reserve Slot Heading", sheet, Localize($"为 {name} 选择首发位置 · 主位置 {preferred}",
                $"Start {name} · Primary role: {preferred}"), 24, .306f, .824f, .959f, .899f);
            title.supportRichText = false;
            Label("Reserve Slot Hint", sheet, planning ? PlacementHint() :
                Localize("点位置直接换人，或先比较双方资料与胜场奖金。",
                    "Select a role to swap now, or compare profiles and win bonuses first."),
                19, .306f, .734f, .967f, .823f).color = Muted;

            bool fps = league.GameType == LegacyOpeningConfig.Game.FPS;
            for (int i = 0; i < league.PlayerTeam.Members.Count; i++)
            {
                int slot = i;
                var outgoing = league.PlayerTeam.Members[slot];
                float y = 238 + slot * 91;
                bool preferredSlot = slot == RoleIndex(draft);
                void ApplySlot()
                {
                    if (!Active()) return;
                    CloseSlots();
                    selectSlot(slot, outgoing);
                }
                void CompareSlot()
                {
                    if (!Active() || planning) return;
                    string caption = ReserveComparison(reserve, outgoing, slot);
                    slotComparison = LegacyOpeningContractMarketView.OpenComparison(root, slotControls, font,
                        league, date, reserve, outgoing, caption, league.SalaryOn(reserve, date) > 0,
                        CloseSlotComparison, ApplySlot);
                }
                var row = LineupRow(sheet, "Current Starter " + slot, league, date, outgoing, slot, SlotLabel(slot), PositionName);
                Layout.Place(row.transform, 32, y, 662, 70);
                row.BindProfile(() =>
                {
                    if (planning) ApplySlot();
                    else CompareSlot();
                });
                row.gameObject.SetActive(true);
                string text = SlotLabel(slot) + (preferredSlot ? Localize(" · 推荐", " · Recommended") : RoleWarning(draft, slot, fps));
                var button = FilterAction(sheet, font, preferredSlot ? "btnSearch" : "btnReset",
                    (planning ? "Plan Free Agent Slot " : "Replace Starter ") + slot, 0, 1, ApplySlot);
                Layout.Place(button.transform, 716, y + 9, planning ? 346 : 207, 52);
                button.GetComponentInChildren<Text>(true).text = text;
                if (!planning)
                {
                    var compare = LegacyOpeningContractMarketView.LineupButton(font, "Compare Reserve Slot " + slot,
                        sheet, Localize("比较", "Compare"), CompareSlot, 0, 0, 1, 1);
                    Layout.Place(compare.transform, 938, y + 9, 124, 52);
                }
            }
            if (planning)
            {
                var bench = FilterAction(sheet, font, "btnReset", "Plan Free Agent Bench", 0, 1, () =>
                {
                    if (!Active()) return;
                    CloseSlots();
                    selectSlot(-1, null);
                });
                Layout.Place(bench.transform, 548, 721, 246, 45);
                bench.GetComponentInChildren<Text>(true).text = Localize("加入替补", "Join the bench");
            }
            var cancel = FilterAction(sheet, font, "btnReset", "Cancel Reserve Slot", 0, 1, Cancel);
            Layout.Place(cancel.transform, 816, 721, 246, 45);
            cancel.GetComponentInChildren<Text>(true).text = Localize("取消", "Cancel");
            foreach (var label in sheet.GetComponentsInChildren<Text>(true))
                label.font = font;
            FitLabels(sheet);
            slotPicker.SetAsLastSibling();
            slotPicker.gameObject.SetActive(true);
        }
    }
}
