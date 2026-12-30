using System;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using Random = System.Random;

namespace ESportsClub.Editor
{
    public static class LegacyCareerChessCombatValidation
    {
        public static void Run()
        {
            CheckOriginalStats();
            CheckOriginalGank(false);
            CheckOriginalGank(true);
            CheckLearnedTechniques();
            CheckTower();
            CheckRetreat();
        }

        private static void CheckOriginalStats()
        {
            // Values observed from the shipped career champion manager, in hero ID order.
            int[] moves = { 2, 2, 3, 3, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 3, 2, 2, 2, 2, 2, 1, 1, 2, 2, 3, 3, 1, 1, 2, 2 };
            float[] ranges = { 1.5f, 1.5f, 1f, 1f, 1f, 1f, 1.5f, 1.5f, 1f, 1f, 2f, 2f, 1.5f, 1.5f, 1.5f, 2f, 2f, 2f, 1.5f, 2f, 1.5f, 1.5f, 2f, 2f, 1.5f, 1.5f, 1.5f, 1.5f, 1.5f, 2f };
            for (int hero = 1; hero <= ranges.Length; hero++)
            {
                var sheet = LegacyCareerChessCombatStats.LoadOriginal(hero, 1, 901, 0, 0);
                var basics = LegacyCareerChessCombatStats.BaseStats(hero, 1);
                Require(sheet.MoveRange == moves[hero - 1] && basics.MoveRange == sheet.MoveRange &&
                    sheet.AttackRange == ranges[hero - 1], "Career movement or attack range changed for hero " + hero);
            }
            var first = LegacyCareerChessCombatStats.BaseStats(4, 1);
            var third = LegacyCareerChessCombatStats.BaseStats(4, 3);
            Require(first.Hp == 500 && first.Attack == 58 && first.MoveRange == 3, "Career hero 4 base stats changed.");
            Require(third.Hp == 781 && third.Attack == 72, "Original career hero 4 key-level bonus was lost.");
            foreach (uint id in new uint[] { 101, 102, 201, 202, 301, 302, 401, 402, 901 })
            {
                Require(LegacyCareerChessCombatStats.LoadOriginal(4, 1, id, 6, 4).AttackRange == 1f,
                    "An authored attack asset did not use the released hero range.");
                var prior = LegacyCareerChessCombatStats.LoadOriginal(4, 1, id, 6, 4, releasedBalance: false);
                Require(prior.AttackRange == 1.5f && prior.MoveRange == 2, "Previous journals need the old hero range.");
            }
            var attack = LegacyCareerChessCombatStats.BaseStats(19, 6, gold: 2000).Attack;
            var previous = LegacyCareerChessCombatStats.BaseStats(19, 6, gold: 2000, releasedBalance: false).Attack;
            Require(Mathf.Approximately(attack - previous, 53), "Hero 19 should receive AP from both levels and gold.");
        }

