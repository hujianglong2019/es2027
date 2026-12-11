using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Fixture = ESportsClub.Club.LegacyRegularSchedule.Fixture;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        private const int FirstAiRetirementReplacementId = 10000000;

        [Serializable]
        internal struct SavedAiRetirement
        {
            public int memberId, teamId, replacementId;
            public long markedTicks, retiredTicks;
        }

        private readonly List<SavedAiRetirement> aiRetirementJournal = new();
        private readonly Dictionary<int, int> aiRetirementByMember = new();
        private readonly List<RetirementNotice> aiRetirementHistory = new();
        private SavedAiRetirement[] aiRetirementReplay = Array.Empty<SavedAiRetirement>();
        private int aiRetirementReplayIndex;
        private DateTime aiRetirementChecksThrough;

        internal IEnumerable<RetirementNotice> RetirementHistory => RetiredPlayers.Concat(aiRetirementHistory);

        internal bool IsAiPendingRetirement(int memberId, DateTime day) =>
            aiRetirementByMember.TryGetValue(memberId, out int index) &&
            aiRetirementJournal[index].markedTicks <= day.Date.Ticks &&
            (aiRetirementJournal[index].retiredTicks == 0 || day.Date.Ticks < aiRetirementJournal[index].retiredTicks);

        private IEnumerable<LegacyOpeningConfig> DomesticRetirementLeagues()
        {
            yield return config;
            yield return GetMiddleRoster().Config;
            yield return GetTopRoster().Config;
        }

        private IEnumerable<(LegacyOpeningConfig Definition, WorldAiDivision World)> AiRetirementLeagues()
        {
            var domestic = DomesticRetirementLeagues().ToArray();
            foreach (var league in domestic)
                yield return (league, null);
            if (GameType == LegacyOpeningConfig.Game.FPS)
                yield break;
            foreach (var entry in WorldLeagueDefinitions())
            {
                if (domestic.Any(league => league.LeagueId == entry.Id))
                    continue;
                var division = GetWorldAiDivision(entry.Tag);
                yield return (division.Config, division);
            }
        }

        private HashSet<int> GetRegisteredAiClubIds(IEnumerable<(LegacyOpeningConfig Definition, WorldAiDivision World)> divisions) =>
            divisions.SelectMany(entry => entry.Definition.ClubSlots
                .Select(slot => ResolveAiRetirementClub(entry.World, slot.ClubId).Id)).ToHashSet();

        private IReadOnlyList<Fixture> GetAiRetirementFixtures(LegacyOpeningConfig division, WorldAiDivision world, DateTime day) =>
            world == null ? GetDomesticFixturesOn(division.LeagueId, day) : GetWorldRetirementSchedule(world, day);

        private LeagueTeam ResolveAiRetirementClub(WorldAiDivision world, int slotId) =>
            world == null ? ResolveFixtureClub(slotId) : ResolveWorldRetirementClub(world, slotId);

        internal void CheckAiRetirementRequests(DateTime day)
        {
            day = day.Date;
            if (Stage != OpeningStage.Confirmed || day <= aiRetirementChecksThrough)
                return;
            aiRetirementChecksThrough = day;
            var listed = GameType == LegacyOpeningConfig.Game.FPS ? new HashSet<int>() :
                ContractMarket.Listings(day).Select(item => item.Player.Id).ToHashSet();
            foreach (var (division, world) in AiRetirementLeagues())
            {
                var schedule = GetAiRetirementFixtures(division, world, day);
                var clubs = GetSignedClubIds(schedule).ToArray();
                if (clubs.Length == 0)
                    continue;
                // EMTransferManager checks one team per competition in its original registration order.
                var team = ResolveAiRetirementClub(world, clubs[(day.DayOfYear + 1) % clubs.Length]);
                if (team.Id == PlayerTeam.Id)
                    continue;
                var roster = GetAiRosterOn(team, day).Members;
                if (roster.Count <= LegacyOpeningMobaTactics.StarterCount)
                    continue;
                int seasonIndex = schedule[0].SeasonId / 1000 % 1000;
                var baseline = new DateTime(day.Year, 1, 1).AddDays(division.SeasonStartDays[seasonIndex] - 1);
                MarkAiRetirementRequests(team.Id, roster, baseline, day, listed, division.Contracts);
            }
        }

        private void MarkAiRetirementRequests(int teamId, IReadOnlyList<LeagueMember> roster,
            DateTime baseline, DateTime day, ISet<int> listed, LegacyOpeningContracts contracts)
        {
            int available = roster.Count(member => !listed.Contains(member.Id) && !IsAiPendingRetirement(member.Id, day));
            foreach (var member in roster.Skip(LegacyOpeningMobaTactics.StarterCount))
            {
                if (available <= LegacyOpeningMobaTactics.StarterCount)
                    break;
                if (listed.Contains(member.Id) || IsAiPendingRetirement(member.Id, day))
                    continue;
                var current = GetAiAgedMember(member, day.AddDays(1));
                float originalAbility = GetAiAgedMember(member, baseline).Draft.GetOverallAbility();
                if (current.Draft.GetOverallAbility() >= originalAbility)
                    continue;
                int age = day.Year - current.Draft.PlayerIdentity.BirthDate.Year;
                long expectation = contracts.PlayerValue(current.Draft) / 84 + 400;
                if (!config.RetirementRules.WantsToRetire(age, expectation, ContractMarket.ResolveAiContract(member, day, contracts).MonthlySalary,
                    RetirementSample(day, member.Id)))
                    continue;

                AddAiRetirement(new SavedAiRetirement { teamId = teamId, memberId = member.Id, markedTicks = day.Ticks });
                available--;
            }
        }

        private void AddAiRetirement(SavedAiRetirement item)
        {
            if (!aiRetirementByMember.TryAdd(item.memberId, aiRetirementJournal.Count))
                throw new InvalidDataException("An AI team member cannot retire twice.");
            aiRetirementJournal.Add(item);
        }

        private bool TryGetAiRetirementSchedule(LegacyOpeningConfig division, WorldAiDivision world, DateTime day,
            out IReadOnlyList<Fixture> schedule)
        {
            var close = day.AddDays(-3);
            schedule = close < OpeningDate ? Array.Empty<Fixture>() : GetAiRetirementFixtures(division, world, close);
            if (schedule.Count == 0 || close <= schedule[^1].Date.Date)
                return false;
            if (world != null)
                return WorldRetirementSeasonClose(world, schedule, close) == close;

            int leagueId = division.LeagueId;
            if (close < NextSeasonStartDate)
            {
                var middle = GetMiddleRoster();
                var top = GetTopRoster();
                DateTime middlePlayoff = PromotionPlayoffDate(middle).Date;
                DateTime topPlayoff = PromotionPlayoffDate(top).Date;
                DateTime firstSeasonClose = leagueId == config.LeagueId ? middlePlayoff :
                    leagueId == top.Config.LeagueId || topPlayoff > middlePlayoff ? topPlayoff : middlePlayoff;
                return close == firstSeasonClose;
            }

            if (GameType == LegacyOpeningConfig.Game.FPS)
                return GetFpsPostseasonClose(leagueId, close) == close;

            var exchanges = GetLeagueMailExchanges(close);
            return exchanges != null && exchanges.Where(pair => pair.Key == leagueId || pair.Value.LowerLeagueId == leagueId)
                .Select(pair => pair.Value.Playoff.Date.Date).DefaultIfEmpty().Max() == close;
        }

        private void SettleAiRetirements(DateTime day)
        {
            if (!aiRetirementJournal.Any(item => item.retiredTicks == 0))
                return;
            foreach (var (division, world) in AiRetirementLeagues())
            {
                if (!TryGetAiRetirementSchedule(division, world, day, out var schedule))
                    continue;
                foreach (int club in GetSignedClubIds(schedule))
                {
                    var team = ResolveAiRetirementClub(world, club);
                    if (team.Id == PlayerTeam.Id)
                        continue;

                    var members = GetAiRosterOn(team, day).Members.Select(member => member.Id).ToList();
                    // Original EMTeam increments the index after removal and appends the new recruit at the back.
                    for (int index = LegacyOpeningMobaTactics.StarterCount; index < members.Count; index++)
                    {
                        int memberId = members[index];
                        if (!IsAiPendingRetirement(memberId, day))
                            continue;
                        int recordIndex = aiRetirementByMember[memberId];
                        var record = aiRetirementJournal[recordIndex];
                        record.retiredTicks = day.Ticks;
                        record.replacementId = checked(FirstAiRetirementReplacementId + aiRetirementHistory.Count);
                        CompleteAiRetirement(record);
                        aiRetirementJournal[recordIndex] = record;
                        members.RemoveAt(index);
                        members.Add(record.replacementId);
                    }
                }
            }
        }

        private void CompleteAiRetirement(SavedAiRetirement record)
        {
            var day = new DateTime(record.retiredTicks);
            var team = GetAiRosterOn(GetMatchTeam(record.teamId), day);
            var member = team.Members.Skip(LegacyOpeningMobaTactics.StarterCount).SingleOrDefault(item => item.Id == record.memberId);
            if (member == null)
                throw new InvalidDataException("The retiring AI reserve is missing from the dated roster.");
            var division = GetTransferSellerConfig(team.Id);
            var regen = new LegacyStarterRoster(division, gameSeed ^ record.replacementId, unitySeed ^ member.Id);
            var (player, contract) = division.StarterRules.HasTemplate(member.Draft.TemplateId)
                ? regen.CreateRetirementReplacement(member.Draft, day)
                : regen.CreateAuctionReplacement(team.OriginalSlotClubId, team.Nation, day);
            var replacement = new LeagueMember(record.replacementId, team.Id, player, contract,
                0, player.Growth.Personality, player.Growth.TeamClaims, NoRelations);
            var snapshot = GetAiAgedMember(member, day);
            int age = day.Year - snapshot.Draft.PlayerIdentity.BirthDate.Year;
            RecordAiRosterChange(team.Id, day, member.Id, replacement);
            aiRetirementHistory.Add(new RetirementNotice(snapshot, day, age, read: true));
        }

        internal SavedAiRetirement[] CaptureAiRetirements() => aiRetirementJournal.ToArray();

        internal void BeginAiRetirementReplay(SavedAiRetirement[] saved, DateTime checkpoint)
        {
            aiRetirementChecksThrough = checkpoint.Date;
            if (saved == null || saved.Length == 0)
                return;

            long previousMark = OpeningDate.Ticks;
            var divisions = AiRetirementLeagues().ToArray();
            var clubs = GetRegisteredAiClubIds(divisions);
            foreach (var record in saved)
            {
                bool pending = record.retiredTicks == 0;
                if (record.memberId <= 0 || record.teamId == PlayerTeam.Id || !clubs.Contains(record.teamId) ||
                    record.markedTicks < previousMark || record.markedTicks > checkpoint.Date.Ticks ||
                    record.markedTicks % TimeSpan.TicksPerDay != 0 ||
                    (pending ? record.replacementId != 0 : record.retiredTicks <= record.markedTicks ||
                    record.retiredTicks > checkpoint.Date.Ticks || record.retiredTicks % TimeSpan.TicksPerDay != 0))
                    throw new InvalidDataException("Invalid AI retirement journal.");
                AddAiRetirement(record);
                previousMark = record.markedTicks;
            }

            aiRetirementReplay = aiRetirementJournal.Where(item => item.retiredTicks != 0)
                .OrderBy(item => item.replacementId).ToArray();
            long previous = OpeningDate.Ticks;
            for (int index = 0; index < aiRetirementReplay.Length; index++)
            {
                var record = aiRetirementReplay[index];
                var day = new DateTime(record.retiredTicks);
                if (record.replacementId != FirstAiRetirementReplacementId + index || record.retiredTicks < previous ||
                    (GameType != LegacyOpeningConfig.Game.FPS && !IsRegisteredAiRetirement(divisions, day, record.teamId)))
                    throw new InvalidDataException("Invalid AI retirement date or replacement in the checkpoint.");
                previous = record.retiredTicks;
            }
        }

        private bool IsRegisteredAiRetirement(IEnumerable<(LegacyOpeningConfig Definition, WorldAiDivision World)> divisions,
            DateTime day, int teamId) => divisions.Any(division =>
            TryGetAiRetirementSchedule(division.Definition, division.World, day, out var schedule) &&
            GetSignedClubIds(schedule).Any(club => ResolveAiRetirementClub(division.World, club).Id == teamId));

        internal void ApplyAiRetirementReplayThrough(DateTime day)
        {
            while (aiRetirementReplayIndex < aiRetirementReplay.Length &&
                aiRetirementReplay[aiRetirementReplayIndex].retiredTicks <= day.Date.Ticks)
            {
                var record = aiRetirementReplay[aiRetirementReplayIndex];
                if (GameType == LegacyOpeningConfig.Game.FPS &&
                    !IsRegisteredAiRetirement(AiRetirementLeagues(), new DateTime(record.retiredTicks), record.teamId))
                    throw new InvalidDataException("Invalid FPS AI retirement date or club in the checkpoint.");
                CompleteAiRetirement(record);
                aiRetirementReplayIndex++;
            }
        }

        internal void FinishAiRetirementReplay(DateTime day)
        {
            ApplyAiRetirementReplayThrough(day);
            foreach (var record in aiRetirementJournal.Where(item => item.retiredTicks == 0))
            {
                var team = GetAiRosterOn(GetMatchTeam(record.teamId), day);
                if (!team.Members.Skip(LegacyOpeningMobaTactics.StarterCount).Any(member => member.Id == record.memberId))
                    throw new InvalidDataException("The pending AI retirement is missing from the dated roster.");
            }
            aiRetirementReplay = Array.Empty<SavedAiRetirement>();
            aiRetirementReplayIndex = 0;
        }
    }
}
