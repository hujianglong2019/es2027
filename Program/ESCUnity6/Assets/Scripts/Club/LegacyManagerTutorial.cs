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
        internal enum Sequence { Home, Calendar }

        [Serializable]
        internal sealed class Saved
        {
            public bool enabled;
            public bool home;
            public bool calendar;
        }

        private Saved state = new();
        internal bool Enabled => state.enabled;
        internal static bool GlobalEnabled => PlayerPrefs.GetInt("tutorial", 1) == 1;
        internal void SetEnabled(bool on) => state.enabled = on;
        internal static void SetGlobalEnabled(bool on) => PlayerPrefs.SetInt("tutorial", on ? 1 : 0);

        internal bool ShouldShow(Sequence sequence) => state.enabled && !(sequence == Sequence.Home ? state.home : state.calendar);

        internal void Finish(Sequence sequence)
        {
            if (sequence == Sequence.Home)
                state.home = true;
            else
                state.calendar = true;
        }

        internal Saved Capture() => new() { enabled = state.enabled, home = state.home, calendar = state.calendar };
        internal void Restore(Saved saved) => state = saved == null ? new Saved() :
            new Saved { enabled = saved.enabled, home = saved.home, calendar = saved.calendar };
    }
}
