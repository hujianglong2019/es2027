using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        internal enum AiFreeAgentSource { Hidden, PublicClosing, PublicDaily, HiddenDaily, ClosingRegen }

        private const int FirstAiClosingRegeneration = 50000000;

        [Serializable]
        internal struct SavedAiFreeAgentSigning
        {
            public int clubId, replacementId, memberId, poolGrade;
            public long dayTicks, freeSinceTicks, price;
            public bool youth;
            public AiFreeAgentSource source;
        }

        private readonly List<SavedAiFreeAgentSigning> aiFreeAgentSignings = new();
        private SavedAiFreeAgentSigning[] aiFreeAgentSigningReplay = Array.Empty<SavedAiFreeAgentSigning>();
        private int nextAiFreeAgentSigning;
        private int aiClosingRegenerations;
        private DateTime aiPublicSigningChecksThrough;

        private static bool IsPublicAiSource(AiFreeAgentSource source) =>
            source is AiFreeAgentSource.PublicClosing or AiFreeAgentSource.PublicDaily;

        private static bool IsDailyAiSource(AiFreeAgentSource source) =>
            source is AiFreeAgentSource.PublicDaily or AiFreeAgentSource.HiddenDaily;

        internal bool WasHiddenFreeAgentSigned(int memberId, DateTime day, DateTime? freeSince = null) =>
            aiFreeAgentSignings.Concat(aiFreeAgentSigningReplay).Any(item =>
                (item.source is AiFreeAgentSource.Hidden or AiFreeAgentSource.HiddenDaily) && item.memberId == memberId &&
                item.dayTicks <= day.Date.Ticks && (!freeSince.HasValue || item.freeSinceTicks == freeSince.Value.Ticks));

        internal bool WasPublicFreeAgentSigned(int memberId, DateTime day) =>
            aiFreeAgentSignings.Concat(aiFreeAgentSigningReplay).Any(item => IsPublicAiSource(item.source) &&
                item.memberId == memberId && item.dayTicks <= day.Date.Ticks);

        internal void BackfillAiTransferReserves(DateTime day)
        {
            day = day.Date;
            if (Stage != OpeningStage.Confirmed || day <= OpeningDate || day <= aiPublicSigningChecksThrough)
                return;
            var market = UsesAiPublicMarketPhases(day) ? Recruitment : null;
            market?.BeginAiMarketDay(day);
            AdvanceDailyAiPublicSignings(day);
            if (TryGetClosedWindow(day, out var window))
                FillAiClosingVacancies(day, window);
            market?.FinishAiMarketDay(day);
            aiPublicSigningChecksThrough = day;
        }

        private void FillAiClosingVacancies(DateTime day, DateTime window)
        {
            var seats = AiMarketVacancies(window, day).GroupBy(item => item.ClubId).ToArray();
            if (seats.Length == 0)
                return;

            var pool = HiddenFreeAgentsForAi(day).ToList();
            var random = new Random(unchecked(gameSeed * 397 ^ (int)(day.Ticks / TimeSpan.TicksPerDay)));
            foreach (var club in seats)
            {
                int competition = RegisteredTransferLeague(club.Key, day);
                if (competition == 0)
                    continue;
                int grade = PublicMarketLeagueGrade(competition);
                int boughtFromPlayer = outgoingSales.Count(item => item.Sold && item.buyerId == club.Key && item.closedTicks >= window.Ticks);
                var team = GetMatchTeam(club.Key);
                bool HasReserve(int memberId) => GetAiRosterOn(team, day).Members
                    .Skip(LegacyOpeningMobaTactics.StarterCount).Any(member => member.Id == memberId);
                var vacancies = club.Where(item => HasReserve(item.PlayerId) &&
                    !IsAiPendingRetirement(item.PlayerId, day)).Skip(boughtFromPlayer).ToArray();
                foreach (var vacancy in vacancies)
                {
                    // An earlier closing signing may have promoted this reserve to the starting lineup.
                    if (!HasReserve(vacancy.PlayerId))
                        continue;
                    var eligible = pool.Where(item => IsFreeAgentPoolForClub(item.League, competition, day)).ToArray();
                    var publicPool = Recruitment.MarketForAi(day, grade);
                    if (eligible.Length + publicPool.Count == 0)
                    {
                        if (!UsesAiPublicMarketPhases(day))
                            break;
                        RegisterAiFreeAgentSigning(new SavedAiFreeAgentSigning
                        {
                            clubId = club.Key, replacementId = vacancy.PlayerId, poolGrade = grade,
                            memberId = NextAiClosingRegenId, dayTicks = day.Ticks, freeSinceTicks = day.Ticks,
                            source = AiFreeAgentSource.ClosingRegen
                        });
                        continue;
                    }
                    int index = LegacyStarterRoster.Next(random, 0, eligible.Length + publicPool.Count);
                    if (index >= eligible.Length)
                    {
                        SignPublicAiCandidate(club.Key, vacancy.PlayerId, publicPool[index - eligible.Length], day, grade,
                            AiFreeAgentSource.PublicClosing);
                    }
                    else
                    {
                        var recruit = eligible[index];
                        RegisterAiFreeAgentSigning(new SavedAiFreeAgentSigning
                        {
                            clubId = club.Key, replacementId = vacancy.PlayerId, memberId = recruit.Id, dayTicks = day.Ticks,
                            freeSinceTicks = recruit.Day.Ticks, youth = recruit.Youth
                        });
                        pool.Remove(recruit);
                    }
                }
            }
        }

        private int NextAiClosingRegenId => checked(FirstAiClosingRegeneration + aiClosingRegenerations);

        private IEnumerable<(int Id, DateTime Day, int League, bool Youth, LegacyStarterRoster.Starter Draft)> HiddenFreeAgentsForAi(
            DateTime day)
        {
            foreach (var item in YouthPool())
            {
                if (item.Day > day || item.Day.AddDays(88) < day || WasHiddenFreeAgentSigned(item.Id, day, item.Day))
                    continue;
                var (draft, lifetime) = GeneratePlayerRetirementYouth(item.Origin, item.Template, item.Day);
                if (item.Day.AddDays(lifetime - 1) >= day)
                    yield return (item.Id, item.Day, item.League, true, draft);
            }
            foreach (var item in contractDepartures.Concat(DismissedFreeAgents(day)))
                if (item.Day <= day && item.RecyclesOn >= day && !WasHiddenFreeAgentSigned(item.Member.Id, day, item.Day))
                    yield return (item.Member.Id, item.Day, ReleasedLeague(item), false, item.Member.Draft);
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
            var departure = contractDepartures.Concat(DismissedFreeAgents(day))
                .FirstOrDefault(item => item.Member.Id == memberId && item.Day == since);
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
            if (departure.RecyclesOn < day || !IsFreeAgentPoolForClub(ReleasedLeague(departure), competition, day))
                throw new InvalidDataException("The released player is no longer in the signing club's free-agent pool.");
            return departure.Member;
        }

        private void RegisterAiFreeAgentSigning(SavedAiFreeAgentSigning entry)
        {
            DateTime day = new(entry.dayTicks);
            DateTime since = new(entry.freeSinceTicks);
            int competition = RegisteredTransferLeague(entry.clubId, day);
            if (competition == 0 || aiFreeAgentSignings.Any(item => item.memberId == entry.memberId && item.freeSinceTicks == entry.freeSinceTicks) ||
                (!IsDailyAiSource(entry.source) &&
                    (!TryGetClosedWindow(day, out var window) || !AiMarketVacancies(window, day).Any(item =>
                        item.ClubId == entry.clubId && item.PlayerId == entry.replacementId) ||
                        !GetAiRosterOn(GetMatchTeam(entry.clubId), day).Members.Skip(LegacyOpeningMobaTactics.StarterCount)
                            .Any(member => member.Id == entry.replacementId))))
                throw new InvalidDataException($"The {entry.source} signing for club {entry.clubId} on {day:yyyy-MM-dd} " +
                    $"does not match reserve vacancy {entry.replacementId} for candidate {entry.memberId}.");

            int seasons = new Random(unchecked(unitySeed ^ entry.memberId ^ (int)entry.dayTicks)).Next(1, 5);
            var definition = GetTransferSellerConfig(entry.clubId);
            var contracts = definition.Contracts;
            bool phased = UsesAiPublicMarketPhases(day);
            int grade = PublicMarketLeagueGrade(competition);
            LeagueMember recruit;
            LegacyOpeningRecruitment.Candidate publicCandidate = null;
            if (IsPublicAiSource(entry.source))
            {
                publicCandidate = Recruitment.ResolveAiMarketCandidate(entry.memberId - RecruitedMemberId(0), since, day, grade);
                if (publicCandidate == null || (phased ? entry.poolGrade != grade :
                        entry.poolGrade != 0 || grade != PublicMarketGrade(day)) ||
                    entry.price != contracts.PlayerValue(publicCandidate.Player) / 2)
                    throw new InvalidDataException("The saved AI signing does not match an available public free agent.");
                var draft = publicCandidate.Player;
                recruit = new LeagueMember(entry.memberId, entry.clubId, draft, contracts.RenewAi(draft, day, seasons),
                    0, draft.Growth.Personality, draft.Growth.TeamClaims, NoRelations);
            }
            else if (entry.source == AiFreeAgentSource.ClosingRegen)
            {
                if (!phased || grade != entry.poolGrade || since != day || entry.memberId != NextAiClosingRegenId)
                    throw new InvalidDataException("The closing regeneration does not match its registered league and sequence.");
                var team = GetMatchTeam(entry.clubId);
                var generator = new LegacyStarterRoster(definition, gameSeed ^ entry.memberId, unitySeed ^ entry.replacementId);
                var (draft, contract) = generator.CreateClosingReplacement(team.OriginalSlotClubId, day);
                recruit = new LeagueMember(entry.memberId, team.Id, draft, contract, 0,
                    draft.Growth.Personality, draft.Growth.TeamClaims, NoRelations);
            }
            else if (entry.youth)
            {
                var source = YouthPool().FirstOrDefault(item => item.Id == entry.memberId && item.Day == since &&
                    IsFreeAgentPoolForClub(item.League, competition, day));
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
            if (entry.source == AiFreeAgentSource.HiddenDaily &&
                (!phased || entry.poolGrade != grade || entry.price != contracts.PlayerValue(recruit.Draft) / 2))
                throw new InvalidDataException("The hidden daily signing does not match a same-grade free agent and price.");

            // Leave legacy public lineup handling intact. Original daily hidden purchases append
            // until the roster exceeds ten and needs UpdateFirstLineup before releasing a reserve.
            bool selectStarters = publicCandidate != null || (entry.source == AiFreeAgentSource.HiddenDaily &&
                GetMatchTeam(entry.clubId).Members.Count >= LegacyOpeningRecruitment.RosterLimit);
            RecordAiRosterChange(entry.clubId, day, entry.replacementId == 0 ? null : entry.replacementId, recruit, selectStarters: selectStarters);
            aiFreeAgentSignings.Add(entry);
            if (entry.source == AiFreeAgentSource.ClosingRegen)
                aiClosingRegenerations++;
            if (publicCandidate != null)
                Recruitment.RemoveAiMarketCandidate(publicCandidate);
        }

        internal SavedAiFreeAgentSigning[] CaptureAiFreeAgentSignings() => aiFreeAgentSignings.ToArray();

        internal void BeginAiFreeAgentSigningReplay(SavedAiFreeAgentSigning[] saved, DateTime checkpoint)
        {
            aiPublicSigningChecksThrough = checkpoint.Date;
            if (saved == null || saved.Length == 0)
                return;
            long previous = OpeningDate.Ticks;
            var seats = new HashSet<int>();
            var claimed = new HashSet<(int MemberId, long AvailableSince)>();
            foreach (var item in saved)
            {
                bool validDetails = item.source switch
                {
                    AiFreeAgentSource.Hidden => item.price == 0 && item.poolGrade == 0,
                    AiFreeAgentSource.HiddenDaily => item.price > 0 && item.poolGrade is >= 1 and <= 4,
                    AiFreeAgentSource.ClosingRegen => item.price == 0 && item.poolGrade is >= 1 and <= 4 && !item.youth,
                    AiFreeAgentSource.PublicClosing or AiFreeAgentSource.PublicDaily =>
                        item.price >= 0 && item.poolGrade is >= 0 and <= 4 && !item.youth,
                    _ => false
                };
                if (item.clubId <= 0 || item.clubId == PlayerTeam.Id || item.memberId <= 0 ||
                    !validDetails ||
                    !claimed.Add((item.memberId, item.freeSinceTicks)) ||
                    (IsDailyAiSource(item.source) ? item.replacementId != 0 :
                        item.replacementId <= 0 || !seats.Add(item.replacementId)) ||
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
