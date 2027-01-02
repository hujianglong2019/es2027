using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        internal enum FoodTrade { Buy, Sell, Gift }
        internal enum FoodMoment { Noon, EveningBeforeMatch, EveningAfterMatch }

        [Serializable]
        internal sealed class RestaurantFood
        {
            public int scene, id, cost, stock, refreshDay;
            public int[] weekdays;
            public string name, description;
            public float stress, spirit;

            internal string DisplayName => LegacyTitleGameSettings.English ? EnglishName : name;
            internal string EnglishServing => (id == 2 ? "a " : "") + EnglishName.ToLowerInvariant();

            private string EnglishName => id switch
            {
                1 => "Calming beef noodles",
                2 => "Deluxe lunch box",
                3 => "Spicy chicken wings",
                _ => name
            };

            internal string DisplayDescription => !LegacyTitleGameSettings.English ? description : id switch
            {
                1 => "Takeout noodles with herbs. Greatly reduces stress and slightly lowers spirit.",
                2 => "A meal for busy days in the city. Moderately reduces stress.",
                3 => "Glossy red wings with a kick. Slightly boosts spirit.",
                _ => description
            };
        }

        [Serializable]
        private sealed class RestaurantCatalog
        {
            public RestaurantFood[] foods;
        }

        [Serializable]
        internal struct FoodReceipt
        {
            public int day, scene, id, count, member, ladderBefore;
            public float spiritDelta;
            public FoodTrade trade;
            public FoodMoment moment;
        }

        private static readonly Lazy<RestaurantFood[]> RestaurantFoods = new(() =>
            JsonUtility.FromJson<RestaurantCatalog>(Resources.Load<TextAsset>("PlayerCareer/FreeTime/restaurant-shops").text).foods);

        internal IReadOnlyList<RestaurantFood> Foods => RestaurantFoods.Value;
        internal static int RestaurantCatalogSize => RestaurantFoods.Value.Length;
        internal bool CanOpenFoodBag => CanVisitFreeTime;

        // The dialogue checks the weekday. The OpenStore action checks remaining stock only after selection.
        internal bool OffersRestaurantSpecial(int scene) => RestaurantFor(scene) is { } food && CanTradeAt(food);
        internal bool CanOpenRestaurant(int scene) => RestaurantFor(scene) is { } food && CanTradeAt(food) && FoodStock(food.id) > 0;
        internal int FoodStock(int id) => FoodFor(id) is { } food
            ? AvailableStock(food, current) : 0;
        internal int FoodCount(int id) => ImportedFoods(current).FirstOrDefault(food => food.id == id).owned + FoodReceipts(current)
            .Where(receipt => receipt.id == id).Sum(receipt => receipt.trade == FoodTrade.Buy ? receipt.count : -receipt.count);
        internal int BuyableFoodCount(int id) => FoodFor(id) is { } food && CanTradeAt(food)
            // The original purchase confirmation appears only when cost is strictly below cash on hand.
            ? Math.Min(FoodStock(id), Math.Max(0, Money - 1) / food.cost) : 0;

        internal bool TryBuyFood(int scene, int id, int quantity)
        {
            var food = FoodFor(id);
            if (quantity <= 0 || food == null || food.scene != scene || quantity > BuyableFoodCount(id))
                return false;
            return SaveFoodTrade(FoodTrade.Buy, scene, food, quantity);
        }

        internal bool TrySellFood(int scene, int id, int quantity)
        {
            bool open = RestaurantFor(scene) is { } restaurant ? CanTradeAt(restaurant) :
                TrainingShopAt(scene) is { } merchant && CanTradeForTraining(merchant);
            if (quantity <= 0 || !open ||
                FoodFor(id) is not { } food || quantity > FoodCount(id))
                return false;
            return SaveFoodTrade(FoodTrade.Sell, scene, food, quantity);
        }

        internal bool TryGiftFood(int id, int member)
        {
            if (!CanUseFood(id, member))
                return false;
            return SaveFoodTrade(FoodTrade.Gift, 0, FoodFor(id), 1, member);
        }

        private bool CanUseFood(int id, int member) => CanOpenFoodBag && FoodFor(id) != null &&
            FoodCount(id) > 0 && (member == 0 || Original.roster.Contains(member));

        // Preview the same receipt as confirmation, including day order and the recipient's spirit cap.
        internal (float Stress, float Spirit)? PreviewFoodUse(int id, int member)
        {
            if (!CanUseFood(id, member))
                return null;
            var next = FoodTradeCheckpoint(FoodTrade.Gift, 0, FoodFor(id), 1, member);
            float stress = member == 0 ? ThirdEveningBaseStress(next) + LadderAccumulatedStress :
                TeammateStressWithFood(next, member);
            return (stress, SpiritWithFood(next, member, FoodSpiritLimit(member)));
        }

        private float FoodSpiritLimit(int member) =>
            CareerMatchAttributes(PracticeMember(member), SettledMemberLevel(member)).SpiritLimit;

        internal (float Stress, float Spirit) FoodRecipientStats(int member) =>
            (MatchOpeningStress(member), MatchOpeningSpirit(member, FoodSpiritLimit(member)));

        private bool SaveFoodTrade(FoodTrade trade, int scene, RestaurantFood food, int count, int member = 0)
        {
            Commit(FoodTradeCheckpoint(trade, scene, food, count, member), current.node);
            return true;
        }

        private Checkpoint FoodTradeCheckpoint(FoodTrade trade, int scene, RestaurantFood food, int count, int member)
        {
            var next = current;
            float delta = 0;
            if (trade == FoodTrade.Gift && food.spirit != 0)
            {
                float limit = FoodSpiritLimit(member);
                float before = MatchOpeningSpirit(member, limit);
                delta = Mathf.Clamp(before + food.spirit, 0f, limit) - before;
            }
            next.calendar.foodReceipts = FoodReceipts(next).Append(new FoodReceipt
            {
                day = CareerDayOffset, scene = scene, id = food.id, count = count, member = member, trade = trade,
                moment = IsNoonFreeTime ? FoodMoment.Noon : current.node == FriendlyCloseNode ? FoodMoment.EveningAfterMatch : FoodMoment.EveningBeforeMatch,
                spiritDelta = delta, ladderBefore = current.ladder.history?.Length ?? 0
            }).ToArray();
            return next;
        }

        private bool CanTradeAt(RestaurantFood food) => IsNoonFreeTime && RestaurantOpenOn(food, CareerDayOffset);
        private static RestaurantFood FoodFor(int id) => RestaurantFoods.Value.FirstOrDefault(food => food.id == id);
        private static RestaurantFood RestaurantFor(int scene) => RestaurantFoods.Value.FirstOrDefault(food => food.scene == scene);
        private static FoodReceipt[] FoodReceipts(Checkpoint save) => save.calendar.foodReceipts ?? Array.Empty<FoodReceipt>();
        private static DayOfWeek CalendarWeekday(int day) => Original.Starts.AddDays(2 + day).DayOfWeek;
        private static bool RestaurantOpenOn(RestaurantFood food, int day) => food.weekdays.Contains((int)CalendarWeekday(day));
        private static int StockPeriod(RestaurantFood food, int day) =>
            day - ((int)CalendarWeekday(day) + 7 - food.refreshDay) % 7;

        private static int AvailableStock(RestaurantFood food, Checkpoint save)
        {
            int day = save.calendar.dayOffset;
            int period = StockPeriod(food, day);
            int previous = ImportDay(save) >= period ? ImportedFoods(save).FirstOrDefault(item => item.id == food.id).sold : 0;
            return food.stock - previous - FoodReceipts(save).Where(receipt => receipt.id == food.id && receipt.trade == FoodTrade.Buy &&
                receipt.day >= period && receipt.day <= day).Sum(receipt => receipt.count);
        }

        private static int FoodCash(Checkpoint save) => FoodReceipts(save).Sum(receipt => receipt.trade switch
        {
            FoodTrade.Buy => -FoodFor(receipt.id).cost * receipt.count,
            FoodTrade.Sell => (FoodFor(receipt.id).cost / 2) * receipt.count,
            _ => 0
        });

        private static IEnumerable<FoodReceipt> FoodGiftsAfter(Checkpoint save, int member, int matchDay) =>
            FoodReceipts(save).Where(receipt => receipt.trade == FoodTrade.Gift && receipt.member == member &&
                (receipt.day > matchDay || receipt.day == matchDay && receipt.moment == FoodMoment.EveningAfterMatch));

        private static bool ValidFoodCounter(FoodReceipt receipt)
        {
            if (RestaurantFor(receipt.scene) is { } restaurant)
                return receipt.moment == FoodMoment.Noon && RestaurantOpenOn(restaurant, receipt.day);
            return receipt.trade == FoodTrade.Sell && (receipt.scene == 1) == (receipt.moment != FoodMoment.Noon) &&
                TrainingMerchantOn(receipt.scene, receipt.day) != null;
        }

        private static TrainingShop TrainingMerchantOn(int scene, int day) =>
            TrainingShops.Value.FirstOrDefault(shop => shop.scene == scene && shop.month == Original.Starts.AddDays(day + 2).Month);

        // Read trait history only after both outings and paid training have been validated.
        private static bool ValidMerchantSales(Checkpoint save)
        {
            foreach (var receipt in FoodReceipts(save))
            {
                if (receipt.trade != FoodTrade.Sell || RestaurantFor(receipt.scene) != null)
                    continue;
                var shop = TrainingMerchantOn(receipt.scene, receipt.day);
                if (shop == null)
                    return false;
                if (shop.CostsFans)
                    continue;
                int trait = shop.requiredTrait;
                int value = (int)OutingTotal(save, OutingEffect.Trait, trait, receipt.day) -
                    TrainingShopTraits(save, trait, receipt.day);
                if (value < TraitLevels[shop.requiredLevel - 1])
                    return false;
            }
            return true;
        }

        private static bool ValidFoodReceipts(Checkpoint save)
        {
            var receipts = FoodReceipts(save);
            if (receipts.Length == 0)
                return true;
            var stock = new Dictionary<(int Food, int Period), int>();
            var bag = new Dictionary<int, int>();
            int lastDay = ImportDay(save), lastLadder = 0;
            foreach (var item in ImportedFoods(save))
            {
                bag[item.id] = item.owned;
                stock[(item.id, StockPeriod(FoodFor(item.id), lastDay))] = item.sold;
            }
            FoodMoment lastMoment = HasImportedBaseline(save) && !save.imported.startAtNoon
                ? FoodMoment.EveningBeforeMatch : FoodMoment.Noon;
            foreach (var receipt in receipts)
            {
                if (receipt.day < FirstPlayableEvening(save) || receipt.day > save.calendar.dayOffset || receipt.day > FinalDay ||
                    receipt.day < lastDay || receipt.day == lastDay && receipt.moment < lastMoment ||
                    (uint)receipt.moment > (uint)FoodMoment.EveningAfterMatch || IsOfficialDay(receipt.day) ||
                    receipt.ladderBefore < lastLadder || receipt.ladderBefore > (save.ladder.history?.Length ?? 0) ||
                    FoodFor(receipt.id) is not { } food || receipt.count <= 0)
                    return false;
                lastDay = receipt.day;
                lastMoment = receipt.moment;
                lastLadder = receipt.ladderBefore;
                if (receipt.trade == FoodTrade.Gift)
                {
                    if (receipt.scene != 0 || receipt.count != 1 ||
                        receipt.member != 0 && !Original.roster.Contains(receipt.member) ||
                        !(receipt.spiritDelta >= Math.Min(0f, food.spirit) && receipt.spiritDelta <= Math.Max(0f, food.spirit)))
                        return false;
                }
                else if (receipt.trade is not (FoodTrade.Buy or FoodTrade.Sell) || receipt.member != 0 || receipt.spiritDelta != 0 ||
                    !ValidFoodCounter(receipt))
                    return false;
                if (receipt.trade == FoodTrade.Buy)
                {
                    var key = (food.id, StockPeriod(food, receipt.day));
                    int bought = stock.GetValueOrDefault(key);
                    if (receipt.scene != food.scene || receipt.count > food.stock - bought)
                        return false;
                    stock[key] = bought + receipt.count;
                    bag[food.id] = bag.GetValueOrDefault(food.id) + receipt.count;
                }
                else
                {
                    int owned = bag.GetValueOrDefault(food.id);
                    if (receipt.count > owned)
                        return false;
                    bag[food.id] = owned - receipt.count;
                }
            }
            return true;
        }
    }
}
