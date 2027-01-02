using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        [Serializable]
        internal sealed class MentorLesson
        {
            public int scene, month, stage, count, stars, trait, rank;
            public bool common, anyRole;
            public TrainingPlan[] plans;
            public int Id => plans[0].id;
        }

        [Serializable]
        private sealed class MentorCatalog
        {
            public MentorLesson[] lessons;
        }

        [Serializable]
        internal struct MentorAward
        {
            public int day, plan;
        }

        private static readonly Lazy<MentorLesson[]> MentorLessons = new(() =>
            JsonUtility.FromJson<MentorCatalog>(Resources.Load<TextAsset>("PlayerCareer/FreeTime/mentor-plans").text).lessons);
        private static readonly Lazy<Dictionary<int, MentorLesson>> MentorsByPlan = new(() =>
            MentorLessons.Value.SelectMany(lesson => lesson.plans.Select(plan => (plan, lesson)))
                .ToDictionary(entry => entry.plan.id, entry => entry.lesson));

        private static MentorAward[] MentorAwards(Checkpoint save) => save.calendar.mentorAwards ?? Array.Empty<MentorAward>();
        private static int[] ImportedMentorPlans(Checkpoint save) =>
            HasImportedBaseline(save) ? save.imported.mentorPlans ?? Array.Empty<int>() : Array.Empty<int>();

        private static TrainingPlan MentorPlan(int id) =>
            MentorsByPlan.Value.TryGetValue(id, out var lesson) ? lesson.plans.First(plan => plan.id == id) : null;

        private static bool HasMentorPlan(Checkpoint save, int id, int beforeDay) =>
            ImportedMentorPlans(save).Contains(id) && ImportDay(save) < beforeDay ||
            MentorsByPlan.Value.TryGetValue(id, out var lesson) &&
            MentorAwards(save).Any(entry => entry.plan == lesson.Id && entry.day < beforeDay);

        private static bool MentorPlanAvailable(Checkpoint save, int id, int? historyIndex)
        {
            if (ImportedMentorPlans(save).Contains(id))
                return true;
            int first = MentorsByPlan.Value[id].Id;
            return MentorAwards(save).Any(entry => entry.plan == first && entry.day < save.calendar.dayOffset &&
                (!historyIndex.HasValue || historyIndex.Value >= TrainingHistoryCount(save, entry.day + 1)));
        }

        internal static string MentorName(int scene) => scene switch
        {
            2 => Localize("赵峰", "Zhao Feng"),
            6 => Localize("神秘教练甲", "Coach A"),
            14 => Localize("神秘教练乙", "Coach B"),
            15 => Localize("神秘教练丙", "Coach C"),
            16 => Localize("神秘教练丁", "Coach D"),
            7 => Localize("神秘教练戊", "Coach E"),
            _ => ""
        };

        internal bool CanVisitMentor(int scene) => IsNoonFreeTime && !InNpcDialogue &&
            MentorLessons.Value.Any(lesson => lesson.scene == scene && lesson.month == Date.Month);

        internal bool OwnsMentorPlan(int id) => HasMentorPlan(current, id, CareerDayOffset + 1);

        internal MentorLesson NextMentorLesson(int scene)
        {
            if (!CanVisitMentor(scene))
                return null;
            // In May the cinema condition references the internet café's first plan.
            // Follow the plans actually awarded in this branch for both stages.
            return MentorLessons.Value.FirstOrDefault(lesson =>
                lesson.scene == scene && lesson.month == Date.Month &&
                lesson.plans.Any(plan => !OwnsMentorPlan(plan.id)));
        }

        // Match an exact star tier and distinguish class techniques from hero-specific
        // techniques. A dual-role champion may qualify for each role independently.
        private int MentorSkillCount(MentorLesson lesson, TrainingPlan plan)
        {
            int result = 0;
            foreach (var skill in ResearchDraftSkillsFor(current))
            {
                if (skill.level != lesson.stars || lesson.common != (skill.hero == 0))
                    continue;
                if (plan.isAll || (lesson.common ? skill.character == plan.character :
                    LegacyPlayerCareerDraftRules.Original.champions.Any(champion =>
                        champion.id == skill.hero && champion.characters.Contains(plan.character))))
                    result++;
            }
            return result;
        }

        internal string MentorGreeting(MentorLesson lesson)
        {
            if (lesson.scene == 2)
                return Localize("最近练习的怎么样？", "How's practice going?");
            string roles = string.Join(Localize("和", " and "), lesson.plans.Select(TrainingPlanClass));
            int total = MentorLessons.Value.Count(other => other.scene == lesson.scene && other.month == lesson.month);
            string stage = Localize($"本月第 {lesson.stage}/{total} 阶段", $"This month: stage {lesson.stage}/{total}");
            return Localize($"哦，你在寻找{roles}用的训练方案吗？", $"Oh, looking for training plans for {roles} heroes?") +
                "\n" + stage;
        }

        internal string MentorRequirements(MentorLesson lesson)
        {
            string separator = lesson.anyRole ? Localize(" 或 ", " or ") : Localize(" 且 ", " and ");
            string progress = string.Join(separator, lesson.plans.Select(plan =>
                (plan.isAll ? "" : TrainingPlanClass(plan) + " ") + MentorSkillCount(lesson, plan) + "/" + lesson.count));
            if (lesson.trait >= 0)
            {
                var trait = StatusTrait(lesson.trait);
                progress += Localize($"，{trait.Name}等级 {trait.Level}/{lesson.rank}", $", {trait.Name} level {trait.Level}/{lesson.rank}");
            }
            return Localize($"当前进度　{progress}", $"Progress   {progress}");
        }

        internal string MentorShortfall(MentorLesson lesson)
        {
            var needed = new List<string>();
            var deficits = lesson.plans.Select(plan => (plan, count: lesson.count - MentorSkillCount(lesson, plan)))
                .Where(item => item.count > 0).ToArray();
            // A class skill counts toward only one role. In May the second bookshop
            // lesson needs more slots than the initial cap; dual-role hero skills can overlap.
            int slots = lesson.count * lesson.plans.Select(plan => plan.character).Distinct().Count();
            if (lesson.common && !lesson.anyRole && ResearchCapacity < slots)
                needed.Add(Localize($"技巧上限升到 {slots}（关系奖励）",
                    $"Raise your skill limit to {slots} through relationships"));
            // For alternative requirements, stop as soon as one role qualifies.
            if (deficits.Length > 0 && (!lesson.anyRole || deficits.Length == lesson.plans.Length))
            {
                string tier = LegacyPlayerCareerResearchView.MasteryName(lesson.stars);
                string type = lesson.common ? Localize("通用技巧", "class skills") : Localize("英雄专用技巧", "hero skills");
                string separator = lesson.anyRole ? Localize(" 或 ", " or ") : Localize(" 和 ", " and ");
                string roles = string.Join(separator, deficits.Select(item =>
                    (item.plan.isAll ? "" : TrainingPlanClass(item.plan) + " ") + "×" + item.count));
                needed.Add($"{tier} {type}  {roles}");
            }
            if (lesson.trait >= 0 && TraitValue(current, lesson.trait) < TraitLevels[lesson.rank - 1])
            {
                var trait = StatusTrait(lesson.trait);
                needed.Add(Localize($"{trait.Name}升到{lesson.rank}级", $"{trait.Name} Lv. {lesson.rank}"));
            }
            return needed.Count == 0 ? "" : Localize("还需要　", "Still needed   ") + string.Join("  ·  ", needed);
        }

        internal bool CanLearnMentorLesson(MentorLesson lesson)
        {
            if (lesson == null || NextMentorLesson(lesson.scene) != lesson ||
                lesson.trait >= 0 && TraitValue(current, lesson.trait) < TraitLevels[lesson.rank - 1])
                return false;
            bool Enough(TrainingPlan plan) => MentorSkillCount(lesson, plan) >= lesson.count;
            return lesson.anyRole ? lesson.plans.Any(Enough) : lesson.plans.All(Enough);
        }

        internal bool TryLearnMentorLesson(int scene, int firstPlan)
        {
            var lesson = NextMentorLesson(scene);
            if (lesson == null || lesson.Id != firstPlan || !CanLearnMentorLesson(lesson))
                return false;
            var next = current;
            next.calendar.mentorAwards = MentorAwards(next).Append(new MentorAward
                { day = CareerDayOffset, plan = firstPlan }).ToArray();
            Commit(next, Node.id);
            return true;
        }

        private static bool ValidMentorAwards(Checkpoint save)
        {
            var initial = ImportedMentorPlans(save);
            var known = new HashSet<int>(initial);
            if (known.Count != initial.Length || known.Any(id => !MentorsByPlan.Value.TryGetValue(id, out var lesson) ||
                    lesson.month > Original.Starts.AddDays(ImportDay(save) + 2).Month))
                return false;
            int day = FirstPlayableNoon(save);
            foreach (var entry in MentorAwards(save))
            {
                if (entry.day < day || entry.day > save.calendar.dayOffset ||
                    !MentorsByPlan.Value.TryGetValue(entry.plan, out var lesson) || lesson.Id != entry.plan ||
                    lesson.month != Original.Starts.AddDays(entry.day + 2).Month ||
                    lesson.plans.All(plan => known.Contains(plan.id)) ||
                    MentorLessons.Value.Any(prior => prior.scene == lesson.scene && prior.month == lesson.month &&
                        prior.stage < lesson.stage && prior.plans.Any(plan => !known.Contains(plan.id))))
                    return false;
                // Acquired plans remain available after the qualifying skill is forgotten.
                foreach (var plan in lesson.plans)
                    known.Add(plan.id);
                day = entry.day;
            }
            return true;
        }
    }
}
