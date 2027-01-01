using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Club;
using UnityEngine;
using Ability = ESportsClub.Simulation.LegacyMobaHeroActor.Ability;
using Instruction = ESportsClub.Club.LegacyOpeningMobaTactics.Instruction;
using Lane = ESportsClub.Simulation.LegacyMobaLane;
using LanePlan = ESportsClub.Club.LegacyOpeningMobaTactics.LanePlan;
using Option = ESportsClub.Simulation.LegacyMobaBattleOptionKind;
using Decision = ESportsClub.Club.LegacyOpeningMobaReplay.Decision;
using Position = ESportsClub.Club.LegacyOpeningMobaMatchInput.Position;
using Totals = ESportsClub.Club.LegacyOpeningMobaResult.TeamTotals;

namespace ESportsClub.Simulation
{
    internal sealed class LegacyMobaNativeRuntime : ILegacyMobaMatchRuntime, ILegacyMobaHeroActions
    {
        private const int MaxBattleRounds = 512;
        // At most ten actions per iteration of the bounded round loop.
        internal const int MaxBattleHits = (MaxBattleRounds + 1) * 10;
        private const int FollowUpPushTicks = 20;
        private static readonly Lane[] StandardLanes = { Lane.TopLane, Lane.MidLane, Lane.MidLane, Lane.BotLane, Lane.BotLane };
        private readonly int[][] teamInstructions;
        private readonly LanePlan[] customLanes;
        private readonly LegacyMobaHeroActor[][] heroes;
        private readonly LegacyMobaRandom random;
        private readonly LegacyMobaRandom optionRandom;
        private readonly LegacyMobaLaneActions laneActions;
        private readonly LegacyMobaOriginalBattleRules battleRules;
        private readonly LegacyMobaBattlefield battlefield;
        private readonly LegacyCareerPracticeMatch career;
        private readonly HashSet<LegacyMobaHeroActor> ready = new();
        private readonly HashSet<LegacyMobaHeroActor> waitingAtTower = new();
        private LegacyMobaScheduledEvent encounter;
        private LegacyMobaHeroActor[][] participants;

        internal LegacyMobaNativeRuntime(LegacyOpeningMobaMatchInput input) : this(input, null) { }

        internal LegacyMobaNativeRuntime(LegacyOpeningMobaMatchInput input, LegacyCareerPracticeMatch career)
        {
            this.career = career;
            var sides = new[] { input.Player, input.Opponent };
            teamInstructions = sides.Select(side => side.CopyLiveInstructions()).ToArray();
            customLanes = sides.Select(side => side.CustomLanes).ToArray();
            random = input.CreateSimulationRandom();
            // Fast play picks blue's options on a separate stream. Seed both streams for a repeatable run.
            optionRandom = input.CreateSimulationRandom();
            battleRules = LegacyMobaOriginalBattleRules.LoadOriginal(() => (battlefield?.TickCount ??
                LegacyMobaMatchClock.StartingTick) * LegacyMobaMatchClock.SecondsPerTick / 60);
            laneActions = new LegacyMobaLaneActions(random, battleRules);
            var catalog = LegacyMobaHeroCatalog.LoadOriginal();
            heroes = sides.Select(side => side.Starters.Select(starter =>
                career == null ? new LegacyMobaHeroActor(side.Index, starter, catalog, random, this) :
                    new LegacyMobaHeroActor(side.Index, starter, career.HeroStats(starter.HeroId, catalog), random, this,
                        () => career.InitializeAttackSkill(side.Index, (int)starter.Lane, random))).ToArray()).ToArray();
            career?.InitializeMentalResources(heroes);
            battlefield = new LegacyMobaBattlefield(LegacyMobaMap.LoadOriginal(), heroes[0], heroes[1]);
            laneActions.BindBattlefield(battlefield);
            Match = new LegacyMobaMatchSimulation(input, battlefield, this, random, usesDelaysBetweenTicks: career != null, career);
        }

        internal LegacyMobaMatchSimulation Match { get; }

        // Only the club spectator can stop at the last operation of a tick. Do not
        // advance the clock, sample the timeline or expose a half-resolved frame.
        internal sealed class Battle
        {
            internal Decision Identity;
            internal Vector2Int LaneFront;
            internal IReadOnlyList<LegacyMobaBattleOption> Options;
            internal LegacyMobaHeroActor[][] Teams;
            internal readonly LegacyMobaOriginalBattleRules.EntryEffects[] Effects = new LegacyMobaOriginalBattleRules.EntryEffects[10];
            internal int RetreatRounds;
            internal EscapeOdds Escape;
        }

