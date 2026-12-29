using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        private const int QualifierOpponentId = 9901;
        private const int QualifierDayOffset = 5;
        private const int QualifierWeekendOffset = 6;
        private const int QualifierMoney = 500;
        private const int AbilityPointsPerLevel = 3;
        private const string QualifierPrefix = "qualifier:";
        private const string QualifierLineup = "qualifier:lineup";
        private const string QualifierMorning = "qualifier:morning";
        private const string QualifierWin = "qualifier:win";
        private const string QualifierLoss = "qualifier:loss";
        private const string QualifierLevelUp = "qualifier:win:level-up";
        private const string QualifierAllocation = "qualifier:win:allocate";

        [Serializable]
        internal struct QualifierProgress
        {
            public int seed, hero, priorLadderGames;
            public int[] starters, allocatedAbility;
            public float[] experience;
            public PracticeResultProgress result;
        }

        [Serializable]
        private sealed class QualifierStoryDefinition
        {
            public StoryNode[] story;
            public Actor[] actors;
        }

        [Serializable]
        private sealed class QualifierSquadDefinition
        {
            public float playerSpirit, playerStressLimit;
            public QualifierSquadMember[] members;
        }

        [Serializable]
        private sealed class QualifierSquadMember
        {
            public int id;
            public float[] addAbilityPerLevel;
            public float spirit, stressLimit;
        }

        private static QualifierSquadDefinition qualifierSquad;
        private static QualifierSquadDefinition QualifierSquad => qualifierSquad ??=
            JsonUtility.FromJson<QualifierSquadDefinition>(Resources.Load<TextAsset>("PlayerCareer/Qualifier/squad_growth").text);

        private static QualifierStoryDefinition qualifierStory;
        private static QualifierStoryDefinition OriginalQualifierStory => qualifierStory ??=
            JsonUtility.FromJson<QualifierStoryDefinition>(Resources.Load<TextAsset>("PlayerCareer/Qualifier/story").text);
        private static IEnumerable<StoryNode> QualifierNodes => OriginalQualifierStory.story.Concat(QualifierMatchNodes)
            .Concat(QualifierAwardNodes);

        private static PracticeDefinition qualifierOpponent;
        private static PracticeDefinition QualifierOpponent
        {
            get
            {
                if (qualifierOpponent != null)
                    return qualifierOpponent;
                var team = JsonUtility.FromJson<PracticeDefinition>(Resources.Load<TextAsset>("PlayerCareer/Qualifier/team").text);
                team.squad = Practice.squad;
                team.preferenceNotes = Practice.preferenceNotes;
                team.banSides = Practice.banSides;
                team.pickOrder = Practice.pickOrder;
                qualifierOpponent = team;
                return team;
            }
        }

        private static readonly StoryNode[] QualifierMatchNodes =
        {
            PracticeNode("lineup", "PracticeLineup", "preferences", QualifierPrefix),
            PracticeNode("preferences", "PracticePreferences", "draft", QualifierPrefix),
            PracticeNode("draft", "PracticeTutorial", "duty", QualifierPrefix),
            PracticeNode("duty", "PracticeDuty", "talents", QualifierPrefix),
            PracticeNode("talents", "PracticeTalents", "tactics", QualifierPrefix),
            PracticeNode("tactics", "PracticeTactics", "chess", QualifierPrefix),
            PracticeNode("chess", "PracticeChess", "result", QualifierPrefix),
            PracticeNode("result", "PracticeResult", "win", QualifierPrefix)
        };

        private static readonly StoryNode[] QualifierAwardNodes =
        {
            new() { id = QualifierLevelUp, text = "等级上升了。", next = new[] { QualifierAllocation } },
            new() { id = QualifierAllocation, action = "QualifierAllocatePoints", next = new[] { QualifierWin } }
        };

        private static bool IsQualifierStory(string node) => node.StartsWith(QualifierPrefix, StringComparison.Ordinal);
        private static bool IsQualifierMatchNode(string node) =>
            (IsQualifierStory(node) && QualifierMatchNodes.Any(stage => stage.id == node)) || IsAprilPrelimMatchNode(node) || IsMayKnockoutMatchNode(node) || IsMayAcGameMatchNode(node) || IsJuneIBoxMatchNode(node) || IsFinalMatchNode(node);
        private static bool IsFollowUpMatchNode(string node) => IsEveningPracticeNode(node) || IsQualifierMatchNode(node);
        internal bool IsQualifierMatch => IsQualifierMatchNode(Node.id);
        internal bool IsQualifierNarrative => IsQualifierStory(Node.id) && !IsQualifierMatch;
        internal bool IsFollowUpMatch => IsFollowUpMatchNode(Node.id);
        internal bool QualifiedForPreliminaries => QualifierCompleted && current.qualifier.result.Won;
        internal bool QualifierCompleted => current.qualifier.seed != 0;
        internal string QualifierTitle => current.may.june.lg.seed != 0 && current.may.june.lg.result.Won ? FinalSource.Value.opponent.title :
            current.may.june.ibox.seed != 0 ? JuneSource.Value.opponent.title :
            current.may.acGame.seed != 0 ? MayNextOpponent.Value.opponent.title :
            current.may.knockout.seed != 0 ? MayKnockoutSource.Value.opponent.title :
            current.april.preliminary.seed != 0 ? AprilPrelimSource.Value.title :
            QualifiedForPreliminaries ? QualifierOpponent.title : "";

        private bool BeginQualifier()
        {
            if (CareerDayOffset != QualifierDayOffset || QualifierCompleted)
                return false;
            var next = current;
            SaveOpeningMatch(ref next);
            next.practice = new PracticeProgress { opponent = QualifierOpponentId, lineup = EveningPracticeLineup() };
            next.practiceResult = default;
            Commit(next, QualifierLineup);
            return true;
        }

        private void ArchiveQualifier(Checkpoint next)
        {
            if (IsFinalMatchNode(Node.id))
            {
                ArchiveFinal(next);
                return;
            }
            if (IsJuneIBoxMatchNode(Node.id))
            {
                ArchiveJuneIBox(next);
                return;
            }
            if (IsMayAcGameMatchNode(Node.id))
            {
                ArchiveMayAcGame(next);
                return;
            }
            if (IsMayKnockoutMatchNode(Node.id))
            {
                ArchiveMayKnockout(next);
                return;
            }
            if (IsAprilPrelimMatchNode(Node.id))
            {
                ArchiveAprilPrelim(next);
                return;
            }
            var result = next.practiceResult;
            var starters = next.practice.lineup.Take(5).ToArray();
            next.qualifier = new QualifierProgress
            {
                result = result, seed = next.practice.simulationSeed, hero = PracticeRewardHero,
                starters = starters, priorLadderGames = LadderHistory.Count,
                experience = result.Won ? starters.Select(PracticeExperienceReward).ToArray() : new float[starters.Length]
            };
            string destination = QualifierLoss;
            if (result.Won)
                destination = HasQualifierLevelUp(next) ? QualifierLevelUp : QualifierWin;
            RestoreOpeningMatch(next, destination);
        }

        internal bool TryRetryQualifier()
        {
            if (Node.action != "QualifierEndingOptions")
                return false;
            if (Node.id.StartsWith(FinalPrefix, StringComparison.Ordinal))
                return RetryFinal();
            if (Node.id.StartsWith(JuneIBoxPrefix, StringComparison.Ordinal))
                return RetryJuneIBox();
            if (Node.id.StartsWith(MayAcGamePrefix, StringComparison.Ordinal))
                return RetryMayAcGame();
            if (Node.id.StartsWith(MayKnockoutPrefix, StringComparison.Ordinal))
                return RetryMayKnockout();
            if (Node.id.StartsWith(AprilPrelimPrefix, StringComparison.Ordinal))
                return RetryAprilPrelim();
            if (!QualifierCompleted || QualifiedForPreliminaries)
                return false;
            var next = current;
            next.qualifier = default;
            Commit(next, QualifierMorning);
            return true;
        }

        private static float QualifierExperience(QualifierProgress qualifier, int member)
        {
            if (qualifier.seed == 0 || !qualifier.result.Won)
                return 0;
            int index = Array.IndexOf(qualifier.starters, member);
            return index < 0 ? 0 : qualifier.experience[index];
        }

        private static bool HasQualifierLevelUp(Checkpoint save)
        {
            int startingLevel = OriginalMemberLevel(save, 0);
            float matchExperience = QualifierExperience(save.qualifier, 0);
            float afterLaterLadder = save.ladder.history?.Skip(save.qualifier.priorLadderGames).Sum(receipt => LadderExperienceValue(save, receipt, 0)) ?? 0;
            float afterLaterFriendlies = save.eveningPractice.receipts?.Where(receipt => receipt.dayOffset > QualifierDayOffset)
                .Sum(receipt => ExperienceFor(save, receipt, 0)) ?? 0;
            float afterLaterTraining = CalendarTrainingPlanExperience(save.calendar, CareerCalendar.authoredDays.Length) +
                AprilExperience(save, 0) + MayExperience(save, 0) + QuizExperience(save, 0, QualifierDayOffset);
            float afterMatch = AccumulatedExperience(save, 0) - afterLaterLadder - afterLaterFriendlies - afterLaterTraining -
                QualifierExperience(save.april.preliminary, 0) - QualifierExperience(save.may.knockout, 0) - QualifierExperience(save.may.acGame, 0) - QualifierExperience(save.may.june.ibox, 0) -
                QualifierExperience(save.may.june.lg, 0);
            return LevelAfterExperience(startingLevel, afterMatch) > LevelAfterExperience(startingLevel, afterMatch - matchExperience);
        }

        private static bool ValidAbilityIncreases(int[] increases, int role) =>
            increases is { Length: 5 } && increases.Select((value, index) => (value, index))
                .All(item => item.value >= 0 && item.value <= 100 - (int)Original.roles[role].baseAbility[item.index]);

        private static int QualifierUnderstanding(Checkpoint save, int hero) =>
            (save.qualifier.seed != 0 && save.qualifier.result.Won && save.qualifier.hero == hero ? 1 : 0) +
            (save.april.preliminary.seed != 0 && save.april.preliminary.result.Won && save.april.preliminary.hero == hero ? 1 : 0) +
            (save.may.knockout.seed != 0 && save.may.knockout.result.Won && save.may.knockout.hero == hero ? 1 : 0) +
            (save.may.acGame.seed != 0 && save.may.acGame.result.Won && save.may.acGame.hero == hero ? 1 : 0) +
            (save.may.june.ibox.seed != 0 && save.may.june.ibox.result.Won && save.may.june.ibox.hero == hero ? 1 : 0) +
            (save.may.june.lg.seed != 0 && save.may.june.lg.result.Won && save.may.june.lg.hero == hero ? 1 : 0);

        private static bool ValidQualifier(Checkpoint save)
        {
            var match = save.qualifier;
            bool wonStage = save.node.StartsWith(QualifierWin, StringComparison.Ordinal) ||
                ImportDay(save) == 0 && save.calendar.dayOffset > QualifierDayOffset;
            bool lostStage = save.node.StartsWith(QualifierLoss, StringComparison.Ordinal);
            if (!wonStage && !lostStage)
                return match.seed == 0 && match.hero == 0 && match.priorLadderGames == 0 &&
                    (match.starters?.Length ?? 0) == 0 && (match.experience?.Length ?? 0) == 0 &&
                    (match.allocatedAbility?.Length ?? 0) == 0 &&
                    match.result.IsEmpty;
            if (match.result.Won != wonStage || !ValidFinishedPractice(match.result, match.seed, float.MaxValue) ||
                match.priorLadderGames < 0 || match.priorLadderGames > (save.ladder.history?.Length ?? 0) ||
                match.starters is not { Length: 5 } || match.starters.Distinct().Count() != 5 ||
                !match.starters.All(Original.roster.Append(0).Contains) || match.experience is not { Length: 5 } ||
                (match.starters.Contains(0) ? !Training.heroes.Any(hero => hero.id == match.hero) : match.hero != 0) ||
                save.eveningPractice.receipts?.Any(receipt => receipt.seed == match.seed) == true)
                return false;
            if (lostStage)
                return match.experience.All(value => value == 0f) && (match.allocatedAbility?.Length ?? 0) == 0;
            var awards = match.experience.Where(value => value > 0).ToArray();
            if (!match.experience.All(value => value >= 0 && value <= float.MaxValue) ||
                (awards.Length != 0 && !awards.All(value =>
                    Mathf.Approximately(value, PracticeExperiencePool(QualifierOpponent, true) / awards.Length))))
                return false;

            bool allocating = save.node is QualifierLevelUp or QualifierAllocation;
            bool leveled = HasQualifierLevelUp(save);
            if (allocating || !leveled)
                return (match.allocatedAbility?.Length ?? 0) == 0 && (!allocating || leveled);

            int initialLevel = OriginalMemberLevel(save, 0);
            int earned = (LevelAfterExperience(initialLevel, AccumulatedExperience(save, 0)) - initialLevel) * AbilityPointsPerLevel;
            return ValidAbilityIncreases(match.allocatedAbility, save.position) && match.allocatedAbility.Sum() <= earned;
        }
    }
}
