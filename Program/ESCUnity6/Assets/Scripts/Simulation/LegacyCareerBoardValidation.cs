#if UNITY_EDITOR || ES2027_STANDALONE_CHECK
using System;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Simulation
{
    public sealed partial class LegacyCareerChessBoard
    {
        // The two protect attacks can target allies, including their caster. Repeatedly
        // selecting the first allied square cannot stop a distant defender from waiting.
        internal bool StrikeOpponentForValidation()
        {
            var actor = actors[activeIndex];
            var targets = GetLegalAttackTargets();
            foreach (var cell in targets)
                if (!originalDuties || Occupant(cell).Side != actor.Side)
                    return TryAttack(cell);
            return false;
        }

        // Some maps require a sideways or backward step before a manual fighter can close the gap.
        // Use the same walkable cells as the UI. The caller still has to issue a normal move.
        internal Vector2Int? ApproachForValidation()
        {
            var actor = actors[activeIndex];
            var route = FindAutoRoute(actor, cell => actors.Exists(other => other.Side != actor.Side &&
                CanTarget(actor, other, cell)));
            for (int index = Math.Min(actor.MoveRemaining, route.Length - 1); index > 0; index--)
                if (GetMovePathInternal(route[index]).Length != 0)
                    return route[index];
            return null;
        }
    }

    // Both validation players use the same legal inputs for the same saved battle.
    public static class LegacyCareerBoardValidation
    {
        public static LegacyCareerChessBoard BeforeDutyRules(System.Random random, LegacyCareerChessEventInput input) =>
            new(random, input, true, true, originalDuties: false);

        // Only issue commands from the legal button targets of a manually controlled piece.
        private static bool TryFocusFire(LegacyCareerChessBoard board, LegacyCareerChessPiece active)
        {
            var pieces = board.Capture().Pieces.Where(p => p.IsAlive).ToArray();
            var enemies = pieces.Where(p => p.Side != active.Side).OrderBy(p => p.Health).ToArray();
            if (enemies.Length == 0)
                return false;
            var talents = board.GetLegalTalentTargets();
            if (talents.Count != 0 && board.TryUseTalent(talents.OrderBy(cell =>
                pieces.First(piece => piece.Location == cell).Health).First()))
                return true;
            var targets = board.GetLegalAttackTargets();
            var target = enemies.FirstOrDefault(p => targets.Contains(p.Location));
            if (target != null)
                return board.TryAttack(target.Location);
            float range = active.Participant.Combat.AttackRange;
            var moves = board.GetLegalMoves();
            foreach (var enemy in enemies)
            {
                foreach (var cell in moves.Where(m => (m - enemy.Location).sqrMagnitude <= range * range)
                    .OrderByDescending(m => (m - enemy.Location).sqrMagnitude))
                {
                    if (board.TryMove(cell))
                        return board.TryAttack(enemy.Location);
                }
            }
            return false;
        }

        public static LegacyCareerChessOutcome ResolveBoard(LegacyCareerChessBoard board, ref int playerMoves,
            ref int playerAttacks, bool focusFire = false)
        {
            for (int step = 0; step < 10000 && board.Outcome == null; step++)
            {
                board.Advance(LegacyCareerChessBoard.ActionClockStepSeconds);
                var frame = board.Capture();
                var active = frame.ActivePiece;
                if (active == null || board.TryAutoTurn())
                    continue;
                Require(active.Participant.IsManual, "Only a manually assigned piece may wait for a player command.");
                if (board.ClearingDanger)
                {
                    // The opponent is gone. Only a legal exit or waiting for another survivor can finish.
                    if (board.GetExitMove() is { } exit)
                    {
                        Require(board.TryMove(exit), "The indicated exit was not a legal move.");
                        if (active.Participant.MemberId == 0)
                            playerMoves++;
                    }
                    if (!board.IsComplete)
                        Require(board.EndTurn(), "The survivor could not end its turn.");
                    continue;
                }
                if (focusFire && TryFocusFire(board, active))
                    continue;
                if (TryAttack())
                {
                    if (active.Participant.MemberId == 0)
                        playerAttacks++;
                    continue;
                }
                var enemies = frame.Pieces.Where(piece => piece.Side != active.Side && piece.IsAlive).ToArray();
                var moves = board.GetLegalMoves();
                if (moves.Count > 0)
                {
                    var nearest = moves.OrderBy(DistanceToEnemy).First();
                    Vector2Int? move = DistanceToEnemy(nearest) < DistanceToEnemy(active.Location)
                        ? nearest : board.ApproachForValidation();
                    if (move.HasValue)
                    {
                        Require(board.TryMove(move.Value), "The manual piece could not execute its legal move.");
                        if (active.Participant.MemberId == 0)
                            playerMoves++;
                    }
                }
                if (TryAttack())
                {
                    if (active.Participant.MemberId == 0)
                        playerAttacks++;
                }
                else
                    Require(board.EndTurn(), "The manual piece could not end its turn.");

                int DistanceToEnemy(Vector2Int location) => enemies.Min(piece =>
                    Math.Abs(piece.Location.x - location.x) + Math.Abs(piece.Location.y - location.y));

                bool TryAttack()
                {
                    return board.StrikeOpponentForValidation();
                }
            }
            return board.Outcome;
        }

        private static void Require(bool valid, string reason)
        {
            if (!valid) throw new InvalidOperationException(reason);
        }
    }
}
#endif
