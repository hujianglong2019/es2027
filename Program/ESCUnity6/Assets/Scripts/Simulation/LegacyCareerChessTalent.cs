using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Technique = ESportsClub.Simulation.LegacyCareerChessTechnique;

namespace ESportsClub.Simulation
{
    public sealed class LegacyCareerChessTalentUse
    {
        public uint TalentId { get; }
        public int Side { get; }
        public int Position { get; }
        public int SpiritCost { get; }
        public IReadOnlyList<Vector2Int> Targets { get; }
        private List<LegacyCareerChessAttack> impacts;
        internal IReadOnlyList<LegacyCareerChessAttack> Impacts => impacts;
        internal void AddImpact(LegacyCareerChessAttack hit) => (impacts ??= new()).Add(hit);

        internal LegacyCareerChessTalentUse(uint talentId, int side, int position, int spiritCost, Vector2Int[] targets) =>
            (TalentId, Side, Position, SpiritCost, Targets) = (talentId, side, position, spiritCost, Array.AsReadOnly(targets));
    }

    public sealed partial class LegacyCareerChessBoard
    {
        // Equipment in the opening qualifier and elimination rounds comes from the original career_data assets.
        internal enum TalentTarget { Self, Enemy, AllAllies, AllEnemies, EnemyArea, Ally, Any }
        private enum TalentRole { Fighter = 1, Caster = 2, Assassin = 3, Tank = 4, Shooter = 5, Support = 6 }
        private readonly struct Talent
        {
            internal readonly uint Id;
            internal readonly int Cost;
            internal readonly float Range;
            internal readonly TalentTarget Target;
            internal readonly TalentRole Role;
            internal readonly float DamageFactor, BaseDamage, Area;
            internal readonly LegacyCareerRelationTalents.Definition Relation;

            internal Talent(uint id, int cost, float range, TalentTarget target, TalentRole role,
                float damageFactor = 0, float baseDamage = 50, float area = 0, LegacyCareerRelationTalents.Definition relation = null) =>
                (Id, Cost, Range, Target, Role, DamageFactor, BaseDamage, Area, Relation) =
                (id, cost, range, target, role, damageFactor, baseDamage, area, relation);
        }
        private static readonly Dictionary<uint, Talent> Talents = new[]
        {
            new Talent(30001, 50, 1f, TalentTarget.Self, TalentRole.Tank),
            new Talent(30003, 50, 1f, TalentTarget.Self, TalentRole.Tank),
            new Talent(20001, 50, 1.5f, TalentTarget.Enemy, TalentRole.Fighter, 1f),
            new Talent(10001, 50, 2.5f, TalentTarget.Enemy, TalentRole.Assassin, 1.5f),
            new Talent(40003, 50, 3.5f, TalentTarget.Enemy, TalentRole.Shooter, 1.5f),
            new Talent(50004, 30, 3.5f, TalentTarget.AllAllies, TalentRole.Support),
            new Talent(25201, 50, 1.5f, TalentTarget.Enemy, TalentRole.Fighter, 1.2f, baseDamage: 100),
            new Talent(25202, 50, 1.5f, TalentTarget.Enemy, TalentRole.Fighter, 1.2f, baseDamage: 100),
            new Talent(35301, 50, 1f, TalentTarget.Self, TalentRole.Tank),
            new Talent(15301, 50, 3f, TalentTarget.Enemy, TalentRole.Assassin, 1.8f, baseDamage: 250),
            new Talent(15302, 50, 3f, TalentTarget.Enemy, TalentRole.Caster, 1.8f, baseDamage: 250),
            new Talent(45301, 50, 1f, TalentTarget.Enemy, TalentRole.Caster, 1.5f, baseDamage: 125),
            new Talent(55301, 50, 4f, TalentTarget.AllAllies, TalentRole.Support),
            new Talent(19001, 50, 2.5f, TalentTarget.Enemy, TalentRole.Assassin, 1f, baseDamage: 30),
            new Talent(29001, 50, 1.5f, TalentTarget.Enemy, TalentRole.Fighter, 0.75f, baseDamage: 30),
            new Talent(29002, 50, 1.5f, TalentTarget.Enemy, TalentRole.Fighter, 0.75f, baseDamage: 30),
            new Talent(29003, 50, 1.5f, TalentTarget.AllEnemies, TalentRole.Caster, 0.75f, baseDamage: 30),
            new Talent(40001, 50, 2.5f, TalentTarget.EnemyArea, TalentRole.Caster, 0.8f, area: 1.5f),
            new Talent(49001, 50, 2.5f, TalentTarget.Enemy, TalentRole.Shooter, 0.75f, baseDamage: 30),
            new Talent(55401, 50, 1f, TalentTarget.EnemyArea, TalentRole.Support, area: 1.5f),
            new Talent(25401, 50, 1.5f, TalentTarget.EnemyArea, TalentRole.Fighter, 1.2f, baseDamage: 150, area: 1.5f),
            new Talent(15001, 50, 3f, TalentTarget.Enemy, TalentRole.Assassin, 1.8f, baseDamage: 150),
            new Talent(45401, 50, 2.5f, TalentTarget.Enemy, TalentRole.Shooter, 1.2f, baseDamage: 300),
            new Talent(59001, 50, 3f, TalentTarget.Enemy, TalentRole.Support)
        }.ToDictionary(talent => talent.Id);

