using System;
using System.Collections.Generic;
using UnityEngine;
using Technique = ESportsClub.Simulation.LegacyCareerChessTechnique;

namespace ESportsClub.Simulation
{
    public sealed partial class LegacyCareerChessBoard
    {
        private readonly Dictionary<Actor, List<TechniqueBuff>> techniqueBuffs = new();

        // Like SkillLogData, these belong only to the latest resolved action. The original
        // caption shows the signed skill amount even when the gauge stops at -25.
        private readonly List<(Vector2Int Cell, float Amount, uint Technique, bool Reset)> actionChanges = new();
        internal IReadOnlyList<(Vector2Int Cell, float Amount, uint Technique, bool Reset)> LastActionChanges => actionChanges;

        private void ChangeTargetAction(Actor target, float amount, uint technique = 0)
        {
            target.Action = Mathf.Max(MinimumAction, target.Action + amount);
            actionChanges.Add((target.Location, amount, technique, false));
        }

        private sealed class TechniqueBuff
        {
            internal readonly Technique.ChangeKind Kind;
            internal readonly int Ability;
            internal readonly float Value;
            internal int Turns, DisplayOrder;

            internal TechniqueBuff(Technique.ChangeKind kind, int ability, float value, int turns) =>
                (Kind, Ability, Value, Turns) = (kind, ability, value, turns);
        }

        // The original attachment calls the chance routine for each authored effect, including a 100% chance.
        private void ActivateTechnique(Actor actor, Actor target, Technique.Phase phase)
        {
            var effect = actor.Participant.Combat.Technique;
            if (effect == null || effect.timing != phase ||
                effect.target == Technique.Target.Enemy && actor.Side == target.Side ||
                effect.target == Technique.Target.Ally && actor.Side != target.Side ||
                !TechniqueCondition(effect, actor, target))
                return;

            foreach (var change in effect.changes)
            {
                // LaunchSkill looks up the living target again after the hit. Self effects
                // (notably a reset on kill) still have a recipient and roll normally.
                if (input.TalentTechniques && !target.IsAlive &&
                    change.type is Technique.ChangeKind.TargetAction or Technique.ChangeKind.TargetScale)
                    continue;
                if ((float)random.NextDouble() > Technique.Amount(effect.success))
                    continue;
                float value = Technique.Amount(change.values);
                switch (change.type)
                {
                    case Technique.ChangeKind.TargetAction:
                        if (target.IsAlive)
                            ChangeTargetAction(target, value, effect.id);
                        break;
                    case Technique.ChangeKind.ResetAction when change.entry != 0:
                        AddTechniqueBuff(actor, change, -1, value);
                        actionChanges.Add((actor.Location, value, effect.id, true));
                        break;
                    case Technique.ChangeKind.FlatAttribute when change.entry != 0:
                        AddTechniqueBuff(actor, change, change.championAbilityTemp, value);
                        break;
                    case Technique.ChangeKind.SelfScale when change.entry != 0:
                        AddTechniqueBuff(actor, change, change.selfChampionAbilityPercentTemp, value);
                        break;
                    case Technique.ChangeKind.TargetScale when change.entry != 0 && target.IsAlive:
                        AddTechniqueBuff(target, change, change.targetChampionAbilityPercentTemp, value);
                        break;
                    case Technique.ChangeKind.TransferPlayerAbility when change.entry != 0 && target.IsAlive:
                        // The shipping game registers two ChangeTargetAbilityValue markers.
                        // GetBuffPlayerAbility only reads Percent effects, so the values stay visual.
                        float transfer = value * (change.transferAbility == 1
                            ? actor.Participant.Combat.Solo : actor.Participant.Combat.Teamfight);
                        AddTechniqueBuff(actor, change, change.transferAbility, -transfer);
                        AddTechniqueBuff(target, change, change.transferAbility, transfer);
                        break;
                    // Instant temporary scales register no active modifier in the original runtime.
                    case Technique.ChangeKind.SelfScale:
                        break;
                }
            }
        }

        private bool TechniqueCondition(Technique effect, Actor actor, Actor target)
        {
            float value;
            switch (effect.condition)
            {
                case Technique.Check.None: return true;
                case Technique.Check.OwnHealthPercent: value = 100 * actor.Health / actor.MaximumHealth; break;
                case Technique.Check.NearbyPlayers:
                    if (effect.playerType == Technique.Target.Self)
                    {
                        value = 1;
                        break;
                    }
                    value = 0;
                    foreach (var candidate in actors)
                    {
                        if (candidate.IsAlive && MatchesSide(effect.playerType, actor, candidate) &&
                            Vector2.Distance(actor.Location, candidate.Location) <= effect.playerCountRange)
                            value++;
                    }
                    break;
                case Technique.Check.TargetAction: value = target.Action; break;
                case Technique.Check.TargetDefeated: return !target.IsAlive;
                case Technique.Check.TargetSkillKind: return target.Participant.Combat.AttackKind == effect.targetSkillType;
                case Technique.Check.Range: value = Vector2.Distance(actor.Location, target.Location); break;
                case Technique.Check.TargetHealthPercent: value = 100 * target.Health / target.MaximumHealth; break;
                default: throw new NotSupportedException($"Unknown acquired technique condition {effect.condition}.");
            }
            return Technique.Compare(effect.conditionCompare, value, effect.conditionValue);
        }

        private static bool MatchesSide(Technique.Target category, Actor source, Actor target) => category switch
        {
            Technique.Target.Enemy => target.Side != source.Side,
            Technique.Target.Ally => target.Side == source.Side,
            _ => true
        };

        private void AddTechniqueBuff(Actor actor, Technique.Change change, int ability, float value)
        {
            if (!techniqueBuffs.TryGetValue(actor, out var buffs))
                techniqueBuffs.Add(actor, buffs = new List<TechniqueBuff>());
            buffs.Add(new TechniqueBuff(change.type, ability, value, change.duration) { DisplayOrder = ++effectDisplayOrder });
        }

        private float TechniqueAdjustedAbility(Actor actor, int ability, float baseValue)
        {
            float multiplier = 1f, delta = 0f;
            SumTechniqueModifiers(actor, ability, ref multiplier, ref delta);
            return baseValue * multiplier + delta;
        }

        private void SumTechniqueModifiers(Actor actor, int ability, ref float multiplier, ref float delta)
        {
            if (!techniqueBuffs.TryGetValue(actor, out var buffs))
                return;
            foreach (var buff in buffs)
            {
                if (buff.Kind == Technique.ChangeKind.TransferPlayerAbility || buff.Ability != ability)
                    continue;
                if (buff.Kind == Technique.ChangeKind.FlatAttribute)
                    delta += buff.Value;
                else
                    multiplier += buff.Value;
            }
        }

        private void AdvanceTechniqueBuffs(Actor actor, bool atTurnEnd, ref float reset)
        {
            if (!techniqueBuffs.TryGetValue(actor, out var buffs))
                return;
            bool adjustedReset = false;
            for (int index = buffs.Count - 1; index >= 0; index--)
            {
                var buff = buffs[index];
                bool isReset = buff.Kind == Technique.ChangeKind.ResetAction;
                if (isReset != atTurnEnd)
                    continue;
                if (isReset && !adjustedReset)
                {
                    reset = buff.Value;
                    adjustedReset = true;
                }
                if (--buff.Turns <= 0)
                    buffs.RemoveAt(index);
            }
        }
    }
}
