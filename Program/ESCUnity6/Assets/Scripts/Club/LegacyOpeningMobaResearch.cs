using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ESportsClub.Configuration;
using UnityEngine;
using XLua;
using static ESportsClub.Club.LegacyOpeningConfig;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using HeroSkill = ESportsClub.Club.LegacyStarterRoster.HeroSkill;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Random = System.Random;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningMobaResearch
    {
        internal enum State { Running, Ready, Learned, Discarded, Interrupted }

        [Serializable]
        internal struct HeroProgress
        {
            public int hero, previous;
        }

        internal sealed class Project
        {
            internal int Id { get; }
            internal int MemberId { get; }
            internal string MemberName { get; }
            internal int CoachId { get; }
            internal string CoachName { get; }
            internal int Target { get; }
            internal HeroSkill Skill { get; }
            internal DateTime StartedOn { get; }
            internal DateTime DueOn { get; }
            internal State Status { get; set; }
            internal bool IsRead { get; set; }
            internal HeroProgress[] Progress { get; set; } = Array.Empty<HeroProgress>();

            internal Project(int id, int member, string name, int coach, string coachName, int target,
                HeroSkill skill, DateTime started, DateTime due, State status = State.Running, bool isRead = false) =>
                (Id, MemberId, MemberName, CoachId, CoachName, Target, Skill, StartedOn, DueOn, Status, IsRead) =
                (id, member, name, coach, coachName, target, skill, started, due, status, isRead);
        }

        private static readonly string[] Roles = { "", "Fighters", "Master", "Assassin", "Tank", "Shooter", "Support" };
        private static readonly string[][] RoleSkills =
        {
            Array.Empty<string>(), new[] { "MeleeAttack" }, new[] { "Dart", "RemotePoke" },
            new[] { "Dart" }, new[] { "MeleeAttack" }, new[] { "RemotePoke" }, new[] { "Protect" }
        };

        private static readonly Lazy<Rules> Original = new(() => new Rules());
        private readonly LegacyOpeningLeague league;
        private readonly int seed;
        private readonly List<Project> projects = new();
        private readonly HashSet<int> changedMembers = new();
        private DateTime latest;

        internal LegacyOpeningMobaResearch(LegacyOpeningLeague league, int seed) =>
            (this.league, this.seed, latest) = (league, seed, league.OpeningDate.Date);

        internal IReadOnlyList<Project> Projects => projects.AsReadOnly();
        internal bool HasPending => league.Settings.IsEmailEnabled(Email.PlayerResearch) &&
            !league.Settings.IsEmailAutoConfirmed(Email.PlayerResearch) &&
            projects.Any(project => project.Status == State.Ready);
        internal int UnreadCount => !league.Settings.IsEmailEnabled(Email.PlayerResearch) ? 0 :
            projects.Count(project => IsResult(project) && !project.IsRead);

        internal IEnumerable<Project> Visible(DateTime day) => !league.Settings.IsEmailEnabled(Email.PlayerResearch)
            ? Enumerable.Empty<Project>() : projects.Where(project => IsResult(project) && project.DueOn <= day.Date &&
                (project.Status == State.Ready || project.DueOn >= day.Date.AddDays(-30)));

        internal static int Cost(int level) => Original.Value.Cost[level - 1];
        internal static int Days(int level) => Original.Value.Days[level - 1];
        internal static float RequiredStars(int level) => Original.Value.Stars[level - 1];
        internal IReadOnlyList<string> SkillTypes(int target)
        {
            if (target < 0 && target >= -6)
                return RoleSkills[-target];
            if (!league.DevelopmentRules.ContainsChampion(target))
                return Array.Empty<string>();
            return league.DevelopmentRules.GetChampion(target).Roles
                .SelectMany(role => RoleSkills[Array.IndexOf(Roles, role)]).Distinct().ToArray();
        }

        internal (int HeroId, int Level)? NextSkill(Member member)
        {
            if (projects.Any(project => project.MemberId == member.Id && project.Status == State.Running))
                return null;
            // EMGameAdvise tests all champions, including those at zero stars. The threshold
            // is strict for advice even though the actual project accepts the exact cost.
            var mastered = member.Draft.Development.Skills.Where(skill => skill.HeroId > 0)
                .GroupBy(skill => skill.HeroId).ToDictionary(group => group.Key, group => group.Max(skill => skill.Stars));
            foreach (var hero in league.DevelopmentRules.Champions)
            {
                int next = mastered.GetValueOrDefault(hero.Id) + 1;
                if (next <= 5 && league.Communication.HeroUnderstanding(member.Id, hero.Id) > Cost(next))
                    return (hero.Id, next);
            }
            return null;
        }

        internal string StartBlocker(int memberId, int target, string type, int level)
        {
            if (league.RunningMobaDraft != null)
                return Localize("本局结束后才能开始研发。", "Finish this game before starting research.");
            var member = FindMember(memberId);
            if (member == null)
                return Localize("该选手已离队。", "This player has left the club.");
            if (!league.CoachesOn(league.StaffDate).Any())
                return Localize("需要在任教练指导。", "An active coach is required.");
            if (projects.Any(project => project.MemberId == memberId && project.Status == State.Running))
                return Localize("该选手有研发正在进行。", "This player is already researching.");
            if (level < 1 || level > (target > 0 ? 5 : 3) || !SkillTypes(target).Contains(type))
                return Localize("该英雄或定位不支持所选技巧。", "This skill is unavailable for the selected hero or role.");
            float requiredStars = RequiredStars(level);
            if (Stars(member) < requiredStars)
                return Localize($"选手总评须达到 {requiredStars:0.#} 星。", requiredStars == 1
                    ? "Requires a player rating of 1 star." : $"Requires a player rating of {requiredStars:0.#} stars.");
            return league.Communication.HeroUnderstanding(memberId, target) < Cost(level) ?
                Localize("英雄理解不足。", "Insufficient hero knowledge.") : "";
        }

        internal bool TryStart(int memberId, int target, string type, int level, DateTime day, out string error) =>
            TryStartWithCoach(memberId, target, type, level, day, null, out error);

        internal bool TryStartWithCoach(int memberId, int target, string type, int level, DateTime day, int? coachId, out string error)
        {
            error = StartBlocker(memberId, target, type, level);
            if (error.Length != 0 || day.Date < latest)
                return false;

            int id = projects.Count + 1;
            var effects = Original.Value.Effects[type];
            var random = For(id, day.Date, memberId);
            var member = FindMember(memberId);
            var coach = league.CoachesOn(day).FirstOrDefault(item => !coachId.HasValue || item.Staff.Id == coachId).Staff;
            if (coach == null)
            {
                error = Localize("需要在任教练指导。", "An active coach is required.");
                return false;
            }
            var skill = new HeroSkill(type, level, effects[Next(random, 0, effects.Length)],
                Math.Max(target, 0), target < 0 ? Roles[-target] : "", 5);
            if (!league.Communication.TrySpendUnderstanding(memberId, target, Cost(level)))
            {
                error = Localize("英雄理解不足。", "Insufficient hero knowledge.");
                return false;
            }
            projects.Add(new Project(id, memberId, DisplayName(member), coach.Id, coach.Name,
                target, skill, day.Date, day.Date.AddDays(Days(level))));
            return true;
        }

        internal void AdvanceThrough(DateTime day)
        {
            if (day.Date < latest || league.Stage != LegacyOpeningLeague.OpeningStage.Confirmed)
                return;
            latest = day.Date;
            foreach (var project in projects)
            {
                if (project.Status == State.Running)
                {
                    if (FindMember(project.MemberId) == null || !league.StaffRecruitment.StaysEmployed(
                        project.CoachId, project.StartedOn, latest, beforeRetirement: true))
                        project.Status = State.Interrupted;
                    else if (project.DueOn <= latest)
                    {
                        project.Progress = CompareMastery(FindMember(project.MemberId), project.Skill);
                        project.Status = State.Ready;
                    }
                }
                if (project.Status != State.Ready)
                    continue;
                if (FindMember(project.MemberId) == null)
                    project.Status = State.Interrupted;
                else if (league.Settings.IsEmailAutoConfirmed(Email.PlayerResearch))
                    TryLearn(project.Id, out _);
            }
        }

        // The original email compares the best compatible skill when research finishes.
        // Store only the rises, so learning or forgetting later cannot rewrite the letter.
        private HeroProgress[] CompareMastery(Member member, HeroSkill result)
        {
            var rules = league.DevelopmentRules;
            var development = member.Draft.Development;
            return rules.Champions.Where(hero => result.HeroId != 0 ? result.HeroId == hero.Id
                    : hero.Roles.Contains(result.Character))
                .Select(hero => new HeroProgress
                {
                    hero = hero.Id,
                    previous = rules.GetHeroSkills(development, hero).Select(skill => skill.Stars).DefaultIfEmpty().Max()
                })
                .Where(row => row.previous < result.Stars).ToArray();
        }

        internal void InterruptForPlayer(int memberId)
        {
            foreach (var project in projects)
                if (project.MemberId == memberId && project.Status is State.Running or State.Ready)
                    project.Status = State.Interrupted;
        }

        internal static bool IsResult(Project project) => project.Status is State.Ready or State.Learned or State.Discarded;

        internal void MarkRead(int id)
        {
            if (Find(id) is { } project && IsResult(project))
                project.IsRead = true;
        }

        internal string LearnBlocker(int id)
        {
            var project = Find(id);
            if (project?.Status != State.Ready)
                return Localize("该研发成果尚不能领取。", "This result is unavailable.");
            if (league.RunningMobaDraft != null)
                return Localize("本局结束后才能学习技巧。", "Finish this game before learning a skill.");
            var member = FindMember(project.MemberId);
            if (member == null)
                return Localize("该选手已离队。", "This player has left the club.");
            var development = member.Draft.Development;
            if (SkillPoints(project.Skill) > development.Capacity)
                return Localize("该技巧超过选手的容量上限，遗忘其他技巧也无法学习。",
                    "This skill exceeds the player's total capacity, even after forgetting other skills.");
            return development.SkillCost + SkillPoints(project.Skill) > development.Capacity
                ? Localize("技巧容量不足。可遗忘已有技巧，再领取研发成果。", "Skill capacity reached. Forget another skill first.") : "";
        }

        internal bool CanMakeRoom(Project project)
        {
            if (project?.Status != State.Ready || league.RunningMobaDraft != null ||
                FindMember(project.MemberId) is not { } member)
                return false;
            var development = member.Draft.Development;
            float cost = SkillPoints(project.Skill);
            return cost <= development.Capacity && development.SkillCost + cost > development.Capacity;
        }

        // The result letter and the removal panel may have been open across a roster refresh.
        // Verify the exact displayed inventory and remaining capacity before forgetting anything.
        internal bool TryReplaceAndLearn(int id, HeroSkill[] snapshot, int[] selection)
        {
            var project = Find(id);
            if (!CanMakeRoom(project) || snapshot == null || selection == null || selection.Length == 0)
                return false;
            var development = FindMember(project.MemberId).Draft.Development;
            if (!development.Skills.SequenceEqual(snapshot) || selection.Distinct().Count() != selection.Length ||
                selection.Any(index => index < 0 || index >= snapshot.Length))
                return false;
            float remaining = snapshot.Where((_, index) => !selection.Contains(index)).Sum(SkillPoints);
            if (remaining + SkillPoints(project.Skill) > development.Capacity)
                return false;
            return TryForgetMany(project.MemberId, selection) && TryLearn(id, out _);
        }

        internal bool TryLearn(int id, out string error)
        {
            error = LearnBlocker(id);
            if (error.Length > 0)
                return false;
            var project = Find(id);
            var member = FindMember(project.MemberId);
            SetSkills(member, member.Draft.Development.Skills.Append(project.Skill));
            league.PreparedMobaDraft?.RefreshPlayerSkills(member.Id);
            project.Status = State.Learned;
            project.IsRead = true;
            return true;
        }

        internal bool TryDiscard(int id)
        {
            if (Find(id) is not { Status: State.Ready } project)
                return false;
            project.Status = State.Discarded;
            project.IsRead = true;
            return true;
        }

        internal bool TryForgetMany(int memberId, IEnumerable<int> selection)
        {
            var member = FindMember(memberId);
            if (member == null || league.RunningMobaDraft != null || selection == null)
                return false;
            var indices = selection.Distinct().OrderByDescending(i => i).ToArray();
            if (indices.Length == 0 || indices[^1] < 0 || indices[0] >= member.Draft.Development.Skills.Count)
                return false;
            // Validate every index before changing knowledge or a parked draft. Descending
            // order preserves the positions of the remaining selections.
            foreach (int index in indices)
                if (!TryForget(memberId, index))
                    throw new InvalidOperationException("Training roster changed during skill removal.");
            return true;
        }

        internal bool TryForget(int memberId, int index)
        {
            var member = FindMember(memberId);
            if (member == null || league.RunningMobaDraft != null || index < 0 ||
                index >= member.Draft.Development.Skills.Count)
                return false;
            var skills = member.Draft.Development.Skills;
            var skill = skills[index];
            int target = skill.HeroId > 0 ? skill.HeroId : -Array.IndexOf(Roles, skill.Character);
            league.Communication.FixUnderstanding(memberId, target);
            SetSkills(member, skills.Where((_, position) => position != index));
            league.PreparedMobaDraft?.RefreshPlayerSkills(member.Id, index);
            return true;
        }

        internal Dictionary<int, (int Hero, int Role, int Common)> RecordGame(LegacyOpeningMobaMatchInput input, int winSide)
        {
            var gains = new Dictionary<int, (int Hero, int Role, int Common)>();
            var random = For(input.Seed, input.Fixture.Date.Date, input.GameNumber);
            foreach (var starter in input.Player.Starters)
            {
                var member = FindMember(starter.MemberId);
                if (member == null)
                    continue;
                var skills = member.Draft.Development.Skills;
                int index = starter.SkillIndex - 1;
                int level = index >= 0 && index < skills.Count ? skills[index].Stars : 1;
                var reward = Original.Value.Output[level - 1];
                bool won = winSide == input.Player.Index;
                int amount = Roll(random, reward.Base);
                if (won)
                    amount += Roll(random, reward.Win);
                if (Stars(member) >= RequiredStars(level) + 0.5f)
                    amount += Roll(random, reward.Star);
                // Report the amount actually credited after the 1,000 point cap, without another roll.
                int heroGain = league.Communication.AddMatchUnderstanding(member.Id, starter.HeroId, amount);
                int role = 0, shared = 0;

                if (won && (float)random.NextDouble() <= 0.25f)
                {
                    int common = Roll(random, reward.Common);
                    if (common > 0)
                    {
                        var roles = league.DevelopmentRules.GetChampion(starter.HeroId).Roles;
                        role = -Array.IndexOf(Roles, roles[Next(random, 0, roles.Length)]);
                        shared = league.Communication.AddMatchUnderstanding(member.Id, role, common);
                    }
                }

                gains[member.Id] = (heroGain, role, shared);
                if (starter.SelectedSkillEffectId == 0 || !skills.Any(skill =>
                        skill.EffectId == starter.SelectedSkillEffectId && skill.HiddenUses > 0))
                    continue;
                SetSkills(member, skills.Select(skill => skill.EffectId == starter.SelectedSkillEffectId && skill.HiddenUses > 0
                    ? skill.WithHiddenUses(skill.HiddenUses - 1) : skill));
            }
            return gains;
        }

        private void SetSkills(Member member, IEnumerable<HeroSkill> skills)
        {
            var entries = skills.ToArray();
            var old = member.Draft.Development;
            var specialization = new LegacyStarterRoster.Specialization(entries, old.Capacity, entries.Sum(SkillPoints),
                old.Styles.ToArray(), old.AbilityAging.ToArray());
            league.ReplaceOwnedMember(member, member.WithDraft(member.Draft.WithSpecialization(specialization)));
            changedMembers.Add(member.Id);
        }

        internal float SkillPoints(HeroSkill skill) => league.DevelopmentRules.Cost(skill.Stars, skill.HeroId != 0);
        private float Stars(Member member) => member.Draft.GetOverallRating(league.RatingMagnification) / 20;
        private Member FindMember(int id) => league.AllPlayerMembers.FirstOrDefault(member => member.Id == id);
        private Project Find(int id) => id > 0 && id <= projects.Count ? projects[id - 1] : null;
        private static string DisplayName(Member member) => string.IsNullOrWhiteSpace(member.Draft.PlayerIdentity.Nickname)
            ? member.Draft.PlayerIdentity.Name : member.Draft.PlayerIdentity.Nickname;

        private static int Roll(Random random, int[] range) => Next(random, range[0], range[1] + 1);
        private static int Next(Random random, int min, int max) => min == max ? min : min + random.Next() % (max - min);
        private Random For(int key, DateTime day, int subject) =>
            new(unchecked(seed * 16_777_619 ^ key * 104729 ^ (int)(day.Ticks / TimeSpan.TicksPerDay) * 397 ^ subject));

        private sealed class Rules
        {
            internal readonly int[] Cost, Days;
            internal readonly float[] Stars = new float[5];
            internal readonly Dictionary<string, int[]> Effects = new(StringComparer.Ordinal);
            internal readonly (int[] Base, int[] Win, int[] Star, int[] Common)[] Output = new (int[], int[], int[], int[])[5];

            internal Rules()
            {
                using var lua = new LuaEnv();
                using var common = LuaConfigLoader.LoadTable(lua, Asset("Configuration/Lua/global_params.lua"), "CfgCommon");
                using var cost = Table(common, "heroUnderstandingResearchConsume", "CfgCommon");
                using var time = Table(common, "heroUnderstandingResearchTime", "CfgCommon");
                Cost = Integers(cost, "value", "heroUnderstandingResearchConsume");
                Days = Integers(time, "value", "heroUnderstandingResearchTime");
                const string path = "Configuration/LegacyOpening/CfgMOBASimChampions.lua";
                using var scope = LuaConfigLoader.LoadScope(lua, Asset(path));
                using var thresholds = Table(scope, "CfgMobaSkillMatchOutput", path);
                thresholds.ForEach<int, LuaTable>((_, row) =>
                {
                    using (row)
                        Stars[Integer(row, "materialLevel", "CfgMobaSkillMatchOutput") - 1] =
                            (float)Number(row, "star", "CfgMobaSkillMatchOutput");
                });
                using var skillRows = Table(scope, "CfgMobaSkill", path);
                var effects = new List<(int Id, string Type)>();
                skillRows.ForEach<int, LuaTable>((id, row) =>
                {
                    using (row)
                        effects.Add((id, row.Get<string>("skillType")));
                });
                foreach (var group in effects.OrderBy(effect => effect.Id).GroupBy(effect => effect.Type))
                    Effects.Add(group.Key, group.Select(effect => effect.Id).ToArray());

                using var outputs = Table(scope, "CfgMobaUnderstandMatchOutput", path);
                const string context = "CfgMobaUnderstandMatchOutput";
                for (int level = 1; level <= Output.Length; level++)
                {
                    using var row = Table(outputs, level, context);
                    Output[level - 1] = (Integers(row, "baseOutput", context), Integers(row, "winAdd", context),
                        Integers(row, "starAdd", context), Integers(row, "winAddCommon", context));
                }
            }

            private static TextAsset Asset(string path) => Resources.Load<TextAsset>(path) ??
                throw new FileNotFoundException($"Missing original MOBA research table {path}.");
        }

        // Save entries keep the deployed skill order, because BP stores one-based skill indices.
        [Serializable]
        internal sealed class Saved
        {
            public long date;
            public SavedProject[] projects;
            public SavedRoster[] roster;
        }

        [Serializable]
        internal sealed class SavedProject
        {
            public int id, member, coach, target;
            public string name, coachName;
            public SavedSkill skill;
            public HeroProgress[] progress;
            public long started;
            public State state;
            public bool read;
        }

        [Serializable]
        internal sealed class SavedRoster
        {
            public int member;
            public SavedSkill[] skills;
        }

        [Serializable]
        internal sealed class SavedSkill
        {
            public string type, role;
            public int star, effect, hero, hiddenUses;
        }

        internal Saved Capture() => new()
        {
            date = latest.Ticks,
            projects = projects.Select(project => new SavedProject
            {
                id = project.Id, member = project.MemberId, name = project.MemberName, coach = project.CoachId,
                coachName = project.CoachName, target = project.Target, skill = Store(project.Skill),
                started = project.StartedOn.Ticks, state = project.Status, read = project.IsRead,
                progress = project.Progress.ToArray()
            }).ToArray(),
            roster = league.AllPlayerMembers.Where(member => changedMembers.Contains(member.Id))
                .OrderBy(member => member.Id).Select(member => new SavedRoster
                {
                    member = member.Id, skills = member.Draft.Development.Skills.Select(Store).ToArray()
                }).ToArray()
        };

        internal void Restore(Saved saved, DateTime day)
        {
            projects.Clear();
            changedMembers.Clear();
            latest = day.Date;
            if (saved == null)
                return;
            latest = ReadDay(saved.date);
            if (latest < league.OpeningDate.Date || latest > day.Date)
                throw new InvalidDataException("Invalid MOBA research calendar.");

            foreach (var row in saved.roster ?? Array.Empty<SavedRoster>())
            {
                var member = row == null ? null : FindMember(row.member);
                if (member == null || row.skills == null || changedMembers.Contains(row.member))
                    throw new InvalidDataException("Invalid MOBA skills roster.");
                var skills = row.skills.Select(ReadSkill).ToArray();
                SetSkills(member, skills);
            }

            var running = new HashSet<int>();
            foreach (var row in saved.projects ?? Array.Empty<SavedProject>())
            {
                if (row == null || row.id != projects.Count + 1 || row.member <= 0 || row.coach <= 0 ||
                    !Enum.IsDefined(typeof(State), row.state) || string.IsNullOrWhiteSpace(row.name) ||
                    string.IsNullOrWhiteSpace(row.coachName))
                    throw new InvalidDataException("Invalid MOBA research project.");
                var skill = ReadSkill(row.skill);
                var started = ReadDay(row.started);
                var due = started.AddDays(Days(skill.Stars));
                if (started < league.OpeningDate.Date || started > day.Date ||
                    row.target != (skill.HeroId > 0 ? skill.HeroId : -Array.IndexOf(Roles, skill.Character)) ||
                    !SkillTypes(row.target).Contains(skill.Type) ||
                    (row.state == State.Running && (!running.Add(row.member) || due <= latest)) ||
                    (row.state is State.Ready or State.Learned or State.Discarded && due > latest))
                    throw new InvalidDataException("Invalid MOBA research result state.");
                var progress = row.progress ?? Array.Empty<HeroProgress>();
                if (progress.Any(p => !league.DevelopmentRules.ContainsChampion(p.hero) ||
                        p.previous < 0 || p.previous >= skill.Stars ||
                        (skill.HeroId > 0 ? p.hero != skill.HeroId :
                            !league.DevelopmentRules.GetChampion(p.hero).Roles.Contains(skill.Character))) ||
                    progress.Select(p => p.hero).Distinct().Count() != progress.Length)
                    throw new InvalidDataException("Invalid MOBA research progress.");
                projects.Add(new Project(row.id, row.member, row.name, row.coach, row.coachName, row.target,
                    skill, started, due, row.state, row.read) { Progress = progress.ToArray() });
            }
        }

        private static DateTime ReadDay(long ticks) => ticks >= 0 && ticks <= DateTime.MaxValue.Ticks && ticks % TimeSpan.TicksPerDay == 0
            ? new DateTime(ticks) : throw new InvalidDataException("Invalid MOBA research date.");

        private static SavedSkill Store(HeroSkill skill) => new()
        {
            star = skill.Stars, type = skill.Type, effect = skill.EffectId, role = skill.Character, hero = skill.HeroId,
            hiddenUses = skill.HiddenUses
        };

        private HeroSkill ReadSkill(SavedSkill row)
        {
            if (row == null || string.IsNullOrEmpty(row.type) || row.star < 1 || row.star > (row.hero > 0 ? 5 : 3) ||
                row.hiddenUses is < 0 or > 5 || !Original.Value.Effects.TryGetValue(row.type, out var effects) ||
                !effects.Contains(row.effect) || (row.hero > 0 ? !league.DevelopmentRules.ContainsChampion(row.hero) :
                    !Roles.Skip(1).Contains(row.role)))
                throw new InvalidDataException("Invalid MOBA skill in checkpoint.");
            return new HeroSkill(row.type, row.star, row.effect, row.hero, row.role, row.hiddenUses);
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        private LegacyOpeningMobaResearch mobaResearch;
        internal LegacyOpeningMobaResearch MobaResearch => mobaResearch ??= new LegacyOpeningMobaResearch(this, gameSeed);
    }
}
