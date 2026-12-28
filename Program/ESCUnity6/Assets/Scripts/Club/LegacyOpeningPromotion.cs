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
            internal readonly IReadOnlyList<LeagueTeam> TeamList;
            internal readonly IReadOnlyList<LegacyRegularSchedule.Fixture> Fixtures;
            internal LegacyOpeningAiMatchResult[] Results;
            internal LeagueTeam[] Ranking;

            internal PromotionLeague(LegacyOpeningConfig config, LeagueTeam[] teams,
                IReadOnlyList<LegacyRegularSchedule.Fixture> fixtures)
            {
                (Config, Teams, Fixtures) = (config, teams, fixtures);
                TeamList = Array.AsReadOnly(teams);
            }
        }

        private PromotionLeague promotionLeague, topLeague;
        private PlayerFixture promotionPlayoffFixture;
        private LegacyOpeningAiMatchResult promotionAiPlayoffResult, topPromotionAiPlayoffResult;
        private Dictionary<int, SeasonExchange> higherOpeningPlayoffs;

        // The opening is S1; this is the first original configured season start after the opening day.
        public DateTime NextSeasonStartDate => new DateTime(OpeningDate.Year, 1, 1)
            .AddDays(config.SeasonStartDays.First(day => day > OpeningDate.DayOfYear) - 1);
        internal string GetDomesticLeagueName(int leagueId) => leagueId == config.LeagueId ? config.LeagueDisplayName :
            leagueId == config.HigherLeagueId ? GetMiddleRoster().Config.LeagueDisplayName : GetTopRoster().Config.LeagueDisplayName;

        public NextSeasonMembership? GetNextSeasonMembership(DateTime day)
        {
            if (StartsInHigherLeague)
                return GetHigherOpeningPlayoffs(day) is { } exchanges
                    ? GetPostseasonMembership(exchanges, StartingLeagueId, NextSeasonStartDate, day) : null;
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
                if (day.Date < playoff.Date.Date || OpeningPromotionWinner(playoff) is not { } winner)
                    return null;
                if (winner == PlayerTeam.Id)
                    return new NextSeasonMembership(config.HigherLeagueId, GetMatchTeam(playoff.Team2Id).ClubId, NextSeasonStartDate);
            }

            return new NextSeasonMembership(config.LeagueId, 0, NextSeasonStartDate);
        }

        public int GetEnrolledLeagueId(DateTime day)
        {
            if (GameType == LegacyOpeningConfig.Game.FPS)
                return GetFpsEnrolledLeagueId(day);
            if (GetCareerSeasonMembership(day) is { } career)
                return career.LeagueId;
            if (day.Date >= Summer2023StartDate && GetSummer2023Membership(day) is { } summer2023)
                return summer2023.LeagueId;
            if (day.Date >= Spring2023StartDate && GetSpring2023Membership(day) is { } spring2023)
                return spring2023.LeagueId;
            if (day.Date >= Summer2022StartDate && GetSummer2022Membership(day) is { } summer2022)
                return summer2022.LeagueId;
            if (day.Date >= Spring2022StartDate && GetSpring2022Membership(day) is { } spring2022)
                return spring2022.LeagueId;
            if (day.Date >= Summer2021StartDate && GetSummer2021Membership(day) is { } summer2021)
                return summer2021.LeagueId;
            if (day.Date >= Spring2021StartDate && GetSpring2021Membership(day) is { } spring2021)
                return spring2021.LeagueId;
            if (day.Date >= Summer2020StartDate && GetSummer2020Membership(day) is { } summer2020)
                return summer2020.LeagueId;
            if (day.Date >= Spring2020StartDate && GetSpring2020Membership(day) is { } spring2020)
                return spring2020.LeagueId;
            if (day.Date >= Summer2019StartDate && GetSummer2019Membership(day) is { } summer2019)
                return summer2019.LeagueId;
            if (day.Date >= Spring2019StartDate && GetSpring2019Membership(day) is { } spring2019)
                return spring2019.LeagueId;
            if (day.Date >= Summer2018StartDate && GetSummer2018Membership(day) is { } summer2018)
                return summer2018.LeagueId;
            if (day.Date >= WinterSeasonStartDate && GetWinterMembership(day) is { } winter)
                return winter.LeagueId;
            return day.Date >= NextSeasonStartDate && GetNextSeasonMembership(day) is { } membership
                ? membership.LeagueId : StartingLeagueId;
        }

        internal PlayerFixture GetPromotionPlayoff()
        {
            if (StartsInHigherLeague)
                return GetClosingResult().HasValue ? GetDomesticPlayerPlayoff(GetHigherOpeningPlayoffs(RegularSeasonEndDate)) : null;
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
            if (StartsInHigherLeague)
                return GetCompletedPromotionExchanges(GetHigherOpeningPlayoffs(day), config.HigherLeagueId, day);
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
                int? winner = OpeningPromotionWinner(GetPromotionPlayoff());
                if (!winner.HasValue)
                    return Array.Empty<PromotionExchange>();
                wonPlayoff = winner == second.Id;
            }
            else
            {
                AdvanceLowerPromotionThrough(day);
                wonPlayoff = promotionAiPlayoffResult.WinnerSide == 1;
            }

            return wonPlayoff
                ? Array.AsReadOnly(new[] { new PromotionExchange(first, direct, false), new PromotionExchange(second, playoff, true) })
                : Array.AsReadOnly(new[] { new PromotionExchange(first, direct, false) });
        }

        private int? OpeningPromotionWinner(PlayerFixture match) =>
            GameType == LegacyOpeningConfig.Game.FPS ? GetFpsMatchResult(match)?.WinnerTeamId :
            matchResults.GetValueOrDefault(match)?.WinnerTeamId;

        public IReadOnlyList<PromotionExchange> GetUpperPromotionExchanges(DateTime day)
        {
            if (StartsInHigherLeague)
                return GetCompletedPromotionExchanges(GetHigherOpeningPlayoffs(day), GetTopRoster().Config.LeagueId, day);
            var result = GetUpperPromotionPlayoffResult(day);
            if (result == null)
                return Array.Empty<PromotionExchange>();

            var middle = GetPromotionLeague();
            var top = GetTopLeague();
            var topLast = top.Ranking[top.Config.DirectRelegationRanks.Single() - 1];
            var middleFirst = middle.Ranking[middle.Config.DirectPromotionRanks.Single() - 1];
            var direct = new PromotionExchange(middleFirst, topLast, false);
            if (result.WinnerSide != 1)
                return Array.AsReadOnly(new[] { direct });

            var middleSecond = ResolveFixtureClub(result.Fixture.ScheduledClub2Id);
            var topPlayoff = ResolveFixtureClub(result.Fixture.ScheduledClub1Id);
            return Array.AsReadOnly(new[] { direct, new PromotionExchange(middleSecond, topPlayoff, true) });
        }

        internal void AdvancePromotionThrough(DateTime day)
        {
            if (StartsInHigherLeague)
            {
                AdvanceDomesticPlayoffs(GetHigherOpeningPlayoffs(day), day);
                return;
            }
            AdvanceLowerPromotionThrough(day);
            GetUpperPromotionPlayoffResult(day);
        }

        private Dictionary<int, SeasonExchange> GetHigherOpeningPlayoffs(DateTime day)
        {
            var close = RegularSeasonEndDate;
            if (day.Date < close)
                return null;
            if (higherOpeningPlayoffs != null)
                return higherOpeningPlayoffs;

            if (GameType == LegacyOpeningConfig.Game.FPS)
                AdvanceFpsOpeningAiMatchesThrough(close);
            else
                AdvanceMobaOpeningAiMatchesThrough(close);
            return higherOpeningPlayoffs = BuildDomesticPlayoffs(GetDomesticFixturesOn, close);
        }

        internal LegacyOpeningAiMatchResult.Saved[] CaptureHigherOpeningPlayoffs(DateTime day) =>
            CaptureDomesticPlayoffs(higherOpeningPlayoffs, day);

        internal void RestoreHigherOpeningPlayoffs(LegacyOpeningAiMatchResult.Saved[] saved, DateTime day) =>
            RestoreDomesticPlayoffs(StartsInHigherLeague ? GetHigherOpeningPlayoffs(day) : null, saved, day);

        internal LegacyOpeningAiMatchResult GetUpperPromotionPlayoffResult(DateTime day)
        {
            if (day.Date < RegularSeasonEndDate)
                return null;
            var top = GetTopLeague();
            if (day.Date < PromotionPlayoffDate(top))
                return null;
            if (topPromotionAiPlayoffResult != null)
                return topPromotionAiPlayoffResult;

            var fixture = GetUpperPromotionFixture(out var topClub, out var middleClub);
            return topPromotionAiPlayoffResult = SimulateAiMatch(fixture, topClub, middleClub);
        }

        private void AdvanceLowerPromotionThrough(DateTime day)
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

        internal LegacyOpeningAiMatchResult.Saved[] CapturePromotionAiPlayoff(DateTime day) => CaptureAiPlayoff(promotionAiPlayoffResult, day);

        internal LegacyOpeningAiMatchResult.Saved[] CaptureTopPromotionAiPlayoff(DateTime day) => CaptureAiPlayoff(topPromotionAiPlayoffResult, day);

        private static LegacyOpeningAiMatchResult.Saved[] CaptureAiPlayoff(LegacyOpeningAiMatchResult result, DateTime day) =>
            result != null && result.Fixture.Date.Date <= day.Date ? new[] { new LegacyOpeningAiMatchResult.Saved(result) } : null;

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
            AdvanceLowerPromotionThrough(day);
        }

        internal void RestoreTopPromotionAiPlayoff(LegacyOpeningAiMatchResult.Saved[] saved, DateTime day)
        {
            if (saved is { Length: > 0 })
            {
                if (saved.Length != 1 || day.Date < RegularSeasonEndDate)
                    throw new InvalidDataException("The saved top-division playoff has no eligible matchup.");
                var fixture = GetUpperPromotionFixture(out _, out _);
                if (day.Date < fixture.Date.Date)
                    throw new InvalidDataException("The saved top-division playoff precedes its scheduled date.");
                topPromotionAiPlayoffResult = saved[0].Restore(fixture);
            }
            GetUpperPromotionPlayoffResult(day);
        }

        private LegacyRegularSchedule.Fixture GetUpperPromotionFixture(out LeagueTeam topClub, out LeagueTeam middleClub)
        {
            var top = GetTopLeague();
            var middle = GetPromotionLeague();
            int topIndex = top.Config.RelegationPlayoffRanks.Single() - 1;
            int middleIndex = middle.Config.PromotionPlayoffRanks.Single() - 1;
            topClub = top.Ranking[topIndex];
            middleClub = middle.Ranking[middleIndex];
            return new LegacyRegularSchedule.Fixture(top.Fixtures[^1].SeasonId, top.Fixtures.Count, 0,
                topIndex, middleIndex, topClub.ClubId, middleClub.ClubId,
                top.Config.RelegationMatchType, PromotionPlayoffDate(top));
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
            slots.FirstOrDefault(team => team.Id == teamId) ??
            promotionLeague?.Teams.FirstOrDefault(team => team.Id == teamId) ??
            topLeague?.Teams.FirstOrDefault(team => team.Id == teamId) ??
            FindWorldRoster(teamId)?.Teams.FirstOrDefault(team => team.Id == teamId) ??
            GetOpeningCupOpponent(teamId) ??
            GetWorldCupOpponent(teamId) ??
            throw new InvalidOperationException($"The club cannot resolve opening team {teamId}.");

        internal LegacyOpeningAiMatchResult.Saved[] CapturePromotionLeague(DateTime day) => CaptureCompanionLeague(promotionLeague, day);

        internal LegacyOpeningAiMatchResult.Saved[] CaptureTopLeague(DateTime day) => CaptureCompanionLeague(topLeague, day);

        private LegacyOpeningAiMatchResult.Saved[] CaptureCompanionLeague(PromotionLeague companion, DateTime day) =>
            day.Date >= RegularSeasonEndDate && companion?.Results != null
                ? companion.Results.Select(result => new LegacyOpeningAiMatchResult.Saved(result)).ToArray()
                : null;

        internal void RestorePromotionLeague(LegacyOpeningAiMatchResult.Saved[] saved, DateTime day)
        {
            if (saved is { Length: > 0 })
                promotionLeague = RestoreCompanionLeague(LoadPromotionLeague(), saved, day);
        }

        internal void RestoreTopLeague(LegacyOpeningAiMatchResult.Saved[] saved, DateTime day)
        {
            if (saved is { Length: > 0 })
                topLeague = RestoreCompanionLeague(LoadTopLeague(), saved, day);
        }

        private PromotionLeague RestoreCompanionLeague(PromotionLeague companion, LegacyOpeningAiMatchResult.Saved[] saved, DateTime day)
        {
            if (day.Date < RegularSeasonEndDate)
                throw new InvalidDataException("The saved higher-division results precede the regular season close.");
            if (saved.Length != companion.Fixtures.Count)
                throw new InvalidDataException("The saved higher division has an incomplete regular season.");
            companion.Results = saved.OrderBy(result => result.matchId)
                .Select((result, index) => result.Restore(companion.Fixtures[index])).ToArray();
            RankPromotionLeague(companion);
            return companion;
        }

        private RegularSeasonResult? GetClosingResult()
        {
            int played = GameType == LegacyOpeningConfig.Game.FPS ? fpsPlayerResults.Count : matchResults.Count;
            if (played < RegularFixtures.Count / (Teams.Count / 2))
                return null;
            return GetRegularSeasonResult(GetStandings(RegularSeasonEndDate));
        }

        private PromotionLeague GetMiddleRoster() => promotionLeague ??= LoadPromotionLeague();

        private PromotionLeague GetTopRoster() => topLeague ??= LoadTopLeague();

        private PromotionLeague GetPromotionLeague() => CompleteCompanionLeague(GetMiddleRoster());

        private PromotionLeague GetTopLeague() => CompleteCompanionLeague(GetTopRoster());

        private PromotionLeague CompleteCompanionLeague(PromotionLeague companion)
        {
            if (companion.Results != null)
                return companion;
            var byClub = companion.Teams.ToDictionary(team => team.ClubId);
            companion.Results = companion.Fixtures.Select(fixture => SimulateAiMatch(fixture,
                byClub[fixture.ScheduledClub1Id], byClub[fixture.ScheduledClub2Id])).ToArray();
            RankPromotionLeague(companion);
            return companion;
        }

        private PromotionLeague LoadPromotionLeague() => LoadCompanionLeague(config, 100000);

        private PromotionLeague LoadTopLeague() => LoadCompanionLeague(GetMiddleRoster().Config, 110000);

        private PromotionLeague LoadCompanionLeague(LegacyOpeningConfig lower, int memberId)
        {
            var cfg = LegacyOpeningConfig.LoadPromotionLeague(lower);
            if (cfg.LeagueId != lower.HigherLeagueId || cfg.RelegationMatchType != 1 ||
                cfg.DirectRelegationRanks.Count != 1 || cfg.RelegationPlayoffRanks.Count != 1 ||
                cfg.RelegationRoundGaps.Count != 1)
                throw new InvalidDataException("The opening promotion route does not match the original higher division.");

            var roster = new LegacyStarterRoster(cfg, unchecked(gameSeed ^ cfg.LeagueId), unchecked(unitySeed ^ cfg.LeagueId));
            var identities = roster.CreateLeagueClubIdentity();
            var squads = roster.CreateAiRosters();
            var teams = new LeagueTeam[squads.Length];
            for (int i = 0; i < teams.Length; i++)
            {
                var slot = cfg.ClubSlots[i];
                int id = slot.ClubId;
                var members = squads[i].Select(entry => new LeagueMember(memberId++, id, entry.Member, entry.Contract,
                    0, entry.Member.Growth.Personality, entry.Member.Growth.TeamClaims, NoRelations)).ToArray();
                var tactics = CreateMobaTactics(cfg, slot, members.Length);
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
