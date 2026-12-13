using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using ESportsClub.Simulation;
using DraftMode = ESportsClub.Club.LegacyPlayerCareer.DraftMode;
using PracticeProgress = ESportsClub.Club.LegacyPlayerCareer.PracticeProgress;
using PracticeDefinition = ESportsClub.Club.LegacyPlayerCareer.PracticeDefinition;

namespace ESportsClub.Club
{
    internal static class LegacyPlayerCareerDraftRules
    {
        [Serializable]
        internal sealed class Definition
        {
            public Champion[] champions;
            public SourceRole[] roles;
            public string[] tutorial;
            public int[] slotDuties, heroTalentLimits;
        }

        [Serializable]
        internal sealed class Champion
        {
            public int id, tag;
            public int[] characters, counters;
        }

        [Serializable]
        internal sealed class SourceRole
        {
            public int id;
            public Talent[] talents;
            public DraftSkill[] skills;
        }

        [Serializable]
        internal sealed class Talent
        {
            public int id, cost;
            public string name, icon;
            public int[] characters;
        }

        [Serializable]
        internal sealed class DraftSkill
        {
            public int index, id, level, character, hero, effect, tag, type;
            public string name, effectName;
        }

        internal readonly struct Decision
        {
            internal bool IsBan { get; }
            internal int Side { get; }
            internal int Slot { get; }
            internal int HeroId { get; }
            internal DraftSkill Skill { get; }

            internal Decision(bool isBan, int side, int slot, int heroId, DraftSkill skill) =>
                (IsBan, Side, Slot, HeroId, Skill) = (isBan, side, slot, heroId, skill);
        }

        private readonly struct Candidate
        {
            internal Champion Hero { get; }
            internal DraftSkill Skill { get; }
            internal int Level => Skill?.level ?? 0;
            internal int Tail => Hero.id % 10;

            internal Candidate(Champion hero, DraftSkill skill) => (Hero, Skill) = (hero, skill);
        }

        private static Definition definition;
        internal static Definition Original => definition ??= JsonUtility.FromJson<Definition>(
            Resources.Load<TextAsset>("PlayerCareer/Practice/draft").text);
        internal static int TurnCount => LegacyPlayerCareer.Practice.banSides.Length + LegacyPlayerCareer.Practice.pickOrder.Length;

        private static readonly Lazy<SourceRole[]> QualifierRoles = new(() =>
            JsonUtility.FromJson<Definition>(Resources.Load<TextAsset>("PlayerCareer/Qualifier/draft_roles").text).roles);
        private static readonly Lazy<SourceRole[]> PreliminaryRoles = new(() =>
            JsonUtility.FromJson<Definition>(Resources.Load<TextAsset>("PlayerCareer/Qualifier/preliminary_roles").text).roles);
        internal static readonly Talent CoachDefenseTalent = new()
        {
            id = 30003, name = "意志的声援", cost = 50, characters = new[] { 4 },
            icon = "PlayerCareer/Practice/TalentIcons/talent_4"
        };
        internal static Talent QualifierTalent(uint id) => AuthoredRelationTalent(id) ??
            QualifierRoles.Value.Concat(PreliminaryRoles.Value).Concat(LegacyPlayerCareer.MayDraftRoles)
                .Concat(LegacyPlayerCareer.MayKnockoutDraftRoles).Concat(LegacyPlayerCareer.MayAcGameDraftRoles)
                .Concat(LegacyPlayerCareer.JuneDraftRoles).SelectMany(role => role.talents).FirstOrDefault(talent => talent.id == id);

        internal static Talent AuthoredRelationTalent(uint id)
        {
            if (id == CoachDefenseTalent.id)
                return CoachDefenseTalent;
            return LegacyCareerRelationTalents.TryGet(id, out var source)
                ? new Talent { id = source.id, name = source.name, icon = source.icon, cost = source.cost, characters = source.characters }
                : null;
        }

