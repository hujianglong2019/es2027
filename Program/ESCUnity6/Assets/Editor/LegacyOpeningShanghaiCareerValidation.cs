using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using Fixture = ESportsClub.Club.LegacyOpeningLeague.PlayerFixture;
using Random = System.Random;

namespace ESportsClub.Editor
{
    internal static class LegacyOpeningShanghaiCareerValidation
    {
        private const BindingFlags Internal = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly DateTime Registration = new(2017, 5, 1);
        private static readonly DateTime FirstGroupDay = new(2017, 5, 11);

        internal static IEnumerator Run(LegacyOpeningHomeView home)
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Shanghai Cup Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, gameSeed: 1729, unitySeed: 1729);
            league.SelectLeague(config.LeagueId);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.MatchResult, true);
            league.Settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.MatchResult, false);
            league.ConfirmTeam();

            var registration = typeof(LegacyOpeningLeague).GetProperty("CupRegistration", Internal).GetValue(league);
            registration.GetType().GetMethod("ProcessDay", Internal).Invoke(registration, new object[] { Registration });
            Show(home, league, Registration);
            Click(home, "Toggle Cup Registration 18");
            Click(home, "Confirm Cup Registration");
            Click(home, "Accept Cup Registration");

            Fixture[] first = Fixtures(league, FirstGroupDay);
            Fixture[] second = Fixtures(league, FirstGroupDay.AddDays(1));
            Require(first.Length == 4 && second.Length == 3 &&
                first.Concat(second).All(fixture => fixture is { IsCup: true, CompetitionId: 18, BestOf: 1 } &&
                    fixture.Date.Hour == 11 && Id(fixture) / 1000 == fixture.Date.DayOfYear) &&
                first.Select(Id).SequenceEqual(first.Select(Id).Distinct().OrderBy(id => id)) &&
                second.Select(Id).SequenceEqual(second.Select(Id).Distinct().OrderBy(id => id)),
                "The original Shanghai group dates must each keep all distinct match IDs at their real kickoff.");

            typeof(LegacyOpeningLeague).GetMethod("AdvanceOpeningCupThrough", Internal)
                .Invoke(league, new object[] { FirstGroupDay });
            Show(home, league, FirstGroupDay);
            home.SetMobaMatchRunner(LegacyMobaNativeRunner.Run);
            var premature = NewDraft(league, first[1]);
            FinishDraft(premature, 19181);
            var clock = new LegacyMobaMatchClock(false);
            clock.BeginTick(false, true, 0, 0);
            Require(!league.TryRecordMobaResult(premature.CreateMatchInput(19181), clock, default, default),
                "The second same-day fixture cannot settle ahead of the first.");

            Button[] OpenToday()
            {
                Field<Button>(home, "dateButton").onClick.Invoke();
                var calendar = home.transform.Find("Club Schedule/Schedule Panel");
                int index = FirstGroupDay.Day - 1 + (int)Registration.DayOfWeek;
                var cell = calendar.Find($"Days/Day {index}").GetComponent<Button>();
                Require(cell.gameObject.activeInHierarchy && cell.IsInteractable(), "Open the four Shanghai fixtures.");
                cell.onClick.Invoke();
                return calendar.Find("Match Day Fixtures").GetComponentsInChildren<Button>();
            }
            var opening = OpenToday();
            Require(opening.Length == 4 && opening[0].IsInteractable() &&
                opening[0].transform.Find("Score").GetComponent<Text>().text == "赛前准备" &&
                opening.Skip(1).All(row => !row.IsInteractable()), "Only the first scheduled opponent can start.");
            opening[0].onClick.Invoke();
            BeginPregame(home);
            FinishDraftOnBoard(home, 31181);
            double deadline = Time.realtimeSinceStartupAsDouble + 20;
            while (home.IsMobaMatchRunning && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            var firstResult = league.GetMobaResult(first[0]);
            Require(firstResult?.Statistics != null && league.GetDuePlayerFixture(FirstGroupDay, _ => false) == first[1],
                "Settling the native opener must make the next opponent due on the same calendar day.");
            var next = Find(home, "Close MOBA Result");
            Require(next.GetComponentInChildren<Text>().text == "下一场", "The live scorecard should continue to the next fixture.");
            next.onClick.Invoke();
            Require(home.GetComponentInChildren<LegacyOpeningMailbox>() != null &&
                home.GetComponentInChildren<LegacyOpeningMobaOverview>() == null &&
                !Find(home, "Next Match From Receipt").gameObject.activeSelf &&
                !home.TryShowMatchDay(FirstGroupDay, _ => false),
                "Next fixture must direct the player to the mandatory result letter before opening another pregame.");
            Click(home, "Confirm Match Result Mail");
            Require(typeof(LegacyOpeningHomeView).GetProperty("CurrentDate", Internal).GetValue(home) is DateTime current &&
                current == FirstGroupDay, "Responding to the result letter must keep the original match date.");
            Require(Find(home, "Next Match From Receipt").GetComponentInChildren<Text>().text == "下一场" &&
                !Find(home, "Confirm Match Result Mail").IsInteractable(),
                "The new action must not replace confirmation or acknowledge the bill again.");
            Click(home, "Next Match From Receipt");
            BeginPregame(home);

            var board = home.GetComponentInChildren<LegacyOpeningMobaDraftBoard>();
            var secondDraft = Field<LegacyOpeningMobaDraft>(board, "draft");
            Require(secondDraft.Fixture == first[1], "The next-fixture action must retain the correct opponent and kickoff.");
            typeof(LegacyOpeningMobaDraftBoard).GetField("random", Internal).SetValue(board, new Random(31182));
            typeof(LegacyOpeningMobaDraft).GetField("simulationSeed", Internal).SetValue(secondDraft, 31182);
            Field<Button>(board, "pass").onClick.Invoke();
            Click(board, "Return To Club");
            var day = FirstGroupDay;
            var parked = LegacyOpeningCupValidation.CaptureParked(home, league, day);
            var (restored, resumedDraft) = LegacyOpeningCupValidation.RestoreParked(home, parked, day, 31182);
            var reopened = Fixtures(restored, day);
            var archivedFirst = restored.GetMobaResult(reopened[0]);
            Require(Id(resumedDraft.Fixture) == Id(first[1]) && resumedDraft.Fixture == reopened[1] &&
                archivedFirst?.WinnerTeamId == firstResult.WinnerTeamId && archivedFirst.Statistics != null &&
                archivedFirst.Statistics.Player.SequenceEqual(firstResult.Statistics.Player),
                "A same-day save must restore the first scorecard and the completed draft for the second match.");

            var parkedRows = OpenToday();
            Require(parkedRows[1].transform.Find("Score").GetComponent<Text>().text == "返回选禁" &&
                parkedRows[1].IsInteractable(), "The second row must resume the completed draft.");
            parkedRows[1].onClick.Invoke();
            var resumedBoard = home.GetComponentInChildren<LegacyOpeningMobaDraftBoard>();
            Require(Field<LegacyOpeningMobaDraft>(resumedBoard, "draft") == resumedDraft &&
                resumedDraft.PlayerPicks.SequenceEqual(secondDraft.PlayerPicks), "Reuse the restored picks without a new draft.");
            Field<Button>(resumedBoard, "pass").onClick.Invoke();
            deadline = Time.realtimeSinceStartupAsDouble + 20;
            while (home.IsMobaMatchRunning && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            Require(restored.GetDuePlayerFixture(day, _ => false) == reopened[2] &&
                restored.GetMobaResult(reopened[1]) is { Seed: 31182, Statistics: not null },
                "The next distinct game must be the third match at the same time and date.");
            Click(home, "Leave MOBA Result");
            restored = LegacyOpeningCupValidation.Restore(restored, day);
            reopened = Fixtures(restored, day);
            Show(home, restored, day);
            var rows = OpenToday();
            Require(rows.Length == 4 && rows[0].IsInteractable() && rows[1].IsInteractable() &&
                rows[2].IsInteractable() && !rows[3].IsInteractable() &&
                rows[2].transform.Find("Score").GetComponent<Text>().text == "先处理邮件" &&
                rows.All(row => row.transform.Find("Kickoff").GetComponent<Text>().text == "11:00"),
                "The third row must lead to mail, and the fourth must stay locked.");
            rows[0].onClick.Invoke();
            Require(Find(home, "Close MOBA Result").GetComponentInChildren<Text>().text == "返回",
                "An earlier report cannot jump over a later completed match.");
            Click(home, "Close MOBA Result");
            rows = OpenToday();
            rows[1].onClick.Invoke();
            var scorecard = home.transform.Find("MOBA Result/Result Panel");
            var opponent = (LegacyOpeningLeague.LeagueTeam)typeof(LegacyOpeningLeague)
                .GetMethod("GetMatchTeam", Internal).Invoke(restored, new object[] { reopened[1].Team2Id });
            Require(scorecard.gameObject.activeInHierarchy &&
                scorecard.Find("MOBA Scoreboard/GameScoreBoard/clubicon2/name").GetComponent<Text>().text == opponent.Name &&
                scorecard.Find("Upcoming MOBA Game").GetComponent<Text>().text.EndsWith("11:00\n先处理邮件") &&
                Find(home, "Close MOBA Result").GetComponentInChildren<Text>().text == "下一场",
                "Selecting the second row must open that opponent's archived scorecard.");
            Click(home, "Close MOBA Result");
            Require(home.GetComponentInChildren<LegacyOpeningMobaOverview>() == null &&
                restored.GetDuePlayerFixture(day, _ => false) == reopened[2], "Do not bypass the second result letter.");
            const string language = "ESC2027.Language";
            bool hadLanguage = PlayerPrefs.HasKey(language);
            int previousLanguage = PlayerPrefs.GetInt(language);
            try
            {
                PlayerPrefs.SetInt(language, 1);
                var gated = OpenToday()[2];
                Require(gated.transform.Find("Score").GetComponent<Text>().text == "Check mail first",
                    "A read but unconfirmed letter must still block kickoff.");
                gated.onClick.Invoke();
                Click(home, "Confirm Match Result Mail");
                Require(Find(home, "Next Match From Receipt").GetComponentInChildren<Text>().text == "Next match",
                    "Confirm the actual pending receipt in English.");
            }
            finally
            {
                if (hadLanguage) PlayerPrefs.SetInt(language, previousLanguage);
                else PlayerPrefs.DeleteKey(language);
            }
            OpenToday()[2].onClick.Invoke();
            var third = home.GetComponentInChildren<LegacyOpeningMobaOverview>();
            Require(third != null && Field<Fixture>(third, "currentFixture") == reopened[2] &&
                restored.GetMobaGames(reopened[1]).Count == 1, "Reach the third opponent exactly once after confirmation.");
            Field<Button>(third, "close").onClick.Invoke();
            Debug.Log("Shanghai career passed: original 4/3 matchdays, native same-day queue, completed draft reload and distinct calendar scorecards.");
        }

        private static Fixture[] Fixtures(LegacyOpeningLeague league, DateTime day) =>
            ((System.Collections.Generic.IEnumerable<Fixture>)typeof(LegacyOpeningLeague)
                .GetMethod("GetScheduledPlayerFixtures", Internal).Invoke(league, new object[] { day })).ToArray();

        private static int Id(Fixture fixture) => (int)typeof(Fixture).GetProperty("MatchId", Internal).GetValue(fixture);

        private static LegacyOpeningMobaDraft NewDraft(LegacyOpeningLeague league, Fixture fixture) =>
            (LegacyOpeningMobaDraft)Activator.CreateInstance(typeof(LegacyOpeningMobaDraft), Internal, null,
                new object[] { league, fixture }, null);

        private static void Show(LegacyOpeningHomeView home, LegacyOpeningLeague league, DateTime day) =>
            typeof(LegacyOpeningHomeView).GetMethod("Show", Internal).Invoke(home, new object[] { league, day });

        private static void BeginPregame(LegacyOpeningHomeView home)
        {
            var pregame = home.GetComponentInChildren<LegacyOpeningMobaOverview>();
            Require(pregame != null, "The scheduled match must open its pregame view.");
            var start = Field<Button>(pregame, "startMatch");
            for (int stage = 0; stage < 3; stage++)
                start.onClick.Invoke();
        }

        private static void FinishDraftOnBoard(LegacyOpeningHomeView home, int seed)
        {
            var board = home.GetComponentInChildren<LegacyOpeningMobaDraftBoard>();
            var draft = Field<LegacyOpeningMobaDraft>(board, "draft");
            typeof(LegacyOpeningMobaDraftBoard).GetField("random", Internal).SetValue(board, new Random(seed));
            typeof(LegacyOpeningMobaDraft).GetField("simulationSeed", Internal).SetValue(draft, seed);
            var pass = Field<Button>(board, "pass");
            pass.onClick.Invoke();
            Require(pass.IsInteractable(), "Finishing the draft must enable kickoff.");
            pass.onClick.Invoke();
        }

        private static void FinishDraft(LegacyOpeningMobaDraft draft, int seed)
        {
            draft.PassRemainingTurns();
            var random = new Random(seed);
            while (!draft.IsComplete)
                draft.AdvanceAutomatic(random);
        }

        private static T Field<T>(object instance, string name) => (T)instance.GetType().GetField(name, Internal).GetValue(instance);

        private static Button Find(Component root, string name) =>
            root.GetComponentsInChildren<Button>(true).Single(button => button.name == name);

        private static void Click(Component root, string name)
        {
            var button = Find(root, name);
            Require(button.IsActive() && button.IsInteractable(), name + " must be available.");
            button.onClick.Invoke();
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
