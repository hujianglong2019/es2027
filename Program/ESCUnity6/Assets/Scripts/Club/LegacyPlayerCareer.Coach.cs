using System;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        [Serializable]
        internal struct CoachProgress
        {
            public int relationLevel, notifiedLevel, response, responseDay;
            public float relationValue;
        }

        [Serializable]
        internal sealed class CoachDialogue
        {
            public string greeting;
            public string[] choices, chat, prepare, ladder, friendly, appointmentChoices;
            public CoachInvitation[] appointment;
        }

        [Serializable]
        internal sealed class CoachInvitation
        {
            public int level;
            public string invitation;
            public string[] messages;
        }

        private static CoachDialogue coachDialogue;
        internal static CoachDialogue OriginalCoach => coachDialogue ??= JsonUtility.FromJson<CoachDialogue>(
            Resources.Load<TextAsset>("PlayerCareer/Training/career_coach").text);
        internal int CoachRelationLevel => current.calendar.coach.relationLevel;
        internal bool CoachAppointmentAvailable => PendingCoachAppointment != null;
        internal CoachInvitation PendingCoachAppointment
        {
            get
            {
                var coach = current.calendar.coach;
                if (!CanVisitEveningCoach || coach.relationLevel < 1 || coach.relationLevel <= coach.notifiedLevel || coach.relationValue < 100)
                    return null;
                // The shipped level-two branch references Lu Ming's Netbar appointment, not a coach meeting.
                int level = Mathf.Min(6, coach.relationLevel);
                return OriginalCoach.appointment.SingleOrDefault(invitation => invitation.level == level);
            }
        }

        internal bool TryAnswerCoachAppointment(bool accept)
        {
            if (!CoachAppointmentAvailable)
                return false;
            var next = current;
            next.calendar.coach.notifiedLevel = CoachRelationLevel;
            next.calendar.coach.response = accept ? 1 : 2;
            next.calendar.coach.responseDay = CareerDayOffset;
            Commit(next, Node.id);
            return true;
        }

        private static bool ValidCoach(Checkpoint save)
        {
            var coach = save.calendar.coach;
            if (coach.Equals(default(CoachProgress)))
                return true;
            if (!EveningUnlockedAt(save.node) || coach.relationLevel is < 0 or > 7 ||
                !(coach.relationValue >= 0 && coach.relationValue <= 100) ||
                coach.notifiedLevel < 0 || coach.notifiedLevel > coach.relationLevel ||
                coach.response is < 0 or > 2 || coach.responseDay < 0 || coach.responseDay > save.calendar.dayOffset)
                return false;
            return coach.response != 0 ? coach.notifiedLevel > 0 : coach.notifiedLevel == 0 && coach.responseDay == 0;
        }
    }
}
