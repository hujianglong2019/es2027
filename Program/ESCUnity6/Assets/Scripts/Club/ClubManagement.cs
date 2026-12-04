using System;
using System.Collections.Generic;
using System.Globalization;

namespace ESportsClub.Club
{
    [Serializable]
    internal sealed class ClubManagement
    {
        internal const int StarterCount = 5;
        internal const string DateFormat = "yyyy-MM-dd";

        public int leagueId;
        public string leagueName;
        public string startDate;
        public int credit;
        public ClubStarter[] roster;
        public ClubFixture[] fixtures;

        internal DateTime StartDate => DateTime.ParseExact(startDate, DateFormat, CultureInfo.InvariantCulture);

        internal bool IsValid(int elapsedDays)
        {
            if (leagueId <= 0 || string.IsNullOrWhiteSpace(leagueName) || credit < 0 ||
                !TryParseDate(startDate, out var date) || elapsedDays < 0 ||
                elapsedDays > (DateTime.MaxValue.Date - date).Days ||
                roster == null || roster.Length != StarterCount || fixtures == null || fixtures.Length == 0)
                return false;

            var roles = new HashSet<string>(StringComparer.Ordinal);
            foreach (var player in roster)
            {
                if (player == null || player.templateId <= 0 || string.IsNullOrWhiteSpace(player.role) ||
                    string.IsNullOrWhiteSpace(player.nickname) || !roles.Add(player.role))
                    return false;
            }

            int previousDay = -1;
            int lastDayOfSeason = (new DateTime(date.Year, 12, 31) - date).Days;
            foreach (var fixture in fixtures)
            {
                if (fixture == null || fixture.dayOffset <= previousDay || fixture.dayOffset > lastDayOfSeason ||
                    fixture.opponentId <= 0 || string.IsNullOrWhiteSpace(fixture.opponentName))
                    return false;
                previousDay = fixture.dayOffset;
            }
            return true;
        }

        internal static bool TryParseDate(string value, out DateTime date) =>
            DateTime.TryParseExact(value, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }

    [Serializable]
    internal sealed class ClubStarter
    {
        public int templateId;
        public string role;
        public string nickname;
    }

    [Serializable]
    internal sealed class ClubFixture
    {
        public int dayOffset;
        public int opponentId;
        public string opponentName;
    }
}
