using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        private const int AprilPrelimOpponentId = 9902;
        private const string AprilPrelimLineup = AprilPrelimPrefix + "lineup";
        private const string AprilPrelimResult = AprilPrelimPrefix + "result";
        private const string AprilPrelimWin = AprilPrelimPrefix + "win:6";
        private const string AprilPrelimLoss = AprilPrelimPrefix + "loss:2";

        private static readonly Lazy<PracticeDefinition> AprilPrelimSource = new(() =>
        {
            var team = JsonUtility.FromJson<PracticeDefinition>(
                Resources.Load<TextAsset>("PlayerCareer/Qualifier/preliminary_team").text);
            ConfigureScheduledMatch(team);
            return team;
        });

        private static void ConfigureScheduledMatch(PracticeDefinition team)
        {
            team.squad = Practice.squad;
            team.preferenceNotes = Practice.preferenceNotes;
            team.banSides = Practice.banSides;
            team.pickOrder = Practice.pickOrder;
        }

        private static readonly StoryNode[] AprilPrelimMatchNodes = CreateScheduledMatchNodes(AprilPrelimPrefix);

        private static StoryNode[] CreateScheduledMatchNodes(string prefix, string win = null) => new[]
        {
            PracticeNode("lineup", "PracticeLineup", "preferences", prefix),
            PracticeNode("preferences", "PracticePreferences", "draft", prefix),
            PracticeNode("draft", "PracticeTutorial", "duty", prefix),
            PracticeNode("duty", "PracticeDuty", "talents", prefix),
            PracticeNode("talents", "PracticeTalents", "tactics", prefix),
            PracticeNode("tactics", "PracticeTactics", "chess", prefix),
            PracticeNode("chess", "PracticeChess", "result", prefix),
            PracticeNode("result", "PracticeResult", win == null ? "win:6" : win[prefix.Length..], prefix)
        };

        private static bool IsAprilPrelimMatchNode(string node) =>
            node.StartsWith(AprilPrelimPrefix, StringComparison.Ordinal) && AprilPrelimMatchNodes.Any(stage => stage.id == node);

        private bool AdvancedPast(int day, QualifierProgress match) =>
            ImportDay(current) > day || match.seed != 0 && match.result.Won;

        private int[] ScheduledLineup(int previousDay, QualifierProgress previous)
        {
            var starters = EveningPracticeReceipts.LastOrDefault(receipt => receipt.dayOffset > previousDay).starters;
            if (starters == null && ImportDay(current) > previousDay)
                return current.imported.lineup.ToArray();
            starters ??= previous.starters;
            return starters.Concat(InitialTeamMembers().Except(starters)).ToArray();
        }

        private bool BeginAprilPreliminary()
        {
            if (CareerDayOffset != AprilPrelimDay || !AdvancedPast(QualifierDayOffset, current.qualifier) ||
                current.april.preliminary.seed != 0)
                return false;
            var next = current;
            SaveOpeningMatch(ref next);
            next.practice = new PracticeProgress { opponent = AprilPrelimOpponentId, lineup = EveningPracticeLineup() };
            next.practiceResult = default;
            Commit(next, AprilPrelimLineup);
            return true;
        }

        private void ArchiveAprilPrelim(Checkpoint next)
        {
            next.april.preliminary = CaptureScheduledMatch(next);
            RestoreOpeningMatch(next, next.april.preliminary.result.Won ? AprilPrelimWin : AprilPrelimLoss, AllocationSource.AprilPreliminary);
        }

        private QualifierProgress CaptureScheduledMatch(Checkpoint next)
        {
            var result = next.practiceResult;
            var starters = next.practice.lineup.Take(5).ToArray();
            return new QualifierProgress
            {
                result = result,
                seed = next.practice.simulationSeed,
                hero = PracticeRewardHero,
                starters = starters,
                priorLadderGames = LadderHistory.Count,
                experience = result.Won ? starters.Select(PracticeExperienceReward).ToArray() : new float[starters.Length]
            };
        }

        private bool RetryAprilPrelim()
        {
            if (current.april.preliminary.seed == 0 || current.april.preliminary.result.Won)
                return false;
            var next = current;
            next.april.preliminary = default;
            Commit(next, AprilDay(AprilPrelimDay).entry);
            return true;
        }

        private static bool ValidAprilPrelim(Checkpoint save)
        {
            var match = save.april.preliminary;
            var node = save.node;
            bool wonStage = save.calendar.dayOffset > AprilPrelimDay || node.StartsWith(AprilPrelimPrefix + "win:", StringComparison.Ordinal) ||
                node.StartsWith(AprilPrelimPrefix + "meal:", StringComparison.Ordinal) ||
                node is "april:prelim:noon" or "april:prelim:next";
            bool lostStage = node.StartsWith(AprilPrelimPrefix + "loss:", StringComparison.Ordinal);
            return ValidScheduledMatch(save, match, AprilPrelimDay, wonStage, lostStage, () => AprilPrelimSource.Value);
        }

        private static bool ValidScheduledMatch(Checkpoint save, QualifierProgress match, int day,
            bool wonStage, bool lostStage, Func<PracticeDefinition> opponent)
        {
            if (day <= ImportDay(save) || !wonStage && !lostStage)
                return match.seed == 0 && match.hero == 0 && match.priorLadderGames == 0 &&
                    (match.starters?.Length ?? 0) == 0 && (match.experience?.Length ?? 0) == 0 &&
                    (match.allocatedAbility?.Length ?? 0) == 0 && match.result.IsEmpty;
            if (save.calendar.dayOffset < day || match.result.Won != wonStage ||
                !ValidFinishedPractice(match.result, match.seed, StressLimitFor(save, day)) ||
                match.priorLadderGames < 0 || match.priorLadderGames > (save.ladder.history?.Length ?? 0) ||
                match.starters is not { Length: 5 } || match.starters.Distinct().Count() != 5 ||
                !match.starters.All(Original.roster.Append(0).Contains) || match.experience is not { Length: 5 } ||
                (match.starters.Contains(0) ? !Training.heroes.Any(hero => hero.id == match.hero) : match.hero != 0) ||
                (match.allocatedAbility?.Length ?? 0) != 0)
                return false;
            if (lostStage)
                return match.experience.All(value => value == 0f);
            var awards = match.experience.Where(value => value > 0).ToArray();
            return match.experience.All(value => value >= 0 && value <= float.MaxValue) &&
                (awards.Length == 0 || awards.All(value =>
                    Mathf.Approximately(value, PracticeExperiencePool(PracticeOpponentFor(opponent().id, save.rosterVersion), true) / awards.Length)));
        }
    }
}
