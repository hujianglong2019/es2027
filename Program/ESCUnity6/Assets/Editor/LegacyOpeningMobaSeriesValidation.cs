using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using PlayerFixture = ESportsClub.Club.LegacyOpeningLeague.PlayerFixture;

namespace ESportsClub.Editor
{
    internal static class LegacyOpeningMobaSeriesValidation
    {
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

        internal static IEnumerator Run()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Series Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = CreateLeague(config, club);
            var fixture = InstallSeriesFixture(league, 3);
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var prefab = Field<LegacyOpeningHomeView>(host, "homePrefab");
            var home = Object.Instantiate(prefab, host.transform, false);
            try
            {
                home.Show(league);
                var wins = new[] { 0, 1, 0 };
                LegacyOpeningMobaMatchInput previous = null;
                home.SetMobaMatchRunner((input, complete) =>
                {
                    Require(input.GameNumber == league.GetMobaGames(fixture).Count + 1 && input.Fixture == fixture,
                        "The runner must receive the next game number of the same fixture.");
                    previous = input;
                    var clock = Finish(wins[input.GameNumber - 1]);
                    complete(new LegacyOpeningMobaMatchRunResult(clock, default, default));
                    return null;
                });
                Require(home.TryShowMatchDay(fixture.Date.Date, _ => false), "A BO3 fixture must use the standard pregame.");

                foreach (int game in Enumerable.Range(1, wins.Length))
                {
                    var overview = home.GetComponentInChildren<LegacyOpeningMobaOverview>();
                    var next = Field<Button>(overview, "startMatch");
                    next.onClick.Invoke();
                    next.onClick.Invoke();
                    next.onClick.Invoke();
                    var draftBoard = home.GetComponentInChildren<LegacyOpeningMobaDraftBoard>();
                    var start = Field<Button>(draftBoard, "pass");
                    start.onClick.Invoke();
                    Require(start.IsInteractable(), "A completed series draft must enable the match runner.");
                    start.onClick.Invoke();
                    int frames = 0;
                    while (home.IsMobaMatchRunning && frames++ < 400)
                        yield return null;

                    var games = league.GetMobaGames(fixture);
                    bool decided = game == wins.Length;
                    Require(games.Count == game && games[^1].GameNumber == game &&
                        (league.GetMobaResult(fixture) != null) == decided &&
                        !league.TryRecordMobaResult(previous, Finish(wins[game - 1]), default, default),
                        "Only one result can settle per game, and league standings wait for the series winner.");
                    var panel = home.transform.Find("MOBA Result/Result Panel");
                    var close = panel.Find("Close MOBA Result").GetComponent<Button>();
                    var score = panel.Find("Match Score").GetComponent<Text>();
                    Require(panel.gameObject.activeInHierarchy &&
                        score.text == (game == 1 ? "1 : 0" : game == 2 ? "1 : 1" : "2 : 1") &&
                        close.GetComponentInChildren<Text>().text == (decided ? "返回" : "下一局"),
                        "Each game report must show the current series score and the appropriate action.");
                    if (game == 2)
                    {
                        panel.Find("Previous Game").GetComponent<Button>().onClick.Invoke();
                        Require(panel.Find("Match Details").GetComponent<Text>().text.Contains("第 1 局"),
                            "The report must switch back to the first game's details.");
                        CheckRestoredGames(config, club, league, fixture, 2);
                    }
                    close.onClick.Invoke();
                }
                CheckRestoredGames(config, club, league, fixture, 3);
                Require(!home.TryShowMatchDay(fixture.Date.Date, _ => false),
                    "After the winner is known no extra game may open.");

                var sweepLeague = CreateLeague(config, club);
                var sweep = InstallSeriesFixture(sweepLeague, 5);
                for (int game = 1; game <= 3; game++)
                {
                    var draft = sweepLeague.CreateDueMobaDraft(sweep.Date, _ => false);
                    var input = CompleteDraft(draft);
                    Require(input.GameNumber == game && sweepLeague.TryRecordMobaResult(input, Finish(1), default, default),
                        "A BO5 may advance up to the third win.");
                }
                Require(sweepLeague.GetMobaGames(sweep).Count == 3 && sweepLeague.GetMobaResult(sweep)?.WinnerSide == 1 &&
                    sweepLeague.GetDuePlayerFixture(sweep.Date, _ => false) == null,
                    "A BO5 sweep must finish at 0:3.");
                Debug.Log("MOBA series flow passed: BO3 2:1 with per-game reports and reload, BO5 0:3 with an early finish.");
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
        }

