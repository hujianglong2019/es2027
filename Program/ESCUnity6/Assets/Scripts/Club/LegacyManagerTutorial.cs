using System;
using UnityEngine;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        internal LegacyManagerTutorial ManagerTutorial { get; } = new();
    }

    internal sealed class LegacyManagerTutorial
    {
        internal enum Sequence { Home, Calendar, Roster, Player, Sponsor, Staff, Scouting, StaffRecruitment, Facility, Business, Training }

        [Serializable]
        internal sealed class Saved
        {
            public bool enabled;
            public bool home;
            public bool calendar;
            public bool roster;
            public bool player;
            public bool sponsor;
            public bool staff;
            public bool scouting;
            public bool staffRecruitment;
            public bool facility;
            public bool business;
            public bool training;
        }

        private Saved state = new();
        internal bool Enabled => state.enabled;
        internal static bool GlobalEnabled => LegacyTitleGameSettings.TutorialEnabled;
        internal void SetEnabled(bool on) => state.enabled = on;
        internal static void SetGlobalEnabled(bool on)
        {
            if (LegacyLocalProfile.Selected is { } profile)
                profile.SetTutorial(on);
            else
                PlayerPrefs.SetInt("tutorial", on ? 1 : 0);
        }

        internal bool ShouldShow(Sequence sequence) => state.enabled && (sequence switch
        {
            Sequence.Home => !state.home,
            Sequence.Calendar => !state.calendar,
            Sequence.Roster => !state.roster,
            Sequence.Player => !state.player,
            Sequence.Sponsor => !state.sponsor,
            Sequence.Staff => !state.staff,
            Sequence.Scouting => !state.scouting,
            Sequence.StaffRecruitment => !state.staffRecruitment,
            Sequence.Facility => !state.facility,
            Sequence.Business => !state.business,
            Sequence.Training => !state.training,
            _ => false
        });

        internal void Finish(Sequence sequence)
        {
            switch (sequence)
            {
                case Sequence.Home: state.home = true; break;
                case Sequence.Calendar: state.calendar = true; break;
                case Sequence.Roster: state.roster = true; break;
                case Sequence.Player: state.player = true; break;
                case Sequence.Sponsor: state.sponsor = true; break;
                case Sequence.Staff: state.staff = true; break;
                case Sequence.Scouting: state.scouting = true; break;
                case Sequence.StaffRecruitment: state.staffRecruitment = true; break;
                case Sequence.Facility: state.facility = true; break;
                case Sequence.Business: state.business = true; break;
                case Sequence.Training: state.training = true; break;
            }
        }

        internal void RestartCalendar() => state.calendar = false;

        internal Saved Capture() => Copy(state);
        internal void Restore(Saved saved) => state = saved == null ? new Saved() : Copy(saved);

        private static Saved Copy(Saved value) => new()
        {
            enabled = value.enabled, home = value.home, calendar = value.calendar,
            roster = value.roster, player = value.player, sponsor = value.sponsor,
            staff = value.staff, scouting = value.scouting, staffRecruitment = value.staffRecruitment,
            facility = value.facility, business = value.business, training = value.training
        };
    }
}
