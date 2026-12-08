using System;
using System.Collections;
using System.Collections.Generic;
using ESportsClub.Simulation;

namespace ESportsClub.Club
{
    /// <summary>Runs on Unity's main thread and reports one finished result before the returned iterator ends.</summary>
    public delegate IEnumerator LegacyOpeningMobaMatchRunner(LegacyOpeningMobaMatchInput input,
        Action<LegacyOpeningMobaMatchRunResult> complete);

    public readonly struct LegacyOpeningMobaMatchRunResult
    {
        public readonly LegacyMobaMatchClock Clock;
        public readonly LegacyOpeningMobaResult.TeamTotals Player, Opponent;
        public readonly LegacyOpeningMobaResult.Scorecard Statistics;

        public LegacyOpeningMobaMatchRunResult(LegacyMobaMatchClock clock, LegacyOpeningMobaResult.TeamTotals player,
            LegacyOpeningMobaResult.TeamTotals opponent, LegacyOpeningMobaResult.Scorecard statistics = null) =>
            (Clock, Player, Opponent, Statistics) = (clock, player, opponent, statistics);
    }

    internal sealed class LegacyOpeningMobaMatchRun : IDisposable
    {
        private readonly Stack<IEnumerator> steps = new();
        private bool closed, stepping;
        internal readonly LegacyOpeningMobaDraft Draft;

        internal LegacyOpeningMobaMatchRun(LegacyOpeningMobaDraft draft) => Draft = draft;

        internal LegacyOpeningMobaMatchRunResult? Result { get; private set; }
        internal Exception Error { get; private set; }

        internal IEnumerator Execute(LegacyOpeningMobaMatchRunner runner, LegacyOpeningMobaMatchInput input)
        {
            if (closed)
                yield break;
            stepping = true;
            try
            {
                var sequence = runner(input, Complete);
                if (sequence != null)
                    steps.Push(sequence);
            }
            catch (Exception error)
            {
                Error = error;
            }
            finally
            {
                stepping = false;
            }

            // Drive nested iterators here so their failures can restore the draft.
            while (!closed && Error == null && steps.Count > 0)
            {
                object wait = null;
                bool more = false;
                stepping = true;
                try
                {
                    var current = steps.Peek();
                    more = current.MoveNext();
                    if (more)
                        wait = current.Current;
                    else
                        (steps.Pop() as IDisposable)?.Dispose();
                }
                catch (Exception error)
                {
                    Error = error;
                }
                finally
                {
                    stepping = false;
                }

                if (closed || Error != null || !more)
                    continue;
                if (wait is IEnumerator child)
                    steps.Push(child);
                else
                    yield return wait;
            }
            Dispose();
        }

        private void Complete(LegacyOpeningMobaMatchRunResult result)
        {
            if (closed)
                return;
            if (Result.HasValue)
                Error = new InvalidOperationException("The match runner returned more than one result.");
            else
                Result = result;
        }

        public void Dispose()
        {
            closed = true;
            if (stepping)
                return;
            while (steps.Count > 0)
            {
                try
                {
                    (steps.Pop() as IDisposable)?.Dispose();
                }
                catch (Exception error)
                {
                    Error ??= error;
                }
            }
        }
    }
}
