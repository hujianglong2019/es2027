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
    internal static partial class LegacyOpeningRegularSeasonValidation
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
        }

        internal static IEnumerator ValidatePromotionCalendar()
        {
            var routes = ValidatePromotionRoutes();
            while (routes.MoveNext())
                yield return routes.Current;
            var winter = ValidateWinterSeason();
            while (winter.MoveNext())
                yield return winter.Current;
            var springPlayoffs = ValidateSpring2018Postseason();
            while (springPlayoffs.MoveNext())
                yield return springPlayoffs.Current;
        }

        internal static IEnumerator ValidatePromotedSummer2017()
        {
            var spring = CreateLeague();
            SettleControlledRegularSeason(spring, false);
            var (league, day) = Reload(spring, spring.NextSeasonStartDate, withoutTopLeague: true);
            Require(league.GetEnrolledLeagueId(day) == 221, "The spring champion must start summer in division 221.");
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), host.transform, false);
            try
            {
                var advance = (Button)typeof(LegacyOpeningHomeView).GetField("continueButton", Internal).GetValue(home);
                var summer = ValidateSummerSeason(home, advance, league, day);
                while (summer.MoveNext())
                    yield return summer.Current;
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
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
            if (leagueId == 221)
                LegacyOpeningCupValidation.ValidateSummerRegistration(league, home, nextDay, 22, 21);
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
                "The club calendar must display the active August dates and times. " +
                panel.Find("Schedule Title").GetComponent<Text>().text + " " + string.Join(", ",
                    panel.Find("Days").GetComponentsInChildren<Text>().Where(t => t.name == "Kickoff" &&
                        t.text.Length != 0).Select(t => t.text)));
            panel.Find("Close Schedule").GetComponent<Button>().onClick.Invoke();

            advance.onClick.Invoke();
            var julyEnd = new DateTime(2017, 7, 31);
            double deadline = Time.realtimeSinceStartupAsDouble + 18;
            while ((!advance.IsInteractable() || (DateTime)date.GetValue(home) != julyEnd) &&
                Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            var mailbox = home.GetComponentInChildren<LegacyOpeningMailbox>();
            Require((DateTime)date.GetValue(home) == julyEnd && mailbox != null,
                "Continuing from July 1 must reach the July payroll before the next fixture. " + CalendarStop(home));
            mailbox.GetComponentsInChildren<Button>().Single(button => button.name == "Confirm Payroll").onClick.Invoke();
            var opening = ContinueSummer2019Calendar(home, advance, augustRound);
            while (opening.MoveNext())
                yield return opening.Current;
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

            var september = new DateTime(2017, 9, 1);
            var october = new DateTime(2017, 10, 1);
            var previous = augustRound;
            foreach (var round in schedule.Select(match => match.Date.Date).Distinct().Skip(1))
            {
                if (leagueId == 221)
                {
                    if (previous < september && round >= september)
                        LegacyOpeningCupValidation.ValidateSummerRegistration(restored, home, september, 29, 4);
                    if (previous < october && round >= october)
                        LegacyOpeningCupValidation.ValidateSummerRegistration(restored, home, october, 32, 7);
                }
                previous = round;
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
            var finishCalendar = ContinueToSeasonSettlement(home, advance, close);
            while (finishCalendar.MoveNext())
                yield return finishCalendar.Current;
            var (finalReload, finalDate) = Reload(restored, close);
            var finalTable = finalReload.GetStandings(finalDate);
            var followingFixture = finalReload.GetNextPlayerFixture(finalDate, _ => false);
            Require(finalDate == close && finalTable.SettledMatches == 132 && finalTable.SettledAiMatches == 110 &&
                finalTable.Rows.All(row => row.Played == 22) && finalTable.Rows.SequenceEqual(restored.GetStandings(close).Rows),
                $"The summer checkpoint for {close:yyyy-MM-dd} must preserve all 132 results and the final standings.");
            Require(followingFixture == null || (followingFixture.IsPromotionPlayoff || followingFixture.IsRelegationPlayoff) &&
                followingFixture.Date == new DateTime(2017, 11, 28, 11, 0, 0),
                "The ordinary summer schedule must end before the original November 28 playoffs.");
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

        private static IEnumerator ContinueToSeasonSettlement(LegacyOpeningHomeView home, Button advance, DateTime close)
        {
            var lastMatchDay = close.AddDays(-1);
            var currentDate = typeof(LegacyOpeningHomeView).GetProperty("CurrentDate", Internal);
            bool pendingHealthMail = CareerButton(home, "Acknowledge Player Health Mail")?.IsInteractable() == true;
            if (pendingHealthMail)
            {
                advance.onClick.Invoke();
                Require((DateTime)currentDate.GetValue(home) == lastMatchDay &&
                    CareerButton(home, "Acknowledge Player Health Mail")?.IsInteractable() == true,
                    "The season must stay on its last match date until the required health mail receives a response.");
                Debug.Log($"The original health mail stopped season closure on {lastMatchDay:yyyy-MM-dd}.");
            }

            var finishCalendar = ContinueSummer2019Calendar(home, advance, close);
            while (finishCalendar.MoveNext())
                yield return finishCalendar.Current;
            if (pendingHealthMail)
                Debug.Log($"The season reached {close:yyyy-MM-dd} after the required health mail was acknowledged.");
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

        private static void CheckOpeningPlayoffRow(LegacyOpeningLeague source, DateTime asOf,
            LegacyOpeningLeague.PlayerFixture player, bool resolved)
        {
            var table = source.GetStandings(asOf);
            var ties = (Array)typeof(LegacyOpeningLeague).GetMethod("GetTablePlayoffs", Internal).Invoke(source,
                new object[] { table, 231, source.RegularFixtures.Last().Date.Date, player });
            var row = ties.GetValue(0);
            object Read(string name) => row.GetType().GetField(name, Internal).GetValue(row);
            var upper = (LegacyOpeningLeague.LeagueTeam)Read("Upper");
            var lower = (LegacyOpeningLeague.LeagueTeam)Read("Lower");
            var ai = (LegacyOpeningAiMatchResult)Read("Result");
            var match = (LegacyOpeningLeague.PlayerFixture)Read("PlayerMatch");
            Require(ties.Length == 1 && !(bool)Read("Relegation") && (int)Read("UpperRank") == 11 &&
                (int)Read("LowerRank") == 2 && (DateTime)Read("Date") == new DateTime(2017, 5, 31, 11, 0, 0) &&
                upper != null && lower.Id == table.Rows[1].TeamId,
                "The bottom league must show the actual promotion places, teams and kickoff.");
            if (player == null)
                Require(match == null && (ai != null) == resolved &&
                    (!resolved || (ai.Fixture.ScheduledClub1Id == upper.OriginalSlotClubId &&
                        ai.Fixture.ScheduledClub2Id == lower.OriginalSlotClubId)),
                    "Inspect the recorded AI tie without predicting it or leaking the result into an earlier day.");
            else
                Require(ai == null && match != null && upper.Id == player.Team2Id && lower.Id == player.Team1Id &&
                    (source.GetMobaResult(match) != null) == resolved,
                    "The player fixture must still point at the same opponent and recorded scorecard.");
        }

        private static IEnumerator ValidatePromotionRoutes()
        {
            var direct = CreateLeague();
            SettleControlledRegularSeason(direct, false);
            var closing = direct.RegularSeasonEndDate;
            var july = direct.NextSeasonStartDate;
            var champion = direct.GetNextSeasonMembership(closing);
            var playoffDay = new DateTime(2017, 5, 31);
            CheckOpeningPlayoffRow(direct, playoffDay, null, false);
            var exchanges = direct.GetPromotionExchanges(july);
            CheckOpeningPlayoffRow(direct, playoffDay, null, true);
            CheckOpeningPlayoffRow(direct, closing, null, false);
            var (directReload, directDay) = Reload(direct, july);
            CheckOpeningPlayoffRow(directReload, playoffDay, null, true);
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
            CheckOpeningPlayoffRow(runnerUp, date, fixture, false);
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
                var upcoming = ContinueSummer2019Calendar(home, advance, date);
                while (upcoming.MoveNext())
                    yield return upcoming.Current;
                var mailbox = home.GetComponentInChildren<LegacyOpeningMailbox>();
                Require((DateTime)homeType.GetProperty("CurrentDate", Internal).GetValue(home) == date &&
                    mailbox != null && !home.TryShowMatchDay(date, _ => false),
                    "The May 31 payroll must pause the playoff before kickoff. " + CalendarStop(home));
                var pay = mailbox.GetComponentsInChildren<Button>().Single(button => button.name == "Confirm Payroll");
                Require(pay.IsInteractable(), "May payroll payment must be accessible.");
                pay.onClick.Invoke();
                advance.onClick.Invoke();

                StartNativeMatch(home, 88221);
                double deadline = Time.realtimeSinceStartupAsDouble + 30;
                while (home.IsMobaMatchRunning && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;

                var played = league.GetMobaResult(fixture);
                Require(!home.IsMobaMatchRunning && played != null && played.Statistics != null &&
                    home.transform.Find("MOBA Result/Result Panel")?.gameObject.activeInHierarchy == true &&
                    league.GetStandings(date).SettledMatches == 132,
                    "The actual scorecard must open without adding a regular-season fixture.");
                CheckOpeningPlayoffRow(league, date, fixture, true);
                int expected = played.WinnerTeamId == fixture.Team1Id ? 221 : 231;
                var (restored, resumed) = Reload(league, july);
                var restoredFixture = (LegacyOpeningLeague.PlayerFixture)typeof(LegacyOpeningLeague)
                    .GetMethod("GetScheduledPlayerFixture", Internal).Invoke(restored, new object[] { date });
                var restoredResult = restored.GetMobaResult(restoredFixture);
                CheckOpeningPlayoffRow(restored, date, restoredFixture, true);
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

        private static IEnumerator ValidateWinterSeason()
        {
            var summerClose = new DateTime(2017, 11, 26);
            var playoffDay = new DateTime(2017, 11, 28);
            var newYear = new DateTime(2018, 1, 1);

            var bottomSpring = CreateLeague();
            SettleControlledSeason(bottomSpring, bottomSpring.RegularFixtures, 12);
            var (bottom, july) = Reload(bottomSpring, bottomSpring.NextSeasonStartDate);
            Require(bottom.GetEnrolledLeagueId(july) == 231, "The winter promotion fixture must begin in division 231.");

            var (lowerChampion, _) = Reload(bottom, july);
            SettleControlledSeason(lowerChampion, lowerChampion.GetNextSeasonFixtures(july), 1);
            ValidateWinterDirectEntry(lowerChampion, summerClose, newYear, from: 231, to: 221, placement: 1, points: 66);

            var middleSpring = CreateLeague();
            SettleControlledSeason(middleSpring, middleSpring.RegularFixtures, 1);
            var (middleLast, middleJuly) = Reload(middleSpring, middleSpring.NextSeasonStartDate);
            Require(middleLast.GetEnrolledLeagueId(middleJuly) == 221, "The winter relegation fixture must begin in division 221.");
            SettleControlledSeason(middleLast, middleLast.GetNextSeasonFixtures(middleJuly), 12);
            ValidateWinterDirectEntry(middleLast, summerClose, newYear, from: 221, to: 231, placement: 12, points: 0);

            SettleControlledSeason(bottom, bottom.GetNextSeasonFixtures(july), 2);
            Require(bottom.WinterSeasonStartDate == newYear && WinterDate(bottom, "GetSummerSeasonEndDate", summerClose) == summerClose &&
                WinterDate(bottom, "GetWinterPlayoffDate", summerClose) == playoffDay.AddHours(11) &&
                bottom.GetWinterMembership(summerClose.AddDays(-1)) == null && bottom.GetWinterMembership(playoffDay) == null &&
                bottom.GetEnrolledLeagueId(playoffDay) == 231 &&
                WinterExchanges(bottom, 221, playoffDay).Count == 0,
                "The summer runner-up must await their winter playoff before membership and that pair's exchanges are settled.");

            int opponentClub = WinterRankClub(bottom, 221, summerClose, 11);
            var pendingFixture = WinterFixture(bottom);
            Require(pendingFixture is { IsPromotionPlayoff: true, IsRelegationPlayoff: false, IsFriendly: false, BestOf: 1,
                CompetitionId: 221 } && pendingFixture.Date == playoffDay.AddHours(11) &&
                pendingFixture.Team2Id == bottom.ResolveFixtureClub(opponentClub).Id,
                "The winter runner-up must face the actual 221 rank 11 club in the original BO1.");
            var (state, restoredDay) = Reload(bottom, summerClose);
            var fixture = WinterFixture(state);
            Require(restoredDay == summerClose && fixture?.Team2Id == pendingFixture.Team2Id &&
                state.GetWinterMembership(playoffDay) == null, "Reload must keep the same pending winter playoff and opponent.");

            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), host.transform, false);
            try
            {
                var homeType = typeof(LegacyOpeningHomeView);
                var date = homeType.GetProperty("CurrentDate", Internal);
                DateTime CurrentDate() => (DateTime)date.GetValue(home);
                homeType.GetMethod("Show", Internal).Invoke(home, new object[] { state, summerClose });
                LegacyOpeningMobaMatchRunResult? native = null;
                home.SetMobaMatchRunner((input, complete) => LegacyMobaNativeRunner.Run(input, result =>
                {
                    native = result;
                    complete(result);
                }));
                var advance = (Button)homeType.GetField("continueButton", Internal).GetValue(home);
                advance.onClick.Invoke();
                double deadline = Time.realtimeSinceStartupAsDouble + 8;
                while ((CurrentDate() != playoffDay || home.GetComponentInChildren<LegacyOpeningMobaOverview>() == null) &&
                    Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;

                Require(CurrentDate() == playoffDay && state.GetDuePlayerFixture(playoffDay, _ => false) == fixture,
                    "Continuing from November 26 must open the actual November 28 winter playoff.");
                ValidateWinterExchangePair(state, 211, 221, summerClose, playoffDay);
                StartNativeMatch(home, 118229);
                deadline = Time.realtimeSinceStartupAsDouble + 30;
                while (home.IsMobaMatchRunning && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                var played = state.GetMobaResult(fixture);
                var scorecard = home.transform.Find("MOBA Result/Result Panel");
                Require(played?.Statistics != null && scorecard?.gameObject.activeInHierarchy == true &&
                    native is { } simulated && simulated.Clock.Result is { } finish &&
                    played.WinnerSide == finish.WinnerSide && played.FinishedTick == simulated.Clock.TickCount &&
                    played.Player.Equals(simulated.Player) && played.Opponent.Equals(simulated.Opponent) &&
                    played.Statistics.Player.SequenceEqual(simulated.Statistics.Player) &&
                    played.Statistics.Opponent.SequenceEqual(simulated.Statistics.Opponent) &&
                    WinterScore(state, fixture) == (played.WinnerSide == 0 ? (1, 0) : (0, 1)) &&
                    state.GetStandings(playoffDay).SettledMatches == 132,
                    "The native winter playoff must store the engine's exact result and leave the regular-season table untouched.");

                bool promoted = played.WinnerTeamId == fixture.Team1Id;
                int winterLeague = promoted ? 221 : 231;
                var resolved = state.GetWinterMembership(playoffDay);
                Require(resolved.HasValue && resolved.Value.LeagueId == winterLeague && resolved.Value.StartsOn == newYear &&
                    (!promoted || resolved.Value.ReplacedClubId == opponentClub) && state.GetEnrolledLeagueId(playoffDay) == 231,
                    "The actual winter playoff winner must decide the upcoming entry while December still uses the current division.");
                Require(ValidateWinterExchangePair(state, 221, 231, summerClose, playoffDay).Count == (promoted ? 2 : 1),
                    "The player exchange must occur only when the lower-division player wins the winter playoff.");
                scorecard.Find("Close MOBA Result").GetComponent<Button>().onClick.Invoke();

                foreach (var boundary in new[] { new DateTime(2017, 11, 30), new DateTime(2017, 12, 31), newYear })
                {
                    var calendar = ContinueSummer2019Calendar(home, advance, boundary);
                    while (calendar.MoveNext())
                        yield return calendar.Current;
                    Require(CurrentDate() == boundary && advance.IsInteractable(),
                        $"The club calendar must reach {boundary:yyyy-MM-dd} before continuing toward winter entry.");
                    if (boundary == newYear)
                        continue;
                    Require(state.GetEnrolledLeagueId(boundary) == 231, "December must retain the summer division.");
                    var payroll = home.GetComponentInChildren<LegacyOpeningMailbox>()
                        ?.GetComponentsInChildren<Button>().SingleOrDefault(button => button.name == "Confirm Payroll");
                    Require(payroll != null && payroll.IsInteractable(), "The original month-end payroll must stop winter advancement.");
                    payroll.onClick.Invoke();
                }

                var (reloaded, winterDay) = Reload(state, newYear);
                var archivedFixture = WinterFixture(reloaded);
                var archived = reloaded.GetMobaResult(archivedFixture);
                Require(winterDay == newYear && state.GetEnrolledLeagueId(newYear) == winterLeague &&
                    reloaded.GetEnrolledLeagueId(newYear) == winterLeague &&
                    reloaded.GetWinterMembership(newYear)?.ReplacedClubId == resolved.Value.ReplacedClubId &&
                    archived?.Statistics != null && archived.WinnerTeamId == played.WinnerTeamId &&
                    archived.FinishedTick == played.FinishedTick && WinterScore(reloaded, archivedFixture) == WinterScore(state, fixture) &&
                    archived.Player.Equals(played.Player) && archived.Opponent.Equals(played.Opponent) &&
                    archived.Statistics.Player.SequenceEqual(played.Statistics.Player) &&
                    archived.Statistics.Opponent.SequenceEqual(played.Statistics.Opponent) &&
                    reloaded.GetSummerStandings(231, summerClose).Rows.SequenceEqual(state.GetSummerStandings(231, summerClose).Rows) &&
                    WinterExchanges(reloaded, 221, newYear).SequenceEqual(WinterExchanges(state, 221, newYear)) &&
                    WinterExchanges(reloaded, 211, newYear).SequenceEqual(WinterExchanges(state, 211, newYear)),
                    "The actual playoff score, both league exchanges, the summer table and January membership must survive reload.");
                Debug.Log($"Winter season passed: 231 rank 1 promoted, 221 rank 12 relegated, November 28 native BO1 winner {played.WinnerTeamId}, January league {winterLeague}.");
                ValidateWorldCupCalendar(home, reloaded, winterDay);
                var (promotedSpring, springDay) = Reload(lowerChampion, newYear);
                var spring = ValidateSpring2018(home, advance, promotedSpring, springDay);
                while (spring.MoveNext())
                    yield return spring.Current;
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
        }

        private static void ValidateWorldCupCalendar(LegacyOpeningHomeView home, LegacyOpeningLeague league, DateTime day)
        {
            var homeType = typeof(LegacyOpeningHomeView);
            homeType.GetMethod("Show", Internal).Invoke(home, new object[] { league, day });
            ((Button)homeType.GetField("dateButton", Internal).GetValue(home)).onClick.Invoke();
            var calendar = home.transform.Find("Club Schedule/Schedule Panel");
            calendar.Find("Open World Cups").GetComponent<Button>().onClick.Invoke();
            var view = calendar.Find("World Cup Calendar");
            int CompletedWorldScores() => view.GetComponentsInChildren<Text>().Count(label =>
                label.name == "Score" && label.transform.parent.name.StartsWith("World Cup Match ") &&
                label.text.Contains(" - ") && label.transform.parent.Find("Club1Icon/name").GetComponent<Text>().text.Length > 0 &&
                label.transform.parent.Find("Club2Icon/name").GetComponent<Text>().text.Length > 0);
            Require(view.Find("World Cup Year").GetComponent<Text>().text == "2018 年",
                "The world cup calendar must open in the current career year.");
            view.Find("Previous World Cup Year").GetComponent<Button>().onClick.Invoke();
            view.Find("World Cup Finals").GetComponent<Button>().onClick.Invoke();
            Require(view.Find("World Cup Year").GetComponent<Text>().text == "2017 年",
                "The previous year control must open the original 2017 editions.");
            var global = league.GetWorldCupStatus(LegacyOpeningWorldCup.GlobalFinals, day.AddDays(-1));
            Require(view.gameObject.activeInHierarchy && global.Groups.Count == 4 && global.ChampionTeamId.HasValue &&
                view.GetComponentsInChildren<Text>().Any(label => label.name == "World Cup Qualification" &&
                    label.text.Contains("本队未入围")) &&
                CompletedWorldScores() == 7,
                "The historical career calendar must show all seven official Global Finals BO5 scores after reload.");
            view.Find("Next World Cup Group").GetComponent<Button>().onClick.Invoke();
            Require(view.Find("World Cup Group").GetComponent<Text>().text == "小组 B",
                "The world cup view must allow switching between actual groups.");
            view.Find("World Cup Midseason").GetComponent<Button>().onClick.Invoke();
            Require(view.GetComponentsInChildren<Text>().Count(label => label.name == "Rank" &&
                label.transform.parent.name.StartsWith("World Cup Standing ") &&
                label.transform.parent.Find("ClubIcon/name").GetComponent<Text>().text.Length > 0) == 10 &&
                CompletedWorldScores() == 3,
                "The same career calendar must display all ten Midseason entrants and three actual BO5 scores.");
            calendar.Find("Toggle Standings").GetComponent<Button>().onClick.Invoke();
            Require(!view.gameObject.activeSelf && calendar.Find("Days").gameObject.activeInHierarchy,
                "The world cup viewer must return to the club calendar.");
            calendar.Find("Close Schedule").GetComponent<Button>().onClick.Invoke();
            Debug.Log("World cup career calendar passed: five-region entrants, group navigation and all completed BO5 scores after reload.");
        }

        private static void CheckMiddleSchedule(LegacyOpeningLeague league, DateTime day, bool complete)
        {
            var regular = league.GetSummerRegularFixtures(221, day);
            var ties = (Array)typeof(LegacyOpeningLeague).GetMethod("GetTablePlayoffs", Internal).Invoke(league,
                new object[] { league.GetStandings(day), 221, regular.Last().Date.Date, null });
            Require(ties.Length == 2, "A middle division has both a promotion and a relegation playoff.");
            for (int i = 0; i < ties.Length; i++)
            {
                object row = ties.GetValue(i);
                object Read(string field) => row.GetType().GetField(field, Internal).GetValue(row);
                int upperId = i == 0 ? 211 : 221;
                int lowerId = i == 0 ? 221 : 231;
                var upper = (LegacyOpeningLeague.LeagueTeam)Read("Upper");
                var lower = (LegacyOpeningLeague.LeagueTeam)Read("Lower");
                var ai = (LegacyOpeningAiMatchResult)Read("Result");
                Require((bool)Read("Relegation") == (i == 1) && Read("PlayerMatch") == null &&
                    (DateTime)Read("Date") == new DateTime(2017, 11, 28, 11, 0, 0) &&
                    upper.OriginalSlotClubId == WinterRankClub(league, upperId, day, 11) &&
                    lower.OriginalSlotClubId == WinterRankClub(league, lowerId, day, 2) &&
                    (ai != null) == complete && (!complete || ai.Fixture.SeasonId % 1000 == upperId &&
                        ai.Fixture.ScheduledClub1Id == upper.OriginalSlotClubId &&
                        ai.Fixture.ScheduledClub2Id == lower.OriginalSlotClubId),
                    "November playoffs must use their own divisions, dates and saved AI scores.");
            }
        }

        private static void ValidateWinterDirectEntry(LegacyOpeningLeague league, DateTime close, DateTime newYear,
            int from, int to, int placement, int points)
        {
            bool promoting = placement == 1;
            var standing = league.GetSummerStandings(from, close).Rows.Single(row => row.IsPlayer);
            int replaced = WinterRankClub(league, to, close, promoting ? 12 : 1);
            var next = league.GetWinterMembership(close);
            Require(standing.Rank == placement && standing.Points == points && standing.Played == 22 &&
                league.WinterSeasonStartDate == newYear && league.GetWinterMembership(close.AddDays(-1)) == null &&
                next.HasValue && next.Value.LeagueId == to && next.Value.ReplacedClubId == replaced &&
                next.Value.StartsOn == newYear && WinterFixture(league) == null && league.GetEnrolledLeagueId(newYear.AddDays(-1)) == from,
                "The rated summer finish must trigger its actual direct exchange on January 1.");
            if (from == 221)
            {
                CheckMiddleSchedule(league, close, false);
                WinterExchanges(league, 211, newYear);
                WinterExchanges(league, 221, newYear);
                CheckMiddleSchedule(league, close.AddDays(2), true);
            }
            var (reloaded, savedDay) = Reload(league, newYear);
            if (from == 221)
            {
                CheckMiddleSchedule(reloaded, close, false);
                CheckMiddleSchedule(reloaded, close.AddDays(2), true);
            }
            Require(savedDay == newYear && league.GetEnrolledLeagueId(newYear) == to && reloaded.GetEnrolledLeagueId(newYear) == to &&
                reloaded.GetWinterMembership(newYear)?.ReplacedClubId == replaced &&
                reloaded.GetSummerStandings(from, close).Rows.Single(row => row.IsPlayer).Points == points,
                "Direct winter entry and the original final points must survive a January checkpoint.");
        }

        private static IReadOnlyList<LegacyOpeningLeague.PromotionExchange> ValidateWinterExchangePair(
            LegacyOpeningLeague league, int upper, int lower, DateTime close, DateTime through)
        {
            var exchanges = WinterExchanges(league, upper, through);
            Require(exchanges.Count is 1 or 2 && !exchanges[0].IsPlayoff &&
                exchanges[0].LowerClubId == WinterRankClub(league, lower, close, 1) &&
                exchanges[0].UpperClubId == WinterRankClub(league, upper, close, 12) &&
                (exchanges.Count == 1 || exchanges[1].IsPlayoff &&
                    exchanges[1].LowerClubId == WinterRankClub(league, lower, close, 2) &&
                    exchanges[1].UpperClubId == WinterRankClub(league, upper, close, 11)),
                "A winter exchange must use the original ranks in the settled summer tables.");
            return exchanges;
        }

        private static int WinterRankClub(LegacyOpeningLeague league, int leagueId, DateTime day, int rank)
        {
            int teamId = league.GetSummerStandings(leagueId, day).Rows[rank - 1].TeamId;
            var team = (LegacyOpeningLeague.LeagueTeam)typeof(LegacyOpeningLeague).GetMethod("GetMatchTeam", Internal)
                .Invoke(league, new object[] { teamId });
            return team.OriginalSlotClubId;
        }

        private static DateTime? WinterDate(LegacyOpeningLeague league, string method, DateTime day) =>
            (DateTime?)typeof(LegacyOpeningLeague).GetMethod(method, Internal).Invoke(league, new object[] { day });

        private static LegacyOpeningLeague.PlayerFixture WinterFixture(LegacyOpeningLeague league) =>
            (LegacyOpeningLeague.PlayerFixture)typeof(LegacyOpeningLeague).GetMethod("GetWinterPlayoff", Internal).Invoke(league, null);

        private static (int Blue, int Red) WinterScore(LegacyOpeningLeague league, LegacyOpeningLeague.PlayerFixture fixture) =>
            ((int Blue, int Red))typeof(LegacyOpeningLeague).GetMethod("GetMobaSeriesScore", Internal)
                .Invoke(league, new object[] { fixture });

        private static IReadOnlyList<LegacyOpeningLeague.PromotionExchange> WinterExchanges(LegacyOpeningLeague league, int upper, DateTime day) =>
            (IReadOnlyList<LegacyOpeningLeague.PromotionExchange>)typeof(LegacyOpeningLeague)
                .GetMethod("GetWinterPromotionExchanges", Internal).Invoke(league, new object[] { upper, day });

        private static LegacyOpeningLeague CreateLeague(int gameSeed = 17729)
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            // Keep league-only demands in the long schedule. Other fixtures intentionally include
            // players asking for cup results or a coaching upgrade.
            if (LegacyLeaguePreviewValidation.CheckingSeasonCalendar && gameSeed == 17729)
                gameSeed = 17733;
            var league = new LegacyOpeningLeague(config, identity, gameSeed: gameSeed, unitySeed: 38467);
            league.SelectLeague(config.LeagueId);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.LeagueSponsorGet, false);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.CupSponsorRemind, false);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.MatchPreAnalyze, false);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.MatchResult, false);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Event, false);
            // Career smoke tests keep original invitations without pausing for their response.
            league.Settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.Communication_Trade, true);
            league.Settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.Communication_Train, true);
            league.ConfirmTeam();
            return league;
        }

        internal static LegacyOpeningLeague CompetitionClaimTable()
        {
            var league = CreateLeague();
            SettleControlledRegularSeason(league, true);
            return league;
        }

        internal static void SettleControlledRegularSeason(LegacyOpeningLeague league, bool runnerUp) =>
            SettleControlledSeason(league, league.RegularFixtures, runnerUp ? 2 : 1);

        private static void SettleControlledSeason(LegacyOpeningLeague league,
            IReadOnlyList<LegacyRegularSchedule.Fixture> schedule, int placement)
        {
            var rounds = schedule.Select(fixture => fixture.Date.Date).Distinct().ToArray();
            var closing = rounds[^1].AddDays(1);
            if (LegacyLeaguePreviewValidation.CheckingSeasonCalendar)
                InvokeRegionalCup(league, "SettleDueAiReserveDeals", closing);
            league.AdvanceAiMatchesThrough(closing);
            var leaders = league.GetStandings(closing).Rows.Where(row => !row.IsPlayer).OrderByDescending(row => row.Wins).ToArray();

            // Control only player regular-season results. All AI results and playoffs use their normal simulators.
            // Controlled seasons skip the intervening manager days. Do not create unrelated automatic
            // unlock letters on the first simulated day after promotion; staff mail has its own scenario.
            if (LegacyLeaguePreviewValidation.CheckingSeasonCalendar)
            {
                league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.StaffPositionUnlock, false);
                league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.StaffRecruitStyleUnlock, false);
            }
            int[] losses = placement switch
            {
                1 => new int[leaders.Length],
                2 => RunnerUpLosses(leaders, rounds.Length),
                11 => RelegationPlayoffLosses(leaders, rounds.Length),
                12 => Enumerable.Repeat(2, leaders.Length).ToArray(),
                _ => throw new ArgumentOutOfRangeException(nameof(placement))
            };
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
            var standings = league.GetStandings(closing);
            Require(standings.SettledMatches == schedule.Count && standings.Rows.Single(row => row.IsPlayer).Rank == placement,
                "The controlled fixtures must finish the season at the intended placement.");
            if (LegacyLeaguePreviewValidation.CheckingSeasonCalendar)
                RenewSeasonStarters(league, closing);
        }

        // Sign the actual extensions before skipping the winter break. The next live day must still
        // run the normal expiry checks, including after a serialize/restore cycle.
        private static void RenewSeasonStarters(LegacyOpeningLeague league, DateTime date)
        {
            object market = typeof(LegacyOpeningLeague).GetProperty("ContractMarket", Internal).GetValue(league);
            var club = league.Teams.Single(team => team.ClubId == int.MaxValue);
            var memberType = typeof(LegacyOpeningLeague.LeagueMember);
            var read = market.GetType().GetMethod("ContractAt", Internal);
            var pending = market.GetType().GetMethod("PendingContract", Internal);
            var sign = market.GetType().GetMethods(Internal).Single(method => method.Name == "TryRenew" &&
                method.GetParameters().Length == 4);
            var choice = sign.GetParameters()[2].ParameterType;
            foreach (var member in club.Members)
            {
                var pair = new object[] { member, date };
                var terms = (LegacyOpeningContracts.Terms)read.Invoke(market, pair);
                if (date < terms.RenewalWindowStart || pending.Invoke(market, pair) != null)
                    continue;
                var block = market.GetType().GetMethod("RenewalBlock", Internal, null,
                    new[] { memberType, typeof(DateTime) }, null);
                string reason = (string)block.Invoke(market, pair);
                Require(reason.Length == 0, $"Cannot renew a season starter at {date:yyyy-MM-dd}. {reason}");
                bool accepted = false;
                foreach (int length in new[] { 3, 2, 1, 0 })
                {
                    var offer = Activator.CreateInstance(choice, Internal, null, new object[] { 3, length, 2, 0, 2, true, 2 }, null);
                    accepted = (bool)sign.Invoke(market, new[] { member, (object)date, offer, true });
                    if (accepted)
                        break;
                }
                Require(accepted && pending.Invoke(market, pair) is LegacyOpeningContracts.Terms replacement &&
                    replacement.EndDate > terms.EndDate, "Every controlled starter needs a valid contract extension.");
            }
        }

        private static int[] RunnerUpLosses(LegacyOpeningStandings.Entry[] leaders, int gameCount)
        {
            // Allow just the leading AI club to score more wins than the player. A tie favors the player.
            for (int wins = leaders[0].Wins + 1; wins >= leaders[0].Wins; wins--)
            {
                int[] losses = new int[leaders.Length];
                int remaining = gameCount - wins;
                losses[0] = Math.Min(2, remaining);
                if (leaders[0].Wins + losses[0] <= wins)
                    continue;
                remaining -= losses[0];
                for (int i = 1; i < leaders.Length; i++)
                {
                    losses[i] = Math.Min(remaining, Math.Min(2, wins - leaders[i].Wins));
                    remaining -= losses[i];
                }
                if (remaining == 0)
                    return losses;
            }
            throw new InvalidOperationException("The tested AI results cannot produce a second-place player.");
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

        private static string CalendarStop(LegacyOpeningHomeView home)
        {
            var day = (DateTime)typeof(LegacyOpeningHomeView).GetProperty("CurrentDate", Internal).GetValue(home);
            var mail = home.GetComponentInChildren<LegacyOpeningMailbox>();
            string actions = mail == null ? "closed" : string.Join(", ", mail.GetComponentsInChildren<Button>()
                .Where(button => button.IsInteractable()).Select(button => button.name).Distinct().Take(16));
            return $"Current date {day:yyyy-MM-dd}, mailbox {actions}.";
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
