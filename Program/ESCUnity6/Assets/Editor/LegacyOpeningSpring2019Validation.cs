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
        internal static IEnumerator ValidateSpring2019()
        {
            var opening = CreateLeague();
            SettleControlledSeason(opening, opening.RegularFixtures, 12);
            var (summer2017, july2017) = Reload(opening, opening.NextSeasonStartDate);
            SettleControlledSeason(summer2017, summer2017.GetSummerRegularFixtures(231, july2017), 12);
            var (spring2018, january2018) = Reload(summer2017, summer2017.WinterSeasonStartDate);
            SettleControlledSeason(spring2018, spring2018.GetSpring2018Fixtures(231, january2018), 12);
            var (summer2018, july2018) = Reload(spring2018, spring2018.Summer2018StartDate);
            SettleControlledSeason(summer2018, summer2018.GetSummer2018Fixtures(231, july2018), 1);

            var priorEnd = new DateTime(2018, 12, 22);
            var newYear = new DateTime(2019, 1, 1);
            var first = new DateTime(2019, 2, 3);
            var last = new DateTime(2019, 5, 28);
            var close = last.AddDays(1);
            summer2018.AdvanceAiMatchesThrough(priorEnd);
            int replacedTeamId = summer2018.GetSummer2018Standings(221, priorEnd).Rows[11].TeamId;
            var replaced = (LegacyOpeningLeague.LeagueTeam)typeof(LegacyOpeningLeague).GetMethod("GetMatchTeam", Internal)
                .Invoke(summer2018, new object[] { replacedTeamId });
            Require(summer2018.Spring2019StartDate == newYear &&
                summer2018.GetSpring2019Membership(priorEnd) is { LeagueId: 221 } entry &&
                entry.StartsOn == newYear && entry.ReplacedClubId == replaced.OriginalSlotClubId &&
                summer2018.GetEnrolledLeagueId(newYear.AddDays(-1)) == 231 &&
                summer2018.GetSpring2019Fixtures(221, priorEnd).Count == 0,
                "The 2018 champion must take the actual 221 bottom club's slot on January 1.");

            var (league, day) = Reload(summer2018, priorEnd);
            Require(day == priorEnd && league.GetEnrolledLeagueId(day) == 231 &&
                new[] { 211, 221 }.All(id => Summer2018Exchanges(league, id, day).SequenceEqual(Summer2018Exchanges(summer2018, id, day))),
                "The December save must restore both real November exchanges and the still-current 231 identity.");
            ValidateSpring2019Rosters(league, newYear, first, last);
            var schedule = league.GetSpring2019Fixtures(221, newYear);
            Require(league.GetStandings(newYear).SeasonId == 2019000221 && league.GetStandings(newYear).Rows.All(row => row.Points == 0) &&
                league.GetNextPlayerFixture(newYear, _ => false)?.Date == first.AddHours(11),
                "The promoted January club must open in a new league with its real February 3 first match.");

            var historical = new[] { league.RegularSeasonEndDate, new DateTime(2017, 11, 26), new DateTime(2018, 5, 29), new DateTime(2018, 11, 26) }
                .Select(league.GetStandings).ToArray();
            Require(historical.All(table => table.SettledMatches == 132), "All four historical regular seasons must exist.");
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), host.transform, false);
            try
            {
                var homeType = typeof(LegacyOpeningHomeView);
                var date = homeType.GetProperty("CurrentDate", Internal);
                DateTime CurrentDate() => (DateTime)date.GetValue(home);
                homeType.GetMethod("Show", Internal).Invoke(home, new object[] { league, priorEnd });
                home.SetMobaMatchRunner(LegacyMobaNativeRunner.Run);
                var advance = (Button)homeType.GetField("continueButton", Internal).GetValue(home);
                var decemberPayroll = new DateTime(2018, 12, 31);
                var januaryPayroll = new DateTime(2019, 1, 31);
                var februaryRegistration = new DateTime(2019, 2, 1);
                foreach (var boundary in new[] { decemberPayroll, newYear, januaryPayroll, februaryRegistration, first })
                {
                    advance.onClick.Invoke();
                    double deadline = Time.realtimeSinceStartupAsDouble + 18;
                    while ((CurrentDate() != boundary || !advance.IsInteractable()) && Time.realtimeSinceStartupAsDouble < deadline)
                        yield return null;
                    Require(CurrentDate() == boundary && advance.IsInteractable(),
                        $"Home must reach the calendar breakpoint on {boundary:yyyy-MM-dd}. " + CalendarStop(home));
                    Require(league.GetEnrolledLeagueId(boundary) == (boundary < newYear ? 231 : 221),
                        "The actual scheduled division must change only on January 1.");
                    if (boundary == decemberPayroll || boundary == januaryPayroll)
                    {
                        if (boundary == decemberPayroll)
                        {
                            (league, _) = Reload(league, boundary);
                            homeType.GetMethod("Show", Internal).Invoke(home, new object[] { league, boundary });
                        }
                        var pay = CareerButton(home, "Confirm Payroll");
                        Require(pay != null && pay.IsInteractable(), "The original payroll mailbox must pause at each month end.");
                        long before = league.Balance;
                        long wageBill = (long)typeof(LegacyOpeningLeague).GetMethod("MonthlyPayrollOn", Internal)
                            .Invoke(league, new object[] { boundary });
                        pay.onClick.Invoke();
                        pay.onClick.Invoke();
                        Require(league.Balance == before - wageBill, "The real month-end bill must debit actual salaries once.");
                    }
                    else if (boundary == newYear)
                    {
                        (league, _) = Reload(league, boundary);
                        homeType.GetMethod("Show", Internal).Invoke(home, new object[] { league, boundary });
                        league = Validate2019WinterTransfer(home, league, boundary);
                        var skip = CareerButton(home, "Skip Cup Registration");
                        Require(skip != null && skip.IsInteractable() &&
                            CareerButton(home, "Toggle Cup Registration 4") != null,
                            "The January cruise cup offer must remain after the winter market notice is acknowledged.");
                        skip.onClick.Invoke();
                    }
                    else if (boundary == februaryRegistration)
                    {
                        var skip = CareerButton(home, "Skip Cup Registration");
                        Require(skip != null && skip.IsInteractable(),
                            "On February 1 the new edition must issue its own cup registration mail.");
                        skip.onClick.Invoke();
                    }
                }

                var dateButton = (Button)homeType.GetField("dateButton", Internal).GetValue(home);
                var due = league.GetDuePlayerFixture(first, _ => false);
                Require(due is { BestOf: 1, CompetitionId: 221 } && due.Date == first.AddHours(11) &&
                    league.GetStandings(first).SettledAiMatches == 5 && league.AdvanceAiMatchesThrough(first) == 0,
                    "The first 2019 matchday must start the promoted club's native BO1 and settle five AI games once.");
                Require(new[] { 211, 231 }.All(id => league.GetSpring2019Standings(id, first) is { SettledMatches: 6, SettledAiMatches: 6 }),
                    "Both companion spring leagues must also settle their six first-round games.");
                StartNativeMatch(home, 191203);
                double runUntil = Time.realtimeSinceStartupAsDouble + 30;
                while (home.IsMobaMatchRunning && Time.realtimeSinceStartupAsDouble < runUntil)
                    yield return null;
                var played = league.GetMobaResult(due);
                var card = home.transform.Find("MOBA Result/Result Panel");
                Require(played?.Statistics != null && card?.gameObject.activeInHierarchy == true &&
                    league.GetStandings(first).SettledMatches == 6, "The 2019 opener must produce a persisted native scorecard.");
                card.Find("Close MOBA Result").GetComponent<Button>().onClick.Invoke();
                dateButton.onClick.Invoke();
                var calendar = home.transform.Find("Club Schedule/Schedule Panel");
                Require(calendar.Find("Schedule Title").GetComponent<Text>().text == "2019 春季赛程",
                    "The club calendar must show the current 2019 spring.");
                calendar.Find("Close Schedule").GetComponent<Button>().onClick.Invoke();

                var (restored, resumed) = Reload(league, first);
                var canonical = (LegacyOpeningLeague.PlayerFixture)typeof(LegacyOpeningLeague).GetMethod("GetSpring2019PlayerFixture", Internal)
                    .Invoke(restored, new object[] { resumed });
                var archived = restored.GetMobaResult(canonical);
                Require(resumed == first && restored.GetEnrolledLeagueId(resumed) == 221 &&
                    archived?.WinnerSide == played.WinnerSide &&
                    archived.Statistics?.Player.SequenceEqual(played.Statistics.Player) == true &&
                    archived.Statistics.Opponent.SequenceEqual(played.Statistics.Opponent) &&
                    restored.GetNextPlayerFixture(resumed, _ => false)?.Date == first.AddDays(2).AddHours(11) &&
                    historical.All(table => table.Rows.SequenceEqual(restored.GetStandings(table.ThroughDate).Rows)),
                    "The January entry, 2019 opening match and all four historical standings must survive save and reload.");

                foreach (var round in schedule.Select(match => match.Date.Date).Distinct().Skip(1))
                {
                    Require(restored.AdvanceAiMatchesThrough(round) == 5 && restored.AdvanceAiMatchesThrough(round) == 0,
                        "Each 2019 round must settle exactly five active-division AI matches once.");
                    var draft = restored.CreateDueMobaDraft(round, _ => false);
                    draft.PassRemainingTurns();
                    int seed = 191203 + draft.Fixture.RegularFixture.Value.RoundIndex;
                    var random = new Random(seed);
                    while (!draft.IsComplete)
                        draft.AdvanceAutomatic(random);
                    var input = draft.CreateMatchInput(seed);
                    LegacyOpeningMobaMatchRunResult? completed = null;
                    var match = LegacyMobaNativeRunner.Run(input, result => completed = result);
                    while (match.MoveNext()) { }
                    Require(completed is { } finish && finish.Statistics != null &&
                        restored.TryRecordMobaResult(input, finish.Clock, finish.Player, finish.Opponent, finish.Statistics),
                        $"The native 2019 BO1 on {round:yyyy-MM-dd} must finish and persist.");
                    yield return null;
                }

                homeType.GetMethod("Show", Internal).Invoke(home, new object[] { restored, last });
                var finishSeason = ContinueToSeasonSettlement(home, advance, close);
                while (finishSeason.MoveNext())
                    yield return finishSeason.Current;
                Require(CurrentDate() == close, "The 2019 spring calendar must reach May 29. " + CalendarStop(home));
                var (final, finalDay) = Reload(restored, close);
                Require(finalDay == close, "The May 29 checkpoint must preserve the end of the season.");
                foreach (var table in historical)
                    Require(table.Rows.SequenceEqual(final.GetStandings(table.ThroughDate).Rows),
                        $"The historical standings for {table.ThroughDate:yyyy-MM-dd} must survive the 2019 spring season.");
                foreach (int id in new[] { 211, 221, 231 })
                {
                    var table = final.GetSpring2019Standings(id, finalDay);
                    Require(table.SettledMatches == 132 && table.SettledAiMatches == (id == 221 ? 110 : 132) &&
                        table.Rows.All(row => row.Played == 22) &&
                        table.Rows.SequenceEqual(restored.GetSpring2019Standings(id, close).Rows) &&
                        final.GetSpring2019Fixtures(id, finalDay).Where(match => restored.GetAiResult(match) != null)
                            .All(match => final.GetAiResult(match)?.WinnerSide == restored.GetAiResult(match).WinnerSide),
                        "All three 2019 divisions must restore the same final rankings and results.");
                }
                var (postseason, postseasonDay) = Reload(final, close.AddDays(1));
                Require(postseasonDay == close.AddDays(1) &&
                    postseason.GetSpring2019Standings(221, postseasonDay).Rows.SequenceEqual(final.GetSpring2019Standings(221, close).Rows),
                    "The original regular-season table must stay readable when the career enters the postseason.");
                Debug.Log("2019 spring passed: actual November exchanges, December and January payroll, 221 promotion on January 1, 22 native BO1s, 374 AI fixtures, May 29 close and five-season reload.");
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
        }

        private static LegacyOpeningLeague Validate2019WinterTransfer(LegacyOpeningHomeView home, LegacyOpeningLeague league, DateTime day)
        {
            var notice = CareerButton(home, "Open Winter Transfer Market");
            Require(notice != null && notice.IsInteractable() &&
                home.GetComponentsInChildren<Text>().Any(label => label.name == "Winter Window Dates" &&
                    label.text.Contains(LegacyLeaguePreviewValidation.ExpectedProfileDate(day)) &&
                    label.text.Contains(LegacyLeaguePreviewValidation.ExpectedProfileDate(day.AddDays(29)))),
                "January 1 must reopen the unacknowledged original winter market notice after reload.");
            var market = typeof(LegacyOpeningLeague).GetProperty("ContractMarket", Internal).GetValue(league);
            var windowOpen = market.GetType().GetMethod("WindowOpen", Internal);
            bool OpenOn(DateTime when) => (bool)windowOpen.Invoke(market, new object[] { when });
            Require(!OpenOn(day.AddDays(-1)) && OpenOn(day) && OpenOn(day.AddDays(29)) && !OpenOn(day.AddDays(30)),
                "The original January window is open from January 1 through January 30.");

            // This route controls prior promotion ranks, so grant points in the fixture to exercise a real purchase.
            typeof(LegacyOpeningLeague).GetMethod("EarnCupPoints", Internal).Invoke(league, new object[] { 500 });
            notice.onClick.Invoke();
            var listings = ((System.Collections.IEnumerable)market.GetType().GetMethod("Listings", Internal)
                .Invoke(market, new object[] { day })).Cast<object>().ToArray();
            T Field<T>(object item, string name) => (T)item.GetType().GetField(name, Internal | BindingFlags.Public).GetValue(item);
            var transferBlock = market.GetType().GetMethod("TransferBlock", Internal);
            object listing = listings.Where(item => Field<int>(item, "SellerLevel") == 3 &&
                Field<LegacyOpeningConfig>(item, "Division").LeagueId == 221 &&
                !league.Teams.Any(team => team.Id == Field<LegacyOpeningLeague.LeagueTeam>(item, "Seller").Id) &&
                (string)transferBlock.Invoke(market, new[] { item, (object)day }) == string.Empty)
                .OrderBy(item => Field<long>(item, "Cash")).FirstOrDefault();
            Require(listing != null, "The market must offer an actual 2019 221 seller from the companion roster.");
            int index = Array.IndexOf(listings, listing);
            for (int page = 0; page < index / 10; page++)
                CareerButton(home, "Next Contract Page").onClick.Invoke();
            home.GetComponentsInChildren<Button>().Where(button => button.name == "Contract Candidate")
                .ElementAt(index % 10).onClick.Invoke();
            CareerButton(home, "Back To Listing").onClick.Invoke();
            var confirm = CareerButton(home, "Confirm Contract Transaction");
            Require(confirm != null && confirm.IsInteractable(), "The new market must accept the eligible listing.");
            var player = Field<LegacyOpeningLeague.LeagueMember>(listing, "Player");
            var seller = Field<LegacyOpeningLeague.LeagueTeam>(listing, "Seller");
            long balance = league.Balance - Field<long>(listing, "Cash");
            int points = league.CupPoints - Field<int>(listing, "CupPoints");
            confirm.onClick.Invoke();
            Require(league.Balance == balance && league.CupPoints == points &&
                league.ResolveFixtureClub(seller.OriginalSlotClubId).Members.All(member => member.Id != player.Id),
                "Buying from the actual companion club must update its roster and debit the quoted resources.");
            CareerButton(home, "Close Contract Market").onClick.Invoke();
            CareerButton(home, "Close Free Market").onClick.Invoke();

            var (restored, resumed) = Reload(league, day);
            typeof(LegacyOpeningHomeView).GetMethod("Show", Internal).Invoke(home, new object[] { restored, resumed });
            var roster = (IEnumerable<LegacyOpeningLeague.LeagueMember>)typeof(LegacyOpeningLeague)
                .GetProperty("AllPlayerMembers", Internal).GetValue(restored);
            Require(restored.Balance == balance && restored.CupPoints == points && roster.Any(member => member.Id == player.Id) &&
                restored.ResolveFixtureClub(seller.OriginalSlotClubId).Members.All(member => member.Id != player.Id) &&
                CareerButton(home, "Acknowledge Winter Transfer") == null,
                "The winter purchase and acknowledgement must both survive January 1 reload without appearing again.");
            Debug.Log("2019 winter market passed: original January dates, persistent mailbox acknowledgement, real companion-club purchase and reload.");
            return restored;
        }

        private static Button CareerButton(LegacyOpeningHomeView home, string name) =>
            home.GetComponentsInChildren<Button>().SingleOrDefault(button => button.name == name);

        private static void ValidateSpring2019Rosters(LegacyOpeningLeague league, DateTime newYear, DateTime first, DateTime last)
        {
            var lower = Summer2018Exchanges(league, 221, newYear);
            var upper = Summer2018Exchanges(league, 211, newYear);
            var allClubs = new HashSet<int>();
            foreach (int id in new[] { 211, 221, 231 })
            {
                var exchanges = id switch
                {
                    211 => upper.Select(pair => (pair.UpperClubId, pair.LowerClubId)),
                    221 => lower.Select(pair => (pair.UpperClubId, pair.LowerClubId))
                        .Concat(upper.Select(pair => (pair.LowerClubId, pair.UpperClubId))),
                    _ => lower.Select(pair => (pair.LowerClubId, pair.UpperClubId))
                };
                var bySlot = exchanges.ToDictionary(pair => pair.Item1, pair => pair.Item2);
                var prior = OpeningRoundSlots(league.GetSummer2018Fixtures(id, newYear));
                var schedule = league.GetSpring2019Fixtures(id, newYear);
                var actual = OpeningRoundSlots(schedule);
                Require(schedule.Count == 132 && schedule[0].Date == first.AddHours(11) && schedule[^1].Date == last.AddHours(11) &&
                    schedule.All(match => match.SeasonId == 2019000000 + id && match.MatchType == 1) &&
                    actual.SequenceEqual(prior.Select(club => bySlot.TryGetValue(club, out int next) ? next : club)) &&
                    actual.All(allClubs.Add), "The original spring rotation must preserve the real exchanged sign-up slots.");
            }
            Require(allClubs.Count == 36, "The January three-division list must use all and only the 36 original clubs.");
        }
    }
}
