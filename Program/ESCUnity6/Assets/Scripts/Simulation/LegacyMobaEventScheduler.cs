using System;
using System.Collections.Generic;
using Position = ESportsClub.Club.LegacyOpeningMobaMatchInput.Position;

namespace ESportsClub.Simulation
{
    public enum LegacyMobaEventPhase { Early, Middle, Late, AdvantageDefence }
    public enum LegacyMobaEventType { Kill, Gank, Combat }
    public enum LegacyMobaEventReadiness { Gathering, Ready, Refused }

    public readonly struct LegacyMobaEventSide
    {
        public readonly int Kills, DeadPlayers, JungleRoam, DefenseAttitude;
        private readonly int midRoam;
        public int MidRoam => midRoam == 0 ? 3 : midRoam;
        public readonly float Gold;

        public LegacyMobaEventSide(int kills, float gold, int deadPlayers, int jungleRoam, int midRoam, int defenseAttitude)
        {
            Kills = kills;
            Gold = gold;
            DeadPlayers = deadPlayers;
            JungleRoam = jungleRoam;
            this.midRoam = midRoam;
            DefenseAttitude = defenseAttitude;
        }
    }

    public readonly struct LegacyMobaEventWave
    {
        public readonly bool InOwnHalf, HasSuperMinion, AtEnemyInhibitor, ThreatensLane, ReachedReturnPoint;
        public readonly int WavesAtFront;

        public LegacyMobaEventWave(bool inOwnHalf, int wavesAtFront, bool hasSuperMinion, bool atEnemyInhibitor,
            bool threatensLane, bool reachedReturnPoint)
        {
            InOwnHalf = inOwnHalf;
            WavesAtFront = wavesAtFront;
            HasSuperMinion = hasSuperMinion;
            AtEnemyInhibitor = atEnemyInhibitor;
            ThreatensLane = threatensLane;
            ReachedReturnPoint = reachedReturnPoint;
        }
    }

    public interface ILegacyMobaEventWorld
    {
        LegacyMobaEventSide GetSide(int side);
        LegacyMobaEventWave GetLaneWave(int side, LegacyMobaLane lane);
        IReadOnlyList<Position> GetLanePlayers(int side, LegacyMobaLane lane);
        bool IsDead(int side, Position position);
        bool HasTask(int side, Position position);
        void AssignLane(int side, Position position, LegacyMobaLane lane);
        void ApplyPhase(LegacyMobaEventPhase phase, int spiritRetention);
        void ApplyStrategy(int inferiorSide, bool refreshDefence, bool inLate, bool deepLate,
            LegacyMobaLane dominantLane, float advantagePushMultiplier);
    }

    public sealed class LegacyMobaScheduledEvent
    {
        private readonly List<Position> attackers = new();
        private readonly List<Position> defenders = new();

        internal LegacyMobaScheduledEvent(LegacyMobaEventType type, int attackingSide)
        {
            Type = type;
            AttackingSide = attackingSide;
            Attackers = attackers.AsReadOnly();
            Defenders = defenders.AsReadOnly();
        }

        public LegacyMobaEventType Type { get; internal set; }
        public int AttackingSide { get; internal set; }
        public int ScheduledSeconds { get; internal set; }
        public LegacyMobaLane Lane { get; internal set; }
        public IReadOnlyList<Position> Attackers { get; }
        public IReadOnlyList<Position> Defenders { get; }
        public LegacyMobaEventReadiness GetReadiness(bool assembled, float attackingPower, float defendingPower)
        {
            if (!assembled)
                return LegacyMobaEventReadiness.Gathering;
            if (AttackingSide == 1 && ((Type == LegacyMobaEventType.Gank && attackingPower < defendingPower * 0.5f) ||
                (Type == LegacyMobaEventType.Kill && attackingPower < defendingPower * 0.7f)))
                return LegacyMobaEventReadiness.Refused;
            return LegacyMobaEventReadiness.Ready;
        }

        internal List<Position> MutableAttackers => attackers;
        internal List<Position> MutableDefenders => defenders;
    }

