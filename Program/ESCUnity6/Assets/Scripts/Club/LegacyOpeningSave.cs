using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using Game = ESportsClub.Club.LegacyOpeningConfig.Game;
using Finance = ESportsClub.Club.LegacyOpeningConfig.Finance;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningSave
    {
        internal enum Operation { Select, Back, Reroll, Coach, Observer, EditPlayers, EditStaff }

        [Serializable]
        internal struct PlayerEdit
        {
            public string nickname, firstName, lastName, nation, portrait;
            internal PlayerEdit(LegacyOpeningLeague.PlayerEdit edit) =>
                (nickname, firstName, lastName, nation, portrait) =
                (edit.Nickname, edit.FirstName, edit.LastName, edit.Nation, edit.CustomFigure);
            internal LegacyOpeningLeague.PlayerEdit Restore() => new(nickname, firstName, lastName, nation, portrait);
        }

        [Serializable]
        internal struct StaffEdit
        {
            public int id;
            public LegacyOpeningStaff.Role role;
            public string name, nation, portrait;
            internal StaffEdit(LegacyOpeningStaff.IdentityEdit edit) =>
                (id, role, name, nation, portrait) = (edit.StaffId, edit.StaffRole, edit.Name, edit.Nation, edit.Portrait);
            internal LegacyOpeningStaff.IdentityEdit Restore() => new(id, role, name, nation, portrait);
        }

        [Serializable]
        internal struct SetupStep
        {
            public Operation operation;
            public PlayerEdit[] players;
            public StaffEdit[] staff;
        }

        [Serializable]
        internal struct PickOrder
        {
            public int[] heroes;
        }

        [Serializable]
        internal sealed class CompletedDraft
        {
            public long fixtureTicks;
            public int opponent, gameNumber, seasonId, matchId;
            public bool hasSimulationSeed;
            public int simulationSeed;
            public int[] playerBans, opponentBans, playerHeroes, opponentHeroes, playerSkills;
        }

        [Serializable]
        internal struct MatchPlayer
        {
            public int memberId, heroId, kills, deaths, assists, lastHits;
            public float gold;
            public string nickname;

            internal MatchPlayer(LegacyOpeningMobaResult.PlayerStatistics player) =>
                (memberId, nickname, heroId, kills, deaths, assists, lastHits, gold) =
                (player.MemberId, player.Nickname, player.HeroId, player.Kills, player.Deaths, player.Assists,
                    player.LastHits, player.Gold);

            internal LegacyOpeningMobaResult.PlayerStatistics Restore() =>
                new(memberId, nickname, heroId, kills, deaths, assists, lastHits, gold);
        }

        [Serializable]
        internal struct MatchResult
        {
            public long fixtureTicks;
            public bool isFriendly, isPromotionPlayoff, isCup;
            public int team1, team2, seasonId, matchId, seed, winnerSide, finishedTick, gameNumber;
            public int playerKills, playerTowers, playerDragons, opponentKills, opponentTowers, opponentDragons;
            public LegacyMobaMatchClock.EndReason reason;
            public MatchPlayer[] playerStats, opponentStats;
            public LegacyOpeningMatchDevelopment[] development;
            public LegacyOpeningMobaReplay replay;

            internal MatchResult(LegacyOpeningMobaResult result)
            {
                var fixture = result.Fixture;
                fixtureTicks = fixture.Date.Ticks;
                isFriendly = fixture.IsFriendly;
                isPromotionPlayoff = fixture.IsPromotionPlayoff;
                isCup = fixture.IsCup;
                team1 = fixture.Team1Id;
                team2 = fixture.Team2Id;
                seasonId = fixture.SeasonId;
                matchId = fixture.MatchId;
                seed = result.Seed;
                winnerSide = result.WinnerSide;
                gameNumber = result.GameNumber;
                finishedTick = result.FinishedTick;
                reason = result.Reason;
                replay = result.Replay;
                (playerKills, playerTowers, playerDragons) = (result.Player.Kills, result.Player.Towers, result.Player.Dragons);
                (opponentKills, opponentTowers, opponentDragons) = (result.Opponent.Kills, result.Opponent.Towers, result.Opponent.Dragons);
                playerStats = result.Statistics?.Player.Select(player => new MatchPlayer(player)).ToArray();
                opponentStats = result.Statistics?.Opponent.Select(player => new MatchPlayer(player)).ToArray();
                development = result.Development.ToArray();
            }

            internal void Restore(LegacyOpeningLeague league, DateTime day)
            {
                var date = new DateTime(fixtureTicks);
                if (isCup && date.Date <= day)
                {
                    int cupId = seasonId % 1000000;
                    if (cupId is LegacyOpeningWorldCup.MidSeason or LegacyOpeningWorldCup.GlobalFinals)
                        league.PrepareWorldCupPlayerResult(date, seasonId);
                    else
                        league.PrepareOpeningCupResult(date, seasonId);
                }
                if (date.Date > day || league.FindScheduledPlayerFixture(date, seasonId, matchId) is not { } fixture ||
                    fixture.IsFriendly != isFriendly || fixture.Team1Id != team1 || fixture.Team2Id != team2 ||
                    fixture.IsPromotionPlayoff != isPromotionPlayoff || fixture.IsCup != isCup ||
                    league.GetDuePlayerFixture(date, _ => false) != fixture)
                    throw new InvalidDataException("The saved result does not match its opening fixture.");

                LegacyOpeningMobaResult.Scorecard statistics = null;
                if (playerStats is { Length: > 0 } || opponentStats is { Length: > 0 })
                {
                    if (playerStats?.Length != LegacyOpeningMobaTactics.StarterCount ||
                        opponentStats?.Length != LegacyOpeningMobaTactics.StarterCount)
                        throw new InvalidDataException("Saved post-match statistics do not contain both starting lineups.");

                    statistics = new LegacyOpeningMobaResult.Scorecard(
                        playerStats.Select(player => player.Restore()), opponentStats.Select(player => player.Restore()));
                }
                var result = new LegacyOpeningMobaResult(fixture, seed, winnerSide, finishedTick, reason,
                    new LegacyOpeningMobaResult.TeamTotals(playerKills, playerTowers, playerDragons),
                    new LegacyOpeningMobaResult.TeamTotals(opponentKills, opponentTowers, opponentDragons), statistics,
                    gameNumber == 0 ? 1 : gameNumber);
                result.Development = LegacyOpeningMatchDevelopment.Restore(development,
                    statistics?.Player.Select(player => player.MemberId));
                if (replay?.CanPlay(finishedTick) == true)
                    result.Replay = replay;
                if (!league.RestoreMobaResult(result))
                    throw new InvalidDataException("The opening fixture has an out-of-order or duplicate game result.");
            }
        }

        [Serializable]
        internal sealed class Checkpoint
        {
            public int version = 1;
            public bool releaseSave;
            public string clubName, manager, badge, nation, region, saveName;
            public int leagueId, gameSeed, unitySeed, days;
            public string game;
            public int financeLevel;
            public bool hasMobaFinanceLevel;
            public LegacyOpeningLeague.SavedFpsMatch[] fpsResults;
            public LegacyOpeningFpsTactics.Saved fpsTactics;
            public LegacyOpeningLeague.OpeningCup.Saved openingCup;
            public LegacyOpeningLeague.OpeningCup.Saved[] openingCups;
            public SetupStep[] setup;
            public Email[] blocked, automatic;
            public bool welcomeRead;
            public LegacyManagerTutorial.Saved managerTutorial;
            public LegacyOpeningMobaTactics.BanPickMode draftMode;
            public int[] lineup, instructions, bans;
            public int mobaDefenceAttitude;
            public bool mobaCustomLanes;
            public int mobaCustomLaneMask;
            public PickOrder[] picks;
            public CompletedDraft draft;
            public bool draftAtHome;
            public MatchResult[] matchResults;
            public LegacyOpeningAiMatchResult.Saved[] aiMatchResults;
            public LegacyOpeningAiMatchResult.Saved[] promotionLeagueResults, promotionAiPlayoff;
            public LegacyOpeningAiMatchResult.Saved[] topLeagueResults, topPromotionAiPlayoff, winterPlayoffs, spring2018Playoffs, summer2018Playoffs;
            public LegacyOpeningAiMatchResult.Saved[] spring2019Playoffs, summer2019Playoffs, spring2020Playoffs, summer2020Playoffs, spring2021Playoffs, summer2021Playoffs;
            public LegacyOpeningAiMatchResult.Saved[] spring2022Playoffs, summer2022Playoffs, spring2023Playoffs, summer2023Playoffs;
            public LegacyOpeningAiMatchResult.Saved[] careerPlayoffs;
            public LegacyOpeningLeague.WorldCupCareer.Saved[] worldCupCareer;
            public int nextCompetitionId;
            public LegacyOpeningConstruction.Order[] construction;
            public LegacyOpeningStaffRecruitment.Saved staffRecruitment;
            public LegacyOpeningScouting.Assignment[] scouting;
            public LegacyOpeningScouting.Seek[] scoutSearches;
            public long readConstructionReportTicks;
            public LegacyOpeningPayroll.Entry[] payroll;
            public LegacyOpeningWinterTransfer.Saved winterTransfer;
            public LegacyOpeningRecruitment.Entry[] recruitment;
            public LegacyOpeningLeague.SavedRetirement[] retiredPlayers;
            public LegacyOpeningLeague.SavedContractDeparture[] contractDepartures;
            public LegacyOpeningLeague.ContractReminder[] contractReminders;
            public LegacyOpeningLeague.SavedOutgoingSale[] outgoingSales;
            public LegacyOpeningLeague.SavedAiRetirement[] aiRetirements;
            public long publicFreeMarketPhaseTicks, aiDismissalPoolTicks;
            public LegacyOpeningLeague.SavedAiFreeAgentSigning[] aiFreeAgentSignings;
            public LegacyOpeningLeague.SavedAiReserveDeal[] aiReserveDeals;
            public LegacyOpeningLeague.SavedRetirementReport[] retirementReports;
            public LegacyOpeningContractMarket.Record[] contractMarket;
            public int earnedCupPoints;
            public LegacyOpeningCupRewards.Saved[] cupRewards;
            public LegacyOpeningCupSponsors.Saved cupSponsors;
            public LegacyOpeningLeagueSponsors.Saved leagueSponsors;
            public LegacyOpeningCupRegistration.Saved[] cupRegistrations;
            public LegacyOpeningTraining.Saved training;
            public LegacyOpeningMemberEvents.Saved memberEvents;
            public LegacyOpeningMatchMail.Notice[] matchMail;
            public LegacyOpeningLeagueResultMail.Saved leagueResultMail;
            public LegacyOpeningAging.Saved aging;
            public LegacyOpeningInjuries.Saved injuries;
            public LegacyOpeningTeamRelations.Saved teamRelations;
            public LegacyOpeningCommunication.Saved communication;
            public LegacyOpeningFinanceLedger.Saved financeLedger;
            public LegacyOpeningMobaResearch.Saved mobaResearch;
            public long aiAgingStartsOnTicks;

            internal (LegacyOpeningLeague League, DateTime Day) Restore()
            {
                if (game == nameof(Game.FPS))
                    return RestoreFps();
                if ((!string.IsNullOrEmpty(game) && game != nameof(Game.MOBA)) ||
                    version != 1 || nation != "CHN" || leagueId != 231 ||
                    (hasMobaFinanceLevel && !Enum.IsDefined(typeof(Finance), financeLevel)) ||
                    setup == null || setup.Length > 100000 || days < 0 ||
                    blocked == null || automatic == null ||
                    lineup == null || lineup.Length > LegacyOpeningMobaTactics.StarterCount ||
                    instructions?.Length != LegacyOpeningMobaTactics.OpeningInstructionCount ||
                    mobaDefenceAttitude is < 0 or > 2 || bans?.Length != 6 || picks?.Length != LegacyOpeningMobaTactics.StarterCount)
                    throw new InvalidDataException("Unsupported or incomplete opening checkpoint.");

                var finance = hasMobaFinanceLevel ? (Finance)financeLevel : Finance.Normal;
                var config = LegacyOpeningConfig.Load(nation, Game.MOBA, 2, finance);
                var league = RestoreClubSetup(config);
                league.SetMobaBanPickMode(draftMode);
                var calendarEnd = league.LastCareerCalendarDate;
                if (days > (calendarEnd - league.OpeningDate).Days)
                    throw new InvalidDataException("The saved opening date is outside the current schedule.");
                var day = league.OpeningDate.AddDays(days);
                league.RestoreAiAging(aiAgingStartsOnTicks, day);
                league.LoadWorldCupCareer(worldCupCareer, day);

                // Each edition chooses entrants from the actual roster for its registration date.
                void RestoreRegionalCups(DateTime start, DateTime end) =>
                    league.RestoreOpeningCupRegistrations(openingCup, openingCups, day, start, end);

                RestoreRegionalCups(league.OpeningDate, league.NextSeasonStartDate);
                int firstSeasonId = league.RegularFixtures[0].SeasonId;
                long secondSeasonStart = league.NextSeasonStartDate.Ticks;
                long spring2018Start = league.WinterSeasonStartDate.Ticks;
                long summer2018Start = league.Summer2018StartDate.Ticks;
                long spring2019Start = league.Spring2019StartDate.Ticks;
                long summer2019Start = league.Summer2019StartDate.Ticks;
                long spring2020Start = league.Spring2020StartDate.Ticks;
                long summer2020Start = league.Summer2020StartDate.Ticks;
                long spring2021Start = league.Spring2021StartDate.Ticks;
                long summer2021Start = league.Summer2021StartDate.Ticks;
                long spring2022Start = league.Spring2022StartDate.Ticks;
                long summer2022Start = league.Summer2022StartDate.Ticks;
                long spring2023Start = league.Spring2023StartDate.Ticks;
                long summer2023Start = league.Summer2023StartDate.Ticks;
                int spring2023SeasonId = league.Spring2023StartDate.Year * 1000000;
                int summer2023SeasonId = spring2023SeasonId + 1000;
                int careerFirstSeasonId = league.FirstCareerSeasonStartDate.Year * 1000000;
                long careerFirstTicks = league.FirstCareerSeasonStartDate.Ticks;
                int spring2022SeasonId = league.Spring2022StartDate.Year * 1000000;
                int summer2022SeasonId = spring2022SeasonId + 1000;
                int spring2021SeasonId = league.Spring2021StartDate.Year * 1000000;
                int summer2021SeasonId = spring2021SeasonId + 1000;
                int spring2020SeasonId = league.Spring2020StartDate.Year * 1000000;
                int summer2020SeasonId = spring2020SeasonId + 1000;
                int spring2019SeasonId = league.Spring2019StartDate.Year * 1000000;
                int summer2019SeasonId = spring2019SeasonId + 1000;
                int spring2018SeasonId = league.WinterSeasonStartDate.Year * 1000000;
                int summer2018SeasonId = spring2018SeasonId + 1000;
                var playerResults = (matchResults ?? Array.Empty<MatchResult>()).OrderBy(result => result.fixtureTicks)
                    .ThenBy(result => result.isCup).ThenBy(result => result.seasonId).ThenBy(result => result.matchId)
                    .ThenBy(result => result.gameNumber).ToArray();
                league.RestoreAiResults(league.RegularFixtures, aiMatchResults?.Where(result => result.seasonId == firstSeasonId), day);
                league.RestorePromotionLeague(promotionLeagueResults, day);
                league.RestoreTopLeague(topLeagueResults, day);
                foreach (var result in playerResults.Where(result => result.fixtureTicks < secondSeasonStart))
                    result.Restore(league, day);
                league.RestorePromotionAiPlayoff(promotionAiPlayoff, day);
                league.RestoreTopPromotionAiPlayoff(topPromotionAiPlayoff, day);
                RestoreRegionalCups(league.NextSeasonStartDate, league.WinterSeasonStartDate);

                // The first season's settled exchanges define the identities of all summer fixtures.
                league.RestoreSummerWorldAiResults(aiMatchResults?.Where(result => result.seasonId != firstSeasonId &&
                    result.seasonId < spring2018SeasonId), day);
                foreach (var result in playerResults.Where(result => result.fixtureTicks >= secondSeasonStart &&
                    result.fixtureTicks < spring2018Start))
                    result.Restore(league, day);
                league.RestoreWinterPlayoffs(winterPlayoffs, day);
                RestoreRegionalCups(league.WinterSeasonStartDate, league.Summer2018StartDate);

                // Both winter exchanges must be restored before building the next year's sign-up slots.
                league.RestoreSpring2018AiResults(aiMatchResults?.Where(result => result.seasonId >= spring2018SeasonId &&
                    result.seasonId < summer2018SeasonId), day);
                foreach (var result in playerResults.Where(result => result.fixtureTicks >= spring2018Start &&
                    result.fixtureTicks < summer2018Start))
                    result.Restore(league, day);
                league.RestoreSpring2018Playoffs(spring2018Playoffs, day);
                RestoreRegionalCups(league.Summer2018StartDate, league.Spring2019StartDate);

                // The November playoff results determine the canonical January sign-up slots.
                league.RestoreSummer2018AiResults(aiMatchResults?.Where(result => result.seasonId >= summer2018SeasonId &&
                    result.seasonId < spring2019SeasonId), day);
                foreach (var result in playerResults.Where(result => result.fixtureTicks >= summer2018Start &&
                    result.fixtureTicks < spring2019Start))
                    result.Restore(league, day);
                league.RestoreSummer2018Playoffs(summer2018Playoffs, day);
                RestoreRegionalCups(league.Spring2019StartDate, league.Summer2019StartDate);

                // Preserve the May playoff and both exchanges before resolving July sign-ups.
                league.RestoreSpring2019AiResults(aiMatchResults?.Where(result => result.seasonId >= spring2019SeasonId &&
                    result.seasonId < summer2019SeasonId), day);
                foreach (var result in playerResults.Where(result => result.fixtureTicks >= spring2019Start &&
                    result.fixtureTicks < summer2019Start))
                    result.Restore(league, day);
                league.RestoreSpring2019Playoffs(spring2019Playoffs, day);
                RestoreRegionalCups(league.Summer2019StartDate, league.Spring2020StartDate);

                league.RestoreSummer2019AiResults(aiMatchResults?.Where(result => result.seasonId >= summer2019SeasonId &&
                    result.seasonId < spring2020SeasonId), day);
                foreach (var result in playerResults.Where(result => result.fixtureTicks >= summer2019Start &&
                    result.fixtureTicks < spring2020Start))
                    result.Restore(league, day);
                league.RestoreSummer2019Playoffs(summer2019Playoffs, day);
                RestoreRegionalCups(league.Spring2020StartDate, league.Summer2020StartDate);

                league.RestoreSpring2020AiResults(aiMatchResults?.Where(result => result.seasonId >= spring2020SeasonId &&
                    result.seasonId < summer2020SeasonId), day);
                foreach (var result in playerResults.Where(result => result.fixtureTicks >= spring2020Start &&
                    result.fixtureTicks < summer2020Start))
                    result.Restore(league, day);
                league.RestoreSpring2020Playoffs(spring2020Playoffs, day);
                RestoreRegionalCups(league.Summer2020StartDate, league.Spring2021StartDate);

                league.RestoreSummer2020AiResults(aiMatchResults?.Where(result => result.seasonId >= summer2020SeasonId &&
                    result.seasonId < spring2021SeasonId), day);
                foreach (var result in playerResults.Where(result => result.fixtureTicks >= summer2020Start &&
                    result.fixtureTicks < spring2021Start))
                    result.Restore(league, day);
                league.RestoreSummer2020Playoffs(summer2020Playoffs, day);
                RestoreRegionalCups(league.Spring2021StartDate, league.Summer2021StartDate);

                league.RestoreSpring2021AiResults(aiMatchResults?.Where(result => result.seasonId >= spring2021SeasonId &&
                    result.seasonId < summer2021SeasonId), day);
                foreach (var result in playerResults.Where(result => result.fixtureTicks >= spring2021Start &&
                    result.fixtureTicks < summer2021Start))
                    result.Restore(league, day);
                league.RestoreSpring2021Playoffs(spring2021Playoffs, day);
                RestoreRegionalCups(league.Summer2021StartDate, league.Spring2022StartDate);

                league.RestoreSummer2021AiResults(aiMatchResults?.Where(result => result.seasonId >= summer2021SeasonId &&
                    result.seasonId < spring2022SeasonId), day);
                foreach (var result in playerResults.Where(result => result.fixtureTicks >= summer2021Start &&
                    result.fixtureTicks < spring2022Start))
                    result.Restore(league, day);
                league.RestoreSummer2021Playoffs(summer2021Playoffs, day);
                RestoreRegionalCups(league.Spring2022StartDate, league.Summer2022StartDate);

                league.RestoreSpring2022AiResults(aiMatchResults?.Where(result => result.seasonId >= spring2022SeasonId &&
                    result.seasonId < summer2022SeasonId), day);
                foreach (var result in playerResults.Where(result => result.fixtureTicks >= spring2022Start &&
                    result.fixtureTicks < summer2022Start))
                    result.Restore(league, day);
                league.RestoreSpring2022Playoffs(spring2022Playoffs, day);
                RestoreRegionalCups(league.Summer2022StartDate, league.Spring2023StartDate);

                league.RestoreSummer2022AiResults(aiMatchResults?.Where(result => result.seasonId >= summer2022SeasonId &&
                    result.seasonId < spring2023SeasonId), day);
                foreach (var result in playerResults.Where(result => result.fixtureTicks >= summer2022Start &&
                    result.fixtureTicks < spring2023Start))
                    result.Restore(league, day);
                league.RestoreSummer2022Playoffs(summer2022Playoffs, day);
                RestoreRegionalCups(league.Spring2023StartDate, league.Summer2023StartDate);

                league.RestoreSpring2023AiResults(aiMatchResults?.Where(result => result.seasonId >= spring2023SeasonId &&
                    result.seasonId < summer2023SeasonId), day);
                foreach (var result in playerResults.Where(result => result.fixtureTicks >= spring2023Start &&
                    result.fixtureTicks < summer2023Start))
                    result.Restore(league, day);
                league.RestoreSpring2023Playoffs(spring2023Playoffs, day);
                RestoreRegionalCups(league.Summer2023StartDate, league.FirstCareerSeasonStartDate);

                league.RestoreSummer2023AiResults(aiMatchResults?.Where(result => result.seasonId >= summer2023SeasonId &&
                    result.seasonId < careerFirstSeasonId), day);
                foreach (var result in playerResults.Where(result => result.fixtureTicks >= summer2023Start &&
                    result.fixtureTicks < careerFirstTicks))
                    result.Restore(league, day);
                league.RestoreSummer2023Playoffs(summer2023Playoffs, day);

                var careerAi = (aiMatchResults ?? Array.Empty<LegacyOpeningAiMatchResult.Saved>())
                    .Where(result => result.seasonId >= careerFirstSeasonId).ToLookup(result => result.seasonId / 1000);
                var postseason = (careerPlayoffs ?? Array.Empty<LegacyOpeningAiMatchResult.Saved>())
                    .ToLookup(result => result.seasonId / 1000);
                var careerPlayers = playerResults.Where(result => result.fixtureTicks >= careerFirstTicks).ToArray();
                var boundaries = league.CareerSeasonBoundaries(day).ToArray();
                var validSeasons = boundaries.Select(split => split.SeasonKey).ToHashSet();
                if (careerAi.Any(season => !validSeasons.Contains(season.Key)) ||
                    postseason.Any(season => !validSeasons.Contains(season.Key)) ||
                    careerPlayers.Any(result => result.fixtureTicks >= day.Date.AddDays(1).Ticks))
                    throw new InvalidDataException("A saved career result is outside its original season or checkpoint date.");

                // Restore each split before the following league sign-ups or cup invitations can inspect its results.
                int playerIndex = 0;
                foreach (var (start, nextStart, seasonKey) in boundaries)
                {
                    RestoreRegionalCups(start, nextStart);
                    league.RestoreCareerAiResults(start, careerAi[seasonKey], day);
                    while (playerIndex < careerPlayers.Length && careerPlayers[playerIndex].fixtureTicks < nextStart.Ticks)
                        careerPlayers[playerIndex++].Restore(league, day);
                    league.RestoreCareerPlayoffs(start, postseason[seasonKey].ToArray(), day);
                }
                if (day > league.GetCalendarEndDate(day) || (nextCompetitionId != 0 &&
                    (day < league.NextSeasonStartDate || league.GetNextSeasonMembership(day)?.LeagueId != nextCompetitionId)) ||
                    (day >= league.WinterSeasonStartDate && !league.GetSpring2018EndDate(day).HasValue) ||
                    (day >= league.Summer2018StartDate && !league.GetSummer2018EndDate(day).HasValue) ||
                    (day >= league.Spring2019StartDate && !league.GetSpring2019EndDate(day).HasValue) ||
                    (day >= league.Summer2019StartDate && !league.GetSummer2019EndDate(day).HasValue) ||
                    (day >= league.Spring2020StartDate && !league.GetSpring2020EndDate(day).HasValue) ||
                    (day >= league.Summer2020StartDate && !league.GetSummer2020EndDate(day).HasValue) ||
                    (day >= league.Spring2021StartDate && !league.GetSpring2021EndDate(day).HasValue) ||
                    (day >= league.Summer2021StartDate && !league.GetSummer2021EndDate(day).HasValue) ||
                    (day >= league.Spring2022StartDate && !league.GetSpring2022EndDate(day).HasValue) ||
                    (day >= league.Summer2022StartDate && !league.GetSummer2022EndDate(day).HasValue) ||
                    (day >= league.Spring2023StartDate && !league.GetSpring2023EndDate(day).HasValue) ||
                    (day >= league.Summer2023StartDate && !league.GetSummer2023EndDate(day).HasValue))
                    throw new InvalidDataException("The saved next season does not match the settled competition.");
                league.BeginFinanceReplay();
                if (financeLedger?.publicity is { Length: > 0 } campaigns)
                    league.Publicity.Restore(campaigns, day);
                if (financeLedger?.endorsements != null)
                    league.Endorsements.Restore(financeLedger.endorsements, day);
                league.RestoreCupSponsors(cupSponsors, day);
                league.RestoreLeagueSponsors(leagueSponsors, day);
                if (cupRewards is { Length: > 0 })
                    league.CupRewards.Restore(cupRewards, day);
                if (construction != null && construction.Length > 0)
                {
                    league.Construction.Restore(construction, day);
                    var completed = league.Construction.LastCompleted;
                    if (completed != null && completed.CompletionDay.Ticks == readConstructionReportTicks)
                        completed.ReportRead = true;
                }
                league.BeginRetirementReplay(retiredPlayers, day);
                league.BeginContractDepartureReplay(contractDepartures, day);
                league.BeginOutgoingSalesReplay(outgoingSales, day);
                league.Scouting.RestoreSeekCandidates(scoutSearches, day);
                league.RestoreAiPublicMarketPhases(publicFreeMarketPhaseTicks, day);
                league.RestoreAiDismissalPool(aiDismissalPoolTicks, day);
                league.BeginAiFreeAgentSigningReplay(aiFreeAgentSignings, day);
                league.BeginAiReserveDealsReplay(aiReserveDeals, day);
                if (recruitment is { Length: > 0 })
                    league.Recruitment.Restore(recruitment, day);
                if (earnedCupPoints < 0)
                    throw new InvalidDataException("Invalid earned cup points in checkpoint.");
                league.EarnCupPoints(earnedCupPoints);
                league.BeginAiRetirementReplay(aiRetirements, day);
                if (contractMarket is { Length: > 0 })
                    league.ContractMarket.Restore(contractMarket, day);
                league.ApplyAiRosterReplayThrough(day);
                league.FinishAiRetirementReplay(day);
                league.StaffRecruitment.Restore(staffRecruitment, day);
                league.Scouting.Restore(scouting, day);
                league.Scouting.ValidateSeekObservers();
                league.FinishOutgoingSalesReplay();
                league.RestoreStartingLineup(lineup);
                league.FinishContractDepartureReplay(lineup);
                league.FinishRetirementReplay(retirementReports, day, lineup);
                league.RestoreContractReminders(contractReminders, day);
                league.Training.Restore(training, day);
                league.Aging.Restore(aging, day);
                league.Injuries.Restore(injuries, day);
                league.TeamRelations.Restore(teamRelations, day);
                league.MemberEvents.Restore(memberEvents, day);
                league.Communication.Restore(communication, day);
                league.MobaResearch.Restore(mobaResearch, day);
                var tactics = league.PlayerTeam.MobaTactics;
                for (int i = 0; i < instructions.Length; i++)
                    tactics.SetInstructionOption((LegacyOpeningMobaTactics.Instruction)i, instructions[i]);
                tactics.SetInstructionOption(LegacyOpeningMobaTactics.Instruction.DefenceAttitude, mobaDefenceAttitude);
                tactics.CustomLanes = new LegacyOpeningMobaTactics.LanePlan(mobaCustomLanes, mobaCustomLaneMask);
                tactics.ApplyBanDraft(bans);
                for (int i = 0; i < picks.Length; i++)
                    tactics.RestorePickPreferences(i, picks[i].heroes);
                league.Payroll.Restore(payroll, day);
                league.RestoreWinterTransfer(winterTransfer, day);
                league.FinishRestoringOpeningCups(day);
                if (cupRegistrations is { Length: > 0 })
                    league.CupRegistration.Restore(cupRegistrations, day);
                league.FinishRestoringWorldCupCareer(day);
                league.AdvanceWorldCupRewardsThrough(day);
                league.StaffRecruitment.RestoreUnlocks(staffRecruitment, day);
                league.MatchMail.Restore(matchMail, day);
                league.LeagueResultMail.Restore(leagueResultMail, day);
                league.RestoreFinanceLedger(financeLedger, day);
                return (league, day);
            }

            private LegacyOpeningLeague RestoreClubSetup(LegacyOpeningConfig config)
            {
                var identity = new LegacyOpeningLeague.ClubIdentity(clubName, manager, badge, nation, region);
                var league = new LegacyOpeningLeague(config, identity, gameSeed, unitySeed);
                foreach (var step in setup)
                {
                    switch (step.operation)
                    {
                        case Operation.Select: league.SelectLeague(leagueId); break;
                        case Operation.Back: league.BackToLeagueSelection(); break;
                        case Operation.Reroll: league.Reroll(); break;
                        case Operation.Coach: league.RerollCoach(); break;
                        case Operation.Observer: league.RerollObserver(); break;
                        case Operation.EditPlayers when step.players != null:
                            league.ApplyPlayerEdits(step.players.Select(edit => edit.Restore()).ToArray());
                            break;
                        case Operation.EditStaff when step.staff != null:
                            league.ApplyStaffEdits(step.staff.Select(edit => edit.Restore()).ToArray());
                            break;
                        default: throw new InvalidDataException("Unknown roster setup operation.");
                    }
                }
                foreach (Email type in Enum.GetValues(typeof(Email)))
                {
                    league.Settings.SetEmailEnabled(type, !blocked.Contains(type));
                    league.Settings.SetEmailAutoConfirmed(type, automatic.Contains(type));
                }
                league.ConfirmTeam();
                league.ManagerTutorial.Restore(managerTutorial);
                if (welcomeRead)
                    league.WelcomeMail?.MarkRead();

                return league;
            }

            private (LegacyOpeningLeague League, DateTime Day) RestoreFps()
            {
                if (version != 1 || nation != "CHN" || leagueId != 31 || setup == null || setup.Length > 100000 ||
                    blocked == null || automatic == null || lineup == null ||
                    lineup.Length > LegacyOpeningMobaTactics.StarterCount || days < 0 || earnedCupPoints < 0 ||
                    !Enum.IsDefined(typeof(Finance), financeLevel))
                    throw new InvalidDataException("Unsupported or incomplete FPS checkpoint.");
                var league = RestoreClubSetup(LegacyOpeningConfig.Load(nation, Game.FPS, 2, (Finance)financeLevel));
                if (days > (league.LastCareerCalendarDate - league.OpeningDate).Days)
                    throw new InvalidDataException("The saved FPS date is outside the supported calendar.");
                var day = league.OpeningDate.AddDays(days);
                if (fpsResults?.Any(result => result.fixtureTicks < league.OpeningDate.Ticks ||
                    result.fixtureTicks >= day.AddDays(1).Ticks) == true)
                    throw new InvalidDataException("The saved FPS matches are outside the supported calendar.");
                league.RestoreAiAging(aiAgingStartsOnTicks, day);
                league.BeginFinanceReplay();
                if (financeLedger?.publicity is { Length: > 0 } campaigns)
                    league.Publicity.Restore(campaigns, day);
                if (financeLedger?.endorsements != null)
                    league.Endorsements.Restore(financeLedger.endorsements, day);
                league.EarnCupPoints(earnedCupPoints);
                league.BeginRetirementReplay(retiredPlayers, day);
                league.BeginContractDepartureReplay(contractDepartures, day);
                league.BeginOutgoingSalesReplay(outgoingSales, day);
                league.Scouting.RestoreSeekCandidates(scoutSearches, day);
                league.RestoreAiPublicMarketPhases(publicFreeMarketPhaseTicks, day);
                league.RestoreAiDismissalPool(aiDismissalPoolTicks, day);
                league.BeginAiFreeAgentSigningReplay(aiFreeAgentSignings, day);
                league.BeginAiReserveDealsReplay(aiReserveDeals, day);
                league.BeginAiRetirementReplay(aiRetirements, day);
                RestoreFpsSeasonJournals(league, day);
                league.RestoreFpsTactics(fpsTactics);
                league.FinishAiRetirementReplay(day);
                league.FinishOutgoingSalesReplay();
                if (day > league.GetCalendarEndDate(day) ||
                    (day >= league.NextSeasonStartDate && ReferenceEquals(league.GetActiveRegularFixtures(day), league.RegularFixtures)))
                    throw new InvalidDataException("The saved FPS date does not match a registered season.");
                league.RestoreStartingLineup(lineup);
                league.FinishContractDepartureReplay(lineup);
                league.FinishRetirementReplay(retirementReports, day, lineup);
                league.RestoreContractReminders(contractReminders, day);
                league.StaffRecruitment.Restore(staffRecruitment, day);
                league.Scouting.Restore(scouting, day);
                league.Scouting.ValidateSeekObservers();
                league.Training.Restore(training, day);
                league.Aging.Restore(aging, day);
                league.Injuries.Restore(injuries, day);
                league.TeamRelations.Restore(teamRelations, day);
                league.RestoreLeagueSponsors(leagueSponsors, day);
                if (construction is { Length: > 0 })
                {
                    league.Construction.Restore(construction, day);
                    if (league.Construction.LastCompleted is { } completed && completed.CompletionDay.Ticks == readConstructionReportTicks)
                        completed.ReportRead = true;
                }
                league.Payroll.Restore(payroll, day);
                league.StaffRecruitment.RestoreUnlocks(staffRecruitment, day);
                league.MatchMail.Restore(matchMail, day);
                league.LeagueResultMail.Restore(leagueResultMail, day);
                league.RestoreFinanceLedger(financeLedger, day);
                return (league, day);
            }

            private void RestoreFpsSeasonJournals(LegacyOpeningLeague league, DateTime day)
            {
                var transfers = contractMarket ?? Array.Empty<LegacyOpeningContractMarket.Record>();
                var signings = recruitment ?? Array.Empty<LegacyOpeningRecruitment.Entry>();
                int consumed = 0, signed = 0;

                DateTime ReplayRosterThrough(DateTime last)
                {
                    DateTime end = day < last ? day : last;
                    int firstSigning = signed;
                    while (signed < signings.Length && signings[signed].signedTicks <= end.Ticks)
                        signed++;
                    if (signed > firstSigning)
                        league.Recruitment.Restore(signings[firstSigning..signed], end);

                    int first = consumed;
                    while (consumed < transfers.Length && transfers[consumed].dayTicks <= end.Ticks)
                        consumed++;
                    if (consumed > first)
                        league.ContractMarket.Restore(transfers[first..consumed], end);
                    league.ApplyAiRosterReplayThrough(end);
                    return end;
                }

                void RestoreSeason(DateTime start, DateTime next, LegacyOpeningAiMatchResult.Saved[] playoffs,
                    Action<LegacyOpeningAiMatchResult.Saved[], DateTime> restorePlayoffs)
                {
                    var end = ReplayRosterThrough(next.AddDays(-1));
                    league.RestoreFpsSeasonMatches(fpsResults, end, start, next);
                    restorePlayoffs(playoffs, end);
                }

                // Rebuild dated lineups before their matches and settle each season before
                // replaying transfers in the following competition registration.
                var openingEnd = ReplayRosterThrough(league.NextSeasonStartDate.AddDays(-1));
                league.RestoreFpsOpeningMatches(fpsResults, openingEnd);
                league.AdvancePromotionThrough(openingEnd);
                RestoreSeason(league.NextSeasonStartDate, league.WinterSeasonStartDate, winterPlayoffs, league.RestoreWinterPlayoffs);
                RestoreSeason(league.WinterSeasonStartDate, league.Summer2018StartDate, spring2018Playoffs, league.RestoreSpring2018Playoffs);
                RestoreSeason(league.Summer2018StartDate, league.Spring2019StartDate, summer2018Playoffs, league.RestoreSummer2018Playoffs);
                RestoreSeason(league.Spring2019StartDate, league.Summer2019StartDate, spring2019Playoffs, league.RestoreSpring2019Playoffs);
                RestoreSeason(league.Summer2019StartDate, league.Spring2020StartDate, summer2019Playoffs, league.RestoreSummer2019Playoffs);
                RestoreSeason(league.Spring2020StartDate, league.Summer2020StartDate, spring2020Playoffs, league.RestoreSpring2020Playoffs);
                RestoreSeason(league.Summer2020StartDate, league.Spring2021StartDate, summer2020Playoffs, league.RestoreSummer2020Playoffs);
                RestoreSeason(league.Spring2021StartDate, league.Summer2021StartDate, spring2021Playoffs, league.RestoreSpring2021Playoffs);
                RestoreSeason(league.Summer2021StartDate, league.Spring2022StartDate, summer2021Playoffs, league.RestoreSummer2021Playoffs);
                RestoreSeason(league.Spring2022StartDate, league.Summer2022StartDate, spring2022Playoffs, league.RestoreSpring2022Playoffs);
                RestoreSeason(league.Summer2022StartDate, league.Spring2023StartDate, summer2022Playoffs, league.RestoreSummer2022Playoffs);
                RestoreSeason(league.Spring2023StartDate, league.Summer2023StartDate, spring2023Playoffs, league.RestoreSpring2023Playoffs);
                RestoreSeason(league.Summer2023StartDate, league.FirstCareerSeasonStartDate, summer2023Playoffs, league.RestoreSummer2023Playoffs);

                var postseason = (careerPlayoffs ?? Array.Empty<LegacyOpeningAiMatchResult.Saved>())
                    .ToLookup(result => result.seasonId / 1000);
                var boundaries = league.CareerSeasonBoundaries(day).ToArray();
                var validSeasons = boundaries.Select(split => split.SeasonKey).ToHashSet();
                if (postseason.Any(season => !validSeasons.Contains(season.Key)))
                    throw new InvalidDataException("An FPS career playoff result is outside the saved calendar.");
                foreach (var (start, nextStart, seasonKey) in boundaries)
                {
                    var end = ReplayRosterThrough(nextStart.AddDays(-1));
                    league.RestoreFpsSeasonMatches(fpsResults, end, start, nextStart);
                    league.RestoreCareerPlayoffs(start, postseason[seasonKey].ToArray(), end);
                }
                if (consumed != transfers.Length || signed != signings.Length)
                    throw new InvalidDataException("An FPS signing, transfer or renewal is outside the saved calendar.");
            }
        }

        internal static Checkpoint Capture(LegacyOpeningLeague league, DateTime day,
            int gameSeed, int unitySeed, IReadOnlyList<SetupStep> setup)
        {
            var identity = league.PlayerClub;
            var team = league.PlayerTeam;
            var emailTypes = Enum.GetValues(typeof(Email)).Cast<Email>().ToArray();
            if (league.GameType == Game.FPS)
            {
                return new Checkpoint
                {
                    game = nameof(Game.FPS), financeLevel = (int)league.FinanceLevel,
                    clubName = identity.Name, manager = identity.ManagerNickname, badge = identity.BadgeFigure,
                    nation = identity.Nation, region = identity.Region, leagueId = league.SupportedLeagueId,
                    gameSeed = gameSeed, unitySeed = unitySeed, days = (day.Date - league.OpeningDate).Days,
                    setup = setup.ToArray(),
                    blocked = emailTypes.Where(type => !league.Settings.IsEmailEnabled(type)).ToArray(),
                    automatic = emailTypes.Where(league.Settings.IsEmailAutoConfirmed).ToArray(),
                    welcomeRead = league.WelcomeMail?.IsRead == true,
                    managerTutorial = league.ManagerTutorial.Capture(),
                    lineup = team.Members.Select(member => member.Id).ToArray(),
                    fpsResults = league.CaptureFpsMatches(day),
                    fpsTactics = league.CaptureFpsTactics(),
                    earnedCupPoints = league.EarnedCupPoints,
                    winterPlayoffs = league.CaptureWinterPlayoffs(day),
                    spring2018Playoffs = league.CaptureSpring2018Playoffs(day),
                    summer2018Playoffs = league.CaptureSummer2018Playoffs(day),
                    spring2019Playoffs = league.CaptureSpring2019Playoffs(day),
                    summer2019Playoffs = league.CaptureSummer2019Playoffs(day),
                    spring2020Playoffs = league.CaptureSpring2020Playoffs(day),
                    summer2020Playoffs = league.CaptureSummer2020Playoffs(day),
                    spring2021Playoffs = league.CaptureSpring2021Playoffs(day),
                    summer2021Playoffs = league.CaptureSummer2021Playoffs(day),
                    spring2022Playoffs = league.CaptureSpring2022Playoffs(day),
                    summer2022Playoffs = league.CaptureSummer2022Playoffs(day),
                    spring2023Playoffs = league.CaptureSpring2023Playoffs(day),
                    summer2023Playoffs = league.CaptureSummer2023Playoffs(day),
                    careerPlayoffs = league.CaptureCareerPlayoffs(day),
                    contractReminders = league.CaptureContractReminders(),
                    contractMarket = league.CaptureContractMarket(),
                    outgoingSales = league.CaptureOutgoingSales(),
                    recruitment = league.CaptureRecruitment(),
                    retiredPlayers = league.CaptureRetiredPlayers(),
                    contractDepartures = league.CaptureContractDepartures(),
                    retirementReports = league.CaptureRetirementReports(),
                    aiRetirements = league.CaptureAiRetirements(),
                    publicFreeMarketPhaseTicks = league.CaptureAiPublicMarketPhases(),
                    aiDismissalPoolTicks = league.CaptureAiDismissalPool(),
                    aiFreeAgentSignings = league.CaptureAiFreeAgentSignings(),
                    aiReserveDeals = league.CaptureAiReserveDeals(),
                    matchMail = league.MatchMail.Capture(),
                    leagueResultMail = league.LeagueResultMail.Capture(),
                    staffRecruitment = league.CaptureStaffRecruitment(),
                    scouting = league.Scouting.Capture(),
                    scoutSearches = league.Scouting.CaptureSeeks(),
                    training = league.Training.Capture(day),
                    aging = league.Aging.Capture(),
                    injuries = league.Injuries.Capture(),
                    teamRelations = league.TeamRelations.Capture(),
                    aiAgingStartsOnTicks = league.CaptureAiAgingStart(),
                    construction = league.Construction.Capture(),
                    readConstructionReportTicks = league.Construction.LastCompleted is { ReportRead: true } fpsCompletion
                        ? fpsCompletion.CompletionDay.Ticks : 0,
                    payroll = league.Payroll.Capture(),
                    leagueSponsors = league.CaptureLeagueSponsors(),
                    financeLedger = league.FinanceLedger.Capture()
                };
            }

            return new Checkpoint
            {
                financeLevel = (int)league.FinanceLevel, hasMobaFinanceLevel = true,
                clubName = identity.Name, manager = identity.ManagerNickname, badge = identity.BadgeFigure,
                nation = identity.Nation, region = identity.Region, leagueId = league.SupportedLeagueId,
                gameSeed = gameSeed, unitySeed = unitySeed, days = (day.Date - league.OpeningDate).Days,
                openingCups = league.CaptureOpeningCups(day),
                setup = setup.ToArray(),
                blocked = emailTypes.Where(type => !league.Settings.IsEmailEnabled(type)).ToArray(),
                automatic = emailTypes.Where(league.Settings.IsEmailAutoConfirmed).ToArray(),
                welcomeRead = league.WelcomeMail?.IsRead == true,
                managerTutorial = league.ManagerTutorial.Capture(),
                construction = league.Construction.Capture(),
                payroll = league.Payroll.Capture(),
                winterTransfer = league.CaptureWinterTransfer(),
                recruitment = league.CaptureRecruitment(),
                retiredPlayers = league.CaptureRetiredPlayers(),
                contractDepartures = league.CaptureContractDepartures(),
                aiRetirements = league.CaptureAiRetirements(),
                publicFreeMarketPhaseTicks = league.CaptureAiPublicMarketPhases(),
                aiDismissalPoolTicks = league.CaptureAiDismissalPool(),
                aiFreeAgentSignings = league.CaptureAiFreeAgentSignings(),
                aiReserveDeals = league.CaptureAiReserveDeals(),
                retirementReports = league.CaptureRetirementReports(),
                contractMarket = league.CaptureContractMarket(),
                contractReminders = league.CaptureContractReminders(),
                outgoingSales = league.CaptureOutgoingSales(),
                earnedCupPoints = league.EarnedCupPoints,
                cupRewards = league.CaptureCupRewards(),
                cupSponsors = league.CaptureCupSponsors(),
                leagueSponsors = league.CaptureLeagueSponsors(),
                cupRegistrations = league.CaptureCupRegistration(),
                training = league.Training.Capture(day),
                memberEvents = league.MemberEvents.Capture(),
                matchMail = league.MatchMail.Capture(),
                leagueResultMail = league.LeagueResultMail.Capture(),
                aging = league.Aging.Capture(),
                injuries = league.Injuries.Capture(),
                teamRelations = league.TeamRelations.Capture(),
                communication = league.Communication.Capture(),
                financeLedger = league.FinanceLedger.Capture(),
                mobaResearch = league.MobaResearch.Capture(),
                aiAgingStartsOnTicks = league.CaptureAiAgingStart(),
                readConstructionReportTicks = league.Construction.LastCompleted is { ReportRead: true } completed
                    ? completed.CompletionDay.Ticks : 0,
                draftMode = league.MobaBanPickMode,
                matchResults = league.CaptureMobaResults().Select(result => new MatchResult(result)).ToArray(),
                aiMatchResults = league.CaptureAiResults(day),
                nextCompetitionId = day.Date >= league.NextSeasonStartDate ? league.GetNextSeasonMembership(day)?.LeagueId ?? 0 : 0,
                promotionLeagueResults = league.CapturePromotionLeague(day),
                promotionAiPlayoff = league.CapturePromotionAiPlayoff(day),
                topLeagueResults = league.CaptureTopLeague(day),
                topPromotionAiPlayoff = league.CaptureTopPromotionAiPlayoff(day),
                winterPlayoffs = league.CaptureWinterPlayoffs(day),
                spring2018Playoffs = league.CaptureSpring2018Playoffs(day),
                summer2018Playoffs = league.CaptureSummer2018Playoffs(day),
                spring2019Playoffs = league.CaptureSpring2019Playoffs(day),
                summer2019Playoffs = league.CaptureSummer2019Playoffs(day),
                spring2020Playoffs = league.CaptureSpring2020Playoffs(day),
                summer2020Playoffs = league.CaptureSummer2020Playoffs(day),
                spring2021Playoffs = league.CaptureSpring2021Playoffs(day),
                summer2021Playoffs = league.CaptureSummer2021Playoffs(day),
                spring2022Playoffs = league.CaptureSpring2022Playoffs(day),
                summer2022Playoffs = league.CaptureSummer2022Playoffs(day),
                spring2023Playoffs = league.CaptureSpring2023Playoffs(day),
                summer2023Playoffs = league.CaptureSummer2023Playoffs(day),
                careerPlayoffs = league.CaptureCareerPlayoffs(day),
                worldCupCareer = league.CaptureWorldCupCareer(day),
                lineup = team.Members.Select(member => member.Id).ToArray(),
                instructions = Enumerable.Range(0, LegacyOpeningMobaTactics.OpeningInstructionCount)
                    .Select(slot => team.MobaTactics.GetInstructionOption((LegacyOpeningMobaTactics.Instruction)slot)).ToArray(),
                mobaDefenceAttitude = team.MobaTactics.GetInstructionOption(LegacyOpeningMobaTactics.Instruction.DefenceAttitude),
                mobaCustomLanes = team.MobaTactics.CustomLanes.Enabled,
                mobaCustomLaneMask = team.MobaTactics.CustomLanes.Mask,
                bans = team.MobaTactics.BanPreferences.ToArray(),
                staffRecruitment = league.CaptureStaffRecruitment(),
                scouting = league.Scouting.Capture(),
                scoutSearches = league.Scouting.CaptureSeeks(),
                picks = Enumerable.Range(0, LegacyOpeningMobaTactics.StarterCount)
                    .Select(slot => new PickOrder { heroes = team.MobaTactics.GetPickPreferences(slot).ToArray() }).ToArray()
            };
        }

        private readonly string path;
        private string previous, displayName;
        private bool previousReleaseSave;
        internal string FileName { get; }

        internal LegacyOpeningSave(string directory) : this(directory, LegacyOpeningCareerLibrary.OriginalFile) { }

        internal LegacyOpeningSave(string directory, string fileName)
        {
            if (Path.GetFileName(fileName) != fileName)
                throw new ArgumentException("A career slot must be a local filename.", nameof(fileName));
            FileName = fileName;
            path = Path.Combine(directory, fileName);
        }

        internal Checkpoint Load()
        {
            previous = ReadFile();
            var data = previous == null ? null : JsonUtility.FromJson<Checkpoint>(previous)
                ?? throw new InvalidDataException("Opening checkpoint is empty.");
            displayName = data?.saveName;
            previousReleaseSave = data?.releaseSave == true;
            return data;
        }

        internal bool PrepareOverwrite()
        {
            previous = ReadFile();
            try { previousReleaseSave = previous != null && JsonUtility.FromJson<Checkpoint>(previous)?.releaseSave == true; }
            catch (ArgumentException) { previousReleaseSave = false; }
            return previous != null;
        }

        internal void Delete(DateTime expectedModifiedAtUtc)
        {
            using var writeLock = Lock();
            EnsureUnchanged(expectedModifiedAtUtc);
            File.Delete(path);
        }

        internal void Write(Checkpoint data) => WriteNamed(data, null);

        internal void WriteNamed(Checkpoint data, string name, DateTime? expectedModifiedAtUtc = null)
        {
            string directory = Path.GetDirectoryName(path);
            Directory.CreateDirectory(directory);
            using var writeLock = Lock();
            if (expectedModifiedAtUtc is DateTime expected)
                EnsureUnchanged(expected);
            if (ReadFile() != previous)
                throw new IOException("The opening checkpoint has changed in another game instance.");
            data.saveName = name ?? displayName;
            data.releaseSave = true;
            string next = JsonUtility.ToJson(data);
            if (next == previous)
                return;

            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, next);
                if (previous == null)
                    File.Move(temporary, path);
                else
                {
                    string backup = path + ".pre-release.bak";
                    File.Replace(temporary, path, !previousReleaseSave && !File.Exists(backup) ? backup : null);
                }
                previous = next;
                previousReleaseSave = true;
                displayName = data.saveName;
            }
            finally
            {
                if (File.Exists(temporary))
                    File.Delete(temporary);
            }
        }

        private FileStream Lock() => File.Open(path + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);

        private void EnsureUnchanged(DateTime expectedModifiedAtUtc)
        {
            if (!File.Exists(path) || File.GetLastWriteTimeUtc(path) != expectedModifiedAtUtc)
                throw new IOException("The selected checkpoint has changed since it was listed.");
        }

        private string ReadFile()
        {
            try { return File.ReadAllText(path); }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
        }
    }
}
