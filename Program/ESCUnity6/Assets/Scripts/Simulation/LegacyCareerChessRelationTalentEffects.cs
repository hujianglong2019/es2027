using System;
using UnityEngine;
using Relation = ESportsClub.Simulation.LegacyCareerRelationTalents;

namespace ESportsClub.Simulation
{
    public sealed partial class LegacyCareerChessBoard
    {
        private static bool TryTalent(uint id, out Talent talent)
        {
            if (Talents.TryGetValue(id, out talent))
                return true;
            if (id == 0 || !Relation.TryGet(id, out var source))
                return false;
            TalentTarget target = (source.target, source.count) switch
            {
                (0, 0) => TalentTarget.Any,
                (1, 0) => TalentTarget.Enemy,
                (1, 1) => TalentTarget.EnemyArea,
                (1, 2) => TalentTarget.AllEnemies,
                (2, 0) => TalentTarget.Ally,
                (2, 2) => TalentTarget.AllAllies,
                (3, _) => TalentTarget.Self,
                _ => throw new InvalidOperationException($"Unsupported relationship talent target {source.id}.")
            };
            talent = new Talent(id, source.cost, source.range, target, (TalentRole)source.characters[0],
                area: source.area, relation: source);
            return true;
        }

        private void LaunchRelationTalent(Actor caster, Actor[] targets, Relation.Definition talent)
        {
            foreach (var effect in talent.effects)
            {
                if (RelationEffectTargetsCaster(effect.kind))
                    TryApply(caster, effect);
                else
                    foreach (var target in targets)
                        TryApply(target, effect);
            }
            foreach (var target in targets)
                if (!target.IsAlive)
                    foreach (var effect in talent.onDeath)
                        ApplyRelationTalentEffect(caster, RelationEffectTargetsCaster(effect.kind) ? caster : target, talent, effect);

            void TryApply(Actor recipient, Relation.Effect effect)
            {
                if (LegacyCareerChessTerrain.Roll(random, 0f, 1f) <= RelationValue(caster, talent.chance))
                    ApplyRelationTalentEffect(caster, recipient, talent, effect);
            }
        }

        private static bool RelationEffectTargetsCaster(int kind) => kind is 12 or 19 or 21 or 31;

        private static bool IsMagicDamage(Actor caster, Relation.Effect effect) =>
            effect.damageType == 2 || effect.damageType == 0 && caster.Participant.Combat.IsMagic;

        private void ApplyRelationTalentEffect(Actor caster, Actor recipient, Relation.Definition talent, Relation.Effect effect)
        {
            float magnitude = RelationValue(caster, effect.value);
            int duration = (int)RelationValue(caster, effect.duration);
            switch (effect.kind)
            {
                case 0:
                    bool magic = IsMagicDamage(caster, effect);
                    ApplyTalentDamage(caster, recipient, (uint)talent.id, magnitude, magic);
                    break;
                case 14:
                    ChangeTargetAction(recipient, magnitude);
                    break;
                case 40:
                    ShiftNextTo(caster, recipient);
                    break;
                case 11:
                case 12:
                case 19:
                case 21:
                case 31:
                case 32:
                case 50:
                case 51:
                case 52:
                case 70:
                    // The instant handler does not install temporary modifiers.
                    if (effect.timed)
                        InstallRelationTalentBuff(recipient, effect, magnitude, duration);
                    break;
                default:
                    throw new InvalidOperationException($"Unsupported relationship talent effect {effect.kind}.");
            }
        }

        private static TalentBuffKind RelationBuffKind(int effectKind) =>
            effectKind switch
            {
                21 => TalentBuffKind.ActionReset,
                31 or 32 => TalentBuffKind.AttributeScale,
                50 => TalentBuffKind.Shield,
                51 => TalentBuffKind.PhysicalShield,
                52 => TalentBuffKind.MagicShield,
                70 => TalentBuffKind.MoveLock,
                _ => TalentBuffKind.Attribute
            };

