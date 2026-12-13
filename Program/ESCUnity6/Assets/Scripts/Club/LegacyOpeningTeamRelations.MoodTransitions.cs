using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningTeamRelations
    {
        internal enum MoodChange { Relieved, BrokenPromise, Ignored }

        [Serializable]
        internal sealed class MoodTransition
        {
            public int memberId;
            public long dayTicks;
            public Concern cause;
            public MoodChange change;
        }

        private readonly List<MoodTransition> moodTransitions = new();

        private IEnumerable<AppearanceDialogue> MoodDialogues => moodTransitions.Select(item =>
            (Transition: item, Member: FindMember(item.memberId))).Where(item => item.Member != null)
            .Select(item => new AppearanceDialogue(item.Member, new DateTime(item.Transition.dayTicks),
                Concern.None, transition: item.Transition));

        private void AddMoodTransition(int memberId, Concern cause, MoodChange change)
        {
            if (!moodTransitions.Any(item =>
                item.memberId == memberId && item.dayTicks == through.Ticks && item.cause == cause && item.change == change))
                moodTransitions.Add(new MoodTransition { memberId = memberId, dayTicks = through.Ticks, cause = cause, change = change });
        }

        internal bool TryDismissMoodTransition(MoodTransition transition) => moodTransitions.Remove(transition);

        private void RestoreMoodTransitions(MoodTransition[] saved, HashSet<int> owned)
        {
            var seen = new HashSet<(int, long, Concern, MoodChange)>();
            foreach (var item in saved ?? Array.Empty<MoodTransition>())
            {
                if (item == null || !owned.Contains(item.memberId) ||
                    item.cause is not (Concern.Salary or Concern.Appearance or Concern.Teammate) ||
                    !Enum.IsDefined(typeof(MoodChange), item.change) ||
                    !seen.Add((item.memberId, item.dayTicks, item.cause, item.change)))
                    throw new InvalidDataException("Invalid mood transition in checkpoint.");
                SavedDay(item.dayTicks, through);
                moodTransitions.Add(item);
            }
        }
    }
}
