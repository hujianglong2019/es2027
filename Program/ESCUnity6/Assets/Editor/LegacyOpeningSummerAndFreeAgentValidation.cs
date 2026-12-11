using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEngine;

namespace ESportsClub.Editor
{
    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        private static void ValidateFpsSummerSeason(LegacyOpeningLeague league, DateTime window)
        {
            var schedule = league.GetNextSeasonFixtures(window);
            Require(schedule.Count == 132 && schedule.Select(match => match.RoundIndex).Distinct().Count() == 22 &&
                schedule.All(match => match.MatchType == 1) && schedule[0].SeasonId % 1000 == 21 &&
                schedule[0].Date.Date > window.AddDays(30),
                "The promoted FPS summer schedule must read the original 22-round BO1 calendar.");
            var firstDay = schedule[0].Date.Date;
            var first = league.GetNextPlayerFixture(window, _ => false);
            Require(first != null && first.Date.Date == firstDay && first.CompetitionId == 21,
                "The normal next-match entry point must reach the summer fixture in division 21.");

            // A starter vacancy created by a summer sale must be refilled before entering the match.
            var market = RetireProperty(league, "Recruitment");
            var choiceType = market.GetType().GetNestedType("Choice", BindingFlags.NonPublic);
            var choice = Activator.CreateInstance(choiceType, Internal, null, new object[] { 3, 3, 0, 0 }, null);
            var pool = ((IEnumerable)InvokeRetirement(market, "Market", firstDay)).Cast<object>().ToArray();
            foreach (var candidate in pool)
            {
                if (RetirementLineup(league).Length == 5)
                    break;
                Require((bool)InvokeRetirement(market, "TrySign", candidate, firstDay, choice),
                    "A legal free agent must restore the FPS starting lineup after departures.");
            }
            Require(league.GetFpsLineups(first).Player.Count == 5 && league.GetFpsLineups(first).Opponent.Count == 5,
                "The first summer fixture must feed both five-player lineups to the existing simulator.");

            var (defender, _) = Reload(league, firstDay);
            var (challenger, _) = Reload(league, firstDay);
            foreach (var day in schedule.Select(match => match.Date.Date).Distinct())
            {
                league.AdvanceAiMatchesThrough(day);
                var fixture = league.GetDuePlayerFixture(day, _ => false);
                Require(fixture != null && league.TryRecordFpsMatch(fixture, 1729, 16, 12),
                    "Every promoted summer match must settle through the standard FPS result entry point.");
            }
            DateTime end = schedule[^1].Date.Date.AddDays(1);
            var result = league.GetStandings(end);
            Require(result.SeasonId == schedule[0].SeasonId && result.SettledAiMatches == 110 &&
                result.SettledMatches == 132 && result.Rows.Single(row => row.IsPlayer).Wins == 22,
                "Summer standings must include the player matches and all AI results.");
            var (restored, restoredDay) = Reload(league, end);
            var standings = restored.GetStandings(restoredDay);
            Require(end == restoredDay && standings.SettledMatches == result.SettledMatches &&
                standings.Rows.Select(row => (row.TeamId, row.Points)).SequenceEqual(result.Rows.Select(row => (row.TeamId, row.Points))) &&
                restored.GetNextPlayerFixture(end, _ => false) == null,
                "A closed FPS summer season must restore the exact standings and keep past fixtures settled.");
            ValidateFpsSummerPlayoff(challenger, schedule, end, defending: false);
            ValidateFpsSummerPlayoff(defender, schedule, end, defending: true);
            Debug.Log("FPS summer season validation passed for 22 player and 110 AI matches, promotion and relegation playoffs.");
        }

        public static void ValidateAiFreeAgentBackfill()
        {
            // This closing-day draw lands on the legacy hidden entry when both sources are available.
            var league = CreateLeague(gameSeed: 18194);
            var market = RetireProperty(league, "Recruitment");
            var choiceType = market.GetType().GetNestedType("Choice", BindingFlags.NonPublic);
            var choice = Activator.CreateInstance(choiceType, Internal, null, new object[] { 3, 0, 0, 0 }, null);
            var free = ((IEnumerable)InvokeRetirement(market, "Market", league.OpeningDate)).Cast<object>().ToArray();
            var offer = free.First(item =>
            {
                int sequence = (int)item.GetType().GetField("Sequence", Internal).GetValue(item);
                int id = (int)InvokeRetirement(league, "RecruitedMemberId", sequence);
                return (int)InvokeRetirement(league, "FreeAgentLifetime", id) > 31;
            });
            Require((bool)InvokeRetirement(market, "TrySign", offer, league.OpeningDate, choice),
                "The controlled club must sign an original one-season free player.");
            var player = ((IEnumerable)RetireProperty(league, "Reserves")).Cast<LegacyOpeningLeague.LeagueMember>().Single();
            SettleControlledSeason(league, league.RegularFixtures, 12);
            DateTime window = league.NextSeasonStartDate;
            DateTime close = window.AddDays(30);
            Require(player.Contract.EndDate.Date == window.AddDays(-1), "The test player must expire just before the summer window.");
            InvokeRetirement(league, "ProcessContractDepartures", player.Contract.EndDate);
            Require(((IEnumerable)InvokeRetirement(league, "ReleasedFreeAgents", close)).Cast<object>().Any(),
                "The same player must remain in the hidden pool on the closing day.");

            var club = BuyAiReserveForBackfill(league, window, close);
            InvokeRetirement(league, "BackfillAiTransferReserves", close.AddDays(-1));
            Require(!HiddenSignings(league).Any(),
                "The AI will not consume a hidden player before the close.");
            InvokeRetirement(league, "BackfillAiTransferReserves", close);
            InvokeRetirement(league, "BackfillAiTransferReserves", close);
            Require(HiddenSignings(league).Count() == 1 &&
                !((IEnumerable)InvokeRetirement(league, "ReleasedFreeAgents", close)).Cast<object>().Any(),
                "One seat must consume the released player once.");
            var buyer = (LegacyOpeningLeague.LeagueTeam)InvokeRetirement(league, "GetMatchTeam", club.Id);
            var hired = buyer.Members.Single(item => item.Id == player.Id);
            Require(buyer.Members.Count == club.Members.Count && hired.Contract.StartDate == close &&
                hired.Draft.PlayerIdentity.Nickname == player.Draft.PlayerIdentity.Nickname,
                "The AI must fill the original roster size and sign the very same player to a new contract.");
            var (restored, _) = Reload(league, close);
            buyer = (LegacyOpeningLeague.LeagueTeam)InvokeRetirement(restored, "GetMatchTeam", club.Id);
            Require(buyer.Members.Any(item => item.Id == player.Id && item.Contract.StartDate == close) &&
                !((IEnumerable)InvokeRetirement(restored, "ReleasedFreeAgents", close)).Cast<object>().Any() &&
                RetirementLineup(restored).All(item => item.Id != player.Id),
                "The original player must belong only to their new club after serializing and restoring.");
            ValidateAiYouthBackfill();
            Debug.Log("AI reserve backfill validation passed for a released player and a regenerated youth.");
        }

