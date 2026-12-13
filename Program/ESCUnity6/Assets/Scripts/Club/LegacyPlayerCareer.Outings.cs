using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        private const string OutingPrefix = "calendar:outing:";
        private const string OutingReturn = "calendar:noon:free";
        private static readonly string[] TraitNames = { "德行", "智力", "体质", "审美", "劳动" };
        private static readonly string[] BattleAbilityNames = { "个人能力", "团战", "补刀", "意识", "判断" };
        private static readonly int[] TraitLevels = { 30, 90, 180 };
        private const int TraitLimit = 300;

        internal enum OutingEffect { None, Cash, Trait, BattleAbility, Fans, OpenPhone, ClosePhone, Blackout, Light, AdvanceTime, TeamStress, PersonalStress }
        internal enum OutingRequirement { None, Money, FanCount, TraitProgress, GameAbility, RollAtMost }

        [Serializable]
        internal sealed class OutingNode : StoryNode
        {
            public OutingEffect operation;
            public OutingRequirement requirement;
            public int amount, attribute, rollMin, rollMax;
            public bool showReceipt, randomAmount;
            public string notice;
            internal int Site { get; set; }
            internal bool IsRandom { get; set; }
            internal bool Evening { get; set; }
        }

        [Serializable]
        private sealed class OutingGraph
        {
            public string entry;
            public OutingNode[] nodes;
        }

        [Serializable]
        private sealed class OutingSite
        {
            public int site;
            public int[] weekdays, weekdayRolls, eveningWeekdays;
            public OutingGraph[] graphs;
            public OutingGraph evening;
        }

        [Serializable]
        private sealed class OutingConfig
        {
            public OutingSite[] outings;
        }

        [Serializable]
        internal struct OutingReceipt
        {
            public int day, ladderBefore;
            public string node;
            public float amount;
        }

        private static readonly Lazy<Dictionary<int, OutingSite>> OutingSites = new(() =>
            JsonUtility.FromJson<OutingConfig>(Resources.Load<TextAsset>("PlayerCareer/FreeTime/outings").text)
                .outings.ToDictionary(site => site.site));
        private static readonly Lazy<Dictionary<string, OutingNode>> OutingNodesById = new(() =>
        {
            var nodes = new Dictionary<string, OutingNode>();
            foreach (var site in OutingSites.Value.Values)
            {
                for (int index = 0; index < site.graphs.Length; index++)
                    AddGraph(site.graphs[index], site.site, index != 0, false);
                if (site.evening?.nodes is { Length: > 0 })
                    AddGraph(site.evening, site.site, false, true);
            }
            return nodes;

            void AddGraph(OutingGraph graph, int site, bool random, bool evening)
            {
                foreach (var node in graph.nodes)
                {
                    node.action = "FreeTimeOuting";
                    node.Site = site;
                    node.IsRandom = random;
                    node.Evening = evening;
                    nodes.Add(node.id, node);
                }
            }
        });

        private static IEnumerable<StoryNode> OutingStory => OutingNodesById.Value.Values;
        internal bool InOuting => IsOuting(current.node);
        internal bool InEveningOuting => InOuting && OutingNodesById.Value[current.node].Evening;
        internal bool OutingBlackout => current.calendar.outingBlackout;
        internal bool OutingPhone => current.calendar.outingPhone;
        internal string OutingPost => Receipts(current).Reverse().Select(receipt => OutingNodesById.Value[receipt.node].notice)
            .FirstOrDefault(notice => !string.IsNullOrEmpty(notice));

        internal bool CanStartOuting(int site, bool random)
        {
            if (!OutingSites.Value.TryGetValue(site, out var options))
                return false;
            return IsNoonFreeTime ? options.graphs is { Length: > 0 } && AvailableOn(options, random, false, Date) :
                CanVisitEveningOutings && !random && options.evening?.nodes is { Length: > 0 } && AvailableOn(options, false, true, Date);
        }

        internal bool TryStartOuting(int site, bool random)
        {
            if (!CanStartOuting(site, random))
                return false;
            var options = OutingSites.Value[site];
            var beforeRoll = UnityEngine.Random.state;
            var graph = IsNoonFreeTime
                ? options.graphs[random ? options.weekdayRolls[UnityEngine.Random.Range(0, options.weekdayRolls.Length)] : 0]
                : options.evening;
            return ContinueOuting(graph.entry, beforeRoll);
        }

        private bool AdvanceOuting(OutingNode node, int choice)
        {
            if (node.requirement == OutingRequirement.Money)
                return choice == 0 && ContinueOuting(OutingBranch(current, node));
            int count = node.choices is { Length: > 0 } ? node.choices.Length : 1;
            return (uint)choice < count && ContinueOuting(choice < node.next.Length ? node.next[choice] : "");
        }

        private bool ContinueOuting(string destination, UnityEngine.Random.State? beforeRoll = null)
        {
            var random = beforeRoll ?? UnityEngine.Random.state;
            try { ResolveOuting(destination); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                UnityEngine.Random.state = random;
                throw;
            }
            return true;
        }

        private void ResolveOuting(string destination)
        {
            var next = current;
            bool evening = InOuting ? InEveningOuting : !IsNoonFreeTime;
            if (!InOuting)
                next.calendar.outingFromFriendly = current.node == FriendlyCloseNode;
            for (int steps = 0; !string.IsNullOrEmpty(destination); steps++)
            {
                if (steps >= OutingNodesById.Value.Count)
                    throw new InvalidOperationException("An original free-time dialogue contains a sequence with no visible stop.");
                var node = OutingNodesById.Value[destination];
                if (node.requirement != OutingRequirement.None)
                {
                    string branch = OutingBranch(next, node);
                    if (node.requirement == OutingRequirement.Money && !MeetsOutingRequirement(next, node))
                        break;
                    destination = branch;
                    continue;
                }
                switch (node.operation)
                {
                    case OutingEffect.None:
                        Commit(next, destination);
                        return;
                    case OutingEffect.AdvanceTime:
                        EndOuting(ref next);
                        if (evening)
                            AdvanceCalendarDay(next);
                        else
                            Commit(next, "calendar:evening:transition");
                        return;
                    case OutingEffect.Blackout: next.calendar.outingBlackout = true; break;
                    case OutingEffect.Light: next.calendar.outingBlackout = false; break;
                    case OutingEffect.OpenPhone: next.calendar.outingPhone = true; break;
                    case OutingEffect.ClosePhone: next.calendar.outingPhone = false; break;
                    default:
                        ApplyOutingEffect(ref next, node);
                        if (node.showReceipt)
                        {
                            Commit(next, destination);
                            return;
                        }
                        break;
                }
                destination = node.next.FirstOrDefault();
            }
            if (string.IsNullOrEmpty(destination))
            {
                string returnTo = evening ? EveningOutingReturn(next) : OutingReturn;
                EndOuting(ref next);
                Commit(next, returnTo);
            }
            else
                Commit(next, destination);
        }

        private static string EveningOutingReturn(Checkpoint save) =>
            save.calendar.outingFromFriendly ? FriendlyCloseNode : "evening3:free";

        private static void EndOuting(ref Checkpoint next) =>
            (next.calendar.outingBlackout, next.calendar.outingPhone, next.calendar.outingFromFriendly) = (false, false, false);

        private static string OutingBranch(Checkpoint save, OutingNode node)
        {
            int branch = MeetsOutingRequirement(save, node) ? 0 : 1;
            return branch < node.next.Length ? node.next[branch] : "";
        }

        private static bool MeetsOutingRequirement(Checkpoint save, OutingNode node) => node.requirement switch
        {
            OutingRequirement.Money => MoneyFor(save) >= node.amount,
            OutingRequirement.FanCount => TotalCareerFans(save) >= node.amount,
            OutingRequirement.TraitProgress => TraitProgress(save, node.attribute) >= node.amount,
            OutingRequirement.GameAbility => CareerBattleAbilityFor(save, node.attribute) >= node.amount,
            OutingRequirement.RollAtMost => UnityEngine.Random.Range(node.rollMin, node.rollMax + 1) <= node.amount,
            _ => true
        };

        private static void ApplyOutingEffect(ref Checkpoint save, OutingNode node)
        {
            float amount = node.amount;
            switch (node.operation)
            {
                case OutingEffect.Trait:
                    int value = TraitValue(save, node.attribute);
                    amount = Mathf.Clamp(value + node.amount, 0, TraitLimit) - value;
                    break;
                case OutingEffect.BattleAbility:
                    amount = Mathf.Max(-CareerBattleAbilityFor(save, node.attribute), amount);
                    break;
                case OutingEffect.Fans:
                    if (node.randomAmount)
                        amount = (int)(amount * UnityEngine.Random.Range(.91f, 1.09f));
                    amount = Mathf.Max(-TotalCareerFans(save), amount);
                    break;
            }
            save.calendar.outingReceipts = Receipts(save).Append(new OutingReceipt
            {
                day = save.calendar.dayOffset, node = node.id, amount = amount,
                ladderBefore = IsStressEffect(node.operation) ? save.ladder.history?.Length ?? 0 : 0
            }).ToArray();
        }

        private static bool AvailableOn(OutingSite site, bool random, bool evening, DateTime date) => evening
            ? site.eveningWeekdays is not { Length: > 0 } || site.eveningWeekdays.Contains((int)date.DayOfWeek)
            : !random || site.weekdays.Contains((int)date.DayOfWeek);

        private static bool IsOuting(string node) => node?.StartsWith(OutingPrefix, StringComparison.Ordinal) == true;
        private static OutingReceipt[] Receipts(Checkpoint save) => save.calendar.outingReceipts ?? Array.Empty<OutingReceipt>();

        private static float OutingTotal(Checkpoint save, OutingEffect kind, int attribute = 0, int lastDay = int.MaxValue) =>
            Receipts(save).Where(receipt => receipt.day <= lastDay && OutingNodesById.Value[receipt.node].operation == kind &&
                OutingNodesById.Value[receipt.node].attribute == attribute).Sum(receipt => receipt.amount);

        internal int OutingTrait(int attribute) => TraitValue(current, attribute);
        private static int OutingFans(Checkpoint save, int lastDay = int.MaxValue) =>
            (int)OutingTotal(save, OutingEffect.Fans, lastDay: lastDay);
        private static IEnumerable<OutingReceipt> TeamStressChanges(Checkpoint save) =>
            Receipts(save).Where(receipt => OutingNodesById.Value[receipt.node].operation == OutingEffect.TeamStress);
        private static IEnumerable<OutingReceipt> PlayerOutingStressChanges(Checkpoint save) =>
            Receipts(save).Where(receipt => IsStressEffect(OutingNodesById.Value[receipt.node].operation));
        private static bool IsStressEffect(OutingEffect effect) => effect is OutingEffect.TeamStress or OutingEffect.PersonalStress;
        private static int TraitValue(Checkpoint save, int attribute) =>
            (int)OutingTotal(save, OutingEffect.Trait, attribute) - TrainingShopTraits(save, attribute);
        private static int TraitProgress(Checkpoint save, int attribute)
        {
            int amount = TraitValue(save, attribute);
            return amount - TraitLevels.LastOrDefault(threshold => amount >= threshold);
        }

        internal string OutingCopy(OutingNode node)
        {
            if (node.requirement == OutingRequirement.Money)
                return "现金不足";
            if (node.showReceipt)
            {
                float amount = Receipts(current).Last(receipt => receipt.node == node.id).amount;
                string description = node.operation switch
                {
                    OutingEffect.Cash => "资金", OutingEffect.Trait => TraitNames[node.attribute],
                    OutingEffect.TeamStress => "全队压力最多",
                    OutingEffect.PersonalStress => "压力",
                    OutingEffect.BattleAbility => BattleAbilityNames[node.attribute], _ => "粉丝"
                };
                return node.operation == OutingEffect.Cash ? $"{description} {amount:+0;-0;0}G" : $"{description} {amount:+0.#;-0.#;0}";
            }
            return OutingCopy(node.text);
        }

        internal string OutingCopy(string copy)
        {
            copy = Substitute(copy).Replace("{moneyunit}", "G");
            for (int index = 0; index < TraitNames.Length; index++)
                copy = copy.Replace($"{{ability:{index}}}", TraitNames[index]);
            return copy;
        }

        private static bool ValidateOutingProgress(ref Checkpoint save)
        {
            int day = save.calendar.dayOffset;
            if ((IsOuting(save.node) || Receipts(save).Length != 0) && (day < 1 || day > FinalDay))
                return false;
            int lastDay = 0, lastDinner = 0;
            foreach (var receipt in Receipts(save))
            {
                if (receipt.day < lastDay || receipt.day < 1 || receipt.day > save.calendar.dayOffset || IsOfficialDay(receipt.day) ||
                    string.IsNullOrEmpty(receipt.node) || !OutingNodesById.Value.TryGetValue(receipt.node, out var effect) ||
                    !AvailableOn(OutingSites.Value[effect.Site], effect.IsRandom, effect.Evening, Original.Starts.AddDays(2 + receipt.day)) ||
                    !ValidOutingReceipt(save, receipt, effect))
                    return false;
                if (IsStressEffect(effect.operation))
                {
                    if (lastDinner == receipt.day)
                        return false;
                    lastDinner = receipt.day;
                }
                lastDay = receipt.day;
            }
            if (!IsOuting(save.node))
                return !save.calendar.outingBlackout && !save.calendar.outingPhone && !save.calendar.outingFromFriendly;
            if (save.calendar.dayOffset < 1 || !OutingNodesById.Value.TryGetValue(save.node, out var node) ||
                !AvailableOn(OutingSites.Value[node.Site], node.IsRandom, node.Evening, CareerDateFor(save)) ||
                node.operation != OutingEffect.None && !node.showReceipt ||
                !node.Evening && save.calendar.outingFromFriendly ||
                node.requirement != OutingRequirement.None &&
                (node.requirement != OutingRequirement.Money || MeetsOutingRequirement(save, node)))
                return false;
            if (node.showReceipt && !Receipts(save).Any(receipt => receipt.day == day && receipt.node == node.id))
                return false;
            save.node = node.Evening ? EveningOutingReturn(save) : OutingReturn;
            return true;
        }

        private static bool ValidOutingReceipt(Checkpoint save, OutingReceipt receipt, OutingNode node)
        {
            if (IsStressEffect(node.operation))
                return receipt.amount == node.amount && receipt.ladderBefore >= 0 &&
                    receipt.ladderBefore <= (save.ladder.history?.Length ?? 0);
            if (receipt.ladderBefore != 0)
                return false;
            if (node.operation == OutingEffect.Cash)
                return receipt.amount == node.amount;
            if (node.operation is not (OutingEffect.Trait or OutingEffect.BattleAbility or OutingEffect.Fans))
                return false;
            float maximum = node.randomAmount ? (int)(node.amount * 1.09f) : node.amount;
            float minimum = node.randomAmount ? (int)(node.amount * .91f) : node.amount;
            return receipt.amount >= Math.Min(0, Math.Min(minimum, maximum)) && receipt.amount <= Math.Max(0, Math.Max(minimum, maximum));
        }
    }
}
