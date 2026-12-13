using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        [Serializable]
        internal sealed class ResearchCatalog
        {
            public int capacity;
            public ResearchRole[] roles;
            public ResearchAttack[] attacks;
            public ResearchEffect[] effects;
        }

        [Serializable]
        internal sealed class ResearchRole
        {
            public int character;
            public string name, icon;
            public int[] types;
        }

        [Serializable]
        internal sealed class ResearchAttack
        {
            public int id, type, tag;
            public string name, description, icon;
        }

        [Serializable]
        internal sealed class ResearchEffect
        {
            public int id;
            public string name, description, icon;
            public int[] types;
            public bool initial;
        }

        [Serializable]
        internal struct ResearchEntry
        {
            public int index, hero, character, level, attack, effect;
            public bool forgotten;
        }

        [Serializable]
        internal struct ResearchSelection
        {
            public int opponent, draftSeed, hero, index;
        }

        [Serializable]
        internal struct ResearchProgress
        {
            public ResearchEntry[] history;
            public int[] forgottenStartingSkills;
            public int pendingReceipt;
            public ResearchSelection matchSkill;
        }

        private static ResearchCatalog researchCatalog;
        private static readonly int[] ResearchLevelRequirements = { 0, 10, 30, 50, 70 };
        internal static ResearchCatalog ResearchRules => researchCatalog ??=
            JsonUtility.FromJson<ResearchCatalog>(Resources.Load<TextAsset>("PlayerCareer/Research/catalog").text);

        internal bool CanOpenResearch => HasPlayer && IsThirdDay(Node.id) && Node.action == "ThirdEveningFree" && !HasPendingLadder;
        internal int ResearchCapacity => ResearchCapacityFor(current);
        private static int ResearchCapacityFor(Checkpoint save) => ResearchRules.capacity + (int)NpcRewardTotal(save, 22);
        internal bool HasResearchChanges => current.research.history is { Length: > 0 } ||
            current.research.forgottenStartingSkills is { Length: > 0 };

        internal IReadOnlyList<LegacyPlayerCareerDraftRules.DraftSkill> ResearchDraftSkills =>
            ResearchDraftSkillsFor(current).ToArray();

        private static IEnumerable<LegacyPlayerCareerDraftRules.DraftSkill> ResearchDraftSkillsFor(Checkpoint save) =>
            ActiveResearchSkills(save, Original.roles[save.position].id);

        internal ResearchEntry? PendingResearch => current.research.pendingReceipt > 0
            ? current.research.history[current.research.pendingReceipt - 1] : null;

        internal int ResearchUnderstanding(int hero, int character) =>
            hero > 0 ? HeroUnderstanding(hero) : GrossCommonResearchUnderstanding(current, character) -
                ResearchSpent(current, 0, character);

        internal int SpecificResearchSpent(int hero) => ResearchSpent(current, hero, 0);
        internal static int ResearchSkillCost(int level) => Training.skillCosts[level - 1];
        internal static int ResearchRoleLevelRequired(int level) => ResearchLevelRequirements[level - 1];

        internal int ResearchHeroSkillLevel(int hero) => CompatibleResearchSkills(hero).Select(skill => skill.level).DefaultIfEmpty().Max();

        internal bool ResearchLevelUnlocked(int hero, int character, int level) =>
            ValidResearchTarget(hero, character, level, out var champion) &&
            ResearchLevelUnlocked(current, champion, character, level);

        internal bool ResearchEffectUnlocked(int effect) => ResearchEffectUnlocked(current, effect);

        internal IEnumerable<ResearchAttack> ResearchAttacks(int hero, int character)
        {
            var champion = ResearchChampion(hero);
            return ResearchRules.attacks.Where(attack => ResearchAttackFits(attack, champion, character));
        }

        internal IEnumerable<LegacyPlayerCareerDraftRules.DraftSkill> CompatibleResearchSkills(int hero)
        {
            var champion = ResearchChampion(hero);
            return champion == null ? Enumerable.Empty<LegacyPlayerCareerDraftRules.DraftSkill>()
                : ResearchDraftSkills.Where(skill => ResearchSkillFits(skill, champion));
        }

        internal LegacyPlayerCareerDraftRules.DraftSkill GetAutomaticResearchSkill(int hero) =>
            CompatibleResearchSkills(hero).OrderByDescending(skill => skill.level).FirstOrDefault();

        internal LegacyPlayerCareerDraftRules.DraftSkill GetResearchMatchSkill(int hero)
        {
            var selected = current.research.matchSkill;
            if (selected.hero == hero && selected.opponent == current.practice.opponent &&
                selected.draftSeed == current.practice.draftSeed)
                return CompatibleResearchSkills(hero).FirstOrDefault(skill => skill.index == selected.index)
                    ?? GetAutomaticResearchSkill(hero);
            return GetAutomaticResearchSkill(hero);
        }

        internal bool TrySelectResearchMatchSkill(int hero, int index)
        {
            if (Node.action is not ("PracticeDuty" or "PracticeTalents" or "PracticeTactics") ||
                !TeamMembers().Take(5).Contains(0) || PracticeRewardHero != hero ||
                !CompatibleResearchSkills(hero).Any(skill => skill.index == index))
                return false;
            var next = current;
            next.research.matchSkill = new ResearchSelection
            {
                hero = hero, index = index, draftSeed = current.practice.draftSeed, opponent = current.practice.opponent
            };
            Commit(next, Node.id);
            return true;
        }

        internal string ResearchBlock(int hero, int character, int level, int attack, int effect)
        {
            if (!CanOpenResearch || PendingResearch.HasValue)
                return "当前无法研发技巧";
            if (ResearchDraftSkills.Count >= ResearchCapacity)
                return "技巧池已满，请先遗忘一项技巧";
            if (!ValidResearchTarget(hero, character, level, out var champion) ||
                !ResearchLevelUnlocked(current, champion, character, level))
                return "尚未解锁该熟练度等级";
            if (SettledMemberLevel(0) < ResearchRoleLevelRequired(level))
                return $"需要选手达到 Lv.{ResearchRoleLevelRequired(level)}";
            if (ResearchUnderstanding(hero, character) < ResearchSkillCost(level))
                return "英雄理解不足";
            var skill = ResearchRules.attacks.FirstOrDefault(item => item.id == attack);
            if (skill == null || !ResearchAttackFits(skill, champion, character))
                return "请选择该英雄可用的技巧类型";
            if (!ResearchEffectUnlocked(current, effect) || !ResearchEffectFits(effect, skill.type))
                return "请选择已经解锁且可搭配的效果";
            return null;
        }

        internal bool TryStartResearch(int hero, int character, int level, int attack, int effect)
        {
            if (ResearchBlock(hero, character, level, attack, effect) != null)
                return false;
            var next = current;
            var learned = next.research.history ?? Array.Empty<ResearchEntry>();
            var skills = ResearchDraftSkills;
            var entry = new ResearchEntry
            {
                index = skills.Count == 0 ? 1 : skills[^1].index + 1,
                hero = hero, character = character, level = level, attack = attack, effect = effect
            };
            next.research.history = learned.Append(entry).ToArray();
            next.research.pendingReceipt = next.research.history.Length;
            Commit(next, Node.id);
            return true;
        }

        internal bool TryConfirmResearch()
        {
            if (!PendingResearch.HasValue)
                return false;
            var next = current;
            next.research.pendingReceipt = 0;
            Commit(next, Node.id);
            return true;
        }

        internal bool TryForgetResearchSkill(int index)
        {
            if (!CanOpenResearch || PendingResearch.HasValue || !ResearchDraftSkills.Any(skill => skill.index == index))
                return false;

            var next = current;
            var history = current.research.history ?? Array.Empty<ResearchEntry>();
            int learned = Array.FindIndex(history, entry => entry.index == index && !entry.forgotten);
            if (learned >= 0)
            {
                next.research.history = (ResearchEntry[])history.Clone();
                next.research.history[learned].forgotten = true;
            }
            else
            {
                next.research.forgottenStartingSkills = (next.research.forgottenStartingSkills ?? Array.Empty<int>())
                    .Append(index).ToArray();
            }
            if (next.research.matchSkill.index == index)
                next.research.matchSkill = default;
            Commit(next, Node.id);
            return true;
        }

        internal IReadOnlyList<(int Hero, int Before, int After)> ResearchImprovements()
        {
            if (PendingResearch is not { } pending)
                return Array.Empty<(int, int, int)>();

            var acquired = Describe(pending);
            var previous = ResearchDraftSkills.Where(skill => skill.index != acquired.index).ToArray();
            return LegacyPlayerCareerDraftRules.Original.champions
                .Where(hero => ResearchSkillFits(acquired, hero))
                .Select(hero => (Hero: hero.id,
                    Before: previous.Where(skill => ResearchSkillFits(skill, hero)).Select(skill => skill.level).DefaultIfEmpty().Max(),
                    After: acquired.level))
                .Where(level => level.After > level.Before).ToArray();
        }

        private static bool ValidResearch(Checkpoint save)
        {
            var progress = save.research;
            var history = progress.history ?? Array.Empty<ResearchEntry>();
            var forgotten = progress.forgottenStartingSkills ?? Array.Empty<int>();
            var selected = progress.matchSkill;
            if (history.Length == 0 && forgotten.Length == 0 && progress.pendingReceipt == 0 &&
                selected.Equals(default(ResearchSelection)))
                return true;
            if (!EveningUnlockedAt(save.node) || progress.pendingReceipt < 0 ||
                (progress.pendingReceipt > 0 && (save.node != "evening3:free" || progress.pendingReceipt != history.Length ||
                    history[^1].forgotten || save.ladder.attempt.hero != 0)))
                return false;

            int roleId = Original.roles[save.position].id;
            var starting = LegacyPlayerCareerDraftRules.GetRole(roleId).skills;
            if (forgotten.Distinct().Count() != forgotten.Length || !forgotten.All(index => starting.Any(skill => skill.index == index)))
                return false;
            foreach (var entry in history)
            {
                if (entry.index < 1 || !ValidResearchTarget(entry.hero, entry.character, entry.level, out var champion) ||
                    !ResearchLevelUnlocked(save, champion, entry.character, entry.level) ||
                    !ResearchRules.attacks.Any(attack => attack.id == entry.attack && ResearchAttackFits(attack, champion, entry.character) &&
                        ResearchEffectFits(entry.effect, attack.type)) ||
                    !ResearchEffectUnlocked(save, entry.effect))
                    return false;
            }
            foreach (var group in history.GroupBy(entry => (entry.hero, entry.character)))
            {
                int available = group.Key.hero > 0 ? GrossHeroUnderstanding(save, group.Key.hero)
                    : GrossCommonResearchUnderstanding(save, group.Key.character);
                if (group.Sum(entry => (long)ResearchSkillCost(entry.level)) > available)
                    return false;
            }
            var active = ActiveResearchSkills(save, roleId).ToArray();
            return active.Length <= ResearchCapacityFor(save) && active.Select(skill => skill.index).Distinct().Count() == active.Length &&
                (selected.Equals(default(ResearchSelection)) || (selected.opponent > 0 && selected.draftSeed > 0 &&
                    ResearchChampion(selected.hero) is { } selectedHero &&
                    active.Any(skill => skill.index == selected.index && ResearchSkillFits(skill, selectedHero))));
        }

        private static IEnumerable<LegacyPlayerCareerDraftRules.DraftSkill> ActiveResearchSkills(Checkpoint save, int roleId)
        {
            var forgotten = save.research.forgottenStartingSkills ?? Array.Empty<int>();
            return LegacyPlayerCareerDraftRules.GetRole(roleId).skills.Where(skill => !forgotten.Contains(skill.index))
                .Concat((save.research.history ?? Array.Empty<ResearchEntry>()).Where(entry => !entry.forgotten).Select(Describe));
        }

        private static LegacyPlayerCareerDraftRules.DraftSkill Describe(ResearchEntry entry)
        {
            var attack = ResearchRules.attacks.Single(item => item.id == entry.attack);
            var effect = ResearchRules.effects.Single(item => item.id == entry.effect);
            return new LegacyPlayerCareerDraftRules.DraftSkill
            {
                index = entry.index, hero = entry.hero, character = entry.character, level = entry.level,
                id = entry.attack, effect = entry.effect, tag = attack.tag, type = attack.type,
                name = attack.name, effectName = effect.name
            };
        }

        private static int ResearchSpent(Checkpoint save, int hero, int character) =>
            (save.research.history ?? Array.Empty<ResearchEntry>())
                .Where(entry => entry.hero == hero && entry.character == character).Sum(entry => ResearchSkillCost(entry.level));

        private static int GrossCommonResearchUnderstanding(Checkpoint save, int character) =>
            RewardsFromFlags(save.thirdEvening.claimedGoals).Where(reward => reward.kind == ThirdEveningRewardKind.HeroUnderstanding &&
                reward.common && reward.character == character).Sum(reward => reward.amount);

        private static LegacyPlayerCareerDraftRules.Champion ResearchChampion(int hero) =>
            LegacyPlayerCareerDraftRules.Original.champions.FirstOrDefault(item => item.id == hero);

        private static bool ValidResearchTarget(int hero, int character, int level, out LegacyPlayerCareerDraftRules.Champion champion)
        {
            champion = ResearchChampion(hero);
            return level >= 1 && (hero == 0
                ? level <= 3 && ResearchRules.roles.Any(role => role.character == character)
                : level <= ResearchLevelRequirements.Length && character == 0 && champion != null);
        }

        private static bool ResearchLevelUnlocked(Checkpoint save, LegacyPlayerCareerDraftRules.Champion champion, int character, int level)
        {
            if (champion != null && level == 1)
                return true;
            bool common = champion == null;
            return ResearchRewards(save).Any(reward => reward.kind == ThirdEveningRewardKind.UnlockSkillLevel &&
                reward.level == level && reward.common == common &&
                (common ? reward.character == character : champion.characters.Contains(reward.character)));
        }

        private static IEnumerable<ThirdEveningReward> ResearchRewards(Checkpoint save) => RewardsFromFlags(save.thirdEvening.claimedGoals)
            .Concat(ThirdEveningPracticeTeams(save.thirdEvening).Where((_, index) => HasFlag(save.thirdEvening.defeatedTeams, index))
                .SelectMany(team => team.rewards));

        private static bool ResearchEffectUnlocked(Checkpoint save, int effect) =>
            ResearchRules.effects.Any(item => item.id == effect &&
                (item.initial || ResearchRewards(save).Any(reward => reward.kind == ThirdEveningRewardKind.SkillEffect && reward.itemId == effect) ||
                    NpcEarnedRewards(save).Any(reward => reward.talent == effect)));

        private static bool ResearchEffectFits(int effect, int type) => ResearchRules.effects.Any(item =>
            item.id == effect && (item.types is not { Length: > 0 } || item.types.Contains(type)));

        private static bool ResearchAttackFits(ResearchAttack attack, LegacyPlayerCareerDraftRules.Champion champion, int character) =>
            champion == null
                ? ResearchRules.roles.Any(role => role.character == character && role.types.Contains(attack.type))
                : attack.tag == champion.tag && ResearchRules.roles.Any(role =>
                    champion.characters.Contains(role.character) && role.types.Contains(attack.type));

        private static bool ResearchSkillFits(LegacyPlayerCareerDraftRules.DraftSkill skill, LegacyPlayerCareerDraftRules.Champion hero) =>
            skill.tag == hero.tag && (skill.hero == 0 ? hero.characters.Contains(skill.character) : skill.hero == hero.id);
    }
}
