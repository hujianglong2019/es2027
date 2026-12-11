using System;
using System.Collections;
using System.Linq;
using ESportsClub.Club;
using UnityEngine;

namespace ESportsClub.Editor
{
    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        public static void ValidateFps2018() => ValidateContinuedFpsSeason(2018);

        public static void ValidateFps2019()
        {
            ValidateFpsPublicFreeAgent();
            ValidateContinuedFpsSeason(2019);
        }

        private static void ValidateContinuedFpsSeason(int year)
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var league = new LegacyOpeningLeague(config,
                new LegacyOpeningLeague.ClubIdentity($"FPS {year} Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang"), 1729, 1729);
            league.SelectLeague(config.LeagueId);
            league.ConfirmTeam();
            DateTime winter = new(year, 1, 1);
            DateTime summer = new(year, 7, 1);
            DateTime springClose = new(year, 5, 29);
            DateTime summerClose = new(year, 11, 26);
            DateTime finalDay = new(year, 12, 31);
            int springId = year * 1000000 + 11;
            int summerId = springId + 1000;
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
                    var schedule = (System.Collections.Generic.IReadOnlyList<LegacyRegularSchedule.Fixture>)
                        InvokeRetirement(league, "GetActiveRegularFixtures", day);
                    Require(league.GetEnrolledLeagueId(day) == 11 && schedule.Count == 132 && schedule[0].SeasonId == springId &&
                        schedule[0].Date == new DateTime(year, 2, 3, 8, 0, 0) && schedule[^1].Date.Date == springClose.AddDays(-1),
                        "The winter exchange must produce the original spring FPS schedule in the club's registered division.");
                }
                if (day == winter.AddDays(1))
                {
                    InvokeRetirement(league, "EarnCupPoints", 400);
                    var market = RetireProperty(league, "ContractMarket");
                    var offers = ((IEnumerable)InvokeRetirement(market, "Listings", day)).Cast<object>().ToArray();
                    var bought = offers.FirstOrDefault(listing => (bool)InvokeRetirement(market, "TryBuy", listing, day));
                    Require(bought != null, "The winter transfer centre must sell an eligible player. " +
                        string.Join(", ", offers.Select(listing => InvokeRetirement(market, "TransferBlock", listing, day)).Distinct()));
                    acquired = ((LegacyOpeningLeague.LeagueMember)bought.GetType().GetField("Player", Internal).GetValue(bought)).Id;
                    (league, _) = Reload(league, day);
                    Require(((IEnumerable)RetireProperty(league, "AllPlayerMembers")).Cast<LegacyOpeningLeague.LeagueMember>()
                        .Any(player => player.Id == acquired),
                        "The January transfer must restore after reconstructing the club's new league.");
                    if (year == 2019)
                        ValidateFps2019Relegation(Reload(league, day).League, springClose);
                }
                if (day == springClose)
                {
                    AssertFpsCompletedTable(league, day, springId);
                    (league, _) = Reload(league, day);
                    AssertFpsCompletedTable(league, day, springId);
                }
                if (day == new DateTime(year, 6, 5))
                    Require((DateTime)InvokeRetirement(league, "GetCalendarEndDate", day) == summer,
                        "The spring retirement report milestone must allow the player to reach the summer transfer window.");
                if (day == summer)
                {
                    var schedule = (System.Collections.Generic.IReadOnlyList<LegacyRegularSchedule.Fixture>)
                        InvokeRetirement(league, "GetActiveRegularFixtures", day);
                    Require(league.GetEnrolledLeagueId(day) == 11 && schedule.Count == 132 && schedule[0].SeasonId == summerId &&
                        schedule[0].Date == new DateTime(year, 8, 3, 8, 0, 0) && schedule[^1].Date.Date == summerClose.AddDays(-1),
                        "The original summer double round-robin must use the registered clubs and kickoff dates.");
                }
            }

            AssertFpsCompletedTable(league, summerClose, summerId);
            var deals = ReserveDeals(league).Where(item => (long)SaleField(item, "bidDayTicks") >= winter.Ticks &&
                (bool)SaleField(item, "settled")).ToArray();
            DateTime nextDay = finalDay.AddDays(1);
            var (restored, date) = Reload(league, finalDay);
            Require(Signings(restored).Select(item => JsonUtility.ToJson(item)).SequenceEqual(
                Signings(league).Select(item => JsonUtility.ToJson(item))),
                "FPS free-agent signings must preserve candidate identities across the season journals.");
            AssertFpsCompletedTable(restored, springClose, springId);
            AssertFpsCompletedTable(restored, summerClose, summerId);
            var membership = year == 2018 ? restored.GetSpring2019Membership(date) : restored.GetSpring2020Membership(date);
            Require(deals.Length > 0 && (DateTime)InvokeRetirement(league, "GetCalendarEndDate", finalDay) ==
                (year == 2018 ? nextDay : finalDay), "The career must settle the current windows and stop only at the last supported year.");
            Require(date == finalDay && membership is { LeagueId: 11 } && membership.Value.StartsOn == nextDay &&
                ((IEnumerable)RetireProperty(restored, "AllPlayerMembers")).Cast<LegacyOpeningLeague.LeagueMember>()
                    .Any(player => player.Id == acquired) && ReserveDeals(restored).Length == ReserveDeals(league).Length,
                "The year-end checkpoint must replay both seasons, the January player signing and the AI transfers.");
            var seasons = HistoryItems(InvokeRetirement(restored, "GetTransferHistorySeasons", date)).ToArray();
            int priorSummer = (year - 1) * 1000000 + 1000 + (year == 2018 ? 21 : 11);
            Require(seasons.Select(season => (int)HistoryField(season, "Id")).SequenceEqual(new[] { priorSummer, springId, summerId }),
                "FPS must list the last three dated seasons in the transfer centre.");
            var winterTransfers = InvokeRetirement(restored, "GetTransferHistory", seasons[1]);
            Require(HistoryItems(HistoryField(winterTransfers, "Incoming"))
                .Any(item => ((LegacyOpeningLeague.LeagueMember)HistoryField(item, "Member")).Id == acquired),
                "The migrated FPS winter signing must appear in the matching transfer history season.");
            Debug.Log($"FPS {year} validation passed for 44 player matches, 220 AI matches, a winter purchase and checkpoints across both seasons.");
        }

        private static void ValidateFpsPublicFreeAgent()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var league = new LegacyOpeningLeague(config,
                new LegacyOpeningLeague.ClubIdentity("FPS Public Market", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang"), 1729, 1729);
            league.SelectLeague(config.LeagueId);
            league.ConfirmTeam();
            InvokeRetirement(league, "EarnCupPoints", 400);
            var market = RetireProperty(league, "ContractMarket");
            var listings = HistoryItems(InvokeRetirement(market, "Listings", league.OpeningDate));
            Require(listings.Any(listing => (bool)InvokeRetirement(market, "TryBuy", listing, league.OpeningDate)),
                "An actual purchase must leave a same-grade FPS roster slot.");
            DateTime close = ((DateTime?)InvokeRetirement(market, "WindowCloses", league.OpeningDate)).Value.AddDays(1);
            InvokeRetirement(league, "BackfillAiTransferReserves", close);
            var signing = Signings(league).Single(item => SaleField(item, "source").ToString() == "PublicClosing");
            int memberId = (int)SaleField(signing, "memberId");
            int clubId = (int)SaleField(signing, "clubId");
            var (restored, _) = Reload(league, close);
            Require(MembersOf(restored, clubId).Any(member => member.Id == memberId &&
                member.Draft.PlayerIdentity.Nickname == MembersOf(league, clubId).Single(player => player.Id == memberId).Draft.PlayerIdentity.Nickname),
                "The actual public FPS free agent must sign to the buyer's old club and survive reload with the same identity.");
        }

        private static void ValidateFps2019Relegation(LegacyOpeningLeague league, DateTime springClose)
        {
            league.AdvanceAiMatchesThrough(springClose);
            var rivals = league.GetStandings(springClose).Rows.Where(row => !row.IsPlayer)
                .OrderByDescending(row => row.Wins).ToArray();
            var rounds = league.GetSpring2019Fixtures(11, springClose).Select(fixture => fixture.Date.Date).Distinct().ToArray();
            int[] losses = RelegationPlayoffLosses(rivals, rounds.Length);
            foreach (DateTime round in rounds)
            {
                var match = league.GetDuePlayerFixture(round, _ => false);
                int rival = Array.FindIndex(rivals, row => row.TeamId == match.Team2Id);
                bool win = losses[rival] == 0;
                if (!win)
                    losses[rival]--;
                Require(league.TryRecordFpsMatch(match, 529, win ? 16 : 11, win ? 11 : 16),
                    "A controlled spring fixture must accept an ordinary BO1 result.");
            }

            var (restored, _) = Reload(league, springClose);
            var playoff = restored.GetNextPlayerFixture(springClose, _ => false);
            Require(restored.GetStandings(springClose).Rows.Single(row => row.IsPlayer).Rank == 11 &&
                playoff is { IsRelegationPlayoff: true, BestOf: 1, CompetitionId: 11 } &&
                playoff.Date == new DateTime(2019, 5, 31, 8, 0, 0),
                "Reload must offer the original top-flight spring relegation playoff to the eleventh-place club.");
            Require(restored.TryRecordFpsMatch(playoff, 530, 13, 16), "The scheduled relegation playoff must accept the BO1 result.");
            DateTime retirement = playoff.Date.Date.AddDays(3);
            restored.AdvanceAiMatchesThrough(retirement);
            Require((bool)InvokeRetirement(restored, "IsRetirementWindow", retirement, 3) &&
                restored.GetSummer2019Membership(retirement)?.LeagueId == 21,
                "The spring playoff must trigger its retirement date and put the losing club in the lower division.");
            var (summer, _) = Reload(restored, restored.Summer2019StartDate);
            var fixture = summer.GetNextPlayerFixture(summer.Summer2019StartDate, _ => false);
            Require(fixture is { CompetitionId: 21 } && fixture.Date == new DateTime(2019, 8, 3, 8, 0, 0),
                "A July checkpoint must start the 2019 summer schedule with the new registered division.");
        }

        private static void AssertFpsCompletedTable(LegacyOpeningLeague league, DateTime day, int id)
        {
            var table = league.GetStandings(day);
            Require(table.SeasonId == id && table.SettledMatches == 132 && table.SettledAiMatches == 110 &&
                table.Rows.Single(row => row.IsPlayer).Wins == 22,
                "Standings must include all 22 player matches and 110 AI matches for the correct dated FPS season.");
        }
    }
}
