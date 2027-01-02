using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Club;
using ESportsClub.Configuration;
using UnityEngine;
using XLua;
using Input = ESportsClub.Club.LegacyOpeningMobaMatchInput;
using Saved = ESportsClub.Club.LegacyOpeningMobaReplay;
using Setup = ESportsClub.Club.LegacyPlayerCareer.CareerPracticeChessSetup;
using SetupMember = ESportsClub.Club.LegacyPlayerCareer.PracticeChessMember;
using Tactic = ESportsClub.Club.LegacyPlayerCareer.PracticeTactic;

namespace ESportsClub.Simulation
{
    internal sealed class LegacyCareerPracticeMatch
    {
        internal sealed class Encounter
        {
            internal LegacyCareerChessEventInput BoardInput { get; }
            internal LegacyCareerChessEventKind Kind => BoardInput.Kind;
            internal LegacyCareerChessLane Lane => BoardInput.Lane;
            internal int AttackingSide => BoardInput.AttackingSide;
            internal int ScheduledSeconds { get; }
            internal int Tick { get; }
            internal Vector2Int Position { get; }
            internal bool RequiresPlayerControl { get; }
            internal bool CanRetreat => AttackingSide == 0 && Kind != LegacyCareerChessEventKind.Teamfight;

            internal Encounter(LegacyCareerChessEventInput input, int scheduledSeconds, int tick, Vector2Int position, bool requiresPlayerControl) =>
                (BoardInput, ScheduledSeconds, Tick, Position, RequiresPlayerControl) = (input, scheduledSeconds, tick, position, requiresPlayerControl);
        }

        private static readonly Lazy<OriginalRules> Rules = new(() => new OriginalRules());
        private readonly LegacyMobaNativeRuntime runtime;
        private readonly Setup setup;
        private readonly float[] blueStressAtStart, blueSpiritAtStart;
        private readonly uint[,] attackSkills = new uint[2, 5];
        private readonly Dictionary<int, uint> learnedTechniques;
        private LegacyCareerChessBoard pendingBoard;

        internal LegacyCareerPracticeMatch(LegacyPlayerCareer career, int simulationSeed)
        {
            setup = career.PracticeChessSetup ??
                throw new InvalidOperationException("The practice map requires the actual completed draft and preparation.");
            ValidatePreparation(setup);
            Instructions = setup.TeamInstruction;
            LaneAssignments = career.PracticeCustomLanes;
            OriginalDuties = career.UsesOriginalChessDuties;
            ReleasedBalance = career.UsesReleasedHeroStats;
            TalentTechniques = career.UsesTalentTechniques;
            RoleAttributes = career.UsesRoleAttributes;
            PredictShields = career.UsesFinishingPrediction;
            GuardPriorities = career.UsesGuardPriorities;
            OriginalAutoTargets = career.UsesOriginalAutoTargets;
            OriginalWaitJudgement = career.UsesOriginalWaitJudgement;
            OriginalDamageAttributes = career.UsesOriginalDamageAttributes;
            ReleasedEffects = career.UsesReleasedEffects;
            blueStressAtStart = setup.Blue.Select(member => career.MatchOpeningStress(member.MemberId)).ToArray();
            blueSpiritAtStart = setup.Blue.Select(member => career.MatchOpeningSpirit(member.MemberId, member.SpiritLimit)).ToArray();
            learnedTechniques = setup.Blue.Where(member => member.LearnedEffectId != 0)
                .ToDictionary(member => member.HeroId, member => member.LearnedEffectId);
            OpponentLevels = Array.AsReadOnly(setup.Red.Select(member => member.Level).ToArray());
            Input = new Input(null, simulationSeed, CreateSide(career, 0, setup.Blue), CreateSide(career, 1, setup.Red), 1);
            runtime = new LegacyMobaNativeRuntime(Input, this);
        }

