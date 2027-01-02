using System;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Fixture = ESportsClub.Club.LegacyOpeningLeague.PlayerFixture;
using Match = ESportsClub.Club.LegacyRegularSchedule.Fixture;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Panel = ESportsClub.Club.LegacyOpeningSocialPanel;
using static ESportsClub.Club.LegacyOpeningScheduleView;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningStandingsView
    {
        private static readonly Color HeaderText = new(0.68f, 0.76f, 0.83f, 1f);
        private static readonly Color PlayerText = new Color32(111, 255, 243, 255);

        private readonly RectTransform root;
        private readonly Text coverage, seasonResult, rankingTitle, scheduleTitle;
        private readonly Text[][] rows;
        private readonly Text[] header;
        private static readonly string[] Chinese = { "排名", "俱乐部", "胜", "平", "负", "积分", "胜率" };
        private static readonly string[] EnglishHeaders = { "Rank", "Club", "W", "D", "L", "Pts", "Win %" };
        private readonly LegacyClubBadgeView[] badges;
        private readonly Text roundTitle, roundDate;
        private readonly Text[][] matches;
        private readonly string[] roundScores;
        private readonly Button previous, next, report, prepare;
        private readonly bool archive, reportAvailable;
        private Action closeClub;
        private Match[][] rounds;
        private int roundIndex;
        private LegacyOpeningLeague league;
        private LegacyOpeningLeague.TransferDivision viewedDivision;
        private DateTime throughDate;
        private Fixture due, current;

        internal LegacyOpeningStandingsView(Transform parent, Font font, int teamCount, Text title,
            Action<Fixture> openReport, Action<Fixture> enter)
        {
            this.font = font;
            archive = enter == null;
            reportAvailable = openReport != null;
            scheduleTitle = title;
            root = Panel.LoadPanel("league_competition", parent, "League Standings", font);
            root.anchoredPosition = Vector2.zero;
            tabs = parent.Find("UICenter/TabsBg");
            tabs.SetParent(root, false);
            tabs.gameObject.SetActive(true);
            string[] sections = { "Home", "Schedule", "Stat", "About" };
            pages = sections.Select(name => root.Find(name).gameObject).ToArray();
            for (int i = 0; i < pages.Length; i++)
            {
                int index = i;
                var tab = Panel.Wire(tabs.Find($"1 ({i})"), "Competition " + sections[i], () => SelectTab(index));
                tab.GetComponent<LayoutElement>().minWidth = 160;
                tabText[i] = tab.GetComponentInChildren<Text>(true);
            }
            var ranking = root.Find("Home/TeamRank");
            // UICompetitionHome has two sibling nodes named Title: the caption and the column group.
            var heading = ranking.Cast<Transform>().Single(child => child.name == "Title" && child.Find("PTS") != null);
            rankingTitle = ranking.Cast<Transform>().Single(child => child.name == "Title" && child != heading).GetComponent<Text>();
            rankingTitle.name = "Season Standings Heading";
            LegacyOpeningExpenseDialog.FitLine(rankingTitle, 13, 23);
            heading.name = "Standings Header";
            header = new[] { "POS", "TEAM", "W", "D", "L", "PTS", "rate" }
                .Select(key => Panel.Copy(heading, key)).ToArray();
            var names = new[] { "Rank", "Team", "Wins", "Draws", "Losses", "Points", "Win Rate" };
            for (int i = 0; i < header.Length; i++)
            {
                header[i].name = names[i];
                header[i].color = HeaderText;
                header[i].fontStyle = FontStyle.Normal;
                header[i].resizeTextMaxSize = 17;
            }
            var scroll = ranking.Find("Rank").GetComponent<ScrollRect>();
            rows = new Text[teamCount][];
            badges = new LegacyClubBadgeView[teamCount];
            float height = Mathf.Min(40.6f, 493f / teamCount);
            Panel.SetHeight(scroll.content, height * teamCount);
            Panel.Place(scroll.transform, 7, 64, 396, height * teamCount + 1);
            scroll.horizontal = false;
            scroll.vertical = false;
            for (int i = 0; i < teamCount; i++)
            {
                var row = Panel.Clone(scroll.transform.Find("RankItem"), scroll.content, "Standing " + (i + 1));
                Panel.Place(row, 0, height * i, 396, height);
                var icon = row.Find("clubicon");
                badges[i] = LegacyClubBadgeView.BindOriginal(icon);
                rows[i] = new[] { "rank", "clubicon/name", "w", "d", "l", "p", "rate" }
                    .Select(key => Panel.Copy(row, key)).ToArray();
                for (int j = 0; j < names.Length; j++)
                    rows[i][j].name = names[j];
                foreach (var text in rows[i])
                {
                    text.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 28);
                    text.resizeTextMaxSize = 19;
                }
                rows[i][1].alignment = TextAnchor.MiddleLeft;
                // Player club names can take two lines. Keep tags literal on every page.
                rows[i][1].supportRichText = false;
                LegacyOpeningExpenseDialog.FitLine(rows[i][1], 11, 19);
                int slot = i;
                var name = rows[i][1];
                name.raycastTarget = true;
                var link = name.gameObject.AddComponent<Button>();
                link.targetGraphic = name;
                link.onClick.AddListener(() => OpenClub(link, slot));
            }
            coverage = Footer("Standings Coverage", 627, 67);
            coverage.color = HeaderText;
            coverage.resizeTextMaxSize = 17;
            seasonResult = Footer("Regular Season Result", 698, 87);
            seasonResult.color = PlayerText;
            seasonResult.resizeTextMinSize = 15;
            seasonResult.resizeTextMaxSize = 19;
            seasonResult.resizeTextForBestFit = true;
            var fixtures = root.Find("Home/Matchs");
            var controls = fixtures.Find("Time_Round");
            previous = Panel.Wire(controls.Find("BtnLastRound"), "Previous League Round", () => MoveRound(-1));
            next = Panel.Wire(controls.Find("BtnNextRound"), "Next League Round", () => MoveRound(1));
            roundTitle = Panel.Copy(controls, "Text");
            roundTitle.name = "League Round";
            roundTitle.alignment = TextAnchor.MiddleLeft;
            roundDate = Label("League Round Date", controls, font, "", 18, Vector2.zero, Vector2.one);
            Panel.Place(roundDate.transform, -183, 0, 226, 42);
            roundDate.color = HeaderText;
            var list = fixtures.GetComponent<ScrollRect>();
            list.horizontal = false;
            list.vertical = true;
            list.scrollSensitivity = 35;
            matches = new Text[teamCount / 2][];
            roundScores = new string[matches.Length];
            for (int i = 0; i < matches.Length; i++)
            {
                var row = Panel.Clone(fixtures.Find("MatchItem"), list.content, "League Match " + (i + 1));
                Panel.Place(row, 0, i * 39, 566, 38);
                matches[i] = new[] { Panel.Copy(row, "Text"), Panel.Copy(row, "Text (1)"), Panel.Copy(row, "Text (2)") };
                matches[i][0].name = "First Club";
                matches[i][1].name = "Round Score";
                matches[i][1].resizeTextMaxSize = 19;
                matches[i][1].fontStyle = FontStyle.Normal;
                matches[i][1].rectTransform.sizeDelta = new Vector2(-414, 0);
                matches[i][2].name = "Second Club";
                matches[i][0].rectTransform.sizeDelta = matches[i][2].rectTransform.sizeDelta = new Vector2(-368, 0);
                matches[i][0].supportRichText = matches[i][2].supportRichText = false;
                LegacyOpeningExpenseDialog.FitLine(matches[i][0], 11, 19);
                LegacyOpeningExpenseDialog.FitLine(matches[i][2], 11, 19);
            }
            report = ActionButton("Round Report", 17, () => openReport?.Invoke(current));
            prepare = ActionButton("Round Pregame", 216, () => enter?.Invoke(current));
            BindSchedule();
            BindStatistics();
            BindAbout();
            Close();
        }

        private readonly Font font;
        private readonly Transform tabs;
        private readonly GameObject[] pages;
        private readonly Text[] tabText = new Text[4];
        private LegacyOpeningStandings standings;
        private LegacyOpeningConfig.LeagueOption competition;
        private bool hasResult, hasReport;
        private int tabIndex;

        private Text Footer(string name, float top, float height)
        {
            var field = Label(name, root, font, "", 19, Vector2.zero, Vector2.one, TextAnchor.MiddleLeft);
            Panel.Place(field.transform, 17, top, 390, height);
            field.horizontalOverflow = HorizontalWrapMode.Wrap;
            return field;
        }

        private Button ActionButton(string name, float left, Action action)
        {
            var rect = Rect(name, root, Vector2.zero, Vector2.one);
            Panel.Place(rect, left, 796, 189, 51);
            rect.gameObject.AddComponent<Image>().color = new Color(.15f, .26f, .35f);
            var button = Panel.Wire(rect, name, action);
            Label("Label", rect, font, "", 18, Vector2.zero, Vector2.one);
            return button;
        }

        private void SelectTab(int index)
        {
            tabIndex = index;
            scheduleTitle.text = competition.Abbreviation;
            for (int i = 0; i < pages.Length; i++)
                pages[i].SetActive(i == index);
            LegacyOpeningBusinessView.AlignBusinessTab(tabs, "Competition " + pages[index].name);
            coverage.gameObject.SetActive(index == 0);
            seasonResult.gameObject.SetActive(index == 0 && hasResult);
            if (index == 1)
                ShowSchedule();
            else if (index == 2)
                ShowStatistics(metric);
            else if (index == 3)
                ShowAbout();
            SetActions();
        }

        private void OpenClub(Button source, int slot)
        {
            if (closeClub != null || !source.isActiveAndEnabled || !source.IsInteractable()) return;
            LegacyTitleSettingsView.PlayClick();
            // A read-only player profile is also used outside Home. As with the leader list,
            // let the live club date take priority and otherwise keep the displayed split's date.
            closeClub = LegacyOpeningCupView.OpenClubLink(source, root.parent, "League Team", league,
                throughDate, standings.Rows[slot].TeamId, null, () => closeClub = null);
            if (closeClub == null)
                coverage.text = Localize("该战队当前未注册。", "This team is not currently registered.");
        }

        private void SetActions()
        {
            report.gameObject.SetActive(reportAvailable && tabIndex == 0 && hasReport);
            prepare.gameObject.SetActive(!archive && tabIndex == 0 && current != null && current == due);
        }

        private void ShowRounds(LegacyOpeningLeague state, LegacyOpeningStandings table, Fixture pending, string action)
        {
            league = state;
            throughDate = table.ThroughDate;
            due = pending;
            rounds = (viewedDivision?.Fixtures ?? league.GetActiveRegularFixtures(throughDate)).GroupBy(match => match.RoundIndex)
                .OrderBy(group => group.Key).Select(group => group.OrderBy(match => match.Date).ToArray()).ToArray();
            if (pending != null && pending.BestOf > 1)
            {
                bool fps = state.GameType == LegacyOpeningConfig.Game.FPS;
                int number = fps ? state.GetFpsGames(pending).Count + 1 : state.GetNextMobaGameNumber(pending);
                action = (fps ? Localize($"第 {number} 图", $"Map {number}") :
                    Localize($"第 {number} 局", $"Game {number}")) + " · " + action;
            }
            prepare.GetComponentInChildren<Text>(true).text = action;
            roundIndex = Array.FindIndex(rounds, group => group[^1].Date.Date >= throughDate);
            if (roundIndex < 0)
                roundIndex = rounds.Length - 1;
            MoveRound(0);
        }

        private string LeagueScoreOrTime(Fixture fixture, bool opponentFirst = false)
        {
            // As in UICompetitionScheduleItem, compare games won, even for single-map FPS matches.
            var (own, other) = league.GameType == LegacyOpeningConfig.Game.FPS
                ? league.GetFpsSeriesScore(fixture) : league.GetMobaSeriesScore(fixture);
            if (own == 0 && other == 0)
                return fixture.Date.ToString("HH:mm", CultureInfo.InvariantCulture);
            return opponentFirst ? FormattableString.Invariant($"{other}-{own}") : FormattableString.Invariant($"{own}-{other}");
        }

        private (LegacyOpeningLeague.LeagueTeam, LegacyOpeningLeague.LeagueTeam) FixtureSides(Match match)
        {
            if (viewedDivision?.DivisionResults != null)
                return (viewedDivision.RegisteredClub(match.ScheduledClub1Id), viewedDivision.RegisteredClub(match.ScheduledClub2Id));
            // Player results always put the player first, even in the second schedule slot.
            var sides = match.GetClubModeSides(league.PlayerTeam.OriginalSlotClubId);
            return (league.ResolveFixtureClub(sides.Club1Id), league.ResolveFixtureClub(sides.Club2Id));
        }

        private void MoveRound(int step)
        {
            roundIndex = Math.Clamp(roundIndex + step, 0, rounds.Length - 1);
            var games = rounds[roundIndex];
            previous.interactable = roundIndex > 0;
            next.interactable = roundIndex < rounds.Length - 1;
            int number = games[0].RoundIndex + 1;
            roundTitle.text = Localize($"第 {number} 轮", $"Round {number}");
            bool singleDay = games.All(game => game.Date.Date == games[0].Date.Date);
            roundDate.text = singleDay ? FormatDate(games[0].Date) : "";
            current = null;
            hasReport = false;
            var list = root.Find("Home/Matchs").GetComponent<ScrollRect>();
            Panel.SetHeight(list.content, games.Length * 39f);
            list.StopMovement();
            list.content.anchoredPosition = Vector2.zero;
            bool fps = league.GameType == LegacyOpeningConfig.Game.FPS;
            for (int i = 0; i < matches.Length; i++)
            {
                var fields = matches[i];
                fields[0].transform.parent.gameObject.SetActive(i < games.Length);
                if (i >= games.Length)
                    continue;
                var match = games[i];
                var (first, second) = FixtureSides(match);
                bool own = first.Id == league.PlayerTeam.Id;
                fields[0].transform.parent.GetComponent<Image>().color = own
                    ? new Color32(21, 66, 112, 235) : new Color32(67, 86, 110, 75);
                fields[0].text = first.Name;
                fields[2].text = second.Name;
                foreach (var field in fields)
                    field.color = own ? PlayerText : Color.white;
                string score = match.Date.ToString("HH:mm", CultureInfo.InvariantCulture);
                if (match.Date.Date <= throughDate)
                {
                    if (own)
                    {
                        current = league.FindScheduledPlayerFixture(match.Date, match.SeasonId, match.MatchId);
                        if (current != null)
                        {
                            score = LeagueScoreOrTime(current);
                            hasReport = fps ? league.GetFpsMatchResult(current) != null : league.GetLatestMobaGame(current) != null;
                            if (archive && !fps && league.GetLatestMobaGame(current)?.Statistics == null)
                                hasReport = false;
                            bool playing = fps ? !hasReport && league.GetFpsGames(current).Count > 0 :
                                hasReport && league.GetMobaResult(current) == null;
                            if (playing)
                                score += Localize(" 未完赛", " In progress");
                        }
                    }
                    else
                    {
                        score = (viewedDivision?.DivisionResults != null
                            ? viewedDivision.RecordedScore(match)
                            : LegacyOpeningAiResultsView.Score(league, match)) ?? score;
                    }
                }
                roundScores[i] = score;
                fields[1].color = own ? PlayerText : new Color32(152, 210, 108, 255);
                fields[1].text = singleDay ? score : FormatShortDate(match.Date) + " · " + score;
            }

            if (hasReport)
                report.GetComponentInChildren<Text>(true).text = !fps && current.BestOf > 1
                    ? Localize($"第 {league.GetMobaGames(current).Count} 局战报", $"Game {league.GetMobaGames(current).Count} report")
                    : Localize("本队战报", "Match report");
            SetActions();
        }

        internal void ShowArchive(LegacyOpeningLeague state, LegacyOpeningStandings table)
        {
            var first = state.GetActiveRegularFixtures(table.ThroughDate)[0].Date;
            var split = first.Month <= 6 ? Localize("春季", "Spring ") : Localize("夏季", "Summer ");
            scheduleTitle.text = $"{first.Year} {split}" + Localize("积分榜", "standings");
            Show(state, table, null, "", null, "", summerComplete: true);
        }

        internal void Show(LegacyOpeningLeague state, LegacyOpeningStandings standings, Fixture pending, string action,
            LegacyOpeningLeague.RegularSeasonResult? result, string nextSeason, bool summerComplete,
            LegacyOpeningLeague.TransferDivision division = null)
        {
            closeClub?.Invoke();
            this.standings = standings;
            // Keep the season context on the ranking panel. UICompetitionDetail uses the
            // same league abbreviation above all four tabs, including the overview.
            rankingTitle.text = division?.Incomplete == true ? Localize("已记录赛果", "Recorded games") : scheduleTitle.text;
            viewedDivision = division;
            competition = division == null
                ? state.LeagueOptions.Single(x => x.Id == state.GetEnrolledLeagueId(standings.ThroughDate))
                : division.Definition.Competition;
            root.gameObject.SetActive(true);
            ShowRounds(state, standings, pending, action);
            tabText[0].text = Localize("概述", "Overview");
            tabText[1].text = Localize("赛程", "Schedule");
            tabText[2].text = Localize("统计", "Statistics");
            tabText[3].text = Localize("关于", "About");
            ShowLeagueLogo(root.Find("Home/Name/leagueIcon"));
            var first = rounds[0][0].Date;
            var last = rounds[^1][^1].Date;
            var dates = $"{first.Year}, S{(first.Month <= 6 ? 1 : 2)}  {FormatDate(first)} – {FormatDate(last)}";
            Panel.Copy(root, "Home/Name/cpDate").text = dates;
            hasResult = result.HasValue || summerComplete;
            bool showDraws = standings.Rows.Any(row => row.Draws != 0);
            AlignColumns(header);
            for (int i = 0; i < header.Length; i++)
                header[i].text = English ? EnglishHeaders[i] : Chinese[i];
            coverage.text = English ? FormattableString.Invariant(
                $"Through {FormatShortDate(standings.ThroughDate)}   League completed {standings.SettledMatches}/{standings.DueMatches}   AI completed {standings.SettledAiMatches}/{standings.DueAiMatches}") :
                FormattableString.Invariant(
                $"截至 {LegacyTitleGameSettings.FormatShortDate(standings.ThroughDate)}   联赛已结算 {standings.SettledMatches}/{standings.DueMatches} 场   AI 已结算 {standings.SettledAiMatches}/{standings.DueAiMatches} 场");
            string RankLabel(int rank) => Localize($"常规赛结束   本队第 {rank} 名", $"Regular season complete   Your rank {rank}");

            playoffs = hasResult
                ? league.GetTablePlayoffs(standings, competition.Id, last.Date, due) : null;
            if (playoffs?.FirstOrDefault(tie => tie.PlayerWon.HasValue) is { } settledTie)
            {
                string outcome = (settledTie.Relegation, settledTie.PlayerWon.Value) switch
                {
                    (true, true) => Localize("保级成功", "Avoided relegation"),
                    (true, false) => Localize("降级", "Relegated"),
                    (false, true) => Localize("晋级成功", "Promoted"),
                    _ => Localize("未能晋级", "Missed promotion")
                };
                string score = LeagueScoreOrTime(settledTie.PlayerMatch);
                seasonResult.text = RankLabel(standings.Rows.Single(row => row.IsPlayer).Rank) + $"   {outcome} ({score})";
            }
            else if (summerComplete)
                seasonResult.text = RankLabel(standings.Rows.Single(row => row.IsPlayer).Rank);
            else if (result is { } final)
            {
                string qualification = final.Qualification switch
                {
                    LegacyOpeningLeague.PromotionQualification.Direct => Localize("获得直接晋级资格", "Automatic promotion"),
                    LegacyOpeningLeague.PromotionQualification.Playoff => Localize("获得晋级附加赛资格", "Qualified for promotion playoff"),
                    _ => Localize("未获得晋级资格", "No promotion")
                };
                seasonResult.text = RankLabel(final.PlayerRank) + "   " + qualification;
            }
            if (!string.IsNullOrEmpty(nextSeason))
                seasonResult.text += "   " + nextSeason;
            for (int i = 0; i < rows.Length; i++)
            {
                var entry = standings.Rows[i];
                AlignColumns(rows[i]);
                rows[i][0].transform.parent.GetComponent<Image>().color = entry.IsPlayer
                    ? new Color32(23, 85, 74, 200)
                    : i % 2 == 0 ? new Color32(105, 159, 171, 64) : new Color32(78, 105, 127, 64);
                var fields = rows[i];
                var tint = entry.IsPlayer ? PlayerText : Color.white;
                foreach (var field in fields)
                    field.color = tint;
                fields[0].text = division?.Incomplete == true ? "—" : entry.Rank.ToString(CultureInfo.InvariantCulture);
                fields[1].text = entry.TeamName;
                if (!entry.IsPlayer) fields[1].color = new Color32(110, 235, 255, 255);
                badges[i].ShowFigure(league.GetMatchTeam(entry.TeamId).BadgeFigure, league.IdentityEditConfig.Colors);
                fields[2].text = entry.Wins.ToString(CultureInfo.InvariantCulture);
                fields[3].text = entry.Draws.ToString(CultureInfo.InvariantCulture);
                fields[4].text = entry.Losses.ToString(CultureInfo.InvariantCulture);
                fields[5].text = entry.Points.ToString(CultureInfo.InvariantCulture);
                int decided = entry.Wins + entry.Losses;
                fields[6].text = (decided == 0 ? 0 : entry.Wins * 100 / decided).ToString(CultureInfo.InvariantCulture) + "%";
            }
            ShowLeaders();
            SelectTab(0);

            void AlignColumns(Text[] fields)
            {
                fields[3].gameObject.SetActive(showDraws);
                // Only draws from historical results need this extra column.
                float[] offsets = showDraws ? new[] { 11f, 44f, 77f, 113f, 165f } : new[] { 34f, 0, 74f, 114f, 165f };
                for (int i = 2; i < fields.Length; i++)
                {
                    var cell = fields[i].rectTransform;
                    cell.anchoredPosition = new Vector2(offsets[i - 2], cell.anchoredPosition.y);
                    cell.sizeDelta = new Vector2(i == 6 ? 56 : i == 5 ? 40 : 32, fields == header ? 25 : 28);
                }
                if (fields != header)
                {
                    fields[1].rectTransform.anchoredPosition = new Vector2(showDraws ? 72 : 85, 0);
                    fields[1].rectTransform.sizeDelta = new Vector2(showDraws ? 102 : 128, 36);
                }
            }
        }

        internal void Close()
        {
            closeClub?.Invoke();
            root.gameObject.SetActive(false);
        }

    }
}
