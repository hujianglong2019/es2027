using System;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        private const int MayStreamDay = 43;
        private const int MayStreamTrainingExperience = 400;
        private const string MayStreamPrefix = "may:live:";
        private const string MayStreamTrainingReceipt = MayStreamPrefix + "24";

        [Serializable]
        internal struct MayStreamProgress
        {
            public int route, ladderBaseline, settledRounds;
            public bool trainingPaid;
            public AprilStreamChoice[] choices;
        }

        private bool AdvanceMayStream(AprilStoryNode node, int choice)
        {
            if ((uint)choice >= node.next.Length)
                return false;
            var next = current;
            string destination = node.next[choice];
            switch (node.action)
            {
                case "AprilLiveDecision":
                    next.may.stream.route = choice + 1;
                    if (choice == 1)
                        next.may.stream.ladderBaseline = LadderHistory.Count;
                    break;
                case "AprilLivePerformance":
                    var played = next.may.stream.choices ?? Array.Empty<AprilStreamChoice>();
                    if (played.Length != next.may.stream.settledRounds || played.Length >= 3)
                        return false;
                    // The original draws an unused stage roll before each performance question.
                    UnityEngine.Random.Range(1, 6);
                    // Every authored character attribute is below level 2 on the migrated opening path.
                    int roll = choice == 0 ? 0 : UnityEngine.Random.Range(1, 101);
                    next.may.stream.choices = played.Append(new AprilStreamChoice { choice = choice, roll = roll }).ToArray();
                    if (roll > 40)
                        destination = MayStreamPrefix + "119";
                    break;
                case "AprilLiveFinishRound":
                    destination = node.next[next.may.stream.settledRounds == 3 ? 1 : 0];
                    break;
            }
            Commit(next, destination);
            return true;
        }

        private static bool ApplyMayStreamStoryAction(ref Checkpoint next, AprilStoryNode node)
        {
            if (node.action == "AprilContinue")
                return true;
            if (node.action != "AprilLiveAward")
                return false;
            if (node.id == MayStreamTrainingReceipt)
                next.may.stream.trainingPaid = true;
            else
                next.may.stream.settledRounds++;
            return false;
        }

        private static int MayStreamFans(Checkpoint save) => (save.may.stream.choices ?? Array.Empty<AprilStreamChoice>())
            .Take(save.may.stream.settledRounds).Sum(choice => choice.choice == 0 ? 40 : choice.roll <= 40 ? 100 : 0);

        private static float ApplyMayStreamStress(Checkpoint save, float baseStress)
        {
            int added = (save.may.stream.choices ?? Array.Empty<AprilStreamChoice>()).Take(save.may.stream.settledRounds)
                .Count(choice => choice.roll > 40) * 20;
            if (added == 0)
                return baseStress;
            int ladder = save.may.stream.ladderBaseline * LadderStressCost;
            return Mathf.Clamp(baseStress + ladder + added, 0, QualifierSquad.playerStressLimit) - ladder;
        }

        private static bool ValidMayStream(Checkpoint save)
        {
            var stream = save.may.stream;
            int day = save.calendar.dayOffset;
            var choices = stream.choices ?? Array.Empty<AprilStreamChoice>();
            bool storyNode = save.node.StartsWith(MayStreamPrefix, StringComparison.Ordinal);
            if (day < MayStreamDay || day == MayStreamDay && save.node == "calendar:day:transition")
                return !storyNode && stream.route == 0 && !stream.trainingPaid && stream.settledRounds == 0 &&
                    stream.ladderBaseline == 0 && choices.Length == 0;
            if (day != MayStreamDay && storyNode || stream.route is < 0 or > 2 || stream.ladderBaseline < 0 ||
                stream.ladderBaseline > save.calendar.ladderBaseline || choices.Length > 3 ||
                stream.settledRounds < Math.Max(0, choices.Length - 1) || stream.settledRounds > choices.Length ||
                choices.Any(choice => choice.choice is < 0 or > 5 || (choice.choice == 0 ? choice.roll != 0 : choice.roll is < 1 or > 100)))
                return false;
            if (stream.route != 2 && (choices.Length != 0 || stream.ladderBaseline != 0) ||
                stream.route != 1 && stream.trainingPaid)
                return false;
            if (!storyNode)
                return stream.route == 1 && stream.trainingPaid || stream.route == 2 && stream.settledRounds == 3;
            return save.node switch
            {
                MayStreamPrefix + "6" or MayStreamPrefix + "8" or MayStreamPrefix + "10" => stream.route == 0,
                MayStreamPrefix + "16" or MayStreamPrefix + "18" or MayStreamPrefix + "20" or MayStreamPrefix + "22" =>
                    stream.route == 1 && !stream.trainingPaid,
                MayStreamTrainingReceipt => stream.route == 1 && stream.trainingPaid,
                _ => stream.route == 2
            };
        }
    }
}