        private static readonly Lazy<Dictionary<int, RoleScores>> TalentRoles = new(() =>
        {
            const string path = "Configuration/LegacyCareerChessTalentRoles";
            var asset = Resources.Load<TextAsset>(path) ?? throw new InvalidOperationException("Missing original talent role scores at " + path);
            return JsonUtility.FromJson<TalentRolesAsset>(asset.text).roles.ToDictionary(role => role.hero);
        });

        internal static int HeroRoleScore(int hero, int role) => TalentRoles.Value[hero].scores[role];

        [Serializable]
        private sealed class TalentRolesAsset { public RoleScores[] roles = Array.Empty<RoleScores>(); }

        [Serializable]
        private sealed class RoleScores
        {
            public int hero = 0;
            public int[] scores = Array.Empty<int>();
        }

        private readonly Dictionary<Actor, List<TalentBuff>> talentBuffs = new();
        internal enum TalentBuffKind { Attribute, AttributeScale, ActionReset, MoveLock, Shield, PhysicalShield, MagicShield, Speed, PlayerTransfer }
        private sealed class TalentBuff
        {
            internal readonly int Ability;
            internal readonly float Value, SpeedMultiplier;
            internal readonly TalentBuffKind Kind;
            internal int Turns = 2, DisplayOrder;
            internal float Shield;

            internal TalentBuff(int ability = -1, float value = 0, float speedMultiplier = 0, TalentBuffKind kind = TalentBuffKind.Attribute) =>
                (Ability, Value, SpeedMultiplier, Kind) = (ability, value, speedMultiplier, kind);

            internal bool EndsAfterTurn => Kind is TalentBuffKind.ActionReset or TalentBuffKind.MoveLock;
        }

        public uint ActiveTalentId => CanFight && activeIndex >= 0 && !IsComplete &&
            TryTalent(actors[activeIndex].Participant.TalentId, out _) ? actors[activeIndex].Participant.TalentId : 0;
        internal static int? TalentCost(uint id) => TryTalent(id, out var talent) ? talent.Cost : null;
        public int ActiveTalentCost => TalentCost(ActiveTalentId) ?? 0;
        internal bool ActiveMovementLocked => activeIndex >= 0 && actors[activeIndex].TalentMoveLocked;
        public LegacyCareerChessTalentUse LastTalent { get; private set; }

        // ShowSkill limits the manually selected role even when LaunchSkill affects the whole team.
        // The AI's GetAttackableTargets instead lists every living recipient for an all-target cast.
        private static float? CastRange(LegacyCareerChessParticipant caster, Talent talent) =>
            CastRangeForControl(caster.IsManual, talent);

        private static float? CastRangeForControl(bool manual, Talent talent) => talent.Target switch
        {
            TalentTarget.Self => 0f,
            TalentTarget.AllAllies or TalentTarget.AllEnemies when !manual => null,
            _ => talent.Range
        };

        internal static (TalentTarget Target, float? Range, float Area)? ManualTalentReach(uint id)
        {
            if (!TryTalent(id, out var talent))
                return null;
            return (talent.Target, CastRangeForControl(true, talent), talent.Target == TalentTarget.EnemyArea ? talent.Area : 0f);
        }

        internal float? ActiveTalentRange => TryTalent(ActiveTalentId, out var talent)
            ? CastRange(actors[activeIndex].Participant, talent) : null;
        // ShowSkill draws the authored radius even when only the caster can be selected.
        internal float? ActiveTalentRingRadius => TryTalent(ActiveTalentId, out var talent) ? talent.Range : null;
        internal TalentTarget? ActiveTalentTarget => TryTalent(ActiveTalentId, out var talent) ? talent.Target : null;
        internal float ActiveTalentArea => TryTalent(ActiveTalentId, out var talent) &&
            talent.Target == TalentTarget.EnemyArea ? talent.Area : 0f;