    // Club-mode scheduling from MobaEventController. The world owns movement and battle resolution.
    public sealed partial class LegacyMobaEventScheduler
    {
        private const int SecondsPerTick = LegacyMobaMatchClock.SecondsPerTick;
        private const int MiddleSeconds = 900;
        private const int LateSeconds = 1200;
        private const int DeepLateSeconds = 1920;
        private static readonly Position[] AllPositions = { Position.Top, Position.Jungle, Position.Mid, Position.Adc, Position.Support };
        private static readonly Position[][] LanePositions =
        {
            new[] { Position.Top },
            new[] { Position.Mid },
            new[] { Position.Adc, Position.Support }
        };

        private readonly Random random;
        private readonly ILegacyMobaEventWorld world;
        private readonly List<LegacyMobaScheduledEvent> pending = new();
        private readonly bool[,] destroyed = new bool[2, (int)LegacyMobaTowerType.Any];
        private int tick, extraDeaths, lateCombatTick, deepLateCombats;
        private bool deepLateByTime, activeFinished;

        public LegacyMobaEventScheduler(Random sharedRandom, ILegacyMobaEventWorld world)
            : this(sharedRandom, world, null) { }

        internal LegacyMobaEventScheduler(Random sharedRandom, ILegacyMobaEventWorld world, LegacyCareerPracticeMatch career)
        {
            random = sharedRandom ?? throw new ArgumentNullException(nameof(sharedRandom));
            this.world = world ?? throw new ArgumentNullException(nameof(world));
            this.career = career;
            PendingEvents = pending.AsReadOnly();
            ChangePhase(LegacyMobaEventPhase.Early);
        }

        public LegacyMobaEventPhase Phase { get; private set; }
        public bool DeepLate { get; private set; }
        public bool InLate => Phase is LegacyMobaEventPhase.Late or LegacyMobaEventPhase.AdvantageDefence;
        public int PeriodIndex => DeepLate ? 3 : InLate ? 2 : (int)Phase;
        public int InferiorSide { get; private set; }
        public LegacyMobaScheduledEvent ActiveEvent { get; private set; }
        internal bool ActiveEventFinished => activeFinished;
        public IReadOnlyList<LegacyMobaScheduledEvent> PendingEvents { get; }

        public void Tick(int tickCount) => Tick(tickCount, null);

        public void Tick(int tickCount, Action<LegacyMobaScheduledEvent> advanceActiveEvent)
        {
            tick = tickCount;
            if (InLate && !DeepLate)
                DefendInferiorLanes();

            if (Phase == LegacyMobaEventPhase.Late)
                CheckAdvantageDefence();

            if (Phase == LegacyMobaEventPhase.AdvantageDefence)
            {
                for (int laneIndex = 0; laneIndex < 3; laneIndex++)
                {
                    var lane = (LegacyMobaLane)laneIndex;
                    if (world.GetLaneWave(InferiorSide, lane).InOwnHalf)
                        continue;

                    if (world.GetLanePlayers(1 - InferiorSide, lane).Count == 0)
                        SaveLane(1 - InferiorSide, lane);
                    return;
                }

                Phase = LegacyMobaEventPhase.Late;
                RefreshStrategy();
            }

            if (ActiveEvent != null)
            {
                if (!activeFinished)
                {
                    advanceActiveEvent?.Invoke(ActiveEvent);
                    return;
                }

                EndEvent();
            }

            int seconds = tick * SecondsPerTick;
            if (Phase == LegacyMobaEventPhase.Early)
            {
                var outer = FirstDestroyed(LegacyMobaTowerType.OuterTowerTop);
                if (seconds >= MiddleSeconds || outer.HasValue)
                {
                    ChangePhase(LegacyMobaEventPhase.Middle);
                    if (career != null)
                    {
                        RefreshStrategy();
                        return;
                    }
                    var fight = seconds >= MiddleSeconds
                        ? CreateEvent(LegacyMobaEventType.Combat)
                        : CreateEvent(LegacyMobaEventType.Combat, 1 - outer.Value.side);
                    fight.Lane = seconds >= MiddleSeconds ? RandomLane() : outer.Value.lane;
                    SelectCombatants(fight, 4);
                    StartEvent(fight);
                    return;
                }
            }
            else if (Phase == LegacyMobaEventPhase.Middle && seconds >= LateSeconds)
            {
                ChangePhase(LegacyMobaEventPhase.Late);
                return;
            }
            else if (Phase == LegacyMobaEventPhase.Late)
            {
                if (!DeepLate && seconds >= DeepLateSeconds)
                {
                    deepLateByTime = true;
                    EnterDeepLate();
                }

                if (DeepLate && tick >= lateCombatTick)
                {
                    var fight = CreateEvent(LegacyMobaEventType.Combat,
                        deepLateByTime && deepLateCombats == 0 ? 1 : 1 - InferiorSide);
                    fight.Lane = DominantLane(1 - InferiorSide);
                    fight.MutableAttackers.AddRange(AllPositions);
                    fight.MutableDefenders.AddRange(AllPositions);
                    StartEvent(fight);
                }
            }

            if (pending.Count > 0 && seconds >= pending[0].ScheduledSeconds)
            {
                var next = pending[0];
                pending.RemoveAt(0);
                StartEvent(next);
            }
        }

