using System;
using UnityEngine;

namespace ESportsClub.Simulation
{
    public sealed partial class LegacyCareerChessBoard
    {
        internal bool QuickPass => input.QuickPass;

        // Bound work per frame without changing the clock step, turn order or match RNG.
        internal void AdvanceQuickPass()
        {
            if (!QuickPass || !CanFight || IsComplete)
                return;
            for (int step = 0; step < 12 && !IsComplete; step++)
            {
                if (activeIndex < 0)
                    Advance(ActionClockStepSeconds);
                if (activeIndex >= 0 && !IsComplete && !TryAutoTurn())
                    break;
            }
        }

        // The shared attack branch, including the first equipped talent and original spirit reserve.
        public bool TryAutoTurn()
        {
            if (!CanFight || activeIndex < 0 || IsComplete)
                return false;
            Actor actor = actors[activeIndex];
            if (actor.Participant.IsManual)
                return false;
            TrackCommand(CommandKind.Automatic);
            bool wasSimulating = simulatingCommand;
            simulatingCommand = true;
            try
            {
                return originalDuties ? TakeDutyTurn(actor) : CompleteAutomaticTurn(actor);
            }
            finally
            {
                simulatingCommand = wasSimulating;
            }
        }

        // Retain the earlier placement and actions when replaying ladder encounters saved under rules 0–4.
        private bool CompleteAutomaticTurn(Actor actor)
        {
            if (TryAutoOffense(actor))
                return true;
            if (!HasSurvivors(1 - actor.Side))
            {
                MoveAutoAway(actor);
                return IsComplete || EndTurn();
            }

            Vector2Int? destination = null;
            float priority = float.MaxValue;
            foreach (Vector2Int cell in GetLegalMoves())
            {
                Actor nearby = FindAutoTalentTarget(actor, cell) ?? FindAutoTarget(actor, cell);
                if (nearby == null || nearby.Health >= priority)
                    continue;
                priority = nearby.Health;
                destination = cell;
            }

            if (destination.HasValue)
            {
                TryMove(destination.Value);
                if (TryAutoOffense(actor))
                    return true;
            }
            else
                MoveAutoToward(actor);
            return EndTurn();
        }

        private bool TryAutoOffense(Actor actor)
        {
            Actor talentTarget = FindAutoTalentTarget(actor, actor.Location);
            if (talentTarget != null)
                return TryUseTalent(talentTarget.Location);
            Actor attackTarget = FindAutoTarget(actor, actor.Location);
            return attackTarget != null && TryAttack(attackTarget.Location);
        }

        private Actor FindAutoTarget(Actor attacker, Vector2Int origin)
        {
            Actor result = null;
            foreach (Actor enemy in actors)
            {
                if (enemy.Side == attacker.Side || !CanTarget(attacker, enemy, origin))
                    continue;
                if (result == null || enemy.Health < result.Health
                    || (enemy.Health == result.Health && IsBack(result) && !IsBack(enemy)))
                    result = enemy;
            }
            return result;
        }

        private static bool IsBack(Actor actor)
        {
            var duties = actor.Participant.DutyValues;
            for (int index = 1; index < duties.Count; index++)
                if (index != 2 && duties[index] > duties[2])
                    return false;
            return true;
        }

        // Follow an actual legal original path toward the weakest available enemy's attack range.
        private void MoveAutoToward(Actor actor)
        {
            Vector2Int[] bestPath = Array.Empty<Vector2Int>();
            float priority = float.MaxValue;
            bool usesTalent = TryTalent(actor.Participant.TalentId, out var talent) && HasTalentBudget(actor, talent);
            foreach (Actor enemy in actors)
            {
                if (!enemy.IsAlive || enemy.Side == actor.Side || enemy.Health > priority)
                    continue;
                Vector2Int[] route = FindAutoRoute(actor, cell => CanTarget(actor, enemy, cell) ||
                    usesTalent && CanTalentTarget(actor, enemy, cell, talent));
                if (route.Length == 0 || (enemy.Health == priority && route.Length >= bestPath.Length))
                    continue;
                priority = enemy.Health;
                bestPath = route;
            }
            FollowAutoRoute(actor, bestPath);
        }

        private void MoveAutoAway(Actor actor)
        {
            if (input.Kind != LegacyCareerChessEventKind.Teamfight && actor.Side == input.AttackingSide && InDanger(actor.Location))
                FollowAutoRoute(actor, FindAutoRoute(actor, cell => !InDanger(cell)));
        }

        private void FollowAutoRoute(Actor actor, Vector2Int[] route)
        {
            for (int index = Math.Min(actor.MoveRemaining, route.Length - 1); index > 0; index--)
                if (TryMove(route[index]))
                    return;
        }

        private Vector2Int[] FindAutoRoute(Actor actor, Func<Vector2Int, bool> goal)
        {
            Vector2Int[] bestPath = Array.Empty<Vector2Int>();
            for (int x = 0; x < terrain.Width; x++)
                for (int y = 0; y < terrain.Height; y++)
                {
                    var cell = new Vector2Int(x, y);
                    if (Occupant(cell) != null || !terrain.CanEnter(cell) || !goal(cell))
                        continue;
                    Vector2Int[] route = FindOriginalPath(actor, cell);
                    if (route.Length > 0 && (bestPath.Length == 0 || route.Length < bestPath.Length))
                        bestPath = route;
                }
            return bestPath;
        }
    }
}
