using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        private const int HotPotStressRelief = 30;
        internal const int MealPrice = 50, MealRecovery = 40;
        internal enum MealKind { None, HotPot, FastFood, Noodles }
        internal bool CanVisitFreeTime => IsNoonFreeTime || CanVisitEveningOutings;
        private bool CanVisitEveningOutings => HasCalendarDay && CanAdvanceEveningCalendar;
        internal bool IsNoonFreeTime => Node.id == "calendar:noon:free" && !InQuiz;

        // Match concrete locations only. Districts are map folders, not saveable rooms.
        private static FreeTimeLocation FreeTimeSite(int scene, int slot, DateTime? date = null) => scene < 1 ? null :
            FreeTime.locations.FirstOrDefault(place => place.id == scene && !string.IsNullOrEmpty(place.image) &&
                place.OpenAt(slot, date));

        private static bool ValidFreeTimeScene(Checkpoint save)
        {
            if (save.freeTimeScene == 0)
                return true;
            int slot = save.node switch
            {
                "calendar:noon:free" => 1,
                "evening3:free" or FriendlyCloseNode => 2,
                _ => 0
            };
            return slot > 0 && save.calendar.dayOffset <= FinalDay &&
                FreeTimeSite(save.freeTimeScene, slot, CareerDateFor(save)) != null;
        }

        internal FreeTimeLocation SavedFreeTimeLocation => CanVisitFreeTime
            ? FreeTimeSite(current.freeTimeScene, IsNoonFreeTime ? 1 : 2, Date) : null;

        // Navigation alone is read-only. A subsequent save in this period captures the location.
        internal void RememberFreeTimeLocation(int scene)
        {
            if (CanVisitFreeTime && FreeTimeSite(scene, IsNoonFreeTime ? 1 : 2, Date) != null)
                current.freeTimeScene = scene;
        }

        [Serializable]
        internal sealed class FreeTimeLocation
        {
            public int id, parent;
            public string label, image;
            // ModSceneManager._scenePositions and the matching UIMap sprites in CareerUI2.
            public int mapX, mapY;
            public string mapIcon, mapBackground;
            public int[] slots;
            internal string DisplayName => FreeTimeCopy(label);

            // A scheduled visitor can open an otherwise closed room (Lu Ming at the café).
            // Keep the pin and the saved location valid while the visitor is speaking too.
            internal bool OpenAt(int slot, DateTime? date) => slots.Contains(slot) ||
                date.HasValue && OriginalNpcCatalog.Value.actors.Any(actor =>
                    actor.visits.Any(visit => visit.At(id, slot, date.Value)));
        }

        [Serializable]
        internal sealed class FreeTimeConfig
        {
            public FreeTimeLocation[] locations;
            public FreeTimeMeal[] meals;
        }

        [Serializable]
        internal sealed class FreeTimeMeal
        {
            public int scene;
            public MealKind kind;
            public string[] greeting, story;
            public string label;
            internal string DisplayName => FreeTimeCopy(label);
            internal string ReceiptId => MealReceipt(kind);
        }

        internal static string FreeTimeCopy(string text) => !LegacyTitleGameSettings.English ? text : text switch
        {
            "烧烤摊" => "Barbecue stand", "网吧" => "Internet café", "训练室" => "Training room",
            "卧室" => "Player dorm", "深夜酒吧" => "Late-night bar", "城市赛场" => "City arena",
            "辣出火火锅店" => "Blazing Hot Pot", "菜多多快餐店" => "Plenty Diner",
            "康帅傅牛肉面馆" => "Master Kang Noodles", "闲适书馆" => "Leisure Books",
            "花花健身馆" => "Bloom Gym", "星光电影院" => "Starlight Cinema",
            "购物广场" => "Shopping plaza", "美食街" => "Food street", "战队基地" => "Team base",
            "单人自助火锅" => "Solo buffet", "工作餐" => "Lunch special", "吃面" => "Beef noodles",
            "辣出火火锅店。" => "Welcome to Blazing Hot Pot.",
            "“最地道的辣，最难忘的味！”" => "Real heat, unforgettable flavor!",
            "单人自助火锅，售价是50G。" => $"Our solo hot pot buffet costs {MealPrice}G.",
            "每周末还有特殊的菜品出售。" => "We also sell special dishes on weekends.",
            "要怎么做呢？" => "What would you like to do?",
            "菜多多快餐店。" => "Welcome to Plenty Diner.",
            "“新鲜多样的菜品，舒适宜人的环境！”" => "Fresh choices in a cozy setting!",
            "如意工作餐，售价是50G。" => $"Our lunch special costs {MealPrice}G.",
            "每周一、三、五还有特殊的盒饭出售。" => "Special lunch boxes are available on Mondays, Wednesdays and Fridays.",
            "康帅傅牛肉面馆。" => "Welcome to Master Kang Noodles.",
            "“爽滑劲道的面条，大块多汁的牛肉！”" => "Springy noodles and juicy chunks of beef!",
            "黄金牛肉面，售价是50G。" => $"Our signature beef noodles cost {MealPrice}G.",
            "每周二、四、五还可以打包特殊的秘制面条。" => "Our special noodles are available to go on Tuesdays, Thursdays and Fridays.",
            "要花一段时间吃面吗？" => "Take some time for a bowl of noodles?",
            "店员很快就将火锅端了上来。" => "The server brings your hot pot right away.",
            "第一口就让你感受到了他们自豪的辣！" => "One bite and you know why they brag about the heat!",
            "这辣刺激的你食欲大开，好像吃的有平常的三倍多……" => "The spice gets your appetite going. You eat three times as much as usual...",
            "你找到了一个座位慢慢吃了起来……" => "You find a seat and take your time over lunch...",
            "今天的菜色非常的和你的口味，不知不觉就吃完了一大碗饭……" => "The food hits the spot. Before you know it, you've finished a big bowl of rice...",
            "面很快端了上来。" => "Your noodles arrive in no time.",
            "面条确实很有弹性，汤也散发着浓郁的香味……" => "The noodles have just the right bite, and the rich broth smells amazing...",
            "天色已经很晚了……" => "It's getting late...",
            "决定返回俱乐部了。" => "You decide to head back to the club.",
            _ => text
        };

        internal static string MealCopy(string node, string original)
        {
            if (!IsMealReceipt(node))
                return original;
            if (!LegacyTitleGameSettings.English)
                return original switch
                {
                    "这辣刺激的你食欲大开，好像吃的有平常的三倍多……" => "辣味让你食欲大开，吃下的东西足有平时的三倍……",
                    "今天的菜色非常的和你的口味，不知不觉就吃完了一大碗饭……" => "今天的菜很合你的口味，不知不觉就吃完了一大碗饭……",
                    _ => original
                };
            foreach (var menu in FreeTime.meals)
            {
                if (node != menu.ReceiptId)
                    continue;
                string effect = menu.kind switch
                {
                    MealKind.HotPot => $"Stress reduced by up to {HotPotStressRelief}.",
                    MealKind.FastFood => "Double hero knowledge from today's matches.",
                    _ => "Double personal XP from today's matches."
                };
                return $"Meal finished. Spent {MealPrice}G and recovered up to {MealRecovery} stamina. {effect}";
            }
            return FreeTimeCopy(original);
        }

        private static readonly Lazy<FreeTimeConfig> FreeTimeSceneSource = new(() => JsonUtility.FromJson<FreeTimeConfig>(
            Resources.Load<TextAsset>("PlayerCareer/FreeTime/scenes").text));
        internal static FreeTimeConfig FreeTime => FreeTimeSceneSource.Value;

        private static IEnumerable<StoryNode> FreeTimeNodes
        {
            get
            {
                foreach (var menu in FreeTime.meals)
                {
                    string receipt = menu.ReceiptId;
                    // The last two lines are spoken back in the restaurant after the meal.
                    int leaving = menu.story.Length - 2;
                    yield return new StoryNode
                    {
                        id = receipt + ":paid", action = "MealPayment", next = new[] { receipt + ":0" }
                    };
                    for (int i = 0; i < menu.story.Length; i++)
                        yield return new StoryNode
                        {
                            id = receipt + ":" + i,
                            text = menu.story[i],
                            action = i < leaving ? "MealDining" : "MealLeaving",
                            next = new[] { i + 1 == leaving ? receipt + ":stamina" :
                                i + 1 < menu.story.Length ? receipt + ":" + (i + 1) : "calendar:evening:transition" }
                        };
                    yield return new StoryNode
                    {
                        id = receipt + ":stamina", action = "MealRecovery", next = new[] { receipt + ":benefit" }
                    };
                    yield return new StoryNode
                    {
                        id = receipt + ":benefit", action = "MealBenefit", next = new[] { receipt + ":" + leaving }
                    };
                    // Older slots may already be at the combined receipt. Never send them back through dinner.
                    string effect = menu.kind switch
                    {
                        MealKind.HotPot => $"并降低最多 {HotPotStressRelief} 点压力",
                        MealKind.FastFood => "，当天比赛的英雄理解奖励翻倍",
                        _ => "，当天比赛获得的个人经验翻倍"
                    };
                    yield return new StoryNode
                    {
                        id = receipt,
                        text = $"用餐完成，花费 {MealPrice}G，恢复最多 {MealRecovery} 点行动力{effect}。",
                        next = new[] { "calendar:evening:transition" }
                    };
                }
            }
        }

        internal bool TryDine(MealKind kind)
        {
            if (!IsNoonFreeTime || InNpcDialogue || Money < MealPrice || kind is < MealKind.HotPot or > MealKind.Noodles)
                return false;
            var next = current;
            RecordNoonRest(ref next, kind);
            Commit(next, MealReceipt(kind) + ":paid");
            return true;
        }

        // The order is already in the journal. Reconstruct only the change visible on each receipt.
        internal int MealStaminaGain => Stamina + LadderSpentStamina -
            MorningStamina(current, CareerDayOffset, ActiveTraining.charged ? ActiveCareerTrainingPlan.stamina : 0);

        private static string MealReceipt(MealKind kind) => kind == MealKind.HotPot
            ? "calendar:noon:hotpot:receipt" : $"calendar:noon:meal:{(int)kind}";

        private static bool IsMealReceipt(string node) => node.StartsWith("calendar:noon:meal:", StringComparison.Ordinal) ||
            node.StartsWith("calendar:noon:hotpot:receipt", StringComparison.Ordinal);

        internal FreeTimeMeal ActiveMeal => IsMealReceipt(current.node)
            ? Array.Find(FreeTime.meals, meal => current.node == meal.ReceiptId ||
                current.node.StartsWith(meal.ReceiptId + ":", StringComparison.Ordinal))
            : null;

        private static int MealSpending(Checkpoint save) =>
            (save.calendar.noonRests ?? Array.Empty<NoonRest>()).Count(rest => rest.kind != MealKind.None) * MealPrice;
        private static MealKind MealOn(Checkpoint save, int day)
        {
            if (HasImportedBaseline(save) && day == ImportDay(save) && !save.imported.startAtNoon)
                return save.imported.eveningMeal;
            var rests = save.calendar.noonRests;
            if (rests == null)
                return MealKind.None;
            return Array.Find(rests, rest => rest.day == day).kind;
        }

        private static int MorningStamina(Checkpoint save, int day, int trainingCost) =>
            HasImportedBaseline(save) && day == ImportDay(save) ? save.imported.stamina : Original.startingStamina - trainingCost;

        private static int StaminaAfterMorning(Checkpoint save, int day, int trainingCost)
        {
            int initial = MorningStamina(save, day, trainingCost);
            if (HasImportedBaseline(save) && day == ImportDay(save) && !save.imported.startAtNoon)
                return initial;
            return Math.Min(Original.startingStamina, initial + (MealOn(save, day) == MealKind.None ? 0 : MealRecovery));
        }
    }
}
