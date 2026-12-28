using System;
using System.Collections.Generic;
using ESportsClub.Club;

namespace ESportsClub.Simulation
{
    public interface ILegacyMobaMatchRuntime : ILegacyMobaEventWorld
    {
        void LoadTeamTactics(int precedingTick);
        void TickTeam(int side, int tick);
        void TickTeamFights(int tick);
        void SetScheduledEvent(LegacyMobaScheduledEvent active);
        void TickScheduledEvent(LegacyMobaScheduledEvent active);
    }

    public sealed class LegacyMobaMatchSimulation
    {
        private readonly ILegacyMobaMatchRuntime runtime;
        private readonly Action<LegacyMobaScheduledEvent> advanceScheduledEvent;
        private readonly List<LegacyMobaBattlefieldPlayer> turnOrder = new(10);
        private LegacyMobaScheduledEvent lastScheduledEvent;

        public LegacyMobaMatchSimulation(LegacyOpeningMobaMatchInput input, LegacyMobaBattlefield battlefield,
            ILegacyMobaMatchRuntime runtime, LegacyMobaRandom sharedRandom, bool usesDelaysBetweenTicks)
            : this(input, battlefield, runtime, sharedRandom, usesDelaysBetweenTicks, null) { }

        internal LegacyMobaMatchSimulation(LegacyOpeningMobaMatchInput input, LegacyMobaBattlefield battlefield,
            ILegacyMobaMatchRuntime runtime, LegacyMobaRandom sharedRandom, bool usesDelaysBetweenTicks, LegacyCareerPracticeMatch career)
        {
            Input = input ?? throw new ArgumentNullException(nameof(input));
            Battlefield = battlefield ?? throw new ArgumentNullException(nameof(battlefield));
            this.runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
            advanceScheduledEvent = runtime.TickScheduledEvent;
            if (battlefield.TickCount != LegacyMobaMatchClock.StartingTick)
                throw new ArgumentException("A new match requires a new battlefield.", nameof(battlefield));

            ValidateRoster(input.Player);
            ValidateRoster(input.Opponent);
            Clock = new LegacyMobaMatchClock(usesDelaysBetweenTicks);
            Events = new LegacyMobaEventScheduler(sharedRandom, runtime, career);
            Battlefield.TowerDestroyed += OnTowerDestroyed;
        }

        public LegacyOpeningMobaMatchInput Input { get; }
        public LegacyMobaBattlefield Battlefield { get; }
        public LegacyMobaMatchClock Clock { get; }
        public LegacyMobaEventScheduler Events { get; }

        public bool AdvanceTick()
        {
            if (Clock.Result.HasValue)
                return false;

            runtime.LoadTeamTactics(Clock.TickCount);
            bool simulateActors = Clock.BeginTick(
                Battlefield.GetTower(0, LegacyMobaTowerType.Nexus).IsDead,
                Battlefield.GetTower(1, LegacyMobaTowerType.Nexus).IsDead,
                runtime.GetSide(0).Kills, runtime.GetSide(1).Kills);

            if (simulateActors)
            {
                SynchronizeEvents();
                Battlefield.Tick(Clock.TickCount);
                runtime.TickTeam(0, Clock.TickCount);
                runtime.TickTeam(1, Clock.TickCount);

                turnOrder.Clear();
                turnOrder.AddRange(Battlefield.GetPlayers(0));
                turnOrder.AddRange(Battlefield.GetPlayers(1));
                LegacyMobaOrdering.Sort(turnOrder, (left, right) => left.Agility.CompareTo(right.Agility));

                bool recoverSpirit = Clock.TickCount % 60 == 0;
                foreach (var player in turnOrder)
                {
                    player.Tick(Clock.TickCount);
                    if (recoverSpirit && player.Spirit < 50f)
                        player.ChangeSpirit(Math.Min(10f, 50f - player.Spirit));
                }
                runtime.TickTeamFights(Clock.TickCount);
            }

            // The original GameSim advances the event scheduler even on the terminal tick.
            Events.Tick(Clock.TickCount, simulateActors ? advanceScheduledEvent : null);
            SynchronizeEvents();
            if (!simulateActors)
                Battlefield.TowerDestroyed -= OnTowerDestroyed;
            return simulateActors;
        }

        private void OnTowerDestroyed(LegacyMobaTowerCombat tower)
        {
            Events.TowerDestroyed(tower.Side, tower.Type);
            SynchronizeEvents();
        }

        internal void SynchronizeEvents()
        {
            Battlefield.ApplyPeriod(Events.Phase == LegacyMobaEventPhase.Early, Events.InLate,
                Events.DeepLate, Events.InferiorSide);
            if (lastScheduledEvent == Events.ActiveEvent)
                return;
            lastScheduledEvent = Events.ActiveEvent;
            runtime.SetScheduledEvent(lastScheduledEvent);
        }

        private void ValidateRoster(LegacyOpeningMobaMatchInput.Side side)
        {
            var actors = Battlefield.GetPlayers(side.Index);
            if (actors.Count != side.Starters.Count)
                throw new ArgumentException("Each battlefield side must contain the drafted starting lineup.");
            for (int index = 0; index < actors.Count; index++)
            {
                if (actors[index].Starter != side.Starters[index])
                    throw new ArgumentException("A battlefield player does not match the drafted starter.");
            }
        }
    }
}
