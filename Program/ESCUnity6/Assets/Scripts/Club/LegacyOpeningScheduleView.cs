using System;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningScheduleView
    {
        private static readonly Color Surface = new(0.10f, 0.15f, 0.23f, 1f);
        private static readonly Color DaySurface = new(0.14f, 0.20f, 0.29f, 1f);
        private static readonly Color MatchSurface = new(0.17f, 0.29f, 0.41f, 1f);
        private static readonly Color TodaySurface = new(0.22f, 0.40f, 0.52f, 1f);
        private static readonly Color Muted = new(0.60f, 0.69f, 0.79f, 1f);
        private const int Columns = 7, Rows = 6;

        private readonly struct DayCell
        {
            public readonly Image Background;
            public readonly Button ResultButton, AiButton;
            public readonly Text Number, Opponent, Kickoff, AiCount;

            public DayCell(Image background, Button resultButton, Text number, Text opponent, Text kickoff,
                Button aiButton, Text aiCount) =>
                (Background, ResultButton, Number, Opponent, Kickoff, AiButton, AiCount) =
                    (background, resultButton, number, opponent, kickoff, aiButton, aiCount);
        }

        private readonly GameObject root;
        private readonly RectTransform panel, grid, weekdays;
        private readonly Font font;
        private readonly Text title, monthTitle, standingsToggleLabel;
        private readonly Button previous, next, close;
        private LegacyManagerTutorialOverlay tutorial;
        private GameObject monthTutorialTarget;
        private readonly Button worldButton, cupButton;
        private readonly DayCell[] days = new DayCell[Columns * Rows];
        private readonly LegacyOpeningLeague.PlayerFixture[][] dayFixtures = new LegacyOpeningLeague.PlayerFixture[Columns * Rows][];
        private readonly Func<LegacyOpeningMobaResult, bool> showResult;
        private readonly Func<LegacyOpeningFpsMatchResult, bool> showFpsResult;
        private LegacyOpeningStandingsView standings;
        private LegacyOpeningAiResultsView aiResults;
        private LegacyOpeningMatchDayView matchDay;
        private LegacyOpeningWorldCupView worldCup;
        private bool standingsOpen, aiResultsOpen;
        private LegacyOpeningLeague league;
        private DateTime today, month, firstMonth, lastMonth;
        private DateTime calendarEnd;
        private bool summerScheduleActive, spring2018ScheduleActive, summer2018ScheduleActive;
        private bool spring2019ScheduleActive, summer2019ScheduleActive, spring2020ScheduleActive, summer2020ScheduleActive, spring2021ScheduleActive, summer2021ScheduleActive;
        private bool spring2022ScheduleActive, summer2022ScheduleActive, spring2023ScheduleActive, summer2023ScheduleActive;

        internal bool IsOpen => root.activeInHierarchy;

        internal LegacyOpeningScheduleView(Transform parent, Font font, Func<LegacyOpeningMobaResult, bool> showResult = null,
            Action showCup = null, Func<LegacyOpeningFpsMatchResult, bool> showFpsResult = null)
        {
            this.font = font;
            this.showResult = showResult;
            this.showFpsResult = showFpsResult;
            var overlay = Rect("Club Schedule", parent, Vector2.zero, Vector2.one);
            root = overlay.gameObject;
            root.AddComponent<Image>().color = new Color(0.035f, 0.05f, 0.08f, 0.74f);

            panel = Rect("Schedule Panel", overlay, new Vector2(0.075f, 0.105f), new Vector2(0.925f, 0.895f));
            panel.gameObject.AddComponent<Image>().color = Surface;
            title = Label("Schedule Title", panel, font, "俱乐部赛程", 25, new Vector2(0.025f, 0.88f),
                new Vector2(0.215f, 0.985f), TextAnchor.MiddleLeft);
            monthTitle = Label("Month", panel, font, string.Empty, 24, new Vector2(0.40f, 0.88f), new Vector2(0.60f, 0.985f));
            previous = MakeButton("Previous Month", panel, font, "‹", 0.35f, 0.39f, () => MoveMonth(-1));
            next = MakeButton("Next Month", panel, font, "›", 0.61f, 0.65f, () => MoveMonth(1));
            var standingsToggle = MakeButton("Toggle Standings", panel, font, "积分榜", 0.69f, 0.78f, ToggleStandings);
            worldButton = MakeButton("Open World Cups", panel, font, "世界赛", 0.785f, 0.875f, OpenWorldCup);
            if (showCup != null)
                cupButton = MakeButton("Open Club Cup", panel, font, "杯赛", 0.226f, 0.323f, () => showCup());
            standingsToggleLabel = standingsToggle.GetComponentInChildren<Text>();
            close = MakeButton("Close Schedule", panel, font, "关闭", 0.885f, 0.975f, Close);

            var weekday = new[] { "星期日", "星期一", "星期二", "星期三", "星期四", "星期五", "星期六" };
            float leftEdge = 0.022f;
            float cellWidth = (1f - 2 * leftEdge) / Columns;
            grid = Rect("Days", panel, new Vector2(leftEdge, 0.035f), new Vector2(1f - leftEdge, 0.83f));
            weekdays = Rect("Weekdays", panel, Vector2.zero, Vector2.one);
            for (int col = 0; col < Columns; col++)
            {
                float x = leftEdge + col * cellWidth;
                Label("Weekday", weekdays, font, weekday[col], 16, new Vector2(x, 0.835f),
                    new Vector2(x + cellWidth, 0.884f)).color = Muted;
            }
            for (int index = 0; index < days.Length; index++)
            {
                int row = index / Columns;
                int col = index % Columns;
                var cell = Rect("Day " + index, grid, new Vector2((float)col / Columns, 1f - (row + 1f) / Rows),
                    new Vector2((col + 1f) / Columns, 1f - (float)row / Rows));
                cell.offsetMin = new Vector2(2, 2);
                cell.offsetMax = new Vector2(-2, -2);
                var background = cell.gameObject.AddComponent<Image>();
                background.raycastTarget = false;
                Button resultButton = null;
                if (showResult != null || showFpsResult != null)
                {
                    int cellIndex = index;
                    resultButton = cell.gameObject.AddComponent<Button>();
                    resultButton.targetGraphic = background;
                    resultButton.interactable = false;
                    resultButton.onClick.AddListener(() => OpenDay(cellIndex));
                }
                var number = Label("Day Number", cell, font, string.Empty, 18,
                    new Vector2(0.08f, 0.68f), new Vector2(0.92f, 0.98f), TextAnchor.MiddleLeft);
                var opponent = Label("Opponent", cell, font, string.Empty, 18,
                    new Vector2(0.08f, 0.31f), new Vector2(0.92f, 0.67f), TextAnchor.MiddleLeft);
                var kickoff = Label("Kickoff", cell, font, string.Empty, 15,
                    new Vector2(0.08f, 0.02f), new Vector2(0.92f, 0.31f), TextAnchor.MiddleLeft);
                kickoff.color = Muted;
                var aiBadge = Rect("AI Schedule", cell, new Vector2(0.48f, 0.67f), new Vector2(0.95f, 0.98f));
                aiBadge.gameObject.AddComponent<Image>().color = MatchSurface;
                var aiButton = aiBadge.gameObject.AddComponent<Button>();
                int aiIndex = index;
                aiButton.onClick.AddListener(() => OpenAiDay(aiIndex));
                var aiCount = Label("AI Coverage", aiBadge, font, string.Empty, 13, Vector2.zero, Vector2.one);
                days[index] = new DayCell(background, resultButton, number, opponent, kickoff, aiButton, aiCount);
            }
            Close();
        }

        internal void Show(LegacyOpeningLeague state, DateTime currentDate)
        {
            league = state;
            bool isFps = league.GameType == LegacyOpeningConfig.Game.FPS;
            worldButton.gameObject.SetActive(!isFps);
            if (cupButton != null)
                cupButton.gameObject.SetActive(!isFps);
            today = currentDate.Date;
            month = MonthOf(today);
            firstMonth = MonthOf(league.OpeningDate);
            calendarEnd = league.GetCalendarEndDate(today);
            summerScheduleActive = league.GetNextSeasonFixtures(today).Count > 0;
            DateTime? spring2018End = league.GetSpring2018EndDate(today);
            DateTime? summer2018End = league.GetSummer2018EndDate(today);
            DateTime? spring2019End = league.GetSpring2019EndDate(today);
            DateTime? summer2019End = league.GetSummer2019EndDate(today);
            DateTime? spring2020End = league.GetSpring2020EndDate(today);
            DateTime? summer2020End = league.GetSummer2020EndDate(today);
            DateTime? spring2021End = league.GetSpring2021EndDate(today);
            DateTime? summer2021End = league.GetSummer2021EndDate(today);
            DateTime? spring2022End = league.GetSpring2022EndDate(today);
            DateTime? summer2022End = league.GetSummer2022EndDate(today);
            DateTime? spring2023End = league.GetSpring2023EndDate(today);
            DateTime? summer2023End = league.GetSummer2023EndDate(today);
            DateTime? careerEnd = league.GetCareerSeasonEndDate(today);
            summer2023ScheduleActive = summer2023End.HasValue;
            spring2023ScheduleActive = spring2023End.HasValue;
            summer2022ScheduleActive = summer2022End.HasValue;
            spring2022ScheduleActive = spring2022End.HasValue;
            summer2021ScheduleActive = summer2021End.HasValue;
            spring2021ScheduleActive = spring2021End.HasValue;
            summer2020ScheduleActive = summer2020End.HasValue;
            spring2020ScheduleActive = spring2020End.HasValue;
            summer2019ScheduleActive = summer2019End.HasValue;
            spring2018ScheduleActive = spring2018End.HasValue;
            summer2018ScheduleActive = summer2018End.HasValue;
            spring2019ScheduleActive = spring2019End.HasValue;
            lastMonth = MonthOf(calendarEnd > today ? calendarEnd : today);
            root.transform.SetAsLastSibling();
            root.SetActive(true);
            SetStandingsOpen((careerEnd ?? summer2023End ?? spring2023End ?? summer2022End ?? spring2022End ?? summer2021End ?? spring2021End ?? summer2020End ?? spring2020End ?? summer2019End ?? spring2019End ?? summer2018End ?? spring2018End) is { } end ? today == end :
                today >= league.RegularSeasonEndDate && (!summerScheduleActive || today >= league.GetSummerSeasonEndDate(today)));
        }

        internal void Close() => root.SetActive(false);

        internal void ShowTutorial(Action onFinished)
        {
            if (tutorial != null || !league.ManagerTutorial.ShouldShow(LegacyManagerTutorial.Sequence.Calendar))
                return;
            monthTutorialTarget = new GameObject("Calendar Month Tutorial Target", typeof(RectTransform));
            var month = (RectTransform)monthTutorialTarget.transform;
            month.SetParent(panel, false);
            month.anchorMin = new Vector2(.35f, .88f);
            month.anchorMax = new Vector2(.65f, .985f);
            month.offsetMin = month.offsetMax = Vector2.zero;
            tutorial = LegacyManagerTutorialOverlay.Show(root.transform, font, league, "Manager Calendar Tutorial",
                null, () => { CancelTutorial(); onFinished(); },
                new LegacyManagerTutorialOverlay.Step("日程表可以查看最近的比赛安排,每年的1月和7月份是联赛的转会期.", grid),
                new LegacyManagerTutorialOverlay.Step("这里可以切换月份，查看战队未来几个月的比赛安排.", month),
                new LegacyManagerTutorialOverlay.Step("关闭该窗口.", (RectTransform)close.transform, () => close.onClick.Invoke()));
        }

        internal void CancelTutorial()
        {
            if (tutorial != null)
                tutorial.Cancel();
            tutorial = null;
            if (monthTutorialTarget != null)
                UnityEngine.Object.Destroy(monthTutorialTarget);
            monthTutorialTarget = null;
        }

        private void OpenDay(int index)
        {
            var fixtures = dayFixtures[index];
            if (fixtures.Length == 1)
            {
                OpenResult(fixtures[0]);
                return;
            }
            if (fixtures.Length == 0)
                return;

            title.text = "当日赛程";
            standingsToggleLabel.text = "赛程";
            SetCalendarVisible(false);
            matchDay ??= new LegacyOpeningMatchDayView(panel, font, OpenResult);
            matchDay.Show(league, fixtures);
        }

        private void OpenResult(LegacyOpeningLeague.PlayerFixture fixture)
        {
            if (league.GameType == LegacyOpeningConfig.Game.FPS)
            {
                var fps = league.GetFpsMatchResult(fixture);
                if (fps != null && showFpsResult?.Invoke(fps) == true)
                    Close();
                return;
            }
            var result = league.GetLatestMobaGame(fixture);
            if (result != null && showResult?.Invoke(result) == true)
                Close();
        }

        private void OpenAiDay(int index)
        {
            var day = CalendarStart().AddDays(index);
            aiResultsOpen = true;
            title.text = "AI 对局";
            standingsToggleLabel.text = "赛程";
            SetCalendarVisible(false);
            aiResults ??= new LegacyOpeningAiResultsView(panel, font);
            aiResults.Show(league, day);
        }

        private void OpenWorldCup()
        {
            SetStandingsOpen(false);
            title.text = "世界赛";
            standingsToggleLabel.text = "赛程";
            SetCalendarVisible(false);
            worldCup ??= new LegacyOpeningWorldCupView(panel, font);
            worldCup.Show(league, today);
        }

        private void ToggleStandings() =>
            SetStandingsOpen(!standingsOpen && !aiResultsOpen && matchDay?.IsOpen != true && worldCup?.IsOpen != true);

        private void SetStandingsOpen(bool open)
        {
            aiResultsOpen = false;
            aiResults?.Close();
            matchDay?.Close();
            worldCup?.Close();
            standingsOpen = open;
            title.text = open ? "联赛积分榜" : "俱乐部赛程";
            standingsToggleLabel.text = open ? "赛程" : "积分榜";
            SetCalendarVisible(!open);
            if (open)
            {
                standings ??= new LegacyOpeningStandingsView(panel, font, league.Teams.Count);
                var monthEnd = month.AddMonths(1).AddDays(-1);
                var tableDay = monthEnd < today ? monthEnd : today;
                var table = league.GetStandings(tableDay);
                if (league.GameType == LegacyOpeningConfig.Game.FPS)
                {
                    bool fpsSummer2018 = tableDay >= league.Summer2018StartDate;
                    bool fpsSpring2018 = !fpsSummer2018 && tableDay >= league.WinterSeasonStartDate;
                    bool fpsSummer2017 = tableDay >= league.NextSeasonStartDate && !fpsSpring2018 && !fpsSummer2018;
                    var fpsEnd = fpsSummer2018 ? league.GetSummer2018EndDate(tableDay) :
                        fpsSpring2018 ? league.GetSpring2018EndDate(tableDay) : league.GetSummerSeasonEndDate(tableDay);
                    bool fpsSeasonComplete = fpsEnd.HasValue && tableDay >= fpsEnd.Value &&
                        table.SettledMatches == league.GetActiveRegularFixtures(tableDay).Count;
                    string fpsNextSeason = null;
                    if (fpsSeasonComplete)
                    {
                        var fpsMembership = fpsSummer2018 ? league.GetSpring2019Membership(today) :
                            fpsSpring2018 ? league.GetSummer2018Membership(today) : league.GetWinterMembership(today);
                        if (fpsMembership is { } fpsNext)
                            fpsNextSeason = FormattableString.Invariant(
                                $"下季 {LegacyTitleGameSettings.FormatDate(fpsNext.StartsOn)} 参赛 {league.GetDomesticLeagueName(fpsNext.LeagueId)}");
                        else
                        {
                            var fpsPlayoff = fpsSummer2018 ? league.GetSummer2018Playoff() :
                                fpsSpring2018 ? league.GetSpring2018Playoff() : league.GetWinterPlayoff();
                            if (fpsPlayoff != null)
                                fpsNextSeason = PlayoffCaption(fpsPlayoff);
                        }
                    }
                    if (fpsSummer2018 || fpsSpring2018 || fpsSummer2017)
                        title.text = fpsSpring2018 ? "2018 春季积分榜" : $"{tableDay.Year} 夏季积分榜";
                    standings.Show(table, null, fpsNextSeason, fpsSeasonComplete || league.GetRegularSeasonResult(table).HasValue);
                    return;
                }
                DateTime? careerEnd = league.GetCareerSeasonEndDate(tableDay);
                bool summer2023 = summer2023ScheduleActive && tableDay >= league.Summer2023StartDate &&
                    tableDay < league.FirstCareerSeasonStartDate;
                bool spring2023 = spring2023ScheduleActive && tableDay >= league.Spring2023StartDate && tableDay < league.Summer2023StartDate;
                bool summer2022 = summer2022ScheduleActive && tableDay >= league.Summer2022StartDate && tableDay < league.Spring2023StartDate;
                bool spring2022 = spring2022ScheduleActive && tableDay >= league.Spring2022StartDate && tableDay < league.Summer2022StartDate;
                bool summer2021 = summer2021ScheduleActive && tableDay >= league.Summer2021StartDate && tableDay < league.Spring2022StartDate;
                bool spring2021 = spring2021ScheduleActive && tableDay >= league.Spring2021StartDate && tableDay < league.Summer2021StartDate;
                bool summer2020 = summer2020ScheduleActive && tableDay >= league.Summer2020StartDate && tableDay < league.Spring2021StartDate;
                bool spring2020 = spring2020ScheduleActive && tableDay >= league.Spring2020StartDate && tableDay < league.Summer2020StartDate;
                bool summer2019 = summer2019ScheduleActive && tableDay >= league.Summer2019StartDate && tableDay < league.Spring2020StartDate;
                bool spring2019 = spring2019ScheduleActive && tableDay >= league.Spring2019StartDate && tableDay < league.Summer2019StartDate;
                bool summer2018 = summer2018ScheduleActive && tableDay >= league.Summer2018StartDate && tableDay < league.Spring2019StartDate;
                bool spring2018 = spring2018ScheduleActive && tableDay >= league.WinterSeasonStartDate && tableDay < league.Summer2018StartDate;
                bool summer = tableDay < league.WinterSeasonStartDate && table.SeasonId != league.RegularFixtures[0].SeasonId;
                if (careerEnd.HasValue)
                    title.text = CareerTitle(tableDay, "积分榜");
                else if (summer2023)
                    title.text = "2023 夏季积分榜";
                else if (spring2023)
                    title.text = "2023 春季积分榜";
                else if (summer2022)
                    title.text = "2022 夏季积分榜";
                else if (spring2022)
                    title.text = "2022 春季积分榜";
                else if (summer2021)
                    title.text = "2021 夏季积分榜";
                else if (spring2021)
                    title.text = "2021 春季积分榜";
                else if (summer2020)
                    title.text = "2020 夏季积分榜";
                else if (spring2020)
                    title.text = "2020 春季积分榜";
                else if (summer2019)
                    title.text = "2019 夏季积分榜";
                else if (spring2019)
                    title.text = "2019 春季积分榜";
                else if (summer2018)
                    title.text = "2018 夏季积分榜";
                else if (spring2018)
                    title.text = "2018 春季积分榜";
                else if (summer)
                    title.text = "次季联赛积分榜";
                var closing = league.GetRegularSeasonResult(table);
                string nextSeason = null;
                if (closing.HasValue && league.GetNextSeasonMembership(today) is { } membership)
                {
                    var option = league.LeagueOptions.Single(option => option.Id == membership.LeagueId);
                    string division = option.Level == 3 ? "甲级联赛" : "乙级联赛";
                    nextSeason = FormattableString.Invariant($"下季 {LegacyTitleGameSettings.FormatShortDate(membership.StartsOn)} 参赛 {division}");
                }
                else if (closing?.Qualification == LegacyOpeningLeague.PromotionQualification.Playoff &&
                    league.GetPromotionPlayoff() is { } playoff)
                    nextSeason = FormattableString.Invariant($"附加赛 {LegacyTitleGameSettings.FormatShortDate(playoff.Date)} {league.GetMatchTeam(playoff.Team2Id).Name}");
                bool summerComplete = summer && tableDay >= league.GetSummerSeasonEndDate(tableDay) &&
                    table.SettledMatches == league.GetNextSeasonFixtures(tableDay).Count;
                if (summerComplete)
                {
                    if (league.GetWinterMembership(today) is { } winter)
                    {
                        string division = league.GetDomesticLeagueName(winter.LeagueId);
                        nextSeason = FormattableString.Invariant($"下季 {LegacyTitleGameSettings.FormatDate(winter.StartsOn)} 参赛 {division}");
                    }
                    else if (league.GetWinterPlayoff() is { } winterPlayoff)
                        nextSeason = FormattableString.Invariant(
                            $"{winterPlayoff.PlayoffName} {LegacyTitleGameSettings.FormatShortDate(winterPlayoff.Date)} {league.GetMatchTeam(winterPlayoff.Team2Id).Name}");
                }
                bool spring2018Complete = spring2018 && tableDay >= league.GetSpring2018EndDate(tableDay) &&
                    table.SettledMatches == league.GetActiveRegularFixtures(tableDay).Count;
                if (spring2018Complete)
                {
                    if (league.GetSummer2018Membership(today) is { } summerEntry)
                        nextSeason = FormattableString.Invariant(
                            $"下季 {LegacyTitleGameSettings.FormatShortDate(summerEntry.StartsOn)} 参赛 {league.GetDomesticLeagueName(summerEntry.LeagueId)}");
                    else if (league.GetSpring2018Playoff() is { } springPlayoff)
                        nextSeason = PlayoffCaption(springPlayoff);
                }

                bool summer2018Complete = summer2018 && tableDay >= league.GetSummer2018EndDate(tableDay) &&
                    table.SettledMatches == league.GetActiveRegularFixtures(tableDay).Count;
                if (summer2018Complete)
                {
                    if (league.GetSpring2019Membership(today) is { } springEntry)
                        nextSeason = FormattableString.Invariant(
                            $"下季 {LegacyTitleGameSettings.FormatDate(springEntry.StartsOn)} 参赛 {league.GetDomesticLeagueName(springEntry.LeagueId)}");
                    else if (league.GetSummer2018Playoff() is { } summerPlayoff)
                        nextSeason = PlayoffCaption(summerPlayoff);
                }

                bool spring2019Complete = spring2019 && tableDay >= league.GetSpring2019EndDate(tableDay) &&
                    table.SettledMatches == league.GetActiveRegularFixtures(tableDay).Count;
                if (spring2019Complete)
                {
                    if (league.GetSummer2019Membership(today) is { } summerEntry)
                        nextSeason = FormattableString.Invariant(
                            $"下季 {LegacyTitleGameSettings.FormatShortDate(summerEntry.StartsOn)} 参赛 {league.GetDomesticLeagueName(summerEntry.LeagueId)}");
                    else if (league.GetSpring2019Playoff() is { } springPlayoff)
                        nextSeason = PlayoffCaption(springPlayoff);
                }

                bool summer2019Complete = summer2019 && tableDay >= league.GetSummer2019EndDate(tableDay) &&
                    table.SettledMatches == league.GetActiveRegularFixtures(tableDay).Count;
                if (summer2019Complete)
                {
                    if (league.GetSpring2020Membership(today) is { } springEntry)
                        nextSeason = FormattableString.Invariant(
                            $"下季 {LegacyTitleGameSettings.FormatDate(springEntry.StartsOn)} 参赛 {league.GetDomesticLeagueName(springEntry.LeagueId)}");
                    else if (league.GetSummer2019Playoff() is { } summer2019Playoff)
                        nextSeason = PlayoffCaption(summer2019Playoff);
                }

                bool spring2020Complete = spring2020 && tableDay >= league.GetSpring2020EndDate(tableDay) &&
                    table.SettledMatches == league.GetActiveRegularFixtures(tableDay).Count;
                if (spring2020Complete)
                {
                    if (league.GetSummer2020Membership(today) is { } summerEntry)
                        nextSeason = FormattableString.Invariant(
                            $"下季 {LegacyTitleGameSettings.FormatShortDate(summerEntry.StartsOn)} 参赛 {league.GetDomesticLeagueName(summerEntry.LeagueId)}");
                    else if (league.GetSpring2020Playoff() is { } spring2020Playoff)
                        nextSeason = PlayoffCaption(spring2020Playoff);
                }

                bool summer2020Complete = summer2020 && tableDay >= league.GetSummer2020EndDate(tableDay) &&
                    table.SettledMatches == league.GetActiveRegularFixtures(tableDay).Count;
                if (summer2020Complete)
                {
                    if (league.GetSpring2021Membership(today) is { } springEntry)
                        nextSeason = FormattableString.Invariant(
                            $"下季 {LegacyTitleGameSettings.FormatDate(springEntry.StartsOn)} 参赛 {league.GetDomesticLeagueName(springEntry.LeagueId)}");
                    else if (league.GetSummer2020Playoff() is { } summer2020Playoff)
                        nextSeason = PlayoffCaption(summer2020Playoff);
                }
                bool spring2021Complete = spring2021 && tableDay >= league.GetSpring2021EndDate(tableDay) &&
                    table.SettledMatches == league.GetActiveRegularFixtures(tableDay).Count;
                if (spring2021Complete)
                {
                    if (league.GetSummer2021Membership(today) is { } summerEntry)
                        nextSeason = FormattableString.Invariant(
                            $"下季 {LegacyTitleGameSettings.FormatShortDate(summerEntry.StartsOn)} 参赛 {league.GetDomesticLeagueName(summerEntry.LeagueId)}");
                    else if (league.GetSpring2021Playoff() is { } spring2021Playoff)
                        nextSeason = PlayoffCaption(spring2021Playoff);
                }

                bool summer2021Complete = summer2021 && tableDay >= league.GetSummer2021EndDate(tableDay) &&
                    table.SettledMatches == league.GetActiveRegularFixtures(tableDay).Count;
                if (summer2021Complete)
                {
                    if (league.GetSpring2022Membership(today) is { } springEntry)
                        nextSeason = FormattableString.Invariant(
                            $"下季 {LegacyTitleGameSettings.FormatDate(springEntry.StartsOn)} 参赛 {league.GetDomesticLeagueName(springEntry.LeagueId)}");
                    else if (league.GetSummer2021Playoff() is { } summer2021Playoff)
                        nextSeason = PlayoffCaption(summer2021Playoff);
                }

                bool spring2022Complete = spring2022 && tableDay >= league.GetSpring2022EndDate(tableDay) &&
                    table.SettledMatches == league.GetActiveRegularFixtures(tableDay).Count;
                if (spring2022Complete)
                {
                    if (league.GetSummer2022Membership(today) is { } summerEntry)
                        nextSeason = FormattableString.Invariant(
                            $"下季 {LegacyTitleGameSettings.FormatShortDate(summerEntry.StartsOn)} 参赛 {league.GetDomesticLeagueName(summerEntry.LeagueId)}");
                    else if (league.GetSpring2022Playoff() is { } spring2022Playoff)
                        nextSeason = PlayoffCaption(spring2022Playoff);
                }

                bool summer2022Complete = summer2022 && tableDay >= league.GetSummer2022EndDate(tableDay) &&
                    table.SettledMatches == league.GetActiveRegularFixtures(tableDay).Count;
                if (summer2022Complete)
                {
                    if (league.GetSpring2023Membership(today) is { } springEntry)
                        nextSeason = FormattableString.Invariant(
                            $"下季 {LegacyTitleGameSettings.FormatDate(springEntry.StartsOn)} 参赛 {league.GetDomesticLeagueName(springEntry.LeagueId)}");
                    else if (league.GetSummer2022Playoff() is { } summer2022Playoff)
                        nextSeason = PlayoffCaption(summer2022Playoff);
                }

                bool spring2023Complete = spring2023 && tableDay >= league.GetSpring2023EndDate(tableDay) &&
                    table.SettledMatches == league.GetActiveRegularFixtures(tableDay).Count;
                if (spring2023Complete)
                {
                    if (league.GetSummer2023Membership(today) is { } summerEntry)
                        nextSeason = FormattableString.Invariant(
                            $"下季 {LegacyTitleGameSettings.FormatShortDate(summerEntry.StartsOn)} 参赛 {league.GetDomesticLeagueName(summerEntry.LeagueId)}");
                    else if (league.GetSpring2023Playoff() is { } spring2023Playoff)
                        nextSeason = PlayoffCaption(spring2023Playoff);
                }

                bool summer2023Complete = summer2023 && tableDay >= league.GetSummer2023EndDate(tableDay) &&
                    table.SettledMatches == league.GetActiveRegularFixtures(tableDay).Count;
                bool careerComplete = careerEnd.HasValue && tableDay >= careerEnd.Value &&
                    table.SettledMatches == league.GetActiveRegularFixtures(tableDay).Count;
                if (summer2023Complete || careerComplete)
                {
                    DateTime qualificationDay = summer2023Complete && today < league.FirstCareerSeasonStartDate ? today : tableDay;
                    if (league.GetFollowingCareerMembership(qualificationDay) is { } nextEntry)
                        nextSeason = FormattableString.Invariant(
                            $"下季 {LegacyTitleGameSettings.FormatDate(nextEntry.StartsOn)} 参赛 {league.GetDomesticLeagueName(nextEntry.LeagueId)}");
                    else if ((summer2023Complete ? league.GetSummer2023Playoff() : league.GetCareerSeasonPlayoff(tableDay)) is { } playoff)
                        nextSeason = PlayoffCaption(playoff);
                }
                standings.Show(table, closing, nextSeason, summerComplete || spring2018Complete || summer2018Complete ||
                    spring2019Complete || summer2019Complete || spring2020Complete || summer2020Complete ||
                    spring2021Complete || summer2021Complete || spring2022Complete || summer2022Complete ||
                    spring2023Complete || summer2023Complete || careerComplete);
            }
            else
            {
                standings?.Close();
                Refresh();
            }
        }

        private string PlayoffCaption(LegacyOpeningLeague.PlayerFixture fixture)
        {
            var result = league.GetMobaResult(fixture);
            string outcome = result == null ? string.Empty : result.WinnerTeamId == league.PlayerTeam.Id ? " · 胜" : " · 负";
            return FormattableString.Invariant(
                $"{fixture.PlayoffName} {LegacyTitleGameSettings.FormatShortDate(fixture.Date)} {league.GetMatchTeam(fixture.Team2Id).Name}{outcome}");
        }

        private void SetCalendarVisible(bool visible)
        {
            grid.gameObject.SetActive(visible);
            weekdays.gameObject.SetActive(visible);
            monthTitle.gameObject.SetActive(visible);
            previous.gameObject.SetActive(visible);
            next.gameObject.SetActive(visible);
        }

        private DateTime CalendarStart() => month.AddDays(-(int)month.DayOfWeek);

        private void MoveMonth(int direction)
        {
            month = month.AddMonths(direction);
            Refresh();
        }

        private string CareerTitle(DateTime day, string suffix)
        {
            DateTime start = league.GetCareerSeasonStart(day);
            return $"{start.Year} {(start.DayOfYear == 1 ? "春季" : "夏季")}{suffix}";
        }

        private void Refresh()
        {
            bool isFps = league.GameType == LegacyOpeningConfig.Game.FPS;
            var displayedDay = month == MonthOf(today) ? today : month;
            title.text = displayedDay >= league.FirstCareerSeasonStartDate ? CareerTitle(displayedDay, "赛程") :
                summer2023ScheduleActive && month >= MonthOf(league.Summer2023StartDate) ? "2023 夏季赛程" :
                spring2023ScheduleActive && month >= MonthOf(league.Spring2023StartDate) ? "2023 春季赛程" :
                summer2022ScheduleActive && month >= MonthOf(league.Summer2022StartDate) ? "2022 夏季赛程" :
                spring2022ScheduleActive && month >= MonthOf(league.Spring2022StartDate) ? "2022 春季赛程" :
                summer2021ScheduleActive && month >= MonthOf(league.Summer2021StartDate) ? "2021 夏季赛程" :
                spring2021ScheduleActive && month >= MonthOf(league.Spring2021StartDate) ? "2021 春季赛程" :
                summer2020ScheduleActive && month >= MonthOf(league.Summer2020StartDate) ? "2020 夏季赛程" :
                spring2020ScheduleActive && month >= MonthOf(league.Spring2020StartDate) ? "2020 春季赛程" :
                summer2019ScheduleActive && month >= MonthOf(league.Summer2019StartDate) ? "2019 夏季赛程" :
                spring2019ScheduleActive && month >= MonthOf(league.Spring2019StartDate) ? "2019 春季赛程" :
                summer2018ScheduleActive && month >= MonthOf(league.Summer2018StartDate) ? "2018 夏季赛程" :
                spring2018ScheduleActive && month >= MonthOf(league.WinterSeasonStartDate) ? "2018 春季赛程" :
                summerScheduleActive && month >= MonthOf(league.NextSeasonStartDate) ? "次季赛程" : "俱乐部赛程";
            monthTitle.text = month.ToString("yyyy年 M月", CultureInfo.InvariantCulture);
            previous.interactable = month > firstMonth;
            next.interactable = month < lastMonth;
            var start = CalendarStart();
            for (int index = 0; index < days.Length; index++)
            {
                var day = start.AddDays(index);
                var cell = days[index];
                bool inMonth = day.Month == month.Month;
                bool activeDay = inMonth && day <= calendarEnd && (day < league.NextSeasonStartDate || summerScheduleActive);
                var aiFixtures = activeDay ? league.GetAiFixturesOn(day).ToArray() : Array.Empty<LegacyRegularSchedule.Fixture>();
                cell.AiButton.gameObject.SetActive(aiFixtures.Length > 0);
                if (aiFixtures.Length > 0)
                {
                    int settled = aiFixtures.Count(ai => isFps ?
                        league.GetFpsAiWinnerSide(ai).HasValue : league.GetAiResult(ai) != null);
                    cell.AiCount.text = FormattableString.Invariant($"AI {settled}/{aiFixtures.Length}");
                }
                var fixtures = activeDay ? league.GetScheduledPlayerFixtures(day).ToArray() : Array.Empty<LegacyOpeningLeague.PlayerFixture>();
                dayFixtures[index] = fixtures;
                var fixture = fixtures.FirstOrDefault();
                bool hasResult = fixture != null && (isFps ?
                    showFpsResult != null && league.GetFpsMatchResult(fixture) != null :
                    league.GetLatestMobaGame(fixture) != null);
                if (cell.ResultButton != null)
                    cell.ResultButton.interactable = cell.Background.raycastTarget = fixtures.Length > 1 || hasResult;
                cell.Background.color = day == today ? TodaySurface : fixture != null ? MatchSurface : DaySurface;
                cell.Number.color = inMonth ? Color.white : Muted;
                cell.Number.text = day.Day.ToString(CultureInfo.InvariantCulture);
                if (fixtures.Length > 1)
                {
                    int settled = fixtures.Count(match => league.GetMobaResult(match) != null);
                    cell.Opponent.text = FormattableString.Invariant($"当日 {fixtures.Length} 场");
                    cell.Kickoff.text = FormattableString.Invariant($"已完赛 {settled}/{fixtures.Length}");
                }
                else
                {
                    cell.Opponent.text = fixture == null ? string.Empty : league.GetMatchTeam(fixture.Team2Id).Name;
                    cell.Kickoff.text = fixture == null ? string.Empty :
                        FixtureScoreOrTime(league, fixture) + " · " + FixturePhase(league, fixture);
                }
            }
        }

        internal static string FixtureScoreOrTime(LegacyOpeningLeague league, LegacyOpeningLeague.PlayerFixture fixture)
        {
            if (league.GetFpsMatchResult(fixture) is { } fps)
                return FormattableString.Invariant($"{fps.PlayerRounds}-{fps.OpponentRounds}");
            if (league.GetLatestMobaGame(fixture) == null)
                return fixture.Date.ToString("HH:mm", CultureInfo.InvariantCulture);
            var (blue, red) = league.GetMobaSeriesScore(fixture);
            return FormattableString.Invariant($"{blue}-{red}");
        }

        internal static string FixturePhase(LegacyOpeningLeague league, LegacyOpeningLeague.PlayerFixture fixture) =>
            fixture.IsCup ? league.GetCupMatchLabels(fixture).Round :
                fixture.RegularFixture is { } regular ? "联赛第 " + (regular.RoundIndex + 1) + " 轮" :
                fixture.IsPromotionPlayoff ? fixture.PlayoffName : "友谊赛";

        private static DateTime MonthOf(DateTime value) => new(value.Year, value.Month, 1);

        private static Button MakeButton(string name, Transform parent, Font font, string caption, float left, float right,
            UnityEngine.Events.UnityAction click)
        {
            var bounds = new Vector2(left, 0.902f);
            var top = new Vector2(right, 0.97f);
            var rect = Rect(name, parent, bounds, top);
            var background = rect.gameObject.AddComponent<Image>();
            background.color = MatchSurface;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.onClick.AddListener(click);
            Label("Label", rect, font, caption, 20, Vector2.zero, Vector2.one);
            return button;
        }

        internal static RectTransform Rect(string name, Transform parent, Vector2 minimum, Vector2 maximum)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = minimum;
            rect.anchorMax = maximum;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        internal static Text Label(string name, Transform parent, Font font, string caption, int size, Vector2 minimum,
            Vector2 maximum, TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            var label = Rect(name, parent, minimum, maximum).gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.color = new Color(0.93f, 0.96f, 1f, 1f);
            label.alignment = alignment;
            label.supportRichText = false;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = size;
            label.raycastTarget = false;
            label.text = caption;
            return label;
        }
    }
}
