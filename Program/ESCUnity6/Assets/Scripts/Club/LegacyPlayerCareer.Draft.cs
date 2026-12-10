using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using ESportsClub.Simulation;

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

        private static Dictionary<int, SourceRole> roleCatalog;
        internal static SourceRole GetRole(int id) => (roleCatalog ??= Original.roles.Concat(
            JsonUtility.FromJson<Definition>(Resources.Load<TextAsset>("PlayerCareer/Practice/evening_draft").text).roles)
            .ToDictionary(role => role.id))[id];

        internal static IReadOnlyList<Decision> Play(int seed, IReadOnlyList<int> lineup, int playerRoleId, int turns) =>
            PlayAgainst(seed, lineup, playerRoleId, turns, LegacyPlayerCareer.Practice);

        internal static IReadOnlyList<Decision> PlayAgainst(int seed, IReadOnlyList<int> lineup, int playerRoleId,
            int turns, LegacyPlayerCareer.PracticeDefinition source)
        {
            var decisions = new List<Decision>(turns);
            if (turns == 0)
                return decisions;

            var roles = new[]
            {
                lineup.Take(5).Select(member => GetRole(member == 0 ? playerRoleId : source.squad.Single(p => p.id == member).role)).ToArray(),
                source.opponents.Select(member => GetRole(member.role)).ToArray()
            };
            var pools = roles.Select(team => team.Select(HeroPool).ToArray()).ToArray();
            var protectedHeroes = pools.Select(team => team.SelectMany(members =>
                OriginalSort(members, CompareLevels).Take(2).Select(candidate => candidate.Hero.id)).ToHashSet()).ToArray();
            var used = new HashSet<int>();
            var picks = new Candidate[2, 5];
            var random = new LegacyMobaRandom(seed);

            for (int turn = 0; turn < turns; turn++)
            {
                if (turn < source.banSides.Length)
                {
                    int side = source.banSides[turn];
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
                    decisions.Add(new Decision(true, side, turn / 2, banned.Hero.id, null));
                    continue;
                }

                int position = source.pickOrder[turn - source.banSides.Length];
                int pickSide = position / 10, slot = position % 10;
                var required = roles[pickSide][slot].talents.SelectMany(talent => talent.characters).ToHashSet();
                var chosen = OriginalSort(pools[pickSide][slot], (first, second) =>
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

                var rival = picks[1 - pickSide, slot];
                if (rival.Hero == null || chosen.Level > rival.Level || !chosen.Hero.counters.Contains(rival.Hero.id))
                    random.Next(); // Utility.Random consumes an integer draw even for the singleton eligible list.
                picks[pickSide, slot] = chosen;
                used.Add(chosen.Hero.id);
                decisions.Add(new Decision(false, pickSide, slot, chosen.Hero.id, chosen.Skill));
            }
            return decisions;
        }

        private static Candidate[] HeroPool(SourceRole role) => Original.champions.Select(hero =>
        {
            var skills = role.skills.Where(skill => skill.tag == hero.tag &&
                (skill.hero == 0 ? hero.characters.Contains(skill.character) : skill.hero == hero.id));
            var strongest = OriginalSort(skills, (first, second) => second.level.CompareTo(first.level));
            return new Candidate(hero, strongest.FirstOrDefault());
        }).ToArray();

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
        internal bool PracticeDraftStarted => current.practice.draftSeed > 0;
        internal int PracticeDraftTurn => current.practice.draftTurn;
        internal IReadOnlyList<LegacyPlayerCareerDraftRules.Decision> PracticeDraftDecisions
        {
            get
            {
                if (draftDecisions.Count != PracticeDraftTurn || cachedDraftSeed != current.practice.draftSeed ||
                    cachedDraftOpponent != current.practice.opponent)
                {
                    cachedDraftSeed = current.practice.draftSeed;
                    cachedDraftOpponent = current.practice.opponent;
                    draftDecisions = LegacyPlayerCareerDraftRules.PlayAgainst(cachedDraftSeed, current.practice.lineup,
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
            Commit(next, Node.id);
            return true;
        }

        internal bool AdvancePracticeDraft()
        {
            if (Node.action != "PracticeTutorial" || !PracticeDraftStarted ||
                PracticeDraftTurn >= LegacyPlayerCareerDraftRules.TurnCount)
                return false;
            var next = current;
            next.practice.draftTurn++;
            Commit(next, next.practice.draftTurn == LegacyPlayerCareerDraftRules.TurnCount ? Node.next[0] : Node.id);
            return true;
        }
    }
}