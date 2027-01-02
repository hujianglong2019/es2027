using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ESportsClub.Simulation;
using XLua;
using Instruction = ESportsClub.Club.LegacyOpeningMobaTactics.Instruction;
using LeagueTeam = ESportsClub.Club.LegacyOpeningLeague.LeagueTeam;
using Morale = ESportsClub.Club.LegacyOpeningTeamRelations.MoraleState;
using Pick = ESportsClub.Club.LegacyOpeningMobaDraft.Pick;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningMobaMatchInput
    {
        public enum Position { Top, Jungle, Mid, Adc, Support }

        public sealed class Starter
        {
            public int MemberId { get; }
            public string Nickname { get; }
            public Position Lane { get; }
            public int HeroId { get; }
            public int SkillIndex { get; }
            public int SelectedSkillEffectId { get; }
            // Live detail only. Older match recordings have the effect but no skill card or star count.
            internal LegacyStarterRoster.HeroSkill? EquippedSkill { get; }
            public int ActiveSkillEffectId { get; }
            public int HeroSkillLevel { get; }
            public IReadOnlyList<float> Abilities { get; }
            internal IReadOnlyList<float> BaseAbilities { get; }
            internal int Potential { get; }
            internal IReadOnlyList<float> MoraleBonuses { get; }
            internal string MainPosition { get; }
            internal string Figure { get; }
            internal string CustomFigure { get; }
            public float RecallHealthFraction { get; }

            internal Starter(Position lane, LegacyOpeningMobaReplay.Starter saved)
            {
                (MemberId, HeroId, SkillIndex, SelectedSkillEffectId, ActiveSkillEffectId, HeroSkillLevel) =
                    (saved.id, saved.hero, saved.skill, saved.selectedEffect, saved.activeEffect, saved.mastery);
                (Nickname, MainPosition, Figure, CustomFigure, Lane, RecallHealthFraction) =
                    (saved.name, saved.position, saved.figure, saved.customFigure, lane, saved.recall);
                Potential = saved.potential;
                (Abilities, BaseAbilities, MoraleBonuses) =
                    (Array.AsReadOnly(saved.abilities), Array.AsReadOnly(saved.original), Array.AsReadOnly(saved.morale));
            }

            internal Starter(LegacyOpeningLeague.LeagueMember member, Position lane, Pick pick, int mastery,
                float recallHealthFraction, Rules rules, float moraleAdjustment)
            {
                if (member.Id != pick.MemberId)
                    throw new InvalidOperationException("The completed draft does not match the current starting lineup.");

                MemberId = member.Id;
                var identity = member.Draft.PlayerIdentity;
                (Figure, CustomFigure) = (identity.Figure, identity.CustomFigure);
                Nickname = string.IsNullOrWhiteSpace(identity.Nickname) ? identity.Name?.Trim() ?? string.Empty : identity.Nickname;
                Lane = lane;
                HeroId = pick.HeroId;
                SkillIndex = pick.SkillIndex;
                SelectedSkillEffectId = pick.SkillEffectId;
                if (SkillIndex > 0)
                    EquippedSkill = member.Draft.Development.Skills[SkillIndex - 1];
                RecallHealthFraction = recallHealthFraction;

                var morale = rules.GetMorale(member.Draft.Endurance, moraleAdjustment);
                (HeroSkillLevel, ActiveSkillEffectId) = Rules.SkillState(morale, mastery, SelectedSkillEffectId);
                float positionMultiplier = string.Equals(member.Draft.Positions[0], lane.ToString(),
                    StringComparison.OrdinalIgnoreCase) ? 1f : rules.PositionDebuff;
                MainPosition = member.Draft.Positions[0];
                BaseAbilities = member.Draft.Abilities;
                Potential = member.Draft.Potential;
                MoraleBonuses = Array.AsReadOnly(BaseAbilities.Select((ability, index) =>
                    LegacyOpeningTeamRelations.AbilityMoraleModifier(ability, index, morale)).ToArray());
                // MobaCorePlayer.Init applies only the lane penalty to GetAblilityMoba.
                // CfgMentalPhysical.attributeFactor is not part of the released match formula.
                Abilities = Array.AsReadOnly(BaseAbilities.Select((ability, index) =>
                    (ability + MoraleBonuses[index]) * positionMultiplier).ToArray());
            }
        }

        public sealed class Side
        {
            public int TeamId { get; }
            public int Index { get; }
            public IReadOnlyList<int> TeamInstructions { get; }
            public IReadOnlyList<Starter> Starters { get; }
            internal int DefenceAttitude { get; }
            internal LegacyOpeningMobaTactics.LanePlan CustomLanes { get; }

            internal Side(LeagueTeam team, int index, IReadOnlyList<Pick?> picks, Func<int, int, int> mastery, Rules rules,
                Func<int, float> moraleAdjustment = null)
            {
                TeamId = team.Id;
                Index = index;
                DefenceAttitude = team.MobaTactics.GetInstruction(Instruction.DefenceAttitude);
                CustomLanes = team.MobaTactics.CustomLanes;
                TeamInstructions = Array.AsReadOnly(new[]
                {
                    team.MobaTactics.GetInstruction(Instruction.JungleGank),
                    team.MobaTactics.GetInstruction(Instruction.MidGank),
                    team.MobaTactics.GetInstruction(Instruction.TopAttitude),
                    team.MobaTactics.GetInstruction(Instruction.MidAttitude),
                    team.MobaTactics.GetInstruction(Instruction.BotAttitude)
                });
                var starters = new Starter[LegacyOpeningMobaTactics.StarterCount];
                for (int position = 0; position < starters.Length; position++)
                {
                    var lane = (Position)position;
                    var pick = picks[position].Value;
                    var recallHealth = lane switch
                    {
                        Position.Top => rules.RecallHealthByAttitude[TeamInstructions[(int)Instruction.TopAttitude]],
                        Position.Mid => rules.RecallHealthByAttitude[TeamInstructions[(int)Instruction.MidAttitude]],
                        Position.Adc or Position.Support => rules.RecallHealthByAttitude[TeamInstructions[(int)Instruction.BotAttitude]],
                        _ => 0.5f
                    };
                    var member = team.Members[position];
                    starters[position] = new Starter(member, lane, pick, mastery(position, pick.HeroId), recallHealth,
                        rules, moraleAdjustment?.Invoke(member.Id) ?? 0f);
                }
                Starters = Array.AsReadOnly(starters);
            }

            internal Side(int teamId, int index, LegacyOpeningMobaReplay.Side saved)
            {
                (TeamId, Index) = (teamId, index);
                DefenceAttitude = saved.instructions[(int)Instruction.DefenceAttitude];
                CustomLanes = new LegacyOpeningMobaTactics.LanePlan(saved.customLanes, saved.laneMask);
                TeamInstructions = Array.AsReadOnly(saved.instructions.Take((int)Instruction.DefenceAttitude).ToArray());
                Starters = Array.AsReadOnly(saved.starters.Select((starter, slot) => new Starter((Position)slot, starter)).ToArray());
            }

            internal int[] CopyLiveInstructions()
            {
                var instructions = new int[LegacyOpeningMobaTactics.InstructionCount];
                for (int i = 0; i < TeamInstructions.Count; i++)
                    instructions[i] = TeamInstructions[i];
                instructions[(int)Instruction.DefenceAttitude] = DefenceAttitude;
                return instructions;
            }
        }

        public LegacyOpeningLeague.PlayerFixture Fixture { get; }
        public int Seed { get; }
        public int GameNumber { get; }
        public Side Player { get; }
        public Side Opponent { get; }

        public LegacyMobaRandom CreateSimulationRandom() => new(Seed);

        internal LegacyOpeningMobaMatchInput(LegacyOpeningLeague.PlayerFixture fixture, int seed, Side player, Side opponent,
            int gameNumber)
        {
            Fixture = fixture;
            Seed = seed;
            Player = player;
            Opponent = opponent;
            GameNumber = gameNumber;
        }

        internal sealed class Rules
        {
            internal static (int Level, int Effect) SkillState(Morale morale, int mastery, int effect) =>
                (Math.Max(0, mastery - (morale == Morale.Poor ? 1 : 0)), morale == Morale.Bad ? 0 : effect);

            private readonly (int Endurance, int Value)[] enduranceMorale;
            internal readonly float PositionDebuff;
            internal readonly float[] RecallHealthByAttitude;

            internal Rules(LuaTable common, LuaTable members)
            {
                const string positionKey = "positionDebuffer";
                using var position = LegacyOpeningConfig.Table(common, positionKey, "CfgCommon");
                PositionDebuff = (float)LegacyOpeningConfig.Number(position, "value", positionKey);

                const string recallKey = "mobaBackBaseHpPercentByAttitude";
                using var recall = LegacyOpeningConfig.Table(common, recallKey, "CfgCommon");
                using var thresholds = LegacyOpeningConfig.Table(recall, "value", recallKey);
                RecallHealthByAttitude = Enumerable.Range(1, thresholds.Length)
                    .Select(index => (float)LegacyOpeningConfig.Number(thresholds, index, recallKey)).ToArray();

                const string moraleKey = "CfgTeamMemberEnduranceMorale";
                using var morale = LegacyOpeningConfig.Table(members, moraleKey, "CfgTeamMember.lua");
                enduranceMorale = new (int, int)[morale.Length];
                for (int i = 0; i < enduranceMorale.Length; i++)
                {
                    using var band = LegacyOpeningConfig.Table(morale, i + 1, moraleKey);
                    enduranceMorale[i] = (LegacyOpeningConfig.Integer(band, "endurance", moraleKey),
                        LegacyOpeningConfig.Integer(band, "morale", moraleKey));
                }

                if (PositionDebuff is <= 0f or > 1f || RecallHealthByAttitude.Length != 3 ||
                    RecallHealthByAttitude.Any(health => health is <= 0f or > 1f) || enduranceMorale.Length == 0)
                    throw new InvalidDataException("Invalid opening MOBA player parameters.");
            }

            internal Morale GetMorale(int endurance, float adjustment)
            {
                float value = Array.Find(enduranceMorale, band => endurance > band.Endurance).Value + adjustment;
                return LegacyOpeningTeamRelations.ClassifyMorale(value);
            }
        }
    }
}
