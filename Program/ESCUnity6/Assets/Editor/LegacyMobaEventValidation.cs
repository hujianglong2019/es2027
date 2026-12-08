using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using Position = ESportsClub.Club.LegacyOpeningMobaMatchInput.Position;
using Lane = ESportsClub.Simulation.LegacyMobaLane;
using Phase = ESportsClub.Simulation.LegacyMobaEventPhase;
using Tower = ESportsClub.Simulation.LegacyMobaTowerType;

public static class LegacyMobaEventValidation
{
    public static void Run()
    {
        CompareOriginalSchedules();
        VerifyRoaming();
        VerifyActiveEventTiming();
        VerifyTowerTransitionsAndAdvantage();
        VerifyWaveDefence();
        VerifyDeepLate();
        Debug.Log("Legacy MOBA event scheduler validation passed.");
    }

    private static void CompareOriginalSchedules()
    {
        var world = new TestWorld();
        var scheduler = NewScheduler(world);
        Require(world.SpiritRetention == 60 && scheduler.Phase == Phase.Early, "Opening spirit retention");

        // Captured from the original Steam MobaEventController with its Unity 5 Random seeded 40102.
        string[] early =
        {
            "178,1,1,0,1,", "314,1,1,0,2,", "484,1,1,0,1,", "605,1,0,0,2,", "759,1,0,0,1,"
        };
        Require(scheduler.PendingEvents.Select(Describe).SequenceEqual(early), "Original early queue");

        scheduler.Tick(300);
        Require(scheduler.Phase == Phase.Middle && world.SpiritRetention == 40, "15-minute middle transition");
        Require(Describe(scheduler.ActiveEvent) == "0,2,1,0,01234,01234", "Original first middle combat");
        string[] middle = { "1027,2,0,1,234,012", "1266,2,0,0,124,01234", "1489,2,0,1,01234,123" };
        Require(scheduler.PendingEvents.Select(Describe).SequenceEqual(middle), "Original middle queue");
        scheduler.Tick(400);
        Require(scheduler.Phase == Phase.Middle, "Gathering battle blocks the timed phase transition");
        world.AssignOriginalLateLanes();
        scheduler.FinishActiveEvent();
        scheduler.Tick(401);
        Require(scheduler.Phase == Phase.Late && world.SpiritRetention == 0, "20-minute late transition");
        // The original reference enters at tick 400. This run delays the transition one tick.
        string[] late = { "1261,0,0,2,34,34", "1405,0,0,0,0,0", "1551,2,0,1,013,024", "1690,0,0,1,12,12" };
        Require(scheduler.PendingEvents.Select(Describe).SequenceEqual(late), "Original late queue with a one-tick delay");
    }

    private static void VerifyRoaming()
    {
        var world = new TestWorld();
        world.Sides[1] = new LegacyMobaEventSide(0, 0, 0, 0, 4, 0);
        var scheduler = NewScheduler(world);
        scheduler.Tick(59);
        Require(scheduler.ActiveEvent == null, "Event must wait until its scheduled seconds");
        scheduler.Tick(60);

        var encounter = scheduler.ActiveEvent;
        Require(encounter != null && encounter.Type == LegacyMobaEventType.Gank &&
            encounter.Lane == Lane.MidLane && encounter.AttackingSide == 1, "Jungle roam resolves at event time");
        Require(encounter.Attackers.SequenceEqual(new[] { Position.Jungle, Position.Mid }) &&
            encounter.Defenders.SequenceEqual(new[] { Position.Mid }), "Gank gathers both lane and roam participants");
        Require(encounter.GetReadiness(false, 6, 10) == LegacyMobaEventReadiness.Gathering, "Wait while participants travel");
        Require(encounter.GetReadiness(true, 4.99f, 10) == LegacyMobaEventReadiness.Refused, "AI rejects weak gank");
        Require(encounter.GetReadiness(true, 5, 10) == LegacyMobaEventReadiness.Ready, "AI gank threshold is inclusive");

        world.Sides[1] = new LegacyMobaEventSide(0, 0, 0, 4, 4, 0);
        scheduler = NewScheduler(world);
        scheduler.Tick(60);
        Require(scheduler.ActiveEvent == null && scheduler.PendingEvents.Count == 4, "Disabled roam drops its event");
    }

    private static void VerifyActiveEventTiming()
    {
        var world = new TestWorld();
        var scheduler = NewScheduler(world);
        int callbacks = 0;
        void Resolve(LegacyMobaScheduledEvent active)
        {
            Require(active == scheduler.ActiveEvent, "Only the published event enters battle");
            callbacks++;
            scheduler.FinishActiveEvent();
        }

        scheduler.Tick(60, Resolve);
        var first = scheduler.ActiveEvent;
        Require(first != null && callbacks == 0, "A new event gets an actor tick to gather");
        scheduler.Tick(200, Resolve);
        Require(scheduler.ActiveEvent == first && callbacks == 1,
            "The scheduler leaves a newly completed event in place for the rest of its tick");
        scheduler.Tick(201, Resolve);
        Require(scheduler.ActiveEvent != first && callbacks == 1,
            "A finished event is cleared before a new event may be published on the next tick");
    }

