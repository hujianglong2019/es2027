using System;
using UnityEngine;

namespace ESportsClub.Simulation
{
    public sealed class LegacyMobaHeroTravel
    {
        private readonly LegacyMobaNavigation navigation;
        private readonly int side;
        private readonly Vector2Int fountain;
        private int recallTicks;

        public LegacyMobaHeroTravel(LegacyMobaNavigation navigation, int side, Vector2Int fountain)
        {
            this.navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
            if ((uint)side >= 2)
                throw new ArgumentOutOfRangeException(nameof(side));
            this.side = side;
            this.fountain = fountain;
            Position = Target = NextPosition = fountain;
        }

        public Vector2Int Position { get; private set; }
        public Vector2Int Target { get; set; }
        public Vector2Int NextPosition { get; private set; }
        public bool MovementEnabled { get; set; } = true;
        public bool RecallRequested { get; set; }
        public bool AtTarget => Position == Target;

        public void AdvanceMovement(bool isDead, Action restoreAtFountain, Func<Vector2Int, bool> enemyWithinTwo)
        {
            if (isDead || !MovementEnabled)
                return;

            if (Position == fountain)
                restoreAtFountain();
            Position = NextPosition;
            if (AtTarget)
                return;

            var direct = navigation.FindPath(side, Position, Target);
            var afterRecall = navigation.FindPath(side, fountain, Target);
            int directTicks = direct?.Count ?? int.MaxValue;
            int recallRouteTicks = afterRecall != null && !enemyWithinTwo(Position) ? afterRecall.Count + 1 : int.MaxValue;
            if (recallRouteTicks < directTicks || direct == null)
            {
                RecallRequested = true;
                return;
            }

            NextPosition = direct.Count <= 2 ? Target : direct[direct.Count - 2];
        }

        public void BeginRecall(Action notify = null)
        {
            recallTicks = 2;
            notify?.Invoke();
            MovementEnabled = false;
        }

        public bool AdvanceRecall(Action onRecalled)
        {
            bool finished = recallTicks <= 0;
            if (finished)
            {
                onRecalled();
                MovementEnabled = true;
            }
            recallTicks--;
            return finished;
        }

        public bool SeekSafeRecall()
        {
            if (Target == fountain && LegacyMobaBattlefield.GridDistance(Position, fountain) <= 2)
                return true;

            Target = fountain;
            RecallRequested = true;
            return false;
        }

        // The original flash moves one grid step toward the fountain.
        public bool EscapeFlash()
        {
            var path = navigation.FindPath(side, Position, fountain);
            if (path == null)
                return false;

            Position = NextPosition = Target = path.Count <= 2 ? fountain : path[path.Count - 2];
            return true;
        }

        public void ReturnToFountain()
        {
            Position = NextPosition = Target = fountain;
            RecallRequested = false;
        }
    }
}
