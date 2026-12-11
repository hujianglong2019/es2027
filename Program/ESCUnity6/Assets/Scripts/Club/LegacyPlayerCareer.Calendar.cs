using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        internal const int DailyFriendlyAllowance = 1;

        [Serializable]
        internal struct CareerCalendarProgress
        {
            public int dayOffset, ladderBaseline, trainingReward;
            public TrainingProgress training;
            public bool friendlyReserved;
            public int[] priorTrainingHeroes;
            public CoachProgress coach;
        }

        [Serializable]
        private sealed class CalendarDefinition
        {
            public string[] authoredDays;
            public StoryNode[] story;
        }

        private static CalendarDefinition calendarDefinition;
        private static CalendarDefinition CareerCalendar => calendarDefinition ??= JsonUtility.FromJson<CalendarDefinition>(
            Resources.Load<TextAsset>("PlayerCareer/Training/career_calendar").text);
        private static IEnumerable<StoryNode> CalendarNodes => CareerCalendar.story;
        private static bool IsCareerCalendarNode(string node) => node.StartsWith("calendar:", StringComparison.Ordinal);
        private const string FriendlyOpponentNode = "calendar:friendly:opponents";
        private const string FriendlyCloseNode = "calendar:friendly:close";
        private static bool CalendarEveningState(string node) => node is FriendlyOpponentNode or FriendlyCloseNode;
        internal static bool IsCalendarEvening(string node) => CalendarEveningState(node) || node == "calendar:evening:transition";

        internal bool HasCalendarDay => current.calendar.dayOffset > 0;
        internal int CareerDayOffset => current.calendar.dayOffset;
        internal int CalendarLadderBaseline => current.calendar.ladderBaseline;
        internal TrainingProgress CalendarTraining => current.calendar.training;
        internal bool CanVisitEveningCoach => Node.id == "evening3:free" && !HasPendingLadder && !HasPendingSettlementAllocation;
        internal bool CanAdvanceEveningCalendar => (Node.id is "evening3:free" or FriendlyCloseNode) &&
            !HasPendingLadder && !HasPendingSettlementAllocation && (CareerDayOffset < QualifierDayOffset ||
                CareerDayOffset >= QualifierWeekendOffset && CareerDayOffset < AprilPrelimDay ||
                CareerDayOffset >= AprilAfterPrelimDay && CareerDayOffset < MayKnockoutDay ||
                CareerDayOffset > MayKnockoutDay && CareerDayOffset < MayAcGameDay);
        internal int DailyPracticeRemaining => current.calendar.friendlyReserved || IsEveningPractice ||
            EveningPracticeReceipts.Any(receipt => receipt.dayOffset == CareerDayOffset) ? 0 : DailyFriendlyAllowance;

        internal bool TryOpenEveningPracticeOpponents()
        {
            if (!CanVisitEveningCoach || DailyPracticeRemaining == 0)
                return false;
            var next = current;
            next.calendar.friendlyReserved = true;
            Commit(next, FriendlyOpponentNode);
            return true;
        }

        internal static DateTime CareerDateFor(Checkpoint save) => save.calendar.dayOffset > 0
            ? Original.Starts.AddDays(2 + save.calendar.dayOffset) : DateFor(save.node);

        internal bool TryAdvanceEveningCalendar()
        {
            if (!CanAdvanceEveningCalendar)
                return false;
            return AdvanceCalendarDay();
        }

        private bool TryAdvanceQualifierNextDay() =>
            CareerDayOffset == QualifierDayOffset &&
            QualifiedForPreliminaries && AdvanceCalendarDay();

        private bool AdvanceCalendarDay() => AdvanceCalendarDay(current);

        private bool AdvanceCalendarDay(Checkpoint next)
        {
            var previousDays = next.calendar.priorTrainingHeroes ?? Array.Empty<int>();
            if (next.calendar.training.settled)
                next.calendar.priorTrainingHeroes = previousDays.Append(next.calendar.training.hero).ToArray();
            next.calendar.dayOffset++;
            next.calendar.training = default;
            next.calendar.ladderBaseline = LadderHistory.Count;
            Commit(next, "calendar:day:transition");
            return true;
        }

        internal bool TryContinueCareerCalendarTransition()
        {
            if (Node.action != "CareerCalendarTransition")
                return false;
            if (Node.id == "calendar:day:transition" && IsInterviewDay(CareerDayOffset))
                return StartCareerInterview();
            string next = Node.id switch
            {
                "calendar:day:transition" when CareerDayOffset == QualifierDayOffset => QualifierMorning,
                "calendar:day:transition" when CareerDayOffset == QualifierWeekendOffset => "qualifier:next-morning",
                "calendar:day:transition" when IsSalaryDay(CareerDayOffset) => SalaryMorning,
                "calendar:day:transition" when CareerDayOffset > SalaryDayOffset => AprilDay(CareerDayOffset)?.entry,
                "calendar:day:transition" => CareerCalendar.authoredDays[CareerDayOffset - 1],
                "qualifier:win:noon" => "qualifier:win:noon:story",
                "april:prelim:noon" => "april:prelim:meal:6",
                MayKnockoutPrefix + "noon" => MayKnockoutPrefix + "meal:6",
                MayAcGamePrefix + "noon" => MayAcGamePrefix + "meal:6",
                "calendar:noon:transition" => "calendar:noon:free",
                "calendar:evening:transition" when CareerDayOffset == MayInterviewDay => MayLadderEntry,
                "calendar:evening:transition" => "evening3:free",
                _ => null
            };
            if (next == null)
                return false;
            Commit(current, next);
            return true;
        }

        internal bool TryAdvanceCalendarTrainingAward()
        {
            if (Node.action != "CalendarTrainingAward" || current.calendar.dayOffset != 1 || current.calendar.trainingReward != 0)
                return false;
            int winner = Node.id switch
            {
                "calendar:digB:22" => 0,
                "calendar:digB:30" => 18,
                "calendar:digB:39" => 21,
                _ => -1
            };
            if (winner < 0)
                return false;
            var next = current;
            next.calendar.trainingReward = winner + 1;
            Commit(next, Node.next.Single());
            return true;
        }

        private void CommitCalendarTraining(TrainingProgress session, string destination, AllocationSource allocation)
        {
            var next = current;
            next.calendar.training = session;
            if (destination == "calendar:train:start02" && next.calendar.dayOffset != 1)
                destination = AprilDay(next.calendar.dayOffset)?.exercise != null ? "april:training:start02" : "calendar:train:common02";
            Commit(next, destination, allocation);
        }

        private static void ChargeCalendarTraining(ref Checkpoint next, string destination)
        {
            if (destination == "calendar:train:result")
                next.calendar.training.charged = true;
        }

        private static float CalendarTrainingExperience(CareerCalendarProgress calendar, int memberId)
        {
            int days = (calendar.priorTrainingHeroes?.Length ?? 0) + (calendar.training.settled ? 1 : 0);
            return days * Training.plan.exp + (calendar.trainingReward == memberId + 1 ? 20 : 0);
        }

        private int CalendarTrainingUnderstanding(int heroId) => CalendarTrainingUnderstanding(current, heroId);

        private static int CalendarTrainingUnderstanding(Checkpoint save, int heroId) =>
            (save.calendar.priorTrainingHeroes?.Count(hero => hero == heroId) ?? 0) * Training.plan.understand +
            (save.calendar.training.settled && save.calendar.training.hero == heroId ? Training.plan.understand : 0);

        private static bool ValidCareerCalendar(Checkpoint save)
        {
            var calendar = save.calendar;
            var history = calendar.priorTrainingHeroes ?? Array.Empty<int>();
            if (!ValidCoach(save) || save.node == FriendlyOpponentNode && !calendar.friendlyReserved ||
                calendar.friendlyReserved && save.node != FriendlyOpponentNode && !IsEveningPracticeNode(save.node))
                return false;
            if (calendar.dayOffset == 0)
                return !IsQualifierStory(save.node) && (!IsCareerCalendarNode(save.node) || CalendarEveningState(save.node)) &&
                    calendar.ladderBaseline == 0 && calendar.trainingReward == 0 && history.Length == 0 &&
                    calendar.training.Equals(default(TrainingProgress));

            if (calendar.dayOffset < 1 || calendar.dayOffset > MayCalendarLastDay ||
                calendar.ladderBaseline < 0 || calendar.ladderBaseline > (save.ladder.history?.Length ?? 0) ||
                calendar.trainingReward is not (0 or 1 or 19 or 22) || calendar.dayOffset > 1 && calendar.trainingReward == 0 ||
                history.Length != PriorCalendarTrainingCount(calendar.dayOffset) ||
                history.Any(id => !Training.heroes.Any(hero => hero.id == id)))
                return false;

            if (calendar.dayOffset == QualifierDayOffset)
                return calendar.training.Equals(default(TrainingProgress)) && (save.node == "calendar:day:transition" ||
                    IsQualifierStory(save.node) && !save.node.StartsWith("qualifier:next-", StringComparison.Ordinal));

            if (calendar.dayOffset is QualifierWeekendOffset or InterviewDayOffset)
                return calendar.training.Equals(default(TrainingProgress)) &&
                    (IsEveningPracticeNode(save.node) || CalendarEveningState(save.node) ||
                     save.node is "calendar:day:transition" or "calendar:noon:transition" or "calendar:noon:free" or
                         "calendar:evening:transition" or "evening3:free" ||
                     (calendar.dayOffset == QualifierWeekendOffset
                         ? save.node.StartsWith("qualifier:next-", StringComparison.Ordinal) : IsInterviewNode(save.node)));

            if (IsSalaryDay(calendar.dayOffset) && IsSalaryNode(save.node))
                return calendar.training.Equals(default(TrainingProgress));
            if (calendar.dayOffset > SalaryDayOffset)
            {
                if (calendar.dayOffset == AprilPrelimDay)
                    return calendar.training.Equals(default(TrainingProgress)) &&
                        (save.node == "calendar:day:transition" || save.node.StartsWith(AprilPrelimPrefix, StringComparison.Ordinal));
                if (calendar.dayOffset == MayKnockoutDay)
                    return calendar.training.Equals(default(TrainingProgress)) &&
                        (save.node == "calendar:day:transition" || save.node.StartsWith(MayKnockoutPrefix, StringComparison.Ordinal));
                if (calendar.dayOffset == MayAcGameDay)
                    return calendar.training.Equals(default(TrainingProgress)) &&
                        (save.node == "calendar:day:transition" || save.node.StartsWith(MayAcGamePrefix, StringComparison.Ordinal));
                if (save.node.StartsWith(MayAcGamePrefix, StringComparison.Ordinal) ||
                    save.node.StartsWith(AprilPrelimPrefix, StringComparison.Ordinal) ||
                    save.node.StartsWith(MayKnockoutPrefix, StringComparison.Ordinal))
                    return false;
                if (!AprilTrainingDay(calendar.dayOffset))
                    return calendar.training.Equals(default(TrainingProgress)) && (save.node is "calendar:day:transition" or
                        "calendar:noon:transition" or "calendar:noon:free" or "calendar:evening:transition" or "evening3:free" ||
                        IsEveningPracticeNode(save.node) || CalendarEveningState(save.node) || IsAprilStory(save.node) || IsMayStory(save.node) ||
                        IsInterviewDay(calendar.dayOffset) && IsInterviewNode(save.node));
                if (IsAprilStory(save.node) || IsMayStory(save.node))
                {
                    string prefix = AprilDay(calendar.dayOffset)?.entry;
                    if (prefix == null || !prefix.StartsWith("april:training:", StringComparison.Ordinal) && !prefix.StartsWith("may:training:", StringComparison.Ordinal))
                        return false;
                    return save.node.Contains(":intro:", StringComparison.Ordinal) ? calendar.training.Equals(default(TrainingProgress)) :
                        calendar.training.plan == Training.plan.id && Training.heroes.Any(hero => hero.id == calendar.training.hero) &&
                        !calendar.training.charged && !calendar.training.settled;
                }
            }

            if (!IsCareerCalendarNode(save.node) && save.node != "evening3:free" && !IsEveningPracticeNode(save.node))
                return false;
            if (calendar.dayOffset != 1 && (save.node.StartsWith("calendar:dig", StringComparison.Ordinal) ||
                save.node == "calendar:train:start02"))
                return false;

            var training = calendar.training;
            bool plan = training.plan == Training.plan.id;
            bool selected = plan && Training.heroes.Any(hero => hero.id == training.hero);
            if (save.node is "calendar:day:transition" or "calendar:train:plan" or "calendar:train:start00" or
                "calendar:train:start01" || save.node.StartsWith("calendar:digA:", StringComparison.Ordinal))
                return training.Equals(default(TrainingProgress));
            if (save.node == "calendar:train:hero")
                return plan && training.hero == 0 && !training.charged && !training.settled;
            if (save.node == "calendar:train:result")
                return selected && training.charged && !training.settled && calendar.trainingReward != 0;
            if (save.node is "calendar:train:stamina" or "calendar:train:end03" or "calendar:noon:transition" or
                "calendar:noon:free" or "calendar:evening:transition" or "evening3:free" || IsEveningPracticeNode(save.node) ||
                CalendarEveningState(save.node))
                return selected && training.charged && training.settled && calendar.trainingReward != 0;
            return selected && !training.charged && !training.settled;
        }
    }
}
