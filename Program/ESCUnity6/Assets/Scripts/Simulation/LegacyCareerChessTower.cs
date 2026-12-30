using System.Collections.Generic;
using UnityEngine;

namespace ESportsClub.Simulation
{
    public sealed partial class LegacyCareerChessBoard
    {
        private const float TowerRange = 2.5f;
        private const float TowerSpeed = 100;
        private const float TowerPower = 100;
        private Actor towerTarget;
        private float towerAction = MaximumAction;

        // Preview the next target check without committing a lock during a reversible move.
        public int TowerTargetIndex => NextTowerTarget() is Actor target ? actors.IndexOf(target) : -1;
        public float TowerActionValue => Mathf.Min(towerAction, MaximumAction);

        private Actor NextTowerTarget()
        {
            if (!CanFight || IsComplete || !terrain.TowerOrigin.HasValue)
                return null;
            if (towerTarget != null && towerTarget.IsAlive && InTowerRange(towerTarget.Location))
                return towerTarget;

            Vector2Int tower = terrain.TowerOrigin.Value;
            Vector2 center = (Vector2)tower + Vector2.one * 0.5f;
            Actor candidate = null;
            float limit = TowerRange * TowerRange;
            foreach (Actor actor in actors)
            {
                if (!actor.IsAlive || actor.Side != input.AttackingSide)
                    continue;
                float distance = ((Vector2)actor.Location - center).sqrMagnitude;
                if (distance > limit || (candidate != null && distance == limit))
                    continue;
                limit = distance;
                candidate = actor;
            }
            return candidate;
        }

        private void UpdateTower(float deltaSeconds)
        {
            if (!CanFight || !terrain.TowerOrigin.HasValue)
                return;
            Vector2Int tower = terrain.TowerOrigin.Value;
            towerTarget = NextTowerTarget();

            if (towerAction < MaximumAction)
            {
                towerAction += deltaSeconds * TowerSpeed;
                return;
            }
            if (towerTarget == null)
                return;

            // Original tower firing suspends the queue during its animation. Only the damage and ready gauge survive it.
            towerAction = 0;
            actionChanges.Clear();
            float defense = input.RoleAttributes ? RoleAbility(towerTarget, 3) : Mathf.Max(0,
                TalentAdjustedAbility(towerTarget, 3, towerTarget.BaseAbility(3, towerTarget.Level)) + LinkBonus(towerTarget, 3));
            float incoming = TowerPower * (100 / (100 + defense));
            float damage = DamageAfterTalentShields(towerTarget, incoming, false);
            bool killed = ApplyDamage(null, towerTarget, damage);
            LastAttack = new LegacyCareerChessAttack(1 - input.AttackingSide, -1, tower, towerTarget.Side,
                towerTarget.Participant.Position, towerTarget.Location, 0, damage, killed, incoming, false);
            CheckForOutcome();
        }

        public bool InTowerRange(Vector2Int cell)
        {
            if (!terrain.TowerOrigin.HasValue)
                return false;
            Vector2 center = (Vector2)terrain.TowerOrigin.Value + Vector2.one * 0.5f;
            return ((Vector2)cell - center).sqrMagnitude <= TowerRange * TowerRange;
        }

        public bool InDefenderZone(Vector2Int cell) => input.Kind != LegacyCareerChessEventKind.Teamfight &&
            (input.AttackingSide == 1 ? cell.x < 2 : cell.x >= terrain.Width - 2);

        // Danger applies to attackers. Tower centres are half-integers, so the
        // first row excluded by the old upper bound is already outside the circle.
        public bool InDanger(Vector2Int cell) => InDefenderZone(cell) || InTowerRange(cell);

        // During combat offer only a full exit from range. Clearing uses the multi-turn route below.
        public Vector2Int? GetTowerExitMove()
        {
            if (activeIndex < 0 || ClearingDanger || TowerTargetIndex != activeIndex)
                return null;
            Actor actor = actors[activeIndex];
            if (!actor.Participant.IsManual || actor.MoveRemaining <= 0)
                return null;
            Vector2Int? best = null;
            int shortest = int.MaxValue;
            foreach (var cell in GetLegalMoves())
            {
                if (InTowerRange(cell))
                    continue;
                int length = GetMovePathInternal(cell).Length;
                // Prefer leaving both danger zones, then minimize steps within the same zone.
                if (best.HasValue && InDefenderZone(cell) != InDefenderZone(best.Value))
                {
                    if (InDefenderZone(cell))
                        continue;
                }
                else if (length >= shortest)
                    continue;
                best = cell;
                shortest = length;
            }
            return best;
        }

        public bool ClearingDanger => CanFight && !IsComplete && input.Kind != LegacyCareerChessEventKind.Teamfight &&
            !HasSurvivors(1 - input.AttackingSide) && HasSurvivors(input.AttackingSide);

        // Suggest just one ordinary move. A survivor may need several turns and
        // cannot stop on an ally even when the route passes through that ally.
        public Vector2Int? GetExitMove()
        {
            if (!ClearingDanger || activeIndex < 0)
                return null;
            Actor actor = actors[activeIndex];
            if (!actor.Participant.IsManual || actor.MoveRemaining <= 0 || !InDanger(actor.Location))
                return null;
            // Work backwards from every empty exit. The shortest route can cross
            // an ally on the last step of this turn, so rank actual legal stops.
            var distance = new Dictionary<Vector2Int, int>();
            var queue = new Queue<Vector2Int>();
            for (int x = 0; x < terrain.Width; x++)
                for (int y = 0; y < terrain.Height; y++)
                {
                    var cell = new Vector2Int(x, y);
                    if (!terrain.CanEnter(cell) || InDanger(cell) || Occupant(cell) != null)
                        continue;
                    distance[cell] = 0;
                    queue.Enqueue(cell);
                }
            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();
                foreach (var step in Steps)
                {
                    var next = cell + step;
                    if (!terrain.CanEnter(next) || distance.ContainsKey(next))
                        continue;
                    distance[next] = distance[cell] + 1;
                    queue.Enqueue(next);
                }
            }

            if (!distance.TryGetValue(actor.Location, out int start))
                return null;
            Vector2Int? best = null;
            int bestRemaining = start, bestLength = int.MaxValue;
            foreach (var cell in GetLegalMoves())
            {
                if (!distance.TryGetValue(cell, out int remaining) || remaining >= start || remaining > bestRemaining)
                    continue;
                int length = GetMovePathInternal(cell).Length;
                if (best.HasValue && remaining == bestRemaining)
                {
                    bool exposed = InTowerRange(cell);
                    if (exposed == InTowerRange(best.Value) ? length >= bestLength : exposed)
                        continue;
                }
                best = cell;
                bestRemaining = remaining;
                bestLength = length;
            }
            return best;
        }
    }
}
