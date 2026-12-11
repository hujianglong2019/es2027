using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using XLua;
using static ESportsClub.Club.LegacyOpeningConfig;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningMobaTactics
    {
        public enum Instruction { JungleGank, MidGank, TopAttitude, MidAttitude, BotAttitude, DefenceAttitude }
        public enum BanPickMode { Hand, FullAuto, CustomAuto }

        private const int BanSlots = 6, PickSlots = 9;
        internal const int StarterCount = 5;
        internal const int OpeningInstructionCount = 5;
        internal const int InstructionCount = OpeningInstructionCount + 1;

        internal readonly struct LanePlan
        {
            private const int LaneCount = 3;
            private const int MaskLimit = 1 << (LaneCount * StarterCount);
            internal bool Enabled { get; }
            internal int Mask { get; }

            internal LanePlan(bool enabled, int mask)
            {
                if ((uint)mask >= MaskLimit)
                    throw new ArgumentOutOfRangeException(nameof(mask));
                (Enabled, Mask) = (enabled, mask);
            }

            internal int GetAssignment(int position)
            {
                for (int lane = 0; lane < LaneCount; lane++)
                    if ((Mask & LaneBit(lane, position)) != 0)
                        return lane;
                return -1;
            }

            internal LanePlan WithAssignment(int position, int lane)
            {
                int mask = Mask;
                for (int candidate = 0; candidate < LaneCount; candidate++)
                    mask &= ~LaneBit(candidate, position);
                if (lane >= 0)
                    mask |= LaneBit(lane, position);
                return new LanePlan(Enabled, mask);
            }

            // EMTeamData.CustomLane stores three lane rows of five positions in one integer.
            private static int LaneBit(int lane, int position) => 1 << (lane * StarterCount + position);
        }

        internal sealed class Template
        {
            public readonly int[] Instructions, Mentalities, Bans;
            public readonly int[][] Picks;

            public Template(LuaTable row, string context, LegacyStarterDevelopmentRules.Catalog champions)
            {
                Instructions = Integers(row, "teamInstruction", context);
                Mentalities = Integers(row, "memberInstruction", context);
                Bans = Integers(row, "banList", context);
                Picks = new[] { "topPickList", "jugPickList", "midPickList", "adcPickList", "supPickList" }
                    .Select(key => Integers(row, key, context)).ToArray();

                if (Instructions.Length != OpeningInstructionCount || Mentalities.Length == 0 || Bans.Length != BanSlots ||
                    Picks.Any(rowPicks => rowPicks.Length != PickSlots) ||
                    Bans.Concat(Picks.SelectMany(rowPicks => rowPicks)).Any(id => id != 0 && !champions.ContainsChampion(id)))
                    throw new InvalidDataException($"{context} has invalid MOBA tactics or hero preferences.");

                // TeamRandomTemplate.SetTacticMoba never lets mid gank its own lane.
                if (Instructions[1] == 0)
                    Instructions[1] = 1;
                for (int i = 0; i < Instructions.Length; i++)
                {
                    var (min, max) = InstructionRange((Instruction)i);
                    if (Instructions[i] < min || Instructions[i] > max)
                        throw new InvalidDataException($"{context}.teamInstruction[{i + 1}] is out of range.");
                }
            }
        }

        private readonly LegacyStarterDevelopmentRules.Catalog champions;
        private readonly int[] instructions, mentalities, bans;
        private readonly int[][] picks;
        internal LanePlan CustomLanes { get; set; }

        internal LegacyOpeningMobaTactics(Template template, int rosterSize, LegacyStarterDevelopmentRules.Catalog champions)
        {
            this.champions = champions;
            instructions = new int[InstructionCount];
            Array.Copy(template.Instructions, instructions, OpeningInstructionCount);
            mentalities = Enumerable.Range(0, rosterSize)
                .Select(index => template.Mentalities[Math.Min(index, template.Mentalities.Length - 1)]).ToArray();
            bans = (int[])template.Bans.Clone();
            picks = Enumerable.Range(0, rosterSize)
                .Select(index => index < StarterCount ? (int[])template.Picks[index].Clone() : new int[PickSlots]).ToArray();
            BanPreferences = Array.AsReadOnly(bans);
        }

        public IReadOnlyList<int> BanPreferences { get; }
        public int GetInstruction(Instruction instruction)
        {
            InstructionRange(instruction);
            return instructions[(int)instruction];
        }

        public int GetInstructionOption(Instruction instruction) =>
            GetInstruction(instruction) - InstructionRange(instruction).Min;

        public void SetInstructionOption(Instruction instruction, int option)
        {
            var (min, max) = InstructionRange(instruction);
            if (option < 0 || option > max - min)
                throw new ArgumentOutOfRangeException(nameof(option));
            instructions[(int)instruction] = option + min;
        }

        public int GetMentality(int position) => mentalities[CheckPosition(position)];
        public IReadOnlyList<int> GetPickPreferences(int position) => Array.AsReadOnly(picks[CheckPosition(position)]);

        internal void ClearRetiredPreference(int position) => Array.Clear(picks[CheckPosition(position)], 0, PickSlots);

        internal void RestorePickPreferences(int position, int[] order)
        {
            if (order?.Length != PickSlots || order.Any(hero => hero != 0 && !champions.ContainsChampion(hero)))
                throw new ArgumentException("The saved pick order is invalid.", nameof(order));
            Array.Copy(order, picks[CheckPosition(position)], PickSlots);
        }

        public List<int> CreateBanDraft()
        {
            var draft = new List<int>(BanSlots);
            foreach (int hero in bans)
                if (hero == 0 || !draft.Contains(hero))
                    draft.Add(hero);
            return draft;
        }

        public void ApplyBanDraft(IReadOnlyList<int> draft)
        {
            if (draft == null)
                throw new ArgumentNullException(nameof(draft));
            if (draft.Count > BanSlots)
                throw new ArgumentException("Only six ban preferences are supported.", nameof(draft));
            var replacement = new int[BanSlots];
            for (int i = 0; i < draft.Count; i++)
            {
                if (draft[i] != 0 && !champions.ContainsChampion(draft[i]))
                    throw new ArgumentException($"Unknown hero {draft[i]} in the ban order.", nameof(draft));
                replacement[i] = draft[i];
            }
            Array.Copy(replacement, bans, BanSlots);
        }

        public void ReplacePick(int position, int slot, int hero)
        {
            var order = picks[CheckPosition(position)];
            if (slot < 0 || slot >= PickSlots)
                throw new ArgumentOutOfRangeException(nameof(slot));
            RequireChampion(hero);
            order[slot] = hero;
        }

        public void AddPick(int position, int hero)
        {
            var order = picks[CheckPosition(position)];
            RequireChampion(hero);
            int free = Array.IndexOf(order, 0);
            if (free >= 0 && Array.IndexOf(order, hero) < 0)
                order[free] = hero;
        }

        public void RemovePick(int position, int slot)
        {
            var order = picks[CheckPosition(position)];
            if (slot < 0 || slot >= PickSlots)
                throw new ArgumentOutOfRangeException(nameof(slot));
            int write = slot;
            for (int read = slot + 1; read < order.Length; read++)
                if (order[read] != 0)
                    order[write++] = order[read];
            Array.Clear(order, write, order.Length - write);
        }

        internal void ExchangeMembers(int first, int second)
        {
            (picks[first], picks[second]) = (picks[second], picks[first]);
            (mentalities[first], mentalities[second]) = (mentalities[second], mentalities[first]);
        }

        private int CheckPosition(int position) => position >= 0 && position < picks.Length
            ? position : throw new ArgumentOutOfRangeException(nameof(position));

        private void RequireChampion(int hero)
        {
            if (!champions.ContainsChampion(hero))
                throw new ArgumentOutOfRangeException(nameof(hero), hero, "Unknown MOBA hero.");
        }

        internal static int PositionIndex(string position) => position switch
        {
            "Top" => 0, "Jungle" => 1, "Mid" => 2, "Adc" => 3, "Support" => 4,
            _ => throw new ArgumentOutOfRangeException(nameof(position), position, "Unknown opening MOBA position.")
        };

        internal static (int Min, int Max) InstructionRange(Instruction instruction) => instruction switch
        {
            Instruction.JungleGank => (0, 4),
            Instruction.MidGank => (1, 4),
            Instruction.TopAttitude or Instruction.MidAttitude or Instruction.BotAttitude or Instruction.DefenceAttitude => (0, 2),
            _ => throw new ArgumentOutOfRangeException(nameof(instruction))
        };
    }
}
