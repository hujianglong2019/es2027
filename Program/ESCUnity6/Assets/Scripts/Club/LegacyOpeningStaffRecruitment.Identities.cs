using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Edit = ESportsClub.Club.LegacyOpeningStaff.IdentityEdit;
using Role = ESportsClub.Club.LegacyOpeningStaff.Role;
using SavedEdit = ESportsClub.Club.LegacyOpeningSave.StaffEdit;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningStaffRecruitment
    {
        // Edits made after team setup belong to a person, not to a seat or a contract.
        private readonly Dictionary<int, Edit> identityChanges = new();

        internal Edit[] CurrentIdentities(DateTime day) =>
            new[] { league.Secretary }
                .Concat(league.CoachesOn(day).Select(item => item.Staff.CaptureIdentity(Role.Coach)))
                .Concat(league.ObserversOn(day).Select(item => item.Staff.CaptureIdentity(Role.Observer)))
                .ToArray();

        internal bool CanEditApplicant(Campaign report, int id, DateTime day) =>
            report is { finished: false } && Visible(day).Contains(report) && report.candidates.Contains(id) &&
            !IsHired(id, day) && !IsRetired(id, day);

        internal Edit[] EditorIdentities(DateTime day, Campaign report, int? focus)
        {
            if (report == null)
                return CurrentIdentities(day);
            // UIStaffMemberEdit opens a single-person draft for an unsigned applicant.
            if (focus is not int id || !CanEditApplicant(report, id, day))
                throw new InvalidOperationException("The applicant is no longer available for editing.");
            return new[] { Candidate(id).CaptureIdentity(MethodFor(report).Role) };
        }

        internal bool ApplyIdentities(DateTime day, IReadOnlyList<Edit> edits, Campaign report = null)
        {
            if (league.Stage != LegacyOpeningLeague.OpeningStage.Confirmed || day.Date != league.StaffDate)
                throw new InvalidOperationException("The staff editor no longer matches the active day.");
            var current = EditorIdentities(day, report, edits?.Count == 1 ? edits[0].StaffId : null);
            if (edits == null || edits.Count != current.Length)
                throw new ArgumentException("The staff roster changed during editing.", nameof(edits));

            // Validate the whole draft before applying any changes. A rejected name must not
            // silently change other employees when the user then cancels the dialog.
            for (int i = 0; i < current.Length; i++)
            {
                if (!ValidIdentity(current[i], edits[i]))
                    throw new ArgumentException("Invalid or stale staff identity.", nameof(edits));
                if (current[i].Name != edits[i].Name && league.IdentityEditConfig.IsSensitive(edits[i].Name))
                    return false;
            }
            for (int i = 0; i < current.Length; i++)
            {
                var edit = edits[i];
                if (edit.Name != current[i].Name || edit.Portrait != current[i].Portrait || edit.Nation != current[i].Nation)
                    SetIdentity(edit);
            }
            return true;
        }

        private bool ValidIdentity(Edit current, Edit edit) =>
            edit.StaffId == current.StaffId && edit.StaffRole == current.StaffRole &&
            edit.Name != null && LegacyRosterPortraits.IsStaffPortrait(edit.StaffRole, edit.Portrait) &&
            (edit.Nation == current.Nation || (edit.StaffRole != Role.Secretary &&
                league.IdentityEditConfig.Nations.Any(item => item.Code == edit.Nation)));

        private void SetIdentity(Edit edit)
        {
            identityChanges[edit.StaffId] = edit;
            if (edit.StaffRole == Role.Secretary)
                league.SetSecretaryIdentity(edit);
            else
            {
                // A returning analyst may have a different instance for a later appointment.
                foreach (var appointment in Tenures().Where(item => item.Staff.Id == edit.StaffId))
                    appointment.Staff.ApplyIdentity(edit);
                if (candidates.TryGetValue(edit.StaffId, out var candidate))
                    candidate.ApplyIdentity(edit);
            }
        }

        private SavedEdit[] CaptureIdentities() =>
            identityChanges.OrderBy(item => item.Key).Select(item => new SavedEdit(item.Value)).ToArray();

        private void RestoreIdentities(SavedEdit[] saved)
        {
            if (saved == null) return; // Earlier checkpoints contain only the opening edits.
            foreach (var row in saved)
            {
                if (row.name == null || row.nation == null || row.portrait == null || identityChanges.ContainsKey(row.id))
                    throw new InvalidDataException("Missing or duplicate employee identity.");
                var edit = row.Restore();
                var current = row.id == league.Secretary.StaffId ? league.Secretary :
                    ContractStaff(row.id)?.CaptureIdentity(RoleFor(row.id)) ??
                    (campaigns.Any(report => report.delivered && report.candidates.Contains(row.id))
                        ? Candidate(row.id).CaptureIdentity(RoleFor(row.id))
                        : throw new InvalidDataException("Missing appointment or recruitment report for an edited employee."));
                if (!ValidIdentity(current, edit))
                    throw new InvalidDataException("Invalid employee identity.");
                SetIdentity(edit);
            }
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        internal void SetSecretaryIdentity(Edit edit) => Secretary = edit;
    }
}
