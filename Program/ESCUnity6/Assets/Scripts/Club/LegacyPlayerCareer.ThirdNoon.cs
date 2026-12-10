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

        internal static bool IsThirdNoon(string node) => node.StartsWith("noon3:", StringComparison.Ordinal);
    }
}
