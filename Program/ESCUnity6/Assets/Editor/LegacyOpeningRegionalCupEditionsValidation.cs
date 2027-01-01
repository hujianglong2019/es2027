using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEditor;
using UnityEngine;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Random = System.Random;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningRegionalCupEditionsValidation
    {
        [MenuItem("Tools/ESports Club/Validate Annual Regional Cups")]
        public static void Run() => LegacyOpeningRegularSeasonValidation.ValidateRegionalCupEditions();

        [MenuItem("Tools/ESports Club/Validate Summer 2019 Regional Cups")]
        public static void RunSummer2019() => LegacyOpeningRegularSeasonValidation.ValidateSummer2019RegionalCups();

        [MenuItem("Tools/ESports Club/Validate Four-Team Regional Cups")]
        public static void RunFourTeamCups() => LegacyOpeningRegularSeasonValidation.ValidateFourTeamRegionalCups();

        [MenuItem("Tools/ESports Club/Validate Spring 2020 Regional Cups")]
        public static void RunSpring2020() => LegacyOpeningRegularSeasonValidation.ValidateSpring2020RegionalCups();

        [MenuItem("Tools/ESports Club/Validate Summer Mini Cups in 2019")]
        public static void RunSummerMiniCups2019() => LegacyOpeningRegularSeasonValidation.ValidateSummerMiniCups2019();

        [MenuItem("Tools/ESports Club/Validate Summer Mini Cups in 2020")]
        public static void RunSummerMiniCups2020() => LegacyOpeningRegularSeasonValidation.ValidateSummerMiniCups2020();

        [MenuItem("Tools/ESports Club/Validate One-Day Round Robin Cups")]
        public static void RunRoundRobinCups() => LegacyOpeningRegularSeasonValidation.ValidateOneDayRoundRobinCups();

        [MenuItem("Tools/ESports Club/Validate Spring 2021 Regional Cups")]
        public static void RunSpring2021() => LegacyOpeningRegularSeasonValidation.ValidateSpring2021RegionalCups();

        [MenuItem("Tools/ESports Club/Validate Summer Round Robin Cups")]
        public static void RunSummerRoundRobinCups() => LegacyOpeningRegularSeasonValidation.ValidateSummerRoundRobinCups2019();

        [MenuItem("Tools/ESports Club/Validate Summer 2021 Regional Cups")]
        public static void RunSummer2021() => LegacyOpeningRegularSeasonValidation.ValidateSummerRoundRobinCups2021();

        [MenuItem("Tools/ESports Club/Validate Expanded Spring Cups")]
        public static void RunExpandedSpringCups() => LegacyOpeningRegularSeasonValidation.ValidateExpandedSpringCups();

        [MenuItem("Tools/ESports Club/Validate Spring 2022 Regional Cups")]
        public static void RunSpring2022() => LegacyOpeningRegularSeasonValidation.ValidateSpring2022RegionalCups();

        [MenuItem("Tools/ESports Club/Validate January Fixed-Club Cups")]
        public static void RunFixedJanuaryCups() => LegacyOpeningRegularSeasonValidation.ValidateFixedJanuaryCups();

        [MenuItem("Tools/ESports Club/Validate London and Golden Mouse Cups")]
        public static void RunSmallGroupPlayoffs() => LegacyOpeningRegularSeasonValidation.ValidateSmallGroupPlayoffCups();

        [MenuItem("Tools/ESports Club/Validate the 2022 Fixed-Club and Group Cups")]
        public static void Run2022FixedAndGroupCups() => LegacyOpeningRegularSeasonValidation.Validate2022FixedAndGroupCups();
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static LegacyOpeningLeague ValidateRegionalCupEditions()
        {
            var league = CreateLeague();
            league.Settings.SetEmailAutoConfirmed(Email.CupSecretaryEnd, false);
            for (int year = 2017; year <= 2022; year++)
            {
                var expected = new[]
                {
                    (1, 1, 7), (3, 1, 12), (2, 1, 16), (4, 1, 21), (5, 2, 9), (6, 2, 13),
                    (501, 2, 14), (7, 2, 23), (11, 3, 7), (10, 3, 12), (8, 3, 21), (9, 3, 28),
                    (15, 4, 4), (14, 4, 9), (12, 4, 18), (13, 4, 25), (18, 5, 11), (16, 5, 23), (17, 5, 25),
                    (19, 7, 7), (21, 7, 12), (20, 7, 16), (22, 7, 21), (23, 8, 9), (24, 8, 13), (25, 8, 23),
                    (29, 9, 4), (28, 9, 9), (26, 9, 18), (27, 9, 25),
                    (33, 10, 2), (32, 10, 7), (30, 10, 16), (31, 10, 23), (36, 11, 8), (34, 11, 20), (35, 11, 22)
                };
                var editions = RegionalCupItems(InvokeRegionalCup(league, "GetOpeningCups", year));
                Require(editions.Select(cup => ((int)ReadRegionalCup(cup, "Id"), (DateTime)ReadRegionalCup(cup, "FirstDay")))
                    .SequenceEqual(expected.Select(row => (row.Item1, new DateTime(year, 1, 1)
                        .AddDays(new DateTime(2017, row.Item2, row.Item3).DayOfYear - 1)))),
                    $"All thirty-seven original regional cup cycles and kickoff dates must be available in {year}.");
            }

            var oldRegistration = new DateTime(2017, 2, 1);
            RegisterRegionalCup(league, oldRegistration, 501);
            PlayYouthCup(league, 2017);
            ClaimYouthCup(league, 2017);
            var oldQualifier = RegionalCupFirstMatch(league, 2017, 501);
            var firstYearEntrants = RegionalCupEntrants(league, 2017, 501);
            league = ReloadFirstCupWithoutYear(league, new DateTime(2017, 2, 17));
            Require(league.CupPoints == 10 && league.GetMobaResult(RegionalCupFirstMatch(league, 2017, 501)) != null,
                "Old v1 cup snapshots without a year must keep their played fixture and claimed prize.");

            SettleControlledSeason(league, league.RegularFixtures, 12);
            var july2017 = league.NextSeasonStartDate;
            SettleControlledSeason(league, league.GetNextSeasonFixtures(july2017), 12);
            var january2018 = league.WinterSeasonStartDate;
            (league, _) = Reload(league, january2018);
            var registration = new DateTime(2018, 2, 1);
            var mailbox = ReadRegionalCup(league, "CupRegistration");
            InvokeRegionalCup(mailbox, "ProcessDay", registration.AddDays(-1));
            Require(!(bool)ReadRegionalCup(league, "HasPendingCupRegistration"),
                "Loading a previous career must not reissue its old cup registration letters.");
            RegisterRegionalCup(league, registration, 501);
            var newQualifier = RegionalCupFirstMatch(league, 2018, 501);
            Require(newQualifier.Date == new DateTime(2018, 2, 14, 11, 0, 0) &&
                ReadRegionalCup(newQualifier, "MatchId").Equals(ReadRegionalCup(oldQualifier, "MatchId")) &&
                !ReadRegionalCup(newQualifier, "SeasonId").Equals(ReadRegionalCup(oldQualifier, "SeasonId")) &&
                !RegionalCupEntrants(league, 2018, 501).SequenceEqual(firstYearEntrants),
                "The repeated Youth Cup must use its own fresh qualifiers and edition identity at the original hour.");
            PlayYouthCup(league, 2018);
            ClaimYouthCup(league, 2018);
            long balance = league.Balance;
            (league, _) = Reload(league, new DateTime(2018, 2, 17));
            CheckJourneyFinish(league, new DateTime(2018, 2, 17), 501, (2017, 1), (2018, 1), 2);
            Require(league.CupPoints == 20 && league.Balance == balance &&
                league.GetMobaResult(RegionalCupFirstMatch(league, 2017, 501))?.WinnerSide == 0 &&
                league.GetMobaResult(RegionalCupFirstMatch(league, 2018, 501))?.WinnerSide == 0 &&
                !(bool)ReadRegionalCup(league, "HasPendingCupRegistration"),
                "Both Youth Cup editions must restore their own settled qualifier, mail and awarded points exactly once.");

            var spring2018 = league.GetSpring2018Fixtures(league.GetEnrolledLeagueId(january2018), january2018);
            SettleRemainingRegionalValidationLeague(league, spring2018);
            var july2018 = new DateTime(2018, 7, 1);
            var summer2018 = league.GetSummer2018Fixtures(league.GetEnrolledLeagueId(july2018), july2018);
            SettleRemainingRegionalValidationLeague(league, summer2018);
            var spring2019 = league.Spring2019StartDate;
            (league, _) = Reload(league, spring2019);

            var april = new DateTime(2019, 4, 1);
            mailbox = ReadRegionalCup(league, "CupRegistration");
            InvokeRegionalCup(mailbox, "ProcessDay", april);
            var aprilMail = RegionalCupRegistrationMail(mailbox, april);
            Require((bool)InvokeRegionalCup(mailbox, "Toggle", aprilMail, 15, april) &&
                (bool)InvokeRegionalCup(mailbox, "Toggle", aprilMail, 14, april),
                "April must allow both original events in the same monthly letter.");
            (league, _) = Reload(league, april);
            mailbox = ReadRegionalCup(league, "CupRegistration");
            aprilMail = RegionalCupRegistrationMail(mailbox, april);
            Require((bool)InvokeRegionalCup(aprilMail, "IsSelected", 15) &&
                (bool)InvokeRegionalCup(aprilMail, "IsSelected", 14) &&
                (string)InvokeRegionalCup(mailbox, "Confirm", aprilMail, april) == "",
                "Reopening April's letter must restore both choices and accept them together.");
            var stardom = RegionalCupFirstMatch(league, 2019, 15);
            Require(stardom.Date == april.AddDays(3).AddHours(11) && stardom.BestOf == 1,
                "The original Stardom opener must be a BO1 at April 4 11:00.");
            PlayRegionalDays(league, stardom.Date, stardom.Date.AddDays(2));
            ClaimRegionalAward(league, 15, stardom.Date.AddDays(3), 30000, 10);
            var sydney = RegionalCupFirstMatch(league, 2019, 14);
            PlayRegionalDays(league, sydney.Date, sydney.Date.AddDays(2));
            ClaimRegionalAward(league, 14, sydney.Date.AddDays(3), 28000, 10);

            var may = new DateTime(2019, 5, 1);
            RegisterRegionalCup(league, may, 18);
            var shanghai = InvokeRegionalCup(league, "GetOpeningCupEdition", 18, 2019);
            var firstGroupDay = new DateTime(2019, 5, 11);
            var sameDay = RegionalCupItems(InvokeRegionalCup(league, "GetOpeningCupFixtures", firstGroupDay))
                .Cast<LegacyOpeningLeague.PlayerFixture>().ToArray();
            Require(sameDay.Length == 4 && sameDay.All(match => match.Date == firstGroupDay.AddHours(11) &&
                (int)ReadRegionalCup(match, "SeasonId") == 2019000018 && match.BestOf == 1) &&
                (DateTime)ReadRegionalCup(shanghai, "LastDay") == new DateTime(2019, 5, 15) &&
                RegionalCupItems(InvokeRegionalCup(league, "GetOpeningCupsForBrowser", may))
                    .Count(cup => (int)ReadRegionalCup(cup, "Id") == 501) == 3,
                "Shanghai must use its four same-day BO1s at 11:00 and the browser must retain both entered Youth Cups.");

            league.AdvanceAiMatchesThrough(firstGroupDay);
            InvokeRegionalCup(league, "AdvanceOpeningCupThrough", firstGroupDay);
            while (league.GetDuePlayerFixture(firstGroupDay, _ => false) is { IsCup: false })
                PlayRegionalGame(league, firstGroupDay, native: false, win: false);
            PlayRegionalGame(league, firstGroupDay, native: true, win: false);
            (league, _) = Reload(league, firstGroupDay);
            var restored = RegionalCupItems(InvokeRegionalCup(league, "GetOpeningCupFixtures", firstGroupDay))
                .Cast<LegacyOpeningLeague.PlayerFixture>().ToArray();
            Require(restored.Select(fixture => (ReadRegionalCup(fixture, "MatchId"), fixture.Team2Id))
                    .SequenceEqual(sameDay.Select(fixture => (ReadRegionalCup(fixture, "MatchId"), fixture.Team2Id))) &&
                league.GetMobaResult(restored[0])?.Statistics != null &&
                league.GetDuePlayerFixture(firstGroupDay, _ => false) == restored[1],
                "A native 2019 Shanghai BO1 must restore its exact edition, group draw, scorecard and next same-day fixture.");
            Debug.Log("Annual regional cups passed: thirty-seven original cycles, consecutive Youth Cup prizes and v1 restore, April choices in one letter, and a native 2019 Shanghai checkpoint.");
            return league;
        }

        internal static LegacyOpeningLeague ValidateSummer2019RegionalCups()
        {
            var league = ValidateRegionalCupEditions();
            PlayRegionalDays(league, new DateTime(2019, 5, 11), new DateTime(2019, 5, 15));
            ClaimRegionalAward(league, 18, new DateTime(2019, 5, 16), 60000, 40);
            var spring = league.Spring2019StartDate;
            SettleRemainingRegionalValidationLeague(league, league.GetSpring2019Fixtures(league.GetEnrolledLeagueId(spring), spring));

            var july = new DateTime(2019, 7, 1);
            (league, _) = Reload(league, july);
            var previousPool = RegionalCupItems(InvokeRegionalCup(league, "GetRegisteredCupTeams", "CN2", july.AddDays(-1)))
                .Cast<LegacyOpeningLeague.LeagueTeam>().Select(team => team.Id).ToArray();
            var summerPool = RegionalCupItems(InvokeRegionalCup(league, "GetRegisteredCupTeams", "CN2", july))
                .Cast<LegacyOpeningLeague.LeagueTeam>().Select(team => team.Id).ToArray();
            Require(previousPool.Length == 12 && summerPool.Length == 12 && previousPool.Except(summerPool).Any(),
                "The July invitation pool must use the actual 2019 exchange rather than the previous split's roster.");

            RegisterRegionalCup(league, july, 22);
            var rose = RegionalCupFirstMatch(league, 2019, 22);
            Require(rose.Date == new DateTime(2019, 7, 21, 11, 0, 0) && rose.BestOf == 1 &&
                summerPool.Contains(RegionalCupEntrants(league, 2019, 22)[0]),
                "The Rose opener must use the July 21 BO1 and start its draw from the newly enrolled CN2 pool.");
            PlayRegionalDays(league, july, new DateTime(2019, 7, 23));
            ClaimRegionalAward(league, 22, new DateTime(2019, 7, 24), 30000, 10);
            PlayRegionalDays(league, new DateTime(2019, 7, 24), new DateTime(2019, 8, 31));

            var september = new DateTime(2019, 9, 1);
            RegisterRegionalCup(league, september, 29);
            var paladin = RegionalCupFirstMatch(league, 2019, 29);
            Require(paladin.Date == new DateTime(2019, 9, 4, 11, 0, 0) && paladin.BestOf == 1,
                "The Paladin qualifier must remain the original September 4 BO1.");
            PlayRegionalDays(league, september, paladin.Date);
            var semifinalDay = paladin.Date.Date.AddDays(1);
            league.AdvanceAiMatchesThrough(semifinalDay);
            InvokeRegionalCup(league, "AdvanceOpeningCupThrough", semifinalDay);
            while (league.GetDuePlayerFixture(semifinalDay, _ => false) is { IsCup: false })
                PlayRegionalGame(league, semifinalDay, native: false, win: false);
            var semifinal = league.GetDuePlayerFixture(semifinalDay, _ => false);
            Require(semifinal is { CompetitionId: 29, BestOf: 3 }, "Paladin's qualifying winners must reach the BO3.");
            PlayRegionalGame(league, semifinalDay, native: false, win: true);
            (league, _) = Reload(league, semifinalDay);
            var resumed = league.GetDuePlayerFixture(semifinalDay, _ => false);
            Require(resumed is { CompetitionId: 29, BestOf: 3 } && resumed.Team2Id == semifinal.Team2Id &&
                league.GetMobaGames(resumed).Count == 1 && league.CreateDueMobaDraft(semifinalDay, _ => false).GameNumber == 2,
                "A September checkpoint must keep the exact partial Paladin semifinal.");
            PlayRegionalDays(league, semifinalDay, semifinalDay.AddDays(1));
            ClaimRegionalAward(league, 29, semifinalDay.AddDays(2), 30000, 10);
            PlayRegionalDays(league, semifinalDay.AddDays(2), new DateTime(2019, 9, 30));

            var october = new DateTime(2019, 10, 1);
            RegisterRegionalCup(league, october, 32);
            var tokyo = RegionalCupFirstMatch(league, 2019, 32);
            Require(tokyo.Date == new DateTime(2019, 10, 7, 11, 0, 0) && tokyo.BestOf == 1,
                "The Tokyo opener must remain the original October 7 BO1.");
            PlayRegionalDays(league, october, tokyo.Date.AddDays(2));
            ClaimRegionalAward(league, 32, tokyo.Date.AddDays(3), 28000, 10);
            PlayRegionalDays(league, tokyo.Date.AddDays(3), new DateTime(2019, 10, 31));

            var november = new DateTime(2019, 11, 1);
            RegisterRegionalCup(league, november, 36);
            var newYork = InvokeRegionalCup(league, "GetOpeningCupEdition", 36, 2019);
            var firstDay = new DateTime(2019, 11, 8);
            var groups = RegionalCupItems(ReadRegionalCup(newYork, "Matches"));
            Require(groups.Length == 56 &&
                groups.Count(match => ((LegacyRegularSchedule.Fixture)ReadRegionalCup(match, "Fixture")).Date == firstDay.AddHours(11)) == 32 &&
                groups.Count(match => ((LegacyRegularSchedule.Fixture)ReadRegionalCup(match, "Fixture")).Date == firstDay.AddDays(1).AddHours(11)) == 24 &&
                (DateTime)ReadRegionalCup(newYork, "LastDay") == new DateTime(2019, 11, 12),
                "New York's exact two-day BO1 group stage must feed its November 10–12 playoffs.");
            PlayRegionalDays(league, november, firstDay.AddDays(-1));
            league.AdvanceAiMatchesThrough(firstDay);
            InvokeRegionalCup(league, "AdvanceOpeningCupThrough", firstDay);
            while (league.GetDuePlayerFixture(firstDay, _ => false) is { IsCup: false })
                PlayRegionalGame(league, firstDay, native: false, win: false);
            var opener = league.GetDuePlayerFixture(firstDay, _ => false);
            Require(opener is { CompetitionId: 36, BestOf: 1 } && opener.Date == firstDay.AddHours(11),
                "The normal due queue must open a New York group match at its original time.");
            PlayRegionalGame(league, firstDay, native: true, win: false);
            PlayRegionalDays(league, firstDay, firstDay.AddDays(4));
            var delivery = firstDay.AddDays(5);
            ClaimRegionalAward(league, 36, delivery, 60000, 40);

            long totalCash = league.Balance;
            Require(league.CupPoints == 150, "The archived and new regional awards must sum to the original totals.");
            (league, _) = Reload(league, delivery);
            InvokeRegionalCup(league, "AdvanceOpeningCupThrough", delivery);
            var archivedGames = RegionalCupItems(InvokeRegionalCup(league, "GetOpeningCupFixtures", firstDay))
                .Cast<LegacyOpeningLeague.PlayerFixture>().ToArray();
            Require(archivedGames.Length == 4 && archivedGames[0].Team2Id == opener.Team2Id &&
                league.GetMobaResult(archivedGames[0])?.Statistics != null &&
                new[] { 18, 22, 29, 32, 36 }.All(id => (int?)InvokeRegionalCup(
                    InvokeRegionalCup(league, "GetOpeningCupEdition", id, 2019), "FinalRank") == 1) &&
                league.CupPoints == 150 && league.Balance == totalCash,
                "Loading November must retain every 2019 title, the native New York report and the exact claimed balance.");
            Debug.Log("Summer 2019 regional cups passed: actual July signed clubs, Rose and Tokyo BO1, Paladin BO3 checkpoint, New York native group report and distinct payouts.");
            return league;
        }

        internal static void ValidateFourTeamRegionalCups()
        {
            var league = CreateLeague();
            league.Settings.SetEmailAutoConfirmed(Email.CupSecretaryEnd, false);
            RegisterRegionalCups(league, new DateTime(2017, 2, 1), 6, 501);
            league = PlayTwoRoundRegionalCup(league, 6, new DateTime(2017, 2, 13), nativeFinal: false);
            ClaimRegionalAward(league, 6, new DateTime(2017, 2, 14), 14000, 5);
            Require(RegionalCupFirstMatch(league, 2017, 501).Date == new DateTime(2017, 2, 14, 11, 0, 0),
                "Confirmation and the new award may share February 14 with the original Youth Cup opener.");
            PlayYouthCup(league, 2017);
            ClaimYouthCup(league, 2017);

            var april = new DateTime(2017, 4, 1);
            RegisterRegionalCups(league, april, 13);
            var day = new DateTime(2017, 4, 25);
            OpenRegionalCupRound(league, day);
            PlayRegionalGame(league, day, native: false, win: false);
            Require(league.GetDuePlayerFixture(day, _ => false) == null &&
                (int?)InvokeRegionalCup(InvokeRegionalCup(league, "GetOpeningCupEdition", 13, 2017), "FinalRank") is 3 or 4,
                "Losing the Blade semifinal must leave the real qualifiers to play the same-day final.");
            Debug.Log("Four-team cups passed: two distinct Crescent BO1s on one date, midpoint reload, Youth compatibility and Blade elimination.");
        }

        internal static LegacyOpeningLeague ValidateSpring2020RegionalCups()
        {
            var league = ValidateSummer2019RegionalCups();
            PlayRegionalDays(league, new DateTime(2019, 11, 14), new DateTime(2019, 12, 22));
            var january = new DateTime(2020, 1, 1);
            (league, _) = Reload(league, january);
            var previous = RegionalCupItems(InvokeRegionalCup(league, "GetRegisteredCupTeams", "CN2", january.AddDays(-1)))
                .Cast<LegacyOpeningLeague.LeagueTeam>().Select(team => team.Id).ToArray();
            var current = RegionalCupItems(InvokeRegionalCup(league, "GetRegisteredCupTeams", "CN2", january))
                .Cast<LegacyOpeningLeague.LeagueTeam>().Select(team => team.Id).ToArray();
            Require(current.Length == 12 && previous.Length == 12 && current.Except(previous).Any(),
                "2020 cup invitations must use the actual new CN2 participants after both November exchanges.");

            RegisterRegionalCups(league, new DateTime(2020, 2, 1), 6, 501);
            Require(current.Contains(RegionalCupEntrants(league, 2020, 6)[0]),
                "The Crescent invitation must start from the actual 2020 CN2 pool.");
            league = PlayTwoRoundRegionalCup(league, 6, new DateTime(2020, 2, 13), nativeFinal: false);
            ClaimRegionalAward(league, 6, new DateTime(2020, 2, 14), 14000, 5);
            PlayYouthCup(league, 2020);
            ClaimYouthCup(league, 2020);

            var april = new DateTime(2020, 4, 1);
            RegisterRegionalCups(league, april, 13);
            var bladeDay = new DateTime(2020, 4, 24);
            league = PlayTwoRoundRegionalCup(league, 13, bladeDay, nativeFinal: true);
            var final = RegionalCupItems(InvokeRegionalCup(league, "GetOpeningCupFixtures", bladeDay))
                .Cast<LegacyOpeningLeague.PlayerFixture>().Last();
            bool champion = league.GetMobaResult(final).WinnerSide == 0;
            int points = champion ? 5 : 2;
            ClaimRegionalAward(league, 13, bladeDay.AddDays(1), champion ? 14000 : 6000, points);
            long balance = league.Balance;
            (league, _) = Reload(league, bladeDay.AddDays(1));
            var sameDay = RegionalCupItems(InvokeRegionalCup(league, "GetOpeningCupFixtures", bladeDay))
                .Cast<LegacyOpeningLeague.PlayerFixture>().ToArray();
            Require(sameDay.Length == 2 && league.GetMobaResult(sameDay[1])?.Statistics != null &&
                league.GetMobaResult(RegionalCupFirstMatch(league, 2017, 501))?.WinnerSide == 0 &&
                league.GetMobaResult(RegionalCupFirstMatch(league, 2018, 501))?.WinnerSide == 0 &&
                league.GetMobaResult(RegionalCupFirstMatch(league, 2020, 501))?.WinnerSide == 0 &&
                (int?)InvokeRegionalCup(InvokeRegionalCup(league, "GetOpeningCupEdition", 36, 2019), "FinalRank") == 1 &&
                league.CupPoints == 165 + points && league.Balance == balance,
                "The April checkpoint must keep both Blade rounds and the native scorecard, three Youth archives and distinct awards.");
            Debug.Log("Spring 2020 regional cups passed: actual CN2 exchange, recurring Youth Cup, Crescent and leap-year Blade brackets, native final and cross-year replay.");
            return league;
        }

        internal static void ValidateSummerMiniCups2019()
        {
            var league = ValidateRegionalCupEditions();
            PlayRegionalDays(league, new DateTime(2019, 5, 11), new DateTime(2019, 5, 15));
            ClaimRegionalAward(league, 18, new DateTime(2019, 5, 16), 60000, 40);
            var spring = league.Spring2019StartDate;
            SettleRemainingRegionalValidationLeague(league,
                league.GetSpring2019Fixtures(league.GetEnrolledLeagueId(spring), spring));
            ValidateSummerMiniCupCircuit(league, 2019);
        }

        internal static LegacyOpeningLeague ValidateSummerMiniCups2020()
        {
            var league = ValidateSpring2020RegionalCups();
            var spring = league.Spring2020StartDate;
            SettleRemainingRegionalValidationLeague(league,
                league.GetSpring2020Fixtures(league.GetEnrolledLeagueId(spring), spring));
            league = ValidateSummerMiniCupCircuit(league, 2020);
            Require((int?)InvokeRegionalCup(InvokeRegionalCup(league, "GetOpeningCupEdition", 36, 2019), "FinalRank") == 1 &&
                league.GetMobaResult(RegionalCupFirstMatch(league, 2020, 501))?.WinnerSide == 0,
                "The 2020 summer checkpoint must still contain the 2019 New York title and the 2020 Youth Cup.");
            return league;
        }

        internal static void ValidateOneDayRoundRobinCups()
        {
            var league = CreateLeague();
            league.Settings.SetEmailAutoConfirmed(Email.CupSecretaryEnd, false);
            ValidateSpringMiniCupCircuit(league, 2017);
        }

        internal static LegacyOpeningLeague ValidateSpring2021RegionalCups()
        {
            var league = ValidateSummerMiniCups2020();
            PlayRegionalDays(league, new DateTime(2020, 9, 25), new DateTime(2020, 12, 22));
            var january = new DateTime(2021, 1, 1);
            (league, _) = Reload(league, january);
            league = ValidateSpringMiniCupCircuit(league, 2021);
            var lastYearCafe = new DateTime(2020, 9, 24);
            var lastYearFinal = RegionalCupItems(InvokeRegionalCup(league, "GetOpeningCupFixtures", lastYearCafe))
                .Cast<LegacyOpeningLeague.PlayerFixture>().Last(match => match.CompetitionId == 27);
            Require(league.GetMobaResult(lastYearFinal)?.Statistics != null &&
                league.GetMobaResult(RegionalCupFirstMatch(league, 2020, 501))?.WinnerSide == 0 &&
                (int?)InvokeRegionalCup(InvokeRegionalCup(league, "GetOpeningCupEdition", 36, 2019), "FinalRank") == 1,
                "The 2021 regional results must preserve the native 2020 final and earlier cup archives.");
            Debug.Log("Spring 2021 annual cups passed: actual exchanged divisions, same-day league and knockout, prior seasons and native reports retained.");
            return league;
        }

        internal static void ValidateSummerRoundRobinCups2019()
        {
            var league = ValidateRegionalCupEditions();
            PlayRegionalDays(league, new DateTime(2019, 5, 11), new DateTime(2019, 5, 15));
            ClaimRegionalAward(league, 18, new DateTime(2019, 5, 16), 60000, 40);
            var spring = league.Spring2019StartDate;
            SettleRemainingRegionalValidationLeague(league,
                league.GetSpring2019Fixtures(league.GetEnrolledLeagueId(spring), spring));
            ValidateSummerRoundRobinCupCircuit(league, 2019);
        }

        internal static LegacyOpeningLeague ValidateSummerRoundRobinCups2021()
        {
            var league = ValidateSpring2021RegionalCups();
            var spring = new DateTime(2021, 1, 1);
            SettleRemainingRegionalValidationLeague(league,
                league.GetSpring2021Fixtures(league.GetEnrolledLeagueId(spring), spring));
            league = ValidateSummerRoundRobinCupCircuit(league, 2021);
            var bee = new DateTime(2021, 4, 18);
            var archived = RegionalCupItems(InvokeRegionalCup(league, "GetOpeningCupFixtures", bee))
                .Cast<LegacyOpeningLeague.PlayerFixture>().First();
            Require(league.GetMobaResult(archived)?.Statistics != null &&
                (int?)InvokeRegionalCup(InvokeRegionalCup(league, "GetOpeningCupEdition", 36, 2019), "FinalRank") == 1,
                "The 2021 summer save must retain its spring native group report and the 2019 New York title.");
            Debug.Log("Summer 2021 round robin cups passed after actual exchanges and a full 2017–2021 checkpoint replay.");
            return league;
        }

        internal static void ValidateExpandedSpringCups()
        {
            var league = CreateLeague();
            league.Settings.SetEmailAutoConfirmed(Email.CupSecretaryEnd, false);
            var openingCruise = InvokeRegionalCup(league, "GetOpeningCupEdition", 4, 2017);
            InvokeRegionalCup(ReadRegionalCup(league, "CupRegistration"), "ProcessDay", league.OpeningDate);
            Require((DateTime)ReadRegionalCup(openingCruise, "FirstDay") == league.OpeningDate.AddDays(2) &&
                !(bool)ReadRegionalCup(league, "HasPendingCupRegistration"),
                "The January 19 opening must retain the January 21 Cruise date without a retroactive January 1 letter.");
            ValidateExpandedSpringCupCircuit(league, 2017);
        }

        internal static void ValidateFixedJanuaryCups()
        {
            var league = CreateLeague();
            league.Settings.SetEmailAutoConfirmed(Email.CupSecretaryEnd, false);
            SettleControlledSeason(league, league.RegularFixtures, 12);
            var july = league.NextSeasonStartDate;
            SettleControlledSeason(league, league.GetNextSeasonFixtures(july), 12);
            var january = new DateTime(2018, 1, 1);
            (league, _) = Reload(league, january);
            RegisterRegionalCups(league, january, 1, 2, 3, 4);
            var world = league.GetWorldMobaTeams().ToDictionary(team => team.Id);
            int[] FixedClubIds(int id) => RegionalCupEntrants(league, 2018, id).Select(team => world[team].ClubId).ToArray();
            Require(FixedClubIds(1).SequenceEqual(new[] { 2043, 2049, 2040 }) &&
                FixedClubIds(2).SequenceEqual(new[] { 3043, 4043, 4041 }) &&
                FixedClubIds(3).SequenceEqual(new[] { 1040, 2044, 3046, 1020, 2024, 3026, 1026 }),
                "The exact SPC draws must use MOBA clubs and replace the player club's vacated 1043 slot with 2040.");
            var storm = new DateTime(2018, 1, 7);
            var first = RegionalCupItems(InvokeRegionalCup(league, "GetOpeningCupFixtures", storm))
                .Cast<LegacyOpeningLeague.PlayerFixture>().First();
            Require(world[first.Team2Id].ClubId == 2049,
                "The original 1043 vacancy must place the player ahead of the standby club, in the original pairing.");
            league = PlayThreeRoundRegionalGroup(league, 1, storm, nativeFirst: false);
            ClaimRegionalAward(league, 1, storm.AddDays(1), 8400, 5);
            var singapore = new DateTime(2018, 1, 12);
            PlayRegionalDays(league, singapore, singapore.AddDays(2));
            ClaimRegionalAward(league, 3, singapore.AddDays(3), 28000, 10);
            var vanguard = new DateTime(2018, 1, 16);
            league = PlayTwoRoundRegionalCup(league, 2, vanguard, nativeFinal: false);
            ClaimRegionalAward(league, 2, vanguard.AddDays(1), 14000, 5);
            var cruise = new DateTime(2018, 1, 21);
            PlayRegionalDays(league, cruise, cruise.AddDays(2));
            ClaimRegionalAward(league, 4, cruise.AddDays(3), 30000, 10);
            (league, _) = Reload(league, cruise.AddDays(3));
            Require(league.CupPoints == 30 && league.Balance == league.InitialFunds + 80400,
                "All four January choices and fixed qualification draws must survive real awards and a checkpoint.");
            Debug.Log("Fixed January cups passed: four choices in one letter, original named clubs, player-vacated SPC fallback, all four brackets and prizes.");
        }

        internal static void Validate2022FixedAndGroupCups()
        {
            var league = CreateLeague();
            league.Settings.SetEmailAutoConfirmed(Email.CupSecretaryEnd, false);
            var seasonStarts = new[] { league.OpeningDate, league.NextSeasonStartDate, league.WinterSeasonStartDate,
                league.Summer2018StartDate, league.Spring2019StartDate, league.Summer2019StartDate,
                league.Spring2020StartDate, league.Summer2020StartDate, league.Spring2021StartDate, league.Summer2021StartDate };
            var divisions = new HashSet<int>();
            foreach (var start in seasonStarts)
            {
                var schedule = (IReadOnlyList<LegacyRegularSchedule.Fixture>)InvokeRegionalCup(league, "GetActiveRegularFixtures", start);
                Require(schedule.Count == 132 && divisions.Add(schedule[0].SeasonId),
                    "The 2022 fixed and grouped cups need each actual prior domestic season and its membership exchanges.");
                SettleControlledSeason(league, schedule, 12);
            }

            var january = new DateTime(2022, 1, 1);
            (league, _) = Reload(league, january);
            RegisterRegionalCups(league, january, 1, 2, 3, 4);
            var storm = new DateTime(2022, 1, 7);
            league = PlayThreeRoundRegionalGroup(league, 1, storm, nativeFirst: false);
            ClaimRegionalAward(league, 1, storm.AddDays(1), 8400, 5);
            var singapore = new DateTime(2022, 1, 12);
            PlayRegionalDays(league, singapore, singapore.AddDays(2));
            ClaimRegionalAward(league, 3, singapore.AddDays(3), 28000, 10);
            var vanguard = new DateTime(2022, 1, 16);
            league = PlayTwoRoundRegionalCup(league, 2, vanguard, nativeFinal: false);
            ClaimRegionalAward(league, 2, vanguard.AddDays(1), 14000, 5);
            var cruise = new DateTime(2022, 1, 21);
            PlayRegionalDays(league, cruise, cruise.AddDays(2));
            ClaimRegionalAward(league, 4, cruise.AddDays(3), 30000, 10);

            RegisterRegionalCups(league, new DateTime(2022, 2, 1), 7);
            var london = new DateTime(2022, 2, 23);
            league = PlaySmallGroupPlayoff(league, 7, london, groupCount: 4, opponentGroup: 2, playoffRounds: 3);
            ClaimRegionalAward(league, 7, london.AddDays(4), 60000, 40);
            RegisterRegionalCups(league, new DateTime(2022, 3, 1), 10);
            var mouse = new DateTime(2022, 3, 12);
            league = PlaySmallGroupPlayoff(league, 10, mouse, groupCount: 2, opponentGroup: 0, playoffRounds: 2);
            ClaimRegionalAward(league, 10, mouse.AddDays(3), 28000, 10);
            (league, _) = Reload(league, mouse.AddDays(3));
            Require(league.Balance == league.InitialFunds + 168400 && league.CupPoints == 80 &&
                new[] { 1, 2, 3, 4, 7, 10 }.All(id => (int?)InvokeRegionalCup(
                    InvokeRegionalCup(league, "GetOpeningCupEdition", id, 2022), "FinalRank") == 1),
                "The complete 2022 January, London and Golden Mouse editions must retain all six titles and the exact awards.");
            Debug.Log("2022 fixed and group championships passed after ten real domestic seasons, including the January quartet and native London BO3.");
        }

        internal static void ValidateSmallGroupPlayoffCups()
        {
            var league = CreateLeague();
            league.Settings.SetEmailAutoConfirmed(Email.CupSecretaryEnd, false);
            RegisterRegionalCups(league, new DateTime(2017, 2, 1), 7);
            var korean = RegionalCupItems(InvokeRegionalCup(league, "GetRegisteredCupTeams", "KR", new DateTime(2017, 2, 1)))
                .Cast<LegacyOpeningLeague.LeagueTeam>().Select(team => team.Id).ToArray();
            Require(korean.Length == 48 && korean.Contains(RegionalCupEntrants(league, 2017, 7)[12]),
                "London group D must draw its original unranked Korean slot across all four MOBA grades.");
            var london = new DateTime(2017, 2, 23);
            league = PlaySmallGroupPlayoff(league, 7, london, groupCount: 4, opponentGroup: 2, playoffRounds: 3);
            ClaimRegionalAward(league, 7, london.AddDays(4), 60000, 40);

            RegisterRegionalCups(league, new DateTime(2017, 3, 1), 10);
            var mouse = new DateTime(2017, 3, 12);
            league = PlaySmallGroupPlayoff(league, 10, mouse, groupCount: 2, opponentGroup: 0, playoffRounds: 2);
            ClaimRegionalAward(league, 10, mouse.AddDays(3), 28000, 10);
            (league, _) = Reload(league, mouse.AddDays(3));
            Require(league.CupPoints == 50 && league.Balance == league.InitialFunds + 88000,
                "Both original group-to-playoff prizes must be kept exactly once after restarting.");

            var eliminated = CreateLeague();
            RegisterRegionalCups(eliminated, new DateTime(2017, 3, 1), 10);
            OpenRegionalCupRound(eliminated, mouse);
            while (eliminated.GetDuePlayerFixture(mouse, _ => false) is { CompetitionId: 10 })
                PlayRegionalGame(eliminated, mouse, native: false, win: false);
            InvokeRegionalCup(eliminated, "AdvanceOpeningCupThrough", mouse.AddDays(2));
            Require((int?)InvokeRegionalCup(InvokeRegionalCup(eliminated, "GetOpeningCupEdition", 10, 2017), "FinalRank") == 8 &&
                RegionalCupItems(InvokeRegionalCup(eliminated, "GetOpeningCupFixtures", mouse.AddDays(1))).Length == 0,
                "A club eliminated from its four-team group must keep its original place and never enter the knockout.");
            Debug.Log("London and Golden Mouse cups passed: four and two original groups, seeded BO3 playoffs, native archive, true prizes and group elimination.");
        }

        private static LegacyOpeningLeague PlaySmallGroupPlayoff(LegacyOpeningLeague league, int id, DateTime day,
            int groupCount, int opponentGroup, int playoffRounds, int playoffBestOf = 3, bool nativeFirst = false)
        {
            var cup = InvokeRegionalCup(league, "GetOpeningCupEdition", id, day.Year);
            var matches = RegionalCupItems(ReadRegionalCup(cup, "Matches"));
            Require(matches.Length == groupCount * 6 && (int)ReadRegionalCup(cup, "GroupCount") == groupCount &&
                matches.All(match => ((LegacyRegularSchedule.Fixture)ReadRegionalCup(match, "Fixture")).Date == day.AddHours(11)) &&
                matches.Where(match => ReadRegionalCup(match, "Player") != null)
                    .All(match => (int)ReadRegionalCup(match, "GroupIndex") == groupCount - 1),
                "Every original four-team group must play its six BO1s at 11:00, with the player in the only open group.");
            PlayRegionalDays(league, day, day);
            var opposingRanks = RegionalCupItems(InvokeRegionalCup(cup, "GetGroupStandings", opponentGroup));
            int opponent = (int)ReadRegionalCup(ReadRegionalCup(opposingRanks[1], "Team"), "Id");
            var nextDay = day.AddDays(1);
            OpenRegionalCupRound(league, nextDay);
            var playoff = league.GetDuePlayerFixture(nextDay, _ => false);
            Require(playoff is { CupRound: 1 } && playoff.BestOf == playoffBestOf &&
                playoff.CompetitionId == id && playoff.Team2Id == opponent,
                "An undefeated group winner must enter the original next-day GPS-seeded playoff.");
            bool playedNative = id == 7 || nativeFirst;
            PlayRegionalGame(league, nextDay, native: playedNative, win: true);
            (league, _) = Reload(league, nextDay);
            var resumed = RegionalCupItems(InvokeRegionalCup(league, "GetOpeningCupFixtures", nextDay))
                .Cast<LegacyOpeningLeague.PlayerFixture>().Single(fixture => fixture.CompetitionId == id);
            Require(resumed.Team2Id == opponent && league.GetMobaGames(resumed).Count == 1 &&
                (!playedNative || league.GetMobaGames(resumed)[0].Statistics != null) &&
                (playoffBestOf == 1 ? league.GetMobaResult(resumed) != null : league.GetDuePlayerFixture(nextDay, _ => false) == resumed),
                "The original first playoff fixture must keep its actual opponent and recorded game after reload.");
            PlayRegionalDays(league, nextDay, day.AddDays(playoffRounds));
            return league;
        }

        internal static void ValidateSpring2022RegionalCups()
        {
            var league = ValidateSummerRoundRobinCups2021();
            PlayRegionalDays(league, new DateTime(2021, 10, 1), new DateTime(2021, 12, 22));
            var january = new DateTime(2022, 1, 1);
            var previous = RegionalCupItems(InvokeRegionalCup(league, "GetRegisteredCupTeams", "CN2", january.AddDays(-1)))
                .Cast<LegacyOpeningLeague.LeagueTeam>().Select(team => team.Id).ToArray();
            (league, _) = Reload(league, january);
            var current = RegionalCupItems(InvokeRegionalCup(league, "GetRegisteredCupTeams", "CN2", january))
                .Cast<LegacyOpeningLeague.LeagueTeam>().Select(team => team.Id).ToArray();
            Require(current.Length == 12 && previous.Length == 12 && current.Except(previous).Any(),
                "2022 regional draws must see the actual new Chinese slots after the November exchanges.");

            RegisterRegionalCups(league, january, 4);
            var cruise = RegionalCupFirstMatch(league, 2022, 4);
            Require(cruise.Date == new DateTime(2022, 1, 21, 11, 0, 0) && cruise.BestOf == 1,
                "The January letter must create the original Cruise qualifier.");
            PlayRegionalDays(league, january, cruise.Date);
            var semiDay = cruise.Date.Date.AddDays(1);
            OpenRegionalCupRound(league, semiDay);
            var semi = league.GetDuePlayerFixture(semiDay, _ => false);
            Require(semi is { CompetitionId: 4, BestOf: 3, CupRound: 1 }, "Cruise qualifying winners must enter the next-day BO3.");
            PlayRegionalGame(league, semiDay, native: false, win: true);
            (league, _) = Reload(league, semiDay);
            var resumed = league.GetDuePlayerFixture(semiDay, _ => false);
            Require(resumed is { CompetitionId: 4, BestOf: 3 } && resumed.Team2Id == semi.Team2Id &&
                league.GetMobaGames(resumed).Count == 1,
                "The first January cup's partial series must survive the new year checkpoint.");
            PlayRegionalDays(league, semiDay, semiDay.AddDays(1));
            ClaimRegionalAward(league, 4, semiDay.AddDays(2), 30000, 10);
            PlayRegionalDays(league, semiDay.AddDays(2), new DateTime(2022, 1, 31));

            RegisterRegionalCups(league, new DateTime(2022, 2, 1), 501);
            var youth = RegionalCupFirstMatch(league, 2022, 501);
            Require(youth.Date == new DateTime(2022, 2, 14, 11, 0, 0) &&
                !ReadRegionalCup(youth, "SeasonId").Equals(ReadRegionalCup(cruise, "SeasonId")),
                "The original two shared Lua phases must keep Cruise and Youth as independent competitions.");
            PlayRegionalDays(league, new DateTime(2022, 2, 1), new DateTime(2022, 2, 16));
            ClaimYouthCup(league, 2022);
            PlayRegionalDays(league, new DateTime(2022, 2, 17), new DateTime(2022, 2, 28));

            league = ValidateExpandedSpringCupCircuit(league, 2022);
            var metro = RegionalCupItems(InvokeRegionalCup(league, "GetOpeningCupFixtures", new DateTime(2021, 9, 18)))
                .Cast<LegacyOpeningLeague.PlayerFixture>().First(match => match.CompetitionId == 26);
            Require(league.GetMobaResult(metro)?.Statistics != null &&
                new[] { 2017, 2018, 2020, 2022 }.All(year =>
                    league.GetMobaResult(RegionalCupFirstMatch(league, year, 501))?.WinnerSide == 0),
                "A May 2022 checkpoint must retain earlier Youth editions and the 2021 Metro native report.");
            Debug.Log("Spring 2022 regional cups passed: actual winter exchanges, independent January/February editions, March and May multiple choices and preserved archives.");
        }

        private static LegacyOpeningLeague ValidateExpandedSpringCupCircuit(LegacyOpeningLeague league, int year)
        {
            var march = new DateTime(year, 3, 1);
            RegisterRegionalCups(league, march, 11, 8);
            var castle = new DateTime(year, 3, 7);
            PlayRegionalDays(league, march, castle.AddDays(-1));
            league = PlayCastleRegionalGroup(league, castle, nativeFirst: year == 2022);
            int castleRank = (int)InvokeRegionalCup(InvokeRegionalCup(league, "GetOpeningCupEdition", 11, year), "FinalRank");
            ClaimRegionalAward(league, 11, castle.AddDays(3), castleRank == 1 ? 30000 : castleRank == 2 ? 18000 :
                castleRank == 3 ? 12000 : 0, castleRank == 1 ? 10 : castleRank == 2 ? 5 : castleRank <= 4 ? 2 : 0);
            var wheel = new DateTime(year, 3, 21);
            PlayRegionalDays(league, castle.AddDays(3), wheel.AddDays(-1));
            VerifyRegionalInvitationPool(league, march, 8, "NA2", "NA2", "WC2");
            league = PlayThreeRoundRegionalGroup(league, 8, wheel, nativeFirst: false);
            ClaimRegionalAward(league, 8, wheel.AddDays(1), 8400, 5);
            PlayRegionalDays(league, wheel.AddDays(1), new DateTime(year, 4, 30));

            var may = new DateTime(year, 5, 1);
            RegisterRegionalCups(league, may, 16, 17);
            VerifyRegionalInvitationPool(league, may, 16, "KR2", "KR2", "NA2");
            VerifyRegionalInvitationPool(league, may, 17, "KR2", "EU2", "EU2");
            var shark = new DateTime(year, 5, 23);
            PlayRegionalDays(league, may, shark.AddDays(-1));
            league = PlayThreeRoundRegionalGroup(league, 16, shark, nativeFirst: false);
            ClaimRegionalAward(league, 16, shark.AddDays(1), 8400, 5);
            var knight = new DateTime(year, 5, 25);
            PlayRegionalDays(league, shark.AddDays(1), knight.AddDays(-1));
            league = PlayTwoRoundRegionalCup(league, 17, knight, nativeFinal: false);
            var delivery = knight.AddDays(1);
            ClaimRegionalAward(league, 17, delivery, 14000, 5);
            long cash = league.Balance;
            int points = league.CupPoints;
            (league, _) = Reload(league, delivery);
            InvokeRegionalCup(league, "AdvanceOpeningCupThrough", delivery);
            var archived = RegionalCupItems(InvokeRegionalCup(league, "GetOpeningCupFixtures", castle))
                .Cast<LegacyOpeningLeague.PlayerFixture>().First(match => match.CompetitionId == 11);
            Require(new[] { 8, 16, 17 }.All(id => (int?)InvokeRegionalCup(
                    InvokeRegionalCup(league, "GetOpeningCupEdition", id, year), "FinalRank") == 1) &&
                (year != 2022 || league.GetMobaResult(archived)?.Statistics != null) &&
                league.Balance == cash && league.CupPoints == points,
                "The spring cups must keep the exact standings and claimed awards after reload.");
            Debug.Log($"{year} expanded spring cups passed: original Castle league, Wheel and Shark groups, Knight finals and exact awards.");
            return league;
        }

        private static LegacyOpeningLeague PlayCastleRegionalGroup(LegacyOpeningLeague league, DateTime day, bool nativeFirst, int id = 11)
        {
            var cup = InvokeRegionalCup(league, "GetOpeningCupEdition", id, day.Year);
            var schedule = RegionalCupItems(ReadRegionalCup(cup, "Matches"))
                .Select(match => (LegacyRegularSchedule.Fixture)ReadRegionalCup(match, "Fixture")).ToArray();
            Require(schedule.Length == 28 && schedule.All(match => match.Date.Hour == 11 && match.MatchType == 1) &&
                schedule.GroupBy(match => match.Date.Date).Select(group => group.Count()).SequenceEqual(new[] { 12, 8, 8 }),
                "The original eight-team group must play three, two and two rounds across its three scheduled days.");
            var firstDay = RegionalCupItems(InvokeRegionalCup(league, "GetOpeningCupFixtures", day))
                .Cast<LegacyOpeningLeague.PlayerFixture>().ToArray();
            Require(firstDay.Length == 3, "The group must have three player games on the first date.");
            OpenRegionalCupRound(league, day);
            PlayRegionalGame(league, day, native: nativeFirst, win: true);
            (league, _) = Reload(league, day);
            var next = league.GetDuePlayerFixture(day, _ => false);
            Require(next?.CompetitionId == id && next.Team2Id == firstDay[1].Team2Id &&
                ReadRegionalCup(next, "MatchId").Equals(ReadRegionalCup(firstDay[1], "MatchId")),
                "The next due game must be the second of the three first-day group matches.");
            PlayRegionalDays(league, day, day.AddDays(2));
            cup = InvokeRegionalCup(league, "GetOpeningCupEdition", id, day.Year);
            var rank = RegionalCupItems(InvokeRegionalCup(cup, "GetGroupStandings", 0));
            Require(rank.Length == 8 && rank.All(team => (int)ReadRegionalCup(team, "Played") == 7),
                "Group awards must follow the actual standings after all twenty-eight matches.");
            return league;
        }

        private static LegacyOpeningLeague ValidateSummerRoundRobinCupCircuit(LegacyOpeningLeague league, int year)
        {
            var july = new DateTime(year, 7, 1);
            var previous = RegionalCupItems(InvokeRegionalCup(league, "GetRegisteredCupTeams", "CN2", july.AddDays(-1)))
                .Cast<LegacyOpeningLeague.LeagueTeam>().Select(team => team.Id).ToArray();
            (league, _) = Reload(league, july);
            var latest = RegionalCupItems(InvokeRegionalCup(league, "GetRegisteredCupTeams", "CN2", july))
                .Cast<LegacyOpeningLeague.LeagueTeam>().Select(team => team.Id).ToArray();
            Require(previous.Length == 12 && latest.Length == 12 && latest.Except(previous).Any(),
                "The Food Cup must draw from the new summer roster after the actual promotion exchanges.");
            var schedule = new (int Id, int Other, int Month, int Day, string[] Divisions)[]
            {
                (19, 22, 7, 7, new[] { "CN2", "CN2", "NA2" }),
                (23, 24, 8, 9, new[] { "KR2", "KR2", "WC2" }),
                (26, 27, 9, 18, new[] { "EU2", "EU2", "NA2" })
            };
            long balance = league.Balance;
            int points = league.CupPoints;
            foreach (var (id, other, month, day, divisions) in schedule)
            {
                var registration = new DateTime(year, month, 1);
                RegisterRegionalCups(league, registration, id, other);
                VerifyRegionalInvitationPool(league, registration, id, divisions);
                var matchDay = new DateTime(year, month, day);
                PlayRegionalDays(league, registration, matchDay.AddDays(-1));
                league = PlayThreeRoundRegionalGroup(league, id, matchDay, nativeFirst: id == 26);
                var cup = InvokeRegionalCup(league, "GetOpeningCupEdition", id, year);
                int rank = (int)InvokeRegionalCup(cup, "FinalRank");
                int prize = rank == 1 ? 8400 : rank == 2 ? 3600 : 0;
                int awardPoints = rank == 1 ? 5 : rank == 2 ? 2 : 0;
                ClaimRegionalAward(league, id, matchDay.AddDays(1), prize, awardPoints);
                balance += prize;
                points += awardPoints;

                var otherDay = RegionalCupFirstMatch(league, year, other).Date.Date;
                PlayRegionalDays(league, matchDay.AddDays(1), otherDay.AddDays(-1));
                var otherEnd = other == 22 ? otherDay.AddDays(2) : otherDay;
                if (other == 22)
                    PlayRegionalDays(league, otherDay, otherEnd);
                else
                    league = PlayTwoRoundRegionalCup(league, other, otherDay, nativeFinal: false);
                int otherPrize = other == 22 ? 30000 : 14000;
                int otherPoints = other == 22 ? 10 : 5;
                ClaimRegionalAward(league, other, otherEnd.AddDays(1), otherPrize, otherPoints);
                balance += otherPrize;
                points += otherPoints;
                PlayRegionalDays(league, otherEnd.AddDays(1), registration.AddMonths(1).AddDays(-1));
            }
            var finish = new DateTime(year, 9, 30);
            (league, _) = Reload(league, finish);
            InvokeRegionalCup(league, "AdvanceOpeningCupThrough", finish);
            var metro = RegionalCupItems(InvokeRegionalCup(league, "GetOpeningCupFixtures", new DateTime(year, 9, 18)))
                .Cast<LegacyOpeningLeague.PlayerFixture>().ToArray();
            Require(metro.Length == 3 && metro.All(match => league.GetMobaResult(match) != null) &&
                league.GetMobaResult(metro[0])?.Statistics != null &&
                schedule.All(row => (int?)InvokeRegionalCup(
                    InvokeRegionalCup(league, "GetOpeningCupEdition", row.Id, year), "FinalRank") != null) &&
                league.Balance == balance && league.CupPoints == points,
                "The original same-day results, Metro native scorecard, all six placements and claimed prizes must survive September reload.");
            Debug.Log($"{year} summer round robin cups passed: three actual three-club draws, one monthly letter per month, all nine player BO1s and exact awards.");
            return league;
        }

        private static LegacyOpeningLeague ValidateSpringMiniCupCircuit(LegacyOpeningLeague league, int year)
        {
            var february = new DateTime(year, 2, 1);
            RegisterRegionalCups(league, february, 5, 501);
            VerifyRegionalInvitationPool(league, february, 5, "EU2", "EU2", "KR2");
            var bridge = new DateTime(year, 2, 9);
            PlayRegionalDays(league, february, bridge.AddDays(-1));
            league = PlayThreeRoundRegionalGroup(league, 5, bridge, nativeFirst: false);
            ClaimRegionalAward(league, 5, bridge.AddDays(1), 8400, 5);
            PlayRegionalDays(league, bridge.AddDays(1), new DateTime(year, 2, 16));
            ClaimYouthCup(league, year);
            PlayRegionalDays(league, new DateTime(year, 2, 17), new DateTime(year, 2, 28));

            var march = new DateTime(year, 3, 1);
            RegisterRegionalCups(league, march, 9);
            VerifyRegionalInvitationPool(league, march, 9, "EU2", "WC2", "WC2");
            var charge = new DateTime(year, 3, 28);
            PlayRegionalDays(league, march, charge.AddDays(-1));
            league = PlayTwoRoundRegionalCup(league, 9, charge, nativeFinal: false);
            ClaimRegionalAward(league, 9, charge.AddDays(1), 14000, 5);
            PlayRegionalDays(league, charge.AddDays(1), new DateTime(year, 3, 31));

            var april = new DateTime(year, 4, 1);
            RegisterRegionalCups(league, april, 14, 12);
            VerifyRegionalInvitationPool(league, april, 12, "CN2", "CN2", "EU2");
            var sydney = RegionalCupFirstMatch(league, year, 14);
            PlayRegionalDays(league, april, sydney.Date.AddDays(2));
            ClaimRegionalAward(league, 14, sydney.Date.AddDays(3), 28000, 10);
            var bee = new DateTime(year, 4, 18);
            PlayRegionalDays(league, sydney.Date.AddDays(3), bee.AddDays(-1));
            league = PlayThreeRoundRegionalGroup(league, 12, bee, nativeFirst: true);
            var cup = InvokeRegionalCup(league, "GetOpeningCupEdition", 12, year);
            int rank = (int)InvokeRegionalCup(cup, "FinalRank");
            var delivery = bee.AddDays(1);
            ClaimRegionalAward(league, 12, delivery, rank == 1 ? 8400 : rank == 2 ? 3600 : 0, rank == 1 ? 5 : rank == 2 ? 2 : 0);
            long balance = league.Balance;
            int points = league.CupPoints;
            (league, _) = Reload(league, delivery);
            InvokeRegionalCup(league, "AdvanceOpeningCupThrough", delivery);
            var archived = RegionalCupItems(InvokeRegionalCup(league, "GetOpeningCupFixtures", bee))
                .Cast<LegacyOpeningLeague.PlayerFixture>().ToArray();
            Require(archived.Length == 3 && league.GetMobaResult(archived[0])?.Statistics != null &&
                archived.All(match => league.GetMobaResult(match) != null) &&
                league.Balance == balance && league.CupPoints == points,
                "All three Bee results and its exact place prize must survive the next-day checkpoint.");
            Debug.Log($"{year} spring mini cups passed: original six-match round robin, same-day replay, March registration and April multiple choices.");
            return league;
        }

        private static LegacyOpeningLeague PlayThreeRoundRegionalGroup(LegacyOpeningLeague league,
            int id, DateTime day, bool nativeFirst)
        {
            var cup = InvokeRegionalCup(league, "GetOpeningCupEdition", id, day.Year);
            var fixtures = RegionalCupItems(ReadRegionalCup(cup, "Matches"))
                .Select(match => (LegacyRegularSchedule.Fixture)ReadRegionalCup(match, "Fixture")).ToArray();
            var expected = new[] { (0, 3), (1, 2), (3, 2), (0, 1), (1, 3), (2, 0) };
            Require(fixtures.Select(fixture => (fixture.Team1Index, fixture.Team2Index)).SequenceEqual(expected) &&
                fixtures.All(fixture => fixture.Date == day.AddHours(11) && fixture.MatchType == 1) &&
                fixtures.Select(fixture => fixture.MatchId).Distinct().Count() == 6,
                "The original four-team pairing table must retain all six distinct BO1s at 11:00.");
            var player = RegionalCupItems(InvokeRegionalCup(league, "GetOpeningCupFixtures", day))
                .Cast<LegacyOpeningLeague.PlayerFixture>().ToArray();
            Require(player.Length == 3 && player.All(match => match.CompetitionId == id) &&
                InvokeRegionalCup(cup, "FinalRank") == null,
                "The same-day player queue must start with exactly three unsettled league fixtures.");
            OpenRegionalCupRound(league, day);
            Require(ReferenceEquals(league.GetDuePlayerFixture(day, _ => false), player[0]),
                "The actual due queue must begin with the first tour of the group.");
            PlayRegionalGame(league, day, native: nativeFirst, win: true);
            (league, _) = Reload(league, day);
            cup = InvokeRegionalCup(league, "GetOpeningCupEdition", id, day.Year);
            var next = league.GetDuePlayerFixture(day, _ => false);
            Require(next.CompetitionId == id && next.Team2Id == player[1].Team2Id &&
                ReadRegionalCup(next, "MatchId").Equals(ReadRegionalCup(player[1], "MatchId")) &&
                InvokeRegionalCup(cup, "FinalRank") == null,
                "The same-day checkpoint must reopen the second original opponent before declaring a place.");
            PlayRegionalGame(league, day, native: false, win: true);
            Require(league.GetDuePlayerFixture(day, _ => false)?.Team2Id == player[2].Team2Id &&
                InvokeRegionalCup(cup, "FinalRank") == null,
                "Only the third original match can complete the group standings.");
            PlayRegionalGame(league, day, native: false, win: true);
            var standings = RegionalCupItems(InvokeRegionalCup(cup, "GetGroupStandings", 0));
            var ratings = standings.Select(row => ((int)ReadRegionalCup(row, "Wins"), (float)ReadRegionalCup(row, "AverageRating"))).ToArray();
            int rank = (int)InvokeRegionalCup(cup, "FinalRank");
            Require(standings.Length == 4 && standings.All(row => (int)ReadRegionalCup(row, "Played") == 3) &&
                ratings.Sum(row => row.Item1) == 6 &&
                ratings.SequenceEqual(ratings.OrderByDescending(row => row.Item1).ThenByDescending(row => row.Item2)) &&
                (int)ReadRegionalCup(ReadRegionalCup(standings[rank - 1], "Team"), "Id") == player[0].Team1Id,
                "The final place must come from all six wins and the original average-rating tiebreak.");
            return league;
        }

        private static LegacyOpeningLeague ValidateSummerMiniCupCircuit(LegacyOpeningLeague league, int year)
        {
            var july = new DateTime(year, 7, 1);
            (league, _) = Reload(league, july);
            long startBalance = league.Balance;
            int startPoints = league.CupPoints;
            int leapOffset = DateTime.IsLeapYear(year) ? -1 : 0;

            RegisterRegionalCups(league, july, 20, 22);
            VerifyRegionalInvitationPool(league, july, 20, "NA2", "WC2", "WC2");
            var wine = new DateTime(year, 7, 16).AddDays(leapOffset);
            PlayRegionalDays(league, july, wine.AddDays(-1));
            league = PlayTwoRoundRegionalCup(league, 20, wine, nativeFinal: false);
            ClaimRegionalAward(league, 20, wine.AddDays(1), 14000, 5);
            var rose = RegionalCupFirstMatch(league, year, 22);
            Require(rose.Date == new DateTime(year, 7, 21, 11, 0, 0).AddDays(leapOffset),
                "July's second selection must also create the original Rose bracket.");
            PlayRegionalDays(league, wine.AddDays(1), rose.Date.AddDays(2));
            ClaimRegionalAward(league, 22, rose.Date.AddDays(3), 30000, 10);
            PlayRegionalDays(league, rose.Date.AddDays(3), new DateTime(year, 7, 31));

            var august = new DateTime(year, 8, 1);
            RegisterRegionalCups(league, august, 24);
            VerifyRegionalInvitationPool(league, august, 24, "CN2", "EU2", "EU2");
            var circus = new DateTime(year, 8, 13).AddDays(leapOffset);
            PlayRegionalDays(league, august, circus.AddDays(-1));
            league = PlayTwoRoundRegionalCup(league, 24, circus, nativeFinal: false);
            ClaimRegionalAward(league, 24, circus.AddDays(1), 14000, 5);
            PlayRegionalDays(league, circus.AddDays(1), new DateTime(year, 8, 31));

            var september = new DateTime(year, 9, 1);
            RegisterRegionalCups(league, september, 29, 27);
            VerifyRegionalInvitationPool(league, september, 27, "KR2", "NA2", "NA2");
            var paladin = RegionalCupFirstMatch(league, year, 29);
            Require(paladin.Date == new DateTime(year, 9, 4, 11, 0, 0).AddDays(leapOffset),
                "September's earlier selection must keep the Paladin qualifier and finals.");
            PlayRegionalDays(league, september, paladin.Date.AddDays(2));
            ClaimRegionalAward(league, 29, paladin.Date.AddDays(3), 30000, 10);
            var internetCafe = new DateTime(year, 9, 25).AddDays(leapOffset);
            PlayRegionalDays(league, paladin.Date.AddDays(3), internetCafe.AddDays(-1));
            league = PlayTwoRoundRegionalCup(league, 27, internetCafe, nativeFinal: true);
            var cafeFinal = RegionalCupItems(InvokeRegionalCup(league, "GetOpeningCupFixtures", internetCafe))
                .Cast<LegacyOpeningLeague.PlayerFixture>().Last();
            var finalScore = league.GetMobaResult(cafeFinal);
            Require(finalScore?.Statistics != null, "The real Internet Cafe final must store its native report.");
            bool champion = finalScore.WinnerSide == 0;
            var delivery = internetCafe.AddDays(1);
            ClaimRegionalAward(league, 27, delivery, champion ? 14000 : 6000, champion ? 5 : 2);
            long cash = startBalance + 88000 + (champion ? 14000 : 6000);
            int points = startPoints + 30 + (champion ? 5 : 2);

            (league, _) = Reload(league, delivery);
            InvokeRegionalCup(league, "AdvanceOpeningCupThrough", delivery);
            var cafeArchive = RegionalCupItems(InvokeRegionalCup(league, "GetOpeningCupFixtures", internetCafe))
                .Cast<LegacyOpeningLeague.PlayerFixture>().ToArray();
            Require(cafeArchive.Length == 2 && league.GetMobaResult(cafeArchive[0])?.WinnerSide == 0 &&
                league.GetMobaResult(cafeArchive[1])?.Statistics?.Player.SequenceEqual(finalScore.Statistics.Player) == true &&
                new[] { 20, 22, 24, 29 }.All(id => (int?)InvokeRegionalCup(
                    InvokeRegionalCup(league, "GetOpeningCupEdition", id, year), "FinalRank") == 1) &&
                league.Balance == cash && league.CupPoints == points,
                "Reload must preserve all five tournament outcomes, the same-day native report and the prizes exactly once.");
            Debug.Log($"{year} summer mini cups passed: original invitation divisions, July and September multiple choices, August letter, three same-day brackets and a native Internet Cafe final.");
            return league;
        }

        private static void VerifyRegionalInvitationPool(LegacyOpeningLeague league, DateTime day, int id, params string[] divisions)
        {
            var entrants = RegionalCupEntrants(league, day.Year, id);
            Require(entrants.Length == divisions.Length && entrants.Distinct().Count() == divisions.Length &&
                entrants.Zip(divisions, (team, division) => RegionalCupItems(InvokeRegionalCup(league, "GetRegisteredCupTeams", division, day))
                    .Cast<LegacyOpeningLeague.LeagueTeam>().Any(club => club.Id == team)).All(eligible => eligible),
                $"Cup {id} must draw distinct original AI clubs from each current invited division.");
        }

        private static LegacyOpeningLeague PlayTwoRoundRegionalCup(LegacyOpeningLeague league, int id, DateTime day, bool nativeFinal)
        {
            OpenRegionalCupRound(league, day);
            var semifinal = league.GetDuePlayerFixture(day, _ => false);
            Require(semifinal is { BestOf: 1, CupRound: 0 } && semifinal.CompetitionId == id &&
                semifinal.Date == day.AddHours(11) &&
                (((string Name, string Round))InvokeRegionalCup(league, "GetCupMatchLabels", semifinal)).Round == "半决赛",
                "A signed four-team cup must open its original BO1 semifinal at 11:00.");
            PlayRegionalGame(league, day, native: false, win: true);
            var final = league.GetDuePlayerFixture(day, _ => false);
            Require(final is { BestOf: 1, CupRound: 1 } && final.CompetitionId == id && final.Date == semifinal.Date &&
                (int)ReadRegionalCup(final, "MatchId") > (int)ReadRegionalCup(semifinal, "MatchId"),
                "A winning semifinal must unlock a separate BO1 in the same day's next slot.");
            (league, _) = Reload(league, day);
            var resumed = league.GetDuePlayerFixture(day, _ => false);
            Require(resumed is { CupRound: 1 } && resumed.Team2Id == final.Team2Id &&
                ReadRegionalCup(resumed, "MatchId").Equals(ReadRegionalCup(final, "MatchId")),
                "A restart between two same-day rounds must resume exactly the final.");
            PlayRegionalGame(league, day, native: nativeFinal, win: true);
            return league;
        }

        private static void OpenRegionalCupRound(LegacyOpeningLeague league, DateTime day)
        {
            league.AdvanceAiMatchesThrough(day);
            InvokeRegionalCup(league, "AdvanceOpeningCupThrough", day);
            while (league.GetDuePlayerFixture(day, _ => false) is { IsCup: false })
                PlayRegionalGame(league, day, native: false, win: false);
        }

        private static void SettleRemainingRegionalValidationLeague(LegacyOpeningLeague league,
            IReadOnlyList<LegacyRegularSchedule.Fixture> schedule)
        {
            foreach (var day in schedule.Select(fixture => fixture.Date.Date).Distinct())
            {
                league.AdvanceAiMatchesThrough(day);
                if (league.GetDuePlayerFixture(day, _ => false) is { IsCup: false })
                    PlayRegionalGame(league, day, native: false, win: false);
            }
            league.AdvanceAiMatchesThrough(schedule[^1].Date.AddDays(1));
        }

        private static void RegisterRegionalCup(LegacyOpeningLeague league, DateTime day, int id) =>
            RegisterRegionalCups(league, day, id);

        private static void RegisterRegionalCups(LegacyOpeningLeague league, DateTime day, params int[] ids)
        {
            var mailbox = ReadRegionalCup(league, "CupRegistration");
            InvokeRegionalCup(mailbox, "ProcessDay", day);
            var mail = RegionalCupRegistrationMail(mailbox, day);
            Require(ids.All(id => (bool)InvokeRegionalCup(mailbox, "Toggle", mail, id, day)) &&
                (string)InvokeRegionalCup(mailbox, "Confirm", mail, day) == "" &&
                ids.All(id => (bool)ReadRegionalCup(InvokeRegionalCup(league, "GetOpeningCupEdition", id, day.Year), "Entered")),
                $"The original monthly mail must allow a fresh {day.Year} entry.");
            InvokeRegionalCup(mailbox, "ProcessDay", day);
            Require(!(bool)ReadRegionalCup(league, "HasPendingCupRegistration"),
                "Returning to the same day must not send a second registration letter.");
        }

        private static object RegionalCupRegistrationMail(object mailbox, DateTime day) =>
            RegionalCupItems(InvokeRegionalCup(mailbox, "Visible", day)).Single(mail => (DateTime)ReadRegionalCup(mail, "Day") == day);

        private static void PlayYouthCup(LegacyOpeningLeague league, int year) =>
            PlayRegionalDays(league, new DateTime(year, 2, 14), new DateTime(year, 2, 16));

        private static void PlayRegionalDays(LegacyOpeningLeague league, DateTime from, DateTime through)
        {
            for (var day = from.Date; day <= through.Date; day = day.AddDays(1))
            {
                league.AdvanceAiMatchesThrough(day);
                InvokeRegionalCup(league, "AdvanceOpeningCupThrough", day);
                while (league.GetDuePlayerFixture(day, _ => false) is { } fixture)
                    PlayRegionalGame(league, day, native: false, win: fixture.IsCup);
            }
        }

        private static void ClaimYouthCup(LegacyOpeningLeague league, int year) =>
            ClaimRegionalAward(league, 501, new DateTime(year, 2, 17), 30000, 10);

        private static void ClaimRegionalAward(LegacyOpeningLeague league, int cupId, DateTime day, long cash, int cupPoints)
        {
            day = day.Date;
            long balance = league.Balance;
            int points = league.CupPoints;
            InvokeRegionalCup(league, "AdvanceOpeningCupThrough", day);
            var rewards = ReadRegionalCup(league, "CupRewards");
            var award = RegionalCupItems(InvokeRegionalCup(rewards, "Visible", day)).Single(award =>
                (int)ReadRegionalCup(award, "CupId") == cupId && (DateTime)ReadRegionalCup(award, "Day") == day);
            Require((bool)InvokeRegionalCup(rewards, "TryClaim", award) &&
                !(bool)InvokeRegionalCup(rewards, "TryClaim", award) &&
                league.Balance == balance + cash && league.CupPoints == points + cupPoints,
                $"The {day.Year} winner must get exactly one original reward for cup {cupId}.");
        }

        private static LegacyOpeningMobaMatchInput PlayRegionalGame(LegacyOpeningLeague league, DateTime day, bool native, bool win)
        {
            var draft = league.CreateDueMobaDraft(day, _ => false);
            draft.PassRemainingTurns();
            var random = new Random(draft.Fixture.Team2Id);
            while (!draft.IsComplete)
                draft.AdvanceAutomatic(random);
            var input = draft.CreateMatchInput(1729 + draft.GameNumber);
            if (native)
            {
                LegacyOpeningMobaMatchRunResult? completed = null;
                var run = LegacyMobaNativeRunner.Run(input, result => completed = result);
                while (run.MoveNext()) { }
                Require(completed is { } result && result.Statistics != null &&
                    league.TryRecordMobaResult(input, result.Clock, result.Player, result.Opponent, result.Statistics),
                    "The production native Shanghai match must generate a real stored scorecard.");
            }
            else
            {
                var clock = new LegacyMobaMatchClock(false);
                clock.BeginTick(!win, win, 0, 0);
                Require(league.TryRecordMobaResult(input, clock, default, default),
                    "The controlled result must travel through the live fixture and series settlement path.");
            }
            return input;
        }

        private static int[] RegionalCupEntrants(LegacyOpeningLeague league, int year, int id)
        {
            var cup = InvokeRegionalCup(league, "GetOpeningCupEdition", id, year);
            return (int[])ReadRegionalCup(cup, "originalEntrants");
        }

        private static LegacyOpeningLeague.PlayerFixture RegionalCupFirstMatch(LegacyOpeningLeague league, int year, int id)
        {
            var cup = InvokeRegionalCup(league, "GetOpeningCupEdition", id, year);
            var first = (DateTime)ReadRegionalCup(cup, "FirstDay");
            return RegionalCupItems(InvokeRegionalCup(league, "GetOpeningCupFixtures", first))
                .Cast<LegacyOpeningLeague.PlayerFixture>().Single(fixture => fixture.CompetitionId == id);
        }

        private static LegacyOpeningLeague ReloadFirstCupWithoutYear(LegacyOpeningLeague league, DateTime day)
        {
            var checkpoint = InvokeRegionalCup(league, "CaptureCheckpoint", day);
            var first = RegionalCupItems(ReadRegionalCup(checkpoint, "openingCups")).Single();
            first.GetType().GetField("year").SetValue(first, 0);
            var decoded = JsonUtility.FromJson(JsonUtility.ToJson(checkpoint), checkpoint.GetType());
            var (restored, _) = ((LegacyOpeningLeague, DateTime))InvokeRegionalCup(decoded, "Restore");
            return restored;
        }

        private static object[] RegionalCupItems(object sequence) => ((IEnumerable)sequence).Cast<object>().ToArray();

        private static object InvokeRegionalCup(object target, string name, params object[] args) =>
            target.GetType().GetMethods(BindingFlags.Instance | BindingFlags.NonPublic)
                .Single(method => method.Name == name && method.GetParameters().Length == args.Length).Invoke(target, args);

        private static object ReadRegionalCup(object target, string name)
        {
            const BindingFlags members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            return target.GetType().GetProperty(name, members) is { } property
                ? property.GetValue(target) : target.GetType().GetField(name, members).GetValue(target);
        }
    }
}
