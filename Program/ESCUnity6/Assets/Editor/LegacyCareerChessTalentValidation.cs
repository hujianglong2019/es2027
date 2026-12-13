using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using ESportsClub.Simulation;
using UnityEngine;

namespace ESportsClub.Editor
{
    public static class LegacyCareerChessTalentValidation
    {
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        public static void Run()
        {
            CheckDefense();
            CheckCoachDefense();
            CheckActionLossAndReserve();
            CheckShiftAndEviction();
            CheckSpeedBuff();
            CheckAllies();
            CheckCrazyPinkCollision(25201, 1, 2, 18);
            CheckCrazyPinkCollision(25202, 3, 4, -18);
            CheckAcGameDefense();
            CheckAcGameShift(15301, 3, 6);
            CheckAcGameShift(15302, 2, 8);
            CheckIBoxTalents();
            CheckCityFinal();
            CheckRelationshipTalents();
            Debug.Log("Original FFG, CrazyPink, ACGame, IBOX and LG chess talents passed, including defence, action effects, kill reset and the coach relation talent.");
        }

        private static void CheckRelationshipTalents()
        {
            uint[] restored = { 10002, 10003, 10004, 10005, 10010, 20002, 20003, 20005, 20006, 20007,
                20008, 20009, 30002, 30004, 30005, 30006, 30009, 40002, 40004, 40006, 40009, 40010,
                50001, 50005, 50007 };
            foreach (uint id in restored)
            {
                int hero = (id / 10000) switch { 1 => 3, 2 => 4, 3 => 14, 4 => 8, _ => 9 };
                var test = new Fixture(Player(hero, id), Player(14, 0));
                test.ArrangeAdjacent(Vector2Int.right);
                test.Activate(0);
                int cost = id == 40009 ? 15 : 50;
                Vector2Int target = id is 30002 or 30004 or 30005 or 50007 ? test.Piece(0).Location : test.Piece(1).Location;
                Require(test.Board.GetLegalTalentTargets().Contains(target) && test.Board.TryUseTalent(target) &&
                    test.Board.LastTalent is { } use && use.TalentId == id && use.SpiritCost == cost &&
                    test.Piece(0).Spirit == 50 - cost && test.Board.Capture().ActivePiece == null,
                    $"Relationship talent {id} must execute its authored target, budget, and action transition.");
            }

            var assassin = new Fixture(Player(3, 10005), Player(14, 0));
            assassin.ArrangeAdjacent(Vector2Int.one);
            assassin.Health(1, 1);
            assassin.Activate(0);
            Require(assassin.Board.TryUseTalent(assassin.Piece(1).Location) && assassin.Piece(1).Health == 0 &&
                assassin.Piece(0).ActionValue == 80 && assassin.Random.Floats == 2,
                "10005 must execute the death rider without sampling a third success roll.");

            var tank = new Fixture(Player(14, 30006), Player(4, 0));
            tank.ArrangeAdjacent(Vector2Int.right);
            tank.Activate(0);
            Require(tank.Board.TryUseTalent(tank.Piece(1).Location) && Mathf.Approximately(tank.TalentAbilityChange(0, 3), 55),
                "30006 must add 55 armor for the role score of 7.");
            tank.Activate(1);
            Require(tank.Board.GetLegalMoves().Count == 0 && tank.Board.GetLegalAttackTargets().Count > 0 && tank.Board.EndTurn(),
                "30006 must lock movement for one target turn while retaining attacks.");
            tank.Activate(1);
            Require(tank.Board.GetLegalMoves().Count > 0 && tank.Board.EndTurn(),
                "30006 movement must unlock at the end of the target's first action.");

            var shield = new Fixture(Player(14, 30002), Player(4, 0));
            shield.ArrangeAdjacent(Vector2Int.right);
            shield.Activate(0);
            Require(shield.Board.TryUseTalent(shield.Piece(0).Location) &&
                    shield.Absorb(0, 4, false) == 4 && shield.Absorb(0, 1, true) == 0 &&
                    shield.Absorb(0, 1, true) == 1 && shield.Absorb(0, 5, true) == 5,
                "30002 must preserve the release's magic-only capacity of two and its equality branch.");

            var support = new Fixture(Player(9, 50005), Player(14, 0), otherEnemy: Player(4, 0, slot: 1));
            support.ArrangeAdjacent(Vector2Int.right);
            support.Place(2, support.GroundCells.First(cell => (support.Piece(0).Location - cell).sqrMagnitude > 3.5f * 3.5f));
            support.Activate(0);
            support.Action(1, 66);
            support.Action(2, 72);
            Require(!support.Board.GetLegalTalentTargets().Contains(support.Piece(2).Location) &&
                !support.Board.TryUseTalent(support.Piece(2).Location), "50005 requires an in-range manual target to start the cast.");
            Require(support.Board.TryUseTalent(support.Piece(1).Location) &&
                support.Board.LastTalent.Targets.Count == 2 && support.Piece(1).ActionValue == 34 &&
                support.Piece(2).ActionValue == 40 && support.Random.Floats == 2,
                "50005 must reach both living enemies and independently apply the authored 4× support-rating action loss.");
            Debug.Log("Original relationship chess talents passed: 25 new casts, targeted movement lock, death reset, typed shields, and all-enemy action loss.");
        }