        // The order tooltip shows the same signed modifiers used by the roll.
        // Clamp only the displayed percentage, not the original comparison.
        internal readonly struct EscapeOdds
        {
            internal readonly float Base, Awareness, Attitude;
            internal float Total => Base + Awareness + Attitude;

            internal EscapeOdds(float basis, float awareness, float attitude) =>
                (Base, Awareness, Attitude) = (basis, awareness, attitude);
        }

        internal bool AskForBattle { get; set; }
        internal Battle PendingBattle { get; private set; }
        internal Decision LastDecision { get; private set; }
        internal LegacyMobaLiveFrame.BattleResult LastBattle { get; private set; }

        internal bool AdvanceRecorded(IReadOnlyList<Decision> history, ref int next)
        {
            AskForBattle = next < history.Count && history[next].tick == Match.Clock.TickCount + 1;
            bool advanced = Match.AdvanceTick();
            if (AskForBattle)
            {
                AskForBattle = false;
                var saved = history[next++];
                if (PendingBattle == null || !saved.Matches(PendingBattle))
                    throw new InvalidOperationException("The battle order does not match the reconstructed encounter.");
                SelectBattle(saved.index);
            }
            return advanced;
        }

        internal void SelectBattle(int index)
        {
            var battle = PendingBattle;
            if (battle == null || index < 0 || index >= battle.Options.Count)
                throw new InvalidOperationException("There is no such pending battle option.");
            PendingBattle = null;
            var decision = battle.Identity;
            decision.index = index;
            decision.kind = battle.Options[index].Kind;
            LastDecision = decision;
            LastBattle = new LegacyMobaLiveFrame.BattleResult
            {
                Choice = battle.Options[index], RetreatRounds = battle.RetreatRounds, Effects = battle.Effects,
                // The in-battle order tooltip uses the odds shown before the choice, even after the first strike.
                RetreatOdds = decision.kind == Option.Escape ? battle.Escape : null
            };
            ResolveEncounter(participants[decision.side], participants[1 - decision.side],
                battle.Options[index], battle.RetreatRounds, true);
            Match.Events.FinishActiveEvent();
            Match.SynchronizeEvents();
        }

        internal LegacyCareerChessBoard CreateCareerBoard(LegacyCareerChessEventInput input) =>
            new(random, input, heroLinks: true, goldBonuses: true, originalDuties: career.OriginalDuties);

        internal Totals GetTotals(int side) => new(KillCount(side), battlefield.TowerKills(side), battlefield.DragonKills(side));

        internal LegacyOpeningMobaResult.Scorecard CaptureScorecard() =>
            new(heroes[0].Select(FinalStatistics), heroes[1].Select(FinalStatistics));

        private static LegacyOpeningMobaResult.PlayerStatistics FinalStatistics(LegacyMobaHeroActor hero) =>
            new(hero.MemberId, hero.Starter.Nickname, hero.Starter.HeroId, hero.Kills, hero.Deaths, hero.Assists,
                hero.LastHits, hero.Gold, true, hero.DamageDealt, hero.DamageTaken);

        public LegacyMobaEventSide GetSide(int side) => new(KillCount(side), heroes[side].Sum(hero => hero.Gold),
            heroes[side].Count(hero => hero.IsDead), GetInstruction(side, Instruction.JungleGank),
            GetInstruction(side, Instruction.MidGank), GetInstruction(side, Instruction.DefenceAttitude));

        public LegacyMobaEventWave GetLaneWave(int side, Lane lane) => battlefield.GetLaneWave(side, lane);

        public IReadOnlyList<Position> GetLanePlayers(int side, Lane lane) =>
            heroes[side].Where(hero => hero.HasLaneTask(lane)).Select(hero => hero.Role).ToArray();

        public bool IsDead(int side, Position position) => heroes[side][(int)position].IsDead;

        internal bool ChannelingRecall(LegacyMobaHeroActor hero) => laneActions.ChannelingRecall(hero);
        internal bool IsConsuming(LegacyMobaHeroActor hero) => laneActions.IsConsuming(hero);

        public bool HasTask(int side, Position position) => laneActions.GetAssignedLane(heroes[side][(int)position]) != Lane.None;

