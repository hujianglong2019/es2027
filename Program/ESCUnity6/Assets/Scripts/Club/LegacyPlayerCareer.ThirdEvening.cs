using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        internal enum ThirdEveningRewardKind { SkillEffect = 21, UnlockSkillLevel = 23, HeroUnderstanding = 30, TrainingPlan = 110 }

        [Serializable]
        internal sealed class ThirdEveningReward
        {
            public ThirdEveningRewardKind kind;
            public int itemId, amount, character, level;
            public bool common;
            public string name;

            internal string Description
            {
                get
                {
                    bool english = LegacyTitleGameSettings.English;
                    string role = character > 0 && character < TrainingHeroClasses.Length
                        ? (english ? EnglishTrainingClasses : TrainingHeroClasses)[character] : name;
                    switch (kind)
                    {
                        case ThirdEveningRewardKind.UnlockSkillLevel:
                            string type = common ? LegacyTitleGameSettings.Localize("通用技巧", "common skill") :
                                LegacyTitleGameSettings.Localize("专属技巧", "hero-specific skill");
                            return english ? $"Unlock {role} {type} Lv. {level}" : $"解锁 {role}·{type} Lv. {level}";
                        case ThirdEveningRewardKind.HeroUnderstanding:
                            return english ? $"{role} knowledge +{amount}" : $"{role}理解 +{amount}";
                        case ThirdEveningRewardKind.TrainingPlan:
                            return english && name != null && name.StartsWith("天梯训练方案", StringComparison.Ordinal)
                                ? "Ranked training " + name.Substring("天梯训练方案".Length) : name;
                        case ThirdEveningRewardKind.SkillEffect when english:
                            return EffectName(itemId, name);
                        default:
                            return name;
                    }
                }
            }
        }

        [Serializable]
        internal sealed class ThirdEveningGoal
        {
            public int score;
            public ThirdEveningReward[] rewards;
        }

        [Serializable]
        internal sealed class ThirdEveningPracticeTeam
        {
            public int id;
            public string name, title;
            public ThirdEveningPracticeMember[] members;
            public ThirdEveningReward[] rewards;
        }

        [Serializable]
        internal sealed class ThirdEveningPracticeMember
        {
            public int id, position, level, skillLimit;
            public string name, nickname;
            public float[] baseAbility, addAbilityPerLevel;
            public float spiritBase, spiritPerLevel, stressBase, stressPerLevel;
            public Skill[] skills;
            public int[] talents;
        }

        [Serializable]
        internal struct ThirdEveningProgress
        {
            public bool unlocked, mayUnlocked, juneUnlocked;
            public int claimedGoals, defeatedTeams;
        }

        [Serializable]
        private sealed class ThirdEveningDefinition
        {
            public StoryNode[] story;
            public ThirdEveningGoal[] goals;
            public ThirdEveningPracticeTeam[] practiceTeams;
        }

        private static ThirdEveningDefinition thirdEvening;
        private static ThirdEveningDefinition ThirdEvening => thirdEvening ??= JsonUtility.FromJson<ThirdEveningDefinition>(
            Resources.Load<TextAsset>("PlayerCareer/Training/third_evening").text);

        internal static IReadOnlyList<StoryNode> ThirdEveningNodes => ThirdEvening.story;
        internal static bool IsThirdEvening(string node) => node.StartsWith("evening3:", StringComparison.Ordinal);

        internal static ThirdEveningProgress UnlockThirdEvening(ThirdEveningProgress progress)
        {
            progress.unlocked = true;
            return progress;
        }

        internal static bool ValidThirdEvening(ThirdEveningProgress progress, bool expectedUnlocked)
        {
            if (progress.unlocked != expectedUnlocked)
                return false;
            if (!progress.unlocked)
                return !progress.mayUnlocked && !progress.juneUnlocked && progress.claimedGoals == 0 && progress.defeatedTeams == 0;
            return (!progress.juneUnlocked || progress.mayUnlocked) && ValidFlags(progress.claimedGoals, LadderGoals(progress).Count) &&
                (progress.claimedGoals & (progress.claimedGoals + 1)) == 0 &&
                ValidFlags(progress.defeatedTeams, ThirdEveningPracticeTeams(progress).Count);
        }

        private static readonly Lazy<ThirdEveningGoal[]> ExtendedLadderGoals = new(() =>
            ThirdEvening.goals.Concat(MaySource.Value.goals).ToArray());
        private static readonly Lazy<ThirdEveningPracticeTeam[]> ExtendedEveningPracticeTeams = new(() =>
            ThirdEvening.practiceTeams.Concat(MaySource.Value.practiceTeams).ToArray());

        private static readonly Lazy<ThirdEveningGoal[]> JuneLadderGoals = new(() =>
            ExtendedLadderGoals.Value.Concat(JuneSource.Value.goals).ToArray());
        private static readonly Lazy<ThirdEveningPracticeTeam[]> JunePracticeTeams = new(() =>
            ExtendedEveningPracticeTeams.Value.Concat(JuneSource.Value.practiceTeams).ToArray());
        private static IReadOnlyList<ThirdEveningPracticeTeam> AllEveningPracticeTeams => JunePracticeTeams.Value;

        internal static IReadOnlyList<ThirdEveningGoal> LadderGoals(ThirdEveningProgress progress) =>
            !progress.unlocked ? Array.Empty<ThirdEveningGoal>() :
                progress.juneUnlocked ? JuneLadderGoals.Value : progress.mayUnlocked ? ExtendedLadderGoals.Value : ThirdEvening.goals;

        internal static IReadOnlyList<ThirdEveningPracticeTeam> ThirdEveningPracticeTeams(ThirdEveningProgress progress) =>
            !progress.unlocked ? Array.Empty<ThirdEveningPracticeTeam>() :
                progress.juneUnlocked ? AllEveningPracticeTeams : progress.mayUnlocked ? ExtendedEveningPracticeTeams.Value : ThirdEvening.practiceTeams;

        internal static ThirdEveningGoal NextThirdEveningLadderGoal(ThirdEveningProgress progress)
        {
            var goals = LadderGoals(progress);
            for (int index = 0; index < goals.Count; index++)
            {
                if (!HasFlag(progress.claimedGoals, index))
                    return goals[index];
            }
            return null;
        }

        // The caller stores the updated progress with the actual match result and awarded items.
        internal static IReadOnlyList<ThirdEveningGoal> SettleThirdEveningLadderGoals(ref ThirdEveningProgress progress, int settledScore)
        {
            var goals = LadderGoals(progress);
            var receipt = new List<ThirdEveningGoal>();
            for (int index = 0; index < goals.Count && goals[index].score <= settledScore; index++)
            {
                if (HasFlag(progress.claimedGoals, index))
                    continue;
                progress.claimedGoals |= 1 << index;
                receipt.Add(goals[index]);
            }
            return receipt;
        }

        internal static ThirdEveningPracticeTeam SettleThirdEveningFirstWin(ref ThirdEveningProgress progress, int teamId, bool won)
        {
            if (!won)
                return null;
            var teams = ThirdEveningPracticeTeams(progress);
            for (int index = 0; index < teams.Count; index++)
            {
                if (teams[index].id != teamId || HasFlag(progress.defeatedTeams, index))
                    continue;
                progress.defeatedTeams |= 1 << index;
                return teams[index];
            }
            return null;
        }

        private static bool ValidFlags(int flags, int count) => flags >= 0 && flags < (1 << count);
        private static bool HasFlag(int flags, int index) => (flags & (1 << index)) != 0;
    }
}