        internal static int ReleasedTalentId(int id) => id switch
        {
            1001 => 10001,
            2001 => 20001,
            3001 => 30001,
            4001 => 40001,
            4003 => 40003,
            5004 => 50004,
            _ => id
        };

        internal static IEnumerable<Talent> StarterTalents(SourceRole role, int version) => version == 0
            ? role.talents : role.talents.Select(talent => ReleasedTalentId(talent.id) == talent.id
                ? talent : QualifierTalent((uint)ReleasedTalentId(talent.id)));

        private static Dictionary<int, SourceRole> roleCatalog;
        internal static SourceRole GetRole(int id) => (roleCatalog ??= Original.roles.Concat(
            JsonUtility.FromJson<Definition>(Resources.Load<TextAsset>("PlayerCareer/Practice/evening_draft").text).roles)
            .Concat(QualifierRoles.Value).Concat(PreliminaryRoles.Value).Concat(LegacyPlayerCareer.MayDraftRoles).Concat(LegacyPlayerCareer.MayKnockoutDraftRoles).Concat(LegacyPlayerCareer.MayAcGameDraftRoles).Concat(LegacyPlayerCareer.JuneDraftRoles)
            .ToDictionary(role => role.id))[id];

        internal static IReadOnlyList<Decision> Play(int seed, IReadOnlyList<int> lineup, int playerRoleId, int turns) =>
            PlayAgainst(seed, lineup, playerRoleId, turns, LegacyPlayerCareer.Practice);

        internal static IReadOnlyList<Decision> PlayAgainst(int seed, IReadOnlyList<int> lineup, int playerRoleId,
            int turns, PracticeDefinition source) => PlayCore(seed, lineup, playerRoleId, turns, source, default, null);

        internal static IReadOnlyList<Decision> PlayConfigured(int playerRoleId, PracticeDefinition source,
            PracticeProgress draft, IReadOnlyList<DraftSkill> researched) =>
            PlayCore(draft.draftSeed, draft.lineup, playerRoleId, draft.draftTurn, source, draft, researched);

        internal static (bool IsBan, int Side, int Slot) Turn(PracticeDefinition source, int index)
        {
            if (index < source.banSides.Length)
                return (true, source.banSides[index], index / 2);
            int position = source.pickOrder[index - source.banSides.Length];
            return (false, position / 10, position % 10);
        }

        internal static bool IsChampion(int heroId) => Original.champions.Any(hero => hero.id == heroId);

        internal static IReadOnlyList<DraftSkill> SkillsFor(int roleId, int heroId, IReadOnlyList<DraftSkill> researched = null) =>
            SkillsFor(GetRole(roleId), Original.champions.Single(hero => hero.id == heroId), researched);

