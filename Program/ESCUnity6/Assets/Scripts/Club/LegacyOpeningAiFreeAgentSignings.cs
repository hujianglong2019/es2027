using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        [Serializable]
        internal struct SavedAiFreeAgentSigning
        {
            public int clubId, replacementId, memberId;
            public long dayTicks, freeSinceTicks;
            public bool youth;
        }

        private readonly List<SavedAiFreeAgentSigning> aiFreeAgentSignings = new();
        private SavedAiFreeAgentSigning[] aiFreeAgentSigningReplay = Array.Empty<SavedAiFreeAgentSigning>();
        private int nextAiFreeAgentSigning;

        internal bool WasHiddenFreeAgentSigned(int memberId, DateTime day, DateTime? freeSince = null) =>
            aiFreeAgentSignings.Concat(aiFreeAgentSigningReplay).Any(item => item.memberId == memberId &&
                item.dayTicks <= day.Date.Ticks && (!freeSince.HasValue || item.freeSinceTicks == freeSince.Value.Ticks));

        internal void BackfillAiTransferReserves(DateTime day)
        {
            day = day.Date;
            if (contractMarket == null || !TryGetClosedWindow(day, out var window))
                return;
            var seats = AiMarketVacancies(window, day).GroupBy(item => item.ClubId).ToArray();
            if (seats.Length == 0)
                return;

            var pool = YouthPool().Where(item => item.Day <= day && item.Day.AddDays(88) >= day &&
                !WasHiddenFreeAgentSigned(item.Id, day, item.Day))
                .Where(item => item.Day.AddDays(GeneratePlayerRetirementYouth(item.Origin, item.Template, item.Day).Lifetime - 1) >= day)
                .Select(item => (item.Id, item.Day, item.League, Youth: true))
                .Concat(contractDepartures.Where(item => item.Day <= day && item.RecyclesOn >= day &&
                    !WasHiddenFreeAgentSigned(item.Member.Id, day, item.Day))
                    .Select(item => (Id: item.Member.Id, item.Day, League: ReleasedLeague(item), Youth: false))).ToList();
            var random = new Random(unchecked(gameSeed * 397 ^ (int)(day.Ticks / TimeSpan.TicksPerDay)));
            foreach (var club in seats)
            {
                int competition = RegisteredTransferLeague(club.Key, day);
                if (competition == 0)
                    continue;
                int boughtFromPlayer = outgoingSales.Count(item => item.Sold && item.buyerId == club.Key && item.closedTicks >= window.Ticks);
                var roster = GetAiRosterOn(GetMatchTeam(club.Key), day);
                foreach (var vacancy in club.Where(item => roster.Members.Any(member => member.Id == item.PlayerId) &&
                    !IsAiPendingRetirement(item.PlayerId, day)).Skip(boughtFromPlayer))
                {
                    var eligible = pool.Where(item => item.League == competition).ToArray();
                    if (eligible.Length == 0)
                        break;
                    var recruit = eligible[random.Next(eligible.Length)];
                    RegisterAiFreeAgentSigning(new SavedAiFreeAgentSigning
                    {
                        clubId = club.Key, replacementId = vacancy.PlayerId, memberId = recruit.Id, dayTicks = day.Ticks,
                        freeSinceTicks = recruit.Day.Ticks, youth = recruit.Youth
                    });
                    pool.Remove(recruit);
                }
            }
        }

        private bool TryGetClosedWindow(DateTime day, out DateTime window)
        {
            var start = ContractMarket.WindowStart(day.AddDays(-1));
            window = start.GetValueOrDefault();
            return start.HasValue && day == window.AddDays(LegacyOpeningContractMarket.WindowDays);
        }

        private int RegisteredTransferLeague(int clubId, DateTime day)
        {
            foreach (var (division, world) in AiRetirementLeagues())
                if (GetSignedClubIds(GetAiRetirementFixtures(division, world, day))
                    .Any(slot => ResolveAiRetirementClub(world, slot).Id == clubId))
                    return division.LeagueId;
            return 0;
        }

        private int ReleasedLeague(ContractDeparture item) => item.Record.poolLeague != 0
            ? item.Record.poolLeague : GetEnrolledLeagueId(item.Day);

        private IEnumerable<(int Id, int Origin, int Template, DateTime Day, int League)> YouthPool()
        {
            var sources = retirementReplay.Length != 0
                ? retirementReplay.Select(item => (item.memberId, item.youthTemplateId, day: new DateTime(item.dayTicks)))
                : retiredPlayers.Select(item => (memberId: item.Member.Id, youthTemplateId: item.YouthTemplateId, day: item.Day));
            int index = LegacyOpeningRecruitment.FirstRetirementProspectSequence;
            foreach (var (origin, template, day) in sources.Where(item => item.youthTemplateId > 0))
                yield return (RecruitedMemberId(index++), origin, template, day, GetEnrolledLeagueId(day));
        }

        private LeagueMember ResolveReleasedAgent(int memberId, DateTime since, DateTime day, int competition)
        {
            var departure = contractDepartures.FirstOrDefault(item => item.Member.Id == memberId && item.Day == since);
            if (departure == null)
            {
                var saved = contractDepartureReplay.FirstOrDefault(item => item.memberId == memberId && item.Day == since);
                var owned = AllPlayerMembers.FirstOrDefault(item => item.Id == memberId);
                if (saved.memberId == 0 || owned == null || !IsContractEnding(owned, since))
                    throw new InvalidDataException("The AI signing does not match a released player.");
                AddContractDeparture(owned, saved);
                DiscardReplayedPlayerRegistration(memberId);
                departure = contractDepartures[^1];
            }
            if (departure.RecyclesOn < day || ReleasedLeague(departure) != competition)
                throw new InvalidDataException("The released player is no longer in the signing club's free-agent pool.");
            return departure.Member;
        }

        private void RegisterAiFreeAgentSigning(SavedAiFreeAgentSigning entry)
        {
            DateTime day = new(entry.dayTicks);
            DateTime since = new(entry.freeSinceTicks);
            int competition = RegisteredTransferLeague(entry.clubId, day);
            if (competition == 0 || aiFreeAgentSignings.Any(item => item.memberId == entry.memberId && item.freeSinceTicks == entry.freeSinceTicks) ||
                !TryGetClosedWindow(day, out var window) || !AiMarketVacancies(window, day).Any(item =>
                    item.ClubId == entry.clubId && item.PlayerId == entry.replacementId))
                throw new InvalidDataException("The saved free-agent signing does not match an AI reserve vacancy.");

            int seasons = new Random(unchecked(unitySeed ^ entry.memberId ^ (int)entry.dayTicks)).Next(1, 5);
            var contracts = GetTransferSellerConfig(entry.clubId).Contracts;
            LeagueMember recruit;
            if (entry.youth)
            {
                var source = YouthPool().FirstOrDefault(item => item.Id == entry.memberId && item.Day == since && item.League == competition);
                if (source.Id == 0)
                    throw new InvalidDataException("The saved AI signing does not match a regenerated player.");
                var (draft, lifetime) = GeneratePlayerRetirementYouth(source.Origin, source.Template, since);
                if (since.AddDays(lifetime - 1) < day)
                    throw new InvalidDataException("The regenerated player already recycled before the saved signing.");
                recruit = new LeagueMember(entry.memberId, entry.clubId, draft, contracts.RenewAi(draft, day, seasons),
                    0, draft.Growth.Personality, draft.Growth.TeamClaims, NoRelations);
            }
            else
            {
                var player = ResolveReleasedAgent(entry.memberId, since, day, competition);
                recruit = new LeagueMember(entry.memberId, entry.clubId, player.Draft, contracts.RenewAi(player.Draft, day, seasons),
                    player.Experience, player.Personality, player.TeamClaims, NoRelations);
            }
            RecordAiRosterChange(entry.clubId, day, entry.replacementId, recruit);
            aiFreeAgentSignings.Add(entry);
        }

        internal SavedAiFreeAgentSigning[] CaptureAiFreeAgentSignings() => aiFreeAgentSignings.ToArray();

        internal void BeginAiFreeAgentSigningReplay(SavedAiFreeAgentSigning[] saved, DateTime checkpoint)
        {
            if (saved == null || saved.Length == 0)
                return;
            long previous = OpeningDate.Ticks;
            var seats = new HashSet<int>();
            foreach (var item in saved)
            {
                if (item.clubId <= 0 || item.memberId <= 0 || item.replacementId <= 0 || !seats.Add(item.replacementId) ||
                    item.dayTicks < previous || item.dayTicks > checkpoint.Ticks || item.dayTicks % TimeSpan.TicksPerDay != 0 ||
                    item.freeSinceTicks < OpeningDate.Ticks || item.freeSinceTicks > item.dayTicks ||
                    item.freeSinceTicks % TimeSpan.TicksPerDay != 0)
                    throw new InvalidDataException("Invalid AI free-agent signing in the saved transfer journal.");
                previous = item.dayTicks;
            }
            aiFreeAgentSigningReplay = saved;
        }

        internal void ApplyAiRosterReplayThrough(DateTime day)
        {
            while (nextAiFreeAgentSigning < aiFreeAgentSigningReplay.Length &&
                aiFreeAgentSigningReplay[nextAiFreeAgentSigning].dayTicks <= day.Date.Ticks)
            {
                var entry = aiFreeAgentSigningReplay[nextAiFreeAgentSigning++];
                DateTime signing = new(entry.dayTicks);
                ApplyAiReserveDealsReplayThrough(signing);
                ApplyOutgoingSalesReplayThrough(signing);
                ApplyAiRetirementReplayThrough(signing);
                RegisterAiFreeAgentSigning(entry);
            }
            if (nextAiFreeAgentSigning == aiFreeAgentSigningReplay.Length)
            {
                aiFreeAgentSigningReplay = Array.Empty<SavedAiFreeAgentSigning>();
                nextAiFreeAgentSigning = 0;
            }
            ApplyAiReserveDealsReplayThrough(day);
            ApplyOutgoingSalesReplayThrough(day);
            ApplyAiRetirementReplayThrough(day);
        }
    }
}