        public void AssignLane(int side, Position position, Lane lane) => laneActions.AssignLane(heroes[side][(int)position], lane);

        public void ApplyPhase(LegacyMobaEventPhase phase, int spiritRetention)
        {
            if (career != null)
                career.SpiritReserve = spiritRetention;
        }

        // The opening has one live tactic chunk. Its three push tasks start on the first team tick.
        public void TickTeam(int side, int tick)
        {
            if (tick != LegacyMobaMatchClock.StartingTick + 1)
                return;

            foreach (var hero in heroes[side])
                if (hero.Role != Position.Jungle)
                    laneActions.AssignLane(hero, StandardLanes[(int)hero.Role]);
        }

        // Live club matches use the captured instructions. Recorded tactics apply in replay mode.
        public void LoadTeamTactics(int precedingTick) { }

        internal void ApplyLiveTactics(IReadOnlyList<int> instructions, LanePlan lanes)
        {
            for (int i = 0; i < teamInstructions[0].Length; i++)
                teamInstructions[0][i] = instructions[i];
            customLanes[0] = lanes;
            Match.Events.RefreshStrategy(refreshInferiority: false);
        }

        public void TickTeamFights(int tick) { }

        public void ApplyStrategy(int inferiorSide, bool refreshDefence, bool inLate, bool deepLate,
            Lane dominantLane, float advantagePushMultiplier)
        {
            for (int pass = 0; pass < heroes.Length; pass++)
            {
                bool defending = pass == 1;
                int side = defending ? inferiorSide : 1 - inferiorSide;
                foreach (var hero in heroes[side])
                {
                    if (refreshDefence || inLate)
                        laneActions.SetStrategy(hero, defending, defending ? 1 : advantagePushMultiplier, refreshDefence);
                    if (!inLate)
                        continue;

                    var lane = StandardLanes[(int)hero.Role];
                    if (deepLate)
                    {
                        lane = defending && hero.Role is (Position.Top or Position.Mid)
                            ? lane == dominantLane ? Lane.BotLane : lane
                            : dominantLane;
                    }
                    else if (defending)
                    {
                        lane = laneActions.GetAssignedLane(heroes[1 - side][(int)hero.Role]);
                        if (lane == Lane.None)
                            lane = StandardLanes[(int)hero.Role];
                    }
                    else if (customLanes[side].Enabled)
                    {
                        int assignment = customLanes[side].GetAssignment((int)hero.Role);
                        if (assignment >= 0)
                            lane = (Lane)assignment;
                    }

                    laneActions.AssignLane(hero, lane);
                }
            }

            battlefield.RefreshNavigation(Match.Events.Phase == LegacyMobaEventPhase.Early, inferiorSide);
        }

        public void SetScheduledEvent(LegacyMobaScheduledEvent active)
        {
            encounter = active;
            ready.Clear();
            waitingAtTower.Clear();
            foreach (var side in heroes)
                foreach (var hero in side)
                    hero.SetScheduledEvent(null);

            if (active == null)
            {
                participants = null;
                return;
            }

            var attackers = SelectParticipants(active.AttackingSide, active.Attackers);
            var defenders = SelectParticipants(1 - active.AttackingSide, active.Defenders);
            participants = active.AttackingSide == 0 ? new[] { attackers, defenders } : new[] { defenders, attackers };
            foreach (var side in participants)
                foreach (var hero in side)
                    hero.SetScheduledEvent(active);
        }

