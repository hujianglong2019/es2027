using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        private const int AprilLiveDay = 15, AprilPrelimDay = 19;
        private const string AprilPrefix = "april:";
        private const string AprilPrelimPrefix = "april:prelim:";
        private const string AprilLivePrefix = "april:live:";
        private static readonly int[] EarlyTrainingDays = { 2, 4 };
        private const string EarlyTrainingPrefix = "april:early-training:";
        private static readonly int[] SpecialTrainingDays = { 10, 14, 17 };

        [Serializable]
        internal struct AprilProgress
        {
            public int[] trainingAwards, earlyTrainingAwards;
            public int streamRoute, streamLadderBaseline, streamSettledRounds;
            public bool streamTrainingPaid;
            public AprilStreamChoice[] streamChoices;
            public int dinnerCompanion;
            public QualifierProgress preliminary;
        }

        [Serializable]
        internal struct AprilStreamChoice
        {
            public int choice, roll;
        }

        [Serializable]
        internal sealed class AprilStoryNode : StoryNode
        {
            public int scene, award;
            public bool blackout, stress;
        }

        [Serializable]
        private sealed class AprilScheduleDay
        {
            public int offset;
            public string entry, exercise;
            public bool train;
        }

        [Serializable]
        private sealed class AprilScheduleDefinition
        {
            public AprilScheduleDay[] days, earlyDays;
            public AprilStoryNode[] story;
        }

        private static readonly Lazy<AprilScheduleDefinition> AprilScheduleSource = new(() => JsonUtility.FromJson<AprilScheduleDefinition>(
            Resources.Load<TextAsset>("PlayerCareer/Training/april_schedule").text));
        private static IEnumerable<StoryNode> AprilStoryNodes => AprilScheduleSource.Value.story;
        private static AprilScheduleDay AprilDay(int offset)
        {
            if (offset <= SalaryDayOffset)
                return AprilScheduleSource.Value.earlyDays.FirstOrDefault(day => day.offset == offset);
            int index = offset - SalaryDayOffset - 1;
            return (uint)index < Schedule.Value.Length ? Schedule.Value[index] : null;
        }
        private static bool IsAprilStory(string node) => node.StartsWith(AprilPrefix, StringComparison.Ordinal);
        internal bool IsAprilNarrative => Node is AprilStoryNode;
        internal int AprilCompanionRelation(int memberId) =>
            memberId > 0 && current.april.dinnerCompanion == memberId ? 20 : 0;
        private static bool AprilTrainingDay(int offset) => offset == SalaryDayOffset || AprilDay(offset)?.train == true;
        private static int PriorCalendarTrainingCount(int offset) => Math.Min(offset - 1, CareerCalendar.authoredDays.Length) +
            (offset > SalaryDayOffset ? 1 : 0) + Schedule.Value.Count(day => day.train && day.offset < offset);

        internal float AprilTrainingReward(int memberId) => ActiveCareerTrainingPlan.exp * (1f +
            (HasEarlyTrainingAward(current, CareerDayOffset, memberId) || HasAprilTrainingAward(current, CareerDayOffset, memberId) ||
                HasMayTrainingAward(current, CareerDayOffset, memberId) ? .8f : 0f));

        private static bool HasEarlyTrainingAward(Checkpoint save, int day, int member)
        {
            int index = Array.IndexOf(EarlyTrainingDays, day);
            return index >= 0 && save.april.earlyTrainingAwards is { Length: 2 } awards &&
                (awards[index] & (1 << member)) != 0;
        }

        private static bool HasAprilTrainingAward(Checkpoint save, int day, int member)
        {
            int index = Array.IndexOf(SpecialTrainingDays, day);
            return index >= 0 && save.april.trainingAwards is { Length: 3 } &&
                (save.april.trainingAwards[index] & (1 << member)) != 0;
        }

        private static float EarlyTrainingExperience(Checkpoint save, int member) =>
            BoostedTrainingExperience(save, member, EarlyTrainingDays, HasEarlyTrainingAward);

        private static float AprilExperience(Checkpoint save, int member)
        {
            return BoostedTrainingExperience(save, member, SpecialTrainingDays, HasAprilTrainingAward) +
                (member == 0 && save.april.streamTrainingPaid ? 40f : 0f);
        }

        private static float BoostedTrainingExperience(Checkpoint save, int member, int[] days,
            Func<Checkpoint, int, int, bool> hasAward) =>
            days.Where(day => (day < save.calendar.dayOffset || day == save.calendar.dayOffset && save.calendar.training.settled)
                    && hasAward(save, day, member))
                .Sum(day => day == save.calendar.dayOffset ? CalendarTrainingPlan(save.calendar).exp :
                    PriorTrainingPlan(save.calendar, PriorCalendarTrainingCount(day)).exp) * .8f;

        private static int StreamFans(Checkpoint save) => (save.april.streamChoices ?? Array.Empty<AprilStreamChoice>())
            .Take(save.april.streamSettledRounds).Sum(choice => choice.choice == 0 ? 40 : choice.roll <= 40 ? 100 : 0);

        private static int StreamStress(Checkpoint save) => (save.april.streamChoices ?? Array.Empty<AprilStreamChoice>())
            .Take(save.april.streamSettledRounds).Count(choice => choice.choice > 0 && choice.roll > 40) * 20;

        private static float ApplyStreamStress(Checkpoint save, float baseStress)
        {
            int added = StreamStress(save);
            if (added == 0)
                return baseStress;
            int ladder = save.april.streamLadderBaseline * LadderStressCost;
            return Mathf.Clamp(baseStress + ladder + added, 0, StressLimitFor(save, AprilLiveDay)) - ladder;
        }

        private bool AdvanceApril(AprilStoryNode node, int choice)
        {
            if (IsStreamNode(node.id))
                return AdvanceMayStream(node, choice);
            if (IsMayExamNode(node.id))
                return AdvanceMayExam(node, choice);
            if (node.action == "AprilPrelimNextDay")
                return AdvanceCalendarDay();
            if ((uint)choice >= node.next.Length)
                return false;
            var next = current;
            string destination = node.next[choice];
            switch (node.action)
            {
                case "AprilTrainingExercise":
                    destination = AprilDay(CareerDayOffset).exercise;
                    break;
                case "AprilLiveDecision":
                    next.april.streamRoute = choice + 1;
                    if (choice == 1)
                        next.april.streamLadderBaseline = LadderHistory.Count;
                    break;
                case "AprilLivePerformance":
                    var played = next.april.streamChoices ?? Array.Empty<AprilStreamChoice>();
                    if (played.Length != next.april.streamSettledRounds || played.Length >= 3)
                        return false;
                    // The authored graph draws a separate stage roll before each question.
                    UnityEngine.Random.Range(1, 6);
                    int roll = choice == 0 ? 0 : UnityEngine.Random.Range(1, 101);
                    next.april.streamChoices = played.Append(new AprilStreamChoice { choice = choice, roll = roll }).ToArray();
                    if (roll > 40)
                        destination = AprilLivePrefix + "119";
                    break;
                case "AprilLiveFinishRound":
                    destination = node.next[next.april.streamSettledRounds >= 3 ? 1 : 0];
                    break;
            }

            if (node.id.StartsWith("may:ladder:", StringComparison.Ordinal) && destination == "evening3:free")
                UnlockMayLadder(ref next);
            if (node.id.StartsWith("may:june:ladder:", StringComparison.Ordinal) && destination == "evening3:free")
                UnlockJuneLadder(ref next);
            if (destination == FinalLineup)
                return BeginFinal();
            if (destination == JuneIBoxLineup)
                return BeginJuneIBox();
            if (destination == MayAcGameLineup)
                return BeginMayAcGame();
            if (destination == MayKnockoutLineup)
                return BeginMayKnockout();
            if (story[destination].action is "MayKnockoutNextDay" or "MayAcGameNextDay" or "JuneIBoxNextDay")
                return AdvanceCalendarDay(next);
            if (destination == "april:prelim:lineup")
                return BeginAprilPreliminary();
            if (story[destination] is AprilStoryNode { action: "AprilPrelimRelations" } dinner)
            {
                next.april.dinnerCompanion = dinner.award;
                return AdvanceCalendarDay(next);
            }
            if (destination == "april:prelim:next")
                return AdvanceCalendarDay(next);
            Commit(next, destination);
            return true;
        }

        private bool ApplyAprilStoryAction(ref Checkpoint next, string destination)
        {
            if (story[destination] is not AprilStoryNode node)
                return false;
            if (IsStreamNode(destination))
                return ApplyMayStreamStoryAction(ref next, node);
            if (IsMayStory(destination))
                return ApplyMayStoryAction(ref next, node);
            if (node.action == "AprilContinue")
                return true;
            if (node.action == "AprilEarlyTrainingBonus")
            {
                int index = Array.IndexOf(EarlyTrainingDays, next.calendar.dayOffset);
                var previous = next.april.earlyTrainingAwards;
                var history = previous?.Length == EarlyTrainingDays.Length ? (int[])previous.Clone() : new int[EarlyTrainingDays.Length];
                history[index] |= node.award;
                next.april.earlyTrainingAwards = history;
                return true;
            }
            if (node.action == "AprilTrainingBonus")
            {
                int index = Array.IndexOf(SpecialTrainingDays, next.calendar.dayOffset);
                var history = next.april.trainingAwards is not { Length: 3 } ? new int[3] : (int[])next.april.trainingAwards.Clone();
                history[index] = node.award;
                next.april.trainingAwards = history;
                return true;
            }
            if (node.action != "AprilLiveAward")
                return false;
            if (node.id == AprilLivePrefix + "24")
                next.april.streamTrainingPaid = true;
            else
                next.april.streamSettledRounds++;
            // Stress has its own original numeric popup. Fans gain silently between authored lines.
            return !node.stress;
        }

        private static bool ValidApril(Checkpoint save)
        {
            var april = save.april;
            int date = save.calendar.dayOffset;
            if (april.earlyTrainingAwards is { Length: > 0 } earlyAwards)
            {
                const int player = 1, teammate = 1 << 18;
                if (earlyAwards.Length != EarlyTrainingDays.Length ||
                    (earlyAwards[0] & ~(player | teammate)) != 0 || earlyAwards[0] == (player | teammate) ||
                    (earlyAwards[1] & ~(player | teammate)) != 0)
                    return false;
                for (int index = 0; index < earlyAwards.Length; index++)
                    if (earlyAwards[index] != 0 && date < EarlyTrainingDays[index])
                        return false;
            }
            if (date <= SalaryDayOffset)
                return (!IsAprilStory(save.node) || save.node.StartsWith(EarlyTrainingPrefix, StringComparison.Ordinal) ||
                    save.node is "april:training:start02" or "april:training:start03") &&
                    (april.trainingAwards?.Length ?? 0) == 0 &&
                    april.streamRoute == 0 && april.streamLadderBaseline == 0 && april.streamSettledRounds == 0 &&
                    !april.streamTrainingPaid && (april.streamChoices?.Length ?? 0) == 0 && april.dinnerCompanion == 0;
            if (april.trainingAwards is { Length: > 0 } awards)
            {
                if (awards.Length != SpecialTrainingDays.Length)
                    return false;
                for (int i = 0; i < awards.Length; i++)
                {
                    int allowedDay = SpecialTrainingDays[i];
                    if (awards[i] == 0)
                    {
                        if (date > allowedDay || date == allowedDay && save.calendar.training.charged)
                            return false;
                        continue;
                    }
                    string exercise = AprilDay(allowedDay).exercise;
                    string prefix = exercise[..exercise.LastIndexOf(':')];
                    if (date < allowedDay || !AprilScheduleSource.Value.story.Any(node =>
                        node.id.StartsWith(prefix, StringComparison.Ordinal) && node.action == "AprilTrainingBonus" && node.award == awards[i]))
                        return false;
                }
            }
            else if (date > SpecialTrainingDays[0] || date == SpecialTrainingDays[0] && save.calendar.training.charged)
                return false;

            if (april.dinnerCompanion != 0 && (date < AprilPrelimDay || april.dinnerCompanion is not (17 or 18 or 21) ||
                april.preliminary.seed == 0 || !april.preliminary.result.Won))
                return false;
            var choices = april.streamChoices ?? Array.Empty<AprilStreamChoice>();
            if (date < AprilLiveDay)
                return april.streamRoute == 0 && !april.streamTrainingPaid && april.streamLadderBaseline == 0 &&
                    april.streamSettledRounds == 0 && choices.Length == 0;
            if (april.streamRoute is < 0 or > 2 || april.streamLadderBaseline < 0 ||
                april.streamLadderBaseline > save.calendar.ladderBaseline ||
                april.streamSettledRounds < 0 || april.streamSettledRounds > choices.Length || choices.Length > 3 ||
                choices.Any(choice => choice.choice is < 0 or > 5 || (choice.choice == 0 ? choice.roll != 0 : choice.roll is < 1 or > 100)))
                return false;
            if (april.streamRoute != 2 && (choices.Length != 0 || april.streamLadderBaseline != 0) ||
                april.streamRoute != 1 && april.streamTrainingPaid)
                return false;
            return date == AprilLiveDay && (save.node == "calendar:day:transition" ||
                save.node.StartsWith(AprilLivePrefix, StringComparison.Ordinal)) ||
                (april.streamRoute == 1 && april.streamTrainingPaid || april.streamRoute == 2 && april.streamSettledRounds == 3);
        }
    }
}
