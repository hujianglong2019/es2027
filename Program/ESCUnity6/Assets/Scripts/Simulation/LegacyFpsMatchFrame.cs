using System;
using System.Collections.Generic;
using UnityEngine;

namespace ESportsClub.Simulation
{
    public sealed class LegacyFpsStarter
    {
        public int MemberId { get; }
        public string Nickname { get; }
        public IReadOnlyList<float> Abilities { get; }
        public float OverallRating { get; }
        public float Ak47CriticalBonus { get; }
        // Presentation only. Older recordings contain just the aggregate bonus.
        public IReadOnlyList<int> SkillIds { get; }

        public LegacyFpsStarter(int memberId, string nickname, IReadOnlyList<float> abilities, float? overallRating = null,
            float ak47CriticalBonus = 0f, int[] skillIds = null)
        {
            if (abilities == null || abilities.Count != 5)
                throw new ArgumentException("FPS starters require the five original game abilities.", nameof(abilities));

            MemberId = memberId;
            Nickname = nickname ?? "";
            var values = new float[abilities.Count];
            double sum = 0;
            for (int index = 0; index < values.Length; index++)
            {
                float ability = abilities[index];
                if (float.IsNaN(ability) || float.IsInfinity(ability))
                    throw new ArgumentException("FPS abilities must be finite.", nameof(abilities));
                values[index] = ability;
                sum += ability;
            }
            Abilities = Array.AsReadOnly(values);
            OverallRating = overallRating ?? (float)(sum / values.Length);
            if (!float.IsFinite(OverallRating))
                throw new ArgumentException("The FPS overall rating must be finite.", nameof(overallRating));
            if (!float.IsFinite(ak47CriticalBonus) || ak47CriticalBonus < 0f)
                throw new ArgumentOutOfRangeException(nameof(ak47CriticalBonus));
            Ak47CriticalBonus = ak47CriticalBonus;
            SkillIds = skillIds == null || skillIds.Length == 0
                ? Array.Empty<int>() : Array.AsReadOnly((int[])skillIds.Clone());
        }
    }

    public enum LegacyFpsRulesVersion { V1 = 1, V2 = 2, V3 = 3, V4 = 4, V5 = 5, V6 = 6, V7 = 7, V8 = 8, V9 = 9, V10 = 10, V11 = 11, V12 = 12, V13 = 13, V14 = 14, V15 = 15, V16 = 16, V17 = 17, V18 = 18, V19 = 19 }

    public sealed class LegacyFpsMatchInput
    {
        public int Seed { get; }
        public LegacyFpsRulesVersion Rules { get; }
        public int MapId { get; }
        public bool FirstOnDefense { get; }
        public bool IncludesKnifeRound { get; }
        public int FirstForceBuyTendency { get; }
        public int SecondForceBuyTendency { get; }
        public IReadOnlyList<LegacyFpsStarter> First { get; }
        public IReadOnlyList<LegacyFpsStarter> Second { get; }
        public int? FirstDefenseTacticId { get; }
        public int? FirstOffenseTacticId { get; }
        public int? SecondDefenseTacticId { get; }
        public int? SecondOffenseTacticId { get; }
        internal IReadOnlyList<LegacyFpsTacticRating> TacticRatings { get; }

        public LegacyFpsMatchInput(int seed, IReadOnlyList<LegacyFpsStarter> first, IReadOnlyList<LegacyFpsStarter> second,
            int? firstDefenseTacticId = null, int? firstOffenseTacticId = null,
            int? secondDefenseTacticId = null, int? secondOffenseTacticId = null,
            int mapId = LegacyFpsBattlefield.DefaultMapId, IReadOnlyList<LegacyFpsTacticRating> tacticRatings = null,
            bool firstOnDefense = true, bool includesKnifeRound = false, LegacyFpsRulesVersion rules = LegacyFpsRulesVersion.V1,
            int firstForceBuyTendency = 2, int secondForceBuyTendency = 2)
        {
            if (!Supports(rules))
                throw new ArgumentOutOfRangeException(nameof(rules));
            Rules = rules;
            Seed = seed;
            MapId = LegacyFpsBattlefield.GetMapDefinition(mapId).MapId;
            FirstOnDefense = firstOnDefense;
            IncludesKnifeRound = includesKnifeRound;
            if (firstForceBuyTendency is < 0 or > 5 || secondForceBuyTendency is < 0 or > 5)
                throw new ArgumentException("Invalid FPS force-buy tendency.");
            FirstForceBuyTendency = firstForceBuyTendency;
            SecondForceBuyTendency = secondForceBuyTendency;
            First = Copy(first);
            Second = Copy(second);
            FirstDefenseTacticId = firstDefenseTacticId;
            FirstOffenseTacticId = firstOffenseTacticId;
            SecondDefenseTacticId = secondDefenseTacticId;
            SecondOffenseTacticId = secondOffenseTacticId;
            TacticRatings = LegacyFpsTacticRating.Copy(tacticRatings);
        }

