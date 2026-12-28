using System;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Fixture = ESportsClub.Club.LegacyOpeningLeague.PlayerFixture;
using Match = ESportsClub.Club.LegacyRegularSchedule.Fixture;
using static ESportsClub.Club.LegacyTitleGameSettings;
using static ESportsClub.Club.LegacyOpeningScheduleView;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningStandingsView
    {
        private static readonly float[] ColumnEdges = { 0, .11f, .47f, .56f, .65f, .74f, .84f, 1 };
        private static readonly Color HeaderText = new(0.68f, 0.76f, 0.83f, 1f);
        private static readonly Color PlayerText = new Color32(111, 255, 243, 255);

        private readonly RectTransform root;
        private readonly Text coverage, seasonResult;
        private readonly Text[][] rows;
        private readonly Text[] header;
        private static readonly string[] Chinese = { "排名", "俱乐部", "胜", "平", "负", "积分", "胜率" };
        private static readonly string[] EnglishHeaders = { "Rank", "Club", "W", "D", "L", "Pts", "Win %" };
        private readonly LegacyClubBadgeView[] badges;
        private readonly Text roundTitle;
        private readonly Text[][] matches;
        private readonly Button previous, next, report, prepare;
        private Match[][] rounds;
        private int roundIndex;
        private LegacyOpeningLeague league;
        private DateTime throughDate;
        private Fixture due, current;

        internal LegacyOpeningStandingsView(Transform parent, Font font, int teamCount,
            Action<Fixture> openReport, Action<Fixture> enter)
        {
            root = Rect("League Standings", parent, new Vector2(0.022f, 0.035f), new Vector2(0.978f, 0.88f));
            coverage = Label("Standings Coverage", root, font, string.Empty, 17,
                new Vector2(0.02f, 0.93f), new Vector2(0.98f, 1f), TextAnchor.MiddleLeft);
            coverage.color = HeaderText;

            seasonResult = Label("Regular Season Result", root, font, string.Empty, 19,
                new Vector2(0.02f, 0.85f), new Vector2(0.98f, 0.93f), TextAnchor.MiddleLeft);
            seasonResult.color = PlayerText;
            header = Row("Standings Header", font, 0.78f, 0.85f, new Color(0.10f, 0.15f, 0.23f, 1f));
            foreach (var field in header)
                field.color = HeaderText;

            rows = new Text[teamCount][];
            badges = new LegacyClubBadgeView[teamCount];
            var badgeSource = Resources.Load<GameObject>("UI/Club/calendar_detail").transform.Find("bg/team/clubicon");
            for (int i = 0; i < rows.Length; i++)
            {
                float edge = 0.78f / rows.Length;
                var color = i % 2 == 0 ? new Color32(105, 159, 171, 64) : new Color32(78, 105, 127, 64);
                rows[i] = Row("Standing " + (i + 1), font, 0.78f - (i + 1) * edge, 0.78f - i * edge, color);
                var team = rows[i][1].rectTransform;
                team.anchorMin = new Vector2(.19f, .06f);
                var icon = (RectTransform)UnityEngine.Object.Instantiate(badgeSource, team.parent, false);
                icon.anchorMin = icon.anchorMax = icon.pivot = new Vector2(.15f, .5f);
                icon.anchoredPosition = Vector2.zero;
                icon.localScale = Vector3.one * (24f / icon.sizeDelta.x);
                icon.Find("name").gameObject.SetActive(false);
                badges[i] = LegacyClubBadgeView.BindOriginal(icon);
            }
            Button ActionButton(string name, float left, float right, float bottom, float top, Action click)
            {
                var rect = Rect(name, root, new Vector2(left, bottom), new Vector2(right, top));
                var image = rect.gameObject.AddComponent<Image>();
                image.color = new Color(.14f, .26f, .35f);
                var button = rect.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                button.onClick.AddListener(() => click());
                Label("Label", rect, font, "", 17, Vector2.zero, Vector2.one);
                return button;
            }
            var arrow = Resources.Load<GameObject>("UI/Club/league_round_arrow");
            Button RoundButton(string name, float left, int step)
            {
                var rect = Rect(name, root, new Vector2(left, .76f), new Vector2(left + .105f, .84f));
                rect.gameObject.AddComponent<Image>().color = Color.clear;
                var graphic = UnityEngine.Object.Instantiate(arrow, rect, false).GetComponent<Image>();
                graphic.transform.localScale = new Vector3(step, 1, 1);
                var button = rect.gameObject.AddComponent<Button>();
                button.targetGraphic = graphic;
                var colors = button.colors;
                colors.normalColor = new Color32(255, 255, 255, 200);
                colors.disabledColor = new Color32(200, 200, 200, 128);
                button.colors = colors;
                button.onClick.AddListener(() => MoveRound(step));
                return button;
            }
            previous = RoundButton("Previous League Round", .555f, -1);
            next = RoundButton("Next League Round", .895f, 1);
            roundTitle = Label("League Round", root, font, "", 19, new Vector2(.66f, .76f), new Vector2(.895f, .84f));
            matches = new Text[teamCount / 2][];
            for (int i = 0; i < matches.Length; i++)
            {
                float height = .64f / matches.Length;
                var row = Rect("League Match " + i, root, new Vector2(.555f, .74f - (i + 1) * height),
                    new Vector2(1, .74f - i * height));
                matches[i] = new[]
                {
                    Label("First Club", row, font, "", 17, Vector2.zero, new Vector2(.35f, 1)),
                    Label("Round Score", row, font, "", 17, new Vector2(.35f, 0), new Vector2(.65f, 1)),
                    Label("Second Club", row, font, "", 17, new Vector2(.65f, 0), Vector2.one)
                };
            }
            report = ActionButton("Round Report", .555f, .765f, 0, .085f, () => openReport(current));
            prepare = ActionButton("Round Pregame", .775f, 1, 0, .085f, () => enter(current));
            Close();
        }

        private void ShowRounds(LegacyOpeningLeague state, LegacyOpeningStandings table, Fixture pending, string action)
        {
            league = state;
            throughDate = table.ThroughDate;
            due = pending;
            rounds = league.GetActiveRegularFixtures(throughDate).GroupBy(match => match.RoundIndex)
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

        private void MoveRound(int step)
        {
            roundIndex = Math.Clamp(roundIndex + step, 0, rounds.Length - 1);
            var games = rounds[roundIndex];
            previous.interactable = roundIndex > 0;
            next.interactable = roundIndex < rounds.Length - 1;
            int number = games[0].RoundIndex + 1;
            roundTitle.text = Localize($"第 {number} 轮", $"Round {number}");
            current = null;
            bool hasReport = false;
            bool fps = league.GameType == LegacyOpeningConfig.Game.FPS;
            for (int i = 0; i < matches.Length; i++)
            {
                var fields = matches[i];
                fields[0].transform.parent.gameObject.SetActive(i < games.Length);
                if (i >= games.Length)
                    continue;
                var match = games[i];
                // Player results always put the player first, even in the second schedule slot.
                var sides = match.GetClubModeSides(league.PlayerTeam.OriginalSlotClubId);
                var first = league.ResolveFixtureClub(sides.Club1Id);
                var second = league.ResolveFixtureClub(sides.Club2Id);
                bool own = first.Id == league.PlayerTeam.Id;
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
                            score = FixtureScoreOrTime(league, current);
                            hasReport = fps ? league.GetFpsMatchResult(current) != null : league.GetLatestMobaGame(current) != null;
                            bool playing = fps ? !hasReport && league.GetFpsGames(current).Count > 0 :
                                hasReport && league.GetMobaResult(current) == null;
                            if (playing)
                                score += Localize(" 未完赛", " In progress");
                        }
                    }
                    else
                    {
                        score = LegacyOpeningAiResultsView.Score(league, match) ?? score;
                    }
                }
                fields[1].text = FormatShortDate(match.Date) + "\n" + score;
            }
            report.gameObject.SetActive(hasReport);
            if (hasReport)
                report.GetComponentInChildren<Text>(true).text = !fps && current.BestOf > 1
                    ? Localize($"第 {league.GetMobaGames(current).Count} 局战报", $"Game {league.GetMobaGames(current).Count} report")
                    : Localize("本队战报", "Match report");
            prepare.gameObject.SetActive(current != null && current == due);
        }

        internal void Show(LegacyOpeningLeague state, LegacyOpeningStandings standings, Fixture pending, string action,
            LegacyOpeningLeague.RegularSeasonResult? result, string nextSeason, bool summerComplete)
        {
            ShowRounds(state, standings, pending, action);
            for (int i = 0; i < header.Length; i++)
                header[i].text = English ? EnglishHeaders[i] : Chinese[i];
            coverage.text = English ? FormattableString.Invariant(
                $"Through {FormatShortDate(standings.ThroughDate)}   League completed {standings.SettledMatches}/{standings.DueMatches}   AI completed {standings.SettledAiMatches}/{standings.DueAiMatches}") :
                FormattableString.Invariant(
                $"截至 {LegacyTitleGameSettings.FormatShortDate(standings.ThroughDate)}   联赛已结算 {standings.SettledMatches}/{standings.DueMatches} 场   AI 已结算 {standings.SettledAiMatches}/{standings.DueAiMatches} 场");
            string RankLabel(int rank) => Localize($"常规赛结束   本队第 {rank} 名", $"Regular season complete   Your rank {rank}");
            seasonResult.gameObject.SetActive(result.HasValue || summerComplete);
            if (summerComplete)
                seasonResult.text = RankLabel(standings.Rows.Single(row => row.IsPlayer).Rank);
            if (result is { } final)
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
                var fields = rows[i];
                var tint = entry.IsPlayer ? PlayerText : Color.white;
                foreach (var field in fields)
                    field.color = tint;
                fields[0].text = entry.Rank.ToString(CultureInfo.InvariantCulture);
                fields[1].text = entry.TeamName;
                badges[i].ShowFigure(league.GetMatchTeam(entry.TeamId).BadgeFigure, league.IdentityEditConfig.Colors);
                fields[2].text = entry.Wins.ToString(CultureInfo.InvariantCulture);
                fields[3].text = entry.Draws.ToString(CultureInfo.InvariantCulture);
                fields[4].text = entry.Losses.ToString(CultureInfo.InvariantCulture);
                fields[5].text = entry.Points.ToString(CultureInfo.InvariantCulture);
                int decided = entry.Wins + entry.Losses;
                fields[6].text = (decided == 0 ? 0 : entry.Wins * 100 / decided).ToString(CultureInfo.InvariantCulture) + "%";
            }
            root.gameObject.SetActive(true);
        }

        internal void Close() => root.gameObject.SetActive(false);

        private Text[] Row(string name, Font font, float bottom, float top, Color color)
        {
            var row = Rect(name, root, new Vector2(0, bottom), new Vector2(.54f, top));
            var background = row.gameObject.AddComponent<Image>();
            background.color = color;
            background.raycastTarget = false;
            var names = new[] { "Rank", "Team", "Wins", "Draws", "Losses", "Points", "Win Rate" };
            var fields = new Text[names.Length];
            for (int i = 0; i < fields.Length; i++)
            {
                fields[i] = Label(names[i], row, font, string.Empty, 17,
                    new Vector2(ColumnEdges[i], 0.06f), new Vector2(ColumnEdges[i + 1], 0.94f),
                    i == 1 ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter);
            }
            return fields;
        }
    }
}
