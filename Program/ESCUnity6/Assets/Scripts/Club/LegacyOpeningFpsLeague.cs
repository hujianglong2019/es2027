using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ESportsClub.Simulation;
using UnityRandom = UnityEngine.Random;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningFpsMatchResult
    {
        public LegacyOpeningLeague.PlayerFixture Fixture { get; }
        public int Seed { get; }
        public int MapId { get; }
        public int PlayerRounds { get; }
        public int OpponentRounds { get; }
        public LegacyOpeningFpsReplay Replay { get; }
        public LegacyOpeningFpsScorecard Statistics { get; }
        public IReadOnlyList<LegacyOpeningMatchDevelopment> Development { get; internal set; } =
            Array.Empty<LegacyOpeningMatchDevelopment>();
        public int WinnerTeamId => PlayerRounds > OpponentRounds ? Fixture.Team1Id : Fixture.Team2Id;
        private LegacyOpeningFpsScorecard replayStatistics;
        private bool attemptedReplayStatistics;

        internal LegacyOpeningFpsMatchResult(LegacyOpeningLeague.PlayerFixture fixture, int seed,
            int playerRounds, int opponentRounds, int mapId, LegacyOpeningFpsReplay replay, LegacyOpeningFpsScorecard statistics) =>
            (Fixture, Seed, PlayerRounds, OpponentRounds, MapId, Replay, Statistics) =
                (fixture, seed, playerRounds, opponentRounds, mapId, replay, statistics);

        internal LegacyOpeningFpsScorecard DisplayStatistics()
        {
            if (Statistics != null || Replay == null)
                return Statistics;
            if (!attemptedReplayStatistics)
            {
                attemptedReplayStatistics = true;
                try
                {
                    replayStatistics = LegacyOpeningFpsScorecard.CaptureReplay(Replay, PlayerRounds, OpponentRounds);
                }
                catch (InvalidDataException exception)
                {
                    UnityEngine.Debug.LogWarning($"The FPS recording could not supply player statistics: {exception.Message}");
                }
            }
            return replayStatistics;
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        internal const int OriginalFpsTrainMapId = 4;
        private const float FpsOffRoleAbilityFactor = 0.9f;

        internal static bool MatchesFpsRole(LeagueMember member, int slot) =>
            member.Draft.Positions.Contains(LegacyStarterRoster.FpsSlots[slot]);

        internal static LegacyFpsStarter CreateFpsStarter(LeagueMember member, int slot)
        {
            var draft = member.Draft;
            var abilities = MatchesFpsRole(member, slot) ? draft.Abilities :
                draft.Abilities.Select(ability => ability * FpsOffRoleAbilityFactor).ToArray();
            return new LegacyFpsStarter(member.Id, draft.PlayerIdentity.Nickname, abilities);
        }

        private sealed class FpsSeasonPhase
        {
            internal readonly DateTime Start, NextStart;
            internal readonly Func<DateTime, NextSeasonMembership?> NextMembership;
            internal readonly Func<DateTime, Dictionary<int, SeasonExchange>> Playoffs;

            internal FpsSeasonPhase(DateTime start, DateTime nextStart, Func<DateTime, NextSeasonMembership?> nextMembership,
                Func<DateTime, Dictionary<int, SeasonExchange>> playoffs) =>
                (Start, NextStart, NextMembership, Playoffs) = (start, nextStart, nextMembership, playoffs);
        }

        private FpsSeasonPhase[] fpsSeasonPhases;
        private int nextFpsSeasonToAdvance;
        private FpsSeasonPhase[] FpsSeasonPhases => fpsSeasonPhases ??= new FpsSeasonPhase[]
        {
            new(NextSeasonStartDate, WinterSeasonStartDate, GetWinterMembership,
                day => GetWinterPlayoffDate(day).HasValue ? winterExchanges : null),
            new(WinterSeasonStartDate, Summer2018StartDate, GetSummer2018Membership,
                day => GetSpring2018PlayoffDate(day).HasValue ? spring2018Exchanges : null),
            new(Summer2018StartDate, Spring2019StartDate, GetSpring2019Membership,
                day => GetSummer2018PlayoffDate(day).HasValue ? summer2018Exchanges : null),
            new(Spring2019StartDate, Summer2019StartDate, GetSummer2019Membership, GetSpring2019Exchanges),
            new(Summer2019StartDate, Spring2020StartDate, GetSpring2020Membership, GetSummer2019Exchanges),
            new(Spring2020StartDate, Summer2020StartDate, GetSummer2020Membership, GetSpring2020Exchanges),
            new(Summer2020StartDate, Spring2021StartDate, GetSpring2021Membership, GetSummer2020Exchanges),
            new(Spring2021StartDate, Summer2021StartDate, GetSummer2021Membership, GetSpring2021Exchanges),
            new(Summer2021StartDate, Spring2022StartDate, GetSpring2022Membership, GetSummer2021Exchanges),
            new(Spring2022StartDate, Summer2022StartDate, GetSummer2022Membership, GetSpring2022Exchanges),
            new(Summer2022StartDate, Spring2023StartDate, GetSpring2023Membership, GetSummer2022Exchanges),
            new(Spring2023StartDate, Summer2023StartDate, GetSummer2023Membership, GetSpring2023Exchanges),
            new(Summer2023StartDate, FirstCareerSeasonStartDate, GetFollowingCareerMembership, GetSummer2023Exchanges)
        };

        private DateTime FpsPostseasonClose => PromotionPlayoffDate(GetMiddleRoster()).Date;

        private FpsSeasonPhase GetFpsSeasonPhase(DateTime day) => day < FirstCareerSeasonStartDate
            ? FpsSeasonPhases.LastOrDefault(phase => day.Date >= phase.Start)
            : null;

        internal (NextSeasonMembership? Membership, PlayerFixture Playoff) GetFpsPostseason(DateTime seasonDay, DateTime through)
        {
            if (seasonDay.Date >= FirstCareerSeasonStartDate)
            {
                var career = ResolveCareerSeason(seasonDay);
                if (career == null)
                    return default;
                DateTime end = EndOfFpsSeasonThrough(through, career.NextStart);
                var exchanges = CareerSeasonExchanges(career, end);
                return exchanges == null ? default :
                    (GetPostseasonMembership(exchanges, career.Membership.LeagueId, career.NextStart, end),
                        GetDomesticPlayerPlayoff(exchanges));
            }

            var phase = GetFpsSeasonPhase(seasonDay);
            if (phase == null)
                return (GetNextSeasonMembership(through), GetPromotionPlayoff());
            DateTime phaseEnd = EndOfFpsSeasonThrough(through, phase.NextStart);
            return (phase.NextMembership(phaseEnd), GetDomesticPlayerPlayoff(phase.Playoffs(phaseEnd)));
        }

        private static DateTime EndOfFpsSeasonThrough(DateTime day, DateTime nextStart) =>
            day.Date < nextStart ? day : nextStart.AddDays(-1);

        private DateTime GetFpsPostseasonClose(int leagueId, DateTime day)
        {
            int startDay = config.SeasonStartDays.Last(start => start <= day.DayOfYear);
            var yearStart = new DateTime(day.Year, 1, 1);
            DateTime close = yearStart;
            var middle = GetMiddleRoster().Config;
            var top = GetTopRoster().Config;
            foreach (var (lower, division) in new[] { (config.LeagueId, middle), (middle.LeagueId, top) })
            {
                if (leagueId != division.LeagueId && leagueId != lower)
                    continue;
                DateTime playoff = LegacyRegularSchedule.GetLastRoundDate(division, yearStart.AddDays(startDay - 1))
                    .AddDays(division.RelegationRoundGaps.Single());
                if (playoff > close)
                    close = playoff;
            }
            return close;
        }

        private DateTime GetFpsCalendarEndDate(DateTime day)
        {
            if (day < RegularSeasonEndDate || !GetClosingResult().HasValue)
                return RegularSeasonEndDate;
            DateTime openingReport = FpsPostseasonClose.AddDays(5);
            if (day < openingReport)
                return openingReport;
            if (day < NextSeasonStartDate)
                return NextSeasonStartDate;

            if (day >= FirstCareerSeasonStartDate)
            {
                if (day > LastCareerCalendarDate)
                    return LastCareerCalendarDate;
                var career = ResolveCareerSeason(day);
                if (career == null)
                    return GetCareerSeasonStart(day);
                return CareerSeasonExchanges(career, day) == null ? career.RegularEnd :
                    GetFpsPostseasonCalendarEnd(career.Membership.LeagueId, day, career.NextStart);
            }

            var phase = GetFpsSeasonPhase(day);
            int leagueId = GetFpsEnrolledLeagueId(day);
            var regular = GetDomesticFixturesOn(leagueId, day);
            if (regular.Count == 0)
                return phase.Start;
            return phase.Playoffs(day) == null ? regular[^1].Date.Date.AddDays(1) :
                GetFpsPostseasonCalendarEnd(leagueId, day, phase.NextStart);
        }

        private DateTime GetFpsPostseasonCalendarEnd(int leagueId, DateTime day, DateTime nextStart)
        {
            DateTime report = GetFpsPostseasonClose(leagueId, day).AddDays(5);
            return day < report ? report : nextStart < LastCareerCalendarDate ? nextStart : LastCareerCalendarDate;
        }

        private int GetFpsEnrolledLeagueId(DateTime day)
        {
            if (day.Date >= FirstCareerSeasonStartDate && GetCareerSeasonMembership(day) is { } career)
                return career.LeagueId;
            for (int i = FpsSeasonPhases.Length - 1; i >= 0; i--)
            {
                var phase = FpsSeasonPhases[i];
                if (day.Date >= phase.NextStart && phase.NextMembership(day) is { } next)
                    return next.LeagueId;
            }
            return day.Date >= NextSeasonStartDate && GetNextSeasonMembership(day) is { } summer2017
                ? summer2017.LeagueId : config.LeagueId;
        }

        [Serializable]
        internal struct SavedFpsMatch
        {
            public long fixtureTicks;
            public int season, match, first, second, seed, firstRounds, secondRounds, mapId;
            public LegacyOpeningFpsReplay.Saved replay;
            public LegacyOpeningFpsScorecard.Saved statistics;
            public LegacyOpeningMatchDevelopment[] development;

            internal SavedFpsMatch(LegacyOpeningFpsMatchResult result)
            {
                var fixture = result.Fixture;
                (fixtureTicks, season, match, first, second) =
                    (fixture.Date.Ticks, fixture.SeasonId, fixture.MatchId, fixture.Team1Id, fixture.Team2Id);
                (seed, firstRounds, secondRounds) = (result.Seed, result.PlayerRounds, result.OpponentRounds);
                mapId = result.MapId;
                replay = result.Replay?.CaptureCheckpoint();
                statistics = result.Statistics?.CaptureCheckpoint();
                development = result.Development.ToArray();
            }
        }

        private readonly Dictionary<PlayerFixture, LegacyOpeningFpsMatchResult> fpsPlayerResults = new();
        private readonly Dictionary<LegacyRegularSchedule.Fixture, int> fpsAiWinners = new();
        private readonly Dictionary<LegacyRegularSchedule.Fixture, (int MemberId, int Kills, int Deaths, int Assists)[]> fpsAiKda = new();

        public (IReadOnlyList<LeagueMember> Player, IReadOnlyList<LeagueMember> Opponent) GetFpsLineups(PlayerFixture fixture)
        {
            RequireStage(OpeningStage.Confirmed);
            if (GameType != LegacyOpeningConfig.Game.FPS || fixture == null ||
                !GetScheduledPlayerFixtures(fixture.Date).Contains(fixture))
                throw new ArgumentException("The fixture does not belong to the current FPS league.", nameof(fixture));
            var opponent = GetAiRosterOn(GetMatchTeam(fixture.Team2Id), fixture.Date);
            return (Array.AsReadOnly(PlayerTeam.Members.Take(5).ToArray()),
                Array.AsReadOnly(opponent.Members.Take(5).ToArray()));
        }

        public LegacyOpeningFpsMatchResult GetFpsMatchResult(PlayerFixture fixture) =>
            fixture != null && fpsPlayerResults.TryGetValue(fixture, out var result) ? result : null;

        internal (string MediaKey, string DescriptionKey, bool PrefersPlayer) GetFpsMediaPrediction(PlayerFixture fixture) =>
            config.MatchMedia.PredictFps(fixture.Date, GetMatchTeam(fixture.Team1Id), GetMatchTeam(fixture.Team2Id));

        internal LegacyOpeningFpsMatchResult[] GetFpsPastMeetings(PlayerFixture fixture) => fpsPlayerResults.Values
            .Where(result => result.Fixture.Date < fixture.Date &&
                result.Fixture.Team1Id == fixture.Team1Id && result.Fixture.Team2Id == fixture.Team2Id)
            .OrderByDescending(result => result.Fixture.Date).ToArray();

        internal int? GetFpsAiWinnerSide(LegacyRegularSchedule.Fixture fixture) =>
            fpsAiWinners.TryGetValue(fixture, out int winner) ?
                (winner == ResolveFixtureClub(fixture.ScheduledClub1Id).Id ? 0 : 1) : null;

        public bool TryRecordFpsMatch(PlayerFixture fixture, int seed, int playerRounds, int opponentRounds,
            int mapId = OriginalFpsTrainMapId, LegacyOpeningFpsReplay replay = null, LegacyOpeningFpsScorecard statistics = null)
        {
            RequireStage(OpeningStage.Confirmed);
            if (GameType != LegacyOpeningConfig.Game.FPS || fixture == null ||
                !GetScheduledPlayerFixtures(fixture.Date).Contains(fixture) ||
                !TryStoreFpsMatch(fixture, seed, playerRounds, opponentRounds, mapId, replay, statistics))
                return false;
            if (statistics != null)
            {
                var result = GetFpsMatchResult(fixture);
                result.Development = Training.RecordGame(result);
                TeamRelations.RecordMatchMorale(fixture, result.WinnerTeamId == PlayerTeam.Id,
                    statistics.Players.Where(line => line.Side == 0)
                        .Select(line => (line.MemberId, LegacyOpeningTraining.MatchRating(line.Kills, line.Deaths, line.Assists))));
            }
            FpsTactics.AwardMapExperience(fixture, seed, mapId);
            MatchMail.RecordResult(fixture);
            return true;
        }

        private bool TryStoreFpsMatch(PlayerFixture fixture, int seed, int playerRounds, int opponentRounds, int mapId,
            LegacyOpeningFpsReplay replay, LegacyOpeningFpsScorecard statistics) =>
            // Original CfgFpsMap assigns IDs 1–5, including Train at 4.
            mapId is >= 1 and <= 5 && IsFinishedFpsScore(playerRounds, opponentRounds) &&
            (replay == null || replay.Matches(fixture, seed, mapId)) &&
            (statistics == null || statistics.Matches(fixture, playerRounds, opponentRounds, replay)) &&
            fpsPlayerResults.TryAdd(fixture, new LegacyOpeningFpsMatchResult(fixture, seed, playerRounds, opponentRounds, mapId, replay, statistics));

        private static bool IsFinishedFpsScore(int first, int second)
        {
            int winner = Math.Max(first, second);
            int loser = Math.Min(first, second);
            if (winner == 16)
                return loser is >= 0 and <= 14;
            return winner >= 19 && (winner - 16) % 3 == 0 && loser >= winner - 4 && loser <= winner - 2;
        }

        internal SavedFpsMatch[] CaptureFpsMatches(DateTime day) => fpsPlayerResults.Values
            .Where(result => result.Fixture.Date.Date <= day.Date).OrderBy(result => result.Fixture.Date)
            .Select(result => new SavedFpsMatch(result)).ToArray();

        internal void RestoreFpsOpeningMatches(SavedFpsMatch[] results, DateTime day)
        {
            AdvanceFpsAiMatchesThrough(RegularFixtures, day);
            RestoreFpsPlayerResults(results, day, OpeningDate, NextSeasonStartDate);
        }

        internal void RestoreFpsSeasonMatches(SavedFpsMatch[] results, DateTime day, DateTime start, DateTime nextStart)
        {
            if (day < start)
                return;
            AdvanceFpsSeasonMatches(start, day);
            RestoreFpsPlayerResults(results, day, start, nextStart);
        }

        private void RestoreFpsPlayerResults(SavedFpsMatch[] results, DateTime day, DateTime start, DateTime nextStart)
        {
            foreach (var saved in (results ?? Array.Empty<SavedFpsMatch>())
                .Where(item => item.fixtureTicks >= start.Ticks && item.fixtureTicks < nextStart.Ticks)
                .OrderBy(item => item.fixtureTicks))
            {
                var fixture = FindScheduledPlayerFixture(new DateTime(saved.fixtureTicks), saved.season, saved.match);
                int mapId = saved.mapId == 0 ? OriginalFpsTrainMapId : saved.mapId;
                var statistics = saved.statistics?.Restore();
                var development = LegacyOpeningMatchDevelopment.Restore(saved.development,
                    statistics?.Players.Where(player => player.Side == 0).Select(player => player.MemberId));
                // Saves predating FPS result mail must not receive a second batch of historical letters.
                if (fixture == null || fixture.Date.Date > day.Date || fixture.Team1Id != saved.first || fixture.Team2Id != saved.second ||
                    !TryStoreFpsMatch(fixture, saved.seed, saved.firstRounds, saved.secondRounds, mapId,
                        saved.replay?.Restore(saved.seed, mapId), statistics))
                    throw new InvalidDataException("The saved FPS result is invalid or has no matching fixture.");
                GetFpsMatchResult(fixture).Development = development;
            }
        }

        private int AdvanceFpsAiMatchesThrough(DateTime day)
        {
            int counted = AdvanceFpsAiMatchesThrough(RegularFixtures, day);
            for (int i = nextFpsSeasonToAdvance; i < FpsSeasonPhases.Length; i++)
            {
                var phase = FpsSeasonPhases[i];
                if (day < phase.Start)
                    break;
                var end = EndOfFpsSeasonThrough(day, phase.NextStart);
                counted += AdvanceFpsSeasonMatches(phase.Start, end);
                var playoffs = phase.Playoffs(end);
                AdvanceDomesticPlayoffs(playoffs, end);
                if (day < phase.NextStart || playoffs == null ||
                    (GetDomesticPlayerPlayoff(playoffs) is { } playerMatch && GetFpsMatchResult(playerMatch) == null))
                    break;
                nextFpsSeasonToAdvance = i + 1;
            }
            if (day >= FirstCareerSeasonStartDate && nextFpsSeasonToAdvance == FpsSeasonPhases.Length)
                counted += AdvanceCareerAiMatchesThrough(day);
            return counted;
        }

        private int AdvanceFpsSeasonMatches(DateTime start, DateTime through)
        {
            int count = 0;
            var active = GetActiveRegularFixtures(start);
            foreach (var schedule in GetDomesticRegularSchedules(GetDomesticFixturesOn, start))
            {
                int advanced = AdvanceFpsAiMatchesThrough(schedule, through);
                if (ReferenceEquals(schedule, active))
                    count += advanced;
            }
            return count;
        }

        private int AdvanceFpsAiMatchesThrough(IReadOnlyList<LegacyRegularSchedule.Fixture> schedule, DateTime day)
        {
            int count = 0;
            foreach (var fixture in schedule)
            {
                if (fixture.Date.Date > day.Date)
                    break;
                if (!IsAiFixture(fixture) || fpsAiWinners.ContainsKey(fixture))
                    continue;

                DateTime rosterDay = fixture.Date.Date.AddDays(-1);
                var first = GetAiRosterOn(ResolveFixtureClub(fixture.ScheduledClub1Id), rosterDay);
                var second = GetAiRosterOn(ResolveFixtureClub(fixture.ScheduledClub2Id), rosterDay);
                var previous = UnityRandom.state;
                int winner;
                try
                {
                    // EMMatch.EndAIMatch rolls the two starting lineups' aggregate abilities to the fourth power.
                    UnityRandom.InitState(unchecked((unitySeed * 397 ^ fixture.SeasonId ^ (fixture.MatchId + 1)) & int.MaxValue));
                    float firstStrength = AiStrength(first, fixture.Date);
                    float secondStrength = AiStrength(second, fixture.Date);
                    winner = UnityRandom.Range(0f, firstStrength + secondStrength) < firstStrength ? first.Id : second.Id;
                }
                finally
                {
                    UnityRandom.state = previous;
                }
                fpsAiWinners.Add(fixture, winner);
                fpsAiKda.Add(fixture, SimulateFpsAiKda(fixture, first.Members, second.Members));
                count++;
            }
            return count;
        }

        private (int MemberId, int Kills, int Deaths, int Assists)[] SimulateFpsAiKda(LegacyRegularSchedule.Fixture fixture,
            IReadOnlyList<LeagueMember> first, IReadOnlyList<LeagueMember> second)
        {
            var random = new LegacyMobaRandom(unchecked((gameSeed * 397 ^ fixture.SeasonId ^ (fixture.MatchId + 1)) & int.MaxValue));
            // EndAIMatch consumes the losing map score and the BO1 victory category before the FPS K/D/A rolls.
            random.Next();
            random.Next();
            var players = new (int, int, int, int)[10];
            (int, int, int, int) Roll(LeagueMember player) =>
                (player.Id, 10 + random.Next() % 30, random.Next() % 30, random.Next() % 20);
            for (int slot = 0; slot < 5; slot++)
            {
                players[slot] = Roll(first[slot]);
                players[5 + slot] = Roll(second[slot]);
            }
            return players;
        }

        internal (int Kills, int Deaths, int Assists)? GetFpsMailSeasonKda(PlayerFixture nextFixture, int memberId, DateTime delivery)
        {
            int kills = 0, deaths = 0, assists = 0, games = 1;
            void Add(int kill, int death, int assist)
            {
                kills += kill;
                deaths += death;
                assists += assist;
                games++;
            }

            foreach (var (fixture, squad) in fpsAiKda)
                if (fixture.SeasonId == nextFixture.SeasonId && fixture.Date.Date <= delivery.Date)
                    foreach (var player in squad)
                        if (player.MemberId == memberId)
                            Add(player.Kills, player.Deaths, player.Assists);

            foreach (var (fixture, result) in fpsPlayerResults)
            {
                if (fixture.RegularFixture is not { } regular || regular.SeasonId != nextFixture.SeasonId ||
                    regular.Date.Date > delivery.Date || (fixture.Team1Id != nextFixture.Team2Id && fixture.Team2Id != nextFixture.Team2Id))
                    continue;
                if (result.Statistics == null)
                {
                    // Earlier score-only checkpoints cannot supply a starter's match statistics.
                    var starters = result.Replay?.Input.Second;
                    if (starters?.Any(player => player.MemberId == memberId) ??
                        GetMatchTeam(nextFixture.Team2Id).Members.Take(5).Any(player => player.Id == memberId))
                        return null;
                    continue;
                }
                foreach (var player in result.Statistics.Players)
                    if (player.MemberId == memberId)
                        Add(player.Kills, player.Deaths, player.Assists);
            }

            // EMSeason.TeamMemberStatsData.totalGame starts from 1 even before the first game is added.
            return (kills / games, deaths / games, assists / games);
        }
    }
}
