using System;

namespace ESportsClub.Simulation
{
    public sealed partial class LegacyFpsMatchSimulation
    {
        // Original CfgWeapon rows used by requested buys, in the CSPlayerWeapon priority order.
        private static readonly Weapon Awp = new Weapon("AWP", 115, 41, 0.975f, 0.99f, 4750, 100, 4);
        private static readonly Weapon Ssg = new Weapon("SSG", 88, 48, 0.85f, 0.98f, 1700, 300, 4);
        private static readonly Weapon Famas = new Weapon("FAMAS", 30, 666, 0.70f, 0.96f, 2250);
        private static readonly Weapon Galil = new Weapon("GALILAR", 30, 666, 0.775f, 0.98f, 2000);
        private static readonly Weapon Ump = new Weapon("UMP", 35, 666, 0.65f, 0.75f, 1200, 600);
        private static readonly Weapon Mac10 = new Weapon("Mac10", 29, 800, 0.575f, 0.80f, 1050, 600);
        private static readonly Weapon DesertEagle = new Weapon("DesertEagle", 63, 266, 0.932f, 0.81f, 700, 300, 2);
        private static readonly Weapon P250 = new Weapon("P250", 35, 400, 0.7765f, 0.85f, 300);
        private static readonly Weapon Tec9 = new Weapon("Tec9", 33, 500, 0.906f, 0.79f, 500);
        private static readonly Weapon Fn57 = new Weapon("FN57", 32, 400, 0.9115f, 0.81f, 500);

        private const int SupportSlot = 1;
        private const int SniperSlot = 4;

        private void BuyRoundEquipment(Player player, bool defense, bool resetEconomy, LegacyFpsBuyMode mode)
        {
            switch (mode)
            {
                case LegacyFpsBuyMode.Auto:
                    BuyEquipment(player, defense, resetEconomy);
                    break;
                case LegacyFpsBuyMode.Eco:
                    // CSPlayerEconomic.GetCanUseMoney reserves the next full-buy target.
                    int reserve = (defense ? 4500 : 4000) - LossRewards[Math.Min(lossStreak[player.Side], LossRewards.Length - 1)];
                    if (player.Money - reserve >= 300)
                    {
                        BuySidearm(player, defense, reserve);
                        BuyArmor(player, false, reserve);
                    }
                    break;
                case LegacyFpsBuyMode.HalfForceBuy:
                    if ((float)random.NextDouble() < 0.6f)
                        BuySidearm(player, defense, 0);
                    if ((float)random.NextDouble() < 0.6f)
                        BuyArmor(player, false, 0);
                    // The original helmet branch is unreachable. The grenade roll is still consumed.
                    random.NextDouble();
                    break;
                case LegacyFpsBuyMode.ForceBuy:
                    if (player.Money >= (defense ? 1200 : 1050))
                        BuyPrimary(player, defense);
                    else
                        BuySidearm(player, defense, 0);
                    BuyArmor(player, false, 0);
                    if (defense)
                        BuyKit(player);
                    break;
                case LegacyFpsBuyMode.FullBuy:
                    BuyPrimary(player, defense);
                    BuyArmor(player, true, 0);
                    BuyArmor(player, false, 0);
                    if (defense && player.Slot == SupportSlot)
                        BuyKit(player);
                    if (player.Slot == SniperSlot)
                        TryBuyWeapon(player, Awp, true, 0);
                    else if (player.Weapon.Name != Awp.Name && player.Weapon.Name != M4A1.Name && player.Weapon.Name != Ak47.Name)
                        TryBuyWeapon(player, defense ? M4A1 : Ak47, true, 0);
                    if (defense && player.Slot != SupportSlot)
                        BuyKit(player);
                    break;
            }
        }

        private void BuyPrimary(Player player, bool defense)
        {
            if (player.Weapon.Price > 0)
                return;
            if (player.Slot == SniperSlot)
            {
                if (!TryBuyWeapon(player, Awp, true, 0))
                    TryBuyWeapon(player, Ssg, true, 0);
                return;
            }
            if (!TryBuyWeapon(player, defense ? M4A1 : Ak47, true, 0)
                && !TryBuyWeapon(player, defense ? Famas : Galil, true, 0)
                && !TryBuyWeapon(player, Ump, true, 0)
                && !defense)
                TryBuyWeapon(player, Mac10, true, 0);
        }

        private void BuySidearm(Player player, bool defense, int reserve)
        {
            if (!TryBuyWeapon(player, DesertEagle, false, reserve)
                && !TryBuyWeapon(player, defense ? Fn57 : Tec9, false, reserve))
                TryBuyWeapon(player, P250, false, reserve);
        }

        private bool TryBuyWeapon(Player player, Weapon weapon, bool primary, int reserve)
        {
            Weapon existing = primary ? player.Weapon : player.Secondary;
            if (existing.Name == weapon.Name)
                return true;
            if (!TrySpendOnEquipment(player, weapon.Price, reserve))
                return false;
            if (primary)
                player.Weapon = weapon;
            else
                player.Secondary = weapon;
            RecordWeaponPurchase(player, weapon);
            return true;
        }

        private static void BuyArmor(Player player, bool helmet, int reserve)
        {
            if (player.Armor >= 50 && (!helmet || player.Helmet))
                return;
            int price = helmet && (player.Armor <= 0 || player.Helmet) ? 1000 : 650;
            if (TrySpendOnEquipment(player, price, reserve))
            {
                player.Armor = 100;
                player.Helmet = helmet;
            }
        }

        private static void BuyKit(Player player)
        {
            if (!player.DefuseKit && TrySpendOnEquipment(player, 400, 0))
                player.DefuseKit = true;
        }

        // The original purchase comparison uses a strict available-balance check.
        private static bool TrySpendOnEquipment(Player player, int price, int reserve)
        {
            if (player.Money <= price || player.Money - reserve <= price)
                return false;
            player.Money -= price;
            return true;
        }
    }
}
