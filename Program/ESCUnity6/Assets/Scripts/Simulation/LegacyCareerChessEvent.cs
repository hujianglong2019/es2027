using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Simulation
{
    public enum LegacyCareerChessEventKind { Duel, Gank, Teamfight }
    public enum LegacyCareerChessLane { Top, Middle, Bottom }

    [Flags]
    public enum LegacyCareerChessTile { Ground = 0, Obstacle = 1, Border = 2, Tower = 4 }

    // CfgChampionDistribution stores these indices. The preparation dropdown puts Strike and Disturb first.
    public enum LegacyCareerChessDuty { None, Front, Back, Strike, Disturb, Support }

    public sealed class LegacyCareerChessParticipant
    {
        public int MemberId { get; }
        public int HeroId { get; }
        public int Position { get; }
        public IReadOnlyList<int> DutyValues { get; }
        public LegacyCareerChessDuty Duty { get; }

        internal static LegacyCareerChessDuty FromMenu(int index) => index switch
        {
            0 => LegacyCareerChessDuty.Strike,
            1 => LegacyCareerChessDuty.Disturb,
            2 => LegacyCareerChessDuty.Front,
            3 => LegacyCareerChessDuty.Back,
            4 => LegacyCareerChessDuty.Support,
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };

        // The two existing champion readers emit None, Assassin, Fighter, Tank, Caster/Shooter, Support.
        // Reorder the base weights as well as the +100 for the assigned role. Never edit the shared table.
        internal static int[] AssignDuty(int[] menuWeights, int index, bool originalOrder)
        {
            int[] result = originalOrder
                ? new[] { 0, menuWeights[3], menuWeights[4], menuWeights[1], menuWeights[2], menuWeights[5] }
                : (int[])menuWeights.Clone();
            result[originalOrder ? (int)FromMenu(index) : index + 1] += 100;
            return result;
        }
        public int SkillStars { get; }
        public int Kills { get; }
        public float Consciousness { get; }
        public float Judgement { get; }
        public float ActionSpeed { get; }
        public int MoveRange { get; }
        public float Health { get; }
        public bool IsManual { get; }
        public LegacyCareerChessCombatStats Combat { get; }
        public uint TalentId { get; }
        public float Spirit { get; }
        public float SpiritLimit { get; }
        public float Stress { get; }
        public float StressLimit { get; }
        public float SpiritReserve { get; }

        // Position is the original top, jungle, mid, ADC, support order. Duty values include the assigned +100.
        public LegacyCareerChessParticipant(int memberId, int heroId, int position, IReadOnlyList<int> dutyValues,
            int skillStars, int kills, float consciousness, float judgement, float actionSpeed, int moveRange,
            float health, bool isManual, LegacyCareerChessCombatStats combat = null, uint talentId = 0,
            float spirit = 100, float spiritLimit = 100, float stress = 0, float stressLimit = 100, float spiritReserve = 0,
            LegacyCareerChessDuty duty = LegacyCareerChessDuty.None)
        {
            if ((uint)position >= 5 || dutyValues == null || dutyValues.Count != 6 || heroId <= 0
                || skillStars < 0 || kills < 0 || moveRange < 0
                || !Finite(consciousness) || !Finite(judgement) || !Finite(actionSpeed) || actionSpeed <= 0
                || !Finite(health) || health <= 0 || (combat != null && (combat.HeroId != heroId || skillStars > 5))
                || !Finite(spirit) || !Finite(spiritLimit) || spiritLimit <= 0 || !Finite(spiritReserve) || spiritReserve < 0
                || !Finite(stress) || !Finite(stressLimit) || stressLimit <= 0)
                throw new ArgumentException("A chess participant requires a living event actor and the original positions and stats.");

            MemberId = memberId;
            HeroId = heroId;
            Position = position;
            var duties = new int[dutyValues.Count];
            for (int index = 0; index < duties.Length; index++)
                duties[index] = dutyValues[index];
            DutyValues = Array.AsReadOnly(duties);
            int best = 0;
            for (int i = 1; i < duties.Length; i++)
                if (duties[i] >= duties[best])
                    best = i;
            Duty = duty == LegacyCareerChessDuty.None ? (LegacyCareerChessDuty)best : duty;
            SkillStars = skillStars;
            Kills = kills;
            Consciousness = consciousness;
            Judgement = judgement;
            ActionSpeed = actionSpeed;
            MoveRange = moveRange;
            Health = health;
            IsManual = isManual;
            Combat = combat;
            TalentId = talentId;
            SpiritLimit = spiritLimit;
            StressLimit = stressLimit;
            Spirit = Mathf.Clamp(spirit, 0, spiritLimit);
            Stress = Mathf.Clamp(stress, 0, stressLimit);
            SpiritReserve = spiritReserve;
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }

    public sealed class LegacyCareerChessEventInput
    {
        public const int RandomDefenderAttitude = -1;

        public LegacyCareerChessEventKind Kind { get; }
        public int AttackingSide { get; }
        public LegacyCareerChessLane Lane { get; }
        public int DefenderAttitude { get; }
        public bool DefenderHasTower { get; }
        public bool IsLateTeamfight { get; }
        public bool QuickPass { get; }
        internal bool TalentTechniques { get; }
        internal bool RoleAttributes { get; }
        internal bool PredictShields { get; }
        internal bool GuardPriorities { get; }
        internal bool OriginalAutoTargets { get; }
        internal bool OriginalWaitJudgement { get; }
        internal bool OriginalDamageAttributes { get; }
        public float BlueDefenseAttitude { get; }
        public float RedDefenseAttitude { get; }
        public IReadOnlyList<LegacyCareerChessParticipant> Blue { get; }
        public IReadOnlyList<LegacyCareerChessParticipant> Red { get; }

        public LegacyCareerChessEventInput(LegacyCareerChessEventKind kind, int attackingSide, int defenderAttitude,
            IReadOnlyList<LegacyCareerChessParticipant> blue, IReadOnlyList<LegacyCareerChessParticipant> red,
            LegacyCareerChessLane lane = LegacyCareerChessLane.Middle, bool defenderHasTower = false,
            bool isLateTeamfight = false, float blueDefenseAttitude = 0, float redDefenseAttitude = 0, bool quickPass = false,
            bool talentTechniques = true, bool roleAttributes = true, bool predictShields = true, bool guardPriorities = true,
            bool originalAutoTargets = true, bool originalWaitJudgement = true, bool originalDamageAttributes = true)
        {
            if ((uint)kind > (uint)LegacyCareerChessEventKind.Teamfight || (uint)attackingSide >= 2
                || defenderAttitude is < RandomDefenderAttitude or >= 3 || (uint)lane > (uint)LegacyCareerChessLane.Bottom
                || float.IsNaN(blueDefenseAttitude) || float.IsInfinity(blueDefenseAttitude)
                || float.IsNaN(redDefenseAttitude) || float.IsInfinity(redDefenseAttitude))
                throw new ArgumentException("Invalid original chess event.");
            Kind = kind;
            AttackingSide = attackingSide;
            Lane = lane;
            DefenderAttitude = defenderAttitude;
            DefenderHasTower = kind != LegacyCareerChessEventKind.Teamfight && defenderHasTower;
            IsLateTeamfight = kind == LegacyCareerChessEventKind.Teamfight && isLateTeamfight;
            BlueDefenseAttitude = blueDefenseAttitude;
            RedDefenseAttitude = redDefenseAttitude;
            Blue = CopyTeam(blue);
            Red = CopyTeam(red);
            if (quickPass && (isLateTeamfight || Blue.Any(actor => actor.IsManual) || Red.Any(actor => actor.IsManual)))
                throw new ArgumentException("Quick battles require automatic participants outside deep late game.");
            QuickPass = quickPass;
            TalentTechniques = talentTechniques;
            RoleAttributes = roleAttributes;
            PredictShields = predictShields;
            GuardPriorities = guardPriorities;
            OriginalAutoTargets = originalAutoTargets;
            OriginalWaitJudgement = originalWaitJudgement;
            OriginalDamageAttributes = originalDamageAttributes;
        }

        private static IReadOnlyList<LegacyCareerChessParticipant> CopyTeam(IReadOnlyList<LegacyCareerChessParticipant> team)
        {
            if (team == null || team.Count == 0 || team.Count > 5)
                throw new ArgumentException("An original chess event has one to five participants per side.", nameof(team));
            var positions = new HashSet<int>();
            var participants = new LegacyCareerChessParticipant[team.Count];
            for (int index = 0; index < participants.Length; index++)
            {
                LegacyCareerChessParticipant player = team[index];
                if (player == null || !positions.Add(player.Position))
                    throw new ArgumentException("Chess participants must occupy distinct lineup positions.", nameof(team));
                participants[index] = player;
            }
            return Array.AsReadOnly(participants);
        }
    }

    public sealed class LegacyCareerChessPiece
    {
        public LegacyCareerChessParticipant Participant { get; }
        public int Side { get; }
        public Vector2Int Location { get; }
        public float ActionValue { get; }
        public int MovesRemaining { get; }
        public int TurnsTaken { get; }
        public int SafeRounds { get; }
        public float Health { get; }
        public float MaximumHealth { get; }
        public bool IsAlive => Health > 0;
        public int HeroLevel { get; }
        public float Spirit { get; }
        public float SpiritLimit => Participant.SpiritLimit;
        public float Stress { get; }
        public float StressLimit => Participant.StressLimit;

        internal LegacyCareerChessPiece(LegacyCareerChessParticipant participant, int side, Vector2Int location,
            float actionValue, int movesRemaining, int turnsTaken, float health, float maximumHealth, int heroLevel,
            float spirit, float stress, int safeRounds)
        {
            Participant = participant;
            Side = side;
            Location = location;
            ActionValue = actionValue;
            MovesRemaining = movesRemaining;
            TurnsTaken = turnsTaken;
            SafeRounds = safeRounds;
            Health = health;
            MaximumHealth = maximumHealth;
            HeroLevel = heroLevel;
            Spirit = spirit;
            Stress = stress;
        }
    }

    public sealed class LegacyCareerChessFrame
    {
        public string Map { get; }
        public string Formation { get; }
        public int Width { get; }
        public int Height { get; }
        public LegacyCareerChessEventKind Kind { get; }
        public int AttackingSide { get; }
        public int Turn { get; }
        public int ActiveIndex { get; }
        public int? WinnerSide { get; }
        public LegacyCareerChessPiece ActivePiece => ActiveIndex >= 0 ? Pieces[ActiveIndex] : null;
        public IReadOnlyList<LegacyCareerChessPiece> Pieces { get; }
        public IReadOnlyList<LegacyCareerChessTile> Tiles { get; }

        internal LegacyCareerChessFrame(string map, string formation, int width, int height,
            LegacyCareerChessEventKind kind, int attackingSide, int turn, int activeIndex, LegacyCareerChessPiece[] pieces,
            IReadOnlyList<LegacyCareerChessTile> tiles, int? winnerSide)
        {
            Map = map;
            Formation = formation;
            Width = width;
            Height = height;
            Kind = kind;
            AttackingSide = attackingSide;
            Turn = turn;
            ActiveIndex = activeIndex;
            Pieces = Array.AsReadOnly(pieces);
            Tiles = tiles;
            WinnerSide = winnerSide;
        }
    }
}
