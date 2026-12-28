using System;
using System.Collections;
using System.Linq;
using ESportsClub.Club;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Editor
{
    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        public static void ValidateFps2018() => ValidateContinuedFpsSeason(2018);

        public static void ValidateJapaneseFps2018() => ValidateContinuedFpsSeason(2018, "JPN", "Tokyo");

        public static void ValidateEuropeanFps2018() => ValidateContinuedFpsSeason(2018, "GER", "Berlin");

        public static void ValidateAmericanFps2018() => ValidateContinuedFpsSeason(2018, "USA", "California");

        public static void ValidateAfricaMiddleEastFps2018() => ValidateContinuedFpsSeason(2018, "KSA", "Riyadh");

        public static void ValidateFpsAdvancedOpening()
        {
            var cases = new[] { ("CHN", "Zhejiang", 31, 21, 11), ("GER", "Berlin", 32, 22, 12),
                ("USA", "California", 33, 23, 13), ("KSA", "Riyadh", 34, 24, 14) };
            foreach (var (nation, region, bottomId, middleId, topId) in cases)
            foreach (int startId in new[] { middleId, topId })
            {
                const LegacyOpeningConfig.Game game = LegacyOpeningConfig.Game.FPS;
                const LegacyOpeningConfig.Finance finance = LegacyOpeningConfig.Finance.Normal;
                var config = LegacyOpeningConfig.Load(nation, game, 2, finance);
                var league = new LegacyOpeningLeague(config,
                    new LegacyOpeningLeague.ClubIdentity("FPS Advanced", "Manager", "1_1_1_1_1_1", nation, region), 1729, 1729);
                var advanced = LegacyOpeningConfig.Load(nation, game, startId == middleId ? 3 : 4, finance);
                league.SelectLeague(startId == middleId ? topId : middleId);
                var edits = league.CapturePlayerEdits();
                edits[0] = new LegacyOpeningLeague.PlayerEdit("TierPilot", "Alex", "Morgan", nation, "");
                Require(league.ApplyPlayerEdits(edits) == LegacyOpeningLeague.PlayerEditRejection.None,
                    "Roster editing must be available before changing the starting league.");
                league.BackToLeagueSelection();
                league.SelectLeague(bottomId);
                league.Reroll();
                league.BackToLeagueSelection();
                league.SelectLeague(startId);
                Require(league.CapturePlayerEdits()[0].Nickname == "TierPilot",
                    "Changing the opening tier and rerolling must preserve the edited identity.");
                league.ConfirmTeam();

                int seasonId = league.OpeningDate.Year * 1000000 + startId;
                var expectedClub = advanced.PlayerSlot.ClubId;
                var startingMembers = RetirementLineup(league).Select(member => member.Id).ToArray();
                Require(league.GetEnrolledLeagueId(league.OpeningDate) == startId && league.StartingLeagueId == startId &&
                    league.Teams.Count == 12 && league.Teams.Single(team => team.ClubId == int.MaxValue).OriginalSlotClubId == expectedClub &&
                    league.RegularFixtures.Count == 132 && league.RegularFixtures.All(fixture => fixture.SeasonId == seasonId) &&
                    startingMembers.Length == 5 && RetirementLineup(league).All(member => member.Draft.PlayerIdentity.Nation == nation),
                    $"{nation}/{startId} must use the original roster slot and first-season schedule.");

                var (season, _) = Reload(league, league.OpeningDate);
                var firstDay = league.RegularFixtures[0].Date.Date;
                league.AdvanceAiMatchesThrough(firstDay);
                var first = league.GetDuePlayerFixture(firstDay, _ => false);
                Require(first?.CompetitionId == startId && !first.IsFriendly, $"{nation}/{startId} must offer the correct first official match.");
                var simulation = new ESportsClub.Simulation.LegacyFpsMatchSimulation(MatrixFpsInput(league, first, 529));
                var frame = simulation.Capture();
                for (int tick = 0; !frame.WinnerSide.HasValue && tick < 25000; tick++)
                {
                    simulation.AdvanceTick();
                    if (simulation.Rounds.Count > (frame.LastRound?.Round ?? 0))
                        frame = simulation.Capture();
                }
                Require(frame.WinnerSide.HasValue && league.TryRecordFpsMatch(first, 529, frame.FirstScore, frame.SecondScore),
                    "The advanced opening must settle a native FPS match.");
                var (firstReload, _) = Reload(league, firstDay);
                Require(firstReload.StartingLeagueId == startId &&
                    RetirementLineup(league).Select(member => (member.Id, member.Draft.PlayerIdentity.Name, member.Draft.PlayerIdentity.Nickname))
                        .SequenceEqual(RetirementLineup(firstReload).Select(member =>
                            (member.Id, member.Draft.PlayerIdentity.Name, member.Draft.PlayerIdentity.Nickname))) &&
                    firstReload.GetStandings(firstDay).SettledMatches == 6,
                    "Saving and loading the first round must preserve the selected league, lineup and settled fixtures.");

                // Start the season-control branch from the same registered roster without the native match outcome.
                var close = season.RegularSeasonEndDate;
                var summer = season.NextSeasonStartDate;
                if (startId == topId)
                    ValidateFpsRelegation(season, close, summer);
                else
                {
                    season.AdvanceAiMatchesThrough(close);
                    foreach (var round in season.RegularFixtures.Select(fixture => fixture.Date.Date).Distinct())
                        Require(season.TryRecordFpsMatch(season.GetDuePlayerFixture(round, _ => false), 529, 16, 10),
                            "The opening middle tier must settle each regular fixture.");
                    Require(season.GetNextSeasonMembership(close)?.LeagueId == topId,
                        "The opening middle-tier champion must promote directly to the top tier.");
                    InvokeRetirement(season, "AdvancePromotionThrough", summer.AddDays(-1));
                    Require(InvokeRetirement(season, "CaptureHigherOpeningPlayoffs", summer) is Array { Length: 2 },
                        "A direct promotion must keep the played AI playoffs in both divisions.");
                    var (promoted, _) = Reload(season, summer);
                    Require(promoted.GetEnrolledLeagueId(summer) == topId && promoted.StartingLeagueId == startId &&
                        promoted.GetNextSeasonFixtures(summer).Count == 132,
                        "The July checkpoint must preserve both the original start and the new registration.");
                }
                Debug.Log($"FPS advanced opening validated: {nation}/{startId}, original club {expectedClub}, first match, July and reload.");
            }

            var legacyConfig = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var legacy = new LegacyOpeningLeague(legacyConfig,
                new LegacyOpeningLeague.ClubIdentity("Old FPS Checkpoint", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang"), 1729, 1729);
            legacy.SelectLeague(legacyConfig.LeagueId);
            legacy.Reroll();
            var legacyEdits = legacy.CapturePlayerEdits();
            legacyEdits[0] = new LegacyOpeningLeague.PlayerEdit("LegacyPilot", "Alex", "Morgan", "CHN", "");
            Require(legacy.ApplyPlayerEdits(legacyEdits) == LegacyOpeningLeague.PlayerEditRejection.None,
                "The legacy checkpoint fixture must record an explicit roster edit.");
            legacy.ConfirmTeam();
            var checkpoint = InvokeRetirement(legacy, "CaptureCheckpoint", legacy.OpeningDate);
            var setup = (Array)checkpoint.GetType().GetField("setup").GetValue(checkpoint);
            var firstStep = setup.GetValue(0);
            firstStep.GetType().GetField("players").SetValue(firstStep, null);
            setup.SetValue(firstStep, 0);
            string json = System.Text.RegularExpressions.Regex.Replace(JsonUtility.ToJson(checkpoint), @"""selectedLeagueId"":[0-9]+,", "");
            Require(!json.Contains("selectedLeagueId"), "The compatibility fixture must omit the new setup field.");
            var olderSave = JsonUtility.FromJson(json, checkpoint.GetType());
            var (restored, _) = ((LegacyOpeningLeague, DateTime))InvokeRetirement(olderSave, "Restore");
            Require(restored.StartingLeagueId == legacyConfig.LeagueId &&
                RetirementLineup(legacy).Select(member => member.Id).SequenceEqual(RetirementLineup(restored).Select(member => member.Id)) &&
                RetirementLineup(restored)[0].Draft.PlayerIdentity.Nickname == "LegacyPilot",
                "Older level-two FPS checkpoints must replay roster setup from their saved league ID.");
            Debug.Log("FPS legacy opening checkpoint without a selection per setup step validated.");
        }

        public static void ValidateFps2019()
        {
            ValidateFpsPublicFreeAgent();
            ValidateContinuedFpsSeason(2019);
        }

        public static void ValidateFps2020To2023() => ValidateContinuedFpsSeason(2023);

        public static void ValidateFpsContinuingCareer() => ValidateContinuedFpsSeason(2025);

        private static void ValidateContinuedFpsSeason(int year, string nation = "CHN", string region = "Zhejiang")
        {
            var config = LegacyOpeningConfig.Load(nation, LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var league = new LegacyOpeningLeague(config,
                new LegacyOpeningLeague.ClubIdentity($"FPS {nation} {year} Test", "Manager", "1_1_1_1_1_1", nation, region), 1729, 1729);
            league.SelectLeague(config.LeagueId);
            league.ConfirmTeam();
            DateTime winter = new(year, 1, 1);
            DateTime summer = winter.AddDays(181);
            DateTime springClose = winter.AddDays(148);
            DateTime summerClose = summer.AddDays(148);
            DateTime finalDay = new(year, 12, 31);
            int middleLeague = config.LeagueId - 10, topLeague = config.LeagueId - 20;
            int springId = year * 1000000 + topLeague;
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

                if (year >= 2023 && day == league.NextSeasonStartDate)
                {
                    league = ValidateFpsPromotedMarket(league, day, middleLeague);
                }

                if (day == winter)
                {
                    var schedule = (System.Collections.Generic.IReadOnlyList<LegacyRegularSchedule.Fixture>)
                        InvokeRetirement(league, "GetActiveRegularFixtures", day);
                    Require(league.GetEnrolledLeagueId(day) == topLeague && schedule.Count == 132 && schedule[0].SeasonId == springId &&
                        schedule[0].Date == winter.AddDays(33).AddHours(8) && schedule[^1].Date.Date == springClose.AddDays(-1),
                        "The winter exchange must produce the original spring FPS schedule in the club's registered division.");
                }
                if (day == winter.AddDays(1))
                {
                    InvokeRetirement(league, "EarnCupPoints", 400);
                    var market = RetireProperty(league, "ContractMarket");
                    var offers = ((IEnumerable)InvokeRetirement(market, "Listings", day)).Cast<object>().ToArray();
                    var bought = year == 2018 ? BuyFpsListingFromMarket(league, day, market, offers) :
                        offers.FirstOrDefault(listing => (bool)InvokeRetirement(market, "TryBuy", listing, day));
                    Require(bought != null, "The winter transfer centre must sell an eligible player. " +
                        string.Join(", ", offers.Select(listing => InvokeRetirement(market, "TransferBlock", listing, day)).Distinct()));
                    acquired = ((LegacyOpeningLeague.LeagueMember)bought.GetType().GetField("Player", Internal).GetValue(bought)).Id;
                    (league, _) = Reload(league, day);
                    Require(((IEnumerable)RetireProperty(league, "AllPlayerMembers")).Cast<LegacyOpeningLeague.LeagueMember>()
                        .Any(player => player.Id == acquired),
                        "The January transfer must restore after reconstructing the club's new league.");
                    if (year is 2019 or 2025 || year == 2018 && config.Division != "AS")
                        ValidateFpsRelegation(Reload(league, day).League, springClose, summer);
                }
                if (day == springClose)
                {
                    AssertFpsCompletedTable(league, day, springId);
                    (league, _) = Reload(league, day);
                    AssertFpsCompletedTable(league, day, springId);
                }
                if (day == springClose.AddDays(7))
                    Require((DateTime)InvokeRetirement(league, "GetCalendarEndDate", day) == summer,
                        "The spring retirement report milestone must allow the player to reach the summer transfer window.");
                if (day == summer)
                {
                    var schedule = (System.Collections.Generic.IReadOnlyList<LegacyRegularSchedule.Fixture>)
                        InvokeRetirement(league, "GetActiveRegularFixtures", day);
                    Require(league.GetEnrolledLeagueId(day) == topLeague && schedule.Count == 132 && schedule[0].SeasonId == summerId &&
                        schedule[0].Date == summer.AddDays(33).AddHours(8) && schedule[^1].Date.Date == summerClose.AddDays(-1),
                        "The original summer double round-robin must use the registered clubs and kickoff dates.");
                }
                if (day == new DateTime(2020, 6, 30) || day == new DateTime(2024, 6, 30))
                {
                    (league, _) = Reload(league, day);
                    var leapSchedule = (System.Collections.Generic.IReadOnlyList<LegacyRegularSchedule.Fixture>)
                        InvokeRetirement(league, "GetActiveRegularFixtures", day);
                    var market = RetireProperty(league, "ContractMarket");
                    Require(leapSchedule.Count == 132 && leapSchedule[0].Date == new DateTime(day.Year, 8, 2, 8, 0, 0) &&
                        (DateTime?)InvokeRetirement(market, "WindowStart", day) == day,
                        "The original leap-year summer starts on ordinal 182 and must retain its own registration and window.");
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
            var membership = year switch
            {
                2018 => restored.GetSpring2019Membership(date),
                2019 => restored.GetSpring2020Membership(date),
                _ => (LegacyOpeningLeague.NextSeasonMembership?)InvokeRetirement(restored, "GetFollowingCareerMembership", date)
            };
            Require(deals.Length > 0 && (DateTime)InvokeRetirement(league, "GetCalendarEndDate", finalDay) == nextDay,
                "The career must settle the current windows and reach the following season registration.");
            Require(date == finalDay && membership is { } nextMembership && nextMembership.LeagueId == topLeague &&
                nextMembership.StartsOn == nextDay &&
                restored.PlayerClub.Nation == nation && restored.PlayerClub.Region == region &&
                ((IEnumerable)RetireProperty(restored, "AllPlayerMembers")).Cast<LegacyOpeningLeague.LeagueMember>()
                    .Any(player => player.Id == acquired) && ReserveDeals(restored).Length == ReserveDeals(league).Length,
                "The year-end checkpoint must replay both seasons, the January player signing and the AI transfers.");
            var seasons = HistoryItems(InvokeRetirement(restored, "GetTransferHistorySeasons", date)).ToArray();
            int priorSummer = (year - 1) * 1000000 + 1000 + (year == 2018 ? middleLeague : topLeague);
            Require(seasons.Select(season => (int)HistoryField(season, "Id")).SequenceEqual(new[] { priorSummer, springId, summerId }),
                "FPS must list the last three dated seasons in the transfer centre.");
            var winterTransfers = InvokeRetirement(restored, "GetTransferHistory", seasons[1]);
            Require(HistoryItems(HistoryField(winterTransfers, "Incoming"))
                .Any(item => ((LegacyOpeningLeague.LeagueMember)HistoryField(item, "Member")).Id == acquired),
                "The migrated FPS winter signing must appear in the matching transfer history season.");
            if (year >= 2023)
            {
                int firstYear = year == 2023 ? 2020 : 2024;
                for (int archived = firstYear; archived <= year; archived++)
                {
                    DateTime first = new(archived, 1, 1);
                    int season = archived * 1000000 + topLeague;
                    AssertFpsCompletedTable(restored, first.AddDays(148), season);
                    AssertFpsCompletedTable(restored, first.AddDays(329), season + 1000);
                }
                if (year == 2023)
                    Debug.Log("FPS 2020–2023 validation passed for eight completed seasons, 176 player matches, 880 AI matches and the 2024 registration.");
                else
                {
                    var (following, january) = Reload(restored, nextDay);
                    var firstFixture = following.GetNextPlayerFixture(january, _ => false);
                    Require(january == nextDay && firstFixture is { BestOf: 1 } && firstFixture.CompetitionId == topLeague &&
                        firstFixture.Date == nextDay.AddDays(33).AddHours(8),
                        "The January checkpoint must generate the following FPS schedule and preserve the club's registration.");
                    Debug.Log("FPS continuing career validation passed for 2024–2025, 88 player matches, 440 AI matches and the January 2026 checkpoint.");
                }
            }
            else
                Debug.Log($"FPS {nation} {year} validation passed for 44 player matches, 220 AI matches, a winter purchase and checkpoints across both seasons.");
        }

        private static LegacyOpeningLeague ValidateFpsPromotedMarket(LegacyOpeningLeague league, DateTime day, int middleLeague)
        {
            Require(league.GetEnrolledLeagueId(day) == middleLeague &&
                (int)InvokeRetirement(league, "PublicMarketGrade", day) != (int)InvokeRetirement(league, "PublicMarketGrade", league.OpeningDate),
                "The first summer window must follow the promoted club's change of grade.");
            var market = RetireProperty(league, "Recruitment");
            var choice = Activator.CreateInstance(market.GetType().GetNestedType("Choice", System.Reflection.BindingFlags.NonPublic),
                Internal, null, new object[] { 3, 0, 0, 0 }, null);
            var candidates = HistoryItems(InvokeRetirement(market, "Market", day)).ToArray();
            Require(candidates.Length > 0 && candidates.All(candidate => (int)HistoryField(candidate, "Sequence") >= 40000000),
                "The promoted club must see newly separated upper-grade candidates.");
            var bought = candidates.FirstOrDefault(candidate => (bool)InvokeRetirement(market, "TrySign", candidate, day, choice));
            Require(bought != null, "The new tier's public candidates must support an ordinary player signing.");
            int sequence = (int)HistoryField(bought, "Sequence");
            int memberId = (int)InvokeRetirement(league, "RecruitedMemberId", sequence);
            var (restored, restoredDay) = Reload(league, day);
            Require(restoredDay == day && restored.GetEnrolledLeagueId(day) == middleLeague &&
                HistoryItems(RetireProperty(restored, "AllPlayerMembers")).Cast<LegacyOpeningLeague.LeagueMember>()
                    .Any(member => member.Id == memberId) &&
                HistoryItems(InvokeRetirement(RetireProperty(restored, "Recruitment"), "Market", day))
                    .All(candidate => (int)HistoryField(candidate, "Sequence") != sequence),
                "A save on the first promoted day must restore the right tier and its newly signed free agent.");
            return restored;
        }

        private static object BuyFpsListingFromMarket(LegacyOpeningLeague league, DateTime day, object market, object[] offers)
        {
            int index = Array.FindIndex(offers, row => ((string)InvokeRetirement(market, "TransferBlock", row, day)).Length == 0);
            Require(index >= 0, "The FPS market needs an eligible listing to validate its purchase controls.");
            var canvas = new GameObject("FPS Listed Transfer Test", typeof(RectTransform), typeof(Canvas));
            try
            {
                var assembly = typeof(LegacyOpeningLeague).Assembly;
                var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                Action idle = () => { };
                int purchases = 0;
                var listedView = Activator.CreateInstance(assembly.GetType("ESportsClub.Club.LegacyOpeningContractMarketView", true),
                    Internal, null, new object[] { canvas.transform, font, (Action)(() => purchases++), idle }, null);
                Action showListings = () => InvokeRetirement(listedView, "Show", league, day, false);
                var freeView = Activator.CreateInstance(assembly.GetType("ESportsClub.Club.LegacyOpeningFreeMarketView", true),
                    Internal, null, new object[] { canvas.transform, font, idle, idle, showListings, idle }, null);
                InvokeRetirement(freeView, "Show", league, day);
                Button ButtonNamed(string name) => canvas.GetComponentsInChildren<Button>().Single(button => button.name == name);
                var open = ButtonNamed("Open Listed Transfers");
                Require(open.IsInteractable(), "The FPS free market must let the player enter the listed transfer market.");
                open.onClick.Invoke();
                int pageSize = canvas.GetComponentsInChildren<Button>().Count(button => button.name == "Contract Candidate");
                Require(pageSize > 0, "The FPS transfer market must display the active listings.");
                for (int page = 0; page < index / pageSize; page++)
                    ButtonNamed("Next Contract Page").onClick.Invoke();
                var rowButton = canvas.GetComponentsInChildren<Button>().Where(button => button.name == "Contract Candidate")
                    .ElementAt(index % pageSize);
                rowButton.onClick.Invoke();
                Require(purchases == 0 && !canvas.GetComponentsInChildren<Button>().Any(button => button.name == "Confirm Contract Transaction"),
                    "Inspecting an FPS listing cannot trigger payment.");
                ButtonNamed("Back To Listing").onClick.Invoke();
                var confirm = ButtonNamed("Confirm Contract Transaction");
                Require(confirm.IsInteractable(), "An eligible player must be purchasable from the FPS contract screen.");
                confirm.onClick.Invoke();
                Require(purchases == 1 && !((IEnumerable)InvokeRetirement(market, "Listings", day)).Cast<object>().Contains(offers[index]),
                    "Confirming the transfer must remove the purchased listing and refresh the career checkpoint once.");
                return offers[index];
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(canvas);
            }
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

        private static void ValidateFpsRelegation(LegacyOpeningLeague league, DateTime springClose, DateTime summerStart)
        {
            int topLeague = league.GetEnrolledLeagueId(springClose);
            int middleLeague = topLeague + 10;
            league.AdvanceAiMatchesThrough(springClose);
            var rivals = league.GetStandings(springClose).Rows.Where(row => !row.IsPlayer)
                .OrderByDescending(row => row.Wins).ToArray();
            var regular = (System.Collections.Generic.IReadOnlyList<LegacyRegularSchedule.Fixture>)
                InvokeRetirement(league, "GetActiveRegularFixtures", springClose);
            var rounds = regular.Select(fixture => fixture.Date.Date).Distinct().ToArray();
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
                playoff is { IsRelegationPlayoff: true, BestOf: 1 } && playoff.CompetitionId == topLeague &&
                playoff.Date == springClose.AddDays(2).AddHours(8),
                "Reload must offer the original top-flight spring relegation playoff to the eleventh-place club.");
            Require(restored.TryRecordFpsMatch(playoff, 530, 13, 16), "The scheduled relegation playoff must accept the BO1 result.");
            DateTime retirement = playoff.Date.Date.AddDays(3);
            restored.AdvanceAiMatchesThrough(retirement);
            var (membership, _) = ((LegacyOpeningLeague.NextSeasonMembership?, LegacyOpeningLeague.PlayerFixture))
                InvokeRetirement(restored, "GetFpsPostseason", springClose, retirement);
            Require((bool)InvokeRetirement(restored, "IsRetirementWindow", retirement, 3) &&
                membership is { } relegated && relegated.LeagueId == middleLeague && relegated.StartsOn == summerStart,
                "The spring playoff must trigger its retirement date and put the losing club in the lower division.");
            var (summer, _) = Reload(restored, summerStart);
            var fixture = summer.GetNextPlayerFixture(summerStart, _ => false);
            Require(fixture?.CompetitionId == middleLeague && fixture.Date == summerStart.AddDays(33).AddHours(8),
                "A July checkpoint must start the summer schedule with the new registered division.");
            var (historicalMembership, _) = ((LegacyOpeningLeague.NextSeasonMembership?, LegacyOpeningLeague.PlayerFixture))
                InvokeRetirement(summer, "GetFpsPostseason", springClose, summerStart);
            Require(Nullable.Equals(historicalMembership, membership), "Historical standings must still show the selected season's exchange.");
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
