using System;
using System.Collections.Generic;

namespace ESportsClub.Simulation
{
    internal sealed class LegacyFpsKnifeRound
    {
        internal readonly struct Kill
        {
            internal readonly int Side, KillerSlot, DeadSlot;
            internal readonly float DelayAfter;

            internal Kill(int side, int killerSlot, int deadSlot, float delayAfter) =>
                (Side, KillerSlot, DeadSlot, DelayAfter) = (side, killerSlot, deadSlot, delayAfter);
        }

        internal float FirstStrikeDelay { get; }
        internal IReadOnlyList<Kill> Kills { get; }
        internal int WinnerSide { get; }
        internal bool FirstOnDefense { get; }

        internal LegacyFpsKnifeRound(int seed) : this(LegacyFpsMatchSimulation.CreateRandom(seed, LegacyFpsMatchSimulation.CurrentRules))
        {
        }

        // CSUIDagger uses the same System.Random as the playable match.
        internal LegacyFpsKnifeRound(Random random)
        {
            var alive = new[] { new List<int> { 0, 1, 2, 3, 4 }, new List<int> { 0, 1, 2, 3, 4 } };
            var kills = new List<Kill>(9);
            FirstStrikeDelay = .1f + (float)random.NextDouble() * (.5f - .1f);
            while (alive[0].Count > 0 && alive[1].Count > 0)
            {
                int side = random.Next() % 2;
                int killer = random.Next() % alive[side].Count;
                int dead = random.Next() % alive[1 - side].Count;
                kills.Add(new Kill(side, alive[side][killer], alive[1 - side][dead], (float)random.NextDouble() * .5f));
                alive[1 - side].RemoveAt(dead);
            }
            WinnerSide = alive[0].Count > 0 ? 0 : 1;
            // The prefab selects CT by default. If the other team won, its original AI rolls CT or T.
            FirstOnDefense = WinnerSide == 0 || random.Next() % 2 == 1;
            Kills = kills.AsReadOnly();
        }
    }
}
