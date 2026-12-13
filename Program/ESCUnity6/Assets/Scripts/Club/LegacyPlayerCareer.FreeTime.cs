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
        internal bool IsNoonFreeTime => Node.id == "calendar:noon:free";

        [Serializable]
        internal sealed class FreeTimeLocation
        {
            public int id, parent;
            public string label, image;
            public int[] slots;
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
                    string receipt = MealReceipt(menu.kind);
                    for (int i = 0; i < menu.story.Length; i++)
                        yield return new StoryNode
                        {
                            id = receipt + ":" + i,
                            text = menu.story[i],
                            next = new[] { i + 1 < menu.story.Length ? receipt + ":" + (i + 1) : receipt }
                        };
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
            if (!IsNoonFreeTime || Money < MealPrice || kind is < MealKind.HotPot or > MealKind.Noodles)
                return false;
            var next = current;
            RecordNoonRest(ref next, kind);
            Commit(next, MealReceipt(kind) + ":0");
            return true;
        }

        private static string MealReceipt(MealKind kind) => kind == MealKind.HotPot
            ? "calendar:noon:hotpot:receipt" : $"calendar:noon:meal:{(int)kind}";

        private static bool IsMealReceipt(string node) => node.StartsWith("calendar:noon:meal:", StringComparison.Ordinal) ||
            node.StartsWith("calendar:noon:hotpot:receipt", StringComparison.Ordinal);

        private static int MealSpending(Checkpoint save) =>
            (save.calendar.noonRests ?? Array.Empty<NoonRest>()).Count(rest => rest.kind != MealKind.None) * MealPrice;
        private static MealKind MealOn(Checkpoint save, int day)
        {
            var rests = save.calendar.noonRests;
            if (rests == null)
                return MealKind.None;
            return Array.Find(rests, rest => rest.day == day).kind;
        }
        private static int StaminaAfterMorning(Checkpoint save, int day, int trainingCost) =>
            Math.Min(Original.startingStamina, Original.startingStamina - trainingCost +
                (MealOn(save, day) == MealKind.None ? 0 : MealRecovery));
    }
}
