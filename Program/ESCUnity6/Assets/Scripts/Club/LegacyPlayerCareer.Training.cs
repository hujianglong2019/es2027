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
            public Hero[] heroes;
            public StoryNode[] story;
            public string[] tutorial;
            public int[] skillCosts;
            public int tutorialUnderstanding, startingStressLimit;
        }

        [Serializable]
        internal sealed class TrainingPlan
        {
            public int id, level, exp, heroCount, understand, stamina, fans, stress, roleCharacterAbility;
            public string name, icon;
            public bool isCommon, isAll;
        }

        [Serializable]
        internal sealed class Hero
        {
            public int id;
            public string name, portrait;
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
        private static IEnumerable<StoryNode> StoryNodes => Original.story.Concat(Training.story).Concat(Practice.story);

        internal static bool IsAfternoon(string node) =>
            node.StartsWith("midday:", StringComparison.Ordinal) || node.StartsWith("training:", StringComparison.Ordinal) ||
            node == "afternoonComplete";

        internal Hero TrainedHero => Training.heroes.FirstOrDefault(hero => hero.id == current.training.hero);
        internal int Stamina => Original.startingStamina -
            (current.training.charged && !IsThirdMorning(Node.id) ? Training.plan.stamina : 0);
        internal int GameExperience(int memberId) => Mathf.FloorToInt(AccumulatedExperience(memberId));
        internal float AccumulatedExperience(int memberId) =>
            (current.training.settled && TeamMembers().Contains(memberId) ? Training.plan.exp : 0) +
            (IsThirdMorning(Node.id) ? PracticeExperienceReward(memberId) : 0f);
        internal int HeroUnderstanding(int heroId) =>
            (current.training.settled && current.training.hero == heroId ? Training.plan.understand : 0) +
            (IsThirdMorning(Node.id) && CurrentPracticeResult.HasValue && PracticeRewardHero == heroId && heroId != 0
                ? PracticeUnderstandingReward : 0);
        internal int ResearchStep => current.researchStep;

        internal bool ChooseTrainingPlan(int planId)
        {
            var plan = Training.plan;
            if (Node.action != "TrainingPlan" || plan.id != planId || Stamina < plan.stamina)
                return false;
            var next = current;
            next.training.plan = planId;
            Commit(next, Node.next[0]);
            return true;
        }

        internal bool ReturnToTrainingPlan()
        {
            if (Node.action != "TrainingHero")
                return false;
            var next = current;
            next.training = default;
            Commit(next, "training:plan");
            return true;
        }

        internal bool ChooseTrainingHero(int heroId)
        {
            if (Node.action != "TrainingHero" || current.training.plan != Training.plan.id ||
                !Training.heroes.Any(hero => hero.id == heroId))
                return false;
            var next = current;
            next.training.hero = heroId;
            Commit(next, Node.next[0]);
            return true;
        }

        internal bool SettleTraining()
        {
            if (Node.action != "TrainingResult" || !current.training.charged || current.training.settled)
                return false;
            var next = current;
            next.training.settled = true;
            Commit(next, Node.next[0]);
            return true;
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
            var progress = save.training;
            if (save.node is "training:hero")
                return progress.plan == Training.plan.id && progress.hero == 0 && !progress.charged && !progress.settled && save.researchStep == 0;
            if (save.node is "training:start02" or "training:start03" or "training:end01" or "training:end02")
                return HasSelection() && !progress.charged && !progress.settled && save.researchStep == 0;
            if (save.node is "training:result")
                return HasSelection() && progress.charged && !progress.settled && save.researchStep == 0;
            if (save.node is "training:stamina" or "training:end03" or "midday:12" or "midday:14" or "midday:16")
                return HasSelection() && progress.charged && progress.settled &&
                    (save.node == "midday:16" ? (uint)save.researchStep < Training.tutorial.Length : save.researchStep == 0);
            if (IsEvening(save.node) || IsThirdMorning(save.node) || save.node is "midday:20" or "midday:22" or "midday:24" or "afternoonComplete")
                return HasSelection() && progress.charged && progress.settled && save.researchStep == Training.tutorial.Length;
            return progress.plan == 0 && progress.hero == 0 && !progress.charged && !progress.settled && save.researchStep == 0;

            bool HasSelection() => progress.plan == Training.plan.id && Training.heroes.Any(hero => hero.id == progress.hero);
        }
    }
}
