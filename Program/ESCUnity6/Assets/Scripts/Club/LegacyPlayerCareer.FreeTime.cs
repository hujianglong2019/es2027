using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        private const int HotPotKind = 1, HotPotStressRelief = 30;
        internal const int HotPotPrice = 50, HotPotStamina = 40;
        private const string HotPotReceipt = "calendar:noon:hotpot:receipt";
        internal bool CanVisitFreeTime => Node.id == "calendar:noon:free" || HasCalendarDay && CanVisitEveningCoach;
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
            public string[] hotpotGreeting, hotpotMeal;
            public string hotpotChoice;
        }

        private static readonly Lazy<FreeTimeConfig> FreeTimeSceneSource = new(() => JsonUtility.FromJson<FreeTimeConfig>(
            Resources.Load<TextAsset>("PlayerCareer/FreeTime/scenes").text));
        internal static FreeTimeConfig FreeTime => FreeTimeSceneSource.Value;

        private static IEnumerable<StoryNode> FreeTimeNodes
        {
            get
            {
                for (int i = 0; i < FreeTime.hotpotMeal.Length; i++)
                    yield return new StoryNode
                    {
                        id = HotPotReceipt + ":" + i,
                        text = FreeTime.hotpotMeal[i],
                        next = new[] { i + 1 < FreeTime.hotpotMeal.Length ? HotPotReceipt + ":" + (i + 1) : HotPotReceipt }
                    };
                yield return new StoryNode
                {
                    id = HotPotReceipt,
                    text = $"用餐完成，花费 {HotPotPrice}G，恢复最多 {HotPotStamina} 点行动力并降低最多 {HotPotStressRelief} 点压力。",
                    next = new[] { "calendar:evening:transition" }
                };
            }
        }

        internal bool TryDineAtHotPot()
        {
            if (!IsNoonFreeTime || Money < HotPotPrice)
                return false;
            var next = current;
            RecordNoonRest(ref next, HotPotKind);
            Commit(next, HotPotReceipt + ":0");
            return true;
        }

        private static bool IsHotPotReceipt(string node) => node.StartsWith(HotPotReceipt, StringComparison.Ordinal);
        private int MealSpending => (current.calendar.noonRests ?? Array.Empty<NoonRest>()).Count(rest => rest.kind == HotPotKind) * HotPotPrice;
        private int MealStamina => (current.calendar.noonRests ?? Array.Empty<NoonRest>())
            .Any(rest => rest.day == CareerDayOffset && rest.kind == HotPotKind) ? HotPotStamina : 0;
    }
}
