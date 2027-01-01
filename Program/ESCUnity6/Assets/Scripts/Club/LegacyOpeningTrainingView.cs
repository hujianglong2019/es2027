using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningTrainingView
    {
        private readonly RectTransform comparisonHint;
        private readonly RectTransform comparisonTabs;
        private readonly Button comparison;
        private readonly Transform[] comparisonHeads = new Transform[8];
        private readonly Image historyIcon;
        private readonly Text[] historyColumns = new Text[4];
        private readonly (RectTransform Row, Text Name, Text Before, Text Delta, Text After, Text Detail,
            RectTransform Fill)[] historyRows = new (RectTransform, Text, Text, Text, Text, Text, RectTransform)[5];
        private readonly RectTransform root;
        private readonly Action changed;
        private readonly Action refreshCaptions;
        private readonly Button[] memberRows = new Button[8];
        private readonly Button[] planRows = new Button[7];
        private readonly Image[] planIcons;
        private readonly Button[] pageNumbers = new Button[5];
        private int firstPage, displayedPage;
        private readonly Button locatePlan;
        private readonly Button inspectPlayer;
        private RectTransform playerPicker;
        private LegacyOpeningMobaPickSelector trainingHeroes;
        private Action showPlayers;
        private readonly Text plansHeading;
        private readonly Button previousMember, nextMember, previousPlan, nextPlan, guide, start, stop, reports, research;
        private readonly Text memberTitle, memberStats, planTitle, planDetails, progress, restriction;
        private readonly Image trainingIcon;
        private readonly Vector2 planTitleOffset;
        private LegacyOpeningLeague league;
        private DateTime day;
        private Member[] members;
        private int memberIndex, planIndex, memberPage, planPage;
        private int coachIndex, historyIndex, period;
        private readonly RectTransform trends;
        private readonly Button changes, leaveChanges;
        private readonly Button[] periods = new Button[3];
        private readonly Text trendDates, trendHeader;
        private readonly (Text Name, Text Start, Text Change, Text Current, RectTransform Fill)[] trendRows =
            new (Text, Text, Text, Text, RectTransform)[5];
        private readonly Button compareCoaches;
        private RectTransform coachPicker;
        private readonly CanvasGroup trainingControls;
        private readonly RectTransform history, programs, details;
        private readonly Button recent, older, newer, reuse, back, confirmStop, cancelStop;
        private readonly Text historyTitle, historyDates, historyRoom, historyGrowth, historyStatus;
        internal LegacyOpeningTraining.Completion SelectedLetter { get; private set; }
        internal bool IsOpen => root.gameObject.activeInHierarchy;
        internal RectTransform TutorialPlans => rosterScroll.viewport;
        internal RectTransform TutorialCosts => members.Length == 0 ? rosterScroll.viewport : trainingRows[0];
        internal RectTransform TutorialReports => (RectTransform)actionBar;

        internal LegacyOpeningTrainingView(Transform parent, Font font, Action changed, Action close,
            Action openReports, Action openResearch, LegacyOpeningMobaDraftBoard assets,
            Action<Member, bool, bool> contract, Action<int> emotion)
        {
            this.changed = changed;
            root = Rect("Club Training", parent, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = Color.clear;
            LegacyOpeningHomeView.FitPageBackdrop(root.GetComponent<Image>());
            var panel = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/business_publicity_shell",
                root, "Training Panel", font).transform;
            trainingControls = panel.gameObject.AddComponent<CanvasGroup>();
            panel.Find("Time").gameObject.SetActive(false);
            LegacyOpeningCareerMenu.Bind(panel, "Btn_Close", "Close Club Training", () => close());
            comparisonTabs = (RectTransform)panel.Find("TabsBg");
            comparisonTabs.Find("1 (4)").gameObject.SetActive(false);
            LegacyOpeningCareerMenu.Bind(comparisonTabs, "1 (0)", "Return to Training Overview", ShowOriginal);
            comparison = LegacyOpeningCareerMenu.Bind(comparisonTabs, "1 (1)", "Show Training Comparison", () => ShowHistory(false));
            changes = LegacyOpeningCareerMenu.Bind(comparisonTabs, "1 (2)", "Training Ability Changes",
                () => { period = 0; ShowHistory(false, showChanges: true); });
            recent = LegacyOpeningCareerMenu.Bind(comparisonTabs, "1 (3)", "Recent Training Results", () => ShowHistory(true));

            var page = Resources.Load<GameObject>("UI/Club/training_main").transform.Find("TrainingBase");
            var item = page.Find("Scroll View/Viewport/Content/Item");
            RectTransform Column(string name, float left, float right)
            {
                var rect = Rect(name, panel, new Vector2(left, .027f), new Vector2(right, .923f));
                var paper = page.Find("Report").GetComponent<Image>();
                var image = rect.gameObject.AddComponent<Image>();
                image.sprite = paper.sprite;
                image.type = paper.type;
                image.color = paper.color;
                image.raycastTarget = false;
                return rect;
            }
            Text Heading(string name, RectTransform container, string caption, float left, float right) =>
                Label(name, container, font, caption, 22, new Vector2(left, 0.9f), new Vector2(right, 0.98f), TextAnchor.MiddleLeft);
            var roster = Column("Training Member List", .02f, .292f);
            programs = Column("Training Plan List", .305f, .605f);
            details = Column("Training Details", .618f, .98f);
            reports = TrainingAction("Open Training Reports", roster, font, "", new Vector2(.035f, .016f),
                new Vector2(.59f, .075f), () => openReports());
            research = TrainingAction("Open MOBA Skill Research", roster, font, "技巧研发", new Vector2(.615f, .016f),
                new Vector2(.965f, .075f), () => openResearch(), false);
            Heading("Training Members Heading", roster, "选手", 0.06f, 0.42f);
            compareCoaches = TrainingAction("Compare Training Coaches", roster, font, "", new Vector2(.43f, .9f),
                new Vector2(.95f, .98f), OpenCoachPicker, false);
            plansHeading = Heading("Training Plans Heading", programs, "训练计划", 0.06f, 0.94f);
            locatePlan = TrainingAction("Locate Training Plan", programs, font, "", new Vector2(.53f, .9f),
                new Vector2(.95f, .98f), () => { planPage = displayedPage; Refresh(); }, false);
            var activities = Resources.Load<GameObject>("UI/Club/training_plan").transform
                .Find("Scroll View/Viewport/Content/Activities/Title");
            Button Choice(string name, Transform parent, Vector2 min, Vector2 max, Action click)
            {
                var rect = (RectTransform)UnityEngine.Object.Instantiate(activities.Find("Navigation/1"), parent, false);
                rect.anchorMin = min;
                rect.anchorMax = max;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                var label = CopyText(rect, "Text", "");
                label.font = font;
                label.fontSize = label.resizeTextMaxSize = 18;
                label.raycastTarget = false;
                var button = BindAction(rect, name, click);
                button.image.sprite = null;
                return button;
            }
            for (int i = 0; i < memberRows.Length; i++)
            {
                int row = i;
                float top = .891f - i * .089f;
                var button = memberRows[i] = Choice($"Training Member {i}", roster,
                    new Vector2(.035f, top - .082f), new Vector2(.965f, top), () =>
                    {
                        memberIndex = memberPage * memberRows.Length + row;
                        historyIndex = 0;
                        Refresh();
                    });
                var label = button.GetComponentInChildren<Text>();
                label.alignment = TextAnchor.MiddleLeft;
                label.rectTransform.anchorMin = new Vector2(.235f, 0);
                label.rectTransform.anchorMax = new Vector2(.985f, 1);
                var head = (RectTransform)UnityEngine.Object.Instantiate(item.Find("Player/person/Head"), button.transform, false);
                comparisonHeads[i] = head;
                head.anchorMin = head.anchorMax = new Vector2(.112f, .5f);
                head.anchoredPosition = Vector2.zero;
                head.localScale = Vector3.one * .68f;
                head.gameObject.SetActive(true);
                foreach (var graphic in head.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
            }
            planIcons = new Image[planRows.Length];
            for (int i = 0; i < planRows.Length; i++)
            {
                int row = i;
                float top = 0.88f - i * 0.107f;
                var button = planRows[i] = Choice($"Training Plan {i}", programs, new Vector2(0.05f, top - 0.089f),
                    new Vector2(0.95f, top), () =>
                    {
                        planIndex = planPage * planRows.Length + row;
                        Refresh();
                    });
                var label = button.GetComponentInChildren<Text>();
                label.rectTransform.anchorMin = new Vector2(.19f, 0);
                label.rectTransform.anchorMax = new Vector2(.985f, 1);
                label.alignment = TextAnchor.MiddleLeft;
                label.supportRichText = true;
                var icon = planIcons[i] = UnityEngine.Object.Instantiate(
                    activities.Find("TrainingPlan1/Bg/Icon").GetComponent<Image>(), button.transform, false);
                icon.name = "Icon";
                icon.rectTransform.anchorMin = new Vector2(.018f, .09f);
                icon.rectTransform.anchorMax = new Vector2(.17f, .91f);
                icon.rectTransform.offsetMin = icon.rectTransform.offsetMax = Vector2.zero;
                icon.preserveAspect = true;
                icon.raycastTarget = false;
            }
            Button Page(string name, RectTransform target, bool next, Action action) =>
                TrainingAction(name, target, font, next ? "下一页" : "上一页", new Vector2(next ? 0.52f : 0.05f, .094f),
                    new Vector2(next ? 0.95f : 0.48f, .158f), () => action(), false);
            previousMember = Page("Previous Training Members", roster, false, () => { memberPage--; Refresh(); });
            nextMember = Page("Next Training Members", roster, true, () => { memberPage++; Refresh(); });
            Button Arrow(string name, float left, int step)
            {
                var rect = (RectTransform)UnityEngine.Object.Instantiate(
                    activities.Find(step < 0 ? "BtnLeft" : "BtnRight"), programs, false);
                rect.anchorMin = new Vector2(left, .03f);
                rect.anchorMax = new Vector2(left + .12f, .105f);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                // The planner's full-card hit area would cover the rows above compact pagination.
                rect.Find("Image").gameObject.SetActive(false);
                var arrow = rect.Find("Image (1)").GetComponent<Image>();
                arrow.rectTransform.sizeDelta = new Vector2(20, 40);
                arrow.preserveAspect = true;
                arrow.raycastTarget = false;
                return BindAction(rect, name, () => { planPage += step; Refresh(); });
            }
            previousPlan = Arrow("Previous Training Plans", .05f, -1);
            nextPlan = Arrow("Next Training Plans", .83f, 1);
            for (int i = 0; i < pageNumbers.Length; i++)
            {
                int slot = i;
                float left = .18f + i * .13f;
                pageNumbers[i] = Choice($"Training Page {i}", programs, new Vector2(left, .03f),
                    new Vector2(left + .12f, .105f), () => { planPage = firstPage + slot; Refresh(); });
            }

            Text Line(string name, int size, float bottom, float top) =>
                Label(name, details, font, "", size, new Vector2(0.055f, bottom), new Vector2(0.945f, top), TextAnchor.MiddleLeft);
            memberTitle = Line("Training Member Name", 26, 0.86f, 0.97f);
            memberTitle.rectTransform.anchorMax = new Vector2(.60f, .97f);
            inspectPlayer = TrainingAction("Compare Training Players", details, font, "", new Vector2(.615f, .875f),
                new Vector2(.945f, .965f), OpenPlayers, false);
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
            guide = TrainingAction("Toggle Training Coach", details, font, "", new Vector2(0.055f, 0.26f),
                new Vector2(0.945f, 0.34f), SelectNextCoach);
            start = TrainingAction("Start Player Training", details, font, "开始训练", new Vector2(0.055f, 0.035f),
                new Vector2(0.945f, 0.125f), Start);
            stop = TrainingAction("Stop Player Training", details, font, "停止训练", new Vector2(0.055f, 0.035f),
                new Vector2(0.945f, 0.125f), RequestStop, false);
            confirmStop = TrainingAction("Confirm Stop Training", details, font, "", new Vector2(0.055f, 0.035f),
                new Vector2(0.485f, 0.125f), Stop);
            cancelStop = TrainingAction("Keep Training", details, font, "", new Vector2(0.515f, 0.035f),
                new Vector2(0.945f, 0.125f), Refresh, false);

            history = Column("Training History", .305f, .98f);
            Text HistoryLine(string name, int size, float bottom, float top) =>
                Label(name, history, font, "", size, new Vector2(0.045f, bottom), new Vector2(0.955f, top), TextAnchor.MiddleLeft);
            historyIcon = LegacyOpeningCareerMenu.Instantiate("UI/Club/player_training_icon", history,
                "Completed Training Plan Icon", font).GetComponent<Image>();
            historyIcon.rectTransform.anchorMin = historyIcon.rectTransform.anchorMax = new Vector2(.89f, .915f);
            historyIcon.rectTransform.pivot = new Vector2(.5f, .5f);
            historyIcon.rectTransform.sizeDelta = Vector2.one * 72;
            historyIcon.rectTransform.anchoredPosition = Vector2.zero;
            historyIcon.raycastTarget = false;
            historyTitle = HistoryLine("Training History Title", 24, .912f, .982f);
            historyTitle.rectTransform.anchorMax = new Vector2(.804f, .982f);
            historyDates = HistoryLine("Training History Dates", 19, .849f, .911f);
            historyDates.rectTransform.anchorMax = new Vector2(.804f, .911f);
            historyRoom = HistoryLine("Training History Room", 18, .786f, .85f);
            historyGrowth = HistoryLine("Training History Growth", 18, .719f, .785f);
            historyGrowth.alignment = TextAnchor.MiddleCenter;
            historyStatus = HistoryLine("Training History Status", 18, .12f, .226f);
            float[] columnEdges = { .04f, .398f, .534f, .689f, .956f };
            for (int i = 0; i < historyColumns.Length; i++)
                historyColumns[i] = Label($"Training Result Column {i}", history, font, "", 18,
                    new Vector2(columnEdges[i], .718f), new Vector2(columnEdges[i + 1], .779f),
                    i == 0 || i == 3 ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter);
            var trainingChange = Resources.Load<GameObject>("UI/Club/training_change");
            for (int i = 0; i < historyRows.Length; i++)
            {
                var row = (RectTransform)UnityEngine.Object.Instantiate(trainingChange, history, false).transform;
                row.name = $"Completed Training Ability {i}";
                row.anchorMin = row.anchorMax = new Vector2(.27f, .657f - .096f * i);
                row.anchoredPosition = Vector2.zero;
                foreach (var label in row.GetComponentsInChildren<Text>(true))
                {
                    label.font = font;
                    SetValue(label, "");
                    label.raycastTarget = false;
                }
                var after = Label($"Training Final {i}", row, font, "", 21, new Vector2(1.14f, 0), new Vector2(1.39f, .58f));
                var impact = Label($"Training Effects {i}", row, font, "", 17, new Vector2(1.45f, 0),
                    new Vector2(2.012f, 1), TextAnchor.MiddleLeft);
                historyRows[i] = (row, row.Find("name").GetComponent<Text>(), row.Find("Slider/num").GetComponent<Text>(),
                    row.Find("Slider/add").GetComponent<Text>(), after, impact, (RectTransform)row.Find("Slider/Slider (1)"));
            }
            Button HistoryButton(string name, float left, float right, UnityEngine.Events.UnityAction click) =>
                TrainingAction(name, history, font, "", new Vector2(left, .036f), new Vector2(right, .104f), click,
                    name == "Select Previous Training Plan");
            older = HistoryButton("Older Training Result", 0.04f, 0.22f, () => { historyIndex++; Refresh(); });
            newer = HistoryButton("Newer Training Result", 0.24f, 0.42f, () => { historyIndex--; Refresh(); });
            reuse = HistoryButton("Select Previous Training Plan", 0.44f, 0.74f, SelectPreviousPlan);
            back = HistoryButton("Return To Training Plans", 0.76f, 0.96f, () => ShowHistory(false));
            trends = Column("Training Trends", .305f, .98f);
            for (int i = 0; i < periods.Length; i++)
            {
                int choice = i;
                periods[i] = Choice($"Training Period {i}", trends, new Vector2(.04f + i * .23f, .88f),
                    new Vector2(.25f + i * .23f, .96f), () => { period = choice; Refresh(); });
            }
            leaveChanges = TrainingAction("Return From Training Changes", trends, font, "", new Vector2(.73f, .88f),
                new Vector2(.96f, .96f), () => ShowHistory(false), false);
            trendDates = Label("Training Period Dates", trends, font, "", 22, new Vector2(.03f, .77f), new Vector2(.97f, .86f));
            trendHeader = Label("Training Period Columns", trends, font, "", 19, new Vector2(.03f, .69f), new Vector2(.97f, .77f));
            for (int i = 0; i < trendRows.Length; i++)
            {
                var row = (RectTransform)UnityEngine.Object.Instantiate(trainingChange, trends, false).transform;
                row.name = $"Training Ability Row {i}";
                row.anchorMin = row.anchorMax = new Vector2(.5f, .62f - i * .13f);
                row.anchoredPosition = new Vector2(-60f, 0f);
                row.gameObject.SetActive(true);
                foreach (var label in row.GetComponentsInChildren<Text>(true))
                {
                    label.font = font;
                    label.resizeTextForBestFit = true;
                    label.resizeTextMinSize = 12;
                    label.resizeTextMaxSize = label.fontSize;
                }
                var current = Label($"Training Current {i}", row, font, "", 20,
                    new Vector2(1.03f, 0f), new Vector2(1.35f, 1f));
                trendRows[i] = (row.Find("name").GetComponent<Text>(), row.Find("Slider/num").GetComponent<Text>(),
                    row.Find("Slider/add").GetComponent<Text>(), current, (RectTransform)row.Find("Slider/Slider (1)"));
            }
            comparisonHint = LegacyOpeningTrainingHint.Create(root, font, "Training Comparison Hint");
            refreshCaptions = BindCaptions(root.gameObject);
            CreateOriginal(font, close, openResearch, openReports, assets, contract, emotion);
            Close();
        }

        internal void Show(LegacyOpeningLeague state, DateTime currentDay)
        {
            ClosePlayers();
            CloseCoachPicker();
            league = state;
            day = currentDay.Date;
            memberIndex = memberPage = planPage = 0;
            planIndex = -1;
            coachIndex = 0;
            refreshCaptions();
            bool isFps = league.GameType == LegacyOpeningConfig.Game.FPS;
            research.name = isFps ? "Open FPS Map Research" : "Open MOBA Skill Research";
            research.GetComponentInChildren<Text>(true).text = isFps
                ? LegacyTitleGameSettings.Localize("地图理解研发", "Map research")
                : LegacyTitleGameSettings.Localize("技巧研发", "Skill research");
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            ShowOriginal();
        }

        internal void FocusPlayer(int memberId)
        {
            int index = Array.FindIndex(members, member => member.Id == memberId);
            if (index < 0)
                return;
            memberIndex = index;
            memberPage = index / memberRows.Length;
            historyIndex = 0;
            if (original.gameObject.activeSelf)
                SelectTrainee(index, true);
            else
                Refresh();
        }

        internal void Close()
        {
            ClosePlayers();
            CloseCoachPicker();
            pausedForResearch = false;
            coachSidebar?.Close();
            sidebar.ClosePool();
            root.gameObject.SetActive(false);
        }

        private static Color32 ChangeColor(float delta) => delta > 0 ? new Color32(166, 240, 101, 255) :
            delta < 0 ? new Color32(253, 110, 110, 255) : new Color32(224, 229, 238, 255);

        private void SetComparisonAbility(Text label, string name, int index)
        {
            label.text = name;
            label.raycastTarget = true;
            if (!label.TryGetComponent<LegacyOpeningTrainingHint>(out var hint))
                hint = label.gameObject.AddComponent<LegacyOpeningTrainingHint>();
            hint.Bind(comparisonHint, league.GameType == LegacyOpeningConfig.Game.FPS, index);
        }

        private void RefreshChanges(Member member)
        {
            SetRow(periods[0], Localize("周（周五起）", "Week (Fri)"), period == 0);
            SetRow(periods[1], Localize("月", "Month"), period == 1);
            SetRow(periods[2], Localize("年", "Year"), period == 2);
            leaveChanges.GetComponentInChildren<Text>().text = Localize("返回计划", "Back to plans");
            var baseline = league.Training.BenchmarkFor(member, period);
            trendDates.text = $"{Name(member)}    {new DateTime(baseline.ticks):yyyy-MM-dd} → {day:yyyy-MM-dd}";
            trendHeader.text = Localize("基准能力　 /　 净变化（含训练外影响）　 /　 当前能力",
                "Baseline   /   Net change (all sources)   /   Current");
            var names = AbilityNames(league);
            for (int i = 0; i < trendRows.Length; i++)
            {
                var row = trendRows[i];
                float before = baseline.values[i], current = member.Draft.Abilities[i];
                float delta = current - before;
                SetComparisonAbility(row.Name, names[i], i);
                row.Start.text = before.ToString("0.00");
                row.Fill.sizeDelta = new Vector2(245.6f * Mathf.Clamp01(before / 100f), row.Fill.sizeDelta.y);
                row.Change.text = delta.ToString("+0.00;-0.00;0.00");
                row.Change.color = ChangeColor(delta);
                row.Current.text = current.ToString("0.00");
            }
        }

        private void ShowHistory(bool visible, int index = 0, bool showChanges = false)
        {
            historyIndex = index;
            history.gameObject.SetActive(visible);
            trends.gameObject.SetActive(showChanges);
            programs.gameObject.SetActive(!visible && !showChanges);
            details.gameObject.SetActive(!visible && !showChanges);
            Refresh();
        }

        internal void ShowResult(int memberId, DateTime completed)
        {
            int index = Array.FindIndex(members, item => item.Id == memberId);
            if (index < 0)
                return;
            memberIndex = index;
            memberPage = index / memberRows.Length;
            int page = Array.FindIndex(league.Training.RecentResults(memberId, day).ToArray(), item => item.Day == completed);
            if (page >= 0)
                Compare(true, page);
            else
                SelectTrainee(index, true);
        }

        private void SelectPreviousPlan()
        {
            var member = members.ElementAtOrDefault(memberIndex);
            if (member == null || league.Training.GetActive(member.Id) != null)
                return;
            var report = league.Training.RecentResults(member.Id, day).ElementAtOrDefault(historyIndex);
            if (report == null)
                return;
            int id = report.Completions.Single(result => result.MemberId == member.Id).PlanId;
            int index = Array.FindIndex(league.Training.PlansOn(day).ToArray(), plan => plan.Id == id);
            if (index < 0)
                return;
            planIndex = index;
            planPage = index / planRows.Length;
            coachIndex = 0;
            ShowHistory(false);
        }

        private void RefreshHistory(Member member)
        {
            var results = league.Training.RecentResults(member.Id, day).ToArray();
            historyIndex = Math.Clamp(historyIndex, 0, Math.Max(0, results.Length - 1));
            older.interactable = historyIndex + 1 < results.Length;
            newer.interactable = historyIndex > 0;
            older.GetComponentInChildren<Text>().text = Localize("较早", "Older");
            newer.GetComponentInChildren<Text>().text = Localize("较新", "Newer");
            back.GetComponentInChildren<Text>().text = Localize("返回计划", "Back to plans");
            reuse.GetComponentInChildren<Text>().text = Localize("选用此计划", "Select this plan");
            reuse.interactable = false;
            historyTitle.text = Name(member);
            historyDates.text = historyRoom.text = historyStatus.text = "";
            historyIcon.gameObject.SetActive(false);
            historyGrowth.gameObject.SetActive(results.Length == 0);
            foreach (var column in historyColumns)
                column.gameObject.SetActive(results.Length != 0);
            foreach (var line in historyRows)
                line.Row.gameObject.SetActive(results.Length > 0);
            if (results.Length == 0)
            {
                historyGrowth.text = Localize("最近没有结业记录。", "No recent training results.");
                return;
            }

            var report = results[historyIndex];
            var result = report.Completions.Single(item => item.MemberId == member.Id);
            if (!report.HistoryOnly)
            {
                SelectedLetter = result;
                reports.GetComponentInChildren<Text>().text = report.IsAcknowledged
                    ? Localize("查看原信", "View report") : Localize("原信待确认", "Pending report");
            }
            historyTitle.text = ResultTitle(league, result);
            historyDates.text = $"{FormatDate(result.Started)} → {FormatDate(report.Day)}    ·    {historyIndex + 1} / {results.Length}";
            int level = league.Construction.LevelOn(LegacyOpeningFacilityCatalog.TrainingRoom, report.Day);
            historyRoom.text = Localize($"结业时训练房 {level} 级", $"Training room Lv. {level} at completion") + "  ·  " +
                (report.Day.Day == 15 ? Localize("净变化截至当日年龄衰退前", "Net change before that day's aging") :
                    Localize("净变化已包含所列各项", "Net change includes the effects shown"));
            var course = league.Training.FindPlanOn(result.PlanId, result.Started, beforeDismissal: true);
            historyIcon.sprite = course == null ? null : LegacyOpeningPlayerCardArt.TrainingIcon(course.Icon);
            historyIcon.gameObject.SetActive(historyIcon.sprite != null);
            historyColumns[0].text = Localize("能力 · 训练前", "Ability · Before");
            historyColumns[1].text = Localize("净变化", "Net change");
            historyColumns[2].text = Localize("训练后", "After");
            historyColumns[3].text = Localize("已计入的影响", "Included effects");
            var labels = AbilityNames(league);
            for (int i = 0; i < historyRows.Length; i++)
            {
                var row = historyRows[i];
                float before = result.Before[i], after = result.After[i];
                float delta = after - before;
                SetComparisonAbility(row.Name, labels[i], i);
                row.Before.text = FormattableString.Invariant($"{before:0.00}");
                row.After.text = FormattableString.Invariant($"{after:0.00}");
                row.Delta.text = FormattableString.Invariant($"{delta:+0.00;-0.00;0.00}");
                row.Delta.color = ChangeColor(delta);
                row.Fill.sizeDelta = new Vector2(245.6f * Mathf.Clamp01(before / 100f), row.Fill.sizeDelta.y);
                var effects = TrainingEffects(result, i, "\n");
                row.Detail.text = effects.Length > 0 ? effects : "—";
            }
            bool active = league.Training.GetActive(member.Id) != null;
            bool available = league.Training.FindPlanOn(result.PlanId, day) != null;
            reuse.interactable = !active && available;
            historyStatus.text = active ? Localize("已有训练进行中。", "Already training.") :
                !available ? Localize("当前无法使用此计划。", "This plan is no longer available.") :
                Localize("选用后默认为自主训练，开始训练时才扣除体力和经验。",
                    "Solo training is preselected. Stamina and XP are spent only when you start training.");
        }

        internal static string ResultTitle(LegacyOpeningLeague league, LegacyOpeningTraining.Completion result)
        {
            var plan = league.Training.FindPlanOn(result.PlanId, result.Started, beforeDismissal: true);
            string planName = plan == null ? Localize($"训练计划 {result.PlanId}", $"Training plan {result.PlanId}") :
                LegacyOpeningCoachView.TrainingPlanName(plan);
            return $"{result.MemberName}  ·  {planName}";
        }

        internal static IReadOnlyList<string> AbilityNames(LegacyOpeningLeague state) =>
            state.GameType == LegacyOpeningConfig.Game.FPS
                ? LegacyOpeningPlayerAbility.FpsLabels : LegacyOpeningCoachView.TrainingAbilityNames;

        private static string TrainingEffects(LegacyOpeningTraining.Completion completion, int index, string separator)
        {
            float bonus = completion.FacilityBonus[index];
            string text = bonus == 0 ? "" : FormattableString.Invariant(
                $"{Localize("训练房", "Training room")} {bonus:+0.00;-0.00;0.00}");
            if (index < completion.AgingReduction.Count && completion.AgingReduction[index] > 0f)
            {
                if (text.Length > 0) text += separator;
                text += FormattableString.Invariant($"{Localize("年龄衰退", "Aging")} −{completion.AgingReduction[index]:0.00}");
            }
            return text;
        }

        internal static string FormatGrowth(LegacyOpeningLeague league, LegacyOpeningTraining.Completion completion, bool showNet)
        {
            var names = AbilityNames(league);
            return string.Join("\n", names.Select((name, index) =>
            {
                string net = FormattableString.Invariant($"{name}    {completion.Before[index]:0.00} → {completion.After[index]:0.00}");
                if (showNet)
                    net += FormattableString.Invariant($"  ({completion.After[index] - completion.Before[index]:+0.00;-0.00;0.00})");
                string effects = TrainingEffects(completion, index, "  ·  ");
                if (effects.Length > 0)
                    net += "  ·  " + effects;
                return net;
            }));
        }

        private void Refresh()
        {
            confirmStop.gameObject.SetActive(false);
            cancelStop.gameObject.SetActive(false);
            members = league.AllPlayerMembers.ToArray();
            var plans = league.Training.PlansOn(day);
            var coach = SelectedCoach();
            var member = members.ElementAtOrDefault(memberIndex);
            var active = member == null ? null : league.Training.GetActive(member.Id);
            var selected = plans.ElementAtOrDefault(planIndex);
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
                LegacyOpeningFpsTacticManagerView.BindPortrait(comparisonHeads[index], current);
                string name = Name(current);
                if (league.Training.GetActive(current.Id) != null)
                    name += Localize(" · 训练中", " · Training");
                SetRow(row, name, entry == memberIndex);
            }
            previousMember.interactable = memberPage > 0;
            nextMember.interactable = (memberPage + 1) * memberRows.Length < members.Length;
            CopyText(trainingControls.transform, "Title/Text", Localize("训练", "Training"), false);
            CopyText(comparisonTabs, "Return to Training Overview/Text", Localize("基础训练", "Basic training"));
            CopyText(comparison.transform, "Text", Localize("计划对比", "Compare plans"));
            CopyText(recent.transform, "Text", Localize("近期结果", "Recent results"));
            comparison.interactable = history.gameObject.activeSelf || trends.gameObject.activeSelf;
            AlignBusinessTab(comparisonTabs, history.gameObject.activeSelf ? recent.name :
                trends.gameObject.activeSelf ? changes.name : comparison.name);
            SelectedLetter = null;
            reports.GetComponentInChildren<Text>().text = Localize("队务邮箱", "Team mail");
            recent.interactable = member != null && !history.gameObject.activeSelf;
            compareCoaches.GetComponentInChildren<Text>(true).text = Localize("比较教练", "Compare coaches");
            CopyText(changes.transform, "Text", Localize("能力变化", "Ability changes"));
            changes.interactable = member != null && !trends.gameObject.activeSelf;
            compareCoaches.interactable = recent.interactable && changes.interactable && active == null && league.CoachesOn(day).Any();
            if (trends.gameObject.activeSelf && member != null)
            {
                RefreshChanges(member);
                return;
            }
            if (history.gameObject.activeSelf && member != null)
            {
                RefreshHistory(member);
                return;
            }
            int pages = (plans.Count + planRows.Length - 1) / planRows.Length;
            planPage = Mathf.Clamp(planPage, 0, Mathf.Max(0, pages - 1));
            int displayedIndex = active == null ? planIndex : Array.FindIndex(plans.ToArray(), plan => plan.Id == displayed.Id);
            displayedPage = displayedIndex < 0 ? -1 : displayedIndex / planRows.Length;
            bool away = displayedPage >= 0 && displayedPage != planPage;
            locatePlan.gameObject.SetActive(away);
            plansHeading.rectTransform.anchorMax = new Vector2(away ? .51f : .94f, .98f);
            if (away)
                locatePlan.GetComponentInChildren<Text>().text = Localize($"定位计划 · {displayedPage + 1}",
                    $"Find plan · {displayedPage + 1}");
            firstPage = Mathf.Clamp(planPage - pageNumbers.Length / 2, 0, Mathf.Max(0, pages - pageNumbers.Length));
            for (int i = 0; i < pageNumbers.Length; i++)
            {
                int page = firstPage + i;
                var button = pageNumbers[i];
                button.gameObject.SetActive(page < pages);
                if (page >= pages)
                    continue;
                button.interactable = page != planPage;
                SetRow(button, (page + 1).ToString(), page == planPage);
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
                row.interactable = member != null && active == null;
                string staminaCost = Cost(plan.EnduranceCost, Localize("体力", "stamina"),
                    row.interactable && member.Draft.Endurance < plan.EnduranceCost);
                string xpCost = Cost(plan.ExperienceCost, Localize("经验", "XP"),
                    row.interactable && member.Experience < plan.ExperienceCost);
                var icon = planIcons[index];
                icon.sprite = LegacyOpeningPlayerCardArt.TrainingIcon(plan.Icon);
                icon.gameObject.SetActive(icon.sprite != null);
                SetRow(row, $"{LegacyOpeningCoachView.TrainingPlanName(plan)}\n{Duration(plan.Days)} · {staminaCost} · {xpCost}",
                    displayed?.Id == plan.Id);
            }
            previousPlan.interactable = planPage > 0;
            nextPlan.interactable = (planPage + 1) * planRows.Length < plans.Count;
            memberTitle.text = member == null ? Localize("当前没有可安排训练的选手", "No players available") : Name(member);
            inspectPlayer.interactable = member != null;
            inspectPlayer.GetComponentInChildren<Text>(true).text = Localize("选手资料", "Profiles");
            memberStats.text = string.Empty;
            if (member != null)
            {
                memberStats.text = FormattableString.Invariant(
                    $"{Localize("体力", "Stamina")}  {member.Draft.Endurance}/{member.Draft.Growth.Endurance}\n{Localize("经验", "XP")}  {member.Experience:0.##}/{member.Draft.Growth.ExperienceMax}");
                var health = league.Injuries.GetHealth(member.Id);
                if (health.InjuryId != 0)
                    memberStats.text += FormattableString.Invariant($"\n{health.InjuryName}  ·  {Localize("训练效率", "Training")} {health.TrainingFactor:P0}");
            }
            if (displayed == null)
            {
                trainingIcon.gameObject.SetActive(false);
                planTitle.rectTransform.offsetMax = planTitleOffset;
                planTitle.text = Localize("请选择训练计划", "Select a training plan");
                planDetails.text = Localize("开始训练时扣除体力和经验。叹号表示该项不足。",
                    "Starting training costs stamina and XP. An exclamation mark indicates a shortfall.");
                progress.text = "";
            }
            else
            {
                planTitle.text = LegacyOpeningCoachView.TrainingPlanName(displayed);
                trainingIcon.sprite = active == null ? null : LegacyOpeningPlayerCardArt.TrainingIcon(displayed.Icon);
                bool showTrainingIcon = trainingIcon.sprite != null;
                trainingIcon.gameObject.SetActive(showTrainingIcon);
                planTitle.rectTransform.offsetMax = showTrainingIcon
                    ? planTitleOffset - new Vector2(trainingIcon.rectTransform.sizeDelta.x + 6, 0)
                    : planTitleOffset;
                string positions = string.Join(" / ", displayed.Positions.Select(LegacyOpeningCoachView.TrainingPositionName));
                planDetails.text = FormattableString.Invariant(
                    $"{Duration(displayed.Days)}  ·  {displayed.EnduranceCost} {Localize("体力", "stamina")}  ·  {displayed.ExperienceCost} {Localize("经验", "XP")}\n{positions}  ·  {Localize("", "Age ")}{displayed.MinAge}–{displayed.MaxAge}{Localize(" 岁", "")}");
                var names = AbilityNames(league);
                string focus = string.Join(" / ", displayed.MainFocus.OrderBy(id => id).Select(id => names[id - 1]));
                planDetails.text += "\n" + Localize($"重点 · {focus}", $"Focus · {focus}");
                progress.text = active == null ? Localize($"预计结业 {FormatDate(day.AddDays(displayed.Days))}",
                    $"Finishes {FormatDate(day.AddDays(displayed.Days))}") : FormattableString.Invariant(
                    $"{LegacyTitleGameSettings.FormatShortDate(active.Started)}–{LegacyTitleGameSettings.FormatShortDate(active.EndsOn)}  ·  {(active.WithCoach ? league.TrainingCoach(active.CoachId)?.Name : Localize("自主训练", "Solo training"))}");
                if (member != null)
                {
                    int level = league.Construction.ExpectedTrainingRoomLevel(active?.EndsOn ?? day.AddDays(displayed.Days));
                    var effect = league.Construction.GetTrainingEffect(level);
                    progress.text += "\n" + Localize($"预计训练房 {level} 级 · {effect.Chance:0%} 概率追加 {effect.Growth:0%} 的增长",
                        $"Est. room Lv. {level} · {effect.Chance:0%} chance of +{effect.Growth:0%} growth");
                }
                else
                    progress.text = "";
            }
            bool canEnroll = member != null && active == null;
            string reason = canEnroll && selected != null ? league.Training.StartBlockWithCoach(member.Id, selected.Id, coach?.Id ?? 0, day) : "";
            restriction.text = reason;
            if (canEnroll && selected != null && reason.Length == 0)
                restriction.text = RemainingResources(member, selected);
            if (active != null)
            {
                float bonus = league.Training.CoachBonus(member, active.CoachId);
                restriction.text = active.WithCoach ? Localize($"当前指导加成 {bonus:P1}", $"Current coach bonus {bonus:P1}") : "";
            }
            guide.gameObject.SetActive(canEnroll);
            guide.interactable = league.CoachesOn(day).Any();
            if (canEnroll)
            {
                float bonus = league.Training.CoachBonus(member, coach?.Id ?? 0);
                guide.GetComponentInChildren<Text>().text = coach != null
                    ? Localize($"{coach.Name} · 预计加成 {bonus:P1}", $"{coach.Name} · Est. bonus {bonus:P1}")
                    : guide.interactable ? Localize("自主训练 · 选择教练", "Solo training · Choose coach") :
                        Localize("自主训练 · 暂无教练", "Solo training · No coaches available");
            }
            start.gameObject.SetActive(canEnroll);
            start.interactable = canEnroll && selected != null && reason.Length == 0;
            stop.gameObject.SetActive(active != null);
        }

        private LegacyOpeningStaff SelectedCoach() =>
            league.CoachesOn(day).Select(appointment => appointment.Staff).Prepend(null).ElementAtOrDefault(coachIndex);

        private static string Cost(int amount, string unit, bool shortfall) =>
            shortfall ? $"<color=#FFB49A>! {amount} {unit}</color>" : $"{amount} {unit}";

        private static string Duration(int days) => Localize($"{days} 天", days == 1 ? "1 day" : $"{days} days");

        private static string RemainingResources(Member player, LegacyOpeningCoachOptions.TrainingPlan plan)
        {
            int stamina = player.Draft.Endurance - plan.EnduranceCost;
            float xp = player.Experience - plan.ExperienceCost;
            return Localize($"开始后剩余  {stamina} 体力  ·  {xp:0.##} 经验",
                $"After start  ·  {stamina} stamina  ·  {xp:0.##} XP");
        }

        private void ClosePlayers()
        {
            if (playerPicker == null || !playerPicker.gameObject.activeSelf)
                return;
            playerPicker.gameObject.SetActive(false);
            trainingHeroes?.Close();
            trainingControls.interactable = trainingControls.blocksRaycasts = true;
        }

        private void OpenPlayers()
        {
            if (!inspectPlayer.IsInteractable() || !inspectPlayer.isActiveAndEnabled)
                return;
            if (playerPicker == null)
                CreatePlayers();
            trainingControls.interactable = trainingControls.blocksRaycasts = false;
            playerPicker.SetAsLastSibling();
            playerPicker.gameObject.SetActive(true);
            showPlayers();
        }

        private void CreatePlayers()
        {
            var font = memberTitle.font;
            playerPicker = ColorPanel("Training Player Picker", root, new Color(0, 0, 0, .84f), 0, 0, 1, 1);
            var panel = ComparisonPaper("Training Player Quote", playerPicker, .12f, .19f, .49f, .81f);
            var profile = LegacyOpeningFpsTacticManagerView.CreateProfile(playerPicker, out var window);
            window.name = "Training Player Profile";
            var frame = (RectTransform)window.transform;
            frame.anchorMin = frame.anchorMax = new Vector2(.69f, .5f);
            frame.anchoredPosition = Vector2.zero;
            var close = frame.Find("Btn_Close");
            close.SetAsLastSibling();
            close.GetComponent<Button>().onClick.AddListener(ClosePlayers);
            var title = frame.Find("Title/Text").GetComponent<Text>();
            title.supportRichText = false;
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 12;
            title.resizeTextMaxSize = title.fontSize;
            var scroll = profile.GetComponentInParent<ScrollRect>(true);
            var bind = BindCaptions(window);
            int index = 0;
            var more = profile.GetComponentInChildren<LegacyOpeningHeroPool>(true).transform.Find("DetailBtn").GetComponent<Button>();
            more.interactable = true;
            var input = playerPicker.gameObject.AddComponent<CanvasGroup>();
            more.onClick.AddListener(() =>
            {
                if (league.GameType != LegacyOpeningConfig.Game.MOBA || !more.isActiveAndEnabled || !more.IsInteractable())
                    return;
                if (trainingHeroes == null)
                {
                    trainingHeroes = UnityEngine.Object.Instantiate(
                        Resources.Load<LegacyOpeningMobaPickSelector>("UI/Club/moba_pick_preferences"), root, false);
                    trainingHeroes.name = "Training Hero Pool";
                    trainingHeroes.GetComponent<Image>().raycastTarget = true;
                    trainingHeroes.Closed += () => input.interactable = input.blocksRaycasts = true;
                }
                trainingHeroes.transform.SetAsLastSibling();
                trainingHeroes.InspectPool(league, members[index]);
                input.interactable = input.blocksRaycasts = false;
            });
            var counter = Label("Training Profile Index", panel, font, "", 23, new Vector2(.32f, .82f),
                new Vector2(.68f, .95f), TextAnchor.MiddleCenter);
            var summary = Label("Training Profile Quote", panel, font, "", 23, new Vector2(.07f, .27f),
                new Vector2(.93f, .79f), TextAnchor.MiddleCenter);
            summary.supportRichText = false;
            Button previous = null, next = null;
            previous = TrainingAction("Previous Training Player", panel, font, "", new Vector2(.05f, .82f),
                new Vector2(.31f, .95f), () => { if (index > 0) Draw(index - 1); }, false);
            next = TrainingAction("Next Training Player", panel, font, "", new Vector2(.69f, .82f),
                new Vector2(.95f, .95f), () => { if (index + 1 < members.Length) Draw(index + 1); }, false);
            var cancel = TrainingAction("Cancel Training Player", panel, font, "", new Vector2(.05f, .065f),
                new Vector2(.33f, .21f), ClosePlayers, false);
            var apply = TrainingAction("Select Training Player", panel, font, "", new Vector2(.36f, .065f),
                new Vector2(.95f, .21f), () =>
                {
                    if (!playerPicker.gameObject.activeInHierarchy || !input.interactable)
                        return;
                    memberIndex = index;
                    memberPage = index / memberRows.Length;
                    historyIndex = 0;
                    ClosePlayers();
                    Refresh();
                });
            showPlayers = () =>
            {
                window.SetActive(true);
                frame.localScale = Vector3.one * Mathf.Min(playerPicker.rect.width * .36f / frame.rect.width,
                    playerPicker.rect.height * .92f / frame.rect.height);
                bind();
                previous.GetComponentInChildren<Text>(true).text = Localize("上一位", "Previous");
                next.GetComponentInChildren<Text>(true).text = Localize("下一位", "Next");
                cancel.GetComponentInChildren<Text>(true).text = Localize("取消", "Cancel");
                apply.GetComponentInChildren<Text>(true).text = Localize("选定并返回", "Select and return");
                Draw(memberIndex);
            };

            void Draw(int choice)
            {
                index = choice;
                var player = members[index];
                previous.interactable = index > 0;
                next.interactable = index + 1 < members.Length;
                counter.text = $"{index + 1} / {members.Length}";
                title.text = Name(player);
                profile.SetVisible(true);
                profile.SetClubAndLeague(league.PlayerClub, league.GetDomesticLeagueName(league.GetEnrolledLeagueId(day)),
                    league.IdentityEditConfig.Colors);
                profile.Show(player, league, LegacyOpeningCoachView.TrainingPositionName, day);
                scroll.StopMovement();
                scroll.verticalNormalizedPosition = 1f;
                summary.text = Name(player) + "\n" + Localize($"体力 {player.Draft.Endurance} · 经验 {player.Experience:0.##}",
                    $"Stamina {player.Draft.Endurance} · XP {player.Experience:0.##}") + "\n\n";
                var active = league.Training.GetActive(player.Id);
                var plan = active?.Definition ?? league.Training.PlansOn(day).ElementAtOrDefault(planIndex);
                if (plan == null)
                {
                    summary.text += Localize("尚未选择训练计划", "No training plan selected");
                    return;
                }
                summary.text += LegacyOpeningCoachView.TrainingPlanName(plan) + "\n";
                if (active != null)
                {
                    summary.text += Localize($"训练中 · 预计结业 {FormatDate(active.EndsOn)}",
                        $"In training · Finishes {FormatDate(active.EndsOn)}");
                    return;
                }
                string reason = league.Training.StartBlockWithCoach(player.Id, plan.Id, SelectedCoach()?.Id ?? 0, day);
                summary.text += reason.Length > 0 ? reason : RemainingResources(player, plan);
            }
        }

        private void CloseCoachPicker()
        {
            if (coachPicker == null)
                return;
            coachPicker.gameObject.SetActive(false);
            trainingControls.interactable = trainingControls.blocksRaycasts = true;
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(coachPicker.gameObject);
            else
                UnityEngine.Object.DestroyImmediate(coachPicker.gameObject);
            coachPicker = null;
        }

        private void OpenCoachPicker()
        {
            var member = members.ElementAtOrDefault(memberIndex);
            var coaches = league.CoachesOn(day).Select(entry => entry.Staff).ToArray();
            if (coachPicker != null || playerPicker?.gameObject.activeSelf == true || member == null || coaches.Length == 0 ||
                league.Training.GetActive(member.Id) != null)
                return;

            trainingControls.interactable = trainingControls.blocksRaycasts = false;
            var font = memberTitle.font;
            coachPicker = ColorPanel("Training Coach Picker", root, new Color(0, 0, 0, .78f), 0, 0, 1, 1);
            var panel = ComparisonPaper("Training Coach Comparison", coachPicker, .11f, .11f, .89f, .89f);
            int choice = coachIndex;
            int page = Math.Max(0, choice - 1) / 2;
            int impactPage = 0;
            const int perPage = 4;
            Button ActionButton(string id, string title, float x, float y, float width, Action action) =>
                TrainingAction(id, panel, font, title, new Vector2(x, y), new Vector2(x + width, y + .08f),
                    () => action(), id == "Apply Training Coach");
            Text Line(string id, float bottom, float top, int size = 20) =>
                Label(id, panel, font, "", size, new Vector2(.055f, bottom), new Vector2(.945f, top));
            var heading = Line("Training Coach Heading", .89f, .99f, 24);
            var selected = Line("Training Coach Projection", .47f, .57f, 18);
            var impact = Line("Training Coach Impact", .215f, .465f);
            var costs = Line("Training Coach Costs", .135f, .21f, 17);
            Button previous = null, next = null, solo = null, earlier = null, later = null;
            var cards = new RectTransform[2];
            previous = ActionButton("Previous Training Coaches", Localize("上一页", "Previous"), .04f, .58f, .16f,
                () => { page--; Draw(); });
            next = ActionButton("Next Training Coaches", Localize("下一页", "Next"), .8f, .58f, .16f,
                () => { page++; Draw(); });
            solo = ActionButton("Preview Solo Training", "", .32f, .58f, .36f, () => Pick(0));
            earlier = ActionButton("Earlier Trainees", "◀", .025f, .3f, .07f, () => { impactPage--; Draw(); });
            later = ActionButton("Later Trainees", "▶", .905f, .3f, .07f, () => { impactPage++; Draw(); });
            impact.rectTransform.anchorMin = new Vector2(.11f, .215f);
            impact.rectTransform.anchorMax = new Vector2(.89f, .465f);
            ActionButton("Cancel Training Coach", Localize("取消", "Cancel"), .14f, .035f, .31f, CloseCoachPicker);
            ActionButton("Apply Training Coach", Localize("选定并返回", "Select and return"), .55f, .035f, .31f, () =>
            {
                coachIndex = choice;
                CloseCoachPicker();
                Refresh();
            });
            for (int i = 0; i < cards.Length; i++)
            {
                int slot = i;
                var card = cards[i] = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/training_coach",
                    panel, "Training Coach " + i, font).transform;
                card.anchorMin = card.anchorMax = new Vector2(i == 0 ? .265f : .735f, .88f);
                card.anchoredPosition = Vector2.zero;
                card.localScale = Vector3.one * Mathf.Min(1f, panel.rect.width / 910f, panel.rect.height / 580f);
                var button = card.gameObject.AddComponent<Button>();
                button.targetGraphic = card.GetComponent<Image>();
                button.onClick.AddListener(() => Pick(page * 2 + slot + 1));
                foreach (var label in card.GetComponentsInChildren<Text>(true))
                {
                    label.resizeTextForBestFit = true;
                    label.resizeTextMinSize = 12;
                    label.resizeTextMaxSize = 18;
                    label.supportRichText = false;
                }
            }
            Draw();

            void Pick(int index)
            {
                choice = choice == index ? 0 : index;
                impactPage = 0;
                Draw();
            }

            Member[] Trainees(int id) => members.Where(player =>
                league.Training.GetActive(player.Id)?.CoachId == id).ToArray();

            void Draw()
            {
                previous.interactable = page > 0;
                next.interactable = (page + 1) * 2 < coaches.Length;
                heading.text = Localize($"{Name(member)} · 比较教练", $"{Name(member)} · Compare coaches") +
                    $"   {page + 1}/{(coaches.Length + 1) / 2}";
                SetRow(solo, Localize("自主训练", "Solo training"), choice == 0);
                for (int i = 0; i < cards.Length; i++)
                {
                    int index = page * 2 + i;
                    var card = cards[i];
                    card.gameObject.SetActive(index < coaches.Length);
                    if (index >= coaches.Length)
                        continue;
                    var coach = coaches[index];
                    card.Find("Select").gameObject.SetActive(choice == index + 1);
                    card.Find("Head").GetComponent<Image>().sprite = LegacyRosterPortraits.ResolveStaff(coach.Portrait);
                    var flag = card.Find("nation").GetComponent<Image>();
                    flag.gameObject.SetActive(true);
                    LegacyRosterPortraits.ShowNationFlag(flag, coach.Nation);
                    card.Find("name").GetComponent<Text>().text = coach.Name;
                    card.Find("Bg/TeachNumText").GetComponent<Text>().text = Localize("指导中", "Trainees");
                    card.Find("TeachNum").GetComponent<Text>().text = Trainees(coach.Id).Length.ToString();
                    float bonus = league.Training.CoachBonus(member, coach.Id);
                    card.Find("Bg/effect").GetComponent<Text>().text = Localize($"预计加成 {bonus:P1}", $"Est. bonus {bonus:P1}");
                }
                var instructor = choice == 0 ? null : coaches[choice - 1];
                var plan = league.Training.PlansOn(day).ElementAtOrDefault(planIndex);
                var reason = plan == null ? Localize("选择训练计划后可查看费用", "Select a plan to see its costs") :
                    league.Training.StartBlockWithCoach(member.Id, plan.Id, instructor?.Id ?? 0, day);
                costs.text = reason.Length > 0 ? reason : Localize(
                    $"开始训练时扣除 {plan.EnduranceCost} 体力、{plan.ExperienceCost} 经验",
                    $"Cost when training starts: {plan.EnduranceCost} stamina · {plan.ExperienceCost} XP");
                var affected = instructor == null ? Array.Empty<Member>() : Trainees(instructor.Id);
                earlier.gameObject.SetActive(impactPage > 0);
                later.gameObject.SetActive((impactPage + 1) * perPage < affected.Length);
                selected.text = instructor == null ? Localize("自主训练 · 无教练加成", "Solo training · No coach bonus") :
                    $"{instructor.Name}  +{league.Training.CoachBonus(member, instructor.Id):P1} · " +
                    Localize("队友指导加成（当前 → 开始后）", "Teammate bonuses (now → after start)");
                impact.text = affected.Length == 0 ? Localize("不影响其他选手", "No teammates affected") :
                    string.Join("\n", affected.Skip(impactPage * perPage).Take(perPage).Select(player =>
                    {
                        float now = league.Training.CoachBonus(player, instructor.Id);
                        float after = league.Training.BonusWithAdditionalTrainee(player, instructor.Id);
                        return $"{Name(player)}    {now:P1} → {after:P1}";
                    }));
            }
        }

        private void SelectNextCoach()
        {
            coachIndex = (coachIndex + 1) % (league.CoachesOn(day).Count() + 1);
            Refresh();
        }

        private void Start()
        {
            if (planIndex < 0 || coachPicker != null || !start.isActiveAndEnabled || !start.IsInteractable())
                return;
            bool started = league.Training.TryStartWithCoach(members[memberIndex].Id, league.Training.PlansOn(day)[planIndex].Id,
                SelectedCoach()?.Id ?? 0, day);
            if (started)
                changed();
            Refresh();
            if (!started && start.interactable)
                restriction.text = Localize("未能开始训练，请重新选择选手和计划。", "Training could not start. Select the player and plan again.");
        }

        private void RequestStop()
        {
            stop.gameObject.SetActive(false);
            confirmStop.gameObject.SetActive(true);
            cancelStop.gameObject.SetActive(true);
            confirmStop.GetComponentInChildren<Text>().text = Localize("确认停止", "Stop training");
            cancelStop.GetComponentInChildren<Text>().text = Localize("继续训练", "Keep training");
            restriction.text = Localize("停止后保留已有成长，不退还体力和经验，也不结算训练房加成。",
                "Keep gains so far. No stamina or XP refund and no training room bonus.");
        }

        private void Stop()
        {
            if (!confirmStop.gameObject.activeInHierarchy || !confirmStop.IsInteractable())
                return;
            if (league.Training.TryStop(members[memberIndex].Id, day))
                changed();
            Refresh();
        }

        private static string Name(Member member) => string.IsNullOrWhiteSpace(member.Draft.PlayerIdentity.Nickname)
            ? member.Draft.PlayerIdentity.Name : member.Draft.PlayerIdentity.Nickname;

        private static Button TrainingAction(string name, Transform parent, Font font, string caption,
            Vector2 min, Vector2 max, UnityEngine.Events.UnityAction click, bool primary = true)
        {
            var source = Resources.Load<GameObject>("UI/Club/training_main").transform
                .Find("TrainingBase/Scroll View/Viewport/Content/Item");
            var rect = (RectTransform)UnityEngine.Object.Instantiate(source.Find(primary ? "okBtn" : "cancelBtn"), parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.gameObject.SetActive(true);
            var label = CopyText(rect, "Text", caption);
            label.font = font;
            label.fontSize = label.resizeTextMaxSize = 19;
            label.raycastTarget = false;
            var button = BindAction(rect, name, () => click());
            var colors = button.colors;
            colors.disabledColor = new Color(.58f, .58f, .58f, .72f);
            button.colors = colors;
            return button;
        }

        private static RectTransform ComparisonPaper(string name, Transform parent, float left, float bottom,
            float right, float top)
        {
            var source = Resources.Load<GameObject>("UI/Club/training_plan").transform.Find("UICenter/Bg");
            var rect = (RectTransform)UnityEngine.Object.Instantiate(source, parent, false);
            rect.name = name;
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.gameObject.SetActive(true);
            return rect;
        }

        private static void SetRow(Button row, string caption, bool selected)
        {
            row.image.color = selected ? new Color32(89, 98, 120, 255) : new Color32(59, 65, 80, 255);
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
