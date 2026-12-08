using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;
using Cup = ESportsClub.Club.LegacyOpeningWorldCup;
using Fixture = ESportsClub.Club.LegacyRegularSchedule.Fixture;
using Team = ESportsClub.Club.LegacyOpeningLeague.LeagueTeam;
using Career = ESportsClub.Editor.LegacyOpeningWorldCupCareerValidation;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningWorldDivisions2018Validation
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        private const string Baseline2017 = "147422f2c032b481c4e8f8692be5147df62a09ace34ec7caafb42028390fa61c";
        private const string Baseline2018 = "e411914313f0f3d52988deadb4fa62fb55658448e34e9a6dcd196f9e91997f4e";
        private const string Baseline2019 = "37a58698997610ebd9751b465d91ce6d51bf853ee5faa9c9ab691f620f6fa4db";
        private const string Baseline2020 = "d8f7e214d048fcefde76234bf7f40ae0a165d7fc1bbdc80b356d1f38856c0960";
        private const string Baseline2021 = "556c657df07cc65cf317d1a8d4f85c9a23a1215ae7d11dab4bb123df7f618efc";
        private const string Baseline2022 = "6ca40a2c9004a7940a63f3e9e08ad0f834481e8ecb190b6b80c1fbd92eb64e16";
        private const string BaselineSpring2023 = "fff5f8c694234a7bd6e0fce2033c861d3b184261691b3b4d4e70c373140e7123";
        private static readonly int[] Midseason2019Order = { 1003, 2002, 3001, 4000, 5002, 1001, 2005, 3000, 4002, 5008 };
        private static readonly int[] Midseason2020Order = { 1001, 2007, 3000, 4007, 5001, 1004, 2001, 3020, 4005, 5002 };
        private static readonly int[] Midseason2021Order = { 1004, 2004, 3005, 4004, 5001, 1001, 2003, 3000, 4001, 5004 };
        private static readonly int[] Midseason2022Order = { 1004, 2005, 3003, 4005, 5005, 1003, 2002, 3002, 4000, 5002 };
        private static readonly int[] Midseason2023Order = { 1000, 2000, 3001, 4000, 5003, 1003, 2002, 3003, 4003, 5006 };
        private static readonly MethodInfo GetForeignSchedule = typeof(LegacyOpeningLeague)
            .GetMethod("GetWorldForeignSchedule", Hidden);
        private static readonly MethodInfo GetForeignStandings = typeof(LegacyOpeningLeague)
            .GetMethod("GetWorldForeignStandings", Hidden);
        private static readonly MethodInfo Simulate = typeof(LegacyOpeningLeague).GetMethod("SimulateAiMatch", Hidden,
            null, new[] { typeof(Fixture), typeof(Team), typeof(Team) }, null);

        public static void Run()
        {
            var league = CreateLeague();

            var teams = league.GetWorldMobaTeams().ToDictionary(team => team.Id);
            var spring2018 = new DateTime(2018, 5, 31);
            var summer2018 = new DateTime(2018, 11, 30);
            var spring2019 = new DateTime(2019, 5, 31);
            var summer2019 = new DateTime(2019, 11, 30);
            var spring2020 = new DateTime(2020, 5, 31);
            var summer2020 = new DateTime(2020, 11, 30);
            var spring2021 = new DateTime(2021, 5, 31);
            var summer2021 = new DateTime(2021, 11, 30);
            var spring2022 = new DateTime(2022, 5, 31);
            var summer2022 = new DateTime(2022, 11, 30);
            var spring2023 = new DateTime(2023, 5, 31);
            var summer2023 = new DateTime(2023, 11, 30);
            var previousDays = new[] { new DateTime(2017, 5, 31), new DateTime(2017, 11, 30), spring2018, summer2018, spring2019, summer2019, spring2020, summer2020, spring2021, summer2021, spring2022, summer2022, spring2023 };
            var currentDays = new[] { previousDays[1], spring2018, summer2018, spring2019, summer2019, spring2020, summer2020, spring2021, summer2021, spring2022, summer2022, spring2023, summer2023 };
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
                var june = league.GetWorldTopDivisionStandings(topId, new DateTime(2019, 6, 1));
                var december = league.GetWorldTopDivisionStandings(topId, new DateTime(2019, 12, 1));
                Require(june.SeasonId == 2019000000 + topId && june.Rows.SequenceEqual(
                        league.GetWorldTopDivisionStandings(topId, spring2019).Rows) &&
                    december.SeasonId == 2019001000 + topId && december.Rows.SequenceEqual(
                        league.GetWorldTopDivisionStandings(topId, summer2019).Rows),
                    "The 2019 June and December draws must continue to read their own settled seasons.");
                var leapSpring = league.GetWorldTopDivisionFixtures(topId, spring2020);
                var leapTable = league.GetWorldTopDivisionStandings(topId, spring2020);
                var lastSpringDay = league.GetWorldTopDivisionStandings(topId, new DateTime(2020, 6, 29));
                var firstSummerDay = league.GetWorldTopDivisionStandings(topId, new DateTime(2020, 6, 30));
                var leapSummer = league.GetWorldTopDivisionFixtures(topId, summer2020);
                var finalsTable = league.GetWorldTopDivisionStandings(topId, new DateTime(2020, 12, 1));
                Require(leapSpring.Count == 132 && leapSpring[0].Date == new DateTime(2020, 2, 3, 11, 0, 0) &&
                    leapSpring[^1].Date == new DateTime(2020, 5, 27, 11, 0, 0) &&
                    leapTable.SeasonId == 2020000000 + topId &&
                    leapTable.Rows.SequenceEqual(lastSpringDay.Rows) &&
                    firstSummerDay.SeasonId == 2020001000 + topId && firstSummerDay.SettledMatches == 0 &&
                    leapSummer.Count == 132 && leapSummer[0].Date == new DateTime(2020, 8, 2, 11, 0, 0) &&
                    leapSummer[^1].Date == new DateTime(2020, 11, 24, 11, 0, 0) &&
                    finalsTable.SeasonId == firstSummerDay.SeasonId && finalsTable.SettledMatches == 132 &&
                    finalsTable.Rows.SequenceEqual(league.GetWorldTopDivisionStandings(topId, summer2020).Rows),
                    "The leap-year schedule must switch on June 30 and use the November table for December.");
                var fixtures2021 = league.GetWorldTopDivisionFixtures(topId, summer2021);
                var springTable2021 = league.GetWorldTopDivisionStandings(topId, spring2021);
                var firstSummer2021 = league.GetWorldTopDivisionStandings(topId, new DateTime(2021, 7, 1));
                var finalsTable2021 = league.GetWorldTopDivisionStandings(topId, new DateTime(2021, 12, 1));
                Require(springTable2021.SeasonId == 2021000000 + topId && springTable2021.Rows.SequenceEqual(
                        league.GetWorldTopDivisionStandings(topId, new DateTime(2021, 6, 30)).Rows) &&
                    firstSummer2021.SeasonId == 2021001000 + topId && firstSummer2021.SettledMatches == 0 &&
                    fixtures2021.Count == 132 && fixtures2021[0].Date == new DateTime(2021, 8, 3, 11, 0, 0) &&
                    fixtures2021[^1].Date == new DateTime(2021, 11, 25, 11, 0, 0) &&
                    finalsTable2021.SeasonId == firstSummer2021.SeasonId && finalsTable2021.SettledMatches == 132 &&
                    finalsTable2021.Rows.SequenceEqual(league.GetWorldTopDivisionStandings(topId, summer2021).Rows),
                    "The 2021 summer schedule must switch on July 1 and supply the settled November table in December.");
                var fixtures2022 = league.GetWorldTopDivisionFixtures(topId, summer2022);
                var springTable2022 = league.GetWorldTopDivisionStandings(topId, spring2022);
                var firstSummer2022 = league.GetWorldTopDivisionStandings(topId, new DateTime(2022, 7, 1));
                var finalsTable2022 = league.GetWorldTopDivisionStandings(topId, new DateTime(2022, 12, 1));
                Require(fixtures2022.Count == 132 && fixtures2022[0].Date == new DateTime(2022, 8, 3, 11, 0, 0) &&
                    fixtures2022[^1].Date == new DateTime(2022, 11, 25, 11, 0, 0) &&
                    springTable2022.SeasonId == 2022000000 + topId &&
                    springTable2022.Rows.SequenceEqual(league.GetWorldTopDivisionStandings(topId, new DateTime(2022, 6, 30)).Rows) &&
                    firstSummer2022.SeasonId == 2022001000 + topId && firstSummer2022.SettledMatches == 0 &&
                    finalsTable2022.SeasonId == firstSummer2022.SeasonId && finalsTable2022.SettledMatches == 132 &&
                    finalsTable2022.Rows.SequenceEqual(league.GetWorldTopDivisionStandings(topId, summer2022).Rows),
                    "July 1 must switch to the original summer table and December must read its completed standings.");
                var fixtures2023 = league.GetWorldTopDivisionFixtures(topId, summer2023);
                var springTable2023 = league.GetWorldTopDivisionStandings(topId, spring2023);
                var firstSummer2023 = league.GetWorldTopDivisionStandings(topId, new DateTime(2023, 7, 1));
                var finalsTable2023 = league.GetWorldTopDivisionStandings(topId, new DateTime(2023, 12, 1));
                Require(fixtures2023.Count == 132 && fixtures2023[0].Date == new DateTime(2023, 8, 3, 11, 0, 0) &&
                    fixtures2023[^1].Date == new DateTime(2023, 11, 25, 11, 0, 0) &&
                    springTable2023.SeasonId == 2023000000 + topId &&
                    springTable2023.Rows.SequenceEqual(league.GetWorldTopDivisionStandings(topId, new DateTime(2023, 6, 30)).Rows) &&
                    firstSummer2023.SeasonId == 2023001000 + topId && firstSummer2023.SettledMatches == 0 &&
                    finalsTable2023.SeasonId == firstSummer2023.SeasonId && finalsTable2023.SettledMatches == 132 &&
                    finalsTable2023.Rows.SequenceEqual(league.GetWorldTopDivisionStandings(topId, summer2023).Rows) &&
                    league.GetWorldTopDivisionFixtures(topId, new DateTime(2024, 1, 1)).Count == 132,
                    "The 2023 calendar must read the settled November table in December and publish the next overseas schedule on January 1.");
            }
            Require(league.GetWorldTopDivisionFixtures(211, spring2018).Count == 0 &&
                league.GetWorldTopDivisionStandings(211, spring2018) == null,
                "An unplayed Chinese career must wait for real 2017 domestic results before producing the 2018 field.");
            Require(league.GetWorldCupStatus(Cup.MidSeason, new DateTime(2019, 6, 1)).Entry ==
                    LegacyOpeningLeague.WorldCupEntry.AwaitingStandings &&
                league.GetWorldCupStatus(Cup.GlobalFinals, new DateTime(2019, 12, 1)).Entry ==
                    LegacyOpeningLeague.WorldCupEntry.AwaitingStandings &&
                league.GetWorldCupStatus(Cup.MidSeason, new DateTime(2020, 6, 1)).Entry ==
                    LegacyOpeningLeague.WorldCupEntry.AwaitingStandings &&
                league.GetWorldCupStatus(Cup.GlobalFinals, new DateTime(2020, 12, 1)).Entry ==
                    LegacyOpeningLeague.WorldCupEntry.AwaitingStandings &&
                league.GetWorldCupStatus(Cup.MidSeason, new DateTime(2021, 6, 1)).Entry ==
                    LegacyOpeningLeague.WorldCupEntry.AwaitingStandings &&
                league.GetWorldCupStatus(Cup.GlobalFinals, new DateTime(2021, 12, 1)).Entry ==
                    LegacyOpeningLeague.WorldCupEntry.AwaitingStandings &&
                league.GetWorldCupStatus(Cup.MidSeason, new DateTime(2022, 6, 1)).Entry ==
                    LegacyOpeningLeague.WorldCupEntry.AwaitingStandings &&
                league.GetWorldCupStatus(Cup.GlobalFinals, new DateTime(2022, 12, 1)).Entry ==
                    LegacyOpeningLeague.WorldCupEntry.AwaitingStandings &&
                league.GetWorldCupStatus(Cup.MidSeason, new DateTime(2023, 6, 1)).Entry ==
                    LegacyOpeningLeague.WorldCupEntry.AwaitingStandings &&
                league.GetWorldCupStatus(Cup.GlobalFinals, new DateTime(2023, 12, 1)).Entry ==
                    LegacyOpeningLeague.WorldCupEntry.AwaitingStandings,
                "Overseas standings without a settled Chinese table do not qualify a world cup.");
            Require(Fingerprint(league, 2017) == Baseline2017 && Fingerprint(league, 2018) == Baseline2018 &&
                Fingerprint(league, 2019) == Baseline2019 && Fingerprint(league, 2020) == Baseline2020 &&
                Fingerprint(league, 2021) == Baseline2021 && Fingerprint(league, 2022) == Baseline2022 &&
                Fingerprint(league, spring2023) == BaselineSpring2023,
                "The 2023 qualification must preserve every previous top-division fixture and settled ranking.");
            Debug.Log("World qualifiers passed: four overseas regions, three active tiers each and thirteen real signup transitions through 2023 summer.");
        }

        public static void RunDomestic()
        {
            PlayThrough2018();
            Debug.Log("2018 world qualification passed: five actual May 31 and November 30 tables and both original sets of entrants.");
        }

        public static void RunDomestic2019()
        {
            PlayThroughSpring2019();
            Debug.Log("2019 mid-season qualification passed: five May 31 standings and the 10 confirmed June 1 entrants.");
        }

        public static void RunDomestic2019Summer() => PlayThroughSummer2019();

        public static void RunDomestic2020() => PlayThroughSpring2020();

        public static void RunDomestic2020Summer() => PlayThroughSummer2020();

        public static void RunDomestic2021() => PlayThroughSpring2021();

        public static void RunDomestic2021Summer() => PlayThroughSummer2021();

        public static void RunDomestic2022() => PlayThroughSpring2022();

        public static void RunDomestic2022Summer() => PlayThroughSummer2022();

        public static void RunDomestic2023() => PlayThroughSpring2023();

        public static void RunDomestic2023Summer()
        {
            var league = PlayThroughSpring2023("summer2023Playoffs");
            var june17 = new DateTime(2023, 6, 17);
            var midseason = league.GetWorldCupStatus(Cup.MidSeason, june17);
            var previousFinals = league.GetWorldCupStatus(Cup.GlobalFinals, new DateTime(2022, 12, 22));
            var december1 = new DateTime(2023, 12, 1);
            Require(league.GetWorldCupStatus(Cup.GlobalFinals, december1).Entry == LegacyOpeningLeague.WorldCupEntry.AwaitingStandings,
                "December qualification must wait for settled summer results after loading the original June save.");
            var summerStart = league.Summer2023StartDate;
            var summer = league.GetSummer2023Fixtures(league.GetEnrolledLeagueId(summerStart), summerStart);
            Require(summerStart == new DateTime(2023, 7, 1) && summer.Count == 132 &&
                summer[0].Date == new DateTime(2023, 8, 3, 11, 0, 0) &&
                summer[^1].Date == new DateTime(2023, 11, 25, 11, 0, 0),
                "Actual spring promotion and the older June save must open the original 2023 summer schedule.");
            Career.PlaySeason(league, summer);
            league.AdvanceAiMatchesThrough(summer[^1].Date.Date.AddDays(1));
            if (Career.PlayerPlayoff(league, "GetSummer2023Playoff") is { } playoff)
                Career.Play(league, playoff.Date, 20231128);

            var november30 = december1.AddDays(-1);
            league.AdvanceAiMatchesThrough(november30);
            var expected211 = league.GetSummer2023Standings(211, november30);
            var actual211 = league.GetWorldTopDivisionStandings(211, november30);
            Require(league.GetWorldTopDivisionFixtures(211, november30).SequenceEqual(league.GetSummer2023Fixtures(211, november30)) &&
                actual211?.SeasonId == 2023001211 && actual211.Rows.SequenceEqual(expected211.Rows) &&
                league.GetWorldCupStatus(Cup.GlobalFinals, new DateTime(2024, 12, 1)).Entry == LegacyOpeningLeague.WorldCupEntry.AwaitingStandings,
                "The World Finals must use the actual 211 summer table and await the 2024 domestic results.");
            var final = VerifyAndPlayFinals(league, new DateTime(2023, 12, 11, 11, 0, 0));
            var december22 = new DateTime(2023, 12, 22);
            var reloaded = ReloadCareer(league, december22);
            VerifyWorldReplay(final, reloaded.GetWorldCupStatus(Cup.GlobalFinals, december22));
            VerifyWorldReplay(midseason, reloaded.GetWorldCupStatus(Cup.MidSeason, june17));
            VerifyWorldReplay(previousFinals, reloaded.GetWorldCupStatus(Cup.GlobalFinals, new DateTime(2022, 12, 22)));
            Debug.Log("2023 World Finals results and the 2022/2023 archives survive the old June to new December checkpoint replay.");
        }

        private static LegacyOpeningLeague PlayThroughSpring2023(string absentPlayoffField = null)
        {
            var league = PlayThroughSummer2022("spring2023Playoffs");
            var december22 = new DateTime(2022, 12, 22);
            var previousFinals = league.GetWorldCupStatus(Cup.GlobalFinals, december22);
            var start = league.Spring2023StartDate;
            var spring = league.GetSpring2023Fixtures(league.GetEnrolledLeagueId(start), start);
            Require(start == new DateTime(2023, 1, 1) && spring.Count == 132 &&
                spring[0].Date == new DateTime(2023, 2, 3, 11, 0, 0) && spring[^1].Date == new DateTime(2023, 5, 28, 11, 0, 0),
                "The restored 2022 career and actual winter exchanges must open the original 2023 spring schedule.");
            Career.PlaySeason(league, spring);
            league.AdvanceAiMatchesThrough(spring[^1].Date.Date.AddDays(1));
            if (Career.PlayerPlayoff(league, "GetSpring2023Playoff") is { } playoff)
                Career.Play(league, playoff.Date, 20230531);

            var may31 = new DateTime(2023, 5, 31);
            league.AdvanceAiMatchesThrough(may31);
            var schedule211 = league.GetSpring2023Fixtures(211, may31);
            var expected211 = league.GetSpring2023Standings(211, may31);
            var actual211 = league.GetWorldTopDivisionStandings(211, may31);
            var summer211 = league.GetWorldTopDivisionFixtures(211, new DateTime(2023, 7, 1));
            Require(league.GetWorldTopDivisionFixtures(211, may31).SequenceEqual(schedule211) &&
                actual211?.SeasonId == 2023000211 && actual211.Rows.SequenceEqual(expected211.Rows) &&
                league.GetWorldTopDivisionFixtures(211, new DateTime(2023, 6, 30)).SequenceEqual(schedule211) &&
                summer211.Count == 132 && summer211[0].SeasonId == 2023001211 &&
                league.GetWorldTopDivisionFixtures(211, new DateTime(2024, 1, 1)).Count == 0,
                "The June draw must use the settled Chinese spring table before the original July 1 split.");
            var completed = VerifyAndPlayMidseason(league, may31, Midseason2023Order);
            var june17 = new DateTime(2023, 6, 17);
            var reloaded = ReloadCareer(league, june17, absentPlayoffField);
            VerifyWorldReplay(completed, reloaded.GetWorldCupStatus(Cup.MidSeason, june17));
            VerifyWorldReplay(previousFinals, reloaded.GetWorldCupStatus(Cup.GlobalFinals, december22));
            Debug.Log("2023 qualifying tables, mid-season results and the December 2022 archive survive checkpoint replay.");
            return reloaded;
        }

        private static LegacyOpeningLeague PlayThroughSummer2022(string absentPlayoffField = null)
        {
            var league = PlayThroughSpring2022();
            var june17 = new DateTime(2022, 6, 17);
            var midseason = league.GetWorldCupStatus(Cup.MidSeason, june17);
            league = ReloadCareer(league, june17, "summer2022Playoffs");
            VerifyWorldReplay(midseason, league.GetWorldCupStatus(Cup.MidSeason, june17));

            var december1 = new DateTime(2022, 12, 1);
            Require(league.GetWorldCupStatus(Cup.GlobalFinals, december1).Entry == LegacyOpeningLeague.WorldCupEntry.AwaitingStandings,
                "The 2022 World Finals draw must wait for actual summer results after loading the spring save.");
            var summerStart = league.Summer2022StartDate;
            var summer = league.GetSummer2022Fixtures(league.GetEnrolledLeagueId(summerStart), summerStart);
            Require(summerStart == new DateTime(2022, 7, 1) && summer.Count == 132 &&
                summer[0].Date == new DateTime(2022, 8, 3, 11, 0, 0) &&
                summer[^1].Date == new DateTime(2022, 11, 25, 11, 0, 0),
                "Actual 2022 spring promotion must open the original summer schedule.");
            Career.PlaySeason(league, summer);
            league.AdvanceAiMatchesThrough(summer[^1].Date.Date.AddDays(1));
            if (Career.PlayerPlayoff(league, "GetSummer2022Playoff") is { } playoff)
                Career.Play(league, playoff.Date, 20221128);

            var november30 = december1.AddDays(-1);
            league.AdvanceAiMatchesThrough(november30);
            var expected211 = league.GetSummer2022Standings(211, november30);
            var actual211 = league.GetWorldTopDivisionStandings(211, november30);
            Require(league.GetWorldTopDivisionFixtures(211, november30).SequenceEqual(league.GetSummer2022Fixtures(211, november30)) &&
                actual211?.SeasonId == 2022001211 && actual211.Rows.SequenceEqual(expected211.Rows),
                "December qualification must use the actual 211 summer results and exclude domestic playoffs from the table.");
            var final = VerifyAndPlayFinals(league, new DateTime(2022, 12, 11, 11, 0, 0));
            var december22 = new DateTime(2022, 12, 22);
            var reloaded = ReloadCareer(league, december22, absentPlayoffField);
            VerifyWorldReplay(final, reloaded.GetWorldCupStatus(Cup.GlobalFinals, december22));
            VerifyWorldReplay(midseason, reloaded.GetWorldCupStatus(Cup.MidSeason, june17));
            return reloaded;
        }

        internal static void ValidateContinuedWorldCareer()
        {
            var league = LegacyOpeningRegularSeasonValidation.StartContinuedTopDivisionValidation();
            var may31 = new DateTime(2024, 5, 31);
            var june16 = new DateTime(2024, 6, 16);
            var november30 = new DateTime(2024, 11, 30);
            var january2025 = new DateTime(2025, 1, 1);
            LegacyOpeningRegularSeasonValidation.SettleContinuedTopDivisionValidation(league, new DateTime(2024, 1, 1));
            var midseason = VerifyAndPlayMidseason(league, may31);
            Require(midseason.Entry == LegacyOpeningLeague.WorldCupEntry.PlayerQualified &&
                midseason.SettledPlayerMatches.Count > 0, "The two 2023 league titles must open a real 2024 midseason player path.");
            var summer = ReloadCareer(league, new DateTime(2024, 6, 30));
            VerifyWorldReplay(midseason, summer.GetWorldCupStatus(Cup.MidSeason, june16));
            LegacyOpeningRegularSeasonValidation.SettleContinuedTopDivisionValidation(summer, new DateTime(2024, 6, 30));
            summer.AdvanceAiMatchesThrough(november30);
            var finals = VerifyAndPlayFinals(summer, new DateTime(2024, 12, 10, 11, 0, 0));
            Require(finals.Entry == LegacyOpeningLeague.WorldCupEntry.PlayerQualified &&
                finals.SettledPlayerMatches.Count > 0, "The actual 2024 summer title must qualify the club and play its native World Finals.");
            var restored = ReloadCareer(summer, january2025);
            VerifyWorldReplay(midseason, restored.GetWorldCupStatus(Cup.MidSeason, june16));
            VerifyWorldReplay(finals, restored.GetWorldCupStatus(Cup.GlobalFinals, new DateTime(2024, 12, 21)));
            Debug.Log("2024 continued world career passed: five actual qualification regions, both native draws and January 2025 archive.");
        }

        private static LegacyOpeningLeague.WorldCupStatus VerifyAndPlayFinals(LegacyOpeningLeague league, DateTime kickoff)
        {
            int year = kickoff.Year;
            var december1 = new DateTime(year, 12, 1);
            var finalists = VerifyFinalsField(league, december1, year * 1000000 + 1000, kickoff);
            var qualified = league.GetWorldCupStatus(Cup.GlobalFinals, december1);
            var groupDates = new[] { 0, 2, 4 }.Select(offset => kickoff.AddDays(offset)).ToArray();
            var knockoutDates = new[] { 7, 8, 10 }.Select(offset => kickoff.AddDays(offset)).ToArray();
            Require(qualified.GroupMatches.GroupBy(match => match.Date).Select(round => (round.Key, round.Count()))
                    .SequenceEqual(groupDates.Select(date => (date, 16))) && qualified.GroupMatches.All(match => match.BestOf == 1) &&
                qualified.Definition.KnockoutDates.SequenceEqual(knockoutDates),
                "The original World Finals require 48 BO1s and the exact December BO5 knockout dates.");
            PlayWorldDates(league, groupDates.Concat(knockoutDates), year * 10000 + 1200 + kickoff.Day);
            var finalDay = knockoutDates[^1].Date;
            var final = league.GetWorldCupStatus(Cup.GlobalFinals, finalDay);
            Require(final.ChampionTeamId.HasValue && final.SettledAiMatches.Count + final.SettledPlayerMatches.Count == 55 &&
                final.KnockoutMatches.Count == 7 && final.KnockoutMatches.All(match => match.BestOf == 5) &&
                final.KnockoutMatches.GroupBy(match => match.Date).Select(round => (round.Key, round.Count()))
                    .SequenceEqual(new[] { (knockoutDates[0], 4), (knockoutDates[1], 2), (knockoutDates[2], 1) }),
                "The completed World Finals must contain four BO5 quarterfinals, two semifinals and one final.");
            VerifyWorldRewardRules(league, Cup.GlobalFinals, finalDay,
                final.Entry == LegacyOpeningLeague.WorldCupEntry.PlayerQualified, 16, 1000000, 600000, 100000);
            Debug.Log($"{year} World Finals qualification passed: five November 30 standings, 16 entrants, 48 BO1 and 7 BO5. " +
                $"Group order {string.Join(",", finalists)}. Champion {final.ChampionTeamId}.");
            return final;
        }

        private static LegacyOpeningLeague ReloadCareer(LegacyOpeningLeague league, DateTime day, string absentPlayoffField = null)
        {
            object checkpoint = typeof(LegacyOpeningLeague).GetMethod("CaptureCheckpoint", Hidden).Invoke(league, new object[] { day });
            var type = checkpoint.GetType();
            object data = JsonUtility.FromJson(JsonUtility.ToJson(checkpoint), type);
            if (absentPlayoffField != null)
                type.GetField(absentPlayoffField).SetValue(data, null);
            var (restored, restoredDay) = ((LegacyOpeningLeague, DateTime))type.GetMethod("Restore", Hidden).Invoke(data, null);
            Require(restoredDay == day, "The actual checkpoint must restore on the intended calendar day.");
            return restored;
        }

        private static void VerifyWorldReplay(LegacyOpeningLeague.WorldCupStatus expected, LegacyOpeningLeague.WorldCupStatus actual)
        {
            Require(actual.ChampionTeamId == expected.ChampionTeamId &&
                actual.Groups.SelectMany(group => group).Select(team => team.Id)
                    .SequenceEqual(expected.Groups.SelectMany(group => group).Select(team => team.Id)) &&
                actual.QualificationStandings.Keys.OrderBy(id => id).SequenceEqual(expected.QualificationStandings.Keys.OrderBy(id => id)) &&
                expected.QualificationStandings.All(table => actual.QualificationStandings[table.Key].Rows.SequenceEqual(table.Value.Rows)) &&
                actual.SettledAiMatches.Count == expected.SettledAiMatches.Count &&
                actual.SettledAiMatches.Zip(expected.SettledAiMatches, (first, second) => first.Fixture.Equals(second.Fixture) &&
                    first.WinnerSide == second.WinnerSide && first.LosingWins == second.LosingWins &&
                    first.Team1Players.SequenceEqual(second.Team1Players) && first.Team2Players.SequenceEqual(second.Team2Players)).All(equal => equal) &&
                actual.SettledPlayerMatches.Select(result => (result.Fixture.Date, result.WinnerSide, result.FinishedTick))
                    .SequenceEqual(expected.SettledPlayerMatches.Select(result => (result.Fixture.Date, result.WinnerSide, result.FinishedTick))),
                "The archive replay must preserve the actual qualification tables, ordered entrants, scores and winner.");
        }

        private static LegacyOpeningLeague PlayThroughSpring2022()
        {
            var league = PlayThroughSummer2021();
            var start = league.Spring2022StartDate;
            var spring = league.GetSpring2022Fixtures(league.GetEnrolledLeagueId(start), start);
            Require(start == new DateTime(2022, 1, 1) && spring.Count == 132 &&
                spring[0].Date == new DateTime(2022, 2, 3, 11, 0, 0) && spring[^1].Date == new DateTime(2022, 5, 28, 11, 0, 0),
                "Actual 2021 exchanges must open the original 2022 spring schedule.");
            Career.PlaySeason(league, spring);
            league.AdvanceAiMatchesThrough(spring[^1].Date.Date.AddDays(1));
            if (Career.PlayerPlayoff(league, "GetSpring2022Playoff") is { } playoff)
                Career.Play(league, playoff.Date, 20220531);

            var may31 = new DateTime(2022, 5, 31);
            league.AdvanceAiMatchesThrough(may31);
            var schedule211 = league.GetSpring2022Fixtures(211, may31);
            var expected211 = league.GetSpring2022Standings(211, may31);
            var actual211 = league.GetWorldTopDivisionStandings(211, may31);
            var summer211 = league.GetWorldTopDivisionFixtures(211, new DateTime(2022, 7, 1));
            Require(league.GetWorldTopDivisionFixtures(211, may31).SequenceEqual(schedule211) &&
                actual211?.SeasonId == 2022000211 && actual211.Rows.SequenceEqual(expected211.Rows) &&
                league.GetWorldTopDivisionFixtures(211, new DateTime(2022, 6, 30)).SequenceEqual(schedule211) &&
                summer211.Count == 132 && summer211[0].SeasonId == 2022001211 &&
                league.GetWorldTopDivisionFixtures(211, new DateTime(2023, 7, 1)).Count == 0,
                "World qualification must use the actual Chinese spring schedule and settle on the original calendar.");
            VerifyAndPlayMidseason(league, may31, Midseason2022Order);
            return league;
        }

        private static LegacyOpeningLeague.WorldCupStatus VerifyAndPlayMidseason(
            LegacyOpeningLeague league, DateTime may31, int[] archivedOrder = null)
        {
            int year = may31.Year;
            var expected = VerifyQualificationSnapshot(league, may31, year * 1000000, Cup.MidSeason);
            var status = league.GetWorldCupStatus(Cup.MidSeason, may31.AddDays(1));
            var entrants = status.Groups.SelectMany(group => group).Select(team => team.Id).ToArray();
            bool playerQualified = status.QualificationStandings.Values.SelectMany(table => table.Rows.Take(2)).Any(row => row.IsPlayer);
            int firstDay = DateTime.IsLeapYear(year) ? 8 : 9;
            var kickoff = new DateTime(year, 6, firstDay, 11, 0, 0);
            var groupDates = new[] { 0, 2, 4 }.Select(offset => kickoff.AddDays(offset)).ToArray();
            var knockoutDates = new[] { 5, 7 }.Select(offset => kickoff.AddDays(offset)).ToArray();
            Require(status.Entry == (playerQualified ? LegacyOpeningLeague.WorldCupEntry.PlayerQualified :
                    LegacyOpeningLeague.WorldCupEntry.AiOnly) &&
                status.QualificationStandings.Count == 5 && status.QualificationStandings.Values.All(table => table.ThroughDate == may31) &&
                entrants.SequenceEqual(expected) && (archivedOrder == null || entrants.SequenceEqual(archivedOrder)) &&
                status.SettledAiMatches.Count == 0 &&
                status.Definition.FirstMatch == groupDates[0] && status.Definition.KnockoutDates.SequenceEqual(knockoutDates) &&
                status.GroupMatches.GroupBy(match => match.Date).Select(round => (round.Key, round.Count()))
                    .SequenceEqual(groupDates.Select(date => (date, 15))) && status.GroupMatches.All(match => match.BestOf == 1) &&
                league.GetWorldCupStatus(Cup.MidSeason, may31).Entry == LegacyOpeningLeague.WorldCupEntry.BeforeQualification &&
                league.GetWorldCupStatus(Cup.GlobalFinals, new DateTime(year, 12, 1)).Entry == LegacyOpeningLeague.WorldCupEntry.AwaitingStandings,
                "The June draw must retain the 10 actual entrants and 45 original BO1s before the summer league is settled.");

            PlayWorldDates(league, groupDates.Concat(knockoutDates), year * 10000 + 609);
            var finalDay = knockoutDates[^1].Date;
            var completed = league.GetWorldCupStatus(Cup.MidSeason, finalDay);
            Require(completed.ChampionTeamId.HasValue &&
                completed.SettledAiMatches.Count + completed.SettledPlayerMatches.Count == 48 &&
                completed.KnockoutMatches.Count == 3 && completed.KnockoutMatches.All(match => match.BestOf == 5) &&
                completed.KnockoutMatches.GroupBy(match => match.Date).Select(round => (round.Key, round.Count()))
                    .SequenceEqual(new[] { (knockoutDates[0], 2), (knockoutDates[1], 1) }),
                "The actual group results must produce two BO5 semifinals and the original final.");
            VerifyWorldRewardRules(league, Cup.MidSeason, finalDay, playerQualified, 10, 400000, 240000, 40000);
            Debug.Log($"{year} mid-season qualification passed: five May 31 tables, 10 entrants, 45 BO1 and 3 BO5. " +
                $"June group order {string.Join(",", entrants)}. Champion {completed.ChampionTeamId}.");
            return completed;
        }

        private static void PlayWorldDates(LegacyOpeningLeague league, IEnumerable<DateTime> dates, int seed)
        {
            foreach (var kickoff in dates)
            {
                league.AdvanceAiMatchesThrough(kickoff.Date);
                while (league.GetDuePlayerFixture(kickoff.Date, _ => false)?.IsWorldCup == true)
                    Career.Play(league, kickoff.Date, seed++);
            }
        }

        private static void VerifyWorldRewardRules(LegacyOpeningLeague league, int cupId, DateTime finalDay,
            bool playerEntered, int entrantCount, long championCash, long runnerUpCash, long semifinalCash)
        {
            var config = typeof(LegacyOpeningLeague).GetField("config", Hidden).GetValue(league);
            var catalog = config.GetType().GetProperty("CupRewards", Hidden).GetValue(config);
            var find = catalog.GetType().GetMethod("TryFind", Hidden);
            for (int rank = 1; rank <= entrantCount; rank++)
            {
                long cash = rank switch { 1 => championCash, 2 => runnerUpCash, <= 4 => semifinalCash, _ => 0 };
                int points = rank switch { 1 => 200, 2 => 60, <= 4 => 50, <= 8 => 40, _ => 20 };
                object[] args = { cupId, rank, null };
                Require((bool)find.Invoke(catalog, args), "Every original World Cup placement has configured rewards.");
                object cup = args[2];
                Require((long)cup.GetType().GetMethod("Prize", Hidden).Invoke(cup, new object[] { rank }) == cash &&
                    (int)cup.GetType().GetMethod("Points", Hidden).Invoke(cup, new object[] { rank }) == points,
                    $"World Cup {cupId} rank {rank} must retain its original cash and points.");
            }
            var due = typeof(LegacyOpeningLeague).GetMethod("GetWorldCupAwardsDue", Hidden);
            var delivery = finalDay.AddDays(1);
            IEnumerable<(int CupId, int Rank, DateTime Delivery)> CurrentAwards(DateTime day) =>
                ((IEnumerable<(int CupId, int Rank, DateTime Delivery)>)due.Invoke(league, new object[] { day }))
                .Where(award => award.CupId == cupId && award.Delivery.Year == finalDay.Year);
            Require(!CurrentAwards(finalDay).Any() && CurrentAwards(delivery).Count() == (playerEntered ? 1 : 0),
                "Only a qualifying player receives a World Cup award the day after the final.");
        }

        private static LegacyOpeningLeague PlayThroughSummer2021()
        {
            var league = PlayThroughSpring2021();
            var december1 = new DateTime(2021, 12, 1);
            Require(league.GetWorldCupStatus(Cup.GlobalFinals, december1).Entry == LegacyOpeningLeague.WorldCupEntry.AwaitingStandings,
                "The 2021 World Finals draw must await actual summer results.");
            var summerStart = league.Summer2021StartDate;
            var summer = league.GetSummer2021Fixtures(league.GetEnrolledLeagueId(summerStart), summerStart);
            Require(summerStart == new DateTime(2021, 7, 1) && summer.Count == 132 &&
                summer[0].Date == new DateTime(2021, 8, 3, 11, 0, 0) &&
                summer[^1].Date == new DateTime(2021, 11, 25, 11, 0, 0),
                "Actual spring exchanges must open the original non-leap-year summer schedule.");
            Career.PlaySeason(league, summer);
            league.AdvanceAiMatchesThrough(summer[^1].Date.Date.AddDays(1));
            if (Career.PlayerPlayoff(league, "GetSummer2021Playoff") is { } playoff)
                Career.Play(league, playoff.Date, 20211128);

            var november30 = december1.AddDays(-1);
            league.AdvanceAiMatchesThrough(november30);
            var expected211 = league.GetSummer2021Standings(211, november30);
            var actual211 = league.GetWorldTopDivisionStandings(211, november30);
            Require(league.GetWorldTopDivisionFixtures(211, november30).SequenceEqual(league.GetSummer2021Fixtures(211, november30)) &&
                actual211?.SeasonId == 2021001211 && actual211.Rows.SequenceEqual(expected211.Rows),
                "December qualification must use the actual 211 summer results and exclude playoffs from the table.");
            var finalists = VerifyFinalsField(league, december1, 2021001000, new DateTime(2021, 12, 11, 11, 0, 0));
            var finals = league.GetWorldCupStatus(Cup.GlobalFinals, december1).Definition;
            var june = league.GetWorldCupStatus(Cup.MidSeason, new DateTime(2021, 6, 1));
            Require(finals.KnockoutDates.SequenceEqual(new[] { new DateTime(2021, 12, 18, 11, 0, 0),
                    new DateTime(2021, 12, 19, 11, 0, 0), new DateTime(2021, 12, 21, 11, 0, 0) }) &&
                june.Groups.SelectMany(group => group).Select(team => team.Id).SequenceEqual(Midseason2021Order) &&
                league.GetWorldCupStatus(Cup.GlobalFinals, new DateTime(2024, 12, 1)).Entry ==
                    LegacyOpeningLeague.WorldCupEntry.AwaitingStandings,
                "The World Finals must keep the original December dates and June archive without qualifying the 2024 World Finals.");
            Debug.Log($"2021 World Finals qualification passed: five settled November 30 tables, 16 entrants and December 11 kickoff. " +
                $"Group order {string.Join(",", finalists)}.");
            return league;
        }

        private static LegacyOpeningLeague PlayThroughSpring2021()
        {
            var league = PlayThroughSummer2020();
            var start = league.Spring2021StartDate;
            var spring = league.GetSpring2021Fixtures(league.GetEnrolledLeagueId(start), start);
            Require(start == new DateTime(2021, 1, 1) && spring.Count == 132 &&
                spring[0].Date == new DateTime(2021, 2, 3, 11, 0, 0) && spring[^1].Date == new DateTime(2021, 5, 28, 11, 0, 0),
                "Actual 2020 exchanges must open the original non-leap-year 2021 spring schedule.");
            Career.PlaySeason(league, spring);
            league.AdvanceAiMatchesThrough(spring[^1].Date.Date.AddDays(1));
            if (Career.PlayerPlayoff(league, "GetSpring2021Playoff") is { } playoff)
                Career.Play(league, playoff.Date, 20210531);

            var may31 = new DateTime(2021, 5, 31);
            league.AdvanceAiMatchesThrough(may31);
            var schedule211 = league.GetSpring2021Fixtures(211, may31);
            var expected211 = league.GetSpring2021Standings(211, may31);
            var actual211 = league.GetWorldTopDivisionStandings(211, may31);
            var summer211 = league.GetWorldTopDivisionFixtures(211, new DateTime(2021, 7, 1));
            Require(league.GetWorldTopDivisionFixtures(211, may31).SequenceEqual(schedule211) &&
                actual211?.SeasonId == 2021000211 && actual211.Rows.SequenceEqual(expected211.Rows) &&
                league.GetWorldTopDivisionFixtures(211, new DateTime(2021, 6, 30)).SequenceEqual(schedule211) &&
                summer211.Count == 132 && summer211[0].SeasonId == 2021001211,
                "The 2021 world draw must use the settled Chinese spring table before the July 1 summer split.");
            var expected = VerifyQualificationSnapshot(league, may31, 2021000000, Cup.MidSeason);
            var status = league.GetWorldCupStatus(Cup.MidSeason, may31.AddDays(1));
            var entrants = status.Groups.SelectMany(group => group).Select(team => team.Id).ToArray();
            bool playerQualified = status.QualificationStandings.Values.SelectMany(table => table.Rows.Take(2)).Any(row => row.IsPlayer);
            Require(status.Entry == (playerQualified ? LegacyOpeningLeague.WorldCupEntry.PlayerQualified :
                    LegacyOpeningLeague.WorldCupEntry.AiOnly) &&
                status.QualificationStandings.Count == 5 && status.QualificationStandings.Values.All(table => table.ThroughDate == may31) &&
                entrants.SequenceEqual(expected) && entrants.SequenceEqual(Midseason2021Order) && status.SettledAiMatches.Count == 0 &&
                status.Definition.FirstMatch == new DateTime(2021, 6, 9, 11, 0, 0) &&
                status.Definition.KnockoutDates.SequenceEqual(new[] { new DateTime(2021, 6, 14, 11, 0, 0), new DateTime(2021, 6, 16, 11, 0, 0) }) &&
                league.GetWorldCupStatus(Cup.MidSeason, may31).Entry == LegacyOpeningLeague.WorldCupEntry.BeforeQualification,
                "The June 1 draw must resolve the 10 actual entrants on the original dates.");
            Debug.Log($"2021 mid-season qualification passed: five May 31 standings, 10 entrants, June 9 kickoff and June 14/16 BO5 dates. " +
                $"June group order {string.Join(",", entrants)}.");
            return league;
        }

        private static LegacyOpeningLeague PlayThroughSummer2020()
        {
            var league = PlayThroughSpring2020();
            var december1 = new DateTime(2020, 12, 1);
            Require(league.GetWorldCupStatus(Cup.GlobalFinals, december1).Entry == LegacyOpeningLeague.WorldCupEntry.AwaitingStandings,
                "The 2020 World Finals draw must await real results from all summer leagues.");
            var summerStart = league.Summer2020StartDate;
            var summer = league.GetSummer2020Fixtures(league.GetEnrolledLeagueId(summerStart), summerStart);
            Require(summerStart == new DateTime(2020, 6, 30) && summer.Count == 132 &&
                summer[0].Date == new DateTime(2020, 8, 2, 11, 0, 0) &&
                summer[^1].Date == new DateTime(2020, 11, 24, 11, 0, 0),
                "The actual spring exchanges must open the original leap-year summer schedule.");
            Career.PlaySeason(league, summer);
            league.AdvanceAiMatchesThrough(summer[^1].Date.Date.AddDays(1));
            if (Career.PlayerPlayoff(league, "GetSummer2020Playoff") is { } playoff)
                Career.Play(league, playoff.Date, 20201127);

            var november30 = december1.AddDays(-1);
            league.AdvanceAiMatchesThrough(november30);
            var expected211 = league.GetSummer2020Standings(211, november30);
            var actual211 = league.GetWorldTopDivisionStandings(211, november30);
            Require(league.GetWorldTopDivisionFixtures(211, november30).SequenceEqual(league.GetSummer2020Fixtures(211, november30)) &&
                actual211?.SeasonId == 2020001211 && actual211.Rows.SequenceEqual(expected211.Rows),
                "December qualification must read actual 211 summer results and exclude the playoff from the standings.");
            var finalists = VerifyFinalsField(league, december1, 2020001000, new DateTime(2020, 12, 10, 11, 0, 0));
            var finals = league.GetWorldCupStatus(Cup.GlobalFinals, december1).Definition;
            var june = league.GetWorldCupStatus(Cup.MidSeason, new DateTime(2020, 6, 1));
            Require(finals.KnockoutDates.SequenceEqual(new[] { new DateTime(2020, 12, 17, 11, 0, 0),
                    new DateTime(2020, 12, 18, 11, 0, 0), new DateTime(2020, 12, 20, 11, 0, 0) }) &&
                june.Groups.SelectMany(group => group).Select(team => team.Id).SequenceEqual(Midseason2020Order) &&
                league.GetWorldCupStatus(Cup.GlobalFinals, new DateTime(2024, 12, 1)).Entry ==
                    LegacyOpeningLeague.WorldCupEntry.AwaitingStandings,
                "The original leap-year World Finals dates must preserve the archived June field while the next domestic qualification awaits results.");
            Debug.Log($"2020 World Finals qualification passed: five settled November 30 tables, 16 entrants and December 10 kickoff. " +
                $"Group order {string.Join(",", finalists)}.");
            return league;
        }

        private static LegacyOpeningLeague PlayThroughSpring2020()
        {
            var league = PlayThroughSummer2019();
            var yearStart = league.Spring2020StartDate;
            var spring = league.GetSpring2020Fixtures(league.GetEnrolledLeagueId(yearStart), yearStart);
            Require(spring.Count == 132 && spring[^1].Date == new DateTime(2020, 5, 27, 11, 0, 0),
                "Settled 2019 exchanges must open the original 2020 leap-year schedule.");
            Career.PlaySeason(league, spring);
            var close = spring[^1].Date.Date.AddDays(1);
            league.AdvanceAiMatchesThrough(close);
            if (Career.PlayerPlayoff(league, "GetSpring2020Playoff") is { } playoff)
                Career.Play(league, playoff.Date, 20200530);

            var may31 = new DateTime(2020, 5, 31);
            league.AdvanceAiMatchesThrough(may31);
            var actual = league.GetSpring2020Standings(211, may31);
            var qualified = league.GetWorldTopDivisionStandings(211, may31);
            Require(league.GetWorldTopDivisionFixtures(211, may31).SequenceEqual(league.GetSpring2020Fixtures(211, may31)) &&
                qualified?.SeasonId == 2020000211 && qualified.Rows.SequenceEqual(actual.Rows) &&
                league.GetWorldTopDivisionFixtures(211, new DateTime(2020, 6, 29)).Count == 132 &&
                league.GetWorldTopDivisionFixtures(211, new DateTime(2020, 6, 30))[0].SeasonId == 2020001211,
                "The June draw must use China's settled spring table before its original June 30 summer split.");
            var expected = VerifyQualificationSnapshot(league, may31, 2020000000, Cup.MidSeason);

            var june1 = may31.AddDays(1);
            var status = league.GetWorldCupStatus(Cup.MidSeason, june1);
            var actualEntrants = status.Groups.SelectMany(group => group).Select(team => team.Id).ToArray();
            var playerIsSeeded = status.QualificationStandings.Values.SelectMany(table => table.Rows.Take(2)).Any(row => row.IsPlayer);
            Require(status.Entry == (playerIsSeeded ? LegacyOpeningLeague.WorldCupEntry.PlayerQualified :
                    LegacyOpeningLeague.WorldCupEntry.AiOnly) && status.QualificationStandings.Count == 5 &&
                status.QualificationStandings.Values.All(table => table.ThroughDate == may31) &&
                actualEntrants.SequenceEqual(expected) && actualEntrants.SequenceEqual(Midseason2020Order) && status.SettledAiMatches.Count == 0 &&
                status.Definition.FirstMatch == new DateTime(2020, 6, 8, 11, 0, 0) &&
                status.Definition.KnockoutDates.SequenceEqual(new[] { new DateTime(2020, 6, 13, 11, 0, 0), new DateTime(2020, 6, 15, 11, 0, 0) }),
                "The June 1 career draw must resolve the 10 league qualifiers and retain the original leap-year match dates.");
            Debug.Log($"2020 mid-season qualification passed: five May 31 standings, 10 entrants, first match June 8. " +
                $"June group order {string.Join(",", actualEntrants)}.");
            return league;
        }

        private static LegacyOpeningLeague PlayThroughSummer2019()
        {
            var league = PlayThroughSpring2019();
            var june1 = new DateTime(2019, 6, 1);
            var juneBefore = league.GetWorldCupStatus(Cup.MidSeason, june1);
            var expectedJune = juneBefore.Groups.SelectMany(group => group).Select(team => team.Id).ToArray();
            var december1 = new DateTime(2019, 12, 1);
            Require(league.GetWorldCupStatus(Cup.GlobalFinals, december1).Entry == LegacyOpeningLeague.WorldCupEntry.AwaitingStandings,
                "December qualification must wait for settled summer results.");

            if (Career.PlayerPlayoff(league, "GetSpring2019Playoff") is { } springPlayoff)
                Career.Play(league, springPlayoff.Date, 20190531);
            var summerStart = league.Summer2019StartDate;
            var summer = league.GetSummer2019Fixtures(league.GetEnrolledLeagueId(summerStart), summerStart);
            Require(summer.Count == 132, "Actual 2019 spring standings and promotion matches must open the original summer fixtures.");
            Career.PlaySeason(league, summer);
            if (Career.PlayerPlayoff(league, "GetSummer2019Playoff") is { } summerPlayoff)
                Career.Play(league, summerPlayoff.Date, 20191128);

            var november30 = december1.AddDays(-1);
            league.AdvanceAiMatchesThrough(november30);
            var expected211 = league.GetSummer2019Standings(211, november30);
            var actual211 = league.GetWorldTopDivisionStandings(211, november30);
            Require(league.GetWorldTopDivisionFixtures(211, november30).SequenceEqual(league.GetSummer2019Fixtures(211, november30)) &&
                actual211?.SeasonId == 2019001211 && actual211.Rows.SequenceEqual(expected211.Rows),
                "December qualification must read China's actual 211 summer schedule and standings.");
            var actualEntrants = VerifyFinalsField(league, december1, 2019001000, new DateTime(2019, 12, 11, 11, 0, 0));
            var juneAfter = league.GetWorldCupStatus(Cup.MidSeason, june1);
            Require(juneAfter.Groups.SelectMany(group => group).Select(team => team.Id).SequenceEqual(expectedJune),
                "The December draw must preserve the archived June field.");
            Debug.Log($"2019 world qualification passed: five actual May 31 and November 30 tables, 10 June entrants and 16 December entrants. " +
                $"December group order {string.Join(",", actualEntrants)}.");
            return league;
        }

        private static int[] VerifyFinalsField(LegacyOpeningLeague league, DateTime december1, int seasonPrefix, DateTime kickoff)
        {
            var november30 = december1.AddDays(-1);
            var expectedDecember = VerifyQualificationSnapshot(league, november30, seasonPrefix, Cup.GlobalFinals);
            var december = league.GetWorldCupStatus(Cup.GlobalFinals, december1);
            var seeds = december.QualificationStandings.Values.SelectMany(table => table.Rows.Take(3)).ToArray();
            var actualEntrants = december.Groups.SelectMany(group => group).Select(team => team.Id).ToArray();
            var remaining = actualEntrants.Except(seeds.Select(row => row.TeamId)).ToArray();
            var pool = league.GetWorldMobaTeams();
            int player = pool.Single(team => team.Name == league.PlayerClub.Name).Id;
            Require(december.Entry == (seeds.Any(row => row.IsPlayer) ? LegacyOpeningLeague.WorldCupEntry.PlayerQualified :
                    LegacyOpeningLeague.WorldCupEntry.AiOnly) && december.QualificationStandings.Count == 5 &&
                december.QualificationStandings.Values.All(table => table.ThroughDate == november30) &&
                actualEntrants.SequenceEqual(expectedDecember) && seeds.All(row => actualEntrants.Contains(row.TeamId)) &&
                pool.Count == 240 && remaining.Length == 1 && remaining[0] != player && pool.Any(team => team.Id == remaining[0]) &&
                december.SettledAiMatches.Count == 0 && december.Definition.FirstMatch == kickoff,
                "The December 1 career draw must confirm 15 league qualifiers and one eligible wildcard before play begins.");
            return actualEntrants;
        }

        private static LegacyOpeningLeague PlayThroughSpring2019()
        {
            var league = PlayThrough2018();
            if (Career.PlayerPlayoff(league, "GetSummer2018Playoff") is { } winterPlayoff)
                Career.Play(league, winterPlayoff.Date, 20181128);
            var yearStart = new DateTime(2019, 1, 1);
            var spring = league.GetSpring2019Fixtures(league.GetEnrolledLeagueId(yearStart), yearStart);
            Require(spring.Count == 132, "Settled 2018 ranks and playoffs must open the original 2019 spring schedule.");
            Career.PlaySeason(league, spring);

            var may31 = new DateTime(2019, 5, 31);
            var close = spring[^1].Date.Date.AddDays(1);
            league.AdvanceAiMatchesThrough(close);
            var actual = league.GetSpring2019Standings(211, may31);
            var qualified = league.GetWorldTopDivisionStandings(211, may31);
            Require(ReferenceEquals(league.GetWorldTopDivisionFixtures(211, may31), league.GetSpring2019Fixtures(211, may31)) &&
                qualified?.SeasonId == 2019000211 && qualified.Rows.SequenceEqual(actual.Rows),
                "June 2019 must read China's actual settled 211 standings.");
            VerifyQualificationSnapshot(league, may31, 2019000000, Cup.MidSeason);

            var june1 = may31.AddDays(1);
            var status = league.GetWorldCupStatus(Cup.MidSeason, june1);
            var ranks = status.QualificationStandings.Values.SelectMany(table => table.Rows.Take(2)).ToArray();
            var actualEntrants = status.Groups.SelectMany(group => group).Select(team => team.Id).ToArray();
            Require(status.Entry == (ranks.Any(row => row.IsPlayer) ? LegacyOpeningLeague.WorldCupEntry.PlayerQualified :
                    LegacyOpeningLeague.WorldCupEntry.AiOnly) && status.QualificationStandings.Count == 5 &&
                status.QualificationStandings.Values.All(table => table.ThroughDate == may31) &&
                actualEntrants.SequenceEqual(Midseason2019Order) && actualEntrants.ToHashSet().SetEquals(ranks.Select(row => row.TeamId)) &&
                status.SettledAiMatches.Count == 0 && status.Definition.FirstMatch.Date == new DateTime(2019, 6, 9),
                "The June 1 career draw must resolve the 10 actual qualifying teams before play begins.");
            Require(league.GetWorldCupStatus(Cup.MidSeason, may31).Entry == LegacyOpeningLeague.WorldCupEntry.BeforeQualification &&
                close == new DateTime(2019, 5, 29),
                "Spring settlement and the June draw must keep their original dates.");
            return league;
        }

        private static LegacyOpeningLeague PlayThrough2018()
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
            VerifyQualificationSnapshot(league, may31, 2018000000, Cup.MidSeason);

            if (Career.PlayerPlayoff(league, "GetSpring2018Playoff") is { } springPlayoff)
                Career.Play(league, springPlayoff.Date, 161811);
            var summerStart = league.Summer2018StartDate;
            var summer = league.GetSummer2018Fixtures(league.GetEnrolledLeagueId(summerStart), summerStart);
            Require(summer.Count == 132, "Real spring results and exchanges must open the original July schedule.");
            Career.PlaySeason(league, summer);
            var november30 = new DateTime(2018, 11, 30);
            league.AdvanceAiMatchesThrough(november30);
            var autumnChina = league.GetWorldTopDivisionStandings(211, november30);
            var actualSummer = league.GetSummer2018Standings(211, november30);
            Require(ReferenceEquals(league.GetWorldTopDivisionFixtures(211, november30), league.GetSummer2018Fixtures(211, november30)) &&
                autumnChina?.SeasonId == 2018001211 && autumnChina.Rows.SequenceEqual(actualSummer.Rows) &&
                league.GetWorldTopDivisionStandings(211, may31).Rows.SequenceEqual(chinese.Rows),
                "December qualification must use actual summer results without changing the archived spring standings.");
            VerifyQualificationSnapshot(league, november30, 2018001000, Cup.GlobalFinals);
            return league;
        }

        private static int[] VerifyQualificationSnapshot(LegacyOpeningLeague league, DateTime day, int seasonPrefix, int cupId)
        {
            var ranks = new Dictionary<int, IReadOnlyList<int>>();
            foreach (int leagueId in Enumerable.Range(211, 5))
            {
                var table = league.GetWorldTopDivisionStandings(leagueId, day);
                Require(table?.SeasonId == seasonPrefix + leagueId && table.ThroughDate == day &&
                    table.SettledMatches == 132 && table.Rows.All(row => row.Played == 22),
                    $"Qualification must use league {leagueId}'s complete original {day:yyyy-MM-dd} table.");
                ranks.Add(leagueId, table.Rows.Select(row => row.TeamId).ToArray());
            }
            var cup = Cup.Load(cupId, day.Year);
            var roster = league.GetWorldMobaTeams();
            int player = roster.Single(team => team.Name == league.PlayerClub.Name).Id;
            var random = new LegacyMobaRandom(unchecked((17729 ^ cupId ^ day.Year) & int.MaxValue));
            Require(cup.TryCreateGroupStage(day.AddDays(1), ranks, player, roster.Select(team => team.Id).ToArray(), random, out var groups),
                "The original draw must accept the complete actual field.");
            var expected = ranks.SelectMany(pair => pair.Value.Take(cup.RequiredLeagueRanks[pair.Key])).ToHashSet();
            var entrantIds = groups.Participants.SelectMany(entrant => entrant).ToArray();
            Require(expected.IsSubsetOf(entrantIds) && entrantIds.Length == (cupId == Cup.MidSeason ? 10 : 16) &&
                entrantIds.Except(expected).All(team => team != player && roster.Any(candidate => candidate.Id == team)) &&
                groups.PlayerMustEnter == expected.Contains(player),
                "The actual league seeds must qualify, with one eligible additional wildcard only in December.");
            return entrantIds;
        }

        private static string Fingerprint(LegacyOpeningLeague league, int year) =>
            Fingerprint(league, new DateTime(year, 5, 31), new DateTime(year, 11, 30));

        private static string Fingerprint(LegacyOpeningLeague league, params DateTime[] dates)
        {
            var summary = new StringBuilder();
            foreach (var through in dates)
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
