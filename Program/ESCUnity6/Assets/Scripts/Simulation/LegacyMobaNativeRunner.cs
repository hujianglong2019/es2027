using System;
using System.Collections;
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
            LegacyMobaPlayback playback, Action<LegacyMobaLiveFrame> observe) => RunCore(input, complete, null, playback, observe);

        private static IEnumerator RunCore(LegacyOpeningMobaMatchInput input, Action<LegacyOpeningMobaMatchRunResult> complete,
            Action<LegacyMobaMatchClock, Totals, Totals> progress, LegacyMobaPlayback playback, Action<LegacyMobaLiveFrame> observe)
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
            observe?.Invoke(new LegacyMobaLiveFrame(runtime, player, opponent, timeline?.Capture()));
            yield return null;

            while (!match.Clock.Result.HasValue)
            {
                playback?.AdvanceFinishTransition();
                float elapsed = 0f;
                while (playback is { FastForward: false } && (playback.Paused || elapsed < playback.SecondsPerTick))
                {
                    yield return null;
                    playback.AdvanceFinishTransition();
                    if (!playback.Paused)
                        elapsed += Time.unscaledDeltaTime;
                }

                if (playback?.ConsumeTacticsRefresh() == true)
                {
                    playback.Recording?.RecordOrders(match.Clock.TickCount, playback);
                    runtime.ApplyLiveTactics(playback.Instructions, playback.CustomLanes);
                }
                int ticksToAdvance = playback is { FastForward: false } ? 1 : TicksPerFrame;
                for (int tick = 0; tick < ticksToAdvance; tick++)
                {
                    if (!match.AdvanceTick())
                        break;
                    timeline?.RecordMinute();
                }

                player = runtime.GetTotals(0);
                opponent = runtime.GetTotals(1);
                progress?.Invoke(match.Clock, player, opponent);
                if (playback is { FastForward: false })
                    observe?.Invoke(new LegacyMobaLiveFrame(runtime, player, opponent, timeline?.Capture()));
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