        internal bool OriginalDuties { get; }
        internal bool ReleasedBalance { get; }
        internal bool TalentTechniques { get; }
        internal bool RoleAttributes { get; }
        internal bool PredictShields { get; }
        internal bool GuardPriorities { get; }
        internal bool OriginalAutoTargets { get; }
        internal bool OriginalWaitJudgement { get; }
        internal bool OriginalDamageAttributes { get; }
        internal bool ReleasedEffects { get; }
        internal Input Input { get; }
        internal IReadOnlyList<int> OpponentLevels { get; }
        internal LegacyMobaBattlefield Battlefield => runtime.Match.Battlefield;
        internal int TickCount => runtime.Match.Clock.TickCount;
        internal int SpiritReserve { private get; set; }
        internal Encounter PendingEncounter { get; private set; }
        internal LegacyMobaMatchClock.Finish? Result => runtime.Match.Clock.Result;
        internal Input.Position? PlayerSlot => setup.Blue.Where(member => member.MemberId == 0)
            .Select(member => (Input.Position?)member.Position).FirstOrDefault();
        internal bool OpeningComplete => runtime.Match.Events.Phase != LegacyMobaEventPhase.Early;

        private static void ValidatePreparation(Setup prepared)
        {
            if (prepared.BestOf != 1 || prepared.OpponentId <= 0 || prepared.TeamInstruction.Count != (int)Tactic.Control + 1)
                throw new InvalidOperationException("Practice requires a selected original opponent, BO1 and all team instructions.");

            var lineup = prepared.Blue.Concat(prepared.Red).ToArray();
            if (!ReadyLineup(prepared.Blue) || !ReadyLineup(prepared.Red) ||
                prepared.Blue.Any(member => member.MemberId < 0) ||
                prepared.Red.Any(member => member.RoleId <= 0 || member.MemberId != -member.RoleId) ||
                lineup.Select(member => member.MemberId).Distinct().Count() != 10 ||
                lineup.Select(member => member.HeroId).Distinct().Count() != 10)
                throw new InvalidOperationException("Practice requires five drafted roles in their original positions on each side.");
        }

        private static bool ReadyLineup(IReadOnlyList<SetupMember> members) =>
            members.Count == 5 && members.Select(member => member.Position).SequenceEqual(Enumerable.Range(0, 5)) &&
            members.All(member => member.Level > 0 && member.HeroId > 0 && member.Ability.Count == 5 &&
                member.Ability.All(value => value >= 0 && !float.IsInfinity(value)) && member.Duty is >= 0 and < 5);

        private int nextTacticsSeconds;
        internal bool TacticsOpen { get; private set; }
        internal bool TacticsChanged { get; private set; }
        internal IReadOnlyList<int> Instructions { get; private set; }
        internal IReadOnlyList<int> LaneAssignments { get; private set; }
        internal int TacticsCooldown => Math.Max(0, nextTacticsSeconds - runtime.Match.Clock.GameSeconds);

        internal bool TryOpenTactics()
        {
            if (TacticsOpen || PendingEncounter != null || Result.HasValue || TacticsCooldown != 0)
                return false;
            nextTacticsSeconds = runtime.Match.Clock.GameSeconds + 300;
            TacticsOpen = true;
            return true;
        }

        internal bool CloseTactics(int[] instructions, int[] lanes)
        {
            if (!TacticsOpen)
                return false;
            if (instructions != null || lanes != null)
            {
                if (instructions is not { Length: > 0 } || lanes is not { Length: 5 } ||
                    !LegacyPlayerCareer.ValidTeamInstructions(instructions, lanes))
                    return false;
                Instructions = Array.AsReadOnly((int[])instructions.Clone());
                LaneAssignments = Array.AsReadOnly((int[])lanes.Clone());
                TacticsChanged = true;
            }

            // The original refreshes strategy on both confirmation and cancellation.
            runtime.ApplyLiveTactics(MapInstructions(Instructions), new LegacyOpeningMobaTactics.LanePlan(
                Instructions[(int)Tactic.CustomLane] != 0, Instructions[(int)Tactic.LaneMask]));
            TacticsOpen = false;
            return true;
        }

