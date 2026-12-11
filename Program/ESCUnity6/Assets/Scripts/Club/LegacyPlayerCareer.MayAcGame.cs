using System;
using System.Collections.Generic;
using System.Linq;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        private const int MayAcGameDay = 47;
        private const int MayAcGameOpponentId = 9904;
        private const string MayAcGamePrefix = "may:acgame:";
        private const string MayAcGameLineup = MayAcGamePrefix + "lineup";
        private const string MayAcGameResult = MayAcGamePrefix + "result";
        private const string MayAcGameWin = MayAcGamePrefix + "win:6";
        private const string MayAcGameLoss = MayAcGamePrefix + "loss:2";
        private static readonly StoryNode[] MayAcGameMatchNodes = CreateScheduledMatchNodes(MayAcGamePrefix);

        internal static IEnumerable<LegacyPlayerCareerDraftRules.SourceRole> MayAcGameDraftRoles => MayNextOpponent.Value.roles;
        internal int MayAcGameCompanionRelation(int memberId) => memberId > 0 && current.may.acGameCompanion == memberId ? 20 : 0;

        private static bool IsMayAcGameMatchNode(string node) =>
            node.StartsWith(MayAcGamePrefix, StringComparison.Ordinal) && MayAcGameMatchNodes.Any(stage => stage.id == node);

        private bool BeginMayAcGame()
        {
            if (CareerDayOffset != MayAcGameDay || current.may.knockout.seed == 0 ||
                !current.may.knockout.result.Won || current.may.acGame.seed != 0)
                return false;
            var next = current;
            SaveOpeningMatch(ref next);
            int[] starters = EveningPracticeReceipts.LastOrDefault(receipt => receipt.dayOffset > MayKnockoutDay).starters
                ?? current.may.knockout.starters;
            next.practice = new PracticeProgress
            {
                opponent = MayAcGameOpponentId,
                lineup = starters.Concat(InitialTeamMembers().Except(starters)).ToArray()
            };
            next.practiceResult = default;
            Commit(next, MayAcGameLineup);
            return true;
        }

        private void ArchiveMayAcGame(Checkpoint next)
        {
            next.may.acGame = CaptureScheduledMatch(next);
            RestoreOpeningMatch(next, next.may.acGame.result.Won ? MayAcGameWin : MayAcGameLoss, AllocationSource.MayAcGame);
        }

        private bool RetryMayAcGame()
        {
            if (current.may.acGame.seed == 0 || current.may.acGame.result.Won)
                return false;
            var next = current;
            next.may.acGame = default;
            Commit(next, AprilDay(MayAcGameDay).entry);
            return true;
        }

        private static bool ValidMayAcGame(Checkpoint save)
        {
            var match = save.may.acGame;
            var node = save.node;
            int date = save.calendar.dayOffset;
            bool meal = node.StartsWith(MayAcGamePrefix + "meal:", StringComparison.Ordinal);
            bool wonStage = date > MayAcGameDay || meal || node == MayAcGamePrefix + "noon" ||
                node.StartsWith(MayAcGamePrefix + "win:", StringComparison.Ordinal);
            bool lostStage = node.StartsWith(MayAcGamePrefix + "loss:", StringComparison.Ordinal);
            int companion = save.may.acGameCompanion;
            if (companion != 0 ? companion is not (17 or 18 or 19) || !wonStage || (!meal && date <= MayAcGameDay)
                : date > MayAcGameDay || meal && MayAcGameMealAfterChoice(node))
                return false;
            return ValidScheduledMatch(save, match, MayAcGameDay, wonStage, lostStage, () => MayNextOpponent.Value.opponent) &&
                (match.seed == 0 || match.seed != save.april.preliminary.seed && match.seed != save.qualifier.seed &&
                    match.seed != save.may.knockout.seed &&
                    save.eveningPractice.receipts?.Any(receipt => receipt.seed == match.seed) != true);
        }

        private static bool MayAcGameMealAfterChoice(string node) => node is MayAcGamePrefix + "meal:58" or
            MayAcGamePrefix + "meal:60" or MayAcGamePrefix + "meal:62" or MayAcGamePrefix + "meal:64" or
            MayAcGamePrefix + "meal:66" or MayAcGamePrefix + "meal:68" or MayAcGamePrefix + "meal:70" or
            MayAcGamePrefix + "meal:72" or MayAcGamePrefix + "meal:74" or MayAcGamePrefix + "meal:76";
    }
}