        private static void CheckDefense()
        {
            var test = new Fixture(Player(14, 30001), Player(4, 0, slot: 3));
            test.ArrangeAdjacent(Vector2Int.right);
            test.Activate(0);
            var caster = test.Piece(0);
            Require(test.Board.ActiveTalentId == 30001 && test.Board.ActiveTalentCost == 50 &&
                test.Board.GetLegalTalentTargets().SequenceEqual(new[] { caster.Location }) &&
                !test.Board.TryUseTalent(test.Piece(1).Location) && test.Random.Floats == 0,
                "30001 must be self-only, with no spirit or additional RNG consumed for a rejected target.");
            Require(test.Board.TryUseTalent(caster.Location) && test.Piece(0).Spirit == 0 && test.Random.Floats == 1 &&
                test.Board.Capture().ActivePiece == null,
                "30001 must consume 50 spirit, one success draw and the current action.");

            float first = Attack();
            test.Activate(0);
            Require(test.Board.EndTurn(), "The defended caster must be able to pass its next turn.");
            float second = Attack();
            test.Activate(0);
            Require(test.Board.EndTurn(), "The armor buff's second turn must finish.");
            float after = Attack();
            float defense = Stat(test.Piece(0), 3);
            float expected = after * (100 + defense) / (100 + defense + 20 + 7 * 10);
            Require(first > 0 && Mathf.Abs(second - first) < 0.001f && Mathf.Abs(expected - first) < 0.001f,
                "The original hero-14 tank rating 7 must add 90 physical defense, then expire before its second turn.");

            float Attack()
            {
                test.Activate(1);
                Require(test.Board.TryAttack(test.Piece(0).Location), "The reference physical attack must reach the caster.");
                return test.Board.LastAttack.Damage;
            }
        }

        private static void CheckCoachDefense()
        {
            var test = new Fixture(Player(14, 30003), Player(4, 0));
            test.ArrangeAdjacent(Vector2Int.right);
            test.Activate(0);
            Require(test.Board.ActiveTalentCost == 50 && test.Board.TryUseTalent(test.Piece(0).Location) &&
                test.Piece(0).Spirit == 0 && test.TalentAbilityChange(0, 3) == 0f &&
                Mathf.Approximately(test.TalentAbilityChange(0, 4), 90f),
                "The original coach relation talent must increase only the caster's magic defence.");
            for (int turn = 0; turn < 2; turn++)
            {
                test.Activate(0);
                Require(test.Board.EndTurn(), "The caster must be able to finish the next scripted turn.");
            }
            Require(test.TalentAbilityChange(0, 4) == 0f, "The level-one coach buff must expire after two turns.");
        }

