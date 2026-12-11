using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningTrainingView
    {
        private static readonly Color PanelColor = new(0.10f, 0.15f, 0.22f);
        private static readonly Color ListColor = new(0.075f, 0.115f, 0.18f);
        private static readonly Color NormalRow = new(0.18f, 0.27f, 0.37f);
        private static readonly Color SelectedRow = new(0.22f, 0.45f, 0.51f);
        private readonly RectTransform root;
        private readonly Action changed;
        private readonly Button[] memberRows = new Button[8];
        private readonly Button[] planRows = new Button[7];
        private readonly Button previousMember, nextMember, previousPlan, nextPlan, guide, start, stop;
        private readonly Text memberTitle, memberStats, planTitle, planDetails, progress, restriction;
        private readonly Image trainingIcon;
        private readonly Vector2 planTitleOffset;
        private LegacyOpeningLeague league;
        private DateTime day;
        private Member[] members;
        private int memberIndex, planIndex, memberPage, planPage;
        private int coachIndex;
        internal bool IsOpen => root.gameObject.activeInHierarchy;

        internal LegacyOpeningTrainingView(Transform parent, Font font, Action changed, Action close, Action openResearch = null)
        {
            this.changed = changed;
            root = Rect("Club Training", parent, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = new Color(0.025f, 0.04f, 0.07f, 0.89f);
            var panel = ColorPanel("Training Panel", root, PanelColor, 0.09f, 0.11f, 0.91f, 0.9f);
            Text Heading(string name, RectTransform container, string caption, float left, float right) =>
                Label(name, container, font, caption, 24, new Vector2(left, 0.9f), new Vector2(right, 0.98f), TextAnchor.MiddleLeft);
            Heading("Training Heading", panel, "专项训练", 0.03f, 0.67f);
            if (openResearch != null)
                AddButton("Open MOBA Skill Research", panel, font, "技巧研发", new Vector2(0.69f, 0.915f),
                    new Vector2(0.85f, 0.97f), () => openResearch());
            AddButton("Close Club Training", panel, font, "返回", new Vector2(0.87f, 0.915f), new Vector2(0.97f, 0.97f), () => close());

            var roster = ColorPanel("Training Member List", panel, ListColor, 0.03f, 0.06f, 0.27f, 0.88f);
            var programs = ColorPanel("Training Plan List", panel, ListColor, 0.29f, 0.06f, 0.6f, 0.88f);
            var details = ColorPanel("Training Details", panel, ListColor, 0.62f, 0.06f, 0.97f, 0.88f);
            Heading("Training Members Heading", roster, "选手", 0.06f, 0.94f);
            Heading("Training Plans Heading", programs, "训练计划", 0.06f, 0.94f);
            for (int i = 0; i < memberRows.Length; i++)
            {
                int row = i;
                float top = 0.88f - i * 0.095f;
                memberRows[i] = AddButton($"Training Member {i}", roster, font, "", new Vector2(0.05f, top - 0.079f),
                    new Vector2(0.95f, top), () =>
                    {
                        memberIndex = memberPage * memberRows.Length + row;
                        Refresh();
                    });
            }
            for (int i = 0; i < planRows.Length; i++)
            {
                int row = i;
                float top = 0.88f - i * 0.107f;
                planRows[i] = AddButton($"Training Plan {i}", programs, font, "", new Vector2(0.05f, top - 0.089f),
                    new Vector2(0.95f, top), () =>
                    {
                        planIndex = planPage * planRows.Length + row;
                        Refresh();
                    });
            }
            Button Page(string name, RectTransform target, bool next, Action action) =>
                AddButton(name, target, font, next ? "下一页" : "上一页", new Vector2(next ? 0.52f : 0.05f, 0.03f),
                    new Vector2(next ? 0.95f : 0.48f, 0.105f), () => action());
            previousMember = Page("Previous Training Members", roster, false, () => { memberPage--; Refresh(); });
            nextMember = Page("Next Training Members", roster, true, () => { memberPage++; Refresh(); });
            previousPlan = Page("Previous Training Plans", programs, false, () => { planPage--; Refresh(); });
            nextPlan = Page("Next Training Plans", programs, true, () => { planPage++; Refresh(); });

            Text Line(string name, int size, float bottom, float top) =>
                Label(name, details, font, "", size, new Vector2(0.055f, bottom), new Vector2(0.945f, top), TextAnchor.MiddleLeft);
            memberTitle = Line("Training Member Name", 26, 0.86f, 0.97f);
            memberStats = Line("Training Member Resources", 19, 0.71f, 0.85f);
            planTitle = Line("Selected Training Plan", 22, 0.61f, 0.7f);
            planTitleOffset = planTitle.rectTransform.offsetMax;
            trainingIcon = LegacyOpeningCareerMenu.Instantiate(
                "UI/Club/player_training_icon", details, "Active Training Plan Icon", font).GetComponent<Image>();
            var iconRect = trainingIcon.rectTransform;
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(0.945f, 0.655f);
            iconRect.pivot = new Vector2(1, 0.5f);
            iconRect.anchoredPosition = Vector2.zero;
            planDetails = Line("Selected Training Costs", 19, 0.45f, 0.60f);
            progress = Line("Active Training Progress", 18, 0.35f, 0.43f);
            restriction = Line("Training Restriction", 18, 0.14f, 0.25f);
            guide = AddButton("Toggle Training Coach", details, font, "", new Vector2(0.055f, 0.26f),
                new Vector2(0.945f, 0.34f), SelectNextCoach);
            start = AddButton("Start Player Training", details, font, "开始训练", new Vector2(0.055f, 0.035f),
                new Vector2(0.945f, 0.125f), Start);
            stop = AddButton("Stop Player Training", details, font, "停止训练", new Vector2(0.055f, 0.035f),
                new Vector2(0.945f, 0.125f), Stop);
            Close();
        }

        internal void Show(LegacyOpeningLeague state, DateTime currentDay)
        {
            league = state;
            day = currentDay.Date;
            memberIndex = planIndex = memberPage = planPage = 0;
            coachIndex = 0;
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            Refresh();
        }

        internal void Close() => root.gameObject.SetActive(false);

        private void Refresh()
        {
            members = league.AllPlayerMembers.ToArray();
            var plans = league.Training.PlansOn(day);
            var coach = SelectedCoach();
            var member = members[memberIndex];
            var active = league.Training.GetActive(member.Id);
            var selected = plans[planIndex];
            var displayed = active?.Definition ?? selected;
            for (int index = 0; index < memberRows.Length; index++)
            {
                int entry = memberPage * memberRows.Length + index;
                bool visible = entry < members.Length;
                var row = memberRows[index];
                row.gameObject.SetActive(visible);
                if (!visible)
                    continue;
                var current = members[entry];
                string name = Name(current);
                if (league.Training.GetActive(current.Id) != null)
                    name += " · 训练中";
                SetRow(row, name, entry == memberIndex);
            }
            for (int index = 0; index < planRows.Length; index++)
            {
                int entry = planPage * planRows.Length + index;
                bool visible = entry < plans.Count;
                var row = planRows[index];
                row.gameObject.SetActive(visible);
                if (!visible)
                    continue;
                var plan = plans[entry];
                SetRow(row, FormattableString.Invariant(
                    $"{LegacyOpeningCoachView.TrainingPlanName(plan)}\n{plan.Days} 天  ·  {plan.ExperienceCost} 经验"), entry == planIndex);
            }
            previousMember.interactable = memberPage > 0;
            nextMember.interactable = (memberPage + 1) * memberRows.Length < members.Length;
            previousPlan.interactable = planPage > 0;
            nextPlan.interactable = (planPage + 1) * planRows.Length < plans.Count;
            memberTitle.text = Name(member);
            memberStats.text = FormattableString.Invariant(
                $"体力  {member.Draft.Endurance}/{member.Draft.Growth.Endurance}\n经验  {member.Experience:0.##}/{member.Draft.Growth.ExperienceMax}");
            var health = league.Injuries.GetHealth(member.Id);
            if (health.InjuryId != 0)
                memberStats.text += FormattableString.Invariant($"\n{health.InjuryName}  ·  训练效率 {health.TrainingFactor:P0}");
            planTitle.text = LegacyOpeningCoachView.TrainingPlanName(displayed);
            trainingIcon.sprite = active == null ? null : LegacyOpeningPlayerCardArt.TrainingIcon(displayed.Icon);
            bool showTrainingIcon = trainingIcon.sprite != null;
            trainingIcon.gameObject.SetActive(showTrainingIcon);
            planTitle.rectTransform.offsetMax = showTrainingIcon
                ? planTitleOffset - new Vector2(trainingIcon.rectTransform.sizeDelta.x + 6, 0)
                : planTitleOffset;
            string positions = string.Join(" / ", displayed.Positions.Select(LegacyOpeningCoachView.TrainingPositionName));
            planDetails.text = FormattableString.Invariant(
                $"{displayed.Days} 天  ·  {displayed.EnduranceCost} 体力  ·  {displayed.ExperienceCost} 经验\n{positions}  ·  {displayed.MinAge}–{displayed.MaxAge} 岁");
            progress.text = active == null ? "" : FormattableString.Invariant(
                $"{LegacyTitleGameSettings.FormatShortDate(active.Started)}–{LegacyTitleGameSettings.FormatShortDate(active.EndsOn)}  ·  {(active.WithCoach ? league.TrainingCoach(active.CoachId)?.Name : "自主训练")}");
            string reason = active != null ? "" : league.Training.StartBlockWithCoach(member.Id, selected.Id, coach?.Id ?? 0, day);
            restriction.text = reason;
            guide.gameObject.SetActive(active == null);
            guide.interactable = league.CoachesOn(day).Any();
            guide.GetComponentInChildren<Text>().text = coach != null
                ? $"教练指导 · {coach.Name}"
                : "选择教练指导";
            start.gameObject.SetActive(active == null);
            start.interactable = active == null && reason.Length == 0;
            stop.gameObject.SetActive(active != null);
        }

        private LegacyOpeningStaff SelectedCoach() =>
            league.CoachesOn(day).Select(appointment => appointment.Staff).Prepend(null).ElementAtOrDefault(coachIndex);

        private void SelectNextCoach()
        {
            coachIndex = (coachIndex + 1) % (league.CoachesOn(day).Count() + 1);
            Refresh();
        }

        private void Start()
        {
            if (league.Training.TryStartWithCoach(members[memberIndex].Id, league.Training.PlansOn(day)[planIndex].Id,
                SelectedCoach()?.Id ?? 0, day))
                changed();
            Refresh();
        }

        private void Stop()
        {
            if (league.Training.TryStop(members[memberIndex].Id, day))
                changed();
            Refresh();
        }

        private static string Name(Member member) => string.IsNullOrWhiteSpace(member.Draft.PlayerIdentity.Nickname)
            ? member.Draft.PlayerIdentity.Name : member.Draft.PlayerIdentity.Nickname;

        private static void SetRow(Button row, string caption, bool selected)
        {
            row.image.color = selected ? SelectedRow : NormalRow;
            row.GetComponentInChildren<Text>().text = caption;
        }

        private static RectTransform ColorPanel(string name, Transform target, Color color, float left, float bottom,
            float right, float top)
        {
            var panel = Rect(name, target, new Vector2(left, bottom), new Vector2(right, top));
            panel.gameObject.AddComponent<Image>().color = color;
            return panel;
        }
    }
}