        internal static void ValidateMatchSettlement()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Series Settlement", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = CreateLeague(config, club);
            var fixture = InstallSeriesFixture(league, 3);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.MatchResult, true);
            var mail = typeof(LegacyOpeningLeague).GetProperty("MatchMail", PrivateInstance).GetValue(league);
            var record = mail.GetType().GetMethod("RecordResult", PrivateInstance);
            var visible = mail.GetType().GetMethod("Visible", PrivateInstance);
            var earned = mail.GetType().GetProperty("EarnedCredit", PrivateInstance);
            long balance = league.Balance;
            for (int game = 1; game <= 3; game++)
            {
                var draft = league.CreateDueMobaDraft(fixture.Date, _ => false);
                var input = CompleteDraft(draft);
                Require(league.TryRecordMobaResult(input, Finish(game == 2 ? 1 : 0), default, default),
                    "The BO3 cash test must store all three real series positions.");
                record.Invoke(mail, new object[] { fixture });
                var letters = ((IEnumerable)visible.Invoke(mail, new object[] { fixture.Date })).Cast<object>().ToArray();
                Require(letters.Length == (game == 3 ? 1 : 0) && league.Balance == balance,
                    "Only a decided BO3 may prepare its 801 and funds stay pending until it is confirmed.");
                if (game == 3)
                {
                    var acknowledge = mail.GetType().GetMethod("TryAcknowledge", PrivateInstance);
                    Require((bool)acknowledge.Invoke(mail, new[] { letters[0] }) &&
                        !(bool)acknowledge.Invoke(mail, new[] { letters[0] }) &&
                        (int)earned.GetValue(mail) == 3 && league.Balance == balance + 500,
                        "A completed 2-1 BO3 must pay one level-two win and three credits.");
                }
            }
            Debug.Log("MOBA match finance passed: a 2-1 BO3 produces one 801, one receipt and three credits.");
        }

        internal static void ValidateHealthForLineupChange()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Series Health", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = CreateLeague(config, club);
            var reserve = LegacyOpeningRegularSeasonValidation.SignAgingReserve(league);
            var fixture = InstallSeriesFixture(league, 3);
            var injuries = typeof(LegacyOpeningLeague).GetProperty("Injuries", PrivateInstance).GetValue(league);
            var getHealth = injuries.GetType().GetMethod("GetHealth", PrivateInstance);
            float Physical(int id)
            {
                object health = getHealth.Invoke(injuries, new object[] { id });
                return (float)health.GetType().GetProperty("Physical", PrivateInstance).GetValue(health);
            }
            void Play(LegacyOpeningMobaMatchInput match)
            {
                LegacyOpeningMobaMatchRunResult? result = null;
                var runner = LegacyMobaNativeRunner.Run(match, completed => result = completed);
                while (runner.MoveNext()) { }
                Require(result.HasValue && league.TryRecordMobaResult(match, Finish(0),
                    result.Value.Player, result.Value.Opponent, result.Value.Statistics),
                    "Record the native scorecard for each game of the test series.");
            }

            var first = CompleteDraft(league.CreateDueMobaDraft(fixture.Date, _ => false));
            int outgoing = first.Player.Starters[0].MemberId;
            var retained = league.Teams.Single(team => team.Id == fixture.Team1Id).Members[1];
            Play(first);
            Require(Physical(outgoing) == 100f && Physical(retained.Id) == 100f,
                "An unfinished series must leave both starters' health untouched.");
            var substitute = typeof(LegacyOpeningLeague).GetMethod("TryStartReserve", PrivateInstance);
            Require((bool)substitute.Invoke(league, new object[] { reserve, 0 }), "A reserve must be able to start the next game.");
            var second = CompleteDraft(league.CreateDueMobaDraft(fixture.Date, _ => false));
            Play(second);
            int age = fixture.Date.Year - retained.Draft.PlayerIdentity.BirthDate.Year;
            float endurance = retained.Draft.BodyEndurance * Math.Max(0f, 1f - 0.2f * Math.Max(0, age - 23));
            float once = 100f - (4f + 6f * (100f - endurance) / 100f);
            Require(second.Player.Starters[0].MemberId == reserve.Id && league.GetMobaResult(fixture) != null &&
                Physical(outgoing) < 100f && Physical(reserve.Id) < 100f && Math.Abs(Physical(retained.Id) - once) < 0.0001f,
                "Settling the series must charge both rotated players and charge the retained starter only once.");
        }

        private static LegacyOpeningMobaMatchInput CompleteDraft(LegacyOpeningMobaDraft draft)
        {
            var random = new System.Random(1729);
            draft.PassRemainingTurns();
            while (!draft.IsComplete)
                draft.AdvanceAutomatic(random);
            return draft.CreateMatchInput(1729);
        }

        private static LegacyMobaMatchClock Finish(int winner)
        {
            var clock = new LegacyMobaMatchClock(false);
            clock.BeginTick(winner == 1, winner == 0, 0, 0);
            return clock;
        }

        private static void CheckRestoredGames(LegacyOpeningConfig config, LegacyOpeningLeague.ClubIdentity club,
            LegacyOpeningLeague source, PlayerFixture fixture, int played)
        {
            var restored = CreateLeague(config, club);
            var restoredFixture = InstallSeriesFixture(restored, fixture.BestOf);
            var saved = typeof(LegacyOpeningLeague).GetMethod("CaptureCheckpoint", PrivateInstance)
                .Invoke(source, new object[] { fixture.Date });
            var reloaded = JsonUtility.FromJson(JsonUtility.ToJson(saved), saved.GetType());
            var records = Field<Array>(reloaded, "matchResults");
            foreach (var record in records)
                record.GetType().GetMethod("Restore", PrivateInstance).Invoke(record, new object[] { restored, fixture.Date.Date });
            Require(restored.GetMobaGames(restoredFixture).Count == played &&
                (restored.GetMobaResult(restoredFixture) != null) == (played == 3),
                "The checkpoint must serialize every played game and reload partial or decided results.");
        }

        private static LegacyOpeningLeague CreateLeague(LegacyOpeningConfig config, LegacyOpeningLeague.ClubIdentity club)
        {
            var league = new LegacyOpeningLeague(config, club, 17729, 38467);
            league.SelectLeague(config.LeagueId);
            league.ConfirmTeam();
            league.SetMobaBanPickMode(LegacyOpeningMobaTactics.BanPickMode.FullAuto);
            return league;
        }

        // The opening leagues remain BO1. Install a series fixture only in this editor validation.
        private static PlayerFixture InstallSeriesFixture(LegacyOpeningLeague league, int bestOf)
        {
            var day = new DateTime(2017, 2, 3);
            var active = league.GetDuePlayerFixture(day, _ => false);
            var regular = active.RegularFixture.Value;
            var definition = (LegacyRegularSchedule.Fixture)typeof(LegacyRegularSchedule.Fixture)
                .GetConstructors(PrivateInstance).Single().Invoke(new object[] { regular.SeasonId, regular.MatchId, regular.RoundIndex,
                    regular.Team1Index, regular.Team2Index, regular.ScheduledClub1Id, regular.ScheduledClub2Id, bestOf, regular.Date });
            var fixture = (PlayerFixture)typeof(PlayerFixture).GetConstructor(PrivateInstance, null,
                new[] { typeof(LegacyRegularSchedule.Fixture), typeof(int), typeof(int) }, null)
                .Invoke(new object[] { definition, active.Team1Id, active.Team2Id });
            Field<IDictionary<DateTime, PlayerFixture>>(league, "firstPlayerFixtureByDay")[day] = fixture;
            return fixture;
        }

        private static T Field<T>(object target, string name) =>
            (T)target.GetType().GetField(name, PrivateInstance | BindingFlags.Public).GetValue(target);

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