        // Positions before effects (including shifts), in the same order as LastTalent.Targets.
        public IReadOnlyList<Vector2Int> PreviewTalentTargets(Vector2Int cell)
        {
            if (!TryTalent(ActiveTalentId, out var talent))
                return Array.Empty<Vector2Int>();
            Actor caster = actors[activeIndex];
            Actor target = Occupant(cell);
            if (target == null || !HasTalentBudget(caster, talent) ||
                !CanTalentTarget(caster, target, caster.Location, talent))
                return Array.Empty<Vector2Int>();
            return Array.AsReadOnly(TalentRecipients(caster, target, talent).Select(actor => actor.Location).ToArray());
        }

        public IReadOnlyList<Vector2Int> GetLegalTalentTargets()
        {
            if (!TryTalent(ActiveTalentId, out var talent))
                return Array.Empty<Vector2Int>();
            Actor caster = actors[activeIndex];
            if (!HasTalentBudget(caster, talent))
                return Array.Empty<Vector2Int>();
            return Array.AsReadOnly(actors.Where(target => CanTalentTarget(caster, target, caster.Location, talent))
                .Select(target => target.Location).ToArray());
        }

        public bool TryUseTalent(Vector2Int cell) => TryCastTalent(cell, replay: false);

        private bool TryCastTalent(Vector2Int cell, bool replay)
        {
            if (!TryTalent(ActiveTalentId, out var talent))
                return false;
            Actor caster = actors[activeIndex];
            Actor target = Occupant(cell);
            bool used = target != null && HasTalentBudget(caster, talent) &&
                CanTalentTarget(caster, target, caster.Location, talent, replay) && LaunchTalent(caster, target, talent);
            if (used)
                TrackCommand(CommandKind.Talent, cell);
            return used;
        }

        private static float Reserve(LegacyCareerChessParticipant caster) => caster.IsManual ? 0 : caster.SpiritReserve;

        private static bool HasTalentBudget(Actor caster, Talent talent) =>
            caster.Spirit - Reserve(caster.Participant) >= talent.Cost;

        // Inspect the pending encounter without creating a board or drawing from the map RNG.
        internal static (TalentTarget Target, float? Range, float Area, int Cost, float Reserve)? InspectTalent(
            LegacyCareerChessParticipant caster)
        {
            if (!TryTalent(caster.TalentId, out var talent))
                return null;
            return (talent.Target, CastRange(caster, talent), talent.Target == TalentTarget.EnemyArea ? talent.Area : 0f,
                talent.Cost, Reserve(caster));
        }

        internal enum PreviewKind { Damage, Action, Shift, Push, Modifier }

        internal readonly struct TalentPreview
        {
            internal readonly PreviewKind Kind;
            internal readonly float Value, Chance;
            internal readonly bool Self, OnDeath, Magic;
            internal readonly TalentBuffKind Modifier;
            internal readonly int Ability, Turns;
            internal readonly (LegacyCareerRelationTalents.Effect Source, int Result)? ShieldFormula;

            internal TalentPreview(PreviewKind kind, float value = 0, bool self = false, bool onDeath = false,
                bool magic = false, TalentBuffKind modifier = default, int ability = -1, int turns = 0, float chance = 1,
                (LegacyCareerRelationTalents.Effect Source, int Result)? shieldFormula = null) =>
                (Kind, Value, Self, OnDeath, Magic, Modifier, Ability, Turns, Chance, ShieldFormula) =
                (kind, value, self, onDeath, magic, modifier, ability, turns, chance, shieldFormula);
        }

        // Read only the current hero's inputs. Never roll a hit, choose a destination or consume shields.
        internal List<TalentPreview> PreviewTalentEffects(int index, uint id)
        {
            var caster = actors[index];
            var stats = caster.Participant.Combat;
            return stats == null ? new List<TalentPreview>() : DescribeTalent(stats, TalentAttack(caster), id);
        }

        internal static List<TalentPreview> PreviewEncounterTalent(LegacyCareerChessCombatStats stats, uint id)
        {
            float Value(int ability) => stats.Ability(ability, stats.HeroLevel) + stats.EarnedBonus(ability, 0);
            return DescribeTalent(stats, Value(1) + Value(2), id);
        }

        // Catalog and preparation compare the same unmodified champion at a chosen level, before gold and techniques.
        internal static List<TalentPreview> PreviewHeroTalent(int heroId, int level, uint id)
        {
            var stats = LegacyCareerChessCombatStats.LoadOriginal(heroId, level, 901, 0, 0);
            return DescribeTalent(stats, stats.Ability(1, level) + stats.Ability(2, level), id);
        }