        private static void CheckOriginalGank(bool duties)
        {
            // Original 0_TEST/TeamBattleData/GankTest_a/WarChessTestData_gank_gv_less-2.asset.
            // The referenced _skillBase assets resolve to 201, 301, 401, 401, 201 in event order.
            var blue = new[]
            {
                Player(1, 23, 3, 201, 0, 4, 6, 5, 4, new[] { 0, 0, 9, 100, 0, 1 }),
                Player(2, 4, 1, 301, 1, 6, 4, 5, 6, new[] { 0, 0, 0, 104, 6, 0 }),
                Player(3, 22, 4, 401, 1, 4, 4, 6, 6, new[] { 0, 4, 0, 100, 0, 6 })
            };
            var red = new[]
            {
                Player(4, 18, 4, 401, 0, 10, 10, 10, 20, new[] { 0, 0, 2, 100, 0, 8 }),
                Player(5, 23, 3, 201, 0, 10, 10, 10, 20, new[] { 0, 0, 9, 100, 0, 1 })
            };
            var input = new LegacyCareerChessEventInput(LegacyCareerChessEventKind.Gank, 0, 0, blue, red);
            LegacyCareerChessBoard Create() => duties ? new LegacyCareerChessBoard(new Random(1729), input)
                : LegacyCareerBoardValidation.BeforeDutyRules(new Random(1729), input);
            var board = Create();
            var replay = Create();
            Require(board.CanFight && !board.IsComplete && board.Outcome == null, "An unplayed event was awarded a result.");

            LegacyCareerChessAttack last = null;
            int hits = 0;
            int deaths = 0;
            for (int tick = 0; !board.IsComplete && tick < 10000; tick++)
            {
                Require(board.Advance(0.02f) == replay.Advance(0.02f), "Replay disagreed on who should act.");
                if (board.Capture().ActivePiece != null)
                {
                    Require(!board.TryAttack(new Vector2Int(-1, 0)) && board.TryAutoTurn() && replay.TryAutoTurn(),
                        "Automatic combat or target validation failed.");
                }
                SameState(board.Capture(), replay.Capture());
                if (board.LastAttack == last)
                    continue;
                last = board.LastAttack;
                LegacyCareerChessAttack replayHit = replay.LastAttack;
                Require(last.SkillId == replayHit.SkillId && last.TargetSlot == replayHit.TargetSlot
                    && last.Damage == replayHit.Damage && last.Killed == replayHit.Killed, "Replayed damage events diverged.");
                if (last.Damage > 0)
                    hits++;
                if (last.Killed)
                    deaths++;
            }

            LegacyCareerChessOutcome game = board.Outcome;
            Require(game != null && replay.Outcome?.WinnerSide == game.WinnerSide && hits > 0 && deaths > 0,
                "Actual original attacks did not drive this event to a result.");
            Require(game.AttackerEscaped == duties && replay.Outcome.AttackerEscaped == duties,
                "New rules must yield a retreat after combat. Old recordings must still run to elimination.");
            if (duties)
                Require(game.WinnerSide == 1 && game.Participants.Any(p => p.Side == 0 && p.IsAlive)
                    && game.Participants.Any(p => p.Side == 1 && p.IsAlive), "Retreat requires two living sides.");
            float experience = 0;
            float gold = 0;
            int kills = 0;
            int assists = 0;
            foreach (LegacyCareerChessParticipantResult player in game.Participants)
            {
                if (!duties)
                    Require(player.Side == game.WinnerSide || !player.IsAlive, "An alive opponent was left in an elimination result.");
                int stress = !player.IsAlive && player.Side == 1 ? 10 : 0;
                int spirit = player.Kills * (player.Side == 0 ? 20 : 30);
                Require(player.StressChange == stress + (duties && player.Side == 0 ? 20 : 0)
                    && player.SpiritChange == spirit + (duties && player.Side == 1 ? 20 : 0), "Original Gank morale awards diverged.");
                Require(Mathf.Abs(player.Health) <= player.MaximumHealth, "A chess result contained invalid health.");
                kills += player.Kills;
                assists += player.Assists;
                experience += player.Experience;
                gold += player.Gold;
            }
            Require(kills == deaths && Mathf.Abs(experience - deaths * 800) < 0.01f
                && Mathf.Abs(gold - (kills * 350 + assists * 100)) < 0.01f,
                "Original experience, gold or participation accounting diverged.");
            Require(!board.Advance(0.02f) && !board.TryAttack(Vector2Int.zero) && !board.EndTurn()
                && board.Capture().ActivePiece == null, "Terminal event accepted another action.");
            Debug.Log($"CAREER CHESS COMBAT VALIDATED original Gank retreat={game.AttackerEscaped}, winner side {game.WinnerSide}, {hits} hits, {deaths} deaths, "
                + $"{experience} experience, {gold} gold, {board.Capture().Turn} turns.");
        }

        private static void CheckLearnedTechniques()
        {
            var ordinary = FirstBlueAttack(0);
            var fervor = FirstBlueAttack(40409011);
            var delay = FirstBlueAttack(40401016);
            Require(ordinary.Damage > 0 && Mathf.Abs(fervor.Damage - ordinary.Damage * 63f / 58f) < 0.002f,
                "The original +5 attack technique did not change battle damage.");
            Require(delay.TargetAction < ordinary.TargetAction && Mathf.Abs(delay.Damage - ordinary.Damage) < 0.002f,
                "The original after-attack technique did not delay enemy action.");
            Debug.Log($"CAREER LEARNED TECHNIQUES VALIDATED: {ordinary.Damage:F3} to {fervor.Damage:F3} damage, " +
                $"{ordinary.TargetAction:F1} to {delay.TargetAction:F1} enemy action.");

            static (float Damage, float TargetAction) FirstBlueAttack(uint effect)
            {
                var blue = Player(1, 4, 1, 301, 1, 6, 4, 5, 6, new[] { 0, 0, 0, 104, 6, 0 }, effect: effect);
                var red = Player(2, 23, 3, 201, 0, 10, 10, 10, 20, new[] { 0, 0, 9, 100, 0, 1 });
                var board = new LegacyCareerChessBoard(new Random(1729), new LegacyCareerChessEventInput(
                    LegacyCareerChessEventKind.Gank, 0, 0, new[] { blue }, new[] { red }));
                for (int tick = 0; !board.IsComplete && tick < 3000; tick++)
                {
                    board.Advance(0.02f);
                    if (board.Capture().ActivePiece == null)
                        continue;
                    Require(board.TryAutoTurn(), "The technique fixture could not take its turn.");
                    if (board.LastAttack is { AttackerSide: 0 } hit)
                        return (hit.Damage, board.Capture().Pieces[1].ActionValue);
                }
                throw new InvalidOperationException("The learned technique fixture never attacked.");
            }
        }

