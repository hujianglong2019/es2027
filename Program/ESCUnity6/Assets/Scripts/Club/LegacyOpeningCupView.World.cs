using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Entry = ESportsClub.Club.LegacyOpeningLeague.WorldCupEntry;
using Team = ESportsClub.Club.LegacyOpeningLeague.LeagueTeam;
using Match = ESportsClub.Club.LegacyOpeningWorldCup.Match;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningCupView
    {
        private LegacyOpeningLeague.WorldCupStatus world;

        internal void ShowWorldEdition(LegacyOpeningLeague state, DateTime viewed, int cupId)
        {
            var edition = state.GetWorldCupStatus(cupId, viewed);
            invitation = null;
            toggleChoice = null;
            Open(state, viewed, true, edition);
        }

        private void OpenWorldDraw()
        {
            int playerGroup = world.Groups.ToList().FindIndex(pool => pool.Any(team => team.Id == league.PlayerTeam.Id));
            SelectSchedule(world.KnockoutMatches.Count > 0 ? ScheduleMode.Knockout : ScheduleMode.Table,
                Math.Max(0, playerGroup));
        }

        private void RefreshWorld(bool showOverview)
        {
            var definition = world.Definition;
            string name = LegacyOpeningCupDefinition.DisplayName(definition.Name);
            if (showOverview)
            {
                ShowWorldOverview(definition, name);
                return;
            }

            bool table = mode == ScheduleMode.Table;
            group = Mathf.Clamp(group, 0, definition.PoolCount - 1);
            drawTitle.text = filteredTeam?.Name ?? name;
            drawList.gameObject.SetActive(false);
            drawGroup.gameObject.SetActive(filteredTeam != null);
            drawGroup.GetComponentInChildren<Text>(true).text = Localize("全组赛程", "All fixtures");
            drawPrizes.gameObject.SetActive(false);
            var page = DrawPage(table, definition.PoolCount, true, false);
            var teams = world.Groups.SelectMany(pool => pool).ToDictionary(team => team.Id);
            var results = world.SettledAiMatches.ToDictionary(result => result.Fixture.MatchId);
            DrawGame Game(Match match) => WorldGame(match, teams, results.GetValueOrDefault(match.Id));
            if (table)
            {
                var standings = world.GetGroupStandings(group)
                    .Select(row => (teams[row.TeamId], row.Points, row.Played - row.Points)).ToArray();
                var fixtures = world.GroupMatches.Where(match => match.Group == group && (filteredTeam == null ||
                    match.FirstTeamId == filteredTeam.Id || match.SecondTeamId == filteredTeam.Id))
                    .OrderBy(match => match.Id).Select(Game).ToArray();
                if (world.Groups.Count == 0)
                    fixtures = definition.PoolDates(group).Select(day => new DrawGame(day, 1)).ToArray();
                FillTable(page, definition.PoolSize(group), definition.Qualifiers(group), definition.PoolGames(group),
                    standings, fixtures);
                return;
            }

            var rounds = definition.KnockoutDates;
            // A later slot may be known while an earlier one is still waiting for its teams.
            var bracket = world.KnockoutMatches.ToDictionary(match => (match.Round, match.Slot), Game);
            FillBracket(page, 0, rounds.Count, 1 << (rounds.Count - 1), false, round =>
            {
                var stage = (rounds.Count - round) switch
                {
                    1 => Localize("决赛", "Final"),
                    2 => Localize("半决赛", "Semifinals"),
                    _ => Localize("四分之一决赛", "Quarterfinals")
                };
                return $"{stage}  ·  BO{definition.KnockoutBestOf}  ·  {FormatShortDate(rounds[round])}";
            }, (round, slot) => bracket.GetValueOrDefault((round, slot)));
        }

        private void ShowWorldOverview(LegacyOpeningWorldCup definition, string name)
        {
            var detail = overview.Find("CupDetail");
            var teams = overview.Find("Teams");
            var rewards = league.WorldCupRewards(definition.Id);
            detail.Find("Top/Name").GetComponent<Text>().text = name;
            detail.Find("Top/Time").GetComponent<Text>().text =
                $"{FormatDate(definition.FirstMatch)} – {FormatDate(definition.KnockoutDates[^1])}";
            BindCupLogo(detail.Find("Top"), rewards?.Icon);
            BindRatings("WORLD", definition.BonusLevel, definition.ChallengeLevel, definition.FansLevel);
            BindPrizes(detail, rewards);
            overviewRegister.gameObject.SetActive(false);
            overviewPrizes.gameObject.SetActive(false);
            var regions = definition.RequiredLeagueRanks;
            int rank = regions.Values.Max();
            string wildcard = definition.HasWildcard ? Localize("，另设 1 个外卡席位", ", plus a wildcard") : "";
            string date = FormatDate(definition.QualificationDate);
            overviewDates.text = Localize($"{date} 确定资格，各赛区超级联赛前 {rank} 名{wildcard}",
                $"Qualification {date} · Top {rank} in each of {regions.Count} regions{wildcard}");
            overviewStatus.text = world.Entry switch
            {
                Entry.BeforeSaveMigration => Localize("本届资格确定于存档升级前", "Qualification predates this save upgrade"),
                Entry.AwaitingStandings => Localize("等待资格榜结算", "Awaiting final standings"),
                Entry.PlayerQualified => Localize("本队获得参赛资格", "Your team qualified"),
                Entry.AiOnly => Localize("本队未入围", "Your team did not qualify"),
                _ => Localize("受邀参赛", "By invitation")
            };
            teams.Find("CupRule/Title").GetComponent<Text>().text = Localize("赛程规则", "Competition rules");
            overviewRules.text = WorldRules(definition);
            var entrants = world.Groups.SelectMany((pool, index) => pool.Select(team => (team, index))).ToArray();
            BindEntrants(teams, definition.DrawSize, entrants, true);
        }

        private static string WorldRules(LegacyOpeningWorldCup definition)
        {
            int count = definition.PoolCount;
            int advance = definition.Qualifiers(0);
            int format = definition.KnockoutBestOf;
            bool twice = definition.PoolGames(0) > definition.PoolSize(0) - 1;
            string rounds = twice ? Localize("双循环", "double round robin") : Localize("单循环", "single round robin");
            return count == 1
                ? Localize($"{definition.DrawSize} 支队伍进行 BO1 {rounds}，前 {advance} 名进入 BO{format} 淘汰赛。",
                    $"{definition.DrawSize} teams play a BO1 {rounds}. The top {advance} advance to the BO{format} knockout stage.")
                : Localize($"{definition.DrawSize} 支队伍分为 {count} 组进行 BO1 {rounds}，每组前 {advance} 名进入 BO{format} 淘汰赛。",
                    $"{count} groups play a BO1 {rounds}. The top {advance} in each group advance to the BO{format} knockout stage.");
        }

        private DrawGame WorldGame(Match match, IReadOnlyDictionary<int, Team> teams, LegacyOpeningAiMatchResult ai)
        {
            var first = teams[match.FirstTeamId];
            var second = teams[match.SecondTeamId];
            int needed = match.BestOf / 2 + 1;
            (int First, int Second) score = default;
            LegacyOpeningFpsMatchResult report = null;
            LegacyOpeningMobaResult moba = null;
            if (ai != null)
                score = ai.WinnerSide == 0 ? (needed, ai.LosingWins) : (ai.LosingWins, needed);
            else if ((first.Id == league.PlayerTeam.Id || second.Id == league.PlayerTeam.Id) &&
                league.FindScheduledPlayerFixture(match.Date, match.Date.Year * 1000000 + world.Definition.Id,
                    match.Id) is { } fixture)
            {
                report = league.GetFpsGames(fixture).LastOrDefault();
                moba = report == null ? league.GetLatestMobaGame(fixture) : null;
                if (report != null || moba != null)
                {
                    var (player, opponent) = report != null ? league.GetFpsSeriesScore(fixture) : league.GetMobaSeriesScore(fixture);
                    score = league.WorldCupPlayerOnOriginalFirst(fixture) ? (player, opponent) : (opponent, player);
                }
            }
            var winner = score.First == needed ? first : score.Second == needed ? second : null;
            if (report != null && match.BestOf == 1)
                score = first.Id == league.PlayerTeam.Id ? (report.PlayerRounds, report.OpponentRounds) :
                    (report.OpponentRounds, report.PlayerRounds);
            return new DrawGame(match.Date, match.BestOf, first, second, score, winner, SavedReport(report, moba));
        }
    }
}
