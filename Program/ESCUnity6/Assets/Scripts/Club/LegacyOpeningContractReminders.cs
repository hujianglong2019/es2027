using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        [Serializable]
        internal sealed class ContractReminder
        {
            public int memberId, daysLeft;
            public long dayTicks;
            public bool confirmed;

            internal DateTime Day => new(dayTicks);

            internal bool TryConfirm()
            {
                if (confirmed)
                    return false;
                confirmed = true;
                return true;
            }
        }

        private readonly List<ContractReminder> contractReminders = new();
        internal IReadOnlyList<ContractReminder> ContractReminders => contractReminders;
        internal int UnconfirmedContractReminders => contractReminders.Count(notice => !notice.confirmed);

        private void ProcessContractReminders(DateTime day)
        {
            if (!Settings.IsEmailEnabled(Email.PlayerRenewal))
                return;
            foreach (var member in AllPlayerMembers)
            {
                int days = (ContractAt(member, day).EndDate.Date - day.Date).Days;
                if (days != 90 && (days != 1 || contractMarket?.PendingContract(member, day) != null))
                    continue;
                if (contractReminders.Any(item => item.memberId == member.Id && item.dayTicks == day.Ticks))
                    continue;
                contractReminders.Add(new ContractReminder
                {
                    memberId = member.Id, daysLeft = days, dayTicks = day.Ticks,
                    confirmed = Settings.IsEmailAutoConfirmed(Email.PlayerRenewal)
                });
            }
        }

        internal LeagueMember ContractReminderPlayer(int memberId) =>
            AllPlayerMembers.FirstOrDefault(member => member.Id == memberId) ??
            contractDepartures.FirstOrDefault(item => item.Member.Id == memberId)?.Member ??
            retiredPlayers.FirstOrDefault(item => item.Member.Id == memberId)?.Member ??
            soldPlayerProfiles.Where(item => item.Key.Member == memberId).Select(item => item.Value).LastOrDefault();

        internal ContractReminder[] CaptureContractReminders() => contractReminders.ToArray();

        internal void RestoreContractReminders(ContractReminder[] saved, DateTime checkpoint)
        {
            var received = new HashSet<(int, long)>();
            foreach (var item in saved ?? Array.Empty<ContractReminder>())
            {
                if (item == null || item.memberId <= 0 || item.daysLeft is not (1 or 90) ||
                    item.dayTicks < OpeningDate.Ticks || item.dayTicks > checkpoint.Date.Ticks ||
                    item.dayTicks % TimeSpan.TicksPerDay != 0 || !received.Add((item.memberId, item.dayTicks)) ||
                    ContractReminderPlayer(item.memberId) == null)
                    throw new InvalidDataException("Invalid renewal reminder in the saved mailbox.");
                contractReminders.Add(item);
            }
        }
    }
}
