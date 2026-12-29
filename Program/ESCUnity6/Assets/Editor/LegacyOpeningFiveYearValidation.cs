using System;
using System.IO;
using System.Linq;
using ESportsClub.Club;
using UnityEditor;
using UnityEngine;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Game = ESportsClub.Club.LegacyOpeningConfig.Game;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningFiveYearValidation
    {
        [MenuItem("Tools/ESports Club/Validate Five Career Years")]
        public static void Run() => LegacyOpeningRegularSeasonValidation.ValidateFiveCareerYears();

        public static void RunRetirement()
        {
            LegacyOpeningRegularSeasonValidation.ValidateRetirement();
            LegacyOpeningRegularSeasonValidation.ValidateRetirementEndFlows();
        }
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static void ValidateFiveCareerYears()
        {
            string output = Environment.GetEnvironmentVariable("ES2027_LONG_RUN_REPORT") ??
                $"Builds/FiveYear-{DateTime.UtcNow:yyyyMMdd-HHmmss}";
            Directory.CreateDirectory(output);
            string report = Path.Combine(output, "years.csv");
            File.WriteAllText(report, "game,year,opening,income,expense,closing,registered,retired,aiRetired,matches,aiMatches,leagueChanges,finalLeague\n");

            foreach (Game game in new[] { Game.MOBA, Game.FPS })
            {
                var config = LegacyOpeningConfig.Load("CHN", game, 2, LegacyOpeningConfig.Finance.Rich);
                var league = new LegacyOpeningLeague(config, new LegacyOpeningLeague.ClubIdentity(
                    $"Long QA {game}", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang"), 17729, 38467);
                league.SelectLeague(config.LeagueId);
                league.ConfirmTeam();
                foreach (var type in new[]
                {
                    Email.Welcome, Email.MatchPreAnalyze, Email.CupRegister, Email.CupSponsorRemind,
                    Email.LeagueSponsorGet, Email.LeagueRoundResult, Email.Event
                })
                    league.Settings.SetEmailEnabled(type, false);

                long opening = league.Balance;
                int previousLeague = config.LeagueId, leagueChanges = 0, played = 0, aiPlayed = 0, lastSeason = 0;
                DateTime day = league.OpeningDate;
                DateTime end = new DateTime(day.Year + 5, 1, 1);
                try
                {
                    for (; day <= end; day = day.AddDays(1))
                    {
                        if (day > league.OpeningDate)
                            InvokeRegionalCup(league, "AdvanceManagementDay", day);
                        SettleFinance(league, day);
                        CompleteRegistration(league, day);

                        int enrolled = league.GetEnrolledLeagueId(day);
                        if (enrolled != previousLeague)
                        {
                            leagueChanges++;
                            previousLeague = enrolled;
                        }

                        int onDay = 0;
                        while (league.GetDuePlayerFixture(day, _ => false) is { } fixture)
                        {
                            Require(onDay++ < 18, $"Unsettled {game} fixture on {day:yyyy-MM-dd}.");
                            bool win = day.Year != 2018 || day.Month <= 6 || fixture.IsFriendly;
                            if (game == Game.MOBA)
                            {
                                PlayRegionalGame(league, day, native: false, win: win);
                                if (league.GetMobaResult(fixture) != null)
                                    InvokeRegionalCup(ReadRegionalCup(league, "MatchMail"), "RecordResult", fixture);
                            }
                            else
                                PlayLongRunFpsFixture(league, fixture, win);
                            if (!fixture.IsFriendly && (game == Game.FPS || league.GetMobaResult(fixture) != null))
                                played++;
                        }
                        SettleFinance(league, day);

                        // Check both seasonal tables and a full year-end save. The second split remains active in December.
                        if (day.Month == 6 && day.Day == 28 || day.Month == 12 && day.Day == 28)
                        {
                            var table = league.GetStandings(day);
                            if (table.SeasonId != lastSeason)
                            {
                                aiPlayed += table.SettledAiMatches;
                                lastSeason = table.SeasonId;
                            }
                        }
                        if (day.Month != 12 || day.Day != 31)
                            continue;

                        var movements = CashJournal(league, day.Year);
                        long income = movements.Where(entry => entry.Amount > 0).Sum(entry => entry.Amount);
                        long expense = -movements.Where(entry => entry.Amount < 0).Sum(entry => entry.Amount);
                        Require(opening + income - expense == league.Balance && played > 0 && aiPlayed > 0,
                            $"Year-end reconciliation failed for {game} {day.Year}.");
                        int[] members = RosterIds(league);
                        int retired = RegionalCupItems(InvokeRegionalCup(league, "CaptureRetiredPlayers")).Length;
                        int aiRetired = RegionalCupItems(InvokeRegionalCup(league, "CaptureAiRetirements")).Length;
                        var standings = league.GetStandings(day);
                        var (loaded, _) = Reload(league, day);
                        var reopened = loaded.GetStandings(day);
                        Require(loaded.Balance == league.Balance && CashJournal(loaded, day.Year).SequenceEqual(movements) &&
                            RosterIds(loaded).SequenceEqual(members) && StandingsRows(reopened).SequenceEqual(StandingsRows(standings)) &&
                            RegionalCupItems(InvokeRegionalCup(loaded, "CaptureRetiredPlayers")).Length == retired &&
                            RegionalCupItems(InvokeRegionalCup(loaded, "CaptureAiRetirements")).Length == aiRetired,
                            $"Year-end journals or registrations did not reload for {game} {day.Year}.");
                        string row = $"{game},{day.Year},{opening},{income},{expense},{loaded.Balance},{members.Length},{retired},{aiRetired},{played},{aiPlayed},{leagueChanges},{enrolled}";
                        File.AppendAllText(report, row + Environment.NewLine);
                        Debug.Log("D4 year passed " + row);
                        league = loaded;
                        opening = league.Balance;
                        played = aiPlayed = leagueChanges = 0;
                    }
                }
                catch
                {
                    string failure = Path.Combine(output, $"{game}-{day:yyyyMMdd}-first-failure.json");
                    var saved = InvokeRegionalCup(league, "CaptureCheckpoint", day);
                    File.WriteAllText(failure, JsonUtility.ToJson(saved, true));
                    throw;
                }
            }
            Debug.Log($"Five career years validated: ten annual reconciliations and the next opening window. {output}");
        }

        private static void SettleFinance(LegacyOpeningLeague league, DateTime day)
        {
            var payroll = ReadRegionalCup(league, "Payroll");
            foreach (var receipt in RegionalCupItems(InvokeRegionalCup(payroll, "VisibleStatements", day)))
                InvokeRegionalCup(payroll, "TryPay", receipt);

            var maintenance = ReadRegionalCup(league, "FacilityMaintenance");
            foreach (var receipt in RegionalCupItems(InvokeRegionalCup(maintenance, "Visible", day)))
                InvokeRegionalCup(maintenance, "TryPay", receipt, day);

            var tournament = ReadRegionalCup(league, "LeagueResultMail");
            foreach (var receipt in RegionalCupItems(InvokeRegionalCup(tournament, "VisibleTeamSeasons", day)))
                InvokeRegionalCup(tournament, "TryClaim", receipt, day);

            var awards = ReadRegionalCup(league, "CupRewards");
            foreach (var receipt in RegionalCupItems(InvokeRegionalCup(awards, "Visible", day)))
                InvokeRegionalCup(awards, "TryClaim", receipt);

            var matchMail = ReadRegionalCup(league, "MatchMail");
            foreach (var receipt in RegionalCupItems(InvokeRegionalCup(matchMail, "Visible", day)))
                InvokeRegionalCup(matchMail, "TryAcknowledgeOn", receipt, day);
        }

        private static void PlayLongRunFpsFixture(LegacyOpeningLeague league, LegacyOpeningLeague.PlayerFixture fixture, bool win)
        {
            // A best-of-three must commit its maps first. Use a split start to exercise the
            // decider while keeping one result per fixture in the annual reconciliation.
            int[] maps = fixture.BestOf == 3 ? new[] { 4, 2, 1 } : new[] { 4 };
            string context = $"FPS {fixture.Date:yyyy-MM-dd} BO{fixture.BestOf}";
            Require(fixture.BestOf == maps.Length && (bool)InvokeRegionalCup(league, "TrySetFpsSeriesMaps", fixture, maps),
                $"Could not confirm maps for {context}.");
            for (int index = 0; index < maps.Length; index++)
            {
                bool mapWin = index == 1 ? !win : win;
                Require((int?)InvokeRegionalCup(league, "NextFpsSeriesMap", fixture) == maps[index] &&
                    league.TryRecordFpsMatch(fixture, 17729 + index, mapWin ? 16 : 10, mapWin ? 10 : 16, maps[index]),
                    $"Could not record map {index + 1} of {context}.");
                var settled = league.GetFpsMatchResult(fixture);
                Require(index + 1 == maps.Length
                    ? settled != null && (settled.WinnerTeamId == fixture.Team1Id) == win
                    : settled == null, $"Incorrect series settlement after map {index + 1} of {context}.");
            }
        }

        private static void CompleteRegistration(LegacyOpeningLeague league, DateTime day)
        {
            var market = ReadRegionalCup(league, "Recruitment");
            var choiceType = market.GetType().GetNestedType("Choice", Internal);
            while ((bool)ReadRegionalCup(league, "NeedsStartingPlayers"))
            {
                var choice = Activator.CreateInstance(choiceType, Internal, null, new object[] { 3, 1, 1, 1 }, null);
                var candidates = Market(market, day);
                if (candidates.Length == 0 && league.GetDuePlayerFixture(day, _ => false) == null)
                {
                    Debug.Log($"D4 unfilled roster on {day:yyyy-MM-dd}, waiting for the next market day.");
                    return;
                }
                Require(candidates.Any(candidate => (bool)InvokeRegionalCup(market, "TrySign", candidate, day, choice)),
                    $"Could not fill the starting roster on {day:yyyy-MM-dd}, with {candidates.Length} candidates.");
            }
        }

        private static (long Day, string Kind, long Amount, string Title)[] CashJournal(LegacyOpeningLeague league, int year)
        {
            var saved = InvokeRegionalCup(ReadRegionalCup(league, "FinanceLedger"), "Capture");
            return ((Array)DialogueField(saved, "entries")).Cast<object>().Select(entry =>
                (Day: (long)DialogueField(entry, "dateTicks"), Kind: DialogueField(entry, "kind").ToString(),
                    Amount: (long)DialogueField(entry, "amount"), Title: (string)DialogueField(entry, "title")))
                .Where(entry => new DateTime(entry.Day).Year == year).OrderBy(entry => entry.Day)
                .ThenBy(entry => entry.Kind).ThenBy(entry => entry.Amount).ThenBy(entry => entry.Title, StringComparer.Ordinal).ToArray();
        }

        private static int[] RosterIds(LegacyOpeningLeague league) => RegionalCupItems(ReadRegionalCup(league, "AllPlayerMembers"))
            .Cast<LegacyOpeningLeague.LeagueMember>().Select(member => member.Id).OrderBy(id => id).ToArray();

        private static (int Team, int Wins, int Draws, int Losses)[] StandingsRows(LegacyOpeningStandings table) =>
            table.Rows.Select(row => (row.TeamId, row.Wins, row.Draws, row.Losses)).ToArray();
    }
}
