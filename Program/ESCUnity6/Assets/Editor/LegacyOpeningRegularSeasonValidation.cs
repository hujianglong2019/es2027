using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace ESportsClub.Editor
{
    internal static class LegacyOpeningRegularSeasonValidation
    {
        private const BindingFlags Internal = BindingFlags.Instance | BindingFlags.NonPublic;

        internal static IEnumerator Run()
        {
            var league = CreateLeague();

            var finalMatchDay = league.RegularSeasonEndDate.AddDays(-1);
            Require(league.RegularSeasonEndDate == new DateTime(2017, 5, 29) &&
                GetSeasonResult(league, league.GetStandings(league.RegularSeasonEndDate)) == null,
                "An incomplete schedule must not award a regular-season result.");

            foreach (var round in league.RegularFixtures.Select(fixture => fixture.Date.Date).Distinct())
            {
                Require(league.AdvanceAiMatchesThrough(round) == 5 && league.AdvanceAiMatchesThrough(round) == 0,
                    "Each regular-season matchday must settle five AI fixtures exactly once.");
                var draft = league.CreateDueMobaDraft(round, _ => false);
                draft.PassRemainingTurns();
                int seed = 17729 + draft.Fixture.RegularFixture.Value.RoundIndex;
                var random = new Random(seed);
                while (!draft.IsComplete)
                    draft.AdvanceAutomatic(random);

                var input = draft.CreateMatchInput(seed);
                LegacyOpeningMobaMatchRunResult? completed = null;
                var match = LegacyMobaNativeRunner.Run(input, result => completed = result);
                while (match.MoveNext()) { }
                Require(completed is { } result && result.Clock.Result.HasValue && result.Statistics != null &&
                    league.TryRecordMobaResult(input, result.Clock, result.Player, result.Opponent, result.Statistics),
                    $"Player BO1 on {round:yyyy-MM-dd} must finish and settle with a scorecard.");
                yield return null;
            }

            var standings = league.GetStandings(finalMatchDay);
            Require(standings.SettledMatches == 132 && standings.SettledAiMatches == 110 &&
                standings.Rows.All(row => row.Played == 22) && GetSeasonResult(league, standings) == null,
                "All 132 regular fixtures must count, and qualification must wait for the original settlement day.");

            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var prefab = Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main");
            var home = Object.Instantiate(prefab, host.transform, false);
            try
            {
                var homeType = typeof(LegacyOpeningHomeView);
                homeType.GetMethod("Show", Internal).Invoke(home, new object[] { league, finalMatchDay });
                var date = homeType.GetProperty("CurrentDate", Internal);
                DateTime CurrentDate() => (DateTime)date.GetValue(home);
                var advance = (Button)typeof(LegacyOpeningHomeView)
                    .GetField("continueButton", Internal).GetValue(home);
                advance.onClick.Invoke();
                double deadline = Time.realtimeSinceStartupAsDouble + 5;
                while ((!advance.IsInteractable() || CurrentDate() == finalMatchDay) &&
                    Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                Require(CurrentDate() == league.RegularSeasonEndDate && advance.IsInteractable(),
                    "The home screen must advance one more day after the last game and expose the results.");

                ((Button)homeType.GetField("dateButton", Internal).GetValue(home)).onClick.Invoke();
                var resultLabel = home.transform.Find("Club Schedule/Schedule Panel/League Standings/Regular Season Result");
                var finalDay = CurrentDate();
                var finalTable = league.GetStandings(finalDay);
                var final = GetSeasonResult(league, finalTable);
                int playerRank = finalTable.Rows.Single(row => row.IsPlayer).Rank;
                var expected = playerRank switch
                {
                    1 => LegacyOpeningLeague.PromotionQualification.Direct,
                    2 => LegacyOpeningLeague.PromotionQualification.Playoff,
                    _ => LegacyOpeningLeague.PromotionQualification.None
                };
                Require(final.HasValue && final.Value.PlayerRank == playerRank && final.Value.Qualification == expected &&
                    resultLabel != null && resultLabel.gameObject.activeInHierarchy,
                    "The final standings must show the earned qualification from the original league rules.");

                var checkpoint = typeof(LegacyOpeningLeague).GetMethod("CaptureCheckpoint", Internal)
                    .Invoke(league, new object[] { finalDay });
                var saved = JsonUtility.FromJson(JsonUtility.ToJson(checkpoint), checkpoint.GetType());
                var (resumed, resumedDay) = ((LegacyOpeningLeague, DateTime))checkpoint.GetType()
                    .GetMethod("Restore", Internal).Invoke(saved, null);
                var restoredTable = resumed.GetStandings(resumedDay);
                var restoredResult = GetSeasonResult(resumed, restoredTable);
                Require(resumedDay == finalDay && restoredTable.SettledMatches == 132 &&
                    restoredTable.Rows.Select(row => (row.TeamId, row.Points)).SequenceEqual(finalTable.Rows.Select(row => (row.TeamId, row.Points))) &&
                    restoredResult.HasValue && restoredResult.Value.PlayerRank == playerRank && restoredResult.Value.Qualification == expected,
                    "Reload must keep the season finale, final points and qualification.");
                var nextStart = new DateTime(2017, 7, 1);
                Require(resumed.NextSeasonStartDate == nextStart && resumed.GetEnrolledLeagueId(finalDay) == 231,
                    "The new entry must only take effect at the next original season start.");
                var membership = resumed.GetNextSeasonMembership(nextStart);
                Require(membership.HasValue && membership.Value.StartsOn == nextStart &&
                    membership.Value.LeagueId == resumed.GetEnrolledLeagueId(nextStart),
                    "A settled season must provide an effective July 1 league identity.");
                if (expected == LegacyOpeningLeague.PromotionQualification.Direct)
                    Require(membership.Value.LeagueId == 221 && membership.Value.ReplacedClubId is >= 1020 and <= 1031,
                        "Direct promotion must take the original higher division's relegated slot.");
                var nextCheckpoint = typeof(LegacyOpeningLeague).GetMethod("CaptureCheckpoint", Internal)
                    .Invoke(resumed, new object[] { nextStart });
                var nextSave = JsonUtility.FromJson(JsonUtility.ToJson(nextCheckpoint), nextCheckpoint.GetType());
                var (nextReload, nextDay) = ((LegacyOpeningLeague, DateTime))nextSave.GetType()
                    .GetMethod("Restore", Internal).Invoke(nextSave, null);
                Require(nextDay == nextStart && nextReload.GetEnrolledLeagueId(nextDay) == membership.Value.LeagueId &&
                    nextReload.GetNextSeasonMembership(nextDay)?.ReplacedClubId == membership.Value.ReplacedClubId,
                    "Reload must preserve the resolved league entry and the actual replaced club.");
                if (membership.Value.LeagueId == 231)
                {
                    var summer = ValidateSummerSeason(home, advance, nextReload, nextDay);
                    while (summer.MoveNext())
                        yield return summer.Current;
                }
                Debug.Log($"Complete regular season passed: 22 native player BO1s, 110 AI fixtures, final rank {playerRank} ({expected}), next league {membership.Value.LeagueId}.");
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
            var routes = ValidatePromotionRoutes();
            while (routes.MoveNext())
                yield return routes.Current;
        }

        private static IEnumerator ValidateSummerSeason(LegacyOpeningHomeView home, Button advance, LegacyOpeningLeague league, DateTime nextDay)
        {
            int leagueId = league.GetEnrolledLeagueId(nextDay);
            var schedule = league.GetNextSeasonFixtures(nextDay);
            int playerId = league.GetStandings(league.RegularSeasonEndDate).Rows.Single(row => row.IsPlayer).TeamId;
            int slotId = league.Teams.Single(team => team.Id == playerId).OriginalSlotClubId;
            Require(schedule.Count == 132 && schedule[0].Date == new DateTime(2017, 8, 3, 11, 0, 0) &&
                schedule[^1].Date == new DateTime(2017, 11, 25, 11, 0, 0) &&
                schedule[0].SeasonId % 1000 == leagueId &&
                schedule.Count(fixture => fixture.ScheduledClub1Id == slotId || fixture.ScheduledClub2Id == slotId) == 22 &&
                schedule.SequenceEqual(league.GetSummerRegularFixtures(leagueId, nextDay)),
                "The active summer schedule must use all original dates and the player's actual signed league.");
            var augustRound = schedule[0].Date.Date;
            var historical = league.GetStandings(league.RegularSeasonEndDate);
            var summerOpening = league.GetStandings(nextDay);
            Require(summerOpening.SeasonId == schedule[0].SeasonId && historical.SeasonId != summerOpening.SeasonId &&
                summerOpening.SettledMatches == 0 && summerOpening.Rows.All(row => row.Points == 0) &&
                league.GetNextPlayerFixture(nextDay, _ => false)?.Date.Date == augustRound,
                "The new season must start with new standings and expose the first fixture from July 1.");

            var homeType = typeof(LegacyOpeningHomeView);
            var date = homeType.GetProperty("CurrentDate", Internal);
            var dateButton = (Button)homeType.GetField("dateButton", Internal).GetValue(home);
            homeType.GetMethod("Show", Internal).Invoke(home, new object[] { league, nextDay });
            home.SetMobaMatchRunner(LegacyMobaNativeRunner.Run);
            dateButton.onClick.Invoke();
            var panel = home.transform.Find("Club Schedule/Schedule Panel");
            panel.Find("Next Month").GetComponent<Button>().onClick.Invoke();
            Require(panel.Find("Schedule Title").GetComponent<Text>().text == "次季赛程" &&
                panel.Find("Days").GetComponentsInChildren<Text>().Any(label => label.text == "11:00 · 联赛第 1 轮"),
                "The club calendar must display the active August dates and times.");
            panel.Find("Close Schedule").GetComponent<Button>().onClick.Invoke();

            advance.onClick.Invoke();
            var julyEnd = new DateTime(2017, 7, 31);
            double deadline = Time.realtimeSinceStartupAsDouble + 18;
            while ((!advance.IsInteractable() || (DateTime)date.GetValue(home) != julyEnd) &&
                Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            var mailbox = home.GetComponentInChildren<LegacyOpeningMailbox>();
            Require((DateTime)date.GetValue(home) == julyEnd && mailbox != null,
                "Continuing from July 1 must reach the July payroll before the next fixture.");
            mailbox.GetComponentsInChildren<Button>().Single(button => button.name == "Confirm Payroll").onClick.Invoke();
            advance.onClick.Invoke();
            deadline = Time.realtimeSinceStartupAsDouble + 8;
            while (home.GetComponentInChildren<LegacyOpeningMobaOverview>() == null && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            var fixture = league.GetDuePlayerFixture(augustRound, _ => false);
            var roundAi = league.GetAiFixturesOn(augustRound).ToArray();
            Require(fixture != null && (DateTime)date.GetValue(home) == augustRound &&
                league.GetStandings(augustRound).SettledMatches == 5 && roundAi.Length == 5 &&
                roundAi.All(match => league.GetAiResult(match) != null) && league.AdvanceAiMatchesThrough(augustRound) == 0,
                "August 3 must open the player's fixture and settle the five distinct AI fixtures exactly once.");
            if (leagueId == 221)
            {
                var pregame = home.GetComponentInChildren<LegacyOpeningMobaOverview>();
                var competition = (Text)typeof(LegacyOpeningMobaOverview).GetField("competition", Internal).GetValue(pregame);
                Require(competition.text == "中国区甲级联赛MOBA" && fixture.CompetitionId == 221,
                    "The first promoted fixture must show and use the original 221 competition.");
            }
            StartNativeMatch(home, 81729);
            deadline = Time.realtimeSinceStartupAsDouble + 30;
            while (home.IsMobaMatchRunning && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;

            var result = league.GetMobaResult(fixture);
            var scorecard = home.transform.Find("MOBA Result/Result Panel");
            var firstTable = league.GetStandings(augustRound);
            Require(result?.Statistics != null && scorecard?.gameObject.activeInHierarchy == true &&
                firstTable.SettledMatches == 6 && firstTable.Rows.All(row => row.Played == 1) &&
                firstTable.Rows.Sum(row => row.Points) == 18 &&
                historical.Rows.SequenceEqual(league.GetStandings(league.RegularSeasonEndDate).Rows),
                "The native match must open its scorecard, update only summer points and preserve the spring standings.");
            scorecard.Find("Close MOBA Result").GetComponent<Button>().onClick.Invoke();
            var (restored, restoredDay) = Reload(league, augustRound);
            var restoredFixture = (LegacyOpeningLeague.PlayerFixture)typeof(LegacyOpeningLeague)
                .GetMethod("GetScheduledPlayerFixture", Internal).Invoke(restored, new object[] { restoredDay });
            Require(restoredDay == augustRound && restored.GetDuePlayerFixture(restoredDay, _ => false) == null &&
                restored.GetMobaResult(restoredFixture)?.WinnerSide == result.WinnerSide &&
                firstTable.Rows.SequenceEqual(restored.GetStandings(restoredDay).Rows) &&
                roundAi.All(match => restored.GetAiResult(match)?.WinnerSide == league.GetAiResult(match).WinnerSide) &&
                historical.Rows.SequenceEqual(restored.GetStandings(restored.RegularSeasonEndDate).Rows),
                "Reload must preserve both seasons and the distinct player and AI results from August 3.");
            int[] otherDivisions = new[] { 211, 221, 231 }.Where(id => id != leagueId).ToArray();
            foreach (int other in otherDivisions)
            {
                var openingTable = restored.GetSummerStandings(other, nextDay);
                var roundTable = restored.GetSummerStandings(other, augustRound);
                var otherRound = restored.GetSummerRegularFixtures(other, restoredDay).Take(6).ToArray();
                Require(openingTable.SettledMatches == 0 && roundTable.SettledMatches == 6 &&
                    roundTable.SettledAiMatches == 6 && roundTable.Rows.All(row => !row.IsPlayer && row.Played == 1) &&
                    otherRound.All(match => restored.GetAiResult(match)?.WinnerSide == league.GetAiResult(match)?.WinnerSide &&
                        restored.GetAiResult(match) != null),
                    "Both AI leagues must have six played matches and no player club after the first round and reload.");
            }
            foreach (var match in roundAi)
            {
                var spring = league.RegularFixtures[match.MatchId];
                Require(spring.SeasonId != match.SeasonId &&
                    restored.GetAiResult(spring)?.WinnerSide == league.GetAiResult(spring)?.WinnerSide,
                    "Matching game IDs in spring and summer must not overwrite each other's AI results.");
            }

            foreach (var round in schedule.Select(match => match.Date.Date).Distinct().Skip(1))
            {
                Require(restored.AdvanceAiMatchesThrough(round) == 5 && restored.AdvanceAiMatchesThrough(round) == 0,
                    "Every summer round must settle its five AI matches once.");
                var draft = restored.CreateDueMobaDraft(round, _ => false);
                draft.PassRemainingTurns();
                int seed = 81729 + draft.Fixture.RegularFixture.Value.RoundIndex;
                var random = new Random(seed);
                while (!draft.IsComplete)
                    draft.AdvanceAutomatic(random);
                var input = draft.CreateMatchInput(seed);
                LegacyOpeningMobaMatchRunResult? completed = null;
                var match = LegacyMobaNativeRunner.Run(input, runResult => completed = runResult);
                while (match.MoveNext()) { }
                Require(completed is { } finish && finish.Statistics != null &&
                    restored.TryRecordMobaResult(input, finish.Clock, finish.Player, finish.Opponent, finish.Statistics),
                    $"The native summer fixture on {round:yyyy-MM-dd} must settle with a scorecard.");
                yield return null;
            }
            var finalMatchDay = schedule[^1].Date.Date;
            var close = finalMatchDay.AddDays(1);
            homeType.GetMethod("Show", Internal).Invoke(home, new object[] { restored, finalMatchDay });
            advance.onClick.Invoke();
            deadline = Time.realtimeSinceStartupAsDouble + 8;
            while ((DateTime)date.GetValue(home) != close && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            var (finalReload, finalDate) = Reload(restored, close);
            var finalTable = finalReload.GetStandings(finalDate);
            Require((DateTime)date.GetValue(home) == close && finalDate == close && finalTable.SettledMatches == 132 &&
                finalTable.SettledAiMatches == 110 && finalTable.Rows.All(row => row.Played == 22) &&
                finalTable.Rows.SequenceEqual(restored.GetStandings(close).Rows) &&
                finalReload.GetNextPlayerFixture(finalDate, _ => false) == null,
                "The summer calendar must close with all 132 fixtures persisted and keep the actual final standings.");
            foreach (int other in otherDivisions)
            {
                var companion = finalReload.GetSummerStandings(other, finalDate);
                var worldFixtures = finalReload.GetSummerRegularFixtures(other, finalDate);
                Require(companion.SettledMatches == 132 && companion.SettledAiMatches == 132 &&
                    companion.Rows.All(row => row.Played == 22 && !row.IsPlayer) &&
                    companion.Rows.SequenceEqual(restored.GetSummerStandings(other, close).Rows) &&
                    worldFixtures.All(match => finalReload.GetAiResult(match)?.WinnerSide == restored.GetAiResult(match)?.WinnerSide &&
                        finalReload.GetAiResult(match) != null),
                    "Each background summer league must persist its 132 results and final standings.");
            }
            Debug.Log($"Domestic summer world passed with active {leagueId}: 264 other-division AI results and both final tables persisted.");
            Debug.Log($"Summer division {leagueId} passed: July payroll, August 3 native player and five AI matches, 22 native BO1s and 110 AI fixtures, November 26 close and two-season reload.");
        }

        private static void StartNativeMatch(LegacyOpeningHomeView home, int seed)
        {
            var pregame = home.GetComponentInChildren<LegacyOpeningMobaOverview>();
            Require(pregame != null, "The available fixture must open the original pregame.");
            var prepare = (Button)typeof(LegacyOpeningMobaOverview).GetField("startMatch", Internal).GetValue(pregame);
            for (int i = 0; i < 3; i++)
            {
                Require(prepare.IsInteractable(), "The pregame must advance to draft.");
                prepare.onClick.Invoke();
            }
            var board = home.GetComponentInChildren<LegacyOpeningMobaDraftBoard>();
            Require(board != null, "The fixture must have both draft lineups.");
            typeof(LegacyOpeningMobaDraftBoard).GetField("random", Internal).SetValue(board, new Random(seed));
            var draft = (LegacyOpeningMobaDraft)typeof(LegacyOpeningMobaDraftBoard).GetField("draft", Internal).GetValue(board);
            typeof(LegacyOpeningMobaDraft).GetField("simulationSeed", Internal).SetValue(draft, seed);
            var start = (Button)typeof(LegacyOpeningMobaDraftBoard).GetField("pass", Internal).GetValue(board);
            start.onClick.Invoke();
            Require(start.IsInteractable(), "Completing the draft must enable the native match.");
            start.onClick.Invoke();
        }

        private static void ValidateSummerWorldRosters(LegacyOpeningLeague league, DateTime july)
        {
            var lower = league.GetPromotionExchanges(july);
            var upper = league.GetUpperPromotionExchanges(july);
            var allClubs = new HashSet<int>();
            var playoff = (LegacyOpeningAiMatchResult)typeof(LegacyOpeningLeague).GetMethod("GetUpperPromotionPlayoffResult", Internal)
                .Invoke(league, new object[] { july });
            Require(upper.Count == (playoff.WinnerSide == 1 ? 2 : 1) &&
                upper[0] is { IsPlayoff: false, LowerClubId: >= 1020 and <= 1031, UpperClubId: >= 1000 and <= 1011 } &&
                playoff.Fixture.Date == new DateTime(2017, 5, 31, 11, 0, 0) &&
                playoff.Fixture.MatchType == 1 && playoff.Fixture.SeasonId % 1000 == 211 &&
                (upper.Count == 1 || upper[1] is { IsPlayoff: true } &&
                upper[1].LowerClubId == playoff.Fixture.ScheduledClub2Id &&
                upper[1].UpperClubId == playoff.Fixture.ScheduledClub1Id),
                "Only the actual 221 versus 211 playoff winner may add a second exchange.");

            for (int level = 2; level <= 4; level++)
            {
                var division = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, level, LegacyOpeningConfig.Finance.Normal);
                var swaps = level switch
                {
                    2 => lower.Select(pair => (pair.LowerClubId, pair.UpperClubId)),
                    3 => lower.Select(pair => (pair.UpperClubId, pair.LowerClubId))
                        .Concat(upper.Select(pair => (pair.LowerClubId, pair.UpperClubId))),
                    _ => upper.Select(pair => (pair.UpperClubId, pair.LowerClubId))
                };
                var bySlot = swaps.ToDictionary(pair => pair.Item1, pair => pair.Item2);
                int[] expected = division.ClubSlots.Reverse().Select(club =>
                    bySlot.TryGetValue(club.ClubId, out int incoming) ? incoming : club.ClubId).ToArray();
                var fixtures = league.GetSummerRegularFixtures(division.LeagueId, july);
                var roster = fixtures.Take(6).SelectMany(fixture => new[]
                    { (fixture.Team1Index, fixture.ScheduledClub1Id), (fixture.Team2Index, fixture.ScheduledClub2Id) })
                    .OrderBy(slot => slot.Item1).Select(slot => slot.Item2).ToArray();
                var cupTeams = (IEnumerable<LegacyOpeningLeague.LeagueTeam>)typeof(LegacyOpeningLeague)
                    .GetMethod("GetCupDomesticTeams", Internal).Invoke(league, new object[] { level, july });
                Require(fixtures.Count == 132 && fixtures.All(fixture => fixture.SeasonId % 1000 == division.LeagueId) &&
                    roster.SequenceEqual(expected) && roster.All(allClubs.Add) &&
                    cupTeams.Select(team => team.OriginalSlotClubId).SequenceEqual(expected),
                    "Summer league and cup signups must use the exchanged original slots with no repeated clubs.");
            }
            Require(allClubs.Count == 36, "The same 36 real domestic clubs must fill all three summer divisions.");
        }

        private static IEnumerator ValidatePromotionRoutes()
        {
            var direct = CreateLeague();
            SettleControlledRegularSeason(direct, false);
            var closing = direct.RegularSeasonEndDate;
            var july = direct.NextSeasonStartDate;
            var champion = direct.GetNextSeasonMembership(closing);
            var exchanges = direct.GetPromotionExchanges(july);
            var (directReload, directDay) = Reload(direct, july);
            Require(champion.HasValue && champion.Value.LeagueId == 221 &&
                champion.Value.ReplacedClubId is >= 1020 and <= 1031 && direct.GetEnrolledLeagueId(closing) == 231 &&
                directDay == july && directReload.GetEnrolledLeagueId(july) == 221 &&
                exchanges.SequenceEqual(directReload.GetPromotionExchanges(july)) && exchanges.Count is 1 or 2 &&
                !exchanges[0].IsPlayoff && exchanges[0].UpperClubId == champion.Value.ReplacedClubId &&
                typeof(LegacyOpeningLeague).GetMethod("CapturePromotionAiPlayoff", Internal)
                    .Invoke(directReload, new object[] { july }) is Array { Length: 1 },
                "The real relegated slot and the AI playoff must determine the exchange and survive reload.");

            var upper = direct.GetUpperPromotionExchanges(july);
            var (oldDirectReload, oldDirectDay) = Reload(direct, july, withoutTopLeague: true);
            var (worldReload, worldDay) = Reload(direct, july);
            Require(oldDirectDay == july && worldDay == july &&
                oldDirectReload.GetEnrolledLeagueId(july) == 221 &&
                upper.SequenceEqual(oldDirectReload.GetUpperPromotionExchanges(july)) &&
                upper.SequenceEqual(worldReload.GetUpperPromotionExchanges(july)) &&
                typeof(LegacyOpeningLeague).GetMethod("CaptureTopPromotionAiPlayoff", Internal)
                    .Invoke(worldReload, new object[] { july }) is Array { Length: 1 } &&
                typeof(LegacyOpeningLeague).GetMethod("CaptureTopLeague", Internal)
                    .Invoke(worldReload, new object[] { july }) is Array { Length: 132 },
                "New and legacy July saves must rebuild the same top-tier exchanges and fixture identities.");
            ValidateSummerWorldRosters(worldReload, july);

            var runnerUp = CreateLeague();
            SettleControlledRegularSeason(runnerUp, true);
            var date = new DateTime(2017, 5, 31);
            var fixture = runnerUp.GetDuePlayerFixture(date, _ => false);
            Require(fixture is { IsPromotionPlayoff: true, IsFriendly: false, BestOf: 1, CompetitionId: 221 } &&
                fixture.Team2Id is >= 1020 and <= 1031 && fixture.Date == date.AddHours(11) &&
                runnerUp.GetNextSeasonMembership(date) == null && runnerUp.GetPromotionExchanges(date).Count == 0,
                "The runner-up must await the real 221 relegation opponent in the original May 31 BO1.");
            var (league, restoredDay) = Reload(runnerUp, closing);
            Require(restoredDay == closing && league.GetDuePlayerFixture(date, _ => false)?.Team2Id == fixture.Team2Id,
                "Reload must preserve the unresolved playoff opponent.");
            fixture = league.GetDuePlayerFixture(date, _ => false);

            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), host.transform, false);
            try
            {
                var homeType = typeof(LegacyOpeningHomeView);
                homeType.GetMethod("Show", Internal).Invoke(home, new object[] { league, closing });
                home.SetMobaMatchRunner(LegacyMobaNativeRunner.Run);
                var advance = (Button)homeType.GetField("continueButton", Internal).GetValue(home);
                advance.onClick.Invoke();
                double deadline = Time.realtimeSinceStartupAsDouble + 8;
                while ((!advance.IsInteractable() || home.GetComponentInChildren<LegacyOpeningMailbox>() == null) &&
                    Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                var mailbox = home.GetComponentInChildren<LegacyOpeningMailbox>();
                Require((DateTime)homeType.GetProperty("CurrentDate", Internal).GetValue(home) == date &&
                    mailbox != null && !home.TryShowMatchDay(date, _ => false),
                    "The May 31 payroll must pause the playoff before kickoff.");
                var pay = mailbox.GetComponentsInChildren<Button>().Single(button => button.name == "Confirm Payroll");
                Require(pay.IsInteractable(), "May payroll payment must be accessible.");
                pay.onClick.Invoke();
                advance.onClick.Invoke();

                StartNativeMatch(home, 88221);
                deadline = Time.realtimeSinceStartupAsDouble + 30;
                while (home.IsMobaMatchRunning && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;

                var played = league.GetMobaResult(fixture);
                Require(!home.IsMobaMatchRunning && played != null && played.Statistics != null &&
                    home.transform.Find("MOBA Result/Result Panel")?.gameObject.activeInHierarchy == true &&
                    league.GetStandings(date).SettledMatches == 132,
                    "The actual scorecard must open without adding a regular-season fixture.");
                int expected = played.WinnerTeamId == fixture.Team1Id ? 221 : 231;
                var (restored, resumed) = Reload(league, july);
                var restoredFixture = (LegacyOpeningLeague.PlayerFixture)typeof(LegacyOpeningLeague)
                    .GetMethod("GetScheduledPlayerFixture", Internal).Invoke(restored, new object[] { date });
                var restoredResult = restored.GetMobaResult(restoredFixture);
                Require(resumed == july && restored.GetEnrolledLeagueId(july) == expected &&
                    restoredResult.WinnerTeamId == played.WinnerTeamId && restoredResult.Statistics != null &&
                    restored.GetPromotionExchanges(july).Count == (expected == 221 ? 2 : 1),
                    "The actual playoff winner, scorecard and July registration must survive reload.");
                Debug.Log($"Promotion routes passed: direct to 221, settled AI playoff, paid May 31 payroll, native BO1 versus {fixture.Team2Id}, winner {played.WinnerTeamId}, July league {expected}.");
                var summer = ValidateSummerSeason(home, advance, oldDirectReload, july);
                while (summer.MoveNext())
                    yield return summer.Current;
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
        }

        private static LegacyOpeningLeague CreateLeague()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, identity, gameSeed: 17729, unitySeed: 38467);
            league.SelectLeague(config.LeagueId);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            league.ConfirmTeam();
            return league;
        }

        private static void SettleControlledRegularSeason(LegacyOpeningLeague league, bool runnerUp)
        {
            var closing = league.RegularSeasonEndDate;
            var rounds = league.RegularFixtures.Select(fixture => fixture.Date.Date).Distinct().ToArray();
            league.AdvanceAiMatchesThrough(closing);
            var leaders = league.GetStandings(closing).Rows.Where(row => !row.IsPlayer).OrderByDescending(row => row.Wins).ToArray();
            int[] losses = new int[leaders.Length];
            if (runnerUp)
            {
                // Control only regular-season outcomes to reach the runner-up branch. The playoff runs the real simulator.
                int wins = leaders[0].Wins + 1;
                int remaining = rounds.Length - wins - 2;
                losses[0] = 2;
                for (int i = 1; i < leaders.Length; i++)
                {
                    losses[i] = Math.Min(remaining, Math.Min(2, wins - leaders[i].Wins));
                    remaining -= losses[i];
                }
                Require(remaining == 0, "The test can reach second place while preserving all AI results.");
            }
            foreach (var round in rounds)
            {
                var draft = league.CreateDueMobaDraft(round, _ => false);
                draft.PassRemainingTurns();
                var random = new Random(draft.Fixture.Team2Id);
                while (!draft.IsComplete)
                    draft.AdvanceAutomatic(random);
                int index = Array.FindIndex(leaders, rival => rival.TeamId == draft.Fixture.Team2Id);
                bool win = losses[index] == 0;
                if (!win)
                    losses[index]--;
                var clock = new LegacyMobaMatchClock(false);
                clock.BeginTick(!win, win, 0, 0);
                Require(league.TryRecordMobaResult(draft.CreateMatchInput(1), clock, default, default),
                    "Each controlled regular-season fixture must settle once.");
            }
            Require(league.GetStandings(closing).Rows.Single(row => row.IsPlayer).Rank == (runnerUp ? 2 : 1),
                "The controlled fixtures must reach the intended promotion branch.");
        }

        private static (LegacyOpeningLeague League, DateTime Day) Reload(LegacyOpeningLeague league, DateTime day,
            bool withoutTopLeague = false)
        {
            var checkpoint = typeof(LegacyOpeningLeague).GetMethod("CaptureCheckpoint", Internal)
                .Invoke(league, new object[] { day });
            if (withoutTopLeague)
            {
                checkpoint.GetType().GetField("topLeagueResults").SetValue(checkpoint, null);
                checkpoint.GetType().GetField("topPromotionAiPlayoff").SetValue(checkpoint, null);
            }
            var saved = JsonUtility.FromJson(JsonUtility.ToJson(checkpoint), checkpoint.GetType());
            return ((LegacyOpeningLeague, DateTime))checkpoint.GetType().GetMethod("Restore", Internal).Invoke(saved, null);
        }

        private static LegacyOpeningLeague.RegularSeasonResult? GetSeasonResult(LegacyOpeningLeague league, LegacyOpeningStandings standings) =>
            (LegacyOpeningLeague.RegularSeasonResult?)typeof(LegacyOpeningLeague)
                .GetMethod("GetRegularSeasonResult", Internal).Invoke(league, new object[] { standings });

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
