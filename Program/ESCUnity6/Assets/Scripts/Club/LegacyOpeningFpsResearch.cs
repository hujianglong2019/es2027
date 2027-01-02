using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ESportsClub.Simulation;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningFpsResearch
    {
        // Steam Build 3483620: CfgMapKnowledgeLevelUp and EMDataFunctionTeamMember.HeroUnderstandMax.
        internal const int MaterialCost = 15;
        internal const int ResearchDays = 7;
        internal const int Capacity = 45;

        internal enum State { Running, Ready, Claimed, Discarded, Interrupted }

        [Serializable]
        internal struct Knowledge
        {
            public int memberId, mapId, level, count;
        }

        [Serializable]
        internal sealed class Project
        {
            public int id, memberId, mapId, level, skillId, coachId, skillDays;
            public long startedTicks;
            public string memberName, coachName;
            public bool mapImproved;
            public int previousMapLevel;
            public State state;
            public bool read;

            internal DateTime StartedOn => new(startedTicks);
            internal bool IsSkill => skillId != 0;
            internal DateTime DueOn => StartedOn.AddDays(IsSkill ? skillDays : ResearchDays);
            internal Project Copy() => (Project)MemberwiseClone();
        }

        [Serializable]
        internal sealed class Saved
        {
            public Knowledge[] knowledge;
            public Project[] projects;
            public TechniqueKnowledge[] techniqueKnowledge;
            public LearnedSkill[] learnedSkills;
        }

        private readonly LegacyOpeningLeague league;
        private readonly int seed;
        private readonly Dictionary<(int Member, int Map, int Level), int> knowledge = new();
        private readonly List<Project> projects = new();

        internal LegacyOpeningFpsResearch(LegacyOpeningLeague league, int seed) => (this.league, this.seed) = (league, seed);

        private bool MailEnabled => league.Settings.IsEmailEnabled(Email.PlayerFpsMapResearch);
        private bool AutoConfirm => league.Settings.IsEmailAutoConfirmed(Email.PlayerFpsMapResearch);
        internal bool HasPending => MailEnabled && projects.Any(project => project.state == State.Ready &&
            (!AutoConfirm || ClaimBlocker(project).Length != 0));
        private static bool IsResult(Project project) => project.state is State.Ready or State.Claimed or State.Discarded;
        internal int UnreadCount => MailEnabled ? projects.Count(project => IsResult(project) && !project.read) : 0;

        internal IEnumerable<Project> Visible(DateTime day) => MailEnabled
            ? projects.Where(project => IsResult(project) && project.DueOn <= day.Date &&
                (project.state == State.Ready || project.DueOn >= day.Date.AddDays(-30)))
            : Enumerable.Empty<Project>();

        internal static string MapName(int mapId) => mapId == 0
            ? LegacyTitleGameSettings.Localize("原档未记录地图", "Map not recorded") : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(
            LegacyFpsBattlefield.GetMapDefinition(mapId).Name);
        private static bool ValidMap(int mapId) => LegacyFpsBattlefield.AvailableMaps.Any(map => map.MapId == mapId);
        private bool HasMember(int memberId) => league.AllPlayerMembers.Any(member => member.Id == memberId);

        internal long KnowledgeCount(int memberId) => knowledge.Where(entry => entry.Key.Member == memberId)
            .Sum(entry => (long)entry.Value);
        internal int Count(int memberId, int mapId, int level) => knowledge.GetValueOrDefault((memberId, mapId, level));
        internal Project Active(int memberId) => projects.FirstOrDefault(project => project.memberId == memberId &&
            project.state == State.Running);
        internal Project AwaitingClaim(int memberId) => projects.FirstOrDefault(project => project.memberId == memberId &&
            project.state == State.Ready);
        internal Project Find(int id) => projects.FirstOrDefault(candidate => candidate.id == id);
        internal IEnumerable<Project> History(int memberId) => projects.Where(p => p.memberId == memberId).Reverse();

        internal string StartBlocker(int memberId, int mapId, int level)
        {
            if (league.GameType != LegacyOpeningConfig.Game.FPS || league.Stage != LegacyOpeningLeague.OpeningStage.Confirmed ||
                !HasMember(memberId) || !ValidMap(mapId) || level is < 2 or > 5)
                return Localize("请选择俱乐部选手、地图和二至五星理解。", "Select a club player, a map and tier 2–5.");
            if (Active(memberId) != null)
                return Localize("该选手已有研发正在进行。", "This player is already researching.");
            return Count(memberId, mapId, level - 1) >= MaterialCost ? "" :
                Localize("该地图的低一星理解不足。", "Insufficient knowledge of this map at the previous tier.");
        }

        internal bool TryStart(int memberId, int mapId, int level, DateTime day)
        {
            if (day.Date < league.OpeningDate || StartBlocker(memberId, mapId, level).Length != 0)
                return false;
            var member = league.AllPlayerMembers.First(candidate => candidate.Id == memberId);
            var project = new Project
            {
                id = projects.Count + 1, memberId = memberId, memberName = member.Draft.PlayerIdentity.Nickname,
                mapId = mapId, level = level, startedTicks = day.Date.Ticks
            };
            SetCount(memberId, mapId, level - 1, Count(memberId, mapId, level - 1) - MaterialCost);
            projects.Add(project);
            return true;
        }

        internal void InterruptForPlayer(int memberId)
        {
            foreach (var project in projects)
                if (project.memberId == memberId && project.state is State.Running or State.Ready)
                    project.state = State.Interrupted;
        }

        internal void AdvanceThrough(DateTime day)
        {
            foreach (var project in projects)
            {
                if (project.state == State.Running && project.DueOn <= day.Date)
                {
                    if (project.IsSkill)
                    {
                        int oldLevel = Learned(project.memberId).Where(skill => skill.mapId == project.mapId)
                            .Select(skill => SkillLevel(skill.skillId)).DefaultIfEmpty().Max();
                        project.mapImproved = oldLevel < project.level;
                        project.previousMapLevel = project.mapImproved ? oldLevel : 0;
                        project.coachName = league.TrainingCoach(project.coachId)?.Name;
                    }
                    project.state = State.Ready;
                }
                if (project.state == State.Ready && AutoConfirm)
                    TryClaim(project.id);
            }
        }

        internal string ClaimBlocker(Project project)
        {
            if (project?.state != State.Ready)
                return Localize("研发尚未完成。", "Research is incomplete.");
            if (!HasMember(project.memberId))
                return Localize("该选手已离队。", "This player has left the club.");
            if (project.IsSkill)
            {
                int limit = SkillCapacity(project.memberId);
                int cost = SkillCost(project.level);
                if (cost > limit)
                    return Localize($"技巧需要 {cost} 点容量，选手上限为 {limit}。遗忘也无法领取。",
                        $"This skill requires {cost} capacity. The player's limit is {limit}. Forgetting skills cannot make room.");
                int missing = UsedSkillCapacity(project.memberId) + cost - limit;
                return missing <= 0 ? "" : Localize($"技巧容量不足，还需腾出 {missing} 点。",
                    missing == 1 ? "Free 1 more skill point to claim." : $"Free {missing} more skill points to claim.");
            }
            long required = KnowledgeCount(project.memberId) + 1 - Capacity;
            return required <= 0 ? "" : Localize($"地图理解已满，需遗忘 {required} 份。",
                required == 1 ? "Map knowledge full. Forget one entry to claim." :
                $"Map knowledge full. Forget {required} entries to claim.");
        }

        internal bool CanMakeRoom(Project project) =>
            project?.state == State.Ready && HasMember(project.memberId) &&
            (!project.IsSkill || SkillCost(project.level) <= SkillCapacity(project.memberId)) &&
            ClaimBlocker(project).Length != 0;

        internal bool TryClaim(int id)
        {
            var project = Find(id);
            if (ClaimBlocker(project).Length != 0)
                return false;
            Credit(project);
            return true;
        }

        // The picker is a draft. Recheck ownership, order and capacity before removing anything.
        internal bool TryReplaceAndClaim(int id, LearnedSkill[] snapshot, int[] indexes, Knowledge[] materials,
            Knowledge[] mapSnapshot = null)
        {
            var project = Find(id);
            if (project?.state != State.Ready || !HasMember(project.memberId))
                return false;
            int member = project.memberId;
            if (project.IsSkill)
            {
                if (materials.Length != 0 || !Learned(member).SequenceEqual(snapshot) ||
                    indexes.Distinct().Count() != indexes.Length || indexes.Any(i => i < 0 || i >= snapshot.Length))
                    return false;
                int excess = UsedSkillCapacity(member) + SkillCost(project.level) - SkillCapacity(member);
                if (excess <= 0 || indexes.Sum(i => SkillCost(SkillLevel(snapshot[i].skillId))) < excess)
                    return false;
                RemoveSkills(member, indexes);
            }
            else
            {
                long excess = KnowledgeCount(member) + 1 - Capacity;
                long selected = materials.Sum(m => (long)m.count);
                // Only the mail form reviews the full inventory and confirms extra removals.
                if (indexes.Length != 0 || excess <= 0 || selected < excess ||
                    (mapSnapshot == null ? selected != excess : !MapMaterials(member).SequenceEqual(mapSnapshot)) ||
                    materials.Select(m => (m.mapId, m.level)).Distinct().Count() != materials.Length ||
                    materials.Any(m => m.memberId != member || m.count <= 0 || m.count > Count(member, m.mapId, m.level)))
                    return false;
                foreach (var m in materials)
                    SetCount(member, m.mapId, m.level, Count(member, m.mapId, m.level) - m.count);
            }
            Credit(project);
            return true;
        }

        private void Credit(Project project)
        {
            if (project.IsSkill)
                learnedSkills.Add(new LearnedSkill { memberId = project.memberId, skillId = project.skillId, mapId = project.mapId });
            else
            {
                int count = Count(project.memberId, project.mapId, project.level);
                SetCount(project.memberId, project.mapId, project.level, count + 1);
            }
            project.state = State.Claimed;
            project.read = true;
        }

        internal bool TryDiscard(int id)
        {
            var project = Find(id);
            if (project?.state != State.Ready)
                return false;
            project.state = State.Discarded;
            project.read = true;
            return true;
        }

        internal IEnumerable<Project> CurrentProjects => projects.Where(p => p.state is State.Running or State.Ready);

        internal IEnumerable<Knowledge> MapMaterials(int memberId) =>
            knowledge.Where(pair => pair.Key.Member == memberId)
                .OrderBy(pair => pair.Key.Map).ThenBy(pair => pair.Key.Level)
                .Select(pair => new Knowledge { memberId = memberId, mapId = pair.Key.Map, level = pair.Key.Level, count = pair.Value });

        internal IEnumerable<TechniqueKnowledge> TechniqueMaterials(int memberId) =>
            techniqueKnowledge.Where(pair => pair.Key.Member == memberId).OrderBy(pair => pair.Key.Id)
                .Select(pair => new TechniqueKnowledge { memberId = memberId, knowledgeId = pair.Key.Id, count = pair.Value });

        // In the original each map is a separate entry and each technique is one stack.
        // Validate every row before touching any inventory, including duplicate skills on different maps.
        internal bool TryForgetSelection(int member, Knowledge[] maps, TechniqueKnowledge[] techniques,
            LearnedSkill[] snapshot, int[] indexes)
        {
            if (!HasMember(member) || maps.Length + techniques.Length + indexes.Length == 0 ||
                maps.Select(m => (m.mapId, m.level)).Distinct().Count() != maps.Length ||
                maps.Any(m => m.memberId != member || m.count < 1 || m.count > Count(member, m.mapId, m.level)) ||
                techniques.Select(t => t.knowledgeId).Distinct().Count() != techniques.Length ||
                techniques.Any(t => t.memberId != member || t.count < 1 || t.count != TechniqueCount(member, t.knowledgeId)) ||
                !Learned(member).SequenceEqual(snapshot) || indexes.Distinct().Count() != indexes.Length ||
                indexes.Any(i => i < 0 || i >= snapshot.Length))
                return false;

            foreach (var map in maps)
                SetCount(member, map.mapId, map.level, Count(member, map.mapId, map.level) - map.count);
            foreach (var technique in techniques)
                techniqueKnowledge.Remove((member, technique.knowledgeId));
            RemoveSkills(member, indexes);
            return true;
        }

        private void RemoveSkills(int member, int[] indexes)
        {
            // Remove by position so identical skills on either side of another skill retain their order.
            var positions = Enumerable.Range(0, learnedSkills.Count).Where(i => learnedSkills[i].memberId == member).ToArray();
            foreach (int index in indexes.OrderByDescending(i => i))
                learnedSkills.RemoveAt(positions[index]);
        }

        internal bool TryForget(int memberId, int mapId, int level)
        {
            int count = Count(memberId, mapId, level);
            if (count == 0 || !HasMember(memberId))
                return false;
            SetCount(memberId, mapId, level, count - 1);
            return true;
        }

        private void SetCount(int memberId, int mapId, int level, int count)
        {
            var key = (memberId, mapId, level);
            if (count == 0)
                knowledge.Remove(key);
            else
                knowledge[key] = count;
        }

        internal Saved Capture() => knowledge.Count == 0 && projects.Count == 0 &&
            techniqueKnowledge.Count == 0 && learnedSkills.Count == 0 ? null : new Saved
        {
            knowledge = knowledge.OrderBy(entry => entry.Key).Select(entry => new Knowledge
            {
                memberId = entry.Key.Member, mapId = entry.Key.Map, level = entry.Key.Level, count = entry.Value
            }).ToArray(),
            projects = projects.Select(project => project.Copy()).ToArray(),
            techniqueKnowledge = techniqueKnowledge.OrderBy(entry => entry.Key).Select(entry => new TechniqueKnowledge
            {
                memberId = entry.Key.Member, knowledgeId = entry.Key.Id, count = entry.Value
            }).ToArray(),
            learnedSkills = learnedSkills.ToArray()
        };

        internal void Restore(Saved saved, DateTime day)
        {
            if (saved == null)
                return;
            foreach (var item in saved.knowledge ?? Array.Empty<Knowledge>())
                if (!ValidMap(item.mapId) || item.level is < 1 or > 5 || item.count < 1 ||
                    !knowledge.TryAdd((item.memberId, item.mapId, item.level), item.count))
                    throw new InvalidDataException("Invalid saved FPS map knowledge.");
            foreach (var project in saved.projects ?? Array.Empty<Project>())
            {
                if (project == null || project.id != projects.Count + 1 || !ValidMap(project.mapId) ||
                    !ValidProject(project) || !Enum.IsDefined(typeof(State), project.state) ||
                    (project.mapImproved && (!project.IsSkill || project.state == State.Running ||
                        project.previousMapLevel < 0 || project.previousMapLevel >= project.level)) ||
                    project.startedTicks < league.OpeningDate.Ticks || project.startedTicks > day.Date.Ticks ||
                    project.startedTicks % TimeSpan.TicksPerDay != 0 ||
                    (IsResult(project) && project.DueOn > day.Date) ||
                    (project.state == State.Interrupted && !league.LeftClubBetween(project.memberId, project.StartedOn, day.Date)) ||
                    (project.state == State.Running && Active(project.memberId) != null))
                    throw new InvalidDataException("Invalid saved FPS map research.");
                projects.Add(project.Copy());
            }
            RestoreSkills(saved);
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        private LegacyOpeningFpsResearch fpsResearch;
        internal LegacyOpeningFpsResearch FpsResearch => fpsResearch ??= new LegacyOpeningFpsResearch(this, gameSeed);
    }
}
