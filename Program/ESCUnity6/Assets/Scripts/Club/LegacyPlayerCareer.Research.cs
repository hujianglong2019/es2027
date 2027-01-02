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
            internal string DisplayName => LegacyTitleGameSettings.English && character > 0 && character < EnglishTrainingClasses.Length
                ? EnglishTrainingClasses[character] : name;
        }

        private static string SkillTarget(int target) => target switch
        {
            0 => LegacyTitleGameSettings.Localize("目标  任意单体", "Target  One ally or enemy"),
            1 => LegacyTitleGameSettings.Localize("目标  敌方单体", "Target  One enemy"),
            2 => LegacyTitleGameSettings.Localize("目标  友方单体", "Target  One ally"),
            3 => LegacyTitleGameSettings.Localize("目标  自身", "Target  Self"),
            _ => throw new ArgumentOutOfRangeException(nameof(target))
        };

        [Serializable]
        internal sealed class ResearchAttack
        {
            public int id, type, tag, target, range;
            public string name, description, icon;
            internal string DisplayName => AttackName(id, name);

            // UICareerResearchPreviewPanel gets both the target and the range from the attack,
            // independently of the additional effect. A zero range uses the hero's attack range.
            internal string DisplayDescription
            {
                get
                {
                    bool en = LegacyTitleGameSettings.English;
                    string reach = range > 0 ? range.ToString() : en ? "Hero attack range" : "英雄攻击距离";
                    string damage = tag switch
                    {
                        0 => en ? "Damage = total attack × 4.8" : "伤害 = 英雄总攻击 × 4.8",
                        1 => en ? "Physical damage = physical attack × mastery factor" : "物理伤害 = 物攻 × 熟练度系数",
                        2 => en ? "Magic damage = magic attack × mastery factor" : "魔法伤害 = 魔攻 × 熟练度系数",
                        _ => description
                    };
                    if (target == 0)
                        damage += en ? "\nAllies take no damage." : "\n不会对友方造成伤害。";
                    return $"{SkillTarget(target)}\n{(en ? "Range" : "范围")}  {reach}\n{damage}";
                }
            }
        }

        [Serializable]
        internal sealed class ResearchEffect
        {
            public int id, target, condition;
            public float playerCountRange;
            public string name, description, icon;
            public int[] types;
            public bool initial;
            internal string DisplayName => EffectName(id, name);
            internal string Detail => $"{SkillTarget(target)}\n{DisplayDescription}";
            internal string DisplayDescription => id switch
            {
                40409011 => LegacyTitleGameSettings.Localize("战斗中，物攻和魔攻 +5。",
                    "In battle, physical and magic attack +5."),
                40409012 => LegacyTitleGameSettings.Localize("战斗中，物攻和魔攻 +10%。",
                    "In battle, physical and magic attack +10%."),
                40409013 => LegacyTitleGameSettings.Localize("战斗中，物防和魔防 +2。",
                    "In battle, physical and magic defense +2."),
                40409014 => LegacyTitleGameSettings.Localize("战斗中，物防和魔防 +10%。",
                    "In battle, physical and magic defense +10%."),
                40409015 => LegacyTitleGameSettings.Localize("战斗中，基础物穿和法穿 +10%。",
                    "In battle, base physical and magic penetration +10%."),
                40409501 => LegacyTitleGameSettings.Localize("战斗中，物攻和魔攻 +10。",
                    "In battle, physical and magic attack +10."),
                40409502 => LegacyTitleGameSettings.Localize("战斗中，物攻和魔攻 +15%。",
                    "In battle, physical and magic attack +15%."),
                40409503 => LegacyTitleGameSettings.Localize("战斗中，物防和魔防 +4。",
                    "In battle, physical and magic defense +4."),
                40409504 => LegacyTitleGameSettings.Localize("战斗中，物防和魔防 +15%。",
                    "In battle, physical and magic defense +15%."),
                40409505 => LegacyTitleGameSettings.Localize("战斗中，基础物穿和法穿 +15%。",
                    "In battle, base physical and magic penetration +15%."),
                40402011 => LegacyTitleGameSettings.Localize("攻击后，1.5 范围内至多有 2 名敌人时，接下来 1 回合的初始行动值变为 50。",
                    "After attacking with at most 2 enemies within 1.5, set starting action to 50 for 1 turn."),
                40402012 => LegacyTitleGameSettings.Localize("战斗中进入爆发状态。",
                    "Enter burst mode in battle."),
                40402013 => LegacyTitleGameSettings.Localize("攻击后，目标生命值不高于 50% 时，接下来 1 回合的初始行动值变为 50。",
                    "If the target has 50% HP or less after the attack, set starting action to 50 for 1 turn."),
                40402014 => LegacyTitleGameSettings.Localize("攻击生命值不高于 50% 的目标时，本次物攻和魔攻 +25%。",
                    "Attacking a target at 50% HP or less grants +25% physical and magic attack for this hit."),
                40402015 => LegacyTitleGameSettings.Localize("击败目标后，接下来 1 回合的初始行动值变为 50。",
                    "After defeating the target, set starting action to 50 for 1 turn."),
                40402016 => LegacyTitleGameSettings.Localize("攻击行动值不高于 60 的目标时，本次物攻和魔攻 +25%。",
                    "Attacking a target with 60 action or less grants +25% physical and magic attack for this hit."),
                40402017 => LegacyTitleGameSettings.Localize("攻击远程系目标时，本次物攻和魔攻 +25%。",
                    "Gain +25% physical and magic attack for this hit against a Ranged target."),
                40401012 => LegacyTitleGameSettings.Localize("攻击后，自身生命值不高于 50% 时，目标行动值 -40。",
                    "After attacking at 50% HP or less, target action -40."),
                40401013 => LegacyTitleGameSettings.Localize("攻击后，自身生命值不低于 75% 时，目标物攻和魔攻 -25%，持续 1 回合。",
                    "After attacking at 75% HP or more, target physical and magic attack -25% for 1 turn."),
                40401014 => LegacyTitleGameSettings.Localize("攻击后，自身生命值不高于 50% 时，自身物防和魔防 +25%，持续 1 回合。",
                    "After attacking at 50% HP or less, gain +25% physical and magic defense for 1 turn."),
                40401015 => LegacyTitleGameSettings.Localize("攻击后，1.5 范围内至少有 3 名友方单位时，目标行动值 -40。",
                    "After attacking with at least 3 allies within 1.5, target action -40."),
                40401016 or 40404011 => LegacyTitleGameSettings.Localize("攻击后，1.5 范围内至多有 2 名敌人时，目标行动值 -40。",
                    "After attacking with at most 2 enemies within 1.5, target action -40."),
                40401017 => LegacyTitleGameSettings.Localize("攻击爆发系目标时，本次物攻和魔攻 +25%。",
                    "Gain +25% physical and magic attack for this hit against a Burst target."),
                40401011 => LegacyTitleGameSettings.Localize("攻击后，自身生命值不低于 75% 时，目标行动值 -40。",
                    "After attacking at 75% HP or more, target action -40."),
                40404012 => LegacyTitleGameSettings.Localize("攻击后显示 1 回合的转移标记，数值为自身单杀的 50%。实际属性不变。",
                    "After attacking, mark a 50% Solo Kill transfer for 1 turn. Stats stay the same."),
                40404013 => LegacyTitleGameSettings.Localize("攻击后显示 1 回合的转移标记，数值为自身团战的 50%。实际属性不变。",
                    "After attacking, mark a 50% Teamfight transfer for 1 turn. Stats stay the same."),
                40404014 => LegacyTitleGameSettings.Localize("攻击后，目标物攻和魔攻 -30%，持续 1 回合。",
                    "After attacking, target physical and magic attack -30% for 1 turn."),
                40404015 => LegacyTitleGameSettings.Localize("攻击后，目标物防和魔防 -30%，持续 1 回合。",
                    "After attacking, target physical and magic defense -30% for 1 turn."),
                40404016 => LegacyTitleGameSettings.Localize("攻击后，目标生命值不低于 60% 时，目标行动值 +50。",
                    "After attacking a target with at least 60% HP, target action +50."),
                40404017 => LegacyTitleGameSettings.Localize("攻击后，目标行动值 +30。",
                    "After attacking, target action +30."),
                40403011 => LegacyTitleGameSettings.Localize("攻击后，1 范围内敌人数为 0时，接下来 1 回合的初始行动值变为 35。",
                    "After attacking with 0 enemies within 1, set starting action to 35 for 1 turn."),
                40403012 => LegacyTitleGameSettings.Localize("攻击距离不小于 2 时，攻击后物攻和魔攻 +10%，持续 3 回合。",
                    "After attacking from at least 2 away, gain 10% physical and magic attack for 3 turns."),
                40403013 => LegacyTitleGameSettings.Localize("攻击后，自身生命值不低于 50% 时，物穿 +5%，持续 3 回合。",
                    "After attacking at 50% HP or more, gain 5% physical penetration for 3 turns."),
                40403014 => LegacyTitleGameSettings.Localize("攻击距离不小于 2 时，接下来 1 回合的初始行动值变为 35。",
                    "After attacking from at least 2 away, set starting action to 35 for 1 turn."),
                40403015 => LegacyTitleGameSettings.Localize("攻击近身系目标后，魔攻 +7%，持续 3 回合。",
                    "After attacking a Melee target, gain 7% magic attack for 3 turns."),
                40403016 => LegacyTitleGameSettings.Localize("攻击近身系目标后，物攻 +7%，持续 3 回合。",
                    "After attacking a Melee target, gain 7% physical attack for 3 turns."),
                40403017 => LegacyTitleGameSettings.Localize("攻击近身系目标时，本次物攻和魔攻 +25%。",
                    "Gain +25% physical and magic attack for this hit against a Melee target."),
                _ => description
            };
        }

        // Local translations for PlayerCareer/Research/catalog. Keep the released IDs,
        // including effects with the same name but different conditions or modifiers.
        // 301/302 use the attacker's AD/AP in CalculateDamage. Keep the original data and save keys.
        internal static string AttackName(int id, string original) => !LegacyTitleGameSettings.English ? id switch
        {
            301 => "近身物攻", 302 => "近身魔攻", _ => original
        } : id switch
        {
            901 => "Basic skill", 101 => "Physical burst", 102 => "Magic burst",
            301 => "Physical melee", 302 => "Magic melee",
            401 => "Physical support", 402 => "Magic support", 201 => "Ranged physical", 202 => "Ranged magic",
            _ => original
        };

        internal static string EffectName(int id, string original) => !LegacyTitleGameSettings.English ? original : id switch
        {
            40409011 => "Battle Surge", 40409012 => "Fighting Spirit", 40409013 => "Iron Skin",
            40409014 => "Arcane Armor", 40409015 => "True Sight", 40409501 => "Pristine",
            40409502 => "War God's Blessing", 40409503 => "Iron Shield", 40409504 => "Arcane Shield",
            40409505 => "Piercing Shot", 40402011 => "Absorb Hostility", 40402012 => "Dual Nature",
            40402013 => "Absorb Weakness", 40402014 or 40404014 => "Twin Blade Charge",
            40402015 or 40404015 => "Soul Drain", 40402016 or 40404016 => "Nightmare Strike",
            40402017 or 40404017 => "Range Check", 40401012 or 40401014 => "Bloodlust",
            40401013 => "Suppression", 40401015 => "King's Order", 40401016 => "General's Order",
            40401017 => "Super Ignite", 40401011 => "Vine of Life", 40404011 => "Aura of Pressure",
            40404012 => "Knighting", 40404013 => "Combat Link", 40403011 => "Rest",
            40403012 => "Take Aim", 40403013 => "Eagle Eye", 40403014 => "Act Again",
            40403015 => "Gather Mana", 40403016 => "Reload", 40403017 => "Armor Break",
            _ => original
        };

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
        internal bool CanManageResearchSkills => CanOpenResearch ||
            HasPlayer && CanVisitFreeTime && !HasPendingLadder && !PendingResearch.HasValue;

        internal int ResearchCapacity => ResearchCapacityFor(current);
        private static int ResearchCapacityFor(Checkpoint save) => ResearchRules.capacity + (int)NpcRewardTotal(save, 22);
        internal bool HasResearchChanges => HasResearchChangesFor(current);

        private static bool HasResearchChangesFor(Checkpoint save) =>
            save.imported?.customPlayerSkills == true || save.research.history is { Length: > 0 } ||
            save.research.forgottenStartingSkills is { Length: > 0 };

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
                return LegacyTitleGameSettings.Localize("当前无法研发技巧", "Skill research is unavailable.");
            if (ResearchDraftSkills.Count >= ResearchCapacity)
                return LegacyTitleGameSettings.Localize("技巧池已满，请先遗忘一项技巧", "Your skill list is full. Forget a skill first.");
            if (!ValidResearchTarget(hero, character, level, out var champion) ||
                !ResearchLevelUnlocked(current, champion, character, level))
                return LegacyTitleGameSettings.Localize("尚未解锁该熟练度等级", "This mastery level is locked.");
            if (SettledMemberLevel(0) < ResearchRoleLevelRequired(level))
                return LegacyTitleGameSettings.Localize($"需要选手达到 Lv.{ResearchRoleLevelRequired(level)}",
                    $"Requires player Lv.{ResearchRoleLevelRequired(level)}.");
            if (ResearchUnderstanding(hero, character) < ResearchSkillCost(level))
                return hero == 0 ? LegacyTitleGameSettings.Localize("职业理解不足", "Not enough class knowledge.") :
                    LegacyTitleGameSettings.Localize("英雄理解不足", "Not enough hero knowledge.");
            var skill = ResearchRules.attacks.FirstOrDefault(item => item.id == attack);
            if (skill == null || !ResearchAttackFits(skill, champion, character))
                return hero == 0 ? LegacyTitleGameSettings.Localize("请选择该职业可用的技巧类型", "Choose a skill type for this class.") :
                    LegacyTitleGameSettings.Localize("请选择该英雄可用的技巧类型", "Choose a skill type this hero can use.");
            if (!ResearchEffectUnlocked(current, effect) || !ResearchEffectFits(effect, skill.type))
                return LegacyTitleGameSettings.Localize("请选择已经解锁且可搭配的效果", "Choose an unlocked, compatible effect.");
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
            if (!CanManageResearchSkills || PendingResearch.HasValue || !ResearchDraftSkills.Any(skill => skill.index == index))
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
            var starting = StartingResearchSkills(save, roleId);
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

        // The original already deducted understanding. Only new research belongs in the spending journal.
        private static LegacyPlayerCareerDraftRules.DraftSkill[] StartingResearchSkills(Checkpoint save, int roleId) =>
            save.imported?.SkillsFor(0) ?? LegacyPlayerCareerDraftRules.GetRole(roleId).skills;

        private static IEnumerable<LegacyPlayerCareerDraftRules.DraftSkill> ActiveResearchSkills(Checkpoint save, int roleId)
        {
            var forgotten = save.research.forgottenStartingSkills ?? Array.Empty<int>();
            return StartingResearchSkills(save, roleId).Where(skill => !forgotten.Contains(skill.index))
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
            (HasImportedBaseline(save) && save.imported.commonKnowledge is { Length: 7 } knowledge && (uint)character < knowledge.Length
                ? knowledge[character] : 0) +
            RewardsFromFlags(save.thirdEvening.claimedGoals & ~ImportedGoals(save)).Where(reward => reward.kind == ThirdEveningRewardKind.HeroUnderstanding &&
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

        internal static bool ResearchSkillFits(LegacyPlayerCareerDraftRules.DraftSkill skill, LegacyPlayerCareerDraftRules.Champion hero) =>
            skill.tag == hero.tag && (skill.hero == 0 ? hero.characters.Contains(skill.character) : skill.hero == hero.id);
    }
}
