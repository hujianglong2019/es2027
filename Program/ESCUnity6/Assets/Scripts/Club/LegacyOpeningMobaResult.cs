using System;
using ESportsClub.Simulation;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningMobaResult
    {
        public readonly struct TeamTotals
        {
            public readonly int Kills, Towers, Dragons;

            public TeamTotals(int kills, int towers, int dragons)
            {
                if (kills < 0)
                    throw new ArgumentOutOfRangeException(nameof(kills));
                if (towers < 0)
                    throw new ArgumentOutOfRangeException(nameof(towers));
                if (dragons < 0)
                    throw new ArgumentOutOfRangeException(nameof(dragons));
                (Kills, Towers, Dragons) = (kills, towers, dragons);
            }
        }

        public LegacyOpeningLeague.PlayerFixture Fixture { get; }
        public int Seed { get; }
        public int WinnerSide { get; }
        public int WinnerTeamId => WinnerSide == 0 ? Fixture.Team1Id : Fixture.Team2Id;
        public int FinishedTick { get; }
        public LegacyMobaMatchClock.EndReason Reason { get; }
        public TeamTotals Player { get; }
        public TeamTotals Opponent { get; }

        internal LegacyOpeningMobaResult(LegacyOpeningLeague.PlayerFixture fixture, int seed, int winnerSide,
            int finishedTick, LegacyMobaMatchClock.EndReason reason, TeamTotals player, TeamTotals opponent)
        {
            if (fixture.BestOf != 1 || winnerSide is < 0 or > 1 ||
                finishedTick <= LegacyMobaMatchClock.StartingTick ||
                reason is not (LegacyMobaMatchClock.EndReason.NexusDestroyed or LegacyMobaMatchClock.EndReason.TimeLimit))
                throw new ArgumentException("The opening result is not a completed BO1 match.");
            if (reason == LegacyMobaMatchClock.EndReason.TimeLimit && winnerSide != (player.Kills >= opponent.Kills ? 0 : 1))
                throw new ArgumentException("The result at the time limit does not match the final kills.");

            (Fixture, Seed, WinnerSide, FinishedTick, Reason, Player, Opponent) =
                (fixture, seed, winnerSide, finishedTick, reason, player, opponent);
        }
    }
}
