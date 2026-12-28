namespace ESportsClub.Simulation
{
    public sealed class LegacyMobaMatchClock
    {
        public const int StartingTick = 20;
        public const int SecondsPerTick = 3;
        internal const int FastSimulationLimitSeconds = 3600;
        private const int PacedSimulationLimitSeconds = 7200;

        public enum EndReason { NexusDestroyed, TimeLimit, OriginalRecord }

        public readonly struct Finish
        {
            public readonly int WinnerSide;
            public readonly EndReason Reason;

            internal Finish(int winnerSide, EndReason reason) =>
                (WinnerSide, Reason) = (winnerSide, reason);
        }

        private readonly int limitTick;

        public LegacyMobaMatchClock(bool usesDelaysBetweenTicks)
        {
            int limitSeconds = usesDelaysBetweenTicks ? PacedSimulationLimitSeconds : FastSimulationLimitSeconds;
            limitTick = limitSeconds / SecondsPerTick;
        }

        public int TickCount { get; private set; } = StartingTick;
        public int GameSeconds => TickCount * SecondsPerTick;
        public Finish? Result { get; private set; }

        // Pass the state left by the preceding tick. A terminal frame has no map, team or player updates.
        public bool BeginTick(bool side0NexusDestroyed, bool side1NexusDestroyed, int side0Kills, int side1Kills)
        {
            if (Result.HasValue)
                return false;

            TickCount++;
            if (TickCount == limitTick)
                Result = new Finish(side0Kills >= side1Kills ? 0 : 1, EndReason.TimeLimit);
            else if (side0NexusDestroyed)
                Result = new Finish(1, EndReason.NexusDestroyed);
            else if (side1NexusDestroyed)
                Result = new Finish(0, EndReason.NexusDestroyed);

            return !Result.HasValue;
        }
    }
}