        private static void CheckActionLossAndReserve()
        {
            var manual = new Fixture(Player(4, 20001, reserve: 60), Player(14, 0));
            manual.ArrangeAdjacent(Vector2Int.one);
            manual.Activate(0);
            manual.Action(1, 10f);
            Require(manual.Board.TryUseTalent(manual.Piece(1).Location) && manual.Piece(1).ActionValue == -25 &&
                manual.Piece(0).Spirit == 0 && manual.Random.Floats == 2,
                "Manual 20001 must deal damage and reduce action by 60, clamped at -25. The AI reserve must not block manual use.");
            CheckDamage(manual, 20001, 6);

            var reserved = new Fixture(Player(4, 20001, isManual: false, reserve: 40), Player(14, 0));
            reserved.ArrangeAdjacent(Vector2Int.right);
            reserved.Activate(0);
            Require(reserved.Board.GetLegalTalentTargets().Count == 0 && reserved.Board.TryAutoTurn() &&
                reserved.Board.LastTalent == null && reserved.Board.LastAttack is { SkillId: 401 } &&
                reserved.Piece(0).Spirit == 50, "NPC 20001 must fall back to its genuine attack while keeping the reserved spirit.");

            var late = new Fixture(Player(4, 20001, isManual: false), Player(14, 0));
            late.ArrangeAdjacent(Vector2Int.right);
            late.Activate(0);
            late.Action(1, 80);
            Require(late.Board.TryAutoTurn() && late.Board.LastTalent is { TalentId: 20001, SpiritCost: 50 } &&
                late.Piece(1).ActionValue == 20 && late.Piece(0).Spirit == 0,
                "NPC 20001 must prioritize its first legal talent once the late-game reserve drops to zero.");
            CheckDamage(late, 20001, 6);
        }

        private static void CheckShiftAndEviction()
        {
            var test = new Fixture(Player(3, 10001), Player(14, 0), Player(5, 0, slot: 1));
            (Vector2Int enemy, Vector2Int from) = test.AdjacentPair(new Vector2Int(2, 0));
            Vector2Int firstShiftCell = new[] { new Vector2Int(-1, 1), Vector2Int.up, Vector2Int.one, new Vector2Int(1, -1),
                Vector2Int.down, new Vector2Int(-1, -1), Vector2Int.left }.Select(offset => enemy + offset).First(test.Ground);
            test.Place(0, from);
            test.Place(1, firstShiftCell);
            test.Place(2, enemy);
            test.Activate(0);
            Require(!test.Board.TryUseTalent(firstShiftCell) && test.Board.TryUseTalent(enemy),
                "10001 must target the actual enemy in 2.5 range, never the ally in the destination cell.");
            CheckDamage(test, 10001, 6 * 1.5f, target: 2);
            Require(test.Piece(0).Location == firstShiftCell && test.Piece(1).Location != firstShiftCell &&
                test.Ground(test.Piece(1).Location) && test.Piece(1).Location != enemy &&
                test.Random.Floats == 2 && test.Random.Integers == 2,
                "10001 must shift in the original square order and displace the blocker to legal ground.");
        }

        private static void CheckSpeedBuff()
        {
            var test = new Fixture(Player(8, 40003), Player(28, 0));
            test.ArrangeAdjacent(new Vector2Int(3, 0));
            test.Activate(0);
            Require(test.Board.TryUseTalent(test.Piece(1).Location) && test.Random.Floats == 2,
                "40003 must reach its enemy three tiles away and sample both authored effects.");
            CheckDamage(test, 40003, 7 * 1.5f);
            Require(test.Speed(0) == 30 && test.Speed(1) == 30, "Original OnStart computes speed before adding the self buff.");
            test.Activate(0);
            Require(test.Speed(0) == 30 && test.Board.EndTurn(), "The first preparation tick must retain the original cached speed.");
            test.Activate(0);
            Require(test.Speed(0) == 21 && test.Speed(1) == 30,
                "Original OnEnd computes the caster's 70% speed before removing the buff at the second preparation.");
        }

        private static void CheckAllies()
        {
            var test = new Fixture(Player(9, 50004, spirit: 30), Player(14, 0), Player(5, 0, slot: 1));
            (Vector2Int ally, Vector2Int caster) = test.AdjacentPair(new Vector2Int(4, 0));
            test.Place(0, caster);
            test.Place(1, ally);
            test.Place(2, test.Piece(2).Location != ally && test.Piece(2).Location != caster
                ? test.Piece(2).Location : test.GroundCells.First(cell => cell != caster && cell != ally));
            test.Activate(0);
            test.Action(1, 22);
            test.Action(2, 73);
            Require(test.Board.GetLegalTalentTargets().Contains(ally) && test.Board.TryUseTalent(ally) &&
                test.Board.LastTalent.Targets.Count == 2 && test.Piece(0).Spirit == 0 && test.Piece(0).ActionValue == 0
                && test.Piece(1).ActionValue == 54 && test.Piece(2).ActionValue == 73 && test.Random.Floats == 2,
                "50004 must affect every living ally, even beyond 3.5 tiles. Support rating 8 adds 32, and the caster ends its action.");
            test.Activate(0);
            Require(!test.Board.TryUseTalent(ally) && test.Board.GetLegalTalentTargets().Count == 0 && test.Random.Floats == 2,
                "50004 must not cast again with no available spirit.");
        }

