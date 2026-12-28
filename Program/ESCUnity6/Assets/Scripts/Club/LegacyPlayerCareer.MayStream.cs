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

        private const string JuneStreamPrefix = "may:june:live:";
        private const string JuneStreamReceipt = JuneStreamPrefix + "24";
        internal int JuneStreamReward => (int)current.may.june.streamExperience;

        private static bool IsStreamNode(string id) => id.StartsWith(MayStreamPrefix, StringComparison.Ordinal) ||
            id.StartsWith(JuneStreamPrefix, StringComparison.Ordinal);

        private static ref MayStreamProgress StreamAt(ref Checkpoint save) =>
            ref (save.calendar.dayOffset == JuneStreamDay ? ref save.may.june.stream : ref save.may.stream);

        private bool AdvanceMayStream(AprilStoryNode node, int choice)
        {
            if ((uint)choice >= node.next.Length)
                return false;
            var next = current;
            ref var stream = ref StreamAt(ref next);
            string destination = node.next[choice];
            switch (node.action)
            {
                case "AprilLiveDecision":
                    stream.route = choice + 1;
                    if (choice == 1)
                        stream.ladderBaseline = LadderHistory.Count;
                    break;
                case "AprilLivePerformance":
                    var played = stream.choices ?? Array.Empty<AprilStreamChoice>();
                    if (played.Length != stream.settledRounds || played.Length >= 3)
                        return false;
                    // The original draws an unused stage roll before each performance question.
                    UnityEngine.Random.Range(1, 6);
                    // Every authored character attribute is below level 2 on the migrated opening path.
                    int roll = choice == 0 ? 0 : UnityEngine.Random.Range(1, 101);
                    stream.choices = played.Append(new AprilStreamChoice { choice = choice, roll = roll }).ToArray();
                    if (roll > 40)
                        destination = (CareerDayOffset == JuneStreamDay ? JuneStreamPrefix : MayStreamPrefix) + "119";
                    break;
                case "AprilLiveFinishRound":
                    destination = node.next[stream.settledRounds == 3 ? 1 : 0];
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
            ref var stream = ref StreamAt(ref next);
            if (node.id is MayStreamTrainingReceipt or JuneStreamReceipt)
            {
                // The released third stream awards a fraction of the level cost at the time of choice.
                if (node.id == JuneStreamReceipt && !stream.trainingPaid)
                {
                    int level = LevelAfterExperience(OriginalMemberLevel(next, 0), AccumulatedExperience(next, 0));
                    next.may.june.streamExperience = ExperienceForLevel(level) * .85f;
                }
                stream.trainingPaid = true;
            }
            else
                stream.settledRounds++;
            return false;
        }

        private static int MayStreamFans(Checkpoint save) => StreamFansFor(save.may.stream);

        private static int StreamFansFor(MayStreamProgress stream) => (stream.choices ?? Array.Empty<AprilStreamChoice>())
            .Take(stream.settledRounds).Sum(choice => choice.choice == 0 ? 40 : choice.roll <= 40 ? 100 : 0);

        private static float ApplyMayStreamStress(Checkpoint save, float baseStress) =>
            ApplyStreamStress(save.may.stream, baseStress, StressLimitFor(save, MayStreamDay));

        private static float ApplyStreamStress(MayStreamProgress stream, float baseStress, float stressLimit)
        {
            int added = (stream.choices ?? Array.Empty<AprilStreamChoice>()).Take(stream.settledRounds)
                .Count(choice => choice.roll > 40) * 20;
            if (added == 0)
                return baseStress;
            int ladder = stream.ladderBaseline * LadderStressCost;
            return Mathf.Clamp(baseStress + ladder + added, 0, stressLimit) - ladder;
        }

        private static bool ValidMayStream(Checkpoint save)
        {
            var june = save.may.june;
            if (june.stream.trainingPaid ? !(june.streamExperience > 0 && float.IsFinite(june.streamExperience)) : june.streamExperience != 0)
                return false;
            return ValidStream(save, save.may.stream, MayStreamDay, MayStreamPrefix) &&
                ValidStream(save, june.stream, JuneStreamDay, JuneStreamPrefix);
        }

        private static bool ValidStream(Checkpoint save, MayStreamProgress stream, int streamDay, string prefix)
        {
            int day = save.calendar.dayOffset;
            var choices = stream.choices ?? Array.Empty<AprilStreamChoice>();
            bool storyNode = save.node.StartsWith(prefix, StringComparison.Ordinal);
            if (streamDay <= ImportDay(save) || day < streamDay || day == streamDay && save.node == "calendar:day:transition")
                return !storyNode && stream.route == 0 && !stream.trainingPaid && stream.settledRounds == 0 &&
                    stream.ladderBaseline == 0 && choices.Length == 0;
            if (day != streamDay && storyNode || stream.route is < 0 or > 2 || stream.ladderBaseline < 0 ||
                stream.ladderBaseline > save.calendar.ladderBaseline || choices.Length > 3 ||
                stream.settledRounds < Math.Max(0, choices.Length - 1) || stream.settledRounds > choices.Length ||
                choices.Any(choice => choice.choice is < 0 or > 5 || (choice.choice == 0 ? choice.roll != 0 : choice.roll is < 1 or > 100)))
                return false;
            if (stream.route != 2 && (choices.Length != 0 || stream.ladderBaseline != 0) ||
                stream.route != 1 && stream.trainingPaid)
                return false;
            if (!storyNode)
                return stream.route == 1 && stream.trainingPaid || stream.route == 2 && stream.settledRounds == 3;
            return save.node[prefix.Length..] switch
            {
                "6" or "8" or "10" => stream.route == 0,
                "16" or "18" or "20" or "22" =>
                    stream.route == 1 && !stream.trainingPaid,
                "24" => stream.route == 1 && stream.trainingPaid,
                _ => stream.route == 2
            };
        }
    }
}
