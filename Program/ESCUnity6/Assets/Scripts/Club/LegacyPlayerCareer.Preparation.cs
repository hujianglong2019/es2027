using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Simulation;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        // TeamData property order in the original mobaLineupData.teamInstruction.
        internal enum PracticeTactic
        {
            JungleRoam, MidRoam, TopAttitude, MidAttitude, BottomAttitude, CustomLane,
            LaneMask, Defense, KeyPeriod, Control
        }

        internal sealed class CareerPracticeChessSetup
        {
            internal int Seed { get; }
            internal int OpponentId { get; }
            internal int BestOf { get; }
            internal IReadOnlyList<PracticeChessMember> Blue { get; }
            internal IReadOnlyList<PracticeChessMember> Red { get; }
            internal IReadOnlyList<int> TeamInstruction { get; }

            internal CareerPracticeChessSetup(int seed, PracticeChessMember[] blue, PracticeChessMember[] red,
                IReadOnlyList<int> instructions, int opponentId, int bestOf) =>
                (Seed, Blue, Red, TeamInstruction, OpponentId, BestOf) =
                    (seed, Array.AsReadOnly(blue), Array.AsReadOnly(red), instructions, opponentId, bestOf);
        }

        internal sealed class PracticeChessMember
        {
            internal int MemberId { get; }
            internal int RoleId { get; }
            internal int Position { get; }
            internal int HeroId { get; }
            internal int SkillIndex { get; }
            internal int SkillId { get; }
            internal int SkillEffectId { get; }
            internal uint LearnedEffectId { get; }
            internal int Duty { get; }
            internal int TalentId { get; }
            internal int Level { get; }
            internal IReadOnlyList<float> Ability { get; }
            internal float SpiritLimit { get; }
            internal float StressLimit { get; }

            internal PracticeChessMember(int memberId, int roleId, int position, int hero,
                LegacyPlayerCareerDraftRules.DraftSkill skill, uint learnedEffect, int duty, int talent, int level, float[] ability,
                float spiritLimit, float stressLimit)
            {
                (MemberId, RoleId, Position, HeroId, Duty, TalentId, Level, Ability) =
                    (memberId, roleId, position, hero, duty, talent, level, Array.AsReadOnly(ability));
                (SkillIndex, SkillId, SkillEffectId, LearnedEffectId) =
                    (skill?.index ?? 0, skill?.id ?? 0, skill?.effect ?? 0, learnedEffect);
                (SpiritLimit, StressLimit) = ResolveMatchLimits(spiritLimit, stressLimit, level);
            }
        }

        private static readonly int[] DefaultTactics = { 0, 3, 0, 0, 0, 0, 0, 0, 0, 1 };
        private static readonly int[] DefaultLanes = { 0, 1, 1, 2, 2 };
        private const int FirstSetupStage = 1, LastSetupStage = 3;
        private const int ChessStage = 4;

        internal IReadOnlyList<int> PracticeDuties => Array.AsReadOnly(current.practice.duties is { Length: > 0 }
            ? current.practice.duties : LegacyPlayerCareerDraftRules.Original.slotDuties);
        internal IReadOnlyList<int> PracticeCustomLanes => Array.AsReadOnly(current.practice.customLanes is { Length: > 0 }
            ? current.practice.customLanes : current.teamLanes is { Length: > 0 } ? current.teamLanes : DefaultLanes);
        internal IReadOnlyList<int> PracticeTactics => Array.AsReadOnly(current.practice.tactics is { Length: > 0 }
            ? current.practice.tactics : current.teamInstructions is { Length: > 0 } ? current.teamInstructions : DefaultTactics);
        internal int PracticeSetupUnlocked => Math.Max(current.practice.setupUnlocked, SetupStage(Node.id));

        internal bool SetPracticeDuty(int position, int duty)
        {
            if (Node.action != "PracticeDuty" || (uint)position >= 5 || (uint)duty >= 5 || PracticeDuties[position] == duty ||
                duty == 0 && PracticeDuties.Count(value => value == 0) == 2)
                return false;
            var next = current;
            next.practice.duties = PracticeDuties.ToArray();
            next.practice.duties[position] = duty;
            Commit(next, Node.id);
            return true;
        }

        internal LegacyPlayerCareerDraftRules.Decision PracticePick(int side, int position) =>
            PracticeDraftDecisions.Single(pick => !pick.IsBan && pick.Side == side && pick.Slot == position);

        internal IReadOnlyList<LegacyPlayerCareerDraftRules.Talent> PracticeOwnedTalents(int side, int position)
        {
            var talents = StarterTalents(current, RoleFor(side, position));
            return (MemberIdFor(side, position) == 0 ? PlayerTalents(current, talents) : talents).ToArray();
        }

        internal readonly struct ChessMemberProfile
        {
            internal string Name { get; }
            internal string Nickname { get; }
            internal string Club { get; }
            internal int Level { get; }
            internal int? RemainingExperience { get; }
            internal IReadOnlyList<float> Abilities { get; }
            internal float Spirit { get; }
            internal float Stress { get; }

            internal ChessMemberProfile(LegacyPlayerCareer career, LegacyCareerChessParticipant player,
                float spirit, float stress, bool ladder)
            {
                int id = player.MemberId;
                Level = player.Combat.RoleLevel.Value;
                Spirit = spirit;
                Stress = stress;
                // UICareerTeamMember masks ladder NPCs, but shows their matched role level.
                // The radar reads the configured role, not a hero's stats or stress-adjusted combat values.
                if (ladder && id != 0)
                {
                    var npc = career.EveningOpponents.SelectMany(team => team.members).First(role => role.id == -id);
                    Nickname = "???";
                    Name = Club = "?";
                    RemainingExperience = null;
                    Abilities = npc.baseAbility.Select((value, i) => value + npc.addAbilityPerLevel[i] * (npc.level - 1)).ToArray();
                    return;
                }
                var member = career.PracticeMember(id);
                Name = id == 0 ? career.PlayerName : id > 0 ? career.ActorName(id) : member.name;
                Nickname = id == 0 ? career.PlayerNickname : member.nickname;
                Club = id >= 0 ? career.TeamName : career.ActivePracticeOpponent.name;
                Abilities = career.CareerMatchAttributes(member, Level).Ability;
                float experience = id < 0 ? 0 : career.LadderMemberProgress(id).Experience;
                RemainingExperience = Math.Max(0, (int)Math.Ceiling(ExperienceForLevel(Level) - experience));
            }
        }

        internal ChessMemberProfile ChessProfile(LegacyCareerChessFrame frame, LegacyCareerChessOutcome outcome,
            int index, bool ladder)
        {
            var piece = frame.Pieces[index];
            var result = outcome?.Participants[index];
            return new ChessMemberProfile(this, piece.Participant, result?.Spirit ?? piece.Spirit,
                result?.Stress ?? piece.Stress, ladder);
        }

        internal LegacyPlayerCareerDraftRules.Talent[] ChessOwnedTalents(int member, bool ladder)
        {
            int role = member == 0 ? PlayerRole.id : ladder ? -member : PracticeMember(member).role;
            var starter = StarterTalents(current, LegacyPlayerCareerDraftRules.GetRole(role));
            // Early ladder journals predate relationship rewards. Keep their original pool on reload.
            bool includeRewards = member == 0 && (!ladder || ActiveLadderAttempt.relationRules > 0);
            return (includeRewards ? PlayerTalents(current, starter) : starter).ToArray();
        }

        private static IEnumerable<LegacyPlayerCareerDraftRules.Talent> StarterTalents(Checkpoint save,
            LegacyPlayerCareerDraftRules.SourceRole role) => LegacyPlayerCareerDraftRules.StarterTalents(role, save.starterTalentVersion);

        private static IEnumerable<LegacyPlayerCareerDraftRules.Talent> PlayerTalents(Checkpoint save,
            IEnumerable<LegacyPlayerCareerDraftRules.Talent> starter) => starter.Concat(NpcEarnedRewards(save)
                .Where(reward => reward.talent is > 0 and < 100000).Select(reward => (uint)reward.talent)
                .Distinct().Select(LegacyPlayerCareerDraftRules.AuthoredRelationTalent).Where(talent => talent != null))
                .GroupBy(talent => talent.id).Select(group => group.First());

        internal static string TalentRequirement(LegacyPlayerCareerDraftRules.Talent talent)
        {
            bool english = LegacyTitleGameSettings.English;
            var classes = english ? EnglishTrainingClasses : TrainingHeroClasses;
            string required = string.Join(english ? " + " : "和", talent.characters.Where(id => id != 0).Distinct()
                .Select(id => (uint)id < classes.Length ? classes[id] : $"#{id}"));
            return required.Length == 0 ? "" : english ? $"Requires {required}" : $"需要{required}英雄";
        }

        internal bool PracticeTalentEligible(LegacyPlayerCareerDraftRules.Talent talent, int heroId) =>
            MeetsHeroRequirement(talent, heroId);

        internal int PracticeSelectedTalent(int side, int position)
        {
            if (MemberIdFor(side, position) == 0 && current.practice.talentChanged)
                return current.practice.talent;
            return DefaultPracticeTalent(side, position, PracticePick(side, position).HeroId)?.id ?? 0;
        }

        internal LegacyPlayerCareerDraftRules.Talent DefaultPracticeTalent(int side, int position, int hero)
        {
            // All authored starting roles in this first practice own one talent.
            return StarterTalents(current, RoleFor(side, position)).FirstOrDefault(t => MeetsHeroRequirement(t, hero));
        }

        internal bool SetPracticeTalent(int position, int talent)
        {
            if (Node.action != "PracticeTalents" || (uint)position >= 5 || MemberIdFor(0, position) != 0 ||
                PracticeSelectedTalent(0, position) == talent ||
                talent != 0 && !PracticeOwnedTalents(0, position).Any(option => option.id == talent &&
                    MeetsHeroRequirement(option, PracticePick(0, position).HeroId)))
                return false;

            var next = current;
            next.practice.talentChanged = true;
            next.practice.talent = talent;
            Commit(next, Node.id);
            return true;
        }

        internal bool SetPracticeTactic(PracticeTactic field, int value)
        {
            if (Node.action != "PracticeTactics" || field == PracticeTactic.LaneMask ||
                !ValidTactic(field, value) || PracticeTactics[(int)field] == value)
                return false;
            var next = current;
            next.practice.tactics = PracticeTactics.ToArray();
            next.practice.tactics[(int)field] = value;
            if (field == PracticeTactic.CustomLane && value != 0)
            {
                // The five assignments already selected on the form must apply without a second click.
                next.practice.customLanes = PracticeCustomLanes.ToArray();
                next.practice.tactics[(int)PracticeTactic.LaneMask] = LaneMask(next.practice.customLanes);
            }
            else if (current.practice.tactics is not { Length: > 0 })
                next.practice.customLanes = current.teamLanes;
            CommitTeamInstructions(next);
            return true;
        }

        internal bool SetPracticeLane(int position, int lane)
        {
            if (Node.action != "PracticeTactics" || PracticeTactics[(int)PracticeTactic.CustomLane] == 0 ||
                (uint)position >= 5 || lane < -1 || lane > 2 || PracticeCustomLanes[position] == lane)
                return false;
            var next = current;
            next.practice.customLanes = PracticeCustomLanes.ToArray();
            next.practice.customLanes[position] = lane;
            next.practice.tactics = PracticeTactics.ToArray();
            next.practice.tactics[(int)PracticeTactic.LaneMask] = LaneMask(next.practice.customLanes);
            CommitTeamInstructions(next);
            return true;
        }

        private void CommitTeamInstructions(Checkpoint next)
        {
            // SetPracticeTactic / SetPracticeLane copy the affected arrays before editing.
            next.teamInstructions = next.practice.tactics;
            next.teamLanes = next.practice.customLanes;
            Commit(next, Node.id);
        }

        internal bool OpenPracticeSetupStage(int stage)
        {
            if (SetupStage(Node.id) is < FirstSetupStage or > LastSetupStage ||
                stage < FirstSetupStage || stage > PracticeSetupUnlocked || stage == SetupStage(Node.id))
                return false;
            var next = current;
            next.practice.setupUnlocked = PracticeSetupUnlocked;
            string prefix = IsFinalMatchNode(Node.id) ? FinalPrefix : IsJuneIBoxMatchNode(Node.id) ? JuneIBoxPrefix : IsMayAcGameMatchNode(Node.id) ? MayAcGamePrefix :
                IsMayKnockoutMatchNode(Node.id) ? MayKnockoutPrefix : IsAprilPrelimMatchNode(Node.id) ? AprilPrelimPrefix : IsQualifierMatch ? QualifierPrefix : IsEveningPractice ? "evening3:" : "practice:";
            Commit(next, prefix + (stage switch { 1 => "duty", 2 => "talents", _ => "tactics" }));
            return true;
        }

        internal bool AdvancePracticePreparation()
        {
            int stage = SetupStage(Node.id);
            if (stage is < FirstSetupStage or > LastSetupStage)
                return false;
            var next = current;
            next.practice.draftAwaitingConfirmation = false;
            next.practice.setupUnlocked = Math.Min(LastSetupStage, Math.Max(PracticeSetupUnlocked, stage + 1));
            if (stage == LastSetupStage)
                next.practice.BeginBattle(NewPracticeSimulationSeed());
            Commit(next, Node.next[0]);
            return true;
        }

        private int NewPracticeSimulationSeed()
        {
            int seed;
            do
                seed = UnityEngine.Random.Range(1, int.MaxValue);
            while (IsFollowUpMatch && (seed == current.qualifier.seed || seed == current.april.preliminary.seed ||
                seed == current.may.knockout.seed || seed == current.may.acGame.seed || seed == current.may.june.ibox.seed || EveningPracticeReceipts.Any(receipt => receipt.seed == seed)));
            return seed;
        }

        internal bool UsesOriginalChessDuties => current.practice.simulationSeed == 0 || current.practice.battleRules >= 1;
        internal bool UsesReleasedHeroStats => current.practice.simulationSeed == 0 || current.practice.battleRules >= 2;
        // Extra pre/post skill rolls must not change a previously seeded match.
        private const int TalentTechniqueBattleRules = 3;
        internal bool UsesTalentTechniques => current.practice.simulationSeed == 0 ||
            current.practice.battleRules >= TalentTechniqueBattleRules;

        // A replay may already include a tower strike or a technique with a timed attribute change.
        private const int RoleAttributeBattleRules = 4;
        internal bool UsesRoleAttributes => current.practice.simulationSeed == 0 ||
            current.practice.battleRules >= RoleAttributeBattleRules;

        // A different finishing decision can change both movement and all later replay commands.
        private const int FinishingBattleRules = 5;
        internal bool UsesFinishingPrediction => current.practice.simulationSeed == 0 ||
            current.practice.battleRules >= FinishingBattleRules;

        // Keep earlier protection targets for encounters already recorded in a practice match.
        private const int GuardBattleRules = 6;
        internal bool UsesGuardPriorities => current.practice.simulationSeed == 0 ||
            current.practice.battleRules >= GuardBattleRules;

        // An automatic command records no target. Restore the original candidate set for its match.
        private const int AutoTargetBattleRules = 7;
        internal bool UsesOriginalAutoTargets => current.practice.simulationSeed == 0 ||
            current.practice.battleRules >= AutoTargetBattleRules;

        // Even a fractional wait reset can change who acts next in an existing command log.
        private const int WaitJudgementBattleRules = 8;
        internal bool UsesOriginalWaitJudgement => current.practice.simulationSeed == 0 ||
            current.practice.battleRules >= WaitJudgementBattleRules;

        // Existing seeds retain their fractional Solo and Teamfight multipliers, including lethal forecasts.
        private const int DamageAttributeBattleRules = 9;
        internal bool UsesOriginalDamageAttributes => current.practice.simulationSeed == 0 ||
            current.practice.battleRules >= DamageAttributeBattleRules;

        // Correcting the recipient or scaling of a learned effect can change the next command.
        private const int ReleasedEffectBattleRules = 10;
        internal bool UsesReleasedEffects => current.practice.simulationSeed == 0 ||
            current.practice.battleRules >= ReleasedEffectBattleRules;

        internal int PreparePracticeSimulationSeed()
        {
            if (Node.action != "PracticeChess")
                throw new InvalidOperationException("The original practice preparation has not been confirmed.");
            // Checkpoints from earlier versions stop after preparation and have no separate match seed.
            if (current.practice.simulationSeed == 0)
            {
                var next = current;
                next.practice.BeginBattle(NewPracticeSimulationSeed());
                Commit(next, Node.id);
            }
            return current.practice.simulationSeed;
        }

        internal CareerPracticeChessSetup PracticeChessSetup
        {
            get
            {
                if (Node.action != "PracticeChess")
                    return null;
                var picks = PracticeDraftDecisions.Where(pick => !pick.IsBan).ToArray();
                var opponent = ActivePracticeOpponent;
                return new CareerPracticeChessSetup(current.practice.draftSeed, Team(0), Team(1), PracticeTactics,
                    opponent.id, opponent.bestOf);

                PracticeChessMember[] Team(int side) => picks.Where(pick => pick.Side == side).OrderBy(pick => pick.Slot)
                    .Select(pick => PrepareCombatant(side, pick.Slot, pick.HeroId)).ToArray();
            }
        }

        // The two preparation lists and the battle must use the same lineup, limits and level.
        internal PracticeChessMember PrepareCombatant(int side, int slot, int hero)
        {
            int memberId = MemberIdFor(side, slot);
            var member = PracticeMember(memberId);
            var skill = PracticeMatchSkill(side, slot);
            uint learnedEffect = memberId == 0 && skill != null && IsLearnedTechnique(skill.index) ? (uint)skill.effect : 0;
            int level = side == 0 && IsFollowUpMatch ? SettledMemberLevel(memberId) : memberId == 0 ? PlayerRole.level : member.level;
            var (ability, spirit, stress) = CareerMatchAttributes(member, level);
            return new PracticeChessMember(memberId, RoleFor(side, slot).id, slot, hero, skill, learnedEffect,
                side == 0 ? PracticeDuties[slot] : 0, PracticeSelectedTalent(side, slot), level, ability, spirit, stress);
        }
        internal (float[] Ability, float SpiritLimit, float StressLimit) TeamMemberAttributes(int member) =>
            CareerMatchAttributes(PracticeMember(member), SettledMemberLevel(member));

        internal LegacyPlayerCareerDraftRules.DraftSkill[] TeamMemberSkills(int member) => member == 0
            ? ActiveResearchSkills(current, PlayerRole.id).ToArray()
            : current.imported?.SkillsFor(member) ?? LegacyPlayerCareerDraftRules.GetRole(PracticeMember(member).role).skills;

        private static (float Spirit, float Stress) ResolveMatchLimits(float spirit, float stress, int level) =>
            (spirit > 0 ? spirit : 49 + level, stress > 0 ? stress : 50 + level);

        internal (float Spirit, float Stress) RivalLimits(PracticePlayer member)
        {
            var stats = CareerMatchAttributes(member, member.level);
            return ResolveMatchLimits(stats.SpiritLimit, stats.StressLimit, member.level);
        }

        private (float[] Ability, float SpiritLimit, float StressLimit) CareerMatchAttributes(PracticePlayer member, int level)
        {
            float[] ability = member.id == 0 ? Enumerable.Range(0, 5).Select(CareerBattleAbility).ToArray() : member.ability;
            if (member.id == 0)
                return (ability, SpiritLimit, StressLimit);
            if (CareerDayOffset < QualifierDayOffset || member.id < 0)
            {
                // The opening squad predates both caps. Resolve missing caps here so the team
                // sheet and food use see the same limits as combat. Current values can be zero.
                if (current.rosterVersion == ReleaseRoster && (member.spirit <= 0 || member.stressLimit <= 0))
                {
                    var defaults = Rosters(current.rosterVersion);
                    return (ability, member.spirit > 0 ? member.spirit : defaults.defaultSpirit,
                        member.stressLimit > 0 ? member.stressLimit : defaults.defaultStressLimit);
                }
                var limits = ResolveMatchLimits(member.spirit, member.stressLimit, level);
                return (ability, limits.Spirit, limits.Stress);
            }
            var growth = QualifierSquad.members.Single(role => role.id == member.id);
            if (HasImportedBaseline(current))
            {
                var initial = ImportedPlayer(current, member.id);
                int levels = level - initial.level;
                return (initial.abilities.Select((value, index) => value + growth.addAbilityPerLevel[index] * levels).ToArray(),
                    initial.spiritLimit + levels, initial.stressLimit + levels);
            }
            return (ability.Select((value, index) => value + growth.addAbilityPerLevel[index] * (level - member.level)).ToArray(),
                growth.spirit, growth.stressLimit);
        }

        private int MemberIdFor(int side, int position) => side == 0 ? current.practice.lineup[position] : ActivePracticeOpponent.opponents[position].id;

        private LegacyPlayerCareerDraftRules.SourceRole RoleFor(int side, int position)
        {
            int member = MemberIdFor(side, position);
            int role = member == 0 ? PlayerRole.id : PracticeMember(member).role;
            return LegacyPlayerCareerDraftRules.GetRole(role);
        }

        private static bool MeetsHeroRequirement(LegacyPlayerCareerDraftRules.Talent talent, int hero)
        {
            var champion = LegacyPlayerCareerDraftRules.Original.champions.Single(candidate => candidate.id == hero);
            return talent.characters.All(character => character == 0 || champion.characters.Contains(character));
        }

        private static int SetupStage(string node) => node switch
        {
            "practice:duty" or "evening3:duty" or "qualifier:duty" or "april:prelim:duty" or MayKnockoutPrefix + "duty" or MayAcGamePrefix + "duty" or JuneIBoxPrefix + "duty" or FinalPrefix + "duty" => FirstSetupStage,
            "practice:talents" or "evening3:talents" or "qualifier:talents" or "april:prelim:talents" or MayKnockoutPrefix + "talents" or MayAcGamePrefix + "talents" or JuneIBoxPrefix + "talents" or FinalPrefix + "talents" => 2,
            "practice:tactics" or "evening3:tactics" or "qualifier:tactics" or "april:prelim:tactics" or MayKnockoutPrefix + "tactics" or MayAcGamePrefix + "tactics" or JuneIBoxPrefix + "tactics" or FinalPrefix + "tactics" => LastSetupStage,
            "practice:chess" or "practice:result" or "evening3:chess" or "evening3:result" or
                "qualifier:chess" or "qualifier:result" or "april:prelim:chess" or AprilPrelimResult or MayKnockoutPrefix + "chess" or MayKnockoutResult or MayAcGamePrefix + "chess" or MayAcGameResult or JuneIBoxPrefix + "chess" or FinalPrefix + "chess" or JuneIBoxResult or FinalResult => ChessStage,
            _ when IsThirdDay(node) && !IsFollowUpMatchNode(node) => ChessStage,
            _ => 0
        };

        private static bool ValidPracticePreparation(Checkpoint save)
        {
            var state = save.practice;
            int stage = SetupStage(save.node);
            if (state.draftAwaitingConfirmation && (stage != FirstSetupStage || state.setupUnlocked != 0 ||
                state.draftTurn != LegacyPlayerCareerDraftRules.TurnCount))
                return false;
            if (state.battleRules is < 0 or > ReleasedEffectBattleRules || state.simulationSeed == 0 && state.battleRules != 0 ||
                state.simulationSeed < 0 || stage != ChessStage && state.simulationSeed != 0)
                return false;
            if (stage == 0)
                return (state.duties?.Length ?? 0) == 0 && (state.tactics?.Length ?? 0) == 0 &&
                    (state.customLanes?.Length ?? 0) == 0 && state.talent == 0 && !state.talentChanged && state.setupUnlocked == 0;
            if (state.setupUnlocked < 0 || state.setupUnlocked > LastSetupStage ||
                state.setupUnlocked != 0 && state.setupUnlocked < Math.Min(stage, LastSetupStage) ||
                stage >= 2 && state.setupUnlocked == 0 ||
                state.duties is { Length: > 0 } duties &&
                    (duties.Length != 5 || duties.Any(value => (uint)value >= 5) || duties.Count(value => value == 0) > 2))
                return false;
            if (state.tactics is { Length: > 0 } && state.setupUnlocked < LastSetupStage ||
                !ValidTeamInstructions(state.tactics, state.customLanes))
                return false;
            if (!state.talentChanged)
                return state.talent == 0;
            int slot = Array.IndexOf(state.lineup, 0);
            if (state.setupUnlocked < 2 || (uint)slot >= 5)
                return false;
            if (state.talent == 0)
                return true;
            int role = Original.roles[save.position].id;
            var opponent = PracticeOpponentFor(state.opponent, save.rosterVersion);
            int hero = LegacyPlayerCareerDraftRules.PlayConfigured(role, opponent, state, DraftResearch(save), save.imported)
                .Single(pick => !pick.IsBan && pick.Side == 0 && pick.Slot == slot).HeroId;
            return PlayerTalents(save, StarterTalents(save, LegacyPlayerCareerDraftRules.GetRole(role)))
                .Any(talent => talent.id == state.talent && MeetsHeroRequirement(talent, hero));
        }

        internal static bool ValidTeamInstructions(int[] instructions, int[] lanes)
        {
            bool custom = lanes is { Length: > 0 };
            if (instructions is not { Length: > 0 })
                return !custom;
            return instructions.Length == DefaultTactics.Length &&
                (!custom || lanes.Length == 5 && lanes.All(value => value is >= -1 and <= 2)) &&
                instructions.Select((value, index) => ValidTactic((PracticeTactic)index, value)).All(valid => valid) &&
                instructions[(int)PracticeTactic.LaneMask] == (custom ? LaneMask(lanes) : 0);
        }

        private static bool ValidTactic(PracticeTactic tactic, int value) => tactic switch
        {
            PracticeTactic.JungleRoam => (uint)value < 5,
            PracticeTactic.MidRoam => value is >= 1 and <= 4,
            PracticeTactic.TopAttitude or PracticeTactic.MidAttitude or PracticeTactic.BottomAttitude or PracticeTactic.Defense =>
                (uint)value < 3,
            PracticeTactic.KeyPeriod or PracticeTactic.Control or PracticeTactic.CustomLane => (uint)value < 2,
            PracticeTactic.LaneMask => (uint)value < 1 << 15,
            _ => false
        };

        internal static int LaneMask(IReadOnlyList<int> lanes)
        {
            int mask = 0;
            for (int slot = 0; slot < lanes.Count; slot++)
                if (lanes[slot] >= 0)
                    mask |= 1 << (lanes[slot] * 5 + slot);
            return mask;
        }
    }
}
