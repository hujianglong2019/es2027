using System;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Fixture = ESportsClub.Club.LegacyOpeningLeague.PlayerFixture;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningScheduleView
    {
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
        private readonly Vector2 authoredPosition;
        private readonly Font font;
        private readonly Text title, monthTitle, standingsToggleLabel;
        private readonly Button previous, next, close, resumeFixture;
        private LegacyManagerTutorialOverlay tutorial;
        private GameObject monthTutorialTarget;
        private readonly Button cupButton;
        private readonly DayCell[] days = new DayCell[Columns * Rows];
        private readonly LegacyOpeningLeague.PlayerFixture[][] dayFixtures = new LegacyOpeningLeague.PlayerFixture[Columns * Rows][];
        private readonly Func<LegacyOpeningMobaResult, bool> showResult;
        private readonly Func<LegacyOpeningFpsMatchResult, bool> showFpsResult;
        private LegacyOpeningStandingsView standings;
        private LegacyOpeningAiResultsView aiResults;
        private LegacyOpeningMatchDayView matchDay;
        private LegacyOpeningLeague.PlayerFixture dueFixture;
        private string entryCaption;
        private Action<LegacyOpeningLeague.PlayerFixture> enterFixture;
        private LegacyOpeningWorldCupView worldCup;
        private LegacyOpeningMatchArchiveView archive;
        private bool standingsOpen, aiResultsOpen;
        private LegacyOpeningLeague league;
        private DateTime today, month, firstMonth, lastMonth;
        private DateTime calendarEnd;
        private readonly Action refreshCaptions;
        private bool summerScheduleActive, spring2018ScheduleActive, summer2018ScheduleActive;
        private bool spring2019ScheduleActive, summer2019ScheduleActive, spring2020ScheduleActive, summer2020ScheduleActive, spring2021ScheduleActive, summer2021ScheduleActive;
        private bool spring2022ScheduleActive, summer2022ScheduleActive, spring2023ScheduleActive, summer2023ScheduleActive;

        internal bool IsOpen => root.activeInHierarchy;
        internal Action OnDismissed { get; set; }

        internal LegacyOpeningScheduleView(Transform parent, Font font, Func<LegacyOpeningMobaResult, bool> showResult = null,
            Action showCup = null, Func<LegacyOpeningFpsMatchResult, bool> showFpsResult = null,
            Action<LegacyOpeningLeague.ArchivedGame, bool> openArchivedGame = null)
        {
            this.font = font;
            this.showResult = showResult;
            this.showFpsResult = showFpsResult;
            var overlay = Rect("Club Schedule", parent, Vector2.zero, Vector2.one);
            root = overlay.gameObject;
            root.AddComponent<Image>().color = Color.clear;
            LegacyOpeningHomeView.FitPageBackdrop(root.GetComponent<Image>());

            // UICalendar owns the six-row month. UICenter supplies the title, month arrows and close control.
            panel = LegacyOpeningSocialPanel.LoadPanel("club_calendar", overlay, "Schedule Panel", font);
            authoredPosition = panel.anchoredPosition;
            LegacyOpeningSocialPanel.Shell(panel, font, "俱乐部赛程", "Schedule Title", "Close Schedule", () =>
            {
                var resume = OnDismissed;
                Close();
                resume?.Invoke();
            }).gameObject.SetActive(false);
            var shell = panel.Find("UICenter");
            title = MoveLabel(shell.Find("Title/Schedule Title"), panel, "Schedule Title", 112, -29, 178, 37, 22);
            close = shell.Find("Close Schedule").GetComponent<Button>();
            Place(close.transform, panel, 1051, -33, 88, 40);
            clock = shell.Find("Time").gameObject;
            clock.SetActive(true);
            var date = clock.transform.Find("YearMonth");
            previous = LegacyOpeningSocialPanel.Wire(date.Find("Last"), "Previous Month", () => MoveMonth(-1));
            next = LegacyOpeningSocialPanel.Wire(date.Find("Next"), "Next Month", () => MoveMonth(1));
            Place(previous.transform, panel, 419, -34, 32, 25);
            Place(next.transform, panel, 677, -34, 32, 25);
            monthTitle = MoveLabel(date, panel, "Month", 548, -34, 210, 35, 23);
            monthTitle.alignment = TextAnchor.MiddleCenter;
            var standingsToggle = MakeButton("Toggle Standings", panel, font, "积分榜", .684f, .788f, ToggleStandings);
            MakeButton("Open World Cups", panel, font, "世界赛", .794f, .906f, OpenWorldCup);
            if (openArchivedGame != null)
                MakeButton("Open Match Archive", panel, font, "历史", .192f, .255f, () =>
                {
                    archive ??= new LegacyOpeningMatchArchiveView(root.transform, font, openArchivedGame);
                    archive.Show(league, today);
                });
            if (showCup != null)
                cupButton = MakeButton("Open Club Cup", panel, font, "杯赛", .26f, .32f, () => showCup());
            standingsToggleLabel = standingsToggle.GetComponentInChildren<Text>();
            // Reuse the home toolbar's own control, leaving both its shortcuts and Continue uncovered.
            var nextDay = Resources.Load<GameObject>("UI/Club/game_main").GetComponentsInChildren<Button>(true)
                .Single(item => item.name == "Btn_Next");
            var resumeRect = LegacyOpeningSocialPanel.Clone(nextDay.transform, overlay, "Resume MOBA Fixture");
            resumeRect.anchorMin = new Vector2(.487f, .0075f);
            resumeRect.anchorMax = new Vector2(.837f, .052f);
            resumeRect.offsetMin = resumeRect.offsetMax = Vector2.zero;
            resumeRect.Find("icon").gameObject.SetActive(false);
            resumeRect.Find("kuang").gameObject.SetActive(true);
            var resumeLabel = LegacyOpeningSocialPanel.Copy(resumeRect, "Text");
            resumeLabel.font = font;
            resumeLabel.supportRichText = false;
            resumeLabel.alignment = TextAnchor.MiddleCenter;
            resumeLabel.rectTransform.anchorMin = Vector2.zero;
            resumeLabel.rectTransform.anchorMax = Vector2.one;
            resumeLabel.rectTransform.anchoredPosition = Vector2.zero;
            resumeLabel.rectTransform.sizeDelta = new Vector2(-20, -4);
            LegacyOpeningExpenseDialog.FitLine(resumeLabel, 14, 21);
            resumeFixture = LegacyOpeningSocialPanel.Wire(resumeRect, resumeRect.name, () => enterFixture?.Invoke(dueFixture));
            resumeFixture.gameObject.SetActive(false);

            var weekday = new[] { "星期日", "星期一", "星期二", "星期三", "星期四", "星期五", "星期六" };
            grid = (RectTransform)panel.Find("MonthPanel");
            grid.name = "Days";
            weekdays = (RectTransform)panel.Find("MonthPanelTitle");
            weekdays.name = "Weekdays";
            lines = panel.Find("bg").gameObject;
            for (int col = 0; col < Columns; col++)
            {
                var label = weekdays.GetChild(col).GetComponent<Text>();
                label.name = "Weekday";
                label.text = weekday[col];
            }
            var template = (RectTransform)grid.Find("Day");
            for (int index = 0; index < days.Length; index++)
            {
                // Never clone an initialized button, its callbacks and child bindings belong to a single date.
                var cell = UnityEngine.Object.Instantiate(template, grid, false);
                cell.name = "Day " + index;
                cell.pivot = new Vector2(0, 1);
                var step = new Vector2(grid.rect.width / Columns, grid.rect.height / Rows);
                cell.sizeDelta = step - Vector2.one * 2;
                cell.anchoredPosition = new Vector2(1 + index % Columns * step.x, -1 - index / Columns * step.y);
                foreach (var graphic in cell.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
                var background = cell.GetComponent<Image>();
                artwork[index] = new CalendarArt(cell, OpenCalendarCup);
                Button resultButton = null;
                if (showResult != null || showFpsResult != null)
                {
                    int cellIndex = index;
                    resultButton = cell.gameObject.AddComponent<Button>();
                    resultButton.targetGraphic = background;
                    resultButton.transition = Selectable.Transition.None;
                    resultButton.interactable = false;
                    resultButton.onClick.AddListener(() => OpenDay(cellIndex));
                    BindMatchDetail(cell, cellIndex);
                }
                var number = MoveLabel(cell.Find("Day/Text_Day"), cell, "Day Number", 17, -11, 30, 21, 18);
                var opponent = MoveLabel(cell.Find("clubicon (1)/name"), cell, "Opponent", 77, -117, 150, 23, 18);
                // UICalenderDay binds the opponent's club link, independent of the date's match action.
                int slot = index;
                var competition = artwork[slot].League;
                var competitionLink = competition.gameObject.AddComponent<Button>();
                competitionLink.targetGraphic = competition;
                competitionLink.onClick.AddListener(() => OpenCalendarLeague(competitionLink, slot));
                var opponentLink = opponent.gameObject.AddComponent<Button>();
                opponentLink.targetGraphic = opponent;
                opponentLink.onClick.AddListener(() => OpenCalendarOpponent(opponentLink, slot));
                var kickoff = MoveLabel(cell.Find("clubicon (1)/Text_CompetitionPhase"), cell,
                    "Kickoff", 77, -52, 152, 21, 16);
                number.alignment = opponent.alignment = kickoff.alignment = TextAnchor.MiddleCenter;
                var aiBadge = Rect("AI Schedule", cell, new Vector2(.52f, .67f), new Vector2(.99f, .826f));
                aiBadge.gameObject.AddComponent<Image>().color = new Color(.13f, .18f, .27f, .94f);
                var aiButton = aiBadge.gameObject.AddComponent<Button>();
                int aiIndex = index;
                aiButton.onClick.AddListener(() => OpenAiDay(aiIndex));
                var aiCount = Label("AI Coverage", aiBadge, font, string.Empty, 14, Vector2.zero, Vector2.one);
                days[index] = new DayCell(background, resultButton, number, opponent, kickoff, aiButton, aiCount);
            }
            template.gameObject.SetActive(false);
            template.SetParent(root.transform, false);
            refreshCaptions = BindCaptions(root);
            Close();
        }

        internal void SetFixtureEntry(LegacyOpeningLeague.PlayerFixture fixture, string caption,
            Action<LegacyOpeningLeague.PlayerFixture> enter)
        {
            dueFixture = fixture;
            entryCaption = caption;
            enterFixture = enter;
        }

        internal void Show(LegacyOpeningLeague state, DateTime currentDate)
        {
            refreshCaptions();
            league = state;
            if (cupButton != null)
                cupButton.gameObject.SetActive(league.GetOpeningCups(currentDate.Year).Any());
            completedByOpponent = null;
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
            var bounds = ((RectTransform)root.transform).rect;
            float scale = Mathf.Clamp(Mathf.Min(bounds.width / 1120f, bounds.height / 900f), .1f, 1f);
            LegacyOpeningSocialPanel.PlacePanel(panel, authoredPosition, bounds.size, scale);
            SetStandingsOpen((careerEnd ?? summer2023End ?? spring2023End ?? summer2022End ?? spring2022End ?? summer2021End ?? spring2021End ?? summer2020End ?? spring2020End ?? summer2019End ?? spring2019End ?? summer2018End ?? spring2018End) is { } end ? today == end :
                today >= league.RegularSeasonEndDate && (!summerScheduleActive || today >= league.GetSummerSeasonEndDate(today)));
        }

        internal void Close()
        {
            OnDismissed = null;
            closeCalendarOpponent?.Invoke();
            aiResults?.Close();
            HideMatchDetail();
            archive?.Close();
            root.SetActive(false);
        }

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
                new LegacyManagerTutorialOverlay.Step(LegacyTitleGameSettings.Localize("日程表可以查看最近的比赛安排,每年的1月和7月份是联赛的转会期.",
                    "Check upcoming matches on the calendar. League transfer windows open in January and July."), grid),
                new LegacyManagerTutorialOverlay.Step(LegacyTitleGameSettings.Localize("这里可以切换月份，查看战队未来几个月的比赛安排.",
                    "Switch months to see matches scheduled later in the year."), month),
                new LegacyManagerTutorialOverlay.Step(LegacyTitleGameSettings.Localize("关闭该窗口.",
                    "Close this window."), (RectTransform)close.transform, () => close.onClick.Invoke()));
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

        private RectTransform detail;
        private Action closeCalendarOpponent;
        private const float MeetingHeight = 65;
        private int detailIndex = -1, hoveredDay = -1;
        private bool draggingHistory;
        private Fixture[] meetings;
        private ILookup<int, Fixture> completedByOpponent;
        private ScrollRect historyScroll;
        private Text noMeetings, historyTitle;
        private static Sprite[] leagueIcons;

        private void BindMatchDetail(RectTransform cell, int index)
        {
            var trigger = cell.gameObject.AddComponent<EventTrigger>();
            void Listen(EventTriggerType type, Action<BaseEventData> handler)
            {
                var entry = new EventTrigger.Entry { eventID = type };
                entry.callback.AddListener(data => handler(data));
                trigger.triggers.Add(entry);
            }
            Listen(EventTriggerType.PointerEnter, _ =>
            {
                hoveredDay = index;
                if (!draggingHistory)
                    ShowMatchDetail(index);
            });
            Listen(EventTriggerType.PointerExit, _ =>
            {
                if (hoveredDay == index)
                    hoveredDay = -1;
                if (detailIndex == index && !draggingHistory)
                    HideMatchDetail();
            });

            // A tooltip cannot take over the pointer without hiding its own day. Forward
            // gestures from that day to the original ScrollRect, leaving ordinary clicks intact.
            bool Scrollable() => detailIndex == index && meetings.Length > 2;
            Listen(EventTriggerType.Scroll, data =>
            {
                if (!Scrollable() || data is not PointerEventData pointer || pointer.scrollDelta.y == 0)
                    return;
                historyScroll.StopMovement();
                float range = historyScroll.content.rect.height - historyScroll.viewport.rect.height;
                if (range > 0)
                    historyScroll.verticalNormalizedPosition = Mathf.Clamp01(historyScroll.verticalNormalizedPosition +
                        Mathf.Sign(pointer.scrollDelta.y) * (2 * MeetingHeight / range));
                UpdateHistoryTitle();
            });
            Listen(EventTriggerType.InitializePotentialDrag, data =>
            {
                if (Scrollable())
                    historyScroll.OnInitializePotentialDrag((PointerEventData)data);
            });
            Listen(EventTriggerType.BeginDrag, data =>
            {
                if (!Scrollable() || data is not PointerEventData pointer || pointer.button != PointerEventData.InputButton.Left)
                    return;
                pointer.eligibleForClick = false;
                draggingHistory = true;
                historyScroll.OnBeginDrag(pointer);
            });
            Listen(EventTriggerType.Drag, data =>
            {
                if (detailIndex == index && draggingHistory)
                    historyScroll.OnDrag((PointerEventData)data);
            });
            Listen(EventTriggerType.EndDrag, data =>
            {
                if (detailIndex != index || !draggingHistory)
                    return;
                historyScroll.OnEndDrag((PointerEventData)data);
                draggingHistory = false;
                if (hoveredDay != index)
                    HideMatchDetail();
            });
        }

        private void HideMatchDetail()
        {
            detailIndex = -1;
            draggingHistory = false;
            if (detail != null)
            {
                historyScroll.StopMovement();
                detail.gameObject.SetActive(false);
            }
        }

        private void ShowMatchDetail(int index)
        {
            HideMatchDetail();
            if (dayFixtures[index] is not { Length: 1 } fixtures || !grid.gameObject.activeInHierarchy)
                return;
            var fixture = fixtures[0];
            if (detail == null)
            {
                detail = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/calendar_detail",
                    panel, "Match Detail", font).transform;
                var list = detail.Find("bg/fighthistory");
                noMeetings = Label("No meetings", list, font, "", 20, Vector2.zero, Vector2.one);
                historyScroll = LegacyOpeningCareerMenu.Instantiate("UI/Club/calendar_history",
                    list, "Scroll View", font).GetComponent<ScrollRect>();
                historyScroll.onValueChanged.AddListener(_ => UpdateHistoryTitle());
                historyTitle = detail.Find("bg/history/title").GetComponent<Text>();
                historyTitle.rectTransform.sizeDelta = new Vector2(390, 30);
                foreach (var label in detail.GetComponentsInChildren<Text>(true))
                {
                    label.supportRichText = false;
                    label.resizeTextForBestFit = true;
                    label.resizeTextMinSize = 12;
                    label.resizeTextMaxSize = label.fontSize;
                }
                foreach (var graphic in detail.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
            }
            detailIndex = index;
            detail.gameObject.SetActive(true);
            detail.SetAsLastSibling();
            bool left = index % Columns >= Columns / 2;
            detail.anchorMin = detail.anchorMax = detail.pivot = new Vector2(left ? 0 : 1, .5f);
            detail.anchoredPosition = new Vector2(left ? 8 : -8, 0);
            detail.localScale = Vector3.one * Mathf.Min(1, panel.rect.width * .39f / detail.sizeDelta.x,
                panel.rect.height * .96f / detail.sizeDelta.y);

            BindFixtureCard(league, detail, fixture);
            detail.Find("bg/bg/title").GetComponent<Text>().text = FormatShortDate(fixture.Date, includeTime: true);

            // Archive rows represent maps/games. Count a completed series only once.
            completedByOpponent ??= league.GetMatchArchive(today).Select(game => game.Match).Distinct()
                .Where(match => Winner(league, match).HasValue).ToLookup(match => match.Team2Id);
            meetings = completedByOpponent[fixture.Team2Id].ToArray();
            RefreshMeetings();
        }

        internal static void BindFixtureCard(LegacyOpeningLeague league, RectTransform card, Fixture fixture)
        {
            var icon = card.Find("bg/competition/leagueIcon").GetComponent<Image>();
            string phase = fixture.IsFriendly ? $"BO{fixture.BestOf}" : $"{FixturePhase(league, fixture)} · BO{fixture.BestOf}";
            BindCompetition(league, icon, fixture, phase);
            void Badge(string path, int id)
            {
                var team = league.GetMatchTeam(id);
                LegacyClubBadgeView.BindOriginal(card.Find("bg/team/" + path))
                    .ShowNamedBadge(team.Name, team.BadgeFigure, league.IdentityEditConfig.Colors);
            }
            Badge("clubicon", fixture.Team1Id);
            Badge("clubicon (1)", fixture.Team2Id);
            var score = card.Find("bg/team/vs").GetComponent<Text>();
            score.rectTransform.sizeDelta = new Vector2(125, 54);
            bool started = league.GetFpsGames(fixture).Count > 0 || league.GetLatestMobaGame(fixture) != null;
            score.text = started ? FixtureScoreOrTime(league, fixture) : "VS";
            if (started && !Winner(league, fixture).HasValue)
                score.text += Localize("\n未完赛", "\nIn progress");
            score.color = OutcomeColor(league, fixture);
        }

        private static void BindCompetition(LegacyOpeningLeague league, Image icon, Fixture fixture, string phase)
        {
            var option = league.LeagueOptions.FirstOrDefault(item => item.Id == fixture.CompetitionId);
            if (fixture.IsCup)
            {
                var (_, _, rewards) = league.GetCupPreview(fixture);
                icon.sprite = rewards?.Icon is { Length: > 0 } key ? Resources.Load<Sprite>("UI/cuplogo/" + key) : null;
            }
            else
            {
                leagueIcons ??= Resources.LoadAll<Sprite>("UI/league_logos");
                icon.sprite = fixture.IsFriendly ? null : leagueIcons.FirstOrDefault(item => item.name == option?.Icon);
            }
            // The same competition can reappear in a hover card, a meeting or a daily fixture.
            // Use the matching original background for pale as well as dark cup logos.
            var logo = icon.rectTransform;
            var plate = (RectTransform)logo.parent.Find("Cup Backing");
            if (fixture.IsCup && icon.sprite != null)
            {
                if (plate == null)
                {
                    plate = Rect("Cup Backing", logo.parent, logo.anchorMin, logo.anchorMax);
                    plate.SetSiblingIndex(logo.GetSiblingIndex());
                    plate.gameObject.AddComponent<Image>().raycastTarget = false;
                }
                plate.pivot = logo.pivot;
                plate.anchoredPosition = logo.anchoredPosition;
                plate.sizeDelta = logo.sizeDelta + Vector2.one * 2;
                LegacyOpeningCupView.BindCupBackground(plate.GetComponent<Image>(), icon.sprite.name);
            }
            else if (plate != null)
                plate.GetComponent<Image>().enabled = false;
            icon.enabled = icon.sprite != null;
            icon.preserveAspect = true;
            icon.transform.Find("name").GetComponent<Text>().text = fixture.IsCup ? league.GetCupMatchLabels(fixture).Name :
                fixture.IsFriendly ? Localize("友谊赛", "Friendly") : option?.DisplayName ?? Localize("联赛", "League");
            icon.transform.Find("phase").GetComponent<Text>().text = phase;
        }
        private static int? Winner(LegacyOpeningLeague league, Fixture match) =>
            league.GetFpsMatchResult(match)?.WinnerTeamId ?? league.GetMobaResult(match)?.WinnerTeamId;

        private static Color OutcomeColor(LegacyOpeningLeague league, Fixture match) => Winner(league, match) is not int winner ? Color.white :
            winner == league.PlayerTeam.Id ? new Color32(166, 240, 101, 255) : new Color32(232, 90, 74, 255);

        private void UpdateHistoryTitle()
        {
            if (detailIndex < 0 || meetings == null)
                return;
            int total = meetings.Length;
            int first = Mathf.Clamp(Mathf.RoundToInt(historyScroll.content.anchoredPosition.y / MeetingHeight),
                0, Math.Max(0, total - 2));
            string range = total > 2 ? $" {first + 1}–{first + 2}/{total}" : "";
            historyTitle.text = Localize("已完赛交锋", "Completed meetings") + range + (total > 2
                ? Localize(" · 滚轮或拖动", " · Scroll or drag") : "");
        }

        private void RefreshMeetings()
        {
            noMeetings.gameObject.SetActive(meetings.Length == 0);
            noMeetings.text = Localize("暂无交锋记录", "No completed meetings");
            var content = historyScroll.content;
            while (content.childCount < Math.Max(2, meetings.Length))
            {
                int index = content.childCount;
                var item = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/calendar_meeting",
                    content, "Meeting " + index, font).transform;
                item.anchorMin = item.anchorMax = new Vector2(.5f, 1);
                item.pivot = new Vector2(.5f, .5f);
                item.localScale = Vector3.one * .95f;
                item.anchoredPosition = new Vector2(0, -(index + .5f) * MeetingHeight);
                foreach (var image in item.GetComponentsInChildren<Graphic>(true))
                    image.raycastTarget = false;
                foreach (var label in item.GetComponentsInChildren<Text>(true))
                {
                    label.supportRichText = false;
                    label.resizeTextForBestFit = true;
                    label.resizeTextMinSize = 12;
                    label.resizeTextMaxSize = label.fontSize;
                }
            }
            content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, MeetingHeight * meetings.Length);
            historyScroll.StopMovement();
            content.anchoredPosition = Vector2.zero;
            historyScroll.gameObject.SetActive(meetings.Length > 0);
            UpdateHistoryTitle();
            for (int index = 0; index < content.childCount; index++)
            {
                var row = content.GetChild(index);
                row.gameObject.SetActive(index < meetings.Length);
                if (index >= meetings.Length)
                    continue;
                var match = meetings[index];
                row.Find("Text").GetComponent<Text>().text = league.GetMatchTeam(match.Team1Id).Name;
                row.Find("Text (2)").GetComponent<Text>().text = league.GetMatchTeam(match.Team2Id).Name;
                var score = row.Find("vs").GetComponent<Text>();
                score.color = OutcomeColor(league, match);
                score.text = FixtureScoreOrTime(league, match);
                BindCompetition(league, row.Find("leagueIcon").GetComponent<Image>(), match,
                    $"{FormatDate(match.Date)} · BO{match.BestOf}");
            }
        }

        private void OpenCalendarCup(LegacyOpeningLeague.OpeningCup cup)
        {
            HideMatchDetail();
            OnCupDay?.Invoke(cup);
        }

        private void OpenCalendarLeague(Button source, int index)
        {
            // UICompetitionIcon links the abbreviation to the competition, separately from playing the match.
            if (closeCalendarOpponent != null || !source.isActiveAndEnabled || !source.IsInteractable() ||
                !grid.gameObject.activeInHierarchy || dayFixtures[index] is not { Length: 1 } fixtures ||
                !fixtures[0].RegularFixture.HasValue)
                return;
            LegacyTitleSettingsView.PlayClick();
            SetStandingsOpen(true, fixtures[0].Date.Date);
        }

        private void OpenCalendarOpponent(Button source, int index)
        {
            if (closeCalendarOpponent != null || !source.isActiveAndEnabled || !source.IsInteractable() ||
                !grid.gameObject.activeInHierarchy || dayFixtures[index] is not { Length: 1 } fixtures)
                return;
            HideMatchDetail();
            LegacyTitleSettingsView.PlayClick();
            closeCalendarOpponent = LegacyOpeningCupView.OpenClubLink(source, panel, "Calendar Team", league, today,
                fixtures[0].Team2Id, null, () => closeCalendarOpponent = null);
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
            {
                if (artwork[index].Edition is { } edition)
                    OnCupDay?.Invoke(edition);
                return;
            }

            title.text = Localize("当日赛程", "Daily schedule");
            standingsToggleLabel.text = Localize("赛程", "Fixtures");
            SetCalendarVisible(false);
            matchDay ??= new LegacyOpeningMatchDayView(panel, font, OpenResult);
            matchDay.SetFixtureEntry(dueFixture, entryCaption);
            matchDay.Show(league, fixtures);
        }

        private void OpenResult(LegacyOpeningLeague.PlayerFixture fixture)
        {
            if (league.GameType == LegacyOpeningConfig.Game.FPS)
            {
                var fps = league.GetFpsMatchResult(fixture);
                if (fps != null && showFpsResult?.Invoke(fps) == true)
                    Close();
                else if (fps == null && fixture == dueFixture)
                    enterFixture?.Invoke(fixture);
                return;
            }
            var result = league.GetLatestMobaGame(fixture);
            if (result != null && showResult?.Invoke(result) == true)
                Close();
            else if (result == null && fixture == dueFixture)
                enterFixture?.Invoke(fixture);
        }

        private void OpenAiDay(int index)
        {
            var day = CalendarStart().AddDays(index);
            aiResultsOpen = true;
            title.text = Localize("同日赛程", "Other matches");
            standingsToggleLabel.text = Localize("返回日历", "Calendar");
            SetCalendarVisible(false);
            monthTitle.gameObject.SetActive(true);
            monthTitle.text = LegacyTitleGameSettings.FormatDate(day);
            aiResults ??= new LegacyOpeningAiResultsView(panel, font);
            aiResults.Show(league, day, today);
        }

        internal Action<DateTime, int> OnWorldCup { get; set; }
        private void OpenWorldCup()
        {
            SetStandingsOpen(false);
            title.text = Localize("世界赛", "World cups");
            standingsToggleLabel.text = Localize("赛程", "Fixtures");
            SetCalendarVisible(false);
            worldCup ??= new LegacyOpeningWorldCupView(panel, font, (day, id) => OnWorldCup?.Invoke(day, id));
            worldCup.Show(league, today);
        }

        private void ToggleStandings() =>
            SetStandingsOpen(!standingsOpen && !aiResultsOpen && matchDay?.IsOpen != true && worldCup?.IsOpen != true);

        private void SetStandingsOpen(bool open, DateTime? competitionDay = null)
        {
            aiResultsOpen = false;
            aiResults?.Close();
            matchDay?.Close();
            worldCup?.Close();
            standingsOpen = open;
            panel.Find("Open Match Archive")?.gameObject.SetActive(!open);
            if (cupButton != null)
                cupButton.gameObject.SetActive(!open && league.GetOpeningCups(today.Year).Any());
            title.text = open ? Localize("联赛积分榜", "Standings") : Localize("俱乐部赛程", "Club schedule");
            standingsToggleLabel.text = open ? Localize("返回日历", "Calendar") : Localize("积分榜", "Standings");
            SetCalendarVisible(!open);
            if (open)
            {
                standings ??= new LegacyOpeningStandingsView(panel, font, league.Teams.Count, title, OpenResult,
                    fixture => enterFixture?.Invoke(fixture));
                var cutoff = competitionDay ?? month.AddMonths(1).AddDays(-1);
                var tableDay = cutoff < today ? cutoff : today;
                var table = league.GetStandings(tableDay);
                if (league.GameType == LegacyOpeningConfig.Game.FPS)
                {
                    var fpsRegular = league.GetActiveRegularFixtures(tableDay);
                    bool fpsSeasonComplete = tableDay > fpsRegular[^1].Date.Date && table.SettledMatches == fpsRegular.Count;
                    string fpsNextSeason = null;
                    if (fpsSeasonComplete)
                    {
                        var (fpsMembership, fpsPlayoff) = league.GetFpsPostseason(tableDay, today);
                        if (fpsMembership is { } fpsNext)
                            fpsNextSeason = NextSeasonCaption(LegacyTitleGameSettings.FormatDate(fpsNext.StartsOn), league.GetDomesticLeagueName(fpsNext.LeagueId));
                        else if (fpsPlayoff != null)
                            fpsNextSeason = PlayoffCaption(fpsPlayoff);
                    }
                    if (table.SeasonId != league.RegularFixtures[0].SeasonId)
                    {
                        title.text = SeasonHeading(tableDay.Year, table.SeasonId / 1000 % 1000 == 0, true);
                    }
                    standings.Show(league, table, dueFixture, entryCaption, null, fpsNextSeason, fpsSeasonComplete);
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
                    title.text = CareerTitle(tableDay, true);
                else if (summer2023)
                    title.text = SeasonHeading(2023, false, true);
                else if (spring2023)
                    title.text = SeasonHeading(2023, true, true);
                else if (summer2022)
                    title.text = SeasonHeading(2022, false, true);
                else if (spring2022)
                    title.text = SeasonHeading(2022, true, true);
                else if (summer2021)
                    title.text = SeasonHeading(2021, false, true);
                else if (spring2021)
                    title.text = SeasonHeading(2021, true, true);
                else if (summer2020)
                    title.text = SeasonHeading(2020, false, true);
                else if (spring2020)
                    title.text = SeasonHeading(2020, true, true);
                else if (summer2019)
                    title.text = SeasonHeading(2019, false, true);
                else if (spring2019)
                    title.text = SeasonHeading(2019, true, true);
                else if (summer2018)
                    title.text = SeasonHeading(2018, false, true);
                else if (spring2018)
                    title.text = SeasonHeading(2018, true, true);
                else if (summer)
                    title.text = Localize("次季联赛积分榜", "Next season standings");
                var closing = league.GetRegularSeasonResult(table);
                string nextSeason = null;
                if (closing.HasValue && league.GetNextSeasonMembership(today) is { } membership)
                {
                    string division = league.GetDomesticLeagueName(membership.LeagueId);
                    nextSeason = NextSeasonCaption(LegacyTitleGameSettings.FormatShortDate(membership.StartsOn), division);
                }
                else if (closing.HasValue &&
                    league.GetPromotionPlayoff() is { } playoff)
                    nextSeason = FormattableString.Invariant($"{playoff.PlayoffName} {LegacyTitleGameSettings.FormatShortDate(playoff.Date)} {league.GetMatchTeam(playoff.Team2Id).Name}");
                bool summerComplete = summer && tableDay >= league.GetSummerSeasonEndDate(tableDay) &&
                    table.SettledMatches == league.GetNextSeasonFixtures(tableDay).Count;
                if (summerComplete)
                {
                    if (league.GetWinterMembership(today) is { } winter)
                    {
                        string division = league.GetDomesticLeagueName(winter.LeagueId);
                        nextSeason = NextSeasonCaption(LegacyTitleGameSettings.FormatDate(winter.StartsOn), division);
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
                        nextSeason = NextSeasonCaption(LegacyTitleGameSettings.FormatShortDate(summerEntry.StartsOn), league.GetDomesticLeagueName(summerEntry.LeagueId));
                    else if (league.GetSpring2018Playoff() is { } springPlayoff)
                        nextSeason = PlayoffCaption(springPlayoff);
                }

                bool summer2018Complete = summer2018 && tableDay >= league.GetSummer2018EndDate(tableDay) &&
                    table.SettledMatches == league.GetActiveRegularFixtures(tableDay).Count;
                if (summer2018Complete)
                {
                    if (league.GetSpring2019Membership(today) is { } springEntry)
                        nextSeason = NextSeasonCaption(LegacyTitleGameSettings.FormatDate(springEntry.StartsOn), league.GetDomesticLeagueName(springEntry.LeagueId));
                    else if (league.GetSummer2018Playoff() is { } summerPlayoff)
                        nextSeason = PlayoffCaption(summerPlayoff);
                }

                bool spring2019Complete = spring2019 && tableDay >= league.GetSpring2019EndDate(tableDay) &&
                    table.SettledMatches == league.GetActiveRegularFixtures(tableDay).Count;
                if (spring2019Complete)
                {
                    if (league.GetSummer2019Membership(today) is { } summerEntry)
                        nextSeason = NextSeasonCaption(LegacyTitleGameSettings.FormatShortDate(summerEntry.StartsOn), league.GetDomesticLeagueName(summerEntry.LeagueId));
                    else if (league.GetSpring2019Playoff() is { } springPlayoff)
                        nextSeason = PlayoffCaption(springPlayoff);
                }

                bool summer2019Complete = summer2019 && tableDay >= league.GetSummer2019EndDate(tableDay) &&
                    table.SettledMatches == league.GetActiveRegularFixtures(tableDay).Count;
                if (summer2019Complete)
                {
                    if (league.GetSpring2020Membership(today) is { } springEntry)
                        nextSeason = NextSeasonCaption(LegacyTitleGameSettings.FormatDate(springEntry.StartsOn), league.GetDomesticLeagueName(springEntry.LeagueId));
                    else if (league.GetSummer2019Playoff() is { } summer2019Playoff)
                        nextSeason = PlayoffCaption(summer2019Playoff);
                }

                bool spring2020Complete = spring2020 && tableDay >= league.GetSpring2020EndDate(tableDay) &&
                    table.SettledMatches == league.GetActiveRegularFixtures(tableDay).Count;
                if (spring2020Complete)
                {
                    if (league.GetSummer2020Membership(today) is { } summerEntry)
                        nextSeason = NextSeasonCaption(LegacyTitleGameSettings.FormatShortDate(summerEntry.StartsOn), league.GetDomesticLeagueName(summerEntry.LeagueId));
                    else if (league.GetSpring2020Playoff() is { } spring2020Playoff)
                        nextSeason = PlayoffCaption(spring2020Playoff);
                }

                bool summer2020Complete = summer2020 && tableDay >= league.GetSummer2020EndDate(tableDay) &&
                    table.SettledMatches == league.GetActiveRegularFixtures(tableDay).Count;
                if (summer2020Complete)
                {
                    if (league.GetSpring2021Membership(today) is { } springEntry)
                        nextSeason = NextSeasonCaption(LegacyTitleGameSettings.FormatDate(springEntry.StartsOn), league.GetDomesticLeagueName(springEntry.LeagueId));
                    else if (league.GetSummer2020Playoff() is { } summer2020Playoff)
                        nextSeason = PlayoffCaption(summer2020Playoff);
                }
                bool spring2021Complete = spring2021 && tableDay >= league.GetSpring2021EndDate(tableDay) &&
                    table.SettledMatches == league.GetActiveRegularFixtures(tableDay).Count;
                if (spring2021Complete)
                {
                    if (league.GetSummer2021Membership(today) is { } summerEntry)
                        nextSeason = NextSeasonCaption(LegacyTitleGameSettings.FormatShortDate(summerEntry.StartsOn), league.GetDomesticLeagueName(summerEntry.LeagueId));
                    else if (league.GetSpring2021Playoff() is { } spring2021Playoff)
                        nextSeason = PlayoffCaption(spring2021Playoff);
                }

                bool summer2021Complete = summer2021 && tableDay >= league.GetSummer2021EndDate(tableDay) &&
                    table.SettledMatches == league.GetActiveRegularFixtures(tableDay).Count;
                if (summer2021Complete)
                {
                    if (league.GetSpring2022Membership(today) is { } springEntry)
                        nextSeason = NextSeasonCaption(LegacyTitleGameSettings.FormatDate(springEntry.StartsOn), league.GetDomesticLeagueName(springEntry.LeagueId));
                    else if (league.GetSummer2021Playoff() is { } summer2021Playoff)
                        nextSeason = PlayoffCaption(summer2021Playoff);
                }

                bool spring2022Complete = spring2022 && tableDay >= league.GetSpring2022EndDate(tableDay) &&
                    table.SettledMatches == league.GetActiveRegularFixtures(tableDay).Count;
                if (spring2022Complete)
                {
                    if (league.GetSummer2022Membership(today) is { } summerEntry)
                        nextSeason = NextSeasonCaption(LegacyTitleGameSettings.FormatShortDate(summerEntry.StartsOn), league.GetDomesticLeagueName(summerEntry.LeagueId));
                    else if (league.GetSpring2022Playoff() is { } spring2022Playoff)
                        nextSeason = PlayoffCaption(spring2022Playoff);
                }

                bool summer2022Complete = summer2022 && tableDay >= league.GetSummer2022EndDate(tableDay) &&
                    table.SettledMatches == league.GetActiveRegularFixtures(tableDay).Count;
                if (summer2022Complete)
                {
                    if (league.GetSpring2023Membership(today) is { } springEntry)
                        nextSeason = NextSeasonCaption(LegacyTitleGameSettings.FormatDate(springEntry.StartsOn), league.GetDomesticLeagueName(springEntry.LeagueId));
                    else if (league.GetSummer2022Playoff() is { } summer2022Playoff)
                        nextSeason = PlayoffCaption(summer2022Playoff);
                }

                bool spring2023Complete = spring2023 && tableDay >= league.GetSpring2023EndDate(tableDay) &&
                    table.SettledMatches == league.GetActiveRegularFixtures(tableDay).Count;
                if (spring2023Complete)
                {
                    if (league.GetSummer2023Membership(today) is { } summerEntry)
                        nextSeason = NextSeasonCaption(LegacyTitleGameSettings.FormatShortDate(summerEntry.StartsOn), league.GetDomesticLeagueName(summerEntry.LeagueId));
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
                        nextSeason = NextSeasonCaption(LegacyTitleGameSettings.FormatDate(nextEntry.StartsOn), league.GetDomesticLeagueName(nextEntry.LeagueId));
                    else if ((summer2023Complete ? league.GetSummer2023Playoff() : league.GetCareerSeasonPlayoff(tableDay)) is { } playoff)
                        nextSeason = PlayoffCaption(playoff);
                }
                standings.Show(league, table, dueFixture, entryCaption, closing, nextSeason,
                    summerComplete || spring2018Complete || summer2018Complete ||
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

        private static string NextSeasonCaption(string start, string division) =>
            Localize($"下季 {start} 参赛 {division}", $"Next season  {start} · {division}");

        private static string SeasonHeading(int year, bool spring, bool table)
        {
            string split = spring ? Localize("春季", "Spring ") : Localize("夏季", "Summer ");
            return $"{year} {split}" + (table ? Localize("积分榜", "standings") : Localize("赛程", "schedule"));
        }

        private string PlayoffCaption(LegacyOpeningLeague.PlayerFixture fixture)
        {
            var result = league.GetMobaResult(fixture);
            string outcome = result == null ? string.Empty : result.WinnerTeamId == league.PlayerTeam.Id ? Localize(" · 胜", " · W") : Localize(" · 负", " · L");
            return FormattableString.Invariant(
                $"{fixture.PlayoffName} {LegacyTitleGameSettings.FormatShortDate(fixture.Date)} {league.GetMatchTeam(fixture.Team2Id).Name}{outcome}");
        }

        private void SetCalendarVisible(bool visible)
        {
            HideMatchDetail();
            resumeFixture.gameObject.SetActive(false);
            grid.gameObject.SetActive(visible);
            weekdays.gameObject.SetActive(visible);
            clock.SetActive(visible);
            lines.SetActive(visible);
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

        private string CareerTitle(DateTime day, bool table)
        {
            DateTime start = league.GetCareerSeasonStart(day);
            return SeasonHeading(start.Year, start.DayOfYear == 1, table);
        }

        private void Refresh()
        {
            HideMatchDetail();
            bool isFps = league.GameType == LegacyOpeningConfig.Game.FPS;
            bool showEntry = dueFixture != null && month == MonthOf(today);
            resumeFixture.gameObject.SetActive(showEntry);
            if (showEntry)
            {
                var opponent = league.GetMatchTeam(dueFixture.Team2Id);
                resumeFixture.name = isFps ? "Resume FPS Fixture" : "Resume MOBA Fixture";
                int game = isFps ? league.GetFpsGames(dueFixture).Count + 1 : league.GetNextMobaGameNumber(dueFixture);
                string progress = dueFixture.BestOf == 1 ? "" : isFps ?
                    Localize($" · 第{game}图", $" · Map {game}") :
                    Localize($" · 第{game}/{dueFixture.BestOf}局", $" · Game {game}/{dueFixture.BestOf}");
                resumeFixture.GetComponentInChildren<Text>().text = FormattableString.Invariant(
                    $"{FormatShortDate(dueFixture.Date, includeTime: true)} · {opponent.Name} · BO{dueFixture.BestOf}{progress} · {entryCaption}");
            }
            var displayedDay = month == MonthOf(today) ? today : month;
            title.text = displayedDay >= league.FirstCareerSeasonStartDate ? CareerTitle(displayedDay, false) :
                summer2023ScheduleActive && month >= MonthOf(league.Summer2023StartDate) ? SeasonHeading(2023, false, false) :
                spring2023ScheduleActive && month >= MonthOf(league.Spring2023StartDate) ? SeasonHeading(2023, true, false) :
                summer2022ScheduleActive && month >= MonthOf(league.Summer2022StartDate) ? SeasonHeading(2022, false, false) :
                spring2022ScheduleActive && month >= MonthOf(league.Spring2022StartDate) ? SeasonHeading(2022, true, false) :
                summer2021ScheduleActive && month >= MonthOf(league.Summer2021StartDate) ? SeasonHeading(2021, false, false) :
                spring2021ScheduleActive && month >= MonthOf(league.Spring2021StartDate) ? SeasonHeading(2021, true, false) :
                summer2020ScheduleActive && month >= MonthOf(league.Summer2020StartDate) ? SeasonHeading(2020, false, false) :
                spring2020ScheduleActive && month >= MonthOf(league.Spring2020StartDate) ? SeasonHeading(2020, true, false) :
                summer2019ScheduleActive && month >= MonthOf(league.Summer2019StartDate) ? SeasonHeading(2019, false, false) :
                spring2019ScheduleActive && month >= MonthOf(league.Spring2019StartDate) ? SeasonHeading(2019, true, false) :
                summer2018ScheduleActive && month >= MonthOf(league.Summer2018StartDate) ? SeasonHeading(2018, false, false) :
                spring2018ScheduleActive && month >= MonthOf(league.WinterSeasonStartDate) ? SeasonHeading(2018, true, false) :
                summerScheduleActive && month >= MonthOf(league.NextSeasonStartDate) ? Localize("次季赛程", "Next season schedule") : Localize("俱乐部赛程", "Club schedule");
            monthTitle.text = month.ToString(Localize("yyyy年 M月", "MMMM yyyy"), CultureInfo.InvariantCulture);
            previous.interactable = month > firstMonth;
            next.interactable = month < lastMonth;
            var start = CalendarStart();
            var entries = league.CalendarCupEntries(month.Year);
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
                    cell.AiCount.text = Localize("其他 ", "Other ") + FormattableString.Invariant($"{settled}/{aiFixtures.Length}");
                }
                var fixtures = activeDay ? league.GetScheduledPlayerFixtures(day).ToArray() : Array.Empty<LegacyOpeningLeague.PlayerFixture>();
                dayFixtures[index] = fixtures;
                var fixture = fixtures.FirstOrDefault();
                // An empty day or a multi-match count must never intercept the date button.
                cell.Opponent.raycastTarget = fixtures.Length == 1;
                cell.Opponent.GetComponent<Button>().enabled = fixtures.Length == 1;
                var competition = artwork[index].League;
                bool linked = fixtures.Length == 1 && fixture.RegularFixture.HasValue;
                competition.raycastTarget = competition.GetComponent<Button>().enabled = linked;
                bool hasResult = fixture != null && (isFps ?
                    showFpsResult != null && league.GetFpsMatchResult(fixture) != null :
                    league.GetLatestMobaGame(fixture) != null);
                bool canEnter = fixture != null && fixture == dueFixture && !hasResult;
                var edition = inMonth ? entries.FirstOrDefault(cup => cup.FirstDay.Date <= day && day <= cup.LastDay.Date) : null;
                artwork[index].SetDate(day, today, inMonth, league.ContractMarket.WindowOpen(day), edition,
                    fixture != null, OnCupDay != null);
                DrawMatch(artwork[index], cell.Kickoff, fixture, fixtures.Length, aiFixtures.Length > 0);
                if (cell.ResultButton != null)
                {
                    bool cupDay = fixtures.Length == 0 && artwork[index].Edition != null && OnCupDay != null;
                    cell.Background.raycastTarget = fixtures.Length > 0 || cupDay;
                    cell.ResultButton.interactable = fixtures.Length > 1 || hasResult || canEnter || cupDay;
                }
                cell.Number.color = inMonth ? Color.white : Muted;
                cell.Number.text = day.Day.ToString(CultureInfo.InvariantCulture);
                if (fixtures.Length > 1)
                {
                    int settled = fixtures.Count(match => isFps ? league.GetFpsMatchResult(match) != null :
                        league.GetMobaResult(match) != null);
                    artwork[index].League.text = string.Join("/", fixtures.Select(item => $"BO{item.BestOf}").Distinct());
                    cell.Opponent.text = Localize($"当日 {fixtures.Length} 场", $"{fixtures.Length} matches");
                    cell.Kickoff.text = Localize("已完赛 ", "Completed ") + $"{settled}/{fixtures.Length}";
                }
                else
                {
                    cell.Opponent.text = fixture == null ? string.Empty : league.GetMatchTeam(fixture.Team2Id).Name;
                    // Finished scores have their own coloured Text_Score next to the crest.
                    // For an unfinished series the kickoff line still shows its current tally.
                    string time = fixture == null ? string.Empty : artwork[index].Score.gameObject.activeSelf
                        ? fixture.Date.ToString("HH:mm", CultureInfo.InvariantCulture) : FixtureScoreOrTime(league, fixture);
                    cell.Kickoff.text = fixture == null ? string.Empty : time + " · " + FixturePhase(league, fixture);
                }
                MarkLink(competition, linked);
                MarkLink(cell.Opponent, fixtures.Length == 1);
            }
        }

        // The original TMP links are italic and underlined. The converted Text has
        // no underline style, so draw only as far as the caption, never across the cell.
        private static void MarkLink(Text label, bool linked)
        {
            label.fontStyle = linked ? FontStyle.Italic : FontStyle.Normal;
            var line = (RectTransform)label.transform.Find("Underline");
            if (!linked)
            {
                if (line != null)
                    line.gameObject.SetActive(false);
                return;
            }
            if (line == null)
            {
                var bottom = new Vector2(.5f, 0);
                line = Rect("Underline", label.transform, bottom, bottom);
                var graphic = line.gameObject.AddComponent<Image>();
                graphic.color = label.color;
                graphic.raycastTarget = false;
            }
            line.anchoredPosition = new Vector2(0, 2);
            line.sizeDelta = new Vector2(Mathf.Min(label.preferredWidth, label.rectTransform.rect.width), 1.25f);
            line.gameObject.SetActive(true);
        }

        internal static string FixtureScoreOrTime(LegacyOpeningLeague league, LegacyOpeningLeague.PlayerFixture fixture)
        {
            if (fixture.BestOf > 1 && league.GetFpsGames(fixture).Count > 0)
            {
                var (player, opponent) = league.GetFpsSeriesScore(fixture);
                return FormattableString.Invariant($"{player}-{opponent}");
            }
            if (league.GetFpsMatchResult(fixture) is { } fps)
                return FormattableString.Invariant($"{fps.PlayerRounds}-{fps.OpponentRounds}");
            if (league.GetLatestMobaGame(fixture) == null)
                return fixture.Date.ToString("HH:mm", CultureInfo.InvariantCulture);
            var (blue, red) = league.GetMobaSeriesScore(fixture);
            return FormattableString.Invariant($"{blue}-{red}");
        }

        internal static string FixturePhase(LegacyOpeningLeague league, LegacyOpeningLeague.PlayerFixture fixture) =>
            fixture.IsCup ? league.GetCupMatchLabels(fixture).Round :
                fixture.RegularFixture is { } regular ? Localize($"联赛第 {regular.RoundIndex + 1} 轮", $"League round {regular.RoundIndex + 1}") :
                fixture.IsPromotionPlayoff ? Localize(fixture.PlayoffName,
                    fixture.IsRelegationPlayoff ? "Relegation playoff" : "Promotion playoff") : Localize("友谊赛", "Friendly");

        private static DateTime MonthOf(DateTime value) => new(value.Year, value.Month, 1);

        private static Button MakeButton(string name, Transform parent, Font font, string caption, float left, float right,
            Action click)
        {
            var tabs = parent.Find("UICenter/TabsBg");
            var rect = LegacyOpeningSocialPanel.Clone(tabs.Find("Btn_Select"), parent, name);
            // Btn_Select is a translucent highlight. Its original TabsBg keeps the text
            // legible against the light and dark sections of the blurred clubhouse.
            var background = rect.GetComponent<Image>();
            var strip = tabs.GetComponent<Image>();
            background.sprite = strip.sprite;
            background.type = strip.type;
            background.color = strip.color;
            rect.anchorMin = new Vector2(left, .942f);
            rect.anchorMax = new Vector2(right, .986f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var label = LegacyOpeningSocialPanel.Clone(tabs.Find("1 (0)/Text"), rect, "Label");
            label.anchorMin = Vector2.zero;
            label.anchorMax = Vector2.one;
            label.offsetMin = label.offsetMax = Vector2.zero;
            var text = label.GetComponent<Text>();
            text.font = font;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            text.text = caption;
            LegacyOpeningExpenseDialog.FitLine(text, 12, 20);
            return LegacyOpeningSocialPanel.Wire(rect, name, click);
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
