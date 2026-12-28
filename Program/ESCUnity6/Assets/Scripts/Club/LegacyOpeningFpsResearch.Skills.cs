using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningFpsResearch
    {
        // Released CfgPlayerFpsSkill has five successive tiers for each name, all with the same requirements by tier.
        private static readonly (string Chinese, string English)[] SkillNames =
        {
            ("枪械·M4之王", "Weapons · M4 King"), ("枪械·AK之王", "Weapons · AK King"),
            ("枪械·AWP之王", "Weapons · AWP King"), ("枪械·沙鹰之王", "Weapons · Deagle King"),
            ("防守·无敌架枪", "Defense · Lockdown"), ("防守·交叉火力", "Defense · Crossfire"),
            ("防守·致命射击", "Defense · Deadeye"), ("进攻·血性钢枪", "Attack · Fearless"),
            ("进攻·神经表现", "Attack · Wild Card"), ("进攻·经济局之王", "Attack · Eco King"),
            ("进攻·顽强抵抗", "Attack · Last Stand")
        };
        private static readonly (string Chinese, string English)[] KnowledgeNames =
        {
            ("沙鹰理解", "Deagle knowledge"), ("AK 理解", "AK knowledge"), ("M4 理解", "M4 knowledge"),
            ("AWP 理解", "AWP knowledge"), ("交叉火力理解", "Crossfire knowledge"),
            ("架枪理解", "Holding angles"), ("探身理解", "Peeking"), ("推进理解", "Pushing"), ("投掷物理解", "Utility")
        };
        private static readonly int[] SkillCosts = { 2, 3, 5, 10, 20 };
        private static readonly float[] CriticalBonuses = { .10f, .15f, .20f, .25f, .30f };
        // CfgFpsKnowledge.lua, in the same five-tier groups as SkillNames.
        private static readonly string[] SkillIcons =
        {
            "icon_m4-king", "icon_ak-king", "icom_awp-king", "icon_desert-king",
            "icon_Invincible-frame-grab", "icon_crossfire-king", "icon_deadly-shooting",
            "icon_Hemorrhagic-steel", "icon_nerve", "icon_money-king", "icon_resistance"
        };
        internal static string SkillIcon(int skillId) => SkillIcons[(skillId - 1) / 5];

        internal static int[] ReplaySkills(int[] ids, float bonus)
        {
            if (ids == null || ids.Length == 0)
                return Array.Empty<int>();
            float total = 0;
            foreach (int id in ids)
            {
                if (!ValidSkill(id))
                    throw new InvalidDataException("Invalid FPS replay skill.");
                total += SkillCriticalBonus(id);
            }
            if (Math.Abs(total - bonus) > .00001f)
                throw new InvalidDataException("FPS replay skills differ from the recorded bonus.");
            return ids;
        }
        internal const int M4Knowledge = 4, PeekKnowledge = 8;

        [Serializable]
        internal struct TechniqueKnowledge
        {
            public int memberId, knowledgeId, count;
        }

        [Serializable]
        internal struct LearnedSkill
        {
            public int memberId, skillId, mapId;
        }

        private readonly Dictionary<(int Member, int Id), int> techniqueKnowledge = new();
        private readonly List<LearnedSkill> learnedSkills = new();

        internal static int SkillFamilies => SkillNames.Length;
        internal static int SkillId(int family, int level) => family * 5 + level;
        internal static int SkillLevel(int skillId) => (skillId - 1) % 5 + 1;
        private static string DisplayName((string Chinese, string English) name) => Localize(name.Chinese, name.English);
        internal static string SkillName(int skillId) => DisplayName(SkillNames[(skillId - 1) / 5]);
        internal static string TechniqueName(int knowledgeId) => DisplayName(KnowledgeNames[knowledgeId - 2]);
        internal static int SkillCost(int level) => SkillCosts[level - 1];
        internal static int PeekCost(int level) => 1 << level;
        internal int TechniqueCount(int memberId, int knowledgeId) => techniqueKnowledge.GetValueOrDefault((memberId, knowledgeId));
        internal IEnumerable<LearnedSkill> Learned(int memberId) => learnedSkills.Where(skill => skill.memberId == memberId);
        internal int UsedSkillCapacity(int memberId) => Learned(memberId).Sum(skill => SkillCost(SkillLevel(skill.skillId)));
        internal static float SkillCriticalBonus(int skillId) => CriticalBonuses[SkillLevel(skillId) - 1];

        internal float Ak47CriticalBonus(int memberId)
        {
            float bonus = 0;
            foreach (var skill in Learned(memberId))
                bonus += SkillCriticalBonus(skill.skillId);
            return bonus;
        }

        internal int SkillCapacity(int memberId)
        {
            var member = league.AllPlayerMembers.FirstOrDefault(candidate => candidate.Id == memberId);
            if (member == null)
                return 0;
            int configured = member.Draft.Development.Capacity;
            // Keep the original 50–69 fallback without changing the campaign's existing random sequence.
            return configured > 0 ? configured : new Random(unchecked(seed * 397 ^ memberId)).Next(50, 70);
        }

        internal int SkillDays(int memberId, int level, int coachId, DateTime day)
        {
            var member = league.AllPlayerMembers.FirstOrDefault(candidate => candidate.Id == memberId);
            var coach = league.CoachesOn(day).FirstOrDefault(item => item.Staff.Id == coachId).Staff;
            if (member == null || coach == null || level is < 1 or > 5)
                return 0;
            int role = Array.IndexOf(LegacyStarterRoster.FpsSlots, member.Draft.Positions[0]);
            float ability = role >= 0 ? coach.Abilities[role] : 0f;
            return ability > 20 + level * 10 ? level >= 4 ? 5 : 4 : 6;
        }

        internal string SkillStartBlocker(int memberId, int mapId, int skillId, int coachId, DateTime day)
        {
            if (league.GameType != LegacyOpeningConfig.Game.FPS || league.Stage != LegacyOpeningLeague.OpeningStage.Confirmed ||
                !HasMember(memberId) || !ValidMap(mapId) || !ValidSkill(skillId))
                return Localize("请选择俱乐部选手、地图和技巧。", "Select a club player, map and skill.");
            if (Active(memberId) != null)
                return Localize("该选手已有研发正在进行。", "This player is already researching.");
            int level = SkillLevel(skillId);
            if (Count(memberId, mapId, level) < 1)
                return Localize("需要一份同地图、同星级的地图理解。", "Requires map knowledge for this map at the same tier.");
            if (TechniqueCount(memberId, M4Knowledge) < level || TechniqueCount(memberId, PeekKnowledge) < PeekCost(level))
                return Localize("枪械或协作理解不足。", "Insufficient weapon or teamwork knowledge.");
            return SkillDays(memberId, level, coachId, day) == 0 ? Localize("请选择在任教练。", "Select an active coach.") : "";
        }

        internal bool TryStartSkill(int memberId, int mapId, int skillId, int coachId, DateTime day)
        {
            if (day.Date < league.OpeningDate || SkillStartBlocker(memberId, mapId, skillId, coachId, day).Length != 0)
                return false;
            var member = league.AllPlayerMembers.First(candidate => candidate.Id == memberId);
            int level = SkillLevel(skillId);
            var project = new Project
            {
                id = projects.Count + 1, memberId = memberId, memberName = member.Draft.PlayerIdentity.Nickname,
                mapId = mapId, level = level, skillId = skillId, coachId = coachId,
                skillDays = SkillDays(memberId, level, coachId, day), startedTicks = day.Date.Ticks
            };
            SetCount(memberId, mapId, level, Count(memberId, mapId, level) - 1);
            // The release removes the map row from the material names, while the cost list retains that first row.
            SpendTechnique(memberId, M4Knowledge, level);
            SpendTechnique(memberId, PeekKnowledge, PeekCost(level));
            projects.Add(project);
            return true;
        }

        private void SpendTechnique(int memberId, int knowledgeId, int cost)
        {
            int remaining = TechniqueCount(memberId, knowledgeId) - cost;
            if (remaining == 0)
                techniqueKnowledge.Remove((memberId, knowledgeId));
            else
                techniqueKnowledge[(memberId, knowledgeId)] = remaining;
        }

        internal bool TryForgetSkill(int memberId, int index)
        {
            if (index < 0 || !HasMember(memberId))
                return false;
            var skill = Learned(memberId).Skip(index).FirstOrDefault();
            return skill.skillId != 0 && learnedSkills.Remove(skill);
        }

        private static bool ValidSkill(int skillId) => skillId >= 1 && skillId <= SkillFamilies * 5;

        private static bool ValidProject(Project project) => project.IsSkill
            ? ValidSkill(project.skillId) && project.level == SkillLevel(project.skillId) &&
                project.skillDays is >= 4 and <= 6 && project.coachId != 0
            : project.level is >= 2 and <= 5 && project.coachId == 0 && project.skillDays == 0;

        private void RestoreSkills(Saved saved)
        {
            foreach (var item in saved.techniqueKnowledge ?? Array.Empty<TechniqueKnowledge>())
                if (item.knowledgeId is < 2 or > 10 || item.count <= 0 ||
                    !techniqueKnowledge.TryAdd((item.memberId, item.knowledgeId), item.count))
                    throw new InvalidDataException("Invalid saved FPS technique knowledge.");
            foreach (var skill in saved.learnedSkills ?? Array.Empty<LearnedSkill>())
            {
                if (!ValidMap(skill.mapId) || !ValidSkill(skill.skillId))
                    throw new InvalidDataException("Invalid saved FPS skill.");
                learnedSkills.Add(skill);
            }
        }
    }
}
