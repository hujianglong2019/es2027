using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        [Serializable]
        internal sealed class TrainingDefinition
        {
            public TrainingPlan plan;
            public TrainingPlan[] ladderPlans;
            public Hero[] heroes;
            public StoryNode[] story;
            public string[] tutorial;
            public int[] skillCosts;
            public int tutorialUnderstanding;
        }

        [Serializable]
        internal sealed class TrainingPlan
        {
            public int id, level, exp, heroCount, understand, stamina, fans, stress, character, roleCharacter, roleCharacterAbility;
            public string name, icon;
            public bool isCommon, isAll;

            internal string DisplayName
            {
                get
                {
                    if (!LegacyTitleGameSettings.English)
                        return name;
                    string number = new string(name.Reverse().TakeWhile(char.IsDigit).Reverse().ToArray());
                    string category = name.Substring(0, name.Length - number.Length);
                    if (category == "基本训练方案")
                        return $"Basic training {number}";
                    if (category == "教练的新方案")
                        return $"Coach's plan {number}";
                    if (category == "天梯训练方案")
                        return $"Ranked training {number}";
                    if (character > 0 && character < TrainingHeroClasses.Length)
                    {
                        string role = TrainingHeroClasses[character];
                        if (category == $"粉丝驱动{role}训练")
                            return $"{EnglishTrainingClasses[character]} fan training {number}";
                        if (category == $"经验强化{role}训练")
                            return $"{EnglishTrainingClasses[character]} XP training {number}";
                    }
                    return name;
                }
            }
        }

        [Serializable]
        internal sealed class Hero
        {
            public int id;
            public string name, portrait;
            internal string DisplayName => LegacyMobaEnglish.CareerHero(id, name);
        }

        [Serializable]
        internal struct TrainingProgress
        {
            public int plan, hero;
            public bool charged, settled;
        }

        private static TrainingDefinition trainingDefinition;

        internal static TrainingDefinition Training => trainingDefinition ??= JsonUtility.FromJson<TrainingDefinition>(
            Resources.Load<TextAsset>("PlayerCareer/Training/data").text);
        private static IEnumerable<StoryNode> StoryNodes => Original.story.Concat(Training.story).Concat(Practice.story).Concat(ThirdNoonNodes).Concat(ThirdEveningNodes);

        internal static bool IsAfternoon(string node) =>
            node.StartsWith("midday:", StringComparison.Ordinal) || node.StartsWith("training:", StringComparison.Ordinal) ||
            node == "afternoonComplete" || IsThirdNoon(node) || node is "calendar:noon:free" or "calendar:noon:transition";

        private TrainingProgress ActiveTraining => HasCalendarDay ? CalendarTraining :
            IsThirdDay(Node.id) ? current.morningTraining : current.training;
        private static TrainingPlan TrainingPlanFor(int id) => id == 0 || id == Training.plan.id ? Training.plan :
            Training.ladderPlans.FirstOrDefault(plan => plan.id == id) ?? TrainingOfferForPlan(id)?.plan ?? MentorPlan(id);

        private static bool TrainingHeroAllowed(TrainingPlan plan, int id) => plan != null &&
            Training.heroes.Any(hero => hero.id == id) && (plan.isAll ||
                LegacyPlayerCareerDraftRules.Original.champions.Any(hero => hero.id == id && hero.characters.Contains(plan.character)));
        private static bool TrainingHeroAllowed(int plan, int id) => TrainingHeroAllowed(TrainingPlanFor(plan), id);
        internal bool CanTrainHero(int id) => TrainingHeroAllowed(ActiveCareerTrainingPlan, id);
        // UICareerTrainPlanSelect blocks a positive stress cost even at exact equality.
        internal bool CanPayTrainingStress(TrainingPlan plan) =>
            plan.stress <= 0 || Stress + plan.stress < StressLimit;
        internal bool CanPayTraining(TrainingPlan plan) =>
            Stamina >= plan.stamina && CanPayTrainingFans(plan) && CanPayTrainingTrait(plan) &&
            CanPayTrainingStress(plan);

        // The old June migration awarded 265/315 XP. Retain those definitions only for
        // sessions already chosen before the first selection under the shipped rules.
        private static TrainingPlan RecordedPlan(CareerCalendarProgress calendar, int index, int id)
        {
            if (id is 10301 or 10302 && (calendar.releasePlansFrom == 0 || index + 1 < calendar.releasePlansFrom))
                return JuneSource.Value.plans.Single(plan => plan.id == id);
            return TrainingPlanFor(id);
        }

        private static TrainingPlan CalendarTrainingPlan(CareerCalendarProgress calendar) =>
            RecordedPlan(calendar, calendar.priorTrainingHeroes?.Length ?? 0, calendar.training.plan);

        private static bool TrainingPlanAvailable(Checkpoint save, int id, int? historyIndex = null)
        {
            if (id == Training.plan.id)
                return true;
            if (save.calendar.dayOffset <= 0 || TrainingPlanFor(id) == null)
                return false;
            if (MentorsByPlan.Value.ContainsKey(id))
                return MentorPlanAvailable(save, id, historyIndex);
            if (TrainingOfferForPlan(id) is { } offer)
                return PurchasedBeforeTraining(save, offer, historyIndex);
            int unlockDay = id switch
            {
                10101 or 10102 => 0,
                10201 or 10202 => MayInterviewDay,
                10301 or 10302 => JuneLadderDay,
                _ => int.MaxValue
            };
            if (save.calendar.dayOffset <= unlockDay ||
                historyIndex.HasValue && historyIndex.Value < TrainingHistoryCount(save, unlockDay + 1))
                return false;
            // Today's evening ladder cannot unlock this morning's training retroactively.
            int flags = (save.ladder.history ?? Array.Empty<LadderReceipt>()).Take(save.calendar.ladderBaseline)
                .Aggregate(ImportedGoals(save), (mask, result) => mask | result.goalFlags);
            return RewardsFromFlags(flags & save.thirdEvening.claimedGoals).Any(reward =>
                reward.kind == ThirdEveningRewardKind.TrainingPlan && reward.itemId == id);
        }

        internal IReadOnlyList<TrainingPlan> AvailableCareerTrainingPlans => Training.ladderPlans
            .Concat(ImportedTrainingGoods(current).Select(id => TrainingOffers.Value[id].Offer.plan))
            .Concat(ShopPurchases(current).Select(purchase => TrainingOffers.Value[purchase.good].Offer.plan))
            .Concat(MentorLessons.Value.SelectMany(lesson => lesson.plans))
            .Where(plan => TrainingPlanAvailable(current, plan.id)).Append(Training.plan)
            .OrderByDescending(plan => plan.level).ThenByDescending(plan => plan.id).ToArray();
        internal TrainingPlan ActiveCareerTrainingPlan => HasCalendarDay
            ? CalendarTrainingPlan(current.calendar) : TrainingPlanFor(ActiveTraining.plan);

        internal Hero TrainedHero => Training.heroes.FirstOrDefault(hero => hero.id == ActiveTraining.hero);
        internal Hero LastTrainedHero => TrainedHero ?? Training.heroes.FirstOrDefault(hero => hero.id == current.training.hero);
        internal int Stamina => StaminaAfterMorning(current, CareerDayOffset,
            ActiveTraining.charged ? ActiveCareerTrainingPlan.stamina : 0) - LadderSpentStamina;
        internal int GameExperience(int memberId) => Mathf.FloorToInt(AccumulatedExperience(memberId));
        internal float AccumulatedExperience(int memberId) => AccumulatedExperience(current, memberId);

        private static float AccumulatedExperience(Checkpoint save, int memberId)
        {
            if (memberId != 0 && !Original.roster.Contains(memberId))
                return 0;
            int completed = (save.training.settled ? 1 : 0) + (save.morningTraining.settled ? 1 : 0);
            float training = ExperienceAtImport(save, memberId) + completed * Training.plan.exp;
            return !IsThirdDay(save.node) ? training : training + SettledPracticeExperience(save, memberId) +
                (save.ladder.history?.Sum(receipt => LadderExperienceValue(save, receipt, memberId)) ?? 0f) +
                CalendarTrainingExperience(save.calendar, memberId) + EarlyTrainingExperience(save, memberId) +
                AprilExperience(save, memberId) + MayExperience(save, memberId) + QuizExperience(save, memberId);
        }

        internal int HeroUnderstanding(int heroId) => GrossHeroUnderstanding(current, heroId) - SpecificResearchSpent(heroId);

        private static int GrossHeroUnderstanding(Checkpoint save, int heroId)
        {
            if (heroId <= 0)
                return 0;
            int understanding = (HasImportedBaseline(save) && heroId < save.imported.understanding.Length
                ? save.imported.understanding[heroId] : 0) +
                (save.training.settled && save.training.hero == heroId ? Training.plan.understand : 0) +
                (save.morningTraining.settled && save.morningTraining.hero == heroId ? Training.plan.understand : 0);
            if (!IsThirdDay(save.node))
                return understanding;

            bool playingFollowUp = IsFollowUpMatchNode(save.node);
            var opening = playingFollowUp ? save.eveningPractice.openingPractice : save.practice;
            var openingResult = playingFollowUp ? save.eveningPractice.openingResult : save.practiceResult;
            int playerSeat = Array.IndexOf(opening.lineup, 0);
            if (openingResult.tick > 0 && openingResult.Won && playerSeat is >= 0 and < 5)
            {
                var selected = LegacyPlayerCareerDraftRules.PlayAutomatic(opening,
                    Original.roles[save.position].id, Practice).Single(pick =>
                    !pick.IsBan && pick.Side == 0 && pick.Slot == playerSeat);
                if (selected.HeroId == heroId)
                    understanding++;
            }

            return understanding + CalendarTrainingUnderstanding(save, heroId) + QualifierUnderstanding(save, heroId) + EveningPracticeUnderstanding(save, heroId)
                + (save.ladder.history?.Where(receipt => receipt.hero == heroId).Sum(receipt => LadderUnderstandingValue(save, receipt)) ?? 0);
        }
        internal int ResearchStep => current.researchStep;

        internal bool ChooseTrainingPlan(int planId)
        {
            var plan = TrainingPlanFor(planId);
            if (Node.action != "TrainingPlan" || !TrainingPlanAvailable(current, planId) || !CanPayTraining(plan))
                return false;
            var session = ActiveTraining;
            session.plan = planId;
            CommitTraining(session, Node.next[0]);
            return true;
        }

        internal bool ReturnToTrainingPlan()
        {
            if (Node.action != "TrainingHero")
                return false;
            CommitTraining(default, HasCalendarDay ? "calendar:train:plan" : IsThirdDay(Node.id) ? "morning3:plan" : "training:plan");
            return true;
        }

        internal bool ChooseTrainingHero(int heroId)
        {
            var session = ActiveTraining;
            if (Node.action != "TrainingHero" || !TrainingPlanAvailable(current, session.plan) ||
                !CanPayTraining(ActiveCareerTrainingPlan) || !CanTrainHero(heroId))
                return false;
            session.hero = heroId;
            CommitTraining(session, Node.next[0]);
            return true;
        }

        internal bool SettleTraining()
        {
            var session = ActiveTraining;
            if (Node.action != "TrainingResult" || !session.charged || session.settled)
                return false;
            session.settled = true;
            CommitTraining(session, Node.next[0], AllocationSource.Training);
            return true;
        }

        private void CommitTraining(TrainingProgress session, string destination, AllocationSource allocation = AllocationSource.None)
        {
            if (HasCalendarDay)
            {
                CommitCalendarTraining(session, destination, allocation);
                return;
            }
            var next = current;
            if (IsThirdDay(Node.id))
                next.morningTraining = session;
            else
                next.training = session;
            Commit(next, destination, allocation);
        }

        internal bool AdvanceResearchTutorial()
        {
            if (Node.action != "ResearchTutorial" || !current.training.settled)
                return false;
            var next = current;
            next.researchStep++;
            if (next.researchStep == Training.tutorial.Length)
                Commit(next, Node.next[0]);
            else
                Commit(next, Node.id);
            return true;
        }

        private static bool ValidTraining(Checkpoint save)
        {
            if (save.openingSchedule == 0 && (IsFirstScrimReview(save.node) ||
                save.node.StartsWith("morning3:coach:", StringComparison.Ordinal)))
                return false;
            if (HasImportedBaseline(save))
                return save.morningTraining.Equals(default(TrainingProgress)) &&
                    save.training.Equals(default(TrainingProgress)) && save.researchStep == 0;
            if (!ValidMorningTraining(save.node, save.morningTraining))
                return false;

            var progress = save.training;
            // ScheduleDay_StoryStart_001 goes directly from founding to a friendly.
            // Only the third morning can have a basic training receipt on this route.
            if (save.openingSchedule == 1)
                return progress.Equals(default(TrainingProgress)) && save.researchStep == 0 &&
                    !save.node.StartsWith("training:", StringComparison.Ordinal) &&
                    !save.node.StartsWith("midday:", StringComparison.Ordinal) && save.node != "afternoonComplete";
            if (save.node is "training:hero")
                return progress.plan == Training.plan.id && progress.hero == 0 && !progress.charged && !progress.settled && save.researchStep == 0;
            if (save.node is "training:start02" or "training:start03" or "training:end01" or "training:end02")
                return HasSelection() && !progress.charged && !progress.settled && save.researchStep == 0;
            if (save.node is "training:result")
                return HasSelection() && progress.charged && !progress.settled && save.researchStep == 0;
            if (save.node is "training:stamina" or "training:end03" or "midday:12" or "midday:14" or "midday:16")
                return HasSelection() && progress.charged && progress.settled &&
                    (save.node == "midday:16" ? (uint)save.researchStep < Training.tutorial.Length : save.researchStep == 0);
            if (IsEvening(save.node) || IsThirdDay(save.node) || save.node is "midday:20" or "midday:22" or "midday:24" or "afternoonComplete")
                return HasSelection() && progress.charged && progress.settled && save.researchStep == Training.tutorial.Length;
            return progress.plan == 0 && progress.hero == 0 && !progress.charged && !progress.settled && save.researchStep == 0;

            bool HasSelection() => progress.plan == Training.plan.id && Training.heroes.Any(hero => hero.id == progress.hero);
        }

        private static bool ValidMorningTraining(string node, TrainingProgress progress)
        {
            bool plan = progress.plan == Training.plan.id;
            bool hero = Training.heroes.Any(item => item.id == progress.hero);
            return node switch
            {
                "morning3:hero" => plan && progress.hero == 0 && !progress.charged && !progress.settled,
                "morning3:start02" or "morning3:start03" or "morning3:end01" or "morning3:end02" =>
                    plan && hero && !progress.charged && !progress.settled,
                "morning3:result" => plan && hero && progress.charged && !progress.settled,
                "morning3:stamina" or "morning3:end03" => plan && hero && progress.charged && progress.settled,
                _ when IsThirdDay(node) && !node.StartsWith("morning3:", StringComparison.Ordinal) => plan && hero && progress.charged && progress.settled,
                _ => progress.plan == 0 && progress.hero == 0 && !progress.charged && !progress.settled
            };
        }
    }
}
