using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using ESportsClub.Club;
using UnityEngine;
using Fixture = ESportsClub.Club.LegacyRegularSchedule.Fixture;
using Team = ESportsClub.Club.LegacyOpeningLeague.LeagueTeam;
using Career = ESportsClub.Editor.LegacyOpeningWorldCupCareerValidation;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningWorldDivisions2018Validation
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        private const string Baseline2017 = "147422f2c032b481c4e8f8692be5147df62a09ace34ec7caafb42028390fa61c";
        private static readonly MethodInfo GetForeignSchedule = typeof(LegacyOpeningLeague)
            .GetMethod("GetWorldForeignSchedule", Hidden);
        private static readonly MethodInfo GetForeignStandings = typeof(LegacyOpeningLeague)
            .GetMethod("GetWorldForeignStandings", Hidden);
        private static readonly MethodInfo Simulate = typeof(LegacyOpeningLeague).GetMethod("SimulateAiMatch", Hidden,
            null, new[] { typeof(Fixture), typeof(Team), typeof(Team) }, null);

        public static void Run()
        {
            var league = CreateLeague();
            string fingerprint = Fingerprint2017(league);
            Require(fingerprint == Baseline2017, $"The 2017 overseas seasons changed. Expected {Baseline2017}, got {fingerprint}.");

            var teams = league.GetWorldMobaTeams().ToDictionary(team => team.Id);
            var spring2018 = new DateTime(2018, 5, 31);
            var summer2018 = new DateTime(2018, 11, 30);
            var previousDays = new[] { new DateTime(2017, 5, 31), new DateTime(2017, 11, 30), spring2018 };
            var currentDays = new[] { previousDays[1], spring2018, summer2018 };
            string[] regions = { "KR", "EU", "NA", "WC" };
            for (int region = 0; region < regions.Length; region++)
            {
                string code = regions[region];
                int topId = 212 + region;
                for (int season = 0; season < currentDays.Length; season++)
                {
                    var before = previousDays[season];
                    var through = currentDays[season];
                    var fixtures = Enumerable.Range(2, 3).Select(tier => ForeignFixtures(league, code + tier, before)).ToArray();
                    var rankings = Enumerable.Range(2, 3).Select(tier => ForeignStandings(league, code + tier, before)).ToArray();
                    var swaps = new Dictionary<int, int>();
                    for (int upper = 1; upper < 3; upper++)
                    {
                        var upperRanks = rankings[upper].Rows;
                        var lowerRanks = rankings[upper - 1].Rows;
                        Swap(swaps, upperRanks[11].TeamId, lowerRanks[0].TeamId);
                        var lastMatch = fixtures[upper][^1];
                        int home = upperRanks[10].TeamId;
                        int away = lowerRanks[1].TeamId;
                        var playoff = NewFixture(lastMatch.SeasonId, fixtures[upper].Count, home, away, lastMatch.Date.AddDays(3));
                        var score = (LegacyOpeningAiMatchResult)Simulate.Invoke(league, new object[] { playoff, teams[home], teams[away] });
                        if (score.WinnerSide == 1)
                            Swap(swaps, home, away);
                    }

                    for (int tier = 0; tier < 3; tier++)
                    {
                        var actual = ForeignFixtures(league, code + (tier + 2), through);
                        var expected = SignedClubs(fixtures[tier]).Select(club => swaps.GetValueOrDefault(club, club));
                        Require(actual.Count == 132 && actual[0].Date.Year == through.Year &&
                            SignedClubs(actual).SequenceEqual(expected),
                            $"{code} division {tier + 2} must carry the actual prior exchange into the same slot.");
                    }
                    var top = league.GetWorldTopDivisionStandings(topId, through);
                    Require(top.SettledMatches == 132 && top.Rows.All(row => row.Played == 22) &&
                        top.Rows.Select(row => row.Rank).SequenceEqual(Enumerable.Range(1, 12)),
                        $"The complete {code} {through:yyyy-MM} qualification must be based on its own results.");
                    var firstMatch = league.GetWorldTopDivisionFixtures(topId, through)[0].Date;
                    var early = league.GetWorldTopDivisionStandings(topId, firstMatch);
                    Require(early.SettledMatches == 6 && early.Rows.All(row => row.Played == 1),
                        "A historical standings query may only use that day's results.");
                }
            }
            Require(league.GetWorldTopDivisionFixtures(211, spring2018).Count == 0 &&
                league.GetWorldTopDivisionStandings(211, spring2018) == null,
                "An unplayed Chinese career must wait for real 2017 domestic results before producing the 2018 field.");
            Debug.Log("World qualifiers passed: four overseas regions, three active tiers each, three consecutive exchanges and both 2018 top tables.");
        }

        public static void RunDomestic()
        {
            var league = CreateLeague();
            Career.PlaySeason(league, league.RegularFixtures);
            if (Career.PlayerPlayoff(league, "GetPromotionPlayoff") is { } promotion)
                Career.Play(league, promotion.Date, 79621);
            Career.PlaySeason(league, league.GetNextSeasonFixtures(league.NextSeasonStartDate));
            if (Career.PlayerPlayoff(league, "GetWinterPlayoff") is { } playoff)
                Career.Play(league, playoff.Date, 118229);

            var winter = league.WinterSeasonStartDate;
            var spring = league.GetSpring2018Fixtures(league.GetEnrolledLeagueId(winter), winter);
            Career.PlaySeason(league, spring);
            var may31 = new DateTime(2018, 5, 31);
            league.AdvanceAiMatchesThrough(may31);
            var chinese = league.GetWorldTopDivisionStandings(211, may31);
            var actual = league.GetSpring2018Standings(211, may31);
            Require(ReferenceEquals(league.GetWorldTopDivisionFixtures(211, may31), league.GetSpring2018Fixtures(211, may31)) &&
                chinese?.SeasonId == 2018000211 && chinese.Rows.SequenceEqual(actual.Rows),
                "June qualification must read the actual Chinese 211 spring career table.");
            VerifyQualificationSnapshot(league, may31, 2018000000);
            Debug.Log("2018 spring world qualification passed against five complete May 31 career snapshots.");
        }

        private static void VerifyQualificationSnapshot(LegacyOpeningLeague league, DateTime day, int seasonPrefix)
        {
            foreach (int leagueId in Enumerable.Range(211, 5))
            {
                var table = league.GetWorldTopDivisionStandings(leagueId, day);
                Require(table?.SeasonId == seasonPrefix + leagueId && table.ThroughDate == day &&
                    table.SettledMatches == 132 && table.Rows.All(row => row.Played == 22),
                    $"Qualification must use league {leagueId}'s complete original {day:yyyy-MM-dd} table.");
            }
        }

        private static string Fingerprint2017(LegacyOpeningLeague league)
        {
            var summary = new StringBuilder();
            foreach (var through in new[] { new DateTime(2017, 5, 31), new DateTime(2017, 11, 30) })
            {
                foreach (int leagueId in Enumerable.Range(212, 4))
                {
                    foreach (var fixture in league.GetWorldTopDivisionFixtures(leagueId, through))
                        summary.Append(FormattableString.Invariant(
                            $"{fixture.SeasonId},{fixture.MatchId},{fixture.Date.Ticks},{fixture.ScheduledClub1Id},{fixture.ScheduledClub2Id}")).Append('\n');
                    foreach (var entry in league.GetWorldTopDivisionStandings(leagueId, through).Rows)
                        summary.Append(FormattableString.Invariant($"{entry.Rank},{entry.TeamId},{entry.Wins},{entry.Losses}")).Append('\n');
                }
            }
            using var sha = SHA256.Create();
            return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(summary.ToString())).Select(value => value.ToString("x2")));
        }

        private static LegacyOpeningLeague CreateLeague()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("World Qualifiers", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, identity, gameSeed: 17729, unitySeed: 38467);
            league.SelectLeague(config.LeagueId);
            league.ConfirmTeam();
            return league;
        }

        private static IReadOnlyList<Fixture> ForeignFixtures(LegacyOpeningLeague league, string tag, DateTime day) =>
            (IReadOnlyList<Fixture>)GetForeignSchedule.Invoke(league, new object[] { tag, day });

        private static LegacyOpeningStandings ForeignStandings(LegacyOpeningLeague league, string tag, DateTime day) =>
            (LegacyOpeningStandings)GetForeignStandings.Invoke(league, new object[] { tag, day });

        private static Fixture NewFixture(int season, int match, int first, int second, DateTime date) =>
            (Fixture)Activator.CreateInstance(typeof(Fixture), Hidden, null,
                new object[] { season, match, 0, 10, 1, first, second, 1, date }, null);

        private static IEnumerable<int> SignedClubs(IReadOnlyList<Fixture> season) => season
            .TakeWhile(match => match.RoundIndex == 0).SelectMany(match => new[]
                { (match.Team1Index, match.ScheduledClub1Id), (match.Team2Index, match.ScheduledClub2Id) })
            .OrderBy(club => club.Item1).Select(club => club.Item2);

        private static void Swap(Dictionary<int, int> swaps, int first, int second)
        {
            swaps.Add(first, second);
            swaps.Add(second, first);
        }

        private static void Require(bool condition, string failure)
        {
            if (!condition)
                throw new InvalidOperationException(failure);
        }
    }
}
