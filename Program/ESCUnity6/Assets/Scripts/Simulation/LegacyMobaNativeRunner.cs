using System;
using System.Collections;
using ESportsClub.Club;
using Totals = ESportsClub.Club.LegacyOpeningMobaResult.TeamTotals;

namespace ESportsClub.Simulation
{
    public static class LegacyMobaNativeRunner
    {
        private const int TicksPerFrame = 12;

        public static IEnumerator Run(LegacyOpeningMobaMatchInput input, Action<LegacyOpeningMobaMatchRunResult> complete) =>
            Run(input, complete, null);

        public static IEnumerator Run(LegacyOpeningMobaMatchInput input, Action<LegacyOpeningMobaMatchRunResult> complete,
            Action<LegacyMobaMatchClock, Totals, Totals> progress)
        {
            if (input == null)
                throw new ArgumentNullException(nameof(input));
            if (complete == null)
                throw new ArgumentNullException(nameof(complete));

            var runtime = new LegacyMobaNativeRuntime(input);
            var match = runtime.Match;
            progress?.Invoke(match.Clock, runtime.GetTotals(0), runtime.GetTotals(1));
            yield return null;

            while (!match.Clock.Result.HasValue)
            {
                for (int tick = 0; tick < TicksPerFrame; tick++)
                    if (!match.AdvanceTick())
                        break;

                var player = runtime.GetTotals(0);
                var opponent = runtime.GetTotals(1);
                progress?.Invoke(match.Clock, player, opponent);
                if (match.Clock.Result.HasValue)
                {
                    complete(new LegacyOpeningMobaMatchRunResult(match.Clock, player, opponent, runtime.CaptureScorecard()));
                    yield break;
                }

                yield return null;
            }
        }
    }
}
