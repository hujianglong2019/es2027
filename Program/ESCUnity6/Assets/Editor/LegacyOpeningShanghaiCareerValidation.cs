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
            league.ConfirmTeam();

            var registration = typeof(LegacyOpeningLeague).GetProperty("CupRegistration", Internal).GetValue(league);
            registration.GetType().GetMethod("ProcessDay", Internal).Invoke(registration, new object[] { Registration });
            Show(home, league, Registration);
            Click(home, "Toggle Cup Registration 18");
            Click(home, "Confirm Cup Registration");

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

            Require(home.TryShowMatchDay(FirstGroupDay, _ => false), "The first Shanghai qualifier opens through normal pregame.");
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
                !home.TryShowMatchDay(FirstGroupDay, _ => false),
                "Next fixture must direct the player to the mandatory result letter before opening another pregame.");
            Click(home, "Confirm Match Result Mail");
            Require(typeof(LegacyOpeningHomeView).GetProperty("CurrentDate", Internal).GetValue(home) is DateTime current &&
                current == FirstGroupDay, "Responding to the result letter must keep the original match date.");
            Click(home, "Btn_Next");
            BeginPregame(home);

            var board = home.GetComponentInChildren<LegacyOpeningMobaDraftBoard>();
            var secondDraft = Field<LegacyOpeningMobaDraft>(board, "draft");
            Require(secondDraft.Fixture == first[1], "The next-fixture action must retain the correct opponent and kickoff.");
            FinishDraft(secondDraft, 31182);
            object checkpoint = typeof(LegacyOpeningLeague).GetMethod("CaptureCheckpoint", Internal).Invoke(league,
                new object[] { FirstGroupDay });
            object draftSnapshot = typeof(LegacyOpeningMobaDraft).GetMethod("CaptureCompleted", Internal).Invoke(secondDraft, null);
            var draftField = checkpoint.GetType().GetField("draft");
            draftField.SetValue(checkpoint, draftSnapshot);
            var parsed = JsonUtility.FromJson(JsonUtility.ToJson(checkpoint), checkpoint.GetType());
            var (restored, day) = ((LegacyOpeningLeague, DateTime))parsed.GetType().GetMethod("Restore", Internal).Invoke(parsed, null);
            var resumedDraft = (LegacyOpeningMobaDraft)typeof(LegacyOpeningMobaDraft)
                .GetMethod("RestoreCompleted", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new[] { (object)restored, day, draftField.GetValue(parsed) });
            var reopened = Fixtures(restored, day);
            var archivedFirst = restored.GetMobaResult(reopened[0]);
            Require(day == FirstGroupDay && Id(resumedDraft.Fixture) == Id(first[1]) && resumedDraft.Fixture == reopened[1] &&
                archivedFirst?.WinnerTeamId == firstResult.WinnerTeamId && archivedFirst.Statistics != null &&
                archivedFirst.Statistics.Player.SequenceEqual(firstResult.Statistics.Player),
                "A same-day save must restore the first scorecard and the completed draft for the second match.");

            LegacyOpeningMobaMatchRunResult? completion = null;
            var resumedInput = resumedDraft.CreateMatchInput(31182);
            var run = LegacyMobaNativeRunner.Run(resumedInput, result => completion = result);
            while (run.MoveNext()) { }
            Require(completion is { } settled && restored.TryRecordMobaResult(resumedInput, settled.Clock,
                settled.Player, settled.Opponent, settled.Statistics), "The restored second match must settle by its own identity.");
            Require(restored.GetDuePlayerFixture(day, _ => false) == reopened[2] && restored.GetMobaResult(reopened[1]) != null,
                "The next distinct game must be the third match at the same time and date.");

            Show(home, restored, day);
            Field<Button>(home, "dateButton").onClick.Invoke();
            var calendar = home.transform.Find("Club Schedule/Schedule Panel");
            var cell = calendar.Find("Days").GetComponentsInChildren<Text>().Single(label => label.name == "Day Number" &&
                label.text == "11").transform.parent.GetComponent<Button>();
            Require(cell.IsInteractable(), "The schedule day must expose all four Shanghai fixtures.");
            cell.onClick.Invoke();
            var rows = calendar.Find("Match Day Fixtures").GetComponentsInChildren<Button>();
            Require(rows.Length == 4 && rows[0].IsInteractable() && rows[1].IsInteractable() &&
                !rows[2].IsInteractable() && !rows[3].IsInteractable() &&
                rows.All(row => row.transform.Find("Kickoff").GetComponent<Text>().text == "11:00"),
                "The dated list must show two archived results and two remaining matches at 11:00.");
            rows[1].onClick.Invoke();
            var scorecard = home.transform.Find("MOBA Result/Result Panel");
            var opponent = (LegacyOpeningLeague.LeagueTeam)typeof(LegacyOpeningLeague)
                .GetMethod("GetMatchTeam", Internal).Invoke(restored, new object[] { reopened[1].Team2Id });
            Require(scorecard.gameObject.activeInHierarchy &&
                scorecard.Find("Red Team").GetComponent<Text>().text == opponent.Name,
                "Selecting the second row must open that opponent's archived scorecard.");
            Click(home, "Close MOBA Result");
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
