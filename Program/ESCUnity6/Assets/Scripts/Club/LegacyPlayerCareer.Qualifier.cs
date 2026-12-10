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
        private const string QualifierPrefix = "qualifier:";
        private const string QualifierLineup = "qualifier:lineup";
        private const string QualifierMorning = "qualifier:morning";
        private const string QualifierWin = "qualifier:win";
        private const string QualifierLoss = "qualifier:loss";

        [Serializable]
        internal struct QualifierProgress
        {
            public int seed, hero, priorLadderGames;
            public int[] starters;
            public float[] experience;
            public PracticeResultProgress result;
        }

        [Serializable]
        private sealed class QualifierStoryDefinition
        {
            public StoryNode[] story;
            public Actor[] actors;
        }

        private static QualifierStoryDefinition qualifierStory;
        private static QualifierStoryDefinition OriginalQualifierStory => qualifierStory ??=
            JsonUtility.FromJson<QualifierStoryDefinition>(Resources.Load<TextAsset>("PlayerCareer/Qualifier/story").text);
        private static IEnumerable<StoryNode> QualifierNodes => OriginalQualifierStory.story.Concat(QualifierMatchNodes);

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

        private static bool IsQualifierStory(string node) => node.StartsWith(QualifierPrefix, StringComparison.Ordinal);
        private static bool IsQualifierMatchNode(string node) =>
            IsQualifierStory(node) && QualifierMatchNodes.Any(stage => stage.id == node);
        private static bool IsFollowUpMatchNode(string node) => IsEveningPracticeNode(node) || IsQualifierMatchNode(node);
        internal bool IsQualifierMatch => IsQualifierMatchNode(Node.id);
        internal bool IsQualifierNarrative => IsQualifierStory(Node.id) && !IsQualifierMatch;
        internal bool IsFollowUpMatch => IsFollowUpMatchNode(Node.id);
        internal bool QualifiedForPreliminaries => QualifierCompleted && current.qualifier.result.Won;
        internal bool QualifierCompleted => current.qualifier.seed != 0;
        internal string QualifierTitle => QualifiedForPreliminaries ? QualifierOpponent.title : "";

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
            var result = next.practiceResult;
            var starters = next.practice.lineup.Take(5).ToArray();
            next.qualifier = new QualifierProgress
            {
                result = result, seed = next.practice.simulationSeed, hero = PracticeRewardHero,
                starters = starters, priorLadderGames = LadderHistory.Count,
                experience = result.Won ? starters.Select(PracticeExperienceReward).ToArray() : new float[starters.Length]
            };
            RestoreOpeningMatch(next, result.Won ? QualifierWin : QualifierLoss);
        }

        internal bool TryRetryQualifier()
        {
            if (Node.action != "QualifierEndingOptions" || !QualifierCompleted || QualifiedForPreliminaries)
                return false;
            var next = current;
            next.qualifier = default;
            Commit(next, QualifierMorning);
            return true;
        }

        private float QualifierExperience(int member)
        {
            if (!QualifiedForPreliminaries)
                return 0;
            int index = Array.IndexOf(current.qualifier.starters, member);
            return index < 0 ? 0 : current.qualifier.experience[index];
        }

        private static int QualifierUnderstanding(Checkpoint save, int hero) =>
            save.qualifier.seed != 0 && save.qualifier.result.Won && save.qualifier.hero == hero ? 1 : 0;

        private static bool ValidQualifier(Checkpoint save)
        {
            var match = save.qualifier;
            bool wonStage = save.node.StartsWith(QualifierWin, StringComparison.Ordinal) || save.calendar.dayOffset > QualifierDayOffset;
            bool lostStage = save.node.StartsWith(QualifierLoss, StringComparison.Ordinal);
            if (!wonStage && !lostStage)
                return match.seed == 0 && match.hero == 0 && match.priorLadderGames == 0 &&
                    (match.starters?.Length ?? 0) == 0 && (match.experience?.Length ?? 0) == 0 &&
                    match.result.Equals(default(PracticeResultProgress));
            if (match.result.Won != wonStage || !ValidFinishedPractice(match.result, match.seed, float.MaxValue) ||
                match.priorLadderGames < 0 || match.priorLadderGames > (save.ladder.history?.Length ?? 0) ||
                match.starters is not { Length: 5 } || match.starters.Distinct().Count() != 5 ||
                !match.starters.All(Original.roster.Append(0).Contains) || match.experience is not { Length: 5 } ||
                (match.starters.Contains(0) ? !Training.heroes.Any(hero => hero.id == match.hero) : match.hero != 0) ||
                save.eveningPractice.receipts?.Any(receipt => receipt.seed == match.seed) == true)
                return false;
            if (lostStage)
                return match.experience.All(value => value == 0f);
            var awards = match.experience.Where(value => value > 0).ToArray();
            return match.experience.All(value => value >= 0 && value <= float.MaxValue) &&
                (awards.Length == 0 || awards.All(value =>
                    Mathf.Approximately(value, PracticeExperiencePool(QualifierOpponent, true) / awards.Length)));
        }
    }
}