        public void TickDecision(LegacyMobaHeroActor hero, int tick)
        {
            laneActions.AdvanceTemporaryLane(hero);
            bool suspendEvent = Match.Events.Phase == LegacyMobaEventPhase.AdvantageDefence;
            if (hero.ScheduledEvent == null || suspendEvent)
            {
                laneActions.TickDecision(hero, tick, suspendEvent);
                return;
            }

            if (laneActions.TickRecall(hero))
                return;

            hero.Travel.MovementEnabled = true;
            if (Match.Events.ActiveEventFinished)
                return;

            if (!Match.Events.InLate &&
                (encounter.Type == LegacyMobaEventType.Combat ||
                 encounter.Type == LegacyMobaEventType.Gank && hero.Side == encounter.AttackingSide) &&
                hero.CurrentHealth < hero.MaximumHealth * hero.MinimumCombatHealthFraction)
            {
                RequestSafeRecall(hero);
                ready.Remove(hero);
                return;
            }

            if (Match.Events.InLate)
            {
                var teammates = participants[hero.Side];
                bool waiting = waitingAtTower.Contains(hero);
                int radius = waiting ? 1 : 3;
                if (teammates.Any(teammate => teammate.IsDead ||
                    LegacyMobaBattlefield.GridDistance(hero.Position, teammate.Position) > radius))
                {
                    var tower = battlefield.OuterLiveTower(hero.Side, encounter.Lane);
                    hero.Travel.Target = new Vector2Int(tower.Position.X, tower.Position.Y);
                    waitingAtTower.Add(hero);
                    return;
                }

                foreach (var teammate in teammates)
                    waitingAtTower.Remove(teammate);
            }

            hero.Travel.Target = GetEventTarget(hero);
            if (hero.Travel.AtTarget)
                ready.Add(hero);
        }

        public void TickSkills(LegacyMobaHeroActor hero)
        {
            laneActions.UpdateConsumeTarget(hero);
            // Career's MobaCorePlayerChampionNew does not run the club's per-tick lane skills.
            if (career == null)
                laneActions.TickSkills(hero);
        }

        public bool HasLaneTask(LegacyMobaHeroActor hero, Lane lane) => laneActions.HasLaneTask(hero, lane);

        public float LostCreeps(LegacyMobaHeroActor hero, IReadOnlyList<LegacyMobaBattlefieldPlayer> enemies, bool forGold) =>
            laneActions.LostCreeps(hero, enemies, forGold);

        public void TickScheduledEvent(LegacyMobaScheduledEvent active)
        {
            var attackers = participants[active.AttackingSide];
            var defenders = participants[1 - active.AttackingSide];
            if (attackers.Length == 0 || defenders.Length == 0)
            {
                Match.Events.FinishActiveEvent();
                return;
            }

            foreach (var side in participants)
                foreach (var hero in side)
                    if (hero.IsDead)
                        ready.Remove(hero);

            var state = active.GetReadiness(ready.Count == attackers.Length + defenders.Length,
                attackers.Sum(hero => hero.BattlePower), defenders.Sum(hero => hero.BattlePower));
            if (state == LegacyMobaEventReadiness.Gathering)
                return;

            if (state == LegacyMobaEventReadiness.Ready)
            {
                if (career != null)
                {
                    career.OpenEncounter(active, participants[0], participants[1]);
                    return;
                }
                if (PrepareEncounter(attackers, defenders))
                    return;
            }
            Match.Events.FinishActiveEvent();
        }

        private bool PrepareEncounter(LegacyMobaHeroActor[] attackers, LegacyMobaHeroActor[] defenders)
        {
            bool blueAttacks = encounter.AttackingSide == 0;
            var blue = participants[0];
            var red = participants[1];
            battleRules.ResetOptions(blue);
            battleRules.ResetOptions(red);
            int period = Match.Events.PeriodIndex;
            int escapeRounds = encounter.Type == LegacyMobaEventType.Combat ? -1 : GetRetreatRounds(attackers, defenders);
            var options = battleRules.GetOptions(period, encounter.Type, blueAttacks);
            if (options.Count == 0)
                throw new InvalidOperationException($"Missing battle options for period {period} and event {encounter.Type}.");
            if (AskForBattle)
            {
                PendingBattle = new Battle
                {
                    Identity = new Decision
                    {
                        tick = Match.Clock.TickCount, period = period, type = encounter.Type,
                        side = encounter.AttackingSide, lane = encounter.Lane,
                        slots = participants.SelectMany(team => team).Aggregate(0,
                            (mask, hero) => mask | (1 << (hero.Side * 5 + (int)hero.Role)))
                    },
                    LaneFront = battlefield.GetLaneFront(encounter.AttackingSide, encounter.Lane),
                    Options = options, Teams = participants, RetreatRounds = escapeRounds,
                    Escape = GetEscapeOdds(attackers, defenders)
                };
                foreach (var team in participants)
                    foreach (var hero in team)
                        PendingBattle.Effects[hero.Side * 5 + (int)hero.Role] =
                            new LegacyMobaOriginalBattleRules.EntryEffects(battleRules, hero, team, participants[1 - hero.Side]);
                return true;
            }
            ResolveEncounter(attackers, defenders, options[optionRandom.Next() % options.Count], escapeRounds, false);
            return false;
        }