        public void TowerDestroyed(int side, LegacyMobaTowerType type)
        {
            if (side is < 0 or > 1)
                throw new ArgumentOutOfRangeException(nameof(side));
            if (type is < LegacyMobaTowerType.OuterTowerTop or >= LegacyMobaTowerType.Any)
                throw new ArgumentOutOfRangeException(nameof(type));

            if (destroyed[side, (int)type])
                return;
            destroyed[side, (int)type] = true;
            if (type is >= LegacyMobaTowerType.InhibTowerTop and <= LegacyMobaTowerType.InhibTowerBot)
            {
                if (!DeepLate)
                    EnterDeepLate();
            }
            else if (type is >= LegacyMobaTowerType.InnerTowerTop and <= LegacyMobaTowerType.InnerTowerBot)
            {
                if (!InLate)
                    ChangePhase(LegacyMobaEventPhase.Late);
            }
            else if (!InLate)
            {
                int count = 0;
                for (int tower = 0; tower < (int)LegacyMobaTowerType.Any; tower++)
                    if (destroyed[side, tower])
                        count++;

                if (count >= 2)
                    ChangePhase(LegacyMobaEventPhase.Late);
            }
            else if (type == LegacyMobaTowerType.OuterTowerMid)
            {
                for (int team = 0; team < 2; team++)
                    if (!world.HasTask(team, Position.Jungle))
                        world.AssignLane(team, Position.Jungle, LegacyMobaLane.MidLane);
            }
        }

        public void FinishActiveEvent()
        {
            if (ActiveEvent != null)
                activeFinished = true;
        }

        public void RecordEscape(int playerCount)
        {
            // Mathf.Clamp(count, 2, count - 1) compares the lower bound first, including 1 and 2.
            extraDeaths += playerCount < 2 ? 2 : playerCount - 1;
        }

        public void RefreshStrategy(bool refreshInferiority = true)
        {
            if (refreshInferiority)
            {
                var blue = world.GetSide(0);
                var red = world.GetSide(1);
                if (DeepLate)
                {
                    if (blue.DeadPlayers == AllPositions.Length)
                        extraDeaths = blue.Kills - red.Kills + 1;
                    else if (red.DeadPlayers == AllPositions.Length)
                        extraDeaths = blue.Kills - red.Kills - 1;
                }

                int adjustedBlueKills = blue.Kills - extraDeaths;
                InferiorSide = adjustedBlueKills < red.Kills ||
                    (adjustedBlueKills == red.Kills && blue.Gold < red.Gold) ? 0 : 1;
            }

            float pushMultiplier = InLate && DeepLate ? (deepLateCombats == 0 ? 2 : 10) : 1;
            world.ApplyStrategy(InferiorSide, refreshInferiority, InLate, DeepLate, DominantLane(1 - InferiorSide), pushMultiplier);
        }

