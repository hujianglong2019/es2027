using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using Activity = ESportsClub.Club.LegacyOpeningCoachOptions.TeamActivity;
using Emotion = ESportsClub.Club.LegacyOpeningTeamRelations.EmotionState;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningTeamRelationsView
    {
        private enum Page { Relations, Arrange, Active }

        private static readonly Color PanelColor = new(0.10f, 0.15f, 0.22f);
        private static readonly Color ListColor = new(0.075f, 0.115f, 0.18f);
        private static readonly Color Resting = new(0.18f, 0.27f, 0.37f);
        private static readonly Color Selected = new(0.16f, 0.43f, 0.47f);
        private static readonly Color Muted = new(0.72f, 0.81f, 0.88f);
        private static readonly string[] RelationNames = { "恶劣", "冷漠", "普通", "友好", "亲密" };
        private static readonly string[] MoraleNames = { "低落", "较差", "普通", "良好", "高昂" };

        private readonly RectTransform root, panel, relationsPage, activePage;
        private readonly LegacyOpeningTeamBuildingView planner;
        private readonly Button relationsTab, arrangeTab, activeTab;
        private readonly Font font;
        private readonly Button[] rosterRows = new Button[LegacyOpeningRecruitment.RosterLimit];
        private readonly Text[] relationRows = new Text[LegacyOpeningRecruitment.RosterLimit - 1];
        private readonly Text[] activeRows = new Text[LegacyOpeningRecruitment.RosterLimit];
        private readonly Text date, relationTitle, relationStatus, activeSummary;

        private LegacyOpeningLeague league;
        private LegacyOpeningTeamRelations model;
        private Member[] roster;
        private DateTime day;
        private Page page;
        private int focusedMember;

        internal bool IsOpen => root.gameObject.activeInHierarchy;

        private readonly LegacyOpeningSalaryEmotionView salaryEmotion;
        private readonly Action<int> openSalary;

        internal LegacyOpeningTeamRelationsView(Transform parent, Font font, Action changed, Action close)
            : this(parent, font, changed, close, null) { }

        internal LegacyOpeningTeamRelationsView(Transform parent, Font font, Action changed, Action close, Action<int> openSalary)
        {
            this.openSalary = openSalary;
            this.font = font;
            root = Panel("Team Relations", parent, new Color(0.025f, 0.04f, 0.07f, 0.89f), 0, 0, 1, 1);
            panel = Panel("Team Relations Panel", root, PanelColor, 0.065f, 0.09f, 0.935f, 0.91f);
            Line("Team Relations Heading", panel, "队内关系", 26, 0.03f, 0.91f, 0.33f, 0.99f);
            date = Line("Team Relations Date", panel, "", 17, 0.34f, 0.91f, 0.67f, 0.98f);
            date.color = Muted;
            AddButton("Close Team Relations", panel, font, "返回", new Vector2(0.865f, 0.92f), new Vector2(0.97f, 0.975f), () => close());
            relationsTab = Tab("Show Team Relations", panel, "选手关系", 0.03f, Page.Relations);
            arrangeTab = Tab("Show Team Activities", panel, "安排团建", 0.21f, Page.Arrange);
            activeTab = Tab("Show Active Team Activities", panel, "进行中的团建", 0.39f, Page.Active);

            relationsPage = Rect("Team Relation Roster", panel, new Vector2(0.03f, 0.055f), new Vector2(0.97f, 0.82f));
            var rosterPanel = Panel("Team Relation Members", relationsPage, ListColor, 0, 0, 0.30f, 1);
            Head("Relationship Roster Heading", rosterPanel, "阵容");
            for (int index = 0; index < rosterRows.Length; index++)
            {
                int row = index;
                rosterRows[index] = RowButton($"Team Relation Member {index}", rosterPanel, index, 0.887f, 0.080f, () =>
                {
                    focusedMember = roster[row].Id;
                    Refresh();
                });
            }

            var relationshipPanel = Panel("Team Relation Details", relationsPage, ListColor, 0.32f, 0, 1, 1);
            relationTitle = Line("Selected Relation Member", relationshipPanel, "", 25, 0.05f, 0.88f, 0.95f, 0.98f);
            relationStatus = Line("Selected Relation Status", relationshipPanel, "", 19, 0.05f, 0.79f, 0.95f, 0.88f);
            relationStatus.color = Muted;
            Line("Relationship List Heading", relationshipPanel, "队友对该选手的关系", 17, 0.05f, 0.707f, 0.95f, 0.78f);
            for (int index = 0; index < relationRows.Length; index++)
            {
                float top = 0.705f - index * 0.071f;
                relationRows[index] = Line($"Team Relation Pair {index}", relationshipPanel, "", 19, 0.05f, top - 0.068f, 0.95f, top);
            }

            if (openSalary != null)
                salaryEmotion = new LegacyOpeningSalaryEmotionView(relationshipPanel, font, openSalary);

            planner = new LegacyOpeningTeamBuildingView(root, font, () =>
            {
                changed();
                SwitchPage(Page.Active);
            }, () => SwitchPage(Page.Relations));

            activePage = Panel("Active Team Activities", panel, ListColor, 0.03f, 0.055f, 0.97f, 0.82f);
            activeSummary = Line("Active Team Activity Summary", activePage, "", 22, 0.035f, 0.875f, 0.965f, 0.975f);
            for (int index = 0; index < activeRows.Length; index++)
            {
                float top = 0.865f - index * 0.083f;
                activeRows[index] = Line($"Active Team Activity {index}", activePage, "", 20, 0.035f, top - 0.074f, 0.965f, top);
            }
            Close();
        }

        internal void Show(LegacyOpeningLeague state, DateTime currentDay)
        {
            league = state;
            model = state.TeamRelations;
            day = currentDay.Date;
            focusedMember = 0;
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            SwitchPage(Page.Relations);
        }

        internal void Close() => root.gameObject.SetActive(false);

        private void SwitchPage(Page next)
        {
            page = next;
            Refresh();
        }

        private void Refresh()
        {
            roster = league.AllPlayerMembers.ToArray();
            date.text = FormattableString.Invariant($"{LegacyTitleGameSettings.FormatDate(day)}");
            SetRow(relationsTab, "选手关系", page == Page.Relations);
            SetRow(arrangeTab, "安排团建", page == Page.Arrange);
            int activeCount = model.ActivePlans.Count;
            string current = activeCount == 0 ? "进行中的团建" : $"进行中的团建（{activeCount}）";
            SetRow(activeTab, current, page == Page.Active);
            relationsPage.gameObject.SetActive(page == Page.Relations);
            panel.gameObject.SetActive(page != Page.Arrange);
            if (page != Page.Arrange)
                planner.Hide();
            activePage.gameObject.SetActive(page == Page.Active);
            switch (page)
            {
                case Page.Relations: RefreshRelations(); break;
                case Page.Arrange: planner.Show(model, roster, day); break;
                case Page.Active: RefreshActive(); break;
            }
        }

        private void RefreshRelations()
        {
            var focused = roster.FirstOrDefault(member => member.Id == focusedMember) ?? roster.First();
            focusedMember = focused.Id;
            for (int index = 0; index < rosterRows.Length; index++)
            {
                var row = rosterRows[index];
                bool visible = index < roster.Length;
                row.gameObject.SetActive(visible);
                if (visible)
                {
                    Member member = roster[index];
                    string role = index < LegacyOpeningMobaTactics.StarterCount ? "首发" : "替补";
                    SetRow(row, $"{Name(member)} · {role}", member.Id == focusedMember);
                }
            }

            relationTitle.text = Name(focused);
            int morale = (int)model.GetMoraleState(focusedMember);
            string emotion = model.GetEmotion(focusedMember) switch
            {
                Emotion.Excited => "兴奋", Emotion.Calm => "平静", Emotion.Low => "低落", Emotion.Sad => "悲伤", _ => "—"
            };
            string concern = model.HasWaitingEmotion(focusedMember) ? "  ·  观望中" :
                model.HasDiscontent(focusedMember) ? "  ·  存在不满" : "";
            string busy = model.IsBusy(focusedMember) ? "  ·  团建中" : "";
            relationStatus.text = FormattableString.Invariant(
                $"士气 {MoraleNames[morale + 2]}（{model.GetMorale(focusedMember):0.##}）  ·  情绪 {emotion}{concern}{busy}");
            salaryEmotion?.Show(model, focusedMember);
            bool showSalary = openSalary != null && model.SalaryConcernOn(focusedMember).Active;
            var teammates = roster.Where(member => member.Id != focusedMember).ToArray();
            for (int index = 0; index < relationRows.Length; index++)
            {
                var row = relationRows[index];
                row.gameObject.SetActive(index < teammates.Length);
                if (index < teammates.Length)
                {
                    var rect = row.rectTransform;
                    float step = showSalary ? 0.053f : 0.071f;
                    float top = 0.705f - index * step;
                    rect.anchorMin = new Vector2(rect.anchorMin.x, top - step + 0.003f);
                    rect.anchorMax = new Vector2(rect.anchorMax.x, top);
                    var teammate = teammates[index];
                    row.text = $"{Name(teammate)}   ·   {RelationName((int)model.GetRelation(teammate.Id, focusedMember))}";
                }
            }
        }

        internal void RefreshSalaryDialogue()
        {
            if (IsOpen && page == Page.Relations)
                RefreshRelations();
        }

        private void RefreshActive()
        {
            var plans = model.ActivePlans;
            activeSummary.text = plans.Count == 0 ? "暂无进行中的团建" : $"进行中的团建 · {plans.Count} 项";
            for (int index = 0; index < activeRows.Length; index++)
            {
                var row = activeRows[index];
                row.gameObject.SetActive(index < plans.Count);
                if (index >= plans.Count)
                    continue;
                var plan = plans[index];
                string organizer = MemberName(plan.MemberIds.First());
                string guests = string.Join("、", plan.MemberIds.Skip(1).Select(MemberName));
                string group = guests.Length > 0 ? "  ·  参与者 " + guests : "";
                row.text = FormattableString.Invariant(
                    $"{ActivityName(plan.Activity)}  ·  {LegacyTitleGameSettings.FormatShortDate(plan.Started)}–{LegacyTitleGameSettings.FormatShortDate(plan.EndsOn)}  ·  剩余 {Math.Max(0, (plan.EndsOn - day).Days)} 天\n组织者 {organizer}{group}");
            }
        }

        private string MemberName(int id) => Name(roster.FirstOrDefault(member => member.Id == id), id);

        private static string Name(Member member, int fallback = 0)
        {
            if (member == null)
                return $"选手 {fallback}";
            var identity = member.Draft.PlayerIdentity;
            if (!string.IsNullOrWhiteSpace(identity.Nickname))
                return identity.Nickname;
            return !string.IsNullOrWhiteSpace(identity.Name) ? identity.Name : $"选手 {member.Id}";
        }

        private static string RelationName(int relation) => RelationNames[relation + 2];

        private static string ActivityName(Activity activity) => LegacyOpeningCoachView.TeamActivityLabel(activity.NameKey);

        private Text Head(string name, Transform parent, string caption) =>
            Line(name, parent, caption, 22, 0.05f, 0.89f, 0.95f, 0.99f);

        private Text Line(string name, Transform parent, string caption, int size, float left, float bottom, float right, float top) =>
            Label(name, parent, font, caption, size, new Vector2(left, bottom), new Vector2(right, top), TextAnchor.MiddleLeft);

        private Button Tab(string name, Transform parent, string caption, float left, Page target) =>
            AddButton(name, parent, font, caption, new Vector2(left, 0.837f), new Vector2(left + 0.165f, 0.902f),
                () => SwitchPage(target));

        private Button RowButton(string name, Transform parent, int index, float start, float step, UnityEngine.Events.UnityAction action)
        {
            float top = start - step * index;
            return AddButton(name, parent, font, "", new Vector2(0.05f, top - step + 0.009f), new Vector2(0.95f, top), action);
        }

        private static void SetRow(Button button, string text, bool marked)
        {
            button.GetComponentInChildren<Text>().text = text;
            button.image.color = marked ? Selected : Resting;
        }

        private static RectTransform Panel(string name, Transform parent, Color color, float left, float bottom, float right, float top)
        {
            var panel = Rect(name, parent, new Vector2(left, bottom), new Vector2(right, top));
            panel.gameObject.AddComponent<Image>().color = color;
            return panel;
        }
    }
}
