using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;
using Role = ESportsClub.Club.LegacyOpeningMobaMatchInput.Position;

namespace ESportsClub.Editor
{
    internal static class LegacyMobaMatchTickValidation
    {
        internal static void Run(LegacyOpeningMobaMatchInput input)
        {
            var calls = new List<string>();
            var blue = input.Player.Starters.Select(starter => new Actor(0, starter, calls)).ToArray();
            var red = input.Opponent.Starters.Select(starter => new Actor(1, starter, calls)).ToArray();
            var battlefield = new LegacyMobaBattlefield(LegacyMobaMap.LoadOriginal(), blue, red);
            var runtime = new MatchRuntime(battlefield, calls);
            var simulation = new LegacyMobaMatchSimulation(input, battlefield, runtime, input.CreateSimulationRandom(), false);
            for (int tick = 21; tick <= 60; tick++)
                Check(simulation.AdvanceTick(), "The opening test must advance through its initial actor updates.");

            // The clock starts at 60 game seconds. Both sides have spawned at 75, 105, 135 and 165 seconds.
            Check(simulation.Clock.TickCount == 60 && battlefield.TickCount == 60 && battlefield.WaveNumber == 4,
                "The match, battlefield and lane schedule must advance together.");
            string[] finalFrame = { "tactics 59", "team 0 at 60", "team 1 at 60",
                "1 Top", "1 Jungle", "1 Mid", "1 Adc", "1 Support",
                "0 Top", "0 Jungle", "0 Mid", "0 Adc", "0 Support", "fights 60" };
            Check(calls.TakeLast(finalFrame.Length).SequenceEqual(finalFrame),
                "The native tick must apply tactics, both teams, agility-ordered actors and then fights.");
            Check(blue.Concat(red).All(actor => actor.Spirit == 50f),
                "The original three-minute spirit recovery caps the recovered amount at 50.");

            var nexus = battlefield.GetTower(1, LegacyMobaTowerType.Nexus);
            nexus.ReceiveDamage(blue[0], nexus.MaximumHealth);
            Check(nexus.IsDead && battlefield.TowerKills(0) == 1, "A destroyed nexus must update actual world state.");
            int entriesBefore = calls.Count;
            Check(!simulation.AdvanceTick() && simulation.Clock.Result?.WinnerSide == 0 &&
                simulation.Clock.TickCount == 61 && battlefield.TickCount == 60 &&
                calls.Skip(entriesBefore).SequenceEqual(new[] { "tactics 60" }),
                "The next tick must report the actual nexus death without another actor update.");
            Check(!simulation.AdvanceTick() && simulation.Clock.TickCount == 61, "A terminal match cannot be stepped again.");
        }

        private static void Check(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }

        private sealed class Actor : LegacyMobaBattlefieldPlayer
        {
            private readonly List<string> calls;
            private float spirit = 45;

            internal Actor(int side, LegacyOpeningMobaMatchInput.Starter starter, List<string> calls)
                : base(side, starter, 100, 10)
            {
                Position = side == 0 ? Vector2Int.zero : new Vector2Int(17, 17);
                this.calls = calls;
            }

            public override float BattlePower => CurrentHealth * GetAttack();
            public override float Agility => (1 - Side) * 10 + (int)Role;
            public override float Spirit => spirit;
            public override void Tick(int tick) => calls.Add($"{Side} {Role}");
            public override void ChangeSpirit(float delta) => spirit += delta;
            public override void AwardCreepExperience(float sharedExperience, float experiencePerMinion) { }
            public override void AwardCreepLastHits(IReadOnlyList<LegacyMobaCreepType> minions, int spawnGameSeconds) { }
            public override void AddGold(float value) { }
            public override void AddExperience(float value) { }
            public override float GetFarmBonus(IReadOnlyList<LegacyMobaBattlefieldPlayer> nearbyAllies) => 0;
            public override void AddMonsterBuff(LegacyMobaMonsterType type, LegacyMobaMonsterBuff? buff) { }
        }

        private sealed class MatchRuntime : ILegacyMobaMatchRuntime
        {
            private readonly LegacyMobaBattlefield battlefield;
            private readonly List<string> calls;

            internal MatchRuntime(LegacyMobaBattlefield battlefield, List<string> calls) =>
                (this.battlefield, this.calls) = (battlefield, calls);

            public void LoadTeamTactics(int precedingTick) => calls.Add($"tactics {precedingTick}");
            public void TickTeam(int side, int tick) => calls.Add($"team {side} at {tick}");
            public void TickTeamFights(int tick) => calls.Add($"fights {tick}");
            public void SetScheduledEvent(LegacyMobaScheduledEvent active) { }
            public void TickScheduledEvent(LegacyMobaScheduledEvent active) { }
            public LegacyMobaEventSide GetSide(int side) => new(0, 0, 0, 1, 1, 0);
            public LegacyMobaEventWave GetLaneWave(int side, LegacyMobaLane lane) => battlefield.GetLaneWave(side, lane);
            public IReadOnlyList<Role> GetLanePlayers(int side, LegacyMobaLane lane) => Array.Empty<Role>();
            public bool IsDead(int side, Role position) => battlefield.GetPlayers(side)[(int)position].IsDead;
            public bool HasTask(int side, Role position) => false;
            public void AssignLane(int side, Role position, LegacyMobaLane lane) { }
            public void ApplyPhase(LegacyMobaEventPhase phase, int spiritRetention) { }
            public void ApplyStrategy(int inferiorSide, bool refreshDefence, bool inLate, bool deepLate,
                LegacyMobaLane dominantLane, float advantagePushMultiplier) { }
        }
    }
}