        // Pre-correction command logs applied a positive magic modifier for Wailing Clash.
        private static int CollisionModifier(uint id, LegacyCareerChessCombatStats stats, int score) =>
            id == 25201 && !stats.ReleasedEffects ? score * 3 : -score * 3;

        private static List<TalentPreview> DescribeTalent(LegacyCareerChessCombatStats stats, float attack, uint id)
        {
            var result = new List<TalentPreview>();
            if (!TryTalent(id, out var talent) || !TalentRoles.Value.TryGetValue(stats.HeroId, out var roles))
                return result;

            if (talent.Relation is { } relation)
            {
                float chance = Mathf.Clamp01(RelationFormula(stats.HeroId, attack, relation.chance));
                foreach (var effect in relation.effects)
                    ReadEffect(effect, false);
                foreach (var effect in relation.onDeath)
                    ReadEffect(effect, true);
                return result;

                void ReadEffect(LegacyCareerRelationTalents.Effect effect, bool death)
                {
                    float value = RelationFormula(stats.HeroId, attack, effect.value);
                    float probability = death ? 1 : chance;
                    bool self = talent.Target == TalentTarget.Self || RelationEffectTargetsCaster(effect.kind);
                    if (effect.kind == 0)
                        result.Add(new TalentPreview(PreviewKind.Damage, value, self, death,
                            effect.damageType == 2 || effect.damageType == 0 && stats.IsMagic, chance: probability));
                    else if (effect.kind == 14)
                        result.Add(new TalentPreview(PreviewKind.Action, value, self, death, chance: probability));
                    else if (effect.kind == 40)
                        result.Add(new TalentPreview(PreviewKind.Shift, self: true, onDeath: death, chance: probability));
                    else if (effect.timed)
                    {
                        int turns = (int)RelationFormula(stats.HeroId, attack, effect.duration);
                        var kind = effect.kind == 19 ? TalentBuffKind.Speed : RelationBuffKind(effect.kind);
                        // GetTalentEffectDescription floors the formula result. Buff.OnStart instead gives
                        // the shield its entry time as capacity. Keep both readings separate in the preview.
                        bool shield = effect.kind is 50 or 51 or 52;
                        result.Add(new TalentPreview(PreviewKind.Modifier, shield ? turns : value,
                            self, death, modifier: kind, ability: effect.ability, turns: turns, chance: probability,
                            shieldFormula: shield ? (effect, Mathf.FloorToInt(value)) : null));
                    }
                }
            }

            int score = roles.scores[(int)talent.Role];
            if (talent.DamageFactor != 0)
                result.Add(new TalentPreview(PreviewKind.Damage, TalentPower(attack, talent, score), magic: stats.IsMagic));
            void ActionChange(int amount) => result.Add(new TalentPreview(PreviewKind.Action, amount));
            void Attribute(int ability, int amount) => result.Add(new TalentPreview(PreviewKind.Modifier, amount,
                talent.Target == TalentTarget.Self, ability: ability, turns: 2));
            void Reset(int amount, bool death = false) => result.Add(new TalentPreview(PreviewKind.Modifier, amount,
                true, death, modifier: TalentBuffKind.ActionReset));
            switch (id)
            {
                case 25401: ActionChange(-score * 5); Attribute(1, -score * 5); Attribute(4, -score * 5); break;
                case 55401: result.Add(new TalentPreview(PreviewKind.Push)); break;
                case 25201:
                case 25202:
                    ActionChange(-score * 8);
                    Attribute(id == 25201 ? 1 : 3, -score * 3);
                    Attribute(id == 25201 ? 2 : 4, CollisionModifier(id, stats, score));
                    break;
                case 10001: case 15001: case 19001: case 15301: case 15302:
                    result.Add(new TalentPreview(PreviewKind.Shift, self: true));
                    if (id is 15301 or 15302) Reset(80, true);
                    break;
                case 45401: case 49001: Reset(20); break;
                case 35301: Attribute(3, 30 + score * 10); break;
                case 30001: Attribute(3, 20 + score * 10); break;
                case 30003: Attribute(4, 20 + score * 10); break;
                case 20001: ActionChange(-60); break;
                case 40003: result.Add(new TalentPreview(PreviewKind.Modifier, -.3f, true,
                    modifier: TalentBuffKind.Speed, turns: 2)); break;
                case 50004: ActionChange(score * 4); break;
                case 55301: ActionChange(score * 8); break;
                case 45301: ActionChange(-10); break;
                case 29001: ActionChange(-35); break;
                case 29002: ActionChange(-15); Attribute(1, -20); break;
                case 29003: case 40001: ActionChange(-20); break;
                case 59001: ActionChange(-score * 15); break;
            }
            return result;
        }