        internal static bool Supports(LegacyFpsRulesVersion rules) =>
            rules is >= LegacyFpsRulesVersion.V1 and <= LegacyFpsRulesVersion.V19;

        private static IReadOnlyList<LegacyFpsStarter> Copy(IReadOnlyList<LegacyFpsStarter> team)
        {
            if (team == null || team.Count != 5)
                throw new ArgumentException("An FPS side must field five starters.", nameof(team));
            var result = new LegacyFpsStarter[team.Count];
            var members = new HashSet<int>();
            for (int index = 0; index < result.Length; index++)
            {
                LegacyFpsStarter player = team[index];
                if (player == null || !members.Add(player.MemberId))
                    throw new ArgumentException("An FPS side must field five distinct starters.", nameof(team));
                result[index] = player;
            }
            return Array.AsReadOnly(result);
        }
    }

    public enum LegacyFpsRoundReason { Elimination, TimeExpired, BombExploded, BombDefused }
    public enum LegacyFpsMatchEventKind { Shot, Kill, BombPlanted, BombDefused, BombExploded, TacticApplied, UtilityLanded, WeaponPurchased, BombPlantStarted, BombDefuseStarted, WeaponPickedUp, WeaponTransferred }
    // These values are the authored map action IDs.
    public enum LegacyFpsUtility { Flashbang = 2, Grenade = 3, Smoke = 4 }

    public sealed class LegacyFpsPlayerFrame
    {
        public int Side { get; }
        public int Slot { get; }
        public int MemberId { get; }
        public string Nickname { get; }
        public int X { get; }
        public int Y { get; }
        public int FacingX { get; }
        public int FacingY { get; }
        // The authored aim is a display override. The recorded simulation heading stays unchanged.
        public Vector2 DisplayFacing { get; }
        public bool IsInCombat { get; }
        public int Health { get; }
        public int Money { get; }
        public int Kills { get; }
        public int Deaths { get; }
        public int Assists { get; }
        public string PrimaryWeapon { get; }
        public string SecondaryWeapon { get; }
        public int Armor { get; }
        // The original game-stat counter can outlive the item at the side switch.
        // Use Armor for protection and inventory, ArmorStat for raw match reports.
        public int ArmorStat { get; }
        public bool HasHelmet { get; }
        public bool HasDefuseKit { get; }
        public int RoundSpend { get; }
        public int TotalSpend { get; }
        public int EquipmentValue { get; }
        public int Flashbangs { get; }
        public bool HasGrenade { get; }
        public bool HasSmoke { get; }
        public int Shots { get; }
        public int AwpShots { get; }
        public int AwpHits { get; }
        public int Hits { get; }
        public int Headshots { get; }
        public int HeadshotKills { get; }
        public float Damage { get; }
        public float Rating { get; }
        public bool IsAlive => Health > 0;

