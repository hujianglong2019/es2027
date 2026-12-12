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
            if (save.may.june.lg.seed != 0)
                return save.may.june.lg.result.playerStress - save.may.june.lg.priorLadderGames * LadderStressCost;
            if (save.may.june.ibox.seed != 0 && (save.eveningPractice.receipts is not { Length: > 0 } afterIBox || afterIBox[^1].dayOffset <= JuneIBoxDay))
                return ApplyPostMatchStoryStress(save, save.may.june.ibox.result.playerStress -
                    save.may.june.ibox.priorLadderGames * LadderStressCost, JuneIBoxDay);
            if (save.may.acGame.seed != 0 && (save.eveningPractice.receipts is not { Length: > 0 } afterAcGame || afterAcGame[^1].dayOffset <= MayAcGameDay))
                return ApplyPostMatchStoryStress(save, save.may.acGame.result.playerStress - save.may.acGame.priorLadderGames * LadderStressCost, MayAcGameDay);
            if (save.may.knockout.seed != 0 &&
                (save.eveningPractice.receipts is not { Length: > 0 } later || later[^1].dayOffset <= MayKnockoutDay))
                return ApplyPostMatchStoryStress(save,
                    save.may.knockout.result.playerStress - save.may.knockout.priorLadderGames * LadderStressCost, MayKnockoutDay);
            if (save.april.preliminary.seed != 0 &&
                (save.eveningPractice.receipts is not { Length: > 0 } all || all[^1].dayOffset <= AprilPrelimDay))
                return ApplyPostMatchStoryStress(save,
                    save.april.preliminary.result.playerStress - save.april.preliminary.priorLadderGames * LadderStressCost, AprilPrelimDay);
            if (save.eveningPractice.receipts is { Length: > 0 } receipts &&
                (save.qualifier.seed == 0 || receipts[^1].dayOffset > QualifierDayOffset))
            {
                var latest = receipts[^1];
                return ApplyPostMatchStoryStress(save, latest.result.playerStress - latest.priorLadderGames * LadderStressCost,
                    latest.dayOffset);
            }
            if (save.qualifier.seed != 0)
                return ApplyPostMatchStoryStress(save, save.qualifier.result.playerStress - save.qualifier.priorLadderGames * LadderStressCost,
                    QualifierDayOffset);
            var opening = IsFollowUpMatchNode(save.node) ? save.eveningPractice.openingResult : save.practiceResult;
            return Mathf.Max(0f, opening.playerStress - BedroomStressRelief);
        }

        private static float ApplyPostMatchStoryStress(Checkpoint save, float stress, int matchDay)
        {
            if (matchDay < InterviewDayOffset)
                stress = ApplyInterviewStress(save, InterviewDayOffset, stress);
            if (matchDay < AprilLiveDay)
                stress = ApplyStreamStress(save, stress);
            if (matchDay < MayInterviewDay)
                stress = ApplyInterviewStress(save, MayInterviewDay, stress);
            if (matchDay < MaySecondInterviewDay)
                stress = ApplyInterviewStress(save, MaySecondInterviewDay, stress);
            if (matchDay < MayStreamDay)
                stress = ApplyMayStreamStress(save, stress);
            if (matchDay < JuneInterviewDay)
                stress = ApplyInterviewStress(save, JuneInterviewDay, stress);
            if (matchDay < FinalInterviewDay)
                stress = ApplyInterviewStress(save, FinalInterviewDay, stress);
            return matchDay < JuneStreamDay ? ApplyStreamStress(save.may.june.stream, stress) : stress;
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
