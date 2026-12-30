using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Simulation
{
    [Serializable]
    public struct LegacyFpsEquipmentOrder
    {
        public int itemId, from, to;
        public bool purchase;

        public LegacyFpsEquipmentOrder(int itemId, int from, int to, bool purchase) =>
            (this.itemId, this.from, this.to, this.purchase) = (itemId, from, to, purchase);
    }

    [Serializable]
    internal sealed class LegacyFpsEquipmentItem
    {
        public int id, price, damage, fireRate, killReward, attackTicks, pellets;
        public float armorRatio, rangeModifier;
        public string name, category, side;

        internal bool CanBuy(bool defense) =>
            (defense || id != LegacyFpsEquipmentDraft.Kit) && (side == "ALL" || side == (defense ? "CT" : "T"));
        internal bool IsArmor => id is 1001 or 1002;
        internal int Capacity => id == 10001 ? 2 : 1;
        internal int Slot => category == "Pistol" ? 1 : id >= 1000 ? id : 0;
    }

    internal sealed class LegacyFpsEquipmentDraft
    {
        [Serializable]
        private sealed class Catalog
        {
            public LegacyFpsEquipmentItem[] items;
        }

        internal const int Vest = 1001, Helmet = 1002, Kit = 1003, Flash = 10001, Grenade = 10002, Smoke = 10003;
        private static readonly Lazy<LegacyFpsEquipmentItem[]> CatalogItems = new(() =>
            JsonUtility.FromJson<Catalog>(Resources.Load<TextAsset>("Configuration/LegacyFps/weapon_store").text).items);
        internal static IReadOnlyList<LegacyFpsEquipmentItem> Store => CatalogItems.Value;
        internal static LegacyFpsEquipmentItem Item(int id) => Store.FirstOrDefault(item => item.id == id);
        internal static LegacyFpsEquipmentItem UtilityItem(LegacyFpsUtility? utility) => Item(utility switch
        {
            LegacyFpsUtility.Flashbang => Flash,
            LegacyFpsUtility.Grenade => Grenade,
            LegacyFpsUtility.Smoke => Smoke,
            _ => throw new System.IO.InvalidDataException("Unknown FPS utility.")
        });
        internal static int Id(string name) => Store.FirstOrDefault(item => item.name == name)?.id ?? 0;

        internal struct Wallet
        {
            internal int Money;
            internal float Armor;
            internal bool Helmet;
        }

        private readonly Wallet[] initial;
        private readonly LegacyFpsEquipmentOrder[] owned;
        internal bool Defense { get; }
        internal List<LegacyFpsEquipmentOrder> Orders { get; private set; }
        internal Wallet[] Wallets { get; private set; }
        internal int StartingMoney(int slot) => initial[slot].Money;
        internal int StorePrice(LegacyFpsEquipmentItem item, int slot) => Price(item, Wallets[slot]);
        internal bool CanEquipArmor(LegacyFpsEquipmentItem item, int slot) => CanEquipArmor(item, Wallets[slot]);

        private static bool CanEquipArmor(LegacyFpsEquipmentItem item, Wallet wallet) =>
            item.IsArmor && (wallet.Armor < 100 || item.id == Helmet && !wallet.Helmet);

        private static int Price(LegacyFpsEquipmentItem item, Wallet wallet) =>
            item.id == Helmet && wallet.Armor >= 100 && !wallet.Helmet ? item.price - Item(Vest).price : item.price;

        internal LegacyFpsEquipmentDraft(bool defense, Wallet[] initial, LegacyFpsEquipmentOrder[] owned)
        {
            Defense = defense;
            this.initial = initial;
            this.owned = owned;
            Reset();
        }

        internal void Reset() => TryReplace(owned);

        internal bool TryChangeBuyer(int index, int buyer, int armorId = 0)
        {
            if (index < 0 || index >= Orders.Count || buyer < 0 || buyer >= Wallets.Length)
                return false;
            var order = Orders[index];
            int previous = order.from;
            if (!order.purchase || previous == buyer || Item(order.itemId).IsArmor)
                return false;

            // Keep the exact order (even a displaced gun) and validate both wallets together.
            var next = Orders.ToList();
            order.from = buyer;
            next[index] = order;
            if (armorId != 0)
            {
                if (Item(armorId)?.IsArmor != true)
                    return false;
                next.Add(new LegacyFpsEquipmentOrder(armorId, previous, previous, true));
            }
            return TryReplace(next);
        }

        internal bool TryCancelPurchase(int index)
        {
            if (index < 0 || index >= Orders.Count || !Orders[index].purchase)
                return false;
            // Reprice the remaining orders from the original wallets, including vest upgrades.
            var next = Orders.ToList();
            next.RemoveAt(index);
            return TryReplace(next);
        }

        private int[] prices;
        internal int PurchasePrice(int index) => prices[index];
        internal int UnassignedSpend => Orders.Select((order, index) => order.to < 0 ? prices[index] : 0).Sum();

        internal bool TryBuy(int itemId, int buyer, int recipient)
        {
            if (recipient is < 0 or > 4)
                return false;
            var next = Orders.ToList();
            next.Add(new LegacyFpsEquipmentOrder(itemId, buyer, recipient, true));
            return Place(next, next.Count - 1, recipient);
        }

        internal bool TryAssign(int orderIndex, int recipient)
        {
            if (orderIndex < 0 || orderIndex >= Orders.Count)
                return false;
            var item = Item(Orders[orderIndex].itemId);
            return !item.IsArmor && Place(Orders.ToList(), orderIndex, recipient);
        }

        internal int AssignedGun(int holder, int slot) =>
            holder is < 0 or > 4 || slot is < 0 or > 1 ? -1 :
                Orders.FindIndex(order => order.to == holder && Item(order.itemId).Slot == slot);

        internal bool TrySwapGuns(int index, int target)
        {
            if (index < 0 || index >= Orders.Count)
                return false;
            var first = Orders[index];
            if (first.to < 0 || first.to == target)
                return false;
            int other = AssignedGun(target, Item(first.itemId).Slot);
            if (other < 0 || Orders[other].itemId == first.itemId)
                return false;
            // Both give operations must succeed together. Keep each buyer and the original order sequence.
            var second = Orders[other];
            second.to = first.to;
            first.to = target;
            var next = Orders.ToArray();
            next[index] = first;
            next[other] = second;
            return TryReplace(next);
        }

        private bool Place(List<LegacyFpsEquipmentOrder> next, int index, int recipient)
        {
            var order = next[index];
            var item = Item(order.itemId);
            if (item == null)
                return false;
            order.to = recipient;
            next[index] = order;
            if (recipient >= 0 && item.Slot <= 1)
                for (int i = 0; i < next.Count; i++)
                    if (i != index && next[i].to == recipient && Item(next[i].itemId).Slot == item.Slot)
                    {
                        var displaced = next[i];
                        displaced.to = -1;
                        next[i] = displaced;
                    }
            return TryReplace(next);
        }

        internal bool TryReplace(IReadOnlyList<LegacyFpsEquipmentOrder> orders)
        {
            if (orders == null || orders.Count > 400)
                return false;
            // Every original item appears exactly once. Unassigned items remain in inventory and are dropped at execution.
            var remaining = owned.GroupBy(row => (row.itemId, row.from)).ToDictionary(group => group.Key, group => group.Count());
            var wallets = (Wallet[])initial.Clone();
            var recipientLoads = new Dictionary<(int Slot, int ItemSlot), int>();
            var costs = new int[orders.Count];
            for (int index = 0; index < orders.Count; index++)
            {
                var order = orders[index];
                var item = Item(order.itemId);
                if (item == null || order.from is < 0 or > 4 || order.to is < -1 or > 4)
                    return false;
                if (order.purchase)
                {
                    if (!item.CanBuy(Defense))
                        return false;
                    ref Wallet payer = ref wallets[order.from];
                    int price = Price(item, payer);
                    if (item.IsArmor)
                    {
                        if (order.from != order.to || !CanEquipArmor(item, payer))
                            return false;
                        payer.Armor = 100;
                        payer.Helmet = item.id == Helmet;
                    }
                    if (payer.Money < price)
                        return false;
                    payer.Money -= price;
                    costs[index] = price;
                }
                else
                {
                    var key = (order.itemId, order.from);
                    if (remaining.GetValueOrDefault(key) <= 0)
                        return false;
                    remaining[key]--;
                }
                if (order.to < 0 || item.IsArmor)
                    continue;
                var recipientKey = (order.to, item.Slot);
                int count = recipientLoads.GetValueOrDefault(recipientKey) + 1;
                if (count > item.Capacity)
                    return false;
                recipientLoads[recipientKey] = count;
            }
            if (remaining.Values.Any(count => count != 0))
                return false;
            Orders = orders.ToList();
            Wallets = wallets;
            prices = costs;
            return true;
        }
    }

    // Quote against the editable draft. Never borrow assigned items or charge a teammate
    // implicitly. Match execution uses the same player array index, not the role name.
    internal sealed class LegacyFpsUtilityPlan
    {
        internal readonly struct Need
        {
            internal readonly int Slot, Throws, Held;
            internal readonly LegacyFpsEquipmentItem Item;
            internal int Target => Math.Min(Throws, Item.Capacity);
            internal int Missing => Math.Max(0, Target - Held);

            internal Need(int slot, LegacyFpsEquipmentItem item, int throws, int held) =>
                (Slot, Item, Throws, Held) = (slot, item, throws, held);
        }

        internal readonly List<Need> Needs = new();
        internal readonly int[] ExtraCost;
        internal int FromInventory { get; private set; }
        internal int Missing => Needs.Sum(need => need.Missing);
        internal int Required => Needs.Sum(need => need.Target);
        internal bool Limited => Needs.Any(need => need.Throws > need.Target);
        private readonly LegacyFpsEquipmentOrder[] original;
        private readonly List<LegacyFpsEquipmentOrder> proposed;
        private readonly LegacyFpsEquipmentDraft draft;

        internal LegacyFpsUtilityPlan(LegacyFpsBattlefield.Tactic tactic, LegacyFpsEquipmentDraft draft)
            : this(draft, TacticNeeds(tactic)) { }

        internal LegacyFpsUtilityPlan(int slot, LegacyFpsStartingUtility loadout, LegacyFpsEquipmentDraft draft)
            : this(draft, new[]
            {
                (slot, LegacyFpsUtility.Flashbang, loadout.Flashbangs),
                (slot, LegacyFpsUtility.Grenade, loadout.Grenades),
                (slot, LegacyFpsUtility.Smoke, loadout.Smokes)
            }) { }

        private static IEnumerable<(int, LegacyFpsUtility, int)> TacticNeeds(LegacyFpsBattlefield.Tactic tactic)
        {
            for (int slot = 0; slot < tactic.players.Length; slot++)
                foreach (var group in tactic.players[slot].orders.Where(order => order.IsThrow).GroupBy(order => order.kind))
                    yield return (slot, (LegacyFpsUtility)group.Key, group.Count());
        }

        private LegacyFpsUtilityPlan(LegacyFpsEquipmentDraft draft, IEnumerable<(int, LegacyFpsUtility, int)> targets)
        {
            this.draft = draft;
            original = draft.Orders.ToArray();
            proposed = original.ToList();
            ExtraCost = new int[draft.Wallets.Length];
            foreach (var (slot, kind, count) in targets)
            {
                if (count == 0)
                    continue;
                var item = LegacyFpsEquipmentDraft.UtilityItem(kind);
                int held = original.Count(order => order.to == slot && order.itemId == item.id);
                var need = new Need(slot, item, count, held);
                Needs.Add(need);
                ExtraCost[slot] += need.Missing * item.price;
            }

            // Give spare items to the tightest budgets first. Keep their original buyer and price.
            var shortages = Needs.SelectMany(need => Enumerable.Repeat(need, need.Missing)).ToList();
            for (int i = 0; i < original.Length; i++)
            {
                var spare = original[i];
                if (spare.to >= 0)
                    continue;
                int index = Enumerable.Range(0, shortages.Count).Where(iNeed => shortages[iNeed].Item.id == spare.itemId)
                    .OrderBy(iNeed => draft.Wallets[shortages[iNeed].Slot].Money - ExtraCost[shortages[iNeed].Slot])
                    .DefaultIfEmpty(-1).First();
                if (index < 0)
                    continue;
                int slot = shortages[index].Slot;
                ExtraCost[slot] -= shortages[index].Item.price;
                shortages.RemoveAt(index);
                spare.to = slot;
                proposed[i] = spare;
                FromInventory++;
            }
            foreach (var need in shortages)
                proposed.Add(new LegacyFpsEquipmentOrder(need.Item.id, need.Slot, need.Slot, true));
        }

        internal bool TryApply() => Missing > 0 && original.SequenceEqual(draft.Orders) && draft.TryReplace(proposed);
    }

    // Snapshot the validated order at execution. Replay rebuilds this from the same
    // command, without interpreting later kills, rewards or pickups as purchases.
    internal sealed class LegacyFpsPurchaseReceipt
    {
        internal int Round { get; }
        internal LegacyFpsBuyMode Mode { get; } = LegacyFpsBuyMode.Custom;
        internal bool Defense { get; }
        internal IReadOnlyList<LegacyFpsEquipmentOrder> Orders { get; }
        private readonly int[] costs, startingMoney;
        private readonly LegacyFpsEquipmentDraft.Wallet[] wallets;

        internal LegacyFpsPurchaseReceipt(int round, LegacyFpsEquipmentDraft draft)
        {
            Round = round;
            Defense = draft.Defense;
            Orders = Array.AsReadOnly(draft.Orders.ToArray());
            costs = Enumerable.Range(0, Orders.Count).Select(draft.PurchasePrice).ToArray();
            wallets = draft.Wallets.ToArray();
            startingMoney = Enumerable.Range(0, wallets.Length).Select(draft.StartingMoney).ToArray();
        }

        // Presets can pay different armor prices and replace a paid gun. Keep the actual
        // charges rather than pricing the receipt as a new custom order.
        internal LegacyFpsPurchaseReceipt(int round, LegacyFpsBuyMode mode, LegacyFpsEquipmentDraft issued,
            ReadOnlySpan<int> openingCash, List<(LegacyFpsEquipmentOrder Order, int Cost)> charges)
        {
            Round = round;
            Mode = mode;
            Defense = issued.Defense;
            wallets = issued.Wallets.ToArray();
            startingMoney = openingCash.ToArray();
            var remaining = issued.Orders.ToList();
            // Match the last purchase first, including two purchases of the same gun.
            // A replaced purchase still costs money but has no recipient at spawn.
            for (int i = charges.Count - 1; i >= 0; i--)
            {
                var (order, cost) = charges[i];
                if (LegacyFpsEquipmentDraft.Item(order.itemId).IsArmor)
                    continue;
                int index = remaining.FindIndex(row => row.itemId == order.itemId && row.to == order.to);
                if (index >= 0)
                    remaining.RemoveAt(index);
                else
                {
                    order.to = -1;
                    charges[i] = (order, cost);
                }
            }
            // Untouched carry-over still belongs on the five starting loadout cards.
            Orders = Array.AsReadOnly(charges.Select(line => line.Order).Concat(remaining).ToArray());
            costs = new int[Orders.Count];
            for (int i = 0; i < charges.Count; i++)
                costs[i] = charges[i].Cost;
        }

        internal int Cost(int index) => costs[index];
        internal LegacyFpsEquipmentDraft.Wallet Wallet(int slot) => wallets[slot];
        internal int Spent(int slot) => startingMoney[slot] - wallets[slot].Money;
    }

    public sealed partial class LegacyFpsMatchSimulation
    {
        private readonly LegacyFpsPurchaseReceipt[] receipts = new LegacyFpsPurchaseReceipt[2];
        internal LegacyFpsPurchaseReceipt RoundReceipt(int side) => receipts[side];

        internal bool CanEditNextRoundEquipment => CanSetNextRoundPlan && roundEnded;

        internal LegacyFpsEquipmentDraft CreateOpeningEquipmentDraft(int side)
        {
            if (!CanSetOpeningRoundPlan)
                return null;
            var draft = CaptureEquipmentDraft(side, IsRoundDefense(side, true), reset: false);
            if (openingPlans[side]?.Equipment is { } pending)
                draft.TryReplace(pending);
            return draft;
        }

        internal LegacyFpsEquipmentDraft CreateNextRoundEquipmentDraft(int side)
        {
            if (!CanEditNextRoundEquipment)
                return null;
            var draft = CaptureEquipmentDraft(side, IsNextRoundDefense(side), NextRoundResetsEconomy);
            var pending = nextPlans[side]?.Equipment;
            if (pending != null)
                draft.TryReplace(pending);
            return draft;
        }

        private LegacyFpsEquipmentDraft CaptureEquipmentDraft(int side, bool defense, bool reset)
        {
            var wallets = new LegacyFpsEquipmentDraft.Wallet[5];
            var owned = new List<LegacyFpsEquipmentOrder>();
            foreach (var player in teams[side])
            {
                int slot = player.Slot;
                bool retain = !reset && player.IsAlive;
                wallets[slot] = new LegacyFpsEquipmentDraft.Wallet
                {
                    Money = reset ? 800 : player.Money,
                    Armor = retain ? player.Armor : 0,
                    Helmet = retain && player.Helmet
                };
                if (!retain)
                    continue;
                Add(LegacyFpsEquipmentDraft.Id(player.Weapon.Name));
                Add(LegacyFpsEquipmentDraft.Id(player.Secondary.Name));
                if (player.DefuseKit)
                    Add(LegacyFpsEquipmentDraft.Kit);
                for (int i = 0; i < player.Flashbangs; i++)
                    Add(LegacyFpsEquipmentDraft.Flash);
                if (player.Grenade)
                    Add(LegacyFpsEquipmentDraft.Grenade);
                if (player.Smoke)
                    Add(LegacyFpsEquipmentDraft.Smoke);
                void Add(int id)
                {
                    if (id != 0)
                        owned.Add(new LegacyFpsEquipmentOrder(id, slot, slot, false));
                }
            }
            return new LegacyFpsEquipmentDraft(defense, wallets, owned.ToArray());
        }

        private void ApplyCustomEquipment(int side, bool defense, LegacyFpsEquipmentDraft draft)
        {
            receipts[side] = new LegacyFpsPurchaseReceipt(rounds.Count + 1, draft);
            foreach (var player in teams[side])
            {
                var wallet = draft.Wallets[player.Slot];
                player.RoundSpend = player.Money - wallet.Money;
                player.TotalSpend += player.RoundSpend;
                player.Money = wallet.Money;
                ResetLoadout(player, defense);
                player.Armor = wallet.Armor;
                player.Helmet = wallet.Helmet;
            }
            foreach (var order in draft.Orders)
            {
                var item = LegacyFpsEquipmentDraft.Item(order.itemId);
                var player = order.to < 0 ? null : teams[side][order.to];
                if (item.Slot <= 1)
                {
                    var weapon = new Weapon(item.name, item.damage, item.fireRate, item.armorRatio, item.rangeModifier,
                        item.price, item.killReward, item.attackTicks, Math.Max(1, item.pellets));
                    if (order.purchase)
                        RecordWeaponPurchase(teams[side][order.from], weapon);
                    if (player == null)
                        continue;
                    if (item.Slot == 0)
                        player.Weapon = weapon;
                    else
                        player.Secondary = weapon;
                }
                else if (player == null)
                    continue;
                else if (item.id == LegacyFpsEquipmentDraft.Kit)
                    player.DefuseKit = true;
                else if (item.id == LegacyFpsEquipmentDraft.Flash)
                    player.Flashbangs++;
                else if (item.id == LegacyFpsEquipmentDraft.Grenade)
                    player.Grenade = true;
                else if (item.id == LegacyFpsEquipmentDraft.Smoke)
                    player.Smoke = true;
            }
        }
    }
}
