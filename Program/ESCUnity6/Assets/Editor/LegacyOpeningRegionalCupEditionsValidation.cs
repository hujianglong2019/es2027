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
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static LegacyOpeningLeague ValidateRegionalCupEditions()
        {
            var league = CreateLeague();
            league.Settings.SetEmailAutoConfirmed(Email.CupSecretaryEnd, false);
            for (int year = 2017; year <= 2019; year++)
            {
                var expected = new[]
                {
                    (501, 2, 14), (15, 4, 4), (14, 4, 9), (18, 5, 11),
                    (22, 7, 21), (29, 9, 4), (32, 10, 7), (36, 11, 8)
                };
                var editions = RegionalCupItems(InvokeRegionalCup(league, "GetOpeningCups", year));
                Require(editions.Select(cup => ((int)ReadRegionalCup(cup, "Id"), (DateTime)ReadRegionalCup(cup, "FirstDay")))
                    .SequenceEqual(expected.Select(row => (row.Item1, new DateTime(year, row.Item2, row.Item3)))),
                    $"The eight original cup cycles and kickoff calendar must produce the {year} editions.");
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
            Debug.Log("Annual regional cups passed: eight original cycles, consecutive Youth Cup prizes and v1 restore, two April cups in one letter, and a native 2019 Shanghai checkpoint.");
            return league;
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

        private static void RegisterRegionalCup(LegacyOpeningLeague league, DateTime day, int id)
        {
            var mailbox = ReadRegionalCup(league, "CupRegistration");
            InvokeRegionalCup(mailbox, "ProcessDay", day);
            var mail = RegionalCupRegistrationMail(mailbox, day);
            Require((bool)InvokeRegionalCup(mailbox, "Toggle", mail, id, day) &&
                (string)InvokeRegionalCup(mailbox, "Confirm", mail, day) == "" &&
                (bool)ReadRegionalCup(InvokeRegionalCup(league, "GetOpeningCupEdition", id, day.Year), "Entered"),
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

        private static void PlayRegionalGame(LegacyOpeningLeague league, DateTime day, bool native, bool win)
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