        private void DefendInferiorLanes()
        {
            for (int laneIndex = 0; laneIndex < 3; laneIndex++)
            {
                var lane = (LegacyMobaLane)laneIndex;
                var wave = world.GetLaneWave(InferiorSide, lane);
                var defenders = world.GetLanePlayers(InferiorSide, lane);
                if (defenders.Count == 0 && wave.ThreatensLane)
                {
                    SaveLane(InferiorSide, lane);
                    defenders = world.GetLanePlayers(InferiorSide, lane);
                }

                if (!wave.ReachedReturnPoint || defenders.Count == 0 || world.GetLanePlayers(1 - InferiorSide, lane).Count != 0)
                    continue;

                foreach (Position defender in new List<Position>(defenders))
                {
                    for (int other = 0; other < 3; other++)
                    {
                        var destination = (LegacyMobaLane)other;
                        if (!Contains(world.GetLanePlayers(1 - InferiorSide, destination), defender))
                            continue;

                        world.AssignLane(InferiorSide, defender, destination);
                        break;
                    }
                }
            }
        }

        private void CheckAdvantageDefence()
        {
            if (world.GetSide(InferiorSide).DeadPlayers == AllPositions.Length)
                return;

            for (int laneIndex = 0; laneIndex < 3; laneIndex++)
            {
                var lane = (LegacyMobaLane)laneIndex;
                var wave = world.GetLaneWave(InferiorSide, lane);
                if ((!wave.InOwnHalf && wave.WavesAtFront > 3) || (wave.HasSuperMinion && wave.AtEnemyInhibitor))
                {
                    SaveLane(1 - InferiorSide, lane);
                    Phase = LegacyMobaEventPhase.AdvantageDefence;
                    return;
                }
            }
        }

        private void SaveLane(int side, LegacyMobaLane destination)
        {
            for (int lane = 0; lane < 3; lane++)
            {
                var players = world.GetLanePlayers(side, (LegacyMobaLane)lane);
                if (players.Count < 3)
                    continue;

                foreach (Position player in players)
                {
                    if (world.IsDead(side, player))
                        continue;

                    world.AssignLane(side, player, destination);
                    return;
                }
            }
        }

        private void ChangePhase(LegacyMobaEventPhase phase)
        {
            if (ActiveEvent != null)
                EndEvent();
            pending.Clear();
            Phase = phase;
            switch (phase)
            {
                case LegacyMobaEventPhase.Early:
                    CreateEarlyEvents();
                    break;
                case LegacyMobaEventPhase.Middle:
                    if (career != null)
                        CreateCareerMiddleEvent();
                    else
                        CreateMiddleEvents();
                    break;
                case LegacyMobaEventPhase.Late:
                    RefreshStrategy();
                    if (career != null)
                        CreateCareerLateEvent();
                    else
                        CreateLateEvents();
                    break;
            }

            world.ApplyPhase(phase, phase == LegacyMobaEventPhase.Early ? 60 : phase == LegacyMobaEventPhase.Middle ? 40 : 0);
        }

        private void EnterDeepLate()
        {
            DeepLate = true;
            lateCombatTick = tick + Range(0, 60) / SecondsPerTick;
            RefreshStrategy();
            if (ActiveEvent != null)
                EndEvent();
            pending.Clear();
        }

        private void EndEvent()
        {
            if (DeepLate)
            {
                if (ActiveEvent.Type == LegacyMobaEventType.Combat)
                    deepLateCombats++;

                // Club mode never increments the unused mid-late event counter.
                lateCombatTick = tick + Range(120, 240) / SecondsPerTick;
            }

            ActiveEvent = null;
            activeFinished = false;
        }

