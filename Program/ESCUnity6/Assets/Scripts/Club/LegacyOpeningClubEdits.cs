using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        [Serializable]
        internal sealed class ClubEdit
        {
            public int division, teamId, clubId;
            public string name, badge;

            internal ClubEdit(int originalDivision, LeagueTeam team)
            {
                division = originalDivision;
                teamId = team.Id;
                clubId = team.ClubId;
                name = team.Name;
                badge = team.BadgeFigure;
            }

            internal bool Matches(LeagueTeam team) => team.Id == teamId && team.ClubId == clubId;
            internal bool Changed(LeagueTeam team) => team.Name != name || team.BadgeFigure != badge;
        }

        // Changes follow a club, never its position in the standings or its current division.
        private readonly Dictionary<int, ClubEdit> editedRivals = new();

        internal ClubEdit StageClubEdit(LeagueTeam team) => new(GetTransferSellerConfig(team.Id).LeagueId, team);

        internal string OriginalFounded(LeagueTeam team) => GetTransferSellerConfig(team.Id).ClubSlots
            .Single(entry => entry.ClubId == team.OriginalSlotClubId).Founded;

        private static bool ValidClubEdit(ClubEdit edit, LeagueTeam team) =>
            edit.Matches(team) && !string.IsNullOrWhiteSpace(edit.name) && !edit.name.Any(char.IsControl) &&
            (team.BadgeFigure == edit.badge || LegacyClubBadgeView.IsTeamBadge(edit.badge));

        // Validate every staged row before publishing any of them. The caller can return to the
        // offending row without losing the other edits, even when it was on a different page.
        internal int ApplyClubEdits(IReadOnlyList<ClubEdit> edits, DateTime day)
        {
            RequireStage(OpeningStage.Confirmed);
            var current = GetStandings(day.Date).Rows.Select(row => row.TeamId).ToHashSet();
            if (edits == null || edits.Count != current.Count)
                throw new ArgumentException("Edit the current league only.", nameof(edits));
            var targets = new LeagueTeam[edits.Count];
            for (int i = 0; i < edits.Count; i++)
            {
                var edit = edits[i];
                if (edit == null || !current.Remove(edit.teamId))
                    return i;
                var team = targets[i] = GetMatchTeam(edit.teamId);
                if (!ValidClubEdit(edit, team) || edit.division != GetTransferSellerConfig(team.Id).LeagueId ||
                    (team.Name != edit.name && IdentityEditConfig.IsSensitive(edit.name.Trim())))
                    return i;
            }
            for (int i = 0; i < edits.Count; i++)
            {
                var team = targets[i];
                var edit = edits[i];
                if (!edit.Changed(team))
                    continue;
                team.SetClubAppearance(edit.name.Trim(), edit.badge);
                if (team.ClubId == PlayerClubId)
                    PlayerClub = new ClubIdentity(team.Name, PlayerClub.ManagerNickname, team.BadgeFigure,
                        PlayerClub.Nation, PlayerClub.Region);
                else
                    editedRivals[team.Id] = StageClubEdit(team);
            }
            return -1;
        }

        internal ClubEdit[] CaptureClubEdits() => editedRivals.Values.OrderBy(edit => edit.teamId).ToArray();

        internal void RestoreClubEdits(ClubEdit[] saved)
        {
            if (saved == null)
                return;
            foreach (var edit in saved)
            {
                if (edit == null || edit.teamId == PlayerTeam.Id || !CanStartInLeague(edit.division) ||
                    editedRivals.ContainsKey(edit.teamId))
                    throw new InvalidDataException("Invalid saved club edit.");
                var team = GetOpeningLeagueTeams(edit.division).FirstOrDefault(item => item.Id == edit.teamId);
                if (team == null || !ValidClubEdit(edit, team))
                    throw new InvalidDataException("Club edit does not match the original team.");
                team.SetClubAppearance(edit.name, edit.badge);
                editedRivals.Add(team.Id, edit);
            }
        }
    }
}
