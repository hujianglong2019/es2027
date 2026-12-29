using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    internal static class LegacyMobaMatchLaunchValidation
    {
        internal static IEnumerator Run()
        {
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("Runner Probe", "Probe", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, identity, 32001, 17301);
            league.SelectLeague(config.LeagueId);
            league.ConfirmTeam();
            var home = Object.Instantiate(Bound<LegacyOpeningHomeView>(host, "homePrefab"), host.transform, false);
            try
            {
                home.Show(league);
                var date = league.FriendlyFixtures[0].Date;
                Require(home.TryShowMatchDay(date, _ => false), "The first friendly must be available to the launch probe.");
                var pregame = home.GetComponentInChildren<LegacyOpeningMobaOverview>();
                var prepare = Bound<Button>(pregame, "startMatch");
                prepare.onClick.Invoke();
                prepare.onClick.Invoke();
                prepare.onClick.Invoke();
                var board = home.GetComponentInChildren<LegacyOpeningMobaDraftBoard>();
                var start = Bound<Button>(board, "pass");
                var detail = Bound<Button>(board, "detail");
                var park = board.GetComponentsInChildren<Button>(true).Single(button => button.name == "Return To Club");
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var draft = (LegacyOpeningMobaDraft)typeof(LegacyOpeningMobaDraftBoard).GetField("draft", flags).GetValue(board);
                start.onClick.Invoke();
                Require(draft.IsComplete && !start.IsInteractable() && park.IsInteractable(),
                    "Finishing BP with no runner must leave Start Match disabled and Return To Club available.");
                var picks = draft.PlayerPicks.ToArray();
                var fixture = draft.Fixture;

                int starts = 0;
                LegacyOpeningMobaMatchInput initial = null;
                home.SetMobaMatchRunner((input, done) =>
                {
                    starts++;
                    initial = input;
                    return WithNestedFailure();
                });
                Require(start.IsInteractable(), "Registering a runner after BP must enable the original Start Match control.");
                start.onClick.Invoke();
                start.onClick.Invoke();
                park.onClick.Invoke();
                Require(home.IsMobaMatchRunning && board.gameObject.activeSelf && !start.IsInteractable() &&
                    !detail.IsInteractable() && !park.IsInteractable() &&
                    !home.TryShowMatchDay(fixture.Date.AddDays(4), _ => false),
                    "Start Match must lock the complete BP and block repeated starts, closing and other fixtures.");
                RequireLocked(() => draft.SwapPlayerHeroes(0, 1));
                RequireLocked(() => league.ExchangeMobaStarters(0, 1));
                for (int frame = 0; home.IsMobaMatchRunning && frame < 400; frame++)
                    yield return null;
                Require(starts == 1 && initial?.Fixture == fixture && !home.IsMobaMatchRunning && start.IsInteractable() &&
                    league.GetMobaResult(fixture) == null && draft.PlayerPicks.SequenceEqual(picks),
                    "A nested coroutine failure must restore the same BP and permit retry without a result.");

                home.SetMobaMatchRunner((input, done) =>
                {
                    done(CreateProbeResult());
                    done(CreateProbeResult());
                    return null;
                });
                start.onClick.Invoke();
                for (int frame = 0; home.IsMobaMatchRunning && frame < 400; frame++)
                    yield return null;
                Require(!home.IsMobaMatchRunning && start.IsInteractable() && league.GetMobaResult(fixture) == null,
                    "A runner that reports two terminal results must leave the fixture available for retry.");

                Action<LegacyOpeningMobaMatchRunResult> late = null;
                bool cleaned = false;
                home.SetMobaMatchRunner((input, done) =>
                {
                    Require(input.Seed == initial.Seed, "Retries on the same BP must keep the same simulation seed.");
                    late = done;
                    return WaitForCancellation(() => cleaned = true);
                });
                start.onClick.Invoke();
                for (int frame = 0; late == null && frame < 400; frame++)
                    yield return null;
                Require(late != null && home.IsMobaMatchRunning, "A yielding runner must reach its cancellation probe.");
                home.gameObject.SetActive(false);
                late(CreateProbeResult());
                home.gameObject.SetActive(true);
                Require(cleaned && !home.IsMobaMatchRunning && start.IsInteractable() && league.GetMobaResult(fixture) == null,
                    "Disabling the host must dispose the runner, release its lock and ignore its stale completion.");

                var inProgress = typeof(LegacyOpeningHomeView).GetMethod("CaptureCompletedDraft", flags).Invoke(home, null);
                var resumedData = JsonUtility.FromJson(JsonUtility.ToJson(inProgress), inProgress.GetType());
                var resumedDraft = (LegacyOpeningMobaDraft)typeof(LegacyOpeningMobaDraft)
                    .GetMethod("RestoreCompleted", BindingFlags.Static | BindingFlags.NonPublic)
                    .Invoke(null, new[] { league, (object)date.Date, resumedData });
                int resumedSeed = (int)typeof(LegacyOpeningMobaDraft).GetMethod("GetSimulationSeed", flags)
                    .Invoke(resumedDraft, null);
                Require(resumedSeed == initial.Seed, "Reloading an interrupted game must retain its simulation seed.");

                home.SetMobaMatchRunner((input, done) =>
                {
                    Require(input.Seed == initial.Seed &&
                        input.Player.Starters.Select(starter => starter.HeroId).SequenceEqual(picks.Select(pick => pick.Value.HeroId)),
                        "The retried simulator must receive the original fixture, seed and locked hero choices.");
                    return CompleteAfterFrame(done);
                });
                start.onClick.Invoke();
                for (int frame = 0; home.IsMobaMatchRunning && frame < 400; frame++)
                    yield return null;
                var result = league.GetMobaResult(fixture);
                var summary = home.transform.Find("MOBA Result/Result Panel");
                Require(result != null && result.Seed == initial.Seed && result.WinnerSide == 0 &&
                    !home.IsMobaMatchRunning && home.GetComponentInChildren<LegacyOpeningMobaDraftBoard>() == null &&
                    summary != null && summary.gameObject.activeInHierarchy && result.Statistics == null &&
                    summary.Find("Team Totals Only").gameObject.activeInHierarchy &&
                    !summary.Find("Show Game MVP").gameObject.activeSelf &&
                    !summary.Find("MOBA Scoreboard/Common").gameObject.activeInHierarchy,
                    "A totals-only match must settle once and show its summary without any player rows.");
                summary.Find("Close MOBA Result").GetComponent<Button>().onClick.Invoke();
                Require(!summary.gameObject.activeInHierarchy && Bound<Button>(home, "continueButton").IsInteractable() &&
                    !home.TryShowMatchDay(date, _ => false), "Closing the result must restore Continue and keep the fixture settled.");

                var checkpoint = typeof(LegacyOpeningLeague).GetMethod("CaptureCheckpoint", flags)
                    .Invoke(league, new object[] { date });
                string oldJson = JsonUtility.ToJson(checkpoint)
                    .Replace(",\"playerStats\":[]", string.Empty)
                    .Replace(",\"opponentStats\":[]", string.Empty);
                Require(!oldJson.Contains("\"playerStats\"") && !oldJson.Contains("\"opponentStats\""),
                    "The compatibility probe must restore a checkpoint from before player statistics were saved.");
                var oldCheckpoint = JsonUtility.FromJson(oldJson, checkpoint.GetType());
                var (oldLeague, _) = ((LegacyOpeningLeague, DateTime))checkpoint.GetType().GetMethod("Restore", flags)
                    .Invoke(oldCheckpoint, null);
                var oldFixture = (LegacyOpeningLeague.PlayerFixture)typeof(LegacyOpeningLeague)
                    .GetMethod("GetScheduledPlayerFixture", flags).Invoke(oldLeague, new object[] { date });
                var savedResult = oldLeague.GetMobaResult(oldFixture);
                home.Show(oldLeague);
                Require(savedResult != null && savedResult.Statistics == null && home.ShowMobaResult(savedResult) &&
                    summary.Find("Team Totals Only").gameObject.activeInHierarchy &&
                    !summary.Find("Show Game MVP").gameObject.activeSelf &&
                    !summary.Find("MOBA Scoreboard/Common").gameObject.activeInHierarchy &&
                    LegacyMobaNativeClubValidation.DisplayedScore(summary) == "1 : 0",
                    "A restored old-format match must still show its saved final score and team totals.");
            }
            finally
            {
                home.gameObject.SetActive(false);
                Object.Destroy(home.gameObject);
            }
            foreach (var probe in new[] { LegacyMobaNativeClubValidation.Run(), LegacyMobaSpectatorValidation.Run() })
            {
                try
                {
                    while (probe.MoveNext())
                        yield return probe.Current;
                }
                finally
                {
                    (probe as IDisposable)?.Dispose();
                }
            }
        }

        private static IEnumerator WithNestedFailure()
        {
            yield return FailAfterFrame();
        }

        private static IEnumerator FailAfterFrame()
        {
            yield return null;
            throw new InvalidOperationException("Editor match runner probe.");
        }

        private static IEnumerator WaitForCancellation(Action cleaned)
        {
            try
            {
                for (;;)
                    yield return null;
            }
            finally
            {
                cleaned();
            }
        }

        private static IEnumerator CompleteAfterFrame(Action<LegacyOpeningMobaMatchRunResult> complete)
        {
            yield return null;
            complete(CreateProbeResult());
        }

        private static LegacyOpeningMobaMatchRunResult CreateProbeResult()
        {
            var clock = new LegacyMobaMatchClock(false);
            clock.BeginTick(false, true, 2, 1);
            return new LegacyOpeningMobaMatchRunResult(clock, new LegacyOpeningMobaResult.TeamTotals(2, 1, 0),
                new LegacyOpeningMobaResult.TeamTotals(1, 0, 0));
        }

        private static void RequireLocked(Action action)
        {
            try
            {
                action();
            }
            catch (InvalidOperationException)
            {
                return;
            }
            Require(false, "A running match must lock both starter positions and completed picks.");
        }

        private static T Bound<T>(Object owner, string property) where T : Object =>
            (T)new SerializedObject(owner).FindProperty(property).objectReferenceValue;

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