        private static float TalentAttack(Actor caster) =>
            caster.BaseAbility(1, caster.Level) + caster.BaseAbility(2, caster.Level);

        private static float TalentPower(float attack, Talent talent, int score) =>
            talent.BaseDamage + attack * score * talent.DamageFactor;

        private bool CanTalentTarget(Actor caster, Actor target, Vector2Int origin, Talent talent, bool replay = false)
        {
            // Existing ladder logs could name a distant primary role for these three talents.
            // Keep that role for its learned technique without allowing a new out-of-range click.
            bool oldGlobalCast = replay && talent.Id is 50004 or 55301 or 29003;
            if (!target.IsAlive || (!oldGlobalCast && CastRange(caster.Participant, talent) is float range &&
                (target.Location - origin).sqrMagnitude > range * range))
                return false;
            // GetAttackableTargets intersects single-target Any and Friend with GetAttackRange,
            // which only returns enemy positions. Manual ShowSkill uses the candidate's own side.
            if (input.OriginalAutoTargets && !caster.Participant.IsManual && target.Side == caster.Side &&
                talent.Target is TalentTarget.Any or TalentTarget.Ally)
                return false;
            return talent.Target switch
            {
                TalentTarget.Self => caster == target,
                TalentTarget.AllAllies or TalentTarget.Ally => target.Side == caster.Side,
                TalentTarget.Enemy or TalentTarget.EnemyArea or TalentTarget.AllEnemies => target.Side != caster.Side,
                TalentTarget.Any => true,
                _ => false
            };
        }

        private Actor FindAutoTalentTarget(Actor caster, Vector2Int origin)
        {
            if (!TryTalent(caster.Participant.TalentId, out var talent) || !HasTalentBudget(caster, talent))
                return null;
            Actor result = null;
            foreach (Actor candidate in actors)
            {
                if (CanTalentTarget(caster, candidate, origin, talent) &&
                    (result == null || candidate.Health < result.Health ||
                     candidate.Health == result.Health && IsBack(result) && !IsBack(candidate)))
                    result = candidate;
            }
            return result;
        }

        private Actor[] TalentRecipients(Actor caster, Actor target, Talent talent) =>
            talent.Target switch
            {
                TalentTarget.AllAllies => actors.Where(actor => actor.IsAlive && actor.Side == caster.Side).ToArray(),
                TalentTarget.AllEnemies => actors.Where(actor => actor.IsAlive && actor.Side != caster.Side).ToArray(),
                TalentTarget.EnemyArea => actors.Where(actor => actor.IsAlive && actor.Side != caster.Side &&
                    (actor.Location - target.Location).sqrMagnitude <= talent.Area * talent.Area).ToArray(),
                _ => new[] { target }
            };

        // LastAttack is still the final hit for existing consumers. The live HUD
        // needs each recipient and the damage type actually selected by the skill.
        private void ApplyTalentDamage(Actor caster, Actor recipient, uint skill, float power, bool magic)
        {
            float incoming = ScaleChessDamage(caster, recipient, power, magic, 1f);
            float damage = DamageAfterTalentShields(recipient, incoming, magic);
            bool killed = ApplyDamage(caster, recipient, damage);
            LastAttack = new LegacyCareerChessAttack(caster.Side, caster.Participant.Position, caster.Location,
                recipient.Side, recipient.Participant.Position, recipient.Location, skill, damage, killed, incoming, magic);
            LastTalent.AddImpact(LastAttack);
        }