        internal LegacyFpsPlayerFrame(int side, int slot, LegacyFpsStarter starter, int x, int y, int health,
            int money, int kills, int deaths, int assists, string primaryWeapon, string secondaryWeapon,
            int armor, bool hasHelmet, bool hasDefuseKit, int roundSpend, int totalSpend, int equipmentValue, int shots, int hits,
            int awpShots, int awpHits, int headshots, int headshotKills, float damage, float rating, int flashbangs, bool hasGrenade, bool hasSmoke,
            int facingX, int facingY, int? armorStat = null, bool isInCombat = false, Vector2Int? tacticAim = null)
        {
            Side = side;
            Slot = slot;
            MemberId = starter.MemberId;
            Nickname = starter.Nickname;
            X = x;
            Y = y;
            FacingX = facingX;
            FacingY = facingY;
            DisplayFacing = tacticAim ?? new Vector2Int(facingX, facingY);
            IsInCombat = isInCombat;
            Health = health;
            Money = money;
            Kills = kills;
            Deaths = deaths;
            Assists = assists;
            PrimaryWeapon = primaryWeapon;
            SecondaryWeapon = secondaryWeapon;
            Armor = armor;
            ArmorStat = armorStat ?? armor;
            HasHelmet = hasHelmet;
            HasDefuseKit = hasDefuseKit;
            RoundSpend = roundSpend;
            TotalSpend = totalSpend;
            EquipmentValue = equipmentValue;
            Flashbangs = flashbangs;
            HasGrenade = hasGrenade;
            HasSmoke = hasSmoke;
            Shots = shots;
            AwpShots = awpShots;
            AwpHits = awpHits;
            Hits = hits;
            Headshots = headshots;
            HeadshotKills = headshotKills;
            Damage = damage;
            Rating = rating;
        }
    }

    public sealed class LegacyFpsMatchEvent
    {
        public LegacyFpsMatchEventKind Kind { get; }
        internal bool IsBombEvent => Kind is LegacyFpsMatchEventKind.BombPlantStarted or
            LegacyFpsMatchEventKind.BombPlanted or LegacyFpsMatchEventKind.BombDefuseStarted or
            LegacyFpsMatchEventKind.BombDefused or LegacyFpsMatchEventKind.BombExploded;
        public int Side { get; }
        public int Slot { get; }
        public int X { get; }
        public int Y { get; }
        public int TargetSide { get; }
        public int TargetSlot { get; }
        public LegacyFpsTacticCommand Plan { get; }
        public string WeaponName { get; }
        public int TargetX { get; }
        public int TargetY { get; }
        public bool HitTarget { get; }
        public bool HeadshotKill { get; }
        public LegacyFpsUtility? Utility { get; }

        internal LegacyFpsMatchEvent(LegacyFpsMatchEventKind kind, int side, int slot, int x, int y,
            int targetSide = -1, int targetSlot = -1, LegacyFpsTacticCommand plan = null, string weaponName = null,
            int targetX = -1, int targetY = -1, bool hitTarget = false, LegacyFpsUtility? utility = null, bool headshotKill = false)
        {
            Kind = kind;
            Side = side;
            Slot = slot;
            X = x;
            Y = y;
            TargetSide = targetSide;
            TargetSlot = targetSlot;
            Plan = plan;
            WeaponName = weaponName;
            TargetX = targetX;
            TargetY = targetY;
            HitTarget = hitTarget;
            HeadshotKill = headshotKill;
            Utility = utility;
        }
    }

    internal readonly struct LegacyFpsStartingUtility
    {
        internal readonly int Flashbangs, Grenades, Smokes;
        internal int Total => Flashbangs + Grenades + Smokes;

        internal LegacyFpsStartingUtility(int flashes, bool grenade, bool smoke) =>
            (Flashbangs, Grenades, Smokes) = (flashes, grenade ? 1 : 0, smoke ? 1 : 0);
    }

    public sealed class LegacyFpsRoundResult
    {
        private readonly LegacyFpsStartingUtility[,] startingUtility;
        internal LegacyFpsStartingUtility StartingUtility(int side, int slot) => startingUtility[side, slot];
        public int Round { get; }
        public int WinnerSide { get; }
        public int FirstScore { get; }
        public int SecondScore { get; }
        public int Overtime { get; }
        public bool FirstOnDefense { get; }
        public LegacyFpsRoundReason Reason { get; }
        public float FirstStartingEquipment { get; }
        public float SecondStartingEquipment { get; }
        public float? FirstTacticPower { get; }
        public float? SecondTacticPower { get; }
        public int MvpSlot { get; }
        public int MvpKills { get; }
        public LegacyFpsMatchEventKind? MvpObjective { get; }

