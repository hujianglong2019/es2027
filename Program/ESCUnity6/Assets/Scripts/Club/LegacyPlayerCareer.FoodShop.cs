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
        internal bool CanOpenFoodBag => CanVisitFreeTime;

        internal bool CanOpenRestaurant(int scene) => RestaurantFor(scene) is { } food && CanTradeAt(food) && FoodStock(food.id) > 0;
        internal int FoodStock(int id) => FoodFor(id) is { } food
            ? AvailableStock(food, CareerDayOffset, FoodReceipts(current)) : 0;
        internal int FoodCount(int id) => FoodReceipts(current)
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
            if (quantity <= 0 || RestaurantFor(scene) is not { } restaurant || !CanTradeAt(restaurant) ||
                FoodFor(id) is not { } food || quantity > FoodCount(id))
                return false;
            return SaveFoodTrade(FoodTrade.Sell, scene, food, quantity);
        }

        internal bool TryGiftFood(int id, int member)
        {
            if (!CanOpenFoodBag || FoodFor(id) is not { } food || FoodCount(id) <= 0 ||
                member != 0 && !Original.roster.Contains(member))
                return false;
            return SaveFoodTrade(FoodTrade.Gift, 0, food, 1, member);
        }

        private bool SaveFoodTrade(FoodTrade trade, int scene, RestaurantFood food, int count, int member = 0)
        {
            var next = current;
            float delta = 0;
            if (trade == FoodTrade.Gift && food.spirit != 0)
            {
                float limit = CareerMatchAttributes(PracticeMember(member), SettledMemberLevel(member)).SpiritLimit;
                float before = MatchOpeningSpirit(member, limit);
                delta = Mathf.Clamp(before + food.spirit, 0f, limit) - before;
            }
            next.calendar.foodReceipts = FoodReceipts(next).Append(new FoodReceipt
            {
                day = CareerDayOffset, scene = scene, id = food.id, count = count, member = member, trade = trade,
                moment = IsNoonFreeTime ? FoodMoment.Noon : current.node == FriendlyCloseNode ? FoodMoment.EveningAfterMatch : FoodMoment.EveningBeforeMatch,
                spiritDelta = delta, ladderBefore = current.ladder.history?.Length ?? 0
            }).ToArray();
            Commit(next, current.node);
            return true;
        }

        private bool CanTradeAt(RestaurantFood food) => IsNoonFreeTime && RestaurantOpenOn(food, CareerDayOffset);
        private static RestaurantFood FoodFor(int id) => RestaurantFoods.Value.FirstOrDefault(food => food.id == id);
        private static RestaurantFood RestaurantFor(int scene) => RestaurantFoods.Value.FirstOrDefault(food => food.scene == scene);
        private static FoodReceipt[] FoodReceipts(Checkpoint save) => save.calendar.foodReceipts ?? Array.Empty<FoodReceipt>();
        private static DayOfWeek CalendarWeekday(int day) => Original.Starts.AddDays(2 + day).DayOfWeek;
        private static bool RestaurantOpenOn(RestaurantFood food, int day) => food.weekdays.Contains((int)CalendarWeekday(day));
        private static int StockPeriod(RestaurantFood food, int day) =>
            day - ((int)CalendarWeekday(day) + 7 - food.refreshDay) % 7;

        private static int AvailableStock(RestaurantFood food, int day, IEnumerable<FoodReceipt> receipts)
        {
            int period = StockPeriod(food, day);
            return food.stock - receipts.Where(receipt => receipt.id == food.id && receipt.trade == FoodTrade.Buy &&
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

        private static bool ValidFoodReceipts(Checkpoint save)
        {
            var receipts = FoodReceipts(save);
            if (receipts.Length == 0)
                return true;
            var stock = new Dictionary<(int Food, int Period), int>();
            var bag = new Dictionary<int, int>();
            int lastDay = 0, lastLadder = 0;
            FoodMoment lastMoment = FoodMoment.Noon;
            foreach (var receipt in receipts)
            {
                if (receipt.day < 1 || receipt.day > save.calendar.dayOffset || receipt.day > FinalDay ||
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
                    receipt.moment != FoodMoment.Noon || RestaurantFor(receipt.scene) is not { } restaurant ||
                    !RestaurantOpenOn(restaurant, receipt.day))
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
