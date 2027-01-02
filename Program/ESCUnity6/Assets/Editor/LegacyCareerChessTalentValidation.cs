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
            LegacyCareerPracticeMatchValidation.RunStarterTalents();
            CheckTalentCaptions();
            CheckSkillMatchups();
            CheckHeroLinks();
            CheckGoldBonuses();
            CheckAreaPreview(false);
            CheckAreaPreview(true);
            CheckTalentTechniques();
            CheckRoleAttributes(false);
            CheckRoleAttributes(true);
            CheckRetreatAfterTalent();
            CheckDangerExit();
            CheckTowerExit();
            CheckDefense();
            CheckCoachDefense();
            CheckActionLossAndReserve();
            CheckDamageAttributes();
            CheckShiftAndEviction();
            CheckSpeedBuff();
            CheckAllies();
            CheckGlobalCastRange();
            CheckCrazyPinkCollision(25201, 1, 2);
            CheckCrazyPinkCollision(25202, 3, 4);
            CheckReleasedTechniques();
            CheckAcGameDefense();
            CheckAcGameShift(15301, 3, 6);
            CheckAcGameShift(15302, 2, 8);
            CheckIBoxTalents();
            CheckCityFinal();
            CheckRelationshipTalents();
            CheckAutomaticTalentTargets();
            Debug.Log("Original FFG, CrazyPink, ACGame, IBOX and LG chess talents passed, including defence, action effects, kill reset and the coach relation talent.");
        }

        private static void CheckSkillMatchups()
        {
            // Same AD/AP tag, different skill types and vice versa. Neither attacker has a link with hero 14.
            foreach (var (attack, defense, factor) in new[]
            {
                (301u, 101u, 1.2f), (101u, 201u, 1.2f), (201u, 301u, 1.2f),
                (102u, 301u, .9f), (202u, 102u, .9f), (302u, 201u, .9f),
                (101u, 102u, 1f), (201u, 402u, 1f), (401u, 301u, 1f), (402u, 901u, 1f),
                (102u, 901u, 1.2f), (201u, 901u, 1.2f), (301u, 901u, 1.2f), (901u, 301u, 1f)
            })
            {
                bool magic = attack % 2 == 0;
                var fight = new Fixture(Player(magic ? 1 : 4, 0, attack: attack), Player(14, 0, attack: defense));
                fight.ArrangeAdjacent(Vector2Int.right);
                fight.Activate(0);
                var caster = fight.Piece(0);
                var target = fight.Piece(1);
                float power = attack == 901 ? 4.8f * (Stat(caster, 1) + Stat(caster, 2)) :
                    Stat(caster, magic ? 2 : 1) * (attack is 401 or 402 ? 2.5f : 5.5f);
                var inspect = typeof(LegacyCareerChessBoard).GetMethod("InspectAttack", Instance);
                (float Power, float Factor, bool Magic) Preview() =>
                    ((float, float, bool))inspect.Invoke(fight.Board, new object[] { 0 });
                var preview = Preview();
                Require(preview.Magic == magic && Mathf.Abs(preview.Power - power) < .001f &&
                    Preview() == preview && fight.Board.LastAttack == null,
                    $"Skill {attack} should preview unmitigated power before targeting.");
                float expected = power * factor * 100 / (100 + Stat(target, magic ? 4 : 3));
                Require(expected > 0 && fight.Board.TryAttack(target.Location) && fight.Board.LastAttack.SkillId == attack &&
                    Mathf.Abs(fight.Board.LastAttack.Damage - expected) < .001f,
                    $"Skill {attack} against {defense} must use its own power and matchup multiplier {factor}.");
            }
        }

        private static void CheckHeroLinks()
        {
            // Hero 16 gains penetration from 5. Hero 14 gains armor from 29.
            var fight = new Fixture(Player(16, 0), Player(14, 0), Player(5, 0, 1), Player(29, 0, 1));
            var (target, origin) = fight.AdjacentPair(Vector2Int.right);
            var spare = fight.GroundCells.Where(cell => cell != target && cell != origin).Take(2).ToArray();
            fight.Place(0, origin);
            fight.Place(1, spare[0]);
            fight.Place(2, target);
            fight.Place(3, spare[1]);
            fight.Activate(0);
            float armor = Stat(fight.Piece(2), 3);
            float pierce = Stat(fight.Piece(0), 5) + .08f;
            float power = Stat(fight.Piece(0), 1) * 2.5f; // Skill 401 uses B6 at zero stars.
            bool HasLink(int index, int hero)
            {
                var visible = (IEnumerable)typeof(LegacyCareerChessBoard).GetMethod("InspectEffects", Instance)
                    .Invoke(fight.Board, new object[] { index });
                return visible.Cast<object>().Any(effect => effect.GetType().GetField("Item5").GetValue(effect).ToString() == "HeroLink" &&
                    (int)effect.GetType().GetField("Item6").GetValue(effect) == hero);
            }
            Require(HasLink(2, 29) && HasLink(0, 5) &&
                Mathf.Approximately(Read(fight, 2, 3), armor + 40) &&
                Mathf.Approximately(Read(fight, 0, 5), pierce) && fight.Random.Floats == 0,
                "Inspecting the two active hero links must not draw random numbers.");
            Require(fight.Board.TryAttack(target) && Mathf.Abs(fight.Board.LastAttack.Damage -
                power * 100 / (100 + (armor + 40) * (1 - pierce))) < .001f,
                "The live attack must apply both armor and penetration once.");
            fight.Place(2, spare[1]);
            fight.Place(3, target);
            fight.Health(3, 1);
            fight.Activate(0);
            Require(fight.Board.TryAttack(target) && fight.Board.LastAttack.Killed &&
                Mathf.Approximately(Read(fight, 2, 3), armor) && !HasLink(2, 29) && HasLink(0, 5),
                "Killing hero 29 must clear hero 14's armor and its marker without affecting the other side.");

            var linked = new Fixture(Player(4, 0), Player(15, 0), Player(26, 0, 1));
            var pair = linked.AdjacentPair(Vector2Int.right);
            linked.Place(0, pair.Origin);
            linked.Place(1, linked.GroundCells.First(cell => cell != pair.Origin && cell != pair.Target));
            linked.Place(2, pair.Target);
            linked.Activate(0);
            float ad = Stat(linked.Piece(0), 1);
            float defense = Stat(linked.Piece(2), 3);
            Require(Mathf.Approximately(Read(linked, 0, 1), ad + 16 - 10) &&
                linked.Board.TryAttack(pair.Target) &&
                Mathf.Abs(linked.Board.LastAttack.Damage - ad * 2.5f * 100 / (100 + defense)) < .001f,
                "The panel combines ally and enemy links. The original basic skill reads base AD.");
        }

        private static void CheckGoldBonuses()
        {
            // The killer gets 250 plus 100 participation gold. XP is applied first.
            var fight = new Fixture(Player(4, 0, gold: 650), Player(14, 0), otherEnemy: Player(15, 0, 1));
            var pair = fight.AdjacentPair(Vector2Int.right);
            var spare = fight.GroundCells.First(cell => cell != pair.Origin && cell != pair.Target);
            fight.Place(0, pair.Origin);
            fight.Place(1, pair.Target);
            fight.Place(2, spare);
            fight.Health(1, 1);
            fight.Activate(0);
            Require(Mathf.Approximately(Read(fight, 0, 1), Stat(fight.Piece(0), 1) + 12 - 10) &&
                fight.Board.TryAttack(pair.Target) && fight.Board.LastAttack.Killed,
                "Entry gold must apply before the first hit.");
            fight.Place(1, spare);
            fight.Place(2, pair.Target);
            fight.Activate(0);
            float ad = Stat(fight.Piece(0), 1) + 12 + 9;
            float defense = Stat(fight.Piece(2), 3);
            Require(Mathf.Approximately(Read(fight, 0, 1), ad - 10) &&
                fight.Board.TryAttack(pair.Target) &&
                Mathf.Abs(fight.Board.LastAttack.Damage - ad * 2.5f * 100 / (100 + defense)) < .001f,
                "At exactly 1000 gold the next hit must use both steps once, without the panel-only enemy penalty.");

            var hp = new Fixture(Player(4, 0, gold: 1650), Player(14, 0), otherEnemy: Player(15, 0, 1));
            hp.Place(0, pair.Origin);
            hp.Place(1, pair.Target);
            hp.Place(2, spare);
            hp.Health(1, 1);
            hp.Activate(0);
            Require(hp.Board.TryAttack(pair.Target) && hp.Board.LastAttack.Killed &&
                Mathf.Approximately(hp.Piece(0).MaximumHealth, Stat(hp.Piece(0), 0)),
                "Crossing the HP step after a level-up must not heal or change the active HP pool.");
            hp.Place(1, spare);
            hp.Place(2, pair.Target);
            hp.Health(2, 1);
            hp.Activate(0);
            Require(hp.Board.TryAttack(pair.Target) && hp.Board.LastAttack.Killed &&
                Mathf.Approximately(hp.Piece(0).MaximumHealth, Stat(hp.Piece(0), 0) + 288),
                "The next level must incorporate the prior HP step once.");

            var pen = new Fixture(Player(1, 0, gold: 8000), Player(14, 0));
            Require(Mathf.Approximately(Read(pen, 0, 6), .13f) &&
                Mathf.Approximately(Read(pen, 0, 2), Stat(pen.Piece(0), 2) + 58),
                "The shipped 8000-gold step is 13 percent, with both AP steps stacked.");
            var older = new Fixture(Player(1, 0, gold: 8000, releasedBalance: false), Player(14, 0));
            Require(Read(older, 0, 6) == 1, "An earlier battle must retain its raw penetration term and cap.");
            foreach (int id in new[] { 23, 29 })
            {
                var flat = new Fixture(Player(id, 0, gold: 2000), Player(14, 0));
                Require(Mathf.Approximately(Read(flat, 0, 1), Stat(flat.Piece(0), 1) + .07f) &&
                    Mathf.Approximately(Read(flat, 0, 5), Stat(flat.Piece(0), 5)),
                    "The first gold step targets AD, despite the original penetration caption.");
            }
        }

        private static float Read(Fixture fixture, int index, int ability)
        {
            object stats = typeof(LegacyCareerChessBoard).GetMethod("InspectCombat", Instance)
                .Invoke(fixture.Board, new object[] { fixture.Piece(index) });
            return (float)stats.GetType().GetField("Item" + ability).GetValue(stats);
        }

        private static void CheckTalentCaptions()
        {
            const string key = "ESC2027.Language";
            bool had = PlayerPrefs.HasKey(key);
            int previous = PlayerPrefs.GetInt(key);
            try
            {
                var type = typeof(LegacyCareerChessBoard).Assembly.GetType("ESportsClub.Club.LegacyPlayerCareerDraftRules+Talent", true);
                var talent = Activator.CreateInstance(type, true);
                var id = type.GetField("id", Instance);
                var name = type.GetField("name", Instance);
                var caption = type.GetProperty("DisplayName", Instance);
                var characters = type.GetField("characters", Instance);
                var requirement = type.Assembly.GetType("ESportsClub.Club.LegacyPlayerCareer", true)
                    .GetMethod("TalentRequirement", BindingFlags.Static | BindingFlags.NonPublic);
                string Describe(params int[] classes)
                {
                    characters.SetValue(talent, classes);
                    return (string)requirement.Invoke(null, new[] { talent });
                }
                var inspect = type.Assembly.GetType("ESportsClub.Club.LegacyCareerPracticeEncounterView", true)
                    .GetMethod("TalentText", BindingFlags.Static | BindingFlags.NonPublic);
                string Preview(LegacyCareerChessParticipant actor) => (string)inspect.Invoke(null, new object[] { actor });
                PlayerPrefs.SetInt(key, 1);
                string manual = Preview(Player(3, 40001, reserve: 10));
                string automatic = Preview(Player(3, 40001, isManual: false, reserve: 10));
                Require(manual.Contains("Enemies around the target") && manual.Contains("Range 2.5 tiles · Radius 1.5 tiles") &&
                    Preview(Player(9, 50004)).Contains("All allies · Range 3.5 tiles") &&
                    Preview(Player(9, 50004, isManual: false)).Contains("All allies · Global") &&
                    Preview(Player(4, 29003)).Contains("All enemies · Range 1.5 tiles") &&
                    manual.Contains("Spirit cost 50") && !manual.Contains("reserve") && !manual.Contains("Not enough") &&
                    automatic.Contains("Auto reserve 10 spirit") && automatic.Contains("Not enough spirit available") &&
                    Preview(Player(3, 0)) == "No talent equipped",
                    "The pre-battle comparison must distinguish manual range, AI spirit reserve and empty talent slots.");
                Require(Describe(0) == "" && Describe(6) == "Requires Support" &&
                    Describe(4, 0, 6, 4) == "Requires Tank + Support",
                    "All required hero classes must be visible once. Zero is unrestricted.");
                PlayerPrefs.SetInt(key, 0);
                Require(Preview(Player(3, 40001)).Contains("射程 2.5 格 · 半径 1.5 格") &&
                    Preview(Player(9, 50004)).Contains("全体友方 · 射程 3.5 格") &&
                    Preview(Player(9, 55301)).Contains("全体友方 · 射程 4 格") &&
                    Preview(Player(4, 29003, isManual: false)).Contains("全体敌方 · 全场") &&
                    Preview(Player(3, 0)) == "未装备天赋", "Chinese inspection must use the same area and global target rules.");
                Require(Describe() == "" && Describe(6) == "需要辅助英雄" && Describe(4, 0, 6, 4) == "需要坦克和辅助英雄",
                    "Changing the class labels must keep the original conjunctive requirements.");
                foreach (int value in new[] { 5004, 50004, 30003, 10010, 40009, 20006, 15001, 15301, 15302, 19001,
                    25201, 25202, 25401, 29001, 29002, 29003, 35301, 45301, 45401, 49001, 55301, 55401, 59001 })
                {
                    id.SetValue(talent, value);
                    name.SetValue(talent, "原文");
                    PlayerPrefs.SetInt(key, 1);
                    string translated = (string)caption.GetValue(talent);
                    Require(!string.IsNullOrEmpty(translated) && translated.All(letter => letter < 128) &&
                        (value is not (5004 or 50004) || translated == "Quiet Song"), "Missing English talent name.");
                    PlayerPrefs.SetInt(key, 0);
                    Require((string)caption.GetValue(talent) == "原文" && (int)id.GetValue(talent) == value,
                        "Switching languages must preserve the original talent name and ID.");
                }
            }
            finally
            {
                if (had) PlayerPrefs.SetInt(key, previous);
                else PlayerPrefs.DeleteKey(key);
            }
        }

        private static IList PreviewEffects(Fixture fixture, uint id) =>
            (IList)typeof(LegacyCareerChessBoard).GetMethod("PreviewTalentEffects", Instance)
                .Invoke(fixture.Board, new object[] { 0, id });

        private static void CheckAutomaticTalentTargets()
        {
            Fixture Fight(uint id, bool manual = false, bool current = true)
            {
                var fight = new Fixture(Player(id == 10004 ? 3 : 9, id, isManual: manual), Player(14, 0),
                    Player(4, 0, 1), originalAutoTargets: current);
                Vector2Int center = fight.GroundCells.First(cell =>
                    fight.Ground(cell + Vector2Int.left) && fight.Ground(cell + Vector2Int.right));
                fight.Place(0, center);
                fight.Place(1, center + Vector2Int.left);
                fight.Place(2, center + Vector2Int.right);
                fight.Health(1, 1);
                fight.Activate(0);
                return fight;
            }

            var thrust = Fight(10004);
            Require(thrust.Board.GetLegalTalentTargets().SequenceEqual(new[] { thrust.Piece(2).Location }) &&
                thrust.Board.PreviewTalentTargets(thrust.Piece(1).Location).Count == 0 &&
                thrust.Board.TryAutoTurn() && thrust.Board.LastTalent?.TalentId == 10004 &&
                thrust.Board.LastAttack?.TargetSide == 1 && thrust.Piece(1).Health == 1 && thrust.Piece(0).Spirit == 0,
                "Automatic Triangle Thrust must ignore the wounded ally and strike the adjacent enemy.");
            var shield = Fight(50007);
            Require(shield.Board.GetLegalTalentTargets().Count == 0 && shield.Board.TryAutoTurn() &&
                shield.Board.LastTalent == null && shield.Board.LastAttack?.TargetSide == 1 &&
                shield.Piece(0).Spirit == 50 && shield.Absorb(1, 1, false) == 1,
                "An empty automatic Friend intersection must fall back to a regular attack without spending spirit.");

            foreach (uint id in new uint[] { 10004, 50007 })
            {
                var manual = Fight(id, manual: true);
                Vector2Int ally = manual.Piece(1).Location;
                Require(manual.Board.GetLegalTalentTargets().Contains(manual.Piece(0).Location) &&
                    manual.Board.PreviewTalentTargets(ally).SequenceEqual(new[] { ally }) &&
                    manual.Board.TryUseTalent(ally) && manual.Board.LastTalent.Targets.Single() == ally,
                    $"Manual talent {id} must retain both the caster and their ally as valid targets.");
                var previous = Fight(id, current: false);
                Require(previous.Board.TryAutoTurn() && previous.Board.LastTalent?.TalentId == id &&
                    previous.Board.LastTalent.Targets.Single() == previous.Piece(1).Location &&
                    (id == 10004 ? previous.Piece(1).Health == 0 : previous.Absorb(1, 1, false) == 0),
                    $"Earlier automatic commands for {id} must reproduce the prior ally target and effect.");
            }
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
                int rolls = test.Random.Floats;
                var preview = PreviewEffects(test, id);
                var catalog = (IList)typeof(LegacyCareerChessBoard)
                    .GetMethod("PreviewHeroTalent", BindingFlags.Static | BindingFlags.NonPublic)
                    .Invoke(null, new object[] { hero, 1, id });
                Require(catalog.Cast<object>().SequenceEqual(preview.Cast<object>()),
                    $"Talent {id} must show the same values in preparation and on a level-one board without gold or techniques.");
                Require(preview.Count > 0 && (id != 10010 || preview.Count == 5) &&
                    test.Random.Floats == rolls && test.Board.LastTalent == null && test.Piece(0).Spirit == 50,
                    $"Relationship talent {id} must preview all effects without committing a cast.");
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
            float? RemainingShield()
            {
                var effects = (IEnumerable)typeof(LegacyCareerChessBoard).GetMethod("InspectEffects", Instance)
                    .Invoke(shield.Board, new object[] { 0 });
                foreach (object effect in effects)
                    if (effect.GetType().GetField("Item1").GetValue(effect).ToString() == "MagicShield")
                        return (float)effect.GetType().GetField("Item3").GetValue(effect);
                return null;
            }
            Require(shield.Board.TryUseTalent(shield.Piece(0).Location) && RemainingShield() == 2 &&
                    shield.Absorb(0, 4, false) == 4 && RemainingShield() == 2 &&
                    shield.Absorb(0, 1, true) == 0 && RemainingShield() == 1 &&
                    shield.Absorb(0, 1, true) == 1 && RemainingShield() == null && shield.Absorb(0, 5, true) == 5,
                "30002 must preserve the release's magic-only capacity of two and its equality branch.");

            var support = new Fixture(Player(9, 50005), Player(14, 0), otherEnemy: Player(4, 0, slot: 1));
            support.ArrangeAdjacent(Vector2Int.right);
            support.Place(2, support.GroundCells.First(cell => (support.Piece(0).Location - cell).sqrMagnitude > 3.5f * 3.5f));
            support.Activate(0);
            support.Action(1, 66);
            support.Action(2, 72);
            Require(support.Board.PreviewTalentTargets(support.Piece(2).Location).Count == 0 &&
                support.Board.PreviewTalentTargets(support.Piece(1).Location)
                    .SequenceEqual(new[] { support.Piece(1).Location, support.Piece(2).Location }) &&
                support.Random.Floats == 0, "50005 must distinguish the nearby cast target from the global effect.");
            Require(!support.Board.GetLegalTalentTargets().Contains(support.Piece(2).Location) &&
                !support.Board.TryUseTalent(support.Piece(2).Location), "50005 requires an in-range manual target to start the cast.");
            Require(support.Board.TryUseTalent(support.Piece(1).Location) &&
                support.Board.LastTalent.Targets.Count == 2 && support.Piece(1).ActionValue == 34 &&
                support.Piece(2).ActionValue == 40 && support.Random.Floats == 2,
                "50005 must reach both living enemies and independently apply the authored 4× support-rating action loss.");
            Debug.Log("Original relationship chess talents passed: 25 new casts, targeted movement lock, death reset, typed shields, and all-enemy action loss.");
        }

        private static void CheckAreaPreview(bool talentTechniques)
        {
            var test = new Fixture(Player(3, 40001, attack: 301, effect: 40401016), Player(14, 0),
                Player(9, 0, slot: 1), Player(4, 0, slot: 1), talentTechniques: talentTechniques);
            // The second enemy is outside the cast range but inside the area. An adjacent ally is excluded.
            var center = test.GroundCells.First(cell => test.Ground(cell - 2 * Vector2Int.right) &&
                test.Ground(cell + Vector2Int.right) && test.Ground(cell + Vector2Int.up));
            var outer = center + Vector2Int.right;
            test.Place(0, center - 2 * Vector2Int.right);
            test.Place(1, center + Vector2Int.up);
            test.Place(2, center);
            test.Place(3, outer);
            test.Activate(0);
            test.Health(2, 5000);
            test.Health(3, 5000);
            test.Action(2, 66);
            test.Action(3, 72);
            var board = test.Board;
            var preview = board.PreviewTalentTargets(center);
            Require(board.GetLegalTalentTargets().SequenceEqual(new[] { center }) &&
                preview.SequenceEqual(new[] { center, outer }) && board.PreviewTalentTargets(outer).Count == 0 &&
                board.PreviewTalentTargets(test.Piece(1).Location).Count == 0 &&
                board.PreviewTalentTargets(center).SequenceEqual(preview) && !board.TryUseTalent(outer) &&
                board.LastTalent == null && test.Random.Floats == 0 && test.Random.Integers == 0 &&
                test.Piece(0).Spirit == 50 && test.Piece(2).ActionValue == 66 && test.Piece(3).Health == 5000,
                "Hover and rejected clicks must leave spirit, rolls, health and action untouched.");
            Require(board.TryUseTalent(center) && board.LastTalent.Targets.SequenceEqual(preview) &&
                test.Piece(0).Spirit == 0 && test.Piece(2).ActionValue == (talentTechniques ? 6 : 46) &&
                test.Piece(3).ActionValue == 52 && test.Random.Floats == (talentTechniques ? 5 : 4) &&
                board.PreviewTalentTargets(center).Count == 0,
                "40001 hits both previewed recipients. Only the selected enemy may trigger General's Order.");
        }

        private static void CheckTalentTechniques()
        {
            // 20001 itself lowers action by 60. The pre-action condition must see the old value.
            foreach (int action in new[] { 60, 61 })
            {
                var before = new Fixture(Player(4, 20001, attack: 101, effect: 40402016), Player(14, 0));
                before.ArrangeAdjacent(Vector2Int.right);
                before.Activate(0);
                before.Action(1, action);
                Require(before.Board.TryUseTalent(before.Piece(1).Location) &&
                    before.Random.Floats == (action == 60 ? 4 : 2) && before.Piece(1).ActionValue == action - 60,
                    "Only an eligible pre-action technique may sample its two authored effects.");
            }

            var automatic = new Fixture(Player(4, 20001, isManual: false, attack: 301, effect: 40401016), Player(14, 0));
            automatic.ArrangeAdjacent(Vector2Int.right);
            automatic.Activate(0);
            automatic.Action(1, 80);
            Require(automatic.Board.TryAutoTurn() && automatic.Board.LastTalent?.TalentId == 20001 &&
                automatic.Piece(1).ActionValue == -20 && automatic.Piece(0).Spirit == 0,
                "Automatic casts must use the same post-attack technique as manual casts.");

            var friend = new Fixture(Player(9, 50007, effect: 40404017), Player(14, 0), Player(4, 0, 1));
            friend.ArrangeAdjacent(Vector2Int.right);
            friend.Place(2, friend.GroundCells.First(cell => cell != friend.Piece(0).Location && cell != friend.Piece(1).Location));
            friend.Activate(0);
            friend.Action(1, 35);
            Require(!friend.Board.TryUseTalent(friend.Piece(2).Location) && friend.Random.Floats == 0 &&
                friend.Board.TryUseTalent(friend.Piece(1).Location) && friend.Piece(1).ActionValue == 65,
                "An ally relationship talent must trigger the equipped friendly action bonus once.");

            var kill = new Fixture(Player(3, 15301, attack: 101, effect: 40402015), Player(14, 0));
            kill.ArrangeAdjacent(Vector2Int.right);
            kill.Health(1, 1);
            kill.Activate(0);
            Require(kill.Board.TryUseTalent(kill.Piece(1).Location) && kill.Board.LastAttack.Killed &&
                kill.Piece(0).ActionValue == 50 && kill.Random.Floats == 3,
                "A post-kill technique must install the final reset after the talent's own 80.");
        }

        // Two manual survivors must leave independently after an actual finishing hit.
        internal static LegacyCareerChessBoard ClearedGank(bool quickPass = false)
        {
            var test = new Fixture(Player(4, 0, isManual: !quickPass), Player(14, 0, isManual: !quickPass),
                Player(23, 0, 1, isManual: !quickPass), kind: LegacyCareerChessEventKind.Gank, quickPass: quickPass);
            var board = test.Board;
            int x = board.Capture().Width - 2;
            var edge = test.GroundCells.Where(cell => cell.x == x && test.Ground(cell + Vector2Int.left) &&
                test.Ground(cell + Vector2Int.right)).Take(2).ToArray();
            Require(edge.Length == 2, "Two unblocked exits are required for the gank.");
            test.Place(0, edge[0]);
            test.Place(1, edge[1]);
            test.Place(2, edge[0] + Vector2Int.right);
            test.Health(2, 1);
            test.Activate(0);
            if (quickPass)
            {
                Require(board.InDanger(edge[0]) && board.TryAutoTurn() &&
                    board.Outcome is { WinnerSide: 0, AttackerEscaped: false } &&
                    board.LastAttack.Killed && !board.ClearingDanger && !board.TryAutoTurn(),
                    "Quick resolution must end at the actual kill without another tower or exit turn.");
                return board;
            }
            Require(!board.ClearingDanger && !board.GetExitMove().HasValue &&
                board.TryAttack(test.Piece(2).Location) && board.LastAttack.Killed &&
                board.ClearingDanger && board.Outcome == null, "Clearing defenders in their zone must not settle yet.");
            test.Activate(1);
            return board;
        }

        internal static LegacyCareerChessBoard TowerTurn()
        {
            var test = new Fixture(Player(4, 0), Player(14, 0), kind: LegacyCareerChessEventKind.Duel, tower: true);
            var board = test.Board;
            var edge = test.GroundCells.First(cell => board.InTowerRange(cell) &&
                test.Ground(cell + Vector2Int.left) && !board.InDanger(cell + Vector2Int.left));
            test.Place(0, edge);
            test.Place(1, test.GroundCells.First(cell => cell != edge && board.InTowerRange(cell)));
            test.Activate(0);
            return board;
        }

        private static void CheckTowerExit()
        {
            var board = TowerTurn();
            var start = board.Capture().ActivePiece;
            var begin = typeof(LegacyCareerChessBoard).GetMethod("BeginRecording", Instance);
            var capture = typeof(LegacyCareerChessBoard).GetMethod("CaptureCommands", Instance);
            Require((bool)begin.Invoke(board, new object[] { null }) && board.LastAttack is { IsTower: true } &&
                board.TowerTargetIndex == 0 && board.TowerActionValue == 0 && !board.ClearingDanger,
                "The tower must reload after firing at the manual attacker.");
            var exit = board.GetTowerExitMove();
            Require(exit.HasValue && !board.InDanger(exit.Value) && board.TryMove(exit.Value) &&
                board.TowerTargetIndex == -1 && !board.GetTowerExitMove().HasValue && board.CanUndoMove,
                "Leaving range during combat must clear the preview without ending the turn.");
            var moves = (Array)capture.Invoke(board, null);
            var restored = TowerTurn();
            Require(moves.Length == 1 && (bool)begin.Invoke(restored, new object[] { moves }) &&
                restored.TowerTargetIndex == -1 && restored.Capture().ActivePiece.Location == exit.Value &&
                restored.TryUndoMove() && restored.TowerTargetIndex == 0 && restored.GetTowerExitMove() == exit &&
                restored.Capture().ActivePiece.Health == start.Health && restored.TowerActionValue == 0,
                "Replaying the move and undoing it must restore the target without firing a second shot.");

            var pair = new Fixture(Player(4, 0), Player(14, 0), Player(5, 0, 1),
                kind: LegacyCareerChessEventKind.Gank, tower: true);
            var gank = pair.Board;
            var edge = pair.GroundCells.First(cell => gank.InTowerRange(cell) &&
                pair.Ground(cell + Vector2Int.left) && !gank.InDanger(cell + Vector2Int.left));
            pair.Place(0, edge);
            var outside = pair.GroundCells.Where(cell => !gank.InDanger(cell) && cell != edge + Vector2Int.left).Take(2).ToArray();
            pair.Place(1, outside[0]);
            pair.Place(2, outside[1]);
            pair.Activate(0);
            pair.Place(1, pair.GroundCells.First(cell => cell != edge && gank.InTowerRange(cell)));
            Require(gank.TowerTargetIndex == 0 && gank.GetTowerExitMove() is Vector2Int escape &&
                gank.TryMove(escape) && gank.TowerTargetIndex == 1 && gank.TryUndoMove() && gank.TowerTargetIndex == 0,
                "Previewing a handoff to another attacker must not replace the original lock on undo.");
        }

        private static void CheckDangerExit()
        {
            ClearedGank(quickPass: true);
            var board = ClearedGank();
            var origin = board.Capture().ActivePiece.Location;
            var exit = board.GetExitMove();
            Require(exit == origin + Vector2Int.left && board.GetLegalMoves().Contains(exit.Value) &&
                board.TryMove(exit.Value) && board.ClearingDanger && board.CanUndoMove && !board.GetExitMove().HasValue &&
                board.TryUndoMove() && board.GetExitMove() == exit && board.TryMove(exit.Value) && board.EndTurn(),
                "The first survivor needs a legal, undoable move without ending the encounter.");
            for (int i = 0; i < 10 && board.Capture().ActivePiece == null; i++)
                board.Advance(1f);
            var last = board.GetExitMove();
            Require(board.Capture().ActiveIndex == 0 && last.HasValue && board.TryMove(last.Value) &&
                board.Outcome is { WinnerSide: 0, AttackerEscaped: false } result &&
                result.Participants[0].Kills == 1 && result.Participants[0].Gold == 350 &&
                result.Participants[0].SpiritChange == 20 && result.Participants[1].StressChange == 0 &&
                !board.ClearingDanger && !board.TryUndoMove() && !board.TryRetreat(0),
                "Only the last exit wins, preserving kill rewards without a retreat penalty.");
            var underTower = new Fixture(Player(4, 0), Player(14, 0),
                kind: LegacyCareerChessEventKind.Duel, tower: true);
            var duel = underTower.Board;
            var back = underTower.GroundCells.First(cell => cell.x == 11 && duel.InTowerRange(cell) &&
                underTower.Ground(cell + Vector2Int.up) && cell.y is 3 or 4);
            underTower.Place(0, back);
            underTower.Place(1, back + Vector2Int.up);
            underTower.Health(1, 1);
            underTower.Activate(0);
            Require(duel.LastAttack is { IsTower: true } && duel.TryAttack(underTower.Piece(1).Location) &&
                duel.ClearingDanger, "Taking tower damage and killing the defender must not bypass the exit.");
            underTower.Activate(0);
            Require(duel.GetExitMove() is Vector2Int first && duel.InDanger(first) && duel.TryMove(first) &&
                duel.ClearingDanger && duel.CanUndoMove && duel.EndTurn(),
                "The tower blocks a direct exit. The first move must not settle the duel.");
            for (int turn = 0; turn < 8 && !duel.IsComplete; turn++)
            {
                underTower.Activate(0);
                Require(duel.GetExitMove() is Vector2Int next && duel.TryMove(next) && (duel.IsComplete || duel.EndTurn()),
                    "The next move must continue around the tower.");
            }
            Require(duel.Outcome is { WinnerSide: 0, AttackerEscaped: false } win &&
                win.Participants[0].SpiritChange == 30 && win.Participants[1].StressChange == 20,
                "The duel must use the normal win rewards after leaving both zones.");
            foreach (int side in new[] { 0, 1 })
            {
                var tower = new LegacyCareerChessBoard(new System.Random(1729), new LegacyCareerChessEventInput(
                    LegacyCareerChessEventKind.Duel, side, 0, new[] { Player(14, 0) }, new[] { Player(4, 0) },
                    defenderHasTower: true));
                int column = side == 0 ? 8 : 4;
                Require(tower.InTowerRange(new Vector2Int(column, 2)) &&
                    !tower.InTowerRange(new Vector2Int(column, 1)) &&
                    tower.InDefenderZone(new Vector2Int(side == 0 ? 10 : 1, 0)) &&
                    !tower.InDefenderZone(new Vector2Int(column, 2)), "Tower and safe zone must follow the attacking side.");
            }
        }

        private static void CheckRetreatAfterTalent()
        {
            var duel = new Fixture(Player(14, 0), Player(4, 0), kind: LegacyCareerChessEventKind.Duel);
            duel.Activate(0);
            Require(duel.Board.TryRetreat(0) && duel.Board.Outcome.AttackerEscaped &&
                duel.Board.Outcome.Participants.All(result => result.StressChange == 0 && result.SpiritChange == 0),
                "Conceding a duel must not award gank morale or kill bonuses.");

            var team = new Fixture(Player(14, 0), Player(4, 0));
            team.Activate(0);
            Require(team.Board.GetRetreatBlocker(0) == LegacyCareerChessRetreatBlocker.Teamfight &&
                !team.Board.TryRetreat(0) && team.Board.Capture().ActiveIndex == 0, "A teamfight cannot be conceded.");

            var test = new Fixture(Player(14, 30001), Player(4, 0), kind: LegacyCareerChessEventKind.Gank);
            test.ArrangeAdjacent(Vector2Int.right);
            test.Activate(0);
            Require(test.Board.TryUseTalent(test.Piece(0).Location), "Cast the original defensive talent before retreating.");
            test.Activate(1);
            Require(!test.Board.TryRetreat(1) && test.Board.TryAttack(test.Piece(0).Location) &&
                test.Board.LastAttack.Hit && test.Piece(0).SafeRounds == 0, "An enemy hit must reset the no-damage counter.");
            test.Activate(0);
            Require(test.Piece(0).SafeRounds == 1 && test.Board.GetRetreatBlocker(0) == LegacyCareerChessRetreatBlocker.RecentlyHurt &&
                !test.Board.TryRetreat(0) && test.Board.EndTurn(), "The first action after taking damage cannot be used to escape.");
            test.Activate(0);
            float health = test.Piece(0).Health;
            Require(test.Piece(0).SafeRounds == 2 && test.Board.TryRetreat(0) && !test.Board.TryRetreat(0) &&
                test.Board.Outcome is { AttackerEscaped: true, WinnerSide: 1 } outcome &&
                outcome.Participants[0].Health == health && outcome.Participants[0].StressChange == 20 &&
                outcome.Participants[0].SpiritChange == -50 && outcome.Participants[1].SpiritChange == 20,
                "A single gank retreat must preserve damage and talent spending and settle both sides once.");
        }

        private static void CheckRoleAttributes(bool current)
        {
            // The defender applies the one-turn armor and resistance reduction. Fire the ready
            // tower before the attacker takes a turn and the temporary technique expires.
            var test = new Fixture(Player(4, 0), Player(14, 0, effect: 40404015),
                kind: LegacyCareerChessEventKind.Duel, tower: true, roleAttributes: current);
            var board = test.Board;
            var target = test.GroundCells.First(cell => board.InTowerRange(cell) && test.Ground(cell + Vector2Int.left));
            test.Place(0, test.GroundCells.First(cell => !board.InTowerRange(cell)));
            test.Place(1, target + Vector2Int.left);
            test.Health(0, 5000);
            test.Activate(1);
            test.Place(0, target);
            float baseArmor = Stat(test.Piece(0), 3);
            Require(board.TryAttack(target) && Mathf.Abs(Read(test, 0, 3) - baseArmor * .7f) < .001f,
                "Technique 40404015 must expose the temporary 30% armor reduction before target activation.");
            float health = test.Piece(0).Health;
            board.Advance(0);
            board.Advance(0);
            float towerDamage = 10000f / (100 + baseArmor * (current ? .7f : 1));
            Require(board.LastAttack is { IsTower: true } hit && Mathf.Abs(hit.Damage - towerDamage) < .001f &&
                Mathf.Abs(test.Piece(0).Health - (health - towerDamage)) < .001f,
                $"Tower damage under role attributes {current} should be {towerDamage}, got {board.LastAttack?.Damage}.");
            test.Activate(0);
            Require(Mathf.Abs(Read(test, 0, 3) - baseArmor) < .001f, "Expired armor penalties must leave the panel.");

            var offense = new Fixture(Player(4, 0), Player(14, 0, effect: 40404014), roleAttributes: current);
            offense.ArrangeAdjacent(Vector2Int.left);
            offense.Health(0, 5000);
            offense.Activate(1);
            float attack = Stat(offense.Piece(0), 1);
            float power = Stat(offense.Piece(0), 2);
            Require(offense.Board.TryAttack(offense.Piece(0).Location) &&
                Mathf.Abs(Read(offense, 0, 1) - attack * (current ? .7f : 1)) < .001f &&
                Mathf.Abs(Read(offense, 0, 2) - power * (current ? .7f : 1)) < .001f,
                "The temporary attack change must be visible on the new panel without rewriting previous saves.");
            Debug.Log($"Career attributes {current}, base armor {baseArmor}, tower damage {towerDamage}.");
        }

        private static void CheckDefense()
        {
            var test = new Fixture(Player(14, 30001), Player(4, 0, slot: 3));
            test.ArrangeAdjacent(Vector2Int.right);
            test.Activate(0);
            var caster = test.Piece(0);
            float originalArmor = InspectArmor();
            Require(test.Board.ActiveTalentId == 30001 && test.Board.ActiveTalentCost == 50 &&
                test.Board.GetLegalTalentTargets().SequenceEqual(new[] { caster.Location }) &&
                !test.Board.TryUseTalent(test.Piece(1).Location) && test.Random.Floats == 0,
                "30001 must be self-only, with no spirit or additional RNG consumed for a rejected target.");
            Require(test.Board.TryUseTalent(caster.Location) && test.Piece(0).Spirit == 0 && test.Random.Floats == 1 &&
                test.Board.Capture().ActivePiece == null,
                "30001 must consume 50 spirit, one success draw and the current action.");

            Require(Mathf.Approximately(InspectArmor(), originalArmor + 90), "The inspector must show the active armor bonus.");
            float first = Attack();
            test.Activate(0);
            Require(test.Board.EndTurn(), "The defended caster must be able to pass its next turn.");
            float second = Attack();
            test.Activate(0);
            Require(test.Board.EndTurn(), "The armor buff's second turn must finish.");
            float after = Attack();
            Require(Mathf.Approximately(InspectArmor(), originalArmor), "Expired armor must leave the inspector.");
            float defense = Stat(test.Piece(0), 3);
            float expected = after * (100 + defense) / (100 + defense + 20 + 7 * 10);
            Require(first > 0 && Mathf.Abs(second - first) < 0.001f && Mathf.Abs(expected - first) < 0.001f,
                "The original hero-14 tank rating 7 must add 90 physical defense, then expire before its second turn.");

            float InspectArmor()
            {
                object stats = typeof(LegacyCareerChessBoard).GetMethod("InspectCombat", Instance)
                    .Invoke(test.Board, new object[] { test.Piece(0) });
                return (float)stats.GetType().GetField("Item3").GetValue(stats);
            }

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
            var preview = PreviewEffects(manual, 20001);
            object Field(int row, string field) => preview[row].GetType().GetField(field, Instance).GetValue(preview[row]);
            Require(preview.Count == 2 && Field(0, "Kind").ToString() == "Damage" &&
                Field(1, "Kind").ToString() == "Action" && (float)Field(1, "Value") == -60 &&
                PreviewEffects(manual, 5004).Count == 0 && manual.Piece(1).ActionValue == 10 && manual.Random.Floats == 0,
                "Preview must show the unclamped action change, exclude legacy IDs and preserve the next cast.");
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

        private static void CheckDamageAttributes()
        {
            // May's PiGaming fighter 1004001 has a level-16 build with 20001 and hero 4.
            const float solo = 8.4f + 15 * .6f, teamfight = 10.08f + 15 * .72f;
            foreach (var kind in new[] { LegacyCareerChessEventKind.Duel, LegacyCareerChessEventKind.Teamfight })
            foreach (bool current in new[] { false, true })
            {
                var test = new Fixture(Player(4, 20001, attack: 301, solo: solo, teamfight: teamfight),
                    Player(14, 30005), kind: kind, originalDamageAttributes: current);
                test.ArrangeAdjacent(Vector2Int.right);
                test.Activate(1);
                Require(test.Board.TryUseTalent(test.Piece(1).Location), "Cast the two-point physical shield first.");
                test.Activate(0);
                var source = test.Piece(0);
                var target = test.Piece(1);
                float power = 50 + (Stat(source, 1) + Stat(source, 2)) * 6;
                float mitigated = power * (100 / (100 + Stat(target, 3) * (1 - Stat(source, 5))));
                float stat = kind == LegacyCareerChessEventKind.Teamfight ? teamfight : solo;
                float original = mitigated * (1 + (int)stat / 100f * .3f) - 2;
                float previous = mitigated * (1 + stat / 100f * .3f) - 2;
                test.Health(1, (original + previous) / 2);
                Require(test.Board.TryUseTalent(target.Location) && test.Board.LastAttack is { SkillId: 20001 } hit &&
                    Mathf.Abs(hit.Damage - (current ? original : previous)) < .001f && hit.Killed == !current &&
                    test.Piece(1).IsAlive == current && test.Piece(0).Spirit == 0 && test.Random.Floats == 3,
                    $"20001 in {kind} must use the saved player multiplier before breaking 30005 and checking death.");
            }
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
            Require(test.Board.GetLegalTalentTargets().SequenceEqual(new[] { caster }) &&
                test.Board.PreviewTalentTargets(ally).Count == 0 && !test.Board.TryUseTalent(ally) &&
                test.Piece(0).Spirit == 30 && test.Piece(1).ActionValue == 22 && test.Random.Floats == 0 &&
                test.Board.PreviewTalentTargets(caster).SequenceEqual(new[] { caster, ally }) &&
                test.Board.TryUseTalent(caster) &&
                test.Board.LastTalent.Targets.Count == 2 && test.Piece(0).Spirit == 0 && test.Piece(0).ActionValue == 0
                && test.Piece(1).ActionValue == 54 && test.Piece(2).ActionValue == 73 && test.Random.Floats == 2,
                "50004 must affect every living ally, even beyond 3.5 tiles. Support rating 8 adds 32, and the caster ends its action.");
            test.Activate(0);
            Require(!test.Board.TryUseTalent(caster) && test.Board.GetLegalTalentTargets().Count == 0 &&
                test.Board.PreviewTalentTargets(caster).Count == 0 && test.Random.Floats == 2,
                "50004 must not cast again with no available spirit.");
        }

        private static void CheckGlobalCastRange()
        {
            // An enemy one diagonal away can anchor the cast. Only that enemy gets the learned -40.
            var test = new Fixture(Player(4, 29003, attack: 301, effect: 40401011), Player(14, 0),
                otherEnemy: Player(5, 0, slot: 1));
            test.ArrangeAdjacent(Vector2Int.one);
            var near = test.Piece(1).Location;
            var far = test.GroundCells.First(cell => (cell - test.Piece(0).Location).sqrMagnitude >= 16);
            test.Place(2, far);
            test.Activate(0);
            test.Action(1, 80);
            test.Action(2, 80);
            var board = test.Board;
            var begin = typeof(LegacyCareerChessBoard).GetMethod("BeginRecording", Instance);
            var capture = typeof(LegacyCareerChessBoard).GetMethod("CaptureCommands", Instance);
            Require((bool)begin.Invoke(board, new object[] { null }) &&
                board.GetLegalTalentTargets().SequenceEqual(new[] { near }) &&
                board.PreviewTalentTargets(near).SequenceEqual(new[] { near, far }) &&
                board.PreviewTalentTargets(far).Count == 0 && !board.TryUseTalent(far) &&
                board.LastTalent == null && test.Random.Floats == 0 && test.Piece(0).Spirit == 50 &&
                ((Array)capture.Invoke(board, null)).Length == 0,
                "A far recipient cannot be selected, roll a technique or enter the command log.");
            Require(board.TryUseTalent(near) && board.LastTalent.Targets.SequenceEqual(new[] { near, far }) &&
                test.Piece(0).Spirit == 0 && test.Piece(1).ActionValue == 20 && test.Piece(2).ActionValue == 60 &&
                test.Piece(1).Health < test.Piece(1).MaximumHealth && test.Piece(2).Health < test.Piece(2).MaximumHealth &&
                test.Random.Floats == 5, "29003 must hit both enemies but apply the learned effect to the primary only.");

            // Recreate a pre-fix log where the same tapped square was beyond the caster's reach.
            var commands = (Array)capture.Invoke(board, null);
            var replay = new Fixture(Player(4, 29003, attack: 301, effect: 40401011), Player(14, 0),
                otherEnemy: Player(5, 0, slot: 1));
            replay.Place(0, far);
            replay.Place(1, near);
            replay.Place(2, test.Piece(0).Location);
            replay.Activate(0);
            replay.Action(1, 80);
            replay.Action(2, 80);
            Require(commands.Length == 1 && !replay.Board.TryUseTalent(near) &&
                (bool)begin.Invoke(replay.Board, new object[] { commands }) &&
                replay.Piece(1).ActionValue == 20 && replay.Piece(2).ActionValue == 60 &&
                replay.Random.Floats == 5, "An old all-enemy cast must replay with its original primary and rolls.");
            var limited = new Fixture(Player(9, 50005), Player(14, 0));
            limited.Place(0, far);
            limited.Place(1, near);
            limited.Activate(0);
            Require(!(bool)begin.Invoke(limited.Board, new object[] { commands }) && limited.Random.Floats == 0,
                "The replay exception must not expand the existing cast range of 50005.");

            var automatic = new Fixture(Player(4, 29003, isManual: false), Player(14, 0));
            automatic.ArrangeAdjacent(new Vector2Int(4, 0));
            automatic.Activate(0);
            var origin = automatic.Piece(0).Location;
            Require(automatic.Board.TryAutoTurn() && automatic.Board.LastTalent?.TalentId == 29003 &&
                automatic.Piece(0).Location == origin && automatic.Piece(0).Spirit == 0,
                "Automatic all-enemy targeting must not move closer before casting.");
        }

        private static void CheckCrazyPinkCollision(uint talent, int firstAbility, int secondAbility)
        {
            var test = new Fixture(Player(4, talent), Player(14, 0));
            test.ArrangeAdjacent(new Vector2Int(2, 0));
            test.Activate(0);
            Require(test.Board.GetLegalTalentTargets().Count == 0 && !test.Board.TryUseTalent(test.Piece(1).Location),
                "CrazyPink's collision must reject enemies two tiles away.");
            test.ArrangeAdjacent(Vector2Int.one);
            test.Action(1, 60);
            var effects = ((IEnumerable)typeof(LegacyCareerChessBoard).GetMethod("PreviewTalentEffects", Instance)
                .Invoke(test.Board, new object[] { 0, talent })).Cast<object>();
            var debuffs = effects.Where(effect => Field(effect, "Kind").ToString() == "Modifier").ToArray();
            Require(debuffs.Select(effect => (int)Field(effect, "Ability")).SequenceEqual(new[] { firstAbility, secondAbility }) &&
                debuffs.All(effect => (float)Field(effect, "Value") == -18 && (int)Field(effect, "Turns") == 2 &&
                    !(bool)Field(effect, "Self")) && test.Random.Floats == 0,
                "Both enemy modifiers in the collision preview must match the Windows bundle without rolling.");
            object Field(object effect, string name) => effect.GetType().GetField(name, Instance).GetValue(effect);
            Require(test.Board.TryUseTalent(test.Piece(1).Location) && test.Board.LastTalent.TalentId == talent &&
                test.Board.LastTalent.SpiritCost == 50 && test.Piece(0).Spirit == 0 &&
                test.Piece(1).ActionValue == 12 && test.Random.Floats == 4,
                "The diagonal collision must spend 50 spirit and roll once for damage, action loss and both modifiers.");
            CheckDamage(test, talent, 6 * 1.2f, baseDamage: 100);
            CheckModifiers(-18, -18);
            test.Activate(1);
            CheckModifiers(-18, -18);
            Require(test.Board.EndTurn(), "The target must be able to finish its first turn with the collision modifiers.");
            test.Activate(1);
            CheckModifiers(0, 0);

            void CheckModifiers(float first, float second) =>
                Require(test.TalentAbilityChange(1, firstAbility) == first && test.TalentAbilityChange(1, secondAbility) == second,
                    "The original target attributes must remain affected until the second turn preparation.");
        }

        private static void CheckReleasedTechniques()
        {
            void Bloodlust(float fraction, bool released, float own, float rival)
            {
                var fight = new Fixture(Player(4, 0, attack: 301, effect: 40401014, releasedEffects: released), Player(14, 0));
                fight.ArrangeAdjacent(Vector2Int.right);
                fight.Activate(0);
                fight.Health(0, fight.Piece(0).MaximumHealth * fraction);
                Require(fight.Board.TryAttack(fight.Piece(1).Location), "Bloodlust must follow an actual attack.");
                void Armors(int index, float expected)
                {
                    float Scaled(int ability) => fight.TechniqueAbility(index, ability, 100f);
                    Require(Scaled(3) == expected && Scaled(4) == expected && Scaled(1) == 100,
                        $"Bloodlust defenses on participant {index} must be {expected} at {fraction} health.");
                }
                Armors(0, own);
                Armors(1, rival);
                fight.Activate(0);
                Armors(0, 100);
            }
            Bloodlust(.50f, true, 125, 100);
            Bloodlust(.51f, true, 100, 100);
            Bloodlust(.25f, false, 100, 125);

            float Stat(uint technique, int level, int ability, bool released = true)
            {
                var combat = LegacyCareerChessCombatStats.LoadOriginal(4, level, 301, 0, 0, effectId: technique,
                    releasedEffects: released);
                return (float)combat.GetType().GetMethod("Ability", Instance).Invoke(combat, new object[] { ability, level });
            }
            foreach (uint technique in new uint[] { 40409015, 40409505 })
            {
                float old = technique == 40409015 ? .10f : .15f;
                Require(Stat(technique, 1, 5) == 0 && Stat(technique, 1, 6) == 0 &&
                    Mathf.Approximately(Stat(technique, 6, 5), .06f) && Stat(technique, 6, 6) == 0 &&
                    Mathf.Approximately(Stat(technique, 6, 5, false), old + .06f),
                    "Base penetration is zero. A passive scale cannot multiply the separate level-six reward.");
            }
            Require(Mathf.Approximately(Stat(40409012, 3, 1), 78.6f) &&
                Mathf.Approximately(Stat(40409502, 3, 1), 81.9f) && Mathf.Approximately(Stat(40409012, 3, 1, false), 79.2f),
                "Scale the level-three attack first, then add the six-point reward.");
            var previous = new Fixture(Player(4, 25201, releasedEffects: false), Player(14, 0));
            previous.ArrangeAdjacent(Vector2Int.one);
            previous.Activate(0);
            Require(previous.Board.TryUseTalent(previous.Piece(1).Location) && previous.TalentAbilityChange(1, 1) == -18 &&
                previous.TalentAbilityChange(1, 2) == 18, "An old battle journal must preserve the previous collision sign.");
            Debug.Log("Release techniques passed: Bloodlust, base penetration, growth, level rewards and old journals.");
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
            Require(!support.Board.TryUseTalent(ally) && support.Board.TryUseTalent(source) && support.Piece(0).Spirit == 0 &&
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
            float spirit = 50, float reserve = 0, float gold = 0, uint attack = 401, bool releasedBalance = true, uint effect = 0,
            float solo = 0, float teamfight = 0, bool releasedEffects = true)
        {
            var combat = LegacyCareerChessCombatStats.LoadOriginal(hero, 1, attack, solo, teamfight, effectId: effect, entryGold: gold,
                releasedBalance: releasedBalance, releasedEffects: releasedEffects);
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
                LegacyCareerChessParticipant otherAlly = null, LegacyCareerChessParticipant otherEnemy = null,
                LegacyCareerChessEventKind kind = LegacyCareerChessEventKind.Teamfight, bool tower = false, bool quickPass = false,
                bool talentTechniques = true, bool roleAttributes = true, bool originalAutoTargets = true,
                bool originalDamageAttributes = true)
            {
                Board = new LegacyCareerChessBoard(Random, new LegacyCareerChessEventInput(kind,
                    0, 0, otherAlly == null ? new[] { caster } : new[] { caster, otherAlly },
                    otherEnemy == null ? new[] { enemy } : new[] { enemy, otherEnemy }, defenderHasTower: tower,
                    quickPass: quickPass, talentTechniques: talentTechniques, roleAttributes: roleAttributes,
                    originalAutoTargets: originalAutoTargets, originalDamageAttributes: originalDamageAttributes));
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
            internal float TechniqueAbility(int index, int ability, float value) =>
                (float)typeof(LegacyCareerChessBoard).GetMethod("TechniqueAdjustedAbility", Instance)
                    .Invoke(Board, new[] { actors[index], ability, value });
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