        private void InstallRelationTalentBuff(Actor actor, Relation.Effect effect, float value, int duration)
        {
            var kind = RelationBuffKind(effect.kind);
            // The original uses entryTime as both the lifetime and capacity of a shield.
            var buff = new TalentBuff(effect.kind is 11 or 12 or 31 or 32 ? effect.ability : -1,
                value, effect.kind == 19 ? value : 0, kind) { Turns = duration, Shield = duration };
            if (kind == TalentBuffKind.MoveLock)
                actor.TalentMoveLocked = true;
            AddTalentBuff(actor, buff);
        }

        private void FinishRelationTalentBuffs(Actor actor, ref float reset)
        {
            if (!talentBuffs.TryGetValue(actor, out var buffs))
                return;
            bool usedReset = false;
            for (int index = buffs.Count - 1; index >= 0; index--)
            {
                var buff = buffs[index];
                if (!buff.EndsAfterTurn)
                    continue;
                if (buff.Kind == TalentBuffKind.ActionReset && !usedReset)
                {
                    reset = buff.Value;
                    usedReset = true;
                }
                if (--buff.Turns > 0)
                    continue;
                if (buff.Kind == TalentBuffKind.MoveLock)
                    actor.TalentMoveLocked = false;
                buffs.RemoveAt(index);
            }
        }

        private static bool Absorbs(TalentBuff buff, bool magic) => buff.Kind == TalentBuffKind.Shield ||
            buff.Kind == (magic ? TalentBuffKind.MagicShield : TalentBuffKind.PhysicalShield);

        // GetShieldValue sums the remaining capacity for each damage type independently.
        // The forecast floors damage at zero even on exact equality. Only the hit can break a shield.
        private float ExpectedAfterShields(Actor actor, float damage, bool magic)
        {
            float capacity = 0;
            if (talentBuffs.TryGetValue(actor, out var buffs))
                foreach (var buff in buffs)
                    if (Absorbs(buff, magic))
                        capacity += buff.Shield;
            return Math.Max(0, damage - capacity);
        }

        private float DamageAfterTalentShields(Actor actor, float damage, bool magic)
        {
            if (!talentBuffs.TryGetValue(actor, out var buffs))
                return damage;
            for (int index = 0; index < buffs.Count; index++)
            {
                var buff = buffs[index];
                if (!Absorbs(buff, magic))
                    continue;
                if (buff.Shield > damage)
                {
                    buff.Shield -= damage;
                    return 0;
                }
                buffs.RemoveAt(index--);
                // In the release the equality branch breaks the shield and returns the incoming damage.
                if (buff.Shield == damage)
                    return damage;
                damage -= buff.Shield;
            }
            return damage;
        }

        private static float RelationValue(Actor source, Relation.Term[] formula) =>
            RelationFormula(source.Participant.HeroId, TalentAttack(source), formula);

        private static float RelationFormula(int heroId, float attack, Relation.Term[] formula)
        {
            if (formula.Length == 0)
                return 0;
            float value = Operand(formula[0]);
            // The authored evaluator folds multiplication/division left-to-right and addition/subtraction right-to-left.
            var groups = new float[(formula.Length + 1) / 2];
            var plus = new bool[groups.Length];
            int group = 0;
            for (int index = 1; index < formula.Length; index += 2)
            {
                float next = Operand(formula[index + 1]);
                switch (formula[index].kind)
                {
                    case 33: value *= next; break;
                    case 34: value /= next; break;
                    case 31:
                    case 32:
                        groups[group] = value;
                        plus[group++] = formula[index].kind == 31;
                        value = next;
                        break;
                    default: throw new InvalidOperationException("Unsupported operator in original relationship talent.");
                }
            }
            for (int index = group - 1; index >= 0; index--)
                value = plus[index] ? groups[index] + value : groups[index] - value;
            return Array.Exists(formula, term => term.opposite) ? -value : value;

            float Operand(Relation.Term term) => term.kind switch
            {
                0 or 1 => term.number,
                21 => TalentRoles.Value[heroId].scores[term.argument],
                28 => attack,
                _ => throw new InvalidOperationException("Unsupported operand in original relationship talent.")
            };
        }
    }
}
