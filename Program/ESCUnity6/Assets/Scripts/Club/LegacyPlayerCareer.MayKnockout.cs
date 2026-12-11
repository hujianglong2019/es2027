using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        private const int MayKnockoutDay = 33, MayKnockoutOpponentId = 9903;
        private const string MayKnockoutPrefix = "may:knockout:";
        private const string MayKnockoutLineup = MayKnockoutPrefix + "lineup";
        private const string MayKnockoutResult = MayKnockoutPrefix + "result";
        private const string MayKnockoutWin = MayKnockoutPrefix + "win:6";
        private const string MayKnockoutLoss = MayKnockoutPrefix + "loss:2";

        [Serializable]
        private sealed class MayKnockoutDefinition
        {
            public PracticeDefinition opponent;
            public LegacyPlayerCareerDraftRules.SourceRole[] roles;
        }

        private static readonly Lazy<MayKnockoutDefinition> MayKnockoutSource = new(() =>
        {
            var definition = JsonUtility.FromJson<MayKnockoutDefinition>(
                Resources.Load<TextAsset>("PlayerCareer/Qualifier/may_knockout").text);
            ConfigureScheduledMatch(definition.opponent);
            return definition;
        });

        private static readonly Lazy<MayKnockoutDefinition> MayNextOpponent = new(() =>
        {
            var definition = JsonUtility.FromJson<MayKnockoutDefinition>(
                Resources.Load<TextAsset>("PlayerCareer/CoachScout/team_9904").text);
            ConfigureScheduledMatch(definition.opponent);
            return definition;
        });

        private static readonly StoryNode[] MayKnockoutMatchNodes = CreateScheduledMatchNodes(MayKnockoutPrefix);

        internal static IEnumerable<LegacyPlayerCareerDraftRules.SourceRole> MayKnockoutDraftRoles => MayKnockoutSource.Value.roles;
        internal PracticeDefinition UpcomingScoutOpponent => CareerDayOffset > MayAcGameDay ? JuneSource.Value.opponent :
            CareerDayOffset > MayKnockoutDay ? MayNextOpponent.Value.opponent :
            CareerDayOffset > AprilPrelimDay ? MayKnockoutSource.Value.opponent : null;

        internal static LegacyPlayerCareerDraftRules.SourceRole CoachScoutRole(int team, int role) =>
            team == MayNextOpponent.Value.opponent.id ? MayNextOpponent.Value.roles.Single(source => source.id == role) :
            LegacyPlayerCareerDraftRules.GetRole(role);
        internal int MayKnockoutCompanionRelation(int memberId) =>
            memberId > 0 && current.may.knockoutCompanion == memberId ? 20 : 0;

        private static bool IsMayKnockoutMatchNode(string node) =>
            node.StartsWith(MayKnockoutPrefix, StringComparison.Ordinal) && MayKnockoutMatchNodes.Any(stage => stage.id == node);

        private bool BeginMayKnockout()
        {
            if (CareerDayOffset != MayKnockoutDay || current.april.preliminary.seed == 0 ||
                !current.april.preliminary.result.Won || current.may.knockout.seed != 0)
                return false;
            var next = current;
            SaveOpeningMatch(ref next);
            int[] starters = EveningPracticeReceipts.LastOrDefault(receipt => receipt.dayOffset > AprilPrelimDay).starters
                ?? current.april.preliminary.starters;
            next.practice = new PracticeProgress
            {
                opponent = MayKnockoutOpponentId,
                lineup = starters.Concat(InitialTeamMembers().Except(starters)).ToArray()
            };
            next.practiceResult = default;
            Commit(next, MayKnockoutLineup);
            return true;
        }

        private void ArchiveMayKnockout(Checkpoint next)
        {
            next.may.knockout = CaptureScheduledMatch(next);
            RestoreOpeningMatch(next, next.may.knockout.result.Won ? MayKnockoutWin : MayKnockoutLoss, AllocationSource.MayKnockout);
        }

        private bool RetryMayKnockout()
        {
            if (current.may.knockout.seed == 0 || current.may.knockout.result.Won)
                return false;
            var next = current;
            next.may.knockout = default;
            Commit(next, AprilDay(MayKnockoutDay).entry);
            return true;
        }

        private static bool ValidMayKnockout(Checkpoint save)
        {
            var match = save.may.knockout;
            var node = save.node;
            int date = save.calendar.dayOffset;
            bool meal = node.StartsWith(MayKnockoutPrefix + "meal:", StringComparison.Ordinal);
            bool wonStage = date > MayKnockoutDay || meal || node == MayKnockoutPrefix + "noon" ||
                node.StartsWith(MayKnockoutPrefix + "win:", StringComparison.Ordinal);
            bool lostStage = node.StartsWith(MayKnockoutPrefix + "loss:", StringComparison.Ordinal);
            int companion = save.may.knockoutCompanion;
            if (companion != 0 ? companion is not (18 or 19 or 20) || !wonStage || (!meal && date <= MayKnockoutDay)
                : date > MayKnockoutDay)
                return false;
            return ValidScheduledMatch(save, match, MayKnockoutDay, wonStage, lostStage, () => MayKnockoutSource.Value.opponent) &&
                (match.seed == 0 || match.seed != save.april.preliminary.seed && match.seed != save.qualifier.seed &&
                    save.eveningPractice.receipts?.Any(receipt => receipt.seed == match.seed) != true);
        }
    }
}
