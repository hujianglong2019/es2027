using System;
using System.Collections.Generic;
using UnityEngine;

namespace ESportsClub.Simulation
{
    // The map fight only tracks engagement. Scripted event rounds are managed separately.
    public sealed class LegacyMobaTeamFight
    {
        private readonly List<LegacyMobaFighter>[] sides = { new(), new() };
        private readonly IReadOnlyList<LegacyMobaFighter>[] rosters;

        public LegacyMobaTeamFight(IReadOnlyList<LegacyMobaFighter> first, IReadOnlyList<LegacyMobaFighter> second,
            Vector2Int position, int gameSeconds)
        {
            Position = position;
            GameSeconds = gameSeconds;
            rosters = new IReadOnlyList<LegacyMobaFighter>[] { sides[0].AsReadOnly(), sides[1].AsReadOnly() };
            if (first == null || second == null || first.Count == 0 || second.Count == 0)
                throw new ArgumentException("A map fight requires players on both sides.");
            int firstSide = first[0].Side;
            foreach (var fighter in first)
                AddInitial(fighter, firstSide);
            foreach (var fighter in second)
                AddInitial(fighter, 1 - firstSide);
            foreach (var fighter in first)
                fighter.SetAmbientFight(this);
            foreach (var fighter in second)
                fighter.SetAmbientFight(this);
        }

        public Vector2Int Position { get; }
        public int GameSeconds { get; }
        public bool HasEnded { get; private set; }
        public bool IsTeamFight => sides[0].Count > 1 && sides[1].Count > 1;

        public IReadOnlyList<LegacyMobaFighter> GetPlayers(int side) => rosters[side];

        public void Join(LegacyMobaFighter fighter)
        {
            if (HasEnded)
                throw new InvalidOperationException("The map fight has ended.");
            var roster = sides[fighter.Side];
            if (!roster.Contains(fighter))
                roster.Add(fighter);
            fighter.SetAmbientFight(this);
        }

        public bool Tick()
        {
            if (HasEnded || (StillEngaged(sides[0]) && StillEngaged(sides[1])))
                return false;

            HasEnded = true;
            foreach (var side in sides)
                foreach (var fighter in side)
                    if (fighter.AmbientFight == this)
                        fighter.LeaveAmbientFight();
            return true;
        }

        private void AddInitial(LegacyMobaFighter fighter, int side)
        {
            if (fighter.Side != side || sides[side].Contains(fighter))
                throw new ArgumentException("Map-fight rosters must contain unique fighters from the correct side.");
            sides[side].Add(fighter);
        }

        private bool StillEngaged(List<LegacyMobaFighter> fighters)
        {
            bool inCombat = false;
            bool occupiesFightTile = false;
            foreach (var fighter in fighters)
            {
                // The original checks occupancy and live combat independently.
                inCombat |= fighter.AmbientFight == this && !fighter.IsDead;
                occupiesFightTile |= fighter.Position == Position;
            }

            return inCombat && occupiesFightTile;
        }
    }
}
