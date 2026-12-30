using System;
using System.Collections.Generic;
using System.Linq;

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

        private static readonly float[] EcoAdjustment = { 0.2f, 0.1f, 0f, -0.4f, -0.8f, -1f };
        private static readonly float[] HalfForceAdjustment = { 0.1f, 0.05f, 0f, -0.1f, -0.5f, -1f };
        private readonly int[] forceBuyTendencies;
        private readonly LegacyFpsBuyMode[] automaticPurchase = new LegacyFpsBuyMode[2];
        private readonly bool[] manualPreset = new bool[2];

        private int NextLossReward(int side) => LossRewards[Math.Min(lossStreak[side], LossRewards.Length - 1)];
        private static int FullBuyTarget(bool defense) => defense ? 4500 : 4000;

        private void SettleRoundMoney(int side, bool won, LegacyFpsRoundReason reason)
        {
            if (won)
            {
                int reward = reason is LegacyFpsRoundReason.BombDefused or LegacyFpsRoundReason.BombExploded ? 3500 : 3250;
                foreach (Player player in teams[side])
                    Award(player, reward);
                lossStreak[side] = 0;
                stageScore[side]++;
                score[side]++;
                return;
            }

            bool offense = side == OffenseSide;
            int lossReward = NextLossReward(side) + (offense && bombDefused ? 800 : 0);
            foreach (Player player in teams[side])
                if (!offense || !player.IsAlive || bombDefused)
                    Award(player, lossReward);
            lossStreak[side]++;
        }

        private LegacyFpsBuyMode ChooseAutomaticPurchase(int side)
        {
            // Auto represents the pistol round in the purchase presets. The released engine tests its
            // one-based count of completed rounds, before applying the next half's equipment reset.
            if (stageRound == StageLength / 2)
                return LegacyFpsBuyMode.Auto;

            int total = 0;
            foreach (Player player in teams[side])
                total += player.Money + (player.IsAlive ? EquipmentValue(player) : 0);
            int average = total / teams[side].Length;
            int threshold = FullBuyTarget(side == defenseSide);
            if (average >= threshold)
                return LegacyFpsBuyMode.FullBuy;

            int tendency = forceBuyTendencies[side];
            if (lossStreak[side] == 0 && (stageRound == 1 || stageRound == StageLength / 2 + 1))
                return (float)Fraction("Purchase") <= 0.9f + (tendency - 2) * 0.45f
                    ? LegacyFpsBuyMode.ForceBuy : LegacyFpsBuyMode.HalfForceBuy;

            int opposingWins = stageScore[1 - side];
            if (opposingWins == StageLength / 2 || opposingWins - stageScore[side] >= StageLength / 3 || tendency == 4)
                return LegacyFpsBuyMode.ForceBuy;
            if (tendency == 0 || average + NextLossReward(side) >= threshold)
                return LegacyFpsBuyMode.Eco;

            float roll = (float)Fraction("Purchase");
            if (roll < 0.8f + EcoAdjustment[tendency])
                return LegacyFpsBuyMode.Eco;
            return roll < 0.9f + HalfForceAdjustment[tendency] ? LegacyFpsBuyMode.HalfForceBuy : LegacyFpsBuyMode.ForceBuy;
        }

        private LegacyFpsBuyMode ResolvePurchaseMode(int side, LegacyFpsBuyMode requested)
        {
            if (rules < LegacyFpsRulesVersion.V12)
                return requested;
            // Frozen custom orders apply only to their own round, since the following inventory may differ.
            manualPreset[side] = requested is not (LegacyFpsBuyMode.Auto or LegacyFpsBuyMode.Custom);
            if (manualPreset[side])
                automaticPurchase[side] = requested;
            return requested == LegacyFpsBuyMode.Auto ? automaticPurchase[side] : requested;
        }

        internal LegacyFpsBuyMode? PreviewAutomaticPurchase(int side, bool openingRound) =>
            rules >= LegacyFpsRulesVersion.V12 && (openingRound || roundEnded) ? automaticPurchase[side] : null;

        internal LegacyFpsBuyMode? GetPredictedPurchase(int side, bool openingRound)
        {
            if (PreviewAutomaticPurchase(side, openingRound) is not { } automatic)
                return null;
            var pending = GetPendingRoundPlan(side, openingRound);
            return pending != null && pending.BuyMode != LegacyFpsBuyMode.Auto ? pending.BuyMode : automatic;
        }

        [Flags]
        private enum PersonalPurchase
        {
            None = 0, Sidearm = 1, Vest = 2, Utility = 4, Primary = 8, DoubleFlash = 16
        }

        private PersonalPurchase ChoosePersonalPurchase(Player player, bool defense, LegacyFpsBuyMode mode)
        {
            switch (mode)
            {
                case LegacyFpsBuyMode.Auto when rules >= LegacyFpsRulesVersion.V13:
                    float roll = (float)Fraction("CSPlayer.GetPistolOrderDefault", player);
                    if (player.Slot != SupportSlot)
                        return roll < 0.99f ? PersonalPurchase.Vest : PersonalPurchase.None;
                    if (!defense)
                        return PersonalPurchase.Utility;
                    return roll < 0.6f ? PersonalPurchase.DoubleFlash : PersonalPurchase.None;
                case LegacyFpsBuyMode.HalfForceBuy:
                    var orders = (float)Fraction("Purchase") < 0.6f ? PersonalPurchase.Sidearm : PersonalPurchase.None;
                    // The released helmet branch is unreachable after the armor roll.
                    if ((float)Fraction("Purchase") < 0.6f)
                        orders |= PersonalPurchase.Vest;
                    if ((float)Fraction("Purchase") < 0.3f)
                        orders |= PersonalPurchase.Utility;
                    return orders;
                case LegacyFpsBuyMode.ForceBuy:
                    return player.Money >= (defense ? 1200 : 1050) ? PersonalPurchase.Primary : PersonalPurchase.Sidearm;
                default:
                    return PersonalPurchase.None;
            }
        }

        private void BuyRoundEquipment(Player player, bool defense, bool resetEconomy, LegacyFpsBuyMode mode,
            PersonalPurchase? prepared = null)
        {
            bool usePresetUtility = rules >= LegacyFpsRulesVersion.V13;
            var orders = prepared ?? ChoosePersonalPurchase(player, defense, mode);
            switch (mode)
            {
                case LegacyFpsBuyMode.Auto:
                    if (usePresetUtility)
                        BuyPistolRoundEquipment(player, defense, orders);
                    else
                        BuyEquipment(player, defense, resetEconomy);
                    break;
                case LegacyFpsBuyMode.Eco:
                    // CSPlayerEconomic.GetCanUseMoney reserves the next full-buy target.
                    int reserve = FullBuyTarget(defense) - NextLossReward(player.Side);
                    if (player.Money - reserve >= 300)
                    {
                        BuySidearm(player, defense, reserve);
                        BuyArmor(player, false, reserve);
                        if (usePresetUtility)
                            BuyDefaultUtility(player, reserve);
                    }
                    break;
                case LegacyFpsBuyMode.HalfForceBuy:
                    if ((orders & PersonalPurchase.Sidearm) != 0)
                        BuySidearm(player, defense, 0);
                    if ((orders & PersonalPurchase.Vest) != 0)
                        BuyArmor(player, false, 0);
                    if (usePresetUtility && (orders & PersonalPurchase.Utility) != 0)
                        BuyDefaultUtility(player, 0);
                    break;
                case LegacyFpsBuyMode.ForceBuy:
                    if ((orders & PersonalPurchase.Primary) != 0)
                        BuyPrimary(player, defense);
                    else
                        BuySidearm(player, defense, 0);
                    BuyArmor(player, false, 0);
                    if (defense)
                        BuyKit(player);
                    if (usePresetUtility)
                        BuyDefaultUtility(player, 0);
                    break;
                case LegacyFpsBuyMode.FullBuy:
                    BuyPrimary(player, defense);
                    BuyArmor(player, true, 0);
                    BuyArmor(player, false, 0);
                    if (defense && player.Slot == SupportSlot)
                        BuyKit(player);
                    if (usePresetUtility)
                        BuyDefaultUtility(player, 0);
                    if (player.Slot == SniperSlot)
                        TryBuyWeapon(player, Awp, true, 0);
                    else if (player.Weapon.Name != Awp.Name && player.Weapon.Name != M4A1.Name && player.Weapon.Name != Ak47.Name)
                        TryBuyWeapon(player, defense ? M4A1 : Ak47, true, 0);
                    if (defense && player.Slot != SupportSlot)
                        BuyKit(player);
                    break;
            }
        }

        private void BuyPistolRoundEquipment(Player player, bool defense, PersonalPurchase orders)
        {
            if (player.Slot != SupportSlot)
            {
                if ((orders & PersonalPurchase.Vest) != 0)
                    BuyArmor(player, false, 0);
                return;
            }
            if (!defense)
            {
                BuyDefaultUtility(player, 0);
                return;
            }

            BuyKit(player);
            if ((orders & PersonalPurchase.DoubleFlash) != 0)
            {
                BuyFlash(player, 0);
                BuyFlash(player, 0);
            }
            else
                BuySmoke(player, 0);
        }

        // Only the live observer and its instant replay need preset receipts. Do not add
        // events, commands or random draws to the match or its saved replay.
        internal bool RecordPresetReceipts { get; set; }
        private List<(LegacyFpsEquipmentOrder Order, int Cost)> presetCharges;

        private void BuyTeamRoundEquipment(int side, bool defense, LegacyFpsBuyMode mode)
        {
            Player[] team = teams[side];
            Span<int> openingCash = stackalloc int[team.Length];
            Span<PersonalPurchase> orders = stackalloc PersonalPurchase[team.Length];
            // The original generates personal orders first, then runs GiveGun against the whole team.
            foreach (Player player in team)
            {
                openingCash[player.Slot] = player.Money;
                orders[player.Slot] = ChoosePersonalPurchase(player, defense, mode);
            }
            if (RecordPresetReceipts)
                presetCharges = new();
            ApplyAutomaticEquipmentTransfers(team, defense, mode);
            foreach (Player player in team)
            {
                BuyRoundEquipment(player, defense, false, mode, orders[player.Slot]);
                player.RoundSpend = openingCash[player.Slot] - player.Money;
                player.TotalSpend += player.RoundSpend;
            }
            if (presetCharges != null)
            {
                var issued = CaptureEquipmentDraft(side, defense, reset: false);
                receipts[side] = new LegacyFpsPurchaseReceipt(rounds.Count + 1, mode, issued, openingCash, presetCharges);
                presetCharges = null;
            }
        }

        private void ApplyAutomaticEquipmentTransfers(Player[] team, bool defense, LegacyFpsBuyMode mode)
        {
            if (mode == LegacyFpsBuyMode.Eco)
                return;
            if (mode == LegacyFpsBuyMode.Auto)
            {
                GiveOpeningSidearm(team, defense);
                return;
            }

            Player sniper = team[SniperSlot];
            if (sniper.Weapon.Name != Awp.Name)
            {
                Player carrier = Array.Find(team, player => player.Slot != SniperSlot && player.Weapon.Name == Awp.Name);
                if (carrier != null)
                {
                    (carrier.Weapon, sniper.Weapon) = (sniper.Weapon, carrier.Weapon);
                    RecordWeaponTransfer(carrier, sniper, sniper.Weapon);
                    if (carrier.Weapon.Price > 0)
                        RecordWeaponTransfer(sniper, carrier, carrier.Weapon);
                }
            }

            // Round initialization supplies a default pistol, so HalfForceBuy has no empty pistol slot to fill.
            if (mode is not (LegacyFpsBuyMode.ForceBuy or LegacyFpsBuyMode.FullBuy))
                return;
            var ranked = team.OrderBy(player => player.Slot == SupportSlot)
                .ThenByDescending(player => player.Starter.Abilities[0]).ToArray();
            foreach (Player recipient in ranked)
            {
                if (recipient.Weapon.Price > 0)
                    continue;
                Weapon own = FindAffordablePrimary(recipient, defense);
                if (own.Price > 0)
                {
                    TryBuyWeapon(recipient, own, true, 0);
                    continue;
                }
                for (int index = ranked.Length - 1; index >= 0; index--)
                {
                    Player payer = ranked[index];
                    if (payer == recipient)
                        continue;
                    Weapon purchase = FindAffordablePrimary(payer, defense);
                    if (purchase.Price == 0)
                        continue;
                    // Steam's BuyAndGiveGun transfers only pistols. A purchased primary remains with the payer.
                    TryBuyWeapon(payer, purchase, true, 0, replaceExisting: true);
                    break;
                }
            }
        }

        private void GiveOpeningSidearm(Player[] team, bool defense)
        {
            if ((float)Fraction("CSTeam.GiveGun") >= (defense ? 0.6f : 0.75f))
                return;
            Weapon weapon = P250;
            if (!defense)
            {
                // Every released skill qualifies on AK47, so no released skill supplies a preferred pistol.
                float roll = (float)Fraction("CSTeam.GiveGun");
                weapon = roll < 0.33f ? P250 : roll < 0.66f ? Tec9 : DesertEagle;
            }
            Player support = team[SupportSlot];
            Player recipient = team.Where(player => player.Slot != SupportSlot)
                .OrderByDescending(player => player.Starter.Abilities[0]).First();
            if (!TryBuyWeapon(support, weapon, false, 0, replaceExisting: true))
                return;
            recipient.Secondary = weapon;
            support.Secondary = defense ? Usp : Glock;
            RecordWeaponTransfer(support, recipient, weapon);
        }

        private void RecordWeaponTransfer(Player from, Player to, Weapon weapon)
        {
            if (presetCharges != null)
            {
                int id = LegacyFpsEquipmentDraft.Id(weapon.Name);
                // GiveOpeningSidearm gives away the newly bought pistol. The sniper
                // swap, in contrast, moves guns already owned before this round.
                int paid = presetCharges.FindLastIndex(line => line.Order.purchase &&
                    line.Order.from == from.Slot && line.Order.itemId == id);
                var order = new LegacyFpsEquipmentOrder(id, from.Slot, to.Slot, paid >= 0);
                if (paid >= 0)
                    presetCharges[paid] = (order, presetCharges[paid].Cost);
                else
                    presetCharges.Add((order, 0));
            }
            Log(LegacyFpsMatchEventKind.WeaponTransferred, from, from.Position, to, weapon.Name);
        }

        private void BuyDefaultUtility(Player player, int reserve)
        {
            BuyFlash(player, reserve);
            if (player.Slot == SupportSlot)
            {
                BuySmoke(player, reserve);
                BuyFlash(player, reserve);
                BuyGrenade(player, reserve);
            }
            else
            {
                BuyGrenade(player, reserve);
                BuySmoke(player, reserve);
                BuyFlash(player, reserve);
            }
        }

        private void BuyFlash(Player player, int reserve)
        {
            var item = LegacyFpsEquipmentDraft.Item(LegacyFpsEquipmentDraft.Flash);
            if (player.Flashbangs < item.Capacity && TrySpendOnEquipment(player, item.price, reserve, item.id))
                player.Flashbangs++;
        }

        private void BuySmoke(Player player, int reserve)
        {
            if (!player.Smoke && TryBuyUtility(player, LegacyFpsEquipmentDraft.Smoke, reserve))
                player.Smoke = true;
        }

        private void BuyGrenade(Player player, int reserve)
        {
            if (!player.Grenade && TryBuyUtility(player, LegacyFpsEquipmentDraft.Grenade, reserve))
                player.Grenade = true;
        }

        private bool TryBuyUtility(Player player, int itemId, int reserve) =>
            TrySpendOnEquipment(player, LegacyFpsEquipmentDraft.Item(itemId).price, reserve, itemId);

        private void BuyPrimary(Player player, bool defense)
        {
            if (player.Weapon.Price > 0)
                return;
            foreach (Weapon weapon in PrimaryPurchaseOrder(player, defense))
                if (TryBuyWeapon(player, weapon, true, 0))
                    return;
        }

        private static Weapon FindAffordablePrimary(Player player, bool defense)
        {
            // The search accepts an exact balance. Executing the selected order still requires strictly more.
            foreach (Weapon weapon in PrimaryPurchaseOrder(player, defense))
                if (player.Money >= weapon.Price)
                    return weapon;
            return default;
        }

        private static IEnumerable<Weapon> PrimaryPurchaseOrder(Player player, bool defense)
        {
            if (player.Slot == SniperSlot)
            {
                yield return Awp;
                yield return Ssg;
                yield break;
            }
            yield return defense ? M4A1 : Ak47;
            yield return defense ? Famas : Galil;
            yield return Ump;
            if (!defense)
                yield return Mac10;
        }

        private void BuySidearm(Player player, bool defense, int reserve)
        {
            if (!TryBuyWeapon(player, DesertEagle, false, reserve)
                && !TryBuyWeapon(player, defense ? Fn57 : Tec9, false, reserve))
                TryBuyWeapon(player, P250, false, reserve);
        }

        private bool TryBuyWeapon(Player player, Weapon weapon, bool primary, int reserve, bool replaceExisting = false)
        {
            Weapon existing = primary ? player.Weapon : player.Secondary;
            if (!replaceExisting && existing.Name == weapon.Name)
                return true;
            int itemId = presetCharges == null ? 0 : LegacyFpsEquipmentDraft.Id(weapon.Name);
            if (!TrySpendOnEquipment(player, weapon.Price, reserve, itemId))
                return false;
            if (primary)
            {
                if (rules >= LegacyFpsRulesVersion.V7)
                    DropPrimaryWeapon(player);
                player.Weapon = weapon;
            }
            else
                player.Secondary = weapon;
            RecordWeaponPurchase(player, weapon);
            return true;
        }

        private void BuyArmor(Player player, bool helmet, int reserve)
        {
            if (player.Armor >= 50 && (!helmet || player.Helmet))
                return;
            int price = helmet && (player.Armor <= 0 || player.Helmet) ? 1000 : 650;
            if (rules >= LegacyFpsRulesVersion.V13 && helmet && !player.Helmet && player.Armor > 0)
                player.Armor = 0; // The released purchase removes the vest before its balance check.
            int itemId = helmet ? LegacyFpsEquipmentDraft.Helmet : LegacyFpsEquipmentDraft.Vest;
            if (TrySpendOnEquipment(player, price, reserve, itemId))
            {
                player.Armor = 100;
                player.Helmet = helmet || (rules >= LegacyFpsRulesVersion.V13 && player.Helmet);
            }
        }

        private void BuyKit(Player player)
        {
            if (!player.DefuseKit && TrySpendOnEquipment(player, 400, 0, LegacyFpsEquipmentDraft.Kit))
                player.DefuseKit = true;
        }

        // The original purchase comparison uses a strict available-balance check.
        private bool TrySpendOnEquipment(Player player, int price, int reserve, int itemId)
        {
            if (player.Money <= price || player.Money - reserve <= price)
                return false;
            player.Money -= price;
            presetCharges?.Add((new LegacyFpsEquipmentOrder(itemId, player.Slot, player.Slot, true), price));
            return true;
        }
    }
}