        private void CreateEarlyEvents()
        {
            int kills = Range(0, 4);
            for (int i = 0; i < kills; i++)
            {
                var encounter = CreateEvent(LegacyMobaEventType.Kill);
                encounter.Lane = RandomLane();
                encounter.MutableAttackers.AddRange(LanePositions[(int)encounter.Lane]);
                encounter.MutableDefenders.AddRange(LanePositions[(int)encounter.Lane]);
                pending.Add(encounter);
            }

            for (int side = 0; side < 2; side++)
            {
                AddRoamingEvents(side, Position.Mid);
                AddRoamingEvents(side, Position.Jungle);
            }

            ShuffleAndTime(0, 120, 180, 720);
        }

        private void AddRoamingEvents(int side, Position roamer)
        {
            int count = Range(1, 3);
            for (int i = 0; i < count; i++)
            {
                var encounter = CreateEvent(LegacyMobaEventType.Gank, side);
                encounter.MutableAttackers.Add(roamer);
                pending.Add(encounter);
            }
        }

        private void CreateMiddleEvents()
        {
            int count = Range(1, 4);
            int next = tick * SecondsPerTick;
            for (int i = 0; i < count; i++)
            {
                var encounter = CreateEvent(LegacyMobaEventType.Combat);
                next += i == 0 ? Range(120, 180) : Range(180, 240);
                encounter.ScheduledSeconds = next;
                encounter.Lane = RandomLane();
                SelectCombatants(encounter, 3);
                pending.Add(encounter);
            }
        }

        private void CreateLateEvents()
        {
            int dominant = 1 - InferiorSide;
            int defence = world.GetSide(InferiorSide).DefenseAttitude;
            var combatLane = LegacyMobaLane.MidLane;
            int mostDominantPlayers = 0;
            for (int index = 0; index < 3; index++)
            {
                var lane = (LegacyMobaLane)index;
                var inferiorPlayers = world.GetLanePlayers(InferiorSide, lane);
                var dominantPlayers = world.GetLanePlayers(dominant, lane);
                if (mostDominantPlayers < dominantPlayers.Count)
                {
                    mostDominantPlayers = dominantPlayers.Count;
                    combatLane = lane;
                }
                if (inferiorPlayers.Count == 0 || dominantPlayers.Count == 0)
                    continue;

                int initiatingSide = dominant;
                if ((defence == 1 && Chance(0.5f)) || (defence == 2 && Chance(0.75f)))
                    initiatingSide = InferiorSide;

                var encounter = CreateEvent(inferiorPlayers.Count + dominantPlayers.Count >= 6
                    ? LegacyMobaEventType.Combat : LegacyMobaEventType.Kill, initiatingSide);
                encounter.Lane = lane;
                encounter.MutableAttackers.AddRange(initiatingSide == dominant ? dominantPlayers : inferiorPlayers);
                encounter.MutableDefenders.AddRange(initiatingSide == dominant ? inferiorPlayers : dominantPlayers);
                pending.Add(encounter);
            }

            if (Chance(0.5f) && pending.Count > 0)
                pending.RemoveAt(Range(0, pending.Count));

            var combat = CreateEvent(LegacyMobaEventType.Combat, dominant);
            combat.Lane = combatLane;
            int attackerCount = Range(3, 6);
            SelectPlayers(combat.MutableAttackers, attackerCount);
            int defenderCount = defence switch { 0 => attackerCount, 1 => Range(attackerCount, attackerCount + 1), _ => 5 };
            SelectPlayers(combat.MutableDefenders, defenderCount);
            pending.Add(combat);
            ShuffleAndTime(tick * SecondsPerTick, 30, 120, 660);
        }

        private void ShuffleAndTime(int offset, int minFirst, int maxFirst, int intervalBudget)
        {
            // Utility.Shuffle inserts each entry, then removes and reinserts the original first entry.
            var order = new List<LegacyMobaScheduledEvent>(pending.Count);
            foreach (var encounter in pending)
                order.Insert(random.Next(0, order.Count), encounter);
            var first = pending[0];
            order.Remove(first);
            order.Insert(random.Next(0, order.Count), first);
            pending.Clear();
            pending.AddRange(order);

            int time = offset + Range(minFirst, maxFirst);
            int delta = intervalBudget / pending.Count;
            pending[0].ScheduledSeconds = time;
            for (int i = 1; i < pending.Count; i++)
            {
                time += Range(delta - 30, delta + 30);
                pending[i].ScheduledSeconds = time;
            }
        }

