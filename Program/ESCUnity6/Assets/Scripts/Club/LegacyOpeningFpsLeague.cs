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
        internal int GameNumber { get; set; } = 1;
        public int PlayerRounds { get; }
        public int OpponentRounds { get; }
        public LegacyOpeningFpsReplay Replay { get; }
        internal LegacyOpeningFpsReplay.Saved UnsupportedRecording { get; set; }
        public LegacyOpeningFpsScorecard Statistics { get; }
        public IReadOnlyList<LegacyOpeningMatchDevelopment> Development { get; internal set; } =
            Array.Empty<LegacyOpeningMatchDevelopment>();
        internal bool SeriesMorale { get; set; }
        internal LegacyOpeningMobaResult.MoraleEntry[] MatchMorale { get; set; } = Array.Empty<LegacyOpeningMobaResult.MoraleEntry>();
        public int WinnerTeamId => PlayerRounds > OpponentRounds ? Fixture.Team1Id : Fixture.Team2Id;
        private LegacyOpeningFpsScorecard replayStatistics;
        private bool attemptedReplayStatistics;

        internal LegacyOpeningFpsMatchResult(LegacyOpeningLeague.PlayerFixture fixture, int seed,
            int playerRounds, int opponentRounds, int mapId, LegacyOpeningFpsReplay replay, LegacyOpeningFpsScorecard statistics) =>
            (Fixture, Seed, PlayerRounds, OpponentRounds, MapId, Replay, Statistics) =
                (fixture, seed, playerRounds, opponentRounds, mapId, replay, statistics);

        internal LegacyOpeningLeague.RecordedClub Club(LegacyOpeningLeague league, int side)
        {
            // Browsing a page of matches must not reconstruct every replay.
            var saved = side == 0 ? Statistics?.FirstTeam : Statistics?.SecondTeam;
            if (saved != null)
                return new LegacyOpeningLeague.RecordedClub(saved.TeamId, saved.Name, saved.BadgeFigure);
            var recorded = side == 0 ? Replay?.FirstTeam : Replay?.SecondTeam;
            if (recorded != null)
                return new LegacyOpeningLeague.RecordedClub(recorded.TeamId, recorded.Name, recorded.BadgeFigure);
            return new LegacyOpeningLeague.RecordedClub(league.GetMatchTeam(side == 0 ? Fixture.Team1Id : Fixture.Team2Id));
        }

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

        internal bool HasFpsReserveContract(LeagueMember member, DateTime day) =>
            ContractAt(member, day).EndDate.Date >= day.Date;

        internal bool TryChangeFpsLineupOn(DateTime day, int slot, LeagueMember outgoing, LeagueMember incoming) =>
            incoming != null && (!Reserves.Contains(incoming) || HasFpsReserveContract(incoming, day)) &&
            TryChangeFpsLineup(slot, outgoing, incoming);

        internal bool TryChangeFpsLineup(int slot, LeagueMember outgoing, LeagueMember incoming)
        {
            if (GameType != LegacyOpeningConfig.Game.FPS || Stage != OpeningStage.Confirmed || MobaLineupLocked ||
                slot < 0 || slot >= PlayerTeam.Members.Count || PlayerTeam.Members[slot] != outgoing ||
                incoming == null || incoming == outgoing)
                return false;
            for (int other = 0; other < PlayerTeam.Members.Count; other++)
                if (PlayerTeam.Members[other] == incoming)
                {
                    ExchangeMobaStarters(slot, other);
                    return true;
                }
            return TryStartReserve(incoming, slot);
        }

        // Unity 5 CSTeam reads the second instruction when choosing between saving and a force buy.
        // The other two values remain in the source snapshot. Retail did not use them for purchases.
        internal int FpsForceBuyTendency(int teamId) =>
            teamId == PlayerTeam.Id && OriginalManager is { project: "FPS", instructions: { Length: 3 } instructions }
                ? instructions[1] : new Random(unchecked(gameSeed * 397 ^ teamId * 7919)).Next(0, 5);

        internal LegacyFpsMatchInput CreateFpsMatchInput(PlayerFixture fixture, IReadOnlyList<LeagueMember> first,
            IReadOnlyList<LeagueMember> second, int seed, int mapId, bool? firstOnDefense) =>
            new LegacyFpsMatchInput(seed, first.Select(CreateFpsStarter).ToArray(),
                second.Select(CreateFpsStarter).ToArray(), mapId: mapId,
                tacticRatings: FpsMatchTacticRatings(fixture, mapId),
                firstOnDefense: firstOnDefense ?? true, includesKnifeRound: firstOnDefense.HasValue,
                rules: LegacyFpsMatchSimulation.CurrentRules,
                firstForceBuyTendency: FpsForceBuyTendency(fixture.Team1Id),
                secondForceBuyTendency: FpsForceBuyTendency(fixture.Team2Id));

        internal LegacyFpsStarter CreateFpsStarter(LeagueMember member, int slot)
        {
            var draft = member.Draft;
            // CSPlayerAbilityData applies the position factor after EMTeamMember.GetAblilityFps.
            var morale = LegacyOpeningTeamRelations.ClassifyMorale(TeamRelations.MatchMorale(member));
            float position = MatchesFpsRole(member, slot) ? 1f : FpsOffRoleAbilityFactor;
            var abilities = draft.Abilities.Select((ability, index) =>
                (ability + LegacyOpeningTeamRelations.AbilityMoraleModifier(ability, index, morale)) * position).ToArray();
            return new LegacyFpsStarter(member.Id, draft.PlayerIdentity.Nickname, abilities, draft.GetOverallRating(RatingMagnification),
                FpsResearch.Ak47CriticalBonus(member.Id), FpsResearch.Learned(member.Id).Select(skill => skill.skillId).ToArray());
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

        private DateTime FpsPostseasonClose => StartsInHigherLeague
            ? GetFpsPostseasonClose(StartingLeagueId, RegularSeasonEndDate)
            : PromotionPlayoffDate(GetMiddleRoster()).Date;

        internal void RestoreFpsOpeningPlayoffs(LegacyOpeningAiMatchResult.Saved[] saved, DateTime day)
        {
            if (StartsInHigherLeague || saved is { Length: > 0 })
                RestoreHigherOpeningPlayoffs(saved, day);
            else
                AdvancePromotionThrough(day);
        }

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
                ? summer2017.LeagueId : StartingLeagueId;
        }

        [Serializable]
        internal struct SavedFpsMapDraft
        {
            public long fixtureTicks;
            public int season, match;
            public int[] maps;
            public int[] vetoMoves;
            public int skippedTurns;
        }

        [Serializable]
        internal struct SavedFpsMatch
        {
            public long fixtureTicks;
            public int season, match, first, second, seed, firstRounds, secondRounds, mapId;
            public int gameNumber;
            public int[] mapOrder;
            public LegacyOpeningFpsReplay.Saved replay;
            public LegacyOpeningFpsScorecard.Saved statistics;
            public LegacyOpeningMatchDevelopment[] development;
            public bool seriesMorale, hasMatchMorale;
            public LegacyOpeningMobaResult.MoraleEntry[] matchMorale;

            internal SavedFpsMatch(LegacyOpeningFpsMatchResult result, int[] maps)
            {
                var fixture = result.Fixture;
                (fixtureTicks, season, match, first, second) =
                    (fixture.Date.Ticks, fixture.SeasonId, fixture.MatchId, fixture.Team1Id, fixture.Team2Id);
                (seed, firstRounds, secondRounds) = (result.Seed, result.PlayerRounds, result.OpponentRounds);
                mapId = result.MapId;
                gameNumber = fixture.BestOf > 1 ? result.GameNumber : 0;
                mapOrder = maps;
                replay = result.Replay?.CaptureCheckpoint() ?? result.UnsupportedRecording;
                statistics = result.Statistics?.CaptureCheckpoint();
                development = result.Development.ToArray();
                seriesMorale = result.SeriesMorale;
                hasMatchMorale = result.MatchMorale.Length > 0;
                matchMorale = result.MatchMorale.ToArray();
            }
        }

        private readonly Dictionary<PlayerFixture, LegacyOpeningFpsMatchResult> fpsPlayerResults = new();
        private readonly Dictionary<PlayerFixture, FpsSeries> fpsSeries = new();

        private sealed class FpsSeries
        {
            internal readonly int[] Maps;
            internal readonly List<LegacyOpeningFpsMatchResult> Games = new(3);
            internal int PlayerWins => Games.Count(game => game.PlayerRounds > game.OpponentRounds);
            internal int OpponentWins => Games.Count - PlayerWins;

            internal FpsSeries(int[] maps) => Maps = (int[])maps.Clone();
        }

        internal int FpsMapSeed(PlayerFixture fixture) => unchecked(
            (int)fixture.Date.Ticks ^ fixture.Team1Id * 397 ^ fixture.Team2Id ^ fixture.MatchId ^
            GetFpsGames(fixture).Count * 7919);

        // Before confirmation, preserve bans as well as picks. Only automatic turns advance the RNG.
        internal sealed class FpsVeto
        {
            private readonly System.Random random;
            private readonly List<int> available = LegacyFpsBattlefield.AvailableMaps.Select(map => map.MapId).ToList();
            private readonly List<int> moves = new(5);
            private readonly int firstSide;
            internal int Bans { get; }
            internal int Turns { get; }
            internal int Turn => moves.Count;
            internal int SkippedTurns { get; private set; }
            internal bool Finished => Turn == Turns;
            internal bool PlayerTurn => !Finished && !IsDecider(Turn) && Side(Turn) == 0;
            internal bool IsDecider(int index) => Turns == 5 && index == Turns - 1;
            internal int Side(int index) => (firstSide + index) % 2;
            internal int AssignedTurn(int map) => moves.IndexOf(map);
            internal int[] Picks => moves.Skip(Bans).ToArray();
            internal int[] CaptureMoves() => moves.ToArray();

            internal FpsVeto(int bestOf, int seed)
            {
                if (bestOf is not (1 or 3))
                    throw new InvalidOperationException("The FPS map draft supports BO1 and BO3.");
                Bans = bestOf == 1 ? 3 : 2;
                Turns = Bans + bestOf;
                if (available.Count < Turns)
                    throw new InvalidOperationException("The FPS map draft has too few eligible maps.");
                random = new System.Random(seed);
                firstSide = bestOf == 1 ? random.Next(2) : 0;
            }

            internal bool Choose(int map)
            {
                if (!PlayerTurn || !available.Remove(map))
                    return false;
                moves.Add(map);
                return true;
            }

            internal void AdvanceComputer()
            {
                if (!Finished && !PlayerTurn)
                    Draw();
            }

            internal void SkipRemaining()
            {
                if (Finished)
                    return;
                SkippedTurns = Turns - Turn;
                while (!Finished)
                    Draw();
            }

            private void Draw()
            {
                int index = random.Next(available.Count);
                moves.Add(available[index]);
                available.RemoveAt(index);
            }

            internal bool Restore(int[] saved, int skipped)
            {
                if (saved.Length > Turns || skipped < 0 || skipped > saved.Length ||
                    (skipped != 0 && saved.Length != Turns))
                    return false;
                for (int i = 0; i < saved.Length - skipped; i++)
                {
                    if (PlayerTurn)
                    {
                        if (!Choose(saved[i]))
                            return false;
                    }
                    else
                        AdvanceComputer();
                }
                if (skipped != 0)
                    SkipRemaining();
                return moves.SequenceEqual(saved);
            }
        }

        private readonly Dictionary<PlayerFixture, FpsVeto> fpsVetoes = new();

        internal FpsVeto OpenFpsVeto(PlayerFixture fixture)
        {
            if (!fpsVetoes.TryGetValue(fixture, out var veto))
                fpsVetoes.Add(fixture, veto = new FpsVeto(fixture.BestOf, FpsMapSeed(fixture)));
            return veto;
        }

        internal FpsVeto PendingFpsVeto(PlayerFixture fixture) =>
            fpsVetoes.TryGetValue(fixture, out var veto) && veto.Turn > 0 ? veto : null;

        internal bool TrySetFpsSeriesMaps(PlayerFixture fixture, int[] maps)
        {
            if (GameType != LegacyOpeningConfig.Game.FPS || fixture?.BestOf is not (1 or 3) ||
                fpsPlayerResults.ContainsKey(fixture) || !GetScheduledPlayerFixtures(fixture.Date).Contains(fixture) ||
                maps == null || maps.Length != fixture.BestOf || maps.Any(map => map is < 1 or > 5) ||
                maps.Distinct().Count() != maps.Length ||
                (fpsVetoes.TryGetValue(fixture, out var veto) && (!veto.Finished || !veto.Picks.SequenceEqual(maps))) ||
                !fpsSeries.TryAdd(fixture, new FpsSeries(maps)))
                return false;
            fpsVetoes.Remove(fixture);
            return true;
        }

        internal IReadOnlyList<int> GetFpsSeriesMaps(PlayerFixture fixture) =>
            fpsSeries.TryGetValue(fixture, out var series) ? Array.AsReadOnly(series.Maps) : Array.Empty<int>();

        internal int? NextFpsSeriesMap(PlayerFixture fixture) =>
            fpsSeries.TryGetValue(fixture, out var series) && !fpsPlayerResults.ContainsKey(fixture)
                ? series.Maps[series.Games.Count] : null;

        internal (int Blue, int Red) GetFpsSeriesScore(PlayerFixture fixture)
        {
            if (fpsSeries.TryGetValue(fixture, out var series))
                return (series.PlayerWins, series.OpponentWins);
            if (GetFpsMatchResult(fixture) is { } result)
                return result.WinnerTeamId == fixture.Team1Id ? (1, 0) : (0, 1);
            return (0, 0);
        }

        internal IReadOnlyList<LegacyOpeningFpsMatchResult> GetFpsGames(PlayerFixture fixture)
        {
            if (fpsSeries.TryGetValue(fixture, out var series))
                return series.Games;
            var result = GetFpsMatchResult(fixture);
            return result != null ? new[] { result } : Array.Empty<LegacyOpeningFpsMatchResult>();
        }

        private IEnumerable<LegacyOpeningFpsMatchResult> AllFpsGames() =>
            fpsPlayerResults.Values.Where(result => result.Fixture.BestOf == 1)
                .Concat(fpsSeries.Values.SelectMany(series => series.Games));

        internal SavedFpsMapDraft[] CapturePendingFpsMapDrafts(DateTime day) => fpsSeries
            .Where(entry => entry.Key.Date.Date == day.Date && entry.Value.Games.Count == 0)
            .Select(entry => new SavedFpsMapDraft
            {
                fixtureTicks = entry.Key.Date.Ticks, season = entry.Key.SeasonId, match = entry.Key.MatchId, maps = entry.Value.Maps
            }).Concat(fpsVetoes.Where(entry => entry.Key.Date.Date == day.Date && entry.Value.Turn > 0)
                .Select(entry => new SavedFpsMapDraft
                {
                    fixtureTicks = entry.Key.Date.Ticks, season = entry.Key.SeasonId, match = entry.Key.MatchId,
                    vetoMoves = entry.Value.CaptureMoves(), skippedTurns = entry.Value.SkippedTurns
                })).ToArray();

        internal void RestorePendingFpsMapDrafts(SavedFpsMapDraft[] drafts, DateTime day)
        {
            foreach (var draft in drafts ?? Array.Empty<SavedFpsMapDraft>())
            {
                if (draft.fixtureTicks < DateTime.MinValue.Ticks || draft.fixtureTicks > DateTime.MaxValue.Ticks)
                    throw new InvalidDataException("The saved FPS veto date is invalid.");
                var date = new DateTime(draft.fixtureTicks);
                var fixture = date.Date == day.Date ? FindScheduledPlayerFixture(date, draft.season, draft.match) : null;
                if (fixture == null || fpsVetoes.ContainsKey(fixture))
                    throw new InvalidDataException("The saved FPS veto has no unique fixture.");
                if (draft.vetoMoves is { Length: > 0 })
                {
                    if (draft.maps is { Length: > 0 } || fpsSeries.ContainsKey(fixture) ||
                        fixture != FindUnfinishedPlayerFixture(day.Date, _ => false) || fixture.BestOf is not (1 or 3))
                        throw new InvalidDataException("The saved FPS veto does not match the due fixture.");
                    var veto = new FpsVeto(fixture.BestOf, FpsMapSeed(fixture));
                    if (!veto.Restore(draft.vetoMoves, draft.skippedTurns))
                        throw new InvalidDataException("The saved FPS veto does not match the scheduled turns.");
                    fpsVetoes.Add(fixture, veto);
                }
                else if (draft.skippedTurns != 0 || !TrySetFpsSeriesMaps(fixture, draft.maps))
                    throw new InvalidDataException("The saved FPS map draft is invalid or has no matching fixture.");
            }
        }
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

        internal LegacyOpeningLeagueSponsors.Entry? GetFpsPlayoffBonus(LegacyOpeningFpsMatchResult game, DateTime day)
        {
            var fixture = game.Fixture;
            if (leagueSponsors == null || !fixture.IsPromotionPlayoff || fixture.IsRelegationPlayoff ||
                game != GetFpsMatchResult(fixture) || game.WinnerTeamId != PlayerTeam.Id)
                return null;
            // The upper division owns the fixture, but our regular season owns the receipt.
            int season = GetActiveRegularFixtures(fixture.Date)[0].SeasonId;
            var payment = leagueSponsors.SeasonBonus(season, day);
            return payment?.dayTicks == fixture.Date.Date.Ticks ? payment : null;
        }

        internal (LeagueTeam Club, LeagueMember Member) CurrentFpsParticipant(PlayerFixture fixture, int id, DateTime day)
        {
            var own = AllPlayerMembers.FirstOrDefault(member => member.Id == id);
            if (own != null)
                return (PlayerTeam, own);

            // Transfers to a third club are recorded in its roster timeline. Do not generate
            // extra leagues or substitute today's occupant of the recorded starting slot.
            var opponent = GetMatchTeam(fixture.Team2Id);
            foreach (var club in aiRosterTimelines.Values.Select(history => history.Initial).Prepend(opponent))
            {
                var roster = GetAiRosterOn(club, day);
                var player = roster.Members.FirstOrDefault(member => member.Id == id);
                if (player != null)
                    return (roster, GetAiAgedMember(player, day));
            }
            return default;
        }

        internal (string MediaKey, string DescriptionKey, bool PrefersPlayer) GetFpsMediaPrediction(PlayerFixture fixture) =>
            config.MatchMedia.PredictFps(fixture.Date, GetMatchTeam(fixture.Team1Id), GetMatchTeam(fixture.Team2Id));

        internal (int Player, int Opponent) GetFpsPlayoffRanks(PlayerFixture fixture)
        {
            // These are the two qualifying slots used by GetPromotionPlayoff and BuildDomesticPlayoffs.
            // The opponent is absent from our regular-season table.
            var middle = GetMiddleRoster().Config;
            var lower = fixture.CompetitionId == middle.LeagueId ? config : middle;
            var upper = fixture.CompetitionId == middle.LeagueId ? middle : GetTopRoster().Config;
            int challenger = lower.PromotionPlayoffRanks.Single();
            int defender = upper.RelegationPlayoffRanks.Single();
            return fixture.IsRelegationPlayoff ? (defender, challenger) : (challenger, defender);
        }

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
                !TryStoreFpsMatch(fixture, seed, playerRounds, opponentRounds, mapId, replay, statistics, out var result))
                return false;
            // EMMatch.SimMatch returns before changing morale until the series is decided.
            // Earlier saves already paid morale per map. Finish such a series under its original rule.
            var games = GetFpsGames(fixture);
            result.SeriesMorale = result.GameNumber == 1 || games[0].SeriesMorale;
            if (statistics != null)
                result.Development = Training.RecordGame(result);
            if (result.SeriesMorale)
            {
                if (GetFpsMatchResult(fixture) != null && games.Any(game => game.Statistics != null))
                    result.MatchMorale = TeamRelations.RecordSeriesMorale(fixture, result.WinnerTeamId == PlayerTeam.Id);
            }
            else if (statistics != null)
                TeamRelations.RecordMatchMorale(fixture, result.WinnerTeamId == PlayerTeam.Id,
                    statistics.Players.Where(line => line.Side == 0)
                        .Select(line => (line.MemberId, LegacyOpeningTraining.MatchRating(line.Kills, line.Deaths, line.Assists))));
            FpsTactics.AwardMapExperience(fixture, seed, mapId);
            if (GetFpsMatchResult(fixture) != null)
            {
                MatchMail.RecordResult(fixture);
                if (fixture.IsWorldCup)
                    RecordWorldCupPlayerResult(fixture);
                else if (fixture.IsCup)
                    AdvanceOpeningCupThrough(fixture.Date);
                else if (fixture.IsPromotionPlayoff && !fixture.IsRelegationPlayoff && result.WinnerTeamId == PlayerTeam.Id)
                    leagueSponsors?.RecordPlayoffWin(fixture.Date.Date);
            }
            return true;
        }

        private bool TryStoreFpsMatch(PlayerFixture fixture, int seed, int playerRounds, int opponentRounds, int mapId,
            LegacyOpeningFpsReplay replay, LegacyOpeningFpsScorecard statistics, out LegacyOpeningFpsMatchResult result)
        {
            result = null;
            if (fpsVetoes.ContainsKey(fixture) || fpsPlayerResults.ContainsKey(fixture) || mapId is < 1 or > 5 || !IsFinishedFpsScore(playerRounds, opponentRounds) ||
                (replay != null && !replay.Matches(fixture, seed, mapId)) ||
                (statistics != null && !statistics.Matches(fixture, playerRounds, opponentRounds, replay)))
                return false;
            // Older single-map results have no veto record. A pending pick is binding until settlement.
            if ((fixture.BestOf != 1 || fpsSeries.ContainsKey(fixture)) && NextFpsSeriesMap(fixture) != mapId)
                return false;
            result = new LegacyOpeningFpsMatchResult(fixture, seed, playerRounds, opponentRounds, mapId, replay, statistics);
            if (fixture.BestOf == 1)
                fpsSeries.Remove(fixture); // BO1 history lives exclusively in fpsPlayerResults.
            else
            {
                var series = fpsSeries[fixture];
                result.GameNumber = series.Games.Count + 1;
                series.Games.Add(result);
                if (series.PlayerWins < 2 && series.OpponentWins < 2)
                    return true;
            }
            fpsPlayerResults.Add(fixture, result);
            return true;
        }

        private static bool IsFinishedFpsScore(int first, int second)
        {
            int winner = Math.Max(first, second);
            int loser = Math.Min(first, second);
            if (winner == 16)
                return loser is >= 0 and <= 14;
            return winner >= 19 && (winner - 16) % 3 == 0 && loser >= winner - 4 && loser <= winner - 2;
        }

        internal SavedFpsMatch[] CaptureFpsMatches(DateTime day) => AllFpsGames()
            .Where(result => result.MapId != 0 && result.Fixture.Date.Date <= day.Date).OrderBy(result => result.Fixture.Date)
            .ThenBy(result => result.Fixture.SeasonId).ThenBy(result => result.Fixture.MatchId).ThenBy(result => result.GameNumber)
            .Select(result => new SavedFpsMatch(result,
                result.Fixture.BestOf > 1 && result.GameNumber == 1 ? fpsSeries[result.Fixture].Maps : null)).ToArray();

        internal void RestoreFpsOpeningMatches(SavedFpsMatch[] results, DateTime day)
        {
            AdvanceFpsOpeningAiMatchesThrough(day);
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
                .OrderBy(item => item.fixtureTicks).ThenBy(item => item.season).ThenBy(item => item.match).ThenBy(item => item.gameNumber))
            {
                var fixtureDate = new DateTime(saved.fixtureTicks);
                int cupId = saved.season % 1000000;
                if (LegacyOpeningWorldCup.Supports(LegacyOpeningConfig.Game.FPS, cupId))
                    PrepareWorldCupPlayerResult(fixtureDate, saved.season);
                else if (config.OpeningCups.ContainsKey(cupId))
                    PrepareOpeningCupResult(fixtureDate, saved.season);
                var fixture = FindScheduledPlayerFixture(fixtureDate, saved.season, saved.match);
                int mapId = saved.mapId == 0 ? OriginalFpsTrainMapId : saved.mapId;
                var statistics = saved.statistics?.Restore();
                var development = LegacyOpeningMatchDevelopment.Restore(saved.development,
                    statistics?.Players.Where(player => player.Side == 0).Select(player => player.MemberId));
                if (fixture == null || fixture.Date.Date > day.Date || fixture.Team1Id != saved.first || fixture.Team2Id != saved.second)
                    throw new InvalidDataException("The saved FPS result is invalid or has no matching fixture.");
                var unsupported = saved.replay?.HasUnsupportedRules == true ? saved.replay : null;
                unsupported?.ValidateRoster(fixture, statistics);
                bool differentSeries = fixture.BestOf == 1
                    ? saved.gameNumber != 0 || saved.mapOrder is { Length: > 0 }
                    : saved.gameNumber != GetFpsGames(fixture).Count + 1 ||
                        (saved.gameNumber == 1 ? !TrySetFpsSeriesMaps(fixture, saved.mapOrder) : saved.mapOrder is { Length: > 0 });
                // Restore map results without reissuing mail or progression.
                if (differentSeries ||
                    !TryStoreFpsMatch(fixture, saved.seed, saved.firstRounds, saved.secondRounds, mapId,
                        saved.replay?.Restore(saved.seed, mapId), statistics, out var result))
                    throw new InvalidDataException("The saved FPS result is invalid or has no matching fixture.");
                result.UnsupportedRecording = unsupported;
                result.Development = development;
                result.SeriesMorale = saved.seriesMorale;
                if (result.GameNumber > 1 && result.SeriesMorale != GetFpsGames(fixture)[0].SeriesMorale)
                    throw new InvalidDataException("Inconsistent FPS series morale rule.");
                if (saved.hasMatchMorale || saved.matchMorale is { Length: > 0 })
                {
                    if (!result.SeriesMorale || !saved.hasMatchMorale || GetFpsMatchResult(fixture) != result ||
                        saved.matchMorale is not { Length: > 0 } || saved.matchMorale.Any(row => !row.hasMood))
                        throw new InvalidDataException("Missing or misplaced FPS match morale receipt.");
                    result.MatchMorale = LegacyOpeningTeamRelations.RestoreMatchMorale(this, fixture,
                        result.WinnerTeamId == PlayerTeam.Id, saved.matchMorale);
                }
            }
        }

        private int AdvanceFpsAiMatchesThrough(DateTime day)
        {
            int counted = AdvanceFpsOpeningAiMatchesThrough(day);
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

        private int AdvanceFpsOpeningAiMatchesThrough(DateTime day)
        {
            int counted = AdvanceFpsAiMatchesThrough(RegularFixtures, day);
            if (StartsInHigherLeague)
                foreach (var schedule in GetDomesticRegularSchedules(GetDomesticFixturesOn, OpeningDate))
                    if (!ReferenceEquals(schedule, RegularFixtures))
                        AdvanceFpsAiMatchesThrough(schedule, day);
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
