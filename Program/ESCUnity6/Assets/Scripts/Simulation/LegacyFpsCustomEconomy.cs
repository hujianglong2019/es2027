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
        public int id, price, damage, fireRate, killReward, attackTicks;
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
            foreach (var order in orders)
            {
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
                        if (order.from != order.to || (payer.Armor >= 100 && (item.id == Vest || payer.Helmet)))
                            return false;
                        payer.Armor = 100;
                        payer.Helmet = item.id == Helmet;
                    }
                    if (payer.Money < price)
                        return false;
                    payer.Money -= price;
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
            return true;
        }
    }

    public sealed partial class LegacyFpsMatchSimulation
    {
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
                        item.price, item.killReward, item.attackTicks);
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