        private static void CheckCrazyPinkCollision(uint talent, int firstAbility, int secondAbility, float secondChange)
        {
            var test = new Fixture(Player(4, talent), Player(14, 0));
            test.ArrangeAdjacent(new Vector2Int(2, 0));
            test.Activate(0);
            Require(test.Board.GetLegalTalentTargets().Count == 0 && !test.Board.TryUseTalent(test.Piece(1).Location),
                "CrazyPink's collision must reject enemies two tiles away.");
            test.ArrangeAdjacent(Vector2Int.one);
            test.Action(1, 60);
            Require(test.Board.TryUseTalent(test.Piece(1).Location) && test.Board.LastTalent.TalentId == talent &&
                test.Board.LastTalent.SpiritCost == 50 && test.Piece(0).Spirit == 0 &&
                test.Piece(1).ActionValue == 12 && test.Random.Floats == 4,
                "The diagonal collision must spend 50 spirit and roll once for damage, action loss and both modifiers.");
            CheckDamage(test, talent, 6 * 1.2f, baseDamage: 100);
            CheckModifiers(-18, secondChange);
            test.Activate(1);
            CheckModifiers(-18, secondChange);
            Require(test.Board.EndTurn(), "The target must be able to finish its first turn with the collision modifiers.");
            test.Activate(1);
            CheckModifiers(0, 0);

            void CheckModifiers(float first, float second) =>
                Require(test.TalentAbilityChange(1, firstAbility) == first && test.TalentAbilityChange(1, secondAbility) == second,
                    "The original target attributes must remain affected until the second turn preparation.");
        }

        private static void CheckAcGameDefense()
        {
            var test = new Fixture(Player(14, 35301), Player(4, 0));
            test.ArrangeAdjacent(Vector2Int.right);
            test.Activate(0);
            Require(test.Board.GetLegalTalentTargets().SequenceEqual(new[] { test.Piece(0).Location }) &&
                test.Board.TryUseTalent(test.Piece(0).Location) && test.Piece(0).Spirit == 0 && test.Random.Floats == 1,
                "ACGame defense must target only the caster and spend 50 spirit, sampling once.");
            for (int action = 0; action < 2; action++)
            {
                Require(test.TalentAbilityChange(0, 3) == 30 + 7 * 10,
                    "ACGame defense must increase physical defense by the authored tank-rating formula.");
                test.Activate(0);
                Require(test.Board.EndTurn(), "The talent caster must be able to take its next action.");
            }
            Require(test.TalentAbilityChange(0, 3) == 0 && test.TalentAbilityChange(0, 4) == 0,
                "The physical defense ends after the original two preparations, with magic resistance unchanged.");
        }

        private static void CheckAcGameShift(uint talent, int hero, int rating)
        {
            var test = new Fixture(Player(hero, talent), Player(14, 0));
            test.ArrangeAdjacent(new Vector2Int(4, 0));
            test.Activate(0);
            Require(!test.Board.TryUseTalent(test.Piece(1).Location), "ACGame shift must reject a target beyond three tiles.");
            test.ArrangeAdjacent(new Vector2Int(3, 0));
            test.Health(1, 5000);
            Vector2Int from = test.Piece(0).Location;
            bool used = test.Board.TryUseTalent(test.Piece(1).Location);
            var shifted = test.Piece(0);
            Require(used && test.Board.LastTalent.TalentId == talent && shifted.Spirit == 0 &&
                shifted.Location != from && test.Random.Floats == 2 && test.Random.Integers == 1 && shifted.ActionValue == 0,
                $"Talent {talent} must use both effects without the kill rider. Used {used}, " +
                $"shifted {from} -> {shifted.Location}, spirit {shifted.Spirit}, rng {test.Random.Floats}/{test.Random.Integers}, " +
                $"initial action {shifted.ActionValue}.");
            CheckDamage(test, talent, rating * 1.8f, baseDamage: 250);

            var lethal = new Fixture(Player(hero, talent), Player(14, 0));
            lethal.ArrangeAdjacent(Vector2Int.right);
            lethal.Health(1, 1);
            lethal.Activate(0);
            Require(lethal.Board.TryUseTalent(lethal.Piece(1).Location) && lethal.Board.LastAttack.Killed &&
                lethal.Piece(0).ActionValue == 80 && lethal.Board.Outcome?.WinnerSide == 0 &&
                lethal.Random.Floats == 2 && lethal.Random.Integers == 0,
                "Killing with the original shift talent must reset the caster to 80 without an extra random roll.");
        }

