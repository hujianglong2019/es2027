using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningWorldCup;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Fixture = ESportsClub.Club.LegacyRegularSchedule.Fixture;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace ESportsClub.Editor
{
    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static IEnumerator ValidateWorldCup2018Career() => ValidateWorldCupCareer(2018);

        internal static IEnumerator ValidateWorldCup2019Career() => ValidateWorldCupCareer(2019);

        internal static IEnumerator ValidateWorldCup2020Career() => ValidateWorldCupCareer(2020);

        internal static IEnumerator ValidateWorldCup2021Career() => ValidateWorldCupCareer(2021);

        internal static IEnumerator ValidateWorldCup2022Career() => ValidateWorldCupCareer(2022);

        internal static IEnumerator ValidateWorldCup2023Career() => ValidateWorldCupCareer(2023);

        private static IEnumerator ValidateWorldCupCareer(int year)
        {
            var league = CreateLeague();
            SettleControlledSeason(league, league.RegularFixtures, 1);
            var (promoted, july2017) = Reload(league, league.NextSeasonStartDate);
            SettleControlledSeason(promoted, promoted.GetNextSeasonFixtures(july2017), 1);
            var (superLeague, january) = Reload(promoted, promoted.WinterSeasonStartDate);
            league = superLeague;
            Require(league.GetEnrolledLeagueId(january) == 211, "Two actual 2017 promotions must open the Super League route.");

            if (year >= 2019)
            {
                SettleControlledSeason(league, league.GetSpring2018Fixtures(211, january), 1);
                var july2018 = league.Summer2018StartDate;
                (league, _) = Reload(league, july2018);
                SettleControlledSeason(league, league.GetSummer2018Fixtures(211, july2018), 1);
                (league, january) = Reload(league, league.Spring2019StartDate);
                Require(league.GetEnrolledLeagueId(january) == 211,
                    "The 2018 champion must retain its Super League place after the November exchange.");
            }

            if (year >= 2020)
            {
                SettleControlledSeason(league, league.GetSpring2019Fixtures(211, january), 1);
                SettlePriorWorldCup(league, MidSeason, january);
                var july2019 = league.Summer2019StartDate;
                (league, _) = Reload(league, july2019);
                SettleControlledSeason(league, league.GetSummer2019Fixtures(211, july2019), 1);
                SettlePriorWorldCup(league, GlobalFinals, july2019);
                (league, january) = Reload(league, league.Spring2020StartDate);
                Require(league.GetEnrolledLeagueId(january) == 211 &&
                    league.GetWorldCupStatus(GlobalFinals, january.AddDays(-1)).ChampionTeamId.HasValue,
                    "The player must keep the settled 211 seat and the 2019 Global Finals must reload into January.");
                ValidateTransferSellers(league, january, league.GetSpring2020Fixtures);
            }

            if (year >= 2021)
            {
                SettleControlledSeason(league, league.GetSpring2020Fixtures(211, january), 1);
                SettlePriorWorldCup(league, MidSeason, january);
                var summer2020 = league.Summer2020StartDate;
                (league, _) = Reload(league, summer2020);
                SettleControlledSeason(league, league.GetSummer2020Fixtures(211, summer2020), 1);
                SettlePriorWorldCup(league, GlobalFinals, summer2020);
                (league, january) = Reload(league, league.Spring2021StartDate);
                Require(league.GetEnrolledLeagueId(january) == 211 &&
                    league.GetWorldCupStatus(GlobalFinals, january.AddDays(-1)).ChampionTeamId.HasValue,
                    "The new year must reload the 2020 world finals and the true Super League sign-up.");
                ValidateTransferSellers(league, january, league.GetSpring2021Fixtures);
            }

            if (year >= 2022)
            {
                SettleControlledSeason(league, league.GetSpring2021Fixtures(211, january), 1);
                SettlePriorWorldCup(league, MidSeason, january);
                var july2021 = league.Summer2021StartDate;
                (league, _) = Reload(league, july2021);
                SettleControlledSeason(league, league.GetSummer2021Fixtures(211, july2021), 1);
                SettlePriorWorldCup(league, GlobalFinals, july2021);
                (league, january) = Reload(league, league.Spring2022StartDate);
                Require(league.GetEnrolledLeagueId(january) == 211 &&
                    league.GetWorldCupStatus(GlobalFinals, january.AddDays(-1)).ChampionTeamId.HasValue,
                    "The 2022 signup must retain the actual Super League seat and the 2021 World Finals.");
                ValidateTransferSellers(league, january, league.GetSpring2022Fixtures);
            }

            if (year >= 2023)
            {
                SettleControlledSeason(league, league.GetSpring2022Fixtures(211, january), 1);
                SettlePriorWorldCup(league, MidSeason, january);
                var july2022 = league.Summer2022StartDate;
                (league, _) = Reload(league, july2022);
                SettleControlledSeason(league, league.GetSummer2022Fixtures(211, july2022), 1);
                SettlePriorWorldCup(league, GlobalFinals, july2022);
                (league, january) = Reload(league, league.Spring2023StartDate);
                var pastFinals = league.GetWorldCupStatus(GlobalFinals, january.AddDays(-1));
                Require(league.GetEnrolledLeagueId(january) == 211 && pastFinals.ChampionTeamId.HasValue &&
                    pastFinals.SettledAiMatches.Count + pastFinals.SettledPlayerMatches.Count == 55,
                    "The 2023 signup must retain the actual Super League seat and all 2022 World Finals results.");
                ValidateTransferSellers(league, january, league.GetSpring2023Fixtures);
            }

            var spring = year switch
            {
                2018 => league.GetSpring2018Fixtures(211, january),
                2019 => league.GetSpring2019Fixtures(211, january),
                2020 => league.GetSpring2020Fixtures(211, january),
                2021 => league.GetSpring2021Fixtures(211, january),
                2022 => league.GetSpring2022Fixtures(211, january),
                _ => league.GetSpring2023Fixtures(211, january)
            };
            SettleControlledSeason(league, spring, 1);
            var springEnd = spring[^1].Date.Date.AddDays(1);
            int playerId = league.GetStandings(springEnd).Rows.Single(row => row.IsPlayer).TeamId;
            var payrollDay = new DateTime(year, 5, 31);
            var edition = league.GetWorldCupStatus(MidSeason, january).Definition;
            var juneQualification = edition.QualificationDate;
            var groupStart = edition.FirstMatch.Date;
            var semifinalDate = edition.KnockoutDates[0].Date;
            var finalDate = edition.KnockoutDates[^1].Date;
            var prizeDay = finalDate.AddDays(1);
            if (year == 2020)
                Require(springEnd == new DateTime(2020, 5, 28) && groupStart == new DateTime(2020, 6, 8) &&
                    semifinalDate == new DateTime(2020, 6, 13) && prizeDay == new DateTime(2020, 6, 16),
                    "The original leap-year competition offsets must advance one calendar day after February.");
            if (year >= 2021)
                Require(springEnd == new DateTime(year, 5, 29) && groupStart == new DateTime(year, 6, 9) &&
                    juneQualification == new DateTime(year, 6, 1) && semifinalDate == new DateTime(year, 6, 14) &&
                    finalDate == new DateTime(year, 6, 16) && prizeDay == new DateTime(year, 6, 17),
                    "The spring and Midseason offsets must follow the original non-leap year.");
            league.Settings.SetEmailAutoConfirmed(Email.CupSecretaryEnd, false);
            Require(league.GetWorldCupStatus(MidSeason, payrollDay).Entry == LegacyOpeningLeague.WorldCupEntry.BeforeQualification &&
                league.GetNextPlayerFixture(springEnd, _ => false) == null,
                "Before June qualification, calendar previews must not reveal or settle future player opponents.");

            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), host.transform, false);
            try
            {
                var homeType = typeof(LegacyOpeningHomeView);
                var date = homeType.GetProperty("CurrentDate", Internal);
                var advance = (Button)homeType.GetField("continueButton", Internal).GetValue(home);
                void Show(LegacyOpeningLeague club, DateTime day) =>
                    homeType.GetMethod("Show", Internal).Invoke(home, new object[] { club, day });
                DateTime CurrentDate() => (DateTime)date.GetValue(home);
                Button ButtonByName(string name) => home.GetComponentsInChildren<Button>().SingleOrDefault(button => button.name == name);
                Show(league, springEnd);
                home.SetMobaMatchRunner(LegacyMobaNativeRunner.Run);

                advance.onClick.Invoke();
                double deadline = Time.realtimeSinceStartupAsDouble + 45;
                while ((CurrentDate() != payrollDay || ButtonByName("Confirm Payroll") == null) &&
                    Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                Require(CurrentDate() == payrollDay && ButtonByName("Confirm Payroll") is { } pay && pay.IsInteractable(),
                    "The normal May payroll must still pause before the June championship. " + CalendarStop(home));
                ButtonByName("Confirm Payroll").onClick.Invoke();
                advance.onClick.Invoke();
                deadline = Time.realtimeSinceStartupAsDouble + 75;
                bool invitationRead = false;
                while ((CurrentDate() != groupStart || home.GetComponentInChildren<LegacyOpeningMobaOverview>() == null) &&
                    Time.realtimeSinceStartupAsDouble < deadline)
                {
                    if (!invitationRead && CurrentDate() == juneQualification &&
                        ButtonByName($"Cup Details {MidSeason}") != null &&
                        ButtonByName("Skip Cup Registration") is { } acknowledge && acknowledge.IsInteractable())
                    {
                        Require(ButtonByName("Confirm Cup Registration") == null &&
                            league.GetWorldCupStatus(MidSeason, juneQualification).Entry == LegacyOpeningLeague.WorldCupEntry.PlayerQualified,
                            "A qualified world cup entry is already reserved before acknowledging its letter.");
                        acknowledge.onClick.Invoke();
                        invitationRead = true;
                        yield return null;
                        advance.onClick.Invoke();
                    }
                    yield return null;
                }
                var opening = league.GetDuePlayerFixture(groupStart, _ => false);
                var entry = league.GetWorldCupStatus(MidSeason, juneQualification);
                Require(CurrentDate() == groupStart && opening is { IsWorldCup: true, CompetitionId: MidSeason, BestOf: 1 } &&
                    opening.Date == groupStart.AddHours(11) && entry.Entry == LegacyOpeningLeague.WorldCupEntry.PlayerQualified &&
                    entry.QualificationStandings.Count == 5 && entry.QualificationStandings[211].Rows[0].IsPlayer &&
                    entry.Groups.Single().Count == 10,
                    $"June draw {year}: {CurrentDate():yyyy-MM-dd}, {entry.Entry}, " +
                    $"first match={opening?.CompetitionId} {opening?.Date:yyyy-MM-dd HH:mm}, " +
                    $"standings={entry.QualificationStandings.Count}, groups={entry.Groups.Count()}. " + CalendarStop(home));

                StartNativeMatch(home, year * 10000 + 609);
                deadline = Time.realtimeSinceStartupAsDouble + 30;
                while (home.IsMobaMatchRunning && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                Require(league.GetMobaResult(opening)?.Statistics != null &&
                    league.GetWorldCupStatus(MidSeason, groupStart).GetGroupStandings(0)
                        .Single(row => row.TeamId == playerId).Played == 1,
                    "The native group match must add one actual match to the official World Cup table.");
                ButtonByName("Close MOBA Result").onClick.Invoke();

                int groupMatches = 1;
                for (DateTime day = groupStart; day < semifinalDate; day = day.AddDays(1))
                {
                    league.AdvanceAiMatchesThrough(day);
                    while (league.GetDuePlayerFixture(day, _ => false) is { IsWorldCup: true, BestOf: 1 })
                    {
                        PlayControlledWorldGame(league, day, true);
                        groupMatches++;
                    }
                }
                Require(groupMatches == 9 &&
                    league.GetWorldCupStatus(MidSeason, semifinalDate.AddDays(-1)).GetGroupStandings(0)
                        .Single(row => row.TeamId == playerId).Played == 9,
                    "All nine player BO1s must settle in the original group before the bracket can open.");

                league.AdvanceAiMatchesThrough(semifinalDate);
                var semifinal = league.GetDuePlayerFixture(semifinalDate, _ => false);
                Require(semifinal is { IsWorldCup: true, BestOf: 5 }, "The real group qualifiers must enter the original June BO5 semifinal.");
                if (year == 2018) LegacyOpeningCupValidation.ExportSeriesSample(league, semifinalDate, "MobaWorld");
                var nativeOpening = RunNativeWorldGame(league, semifinalDate, year * 10000 + 614);
                if (year == 2018) LegacyOpeningCupValidation.ExportSeriesSample(league, semifinalDate, "MobaWorldNext");
                PlayControlledWorldGame(league, semifinalDate, nativeOpening.WinnerSide != 0, withStats: year == 2018);
                Require(league.GetMobaGames(semifinal).Count == 2 && league.GetMobaResult(semifinal) == null,
                    "A semifinal at one win each must remain in progress.");
                var (resumedLeague, resumed) = Reload(league, semifinalDate);
                league = resumedLeague;
                semifinal = league.GetDuePlayerFixture(resumed, _ => false);
                var restoredGames = league.GetMobaGames(semifinal);
                Require(semifinal is { IsWorldCup: true, BestOf: 5 } && restoredGames.Count == 2 &&
                    restoredGames[0].Statistics?.Player.SequenceEqual(nativeOpening.Statistics.Player) == true &&
                    league.CreateDueMobaDraft(resumed, _ => false).GameNumber == 3,
                    "Reload must preserve the exact BO5, both games and the original native report.");
                if (year == 2018)
                {
                    var rotation = ValidateWorldCupRotation(home, Reload(league, resumed).League, resumed);
                    while (rotation.MoveNext())
                        yield return rotation.Current;
                }
                PlayControlledWorldGame(league, resumed, true);
                Require(league.GetMobaResult(semifinal) == null, "Two wins must not resolve a BO5.");
                PlayControlledWorldGame(league, resumed, true);
                Require(league.GetMobaResult(semifinal)?.GameNumber == 4, "The third win must close the semifinal.");

                league.AdvanceAiMatchesThrough(finalDate);
                var final = league.GetDuePlayerFixture(finalDate, _ => false);
                Require(final is { IsWorldCup: true, BestOf: 5 }, "The semifinal winner must open the original June BO5 final.");
                for (int i = 0; i < 3; i++)
                    PlayControlledWorldGame(league, finalDate, true);
                Require(league.GetWorldCupStatus(MidSeason, finalDate).ChampionTeamId == playerId,
                    "The third final win must make the actual club champion.");
                Show(league, finalDate);
                long cash = league.Balance;
                int points = league.CupPoints;
                advance.onClick.Invoke();
                deadline = Time.realtimeSinceStartupAsDouble + 25;
                while ((CurrentDate() != prizeDay || ButtonByName("Confirm Cup Reward") == null) &&
                    Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                Require(CurrentDate() == prizeDay && ButtonByName("Confirm Cup Reward") is { } prize && prize.IsInteractable(),
                    "A completed official title must send the original next-day personal prize letter.");
                ButtonByName("Confirm Cup Reward").onClick.Invoke();
                Require(league.Balance == cash + 400000 && league.CupPoints == points + 200,
                    "The original Midseason champion must receive 400,000 and 200 points exactly once.");

                (league, _) = Reload(league, prizeDay);
                Require(league.Balance == cash + 400000 && league.CupPoints == points + 200 &&
                    league.GetWorldCupStatus(MidSeason, prizeDay).ChampionTeamId == playerId,
                    "The claimed reward and June title must survive reload.");
                if (year >= 2021)
                {
                    Show(league, prizeDay);
                    var juneEnd = new DateTime(year, 6, 30);
                    var closing = ContinueSummer2019Calendar(home, advance, juneEnd);
                    while (closing.MoveNext())
                        yield return closing.Current;
                    var junePayroll = ButtonByName("Confirm Payroll");
                    Require(junePayroll != null && junePayroll.IsInteractable(),
                        "June payroll must still be available at the spring career boundary.");
                    long beforePayroll = league.Balance;
                    long payroll = WorldCupPayrollDue(league, juneEnd);
                    junePayroll.onClick.Invoke();
                    junePayroll.onClick.Invoke();

                    var (archived, archivedDay) = Reload(league, juneEnd);
                    Require(archivedDay == juneEnd && archived.Balance == beforePayroll - payroll &&
                        archived.GetWorldCupStatus(MidSeason, archivedDay).ChampionTeamId == playerId &&
                        archived.GetWorldCupStatus(GlobalFinals, new DateTime(year - 1, 12, 31)).ChampionTeamId.HasValue,
                        "The June checkpoint must preserve the paid salary, the new title and the previous year's Finals.");
                    league = archived;
                    Debug.Log($"{year} Midseason career passed: actual tables, native BO1 and BO5, partial-series reload, June 17 prize and June 30 payroll.");
                    if (year >= 2022)
                    {
                        Show(league, juneEnd);
                        var july = year == 2022 ? league.Summer2022StartDate : league.Summer2023StartDate;
                        var signup = ContinueSummer2019Calendar(home, advance, july);
                        while (signup.MoveNext())
                            yield return signup.Current;
                        Require(CurrentDate() == new DateTime(year, 7, 1) &&
                            league.GetEnrolledLeagueId(CurrentDate()) == 211 &&
                            league.GetWorldCupStatus(MidSeason, CurrentDate()).ChampionTeamId == playerId,
                            "Continue after June payroll must enter the actual summer signup with the June title intact.");
                        CareerButton(home, "Skip Cup Registration")?.onClick.Invoke();
                    }
                }

                var december = ValidateDecemberWorldCup(league, home, year);
                while (december.MoveNext())
                    yield return december.Current;
                Debug.Log($"{year} world career passed: both events qualified from five-region tables, native BO1 and BO5, full BO5 reload and both original championship rewards.");
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
        }

        private static IEnumerator ValidateDecemberWorldCup(LegacyOpeningLeague league, LegacyOpeningHomeView home, int year)
        {
            var summerStart = year switch
            {
                2020 => league.Summer2020StartDate,
                2021 => league.Summer2021StartDate,
                2022 => league.Summer2022StartDate,
                2023 => league.Summer2023StartDate,
                _ => new DateTime(year, 7, 1)
            };
            (league, _) = Reload(league, summerStart);
            Func<int, DateTime, IReadOnlyList<Fixture>> getFixtures = year switch
            {
                2018 => league.GetSummer2018Fixtures,
                2019 => league.GetSummer2019Fixtures,
                2020 => league.GetSummer2020Fixtures,
                2021 => league.GetSummer2021Fixtures,
                2022 => league.GetSummer2022Fixtures,
                _ => league.GetSummer2023Fixtures
            };
            if (year >= 2019)
                ValidateTransferSellers(league, summerStart, getFixtures);
            var summer = getFixtures(211, summerStart);
            SettleControlledSeason(league, summer, 1);
            int playerId = league.GetStandings(summer[^1].Date.Date.AddDays(1)).Rows.Single(row => row.IsPlayer).TeamId;
            var edition = league.GetWorldCupStatus(GlobalFinals, summerStart).Definition;
            var qualifies = edition.QualificationDate;
            var firstMatch = edition.FirstMatch.Date;
            if (year == 2020)
                Require(summerStart == new DateTime(2020, 6, 30) && firstMatch == new DateTime(2020, 12, 10) &&
                    edition.KnockoutDates.Select(day => day.Day).SequenceEqual(new[] { 17, 18, 20 }),
                    "The leap-year Global Finals must retain its original December day offsets.");
            if (year >= 2021)
                Require(summerStart == new DateTime(year, 7, 1) && qualifies == new DateTime(year, 12, 1) &&
                    firstMatch == new DateTime(year, 12, 11) &&
                    edition.KnockoutDates.Select(day => day.Day).SequenceEqual(new[] { 18, 19, 21 }),
                    "The World Finals must use the original non-leap-year offsets.");
            league.AdvanceAiMatchesThrough(qualifies);
            var global = league.GetWorldCupStatus(GlobalFinals, qualifies);
            Require(global.Entry == LegacyOpeningLeague.WorldCupEntry.PlayerQualified &&
                global.QualificationStandings.Count == 5 && global.QualificationStandings[211].Rows[0].IsPlayer &&
                global.Groups.Count == 4 && global.Groups.All(group => group.Count == 4),
                "The actual summer champion must enter the December Global Finals from the five real tables.");
            league.AdvanceAiMatchesThrough(firstMatch);
            var fixture = league.GetDuePlayerFixture(firstMatch, _ => false);
            Require(fixture is { IsWorldCup: true, CompetitionId: GlobalFinals, BestOf: 1 } &&
                RunNativeWorldGame(league, firstMatch, year * 10000 + 1211).Statistics != null,
                "A qualified player must be able to play a native Global Finals group fixture at the original date.");
            (league, _) = Reload(league, firstMatch);
            var standings = league.GetWorldCupStatus(GlobalFinals, firstMatch);
            int ownGroup = standings.Groups.ToList().FindIndex(group => group.Any(team => team.Id == playerId));
            Require(standings.GetGroupStandings(ownGroup).Single(row => row.TeamId == playerId).Played == 1 &&
                league.GetWorldCupStatus(MidSeason, firstMatch).ChampionTeamId == playerId &&
                league.GetWorldCupStatus(GlobalFinals, new DateTime(2017, 12, 31)).ChampionTeamId.HasValue,
                "Reload must preserve the December native result and keep both years' editions separate.");

            var knockoutDates = standings.Definition.KnockoutDates.Select(day => day.Date).ToArray();
            int playerGroupGames = 1;
            for (var day = firstMatch; day < knockoutDates[0]; day = day.AddDays(1))
            {
                league.AdvanceAiMatchesThrough(day);
                while (league.GetDuePlayerFixture(day, _ => false) is { IsWorldCup: true, BestOf: 1 })
                {
                    PlayControlledWorldGame(league, day, true);
                    playerGroupGames++;
                }
            }
            Require(playerGroupGames == 6, "A Global Finals group must contain six player BO1s in the original rotation.");
            foreach (var round in knockoutDates)
            {
                league.AdvanceAiMatchesThrough(round);
                var due = league.GetDuePlayerFixture(round, _ => false);
                Require(due is { IsWorldCup: true, CompetitionId: GlobalFinals, BestOf: 5 },
                    "Each qualified Global Finals playoff round must be a playable BO5.");
                if (round == knockoutDates[0])
                {
                    var opening = RunNativeWorldGame(league, round, year * 10000 + 1218);
                    Require(opening.Statistics != null, "The Global Finals quarterfinal must accept a native BO5 game.");
                    if (year >= 2022)
                    {
                        (league, _) = Reload(league, round);
                        due = league.GetDuePlayerFixture(round, _ => false);
                        Require(due is { IsWorldCup: true, CompetitionId: GlobalFinals, BestOf: 5 } &&
                            league.GetMobaGames(due).Single().Statistics?.Player.SequenceEqual(opening.Statistics.Player) == true &&
                            league.CreateDueMobaDraft(round, _ => false).GameNumber == 2,
                            "The December quarterfinal must resume from its original first BO5 game and scorecard.");
                    }
                }
                while (league.GetMobaResult(due) == null)
                    PlayControlledWorldGame(league, round, true);
            }

            var finalDate = knockoutDates[^1];
            var deliveryDay = finalDate.AddDays(1);
            Require(league.GetWorldCupStatus(GlobalFinals, finalDate).ChampionTeamId == playerId,
                "Winning the last December BO5 must settle the player's original Global Finals title.");
            // The accelerated summer schedule bypasses June's 408 letter and cup announcement.
            LegacyOpeningCupRegistrationValidation.SettleWorldCupCalendarMail(league, finalDate);
            if (year == 2018)
                LegacyOpeningCupValidation.ExportSeriesSample(league, finalDate, "MobaWorldTitle");
            var homeType = typeof(LegacyOpeningHomeView);
            homeType.GetMethod("Show", Internal).Invoke(home, new object[] { league, finalDate });
            ((Button)homeType.GetField("continueButton", Internal).GetValue(home)).onClick.Invoke();
            bool celebrated = false;
            Button reward = null;
            var date = homeType.GetProperty("CurrentDate", Internal);
            double deadline = Time.realtimeSinceStartupAsDouble + 25;
            while (Time.realtimeSinceStartupAsDouble < deadline)
            {
                var keep = home.transform.parent.Find("World Champions/Keep Managing");
                if (keep != null && keep.gameObject.activeInHierarchy)
                {
                    Require(!celebrated && (DateTime)date.GetValue(home) == deliveryDay &&
                        home.transform.parent.Find("World Champions/CG").GetComponent<Image>().sprite != null,
                        "Celebrate the world title once, on its delivery date, before claiming the prize.");
                    celebrated = true;
                    keep.GetComponent<Button>().onClick.Invoke();
                }
                reward = home.GetComponentsInChildren<Button>().SingleOrDefault(button => button.name == "Confirm Cup Reward");
                if ((DateTime)date.GetValue(home) == deliveryDay && reward != null)
                    break;
                if (celebrated)
                {
                    var other = home.GetComponentsInChildren<Button>().FirstOrDefault(b =>
                        (b.name == "Confirm Cup Notice" || b.name == "Decline Champion Award") && b.IsInteractable());
                    if (other != null)
                    {
                        other.onClick.Invoke();
                        homeType.GetMethod("OpenRequiredMail", Internal).Invoke(home, null);
                    }
                }
                yield return null;
            }
            Require(celebrated && reward != null && reward.IsInteractable(),
                $"December prize missing after title={celebrated}, day={date.GetValue(home)}, mail=" +
                string.Join(",", home.GetComponentsInChildren<Button>().Where(b => b.IsInteractable() &&
                    (b.name.StartsWith("Confirm ") || b.name.StartsWith("Decline "))).Select(b => b.name)));
            long balance = league.Balance;
            int points = league.CupPoints;
            reward.onClick.Invoke();
            (league, _) = Reload(league, deliveryDay);
            Require(league.Balance == balance + 1000000 && league.CupPoints == points + 200 &&
                league.GetWorldCupStatus(GlobalFinals, deliveryDay).ChampionTeamId == playerId,
                "The original Global Finals title and 1,000,000 cash and 200 points must survive the December reload.");
            if (year >= 2020)
            {
                Require(deliveryDay == new DateTime(year, 12, year == 2020 ? 21 : 22),
                    "The Global Finals must pay the day after its original final.");
                homeType.GetMethod("Show", Internal).Invoke(home, new object[] { league, deliveryDay });
                var advance = (Button)homeType.GetField("continueButton", Internal).GetValue(home);
                var yearEnd = new DateTime(year, 12, 31);
                var calendar = ContinueSummer2019Calendar(home, advance, yearEnd);
                while (calendar.MoveNext())
                    yield return calendar.Current;
                var pay = CareerButton(home, "Confirm Payroll");
                Require(pay != null && pay.IsInteractable(), "Continue must reach December payroll after the Global Finals.");
                long beforePayroll = league.Balance;
                long payroll = WorldCupPayrollDue(league, yearEnd);
                pay.onClick.Invoke();
                pay.onClick.Invoke();
                var (archived, dateAfterReload) = Reload(league, yearEnd);
                Require(dateAfterReload == yearEnd && archived.Balance == beforePayroll - payroll &&
                    archived.GetWorldCupStatus(MidSeason, yearEnd).ChampionTeamId == playerId &&
                    archived.GetWorldCupStatus(GlobalFinals, yearEnd).ChampionTeamId == playerId,
                    "The year-end checkpoint must preserve both world titles and the salary settlement.");
            }
        }

        private static void SettlePriorWorldCup(LegacyOpeningLeague league, int id, DateTime start)
        {
            var edition = league.GetWorldCupStatus(id, start).Definition;
            for (var day = edition.FirstMatch.Date; day <= edition.KnockoutDates[^1].Date; day = day.AddDays(1))
            {
                league.AdvanceAiMatchesThrough(day);
                while (league.GetDuePlayerFixture(day, _ => false) is { IsWorldCup: true })
                    PlayControlledWorldGame(league, day, false);
            }

            var delivery = edition.KnockoutDates[^1].Date.AddDays(1);
            InvokeRegionalCup(league, "AdvanceWorldCupRewardsThrough", delivery);
            var rewards = ReadRegionalCup(league, "CupRewards");
            var award = RegionalCupItems(InvokeRegionalCup(rewards, "Visible", delivery)).Single(item =>
                (int)ReadRegionalCup(item, "CupId") == id && (DateTime)ReadRegionalCup(item, "Day") == delivery);
            Require((bool)InvokeRegionalCup(rewards, "TryClaim", award),
                "The prior edition's prize letter must be settled before proceeding to the next season.");
        }

        private static long WorldCupPayrollDue(LegacyOpeningLeague league, DateTime date)
        {
            var payroll = ReadRegionalCup(league, "Payroll");
            var bill = RegionalCupItems(InvokeRegionalCup(payroll, "VisibleStatements", date))
                .Single(item => (DateTime)ReadRegionalCup(item, "Day") == date);
            var lines = RegionalCupItems(ReadRegionalCup(bill, "Salaries")).ToArray();
            long wages = lines.Sum(item => (long)ReadRegionalCup(item, "salary"));
            long bonuses = lines.Sum(item => (long)ReadRegionalCup(item, "seasonBonus"));
            long salaryDue = (long)InvokeRegionalCup(league, "MonthlyPayrollOn", date);
            Require(!(bool)ReadRegionalCup(bill, "IsPaid") && lines.Length >= 5 &&
                wages == salaryDue && bonuses >= 0 && wages + bonuses == (long)ReadRegionalCup(bill, "Amount"),
                $"The {date:yyyy-MM-dd} statement must reconcile {lines.Length} lines, " +
                $"{wages} wages against {salaryDue} due and {bonuses} title bonuses.");
            return wages + bonuses;
        }

        private static void ValidateTransferSellers(LegacyOpeningLeague league, DateTime window,
            Func<int, DateTime, IReadOnlyList<Fixture>> getFixtures)
        {
            var sellers = ((IEnumerable<(LegacyOpeningLeague.LeagueTeam Team, LegacyOpeningConfig Division)>)
                typeof(LegacyOpeningLeague).GetMethod("GetTransferSellers", Internal)
                    .Invoke(league, new object[] { window })).ToDictionary(seller => seller.Team.Id, seller => seller.Division.Level);
            var teamIds = new[] { 211, 221, 231 }.SelectMany((id, tier) => getFixtures(id, window)
                .SelectMany(fixture => new[] { fixture.ScheduledClub1Id, fixture.ScheduledClub2Id }).Distinct()
                .Select(club => (Club: league.ResolveFixtureClub(club).Id, Level: 4 - tier))).ToArray();
            var playerId = league.GetStandings(window).Rows.Single(row => row.IsPlayer).TeamId;
            Require(sellers.Count == 35 && teamIds.Where(team => team.Club != playerId)
                    .All(team => sellers.TryGetValue(team.Club, out int level) && level == team.Level),
                "Transfer sellers must come from the newly signed domestic rosters at their actual levels.");
        }

        // Use a separate checkpoint so the extra signing cannot change the payroll and reward assertions.
        private static IEnumerator ValidateWorldCupRotation(LegacyOpeningHomeView home, LegacyOpeningLeague league, DateTime day)
        {
            LegacyOpeningLeague.LeagueTeam Team() => (LegacyOpeningLeague.LeagueTeam)ReadRegionalCup(league, "PlayerTeam");
            var outgoing = Team().Members[4];
            var original = Team().MobaTactics.GetPickPreferences(4).ToArray();
            var incoming = LegacyOpeningCupValidation.SignSeriesReserve(league, day);
            Require((bool)InvokeRegionalCup(league, "TryStartReserve", incoming, 4), "Rotate Support at 1-1.");
            Team().MobaTactics.AddPick(4, 6);
            var third = RunNativeWorldGame(league, day, 20180615);
            Require(third.GameNumber == 3 && third.Statistics.Player[4].MemberId == incoming.Id &&
                league.GetMobaResult(third.Fixture) == null, "The substitute plays game three, before either side has three wins.");
            (league, _) = Reload(league, day);
            var returning = RegionalCupItems(ReadRegionalCup(league, "Reserves")).Cast<LegacyOpeningLeague.LeagueMember>()
                .Single(member => member.Id == outgoing.Id);
            Require(Team().Members[4].Id == incoming.Id && Team().MobaTactics.GetPickPreferences(4)[0] == 6 &&
                (bool)InvokeRegionalCup(league, "TryStartReserve", returning, 4) &&
                Team().MobaTactics.GetPickPreferences(4).SequenceEqual(original), "Reload and restore the original Support priorities.");
            PlayControlledWorldGame(league, day, third.WinnerSide != 0, withStats: true);
            (league, _) = Reload(league, day);
            var decider = league.GetDuePlayerFixture(day, _ => false);
            Require(decider is { IsWorldCup: true, BestOf: 5 } && league.GetMobaGames(decider).Count == 4 &&
                league.GetMobaGames(decider)[2].Statistics.Player[4].MemberId == incoming.Id &&
                Team().Members[4].Id == outgoing.Id, "Reopen at 2-2 without changing earlier scorecards.");
            LegacyOpeningCupValidation.ExportSeriesSample(league, day, "MobaWorldDecider");
            InvokeRegionalCup(home, "Show", league, day);
            Require(home.TryShowMatchDay(day, _ => false), "Prepare the deciding game at 2-2.");
            var overview = home.GetComponentInChildren<LegacyOpeningMobaOverview>();
            LegacyOpeningCupValidation.ValidateCupPage(home, league, overview, decider,
                PlayerPrefs.GetInt("ESC2027.Language", 0) == 1);
            ((UnityEngine.UI.Button)ReadRegionalCup(overview, "overviewTab")).onClick.Invoke();
            LegacyOpeningCupValidation.ValidatePregameReports(home, league, overview, decider,
                PlayerPrefs.GetInt("ESC2027.Language", 0) == 1);
            league = LegacyOpeningCupValidation.ValidateDeciderPreparation(home, league, day);
            LegacyOpeningMobaDraft draft;
            (league, draft) = LegacyOpeningCupValidation.ValidatePartialDraft(home, league, day, 201806, 5, overview);
            InvokeRegionalCup(home, "ParkDraft");
            bool english = PlayerPrefs.GetInt("ESC2027.Language", 0) == 1;
            int seed = (int)InvokeRegionalCup(draft, "GetSimulationSeed");
            var picks = draft.PlayerPicks.ToArray();
            var parked = LegacyOpeningCupValidation.CaptureParked(home, league, day);
            (league, draft) = LegacyOpeningCupValidation.RestoreParked(home, parked, day, seed);
            decider = draft.Fixture;
            Require(draft.GameNumber == 5 && draft.PlayerPicks.SequenceEqual(picks) &&
                league.GetMobaGames(decider)[2].Statistics.Player[4].MemberId == incoming.Id,
                "Restoring the decider must retain all five picks and the game-three substitute.");
            LegacyOpeningCupValidation.ValidateParkedReport(home, league, draft, english);
            var fifth = draft.CreateMatchInput(seed);
            var clock = new LegacyMobaMatchClock(false);
            clock.BeginTick(false, true, 0, 0);
            float ReserveMorale() => (float)InvokeRegionalCup(ReadRegionalCup(league, "TeamRelations"),
                "GetBaseMorale", incoming.Id);
            float before = ReserveMorale();
            var stats = LegacyOpeningCupValidation.NativeGame(fifth);
            Require((bool)InvokeRegionalCup(home, "CompleteMobaMatch", fifth, clock, stats.Player, stats.Opponent, stats.Statistics) &&
                !home.TryCompleteMobaMatch(fifth, clock, default, default) &&
                league.GetMobaResult(decider)?.GameNumber == 5 && league.GetDuePlayerFixture(day, _ => false) == null &&
                home.ShowMobaResult(league.GetMobaResult(decider)), "The third victory ends this BO5 exactly once.");
            var report = home.transform.Find("MOBA Result/Result Panel");
            Require(LegacyMobaNativeClubValidation.DisplayedScore(report) == "3 : 2" &&
                report.Find("Outcome").GetComponent<Text>().text.Contains(english ? "Series won" : "系列赛获胜"),
                "The deciding report must distinguish the series victory from one game win.");
            report.Find("Show Game Performance").GetComponent<Button>().onClick.Invoke();
            LegacyMobaSpectatorValidation.ValidatePerformance(report, league.GetMobaResult(decider), english);
            report.Find("Show Match Morale").GetComponent<Button>().onClick.Invoke();
            Require(!report.Find("Game Performance").gameObject.activeSelf, "Morale replaces the deciding game's stats.");
            var support = report.Find("Match Morale").GetComponentsInChildren<Button>().Single(item =>
                item.transform.Find("First appearance").GetComponent<Text>().text.StartsWith(english ? "Game 3" : "第3局"));
            var emotion = support.transform.Find("morale");
            Require(emotion.gameObject.activeInHierarchy && emotion.Find("EmotionOrg/Type").GetComponent<Text>().text.Length > 0 &&
                emotion.Find("EmotionNow/Type").GetComponent<Text>().text.Length > 0,
                "The benched support has a before and after mood on the BO5 receipt.");
            support.onClick.Invoke();
            Require(report.Find("Match Details").GetComponent<Text>().text.Contains(english ? "Game 3" : "第 3 局"),
                "The benched Support must lead to game three, even from the fifth game.");
            report.Find("Close MOBA Result").GetComponent<Button>().onClick.Invoke();
            (league, _) = Reload(league, day);
            var settled = (LegacyOpeningLeague.PlayerFixture)InvokeRegionalCup(league, "FindScheduledPlayerFixture",
                decider.Date, ReadRegionalCup(decider, "SeasonId"), ReadRegionalCup(decider, "MatchId"));
            var games = league.GetMobaGames(settled);
            Require(games[4].Statistics.Player.SequenceEqual(stats.Statistics.Player) &&
                games[4].Statistics.Opponent.SequenceEqual(stats.Statistics.Opponent) &&
                games[2].Statistics.Player.SequenceEqual(third.Statistics.Player),
                "Reload the BO5 without replacing the third game's damage with the decider's.");
            float gain = LegacyOpeningCupValidation.MoraleAmount(games[4], incoming.Id);
            Require(gain is >= 1f and <= 2.5f && Math.Abs(ReserveMorale() - before - gain) < 0.0001f &&
                games.Count == 5 && games.Count(game => game.WinnerSide == 0) == 3 &&
                league.GetMobaResult(settled) == games[4] && league.GetDuePlayerFixture(day, _ => false) == null,
                "Reload the 3-2 victory without scheduling game six.");

            // Keep the controlled victory above. Independently play the same parked BP to either outcome.
            yield return null;
            home.EnableNativeMobaMatchRunner();
            (league, draft) = LegacyOpeningCupValidation.RestoreParked(home, parked, day, seed);
            LegacyOpeningCupValidation.ValidateParkedReport(home, league, draft, english);
            var live = LegacyMobaSpectatorValidation.ValidateDeciderPause(home, league, draft.CreateMatchInput(seed));
            while (live.MoveNext())
                yield return live.Current;
            home.SetMobaMatchRunner(LegacyMobaNativeRunner.Run);
        }

        private static LegacyOpeningMobaMatchInput DraftWorldGame(LegacyOpeningLeague league, DateTime day, int seed)
        {
            var draft = league.CreateDueMobaDraft(day, _ => false);
            draft.PassRemainingTurns();
            var random = new Random(seed);
            while (!draft.IsComplete)
                draft.AdvanceAutomatic(random);
            return draft.CreateMatchInput(seed);
        }

        private static LegacyOpeningMobaResult RunNativeWorldGame(LegacyOpeningLeague league, DateTime day, int seed)
        {
            var input = DraftWorldGame(league, day, seed);
            LegacyOpeningMobaMatchRunResult? completed = null;
            var run = LegacyMobaNativeRunner.Run(input, result => completed = result);
            while (run.MoveNext()) { }
            Require(completed is { } result && league.TryRecordMobaResult(input, result.Clock,
                result.Player, result.Opponent, result.Statistics), "The native World Cup game must settle exactly once.");
            return league.GetMobaGames(input.Fixture)[^1];
        }

        private static void PlayControlledWorldGame(LegacyOpeningLeague league, DateTime day, bool win, bool withStats = false)
        {
            var input = DraftWorldGame(league, day, 201806);
            var clock = new LegacyMobaMatchClock(false);
            clock.BeginTick(!win, win, 0, 0);
            var stats = withStats ? LegacyOpeningCupValidation.NativeGame(input) : default;
            Require(league.TryRecordMobaResult(input, clock, stats.Player, stats.Opponent, stats.Statistics),
                "The controlled result must settle via the real World Cup result and series path.");
        }
    }
}