        private void StartEvent(LegacyMobaScheduledEvent encounter)
        {
            ActiveEvent = encounter;
            if (encounter.Type != LegacyMobaEventType.Gank)
                return;

            var side = world.GetSide(encounter.AttackingSide);
            bool mid = encounter.Attackers[0] == Position.Mid;
            int ownRoam = mid ? side.MidRoam : side.JungleRoam;
            int partnerRoam = mid ? side.JungleRoam : side.MidRoam;
            var lane = ownRoam switch
            {
                0 => LegacyMobaLane.MidLane,
                1 => LegacyMobaLane.TopLane,
                2 => LegacyMobaLane.BotLane,
                3 => RandomLane(),
                _ => LegacyMobaLane.None
            };

            if (mid && lane == LegacyMobaLane.MidLane)
                lane = Chance(0.5f) ? LegacyMobaLane.TopLane : LegacyMobaLane.BotLane;

            if ((partnerRoam == 3 && Chance(0.25f)) || (partnerRoam != 3 && ownRoam == partnerRoam && Chance(0.75f)))
                encounter.MutableAttackers.Add(mid ? Position.Jungle : Position.Mid);

            if (lane == LegacyMobaLane.None)
            {
                EndEvent();
                return;
            }

            encounter.Lane = lane;
            foreach (Position player in LanePositions[(int)lane])
            {
                if (!encounter.MutableAttackers.Contains(player))
                    encounter.MutableAttackers.Add(player);
                encounter.MutableDefenders.Add(player);
            }
        }

        private LegacyMobaScheduledEvent CreateEvent(LegacyMobaEventType type, int attackingSide = -1) =>
            new(type, attackingSide < 0 ? Range(0, 2) : attackingSide);

        private void SelectCombatants(LegacyMobaScheduledEvent encounter, int minimum)
        {
            SelectPlayers(encounter.MutableAttackers, Range(minimum, AllPositions.Length + 1));
            SelectPlayers(encounter.MutableDefenders, Range(minimum, AllPositions.Length + 1));
        }

        private void SelectPlayers(List<Position> output, int count)
        {
            output.AddRange(AllPositions);
            while (output.Count > count)
                output.RemoveAt(Range(0, output.Count));
        }

        private (int side, LegacyMobaLane lane)? FirstDestroyed(LegacyMobaTowerType tier)
        {
            for (int side = 0; side < 2; side++)
            {
                var lane = DestroyedLane(side, tier);
                if (lane.HasValue)
                    return (side, lane.Value);
            }

            return null;
        }

        private LegacyMobaLane? DestroyedLane(int side, LegacyMobaTowerType tier)
        {
            int start = (int)tier;
            if (destroyed[side, start + 1])
                return LegacyMobaLane.MidLane;
            if (destroyed[side, start])
                return LegacyMobaLane.TopLane;
            if (destroyed[side, start + 2])
                return LegacyMobaLane.BotLane;
            return null;
        }

        private LegacyMobaLane DominantLane(int side) =>
            DestroyedLane(1 - side, LegacyMobaTowerType.InhibTowerTop) ??
            DestroyedLane(1 - side, LegacyMobaTowerType.InnerTowerTop) ??
            DestroyedLane(1 - side, LegacyMobaTowerType.OuterTowerTop) ?? LegacyMobaLane.MidLane;

        private LegacyMobaLane RandomLane() => (LegacyMobaLane)Range(0, 3);
        private int Range(int min, int max) => min == max ? min : min + random.Next() % (max - min);
        private bool Chance(float probability) => (float)random.NextDouble() <= probability;

        private static bool Contains(IReadOnlyList<Position> players, Position role)
        {
            foreach (Position player in players)
                if (player == role)
                    return true;
            return false;
        }
    }
}
