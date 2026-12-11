using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        [Serializable]
        internal struct SavedContractDeparture
        {
            public int memberId;
            public long dayTicks;
            public bool read;
        }

        internal sealed class ContractDeparture
        {
            internal readonly LeagueMember Member;
            internal readonly DateTime Day;
            internal bool Read;

            internal ContractDeparture(LeagueMember member, DateTime day, bool read) =>
                (Member, Day, Read) = (member, day, read);
        }

        private readonly List<ContractDeparture> contractDepartures = new();
        private SavedContractDeparture[] contractDepartureReplay = Array.Empty<SavedContractDeparture>();

        internal IReadOnlyList<ContractDeparture> ContractDepartures => contractDepartures;
        internal bool HasPendingContractDeparture => contractDepartures.Any(item => !item.Read);
        internal int UnreadContractDepartures => contractDepartures.Count(item => !item.Read);

        private bool IsContractEnding(LeagueMember member, DateTime day) =>
            ContractAt(member, day).EndDate.Date <= day.Date && contractMarket?.PendingContract(member, day) == null;

        internal void ProcessContractDepartures(DateTime day)
        {
            day = day.Date;
            var expired = AllPlayerMembers.Where(member => IsContractEnding(member, day)).ToArray();
            foreach (var member in expired)
            {
                if (!RemoveRegisteredPlayer(member))
                    continue;
                contractDepartures.Add(new ContractDeparture(member, day, read: false));
            }
        }

        internal SavedContractDeparture[] CaptureContractDepartures() => contractDepartures.Select(item => new SavedContractDeparture
        {
            memberId = item.Member.Id, dayTicks = item.Day.Ticks, read = item.Read
        }).ToArray();

        internal void BeginContractDepartureReplay(SavedContractDeparture[] saved, DateTime checkpoint)
        {
            if (saved == null)
                return;

            var ids = new HashSet<int>();
            long previous = OpeningDate.Ticks;
            foreach (var item in saved)
            {
                if (item.memberId <= 0 || !ids.Add(item.memberId) || item.dayTicks < previous ||
                    item.dayTicks > checkpoint.Date.Ticks || item.dayTicks % TimeSpan.TicksPerDay != 0)
                    throw new InvalidDataException("Invalid contract departure in the club journal.");
                previous = item.dayTicks;
            }
            contractDepartureReplay = saved;
        }

        internal void FinishContractDepartureReplay(IReadOnlyList<int> lineup)
        {
            foreach (var item in contractDepartureReplay)
            {
                DateTime day = new(item.dayTicks);
                var member = AllPlayerMembers.FirstOrDefault(player => player.Id == item.memberId);
                if (member == null || lineup.Contains(item.memberId) || !IsContractEnding(member, day))
                    throw new InvalidDataException("The saved player departure does not match an expired club contract.");

                DiscardReplayedPlayerRegistration(item.memberId);
                contractDepartures.Add(new ContractDeparture(member, day, item.read));
            }
            contractDepartureReplay = Array.Empty<SavedContractDeparture>();
        }

        private void DiscardReplayedPlayerRegistration(int memberId)
        {
            Recruitment.RemoveReserve(memberId);
            var team = PlayerTeam;
            if (team.Members.Any(player => player.Id == memberId))
                slots[config.PlayerSlotIndex] = team.WithMembers(team.Members.Where(player => player.Id != memberId).ToArray());
        }
    }
}