        private bool LaunchTalent(Actor caster, Actor target, Talent talent)
        {
            // ActionAttack.OnExecute checks the selected role once, even for a multi-target cast.
            // The check runs only after range, team and spirit validation, never during a preview.
            actionChanges.Clear();
            if (input.TalentTechniques)
                ActivateTechnique(caster, target, Technique.Phase.BeforeAttack);
            Actor[] targets = TalentRecipients(caster, target, talent);
            LastTalent = new LegacyCareerChessTalentUse(talent.Id, caster.Side, caster.Participant.Position,
                talent.Cost, targets.Select(actor => actor.Location).ToArray());
            if (talent.Relation != null)
            {
                LaunchRelationTalent(caster, targets, talent.Relation);
                return CompleteTalent(caster, target, talent.Cost);
            }
            int score = HeroRoleScore(caster.Participant.HeroId, (int)talent.Role);

            if (talent.DamageFactor != 0)
                foreach (Actor recipient in targets)
                {
                    if (!TalentSucceeded())
                        continue;
                    var stats = caster.Participant.Combat;
                    float power = TalentPower(TalentAttack(caster), talent, score);
                    ApplyTalentDamage(caster, recipient, talent.Id, power, stats.IsMagic);
                }

            if (talent.Id == 25401)
            {
                // LaunchSkill resolves a whole area per effect, not all effects per target.
                foreach (var recipient in targets)
                    if (TalentSucceeded())
                        ChangeTargetAction(recipient, -score * 5);
                foreach (int ability in new[] { 1, 4 })
                    foreach (var recipient in targets)
                        if (TalentSucceeded())
                            AddTalentBuff(recipient, new TalentBuff(ability, -score * 5));
            }
            else if (talent.Id == 55401)
            {
                foreach (var recipient in targets)
                {
                    float chance = score * .06f + ((int)caster.Participant.Consciousness -
                        (int)recipient.Participant.Judgement) / 20f * .1f;
                    if (LegacyCareerChessTerrain.Roll(random, 0f, 1f) <= chance)
                        PushFromOrigin(recipient);
                }
            }
            else foreach (Actor recipient in targets)
            {
                bool success = TalentSucceeded();
                if (talent.Id is 25201 or 25202)
                {
                    if (success)
                        ChangeTargetAction(recipient, -score * 8);
                    // The Windows career_data bundle gives both modifiers a negative
                    // coefficient, including 25201 magic attack. Roll each one separately.
                    if (TalentSucceeded())
                        AddTalentBuff(recipient, new TalentBuff(talent.Id == 25201 ? 1 : 3, -score * 3));
                    if (TalentSucceeded())
                        AddTalentBuff(recipient, new TalentBuff(talent.Id == 25201 ? 2 : 4, CollisionModifier(talent.Id, caster.Participant.Combat, score)));
                    continue;
                }

                if (!success)
                    continue;
                switch (talent.Id)
                {
                    case 15001:
                        ShiftNextTo(caster, recipient);
                        // Flat speed is excluded by the shipped ChangeActSpeed. No kill reset is enabled.
                        TalentSucceeded();
                        break;
                    case 45401:
                        caster.TalentReset = 20;
                        // The instant self ability effect samples success but creates no timed buff.
                        TalentSucceeded();
                        break;
                    case 35301: AddTalentBuff(caster, new TalentBuff(3, 30 + score * 10)); break;
                    case 19001:
                    case 15301:
                    case 15302:
                        ShiftNextTo(caster, recipient);
                        break;
                    case 30001: AddTalentBuff(recipient, new TalentBuff(3, 20 + score * 10)); break;
                    case 30003: AddTalentBuff(recipient, new TalentBuff(4, 20 + score * 10)); break;
                    case 20001: ChangeTargetAction(recipient, -60); break;
                    case 10001: ShiftNextTo(caster, recipient); break;
                    case 40003: AddTalentBuff(caster, new TalentBuff(speedMultiplier: -0.3f)); break;
                    case 50004: ChangeTargetAction(recipient, score * 4); break;
                    case 55301: ChangeTargetAction(recipient, score * 8); break;
                    case 45301: ChangeTargetAction(recipient, -10); break;
                    case 29001: ChangeTargetAction(recipient, -35); break;
                    case 29002: ChangeTargetAction(recipient, -15); break;
                    case 29003:
                    case 40001:
                        ChangeTargetAction(recipient, -20);
                        break;
                    case 49001: caster.TalentReset = 20; break;
                    case 59001: ChangeTargetAction(recipient, -score * 15); break;
                }
            }

            if (talent.Id == 29002 && TalentSucceeded())
                AddTalentBuff(target, new TalentBuff(1, -20));

            // The original target-death rider sets the caster's next initial action value for one finish.
            if ((talent.Id is 15301 or 15302) && !target.IsAlive)
                caster.TalentReset = 80;

            return CompleteTalent(caster, target, talent.Cost);
        }

        private bool CompleteTalent(Actor caster, Actor target, int cost)
        {
            if (input.TalentTechniques)
                ActivateTechnique(caster, target, Technique.Phase.AfterAttack);
            caster.Spirit -= cost;
            caster.SkillSpiritSpent += cost;
            FinishTurn(0, techniqueLast: input.TalentTechniques);
            CheckForOutcome();
            return true;
        }