    private static void VerifyTowerTransitionsAndAdvantage()
    {
        var world = new TestWorld();
        world.Sides[0] = new LegacyMobaEventSide(2, 200, 0, 0, 3, 0);
        world.Sides[1] = new LegacyMobaEventSide(3, 100, 0, 0, 3, 0);
        var scheduler = NewScheduler(world);
        scheduler.TowerDestroyed(0, Tower.OuterTowerBot);
        scheduler.Tick(40);
        Require(scheduler.Phase == Phase.Middle && scheduler.ActiveEvent.AttackingSide == 1 &&
            scheduler.ActiveEvent.Lane == Lane.BotLane, "First lost outer tower launches the middle combat");
        scheduler.TowerDestroyed(1, Tower.OuterTowerTop);
        Require(scheduler.Phase == Phase.Middle, "The two lost outer towers must be on one team");
        scheduler.TowerDestroyed(0, Tower.OuterTowerTop);
        Require(scheduler.Phase == Phase.Late && scheduler.InferiorSide == 0 && scheduler.ActiveEvent == null,
            "Second lost outer tower enters late and kills outrank gold");

        world.Sides[0] = new LegacyMobaEventSide(3, 200, 0, 0, 3, 0);
        scheduler.RefreshStrategy(false);
        Require(scheduler.InferiorSide == 0, "Strategy refresh preserves inferiority when requested");
        scheduler.RefreshStrategy();
        Require(scheduler.InferiorSide == 1, "Gold breaks kill ties");
        world.Sides[1] = new LegacyMobaEventSide(3, 200, 0, 0, 3, 0);
        scheduler.RefreshStrategy();
        Require(scheduler.InferiorSide == 1, "Identical scores make red defend");
        scheduler.RecordEscape(4);
        scheduler.RefreshStrategy();
        Require(scheduler.InferiorSide == 0, "A player-side escape lowers its strategic kill balance");

        scheduler.TowerDestroyed(1, Tower.OuterTowerMid);
        Require(world.Assigned[0, (int)Position.Jungle] == Lane.MidLane &&
            world.Assigned[1, (int)Position.Jungle] == Lane.MidLane, "Late mid outer tower sends unassigned junglers mid");
    }

    private static void VerifyWaveDefence()
    {
        var world = new TestWorld();
        world.AssignLane(0, Position.Top, Lane.MidLane);
        world.AssignLane(0, Position.Mid, Lane.MidLane);
        world.AssignLane(0, Position.Adc, Lane.MidLane);
        world.Dead[0, (int)Position.Top] = true;
        world.Waves[1, (int)Lane.BotLane] = new LegacyMobaEventWave(false, 4, false, false, false, false);

        var scheduler = NewScheduler(world);
        scheduler.TowerDestroyed(0, Tower.InnerTowerTop);
        scheduler.Tick(50);
        Require(scheduler.Phase == Phase.AdvantageDefence && scheduler.PeriodIndex == 2 && scheduler.ActiveEvent == null,
            "An enemy frontline with four waves pauses advantage-side events");
        Require(world.Assigned[0, (int)Position.Mid] == Lane.BotLane, "Defence sends the first surviving player from a lane with three");
        world.Waves[1, (int)Lane.BotLane] = TestWorld.NeutralWave;
        scheduler.Tick(51);
        Require(scheduler.Phase == Phase.Late, "Advantage resumes when every enemy wave is back across the river");

        world = new TestWorld();
        world.AssignOriginalLateLanes();
        scheduler = NewScheduler(world);
        scheduler.TowerDestroyed(1, Tower.InnerTowerTop);
        var next = scheduler.PendingEvents[0];
        int startsAt = (next.ScheduledSeconds + LegacyMobaMatchClock.SecondsPerTick - 1) /
            LegacyMobaMatchClock.SecondsPerTick;
        scheduler.Tick(startsAt);
        Require(scheduler.ActiveEvent == next, "A late event starts with an unthreatened wave");
        world.Waves[1, (int)Lane.BotLane] = new LegacyMobaEventWave(false, 4, false, false, false, false);
        int callbacks = 0;
        scheduler.Tick(startsAt + 1, _ => callbacks++);
        Require(scheduler.Phase == Phase.AdvantageDefence && scheduler.ActiveEvent == next && callbacks == 0,
            "An active event cannot resolve while the advantageous side is defending a wave");
        world.Waves[1, (int)Lane.BotLane] = TestWorld.NeutralWave;
        scheduler.Tick(startsAt + 2, _ => callbacks++);
        Require(scheduler.Phase == Phase.Late && scheduler.ActiveEvent == next && callbacks == 1,
            "The active event can advance as soon as lane defence ends");
    }

