using System;
using System.Collections.Generic;
using System.Linq;
using static ESportsClub.Club.LegacyOriginalRecords;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        [Serializable]
        internal struct ImportedFood
        {
            public int id, owned, sold;
        }

        // Names are the saved store keys, not the localized labels. The released
        // career_data bundle assigns good 1 to CHAFINGDISH_STORE and good 3 to NOODLE_STORE.
        private static int FoodStoreGood(string key) => key switch
        {
            "STRINGS.CAREER.SCENES.FOOD_STREET.CHAFINGDISH_STORE" => 1,
            "STRINGS.CAREER.SCENES.FOOD_STREET.FASTFOOD_01_STORE" => 2,
            "STRINGS.CAREER.SCENES.FOOD_STREET.NOODLE_STORE" => 3,
            _ => 0
        };

        private static bool ReadImportedGoods(Row game, ImportedStory initial)
        {
            var inventory = new Dictionary<int, ImportedFood>();
            foreach (var entry in game.Pairs("_bagItems", 256))
            {
                int id = entry.Integer("key");
                int count = entry.Integer("value");
                if (count == 0)
                    continue;
                if (id is >= 90001 and <= 90003)
                {
                    int month = 1 << (id - 90001);
                    if (count != 1 || (initial.ballotMask & month) != 0)
                        return false;
                    initial.ballotMask |= month;
                    continue;
                }
                if (FoodFor(id) == null || count < 0 ||
                    !inventory.TryAdd(id, new ImportedFood { id = id, owned = count }))
                    return false;
            }

            // GetStoreGood removes zeroes from a visited store. No entry for the
            // store itself means it has never opened and still has its full stock.
            foreach (var store in game.Pairs("_stores", 256))
            {
                int id = FoodStoreGood(store.Text("key"));
                if (id == 0)
                    continue;
                if (store.Value("value") is not Row)
                    return false;
                var items = store.Pairs("value", 256).ToArray();
                if (items.Length > 1 || items.Length == 1 && items[0].Integer("key") != id)
                    return false;
                int left = items.Length == 0 ? 0 : items[0].Integer("value");
                var food = FoodFor(id);
                if (left < 0 || left > food.stock)
                    return false;
                var state = inventory.GetValueOrDefault(id);
                state.id = id;
                state.sold = food.stock - left;
                inventory[id] = state;
            }
            initial.foods = inventory.Values.OrderBy(food => food.id).ToArray();

            // Training goods are used immediately. Their cash or fan cost has already
            // been paid, so importing one must not add an entry to the new purchase journal.
            var plans = game.List("_trainPlans", 256).Select(Number).ToHashSet();
            if (!plans.Remove(Training.plan.id))
                return false;
            foreach (var reward in RewardsFromFlags(initial.claimedGoals))
                if (reward.kind == ThirdEveningRewardKind.TrainingPlan && !plans.Remove(reward.itemId))
                    return false;
            var mentors = plans.Where(id => MentorPlan(id) != null).OrderBy(id => id).ToArray();
            initial.mentorPlans = mentors;
            var goods = new HashSet<int>();
            foreach (int plan in plans.Except(mentors))
            {
                if (TrainingOfferForPlan(plan) is not { } offer || !goods.Add(offer.id))
                    return false;
            }
            if (game.Has("_comsumedGoods") && game.List("_comsumedGoods", 256).Select(Number).Any(id => !goods.Contains(id)))
                return false;
            initial.trainingGoods = goods.OrderBy(id => id).ToArray();
            return true;
        }

        private static ImportedFood[] ImportedFoods(Checkpoint save) =>
            HasImportedBaseline(save) ? save.imported.foods ?? Array.Empty<ImportedFood>() : Array.Empty<ImportedFood>();

        private static int[] ImportedTrainingGoods(Checkpoint save) =>
            HasImportedBaseline(save) ? save.imported.trainingGoods ?? Array.Empty<int>() : Array.Empty<int>();

        private static bool ValidImportedGoods(Checkpoint save)
        {
            int day = ImportDay(save);
            var foods = ImportedFoods(save);
            if (foods.Length > RestaurantFoods.Value.Length || foods.Select(food => food.id).Distinct().Count() != foods.Length)
                return false;
            foreach (var item in foods)
            {
                if (FoodFor(item.id) is not { } food || item.owned < 0 || item.sold < 0 || item.sold > food.stock)
                    return false;
                int weeks = (StockPeriod(food, day) - StockPeriod(food, -2)) / 7;
                if (item.owned > food.stock * (weeks + 1))
                    return false;
            }
            var goods = ImportedTrainingGoods(save);
            int month = Original.Starts.AddDays(day + 2).Month;
            return goods.Length == goods.Distinct().Count() &&
                goods.All(id => TrainingOffers.Value.TryGetValue(id, out var entry) && entry.Shop.month <= month);
        }
    }
}
