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

        internal float Stress => !IsThirdDay(Node.id) ? 0f : EveningUnlockedAt(Node.id) || IsThirdEvening(Node.id)
            ? ThirdEveningBaseStress(current) + LadderAccumulatedStress
            : Mathf.Max(0f, OpeningPracticeResult.playerStress -
                (Node.id is "noon3:rest-stress" or "noon3:rest-time" ? BedroomStressRelief : 0f));

        private static float ThirdEveningBaseStress(Checkpoint save)
        {
            // The battle started with all preceding ladder stress. Its actual ending stress
            // replaces that portion; only later ladder settlements add new stress.
            if (save.eveningPractice.receipts is { Length: > 0 } receipts &&
                (save.qualifier.seed == 0 || receipts[^1].dayOffset > QualifierDayOffset))
            {
                var latest = receipts[^1];
                float baseStress = latest.result.playerStress - latest.priorLadderGames * LadderStressCost;
                return latest.dayOffset >= InterviewDayOffset ? baseStress : ApplyInterviewStress(save, baseStress);
            }
            if (save.qualifier.seed != 0)
                return ApplyInterviewStress(save, save.qualifier.result.playerStress - save.qualifier.priorLadderGames * LadderStressCost);
            var opening = IsFollowUpMatchNode(save.node) ? save.eveningPractice.openingResult : save.practiceResult;
            return Mathf.Max(0f, opening.playerStress - BedroomStressRelief);
        }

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
