using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using ESportsClub.Simulation;
using UnityEngine;
using Duty = ESportsClub.Simulation.LegacyCareerChessDuty;
using Piece = ESportsClub.Simulation.LegacyCareerChessParticipant;

namespace ESportsClub.Editor
{
    public static class LegacyCareerChessDutyValidation
    {
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        public static void Run()
        {
            var weights = new[] { 0, 1, 2, 3, 4, 5 };
            var assign = typeof(Piece).GetMethod("AssignDuty", BindingFlags.NonPublic | BindingFlags.Static);
            var duties = new[] { Duty.Strike, Duty.Disturb, Duty.Front, Duty.Back, Duty.Support };
            for (int i = 0; i < duties.Length; i++)
            {
                var expected = new[] { 0, 3, 4, 1, 2, 5 };
                expected[(int)duties[i]] += 100;
                var actual = (int[])assign.Invoke(null, new object[] { weights, i, true });
                var legacy = (int[])assign.Invoke(null, new object[] { weights, i, false });
                Require(actual.SequenceEqual(expected) && legacy[i + 1] == 101 + i && weights.Sum() == 15,
                    $"Preparing duty {i} changed its weight or mutated the champion template.");
            }

            for (int side = 0; side <= 1; side++)
            {
                var striker = new Fixture(side, Duty.Strike, null, Duty.Front, Duty.Back);
                striker.SetUp(1, 2, 3);
                striker.Health(1, 5);
                striker.Act();
                Require(striker.Board.LastAttack?.TargetSlot == 1 && striker.At(0, 1), "Strike must prefer a reachable backliner.");

                var back = new Fixture(side, Duty.Back, null, Duty.Front);
                back.SetUp(2, 3);
                back.Act();
                Require(back.At(0, 1) && back.Board.LastAttack?.TargetSlot == 0, "Back must retreat one step and fire.");
                var execute = new Fixture(side, Duty.Back, null, Duty.Front);
                execute.SetUp(2, 3);
                execute.Health(1, 1);
                execute.Act();
                Require(execute.At(0, 2) && execute.Board.LastAttack?.Killed == true,
                    "A lethal attack must precede the back step.");

                CheckFinishing(side, execute.Board.LastAttack.Damage);

                var guard = new Fixture(side, Duty.Front, Duty.Back, Duty.Strike, Duty.Front);
                guard.SetUp(2, 0, 1, 3);
                guard.Health(3, 1);
                guard.Act();
                Require(guard.Board.LastAttack?.TargetSlot == 0, "Front must intercept a threat to its backline.");

                CheckGuardPriorities(side);

                var support = new Fixture(side, Duty.Support, Duty.Back, Duty.Strike);
                support.SetUp(4, 1, 5);
                support.Act();
                Require(support.At(0, 2), "Support must move alongside the backliner before chasing an enemy.");

                var disturb = new Fixture(side, Duty.Disturb, null, Duty.Front, Duty.Strike);
                disturb.SetUp(0, 4, 5);
                disturb.PlaceOutsideRow(2);
                disturb.Health(2, 5);
                disturb.Act();
                Require(disturb.At(0, 2) && disturb.Board.LastAttack?.TargetSlot == 0,
                    "Disturb must find an attack reachable along its current row.");
            }
            int retreats = 0, longest = 0;
            for (int seed = 0; seed < 48; seed++)
            {
                Piece[] Team(int side, int count) => Enumerable.Range(0, count).Select(i =>
                    Player(side, i, duties[(i + side + seed) % 5])).ToArray();
                int size = seed % 3 == 0 ? 1 : seed % 3 == 1 ? 3 : 5;
                var input = new LegacyCareerChessEventInput((LegacyCareerChessEventKind)(seed % 3), seed % 2,
                    seed / 3 % 3, Team(0, size), Team(1, size == 3 ? 2 : size), defenderHasTower: seed % 4 < 2,
                    quickPass: seed % 8 < 4);
                var board = new LegacyCareerChessBoard(new System.Random(1400 + seed), input);
                var replay = new LegacyCareerChessBoard(new System.Random(1400 + seed), input);
                for (int step = 0; step < 10000 && !board.IsComplete; step++)
                {
                    Require(board.Advance(.25f) == replay.Advance(.25f) && board.TryAutoTurn() == replay.TryAutoTurn(),
                        $"Automatic command mismatch in fixture {seed}.");
                }
                var result = board.Outcome;
                Require(result != null && replay.Outcome != null && result.WinnerSide == replay.Outcome.WinnerSide &&
                    result.AttackerEscaped == replay.Outcome.AttackerEscaped &&
                    result.Participants.Select(p => (p.Health, p.Kills, p.StressChange, p.SpiritChange)).SequenceEqual(
                        replay.Outcome.Participants.Select(p => (p.Health, p.Kills, p.StressChange, p.SpiritChange))),
                    $"Fixture {seed} did not finish identically. Turn {board.Capture().Turn}.");
                if (result.AttackerEscaped)
                    retreats++;
                longest = Math.Max(longest, board.Capture().Turn);
            }
            Debug.Log($"Career chess duty decisions passed. Five menu mappings, six mirrored finishing checks and twelve duty situations, " +
                $"48 replay pairs including {retreats} retreats. Longest {longest} turns.");
        }

