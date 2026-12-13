#if UNITY_EDITOR || ES2027_STANDALONE_CHECK
using System;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Simulation
{
    // Both validation players use the same legal inputs for the same saved battle.
    public static class LegacyCareerBoardValidation
    {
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
                    var move = moves.OrderBy(DistanceToEnemy).First();
                    if (DistanceToEnemy(move) < DistanceToEnemy(active.Location))
                    {
                        Require(board.TryMove(move), "The manual piece could not execute its legal move.");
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
                    var targets = board.GetLegalAttackTargets();
                    return targets.Count > 0 && board.TryAttack(targets[0]);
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
