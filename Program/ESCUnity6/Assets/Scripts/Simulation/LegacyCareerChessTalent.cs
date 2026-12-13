using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Simulation
{
    public sealed class LegacyCareerChessTalentUse
    {
        public uint TalentId { get; }
        public int Side { get; }
        public int Position { get; }
        public int SpiritCost { get; }
        public IReadOnlyList<Vector2Int> Targets { get; }

        internal LegacyCareerChessTalentUse(uint talentId, int side, int position, int spiritCost, Vector2Int[] targets) =>
            (TalentId, Side, Position, SpiritCost, Targets) = (talentId, side, position, spiritCost, Array.AsReadOnly(targets));
    }

    public sealed partial class LegacyCareerChessBoard
    {
        // Equipment in the opening qualifier and elimination rounds comes from the original career_data assets.
        private enum TalentTarget { Self, Enemy, AllAllies, AllEnemies, EnemyArea, Ally, Any }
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

        [Serializable]
        private sealed class TalentRolesAsset { public RoleScores[] roles = Array.Empty<RoleScores>(); }

        [Serializable]
        private sealed class RoleScores
        {
            public int hero = 0;
            public int[] scores = Array.Empty<int>();
        }

        private readonly Dictionary<Actor, List<TalentBuff>> talentBuffs = new();
        private enum TalentBuffKind { Attribute, AttributeScale, ActionReset, MoveLock, Shield, PhysicalShield, MagicShield }
        private sealed class TalentBuff
        {
            internal readonly int Ability;
            internal readonly float Value, SpeedMultiplier;
            internal readonly TalentBuffKind Kind;
            internal int Turns = 2;
            internal float Shield;

            internal TalentBuff(int ability = -1, float value = 0, float speedMultiplier = 0, TalentBuffKind kind = TalentBuffKind.Attribute) =>
                (Ability, Value, SpeedMultiplier, Kind) = (ability, value, speedMultiplier, kind);

            internal bool EndsAfterTurn => Kind is TalentBuffKind.ActionReset or TalentBuffKind.MoveLock;
        }

        public uint ActiveTalentId => CanFight && activeIndex >= 0 && !IsComplete &&
            TryTalent(actors[activeIndex].Participant.TalentId, out _) ? actors[activeIndex].Participant.TalentId : 0;
        public int ActiveTalentCost => TryTalent(ActiveTalentId, out var talent) ? talent.Cost : 0;
        public LegacyCareerChessTalentUse LastTalent { get; private set; }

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

        public bool TryUseTalent(Vector2Int cell)
        {
            if (!TryTalent(ActiveTalentId, out var talent))
                return false;
            Actor caster = actors[activeIndex];
            Actor target = Occupant(cell);
            bool used = target != null && HasTalentBudget(caster, talent) &&
                CanTalentTarget(caster, target, caster.Location, talent) && LaunchTalent(caster, target, talent);
            if (used)
                TrackCommand(CommandKind.Talent, cell);
            return used;
        }

        private static bool HasTalentBudget(Actor caster, Talent talent) =>
            caster.Spirit - (caster.Participant.IsManual ? 0 : caster.Participant.SpiritReserve) >= talent.Cost;

        private static bool CanTalentTarget(Actor caster, Actor target, Vector2Int origin, Talent talent) =>
            target.IsAlive && (talent.Target switch
            {
                TalentTarget.Self => caster == target,
                // TalentTargetCount.All bypasses the authored range and includes the caster.
                TalentTarget.AllAllies => target.Side == caster.Side,
                TalentTarget.AllEnemies => target.Side != caster.Side &&
                    (talent.Relation == null || !caster.Participant.IsManual || (target.Location - origin).sqrMagnitude <= talent.Range * talent.Range),
                TalentTarget.Enemy or TalentTarget.EnemyArea => target.Side != caster.Side && (target.Location - origin).sqrMagnitude <= talent.Range * talent.Range,
                TalentTarget.Ally => target.Side == caster.Side && (target.Location - origin).sqrMagnitude <= talent.Range * talent.Range,
                TalentTarget.Any => (target.Location - origin).sqrMagnitude <= talent.Range * talent.Range,
                _ => false
            });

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

        private bool LaunchTalent(Actor caster, Actor target, Talent talent)
        {
            Actor[] targets = talent.Target switch
            {
                TalentTarget.AllAllies => actors.Where(actor => actor.IsAlive && actor.Side == caster.Side).ToArray(),
                TalentTarget.AllEnemies => actors.Where(actor => actor.IsAlive && actor.Side != caster.Side).ToArray(),
                TalentTarget.EnemyArea => actors.Where(actor => actor.IsAlive && actor.Side != caster.Side &&
                    (actor.Location - target.Location).sqrMagnitude <= talent.Area * talent.Area).ToArray(),
                _ => new[] { target }
            };
            LastTalent = new LegacyCareerChessTalentUse(talent.Id, caster.Side, caster.Participant.Position,
                talent.Cost, targets.Select(actor => actor.Location).ToArray());
            if (talent.Relation != null)
            {
                LaunchRelationTalent(caster, targets, talent.Relation);
                return CompleteTalent(caster, talent.Cost);
            }
            int score = TalentRoles.Value[caster.Participant.HeroId].scores[(int)talent.Role];

            if (talent.DamageFactor != 0)
                foreach (Actor recipient in targets)
                {
                    if (!TalentSucceeded())
                        continue;
                    var stats = caster.Participant.Combat;
                    float power = talent.BaseDamage + (stats.Ability(1, caster.Level) + stats.Ability(2, caster.Level)) * score * talent.DamageFactor;
                    float damage = ScaleChessDamage(caster, recipient, power, stats.IsMagic, 1f);
                    damage = DamageAfterTalentShields(recipient, damage, stats.IsMagic);
                    bool killed = ApplyDamage(caster, recipient, damage);
                    LastAttack = new LegacyCareerChessAttack(caster.Side, caster.Participant.Position, caster.Location,
                        recipient.Side, recipient.Participant.Position, recipient.Location, talent.Id, damage, killed);
                }

            if (talent.Id == 25401)
            {
                // LaunchSkill resolves a whole area per effect, not all effects per target.
                foreach (var recipient in targets)
                    if (TalentSucceeded())
                        recipient.Action = Mathf.Max(MinimumAction, recipient.Action - score * 5);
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
                        recipient.Action = Mathf.Max(MinimumAction, recipient.Action - score * 8);
                    // The original uses the temporary ability fields for both effects.
                    if (TalentSucceeded())
                        AddTalentBuff(recipient, new TalentBuff(talent.Id == 25201 ? 1 : 3, -score * 3));
                    if (TalentSucceeded())
                        AddTalentBuff(recipient, new TalentBuff(talent.Id == 25201 ? 2 : 4, talent.Id == 25201 ? score * 3 : -score * 3));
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
                    case 20001: recipient.Action = Mathf.Max(MinimumAction, recipient.Action - 60); break;
                    case 10001: ShiftNextTo(caster, recipient); break;
                    case 40003: AddTalentBuff(caster, new TalentBuff(speedMultiplier: -0.3f)); break;
                    case 50004: recipient.Action += score * 4; break;
                    case 55301: recipient.Action += score * 8; break;
                    case 45301: recipient.Action = Mathf.Max(MinimumAction, recipient.Action - 10); break;
                    case 29001: recipient.Action = Mathf.Max(MinimumAction, recipient.Action - 35); break;
                    case 29002: recipient.Action = Mathf.Max(MinimumAction, recipient.Action - 15); break;
                    case 29003:
                    case 40001:
                        recipient.Action = Mathf.Max(MinimumAction, recipient.Action - 20);
                        break;
                    case 49001: caster.TalentReset = 20; break;
                    case 59001: recipient.Action = Mathf.Max(MinimumAction, recipient.Action - score * 15); break;
                }
            }

            if (talent.Id == 29002 && TalentSucceeded())
                AddTalentBuff(target, new TalentBuff(1, -20));

            // The original target-death rider sets the caster's next initial action value for one finish.
            if ((talent.Id is 15301 or 15302) && !target.IsAlive)
                caster.TalentReset = 80;

            return CompleteTalent(caster, talent.Cost);
        }

        private bool CompleteTalent(Actor caster, int cost)
        {
            caster.Spirit -= cost;
            caster.SkillSpiritSpent += cost;
            FinishTurn(0);
            CheckForOutcome();
            return true;
        }

        // LaunchSkill samples each effect and each recipient even when the authored chance is 100%.
        private bool TalentSucceeded() => LegacyCareerChessTerrain.Roll(random, 0f, 1f) <= 1f;

        private void AddTalentBuff(Actor actor, TalentBuff buff)
        {
            if (!talentBuffs.TryGetValue(actor, out var buffs))
                talentBuffs.Add(actor, buffs = new List<TalentBuff>());
            if (buff.SpeedMultiplier != 0)
                UpdateTalentActionSpeed(actor, buffs);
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

        private float ChessDefense(Actor actor, int ability) => Mathf.Max(0,
            TalentAdjustedAbility(actor, ability, TechniqueAdjustedAbility(actor, ability, actor.Participant.Combat.Ability(ability, actor.Level))));

        private float TalentAdjustedAbility(Actor actor, int ability, float baseline)
        {
            if (!talentBuffs.TryGetValue(actor, out var buffs))
                return baseline;
            float delta = 0, scale = 1;
            foreach (var buff in buffs)
            {
                if (buff.Ability != ability)
                    continue;
                if (buff.Kind == TalentBuffKind.Attribute)
                    delta += buff.Value;
                else if (buff.Kind == TalentBuffKind.AttributeScale)
                    scale += buff.Value;
            }
            return baseline * scale + delta;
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