        private static void CheckGuardPriorities(int side)
        {
            foreach (bool current in new[] { false, true })
            {
                var intruders = new[] { Duty.Strike, Duty.Disturb };
                var support = new Fixture(side, Duty.Support, Duty.Front, intruders, 0, 0, true, current);
                support.SetUp(2, 5, 3, 0);
                support.Act();
                Require(support.At(0, 2) && support.Board.LastAttack?.TargetSlot == (current ? 1 : 0),
                    "Support must stop the deepest intruder while old matches keep the nearest one.");

                var front = new Fixture(side, Duty.Front, Duty.Back, intruders, 0, 0, true, current);
                front.SetUp(4, 0, 3, 2);
                front.Health(3, 1);
                front.Act();
                Require(front.At(0, 4) && front.Board.LastAttack?.TargetSlot == 0,
                    "Front must still stop the nearest intruder even if the deeper one is weak.");

                var screen = new Fixture(side, Duty.Front, Duty.Back, intruders, 0, 0, true, current);
                screen.SetUp(2, 1, 3, 4);
                screen.Health(3, 1);
                screen.Act();
                Require(screen.At(0, 2) && screen.Board.LastAttack?.TargetSlot == (current ? 0 : 1),
                    "Guard an occupied lane before looking for a weaker opponent in current matches.");
            }
        }

        private static void CheckFinishing(int side, float damage)
        {
            Fixture Back(uint talent = 0, float reserve = 0, bool current = true)
            {
                var test = new Fixture(side, Duty.Back, null, new[] { Duty.Front }, talent, reserve, current);
                test.SetUp(2, 3);
                test.Health(1, 1);
                return test;
            }

            var shielded = Back();
            var remaining = shielded.Shield(1, "PhysicalShield", damage + 3);
            shielded.Act();
            Require(shielded.At(0, 1) && shielded.Board.LastAttack?.Damage == 0 && Mathf.Approximately(remaining(), 3),
                "Back must step away before firing. Only the shot may spend the physical shield.");

            var mixed = Back();
            mixed.Shield(1, "Shield", damage / 2);
            mixed.Shield(1, "PhysicalShield", damage / 2);
            mixed.Act();
            Require(mixed.At(0, 1), "A universal and physical shield together cover an exact hit in the forecast.");

            var wrongType = Back();
            var untouched = wrongType.Shield(1, "MagicShield", damage + 3);
            wrongType.Act();
            Require(wrongType.At(0, 2) && wrongType.Board.LastAttack?.Killed == true && untouched() == damage + 3,
                "A magic shield cannot stop a physical finish.");

            var legacy = Back(current: false);
            legacy.Shield(1, "PhysicalShield", damage + 3);
            legacy.Act();
            Require(legacy.At(0, 2) && legacy.Board.LastAttack?.Damage == 0,
                "Old commands must fire before moving even when a shield prevents the predicted kill.");

            var assassin = Back(10005);
            assassin.Act();
            Require(assassin.At(0, 2) && assassin.Board.LastTalent?.TalentId == 10005 &&
                assassin.Board.LastAttack?.Killed == true && assassin.Board.LastTalent.SpiritCost == 50,
                "A lethal relationship talent must take priority over the ordinary hit.");

            var reserved = Back(10005, 51);
            reserved.Act();
            Require(reserved.At(0, 2) && reserved.Board.LastTalent == null && reserved.Board.LastAttack?.Killed == true,
                "Do not spend reserved spirit even for a lethal talent.");
        }

