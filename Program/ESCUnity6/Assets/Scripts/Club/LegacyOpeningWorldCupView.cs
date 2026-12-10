using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using Entry = ESportsClub.Club.LegacyOpeningLeague.WorldCupEntry;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningWorldCupView
    {
        private const int MidSeason = LegacyOpeningWorldCup.MidSeason, GlobalFinals = LegacyOpeningWorldCup.GlobalFinals;
        private readonly RectTransform root;
        private readonly Button midSeason, globalFinals, previousGroup, nextGroup, previousYear, nextYear;
        private readonly Text dates, status, groupTitle, seasonYear;
        private readonly Text[] standings = new Text[10], knockoutMatches = new Text[7];
        private LegacyOpeningLeague league;
        private DateTime currentDate, viewedDate;
        private int selection, group;

        internal bool IsOpen => root.gameObject.activeSelf;

        internal LegacyOpeningWorldCupView(Transform parent, Font font)
        {
            root = Rect("World Cup Calendar", parent, new Vector2(0.025f, 0.045f), new Vector2(0.975f, 0.88f));
            midSeason = Button("World Cup Midseason", "季中冠军赛", 0.06f, 0.28f, 0.92f, 1, () => Select(MidSeason));
            globalFinals = Button("World Cup Finals", "全球总冠军赛", 0.31f, 0.54f, 0.92f, 1, () => Select(GlobalFinals));
            previousYear = Button("Previous World Cup Year", "‹", 0.69f, 0.75f, 0.92f, 1, () => MoveYear(-1));
            nextYear = Button("Next World Cup Year", "›", 0.91f, 0.97f, 0.92f, 1, () => MoveYear(1));
            seasonYear = Label("World Cup Year", root, font, "", 19, new Vector2(0.76f, 0.92f), new Vector2(0.90f, 1));
            dates = Label("World Cup Dates", root, font, "", 17, new Vector2(0.02f, 0.83f), new Vector2(0.98f, 0.91f));
            status = Label("World Cup Qualification", root, font, "", 18, new Vector2(0.02f, 0.74f), new Vector2(0.98f, 0.82f));
            groupTitle = Label("World Cup Group", root, font, "", 20, new Vector2(0.10f, 0.65f), new Vector2(0.40f, 0.73f));
            previousGroup = Button("Previous World Cup Group", "‹", 0.035f, 0.11f, 0.65f, 0.73f, () => MoveGroup(-1));
            nextGroup = Button("Next World Cup Group", "›", 0.39f, 0.47f, 0.65f, 0.73f, () => MoveGroup(1));
            Label("World Cup Knockout", root, font, "淘汰赛 BO5", 20, new Vector2(0.51f, 0.65f), new Vector2(0.98f, 0.73f));
            for (int i = 0; i < standings.Length; i++)
                standings[i] = ScoreRow("World Cup Standing " + (i + 1), 0.015f, 0.47f, 0.65f - 0.061f * i, 0.056f);
            for (int i = 0; i < knockoutMatches.Length; i++)
                knockoutMatches[i] = ScoreRow("World Cup Match " + (i + 1), 0.49f, 0.985f, 0.65f - 0.086f * i, 0.077f);
            Close();

            Button Button(string name, string label, float left, float right, float bottom, float top, Action click)
            {
                var bounds = Rect(name, root, new Vector2(left, bottom), new Vector2(right, top));
                var background = bounds.gameObject.AddComponent<Image>();
                background.color = new Color(0.16f, 0.23f, 0.34f, 1f);
                var button = bounds.gameObject.AddComponent<Button>();
                button.targetGraphic = background;
                button.onClick.AddListener(() => click());
                Label("Label", bounds, font, label, 19, Vector2.zero, Vector2.one);
                return button;
            }

            Text ScoreRow(string name, float left, float right, float top, float height)
            {
                var rect = Rect(name, root, new Vector2(left, top - height), new Vector2(right, top));
                var background = rect.gameObject.AddComponent<Image>();
                background.color = new Color(0.13f, 0.19f, 0.28f, 1f);
                background.raycastTarget = false;
                return Label("Details", rect, font, "", 17, new Vector2(0.035f, 0), new Vector2(0.965f, 1), TextAnchor.MiddleLeft);
            }
        }

        internal void Show(LegacyOpeningLeague state, DateTime day)
        {
            league = state;
            currentDate = viewedDate = day.Date;
            var finals = league.GetWorldCupStatus(GlobalFinals, viewedDate).Definition;
            Select(viewedDate >= finals.QualificationDate ? GlobalFinals : MidSeason);
            root.gameObject.SetActive(true);
        }

        internal void Close() => root.gameObject.SetActive(false);

        private void Select(int cup)
        {
            selection = cup;
            group = 0;
            Refresh();
        }

        private void MoveYear(int direction)
        {
            int year = viewedDate.Year + direction;
            if (year < league.OpeningDate.Year || year > currentDate.Year)
                return;
            viewedDate = year == currentDate.Year ? currentDate : new DateTime(year, 12, 31);
            Select(selection);
        }

        private void MoveGroup(int direction)
        {
            group += direction;
            Refresh();
        }

        private void Refresh()
        {
            var edition = league.GetWorldCupStatus(selection, viewedDate);
            var definition = edition.Definition;
            seasonYear.text = FormattableString.Invariant($"{viewedDate.Year} 年");
            previousYear.interactable = viewedDate.Year > league.OpeningDate.Year;
            nextYear.interactable = viewedDate.Year < currentDate.Year;
            midSeason.interactable = selection != MidSeason;
            globalFinals.interactable = selection != GlobalFinals;
            int rank = definition.RequiredLeagueRanks.Values.Max();
            dates.text = FormattableString.Invariant(
                $"{definition.QualificationDate:yyyy年 M月d日} 确定资格    {definition.FirstMatch:M月d日}–{definition.KnockoutDates[^1]:M月d日} 比赛");
            status.text = edition.Entry switch
            {
                Entry.BeforeQualification => selection == GlobalFinals ? $"五赛区各取前 {rank} 名，另设 1 个外卡席位" : $"五赛区各取前 {rank} 名",
                Entry.AwaitingStandings => "等待资格榜结算",
                Entry.PlayerQualified => "本队获得参赛资格",
                _ => "参赛名单已公布 · 本队未入围"
            };
            var teams = edition.Groups.SelectMany(entrants => entrants).ToDictionary(team => team.Id);
            int count = edition.Groups.Count;
            groupTitle.text = count <= 1 ? "小组积分榜" : "小组 " + (char)('A' + group);
            previousGroup.gameObject.SetActive(count > 1);
            nextGroup.gameObject.SetActive(count > 1);
            previousGroup.interactable = group > 0;
            nextGroup.interactable = group + 1 < count;

            var ranks = edition.GetGroupStandings(group);
            for (int i = 0; i < standings.Length; i++)
            {
                bool visible = i < ranks.Count;
                standings[i].transform.parent.gameObject.SetActive(visible);
                if (!visible)
                    continue;
                var row = ranks[i];
                standings[i].text = FormattableString.Invariant(
                    $"{i + 1,2}    {teams[row.TeamId].Name}   ·   {row.Played} 场  {row.Points} 分");
            }

            var fixtures = edition.KnockoutMatches;
            var scores = edition.SettledAiMatches.ToDictionary(result => result.Fixture.MatchId);
            for (int i = 0; i < knockoutMatches.Length; i++)
            {
                bool visible = i < (fixtures.Count > 0 ? fixtures.Count : definition.KnockoutDates.Count);
                knockoutMatches[i].transform.parent.gameObject.SetActive(visible);
                if (!visible)
                    continue;
                if (fixtures.Count == 0)
                {
                    knockoutMatches[i].text = FormattableString.Invariant($"{LegacyTitleGameSettings.FormatShortDate(definition.KnockoutDates[i], true)}   ·   等待晋级队伍");
                    continue;
                }

                var match = fixtures[i];
                string result = GetMatchScore(match, scores.GetValueOrDefault(match.Id));
                knockoutMatches[i].text = FormattableString.Invariant(
                    $"{LegacyTitleGameSettings.FormatShortDate(match.Date, true)}   {teams[match.FirstTeamId].Name}   {result}   {teams[match.SecondTeamId].Name}");
            }
        }

        private string GetMatchScore(LegacyOpeningWorldCup.Match match, LegacyOpeningAiMatchResult played)
        {
            if (played != null)
            {
                int wins = match.BestOf / 2 + 1;
                return played.WinnerSide == 0 ? FormattableString.Invariant($"{wins} - {played.LosingWins}") :
                    FormattableString.Invariant($"{played.LosingWins} - {wins}");
            }

            int seasonId = match.Date.Year * 1000000 + selection;
            if ((match.FirstTeamId == league.PlayerTeam.Id || match.SecondTeamId == league.PlayerTeam.Id) &&
                league.FindScheduledPlayerFixture(match.Date, seasonId, match.Id) is { } playerMatch &&
                league.GetLatestMobaGame(playerMatch) != null)
            {
                var (player, opponent) = league.GetMobaSeriesScore(playerMatch);
                return league.WorldCupPlayerOnOriginalFirst(playerMatch) ? FormattableString.Invariant($"{player} - {opponent}") :
                    FormattableString.Invariant($"{opponent} - {player}");
            }
            return "待赛";
        }
    }
}
