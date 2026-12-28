using System;
using System.Collections;
using System.Collections.Generic;
using ESportsClub.Club;
using UnityEngine;
using Totals = ESportsClub.Club.LegacyOpeningMobaResult.TeamTotals;

namespace ESportsClub.Simulation
{
    public static class LegacyMobaNativeRunner
    {
        private const int TicksPerFrame = 12;

        public static IEnumerator Run(LegacyOpeningMobaMatchInput input, Action<LegacyOpeningMobaMatchRunResult> complete) =>
            Run(input, complete, null);

        public static IEnumerator Run(LegacyOpeningMobaMatchInput input, Action<LegacyOpeningMobaMatchRunResult> complete,
            Action<LegacyMobaMatchClock, Totals, Totals> progress) => RunCore(input, complete, progress, null, null);

        internal static IEnumerator Watch(LegacyOpeningMobaMatchInput input, Action<LegacyOpeningMobaMatchRunResult> complete,
            LegacyMobaPlayback playback, Action<LegacyMobaLiveFrame> observe,
            LegacyOpeningMobaReplay.Order[] orders, int resumeTick, Action<IReadOnlyList<LegacyMobaLiveFrame>> restored) =>
            RunCore(input, complete, null, playback, observe, orders, resumeTick, restored);

        private static IEnumerator RunCore(LegacyOpeningMobaMatchInput input, Action<LegacyOpeningMobaMatchRunResult> complete,
            Action<LegacyMobaMatchClock, Totals, Totals> progress, LegacyMobaPlayback playback, Action<LegacyMobaLiveFrame> observe,
            LegacyOpeningMobaReplay.Order[] orders = null, int resumeTick = 0, Action<IReadOnlyList<LegacyMobaLiveFrame>> restored = null)
        {
            if (input == null)
                throw new ArgumentNullException(nameof(input));
            if (complete == null)
                throw new ArgumentNullException(nameof(complete));

            var runtime = new LegacyMobaNativeRuntime(input);
            var match = runtime.Match;
            var timeline = observe != null ? new LegacyMobaSpectatorTimeline(runtime) : null;
            var player = runtime.GetTotals(0);
            var opponent = runtime.GetTotals(1);
            progress?.Invoke(match.Clock, player, opponent);
            if (resumeTick != 0)
            {
                bool review = playback.ReviewingBattle;
                playback.ReviewingBattle = false;
                var decisions = playback.Recording?.CaptureDecisions() ?? Array.Empty<LegacyOpeningMobaReplay.Decision>();
                int nextDecision = 0;
                // Apply each dialog after its displayed tick, including a dialog at the pause point.
                var history = new List<LegacyMobaLiveFrame> { new(runtime, player, opponent, timeline.Capture()) };
                LegacyOpeningMobaTactics.LiveChange change = null;
                for (int i = 0; i <= orders.Length; i++)
                {
                    int target = i == orders.Length ? resumeTick : orders[i].tick;
                    while (match.Clock.TickCount < target)
                    {
                        if (!runtime.AdvanceRecorded(decisions, ref nextDecision) || match.Clock.Result.HasValue)
                            throw new InvalidOperationException("The saved position is beyond the end of this game.");
                        timeline.RecordMinute();
                        history.Add(new LegacyMobaLiveFrame(runtime, runtime.GetTotals(0), runtime.GetTotals(1),
                            timeline.Capture(), change));
                        change = null;
                        if (history.Count % 24 == 0)
                            yield return null;
                    }
                    if (i == orders.Length)
                        break;
                    var order = orders[i];
                    if (!playback.TryOpenTactics(match.Clock.GameSeconds))
                        throw new InvalidOperationException("Saved tactics overlap the previous cooldown.");
                    playback.CloseTactics(order.instructions, new LegacyOpeningMobaTactics.LanePlan(order.customLanes, order.laneMask));
                    change = playback.LastChange;
                    playback.ConsumeTacticsRefresh();
                    runtime.ApplyLiveTactics(playback.Instructions, playback.CustomLanes);
                }
                if (nextDecision != decisions.Length)
                    throw new InvalidOperationException("Unconsumed live battle orders.");
                if (playback.PausedBattleHit > (history[^1].Battle?.Hits.Count ?? 0))
                    throw new InvalidOperationException("The paused hit is outside the recorded encounter.");
                if (playback.PinnedBattleEffect != LegacyOpeningSave.BattleEffect.None &&
                    history[^1].Battle?.HasEffect(playback.PinnedBattlePlayer - 1, playback.PinnedBattleEffect,
                        playback.PausedBattleHit) != true)
                    throw new InvalidOperationException("The pinned effect is absent from the recorded strike.");
                if (playback.PendingBattle.tick == 0)
                    playback.TogglePause();
                playback.ReviewingBattle = review;
                restored(history);
                history.Clear();
            }
            else
                observe?.Invoke(new LegacyMobaLiveFrame(runtime, player, opponent, timeline?.Capture()));
            bool reopenBattle = playback != null && playback.PendingBattle.tick != 0;
            if (!reopenBattle)
                yield return null;

            while (!match.Clock.Result.HasValue)
            {
                playback?.AdvanceFinishTransition();
                float elapsed = 0f;
                while (!reopenBattle && playback is { FastForward: false } && (playback.Paused || elapsed < playback.SecondsPerTick))
                {
                    yield return null;
                    playback.AdvanceFinishTransition();
                    if (!playback.Paused)
                        elapsed += Time.unscaledDeltaTime;
                }

                if (playback?.ConsumeTacticsRefresh() == true)
                    runtime.ApplyLiveTactics(playback.Instructions, playback.CustomLanes);
                int ticksToAdvance = playback is { FastForward: false } ? 1 : TicksPerFrame;
                runtime.AskForBattle = playback is { ManualBattles: true, FastForward: false };
                for (int tick = 0; tick < ticksToAdvance; tick++)
                {
                    bool advanced = match.AdvanceTick();
                    if (reopenBattle && runtime.PendingBattle == null)
                        throw new InvalidOperationException("The saved battle was not ready at this tick.");
                    reopenBattle = false;
                    if (!advanced)
                        break;
                    if (runtime.PendingBattle is { } battle)
                    {
                        playback.RequestBattle(battle);
                        while (playback.BattleIndex < 0)
                            yield return null;
                        runtime.SelectBattle(playback.BattleIndex);
                        playback.Recording.RecordDecision(runtime.LastDecision);
                    }
                    timeline?.RecordMinute();
                }

                player = runtime.GetTotals(0);
                opponent = runtime.GetTotals(1);
                progress?.Invoke(match.Clock, player, opponent);
                if (playback is { FastForward: false })
                    observe?.Invoke(new LegacyMobaLiveFrame(runtime, player, opponent, timeline?.Capture()));
                if (playback is { BattleOpen: true })
                    playback.CompleteBattle();
                if (match.Clock.Result.HasValue)
                {
                    if (playback is { FinishTransitionOpen: true })
                    {
                        while (playback.FinishTransitionElapsed < 1.5)
                            yield return null;
                        playback.SettleFinishTransition();
                        yield return null;
                    }
                    complete(new LegacyOpeningMobaMatchRunResult(match.Clock, player, opponent, runtime.CaptureScorecard()));
                    yield break;
                }

                yield return null;
            }
        }
    }
}
