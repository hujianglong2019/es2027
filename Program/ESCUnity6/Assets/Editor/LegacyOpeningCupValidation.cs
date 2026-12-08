using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace ESportsClub.Editor
{
    internal static class LegacyOpeningCupValidation
    {
        private const BindingFlags Internal = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly DateTime Qualifier = new(2017, 2, 14);
        private static readonly DateTime Semi = Qualifier.AddDays(1);
        private static readonly DateTime Final = Semi.AddDays(1);
        private static readonly DateTime Delivery = Final.AddDays(1);

        internal static IEnumerator Run()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Cup Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, 17729, 38467);
            league.SelectLeague(config.LeagueId);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            league.Settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.CupSecretaryEnd, false);
            league.ConfirmTeam();
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var prefab = (LegacyOpeningHomeView)typeof(LegacyOpeningPreview).GetField("homePrefab", Internal).GetValue(host);
            var home = Object.Instantiate(prefab, host.transform, false);
            try
            {
                var showing = typeof(LegacyOpeningHomeView).GetMethod("Show", Internal);
                showing.Invoke(home, new object[] { league, new DateTime(2017, 2, 1) });
                var calendar = (Button)typeof(LegacyOpeningHomeView).GetField("dateButton", Internal).GetValue(home);
                calendar.onClick.Invoke();
                FindButton(home, "Open Club Cup").onClick.Invoke();
                FindButton(home, "Next Cup").onClick.Invoke();
                FindButton(home, "Next Cup").onClick.Invoke();
                FindButton(home, "Register Cup").onClick.Invoke();
                Require(!FindButton(home, "Register Cup").gameObject.activeSelf &&
                    home.GetComponentsInChildren<Text>(true).Any(text => text.name == "Cup Status" && text.text == "已报名"),
                    "The February calendar must let the club register once for the original cup.");
                FindButton(home, "Close Club Cup").onClick.Invoke();
                league.AdvanceAiMatchesThrough(Final);
                var beforeCup = league.GetStandings(Final);

                Advance(league, Qualifier);
                var qualifier = league.GetDuePlayerFixture(Qualifier, _ => false);
                Require(qualifier is { CompetitionId: 501, IsCup: true, BestOf: 1, CupRound: 0 } &&
                    qualifier.Date.Hour == 11 && home.TryShowMatchDay(Qualifier, _ => false),
                    "The signed club must open the original February 14 BO1 qualifier through the normal pregame.");
                var qualifierCheckpoint = Restore(league, Qualifier);
                if (!Play(league, Qualifier))
                {
                    league = qualifierCheckpoint;
                    // A controlled qualifier win exercises the later rounds even if the opening club loses its native game.
                    var input = Draft(league, Qualifier);
                    var clock = new LegacyMobaMatchClock(false);
                    clock.BeginTick(false, true, 0, 0);
                    Require(league.TryRecordMobaResult(input, clock, default, default),
                        "The controlled qualifier must open the same production advancement path.");
                }
                yield return null;

                Advance(league, Semi);
                var semifinal = league.GetDuePlayerFixture(Semi, _ => false);
                Require(semifinal is { IsCup: true, BestOf: 3, CupRound: 1 }, "The qualifier winner must enter the original BO3 semifinal.");
                Play(league, Semi);
                int semifinalOpponent = semifinal.Team2Id;
                Require(league.GetMobaGames(semifinal).Count == 1 && league.GetMobaResult(semifinal) == null,
                    "A cup BO3 must wait for the second win.");
                league = Restore(league, Semi);
                semifinal = league.GetDuePlayerFixture(Semi, _ => false);
                Require(semifinal?.Team2Id == semifinalOpponent && league.GetMobaGames(semifinal).Count == 1,
                    "Reloading mid-series must keep the actual semifinal opponent and completed game.");
                while (league.GetMobaResult(semifinal) == null)
                    Play(league, Semi);
                Require(league.GetMobaResult(semifinal).GameNumber is 2 or 3, "The semifinal must finish as soon as a side earns two wins.");
                yield return null;

                Advance(league, Final);
                var final = league.GetDuePlayerFixture(Final, _ => false);
                int expectedPoints = 2;
                long prize = 6000;
                if (league.GetMobaResult(semifinal).WinnerSide == 0)
                {
                    Require(final is { BestOf: 3, CupRound: 2 }, "The original championship fixture must be BO3.");
                    while (league.GetMobaResult(final) == null)
                        Play(league, Final);
                    bool champion = league.GetMobaResult(final).WinnerSide == 0;
                    expectedPoints = champion ? 10 : 5;
                    prize = champion ? 30000 : 18000;
                }
                else
                    Require(final == null, "An eliminated club must leave the final to its actual qualifiers.");
                Require(league.GetStandings(Final).Rows.Select(row => row.Points)
                    .SequenceEqual(beforeCup.Rows.Select(row => row.Points)), "Cup games must never award regular league points.");
                Advance(league, Delivery);
                long initialCash = league.Balance;
                Require(league.CupPoints == 0 && league.GetDuePlayerFixture(Qualifier, _ => false) == null,
                    "Points must wait for confirmation, and a completed fixture cannot replay.");

                league = Restore(league, Delivery);
                showing.Invoke(home, new object[] { league, Delivery });
                Require(!home.TryShowMatchDay(Delivery, _ => false), "The real reward mail must gate the same-day league fixture.");
                var claim = FindButton(home, "Confirm Cup Reward");
                Require(claim.IsInteractable(), "The completed cup must deliver actual claimable points and cash the next day.");
                claim.onClick.Invoke();
                claim.onClick.Invoke();
                long expectedCash = initialCash + prize;
                Require(league.CupPoints == expectedPoints && league.Balance == expectedCash &&
                    home.TryShowMatchDay(Delivery, _ => false), "Confirm must credit the actual original prize once and release the league fixture.");
                var restored = Restore(league, Delivery);
                Advance(restored, Delivery);
                Require(restored.CupPoints == expectedPoints && restored.Balance == expectedCash,
                    "A claimed cup reward stays claimed after reopening and reprocessing the same day.");
                Debug.Log($"Original Youth Cup passed: registration, native qualifier and BO3, mid-series reload, next-day mail, {expectedPoints} cup points.");
                ValidateAdditionalCups(config, home);
                var shanghai = LegacyOpeningShanghaiCareerValidation.Run(home);
                while (shanghai.MoveNext())
                    yield return shanghai.Current;
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
        }

        private static void ValidateAdditionalCups(LegacyOpeningConfig config, LegacyOpeningHomeView home)
        {
            var identity = new LegacyOpeningLeague.ClubIdentity("Cup Circuit Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, identity, 1729, 1729);
            league.SelectLeague(config.LeagueId);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            league.Settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.CupSecretaryEnd, false);
            league.ConfirmTeam();
            var cups = ((IEnumerable)Read(league, "OpeningCups")).Cast<object>().ToArray();
            var expected = new (int Id, DateTime First, int Semi)[]
            {
                (1, new DateTime(2017, 1, 7), 1), (3, new DateTime(2017, 1, 12), 1), (2, new DateTime(2017, 1, 16), 1),
                (4, new DateTime(2017, 1, 21), 3),
                (5, new DateTime(2017, 2, 9), 1), (6, new DateTime(2017, 2, 13), 1), (501, Qualifier, 3),
                (7, new DateTime(2017, 2, 23), 3), (11, new DateTime(2017, 3, 7), 1), (10, new DateTime(2017, 3, 12), 3),
                (8, new DateTime(2017, 3, 21), 1), (9, new DateTime(2017, 3, 28), 1),
                (15, new DateTime(2017, 4, 4), 1),
                (14, new DateTime(2017, 4, 9), 3), (12, new DateTime(2017, 4, 18), 1), (13, new DateTime(2017, 4, 25), 1),
                (18, new DateTime(2017, 5, 11), 1), (16, new DateTime(2017, 5, 23), 1), (17, new DateTime(2017, 5, 25), 1),
                (19, new DateTime(2017, 7, 7), 1), (21, new DateTime(2017, 7, 12), 3),
                (20, new DateTime(2017, 7, 16), 1), (22, new DateTime(2017, 7, 21), 1),
                (23, new DateTime(2017, 8, 9), 1), (24, new DateTime(2017, 8, 13), 1),
                (25, new DateTime(2017, 8, 23), 1),
                (29, new DateTime(2017, 9, 4), 3), (28, new DateTime(2017, 9, 9), 1),
                (26, new DateTime(2017, 9, 18), 1), (27, new DateTime(2017, 9, 25), 1),
                (33, new DateTime(2017, 10, 2), 1), (32, new DateTime(2017, 10, 7), 1),
                (30, new DateTime(2017, 10, 16), 1), (31, new DateTime(2017, 10, 23), 1),
                (36, new DateTime(2017, 11, 8), 1), (34, new DateTime(2017, 11, 20), 1), (35, new DateTime(2017, 11, 22), 1)
            };
            Require(cups.Select(cup => ((int)Read(cup, "Id"), (DateTime)Read(cup, "FirstDay"),
                    (int)Invoke(cup, "SeriesFormat", Math.Min(1, (int)Read(cup, "RoundCount") - 1))))
                .SequenceEqual(expected), "All thirty-seven migrated regional cups must use their original calendars and game systems.");

            ValidateSingleGroupCupUi(league, home);
            foreach (var (id, first, semi) in expected.Where(cup => cup.Id is 501 or 14))
            {
                var registration = new DateTime(first.Year, first.Month, 1);
                Invoke(home, "Show", league, registration);
                ((Button)Read(home, "dateButton")).onClick.Invoke();
                FindButton(home, "Open Club Cup").onClick.Invoke();
                FindButton(home, "Next Cup").onClick.Invoke();
                if (id == 501)
                    FindButton(home, "Next Cup").onClick.Invoke();
                var title = home.GetComponentsInChildren<Text>().Single(label => label.name == "Cup Title").text;
                string eventName = (string)Read(cups.Single(cup => (int)Read(cup, "Id") == id), "Name");
                Require(title == eventName, "The cup browser must select the relevant registerable tournament.");
                FindButton(home, "Register Cup").onClick.Invoke();
                FindButton(home, "Close Club Cup").onClick.Invoke();

                for (int round = 0; round < 3; round++)
                {
                    var day = first.AddDays(round);
                    Advance(league, day);
                    var fixture = league.GetDuePlayerFixture(day, _ => false);
                    Require(fixture is { IsCup: true } && fixture.CompetitionId == id &&
                        fixture.BestOf == (round == 0 ? 1 : semi), "Additional cup fixtures must enter the production fixture lookup.");
                    // Controlled champions exercise the payout and transfer path independently of the native match result.
                    while (league.GetMobaResult(fixture) == null)
                    {
                        var input = Draft(league, day);
                        var clock = new LegacyMobaMatchClock(false);
                        clock.BeginTick(false, true, 0, 0);
                        Require(league.TryRecordMobaResult(input, clock, default, default), "The cup game must settle exactly once.");
                    }
                }
                var delivery = first.AddDays(3);
                Advance(league, delivery);
                Invoke(home, "Show", league, delivery);
                FindButton(home, "Confirm Cup Reward").onClick.Invoke();
                league = Restore(league, delivery, legacyCup: id == 501);
            }

            Require(league.CupPoints == 20 && league.Balance == league.InitialFunds + 58000,
                "Youth Cup and Sydney wins must each award ten points and their separate original cash prizes.");
            var summer = new DateTime(2017, 7, 1);
            object market = Read(league, "ContractMarket");
            var listing = ((IEnumerable)Invoke(market, "Listings", summer)).Cast<object>()
                .First(candidate => (string)Invoke(market, "TransferBlock", candidate, summer) == "");
            long funds = league.Balance;
            int cost = (int)Read(listing, "CupPoints");
            Require((bool)Invoke(market, "TryBuy", listing, summer) && league.CupPoints == 20 - cost &&
                league.Balance == funds - (long)Read(listing, "Cash"),
                "The July market must accept the points genuinely earned from the two registered cups after reload.");
            Debug.Log("Cup circuit passed: thirty-seven original calendars, legacy 501 registration, Sydney settlement, and actual market purchase from two 10-point awards.");
        }

        private static void ValidateSingleGroupCupUi(LegacyOpeningLeague club, LegacyOpeningHomeView home)
        {
            var day = new DateTime(2017, 2, 1);
            var league = Restore(club, day);
            Invoke(Read(league, "CupRegistration"), "ProcessDay", day);
            Invoke(home, "Show", league, day);
            FindVisibleRegistrationOption(home, 5).onClick.Invoke();
            FindVisibleRegistrationOption(home, 6).onClick.Invoke();
            FindButton(home, "Confirm Cup Registration").onClick.Invoke();
            Invoke(home, "OpenSchedule");
            FindButton(home, "Open Club Cup").onClick.Invoke();
            var group = FindButton(home, "Cup Group A");
            Require(group.GetComponentInChildren<Text>().text == "积分榜" &&
                !FindButton(home, "Cup Group B").gameObject.activeSelf,
                "An entered one-group cup must show an actionable standings button for only that group.");
            group.onClick.Invoke();
            Require(home.GetComponentsInChildren<Text>().Count(label => label.name == "Match Details") == 4,
                "The cup browser must show standings for all four original teams.");
            FindButton(home, "Close Club Cup").onClick.Invoke();
        }


        internal static void ValidateSummerRegistration(LegacyOpeningLeague season, LegacyOpeningHomeView home,
            DateTime registration, int cupId, int firstDay)
        {
            var firstMatch = new DateTime(registration.Year, registration.Month, firstDay);
            var league = Restore(season, registration);
            Invoke(Read(league, "CupRegistration"), "ProcessDay", registration);
            Invoke(home, "Show", league, registration);
            FindVisibleRegistrationOption(home, cupId).onClick.Invoke();
            int additionalCup = cupId == 22 ? 20 : cupId == 29 ? 27 : 0;
            if (additionalCup != 0)
                FindVisibleRegistrationOption(home, additionalCup).onClick.Invoke();
            FindButton(home, "Confirm Cup Registration").onClick.Invoke();
            var fixture = league.GetDuePlayerFixture(firstMatch, _ => false);
            var saved = Restore(league, registration);
            var restored = saved.GetDuePlayerFixture(firstMatch, _ => false);
            Require(fixture is { IsCup: true, BestOf: 1 } && restored != null && fixture.CompetitionId == cupId &&
                restored.CompetitionId == cupId && restored.Team2Id == fixture.Team2Id &&
                saved.GetEnrolledLeagueId(registration) == 221,
                "An accepted summer cup must preserve its actual qualifier and the player's promoted league when restored.");
            if (additionalCup != 0)
            {
                var cup = Invoke(saved, "GetOpeningCupEdition", additionalCup, registration.Year);
                var day = (DateTime)Read(cup, "FirstDay");
                var additional = ((IEnumerable)Invoke(saved, "GetOpeningCupFixtures", day)).Cast<LegacyOpeningLeague.PlayerFixture>()
                    .Single(match => match.CompetitionId == additionalCup);
                Require((bool)Read(cup, "Entered") && additional is { BestOf: 1, CupRound: 0 },
                    "The original monthly letter must accept both selections and restore both brackets.");
            }
            Debug.Log($"Summer cup {cupId} registration and reload passed after promotion to 221.");
        }

        private static void Advance(LegacyOpeningLeague league, DateTime day) =>
            typeof(LegacyOpeningLeague).GetMethod("AdvanceOpeningCupThrough", Internal).Invoke(league, new object[] { day });

        private static LegacyOpeningLeague Restore(LegacyOpeningLeague league, DateTime day, bool legacyCup = false)
        {
            var snapshot = typeof(LegacyOpeningLeague).GetMethod("CaptureCheckpoint", Internal).Invoke(league, new object[] { day });
            if (legacyCup)
            {
                var field = snapshot.GetType().GetField("openingCups");
                var entry = ((IEnumerable)field.GetValue(snapshot)).Cast<object>().Single();
                entry.GetType().GetField("cupId").SetValue(entry, 0);
                entry.GetType().GetField("entrants").SetValue(entry, null);
                snapshot.GetType().GetField("openingCup").SetValue(snapshot, entry);
                field.SetValue(snapshot, null);
            }
            var saved = JsonUtility.FromJson(JsonUtility.ToJson(snapshot), snapshot.GetType());
            var (restored, _) = ((LegacyOpeningLeague, DateTime))saved.GetType().GetMethod("Restore", Internal).Invoke(saved, null);
            return restored;
        }

        private static object Read(object target, string name) =>
            target.GetType().GetProperty(name, Internal | BindingFlags.Public) is { } property
                ? property.GetValue(target) : target.GetType().GetField(name, Internal | BindingFlags.Public).GetValue(target);

        private static object Invoke(object target, string name, params object[] values) =>
            target.GetType().GetMethod(name, Internal, null, values.Select(value => value.GetType()).ToArray(), null).Invoke(target, values);

        private static LegacyOpeningMobaMatchInput Draft(LegacyOpeningLeague league, DateTime date)
        {
            var draft = league.CreateDueMobaDraft(date, _ => false);
            var random = new Random(1729);
            draft.PassRemainingTurns();
            while (!draft.IsComplete)
                draft.AdvanceAutomatic(random);

            return draft.CreateMatchInput(1729 + draft.GameNumber);
        }

        private static bool Play(LegacyOpeningLeague league, DateTime date)
        {
            var input = Draft(league, date);
            LegacyOpeningMobaMatchRunResult? completed = null;
            var runner = LegacyMobaNativeRunner.Run(input, result => completed = result);
            while (runner.MoveNext()) { }
            Require(completed.HasValue && league.TryRecordMobaResult(input, completed.Value.Clock, completed.Value.Player,
                completed.Value.Opponent, completed.Value.Statistics), "The native game must settle exactly once.");
            return completed.Value.Clock.Result.Value.WinnerSide == 0;
        }

        private static Button FindButton(Component home, string name) =>
            home.GetComponentsInChildren<Button>(true).Single(button => button.name == name);

        private static Button FindVisibleRegistrationOption(Component home, int id) =>
            home.GetComponentsInChildren<Button>().Single(button => button.name == "Toggle Cup Registration " + id);

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