        private static int[] MapInstructions(IReadOnlyList<int> plan) =>
            plan.Take(5).Append(plan[(int)Tactic.Defense]).ToArray();

        internal bool AdvanceTick() => !TacticsOpen && PendingEncounter == null && runtime.Match.AdvanceTick();

        internal LegacyMobaLiveFrame Capture() => new(runtime, runtime.GetTotals(0), runtime.GetTotals(1));

        internal LegacyCareerChessBoard CreatePendingBoard()
        {
            if (PendingEncounter == null)
                throw new InvalidOperationException("The practice match has no assembled event.");
            return pendingBoard ??= runtime.CreateCareerBoard(PendingEncounter.BoardInput);
        }

        internal bool TryRetreatPendingEncounter()
        {
            if (PendingEncounter?.CanRetreat != true || pendingBoard != null)
                return false;
            ResumeAfterEncounter();
            return true;
        }

        internal bool TryApplyChessOutcome(LegacyCareerChessOutcome outcome)
        {
            if (PendingEncounter == null || outcome == null || !ReferenceEquals(pendingBoard?.Outcome, outcome))
                return false;
            foreach (var result in outcome.Participants)
            {
                var player = (LegacyMobaHeroActor)Battlefield.GetPlayers(result.Side)[result.Position];
                player.ApplyCareerEncounter(result);
            }
            if (outcome.Kind == LegacyCareerChessEventKind.Teamfight)
                runtime.Match.Events.RefreshStrategy();
            ResumeAfterEncounter();
            return true;
        }

        private void ResumeAfterEncounter()
        {
            runtime.Match.Events.FinishActiveEvent();
            PendingEncounter = null;
            pendingBoard = null;
        }

        internal LegacyMobaHeroStats HeroStats(int hero, LegacyMobaHeroCatalog catalog) => new(catalog.Get(hero), (level, gold) =>
        {
            learnedTechniques.TryGetValue(hero, out uint effect);
            var values = LegacyCareerChessCombatStats.BaseStats(hero, level, effect, gold, ReleasedBalance, ReleasedEffects);
            return (values.Hp, values.Attack);
        });

        internal void InitializeAttackSkill(int side, int slot, LegacyMobaRandom random)
        {
            int skillId = (side == 0 ? setup.Blue : setup.Red)[slot].SkillId;
            if (skillId == 0)
            {
                // ModTalentSkillManager has only TS_Common_901 in the Common pool.
                random.Next();
                skillId = 901;
            }
            attackSkills[side, slot] = (uint)skillId;
        }

        internal void InitializeMentalResources(IReadOnlyList<LegacyMobaHeroActor[]> lineups)
        {
            // Career role limits and recorded club pressure enter the actual match.
            for (int side = 0; side < lineups.Count; side++)
            {
                var members = side == 0 ? setup.Blue : setup.Red;
                for (int slot = 0; slot < members.Count; slot++)
                {
                    var hero = lineups[side][slot];
                    hero.SpiritLimit = members[slot].SpiritLimit;
                    hero.StressLimit = members[slot].StressLimit;
                    hero.ChangeSpirit(side == 0 ? blueSpiritAtStart[slot] : hero.SpiritLimit);
                    if (side == 0 && blueStressAtStart[slot] > 0)
                        hero.ChangeStress(blueStressAtStart[slot]);
                }
            }
        }

