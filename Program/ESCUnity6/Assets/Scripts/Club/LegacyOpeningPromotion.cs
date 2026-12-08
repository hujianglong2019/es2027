using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        public readonly struct NextSeasonMembership
        {
            public readonly int LeagueId, ReplacedClubId;
            public readonly DateTime StartsOn;

            internal NextSeasonMembership(int leagueId, int replacedClubId, DateTime startsOn) =>
                (LeagueId, ReplacedClubId, StartsOn) = (leagueId, replacedClubId, startsOn);
        }

        public readonly struct PromotionExchange
        {
            public readonly int LowerClubId, UpperClubId;
            public readonly bool IsPlayoff;

            internal PromotionExchange(LeagueTeam lower, LeagueTeam upper, bool playoff) =>
                (LowerClubId, UpperClubId, IsPlayoff) = (lower.OriginalSlotClubId, upper.OriginalSlotClubId, playoff);
        }

        private sealed class PromotionLeague
        {
            internal readonly LegacyOpeningConfig Config;
            internal readonly LeagueTeam[] Teams;
            internal readonly IReadOnlyList<LegacyRegularSchedule.Fixture> Fixtures;
            internal LegacyOpeningAiMatchResult[] Results;
            internal LeagueTeam[] Ranking;

            internal PromotionLeague(LegacyOpeningConfig config, LeagueTeam[] teams,
                IReadOnlyList<LegacyRegularSchedule.Fixture> fixtures) => (Config, Teams, Fixtures) = (config, teams, fixtures);
        }

        private PromotionLeague promotionLeague;
        private PlayerFixture promotionPlayoffFixture;
        private LegacyOpeningAiMatchResult promotionAiPlayoffResult;

        // The opening is S1; this is the first original configured season start after the opening day.
        public DateTime NextSeasonStartDate => new DateTime(OpeningDate.Year, 1, 1)
            .AddDays(config.SeasonStartDays.First(day => day > OpeningDate.DayOfYear) - 1);
        internal string PromotionLeagueName => GetPromotionLeague().Config.LeagueNameChinese;
        internal DateTime CalendarEndDate => GetClosingResult().HasValue ? NextSeasonStartDate : RegularSeasonEndDate;

        public NextSeasonMembership? GetNextSeasonMembership(DateTime day)
        {
            if (day.Date < RegularSeasonEndDate || GetClosingResult() is not { } final)
                return null;

            if (final.Qualification == PromotionQualification.Direct)
            {
                var upper = GetPromotionLeague();
                int rank = upper.Config.DirectRelegationRanks.Single();
                return new NextSeasonMembership(upper.Config.LeagueId, upper.Ranking[rank - 1].ClubId, NextSeasonStartDate);
            }

            if (final.Qualification == PromotionQualification.Playoff)
            {
                var playoff = GetPromotionPlayoff();
                if (day.Date < playoff.Date.Date || !matchResults.TryGetValue(playoff, out var played))
                    return null;
                if (played.WinnerTeamId == PlayerTeam.Id)
                    return new NextSeasonMembership(config.HigherLeagueId, GetMatchTeam(playoff.Team2Id).ClubId, NextSeasonStartDate);
            }

            return new NextSeasonMembership(config.LeagueId, 0, NextSeasonStartDate);
        }

        public int GetEnrolledLeagueId(DateTime day) =>
            day.Date >= NextSeasonStartDate && GetNextSeasonMembership(day) is { } membership ? membership.LeagueId : config.LeagueId;

        internal PlayerFixture GetPromotionPlayoff()
        {
            if (promotionPlayoffFixture != null || GetClosingResult()?.Qualification != PromotionQualification.Playoff)
                return promotionPlayoffFixture;

            var upper = GetPromotionLeague();
            var cfg = upper.Config;
            var last = upper.Fixtures[^1];
            var opponent = upper.Ranking[cfg.RelegationPlayoffRanks.Single() - 1];
            var date = PromotionPlayoffDate(upper);
            promotionPlayoffFixture = new PlayerFixture(date, PlayerTeam.Id, opponent.Id, cfg.RelegationMatchType,
                cfg.LeagueId, last.SeasonId, upper.Fixtures.Count);
            return promotionPlayoffFixture;
        }

        public IReadOnlyList<PromotionExchange> GetPromotionExchanges(DateTime day)
        {
            if (day.Date < RegularSeasonEndDate || GetClosingResult() is not { } final)
                return Array.Empty<PromotionExchange>();
            var upper = GetPromotionLeague();
            if (day.Date < PromotionPlayoffDate(upper))
                return Array.Empty<PromotionExchange>();

            var standings = GetStandings(RegularSeasonEndDate);
            var first = GetMatchTeam(standings.Rows[config.DirectPromotionRanks.Single() - 1].TeamId);
            var second = GetMatchTeam(standings.Rows[config.PromotionPlayoffRanks.Single() - 1].TeamId);
            var direct = upper.Ranking[upper.Config.DirectRelegationRanks.Single() - 1];
            var playoff = upper.Ranking[upper.Config.RelegationPlayoffRanks.Single() - 1];
            bool wonPlayoff;
            if (final.Qualification == PromotionQualification.Playoff)
            {
                if (!matchResults.TryGetValue(GetPromotionPlayoff(), out var result))
                    return Array.Empty<PromotionExchange>();
                wonPlayoff = result.WinnerTeamId == second.Id;
            }
            else
            {
                AdvancePromotionThrough(day);
                wonPlayoff = promotionAiPlayoffResult.WinnerSide == 1;
            }

            return wonPlayoff
                ? Array.AsReadOnly(new[] { new PromotionExchange(first, direct, false), new PromotionExchange(second, playoff, true) })
                : Array.AsReadOnly(new[] { new PromotionExchange(first, direct, false) });
        }

        internal void AdvancePromotionThrough(DateTime day)
        {
            if (day.Date < RegularSeasonEndDate || promotionAiPlayoffResult != null || GetClosingResult() is not { } final ||
                final.Qualification == PromotionQualification.Playoff)
                return;
            var upper = GetPromotionLeague();
            if (day.Date < PromotionPlayoffDate(upper))
                return;
            var fixture = GetAiPromotionFixture(upper, out var upperClub, out var lowerClub);
            promotionAiPlayoffResult = SimulateAiMatch(fixture, upperClub, lowerClub);
        }

        internal LegacyOpeningAiMatchResult.Saved[] CapturePromotionAiPlayoff(DateTime day) =>
            promotionAiPlayoffResult is { } result && result.Fixture.Date.Date <= day.Date
                ? new[] { new LegacyOpeningAiMatchResult.Saved(result) }
                : null;

        internal void RestorePromotionAiPlayoff(LegacyOpeningAiMatchResult.Saved[] saved, DateTime day)
        {
            if (saved is { Length: > 0 })
            {
                if (saved.Length != 1 || GetClosingResult() is not { } final || final.Qualification == PromotionQualification.Playoff)
                    throw new InvalidDataException("The saved AI promotion playoff has no eligible matchup.");
                var fixture = GetAiPromotionFixture(GetPromotionLeague(), out _, out _);
                if (day.Date < fixture.Date.Date)
                    throw new InvalidDataException("The saved AI promotion playoff precedes its scheduled date.");
                promotionAiPlayoffResult = saved[0].Restore(fixture);
            }
            AdvancePromotionThrough(day);
        }

        private LegacyRegularSchedule.Fixture GetAiPromotionFixture(PromotionLeague upper, out LeagueTeam first, out LeagueTeam second)
        {
            first = upper.Ranking[upper.Config.RelegationPlayoffRanks.Single() - 1];
            var lower = GetStandings(RegularSeasonEndDate).Rows[config.PromotionPlayoffRanks.Single() - 1];
            second = GetMatchTeam(lower.TeamId);
            return new LegacyRegularSchedule.Fixture(upper.Fixtures[^1].SeasonId, upper.Fixtures.Count, 0,
                upper.Config.RelegationPlayoffRanks.Single() - 1, lower.Rank - 1, first.ClubId, second.ClubId,
                upper.Config.RelegationMatchType, PromotionPlayoffDate(upper));
        }

        // BuildRelegationSchedule uses GetPhaseEndDay(Regular), the final round date, not RegularEndDay.
        private static DateTime PromotionPlayoffDate(PromotionLeague upper) =>
            upper.Fixtures[^1].Date.AddDays(upper.Config.RelegationRoundGaps.Single());

        internal LeagueTeam GetMatchTeam(int teamId) =>
            Teams.FirstOrDefault(team => team.Id == teamId) ??
            promotionLeague?.Teams.FirstOrDefault(team => team.Id == teamId) ??
            openingCup?.GetOpponent(teamId) ??
            throw new InvalidOperationException($"The club cannot resolve opening team {teamId}.");

        internal LegacyOpeningAiMatchResult.Saved[] CapturePromotionLeague(DateTime day) =>
            day.Date >= RegularSeasonEndDate && promotionLeague?.Results != null
                ? promotionLeague.Results.Select(result => new LegacyOpeningAiMatchResult.Saved(result)).ToArray()
                : null;

        internal void RestorePromotionLeague(LegacyOpeningAiMatchResult.Saved[] saved, DateTime day)
        {
            if (saved == null || saved.Length == 0)
                return;
            if (day.Date < RegularSeasonEndDate)
                throw new InvalidDataException("The saved higher-division results precede the regular season close.");
            var upper = LoadPromotionLeague();
            if (saved.Length != upper.Fixtures.Count)
                throw new InvalidDataException("The saved higher division has an incomplete regular season.");
            upper.Results = saved.OrderBy(result => result.matchId)
                .Select((result, index) => result.Restore(upper.Fixtures[index])).ToArray();
            RankPromotionLeague(upper);
            promotionLeague = upper;
        }

        private RegularSeasonResult? GetClosingResult()
        {
            if (matchResults.Count < RegularFixtures.Count / (Teams.Count / 2))
                return null;
            return GetRegularSeasonResult(GetStandings(RegularSeasonEndDate));
        }

        private PromotionLeague GetPromotionLeague()
        {
            if (promotionLeague != null)
                return promotionLeague;
            var upper = LoadPromotionLeague();
            var byClub = upper.Teams.ToDictionary(team => team.ClubId);
            upper.Results = upper.Fixtures.Select(fixture => SimulateAiMatch(fixture,
                byClub[fixture.ScheduledClub1Id], byClub[fixture.ScheduledClub2Id])).ToArray();
            RankPromotionLeague(upper);
            return promotionLeague = upper;
        }

        private PromotionLeague LoadPromotionLeague()
        {
            var cfg = LegacyOpeningConfig.LoadPromotionLeague(config.Level + 1);
            if (cfg.LeagueId != config.HigherLeagueId || cfg.RelegationMatchType != 1 ||
                cfg.DirectRelegationRanks.Count != 1 || cfg.RelegationPlayoffRanks.Count != 1 ||
                cfg.RelegationRoundGaps.Count != 1)
                throw new InvalidDataException("The opening promotion route does not match the original higher division.");

            var roster = new LegacyStarterRoster(cfg, unchecked(gameSeed ^ cfg.LeagueId), unchecked(unitySeed ^ cfg.LeagueId));
            var identities = roster.CreateLeagueClubIdentity();
            var squads = roster.CreateAiRosters();
            int memberId = 100000;
            var teams = new LeagueTeam[squads.Length];
            for (int i = 0; i < teams.Length; i++)
            {
                var slot = cfg.ClubSlots[i];
                int id = slot.ClubId;
                var members = squads[i].Select(entry => new LeagueMember(memberId++, id, entry.Member, entry.Contract,
                    0, entry.Member.Growth.Personality, entry.Member.Growth.TeamClaims, NoRelations)).ToArray();
                var tactics = new LegacyOpeningMobaTactics(cfg.MobaTactics[slot.TeamTemplateId], members.Length,
                    cfg.StarterRules.Development);
                teams[i] = new LeagueTeam(id, id, id, slot.Name, identities[i].Badge, slot.Nation, identities[i].Region,
                    members, tactics);
            }
            return new PromotionLeague(cfg, teams, LegacyRegularSchedule.BuildFirstSeason(cfg, OpeningDate));
        }

        private static void RankPromotionLeague(PromotionLeague upper)
        {
            var points = upper.Teams.ToDictionary(team => team.ClubId, _ => 0);
            foreach (var result in upper.Results)
            {
                int winner = result.WinnerSide == 0 ? result.Fixture.ScheduledClub1Id : result.Fixture.ScheduledClub2Id;
                points[winner] += 3;
            }
            upper.Ranking = upper.Teams.OrderByDescending(team => points[team.ClubId]).ThenByDescending(team => team.Id).ToArray();
        }
    }
}