        private static void CheckTower()
        {
            var attacker = Player(1, 4, 1, 301, 1, 6, 4, 5, 6, new[] { 0, 0, 0, 104, 6, 0 }, true);
            var defender = Player(2, 23, 3, 201, 0, 10, 10, 10, 20, new[] { 0, 0, 9, 100, 0, 1 }, true);
            var input = new LegacyCareerChessEventInput(LegacyCareerChessEventKind.Duel, 0, 0,
                new[] { attacker }, new[] { defender }, LegacyCareerChessLane.Middle, defenderHasTower: true);
            var board = new LegacyCareerChessBoard(new Random(1729), input);
            Require(board.CanFight, "The original tower-enabled encounter was unavailable.");
            var towerCenter = new Vector2(9.5f, 3.5f);
            for (int tick = 0; tick < 3000 && board.LastAttack == null; tick++)
            {
                board.Advance(0.02f);
                LegacyCareerChessPiece active = board.Capture().ActivePiece;
                if (active == null)
                    continue;

                if (active.Side == 0)
                {
                    Vector2Int? target = null;
                    float nearest = ((Vector2)active.Location - towerCenter).sqrMagnitude;
                    foreach (Vector2Int move in board.GetLegalMoves())
                    {
                        float distance = ((Vector2)move - towerCenter).sqrMagnitude;
                        if (distance >= nearest)
                            continue;
                        nearest = distance;
                        target = move;
                    }
                    if (target.HasValue)
                        Require(board.TryMove(target.Value), "Legal approach to the defender tower failed.");
                }
                board.EndTurn();
            }

            LegacyCareerChessAttack hit = board.LastAttack;
            float expected = 100 * (100f / 114);
            Require(hit != null && hit.IsTower && hit.AttackerSide == 1 && hit.TargetSide == 0
                && Mathf.Abs(hit.Damage - expected) < 0.001f && Mathf.Abs(board.Capture().Pieces[0].Health - (500 - expected)) < 0.001f,
                "The defender tower did not apply original physical damage to the attacker.");
            Debug.Log($"CAREER CHESS TOWER VALIDATED dealt {hit.Damage:F3} damage at {hit.TargetPosition}.");
        }

        private static void CheckRetreat()
        {
            var blue = Player(1, 4, 1, 301, 1, 6, 4, 5, 6, new[] { 0, 0, 0, 104, 6, 0 }, true);
            var red = Player(2, 23, 3, 201, 0, 10, 10, 10, 20, new[] { 0, 0, 9, 100, 0, 1 }, true);
            var board = new LegacyCareerChessBoard(new Random(1729), new LegacyCareerChessEventInput(
                LegacyCareerChessEventKind.Gank, 0, 0, new[] { blue }, new[] { red }));
            Require(board.GetRetreatBlocker(1) == LegacyCareerChessRetreatBlocker.DefendingSide && !board.TryRetreat(1),
                "The defender illegally escaped.");
            Require(board.GetRetreatBlocker(0) == LegacyCareerChessRetreatBlocker.None && board.TryRetreat(0)
                && board.Outcome.AttackerEscaped && board.Outcome.WinnerSide == 1
                && board.Outcome.Participants[0].IsAlive && board.Outcome.Participants[0].StressChange == 20
                && board.Outcome.Participants[1].SpiritChange == 20,
                "The original retreat did not settle with living participants and the original morale effects.");
            Debug.Log("CAREER CHESS RETREAT VALIDATED.");
        }

        private static LegacyCareerChessParticipant Player(int member, int hero, int position, uint skill, int stars,
            float solo, float teamfight, float awareness, float judgement, int[] duty, bool manual = false, uint effect = 0)
        {
            LegacyCareerChessCombatStats combat = LegacyCareerChessCombatStats.LoadOriginal(hero, 1, skill, solo, teamfight,
                effectId: effect);
            return new LegacyCareerChessParticipant(member, hero, position, duty, stars, 0, awareness, judgement,
                30 + judgement / 5, combat.MoveRange, combat.MaximumHealth, manual, combat);
        }

        private static void SameState(LegacyCareerChessFrame a, LegacyCareerChessFrame b)
        {
            Require(a.Map == b.Map && a.ActiveIndex == b.ActiveIndex && a.Turn == b.Turn
                && a.WinnerSide == b.WinnerSide && a.Pieces.Count == b.Pieces.Count, "Seeded chess event diverged.");
            for (int index = 0; index < a.Pieces.Count; index++)
            {
                LegacyCareerChessPiece left = a.Pieces[index];
                LegacyCareerChessPiece right = b.Pieces[index];
                Require(left.Location == right.Location && left.Health == right.Health && left.ActionValue == right.ActionValue
                    && left.MaximumHealth == right.MaximumHealth && left.HeroLevel == right.HeroLevel, "Seeded combat diverged.");
            }
        }

        private static void Require(bool value, string message)
        {
            if (!value)
                throw new InvalidOperationException(message);
        }
    }
}