        // Sweep different ranges, assigned duties, skills, obstacles and approach directions. No
        // forced winner: a blocked quick battle would otherwise prevent the map clock from resuming.
        public static void RunCoverage()
        {
            // Match the real draft's attack tag. A physical hero with zero magic power cannot
            // select a magic-only attack in either the ladder or the career BP screen.
            var rules = typeof(Piece).Assembly.GetType("ESportsClub.Club.LegacyPlayerCareerDraftRules", true);
            var draft = rules.GetProperty("Original", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            var champions = (Array)draft.GetType().GetField("champions").GetValue(draft);
            int Field(object hero, string key) => (int)hero.GetType().GetField(key).GetValue(hero);
            var tags = champions.Cast<object>().ToDictionary(hero => Field(hero, "id"), hero => Field(hero, "tag"));
            Require(tags.Count == 30 && tags.Values.All(tag => tag is 1 or 2), "Unknown attack tag in the career draft.");
            uint[] talents = { 0, 30001, 30003, 20001, 10001, 40003, 50004, 25201, 25202, 35301, 15301, 15302, 45301,
                55301, 19001, 29001, 29002, 29003, 40001, 49001, 55401, 25401, 15001, 45401, 59001 };
            int longest = 0, escapes = 0;
            const int count = 720;
            for (int id = 0; id < count; id++)
            {
                var random = new System.Random(414037 + id);
                int type = id % 3, side = id / 3 % 2;
                int size = type == 0 ? 1 + random.Next(2) : type == 1 ? 2 + random.Next(2) : 5;
                int[] picks = Enumerable.Range(1, 30).OrderBy(_ => random.Next()).ToArray();
                Piece Create(int team, int slot)
                {
                    int hero = picks[team * 5 + slot];
                    var duty = (Duty)random.Next(1, 6);
                    var weights = new int[6];
                    weights[(int)duty] = 100;
                    int level = random.Next(1, 10);
                    int category = random.Next(5);
                    uint attack = category == 0 ? 901u : (uint)(category * 100 + tags[hero]);
                    var combat = LegacyCareerChessCombatStats.LoadOriginal(hero, level, attack, random.Next(10, 95), random.Next(10, 95));
                    int judgement = random.Next(10, 95);
                    return new Piece(team * 10 + slot, hero, slot, weights, random.Next(1, 6), 0, random.Next(10, 95),
                        judgement, 30f + judgement / 5f, combat.MoveRange, combat.MaximumHealth, false, combat,
                        talents[random.Next(talents.Length)], duty: duty);
                }
                Piece[] Team(int team) => Enumerable.Range(0, size - (type == 1 && team != side ? 1 : 0))
                    .Select(slot => Create(team, slot)).ToArray();
                var input = new LegacyCareerChessEventInput((LegacyCareerChessEventKind)type, side, random.Next(3),
                    Team(0), Team(1), (LegacyCareerChessLane)random.Next(3), defenderHasTower: random.Next(2) == 1,
                    quickPass: id % 4 < 2);
                var board = new LegacyCareerChessBoard(random, input);
                for (int step = 0; step < 6000 && !board.IsComplete; step++)
                {
                    board.Advance(.25f);
                    board.TryAutoTurn();
                }
                var frame = board.Capture();
                if (!board.IsComplete)
                    throw new InvalidOperationException($"Unresolved automatic battle {id} {frame.Map} {frame.Kind} " +
                        string.Join(", ", frame.Pieces.Where(p => p.IsAlive).Select(p =>
                            $"{p.Side}-{p.Participant.HeroId}/{p.Participant.Duty} {p.Location} safe {p.SafeRounds}")));
                if (board.Outcome.AttackerEscaped)
                    escapes++;
                longest = Math.Max(longest, frame.Turn);
            }
            Debug.Log($"Duty coverage passed. {count} battles, {escapes} retreats. Longest {longest} turns.");
        }

        private static Piece Player(int side, int slot, Duty duty, uint talent = 0, float reserve = 0)
        {
            int id = side * 10 + slot + 1;
            // These lane arrangements require a two-tile ranged hero on both sides.
            const int hero = 16; // Physical damage for skill 201, including the lethal-attack check.
            var stats = LegacyCareerChessCombatStats.LoadOriginal(hero, 1, 201, 0, 0);
            Require(stats.AttackRange == 2 && stats.MoveRange == 2, "Duty fixture needs a two-tile hero.");
            var roles = new int[6];
            roles[(int)duty] = 100;
            return new Piece(id, hero, slot, roles, 0, 0, 0, 0, 30, stats.MoveRange, stats.MaximumHealth, false, stats,
                talentId: talent, spiritReserve: reserve, duty: duty);
        }

        private sealed class Fixture
        {
            internal readonly LegacyCareerChessBoard Board;
            private readonly IList actors;
            private readonly Vector2Int[] row;
            private readonly int offset, own;
            private readonly int side;

            internal Fixture(int side, Duty actor, Duty? ally, params Duty[] foes)
                : this(side, actor, ally, foes, 0, 0, true) { }

            internal Fixture(int side, Duty actor, Duty? ally, Duty[] foes, uint talent, float reserve, bool current,
                bool guardPriorities = true)
            {
                this.side = side;
                var team = ally.HasValue ? new[] { Player(side, 0, actor), Player(side, 1, ally.Value) } :
                    new[] { Player(side, 0, actor, talent, reserve) };
                var opponents = foes.Select((role, slot) => Player(1 - side, slot, role)).ToArray();
                own = team.Length;
                offset = side == 0 ? 0 : foes.Length;
                var input = new LegacyCareerChessEventInput(LegacyCareerChessEventKind.Teamfight, 0, 0,
                    side == 0 ? team : opponents, side == 0 ? opponents : team, predictShields: current,
                    guardPriorities: guardPriorities);
                for (int seed = 0; seed < 32; seed++)
                {
                    Board = new LegacyCareerChessBoard(new System.Random(17729 + seed), input);
                    var frame = Board.Capture();
                    var run = Enumerable.Range(0, frame.Width * frame.Height).FirstOrDefault(cell => cell % frame.Width + 6 <= frame.Width
                        && Enumerable.Range(cell, 6).All(i => frame.Tiles[i] == LegacyCareerChessTile.Ground));
                    if (run == 0)
                        continue;
                    row = Enumerable.Range(0, 6).Select(i =>
                        new Vector2Int(run % frame.Width + (side == 0 ? i : 5 - i), run / frame.Width)).ToArray();
                    break;
                }
                Require(row != null, "No six contiguous ground squares in the original maps.");
                actors = (IList)typeof(LegacyCareerChessBoard).GetField("actors", Instance).GetValue(Board);
            }

            private int Index(int slot) => side == 0 ? slot : slot < own ? offset + slot : slot - own;

            private void Set(int slot, string name, object value)
            {
                var piece = actors[Index(slot)];
                piece.GetType().GetField(name, Instance).SetValue(piece, value);
            }

            internal void SetUp(params int[] positions)
            {
                for (int slot = 0; slot < positions.Length; slot++)
                {
                    Set(slot, "Location", row[positions[slot]]);
                    Set(slot, "Action", slot == 0 ? 100f : 0f);
                }
            }

            internal bool At(int slot, int cell) => Board.Capture().Pieces[Index(slot)].Location == row[cell];
            internal void Health(int slot, float value) => Set(slot, "Health", value);

            internal Func<float> Shield(int slot, string kind, float capacity)
            {
                var install = typeof(LegacyCareerChessBoard).GetMethod("AddTalentBuff", Instance);
                Type buff = install.GetParameters()[1].ParameterType;
                var ctor = buff.GetConstructors(Instance).Single();
                var member = buff.GetField("Shield", Instance);
                object value = ctor.Invoke(new[] { (object)(-1), 0f, 0f, Enum.Parse(ctor.GetParameters()[3].ParameterType, kind) });
                member.SetValue(value, capacity);
                install.Invoke(Board, new[] { actors[Index(slot)], value });
                return () => (float)member.GetValue(value);
            }

            internal void PlaceOutsideRow(int slot)
            {
                var frame = Board.Capture();
                int cell = Enumerable.Range(0, frame.Width * frame.Height).First(i =>
                    frame.Tiles[i] == LegacyCareerChessTile.Ground && Math.Abs(i / frame.Width - row[0].y) > 2);
                Set(slot, "Location", new Vector2Int(cell % frame.Width, cell / frame.Width));
            }

            internal void Act()
            {
                Board.Advance(0);
                Require(Board.Capture().ActiveIndex == offset && Board.TryAutoTurn(), "The real automatic command must act.");
            }
        }

        private static void Require(bool valid, string message)
        {
            if (!valid) throw new InvalidOperationException(message);
        }
    }
}