        internal LegacyFpsRoundResult(int round, int winnerSide, int firstScore, int secondScore,
            int overtime, bool firstOnDefense, LegacyFpsRoundReason reason, float firstStartingEquipment,
            float secondStartingEquipment, int mvpSlot, int mvpKills, LegacyFpsMatchEventKind? mvpObjective,
            float? firstTacticPower, float? secondTacticPower, LegacyFpsStartingUtility[,] startingUtility)
        {
            this.startingUtility = startingUtility;
            Round = round;
            WinnerSide = winnerSide;
            FirstScore = firstScore;
            SecondScore = secondScore;
            Overtime = overtime;
            FirstOnDefense = firstOnDefense;
            Reason = reason;
            FirstStartingEquipment = firstStartingEquipment;
            SecondStartingEquipment = secondStartingEquipment;
            (FirstTacticPower, SecondTacticPower) = (firstTacticPower, secondTacticPower);
            MvpSlot = mvpSlot;
            MvpKills = mvpKills;
            MvpObjective = mvpObjective;
        }
    }

    public enum LegacyFpsBombActionKind { Plant, Defuse }

    public readonly struct LegacyFpsBombAction
    {
        public LegacyFpsBombActionKind Kind { get; }
        public int Side { get; }
        public int Slot { get; }
        public int CompletedTicks { get; }
        public int RequiredTicks { get; }

        internal LegacyFpsBombAction(LegacyFpsBombActionKind kind, int side, int slot, int completedTicks, int requiredTicks) =>
            (Kind, Side, Slot, CompletedTicks, RequiredTicks) = (kind, side, slot, completedTicks, requiredTicks);
    }

    public sealed class LegacyFpsMatchFrame
    {
        public int Round { get; }
        public int RoundTick { get; }
        public int TicksRemaining { get; }
        // CSUIGameController keeps the round clock when the scoreboard switches to the planted bomb.
        public int RoundTicksRemaining { get; }
        public int FirstScore { get; }
        public int SecondScore { get; }
        public int Overtime { get; }
        public bool FirstOnDefense { get; }
        public bool BombPlanted { get; }
        public int BombX { get; }
        public int BombY { get; }
        public LegacyFpsBombAction? BombAction { get; }
        public int? WinnerSide { get; }
        public LegacyFpsRoundResult LastRound { get; }
        public IReadOnlyList<LegacyFpsPlayerFrame> Players { get; }
        public IReadOnlyList<LegacyFpsMatchEvent> Events { get; }
        public string FirstTactic { get; }
        public string SecondTactic { get; }

        private readonly LegacyFpsPurchaseReceipt firstReceipt, secondReceipt;
        internal LegacyFpsPurchaseReceipt RoundReceipt(int side) => side == 0 ? firstReceipt : secondReceipt;

        internal LegacyFpsMatchFrame(int round, int roundTick, int roundTicksRemaining, int ticksRemaining, int firstScore, int secondScore,
            int overtime, bool firstOnDefense, bool bombPlanted, int bombX, int bombY, int? winnerSide,
            LegacyFpsRoundResult lastRound, LegacyFpsPlayerFrame[] players, LegacyFpsMatchEvent[] events,
            string firstTactic, string secondTactic, LegacyFpsBombAction? bombAction,
            LegacyFpsPurchaseReceipt firstReceipt, LegacyFpsPurchaseReceipt secondReceipt)
        {
            this.firstReceipt = firstReceipt;
            this.secondReceipt = secondReceipt;
            BombAction = bombAction;
            Round = round;
            RoundTick = roundTick;
            RoundTicksRemaining = roundTicksRemaining;
            TicksRemaining = ticksRemaining;
            FirstScore = firstScore;
            SecondScore = secondScore;
            Overtime = overtime;
            FirstOnDefense = firstOnDefense;
            BombPlanted = bombPlanted;
            BombX = bombX;
            BombY = bombY;
            WinnerSide = winnerSide;
            LastRound = lastRound;
            Players = Array.AsReadOnly(players);
            Events = Array.AsReadOnly(events);
            FirstTactic = firstTactic;
            SecondTactic = secondTactic;
        }
    }
}