        // LaunchSkill samples each effect and each recipient even when the authored chance is 100%.
        private bool TalentSucceeded() => LegacyCareerChessTerrain.Roll(random, 0f, 1f) <= 1f;

        internal enum EffectSource { Temporary, Level, Gold, Passive, HeroLink }

        // Copy values only. Inspecting a paused encounter must never advance or consume a buff.
        // Talent buffs and learned techniques have different lifetimes. Preserve their original
        // insertion order for the four HUD slots, without changing resolution or replay inputs.
        private int effectDisplayOrder;

        internal void CollectBattleEffects(int index,
            List<(TalentBuffKind Kind, int Ability, float Value, int Turns, EffectSource Source, int Threshold)> effects)
        {
            effects.Clear();
            var actor = actors[index];
            if (!actor.IsAlive)
                return;
            if (actor.ResetTurns > 0)
                effects.Add((TalentBuffKind.ActionReset, -1, actor.ResetValue, actor.ResetTurns, EffectSource.Temporary, 0));
            if (HeroLinksEnabled)
                foreach (var other in actors)
                    if (TryGetLiveLink(actor, other, out var link))
                        effects.Add((TalentBuffKind.Attribute, link.Ability, link.Value, -1, EffectSource.HeroLink, link.Hero));

            techniqueBuffs.TryGetValue(actor, out var techniques);
            talentBuffs.TryGetValue(actor, out var talents);
            int i = 0, j = 0, count = techniques?.Count ?? 0, total = talents?.Count ?? 0;
            while (i < count || j < total)
            {
                if (j == total || i < count && techniques[i].DisplayOrder < talents[j].DisplayOrder)
                {
                    var buff = techniques[i++];
                    var kind = buff.Kind switch
                    {
                        Technique.ChangeKind.ResetAction => TalentBuffKind.ActionReset,
                        Technique.ChangeKind.FlatAttribute => TalentBuffKind.Attribute,
                        Technique.ChangeKind.TransferPlayerAbility => TalentBuffKind.PlayerTransfer,
                        _ => TalentBuffKind.AttributeScale
                    };
                    effects.Add((kind, buff.Ability, buff.Value, buff.Turns, EffectSource.Temporary, 0));
                }
                else
                {
                    var buff = talents[j++];
                    var kind = buff.SpeedMultiplier != 0 ? TalentBuffKind.Speed : buff.Kind;
                    bool shield = kind is TalentBuffKind.Shield or TalentBuffKind.PhysicalShield or TalentBuffKind.MagicShield;
                    float value = shield ? buff.Shield : kind == TalentBuffKind.Speed ? buff.SpeedMultiplier : buff.Value;
                    effects.Add((kind, buff.Ability, value, buff.Turns, EffectSource.Temporary, 0));
                }
            }
        }

        internal List<(TalentBuffKind Kind, int Ability, float Value, int Turns, EffectSource Source, int Threshold)> InspectEffects(int index)
        {
            var actor = actors[index];
            var effects = new List<(TalentBuffKind, int, float, int, EffectSource, int)>();
            CollectBattleEffects(index, effects);
            var combat = actor.Participant.Combat;
            if (combat == null)
                return effects;
            foreach (var bonus in combat.LevelBonuses)
                if (bonus.Level <= actor.Level)
                    effects.Add((TalentBuffKind.Attribute, bonus.Ability, bonus.Value, 0, EffectSource.Level, bonus.Level));
            if (GoldBonusesEnabled)
                foreach (var step in combat.GoldSteps)
                    if (step.Gold <= combat.EntryGold + actor.Gold)
                        effects.Add((TalentBuffKind.Attribute, step.Ability, step.Value, 0, EffectSource.Gold, step.Gold));
            if (LegacyCareerChessCombatStats.PassiveActive(combat.Technique, actor.Level))
                foreach (var change in combat.Technique.changes)
                {
                    if (change.type is not (Technique.ChangeKind.PassiveAttribute or Technique.ChangeKind.PassiveScale))
                        continue;
                    var kind = change.type == Technique.ChangeKind.PassiveAttribute ?
                        TalentBuffKind.Attribute : TalentBuffKind.AttributeScale;
                    effects.Add((kind, change.championAbility, Technique.Amount(change.values), 0, EffectSource.Passive, 0));
                }
            return effects;
        }

        private void AddTalentBuff(Actor actor, TalentBuff buff)
        {
            if (!talentBuffs.TryGetValue(actor, out var buffs))
                talentBuffs.Add(actor, buffs = new List<TalentBuff>());
            if (buff.SpeedMultiplier != 0)
                UpdateTalentActionSpeed(actor, buffs);
            buff.DisplayOrder = ++effectDisplayOrder;
            buffs.Add(buff);
        }

