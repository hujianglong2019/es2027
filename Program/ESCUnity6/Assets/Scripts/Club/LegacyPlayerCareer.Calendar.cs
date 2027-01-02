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
            public int[] priorTrainingHeroes, priorTrainingPlans;
            // One-based session index. A zero in an older save preserves all existing June training.
            public int releasePlansFrom;
            public NoonRest[] noonRests, eveningRests;
            public string eveningRoom;
            public OutingReceipt[] outingReceipts;
            public FoodReceipt[] foodReceipts;
            public TrainingShopPurchase[] trainingPurchases;
            public TrainingShopUse[] paidTraining;
            public MentorAward[] mentorAwards;
            public CityBallot[] ballots;
            public BarVisit[] barVisits;
            public QuizRound[] quizzes;
            public CareerSocialNotice[] socialNotices;
            public NpcRelation[] npcRelations;
            public NpcRankReceipt[] npcRanks;
            public NpcDialogueProgress npcDialogue;
            public bool outingBlackout, outingPhone, outingFromFriendly;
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
        private static IEnumerable<StoryNode> CalendarNodes => CareerCalendar.story.Concat(CalendarBedroomNodes.Value)
            .Concat(FreeTimeNodes).Concat(OutingStory);
        private static bool IsCareerCalendarNode(string node) => node.StartsWith("calendar:", StringComparison.Ordinal);
        private const string FriendlyOpponentNode = "calendar:friendly:opponents";
        private const string FriendlyCloseNode = "calendar:friendly:close";
        private static bool CalendarEveningState(string node) => node is FriendlyOpponentNode or FriendlyCloseNode;
        internal static bool IsCalendarEvening(string node) => CalendarEveningState(node) || node == "calendar:evening:transition";

        internal bool HasCalendarDay => current.calendar.dayOffset >= FirstPlayableEvening(current);
        internal int CareerDayOffset => current.calendar.dayOffset;
        internal int CalendarLadderBaseline => current.calendar.ladderBaseline;
        internal TrainingProgress CalendarTraining => current.calendar.training;
        internal bool CanVisitEveningCoach => !InEveningDorm && Node.id == "evening3:free" && !HasPendingLadder && !HasPendingSettlementAllocation;
        // The authored offset is also the save key. Append new days without reindexing old rewards.
        private static readonly Lazy<AprilScheduleDay[]> Schedule = new(() =>
        {
            var days = AprilScheduleSource.Value.days.Concat(MaySource.Value.days)
                .Concat(JuneSource.Value.days).Concat(FinalSource.Value.days).ToArray();
            int expected = SalaryDayOffset + 1;
            foreach (var day in days)
            {
                if (day.offset != expected || string.IsNullOrEmpty(day.entry))
                    throw new InvalidOperationException($"Missing career schedule at offset {expected}.");
                expected++;
            }
            return days;
        });

        private static int FinalDay => Schedule.Value[^1].offset;
        private static readonly Lazy<(int Day, string Prefix, PracticeDefinition Team)[]> Fixtures = new(() =>
            new[]
            {
                (AprilPrelimDay, AprilPrelimPrefix, AprilPrelimSource.Value),
                (MayKnockoutDay, MayKnockoutPrefix, MayKnockoutSource.Value.opponent),
                (MayAcGameDay, MayAcGamePrefix, MayNextOpponent.Value.opponent),
                (JuneIBoxDay, JuneIBoxPrefix, JuneSource.Value.opponent),
                (FinalDay, FinalPrefix, FinalSource.Value.opponent)
            });

        private static bool IsOfficialDay(int day) => day == QualifierDayOffset || Fixtures.Value.Any(f => f.Day == day);
        private (int Day, string Prefix, PracticeDefinition Team) UpcomingFixture =>
            Fixtures.Value.First(f => f.Day >= CareerDayOffset);
        internal PracticeDefinition UpcomingScoutOpponent => CareerDayOffset <= AprilPrelimDay && current.rosterVersion == 0
            ? null : PracticeOpponentFor(UpcomingFixture.Team.id, current.rosterVersion);
        // UICareerMain searches strictly after today. The qualifier precedes the coach's fixture list.
        internal bool TryNextFreeTimeMatch(out DateTime date, out PracticeDefinition opponent)
        {
            if (CanVisitFreeTime)
                return TryNextScheduledMatch(out date, out opponent);
            date = default;
            opponent = null;
            return false;
        }

        // The training tutorial shows the fixture but does not grant free-time actions.
        internal bool TryNextScheduledMatch(out DateTime date, out PracticeDefinition opponent)
        {
            if (CareerDayOffset >= FinalDay)
            {
                date = default;
                opponent = null;
                return false;
            }
            var (day, _, team) = CareerDayOffset < QualifierDayOffset
                ? (QualifierDayOffset, QualifierPrefix, QualifierOpponent)
                : Fixtures.Value.First(f => f.Day > CareerDayOffset);
            date = Original.Starts.AddDays(2 + day);
            opponent = PracticeOpponentFor(team.id, current.rosterVersion);
            return true;
        }

        private (DateTime Date, string Team, string Top) CareerUpcomingFixture
        {
            get
            {
                var match = UpcomingFixture;
                return (Original.Starts.AddDays(2 + match.Day), match.Team.name, match.Team.opponents[0].nickname);
            }
        }

        internal bool CanAdvanceEveningCalendar => !InEveningDorm && (Node.id is "evening3:free" or FriendlyCloseNode) &&
            !HasPendingLadder && !HasPendingSettlementAllocation && CareerDayOffset < FinalDay &&
            !IsOfficialDay(CareerDayOffset);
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
            {
                var priorPlans = next.calendar.priorTrainingPlans;
                int plan = next.calendar.training.plan;
                if (priorPlans is { Length: > 0 } || plan != Training.plan.id)
                    next.calendar.priorTrainingPlans = (priorPlans is { Length: > 0 } ? priorPlans :
                        Enumerable.Repeat(Training.plan.id, previousDays.Length)).Append(plan).ToArray();
                next.calendar.priorTrainingHeroes = previousDays.Append(next.calendar.training.hero).ToArray();
            }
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
                "calendar:day:transition" => AprilDay(CareerDayOffset)?.entry ?? CareerCalendar.authoredDays[CareerDayOffset - 1],
                "qualifier:win:noon" => "qualifier:win:noon:story",
                "april:prelim:noon" => "april:prelim:meal:6",
                MayKnockoutPrefix + "noon" => MayKnockoutPrefix + "meal:6",
                MayAcGamePrefix + "noon" => MayAcGamePrefix + "meal:6",
                JuneIBoxPrefix + "noon" => JuneIBoxPrefix + "meal:6",
                "calendar:noon:transition" => "calendar:noon:free",
                "calendar:evening:transition" when CareerDayOffset == MayInterviewDay => MayLadderEntry,
                "calendar:evening:transition" when CareerDayOffset == JuneLadderDay => JuneLadderEntry,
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
            if (next.calendar.releasePlansFrom == 0 && next.calendar.training.plan == 0 &&
                session.plan != 0 && session.plan != Training.plan.id)
                next.calendar.releasePlansFrom = (next.calendar.priorTrainingHeroes?.Length ?? 0) + 1;
            next.calendar.training = session;
            if (destination == "calendar:train:start02" && next.calendar.dayOffset != 1)
                destination = AprilDay(next.calendar.dayOffset)?.exercise != null ? "april:training:start02" : "calendar:train:common02";
            Commit(next, destination, allocation);
        }

        private static void ChargeCalendarTraining(ref Checkpoint next, string destination)
        {
            if (destination != "calendar:train:result" || next.calendar.training.charged)
                return;
            if (RecordsTrainingUse(next.calendar.training.plan))
                next.calendar.paidTraining = ShopUses(next).Append(new TrainingShopUse
                {
                    day = next.calendar.dayOffset, plan = next.calendar.training.plan
                }).ToArray();
            next.calendar.training.charged = true;
        }

        private static TrainingPlan PriorTrainingPlan(CareerCalendarProgress calendar, int index) =>
            calendar.priorTrainingPlans is { Length: > 0 } plans ? RecordedPlan(calendar, index, plans[index]) : Training.plan;

        private static int CalendarTrainingPlanExperience(CareerCalendarProgress calendar, int firstDay = 0)
        {
            int count = calendar.priorTrainingHeroes?.Length ?? 0;
            int experience = 0;
            for (int index = firstDay; index < count; index++)
                experience += PriorTrainingPlan(calendar, index).exp;
            if (calendar.training.settled && firstDay <= count)
                experience += CalendarTrainingPlan(calendar).exp;
            return experience;
        }

        private static float CalendarTrainingExperience(CareerCalendarProgress calendar, int memberId) =>
            CalendarTrainingPlanExperience(calendar) + (calendar.trainingReward == memberId + 1 ? 20 : 0);

        private int CalendarTrainingUnderstanding(int heroId) => CalendarTrainingUnderstanding(current, heroId);

        private static int CalendarTrainingUnderstanding(Checkpoint save, int heroId)
        {
            var calendar = save.calendar;
            var heroes = calendar.priorTrainingHeroes ?? Array.Empty<int>();
            int understanding = 0;
            for (int index = 0; index < heroes.Length; index++)
                if (heroes[index] == heroId)
                    understanding += PriorTrainingPlan(calendar, index).understand;
            return understanding + (calendar.training.settled && calendar.training.hero == heroId ?
                TrainingPlanFor(calendar.training.plan).understand : 0);
        }

        private static bool ValidCareerCalendar(Checkpoint save)
        {
            if (!ValidNoonRests(save) || !ValidEveningDorm(save))
                return false;
            // All bedroom steps have the same date and training prerequisites as the entry point.
            if (IsCalendarBedroom(save.node) || IsMealReceipt(save.node))
                save.node = "calendar:noon:free";
            var calendar = save.calendar;
            var history = calendar.priorTrainingHeroes ?? Array.Empty<int>();
            if (calendar.releasePlansFrom < 0 || calendar.releasePlansFrom > history.Length + 1 ||
                calendar.dayOffset == 0 && calendar.releasePlansFrom != 0 ||
                !ValidCoach(save) || save.node == FriendlyOpponentNode && !calendar.friendlyReserved ||
                calendar.friendlyReserved && save.node != FriendlyOpponentNode && !IsEveningPracticeNode(save.node))
                return false;
            if (calendar.dayOffset == 0)
                return (HasImportedBaseline(save)
                    ? save.node == "evening3:free" || IsEveningPracticeNode(save.node) || CalendarEveningState(save.node)
                    : !IsQualifierStory(save.node) && (!IsCareerCalendarNode(save.node) || CalendarEveningState(save.node))) &&
                    calendar.ladderBaseline == 0 && calendar.trainingReward == 0 && history.Length == 0 &&
                    (calendar.priorTrainingPlans?.Length ?? 0) == 0 &&
                    calendar.training.Equals(default(TrainingProgress));

            if (calendar.dayOffset < 1 || calendar.dayOffset > FinalDay ||
                calendar.ladderBaseline < 0 || calendar.ladderBaseline > (save.ladder.history?.Length ?? 0) ||
                calendar.trainingReward is not (0 or 1 or 19 or 22) ||
                (ImportDay(save) > 0 ? calendar.trainingReward != 0 : calendar.dayOffset > 1 && calendar.trainingReward == 0) ||
                history.Length != TrainingHistoryCount(save, calendar.dayOffset) ||
                history.Any(id => !Training.heroes.Any(hero => hero.id == id)) ||
                calendar.priorTrainingPlans is { Length: > 0 } plans &&
                (plans.Length != history.Length || plans.Select((plan, index) => (plan, index)).Any(item =>
                    !TrainingPlanAvailable(save, item.plan, item.index) ||
                    !TrainingHeroAllowed(item.plan, history[item.index]))))
                return false;

            if (calendar.dayOffset == ImportDay(save))
                return calendar.training.Equals(default(TrainingProgress)) &&
                    (save.node == "evening3:free" || CalendarEveningState(save.node) || IsEveningPracticeNode(save.node) ||
                     save.imported.startAtNoon && save.node is "calendar:noon:free" or "calendar:evening:transition");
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
            if (save.node.StartsWith(EarlyTrainingPrefix, StringComparison.Ordinal))
            {
                var day = AprilDay(calendar.dayOffset);
                if (day?.entry == null)
                    return false;
                if (!save.node.StartsWith($"{EarlyTrainingPrefix}{calendar.dayOffset}:", StringComparison.Ordinal))
                    return false;
                return save.node.Contains(":intro:", StringComparison.Ordinal) ? calendar.training.Equals(default(TrainingProgress)) :
                    TrainingPlanAvailable(save, calendar.training.plan) && TrainingHeroAllowed(calendar.training.plan, calendar.training.hero) &&
                    !calendar.training.charged && !calendar.training.settled;
            }
            if (calendar.dayOffset <= SalaryDayOffset && save.node is "april:training:start02" or "april:training:start03")
                return AprilDay(calendar.dayOffset)?.exercise != null && TrainingPlanAvailable(save, calendar.training.plan) &&
                    TrainingHeroAllowed(calendar.training.plan, calendar.training.hero) && !calendar.training.charged && !calendar.training.settled;
            if (calendar.dayOffset > SalaryDayOffset)
            {
                foreach (var fixture in Fixtures.Value)
                {
                    bool matchNode = save.node.StartsWith(fixture.Prefix, StringComparison.Ordinal);
                    if (calendar.dayOffset == fixture.Day)
                        return calendar.training.Equals(default(TrainingProgress)) &&
                            (save.node == "calendar:day:transition" || matchNode);
                    if (matchNode)
                        return false;
                }
                if (!AprilTrainingDay(calendar.dayOffset))
                    return calendar.training.Equals(default(TrainingProgress)) && (save.node is "calendar:day:transition" or
                        "calendar:noon:transition" or "calendar:noon:free" or "calendar:evening:transition" or "evening3:free" ||
                        IsEveningPracticeNode(save.node) || CalendarEveningState(save.node) || IsAprilStory(save.node) || IsMayStory(save.node) ||
                        IsInterviewDay(calendar.dayOffset) && IsInterviewNode(save.node));
                if (IsAprilStory(save.node) || IsMayStory(save.node))
                {
                    string prefix = AprilDay(calendar.dayOffset)?.entry;
                    if (calendar.dayOffset == JuneLadderDay && save.node.StartsWith("may:june:ladder:", StringComparison.Ordinal))
                        return calendar.training.charged && calendar.training.settled &&
                            TrainingPlanAvailable(save, calendar.training.plan) && TrainingHeroAllowed(calendar.training.plan, calendar.training.hero);
                    if (prefix == null || !prefix.StartsWith("april:training:", StringComparison.Ordinal) && !prefix.StartsWith("may:training:", StringComparison.Ordinal))
                        return false;
                    return save.node.Contains(":intro:", StringComparison.Ordinal) ? calendar.training.Equals(default(TrainingProgress)) :
                        TrainingPlanAvailable(save, calendar.training.plan) && TrainingHeroAllowed(calendar.training.plan, calendar.training.hero) &&
                        !calendar.training.charged && !calendar.training.settled;
                }
            }

            if (!IsCareerCalendarNode(save.node) && save.node != "evening3:free" && !IsEveningPracticeNode(save.node))
                return false;
            if (calendar.dayOffset != 1 && (save.node.StartsWith("calendar:dig", StringComparison.Ordinal) ||
                save.node == "calendar:train:start02"))
                return false;

            var training = calendar.training;
            bool plan = TrainingPlanAvailable(save, training.plan);
            bool selected = plan && TrainingHeroAllowed(training.plan, training.hero);
            if (save.node is "calendar:day:transition" or "calendar:train:plan" or "calendar:train:start00" or
                "calendar:train:start01" || save.node.StartsWith("calendar:digA:", StringComparison.Ordinal))
                return training.Equals(default(TrainingProgress));
            if (save.node == "calendar:train:hero")
                return plan && training.hero == 0 && !training.charged && !training.settled;
            // The first-day MVP is already included in the imported totals.
            // Keep the award at zero for these saves, including the next training result.
            bool awarded = ImportDay(save) > 0 || calendar.trainingReward != 0;
            if (save.node == "calendar:train:result")
                return selected && training.charged && !training.settled && awarded;
            if (save.node is "calendar:train:stamina" or "calendar:train:end03" or "calendar:noon:transition" or
                "calendar:noon:free" or "calendar:evening:transition" or "evening3:free" || IsEveningPracticeNode(save.node) ||
                CalendarEveningState(save.node))
                return selected && training.charged && training.settled && awarded;
            return selected && !training.charged && !training.settled;
        }
    }
}
