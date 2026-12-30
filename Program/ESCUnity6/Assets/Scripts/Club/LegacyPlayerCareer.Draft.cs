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
            public int id, tag, strongPeriod;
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

            // Local English captions for the career catalog. Keep serialized names and version-zero IDs intact.
            internal string DisplayName => !LegacyTitleGameSettings.English ? name : ReleasedTalentId(id) switch
            {
                10001 => "Brutal Thrust", 10002 => "Quick Strike", 10003 => "Shock Thrust",
                10004 => "Triangle Thrust", 10005 => "Follow-up Thrust", 10010 => "Frenzied Strike",
                15001 => "Lightning Strike", 15301 => "Gale Thrust", 15302 => "Gale Strike", 19001 => "Furious Charge",
                20001 => "Slowing Clash", 20002 => "Harassment", 20003 => "Icy Block",
                20005 => "Last Stand", 20006 => "Forceful Restraint", 20007 => "Cold Restraint",
                20008 => "Denial", 20009 => "Ruthless Rend",
                25201 => "Wailing Clash", 25202 => "Rainstorm Clash", 25401 => "Roaring Clash",
                29001 => "Rapid Sobs", 29002 => "Frantic Sobs", 29003 => "Searing Harassment",
                30001 => "Loud Cheer", 30002 => "Winter Support", 30003 => "Rallying Cry",
                30004 => "Focused Cheer", 30005 => "Dawn Support", 30006 => "Emergency Cutoff",
                30009 => "Focused Cutoff", 35301 => "Steadfast Cheer",
                40001 => "Ugly Duckling's Sting", 40002 => "Venomous Sting", 40003 => "Mud Mark",
                40004 => "Mud Sting", 40006 => "Flame Mark", 40009 => "P Mark", 40010 => "G Mark",
                45301 => "Panic Sting", 45401 => "Mark of Hatred", 49001 => "Slanting Sting",
                50001 => "Thread Pull", 50004 => "Quiet Song", 50005 => "Silent Mockery",
                50007 => "Immediate Care",
                55301 => "Silent Song", 55401 => "Swift Blow", 59001 => "Relentless Mockery",
                _ => name
            };
        }

        [Serializable]
        internal sealed class DraftSkill
        {
            public int index, id, level, character, hero, effect, tag, type;
            public string name, effectName;
            internal string DisplayName => LegacyPlayerCareer.AttackName(id, name);
            internal string DisplayEffect => LegacyPlayerCareer.EffectName(effect, effectName);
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
            int turns, PracticeDefinition source) => PlayCore(seed, lineup, playerRoleId, turns, source, default, null, null);

        // Tutorial preferences are for later matches. Only the final assignment applies to its automatic draft.
        internal static IReadOnlyList<Decision> PlayAutomatic(PracticeProgress draft, int playerRoleId, PracticeDefinition source,
            LegacyPlayerCareer.ImportedStory imported = null) =>
            PlayCore(draft.draftSeed, draft.lineup, playerRoleId, draft.draftTurn, source,
                new PracticeProgress { bluePickOrder = draft.bluePickOrder }, null, imported);

        internal static IReadOnlyList<Decision> PlayConfigured(int playerRoleId, PracticeDefinition source,
            PracticeProgress draft, IReadOnlyList<DraftSkill> researched, LegacyPlayerCareer.ImportedStory imported) =>
            PlayCore(draft.draftSeed, draft.lineup, playerRoleId, draft.draftTurn, source, draft, researched, imported);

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
            PracticeDefinition source, PracticeProgress draft, IReadOnlyList<DraftSkill> researched,
            LegacyPlayerCareer.ImportedStory imported)
        {
            var decisions = new List<Decision>(turns);
            if (turns == 0)
                return decisions;

            var roles = new[]
            {
                lineup.Take(5).Select(member => GetRole(member == 0 ? playerRoleId : source.squad.Single(p => p.id == member).role)).ToArray(),
                source.opponents.Select(member => GetRole(member.role)).ToArray()
            };
            var blueSkills = lineup.Take(5).Select(member => member == 0 ? researched : imported?.SkillsFor(member)).ToArray();
            var pools = roles.Select((team, side) => team.Select((role, slot) =>
                HeroPool(role, side == 0 ? blueSkills[slot] : null)).ToArray()).ToArray();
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
                var mode = draft.ModeAt(turn);
                if (side == 0 && mode == DraftMode.Hand)
                {
                    if (manualIndex >= manual.Length || manual[manualIndex].turn != turn)
                        throw new InvalidOperationException("A manual draft turn is missing its locked choice.");
                    chosenHero = manual[manualIndex++].hero;
                    if (!IsChampion(chosenHero) || used.Contains(chosenHero))
                        throw new InvalidOperationException("A manual draft turn locked an unavailable hero.");
                }
                else if (side == 0 && mode == DraftMode.CustomAuto)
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

                decisions.Add(new Decision(false, side, slot, chosen.Hero.id, chosen.Skill));
            }
            // Finish the original draft before assigning heroes. Swaps must never affect AI picks or draws.
            for (int i = 0; i < decisions.Count; i++)
            {
                var move = decisions[i];
                if (move.IsBan || move.Side != 0)
                    continue;
                int slot = move.Slot;
                int sourceSlot = draft.bluePickOrder is { Length: 5 } ? draft.bluePickOrder[slot] : slot;
                var chosen = picks[0, sourceSlot];
                int skillIndex = skillChoices.FirstOrDefault(skill => skill.slot == slot).skill;
                if (sourceSlot == slot && skillIndex == 0)
                    continue;
                var options = SkillsFor(roles[0][slot], chosen.Hero, blueSkills[slot]);
                var skill = skillIndex == 0 ? options.FirstOrDefault() : options.SingleOrDefault(candidate => candidate.index == skillIndex)
                    ?? throw new InvalidOperationException("A locked skill does not belong to this role and hero.");
                decisions[i] = new Decision(false, 0, slot, chosen.Hero.id, skill);
            }
            return decisions;
        }

        private static Candidate[] HeroPool(SourceRole role, IReadOnlyList<DraftSkill> researched) =>
            Original.champions.Select(hero => new Candidate(hero, SkillsFor(role, hero, researched).FirstOrDefault())).ToArray();

        internal static IReadOnlyDictionary<int, DraftSkill> PreviewPool(SourceRole role, IReadOnlyList<DraftSkill> researched) =>
            HeroPool(role, researched).ToDictionary(candidate => candidate.Hero.id, candidate => candidate.Skill);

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
        private int[] cachedBluePickOrder;
        static partial void CollectResearchDraftSkills(Checkpoint save, List<LegacyPlayerCareerDraftRules.DraftSkill> skills);

        private static IReadOnlyList<LegacyPlayerCareerDraftRules.DraftSkill> DraftResearch(Checkpoint save)
        {
            if (!IsFollowUpMatchNode(save.node) || !HasResearchChangesFor(save))
                return null;

            var skills = new List<LegacyPlayerCareerDraftRules.DraftSkill>();
            CollectResearchDraftSkills(save, skills);
            return skills;
        }
        // Ladder NPCs use negative role IDs. Match squad members use the active roster's IDs.
        internal LegacyPlayerCareerDraftRules.DraftSkill[] LadderMemberSkills(int member) =>
            member == 0 ? ActiveResearchSkills(current, PlayerRole.id).ToArray() :
                LegacyPlayerCareerDraftRules.GetRole(-member).skills;

        internal (int Hero, LegacyPlayerCareerDraftRules.DraftSkill[] Skills)[] ChessHeroPool(int member, bool ladder)
        {
            int role = member == 0 ? PlayerRole.id : ladder ? -member : PracticeMember(member).role;
            var learned = ladder ? LadderMemberSkills(member) : SkillsForMember(member);
            return LegacyPlayerCareerDraftRules.Original.champions
                .Select(hero => (Hero: hero.id, Skills: LegacyPlayerCareerDraftRules.SkillsFor(role, hero.id, learned).ToArray()))
                .Where(entry => entry.Skills.Length > 0)
                .OrderByDescending(entry => entry.Skills[0].level).ToArray();
        }

        internal bool PracticeDraftStarted => current.practice.draftSeed > 0;
        internal int PracticeDraftTurn => current.practice.draftTurn;
        internal IReadOnlyList<LegacyPlayerCareerDraftRules.Decision> PracticeDraftDecisions
        {
            get
            {
                if (draftDecisions.Count != PracticeDraftTurn || cachedDraftSeed != current.practice.draftSeed ||
                    cachedDraftOpponent != current.practice.opponent || cachedSkillLocks != current.practice.skillLocks ||
                    cachedBluePickOrder != current.practice.bluePickOrder)
                {
                    cachedBluePickOrder = current.practice.bluePickOrder;
                    cachedDraftSeed = current.practice.draftSeed;
                    cachedDraftOpponent = current.practice.opponent;
                    cachedSkillLocks = current.practice.skillLocks;
                    draftDecisions = IsFollowUpMatch && current.practice.draftRules != 0
                        ? LegacyPlayerCareerDraftRules.PlayConfigured(PlayerRole.id, ActivePracticeOpponent, current.practice, DraftResearch(current), current.imported)
                        : LegacyPlayerCareerDraftRules.PlayAutomatic(current.practice, PlayerRole.id, ActivePracticeOpponent, current.imported);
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

        internal bool CanSwitchDraftMode => HasPracticeDraftTurn && IsFollowUpMatch && current.practice.draftRules != 0;

        internal bool PracticeDraftNeedsInput => CanSwitchDraftMode &&
            EffectivePracticeDraftMode == DraftMode.Hand && LegacyPlayerCareerDraftRules.Turn(ActivePracticeOpponent, PracticeDraftTurn).Side == 0;

        internal bool SwitchPracticeDraftMode(DraftMode mode)
        {
            if (!CanSwitchDraftMode || mode == EffectivePracticeDraftMode || !Enum.IsDefined(typeof(DraftMode), mode))
                return false;
            var next = current;
            next.practice.SwitchMode(mode);
            Commit(next, Node.id);
            return true;
        }

        // UICareerStartMatchBP.OnStepButtonClick keeps custom priorities active, but hands
        // manual turns to the regular AI. Replay the entire draft before writing one checkpoint.
        internal bool FinishPracticeDraft()
        {
            if (!CanSwitchDraftMode)
                return false;
            var next = current;
            if (EffectivePracticeDraftMode == DraftMode.Hand)
                next.practice.SwitchMode(DraftMode.FullAuto);
            next.practice.draftTurn = LegacyPlayerCareerDraftRules.TurnCount;
            next.practice.draftAwaitingConfirmation = true;
            LegacyPlayerCareerDraftRules.PlayConfigured(PlayerRole.id, ActivePracticeOpponent, next.practice, DraftResearch(next), next.imported);
            Commit(next, Node.next[0]);
            return true;
        }

        internal bool CanLockPracticeHero(int heroId) => PracticeDraftNeedsInput &&
            LegacyPlayerCareerDraftRules.IsChampion(heroId) && PracticeDraftDecisions.All(turn => turn.HeroId != heroId);

        private IReadOnlyList<LegacyPlayerCareerDraftRules.DraftSkill> SkillsForMember(int member) =>
            member == 0 ? DraftResearch(current) : current.imported?.SkillsFor(member);

        internal IReadOnlyDictionary<int, LegacyPlayerCareerDraftRules.DraftSkill> PracticeDraftPool(int side, int slot) =>
            LegacyPlayerCareerDraftRules.PreviewPool(RoleFor(side, slot),
                SkillsForMember(MemberIdFor(side, slot)));

        // UICareerStartMatchBPSuggestion.Show. Reuse the saved seed for tied recommendations
        // so inspecting or reopening the board never consumes an AI draw or rerolls the cards.
        // The coach explains the first ban before a draft seed exists.
        // This view of the opponent pool grants no right to lock a choice.
        internal bool CoachDemonstratesBan => Node.action == "PracticeTutorial" && !IsFollowUpMatch &&
            !PracticeDraftStarted && PracticeDraftTurn == 0;

        internal (int Hero, int Level, int Partner)[] PracticeDraftSuggestions()
        {
            if (!PracticeDraftNeedsInput && !CoachDemonstratesBan)
                return Array.Empty<(int, int, int)>();
            var turn = LegacyPlayerCareerDraftRules.Turn(ActivePracticeOpponent, PracticeDraftTurn);
            var used = PracticeDraftDecisions.Select(move => move.HeroId).ToHashSet();
            if (turn.IsBan)
                return Enumerable.Range(0, 5).SelectMany(slot => PracticeDraftPool(1, slot))
                    .Where(entry => !used.Contains(entry.Key)).GroupBy(entry => entry.Key)
                    .Select(group => (Hero: group.Key, Level: group.Max(entry => entry.Value?.level ?? 0), Partner: 0))
                    .OrderByDescending(entry => entry.Level).Take(3).ToArray();

            var pool = PracticeDraftPool(0, turn.Slot);
            var talents = PracticeOwnedTalents(0, turn.Slot);
            int Level(int hero) => pool[hero]?.level ?? 0;
            int Tail(int hero) => (hero % 10 + current.practice.draftSeed % 10) % 10;
            var ranked = pool.Keys.Where(hero => !used.Contains(hero)).OrderByDescending(Level)
                .ThenByDescending(hero => talents.Any(t => PracticeTalentEligible(t, hero)))
                .ThenByDescending(Tail).ToArray();
            var choices = new List<(int Hero, int Level, int Partner)> { (ranked[0], Level(ranked[0]), 0) };
            // The original loop starts at index 1 even for the separate synergy list.
            var links = PracticeDraftDecisions.Where(move => !move.IsBan && move.Side == 0 && move.Slot < turn.Slot)
                .OrderByDescending(move => move.Slot)
                .Select(move => (Hero: LegacyCareerChessCombatStats.AllyLink(move.HeroId).Hero, Partner: move.HeroId))
                .Where(link => !used.Contains(link.Hero)).OrderByDescending(link => Level(link.Hero))
                .ThenByDescending(link => Tail(link.Hero)).Skip(1);
            foreach (var link in links)
            {
                if (choices.All(choice => choice.Hero != link.Hero))
                    choices.Add((link.Hero, Level(link.Hero), link.Partner));
                if (choices.Count == 3)
                    break;
            }
            if (choices.Count == 1)
                choices.AddRange(ranked.Skip(1).Take(2).Select(hero => (hero, Level(hero), 0)));
            return choices.ToArray();
        }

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
            next.practice.draftAwaitingConfirmation = next.practice.draftTurn == LegacyPlayerCareerDraftRules.TurnCount;
            Commit(next, next.practice.draftAwaitingConfirmation ? Node.next[0] : Node.id);
        }

        internal bool AwaitingDraftConfirmation => Node.action == "PracticeDuty" && current.practice.draftAwaitingConfirmation;

        internal bool ConfirmPracticeDraft()
        {
            if (!AwaitingDraftConfirmation)
                return false;
            var next = current;
            next.practice.draftAwaitingConfirmation = false;
            Commit(next, Node.id);
            return true;
        }

        internal bool CanChoosePracticeDraftSkills => IsFollowUpMatch && current.practice.draftRules != 0 &&
            PracticeDraftTurn == LegacyPlayerCareerDraftRules.TurnCount && Node.action is "PracticeDuty" or "PracticeTalents" or "PracticeTactics";

        internal IReadOnlyList<LegacyPlayerCareerDraftRules.DraftSkill> PracticeDraftSkills(int slot)
        {
            if (!CanChoosePracticeDraftSkills || (uint)slot >= 5)
                return Array.Empty<LegacyPlayerCareerDraftRules.DraftSkill>();
            return SkillsForDraftedRole(0, slot, PracticePick(0, slot).HeroId);
        }

        // BP detail always edits the locked blue pick, even while browsing a different red player or hero.
        internal bool TryEquipDraftSkill(int slot, int hero, int index)
        {
            if (!CanChoosePracticeDraftSkills || (uint)slot >= 5 || PracticePick(0, slot).HeroId != hero ||
                index <= 0 || PracticeMatchSkill(0, slot)?.index == index)
                return false;
            return MemberIdFor(0, slot) == 0 ? TrySelectResearchMatchSkill(hero, index)
                : TryChoosePracticeDraftSkill(slot, index);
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
            return LegacyPlayerCareerDraftRules.SkillsFor(RoleFor(side, slot).id, heroId, SkillsForMember(memberId));
        }

        internal bool CanExchangePracticeHeroes => CanChoosePracticeDraftSkills ||
            !IsFollowUpMatch && PracticeDraftTurn == LegacyPlayerCareerDraftRules.TurnCount &&
            Node.action is "PracticeDuty" or "PracticeTalents" or "PracticeTactics";

        internal bool ExchangeResetsTalent(int slot, int hero) =>
            MemberIdFor(0, slot) == 0 && current.practice.talentChanged && current.practice.talent != 0 &&
            !PracticeOwnedTalents(0, slot).Any(t => t.id == current.practice.talent && MeetsHeroRequirement(t, hero));

        internal LegacyPlayerCareerDraftRules.DraftSkill AutomaticPracticeSkill(int slot, int hero) =>
            SkillsForDraftedRole(0, slot, hero).FirstOrDefault();

        internal bool TryExchangePracticeHeroes(int first, int second)
        {
            if (!CanExchangePracticeHeroes || (uint)first >= 5 || (uint)second >= 5 || first == second)
                return false;
            Commit(ExchangedPracticeHeroes(first, second), Node.id);
            return true;
        }

        // Recheck both picks before applying a preview. The exchange and the new talent share one checkpoint.
        internal bool TryEquipPracticePair(int player, int owner, int outgoingHero, int incomingHero, int talent)
        {
            if (Node.action != "PracticeTalents" || (uint)player >= 5 || (uint)owner >= 5 ||
                MemberIdFor(0, player) != 0 || talent <= 0 || player != owner && !CanExchangePracticeHeroes ||
                PracticePick(0, player).HeroId != outgoingHero || PracticePick(0, owner).HeroId != incomingHero)
                return false;
            if (player == owner)
                return SetPracticeTalent(player, talent);
            if (!PracticeOwnedTalents(0, player).Any(option => option.id == talent && MeetsHeroRequirement(option, incomingHero)))
                return false;

            var next = ExchangedPracticeHeroes(player, owner);
            next.practice.talentChanged = true;
            next.practice.talent = talent;
            Commit(next, Node.id);
            return true;
        }

        private Checkpoint ExchangedPracticeHeroes(int first, int second)
        {
            var next = current;
            var order = current.practice.bluePickOrder is { Length: 5 } saved
                ? (int[])saved.Clone() : Enumerable.Range(0, 5).ToArray();
            (order[first], order[second]) = (order[second], order[first]);
            next.practice.bluePickOrder = order;
            next.practice.skillLocks = current.practice.skillLocks?
                .Where(choice => choice.slot != first && choice.slot != second).ToArray();
            int player = Array.IndexOf(current.practice.lineup, 0);
            if (player == first || player == second)
            {
                next.research.matchSkill = default;
                int hero = PracticePick(0, player == first ? second : first).HeroId;
                if (ExchangeResetsTalent(player, hero))
                {
                    next.practice.talentChanged = false;
                    next.practice.talent = 0;
                }
            }
            return next;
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