        private static IReadOnlyList<Decision> PlayCore(int seed, IReadOnlyList<int> lineup, int playerRoleId, int turns,
            PracticeDefinition source, PracticeProgress draft, IReadOnlyList<DraftSkill> researched)
        {
            var decisions = new List<Decision>(turns);
            if (turns == 0)
                return decisions;

            var roles = new[]
            {
                lineup.Take(5).Select(member => GetRole(member == 0 ? playerRoleId : source.squad.Single(p => p.id == member).role)).ToArray(),
                source.opponents.Select(member => GetRole(member.role)).ToArray()
            };
            var pools = roles.Select((team, side) => team.Select((role, slot) =>
                HeroPool(role, side == 0 && lineup[slot] == 0 ? researched : null)).ToArray()).ToArray();
            var protectedHeroes = pools.Select(team => team.SelectMany(members =>
                OriginalSort(members, CompareLevels).Take(2).Select(candidate => candidate.Hero.id)).ToHashSet()).ToArray();
            var used = new HashSet<int>();
            var picks = new Candidate[2, 5];
            var random = new LegacyMobaRandom(seed);
            var manual = draft.heroLocks ?? Array.Empty<LegacyPlayerCareer.PracticeHeroLock>();
            var skillChoices = draft.skillLocks ?? Array.Empty<LegacyPlayerCareer.PracticeSkillLock>();
            var preferences = draft.picks ?? Array.Empty<LegacyPlayerCareer.HeroPreferences>();
            int manualIndex = 0;

            for (int turn = 0; turn < turns; turn++)
            {
                var (isBan, side, slot) = Turn(source, turn);
                int chosenHero = 0;
                if (side == 0 && draft.mode == DraftMode.Hand)
                {
                    if (manualIndex >= manual.Length || manual[manualIndex].turn != turn)
                        throw new InvalidOperationException("A manual draft turn is missing its locked choice.");
                    chosenHero = manual[manualIndex++].hero;
                    if (!IsChampion(chosenHero) || used.Contains(chosenHero))
                        throw new InvalidOperationException("A manual draft turn locked an unavailable hero.");
                }
                else if (side == 0 && draft.mode == DraftMode.CustomAuto)
                {
                    var priority = isBan ? draft.bans : preferences.FirstOrDefault(entry => entry.member == lineup[slot]).heroes;
                    chosenHero = priority?.FirstOrDefault(hero => !used.Contains(hero)) ?? 0;
                }

                if (isBan)
                {
                    if (chosenHero != 0)
                    {
                        used.Add(chosenHero);
                        decisions.Add(new Decision(true, side, slot, chosenHero, null));
                        continue;
                    }

                    int teamTail = side == 0 ? 0 : source.id % 10;
                    var opponent = OriginalSort(pools[1 - side].SelectMany(pool => pool)
                        .GroupBy(candidate => (candidate.Hero.id, candidate.Level)).Select(group => group.First()),
                        (first, second) => ComparePool(first, second, teamTail));
                    int offset = 0;
                    while (offset < 5 && (float)random.NextDouble() > (offset < 3 ? .75f : .60f))
                        offset++;
                    var banned = opponent.Skip(offset).First(candidate =>
                        !used.Contains(candidate.Hero.id) && !protectedHeroes[side].Contains(candidate.Hero.id));
                    used.Add(banned.Hero.id);
                    decisions.Add(new Decision(true, side, slot, banned.Hero.id, null));
                    continue;
                }

                var required = roles[side][slot].talents.SelectMany(talent => talent.characters).ToHashSet();
                var pool = pools[side][slot];
                var chosen = chosenHero != 0 ? pool.Single(candidate => candidate.Hero.id == chosenHero) :
                    OriginalSort(pool, (first, second) =>
                {
                    int level = CompareLevels(first, second);
                    if (level != 0)
                        return level;
                    // Keep the source comparison order even when both heroes meet the talent requirement.
                    if (second.Hero.characters.Any(required.Contains))
                        return 1;
                    if (first.Hero.characters.Any(required.Contains))
                        return -1;
                    return second.Tail.CompareTo(first.Tail);
                }).First(candidate => !used.Contains(candidate.Hero.id));

                var rival = picks[1 - side, slot];
                if (chosenHero == 0 && (rival.Hero == null || chosen.Level > rival.Level || !chosen.Hero.counters.Contains(rival.Hero.id)))
                    random.Next(); // The original fallback consumes an integer draw for the one eligible candidate.
                picks[side, slot] = chosen;
                used.Add(chosen.Hero.id);

                int skillIndex = side == 0 ? skillChoices.FirstOrDefault(skill => skill.slot == slot).skill : 0;
                var skill = skillIndex == 0 ? chosen.Skill : SkillsFor(roles[side][slot], chosen.Hero,
                    lineup[slot] == 0 ? researched : null).SingleOrDefault(candidate => candidate.index == skillIndex)
                    ?? throw new InvalidOperationException("A locked skill does not belong to this role and hero.");
                decisions.Add(new Decision(false, side, slot, chosen.Hero.id, skill));
            }
            return decisions;
        }

        private static Candidate[] HeroPool(SourceRole role, IReadOnlyList<DraftSkill> researched) =>
            Original.champions.Select(hero => new Candidate(hero, SkillsFor(role, hero, researched).FirstOrDefault())).ToArray();