        private static void CheckIBoxTalents()
        {
            var caster = new Fixture(Player(2, 45301), Player(14, 0));
            caster.ArrangeAdjacent(Vector2Int.one);
            caster.Activate(0);
            Require(!caster.Board.TryUseTalent(caster.Piece(1).Location), "IBOX talent 45301 must reject a diagonal outside range 1.");
            caster.ArrangeAdjacent(Vector2Int.right);
            caster.Health(1, 5000);
            caster.Action(1, 35);
            Require(caster.Board.TryUseTalent(caster.Piece(1).Location) && caster.Piece(0).Spirit == 0 &&
                caster.Piece(1).ActionValue == 25 && caster.Random.Floats == 2,
                "45301 must spend 50 spirit and apply its distinct -10 action effect.");
            CheckDamage(caster, 45301, 8 * 1.5f, baseDamage: 125);

            var support = new Fixture(Player(9, 55301), Player(14, 0), Player(5, 0, slot: 1));
            var (ally, source) = support.AdjacentPair(new Vector2Int(5, 0));
            support.Place(0, source);
            support.Place(1, ally);
            support.Place(2, support.GroundCells.First(cell => cell != source && cell != ally));
            support.Activate(0);
            support.Action(1, 20);
            support.Action(2, 60);
            Require(support.Board.TryUseTalent(ally) && support.Piece(0).Spirit == 0 &&
                support.Piece(1).ActionValue == 84 && support.Piece(2).ActionValue == 60 &&
                support.Random.Floats == 2 && support.Board.LastAttack == null,
                "55301 must give each living ally support rating x8 action, without hitting the opposing side or applying damage.");
        }

        private static void CheckCityFinal()
        {
            foreach (var (id, hero, draws) in new[] { (55401u, 9, 1), (25401u, 14, 4), (15001u, 4, 3), (45401u, 5, 3) })
            {
                var test = new Fixture(Player(hero, id), Player(14, 0, slot: 3));
                test.ArrangeAdjacent(Vector2Int.right);
                test.Activate(0);
                test.Health(1, 5000);
                test.Action(1, 80);
                Require(test.Board.ActiveTalentCost == 50 && test.Board.TryUseTalent(test.Piece(1).Location) &&
                    test.Piece(0).Spirit == 0 && test.Random.Floats == draws,
                    $"City final talent {id} should resolve {draws} original rolls for one enemy.");
                if (id == 55401)
                    Require(test.Piece(1).Health == 5000, "The support ability must not deal direct damage.");
                else
                    Require(test.Board.LastAttack?.SkillId == id && test.Piece(1).Health < 5000,
                        $"City final attack {id} did not resolve.");
                if (id == 45401)
                    Require(test.Piece(0).ActionValue == 20, "45401 must reset the caster to 20.");
            }
        }

        private static void CheckDamage(Fixture test, uint talent, float roleFactor, int target = 1, float baseDamage = 50)
        {
            var caster = test.Piece(0);
            var enemy = test.Piece(target);
            bool magic = (bool)typeof(LegacyCareerChessCombatStats).GetProperty("IsMagic", Instance)
                .GetValue(caster.Participant.Combat);
            float power = baseDamage + (Stat(caster, 1) + Stat(caster, 2)) * roleFactor;
            float damage = power * (100 / (100 + Stat(enemy, magic ? 4 : 3) * (1 - Stat(caster, magic ? 6 : 5))));
            Require(test.Board.LastAttack is { } hit && hit.SkillId == talent && Mathf.Abs(hit.Damage - damage) < 0.001f,
                $"Talent {talent} must use its own authored total-attack formula and ordinary physical/magic mitigation without type restraint.");
        }

