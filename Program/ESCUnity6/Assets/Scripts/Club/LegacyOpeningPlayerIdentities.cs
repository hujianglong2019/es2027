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

        internal PlayerEditRejection ApplyCurrentPlayerEdits(IReadOnlyList<LeagueMember> roster,
            IReadOnlyList<PlayerEdit> edits, out int rejectedIndex)
        {
            RequireStage(OpeningStage.Confirmed);
            rejectedIndex = -1;
            if (roster == null || edits == null || roster.Count != edits.Count || !AllPlayerMembers.SequenceEqual(roster))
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
                    SetCurrentPlayerIdentity(roster[i], edits[i]);
            return PlayerEditRejection.None;
        }

        private void SetCurrentPlayerIdentity(LeagueMember member, PlayerEdit edit)
        {
            var draft = member.Draft;
            var identity = draft.PlayerIdentity.WithEdits(edit);
            ReplaceOwnedMember(member, member.WithDraft(draft.WithIdentity(identity)));
            editedPlayers.Add(member.Id);
        }

        internal RosterIdentity[] CaptureRosterIdentities() =>
            AllPlayerMembers.Where(member => editedPlayers.Contains(member.Id)).OrderBy(member => member.Id)
                .Select(member => new RosterIdentity
                {
                    memberId = member.Id,
                    player = new LegacyOpeningSave.PlayerEdit(new PlayerEdit(member.Draft.PlayerIdentity))
                }).ToArray();

        internal void RestoreRosterIdentities(RosterIdentity[] saved)
        {
            if (saved == null || saved.Length == 0)
                return;
            var roster = AllPlayerMembers.ToDictionary(item => item.Id);
            foreach (var row in saved)
            {
                if (row == null || !roster.TryGetValue(row.memberId, out var member) ||
                    editedPlayers.Contains(row.memberId))
                    throw new InvalidDataException("Unknown or duplicate player in the edited roster.");
                var edit = row.player.Restore();
                if (!ValidPlayerIdentity(member.Draft.PlayerIdentity, edit))
                    throw new InvalidDataException("Invalid player identity in the edited roster.");
                SetCurrentPlayerIdentity(member, edit);
            }
        }
    }
}
