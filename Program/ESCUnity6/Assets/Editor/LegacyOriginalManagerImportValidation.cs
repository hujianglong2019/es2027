using System;
using System.IO;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEngine;

namespace ESportsClub.Editor
{
    public static class LegacyOriginalManagerImportValidation
    {
        public static void Run() => LegacyOpeningRegularSeasonValidation.ValidateOriginalManagerImport();
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static void ValidateOriginalManagerImport()
        {
            string folder = Environment.GetEnvironmentVariable("ES2027_STORY_COPIES");
            if (!Directory.Exists(folder))
                throw new InvalidOperationException("Set ES2027_STORY_COPIES to a directory of original manager copies.");
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
            var leagueType = typeof(LegacyOpeningLeague);
            var read = leagueType.Assembly.GetType("ESportsClub.Club.LegacyOriginalManager", true).GetMethod("Read", flags);
            var title = leagueType.Assembly.GetType("ESportsClub.Club.LegacyOpeningTitleSaves", true)
                .GetMethod("ReadOriginalSlot", flags);
            var library = leagueType.Assembly.GetType("ESportsClub.Club.LegacyOpeningCareerLibrary", true);
            int total = 0, converted = 0;
            foreach (string path in Directory.EnumerateFiles(folder, "*.sav").OrderBy(name => name))
            {
                total++;
                var source = read.Invoke(null, new object[] { path });
                var day = new DateTime((long)ReadRegionalCup(source, "day"));
                if (day >= new DateTime(2017, 6, 1))
                    continue;
                string profile = Path.Combine(Path.GetTempPath(), "ESC-Manager-Import-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(profile);
                try
                {
                    VerifyOriginalManagerSlot(profile, library, title, path, day, source);
                    VerifyActivePotentialImport(source, day);
                    converted++;
                }
                finally
                {
                    Directory.Delete(profile, true);
                }
            }
            Require(converted > 0, "No supported manager fixture.");
            Debug.Log($"Original manager import passed: {converted} resumed from {total} copies.");
        }

        private static void VerifyActivePotentialImport(object source, DateTime day)
        {
            // Historical samples have no active challenge. Change the decoded in-memory copy only.
            var player = RegionalCupItems(ReadRegionalCup(source, "squad")).First();
            var development = ReadRegionalCup(player, "development");
            void Set(object row, string key, object value) => row.GetType().GetField(key).SetValue(row, value);
            Set(player, "targets", new[] { (int)ReadRegionalCup(player, "potential") + 25 });
            Set(player, "potentialClaims", new[] { 210006 });
            Set(development, "potentialState", 2);
            Set(development, "potentialCount", 7);
            Set(development, "potentialHasProgress", true);
            Set(development, "potentialStarted", day.Ticks);
            var create = typeof(LegacyOpeningLeague).GetMethod("FromOriginal", BindingFlags.Static | BindingFlags.NonPublic);
            var imported = (LegacyOpeningLeague)create.Invoke(null, new[] { source });
            void Verify(LegacyOpeningLeague state)
            {
                var first = ((LegacyOpeningLeague.LeagueTeam)ReadRegionalCup(state, "PlayerTeam")).Members[0];
                var entry = InvokeRegionalCup(ReadRegionalCup(state, "Training"), "PotentialFor", first.Id);
                Require(ReadRegionalCup(entry, "stage").ToString() == "Active" &&
                    (int)ReadRegionalCup(entry, "count") == 7 && (int)ReadRegionalCup(entry, "goal") == 210006 &&
                    (bool)ReadRegionalCup(entry, "hasGame") && (long)ReadRegionalCup(entry, "startTicks") == day.Ticks,
                    "Converted in-progress challenge must retain the goal, start and seven wins.");
            }
            Verify(imported);
            Verify(Reload(imported, day).League);
        }

        private static void VerifyOriginalManagerSlot(string profile, Type library, MethodInfo title, string path,
            DateTime day, object source)
        {
            string folder = Directory.CreateDirectory(Path.Combine(profile, "OriginalCopies")).FullName;
            string copy = Path.Combine(folder, "copy.sav");
            File.Copy(path, copy);
            string file = null;
            var career = Activator.CreateInstance(library, BindingFlags.NonPublic | BindingFlags.Instance,
                null, new object[] { profile }, null);
            Action<string, string> load = (location, identity) =>
                file = (string)InvokeRegionalCup(career, "ImportManager", location, identity);
            var entry = title.Invoke(null, new object[] { copy, null, load });
            var open = (UnityEngine.Events.UnityAction)ReadRegionalCup(entry, "Open");
            Require((bool)ReadRegionalCup(entry, "ManagerCopy") && open != null &&
                ReadRegionalCup(entry, "Delete") == null, "The title must offer a separate manager slot.");
            open();
            var store = InvokeRegionalCup(career, "Open", file);
            var data = InvokeRegionalCup(store, "Load");
            var (league, importedDay) = ((LegacyOpeningLeague, DateTime))InvokeRegionalCup(data, "Restore");
            Require(importedDay == day, "The date in the new manager slot changed.");
            long funds = (long)ReadRegionalCup(source, "funds");
            int fans = (int)ReadRegionalCup(source, "followers");
            var squad = RegionalCupItems(ReadRegionalCup(source, "squad")).ToArray();
            void Compare(LegacyOpeningLeague current)
            {
                var players = ((LegacyOpeningLeague.LeagueTeam)ReadRegionalCup(current, "PlayerTeam")).Members;
                Require(players.Count == 5 && players.Sum(member => member.Draft.Fans) == fans &&
                    current.Balance == funds && current.InitialFunds == funds &&
                    current.CupPoints == (int)ReadRegionalCup(source, "cupPoints") &&
                    current.StartingLeagueId == (int)ReadRegionalCup(source, "competition"),
                    "Original team, money or registration changed during conversion.");
                var training = ReadRegionalCup(current, "Training");
                var injuries = ReadRegionalCup(current, "Injuries");
                var relations = ReadRegionalCup(current, "TeamRelations");
                Require((long)ReadRegionalCup(InvokeRegionalCup(training, "Capture", day), "throughTicks") == day.Ticks &&
                    (long)ReadRegionalCup(InvokeRegionalCup(injuries, "Capture"), "openDayTicks") == day.Ticks &&
                    (long)ReadRegionalCup(InvokeRegionalCup(relations, "Capture"), "throughTicks") == day.Ticks,
                    "Do not repeat training, recovery or morale changes for days before the import.");
                var lineup = (int[])ReadRegionalCup(source, "lineup");
                for (int i = 0; i < players.Count; i++)
                {
                    var player = players[i];
                    var row = squad[lineup[i]];
                    var state = ReadRegionalCup(row, "development");
                    var health = InvokeRegionalCup(injuries, "GetHealth", player.Id);
                    Require((float)ReadRegionalCup(health, "Mental") == (float)ReadRegionalCup(state, "mental") &&
                        (float)ReadRegionalCup(health, "Physical") == (float)ReadRegionalCup(state, "physical") &&
                        (float)InvokeRegionalCup(relations, "GetBaseMorale", player.Id) == (float)ReadRegionalCup(state, "morale"),
                        "Original physical condition, mental condition or base morale changed.");
                    int period = 0;
                    foreach (string label in new[] { "week", "month", "year" })
                    {
                        var dataPoint = InvokeRegionalCup(training, "BenchmarkFor", player, period++);
                        Require(((float[])ReadRegionalCup(dataPoint, "values")).SequenceEqual((float[])ReadRegionalCup(state, label)),
                            "Lost the original training comparison for " + label);
                    }
                    var stored = RegionalCupItems(ReadRegionalCup(ReadRegionalCup(current, "OriginalManager"), "squad"))
                        .ElementAt(lineup[i]);
                    var snapshot = ReadRegionalCup(stored, "development");
                    var amounts = RegionalCupItems(ReadRegionalCup(snapshot, "understanding"))
                        .ToDictionary(value => (int)ReadRegionalCup(value, "target"), value => (int)ReadRegionalCup(value, "amount"));
                    foreach (var value in RegionalCupItems(ReadRegionalCup(state, "understanding")))
                    {
                        int target = (int)ReadRegionalCup(value, "target"), amount = (int)ReadRegionalCup(value, "amount");
                        bool active = target < 0 || (bool)InvokeRegionalCup(ReadRegionalCup(current, "DevelopmentRules"),
                            "ContainsChampion", target);
                        Require(amounts[target] == amount && (int)InvokeRegionalCup(ReadRegionalCup(current, "Communication"),
                            "HeroUnderstanding", player.Id, target) == (active ? amount : 0),
                            "A hero or position understanding amount changed.");
                    }
                    var contract = RegionalCupItems(ReadRegionalCup(row, "contracts")).Last();
                    Require(player.Draft.Abilities.SequenceEqual(((float[])ReadRegionalCup(row, "abilities")).Take(5)) &&
                        player.Draft.Endurance == (int)ReadRegionalCup(row, "endurance") &&
                        player.Draft.PlayerIdentity.Nickname == (string)ReadRegionalCup(row, "nickname") &&
                        player.Draft.PlayerIdentity.BirthDate.Ticks == (long)ReadRegionalCup(row, "birth") &&
                        player.Contract.MonthlySalary == (long)ReadRegionalCup(contract, "salary") &&
                        player.Contract.StartDate.Ticks == (long)ReadRegionalCup(contract, "start") &&
                        player.Contract.DayCount == (int)ReadRegionalCup(contract, "days"),
                        "Manager values, salary or effective dates changed.");
                }
                foreach (var employee in RegionalCupItems(ReadRegionalCup(source, "employees")))
                {
                    var job = (int)ReadRegionalCup(employee, "type") == 1 ? current.Coach : current.Observer;
                    var terms = RegionalCupItems(ReadRegionalCup(employee, "contracts")).Last();
                    Require(job != null && job.Value.Staff.Id == (int)ReadRegionalCup(employee, "id") &&
                        job.Value.MonthlySalary == (long)ReadRegionalCup(terms, "salary") &&
                        job.Value.StartDate.Ticks == (long)ReadRegionalCup(terms, "start") &&
                        job.Value.Penalty == (long)ReadRegionalCup(terms, "penalty") &&
                        job.Value.Staff.Skills.SequenceEqual((int[])ReadRegionalCup(employee, "skills")) &&
                        job.Value.Staff.Functions.SequenceEqual((int[])ReadRegionalCup(employee, "functions")) &&
                        job.Value.Staff.Abilities.SequenceEqual((float[])ReadRegionalCup(employee, "abilities")),
                        "An original staff member lost their contract, abilities or assignments.");
                }
                Require(current.Secretary.Name == (string)ReadRegionalCup(source, "secretaryName") &&
                    current.Secretary.Portrait == (string)ReadRegionalCup(source, "secretaryPortrait"),
                    "Original secretary identity changed.");
                var registered = RegionalCupItems(InvokeRegionalCup(current, "CalendarCupEntries", day.Year))
                    .Select(cup => (int)ReadRegionalCup(cup, "Id")).OrderBy(id => id);
                Require(registered.SequenceEqual(RegionalCupItems(ReadRegionalCup(source, "cups"))
                    .Select(cup => (int)ReadRegionalCup(cup, "id")).OrderBy(id => id)),
                    "A registered cup disappeared on reload.");
                foreach (var invitation in RegionalCupItems(ReadRegionalCup(source, "cups")))
                {
                    var edition = InvokeRegionalCup(current, "GetOpeningCup", (int)ReadRegionalCup(invitation, "id"));
                    var draw = RegionalCupItems(ReadRegionalCup(edition, "Draw"))
                        .Select(entry => ((LegacyOpeningLeague.LeagueTeam Team, int Group))entry).ToArray();
                    int playerId = ((LegacyOpeningLeague.LeagueTeam)ReadRegionalCup(current, "PlayerTeam")).Id;
                    Require(draw.Select(row => row.Team.Id == playerId ? 0 : row.Team.ClubId)
                            .SequenceEqual((int[])ReadRegionalCup(invitation, "clubs")) &&
                        draw.GroupBy(row => row.Group).Select(group => group.Count())
                            .SequenceEqual((int[])ReadRegionalCup(invitation, "groupSizes")),
                        "The original draw and group ordering must survive the first and subsequent loads.");
                }
                var news = RegionalCupItems(InvokeRegionalCup(current, "VisibleCupNotices", day)).ToArray();
                var originalNews = RegionalCupItems(ReadRegionalCup(source, "mail"))
                    .Where(row => (int)ReadRegionalCup(row, "type") is 1000 or 1001 or 1003).ToArray();
                Require(news.Length == originalNews.Length && originalNews.All(row => news.Any(item =>
                    Convert.ToInt32(ReadRegionalCup(item, "type")) == (int)ReadRegionalCup(row, "type") &&
                    (int)ReadRegionalCup(item, "cupId") == (int)ReadRegionalCup(row, "cup") &&
                    (bool)ReadRegionalCup(item, "read") == (bool)ReadRegionalCup(row, "read") &&
                    (bool)ReadRegionalCup(item, "Pending") == ((bool)ReadRegionalCup(row, "required") &&
                        !(bool)ReadRegionalCup(row, "answered")))), "Original cup mail lost its read or reply state.");
                foreach (var friendly in RegionalCupItems(ReadRegionalCup(source, "friendlies")))
                {
                    var date = new DateTime((long)ReadRegionalCup(friendly, "date"));
                    var active = (LegacyOpeningLeague.PlayerFixture)InvokeRegionalCup(current, "GetScheduledPlayerFixture", date);
                    int[] scores = (int[])ReadRegionalCup(friendly, "score");
                    Require(active.IsFriendly && current.GetDuePlayerFixture(date, _ => false) == null &&
                        (current.GameType == LegacyOpeningConfig.Game.FPS
                            ? current.GetFpsMatchResult(active)?.PlayerRounds == ((int[])ReadRegionalCup(friendly, "rounds"))[0]
                            : current.GetMobaResult(active)?.WinnerSide == scores[1]),
                        "A historical friendly lost its result.");
                }
                foreach (var game in RegionalCupItems(ReadRegionalCup(source, "history")))
                {
                    int winner = ((int[])ReadRegionalCup(game, "score"))[1];
                    var fixture = current.RegularFixtures[(int)ReadRegionalCup(game, "number")];
                    if ((int)ReadRegionalCup(game, "first") == (int)ReadRegionalCup(source, "seasonSlot"))
                    {
                        var active = (LegacyOpeningLeague.PlayerFixture)InvokeRegionalCup(current,
                            "GetScheduledPlayerFixture", fixture.Date);
                        Require(current.GetMobaResult(active)?.WinnerSide == winner &&
                            current.GetDuePlayerFixture(fixture.Date, _ => false) == null,
                            "A completed original match must retain its winner and cannot be played twice.");
                    }
                    else
                        Require(current.GetAiResult(fixture)?.WinnerSide == winner, "An imported AI score changed.");
                }
            }
            Compare(league);
            var (loaded, date) = Reload(league, day);
            Require(date == day, "The original manager date changed.");
            Compare(loaded);
            var next = Enumerable.Range(0, 30).Select(offset => date.AddDays(offset))
                .First(test => loaded.GetDuePlayerFixture(test, _ => false) != null);
            loaded.AdvanceAiMatchesThrough(next);
            int played = 0;
            if (loaded.GameType == LegacyOpeningConfig.Game.FPS)
            {
                PlayFpsMailFixture(loaded, next, 20272, archiveStatistics: true);
                played++;
            }
            else
            {
                var random = new System.Random(1729);
                while (loaded.GetDuePlayerFixture(next, _ => false) is { } fixture)
                {
                    Require(++played <= 16, "Cup progression repeated a completed game.");
                    var draft = loaded.CreateDueMobaDraft(next, _ => false);
                    draft.PassRemainingTurns();
                    while (!draft.IsComplete)
                        draft.AdvanceAutomatic(random);
                    var input = draft.CreateMatchInput(1729 + played);
                    var result = LegacyOpeningCupValidation.NativeGame(input);
                    bool Settle() => loaded.TryRecordMobaResult(input, result.Clock, result.Player, result.Opponent, result.Statistics);
                    Require(Settle() && !Settle(), "Each native match after transfer must settle once.");
                    if (loaded.GetMobaResult(fixture) != null)
                        Require(loaded.GetDuePlayerFixture(next, _ => false) != fixture, "A completed series reopened.");
                }
            }
            Require(played > 0 && loaded.GetDuePlayerFixture(next, _ => false) == null, "Match day was not completed.");
            var checkpoint = InvokeRegionalCup(loaded, "CaptureCheckpoint", next);
            InvokeRegionalCup(store, "Write", checkpoint);
            string name = file;
            byte[] before = File.ReadAllBytes(Path.Combine(profile, name));
            open();
            Require(name == file && File.ReadAllBytes(Path.Combine(profile, name)).SequenceEqual(before) &&
                Directory.GetFiles(profile, "legacy-opening.*.json").Length == 1 &&
                File.ReadAllBytes(copy).SequenceEqual(File.ReadAllBytes(path)), "Re-import overwrote a file.");
            var reopened = InvokeRegionalCup(InvokeRegionalCup(career, "Open", file), "Load");
            var (after, afterDate) = ((LegacyOpeningLeague, DateTime))InvokeRegionalCup(reopened, "Restore");
            Require(afterDate == next && after.GetDuePlayerFixture(next, _ => false) == null &&
                after.Balance == loaded.Balance, "Re-import must preserve the new match and balance.");
            File.WriteAllBytes(copy, new byte[] { 1, 2, 3 });
            bool refused = false;
            try { open(); }
            catch (TargetInvocationException error) when (error.InnerException is InvalidDataException) { refused = true; }
            Require(refused && File.ReadAllBytes(Path.Combine(profile, name)).SequenceEqual(before),
                "A changed copy must not replace the converted slot.");
            Debug.Log($"Original manager {loaded.GameType} {day:yyyy-MM-dd} resumed. {played} games on {next:yyyy-MM-dd} saved and reloaded.");
        }
    }
}