        private static void ValidateAiYouthBackfill()
        {
            var league = CreateLeague(gameSeed: 18194);
            SettleControlledSeason(league, league.RegularFixtures, 12);
            DateTime window = league.NextSeasonStartDate;
            DateTime close = window.AddDays(30);
            var closingDay = typeof(LegacyOpeningLeague).GetMethod("PromotionPlayoffDate", BindingFlags.Static | BindingFlags.NonPublic);
            var retiredOn = ((DateTime)closingDay.Invoke(null, new[] { InvokeRetirement(league, "GetPromotionLeague") })).Date.AddDays(3);
            var origin = RetirementLineup(league).Select(player => (Player: player, Generated:
                ((LegacyStarterRoster.Starter Player, int Lifetime))InvokeRetirement(league, "GeneratePlayerRetirementYouth",
                    player.Id, player.Draft.TemplateId, retiredOn))).First(item => retiredOn.AddDays(item.Generated.Lifetime - 1) >= close);
            Require((bool)InvokeRetirement(league, "RemoveRegisteredPlayer", origin.Player), "The synthetic retirement must free the original starter.");
            var type = typeof(LegacyOpeningLeague).GetNestedType("RetirementNotice", BindingFlags.NonPublic);
            var notice = Activator.CreateInstance(type, Internal, null, new object[]
            {
                origin.Player, retiredOn, retiredOn.Year - origin.Player.Draft.PlayerIdentity.BirthDate.Year, true, origin.Player.Draft.TemplateId
            }, null);
            ((IList)typeof(LegacyOpeningLeague).GetField("retiredPlayers", Internal).GetValue(league)).Add(notice);
            var club = BuyAiReserveForBackfill(league, window, close);
            InvokeRetirement(league, "BackfillAiTransferReserves", close);
            var receipt = HiddenSignings(league).Single();
            int id = (int)SaleField(receipt, "memberId");
            var (restored, _) = Reload(league, close);
            var buyer = (LegacyOpeningLeague.LeagueTeam)InvokeRetirement(restored, "GetMatchTeam", club.Id);
            var candidate = buyer.Members.Single(item => item.Id == id);
            Require((bool)SaleField(receipt, "youth") && candidate.Id != origin.Player.Id &&
                candidate.Draft.PlayerIdentity.Name == origin.Generated.Player.PlayerIdentity.Name &&
                candidate.Draft.Abilities.SequenceEqual(origin.Generated.Player.Abilities) &&
                !((IEnumerable)InvokeRetirement(RetireProperty(restored, "Recruitment"), "UndiscoveredYouth", close)).Cast<object>().Any(),
                "A buyer must hire and retain the exact regenerated player instead of replacing their identity after reload.");
        }

        private static IEnumerable<object> HiddenSignings(LegacyOpeningLeague league) =>
            ((IEnumerable)InvokeRetirement(league, "CaptureAiFreeAgentSignings")).Cast<object>()
                .Where(entry => SaleField(entry, "source").ToString() == "Hidden");

        private static LegacyOpeningLeague.LeagueTeam BuyAiReserveForBackfill(LegacyOpeningLeague league, DateTime window, DateTime close)
        {
            var contracts = RetireProperty(league, "ContractMarket");
            var listings = ((IEnumerable)InvokeRetirement(contracts, "Listings", window)).Cast<object>();
            var listing = listings.First(item =>
            {
                var seller = (LegacyOpeningLeague.LeagueTeam)item.GetType().GetField("Seller", Internal).GetValue(item);
                return (int)InvokeRetirement(league, "RegisteredTransferLeague", seller.Id, close) == league.GetEnrolledLeagueId(window);
            });
            var club = (LegacyOpeningLeague.LeagueTeam)listing.GetType().GetField("Seller", Internal).GetValue(listing);
            InvokeRetirement(league, "EarnCupPoints", InvokeRetirement(contracts, "CupPointsFor", listing, window));
            Require((bool)InvokeRetirement(contracts, "TryBuy", listing, window), "The player's purchase must leave a tracked AI reserve seat.");
            return club;
        }
    }
}
