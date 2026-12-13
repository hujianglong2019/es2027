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
            public int memberId, poolLeague, recycleDays;
            public long dayTicks;
            public bool read, special;
            public float experience;
            public float[] abilities;

            internal DateTime Day => new(dayTicks);
            internal DateTime RecyclesOn => Day.AddDays(recycleDays - 1);
        }

        internal sealed class ContractDeparture
        {
            internal readonly LeagueMember Member;
            internal readonly DateTime Day;
            internal readonly DateTime RecyclesOn;
            internal readonly SavedContractDeparture Record;
            internal bool Read;

            internal ContractDeparture(LeagueMember member, SavedContractDeparture record, int fallbackLifetime)
            {
                Member = member;
                Record = record;
                Read = record.read;
                Day = record.Day;
                RecyclesOn = record.recycleDays == 0 ? Day.AddDays(fallbackLifetime - 1) : record.RecyclesOn;
            }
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
            ProcessContractReminders(day);
            var expired = AllPlayerMembers.Where(member => IsContractEnding(member, day)).ToArray();
            foreach (var member in expired)
            {
                if (!RemoveRegisteredPlayer(member, day))
                    continue;
                AddContractDeparture(member, new SavedContractDeparture
                {
                    memberId = member.Id, dayTicks = day.Ticks, poolLeague = GetEnrolledLeagueId(day),
                    recycleDays = FreeAgentLifetime(member.Id), special = member.Draft.TemplateId is 1999999 or 2999999,
                    experience = member.Experience, abilities = member.Draft.Abilities.ToArray()
                });
            }
        }

        private int FreeAgentLifetime(int memberId) => new Random(unchecked((unitySeed * 397) ^ memberId)).Next(30, 90);

        private void AddContractDeparture(LeagueMember member, SavedContractDeparture record)
        {
            float[] abilities = record.abilities;
            if (record.recycleDays != 0 && (abilities == null || abilities.Length != member.Draft.Abilities.Count ||
                abilities.Any(value => !float.IsFinite(value)) || record.experience < 0 ||
                record.experience > member.Draft.Growth.ExperienceMax || !float.IsFinite(record.experience) ||
                record.special != (member.Draft.TemplateId is 1999999 or 2999999)))
                throw new InvalidDataException("Invalid saved development for a departing free agent.");
            var draft = member.Draft.WithTraining(record.recycleDays == 0 ? member.Draft.Abilities : Array.AsReadOnly(abilities),
                member.Draft.Growth.Endurance);
            var agent = new LeagueMember(member.Id, 0, draft, member.Contract,
                record.recycleDays == 0 ? member.Experience : record.experience, member.Personality, member.TeamClaims, NoRelations);
            contractDepartures.Add(new ContractDeparture(agent, record, FreeAgentLifetime(member.Id)));
        }

        internal IEnumerable<ContractDeparture> ReleasedFreeAgents(DateTime day) =>
            contractDepartures.Concat(DismissedFreeAgents(day)).Where(item => item.Day <= day.Date &&
                item.RecyclesOn > day.Date && !WasHiddenFreeAgentSigned(item.Member.Id, day, item.Day));

        internal int SpecialReleasedFreeAgentsAtRefill(DateTime day, int grade = 0)
        {
            var records = contractDepartureReplay.Length != 0 ? contractDepartureReplay : contractDepartures.Select(item => item.Record);
            var eligible = records.Concat(DismissedFreeAgents(day).Select(item => item.Record))
                .Where(item => item.special && item.recycleDays != 0 && item.Day <= day.Date &&
                item.RecyclesOn >= day.Date && !WasHiddenFreeAgentSigned(item.memberId, day, item.Day)).ToArray();
            if (eligible.Length == 0)
                return 0;
            if (grade != 0)
                return eligible.Count(item => PublicMarketLeagueGrade(item.poolLeague == 0 ? GetEnrolledLeagueId(item.Day) : item.poolLeague) == grade);
            int leagueId = GetEnrolledLeagueId(day);
            return eligible.Count(item => item.poolLeague == leagueId);
        }

        internal SavedContractDeparture[] CaptureContractDepartures() => contractDepartures.OrderBy(item => item.Day).Select(item =>
        {
            var record = item.Record;
            record.read = item.Read;
            return record;
        }).ToArray();

        internal void BeginContractDepartureReplay(SavedContractDeparture[] saved, DateTime checkpoint)
        {
            if (saved == null)
                return;

            var ids = new HashSet<(int, long)>();
            long previous = OpeningDate.Ticks;
            foreach (var item in saved)
            {
                if (item.memberId <= 0 || !ids.Add((item.memberId, item.dayTicks)) || item.dayTicks < previous ||
                    item.dayTicks > checkpoint.Date.Ticks || item.dayTicks % TimeSpan.TicksPerDay != 0 ||
                    (item.recycleDays != 0 && (item.recycleDays is < 30 or > 89 || !LeagueOptions.Any(option => option.Id == item.poolLeague))))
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
                if (contractDepartures.Any(departure => departure.Member.Id == item.memberId && departure.Day == day))
                    continue;
                var member = AllPlayerMembers.FirstOrDefault(player => player.Id == item.memberId);
                if (member == null || lineup.Contains(item.memberId) || !IsContractEnding(member, day))
                    throw new InvalidDataException("The saved player departure does not match an expired club contract.");

                DiscardReplayedPlayerRegistration(item.memberId);
                AddContractDeparture(member, item);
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