        private static DraftSkill[] SkillsFor(SourceRole role, Champion hero, IReadOnlyList<DraftSkill> researched)
        {
            var source = researched ?? role.skills;
            return OriginalSort(source.Where(skill => skill.tag == hero.tag &&
                (skill.hero == 0 ? hero.characters.Contains(skill.character) : skill.hero == hero.id)),
                (first, second) => second.level.CompareTo(first.level));
        }

        private static int CompareLevels(Candidate first, Candidate second) => second.Level.CompareTo(first.Level);
        private static int ComparePool(Candidate first, Candidate second, int teamTail) => first.Level == second.Level ?
            ((second.Tail + teamTail) % 10).CompareTo((first.Tail + teamTail) % 10) : CompareLevels(first, second);

        // Steam build 3483620's Mono List.Sort(Comparison<T>) partitions at the midpoint.
        // The old order determines the protected heroes on ties and the first talent-suited pick.
        private static T[] OriginalSort<T>(IEnumerable<T> source, Comparison<T> compare)
        {
            var items = source.ToArray();
            Sort(0, items.Length - 1);
            return items;

            void Sort(int left, int right)
            {
                if (left >= right)
                    return;
                int low = left, high = right;
                T pivot = items[left + (right - left) / 2];
                while (true)
                {
                    while (low < right && compare(items[low], pivot) < 0)
                        low++;
                    while (high > left && compare(pivot, items[high]) < 0)
                        high--;
                    if (low > high)
                        break;
                    (items[low], items[high]) = (items[high], items[low]);
                    low++;
                    high--;
                }
                Sort(left, high);
                Sort(low, right);
            }
        }
    }

    internal sealed partial class LegacyPlayerCareer
    {
        private IReadOnlyList<LegacyPlayerCareerDraftRules.Decision> draftDecisions =
            Array.Empty<LegacyPlayerCareerDraftRules.Decision>();
        private int cachedDraftSeed, cachedDraftOpponent;
        private PracticeSkillLock[] cachedSkillLocks;
        static partial void CollectResearchDraftSkills(Checkpoint save, List<LegacyPlayerCareerDraftRules.DraftSkill> skills);

        private static IReadOnlyList<LegacyPlayerCareerDraftRules.DraftSkill> DraftResearch(Checkpoint save)
        {
            if (!IsFollowUpMatchNode(save.node) ||
                save.research.history is not { Length: > 0 } && save.research.forgottenStartingSkills is not { Length: > 0 })
                return null;

            var skills = new List<LegacyPlayerCareerDraftRules.DraftSkill>();
            CollectResearchDraftSkills(save, skills);
            return skills;
        }
        internal bool PracticeDraftStarted => current.practice.draftSeed > 0;
        internal int PracticeDraftTurn => current.practice.draftTurn;
        internal IReadOnlyList<LegacyPlayerCareerDraftRules.Decision> PracticeDraftDecisions
        {
            get
            {
                if (draftDecisions.Count != PracticeDraftTurn || cachedDraftSeed != current.practice.draftSeed ||
                    cachedDraftOpponent != current.practice.opponent || cachedSkillLocks != current.practice.skillLocks)
                {
                    cachedDraftSeed = current.practice.draftSeed;
                    cachedDraftOpponent = current.practice.opponent;
                    cachedSkillLocks = current.practice.skillLocks;
                    draftDecisions = IsFollowUpMatch && current.practice.draftRules != 0
                        ? LegacyPlayerCareerDraftRules.PlayConfigured(PlayerRole.id, ActivePracticeOpponent, current.practice, DraftResearch(current))
                        : LegacyPlayerCareerDraftRules.PlayAgainst(cachedDraftSeed, current.practice.lineup,
                            PlayerRole.id, PracticeDraftTurn, ActivePracticeOpponent);
                }
                return draftDecisions;
            }
        }

        internal bool BeginPracticeDraft() => BeginPracticeDraft(UnityEngine.Random.Range(1, int.MaxValue));

