using System;
using System.Collections;
using System.Linq;
using ESportsClub.Club;
using UnityEngine;

namespace ESportsClub.Editor
{
    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        public static void ValidateFps2018()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var league = new LegacyOpeningLeague(config,
                new LegacyOpeningLeague.ClubIdentity("FPS 2018 Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang"), 1729, 1729);
            league.SelectLeague(config.LeagueId);
            league.ConfirmTeam();
            DateTime winter = league.WinterSeasonStartDate;
            DateTime summer = league.Summer2018StartDate;
            DateTime springClose = new(2018, 5, 29);
            DateTime summerClose = new(2018, 11, 26);
            DateTime finalDay = new(2018, 12, 31);
            int acquired = 0;

            for (DateTime day = league.OpeningDate; day <= finalDay; day = day.AddDays(1))
            {
                league.AdvanceAiMatchesThrough(day);
                InvokeRetirement(league, "AdvancePromotionThrough", day);
                InvokeRetirement(league, "AdvanceRetirements", day);
                InvokeRetirement(league, "AdvanceAiReserveDeals", day);
                InvokeRetirement(league, "BackfillAiTransferReserves", day);
                InvokeRetirement(league, "CheckAiRetirementRequests", day);
                var next = league.GetDuePlayerFixture(day, _ => false);
                if (next != null)
                    Require(league.TryRecordFpsMatch(next, 443, 16, 9), "The scheduled FPS fixture must accept an ordinary BO1 result.");

                if (day == winter)
                {
                    var schedule = league.GetSpring2018Fixtures(11, day);
                    Require(league.GetEnrolledLeagueId(day) == 11 && schedule.Count == 132 &&
                        schedule[0].Date == new DateTime(2018, 2, 3, 8, 0, 0) && schedule[^1].Date.Date == springClose.AddDays(-1),
                        "Winter 2017 promotion must generate the original spring FPS schedule in the club's new division.");
                }
                if (day == winter.AddDays(1))
                {
                    InvokeRetirement(league, "EarnCupPoints", 400);
                    var market = RetireProperty(league, "ContractMarket");
                    var offers = ((IEnumerable)InvokeRetirement(market, "Listings", day)).Cast<object>().ToArray();
                    var bought = offers.FirstOrDefault(listing => (bool)InvokeRetirement(market, "TryBuy", listing, day));
                    Require(bought != null, "The 2018 winter transfer centre must sell an eligible player. " +
                        string.Join(", ", offers.Select(listing => InvokeRetirement(market, "TransferBlock", listing, day)).Distinct()));
                    acquired = ((LegacyOpeningLeague.LeagueMember)bought.GetType().GetField("Player", Internal).GetValue(bought)).Id;
                    (league, _) = Reload(league, day);
                    Require(((IEnumerable)RetireProperty(league, "AllPlayerMembers")).Cast<LegacyOpeningLeague.LeagueMember>()
                        .Any(player => player.Id == acquired),
                        "The January transfer must restore after reconstructing the club's new league.");
                }
                if (day == springClose)
                {
                    AssertFps2018Table(league, day, 2018000011);
                    (league, _) = Reload(league, day);
                    AssertFps2018Table(league, day, 2018000011);
                }
                if (day == new DateTime(2018, 6, 5))
                    Require((DateTime)InvokeRetirement(league, "GetCalendarEndDate", day) == summer,
                        "The spring retirement report milestone must allow the player to reach the summer transfer window.");
                if (day == summer)
                {
                    var schedule = league.GetSummer2018Fixtures(11, day);
                    Require(league.GetEnrolledLeagueId(day) == 11 && schedule.Count == 132 &&
                        schedule[0].Date == new DateTime(2018, 8, 3, 8, 0, 0) && schedule[^1].Date.Date == summerClose.AddDays(-1),
                        "The original summer double round-robin must use the registered clubs and kickoff dates.");
                }
            }

            AssertFps2018Table(league, summerClose, 2018001011);
            var deals = ReserveDeals(league).Where(item => (long)SaleField(item, "bidDayTicks") >= winter.Ticks &&
                (bool)SaleField(item, "settled")).ToArray();
            Require(deals.Length > 0 && (DateTime)InvokeRetirement(league, "GetCalendarEndDate", finalDay) == finalDay,
                "The 2018 transfer windows must settle AI deals and the supported calendar must reach the end of December.");
            var (restored, date) = Reload(league, finalDay);
            AssertFps2018Table(restored, springClose, 2018000011);
            AssertFps2018Table(restored, summerClose, 2018001011);
            Require(date == finalDay && restored.GetSpring2019Membership(date)?.LeagueId == 11 &&
                ((IEnumerable)RetireProperty(restored, "AllPlayerMembers")).Cast<LegacyOpeningLeague.LeagueMember>()
                    .Any(player => player.Id == acquired) && ReserveDeals(restored).Length == ReserveDeals(league).Length,
                "The year-end checkpoint must replay both seasons, the January player signing and the AI transfers.");
            var seasons = HistoryItems(InvokeRetirement(restored, "GetTransferHistorySeasons", date)).ToArray();
            Require(seasons.Select(season => (int)HistoryField(season, "Id")).SequenceEqual(new[] { 2017001021, 2018000011, 2018001011 }),
                "FPS must list the last three dated seasons in the transfer centre.");
            var winterTransfers = InvokeRetirement(restored, "GetTransferHistory", seasons[1]);
            Require(HistoryItems(HistoryField(winterTransfers, "Incoming"))
                .Any(item => ((LegacyOpeningLeague.LeagueMember)HistoryField(item, "Member")).Id == acquired),
                "The migrated FPS winter signing must appear in the matching transfer history season.");
            Debug.Log("FPS 2018 validation passed for 44 player matches, 220 AI matches, a winter purchase and checkpoints across both seasons.");
        }

        private static void AssertFps2018Table(LegacyOpeningLeague league, DateTime day, int id)
        {
            var table = league.GetStandings(day);
            Require(table.SeasonId == id && table.SettledMatches == 132 && table.SettledAiMatches == 110 &&
                table.Rows.Single(row => row.IsPlayer).Wins == 22,
                "Standings must include all 22 player matches and 110 AI matches for the correct dated FPS season.");
        }
    }
}
