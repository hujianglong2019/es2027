using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ESportsClub.Configuration;
using UnityEngine;
using XLua;
using static ESportsClub.Club.LegacyOpeningConfig;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningEndorsements
    {
        internal enum Input { CostMoney, CostFans, CostEndurance, CostLowEmotion, CostMoral }

        internal sealed class Product
        {
            internal readonly int Id, Level, Type, Icon, Credit, MinFans, Cost, Days, Periods, Revenue;
            internal readonly string Name;
            internal readonly Input CostType;
            internal bool RequiresPlayer => Type == 1;

            internal Product(int id, LuaTable row, LuaTable claims)
            {
                const string context = "CfgPeripheralProduct";
                Id = id;
                Level = Integer(row, "level", context);
                Type = Integer(row, "type", context);
                Icon = Integer(row, "productType", context);
                Cost = Integer(row, "costValue", context);
                Credit = Integer(row, "costCredit", context);
                int claim = Integer(row, "claimID", context);
                if (claim != 0)
                {
                    using var requirement = Table(claims, claim, "CfgTeamMemberClaim");
                    MinFans = Integers(requirement, "param", "CfgTeamMemberClaim")[0];
                }
                Days = Integer(row, "paybackDay", context);
                Periods = Integer(row, "paybackTimes", context);
                Revenue = Integer(row, "backMoney", context);
                Name = row.Get<string>("chinese");
                CostType = Enum.Parse<Input>(row.Get<string>("costType"));
            }

            internal DateTime Due(DateTime start, int installment) =>
                start.AddDays(installment == Periods ? Days : Days / Periods * installment);
            internal long Installment => Revenue / Periods;
        }

        private sealed class Rules
        {
            internal readonly Dictionary<int, Product> Products;
            internal readonly int[] SlotLevels;

            internal Rules()
            {
                using var lua = new LuaEnv();
                using var products = LuaConfigLoader.LoadTable(lua,
                    Resources.Load<TextAsset>("Configuration/LegacyOpening/CfgPeripheralProduct.lua"), "CfgPeripheralProduct");
                using var claims = LuaConfigLoader.LoadTable(lua,
                    Resources.Load<TextAsset>("Configuration/LegacyOpening/CfgTeamMemberClaim.lua"), "CfgTeamMemberClaim");
                Products = products.GetKeys<int>().OrderBy(id => id).ToDictionary(id => id, id =>
                {
                    using var row = Table(products, id, "CfgPeripheralProduct");
                    return new Product(id, row, claims);
                });
                using var facility = LuaConfigLoader.LoadTable(lua,
                    Resources.Load<TextAsset>("Configuration/LegacyOpening/CfgFacility.lua"), "CfgPeripheralProducts");
                var slots = new List<int>();
                foreach (int level in facility.GetKeys<int>().OrderBy(level => level))
                {
                    using var row = Table(facility, level, "CfgPeripheralProducts");
                    int capacity = Integer(row, "value", "CfgPeripheralProducts");
                    while (slots.Count < capacity)
                        slots.Add(level);
                }
                SlotLevels = slots.ToArray();
            }
        }

        [Serializable]
        internal struct Unlock
        {
            public int product;
            public long ticks;
        }

        [Serializable]
        internal sealed class Plan
        {
            public int slot, product, member;
            public string nickname;
            public long ticks, ended;
            internal Product Product => Original.Value.Products[product];
            internal DateTime Start => new(ticks);
            internal DateTime End => Start.AddDays(Product.Days);
            internal bool Active => ended == 0;
        }

        [Serializable]
        internal struct ReceiptLine
        {
            public int plan, installment;
        }

        [Serializable]
        internal sealed class Receipt
        {
            public long ticks, paid;
            public bool read;
            public ReceiptLine[] lines;
            internal DateTime Day => new(ticks);
            internal bool Pending => paid == 0;
        }

        [Serializable]
        internal sealed class Saved
        {
            public Unlock[] unlocked;
            public Plan[] plans;
            public Receipt[] receipts;
        }

        private static readonly Lazy<Rules> Original = new(() => new Rules());
        private readonly LegacyOpeningLeague league;
        private readonly Dictionary<int, long> unlocked = new();
        private readonly List<Plan> plans = new();
        private readonly List<Receipt> receipts = new();

        internal LegacyOpeningEndorsements(LegacyOpeningLeague league) => this.league = league;
        internal static IEnumerable<Product> Products => Original.Value.Products.Values;
        internal static IReadOnlyList<int> SlotLevels => Original.Value.SlotLevels;
        internal const string Subject = "产品投资和代言报告";
        internal int SpentCredit => unlocked.Keys.Sum(id => Original.Value.Products[id].Credit);
        internal bool HasPending => receipts.Any(receipt => receipt.Pending);
        internal int UnreadCount => receipts.Count(receipt => !receipt.read);
        internal bool IsUnlocked(Product product) => unlocked.ContainsKey(product.Id);
        internal IEnumerable<Product> ReadyProducts =>
            Products.Where(product => IsUnlocked(product) && !plans.Any(plan => plan.Active && plan.product == product.Id));
        internal IEnumerable<Receipt> Visible(DateTime day) => receipts.Where(receipt => receipt.Day <= day.Date);
        internal Plan PlanFor(ReceiptLine line) => plans[line.plan];
        internal Plan ActiveIn(int slot) => plans.FirstOrDefault(plan => plan.Active && plan.slot == slot);

        internal int Fans(Member member, DateTime day) => (int)Math.Clamp(
            member.Draft.Fans + league.MatchMail.FanDelta(member.Id, day) - plans
                .Where(plan => plan.member == member.Id && plan.Start <= day.Date && plan.Product.CostType == Input.CostFans)
                .Sum(plan => (long)plan.Product.Cost), 0, int.MaxValue);

        internal bool CanUnlock(Product product) => !IsUnlocked(product) &&
            league.Stage == LegacyOpeningLeague.OpeningStage.Confirmed && league.Communication.AvailableCredit >= product.Credit;

        internal bool TryUnlock(Product product, DateTime day)
        {
            if (day.Date < league.OpeningDate || !CanUnlock(product))
                return false;
            return unlocked.TryAdd(product.Id, day.Date.Ticks);
        }

        internal string StartBlock(int slot, Product product, int memberId, DateTime day)
        {
            if (product == null || day.Date < league.OpeningDate || !ReadyProducts.Contains(product) ||
                league.Stage != LegacyOpeningLeague.OpeningStage.Confirmed || !UnlockedSlot(slot, day) || ActiveIn(slot) != null)
                return "无可用的商业方案";
            var member = league.AllPlayerMembers.FirstOrDefault(item => item.Id == memberId);
            if (product.RequiresPlayer)
            {
                if (member == null)
                    return "选择代言人";
                if (Fans(member, day) < product.MinFans)
                    return $"选手粉丝数大于{product.MinFans}";
            }
            return product.CostType switch
            {
                Input.CostMoney when !league.CanAffordCash(product.Cost) => "俱乐部资金不足",
                Input.CostFans when Fans(member, day) < product.Cost => "选手粉丝数量不足",
                Input.CostEndurance when member.Draft.Endurance < product.Cost => "选手耐力不足",
                _ => ""
            };
        }

        internal bool TryStart(int slot, Product product, int memberId, DateTime day)
        {
            if (StartBlock(slot, product, memberId, day).Length != 0)
                return false;
            var member = product.RequiresPlayer ? league.AllPlayerMembers.Single(item => item.Id == memberId) : null;
            var plan = new Plan
            {
                slot = slot, product = product.Id, member = member?.Id ?? 0, ticks = day.Date.Ticks,
                nickname = member?.Draft.PlayerIdentity.Nickname
            };
            switch (product.CostType)
            {
                case Input.CostMoney:
                    Charge(plan);
                    break;
                case Input.CostEndurance:
                    league.ReplaceTrainingMember(member, member.Experience, member.Draft.Abilities, member.Draft.Endurance - product.Cost);
                    break;
                case Input.CostLowEmotion:
                case Input.CostMoral:
                    league.TeamRelations.ApplyEndorsementCost(member.Id, product.CostType, product.Cost, plan.Start);
                    break;
            }
            plans.Add(plan);
            return true;
        }

        internal void EndForPlayer(int member, DateTime day)
        {
            foreach (var plan in plans.Where(item => item.Active && item.member == member))
                plan.ended = Math.Min(plan.End.Ticks, day.Date.Ticks);
        }

        internal void Advance(DateTime day)
        {
            var ready = new List<ReceiptLine>();
            for (int index = 0; index < plans.Count; index++)
            {
                var plan = plans[index];
                if (!plan.Active)
                    continue;
                if (plan.member != 0 && !league.AllPlayerMembers.Any(member => member.Id == plan.member))
                {
                    plan.ended = Math.Min(plan.End.Ticks, day.Date.Ticks);
                    continue;
                }
                var product = plan.Product;
                for (int n = 1; n <= product.Periods; n++)
                    if (day.Date == product.Due(plan.Start, n))
                        ready.Add(new ReceiptLine { plan = index, installment = n });
                if (day.Date >= plan.End)
                    plan.ended = plan.End.Ticks;
            }
            if (ready.Count == 0 || !league.Settings.IsEmailEnabled(Email.ClubEndorsementResult))
                return;
            if (receipts.LastOrDefault() is { } existing && existing.Day == day.Date)
                return;
            receipts.Add(new Receipt { ticks = day.Date.Ticks, lines = ready.ToArray() });
        }

        internal bool TryClaim(Receipt receipt, DateTime day)
        {
            if (receipt == null || !receipts.Contains(receipt) || !receipt.Pending || day.Date < receipt.Day)
                return false;
            Pay(receipt, day);
            receipt.paid = day.Date.Ticks;
            receipt.read = true;
            return true;
        }

        internal Saved Capture() => new()
        {
            unlocked = unlocked.Select(item => new Unlock { product = item.Key, ticks = item.Value }).ToArray(),
            plans = plans.ToArray(), receipts = receipts.ToArray()
        };

        internal void Restore(Saved saved, DateTime day)
        {
            if (saved == null)
                return;
            bool ValidDay(long ticks) => ticks >= league.OpeningDate.Ticks &&
                ticks <= day.Date.Ticks && ticks % TimeSpan.TicksPerDay == 0;
            foreach (var entry in saved.unlocked ?? Array.Empty<Unlock>())
                if (!Original.Value.Products.ContainsKey(entry.product) || !ValidDay(entry.ticks) ||
                    !unlocked.TryAdd(entry.product, entry.ticks))
                    throw new InvalidDataException("Invalid saved business unlock.");

            foreach (var plan in saved.plans ?? Array.Empty<Plan>())
            {
                if (plan == null || !ValidDay(plan.ticks) || plan.slot < 0 || plan.slot >= SlotLevels.Count ||
                    !unlocked.TryGetValue(plan.product, out long unlock) || unlock > plan.ticks ||
                    (plan.Product.RequiresPlayer ? plan.member <= 0 || string.IsNullOrWhiteSpace(plan.nickname) : plan.member != 0) ||
                    (plan.ended != 0 && (!ValidDay(plan.ended) || plan.ended < plan.ticks || plan.ended > plan.End.Ticks ||
                        (plan.member == 0 && plan.ended != plan.End.Ticks))) ||
                    (plans.Count != 0 && plan.ticks < plans[^1].ticks) ||
                    plans.Any(item => (item.Active || item.ended > plan.ticks) && (item.slot == plan.slot || item.product == plan.product)))
                    throw new InvalidDataException("Invalid saved business plan.");
                if (plan.Product.CostType == Input.CostMoney)
                    Charge(plan);
                plans.Add(plan);
            }

            foreach (var receipt in saved.receipts ?? Array.Empty<Receipt>())
            {
                if (receipt == null || !ValidDay(receipt.ticks) || receipt.lines is not { Length: > 0 } ||
                    (receipt.paid != 0 && (!ValidDay(receipt.paid) || receipt.paid < receipt.ticks || !receipt.read)) ||
                    (receipts.Count != 0 && receipt.ticks <= receipts[^1].ticks) ||
                    receipt.lines.Select(line => line.plan).Distinct().Count() != receipt.lines.Length)
                    throw new InvalidDataException("Invalid saved business receipt.");
                foreach (var line in receipt.lines)
                {
                    if (line.plan < 0 || line.plan >= plans.Count)
                        throw new InvalidDataException("Business receipt refers to a missing plan.");
                    var plan = plans[line.plan];
                    if (line.installment < 1 || line.installment > plan.Product.Periods ||
                        receipt.Day != plan.Product.Due(plan.Start, line.installment) ||
                        (plan.ended != 0 && plan.ended < receipt.ticks))
                        throw new InvalidDataException("Invalid business installment date.");
                }
                if (!receipt.Pending)
                    Pay(receipt, new DateTime(receipt.paid));
                receipts.Add(receipt);
            }
        }

        internal void CheckRestoredState()
        {
            if (plans.Any(plan => !UnlockedSlot(plan.slot, plan.Start)))
                throw new InvalidDataException("Saved business activity exceeds the club's facility capacity.");
        }

        internal bool UnlockedSlot(int slot, DateTime day) =>
            slot >= 0 && slot < SlotLevels.Count && league.Construction.LevelOn("PeripheralProducts", day) >= SlotLevels[slot];

        private void Charge(Plan plan) =>
            league.PostCash(plan.Start, LegacyOpeningFinanceLedger.Kind.MediaExpense, -plan.Product.Cost, "花费资金");

        private void Pay(Receipt receipt, DateTime day) =>
            league.PostCash(day, LegacyOpeningFinanceLedger.Kind.ProductRevenue,
                receipt.lines.Sum(line => PlanFor(line).Product.Installment), "代言产品");
    }

    public sealed partial class LegacyOpeningLeague
    {
        private LegacyOpeningEndorsements endorsements;
        internal LegacyOpeningEndorsements Endorsements => endorsements ??= new LegacyOpeningEndorsements(this);
        internal int SpentEndorsementCredit => endorsements?.SpentCredit ?? 0;

        partial void ApplyCurrentSalaryValuationFans(LeagueMember member, DateTime day, ref int fans) =>
            fans = Endorsements.Fans(member, day);
    }

    internal sealed partial class LegacyOpeningTeamRelations
    {
        internal void ApplyEndorsementCost(int memberId, LegacyOpeningEndorsements.Input type, int amount, DateTime day)
        {
            AdvanceThrough(day);
            var player = Player(memberId);
            if (type == LegacyOpeningEndorsements.Input.CostMoral)
                player.baseMorale -= amount;
            else if (player.concern == Concern.None || HasWaitingEmotion(memberId))
            {
                long until = day.Date.AddDays(amount).Ticks;
                if (player.emotion == EmotionState.Low)
                    until = Math.Max(until, player.moodUntilTicks);
                player.emotion = EmotionState.Low;
                player.moodUntilTicks = until;
            }
        }
    }
}