        internal void OpenEncounter(LegacyMobaScheduledEvent active,
            IReadOnlyList<LegacyMobaHeroActor> blue, IReadOnlyList<LegacyMobaHeroActor> red)
        {
            if (PendingEncounter != null)
                return;
            var kind = active.Type switch
            {
                LegacyMobaEventType.Kill => LegacyCareerChessEventKind.Duel,
                LegacyMobaEventType.Gank => LegacyCareerChessEventKind.Gank,
                _ => LegacyCareerChessEventKind.Teamfight
            };
            int defender = 1 - active.AttackingSide;
            var defending = defender == 0 ? blue : red;
            // Original MobaCoreMap.Distance is Chebyshev. A nearby living defensive structure joins duels and ganks.
            bool tower = kind != LegacyCareerChessEventKind.Teamfight &&
                LegacyMobaBalance.Towers.Any(towerRule =>
                {
                    var actor = Battlefield.GetTower(defender, towerRule.Type);
                    var site = new Vector2Int(actor.Position.X, actor.Position.Y);
                    return !actor.IsDead && LegacyMobaBattlefield.GridDistance(site, defending[0].Position) <= 5;
                });
            var events = runtime.Match.Events;
            bool lateFight = events.DeepLate;
            bool controlledPeriod = Instructions[(int)Tactic.KeyPeriod] ==
                (events.Phase == LegacyMobaEventPhase.Early ? 0 : 1);
            bool requiresPlayerControl = lateFight || controlledPeriod && blue.Any(actor => actor.MemberId == 0);
            bool fullTeam = Instructions[(int)Tactic.Control] == 1;
            var board = new LegacyCareerChessEventInput(kind, active.AttackingSide, runtime.GetSide(defender).DefenseAttitude,
                blue.Select(actor => ChessPlayer(actor, setup.Blue[(int)actor.Role],
                    requiresPlayerControl && (fullTeam || actor.MemberId == 0))).ToArray(),
                red.Select(actor => ChessPlayer(actor, setup.Red[(int)actor.Role], false)).ToArray(),
                (LegacyCareerChessLane)active.Lane, defenderHasTower: tower, isLateTeamfight: lateFight,
                blueDefenseAttitude: runtime.GetSide(0).DefenseAttitude, redDefenseAttitude: runtime.GetSide(1).DefenseAttitude,
                quickPass: !requiresPlayerControl, talentTechniques: TalentTechniques, roleAttributes: RoleAttributes,
                predictShields: PredictShields, guardPriorities: GuardPriorities, originalAutoTargets: OriginalAutoTargets,
                originalWaitJudgement: OriginalWaitJudgement, originalDamageAttributes: OriginalDamageAttributes);
            PendingEncounter = new Encounter(board, active.ScheduledSeconds, TickCount,
                Battlefield.GetLaneFront(active.AttackingSide, active.Lane), requiresPlayerControl);
        }

        private LegacyCareerChessParticipant ChessPlayer(LegacyMobaHeroActor actor, SetupMember member, bool isManual)
        {
            var duties = LegacyCareerChessParticipant.AssignDuty(Rules.Value.DutyValues[member.HeroId], member.Duty, OriginalDuties);
            float consciousness = actor.GetAbility(LegacyMobaHeroActor.Ability.Consciousness);
            float judgement = actor.GetAbility(LegacyMobaHeroActor.Ability.Judgement);
            var combat = LegacyCareerChessCombatStats.LoadOriginal(member.HeroId, actor.ChampionLevel, attackSkills[actor.Side, member.Position],
                actor.GetAbility(LegacyMobaHeroActor.Ability.Solo), actor.GetAbility(LegacyMobaHeroActor.Ability.Teamfight),
                member.Level, actor.SpectatorStats.Experience, member.LearnedEffectId, actor.Gold, actor.MaximumHealth,
                ReleasedBalance, ReleasedEffects);
            return new LegacyCareerChessParticipant(member.MemberId, member.HeroId, member.Position, duties, actor.Starter.HeroSkillLevel,
                actor.Kills, consciousness, judgement, 30f + judgement / 5f, combat.MoveRange, actor.CurrentHealth, isManual, combat,
                (uint)member.TalentId, actor.Spirit, actor.SpiritLimit, actor.Stress, actor.StressLimit, SpiritReserve,
                OriginalDuties ? LegacyCareerChessParticipant.FromMenu(member.Duty) : LegacyCareerChessDuty.None);
        }

