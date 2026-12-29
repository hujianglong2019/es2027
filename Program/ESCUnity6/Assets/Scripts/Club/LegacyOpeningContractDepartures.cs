using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using static ESportsClub.Club.LegacyTitleGameSettings;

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
            public bool terminated;
            public long terminationFee;
            public bool hasAppearance;
            public string receiptName;
            public LegacyOpeningSave.PlayerEdit appearance;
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
            internal bool Read, Edited;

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
                if (!RemoveContractPlayer(member, day))
                    continue;
                AddContractDeparture(member, DepartureRecord(member, day));
            }
        }

        private SavedContractDeparture DepartureRecord(LeagueMember member, DateTime day) => new()
        {
            memberId = member.Id, dayTicks = day.Date.Ticks, poolLeague = GetEnrolledLeagueId(day),
            recycleDays = FreeAgentLifetime(member.Id), special = member.Draft.TemplateId is 1999999 or 2999999,
            experience = member.Experience, abilities = member.Draft.Abilities.ToArray()
        };

        internal string TerminationBlock(LeagueMember member, DateTime day)
        {
            if (Stage != OpeningStage.Confirmed || member == null || !AllPlayerMembers.Contains(member))
                return Localize("该选手已不在队中。", "This player is no longer on your roster.");
            if (MobaLineupLocked)
                return Localize("备赛或比赛期间阵容已锁定。", "Roster locked for the match.");
            var current = ContractAt(member, day);
            if (day.Date < current.StartDate || day.Date > current.EndDate || current.Penalty < 0)
                return Localize("当前没有生效的合同。", "No active contract.");
            if (CanAffordCash(current.Penalty))
                return "";
            string shortfall = FormatMoney(current.Penalty - Balance);
            return Localize($"资金不足，违约金还差 {shortfall}。", $"Insufficient funds. You need another {shortfall}.");
        }

        private static string TerminationTitle(string name) => name + " 终止合同赔偿违约金";

        private bool RemoveContractPlayer(LeagueMember member, DateTime day)
        {
            if (RunningMobaDraft != null && PlayerTeam.Members.Contains(member))
                return false;
            // Resolve friendships before removing either the player or their relationship entries.
            teamRelations?.ApplyTerminationMood(member.Id, day);
            return RemoveRegisteredPlayer(member, day);
        }

        internal bool TryTerminatePlayer(LeagueMember member, DateTime day, long quotedFee)
        {
            day = day.Date;
            if (IsReplayingFinance || TerminationBlock(member, day).Length != 0 ||
                quotedFee != ContractAt(member, day).Penalty)
                return false;
            var record = DepartureRecord(member, day);
            record.terminated = record.read = true;
            record.terminationFee = quotedFee;
            if (!RemoveContractPlayer(member, day))
                return false;
            contractMarket?.CancelPendingContract(member, day);
            if (ActiveListing(member.Id) is { } listing)
                listing.closedTicks = day.Ticks;
            PostCash(day, LegacyOpeningFinanceLedger.Kind.Transfer, -quotedFee, TerminationTitle(member.Draft.PlayerIdentity.Nickname));
            AddContractDeparture(member, record);
            return true;
        }

        // EMDataFunctionTransferContract.JustBeenFiredByPlayer lasts 30 days, including
        // when another club has already picked up the released free agent.
        internal bool RecentlyTerminated(int id, DateTime day) => contractDepartures.Any(item =>
            item.Record.terminated && item.Member.Id == id && item.Day <= day.Date && day.Date < item.Day.AddDays(30));

        internal bool LeftClubBetween(int id, DateTime start, DateTime end) =>
            contractDepartures.Any(item => item.Member.Id == id && item.Day >= start && item.Day <= end) ||
            retiredPlayers.Any(item => item.Member.Id == id && item.Day >= start && item.Day <= end) ||
            outgoingSales.Any(item => item.Sold && item.memberId == id &&
                item.closedTicks >= start.Ticks && item.closedTicks <= end.Ticks);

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
            // The former player can be edited again while viewing the free-agent sheet.
            // Preserve the name used for the original charge independently.
            if (!record.hasAppearance)
                record.receiptName = member.Draft.PlayerIdentity.Nickname;
            var agent = new LeagueMember(member.Id, 0, draft, member.Contract,
                record.recycleDays == 0 ? member.Experience : record.experience, member.Personality, member.TeamClaims, NoRelations);
            contractDepartures.Add(new ContractDeparture(agent, record, FreeAgentLifetime(member.Id))
            {
                Edited = record.hasAppearance || editedPlayers.Contains(member.Id)
            });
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
            if (item.Edited)
            {
                record.hasAppearance = true;
                record.appearance = new LegacyOpeningSave.PlayerEdit(new PlayerEdit(item.Member.Draft.PlayerIdentity));
            }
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
                    (item.terminated ? !item.read || item.terminationFee < 0 || item.recycleDays != FreeAgentLifetime(item.memberId)
                        : item.terminationFee != 0) ||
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
                if (member == null || lineup.Contains(item.memberId))
                    throw new InvalidDataException("The saved player departure does not match the club roster.");
                RestoreContractDeparture(member, item);
            }
            contractDepartureReplay = Array.Empty<SavedContractDeparture>();
        }

        // AI free-agent signings can consume the departure before the final lineup is restored.
        private void RestoreContractDeparture(LeagueMember member, SavedContractDeparture item)
        {
            if (item.terminated)
            {
                var terms = ContractAt(member, item.Day);
                if (item.Day < terms.StartDate || item.Day > terms.EndDate || terms.Penalty != item.terminationFee ||
                    item.poolLeague != GetEnrolledLeagueId(item.Day) ||
                    outgoingSales.Concat(outgoingSalesReplay).Any(row => row.memberId == member.Id &&
                        row.postedTicks <= item.dayTicks && (row.closedTicks == 0 || row.closedTicks > item.dayTicks)))
                    throw new InvalidDataException("Invalid saved player termination or fee.");
                PostCash(item.Day, LegacyOpeningFinanceLedger.Kind.Transfer, -terms.Penalty,
                    TerminationTitle(item.hasAppearance ? item.receiptName : member.Draft.PlayerIdentity.Nickname));
                contractMarket?.CancelPendingContract(member, item.Day);
            }
            else if (!IsContractEnding(member, item.Day))
                throw new InvalidDataException("The saved player departure does not match an expired club contract.");
            if (item.hasAppearance)
            {
                var edit = item.appearance.Restore();
                if (!ValidPlayerIdentity(member.Draft.PlayerIdentity, edit))
                    throw new InvalidDataException("Invalid appearance on a departed player.");
                member = member.WithDraft(member.Draft.WithIdentity(member.Draft.PlayerIdentity.WithEdits(edit)));
            }
            AddContractDeparture(member, item);
            DiscardReplayedPlayerRegistration(item.memberId);
        }

        private void DiscardReplayedPlayerRegistration(int memberId)
        {
            Recruitment.RemoveReserve(memberId);
            var team = PlayerTeam;
            if (team.Members.Any(player => player.Id == memberId))
                PlayerSlot = team.WithMembers(team.Members.Where(player => player.Id != memberId).ToArray());
        }
    }
}
