using System;
using System.Collections.Generic;

namespace ESportsClub.Simulation
{
    public sealed class LegacyFpsStarter
    {
        public int MemberId { get; }
        public string Nickname { get; }
        public IReadOnlyList<float> Abilities { get; }

        public LegacyFpsStarter(int memberId, string nickname, IReadOnlyList<float> abilities)
        {
            if (abilities == null || abilities.Count != 5)
                throw new ArgumentException("FPS starters require the five original game abilities.", nameof(abilities));

            MemberId = memberId;
            Nickname = nickname ?? "";
            var values = new float[abilities.Count];
            for (int index = 0; index < values.Length; index++)
            {
                float ability = abilities[index];
                if (float.IsNaN(ability) || float.IsInfinity(ability))
                    throw new ArgumentException("FPS abilities must be finite.", nameof(abilities));
                values[index] = ability;
            }
            Abilities = Array.AsReadOnly(values);
        }
    }

    public enum LegacyFpsRulesVersion { V1 = 1, V2 = 2, V3 = 3, V4 = 4 }

    public sealed class LegacyFpsMatchInput
    {
        public int Seed { get; }
        public LegacyFpsRulesVersion Rules { get; }
        public int MapId { get; }
        public bool FirstOnDefense { get; }
        public bool IncludesKnifeRound { get; }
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
            bool firstOnDefense = true, bool includesKnifeRound = false, LegacyFpsRulesVersion rules = LegacyFpsRulesVersion.V1)
        {
            if (!Supports(rules))
                throw new ArgumentOutOfRangeException(nameof(rules));
            Rules = rules;
            Seed = seed;
            MapId = LegacyFpsBattlefield.GetMapDefinition(mapId).MapId;
            FirstOnDefense = firstOnDefense;
            IncludesKnifeRound = includesKnifeRound;
            First = Copy(first);
            Second = Copy(second);
            FirstDefenseTacticId = firstDefenseTacticId;
            FirstOffenseTacticId = firstOffenseTacticId;
            SecondDefenseTacticId = secondDefenseTacticId;
            SecondOffenseTacticId = secondOffenseTacticId;
            TacticRatings = LegacyFpsTacticRating.Copy(tacticRatings);
        }

        internal static bool Supports(LegacyFpsRulesVersion rules) =>
            rules is LegacyFpsRulesVersion.V1 or LegacyFpsRulesVersion.V2 or LegacyFpsRulesVersion.V3 or LegacyFpsRulesVersion.V4;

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
    public enum LegacyFpsMatchEventKind { Shot, Kill, BombPlanted, BombDefused, BombExploded, TacticApplied, UtilityLanded, WeaponPurchased, BombPlantStarted, BombDefuseStarted }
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
        public int Health { get; }
        public int Money { get; }
        public int Kills { get; }
        public int Deaths { get; }
        public int Assists { get; }
        public string PrimaryWeapon { get; }
        public string SecondaryWeapon { get; }
        public int Armor { get; }
        public bool HasHelmet { get; }
        public bool HasDefuseKit { get; }
        public int RoundSpend { get; }
        public int TotalSpend { get; }
        public int EquipmentValue { get; }
        public int Flashbangs { get; }
        public bool HasGrenade { get; }
        public bool HasSmoke { get; }
        public int Shots { get; }
        public int Hits { get; }
        public int Headshots { get; }
        public int HeadshotKills { get; }
        public float Damage { get; }
        public float Rating { get; }
        public bool IsAlive => Health > 0;

        internal LegacyFpsPlayerFrame(int side, int slot, LegacyFpsStarter starter, int x, int y, int health,
            int money, int kills, int deaths, int assists, string primaryWeapon, string secondaryWeapon,
            int armor, bool hasHelmet, bool hasDefuseKit, int roundSpend, int totalSpend, int equipmentValue, int shots, int hits,
            int headshots, int headshotKills, float damage, float rating, int flashbangs, bool hasGrenade, bool hasSmoke)
        {
            Side = side;
            Slot = slot;
            MemberId = starter.MemberId;
            Nickname = starter.Nickname;
            X = x;
            Y = y;
            Health = health;
            Money = money;
            Kills = kills;
            Deaths = deaths;
            Assists = assists;
            PrimaryWeapon = primaryWeapon;
            SecondaryWeapon = secondaryWeapon;
            Armor = armor;
            HasHelmet = hasHelmet;
            HasDefuseKit = hasDefuseKit;
            RoundSpend = roundSpend;
            TotalSpend = totalSpend;
            EquipmentValue = equipmentValue;
            Flashbangs = flashbangs;
            HasGrenade = hasGrenade;
            HasSmoke = hasSmoke;
            Shots = shots;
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
        public LegacyFpsUtility? Utility { get; }

        internal LegacyFpsMatchEvent(LegacyFpsMatchEventKind kind, int side, int slot, int x, int y,
            int targetSide = -1, int targetSlot = -1, LegacyFpsTacticCommand plan = null, string weaponName = null,
            int targetX = -1, int targetY = -1, bool hitTarget = false, LegacyFpsUtility? utility = null)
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
            Utility = utility;
        }
    }

    public sealed class LegacyFpsRoundResult
    {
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
            float? firstTacticPower, float? secondTacticPower)
        {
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

        internal LegacyFpsMatchFrame(int round, int roundTick, int ticksRemaining, int firstScore, int secondScore,
            int overtime, bool firstOnDefense, bool bombPlanted, int bombX, int bombY, int? winnerSide,
            LegacyFpsRoundResult lastRound, LegacyFpsPlayerFrame[] players, LegacyFpsMatchEvent[] events,
            string firstTactic, string secondTactic, LegacyFpsBombAction? bombAction)
        {
            BombAction = bombAction;
            Round = round;
            RoundTick = roundTick;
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