        private void ResolveEncounter(LegacyMobaHeroActor[] attackers, LegacyMobaHeroActor[] defenders,
            LegacyMobaBattleOption choice, int escapeRounds, bool manual)
        {
            bool blueAttacks = encounter.AttackingSide == 0;
            var blue = participants[0];
            var red = participants[1];
            int period = Match.Events.PeriodIndex;
            bool directAttack = choice.Kind != Option.Escape;

            switch (choice.Kind)
            {
                case Option.GiveUp:
                    return;
                case Option.Escape:
                    if ((float)random.NextDouble() <= GetEscapeOdds(attackers, defenders).Total)
                    {
                        // UIMobaSimBattle.PlayerEscape recalls the manager's side on a manual
                        // attacking escape. Preserve the old fast-play defender path for automatic games.
                        if (manual)
                            LastBattle.Withdrawal = 0;
                        if (manual && blueAttacks)
                            Retreat(red, blue, true);
                        else
                            Retreat(attackers, defenders);
                        return;
                    }
                    break;
                case Option.FullOutput:
                case Option.CounterAttack:
                case Option.FightAndEscape:
                    battleRules.ApplyOption(choice, blue);
                    break;
            }

            bool retreats = choice.Kind == Option.FightAndEscape;
            bool checkRedResponse = directAttack && (!retreats || escapeRounds != 0);
            if (checkRedResponse && encounter.Type == LegacyMobaEventType.Combat)
            {
                int redChoice = random.Next() % 3;
                if (redChoice != 1)
                    Respond(redChoice == 0 ? Option.FullOutput : Option.CounterAttack);
            }
            else if (checkRedResponse && blueAttacks &&
                red.Sum(hero => hero.BattlePower) < blue.Sum(hero => hero.BattlePower) *
                (encounter.Type == LegacyMobaEventType.Gank ? 1.5f : 0.7f))
            {
                retreats = true;
                Respond(Option.FightAndEscape);
            }

            void Respond(Option kind)
            {
                var option = battleRules.GetOptions(period, encounter.Type, !blueAttacks).FirstOrDefault(item => item.Kind == kind);
                if (option == null)
                    return;
                battleRules.ApplyOption(option, red);
                if (manual)
                    LastBattle.Response = option;
            }

            var battle = new LegacyMobaQuickBattle(encounter, blue, red, random, battleRules, retreats ? escapeRounds : -1);
            if (manual)
            {
                LastBattle.Opening = LegacyMobaLiveFrame.BattleResult.CapturePlayers(participants);
                battle.Reward += LastBattle.RecordReward;
                battle.Hit += hit => LastBattle.Hits.Add(new LegacyMobaLiveFrame.BattleResult.Strike(
                    hit, battle.CompletedRounds, participants, battleRules));
            }
            for (int i = 0; i <= MaxBattleRounds && !battle.Outcome.HasValue; i++)
                battle.AdvanceRound();
            var outcome = battle.Outcome ?? throw new InvalidOperationException("The MOBA encounter exceeded the round limit.");
            if (manual)
            {
                LastBattle.Winner = outcome.WinningSide;
                if (outcome.DefenderRetreated)
                    LastBattle.Withdrawal = 1 - encounter.AttackingSide;
            }
            if (!outcome.DefenderRetreated || escapeRounds != 0)
                AssignBattleFollowUpPush();

            if (outcome.DefenderRetreated)
            {
                Retreat(attackers, defenders);
                return;
            }

            if (encounter.Type == LegacyMobaEventType.Combat)
            {
                ClearAfterDefence(outcome.WinningSide, participants[outcome.WinningSide]);
                Match.Events.RefreshStrategy();
            }
        }

        private void Retreat(LegacyMobaHeroActor[] pursuers, LegacyMobaHeroActor[] withdrawing, bool blueWithdrewFromAttack = false)
        {
            foreach (var hero in withdrawing)
                if (!hero.IsDead)
                    RequestSafeRecall(hero);
            if (GetLanePlayers(withdrawing[0].Side, encounter.Lane).Count == 0)
                AssignPush(pursuers);
            if (encounter.Type == LegacyMobaEventType.Combat)
            {
                Match.Events.RecordEscape(participants[0].Length);
                var defence = blueWithdrewFromAttack ? pursuers : withdrawing;
                ClearAfterDefence(defence[0].Side, defence);
                Match.Events.RefreshStrategy();
            }
        }

