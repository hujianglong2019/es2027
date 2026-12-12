using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        [Serializable]
        internal struct EveningPracticeProgress
        {
            public PracticeProgress openingPractice;
            public PracticeResultProgress openingResult;
            public EveningPracticeReceipt[] receipts;
        }

        [Serializable]
        internal struct EveningPracticeReceipt
        {
            public int opponent, seed, hero, priorLadderGames, dayOffset;
            public PracticeResultProgress result;
            public int[] starters;
            public float[] experience;
        }

        private static readonly StoryNode[] EveningPracticeNodes =
        {
            PracticeNode("lineup", "PracticeLineup", "preferences"),
            PracticeNode("preferences", "PracticePreferences", "draft"),
            PracticeNode("draft", "PracticeTutorial", "duty"),
            PracticeNode("duty", "PracticeDuty", "talents"),
            PracticeNode("talents", "PracticeTalents", "tactics"),
            PracticeNode("tactics", "PracticeTactics", "chess"),
            PracticeNode("chess", "PracticeChess", "result"),
            PracticeNode("result", "PracticeResult", "free")
        };

        private static StoryNode PracticeNode(string stage, string action, string next, string prefix = "evening3:") => new()
        {
            id = prefix + stage, action = action, next = new[] { prefix + next }
        };

        private static IEnumerable<StoryNode> AllStoryNodes => StoryNodes.Concat(EveningPracticeNodes).Concat(CalendarNodes).Concat(QualifierNodes).Concat(InterviewNodes).Concat(AprilStoryNodes).Concat(AprilPrelimMatchNodes).Concat(MayStoryNodes).Concat(MayKnockoutMatchNodes).Concat(MayAcGameMatchNodes).Concat(JuneIBoxMatchNodes).Concat(FinalMatchNodes);

        private static bool IsEveningPracticeNode(string node) =>
            IsThirdEvening(node) && EveningPracticeNodes.Any(stage => stage.id == node);

        private static bool EveningUnlockedAt(string node) => node == "evening3:free" || IsEveningPracticeNode(node) ||
            IsCareerCalendarNode(node) || IsQualifierStory(node) || IsInterviewNode(node) || IsSalaryNode(node) || IsAprilStory(node) || IsMayStory(node);
        internal bool IsEveningPractice => IsEveningPracticeNode(Node.id);
        internal bool CanChooseEveningPracticeOpponent => Node.id == FriendlyOpponentNode && current.calendar.friendlyReserved ||
            CanVisitEveningCoach && DailyPracticeRemaining > 0;
        internal int CompletedEveningPracticeCount => current.eveningPractice.receipts?.Length ?? 0;
        internal PracticeDefinition ActivePracticeOpponent => PracticeOpponentFor(current.practice.opponent);
        private IReadOnlyList<EveningPracticeReceipt> EveningPracticeReceipts => current.eveningPractice.receipts ??
            Array.Empty<EveningPracticeReceipt>();

        private static Dictionary<int, PracticeDefinition> eveningPracticeDefinitions;
        private static PracticeDefinition PracticeOpponentFor(int id)
        {
            if (id == 0 || id == Practice.id)
                return Practice;
            if (id == QualifierOpponentId)
                return QualifierOpponent;
            if (id == AprilPrelimOpponentId)
                return AprilPrelimSource.Value;
            if (id == FinalSource.Value.opponent.id)
                return FinalSource.Value.opponent;
            if (id == JuneIBoxOpponentId)
                return JuneSource.Value.opponent;
            if (id == MayAcGameOpponentId)
                return MayNextOpponent.Value.opponent;
            if (id == MayKnockoutOpponentId)
                return MayKnockoutSource.Value.opponent;
            eveningPracticeDefinitions ??= AllEveningPracticeTeams.ToDictionary(team => team.id, team => new PracticeDefinition
            {
                id = team.id, bestOf = 1, name = team.name, logo = Practice.logo, squad = Practice.squad,
                preferenceNotes = Practice.preferenceNotes, tutorial = Array.Empty<string>(), banSides = Practice.banSides,
                pickOrder = Practice.pickOrder, opponents = team.members.Select(member => new PracticePlayer
                {
                    id = -member.id, role = member.id, position = member.position, level = member.level,
                    name = member.name, nickname = member.nickname, portrait = "PlayerCareer/Training/blackRoleHead",
                    ability = member.baseAbility.Select((value, index) =>
                        value + member.addAbilityPerLevel[index] * (member.level - 1)).ToArray(),
                    spirit = MaySource.Value.practiceTeams.Any(source => source.id == team.id)
                        ? member.spiritBase + member.spiritPerLevel * (member.level - 1) : 0,
                    stressLimit = MaySource.Value.practiceTeams.Any(source => source.id == team.id)
                        ? member.stressBase + member.stressPerLevel * (member.level - 1) : 0,
                    skills = member.skills
                }).ToArray()
            });
            return eveningPracticeDefinitions[id];
        }

        private bool BeginEveningPractice(int opponent)
        {
            if (!CanChooseEveningPracticeOpponent || !EveningOpponents.Any(team => team.id == opponent))
                return false;
            var next = current;
            next.calendar.friendlyReserved = true;
            SaveOpeningMatch(ref next);
            next.practice = new PracticeProgress { opponent = opponent, lineup = EveningPracticeLineup() };
            next.practiceResult = default;
            Commit(next, "evening3:lineup");
            return true;
        }

        private int[] EveningPracticeLineup()
        {
            if (EveningPracticeReceipts.Count == 0)
                return (int[])current.practice.lineup.Clone();
            var starters = EveningPracticeReceipts[^1].starters;
            return starters.Concat(InitialTeamMembers().Except(starters)).ToArray();
        }

        internal bool CancelEveningPractice()
        {
            if (!IsEveningPractice || Node.action is "PracticeChess" or "PracticeResult")
                return false;
            var next = current;
            next.calendar.friendlyReserved = true;
            RestoreOpeningMatch(next, FriendlyOpponentNode);
            return true;
        }

        internal bool HasDefeatedEveningTeam(int teamId)
        {
            var teams = EveningOpponents;
            for (int index = 0; index < teams.Count; index++)
                if (teams[index].id == teamId)
                    return HasFlag(current.thirdEvening.defeatedTeams, index);
            return false;
        }

        internal IEnumerable<ThirdEveningReward> EarnedEveningPracticeSkillLevels => EveningOpponents
            .Where(team => HasDefeatedEveningTeam(team.id)).SelectMany(team => team.rewards)
            .Where(reward => reward.kind == ThirdEveningRewardKind.UnlockSkillLevel);

        internal IReadOnlyList<ThirdEveningReward> PendingPracticeFirstWinRewards =>
            IsEveningPractice && CurrentPracticeResult is { Won: true } && !HasDefeatedEveningTeam(current.practice.opponent)
                ? EveningOpponents.Single(team => team.id == current.practice.opponent).rewards : Array.Empty<ThirdEveningReward>();

        private bool ConfirmEveningPracticeResult()
        {
            var next = current;
            if (EveningPracticeReceipts.Any(receipt => receipt.seed == next.practice.simulationSeed))
                return false;
            int[] starters = next.practice.lineup.Take(5).ToArray();
            var receipt = new EveningPracticeReceipt
            {
                opponent = next.practice.opponent, seed = next.practice.simulationSeed,
                hero = PracticeRewardHero, starters = starters, result = next.practiceResult,
                experience = starters.Select(PracticeExperienceReward).ToArray(), priorLadderGames = LadderHistory.Count,
                dayOffset = CareerDayOffset
            };
            next.eveningPractice.receipts = EveningPracticeReceipts.Append(receipt).ToArray();
            SettleThirdEveningFirstWin(ref next.thirdEvening, receipt.opponent, receipt.result.Won);
            next.calendar.friendlyReserved = false;
            RestoreOpeningMatch(next, FriendlyCloseNode, AllocationSource.FriendlyMatch);
            return true;
        }

        private static void SaveOpeningMatch(ref Checkpoint next)
        {
            next.eveningPractice.openingPractice = next.practice;
            next.eveningPractice.openingResult = next.practiceResult;
        }

        private void RestoreOpeningMatch(Checkpoint next, string destination, AllocationSource allocation = AllocationSource.None)
        {
            next.practice = next.eveningPractice.openingPractice;
            next.practiceResult = next.eveningPractice.openingResult;
            next.eveningPractice.openingPractice = default;
            next.eveningPractice.openingResult = default;
            next.research.matchSkill = default;
            Commit(next, destination, allocation);
        }

        private PracticeResultProgress OpeningPracticeResult => IsFollowUpMatch ? current.eveningPractice.openingResult : current.practiceResult;
        private PracticeProgress OpeningPracticeLineup => IsFollowUpMatch ? current.eveningPractice.openingPractice : current.practice;

        private static float EveningPracticeExperience(Checkpoint save, int member) =>
            save.eveningPractice.receipts?.Sum(receipt => ExperienceFor(receipt, member)) ?? 0f;

        private static float ExperienceFor(EveningPracticeReceipt receipt, int member)
        {
            int index = Array.IndexOf(receipt.starters, member);
            return index < 0 ? 0f : receipt.experience[index];
        }

        internal int SettledPracticeUnderstanding(int hero) =>
            hero == 0 ? 0 : (OpeningPracticeResult.tick > 0 && OpeningPracticeResult.Won && RewardHero(OpeningPracticeLineup) == hero ? 1 : 0) +
                EveningPracticeReceipts.Count(receipt => receipt.result.Won && receipt.hero == hero);

        private int RewardHero(PracticeProgress state)
        {
            int seat = Array.IndexOf(state.lineup, 0);
            if (seat is < 0 or >= 5)
                return 0;
            return LegacyPlayerCareerDraftRules.PlayAgainst(state.draftSeed, state.lineup, PlayerRole.id,
                state.draftTurn, PracticeOpponentFor(state.opponent)).Single(pick => !pick.IsBan && pick.Side == 0 && pick.Slot == seat).HeroId;
        }

        private static bool ValidEveningPractice(Checkpoint save)
        {
            var openingState = save.eveningPractice.openingPractice;
            var openingResult = save.eveningPractice.openingResult;
            var receipts = save.eveningPractice.receipts ?? Array.Empty<EveningPracticeReceipt>();
            bool playing = IsFollowUpMatchNode(save.node);
            if (!EveningUnlockedAt(save.node))
                return openingState.opponent == 0 && openingResult.tick == 0 && receipts.Length == 0;
            if (playing)
            {
                var opening = save;
                opening.node = "practice:result";
                opening.practice = openingState;
                opening.practiceResult = openingResult;
                if (!ValidPractice(opening) || receipts.Any(receipt => receipt.seed == save.practice.simulationSeed) ||
                    IsEveningPracticeNode(save.node) && save.calendar.dayOffset > 0 &&
                    receipts.Any(receipt => receipt.dayOffset == save.calendar.dayOffset))
                    return false;
            }
            else if (openingState.opponent != 0 || openingResult.tick != 0)
                return false;

            var rewardState = UnlockThirdEvening(default);
            rewardState.mayUnlocked = save.thirdEvening.mayUnlocked;
            rewardState.juneUnlocked = save.thirdEvening.juneUnlocked;
            var distinctSeeds = new HashSet<int>();
            var allowed = Original.roster.Append(0).ToHashSet();
            int previousLadderGames = 0;
            int previousDay = -1;
            foreach (var receipt in receipts)
            {
                if (receipt.priorLadderGames < previousLadderGames ||
                    receipt.priorLadderGames > (save.ladder.history?.Length ?? 0) ||
                    receipt.dayOffset < 0 || IsOfficialDay(receipt.dayOffset) || receipt.dayOffset > save.calendar.dayOffset || receipt.dayOffset < previousDay ||
                    receipt.dayOffset > 0 && receipt.dayOffset == previousDay)
                    return false;
                previousLadderGames = receipt.priorLadderGames;
                previousDay = receipt.dayOffset;
                if (!AllEveningPracticeTeams.Any(team => team.id == receipt.opponent) ||
                    receipt.dayOffset < MayInterviewDay && MaySource.Value.practiceTeams.Any(team => team.id == receipt.opponent) ||
                    receipt.dayOffset < JuneLadderDay && JuneSource.Value.practiceTeams.Any(team => team.id == receipt.opponent) ||
                    receipt.seed <= 0 || !distinctSeeds.Add(receipt.seed) ||
                    receipt.starters == null || receipt.starters.Length != 5 ||
                    !receipt.starters.All(allowed.Contains) || receipt.starters.Distinct().Count() != 5 ||
                    receipt.experience == null || receipt.experience.Length != 5 ||
                    !ValidReceiptExperience(receipt) ||
                    (receipt.starters.Contains(0) ? !Training.heroes.Any(hero => hero.id == receipt.hero) : receipt.hero != 0) ||
                    !ValidFinishedPractice(receipt.result, receipt.seed, float.MaxValue))
                    return false;
                SettleThirdEveningFirstWin(ref rewardState, receipt.opponent, receipt.result.Won);
            }
            return rewardState.defeatedTeams == save.thirdEvening.defeatedTeams && (save.node != FriendlyCloseNode ||
                receipts.Any(receipt => receipt.dayOffset == save.calendar.dayOffset));
        }

        private static bool ValidReceiptExperience(EveningPracticeReceipt receipt)
        {
            var awards = receipt.experience.Where(value => value > 0f).ToArray();
            if (receipt.experience.Any(value => !(value >= 0f && value <= float.MaxValue)))
                return false;
            if (awards.Length == 0)
                return true;
            float amount = PracticeExperiencePool(PracticeOpponentFor(receipt.opponent), receipt.result.Won) / awards.Length;
            return awards.All(value => Mathf.Approximately(amount, value));
        }
    }
}
