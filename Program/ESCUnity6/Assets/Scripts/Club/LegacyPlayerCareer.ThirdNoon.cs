using System;
using System.Collections.Generic;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        [Serializable]
        private sealed class ThirdNoonDefinition
        {
            public StoryNode[] story;
        }

        private static ThirdNoonDefinition thirdNoon;

        internal static IReadOnlyList<StoryNode> ThirdNoonNodes => (thirdNoon ??=
            JsonUtility.FromJson<ThirdNoonDefinition>(Resources.Load<TextAsset>("PlayerCareer/Training/third_noon").text)).story;

        private const float BedroomStressRelief = 20f;

        internal float Stress => !IsThirdDay(Node.id) ? 0f : EveningPracticeReceipts.Count > 0
            ? EveningPracticeReceipts[^1].result.playerStress
            : Mathf.Max(0f, OpeningPracticeResult.playerStress -
                (Node.id is "noon3:rest-stress" or "noon3:rest-time" || IsThirdEvening(Node.id) ? BedroomStressRelief : 0f));

        internal bool UseRoomExit()
        {
            if (Node.action != "Bedroom")
                return false;
            Commit(current, Node.next[1]);
            return true;
        }

        internal static bool IsThirdNoon(string node) => node.StartsWith("noon3:", StringComparison.Ordinal);
    }
}