        private static void RequestSafeRecall(LegacyMobaHeroActor hero)
        {
            if (hero.Travel.SeekSafeRecall())
                hero.ReturnToFountain();
        }

        private void AssignBattleFollowUpPush()
        {
            if (Match.Events.Phase != LegacyMobaEventPhase.Middle && (!Match.Events.InLate || Match.Events.DeepLate))
                return;

            var advantage = participants[1 - Match.Events.InferiorSide];
            if (advantage.Count(hero => !hero.IsDead) >= 3)
                AssignPush(advantage);
        }

        private void AssignPush(LegacyMobaHeroActor[] group)
        {
            foreach (var hero in group)
                if (!hero.IsDead)
                    laneActions.AssignTemporaryLane(hero, encounter.Lane, FollowUpPushTicks);
        }

        private void ClearAfterDefence(int side, LegacyMobaHeroActor[] winners)
        {
            if (Match.Events.InLate && side != encounter.AttackingSide)
            {
                var survivor = winners.FirstOrDefault(hero => !hero.IsDead);
                if (survivor != null)
                    battlefield.ClearCreeps(1 - side, survivor.Position, 2);
            }
        }

        private Vector2Int GetEventTarget(LegacyMobaHeroActor hero)
        {
            if (encounter.Type == LegacyMobaEventType.Gank &&
                (hero.Role == Position.Jungle || hero.Role == Position.Mid && encounter.Lane != Lane.MidLane))
            {
                return encounter.Lane switch
                {
                    Lane.TopLane => new Vector2Int(4, 13),
                    Lane.BotLane => new Vector2Int(13, 4),
                    _ => hero.Position.x <= hero.Position.y ? new Vector2Int(8, 9) : new Vector2Int(9, 8)
                };
            }

            return battlefield.GetLaneFront(hero.Side, encounter.Lane);
        }

        private int GetRetreatRounds(LegacyMobaHeroActor[] attackers, LegacyMobaHeroActor[] defenders)
        {
            float awareness = attackers.Average(hero => hero.GetAbility(Ability.Consciousness)) -
                defenders.Average(hero => hero.GetAbility(Ability.Consciousness));
            int rounds = (int)(awareness / 4) + (encounter.Type == LegacyMobaEventType.Gank ? 2 : 3);
            if ((float)random.NextDouble() <= 0.1f)
                rounds++;
            return Mathf.Clamp(rounds, 0, 7);
        }

        private EscapeOdds GetEscapeOdds(LegacyMobaHeroActor[] attackers, LegacyMobaHeroActor[] defenders)
        {
            if (encounter.AttackingSide == 0 && encounter.Type != LegacyMobaEventType.Combat)
                return new EscapeOdds(1f, 0f, 0f);
            float baseChance = Match.Events.Phase switch
            {
                LegacyMobaEventPhase.Early when encounter.Type == LegacyMobaEventType.Kill => 0.6f,
                LegacyMobaEventPhase.Early when encounter.Type == LegacyMobaEventType.Gank => 0.4f,
                LegacyMobaEventPhase.Early or LegacyMobaEventPhase.Middle => 0.8f,
                _ => 0.2f
            };
            float awareness = attackers.Max(hero => hero.GetAbility(Ability.Consciousness)) -
                defenders.Min(hero => hero.GetAbility(Ability.Consciousness));
            float attitude = 0;
            if (encounter.Type != LegacyMobaEventType.Combat)
            {
                var instruction = (Instruction)((int)Instruction.TopAttitude + (int)encounter.Lane);
                if (GetInstruction(defenders[0].Side, instruction) == 0)
                    attitude = 0.3f;
                else if (GetInstruction(attackers[0].Side, instruction) == 2)
                    attitude = -0.3f;
            }

            return new EscapeOdds(baseChance, -Mathf.Clamp(awareness / 100f, -0.25f, 0.25f), attitude);
        }

        private LegacyMobaHeroActor[] SelectParticipants(int side, IReadOnlyList<Position> roles) =>
            roles.Select(role => heroes[side][(int)role]).ToArray();

        private int KillCount(int side) => heroes[side].Sum(hero => hero.Kills);

        private int GetInstruction(int side, Instruction instruction) => teamInstructions[side][(int)instruction];
    }
}