        internal bool BeginPracticeDraft(int seed)
        {
            if (Node.action != "PracticeTutorial" || PracticeDraftStarted || seed <= 0)
                return false;
            var next = current;
            next.practice.draftSeed = seed;
            next.practice.draftRules = IsFollowUpMatch ? 1 : 0;
            Commit(next, Node.id);
            return true;
        }

        internal bool AdvancePracticeDraft()
        {
            if (!HasPracticeDraftTurn || PracticeDraftNeedsInput)
                return false;
            CommitPracticeDraftTurn(current);
            return true;
        }

        private bool HasPracticeDraftTurn => Node.action == "PracticeTutorial" && PracticeDraftStarted &&
            PracticeDraftTurn < LegacyPlayerCareerDraftRules.TurnCount;

        internal bool PracticeDraftNeedsInput => HasPracticeDraftTurn && IsFollowUpMatch && current.practice.draftRules != 0 &&
            PreferredDraftMode == DraftMode.Hand && LegacyPlayerCareerDraftRules.Turn(ActivePracticeOpponent, PracticeDraftTurn).Side == 0;

        internal bool CanLockPracticeHero(int heroId) => PracticeDraftNeedsInput &&
            LegacyPlayerCareerDraftRules.IsChampion(heroId) && PracticeDraftDecisions.All(turn => turn.HeroId != heroId);

        internal bool TryLockPracticeHero(int heroId)
        {
            if (!CanLockPracticeHero(heroId))
                return false;
            var next = current;
            next.practice.heroLocks = (current.practice.heroLocks ?? Array.Empty<PracticeHeroLock>())
                .Append(new PracticeHeroLock { turn = PracticeDraftTurn, hero = heroId }).ToArray();
            CommitPracticeDraftTurn(next);
            return true;
        }

        private void CommitPracticeDraftTurn(Checkpoint next)
        {
            next.practice.draftTurn++;
            Commit(next, next.practice.draftTurn == LegacyPlayerCareerDraftRules.TurnCount ? Node.next[0] : Node.id);
        }

        internal bool CanChoosePracticeDraftSkills => IsFollowUpMatch && current.practice.draftRules != 0 &&
            PracticeDraftTurn == LegacyPlayerCareerDraftRules.TurnCount && Node.action is "PracticeDuty" or "PracticeTalents" or "PracticeTactics";

        internal IReadOnlyList<LegacyPlayerCareerDraftRules.DraftSkill> PracticeDraftSkills(int slot)
        {
            if (!CanChoosePracticeDraftSkills || (uint)slot >= 5)
                return Array.Empty<LegacyPlayerCareerDraftRules.DraftSkill>();
            return SkillsForDraftedRole(0, slot, PracticePick(0, slot).HeroId);
        }

        internal int PracticeHeroMastery(int side, int slot)
        {
            var pick = PracticePick(side, slot);
            if (!IsFollowUpMatch || current.practice.draftRules == 0)
                return pick.Skill?.level ?? 0;
            return SkillsForDraftedRole(side, slot, pick.HeroId).Select(skill => skill.level).DefaultIfEmpty().Max();
        }

        private IReadOnlyList<LegacyPlayerCareerDraftRules.DraftSkill> SkillsForDraftedRole(int side, int slot, int heroId)
        {
            int memberId = MemberIdFor(side, slot);
            return LegacyPlayerCareerDraftRules.SkillsFor(RoleFor(side, slot).id, heroId, memberId == 0 ? DraftResearch(current) : null);
        }

        internal bool TryChoosePracticeDraftSkill(int slot, int skillIndex)
        {
            if (!PracticeDraftSkills(slot).Any(skill => skill.index == skillIndex) || PracticePick(0, slot).Skill?.index == skillIndex)
                return false;
            var next = current;
            next.practice.skillLocks = (current.practice.skillLocks ?? Array.Empty<PracticeSkillLock>())
                .Where(choice => choice.slot != slot).Append(new PracticeSkillLock { slot = slot, skill = skillIndex }).ToArray();
            Commit(next, Node.id);
            return true;
        }
    }
}