        private Input.Side CreateSide(LegacyPlayerCareer career, int side, IReadOnlyList<SetupMember> members)
        {
            var tactics = Instructions;
            var instructions = side == 0 ? MapInstructions(tactics) : new int[6];
            // Gank_Mid maps raw zero to the original free roaming mode in LegacyMobaEventSide.
            var saved = new Saved.Side
            {
                instructions = instructions,
                customLanes = side == 0 && tactics[(int)Tactic.CustomLane] != 0,
                laneMask = side == 0 ? tactics[(int)Tactic.LaneMask] : 0,
                starters = members.Select(member => CreateStarter(career, side, member)).ToArray()
            };
            return new Input.Side(side == 0 ? 0 : setup.OpponentId, side, saved);
        }

        private static Saved.Starter CreateStarter(LegacyPlayerCareer career, int side, SetupMember member)
        {
            var source = career.PracticeMember(member.MemberId);
            int mainPosition = member.MemberId == 0 ? career.PlayerRole.position : source.position;
            float[] raw = member.Ability.ToArray();
            if (member.MemberId == 0)
                for (int ability = 0; ability < raw.Length; ability++)
                    raw[ability] += career.PlayerRole.addAbilityPerLevel[ability] * (member.Level - 1);
            float factor = mainPosition == member.Position ? 1 : Rules.Value.PositionDebuff;
            return new Saved.Starter
            {
                id = member.MemberId,
                hero = member.HeroId,
                skill = member.SkillIndex,
                selectedEffect = member.SkillEffectId,
                activeEffect = member.SkillEffectId,
                mastery = career.PracticeHeroMastery(side, member.Position),
                name = member.MemberId == 0 ? career.PlayerNickname : source.nickname,
                position = ((Input.Position)mainPosition).ToString(),
                figure = source.portrait,
                customFigure = string.Empty,
                recall = 0.5f,
                abilities = raw.Select(value => value * factor).ToArray(),
                original = raw,
                morale = new float[5]
            };
        }

        private sealed class OriginalRules
        {
            private const string Champions = "Configuration/LegacyOpening/CfgMOBASimChampions.lua";
            private const string Common = "Configuration/Lua/global_params.lua";
            internal readonly Dictionary<int, int[]> DutyValues = new();
            internal readonly float PositionDebuff;

            internal OriginalRules()
            {
                using var lua = new LuaEnv();
                using var common = LuaConfigLoader.LoadTable(lua, Resources.Load<TextAsset>(Common), "CfgCommon");
                using var position = LegacyOpeningConfig.Table(common, "positionDebuffer", Common);
                PositionDebuff = (float)LegacyOpeningConfig.Number(position, "value", Common);
                using var scope = LuaConfigLoader.LoadScope(lua, Resources.Load<TextAsset>(Champions));
                using var table = LegacyOpeningConfig.Table(scope, "CfgChampions", Champions);
                table.ForEach<int, LuaTable>((id, row) =>
                {
                    using (row)
                    {
                        using var roles = LegacyOpeningConfig.Table(row, "role", Champions);
                        var weights = LegacyOpeningConfig.Integers(row, "roleAbility", Champions);
                        var duty = new int[6];
                        for (int index = 1; index <= roles.Length; index++)
                        {
                            int slot = roles.Get<int, string>(index) switch
                            {
                                "Assassin" => 1, "Fighters" => 2, "Tank" => 3,
                                "Master" or "Shooter" => 4, "Support" => 5, _ => 0
                            };
                            if (slot > 0)
                                duty[slot] += weights[index - 1];
                        }
                        DutyValues.Add(id, duty);
                    }
                });
            }
        }
    }
}