    private static void VerifyDeepLate()
    {
        var world = new TestWorld();
        var scheduler = NewScheduler(world);
        scheduler.TowerDestroyed(1, Tower.InnerTowerBot);
        scheduler.Tick(640);
        Require(scheduler.DeepLate && scheduler.PeriodIndex == 3 && world.PushMultiplier == 2 && scheduler.PendingEvents.Count == 0,
            "32-minute transition resets the event queue and grants the first push multiplier");
        for (int tick = 641; tick <= 659 && scheduler.ActiveEvent == null; tick++)
            scheduler.Tick(tick);
        Require(scheduler.ActiveEvent is { AttackingSide: 1, Lane: Lane.BotLane } &&
            scheduler.ActiveEvent.Attackers.Count == 5 && scheduler.ActiveEvent.Defenders.Count == 5,
            "The first timed deep-late combat is red and uses the advantageous lane");
        scheduler.FinishActiveEvent();
        scheduler.Tick(660);
        scheduler.RefreshStrategy();
        Require(world.PushMultiplier == 10 && scheduler.ActiveEvent == null, "First completed deep-late fight grants the second multiplier");
        world.Sides[0] = new LegacyMobaEventSide(99, 100, 5, 0, 3, 0);
        scheduler.RefreshStrategy();
        Require(scheduler.InferiorSide == 0, "A blue team wipe can override its kill lead");

        world = new TestWorld();
        scheduler = NewScheduler(world);
        scheduler.TowerDestroyed(1, Tower.InnerTowerTop);
        scheduler.TowerDestroyed(1, Tower.InhibTowerBot);
        Require(scheduler.DeepLate && world.DominantLane == Lane.BotLane, "An inhibitor ends ordinary late game and takes lane priority");
    }

    private static LegacyMobaEventScheduler NewScheduler(TestWorld world) =>
        new(new LegacyMobaRandom(40102), world);

    private static string Describe(LegacyMobaScheduledEvent encounter) =>
        $"{encounter.ScheduledSeconds},{(int)encounter.Type},{encounter.AttackingSide},{(int)encounter.Lane}," +
        string.Concat(encounter.Attackers.Select(position => (int)position)) + "," +
        string.Concat(encounter.Defenders.Select(position => (int)position));

    private static void Require(bool condition, string reason)
    {
        if (!condition)
            throw new InvalidOperationException("Legacy MOBA event validation failed. " + reason);
    }

    private sealed class TestWorld : ILegacyMobaEventWorld
    {
        public static readonly LegacyMobaEventWave NeutralWave = new(true, 0, false, false, false, false);
        public readonly LegacyMobaEventSide[] Sides = new LegacyMobaEventSide[2];
        public readonly LegacyMobaEventWave?[,] Waves = new LegacyMobaEventWave?[2, 3];
        public readonly Lane?[,] Assigned = new Lane?[2, 5];
        public readonly bool[,] Dead = new bool[2, 5];
        public int SpiritRetention;
        public float PushMultiplier;
        public Lane DominantLane;

        public LegacyMobaEventSide GetSide(int side) => Sides[side];
        public LegacyMobaEventWave GetLaneWave(int side, Lane lane) => Waves[side, (int)lane] ?? NeutralWave;
        public bool IsDead(int side, Position position) => Dead[side, (int)position];
        public bool HasTask(int side, Position position) => Assigned[side, (int)position].HasValue;
        public void AssignLane(int side, Position position, Lane lane) => Assigned[side, (int)position] = lane;
        public void ApplyPhase(Phase phase, int spiritRetention) => SpiritRetention = spiritRetention;

        public void AssignOriginalLateLanes()
        {
            for (int side = 0; side < 2; side++)
            {
                AssignLane(side, Position.Top, Lane.TopLane);
                AssignLane(side, Position.Jungle, Lane.MidLane);
                AssignLane(side, Position.Mid, Lane.MidLane);
                AssignLane(side, Position.Adc, Lane.BotLane);
                AssignLane(side, Position.Support, Lane.BotLane);
            }
        }
        public IReadOnlyList<Position> GetLanePlayers(int side, Lane lane)
        {
            var roles = new List<Position>();
            for (int index = 0; index < 5; index++)
                if (Assigned[side, index] == lane)
                    roles.Add((Position)index);
            return roles;
        }

        public void ApplyStrategy(int inferiorSide, bool refreshDefence, bool inLate, bool deepLate,
            Lane dominantLane, float advantagePushMultiplier)
        {
            DominantLane = dominantLane;
            PushMultiplier = advantagePushMultiplier;
        }
    }
}
