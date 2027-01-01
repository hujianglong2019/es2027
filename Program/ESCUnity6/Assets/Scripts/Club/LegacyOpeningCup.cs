using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ESportsClub.Simulation;
using Fixture = ESportsClub.Club.LegacyRegularSchedule.Fixture;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        internal static readonly string[] CupRoundNames = { "资格赛", "半决赛", "决赛" };
        private readonly Dictionary<(int Year, int Id), OpeningCup> openingCups = new();

        internal IEnumerable<OpeningCup> OpeningCups => GetOpeningCups(OpeningDate.Year);
        internal OpeningCup GetOpeningCup(int id) => GetOpeningCupEdition(id, OpeningDate.Year);

        internal IEnumerable<OpeningCup> GetOpeningCups(int year) => config.OpeningCups.Values
            .Where(cup => year >= OpeningDate.Year && cup.OccursIn(year))
            .OrderBy(cup => cup.BaseDay).Select(cup => GetOpeningCupEdition(cup.Id, year));

        internal OpeningCup[] CalendarCupEntries(int year) => openingCups.Values
            .Where(cup => cup.Year == year && cup.Entered).OrderBy(cup => cup.FirstDay).ThenBy(cup => cup.Id).ToArray();

        internal IEnumerable<OpeningCup> GetOpeningCupsForBrowser(DateTime day) =>
            openingCups.Values.Where(cup => cup.Year < day.Year && cup.HasDraw).OrderBy(cup => cup.FirstDay).ToArray()
                .Concat(GetOpeningCups(day.Year));

        internal OpeningCup GetOpeningCupEdition(int id, int year)
        {
            if (!openingCups.TryGetValue((year, id), out var cup))
            {
                if (!config.OpeningCups.TryGetValue(id, out var definition) ||
                    year < OpeningDate.Year || !definition.OccursIn(year))
                    throw new InvalidDataException($"Cup {id} is not available in {year}.");
                openingCups.Add((year, id), cup = new OpeningCup(this, definition, year));
            }
            return cup;
        }

        internal OpeningCup.Saved[] CaptureOpeningCups(DateTime day) => openingCups.Values
            .Select(cup => cup.Capture(day)).Where(record => record != null)
            .OrderBy(record => record.registrationTicks).ThenBy(record => record.cupId).ToArray();

        internal void RestoreOpeningCups(OpeningCup.Saved legacy, OpeningCup.Saved[] saved, DateTime day, bool spring) =>
            RestoreOpeningCupRegistrations(legacy, saved, day,
                spring ? OpeningDate : NextSeasonStartDate, spring ? NextSeasonStartDate : day.Date.AddDays(1));

        internal void RestoreOpeningCupRegistrations(OpeningCup.Saved legacy, OpeningCup.Saved[] saved,
            DateTime checkpointDay, DateTime startInclusive, DateTime endExclusive)
        {
            IEnumerable<OpeningCup.Saved> records = saved ?? Array.Empty<OpeningCup.Saved>();
            if (legacy is { registrationTicks: > 0 })
                records = records.Append(legacy);
            foreach (var record in records)
            {
                if (record == null || record.registrationTicks <= 0 || record.registrationTicks > checkpointDay.Date.Ticks)
                    throw new InvalidDataException("Invalid saved cup registration.");
                var entered = new DateTime(record.registrationTicks);
                int year = record.year == 0 ? entered.Year : record.year;
                if (entered != entered.Date || entered < OpeningDate || entered.Year != year ||
                    (record.cupId == 0 && year != OpeningDate.Year))
                    throw new InvalidDataException("Invalid saved cup edition.");
                if (entered < startInclusive.Date || entered >= endExclusive.Date)
                    continue;
                var cup = GetOpeningCupEdition(record.cupId == 0 ? OpeningCup.YouthCupId : record.cupId, year);
                cup.Restore(record, checkpointDay);
            }
        }

        internal void FinishRestoringOpeningCups(DateTime day)
        {
            foreach (var cup in openingCups.Values.Where(cup => cup.HasDraw))
                cup.FinishRestore(day);
            AdvanceOpeningCupThrough(day);
        }

        internal (DateTime Start, DateTime End, LegacyOpeningCupRewards.Catalog.Cup Rewards)
            GetCupPreview(PlayerFixture fixture)
        {
            int year = fixture.SeasonId / 1000000;
            if (fixture.IsWorldCup)
            {
                var world = WorldCups.Definition(fixture.CompetitionId, year);
                config.CupRewards.TryFind(fixture.CompetitionId, 1, out var rewards);
                return (world.FirstMatch, world.KnockoutDates[^1], rewards);
            }
            var cup = GetOpeningCupEdition(fixture.CompetitionId, year);
            return (cup.FirstDay, cup.LastDay, cup.Rewards);
        }

        internal (string Name, string Round) GetCupMatchLabels(PlayerFixture fixture)
        {
            if (fixture.IsWorldCup)
                return (LegacyOpeningCupDefinition.DisplayName(GetWorldCupCompetitionName(fixture)),
                    LegacyOpeningCupDefinition.DisplayRound(GetWorldCupRoundName(fixture)));
            var cup = GetOpeningCupEdition(fixture.CompetitionId, fixture.SeasonId / 1000000);
            return (LegacyOpeningCupDefinition.DisplayName(cup.Name), LegacyOpeningCupDefinition.DisplayRound(cup.RoundName(fixture.CupRound)));
        }

        internal void PrepareOpeningCupResult(DateTime day, int seasonId) =>
            GetOpeningCupEdition(seasonId % 1000000, seasonId / 1000000).AdvanceThrough(day.Date);

        internal IEnumerable<PlayerFixture> GetOpeningCupFixtures(DateTime day) => openingCups.Values
            .Where(cup => cup.Year == day.Year && cup.Entered)
            .SelectMany(cup => cup.GetPlayerFixtures(day)).OrderBy(fixture => fixture.MatchId);

        private LeagueTeam GetOpeningCupOpponent(int teamId) => openingCups.Values
            .Select(cup => cup.GetOpponent(teamId)).FirstOrDefault(team => team != null);

        private void DrawIntercontinentalCups(DateTime day)
        {
            foreach (var definition in config.OpeningCups.Values)
            {
                if (!definition.SpectatorReplacement.HasValue || !definition.OccursIn(day.Year) ||
                    day.DayOfYear != definition.BaseDay)
                    continue;
                var cup = GetOpeningCupEdition(definition.Id, day.Year);
                if (!cup.HasDraw)
                    cup.DrawWithReplacement(day.Date);
            }
        }

        internal void AdvanceOpeningCupThrough(DateTime day)
        {
            foreach (var cup in openingCups.Values.Where(cup => cup.HasDraw && cup.FirstDay <= day.Date))
            {
                cup.AdvanceThrough(day.Date);
                var delivery = cup.LastDay.AddDays(1);
                if (day.Date >= delivery && cup.FinalRank() is int rank)
                    QueueCupRewards(cup.Id, rank, delivery);
            }
        }

        private IEnumerable<LeagueTeam> GetRegisteredCupTeams(string division, DateTime day, bool datedForeignInvitations)
        {
            if (GameType == LegacyOpeningConfig.Game.FPS)
            {
                // An unqualified Asian invitation draws from all four listed FPS tiers.
                if (division == "AS")
                    return WorldLeagueDefinitions().Where(row => row.Tag[..^1] == division)
                        .SelectMany(row => GetRegisteredCupTeams(row.Tag, day, datedForeignInvitations));
                string fpsRegion = division[..^1] switch { "AF" => "AFME", "NA" => "NASA", var region => region };
                int tier = division[^1] - '0';
                string tag = fpsRegion + tier;
                if (tier == 1)
                    return GetWorldAiDivision(tag).Teams;
                if (fpsRegion == config.Division)
                    return GetCupDomesticTeams(tier, day);
                return datedForeignInvitations ? GetForeignCupTeams(tag, fpsRegion, day) : GetWorldAiDivision(tag).Teams;
            }
            if (division is "CN" or "KR")
                return new[] { 4, 3, 2, 1 }.SelectMany(tier => GetRegisteredCupTeams(division + tier, day, datedForeignInvitations));
            int level = division[2] - '0';
            if (level == 1)
                return GetWorldAiDivision(division).Teams;
            if (division.StartsWith(config.Division, StringComparison.Ordinal))
                return GetCupDomesticTeams(level, day);
            if (day.Year == OpeningDate.Year)
                return GetWorldAiDivision(division).Teams;
            return GetForeignCupTeams(division, division[..^1], day);
        }

        private IEnumerable<LeagueTeam> GetForeignCupTeams(string tag, string division, DateTime day)
        {
            var schedule = GetWorldForeignSchedule(tag, day);
            var region = GetWorldAiRegion(division);
            return GetSignedClubIds(schedule).Select(clubId => region.Clubs[clubId]);
        }

        internal sealed partial class OpeningCup
        {
            internal const int YouthCupId = 501;

            internal sealed class Match
            {
                internal readonly Fixture Fixture;
                internal readonly LeagueTeam First, Second;
                internal readonly PlayerFixture Player;
                internal readonly int GroupIndex;
                internal LegacyOpeningAiMatchResult AiResult;
                internal LegacyOriginalManager.Game OriginalGame;

                internal Match(Fixture fixture, LeagueTeam first, LeagueTeam second, LeagueTeam player, int cupId, int groupIndex = -1)
                {
                    (Fixture, First, Second, GroupIndex) = (fixture, first, second, groupIndex);
                    if (first.Id == player.Id || second.Id == player.Id)
                    {
                        int opponent = first.Id == player.Id ? second.Id : first.Id;
                        Player = new PlayerFixture(fixture.Date, player.Id, opponent, fixture.MatchType, cupId,
                            fixture.SeasonId, fixture.MatchId, fixture.RoundIndex);
                    }
                }

                internal LeagueTeam Winner(LegacyOpeningLeague league)
                {
                    if (Player != null)
                    {
                        int? winner = league.GameType == LegacyOpeningConfig.Game.FPS
                            ? league.GetFpsMatchResult(Player)?.WinnerTeamId
                            : league.GetMobaResult(Player) is { } result ? (result.WinnerSide == 0 ? Player.Team1Id : Player.Team2Id) : null;
                        return winner == Player.Team1Id ? league.PlayerTeam :
                            winner == First.Id ? First : winner == Second.Id ? Second : null;
                    }
                    return AiResult == null ? null : AiResult.WinnerSide == 0 ? First : Second;
                }

                internal float RatingFor(LegacyOpeningLeague league, int teamId)
                {
                    static float Rating(int kills, int deaths, int assists) => (kills + assists) / (float)(deaths + 1);
                    if (Player != null)
                    {
                        bool onPlayerTeam = teamId == Player.Team1Id;
                        if (OriginalGame != null)
                            return (onPlayerTeam ? OriginalGame.one : OriginalGame.two)
                                .Sum(row => Rating(row.kills, row.deaths, row.assists));
                        if (league.GameType == LegacyOpeningConfig.Game.FPS)
                            return league.GetFpsGames(Player).Where(game => game.Statistics != null)
                                .SelectMany(game => game.Statistics.Players).Where(row => row.Side == (onPlayerTeam ? 0 : 1))
                                .Sum(row => Rating(row.Kills, row.Deaths, row.Assists));
                        return league.GetMobaGames(Player).Where(game => game.Statistics != null)
                            .SelectMany(game => onPlayerTeam ? game.Statistics.Player : game.Statistics.Opponent)
                            .Sum(row => Rating(row.Kills, row.Deaths, row.Assists));
                    }
                    var aiPlayers = teamId == First.Id ? AiResult.Team1Players : AiResult.Team2Players;
                    return aiPlayers.Sum(row => Rating(row.Kills, row.Deaths, row.Assists));
                }
            }

            [Serializable]
            internal sealed class Saved
            {
                public int cupId;
                public int year;
                public long registrationTicks;
                public bool datedForeignInvitations, spectator;
                public int[] entrants;
                public LegacyOpeningAiMatchResult.Saved[] opponents;
            }

            private readonly LegacyOpeningLeague league;
            private readonly DateTime[] rounds;
            private readonly LegacyOpeningCupDefinition definition;
            private readonly Match[][] bracket;
            private readonly Dictionary<int, LeagueTeam> guests = new();
            private readonly Dictionary<int, LegacyOpeningAiMatchResult.Saved> savedAi = new();
            private DateTime? registration;
            private int[] originalEntrants;
            private bool datedForeignInvitations, spectator;
            private (List<LeagueTeam> Teams, int PlayerSlot) monthlyDraw;

            internal LegacyOpeningCupDefinition Definition => definition;
            internal int Id => definition.Id;
            internal int Year { get; }
            internal int SeasonId => checked(Year * 1000000 + Id);
            internal string Name => definition.Name;
            internal bool IsCityCup => definition.IsCityCup;
            internal DateTime RegistrationOpen { get; }
            internal DateTime FirstDay => rounds[0].Date;
            internal DateTime LastDay => rounds[^1].Date;
            internal bool Entered => HasDraw && !spectator;
            internal bool HasDraw => registration.HasValue;
            internal bool Completed => HasDraw && (bracket.Length == 0 ? groupStage.IsComplete(league) :
                bracket[^1]?[0]?.Winner(league) != null);

            // Keep the draw order even after standings change or a knockout round is reseeded.
            internal int DrawSize => 1 + definition.Invitations.Sum(invitation => invitation.Count);
            internal IEnumerable<(LeagueTeam Team, int Group)> Draw
            {
                get
                {
                    if (!HasDraw)
                        yield break;
                    if (groupStage != null)
                    {
                        foreach (var entry in groupStage.Draw)
                            yield return entry;
                        yield break;
                    }
                    foreach (var match in bracket[0])
                    {
                        yield return (match.First, -1);
                        yield return (match.Second, -1);
                    }
                }
            }

            internal OpeningCup(LegacyOpeningLeague league, LegacyOpeningCupDefinition definition, int year)
            {
                this.league = league;
                this.definition = definition;
                Year = year;
                int kickoffHour = league.GameType == LegacyOpeningConfig.Game.FPS ? 8 : 11;
                var first = new DateTime(year, 1, 1, kickoffHour, 0, 0).AddDays(definition.BaseDay);
                rounds = definition.Days.Select(day => first.AddDays(day)).ToArray();
                bracket = new Match[definition.PlayoffRoundCount][];
                // GetCupsForMonth treats the configured date as a one-based day of year.
                var configuredDay = first.AddDays(-1);
                RegistrationOpen = new DateTime(year, configuredDay.Month, 1);
            }

            internal int RoundCount => rounds.Length;
            internal DateTime RoundDate(int index) => rounds[index];
            internal int SeriesFormat(int index) => definition.Systems[index];
            internal string RoundName(int index)
            {
                if (bracket.Length == 0)
                    return "循环赛";
                int playoffRound = index - definition.PlayoffRoundOffset;
                if (playoffRound < 0)
                    return "小组赛";
                if (bracket.Length == 2)
                    return CupRoundNames[playoffRound + 1];
                return playoffRound == 0 && !definition.ReseedSemifinals ? "四分之一决赛" : CupRoundNames[playoffRound];
            }

            internal LegacyOpeningCupRewards.Catalog.Cup Rewards =>
                league.config.CupRewards.TryFind(Id, 1, out var rewards) ? rewards : null;

            internal OpeningCup Conflict => league.openingCups.Values.FirstOrDefault(other =>
                other != this && other.Entered && FirstDay <= other.LastDay && LastDay >= other.FirstDay);

            internal bool CanRegister(DateTime day) => !Entered && day.Date >= league.OpeningDate &&
                day.Date >= RegistrationOpen && day.Date < FirstDay && Conflict == null;

            internal bool Register(DateTime day)
            {
                bool late = spectator;
                if (!Register(day, null, league.GameType == LegacyOpeningConfig.Game.FPS))
                    return false;
                if (late)
                    league.UpdateLateCupEntry(this, day);
                return true;
            }

            internal bool RegisterOriginal(LegacyOriginalManager.Cup source)
            {
                var groups = HasGroups ? definition.GroupStage.Groups.Select(group => group.Count) : new[] { DrawSize };
                if (source.firstDay != FirstDay.DayOfYear || source.groupSizes == null || source.clubs == null ||
                    !groups.SequenceEqual(source.groupSizes) || source.clubs.Length != DrawSize ||
                    source.clubs.Count(id => id == 0) != 1)
                    return false;
                // A completed original draw includes substitutes and the actual order of teams.
                // Resolve those clubs in this game. Do not rerun today's invitation policy.
                if (HasDraw || !CanRegister(RegistrationOpen) || source.clubs.Distinct().Count() != DrawSize)
                    return false;
                var clubs = league.GetWorldClubTeams().Where(team => team.Id != league.PlayerTeam.Id)
                    .ToDictionary(team => team.ClubId);
                var invited = new List<LeagueTeam>();
                foreach (int club in source.clubs.Where(id => id != 0))
                {
                    if (!clubs.TryGetValue(club, out var team))
                        return false;
                    invited.Add(team);
                }
                InstallDraw(RegistrationOpen, invited, Array.IndexOf(source.clubs, 0), false,
                    league.GameType == LegacyOpeningConfig.Game.FPS);
                if (source.finished)
                    RestoreFinishedCup(source);
                return true;
            }

            internal void DrawWithReplacement(DateTime day)
            {
                if (!Register(day, null, league.GameType == LegacyOpeningConfig.Game.FPS, true))
                    throw new InvalidDataException("Could not fill the open intercontinental slot.");
            }

            // EMGame builds every invitation before EMClub.RandomToJoinCup, in reverse CfgCup order.
            // Keep this roll independent of the established per-edition draws and match simulation.
            internal static void PrepareMonth(LegacyOpeningLeague league, DateTime day)
            {
                if (day.Day != 1 || day.Date < league.OpeningDate)
                    return;
                var cups = league.GetOpeningCups(day.Year).Where(cup => cup.RegistrationOpen == day.Date)
                    .OrderByDescending(cup => cup.Id).ToArray();
                // June and December have only WORLD editions, with their own qualifying draws.
                if (cups.Length == 0 || cups[0].monthlyDraw.Teams != null)
                    return;
                int leagueId = league.GetEnrolledLeagueId(day);
                int level = league.LeagueOptions.Single(row => row.Id == leagueId).Level;
                var domestic = league.GetCupDomesticTeams(level, day).ToArray();
                if (!domestic.Any(team => team.Id == league.PlayerTeam.Id))
                    return;
                var draws = cups.Select(cup => cup.DrawInitialInvitations()).ToArray();
                var random = new LegacyMobaRandom((league.gameSeed ^ (day.Year * 12 + day.Month)) & int.MaxValue);
                foreach (var team in domestic)
                {
                    if (team.Id == league.PlayerTeam.Id || draws.Any(draw => draw.Teams.Any(t => t.ClubId == team.ClubId)) ||
                        (float)random.NextDouble() > .1f)
                        continue;
                    int index = random.Next() % cups.Length;
                    var teams = draws[index].Teams;
                    // EMCup.ReplaceTeam removes the first team and appends to group zero, before player entry.
                    int count = cups[index].HasGroups ? cups[index].definition.GroupStage.Groups[0].Invitations
                        .Sum(invite => invite.Count) : teams.Count;
                    if (count == 0)
                        continue;
                    teams.RemoveAt(0);
                    teams.Insert(count - 1, team);
                }
                for (int i = 0; i < cups.Length; i++)
                    cups[i].monthlyDraw = draws[i];
            }

            internal (List<LeagueTeam> Teams, int PlayerSlot) DrawInitialInvitations() =>
                DrawInvitations(RegistrationOpen, league.GameType == LegacyOpeningConfig.Game.FPS);

            private bool Register(DateTime day, int[] entrantIds, bool useDatedForeignInvitations,
                bool aiOnly = false, bool restoring = false)
            {
                if (aiOnly ? HasDraw || day.Date != FirstDay.AddDays(-1) || !definition.SpectatorReplacement.HasValue
                           : !CanRegister(day) || spectator && day.Date != registration)
                    return false;
                int aiSlots = DrawSize - (aiOnly ? 0 : 1);
                if (entrantIds != null && entrantIds.Length != aiSlots)
                    return false;
                if (spectator)
                {
                    // Late entry takes only the last group's standby slot, including on an older saved draw.
                    var locked = originalEntrants.Take(aiSlots).Select(id => guests[id]).ToList();
                    InstallDraw(day, locked, definition.PlayerSlot, false, datedForeignInvitations);
                    return true;
                }
                if (restoring)
                {
                    // Preserve old pool-valid draws verbatim, including pre-entrants seeded checkpoints.
                    var legacy = DrawInvitations(day, useDatedForeignInvitations, entrantIds, aiOnly);
                    if (legacy.Teams != null)
                    {
                        InstallDraw(day, legacy.Teams, legacy.PlayerSlot, aiOnly, useDatedForeignInvitations);
                        return true;
                    }
                    if (useDatedForeignInvitations != (league.GameType == LegacyOpeningConfig.Game.FPS))
                        return false;
                }
                PrepareMonth(league, RegistrationOpen);
                var draw = DrawInvitations(day, useDatedForeignInvitations, aiOnly: aiOnly, useMonthly: true);
                if (entrantIds != null && !draw.Teams.Select(team => team.Id).SequenceEqual(entrantIds))
                    throw new InvalidDataException("The saved cup entrants do not match the monthly draw.");
                InstallDraw(day, draw.Teams, draw.PlayerSlot, aiOnly, useDatedForeignInvitations);
                return true;
            }

            private (List<LeagueTeam> Teams, int PlayerSlot) DrawInvitations(DateTime day, bool useDatedForeignInvitations,
                int[] entrantIds = null, bool aiOnly = false, bool useMonthly = false)
            {
                int editionSeed = unchecked((Year - league.OpeningDate.Year) * 397);
                var random = new LegacyMobaRandom((league.gameSeed ^ Id ^ editionSeed) & int.MaxValue);
                var invitees = new List<LeagueTeam>();
                int playerSlot = definition.PlayerSlot;
                if (useMonthly && monthlyDraw.Teams != null)
                {
                    invitees.AddRange(monthlyDraw.Teams);
                    playerSlot = monthlyDraw.PlayerSlot;
                    // The standby draw continues the same random sequence after the original invitations.
                    if (aiOnly)
                        for (int i = 0; i < invitees.Count; i++)
                            random.Next();
                }
                else if (definition.FixedReplacements != null)
                {
                    playerSlot = DrawFixedClubs(invitees, DrawSize - 1);
                    if (entrantIds != null && !invitees.Select(team => team.Id).SequenceEqual(entrantIds))
                        return default;
                }
                else
                    foreach (var invitation in definition.Invitations)
                        if (!Invite(invitation))
                            return default;
                if (aiOnly && !Invite(definition.SpectatorReplacement.Value))
                    return default;
                return (invitees, playerSlot);

                bool Invite(LegacyOpeningCupDefinition.Invitation invitation)
                {
                    var pool = league.GetRegisteredCupTeams(invitation.Division, day, useDatedForeignInvitations)
                        .Where(team => team.Id != league.PlayerTeam.Id && invitees.All(invited => invited.Id != team.Id)).ToList();
                    if (pool.Count < invitation.Count)
                        throw new InvalidDataException($"Cup {Id} in {Year} has too few eligible opponents from {invitation.Division}.");
                    for (int draw = 0; draw < invitation.Count; draw++)
                    {
                        int picked = entrantIds == null ? random.Next() % pool.Count :
                            pool.FindIndex(team => team.Id == entrantIds[invitees.Count]);
                        if (picked < 0)
                            return false;
                        invitees.Add(pool[picked]);
                        pool.RemoveAt(picked);
                    }
                    return true;
                }
            }

            private void InstallDraw(DateTime day, List<LeagueTeam> invitees, int playerSlot,
                bool aiOnly, bool useDatedForeignInvitations)
            {
                originalEntrants = invitees.Select(team => team.Id).ToArray();
                guests.Clear();
                spectator = aiOnly;
                foreach (var guest in invitees)
                    guests.Add(guest.Id, guest);
                if (!aiOnly)
                    invitees.Insert(playerSlot, league.PlayerTeam);
                if (HasGroups)
                    groupStage = new GroupStage(this, invitees);
                else
                    bracket[0] = Pair(0, invitees);
                registration = day.Date;
                datedForeignInvitations = useDatedForeignInvitations;
            }

            private int DrawFixedClubs(List<LeagueTeam> invitees, int aiSlots)
            {
                // The club replaced by the player has no SPC entry in this game.
                var clubs = league.GetWorldClubTeams().ToDictionary(team => team.ClubId);
                foreach (var invitation in definition.Invitations)
                    if (clubs.TryGetValue(invitation.ClubId, out var team))
                        invitees.Add(team);
                int playerSlot = invitees.Count;
                foreach (int clubId in definition.FixedReplacements)
                {
                    if (invitees.Count == aiSlots)
                        break;
                    if (clubs.TryGetValue(clubId, out var team) && !invitees.Contains(team))
                        invitees.Add(team);
                }
                if (invitees.Count != aiSlots)
                    throw new InvalidDataException("The fixed cup draw has no eligible club for a vacant slot.");
                return playerSlot;
            }

            private Match[] Pair(int round, IReadOnlyList<LeagueTeam> participants)
            {
                int phaseRound = round + definition.PlayoffRoundOffset;
                var date = rounds[phaseRound];
                int dayMatchOffset = 0;
                for (int previous = round - 1; previous >= 0 && rounds[previous + definition.PlayoffRoundOffset] == date; previous--)
                    dayMatchOffset += bracket[previous].Length;
                var matches = new Match[participants.Count / 2];
                for (int i = 0; i < matches.Length; i++)
                {
                    var first = participants[i * 2];
                    var second = participants[i * 2 + 1];
                    int matchId = date.DayOfYear * 1000 + dayMatchOffset + i + 1;
                    var fixture = new Fixture(SeasonId, matchId, phaseRound, i * 2, i * 2 + 1,
                        first.OriginalSlotClubId, second.OriginalSlotClubId, SeriesFormat(phaseRound), date);
                    matches[i] = new Match(fixture, first, second, league.PlayerTeam, Id);
                }
                return matches;
            }

            internal void AdvanceThrough(DateTime day)
            {
                if (!HasDraw)
                    return;
                if (groupStage != null && (bracket.Length == 0 || bracket[0] == null))
                {
                    foreach (var match in groupStage.Matches)
                        if (match.Fixture.Date.Date <= day.Date)
                            SettleAiMatch(match);
                    if (bracket.Length == 0 || !groupStage.IsComplete(league))
                        return;
                    bracket[0] = Pair(0, groupStage.SeedPlayoffs(this));
                }

                for (int round = 0; round < bracket.Length; round++)
                {
                    if (round > 0 && bracket[round] == null)
                    {
                        var previous = bracket[round - 1];
                        if (previous.Any(match => match.Winner(league) == null))
                            break;
                        // APT-NO-4 sorts the qualifying winners by the original summed player-rating tiebreak.
                        var ordered = round == 1 && definition.ReseedSemifinals
                            ? previous.OrderByDescending(match => match.RatingFor(league, match.Winner(league).Id)) : previous.AsEnumerable();
                        bracket[round] = Pair(round, ordered.Select(match => match.Winner(league)).ToArray());
                    }
                    if (rounds[round + definition.PlayoffRoundOffset].Date > day.Date)
                        break;
                    foreach (var match in bracket[round])
                        SettleAiMatch(match);
                }
            }

            private void SettleAiMatch(Match match)
            {
                if (match.Player == null && match.AiResult == null)
                {
                    bool fps = league.GameType == LegacyOpeningConfig.Game.FPS;
                    match.AiResult = savedAi.Remove(match.Fixture.MatchId, out var saved)
                        ? saved.Restore(match.Fixture, fps) : league.SimulateAiMatchWithRules(match.Fixture,
                            league.GetMatchTeam(match.First.Id), league.GetMatchTeam(match.Second.Id), fps);
                }
            }

            internal IEnumerable<PlayerFixture> GetPlayerFixtures(DateTime day) => Matches
                .Where(match => match.Player != null && match.Fixture.Date.Date == day.Date).Select(match => match.Player);

            internal LeagueTeam GetOpponent(int teamId) => guests.TryGetValue(teamId, out var team) ? team : null;
            internal IEnumerable<Match> Matches => (groupStage?.Matches ?? Enumerable.Empty<Match>())
                .Concat(bracket.Where(round => round != null).SelectMany(round => round));

            internal int? FinalRank()
            {
                if (!Entered)
                    return null;
                if (bracket.Length == 0)
                    return groupStage?.IsComplete(league) == true
                        ? groupStage.Standings(league, 0).FindIndex(row => row.Team.Id == league.PlayerTeam.Id) + 1
                        : null;
                if (bracket[^1]?[0] is not { } final || final.Winner(league) is not { } winner)
                    return null;
                // Retain the rank that already determined the archived prize and sponsor outcome.
                var recorded = league.cupRewards?.RecordedRank(Id, Year) ??
                    league.cupSponsors?.RecordedRank(Id, LastDay.AddDays(1));
                if (recorded.HasValue)
                    return recorded;
                if (final.Player != null)
                    return winner.Id == league.PlayerTeam.Id ? 1 : 2;
                if (groupStage != null && !bracket[0].Any(match => match.Player != null))
                    return groupStage.TeamCount;
                if (bracket.Length == 2)
                    return RankEliminatedClubs(0, 3);
                if (bracket[1].Any(match => match.Player != null))
                    return RankEliminatedClubs(1, 3);
                return RankEliminatedClubs(0, 5);
            }

            private int RankEliminatedClubs(int round, int firstRank) =>
                firstRank + EliminatedByRating(round).IndexOf(league.PlayerTeam.Id);

            internal LeagueTeam[] Podium()
            {
                if (bracket.Length == 0)
                    return GetGroupStandings(0).Take(3).Select(row => row.Team).ToArray();
                var final = bracket[^1][0];
                var champion = final.Winner(league);
                var second = champion.Id == final.First.Id ? final.Second : final.First;
                int third = EliminatedByRating(bracket.Length - 2)[0];
                return new[] { champion, second, Draw.First(row => row.Team.Id == third).Team };
            }

            private List<int> EliminatedByRating(int round)
            {
                var eliminated = bracket[round].Select(match =>
                    match.Winner(league).Id == match.First.Id ? match.Second.Id : match.First.Id).ToList();
                // Original EMCup appends the non-promoted qualifier teams in their starting order.
                if (!definition.ReseedSemifinals || round > 0)
                {
                    var phaseMatches = round > 0 && !definition.ReseedSemifinals
                        ? bracket.Take(round + 1).SelectMany(matches => matches).ToArray()
                        : bracket[round];
                    float PhaseRating(int teamId) => phaseMatches
                        .Where(match => match.First.Id == teamId || match.Second.Id == teamId)
                        .Average(match => match.RatingFor(league, teamId));
                    eliminated = eliminated.OrderByDescending(PhaseRating).ToList();
                }
                return eliminated;
            }

            internal Saved Capture(DateTime day) => registration is { } entered && entered <= day.Date ? new Saved
            {
                cupId = Id,
                year = Year,
                registrationTicks = entered.Ticks,
                datedForeignInvitations = this.datedForeignInvitations,
                spectator = this.spectator,
                entrants = originalEntrants,
                opponents = originalResults ? Array.Empty<LegacyOpeningAiMatchResult.Saved>() :
                    Matches.Where(match => match.Fixture.Date.Date <= day.Date && match.AiResult != null)
                    .Select(match => new LegacyOpeningAiMatchResult.Saved(match.AiResult)).ToArray()
            } : null;

            internal void Restore(Saved saved, DateTime day)
            {
                var entered = new DateTime(saved.registrationTicks);
                var original = league.OriginalManager is { } source && Year == new DateTime(source.day).Year
                    ? source.cups?.SingleOrDefault(cup => cup.id == Id && cup.clubs is { Length: > 0 }) : null;
                if (HasDraw || entered > day.Date || entered != entered.Date)
                    throw new InvalidDataException("Invalid opening cup date.");
                if (original != null)
                {
                    if (entered != RegistrationOpen || saved.spectator || !RegisterOriginal(original) ||
                        saved.entrants == null || !originalEntrants.SequenceEqual(saved.entrants))
                        throw new InvalidDataException("Saved cup participants differ from the original draw.");
                }
                else if (!Register(entered, saved.entrants is { Length: > 0 } ? saved.entrants : null,
                    saved.datedForeignInvitations, saved.spectator, restoring: true))
                    throw new InvalidDataException("Invalid opening cup registration.");
                foreach (var record in saved.opponents ?? Array.Empty<LegacyOpeningAiMatchResult.Saved>())
                    if (record.seasonId != SeasonId || record.fixtureTicks < entered.Ticks ||
                        record.fixtureTicks >= day.Date.AddDays(1).Ticks || !savedAi.TryAdd(record.matchId, record))
                        throw new InvalidDataException("Invalid or duplicated AI cup result.");
            }

            internal void FinishRestore(DateTime day)
            {
                AdvanceThrough(day);
                if (savedAi.Count != 0)
                    throw new InvalidDataException("Saved cup results do not match the opening cup bracket.");
            }
        }
    }
}
