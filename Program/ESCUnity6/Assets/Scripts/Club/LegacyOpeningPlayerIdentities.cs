using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        [Serializable]
        internal sealed class RosterIdentity
        {
            public int memberId;
            // Absent in earlier saves, which can only contain members of the managed team.
            public bool rival;
            public int division, teamId;
            public LegacyOpeningSave.PlayerEdit player;
        }

        // A starter and a reserve can exchange places many times between two checkpoints.
        // Keep the setup journal unchanged and overlay only edited people after roster replay.
        private readonly HashSet<int> editedPlayers = new();

        private bool ValidPlayerIdentity(LegacyStarterRoster.Identity original, PlayerEdit edit) =>
            edit.Nickname != null && edit.FirstName != null && edit.LastName != null &&
            (original.Nation == edit.Nation || IdentityEditConfig.Nations.Any(item => item.Code == edit.Nation)) &&
            (original.CustomFigure == edit.CustomFigure || edit.CustomFigure == "" ||
                LegacyRosterPortraits.IsPlayerPortrait(edit.CustomFigure));

        internal IEnumerable<LeagueMember> EditableRoster(int? rivalId, ContractDeparture released)
        {
            if (released != null)
                return contractDepartures.Contains(released) && !rivalId.HasValue
                    ? new[] { released.Member } : Array.Empty<LeagueMember>();
            return rivalId.HasValue ? GetMatchTeam(rivalId.Value).Members : AllPlayerMembers;
        }

        internal PlayerEditRejection ApplyCurrentPlayerEdits(IReadOnlyList<LeagueMember> roster,
            IReadOnlyList<PlayerEdit> edits, out int rejectedIndex, int? rivalId = null, ContractDeparture released = null)
        {
            RequireStage(OpeningStage.Confirmed);
            rejectedIndex = -1;
            if (roster == null || edits == null || roster.Count != edits.Count ||
                rivalId == PlayerTeam.Id || !EditableRoster(rivalId, released).SequenceEqual(roster))
                throw new ArgumentException("The roster changed during player editing.", nameof(roster));

            // Validate every page before applying any edits. Cancelling a rejected draft must be lossless.
            var config = IdentityEditConfig;
            for (int i = 0; i < edits.Count; i++)
            {
                var original = roster[i].Draft.PlayerIdentity;
                var edit = edits[i];
                if (!ValidPlayerIdentity(original, edit))
                    throw new ArgumentException("Invalid player name, nation or portrait.", nameof(edits));
                var rejected = PlayerEditRejection.None;
                if (original.Nickname != edit.Nickname && config.IsSensitive(edit.Nickname))
                    rejected |= PlayerEditRejection.Nickname;
                if (original.FirstName != edit.FirstName && config.IsSensitive(edit.FirstName))
                    rejected |= PlayerEditRejection.FirstName;
                if (original.LastName != edit.LastName && config.IsSensitive(edit.LastName))
                    rejected |= PlayerEditRejection.LastName;
                if (rejected != PlayerEditRejection.None)
                {
                    rejectedIndex = i;
                    return rejected;
                }
            }

            for (int i = 0; i < edits.Count; i++)
                if (!new PlayerEdit(roster[i].Draft.PlayerIdentity).Equals(edits[i]))
                    SetCurrentPlayerIdentity(roster[i], edits[i], released);
            return PlayerEditRejection.None;
        }

        private void SetCurrentPlayerIdentity(LeagueMember member, PlayerEdit edit, ContractDeparture released = null)
        {
            var draft = member.Draft;
            var identity = draft.PlayerIdentity.WithEdits(edit);
            if (released != null)
            {
                member.SetExternalAppearance(identity);
                released.Edited = true;
                return;
            }
            if (member.TeamId == PlayerTeam.Id)
                ReplaceOwnedMember(member, member.WithDraft(draft.WithIdentity(identity)));
            else
            {
                member.SetExternalAppearance(identity);
                aiAgingTimelines.Remove(member);
            }
            editedPlayers.Add(member.Id);
        }

        internal RosterIdentity[] CaptureRosterIdentities()
        {
            if (editedPlayers.Count == 0)
                return Array.Empty<RosterIdentity>();
            // Resolve ownership at checkpoint time, after any signing, sale, transfer or promotion.
            var members = AllPlayerMembers.Where(member => editedPlayers.Contains(member.Id)).ToList();
            if (members.Count < editedPlayers.Count)
                members.AddRange(LoadedRivals().SelectMany(team => team.Members)
                    .Where(member => editedPlayers.Contains(member.Id)));
            return members.OrderBy(member => member.Id).Select(member =>
            {
                bool rival = member.TeamId != PlayerTeam.Id;
                return new RosterIdentity
                {
                    memberId = member.Id,
                    rival = rival,
                    teamId = rival ? member.TeamId : 0,
                    division = rival ? GetTransferSellerConfig(member.TeamId).LeagueId : 0,
                    player = new LegacyOpeningSave.PlayerEdit(new PlayerEdit(member.Draft.PlayerIdentity))
                };
            }).ToArray();
        }

        private LeagueMember RestoreEditedRival(RosterIdentity row)
        {
            if (row.teamId == PlayerTeam.Id)
                return null;
            var teams = CanStartInLeague(row.division) ? GetOpeningLeagueTeams(row.division) : LoadedRivals();
            var team = teams.FirstOrDefault(candidate => candidate.Id == row.teamId);
            if (team == null || GetTransferSellerConfig(team.Id).LeagueId != row.division)
                return null;
            return team.Members.FirstOrDefault(member => member.Id == row.memberId);
        }

        internal void RestoreRosterIdentities(RosterIdentity[] saved)
        {
            if (saved == null || saved.Length == 0)
                return;
            var roster = AllPlayerMembers.ToDictionary(item => item.Id);
            foreach (var row in saved)
            {
                if (row == null || editedPlayers.Contains(row.memberId))
                    throw new InvalidDataException("Missing or duplicate player in the edited roster.");
                var member = row.rival ? RestoreEditedRival(row) : roster.GetValueOrDefault(row.memberId);
                if (member == null)
                    throw new InvalidDataException("Unknown player in the edited roster.");
                var edit = row.player.Restore();
                if (!ValidPlayerIdentity(member.Draft.PlayerIdentity, edit))
                    throw new InvalidDataException("Invalid player identity in the edited roster.");
                SetCurrentPlayerIdentity(member, edit);
            }
        }
    }
}
