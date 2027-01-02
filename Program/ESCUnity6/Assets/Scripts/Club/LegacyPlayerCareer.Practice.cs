using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        internal enum DraftMode { FullAuto, CustomAuto, Hand }

        [Serializable]
        internal sealed class PracticeDefinition
        {
            public int id, bestOf, maxDaily, todayAvailable;
            public string name, logo, title;
            public PracticePlayer[] opponents, squad;
            public StoryNode[] story;
            public string[] preferenceNotes, tutorial;
            public int[] banSides, pickOrder;
        }

        [Serializable]
        internal sealed class PracticePlayer
        {
            public int id, role, position, level;
            public string name, nickname, portrait;
            public float[] ability;
            public float spirit, stressLimit;
            public Skill[] skills;
        }

        // UICareerPreMatchBP keeps bans on the player and each pick list on its owner.
        // Take a separate snapshot when leaving a match. The opening match may still be replayed.
        [Serializable]
        internal struct DraftPreferences
        {
            public bool saved;
            public DraftMode mode;
            public int[] bans;
            public HeroPreferences[] picks;

            internal DraftPreferences(PracticeProgress match)
            {
                saved = true;
                mode = match.mode;
                bans = match.bans;
                picks = match.picks;
            }
        }

        [Serializable]
        internal struct PracticeProgress
        {
            public int opponent, draftSeed, draftTurn, draftRules, setupUnlocked, talent, simulationSeed, battleRules;
            public bool talentChanged;
            // Older saves at the duty screen have already left the draft.
            public bool draftAwaitingConfirmation;
            public int[] duties, tactics, customLanes;
            public int[] lineup, bans;
            public DraftMode mode;
            public DraftModeChange[] modeChanges;
            public HeroPreferences[] picks;
            public PracticeHeroLock[] heroLocks;
            public PracticeSkillLock[] skillLocks;
            public int[] bluePickOrder;

            // Freeze the combat rules with the seed. A prepared match from an older checkpoint
            // has no battleRules field and must keep its original formation and targeting.
            internal void BeginBattle(int seed)
            {
                simulationSeed = seed;
                battleRules = ReleasedEffectBattleRules;
            }

            // The preference stays fixed. A switch only affects this turn and later turns.
            internal DraftMode ModeAt(int turn)
            {
                for (int i = (modeChanges?.Length ?? 0) - 1; i >= 0; i--)
                    if (modeChanges[i].turn <= turn)
                        return modeChanges[i].mode;
                return mode;
            }

            internal void SwitchMode(DraftMode target)
            {
                int turn = draftTurn;
                var earlier = (modeChanges ?? Array.Empty<DraftModeChange>()).Where(change => change.turn < turn);
                modeChanges = ModeAt(turn - 1) == target ? earlier.ToArray() :
                    earlier.Append(new DraftModeChange { turn = turn, mode = target }).ToArray();
                draftRules = modeChanges.Length == 0 ? 1 : 2;
            }
        }

        [Serializable]
        internal struct DraftModeChange { public int turn; public DraftMode mode; }

        [Serializable]
        internal struct PracticeHeroLock { public int turn, hero; }

        [Serializable]
        internal struct PracticeSkillLock { public int slot, skill; }

        [Serializable]
        internal struct HeroPreferences
        {
            public int member;
            public int[] heroes;
        }

        private static PracticeDefinition practiceDefinition;
        internal static PracticeDefinition Practice => practiceDefinition ??= JsonUtility.FromJson<PracticeDefinition>(
            Resources.Load<TextAsset>("PlayerCareer/Practice/data").text);

        internal static bool IsEvening(string node) =>
            node.StartsWith("evening:", StringComparison.Ordinal) || node.StartsWith("practice:", StringComparison.Ordinal) || IsThirdEvening(node);

        internal PracticePlayer PracticeMember(int id) =>
            (id < 0 ? ActivePracticeOpponent.opponents : Practice.squad).Single(item => item.id == id);
        internal DraftMode PreferredDraftMode => current.practice.mode;
        internal DraftMode EffectivePracticeDraftMode => Node.id == "practice:tutorial" ? DraftMode.Hand :
            current.practice.ModeAt(current.practice.draftTurn);
        internal IReadOnlyList<int> PracticeBans => Array.AsReadOnly(current.practice.bans ?? Array.Empty<int>());
        internal IReadOnlyList<int> PracticePicks(int memberId) =>
            Array.AsReadOnly(current.practice.picks?.FirstOrDefault(entry => entry.member == memberId).heroes ?? Array.Empty<int>());

        internal bool SelectPracticeOpponent(int id)
        {
            if (CanChooseEveningPracticeOpponent)
                return BeginEveningPractice(id);
            if (Node.action != "PracticeOpponent" || id != Practice.id || current.practice.opponent != 0)
                return false;
            var next = current;
            next.practice.opponent = id;
            next.practice.lineup = InitialTeamMembers();
            Commit(next, Node.next[0]);
            return true;
        }

        internal bool SwapPracticeLineup(int first, int second)
        {
            if (Node.action != "PracticeLineup" || first == second ||
                (uint)first >= current.practice.lineup.Length || (uint)second >= current.practice.lineup.Length)
                return false;

            var lineup = (int[])current.practice.lineup.Clone();
            (lineup[first], lineup[second]) = (lineup[second], lineup[first]);
            var next = current;
            next.practice.lineup = lineup;
            Commit(next, Node.id);
            return true;
        }

        internal bool ReopenPracticeLineup()
        {
            if (Node.action != "PracticePreferences")
                return false;
            var lineup = story.Values.FirstOrDefault(node => node.action == "PracticeLineup" &&
                node.next is { Length: 1 } && node.next[0] == Node.id);
            if (lineup == null)
                return false;
            Commit(current, lineup.id);
            return true;
        }

        internal bool ConfirmPracticeLineup()
        {
            if (Node.action != "PracticeLineup")
                return false;
            Commit(current, Node.next[0]);
            return true;
        }

        internal bool SetPracticeDraftMode(DraftMode mode)
        {
            if (Node.action != "PracticePreferences" || !Enum.IsDefined(typeof(DraftMode), mode))
                return false;
            var next = current;
            next.practice.mode = mode;
            Commit(next, Node.id);
            return true;
        }

        internal bool SavePracticeBans(IReadOnlyList<int> heroes) => SavePracticePreferences(-1, heroes);

        internal bool SavePracticePicks(int member, IReadOnlyList<int> heroes) => SavePracticePreferences(member, heroes);

        private bool SavePracticePreferences(int member, IReadOnlyList<int> heroes)
        {
            if (Node.action != "PracticePreferences" || PreferredDraftMode != DraftMode.CustomAuto ||
                member != -1 && !TeamMembers().Take(5).Contains(member) || !ValidHeroes(heroes))
                return false;
            var next = current;
            if (member == -1)
                next.practice.bans = heroes.ToArray();
            else
            {
                var existing = next.practice.picks ?? Array.Empty<HeroPreferences>();
                next.practice.picks = existing.Where(entry => entry.member != member)
                    .Append(new HeroPreferences { member = member, heroes = heroes.ToArray() }).ToArray();
            }
            Commit(next, Node.id);
            return true;
        }

        internal bool EnterPracticeTutorial()
        {
            if (Node.action != "PracticePreferences")
                return false;
            Commit(current, Node.next[0]);
            return true;
        }

        private static bool ValidPriorities(DraftMode mode, int[] bans, HeroPreferences[] selections)
        {
            var picks = selections ?? Array.Empty<HeroPreferences>();
            return Enum.IsDefined(typeof(DraftMode), mode) && ValidHeroes(bans ?? Array.Empty<int>()) &&
                picks.Length <= Original.roster.Length + 1 &&
                picks.Select(entry => entry.member).Distinct().Count() == picks.Length &&
                picks.All(entry => (entry.member == 0 || Original.roster.Contains(entry.member)) && ValidHeroes(entry.heroes));
        }

        private static bool ValidPractice(Checkpoint save)
        {
            var plan = save.nextDraft;
            if (plan.saved && !ValidPriorities(plan.mode, plan.bans, plan.picks))
                return false;
            var state = save.practice;
            if (HasImportedBaseline(save) && !IsFollowUpMatchNode(save.node))
                return state.lineup != null && state.lineup.SequenceEqual(save.imported.lineup) &&
                    state.opponent == 0 && state.draftSeed == 0 && state.simulationSeed == 0 && state.battleRules == 0 && state.draftTurn == 0 &&
                    (state.bans?.Length ?? 0) == 0 && (state.picks?.Length ?? 0) == 0 &&
                    save.practiceResult.IsEmpty && ValidDraftLocks(save);
            if (!ValidPracticeResult(save) || !ValidDraftLocks(save))
                return false;
            if (SetupStage(save.node) == 0 && !IsFollowUpMatchNode(save.node) &&
                save.node is not ("practice:lineup" or "practice:preferences" or "practice:tutorial"))
                return state.opponent == 0 && (state.lineup?.Length ?? 0) == 0 && (state.bans?.Length ?? 0) == 0 &&
                    (state.picks?.Length ?? 0) == 0 && state.mode == DraftMode.FullAuto &&
                    state.draftSeed == 0 && state.draftTurn == 0 && ValidPracticePreparation(save);
            if (!ValidMatchOpponent(save) || state.lineup == null ||
                !state.lineup.OrderBy(id => id).SequenceEqual(Original.roster.Append(0).OrderBy(id => id)) ||
                !ValidPracticeDraft(save.node, state) || !ValidPracticePreparation(save))
                return false;
            // A substitute keeps their own priorities, but only the five starters can edit or use them.
            return ValidPriorities(state.mode, state.bans, state.picks);
        }

        private static bool ValidMatchOpponent(Checkpoint save)
        {
            if (IsQualifierMatchNode(save.node))
                return save.practice.opponent == (IsFinalMatchNode(save.node) ? FinalSource.Value.opponent.id :
                    IsJuneIBoxMatchNode(save.node) ? JuneIBoxOpponentId :
                    IsMayAcGameMatchNode(save.node) ? MayAcGameOpponentId :
                    IsMayKnockoutMatchNode(save.node) ? MayKnockoutOpponentId :
                    IsAprilPrelimMatchNode(save.node) ? AprilPrelimOpponentId : QualifierOpponentId);
            if (IsEveningPracticeNode(save.node))
                return ThirdEveningPracticeTeams(save.thirdEvening).Any(team => team.id == save.practice.opponent);
            return save.practice.opponent == Practice.id;
        }

        private static bool ValidDraftLocks(Checkpoint save)
        {
            var state = save.practice;
            var heroes = state.heroLocks ?? Array.Empty<PracticeHeroLock>();
            var skills = state.skillLocks ?? Array.Empty<PracticeSkillLock>();
            if (state.bluePickOrder is { Length: > 0 } order &&
                (state.draftRules == 0 && IsFollowUpMatchNode(save.node) ||
                 state.draftTurn != LegacyPlayerCareerDraftRules.TurnCount ||
                 order.Length != 5 || !order.OrderBy(slot => slot).SequenceEqual(Enumerable.Range(0, 5))))
                return false;
            var changes = state.modeChanges ?? Array.Empty<DraftModeChange>();
            if (state.draftRules == 0)
                return changes.Length == 0 && heroes.Length == 0 && skills.Length == 0;
            if (state.draftRules != (changes.Length == 0 ? 1 : 2) || !IsFollowUpMatchNode(save.node) || state.draftSeed <= 0 ||
                (uint)state.draftTurn > LegacyPlayerCareerDraftRules.TurnCount ||
                !ValidMatchOpponent(save) ||
                (uint)save.position >= Original.roles.Length || state.lineup == null ||
                !state.lineup.OrderBy(id => id).SequenceEqual(Original.roster.Append(0).OrderBy(id => id)) ||
                !Enum.IsDefined(typeof(DraftMode), state.mode) ||
                skills.Length != 0 && state.draftTurn != LegacyPlayerCareerDraftRules.TurnCount ||
                skills.Select(skill => skill.slot).Distinct().Count() != skills.Length ||
                skills.Any(skill => (uint)skill.slot >= 5 || skill.skill <= 0))
                return false;

            int lastTurn = -1;
            var lastMode = state.mode;
            foreach (var change in changes)
            {
                if (change.turn <= lastTurn || change.turn > state.draftTurn ||
                    change.turn >= LegacyPlayerCareerDraftRules.TurnCount ||
                    change.mode == lastMode || !Enum.IsDefined(typeof(DraftMode), change.mode))
                    return false;
                lastTurn = change.turn;
                lastMode = change.mode;
            }
            var source = PracticeOpponentFor(state.opponent, save.rosterVersion);
            var expected = Enumerable.Range(0, state.draftTurn)
                .Where(turn => state.ModeAt(turn) == DraftMode.Hand && LegacyPlayerCareerDraftRules.Turn(source, turn).Side == 0);
            if (!heroes.Select(choice => choice.turn).SequenceEqual(expected))
                return false;
            if (changes.Length == 0 && heroes.Length == 0 && skills.Length == 0 && (state.bluePickOrder?.Length ?? 0) == 0)
                return true;

            try
            {
                LegacyPlayerCareerDraftRules.PlayConfigured(Original.roles[save.position].id, source, state, DraftResearch(save), save.imported);
                return true;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }

        private static bool ValidPracticeDraft(string node, PracticeProgress state) => node switch
        {
            "practice:tutorial" or "evening3:draft" or "qualifier:draft" or "april:prelim:draft" or MayKnockoutPrefix + "draft" or MayAcGamePrefix + "draft" or JuneIBoxPrefix + "draft" or FinalPrefix + "draft" => state.draftSeed >= 0 && (uint)state.draftTurn < LegacyPlayerCareerDraftRules.TurnCount &&
                (state.draftTurn == 0 || state.draftSeed > 0),
            _ when SetupStage(node) != 0 => state.draftSeed > 0 && state.draftTurn == LegacyPlayerCareerDraftRules.TurnCount,
            _ => state.draftSeed == 0 && state.draftTurn == 0
        };

        private static bool ValidHeroes(IReadOnlyList<int> heroes) => heroes != null && heroes.Count <= 6 &&
            heroes.Distinct().Count() == heroes.Count && heroes.All(id => Training.heroes.Any(hero => hero.id == id));
    }
}