        private static float Stat(LegacyCareerChessPiece piece, int index) =>
            (float)typeof(LegacyCareerChessCombatStats).GetMethod("Ability", Instance)
                .Invoke(piece.Participant.Combat, new object[] { index, piece.HeroLevel });

        private static LegacyCareerChessParticipant Player(int hero, uint talent, int slot = 0, bool isManual = true,
            float spirit = 50, float reserve = 0)
        {
            var combat = LegacyCareerChessCombatStats.LoadOriginal(hero, 1, 401, 0, 0);
            return new LegacyCareerChessParticipant(hero, hero, slot, new[] { 0, 0, 0, 100, 0, 0 }, 0, 0,
                0, 0, 30, combat.MoveRange, combat.MaximumHealth, isManual, combat,
                talent, spirit, spiritReserve: reserve);
        }

        private sealed class Fixture
        {
            internal readonly LegacyCareerChessBoard Board;
            internal readonly AuditRandom Random = new();
            private readonly IList actors;
            internal readonly Vector2Int[] GroundCells;

            internal Fixture(LegacyCareerChessParticipant caster, LegacyCareerChessParticipant enemy,
                LegacyCareerChessParticipant otherAlly = null, LegacyCareerChessParticipant otherEnemy = null)
            {
                Board = new LegacyCareerChessBoard(Random, new LegacyCareerChessEventInput(LegacyCareerChessEventKind.Teamfight,
                    0, 0, otherAlly == null ? new[] { caster } : new[] { caster, otherAlly },
                    otherEnemy == null ? new[] { enemy } : new[] { enemy, otherEnemy }));
                var frame = Board.Capture();
                actors = (IList)typeof(LegacyCareerChessBoard).GetField("actors", Instance).GetValue(Board);
                GroundCells = Enumerable.Range(0, frame.Width * frame.Height)
                    .Where(index => frame.Tiles[index] == LegacyCareerChessTile.Ground)
                    .Select(index => new Vector2Int(index % frame.Width, index / frame.Width)).ToArray();
                Random.Running = true;
            }

            internal bool Ground(Vector2Int location) => GroundCells.Contains(location);
            internal LegacyCareerChessPiece Piece(int index) => Board.Capture().Pieces[index];
            internal void Place(int index, Vector2Int location) => Set(index, "Location", location);
            internal void Action(int index, float value) => Set(index, "Action", value);
            internal void Health(int index, float value) => Set(index, "Health", value);
            internal float Speed(int index) => (float)Field(index, "ActionSpeed").GetValue(actors[index]);
            internal float TalentAbilityChange(int index, int ability) =>
                (float)typeof(LegacyCareerChessBoard).GetMethod("TalentAdjustedAbility", Instance)
                    .Invoke(Board, new[] { actors[index], ability, 0f });

            internal float Absorb(int index, float damage, bool magic) =>
                (float)typeof(LegacyCareerChessBoard).GetMethod("DamageAfterTalentShields", Instance)
                    .Invoke(Board, new[] { actors[index], damage, magic });

            internal (Vector2Int Target, Vector2Int Origin) AdjacentPair(Vector2Int offset)
            {
                Vector2Int target = GroundCells.First(cell => Ground(cell + offset));
                return (target, target + offset);
            }

            internal void ArrangeAdjacent(Vector2Int offset)
            {
                var (target, origin) = AdjacentPair(offset);
                Place(0, origin);
                Place(1, target);
            }

            internal void Activate(int index)
            {
                for (int position = 0; position < actors.Count; position++)
                    Action(position, position == index ? 100 : 0);
                for (int step = 0; step < 3 && Board.Capture().ActivePiece == null; step++)
                    Board.Advance(0);
                Require(Board.Capture().ActiveIndex == index, "The test fixture could not enter the actual action queue.");
            }

            private FieldInfo Field(int index, string name) => actors[index].GetType().GetField(name, Instance);
            private void Set(int index, string name, object value) => Field(index, name).SetValue(actors[index], value);
        }

        private sealed class AuditRandom : System.Random
        {
            internal bool Running;
            internal int Floats;
            internal int Integers;

            internal AuditRandom() : base(1729) { }
            public override int Next()
            {
                if (!Running)
                    return base.Next();
                Integers++;
                return 0;
            }

            public override double NextDouble()
            {
                if (!Running)
                    return base.NextDouble();
                Floats++;
                return 0.25;
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