        private static void UpdateTalentActionSpeed(Actor actor, List<TalentBuff> buffs) =>
            actor.ActionSpeed = Mathf.Max(1, actor.Participant.ActionSpeed * (1 + buffs.Sum(buff => buff.SpeedMultiplier)));

        private void AdvanceTalentBuffs(Actor actor)
        {
            if (!talentBuffs.TryGetValue(actor, out var buffs))
                return;
            for (int index = buffs.Count - 1; index >= 0; index--)
            {
                var buff = buffs[index];
                if (buff.EndsAfterTurn)
                    continue;
                if (--buff.Turns > 0)
                    continue;
                // Shipped Buff.OnStart and OnEnd both recalculate before the list mutation.
                if (buff.SpeedMultiplier != 0)
                    UpdateTalentActionSpeed(actor, buffs);
                buffs.RemoveAt(index);
            }
        }

        private float ChessDefense(Actor actor, int ability) => input.RoleAttributes
            ? RoleAbility(actor, ability)
            : Mathf.Max(0, TalentAdjustedAbility(actor, ability, TechniqueAdjustedAbility(actor, ability,
                actor.BaseAbility(ability, actor.Level))) + LinkBonus(actor, ability));

        private float TalentAdjustedAbility(Actor actor, int ability, float baseline)
        {
            float delta = 0, scale = 1;
            SumTalentModifiers(actor, ability, ref scale, ref delta);
            return baseline * scale + delta;
        }

        private void SumTalentModifiers(Actor actor, int ability, ref float scale, ref float delta)
        {
            if (!talentBuffs.TryGetValue(actor, out var buffs))
                return;
            foreach (var buff in buffs)
            {
                if (buff.Ability != ability)
                    continue;
                if (buff.Kind == TalentBuffKind.Attribute)
                    delta += buff.Value;
                else if (buff.Kind == TalentBuffKind.AttributeScale)
                    scale += buff.Value;
            }
        }

        private void PushFromOrigin(Actor actor)
        {
            // 55401 has empty entryTime. Original Push starts at direction * 0, then walks
            // toward the recipient until the first free ground cell or its current position.
            Vector2Int cell = Vector2Int.zero;
            while (cell != actor.Location)
            {
                if (terrain.CanEnter(cell) && Occupant(cell) == null)
                {
                    actor.Location = cell;
                    return;
                }
                cell.x += Math.Sign(actor.Location.x - cell.x);
                cell.y += Math.Sign(actor.Location.y - cell.y);
            }
        }

        private void ShiftNextTo(Actor caster, Actor target)
        {
            Vector2Int delta = caster.Location - target.Location;
            if (Mathf.Abs(delta.x) + Mathf.Abs(delta.y) == 1)
                return;
            var destinations = TalentSquare(target.Location, 1, allowOccupied: true);
            if (destinations.Count == 0)
                return;
            Vector2Int selected = destinations[LegacyCareerChessTerrain.Roll(random, 0, destinations.Count)];
            if (Occupant(selected) is { } displaced)
            {
                for (int radius = 1; radius <= Mathf.Max(terrain.Width, terrain.Height); radius++)
                {
                    var candidates = TalentSquare(selected, radius, allowOccupied: false);
                    if (candidates.Count == 0)
                        continue;
                    displaced.Location = candidates[LegacyCareerChessTerrain.Roll(random, 0, candidates.Count)];
                    break;
                }
            }
            if (Occupant(selected) is not { } occupant || occupant == caster)
                caster.Location = selected;
        }

        private List<Vector2Int> TalentSquare(Vector2Int center, int radius, bool allowOccupied)
        {
            var cells = new List<Vector2Int>();
            for (int ring = 1; ring <= radius; ring++)
            {
                // Utility.GetAroundPositionInSquare enumerates up, down, left; its right loop never enters.
                for (int x = center.x - ring; x <= center.x + ring; x++)
                    Add(x, center.y + ring);
                for (int x = center.x + ring; x >= center.x - ring; x--)
                    Add(x, center.y - ring);
                for (int y = center.y - ring + 1; y < center.y + ring; y++)
                    Add(center.x - ring, y);
            }
            return cells;

            void Add(int x, int y)
            {
                var cell = new Vector2Int(x, y);
                if (terrain.CanEnter(cell) && (allowOccupied || Occupant(cell) == null))
                    cells.Add(cell);
            }
        }
    }
}
