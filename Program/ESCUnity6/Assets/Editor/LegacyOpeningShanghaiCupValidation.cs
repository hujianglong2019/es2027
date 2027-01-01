using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using Fixture = ESportsClub.Club.LegacyRegularSchedule.Fixture;
using PlayerFixture = ESportsClub.Club.LegacyOpeningLeague.PlayerFixture;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace ESportsClub.Editor
{
    internal static class LegacyOpeningShanghaiCupValidation
    {
        private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const int ShanghaiId = 18;
        private static readonly DateTime Registration = new(2017, 5, 1);
        private static readonly DateTime FirstDay = new(2017, 5, 11);

        internal static IEnumerator Run()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("Shanghai Cup Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, identity, 1729, 1729);
            league.SelectLeague(config.LeagueId);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            league.Settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.CupSecretaryEnd, false);
            league.ConfirmTeam();

            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var home = Object.Instantiate((LegacyOpeningHomeView)Read(host, "homePrefab"), host.transform, false);
            try
            {
                var cup = Invoke(league, "GetOpeningCup", ShanghaiId);
                Require((DateTime)Read(cup, "RegistrationOpen") == Registration &&
                    (DateTime)Read(cup, "FirstDay") == FirstDay &&
                    (DateTime)Read(cup, "LastDay") == FirstDay.AddDays(4) &&
                    !(bool)Invoke(cup, "CanRegister", Registration.AddDays(-1)),
                    "Shanghai must use the original May registration and competition dates.");
                Invoke(Read(league, "CupRegistration"), "ProcessDay", Registration);
                Invoke(home, "Show", league, Registration);
                Click(home, "Toggle Cup Registration 18");
                Click(home, "Confirm Cup Registration");
                Click(home, "Accept Cup Registration");
                Require((bool)Read(cup, "Entered"), "The May mailbox must enter the actual Shanghai group bracket.");
                Invoke(home, "OpenSchedule");
                Click(home, "Open Club Cup");
                Click(home, "Cup Overview Tab");
                var entrants = home.GetComponentsInChildren<Button>().Where(button => button.name.StartsWith("Cup Entrant ")).ToArray();
                Require(entrants.Length == 16, "The two groups must share a complete draw.");
                var other = entrants.First(button => button.transform.Find("RankItem/Fixtures").GetComponent<Text>().text.Contains("A 组"));
                string club = other.transform.Find("RankItem/ClubIcon/name").GetComponent<Text>().text;
                Click(home, other.name);
                var records = home.GetComponentsInChildren<Transform>().Where(item => item.name.StartsWith("Cup Record ")).ToArray();
                Require(records.Length == 7 && records.All(item =>
                    item.Find("System").GetComponent<Text>().text.Contains("A 组") &&
                    (item.Find("Club1Icon/name").GetComponent<Text>().text == club ||
                     item.Find("Club2Icon/name").GetComponent<Text>().text == club)),
                    "A non-player group must expose all seven fixtures for the selected club.");
                Click(home, "Cup Player Matches");
                Click(home, "Cup Next Page");
                Require(home.GetComponentsInChildren<Transform>().Count(item => item.name.StartsWith("Cup Record ")) == 8,
                    "All fixtures must page through the actual group games.");
                Click(home, "Cup Group B");
                var table = home.GetComponentsInChildren<Transform>().Where(item => item.name.StartsWith("Cup Standing ")).ToArray();
                Require(table.Length == 8 && table.Count(item => item.Find("IsPlayer").gameObject.activeInHierarchy) == 1 &&
                    home.GetComponentsInChildren<Transform>().Count(item => item.name.StartsWith("Cup Pool Match ")) == 28,
                    "Shanghai group B must show our team, all eight standings and its 28 games.");
                Click(home, "Cup Schedule Records");
                Require(home.GetComponentsInChildren<Transform>().Where(item => item.name.StartsWith("Cup Record "))
                    .Count(item => item.Find("System").GetComponent<Text>().text.Contains("B 组")) == 8,
                    "The group B table opens only group B fixtures.");
                Click(home, "Cup Group Fixtures");
                Require(home.GetComponentsInChildren<Transform>().Count(item => item.name.StartsWith("Cup Standing ")) == 8,
                    "Returning to the table restores the standings.");
                Click(home, "Close Club Cup");

                var groupSchedule = Enumerate(cup, "Matches");
                var groupFixtures = groupSchedule.Select(match => (Fixture)Read(match, "Fixture")).ToArray();
                Require(groupFixtures.Length == 56 && groupFixtures.All(fixture => fixture.Date.Hour == 11) &&
                    groupFixtures.Count(fixture => fixture.Date.Date == FirstDay) == 32 &&
                    groupFixtures.Count(fixture => fixture.Date.Date == FirstDay.AddDays(1)) == 24,
                    "There must be 56 original BO1s in the two eight-team groups, all at 11:00.");
                foreach (int group in new[] { 0, 1 })
                {
                    var matches = groupSchedule.Where(match => (int)Read(match, "GroupIndex") == group).ToArray();
                    var fixtures = matches.Select(match => (Fixture)Read(match, "Fixture")).ToArray();
                    Require(fixtures.Length == 28 && fixtures.Select(fixture =>
                        (Math.Min(fixture.Team1Index, fixture.Team2Index), Math.Max(fixture.Team1Index, fixture.Team2Index)))
                        .Distinct().Count() == 28, "Every pair meets once within each group.");
                    var expected = new[] { (0, 7), (1, 6), (2, 5), (3, 4), (7, 4), (5, 3), (6, 2), (0, 1) };
                    Require(fixtures.Take(8).Select(fixture => (fixture.Team1Index, fixture.Team2Index)).SequenceEqual(expected),
                        "The opening two group rounds match the original alternating fixed-slot draw.");
                }
                var firstFour = PlayerFixtures(league, FirstDay).Where(fixture => fixture.CompetitionId == ShanghaiId)
                    .Select(fixture => (int)Read(fixture, "MatchId")).ToArray();
                Require(firstFour.SequenceEqual(new[] { 131017, 131021, 131025, 131029 }) &&
                    PlayerFixtures(league, FirstDay.AddDays(1)).Count(fixture => fixture.CompetitionId == ShanghaiId) == 3,
                    "The group fixture IDs retain the original day-and-order key without shifting the hour.");

                Advance(league, FirstDay);
                // Fixed wins exercise both paths reliably. Opponent fixtures use the production simulator.
                RecordWin(league, FirstDay);
                league = Restore(league, FirstDay);
                Require(PlayerFixtures(league, FirstDay).Where(fixture => fixture.CompetitionId == ShanghaiId)
                    .Count(fixture => league.GetMobaResult(fixture) != null) == 1 &&
                    (int)Read(league.GetDuePlayerFixture(FirstDay, _ => false), "MatchId") == firstFour[1],
                    "A mid-day restart must keep the exact completed fixture and resume at the next BO1.");
                yield return null;

                for (int offset = 0; offset < 5; offset++)
                {
                    var day = FirstDay.AddDays(offset);
                    Advance(league, day);
                    if (offset == 2)
                    {
                        cup = Invoke(league, "GetOpeningCup", ShanghaiId);
                        var teamsA = ((IEnumerable)Invoke(cup, "GetGroupStandings", 0)).Cast<object>().ToArray();
                        var teamsB = ((IEnumerable)Invoke(cup, "GetGroupStandings", 1)).Cast<object>().ToArray();
                        var player = teamsB[0];
                        Require((int)Read(player, "Wins") == 7 && (int)Read(player, "Played") == 7,
                            "Group B is ranked by the seven settled results.");
                        int TeamAt(object[] rankings, int index) => (int)Read(Read(rankings[index], "Team"), "Id");
                        var quarter = Enumerate(cup, "Matches").Where(match => ((Fixture)Read(match, "Fixture")).RoundIndex == 2)
                            .Select(match => ((int)Read(Read(match, "First"), "Id"), (int)Read(Read(match, "Second"), "Id")));
                        Require(quarter.SequenceEqual(new[]
                        {
                            (TeamAt(teamsA, 0), TeamAt(teamsB, 3)), (TeamAt(teamsA, 1), TeamAt(teamsB, 2)),
                            (TeamAt(teamsA, 2), TeamAt(teamsB, 1)), (TeamAt(teamsA, 3), TeamAt(teamsB, 0))
                        }), "The original GPS seeds must pair each of the eight group qualifiers.");
                    }
                    while (league.GetDuePlayerFixture(day, _ => false) != null)
                        RecordWin(league, day);
                    yield return null;
                }

                var delivery = FirstDay.AddDays(5);
                Require(league.CupPoints == 0, "The final does not award currency before the mail.");
                Advance(league, delivery);
                league = Restore(league, delivery);
                long balance = league.Balance;
                Invoke(home, "Show", league, delivery);
                Click(home, "Confirm Cup Reward");
                Require(league.CupPoints == 40 && league.Balance == balance + 60000,
                    "The real Shanghai championship pays exactly the original cash and IC points.");
                Debug.Log("Shanghai Cup passed: original group scheduling and GPS seeds, same-day checkpoint, BO3 bracket and IC championship settlement.");
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
        }

        private static void RecordWin(LegacyOpeningLeague league, DateTime day)
        {
            var draft = league.CreateDueMobaDraft(day, _ => false);
            draft.PassRemainingTurns();
            var random = new Random(1729);
            while (!draft.IsComplete)
                draft.AdvanceAutomatic(random);
            var clock = new LegacyMobaMatchClock(false);
            clock.BeginTick(false, true, 0, 0);
            Require(league.TryRecordMobaResult(draft.CreateMatchInput(1729), clock, default, default),
                "The production fixture runner must accept the current distinct cup match.");
        }

        private static PlayerFixture[] PlayerFixtures(LegacyOpeningLeague league, DateTime day) =>
            ((IEnumerable)Invoke(league, "GetScheduledPlayerFixtures", day)).Cast<PlayerFixture>().ToArray();

        private static object[] Enumerate(object item, string name) => ((IEnumerable)Read(item, name)).Cast<object>().ToArray();

        private static void Advance(LegacyOpeningLeague league, DateTime day) => Invoke(league, "AdvanceOpeningCupThrough", day);

        private static LegacyOpeningLeague Restore(LegacyOpeningLeague league, DateTime day)
        {
            var checkpoint = Invoke(league, "CaptureCheckpoint", day);
            var decoded = JsonUtility.FromJson(JsonUtility.ToJson(checkpoint), checkpoint.GetType());
            var (restored, _) = ((LegacyOpeningLeague, DateTime))Invoke(decoded, "Restore");
            return restored;
        }

        private static object Read(object target, string name)
        {
            var type = target.GetType();
            return type.GetProperty(name, Members) is { } property ? property.GetValue(target) : type.GetField(name, Members).GetValue(target);
        }

        private static object Invoke(object target, string name, params object[] arguments) => target.GetType().GetMethods(Members)
            .Single(method => method.Name == name && method.GetParameters().Length == arguments.Length &&
                method.GetParameters().Select(parameter => parameter.ParameterType).Zip(arguments,
                    (type, argument) => type.IsInstanceOfType(argument)).All(matches => matches)).Invoke(target, arguments);

        private static void Click(LegacyOpeningHomeView home, string name)
        {
            var button = home.GetComponentsInChildren<Button>().Single(entry => entry.name == name);
            Require(button.IsInteractable(), name + " must be available.");
            button.onClick.Invoke();
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
