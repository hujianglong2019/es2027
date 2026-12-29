using System;
using static ESportsClub.Club.LegacyTitleGameSettings;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Staff = ESportsClub.Club.LegacyOpeningStaff;
using Date = System.DateTime;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Role = ESportsClub.Club.LegacyOpeningStaff.Role;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningStaffRecruitment
    {
        private const int RenewalDays = 90;
        private const int DepartureCooldown = 30;
        private const int MinimumImpression = -5;

        internal enum NoticeKind { Expiring, Left, Renewed }

        [Serializable]
        internal sealed class ContractNotice
        {
            public long dayTicks;
            public int staffId;
            public NoticeKind kind;
            public bool read;
            internal Date Day => new(dayTicks);
        }

        [Serializable]
        internal struct ContractChange
        {
            public long dayTicks, startTicks;
            public int staffId, order, salary, seasons, penalty;
            public bool dismissed, accepted;
            public string nameAtDismissal;
            internal Date Day => new(dayTicks);
        }

        [Serializable]
        internal sealed class SavedContracts
        {
            public long advancesThrough, oldStaffThrough, retirementFromTicks;
            public ContractChange[] changes;
            public ContractNotice[] notices;
        }

        private readonly List<ContractChange> contractChanges = new();
        private readonly List<ContractNotice> contractNotices = new();
        private readonly List<(int StaffId, long Tenure, Date Signed, Staff.Appointment Terms)> extensions = new();
        private Date contractsThrough, oldPrimaryThrough;
        private int mutationOrder;

        internal int ContractUnread => contractNotices.Count(item => !item.read);
        internal IEnumerable<ContractNotice> ContractNotices(Date day) =>
            contractNotices.Where(item => item.Day <= day.Date).OrderByDescending(item => item.dayTicks);

        internal bool ReadContractNotice(ContractNotice notice)
        {
            if (notice.read || !contractNotices.Contains(notice))
                return false;
            notice.read = true;
            return true;
        }

        private IEnumerable<Staff.Appointment> Tenures()
        {
            if (league.Coach is { } coach)
                yield return coach;
            if (league.Observer is { } analyst)
                yield return analyst;
            foreach (var staff in hires)
                yield return staff;
        }

        internal Staff ContractStaff(int id) => Tenures().FirstOrDefault(item => item.Staff.Id == id).Staff;

        internal Staff.Appointment ProfileTerms(int id, Date day) =>
            TermsFor(id, day) ?? Tenures().Last(item => item.Staff.Id == id);

        internal IEnumerable<Staff.Appointment> AppointmentsOn(Role role, Date day, bool beforeDismissal = false,
            bool beforeRetirement = false) =>
            Tenures().Where(item => RoleFor(item.Staff.Id) == role)
                .Select(item => CurrentTerms(item, day, beforeDismissal, beforeRetirement)).Where(item => item.HasValue)
                .Select(item => item.Value);

        private Staff.Appointment? OpenTenure(int id, Date day, bool beforeDismissal = false, bool beforeRetirement = false) =>
            Tenures().Where(item => item.Staff.Id == id && CurrentTerms(item, day, beforeDismissal, beforeRetirement) != null)
                .Select(item => (Staff.Appointment?)item).FirstOrDefault();

        internal Staff.Appointment? TermsFor(int id, Date day) =>
            OpenTenure(id, day) is { } tenure ? CurrentTerms(tenure, day) : null;

        internal bool StaysEmployed(int id, Date started, Date day, bool beforeDismissal = false,
            bool beforeRetirement = false) =>
            OpenTenure(id, started) is { } first &&
                OpenTenure(id, day, beforeDismissal, beforeRetirement) is { } last &&
                first.StartDate == last.StartDate;

        private Staff.Appointment? CurrentTerms(Staff.Appointment tenure, Date day, bool beforeDismissal = false,
            bool beforeRetirement = false)
        {
            day = day.Date;
            if (tenure.StartDate.Date > day || RetirementEnding(tenure, day, beforeRetirement) != null ||
                contractChanges.Any(item => item.dismissed && item.staffId == tenure.Staff.Id &&
                    item.startTicks == tenure.StartDate.Ticks && (item.Day < day || (!beforeDismissal && item.Day == day))))
                return null;

            var next = ExtensionsFor(tenure, day).ToArray();
            bool preservedOldPrimary = tenure.StartDate.Date == league.OpeningDate && day <= oldPrimaryThrough &&
                (tenure.Staff.Id == league.Coach?.Staff.Id || tenure.Staff.Id == league.Observer?.Staff.Id);
            if (day < tenure.EndDate.Date || (day == tenure.EndDate.Date && next.Length > 0) || preservedOldPrimary)
                return tenure;
            for (int index = 0; index < next.Length; index++)
            {
                var term = next[index];
                if (day < term.EndDate.Date || (day == term.EndDate.Date && index < next.Length - 1))
                    return term;
            }
            return null;
        }

        private IEnumerable<Staff.Appointment> ExtensionsFor(Staff.Appointment tenure, Date day) => extensions
            .Where(item => item.StaffId == tenure.Staff.Id && item.Tenure == tenure.StartDate.Ticks && item.Signed <= day.Date)
            .Select(item => item.Terms);

        internal Staff.Appointment? PendingTerms(int id, Date day)
        {
            if (OpenTenure(id, day) is not { } tenure || CurrentTerms(tenure, day) is not { } current)
                return null;
            return ExtensionsFor(tenure, day).Where(item => item.EndDate > current.EndDate)
                .Select(item => (Staff.Appointment?)item).LastOrDefault();
        }

        private bool RecentlyDeparted(int id, Date day) =>
            Tenures().Where(item => item.Staff.Id == id && item.StartDate.Date <= day.Date).Any(item =>
            {
                Date end = ExtensionsFor(item, day).Select(term => term.EndDate.Date).DefaultIfEmpty(item.EndDate.Date).Last();
                Date dismissed = contractChanges.Where(change => change.dismissed && change.startTicks == item.StartDate.Ticks &&
                    change.staffId == id).Select(change => change.Day).DefaultIfEmpty(end).Min();
                Date retired = RetirementEnding(item, day, beforeRetirement: false) ?? end;
                Date departure = new Date(Math.Min(end.Ticks, Math.Min(dismissed.Ticks, retired.Ticks)));
                return departure <= day.Date && day.Date < CooldownEnd(id, departure, day);
            });

        internal string RenewalBlock(int id, Date day) => RenewalReason(id, day, restoring: false);

        private string RenewalReason(int id, Date day, bool restoring)
        {
            var current = TermsFor(id, day);
            if (current is not { } terms || day.Date >= terms.EndDate.Date)
                return Localize("本合同已到期。", "This contract has expired.");
            if (PendingTerms(id, day) != null)
                return Localize("新合同已签，等待生效。", "The next contract has already been signed.");
            if (day.Date < terms.EndDate.Date.AddDays(-RenewalDays))
                return Localize($"距到期 {RenewalDays} 天内才可协商。", $"Renewals open {RenewalDays} days before expiry.");
            if (!restoring && league.Balance < 0)
                return Localize("财务赤字，职员暂不续约。", "Staff will not renew while the club is in deficit.");
            if (league.Publicity.Impression(LegacyOpeningPublicity.Audience.Player, day) < MinimumImpression)
                return Localize("选手舆论好感度过低，职员暂不续约。", "Player approval is too low for staff to renew.");
            if (!MeetsTeamClaims(terms.Staff, day))
                return Localize("俱乐部未达到职员的联赛要求。", "The club does not meet the league requirement.");
            return Patience(terms.Staff, day) <= 0 ? Localize("谈判耐心已用尽。", "Negotiations have ended.") : "";
        }

        internal bool TryRenew(int id, int salary, int seasons, int penalty, Date day)
        {
            if (RenewalBlock(id, day).Length != 0 || !ValidOptions(salary, seasons, penalty))
                return false;
            var tenure = OpenTenure(id, day).Value;
            bool accepted = Accepts(tenure.Staff, salary, seasons, penalty);
            ApplyRenewal(new ContractChange
            {
                dayTicks = day.Date.Ticks, startTicks = tenure.StartDate.Ticks, staffId = id,
                order = ++mutationOrder, salary = salary, seasons = seasons, penalty = penalty, accepted = accepted
            }, tenure, CurrentTerms(tenure, day).Value);
            if (accepted)
                AddContractNotice(id, day, NoticeKind.Renewed);
            return accepted;
        }

        private void ApplyRenewal(ContractChange change, Staff.Appointment tenure, Staff.Appointment current)
        {
            contractChanges.Add(change);
            if (!change.accepted)
                return;
            int duration = (int)Amount(tenure.Staff, 1, change.seasons);
            Date start = config.Contracts.StaffRenewalStart(change.Day, current.EndDate.Date);
            extensions.Add((tenure.Staff.Id, tenure.StartDate.Ticks, change.Day, new Staff.Appointment(
                tenure.Staff, tenure.TeamId, start, duration, config.Contracts.StaffRenewalDays(start, change.Day, duration),
                Amount(tenure.Staff, 0, change.salary), Amount(tenure.Staff, 2, change.penalty))));
        }

        internal bool CanDismiss(int id, Date day) =>
            TermsFor(id, day) is { } current && league.CanAffordCash(current.Penalty);

        internal bool TryDismiss(int id, Date day)
        {
            if (!CanDismiss(id, day) || OpenTenure(id, day) is not { } tenure ||
                CurrentTerms(tenure, day) is not { } current ||
                !league.TrySpend(current.Penalty, day.Date, LegacyOpeningFinanceLedger.Kind.Transfer, DismissalLabel(tenure.Staff.Name)))
                return false;
            contractChanges.Add(new ContractChange { dayTicks = day.Date.Ticks, startTicks = tenure.StartDate.Ticks,
                staffId = id, order = ++mutationOrder, dismissed = true, nameAtDismissal = tenure.Staff.Name });
            if (RoleFor(id) == Role.Coach)
                league.Training.DetachCoach(id);
            else
                league.Scouting.OnObserverDismissed(id, day);
            return true;
        }

        private static string DismissalLabel(string name) => name + " 终止合同赔偿违约金";

        private void AddContractNotice(int id, Date day, NoticeKind kind)
        {
            if (league.Settings.IsEmailEnabled(Email.StaffEmail))
                contractNotices.Add(new ContractNotice { dayTicks = day.Date.Ticks, staffId = id, kind = kind });
        }

        private void AdvanceContracts(Date date)
        {
            Date day = date.Date;
            Date after = contractsThrough == default ? league.OpeningDate : contractsThrough;
            if (day <= after)
                return;
            foreach (var tenure in Tenures())
            {
                int id = tenure.Staff.Id;
                foreach (var term in ExtensionsFor(tenure, day).Prepend(tenure))
                {
                    Date expires = term.EndDate.Date;
                    Date warning = expires.AddDays(-RenewalDays);
                    if (warning > after && warning <= day && CurrentTerms(tenure, warning)?.EndDate == term.EndDate)
                        AddContractNotice(id, warning, NoticeKind.Expiring);
                    if (expires > after && expires <= day && CurrentTerms(tenure, expires.AddDays(-1))?.EndDate == term.EndDate &&
                        OpenTenure(id, expires, beforeRetirement: true) == null)
                        AddContractNotice(id, expires, NoticeKind.Left);
                }
                if (oldPrimaryThrough != default && oldPrimaryThrough >= tenure.EndDate.Date &&
                    after <= oldPrimaryThrough && oldPrimaryThrough < day &&
                    CurrentTerms(tenure, oldPrimaryThrough) != null && OpenTenure(id, oldPrimaryThrough.AddDays(1)) == null)
                    AddContractNotice(id, oldPrimaryThrough.AddDays(1), NoticeKind.Left);
            }
            contractsThrough = day;
        }

        private SavedContracts CaptureContracts() => new()
        {
            advancesThrough = (contractsThrough == default ? league.OpeningDate : contractsThrough).Ticks,
            oldStaffThrough = oldPrimaryThrough.Ticks,
            retirementFromTicks = RetirementStart.Ticks,
            changes = contractChanges.ToArray(), notices = contractNotices.ToArray()
        };

        private ContractChange[] RestoreContractHeader(SavedContracts saved, Date day)
        {
            RestoreRetirementCutover(saved?.retirementFromTicks ?? 0, day);
            if (saved == null || saved.advancesThrough == 0)
            {
                // Earlier v1 versions kept the opening staff indefinitely. Keep their history through load day.
                contractsThrough = oldPrimaryThrough = day.Date;
                return Array.Empty<ContractChange>();
            }
            contractsThrough = new Date(saved.advancesThrough);
            oldPrimaryThrough = new Date(saved.oldStaffThrough);
            if (contractsThrough < league.OpeningDate || contractsThrough > day.Date ||
                oldPrimaryThrough > contractsThrough || contractsThrough != contractsThrough.Date ||
                oldPrimaryThrough != oldPrimaryThrough.Date)
                throw new InvalidDataException("Invalid staff contract calendar.");
            return saved.changes ?? Array.Empty<ContractChange>();
        }

        private void RestoreContractChange(ContractChange change, Date day)
        {
            if (change.Day < league.OpeningDate || change.Day > day.Date || change.Day != change.Day.Date ||
                change.order <= mutationOrder || OpenTenure(change.staffId, change.Day) is not { } tenure ||
                tenure.StartDate.Ticks != change.startTicks)
                throw new InvalidDataException("Invalid saved staff contract change.");
            var current = CurrentTerms(tenure, change.Day).Value;
            if (change.dismissed)
            {
                contractChanges.Add(change);
                // Rebuild the original ledger label even if the person has since returned under a new name.
                var name = string.IsNullOrEmpty(change.nameAtDismissal) ? tenure.Staff.Name : change.nameAtDismissal;
                league.PostCash(change.Day, LegacyOpeningFinanceLedger.Kind.Transfer, -current.Penalty, DismissalLabel(name));
            }
            else
            {
                if (RenewalReason(change.staffId, change.Day, restoring: true).Length != 0 ||
                    !ValidOptions(change.salary, change.seasons, change.penalty) ||
                    change.accepted != Accepts(tenure.Staff, change.salary, change.seasons, change.penalty))
                    throw new InvalidDataException("Invalid saved staff renewal.");
                ApplyRenewal(change, tenure, current);
            }
            mutationOrder = change.order;
        }

        private void RestoreContractNotices(SavedContracts saved, Date day)
        {
            var seen = new HashSet<(long Day, int Id, NoticeKind Kind)>();
            foreach (var notice in saved?.notices ?? Array.Empty<ContractNotice>())
            {
                if (notice == null || notice.Day != notice.Day.Date || notice.Day < league.OpeningDate || notice.Day > day.Date ||
                    !Enum.IsDefined(typeof(NoticeKind), notice.kind) || ContractStaff(notice.staffId) == null ||
                    !seen.Add((notice.dayTicks, notice.staffId, notice.kind)))
                    throw new InvalidDataException("Invalid saved staff notice.");
                contractNotices.Add(notice);
            }
        }
    }
}
