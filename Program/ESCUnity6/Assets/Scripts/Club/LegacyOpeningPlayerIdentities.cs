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
            public bool freeAgent;
            public int sequence;
            public int division, teamId;
            public LegacyOpeningSave.PlayerEdit player;
        }

        // A starter and a reserve can exchange places many times between two checkpoints.
        // Keep the setup journal unchanged and overlay only edited people after roster replay.
        private readonly HashSet<int> editedPlayers = new();
        private readonly Dictionary<int, LegacyOpeningRecruitment.Candidate> editedProspects = new();

        private bool ValidPlayerIdentity(LegacyStarterRoster.Identity original, PlayerEdit edit) =>
            edit.Nickname != null && edit.FirstName != null && edit.LastName != null &&
            (original.Nation == edit.Nation || IdentityEditConfig.Nations.Any(item => item.Code == edit.Nation)) &&
            (original.CustomFigure == edit.CustomFigure || edit.CustomFigure == "" ||
                LegacyRosterPortraits.IsPlayerPortrait(edit.CustomFigure));

        private PlayerEditRejection CheckIdentityEdit(LegacyStarterRoster.Identity original, PlayerEdit edit)
        {
            var config = IdentityEditConfig;
            if (!ValidPlayerIdentity(original, edit))
                throw new ArgumentException("Invalid player name, nation or portrait.", nameof(edit));
            var rejected = PlayerEditRejection.None;
            if (original.Nickname != edit.Nickname && config.IsSensitive(edit.Nickname))
                rejected |= PlayerEditRejection.Nickname;
            if (original.FirstName != edit.FirstName && config.IsSensitive(edit.FirstName))
                rejected |= PlayerEditRejection.FirstName;
            if (original.LastName != edit.LastName && config.IsSensitive(edit.LastName))
                rejected |= PlayerEditRejection.LastName;
            return rejected;
        }

        internal PlayerEditRejection ApplyProspectEdit(LegacyOpeningRecruitment.Candidate candidate, DateTime day, PlayerEdit edit)
        {
            RequireStage(OpeningStage.Confirmed);
            if (!Recruitment.Market(day).Contains(candidate))
                throw new ArgumentException("The free agent is no longer available.", nameof(candidate));
            var original = candidate.Player.PlayerIdentity;
            var rejected = CheckIdentityEdit(original, edit);
            if (rejected == PlayerEditRejection.None && !new PlayerEdit(original).Equals(edit))
                SetProspectIdentity(candidate, edit);
            return rejected;
        }

        private void SetProspectIdentity(LegacyOpeningRecruitment.Candidate candidate, PlayerEdit edit)
        {
            int id = RecruitedMemberId(candidate.Sequence);
            candidate.SetAppearance(candidate.Player.PlayerIdentity.WithEdits(edit));
            editedPlayers.Add(id);
            editedProspects[id] = candidate;
        }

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
            for (int i = 0; i < edits.Count; i++)
            {
                var original = roster[i].Draft.PlayerIdentity;
                var edit = edits[i];
                var rejected = CheckIdentityEdit(original, edit);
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

        internal RosterIdentity[] CaptureRosterIdentities(DateTime? day = null)
        {
            if (editedPlayers.Count == 0)
                return Array.Empty<RosterIdentity>();
            // Resolve ownership at checkpoint time, after any signing, sale, transfer or promotion.
            var members = AllPlayerMembers.Where(member => editedPlayers.Contains(member.Id)).ToList();
            if (members.Count < editedPlayers.Count)
                members.AddRange(LoadedRivals().SelectMany(team => team.Members)
                    .Where(member => editedPlayers.Contains(member.Id)));
            var identities = members.Select(member =>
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
            }).ToList();

            // Once signed the same ID is already captured above. Expired or sold offers must not return.
            if (editedProspects.Count != 0)
            {
                HashSet<LegacyOpeningRecruitment.Candidate> available = null;
                foreach (var (id, candidate) in editedProspects)
                {
                    if (Recruitment.WasSigned(candidate) || day.HasValue &&
                        (!candidate.AvailableOn(day.Value) ||
                         !(available ??= Recruitment.Market(day.Value).ToHashSet()).Contains(candidate)))
                        continue;
                    identities.Add(new RosterIdentity
                    {
                        memberId = id, freeAgent = true, sequence = candidate.Sequence,
                        player = new LegacyOpeningSave.PlayerEdit(new PlayerEdit(candidate.Player.PlayerIdentity))
                    });
                }
            }
            return identities.OrderBy(row => row.memberId).ToArray();
        }

        private LeagueMember RestoreEditedRival(RosterIdentity row)
        {
            if (row.teamId == PlayerTeam.Id)
                return null;
            IReadOnlyList<LeagueTeam> teams;
            if (CanStartInLeague(row.division))
                teams = GetOpeningLeagueTeams(row.division);
            else
            {
                // At cold load the transfer list has not opened yet. Resolve only this player's league.
                string tag = WorldLeagueDefinitions().FirstOrDefault(def => def.Id == row.division).Tag;
                if (string.IsNullOrEmpty(tag))
                    return null;
                teams = GetWorldAiDivision(tag).Teams;
            }
            var team = teams.FirstOrDefault(candidate => candidate.Id == row.teamId);
            if (team == null || GetTransferSellerConfig(team.Id).LeagueId != row.division)
                return null;
            return team.Members.FirstOrDefault(member => member.Id == row.memberId);
        }

        internal void RestoreRosterIdentities(RosterIdentity[] saved, DateTime day)
        {
            if (saved == null || saved.Length == 0)
                return;
            var roster = AllPlayerMembers.ToDictionary(item => item.Id);
            foreach (var row in saved)
            {
                if (row == null || editedPlayers.Contains(row.memberId))
                    throw new InvalidDataException("Missing or duplicate player in the edited roster.");
                if (row.freeAgent)
                {
                    var agent = Recruitment.Market(day).FirstOrDefault(item => item.Sequence == row.sequence);
                    if (agent == null || row.rival || row.teamId != 0 || row.division != 0 ||
                        RecruitedMemberId(agent.Sequence) != row.memberId || roster.ContainsKey(row.memberId))
                        throw new InvalidDataException("Unknown free agent in the edited roster.");
                    var appearance = row.player.Restore();
                    if (!ValidPlayerIdentity(agent.Player.PlayerIdentity, appearance))
                        throw new InvalidDataException("Invalid free agent identity.");
                    SetProspectIdentity(agent, appearance);
                    continue;
                }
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
