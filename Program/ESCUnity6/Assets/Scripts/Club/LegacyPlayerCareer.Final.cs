using System;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        private const int FinalInterviewDay = 63, JuneSalaryDay = 67, JuneStreamDay = 71;
        private const string FinalPrefix = "may:lg:";
        private const string FinalLineup = FinalPrefix + "lineup";
        private const string FinalResult = FinalPrefix + "result";
        private const string FinalWin = FinalPrefix + "win:2";
        private const string FinalLoss = FinalPrefix + "loss:2";

        private static readonly Lazy<MayDefinition> FinalSource = new(() =>
        {
            var source = JsonUtility.FromJson<MayDefinition>(
                Resources.Load<TextAsset>("PlayerCareer/Training/june_final").text);
            ConfigureScheduledMatch(source.opponent);
            if (!source.days[^1].entry.StartsWith(FinalPrefix, StringComparison.Ordinal))
                throw new InvalidOperationException("The last authored day must open the city final.");
            return source;
        });

        private static readonly StoryNode[] FinalMatchNodes = CreateScheduledMatchNodes(FinalPrefix, FinalWin);
        private static bool IsFinalMatchNode(string id) => id.StartsWith(FinalPrefix, StringComparison.Ordinal) &&
            FinalMatchNodes.Any(stage => stage.id == id);

        private bool BeginFinal()
        {
            if (CareerDayOffset != FinalDay || current.may.june.ibox.seed == 0 ||
                !current.may.june.ibox.result.Won || current.may.june.lg.seed != 0)
                return false;
            var next = current;
            SaveOpeningMatch(ref next);
            var starters = EveningPracticeReceipts.LastOrDefault(r => r.dayOffset > JuneIBoxDay).starters
                ?? current.may.june.ibox.starters;
            next.practice = new PracticeProgress
            {
                opponent = FinalSource.Value.opponent.id,
                lineup = starters.Concat(InitialTeamMembers().Except(starters)).ToArray()
            };
            next.practiceResult = default;
            Commit(next, FinalLineup);
            return true;
        }

        private void ArchiveFinal(Checkpoint next)
        {
            next.may.june.preFinalInvested = next.abilityAllocation.invested;
            next.may.june.lg = CaptureScheduledMatch(next);
            RestoreOpeningMatch(next, next.may.june.lg.result.Won ? FinalWin : FinalLoss, AllocationSource.Final);
        }

        private bool RetryFinal()
        {
            if (current.may.june.lg.seed == 0)
                return false;
            // END_FInish and END_Defeat both route to END_Choose. Roll back the final's rewards as well.
            var next = current;
            next.abilityAllocation.invested = next.may.june.preFinalInvested;
            next.may.june.preFinalInvested = null;
            next.may.june.lg = default;
            Commit(next, AprilDay(FinalDay).entry);
            return true;
        }

        private static bool ValidFinal(Checkpoint save)
        {
            var result = save.may.june.lg;
            bool win = save.node.StartsWith(FinalPrefix + "win:", StringComparison.Ordinal);
            bool loss = save.node.StartsWith(FinalPrefix + "loss:", StringComparison.Ordinal);
            if (!ValidScheduledMatch(save, result, FinalDay, win, loss, () => FinalSource.Value.opponent))
                return false;
            if (result.seed == 0)
                return (save.may.june.preFinalInvested?.Length ?? 0) == 0;
            var prior = save.may.june.preFinalInvested ?? Array.Empty<int>();
            var now = save.abilityAllocation.invested ?? Array.Empty<int>();
            return prior.Length <= now.Length && prior.Select((points, i) => points >= 0 && points <= now[i]).All(ok => ok) &&
                result.seed != save.qualifier.seed && result.seed != save.april.preliminary.seed &&
                result.seed != save.may.knockout.seed && result.seed != save.may.acGame.seed &&
                result.seed != save.may.june.ibox.seed &&
                save.eveningPractice.receipts?.Any(r => r.seed == result.seed) != true;
        }
    }
}
