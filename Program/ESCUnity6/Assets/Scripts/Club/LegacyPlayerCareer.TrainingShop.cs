using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        [Serializable]
        internal sealed class TrainingShop
        {
            public int scene, month, requiredTrait, requiredLevel;
            public string name, merchant, decline;
            public string[] greeting, choices, approved, refused;
            public TrainingOffer[] goods;
            public bool CostsFans => requiredTrait < 0;
            internal string MerchantName => LegacyTitleGameSettings.Localize(merchant, "Stranger");
            internal string DisplayName => !LegacyTitleGameSettings.English ? name : name switch
            {
                "角落的卡座" => "Corner booth",
                "结账吧台" => "Checkout counter",
                "奇怪的自动售货机" => "Strange vending machine",
                "书架后方" => "Behind the shelves",
                "休息区的借阅架" => "Lounge book rack",
                "一个网吧座位上" => "Internet café seat",
                _ => name
            };

            internal string DialogueLine(string[] lines, int index)
            {
                if (!LegacyTitleGameSettings.English)
                    return lines[index].Replace("再来找我把", "再来找我吧")
                        .Replace("方案你想要吗", "方案，你想要吗").Replace("好处哦,呵", "好处哦，呵")
                        .Replace("恩，你的", "嗯，你的");
                if (lines == greeting)
                    return CostsFans
                        ? index == 0 ? "How many fans do you have?" : "Even a huge following won't do you much good. Trade me some fans for something useful. Heh heh…"
                        : index == 0 ? "You know how much a good training plan matters to a pro, right?" : "I've got a special plan. Interested?";
                if (lines == approved)
                    return $"Your {EnglishTraits[requiredTrait]} is high enough. Take a look.";
                if (lines == refused)
                    return index == 0 ? $"Your {EnglishTraits[requiredTrait]} is too low." :
                        $"Come back when your {EnglishTraits[requiredTrait]} reaches level {requiredLevel}. Ha ha!";
                return CostsFans ? "Heh heh… I'll be waiting for you…" : "Heh…";
            }
        }

        [Serializable]
        internal sealed class TrainingOffer
        {
            public int id, price;
            public TrainingPlan plan;
        }

        [Serializable]
        private sealed class TrainingShopCatalog
        {
            public TrainingShop[] shops;
        }

        [Serializable]
        internal struct TrainingShopPurchase
        {
            public int day, good;
        }

        [Serializable]
        internal struct TrainingShopUse
        {
            public int day, plan;
        }

        private static readonly Lazy<TrainingShop[]> TrainingShops = new(() =>
            JsonUtility.FromJson<TrainingShopCatalog>(
                Resources.Load<TextAsset>("PlayerCareer/FreeTime/training-shops").text).shops);
        private static readonly Lazy<IReadOnlyDictionary<int, (TrainingShop Shop, TrainingOffer Offer)>> TrainingOffers =
            new(() => TrainingShops.Value.SelectMany(shop => shop.goods.Select(offer => (Shop: shop, Offer: offer)))
                .ToDictionary(entry => entry.Offer.id));
        private static readonly Lazy<IReadOnlyDictionary<int, TrainingOffer>> TrainingPlansById =
            new(() => TrainingOffers.Value.Values.ToDictionary(entry => entry.Offer.plan.id, entry => entry.Offer));

        internal static int TrainingCatalogSize => TrainingShops.Value.Max(shop => shop.goods.Length);
        internal TrainingShop TrainingShopAt(int scene) => (scene == 1 ? CanVisitEveningOutings : IsNoonFreeTime)
            ? TrainingShops.Value.FirstOrDefault(shop => shop.scene == scene && shop.month == Date.Month) : null;
        internal bool CanTradeForTraining(TrainingShop shop) => shop.CostsFans ||
            TraitValue(current, shop.requiredTrait) >= TraitLevels[shop.requiredLevel - 1];
        internal bool IsTrainingOfferSold(int good) => ImportedTrainingGoods(current).Contains(good) ||
            ShopPurchases(current).Any(purchase => purchase.good == good);
        internal bool CanBuyTraining(TrainingShop shop, TrainingOffer offer) => TrainingShopAt(shop.scene) == shop &&
            CanTradeForTraining(shop) && !IsTrainingOfferSold(offer.id) &&
            (shop.CostsFans ? CareerFans : Money) > offer.price;

        internal bool TryBuyTraining(int scene, int good)
        {
            if (!TrainingOffers.Value.TryGetValue(good, out var entry) || scene != entry.Shop.scene ||
                !CanBuyTraining(entry.Shop, entry.Offer))
                return false;
            var next = current;
            next.calendar.trainingPurchases = ShopPurchases(next).Append(new TrainingShopPurchase
            {
                day = CareerDayOffset, good = good
            }).ToArray();
            Commit(next, current.node);
            return true;
        }

        internal string TrainingPlanClass(TrainingPlan plan) => plan.isAll ? "" :
            (LegacyTitleGameSettings.English ? EnglishTrainingClasses : TrainingHeroClasses)[plan.character];
        private static readonly string[] EnglishTrainingClasses =
            { "", "Fighter", "Mage", "Assassin", "Tank", "Marksman", "Support" };
        private static readonly string[] EnglishTraits = { "Integrity", "Intelligence", "Fitness", "Taste", "Diligence" };
        private static readonly string[] TrainingHeroClasses =
            { "", "战士", "法师", "刺客", "坦克", "射手", "辅助" };

        internal string TrainingPlanTraitCost(TrainingPlan plan) => plan.roleCharacterAbility == 0 ? "" :
            $"- {plan.roleCharacterAbility} {TrainingTraitName(plan)}";

        private static string TrainingTraitName(TrainingPlan plan) =>
            (LegacyTitleGameSettings.English ? EnglishTraits : TraitNames)[plan.roleCharacter];

        internal string TrainingUseCost(TrainingOffer offer)
        {
            var plan = offer.plan;
            if (plan.fans > 0)
            {
                int remaining = CareerFans - offer.price;
                string balance = remaining <= 0 ? "" : LegacyTitleGameSettings.Localize(
                    $"（解锁后剩余 {remaining}）", remaining == 1 ? " (1 fan left after unlock)" : $" ({remaining} fans left after unlock)");
                return LegacyTitleGameSettings.Localize($"{plan.fans} 粉丝", $"{plan.fans} fans") + balance;
            }
            int progress = TraitProgress(current, plan.roleCharacter);
            string trait = TrainingTraitName(plan);
            return LegacyTitleGameSettings.Localize($"{plan.roleCharacterAbility} 点{trait}进度（当前 {progress}）",
                $"{plan.roleCharacterAbility} {trait} points ({progress} available at this level)");
        }
        internal bool CanPayTrainingTrait(TrainingPlan plan) => plan.roleCharacterAbility == 0 ||
            TraitProgress(current, plan.roleCharacter) >= plan.roleCharacterAbility;
        internal bool CanPayTrainingFans(TrainingPlan plan) => plan.fans == 0 || CareerFans >= plan.fans;

        private static TrainingShopPurchase[] ShopPurchases(Checkpoint save) =>
            save.calendar.trainingPurchases ?? Array.Empty<TrainingShopPurchase>();
        private static TrainingShopUse[] ShopUses(Checkpoint save) =>
            save.calendar.paidTraining ?? Array.Empty<TrainingShopUse>();
        private static TrainingOffer TrainingOfferForPlan(int plan) => TrainingPlansById.Value.GetValueOrDefault(plan);
        private static bool RecordsTrainingUse(int id) => id >= 20000 &&
            (TrainingOfferForPlan(id) != null || MentorsByPlan.Value.ContainsKey(id));
        private static int TrainingShopCash(Checkpoint save) => ShopPurchases(save)
            .Select(purchase => TrainingOffers.Value[purchase.good]).Where(entry => !entry.Shop.CostsFans)
            .Sum(entry => entry.Offer.price);
        private static int TrainingShopFans(Checkpoint save, int lastDay) => ShopPurchases(save)
            .Where(purchase => purchase.day <= lastDay).Select(purchase => TrainingOffers.Value[purchase.good])
            .Where(entry => entry.Shop.CostsFans).Sum(entry => entry.Offer.price) +
            ShopUses(save).Where(use => use.day <= lastDay).Sum(use => TrainingPlanFor(use.plan).fans);
        private static int TrainingShopTraits(Checkpoint save, int attribute, int lastDay = int.MaxValue) => ShopUses(save)
            .Where(use => use.day <= lastDay).Select(use => TrainingPlanFor(use.plan))
            .Where(plan => plan.roleCharacter == attribute).Sum(plan => plan.roleCharacterAbility);

        private static bool PurchasedBeforeTraining(Checkpoint save, TrainingOffer offer, int? historyIndex) =>
            ImportedTrainingGoods(save).Contains(offer.id) ||
            ShopPurchases(save).Any(purchase => purchase.good == offer.id && purchase.day < save.calendar.dayOffset &&
                (!historyIndex.HasValue || historyIndex.Value >= TrainingHistoryCount(save, purchase.day + 1)));

        private static bool ValidTrainingPurchases(Checkpoint save)
        {
            if (!ValidMentorAwards(save))
                return false;
            int lastDay = ImportDay(save);
            var bought = new HashSet<int>(ImportedTrainingGoods(save));
            foreach (var purchase in ShopPurchases(save))
            {
                if (purchase.day < FirstPlayableEvening(save) || purchase.day < lastDay || purchase.day > save.calendar.dayOffset ||
                    purchase.day > FinalDay || IsOfficialDay(purchase.day) || !bought.Add(purchase.good) ||
                    !TrainingOffers.Value.TryGetValue(purchase.good, out var entry) ||
                    purchase.day == 0 && entry.Shop.scene != 1 ||
                    Original.Starts.AddDays(purchase.day + 2).Month != entry.Shop.month)
                    return false;
                lastDay = purchase.day;
            }

            var history = save.calendar.priorTrainingPlans ?? Array.Empty<int>();
            int recorded = 0;
            lastDay = 0;
            int paidChoices = history.Count(RecordsTrainingUse);
            bool activePaid = save.calendar.training.charged && RecordsTrainingUse(save.calendar.training.plan);
            var uses = ShopUses(save);
            if (uses.Length != paidChoices + (activePaid ? 1 : 0))
                return false;
            foreach (var use in uses)
            {
                if (use.day <= lastDay || use.day > save.calendar.dayOffset || use.day > FinalDay)
                    return false;
                if (TrainingOfferForPlan(use.plan) is { } offer)
                {
                    if (!(ImportedTrainingGoods(save).Contains(offer.id) && use.day > ImportDay(save)) &&
                        !ShopPurchases(save).Any(purchase => purchase.good == offer.id && purchase.day < use.day))
                        return false;
                }
                else if (!HasMentorPlan(save, use.plan, use.day))
                    return false;
                int index = TrainingHistoryCount(save, use.day);
                if (use.day == save.calendar.dayOffset
                    ? !activePaid || save.calendar.training.plan != use.plan
                    : TrainingHistoryCount(save, use.day + 1) == index || (uint)index >= history.Length ||
                        index < recorded || history[index] != use.plan)
                    return false;
                recorded = index + 1;
                lastDay = use.day;
            }
            return true;
        }
    }
}
