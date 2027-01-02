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
        public static void RunSeasons() => LegacyOpeningRegularSeasonValidation.ValidateOriginalManagerImport(true);
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static void ValidateOriginalManagerImport(bool seasonsOnly = false)
        {
            string folder = Environment.GetEnvironmentVariable("ES2027_STORY_COPIES");
            if (!Directory.Exists(folder))
                throw new InvalidOperationException("Set ES2027_STORY_COPIES to a directory of original manager copies.");
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
            var leagueType = typeof(LegacyOpeningLeague);
            var artwork = leagueType.Assembly.GetType("ESportsClub.Club.LegacyImportedArtwork", true)
                .GetMethod("IsPngName", flags);
            bool Image(string name) => (bool)artwork.Invoke(null, new object[] { name });
            Require(Image("队徽-01 (2).PNG") && Image("coach_2.png") &&
                new[] { "../custom.png", @"..\people.png", "C:/face.png", "NUL.png", "com1.PNG",
                    "a:b.png", ".png", "face.png.exe", "trailing .png" }.All(name => !Image(name)),
                "Custom badge or portrait path check failed.");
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
                bool historic = day >= new DateTime(2017, 6, 1);
                if (seasonsOnly && !historic)
                    continue;
                string profile = Path.Combine(Path.GetTempPath(), "ESC-Manager-Import-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(profile);
                try
                {
                    VerifyOriginalManagerSlot(profile, library, title, path, day, source);
                    VerifyOriginalFacilityImport(source, day, historic);
                    if (historic)
                    {
                        VerifyOriginalHistoryGuards(source);
                        Debug.Log("Cross-season table, roster and reload passed.");
                    }
                    // The injected mid-course example needs a real previous day.
                    // On opening day the title, fixture, facilities and reload still run above.
                    else if (day > LegacyOpeningConfig.StartDate)
                    {
                        VerifyOriginalTrainingImport(source, day);
                        VerifyActivePotentialImport(source, day);
                    }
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

        private static void VerifyOriginalFacilityImport(object source, DateTime day, bool historic)
        {
            const BindingFlags factory = BindingFlags.Static | BindingFlags.NonPublic;
            var create = typeof(LegacyOpeningLeague).GetMethod("FromOriginal", factory);
            LegacyOpeningLeague Open(object data) => (LegacyOpeningLeague)create.Invoke(null, new[] { data });
            object Rooms(LegacyOpeningLeague club) => ReadRegionalCup(club, "Construction");
            int Level(object works, string room) => (int)InvokeRegionalCup(works, "GetLevel", room);
            var original = Open(source);
            VerifySavedCourses(source, original, day);
            var natural = Rooms(original);
            var levels = (int[])ReadRegionalCup(source, "rooms");
            var restored = Rooms(Reload(original, day).League);
            bool hasRooms = (bool)ReadRegionalCup(source, "hasFacilities");
            if (hasRooms)
            {
                var ids = new[] { "Home", "TrainingRoom", "BedRoom", "EntertainmentRoom", "Gym", "DiningRoom",
                    "HealthCenter", "Media", "PeripheralProducts" };
                for (int i = 0; i < ids.Length; i++)
                    Require(Level(natural, ids[i]) == levels[i + 1] && Level(restored, ids[i]) == levels[i + 1],
                        "Every native room level must survive the first conversion and reload.");
                int building = (int)ReadRegionalCup(source, "buildingRoom");
                if (building != 0)
                {
                    string room = ids[building - 1];
                    int remaining = (int)ReadRegionalCup(source, "buildingDays");
                    var finish = day.AddDays(remaining);
                    long balance = (long)ReadRegionalCup(source, "funds");
                    var resumed = Reload(original, day).League;
                    var project = Rooms(resumed);
                    Require((DateTime)ReadRegionalCup(ReadRegionalCup(project, "Active"), "CompletionDay") == finish &&
                        resumed.Balance == balance, "The native construction site lost its date or prepaid balance.");
                    InvokeRegionalCup(project, "AdvanceThrough", finish.AddDays(-1));
                    Require(Level(project, room) == levels[building], "The native order finished too soon.");
                    InvokeRegionalCup(project, "AdvanceThrough", finish);
                    var afterFinish = Reload(resumed, finish).League;
                    Require(Level(Rooms(afterFinish), room) == levels[building] + 1 &&
                        ReadRegionalCup(Rooms(afterFinish), "Active") == null && afterFinish.Balance == balance &&
                        RegionalCupItems(InvokeRegionalCup(Rooms(afterFinish), "Capture")).Length == 1,
                        "The original prepaid order must finish exactly once and survive another load.");
                    Debug.Log($"Native order {original.GameType} {room} {remaining} days, completed {finish:yyyy-MM-dd}.");
                }
            }
            Debug.Log($"Manager facilities {original.GameType} {day:yyyy-MM-dd} rooms={hasRooms} " +
                $"active={ReadRegionalCup(natural, "Active") != null}.");
            if (historic || ReadRegionalCup(natural, "Active") != null)
                return;

            // Work only on a separate decoded snapshot. A pending training-room upgrade has
            // already been paid in the old club. Neither the source file nor its balance changes.
            object copy = JsonUtility.FromJson(JsonUtility.ToJson(source), source.GetType());
            void Set(string key, object value) => copy.GetType().GetField(key).SetValue(copy, value);
            Set("hasFacilities", true);
            Set("rooms", new[] { 0, 2, 1, 2, 1, 0, 1, 0, 0, 0 });
            Set("buildingRoom", 2);
            Set("buildingDays", 2);
            var club = Open(copy);
            long funds = club.Balance;
            var works = Rooms(club);
            var due = day.AddDays(2);
            object Pending(object target) => ReadRegionalCup(target, "Active");
            void VerifyActive(object target)
            {
                Require(Level(target, "Home") == 2 && Level(target, "BedRoom") == 2 &&
                    Level(target, "TrainingRoom") == 1 && Level(target, "DiningRoom") == 1 &&
                    (DateTime)ReadRegionalCup(Pending(target), "CompletionDay") == due &&
                    (int)InvokeRegionalCup(target, "ExpectedTrainingRoomLevel", due) == 2 &&
                    !(bool)InvokeRegionalCup(target, "TryOrder", "BedRoom", day),
                    "An imported upgrade must preserve the old levels, due date and exclusive construction site.");
            }
            VerifyActive(works);
            var next = Reload(club, day).League;
            works = Rooms(next);
            InvokeRegionalCup(works, "AdvanceThrough", due.AddDays(-1));
            VerifyActive(works);
            InvokeRegionalCup(works, "AdvanceThrough", due);
            InvokeRegionalCup(works, "AdvanceThrough", due);
            var completed = ReadRegionalCup(works, "LastCompleted");
            Require(funds == original.Balance && next.Balance == funds && Level(works, "TrainingRoom") == 2 &&
                Pending(works) == null && (int)InvokeRegionalCup(works, "LevelOn", "TrainingRoom", due.AddDays(-1)) == 1 &&
                (int)InvokeRegionalCup(works, "LevelOn", "TrainingRoom", due) == 2 &&
                RegionalCupItems(InvokeRegionalCup(works, "Capture")).Length == 1,
                "Completing prepaid work twice must not create another order or debit.");
            if ((bool)ReadRegionalCup(completed, "ReportPending"))
                Require((bool)InvokeRegionalCup(completed, "ConfirmReport") && !(bool)InvokeRegionalCup(completed, "ConfirmReport"),
                    "Only one reply is possible for a completed imported upgrade.");
            var after = Reload(next, due).League;
            works = Rooms(after);
            Require(after.Balance == funds && Level(works, "TrainingRoom") == 2 && Pending(works) == null &&
                !(bool)ReadRegionalCup(works, "HasPendingReport"), "Reload must not repeat the completion letter or debit.");
            Require((bool)InvokeRegionalCup(works, "TryOrder", "BedRoom", due) && after.Balance < funds,
                "A new project can only start once the original one is complete.");
            var paid = Reload(after, due).League;
            Require(paid.Balance == after.Balance && Pending(Rooms(paid)) != null &&
                Level(Rooms(paid), "TrainingRoom") == 2, "Only the newly placed order can be charged on reconstruction.");

            void Reject(object data)
            {
                try { Open(data); }
                catch (TargetInvocationException ex) when (ex.InnerException is InvalidDataException) { return; }
                throw new InvalidOperationException("Unexpectedly accepted a broken original construction state.");
            }
            Set("buildingDays", 8);
            Reject(copy);
            Set("buildingDays", 0);
            Reject(copy);
            Set("buildingRoom", 0);
            ((int[])ReadRegionalCup(copy, "rooms"))[3] = 999;
            Reject(copy);
            Set("hasFacilities", false);
            Require(Level(Rooms(Open(copy)), "Home") == 1, "Older converted slots must retain their existing starting levels.");
            Debug.Log($"Prepaid manager upgrade passed: {original.GameType}, two days, one completion, later paid order and reload.");
        }

        private static void VerifyOriginalHistoryGuards(object source)
        {
            // Change only the decoded copy. An invalid history must never be treated as an empty journal.
            var create = typeof(LegacyOpeningLeague).GetMethod("FromOriginal", BindingFlags.Static | BindingFlags.NonPublic);
            void Refuse(object row, string key, object invalid)
            {
                var field = row.GetType().GetField(key);
                object before = field.GetValue(row);
                try
                {
                    field.SetValue(row, invalid);
                    create.Invoke(null, new[] { source });
                    throw new InvalidOperationException("Unexpectedly resumed an invalid history: " + key);
                }
                catch (TargetInvocationException ex) when (ex.InnerException is InvalidDataException) { }
                finally { field.SetValue(row, before); }
            }
            Refuse(source, "transactions", null);
            Refuse(source, "sponsorScores", null);
            var scores = RegionalCupItems(ReadRegionalCup(source, "sponsorScores")).ToArray();
            if (scores.Length >= 2)
                Refuse(scores[1], "month", ReadRegionalCup(scores[0], "month"));
            var bans = (int[])ReadRegionalCup(source, "bans");
            Refuse(source, "bans", bans.Select((id, i) => i == 0 ? -1 : id).ToArray());
            var division = RegionalCupItems(ReadRegionalCup(source, "divisions")).First();
            var ranking = (int[])ReadRegionalCup(division, "ranking");
            Refuse(division, "ranking", ranking.Select((id, i) => i == 0 ? ranking[1] : id).ToArray());
        }

        private static void VerifyManagerJournal(object source, LegacyOpeningLeague league, DateTime day)
        {
            var ledger = ReadRegionalCup(league, "FinanceLedger");
            var periods = (DateTime[])InvokeRegionalCup(ledger, "SeasonStarts", day);
            var history = RegionalCupItems(ReadRegionalCup(source, "transactions")).ToArray();
            long Amount(object row) => (long)ReadRegionalCup(row, "amount");
            int count = 0;
            long closing = checked(league.InitialFunds - history.Sum(Amount));
            foreach (var start in periods)
            {
                var report = InvokeRegionalCup(ledger, "Report", start, day);
                var entries = RegionalCupItems(ReadRegionalCup(report, "Entries")).ToArray();
                var through = (DateTime)ReadRegionalCup(report, "Through");
                var expected = history.Where(row => (long)ReadRegionalCup(row, "date") >= start.Ticks &&
                    (long)ReadRegionalCup(row, "date") <= through.Ticks).ToArray();
                Require(entries.Length == expected.Length && (long)ReadRegionalCup(report, "Opening") == closing &&
                    entries.OrderBy(Amount).Select(Amount).SequenceEqual(expected.OrderBy(Amount).Select(Amount)) &&
                    (long)ReadRegionalCup(report, "Income") == expected.Where(row => Amount(row) > 0).Sum(Amount) &&
                    (long)ReadRegionalCup(report, "Expense") == -expected.Where(row => Amount(row) < 0).Sum(Amount),
                    "The imported finance journal has changed between seasons.");
                closing = (long)ReadRegionalCup(report, "Closing");
                count += entries.Length;
                if (day == new DateTime(2018, 6, 1) && through == day)
                {
                    var rewards = ReadRegionalCup(league, "CupRewards");
                    var payment = entries.Single(row => Amount(row) == 335000);
                    Require(InvokeRegionalCup(rewards, "RecordedAward", payment) ==
                        RegionalCupItems(InvokeRegionalCup(rewards, "Visible", day)).Single(),
                        "The combined original payment must resolve to the actual cup receipt.");
                }
            }
            Require(count == history.Length && closing == league.Balance,
                "The imported journal must reconcile without paying any line twice.");
        }

        private static void VerifyOriginalResultMail(LegacyOpeningLeague league, DateTime day)
        {
            var club = ReadRegionalCup(league, "LeagueResultMail");
            var rounds = RegionalCupItems(InvokeRegionalCup(club, "Visible", day)).ToArray();
            var season = RegionalCupItems(InvokeRegionalCup(club, "VisibleSeasons", day)).Single();
            var summary = ReadRegionalCup(season, "Data");
            Require(rounds.Length == 6 && rounds.All(row => (bool)ReadRegionalCup(row, "IsRead")) &&
                rounds.Select(row => (int)ReadRegionalCup(row, "RoundIndex")).SequenceEqual(Enumerable.Range(16, 6).Reverse()) &&
                (int)ReadRegionalCup(summary, "season") == 2018000211 && !(bool)ReadRegionalCup(summary, "read") &&
                (int)ReadRegionalCup(summary, "wins") == 22, "Season and round reports changed during conversion.");
            var notices = RegionalCupItems(InvokeRegionalCup(ReadRegionalCup(league, "MatchMail"), "Visible", day)).ToArray();
            Require(notices.Count(row => Convert.ToInt32(ReadRegionalCup(row, "type")) == 800) == 6 &&
                notices.Count(row => Convert.ToInt32(ReadRegionalCup(row, "type")) == 801) == 16 &&
                notices.All(row => !(bool)ReadRegionalCup(row, "Pending") && (bool)ReadRegionalCup(row, "read")),
                "A pre-match report or a result was reopened or lost.");
            var rewards = ReadRegionalCup(league, "CupRewards");
            var payment = RegionalCupItems(InvokeRegionalCup(rewards, "Visible", day)).Single();
            var prior = InvokeRegionalCup(rewards, "PreviousResult", payment);
            var history = RegionalCupItems(InvokeRegionalCup(rewards, "ResultsThrough", day)).ToArray();
            Require(history.Length == 38 && prior != null && (int)ReadRegionalCup(prior, "Rank") == 3 &&
                (long)ReadRegionalCup(prior, "Cash") == 14000 && (bool)ReadRegionalCup(prior, "IsClaimed") &&
                !(bool)InvokeRegionalCup(rewards, "TryClaimOn", prior, day),
                $"Original receipts changed or became claimable. Restored {history.Length} of 38.");
            var sponsor = ReadRegionalCup(league, "CupSponsors");
            Require(Enumerable.Range(0, 4).Select(offset => (int)InvokeRegionalCup(sponsor, "Score", day.AddMonths(offset)))
                .SequenceEqual(new[] { 80, 60, 40, 0 }), "Original sponsor scores did not expire by calendar month.");
            Require((int)ReadRegionalCup(payment, "CupId") == 18 && (int)ReadRegionalCup(payment, "Rank") == 1 &&
                (bool)ReadRegionalCup(payment, "IsClaimed") && (bool)ReadRegionalCup(payment, "IsRead") &&
                (long)ReadRegionalCup(payment, "SponsorCash") == 275000 && (long)ReadRegionalCup(payment, "Cash") == 335000 &&
                !(bool)InvokeRegionalCup(rewards, "TryClaimOn", payment, day),
                "The prize letter must retain both amounts and reject a second claim.");
        }

        private static void VerifyOriginalTreatmentImport(object original, DateTime day,
            Func<string, string[], object[], object> row)
        {
            // Only the in-memory copy receives simulated cases. The import fixtures remain untouched.
            var source = JsonUtility.FromJson(JsonUtility.ToJson(original), original.GetType());
            const BindingFlags factory = BindingFlags.Static | BindingFlags.NonPublic;
            var create = typeof(LegacyOpeningLeague).GetMethod("FromOriginal", factory);
            LegacyOpeningLeague Open() => (LegacyOpeningLeague)create.Invoke(null, new[] { source });
            var decode = source.GetType().GetMethod("ReadTreatment", factory);
            bool Paid(float threshold) => (bool)decode.Invoke(null, new[] {
                row("EMTeamMember", new[] { "beTreated", "recoverValue" }, new object[] { true, threshold }),
                row("EMTrainingManager", new[] { "_recoverLevel" }, new object[] { 1 }),
                row("TrainingData", new[] { "_physiologicalRecoveryIntensity", "_psychologicalRecoveryIntensity" },
                    new object[] { .5f, .5f }) });
            void Reject(Action action)
            {
                try { action(); }
                catch (TargetInvocationException error) when (error.InnerException is InvalidDataException) { return; }
                throw new InvalidOperationException("An invalid original treatment was accepted.");
            }
            void Set(object target, string field, object value) => target.GetType().GetField(field).SetValue(target, value);
            Reject(() => Paid(80));
            var squad = RegionalCupItems(ReadRegionalCup(source, "squad"));
            var lineup = (int[])ReadRegionalCup(source, "lineup");
            var mental = ReadRegionalCup(squad[lineup[0]], "development");
            var physical = ReadRegionalCup(squad[lineup[1]], "development");
            Set(mental, "treated", Paid(100));
            Set(mental, "mental", 99.9f);
            Set(mental, "mentalInjury", 0);
            Set(mental, "physicalInjury", 0);
            Reject(() => Open());
            Set(mental, "mentalInjury", 1);
            Set(mental, "physicalInjury", 1);
            Reject(() => Open());
            Set(mental, "physicalInjury", 0);
            Set(physical, "treated", true);
            Set(physical, "physical", 99.9f);
            Set(physical, "mentalInjury", 0);
            Set(physical, "physicalInjury", 1);
            var unpaid = ReadRegionalCup(squad[lineup[2]], "development");
            Set(unpaid, "mental", 95f);
            Set(unpaid, "mentalInjury", 1);
            Set(unpaid, "physicalInjury", 0);
            Set(unpaid, "treated", false);

            // EMFinance keeps treatment in OtherOut. Its historic amount need not equal a fresh quote.
            var journal = (Array)ReadRegionalCup(source, "transactions");
            var type = journal.GetType().GetElementType();
            var expanded = Array.CreateInstance(type, journal.Length + 2);
            Array.Copy(journal, expanded, journal.Length);
            for (int i = 0; i < 2; i++)
            {
                var receipt = Activator.CreateInstance(type, true);
                Set(receipt, "category", 6);
                Set(receipt, "date", day.Ticks);
                Set(receipt, "amount", -1234L - i);
                Set(receipt, "title", "治疗 " + ReadRegionalCup(squad[lineup[i]], "nickname"));
                expanded.SetValue(receipt, journal.Length + i);
            }
            Set(source, "transactions", expanded);
            Set(source, "funds", (long)ReadRegionalCup(source, "funds") - 2469L);

            int[] MemberIds(LegacyOpeningLeague club) =>
                ((LegacyOpeningLeague.LeagueTeam)ReadRegionalCup(club, "PlayerTeam")).Members.Select(member => member.Id).ToArray();
            var imported = Open();
            var members = MemberIds(imported);
            var loaded = Reload(imported, day).League;
            foreach (var club in new[] { imported, loaded })
            {
                var injuries = ReadRegionalCup(club, "Injuries");
                Require(club.Balance == (long)ReadRegionalCup(source, "funds") &&
                    InvokeRegionalCup(injuries, "QuoteTreatment", members[2], day) != null &&
                    RegionalCupItems(ReadRegionalCup(injuries, "TreatmentHistory")).Length == 0,
                    "Do not post or manufacture a new receipt for original treatment.");
                VerifyManagerJournal(source, club, day);
                for (int i = 0; i < 2; i++)
                {
                    var health = InvokeRegionalCup(injuries, "GetHealth", members[i]);
                    string channel = i == 0 ? "Mental" : "Physical";
                    Require((bool)ReadRegionalCup(health, "Treated") && (int)ReadRegionalCup(health, "InjuryId") == 1 &&
                        ReadRegionalCup(health, "Channel").ToString() == channel && (float)ReadRegionalCup(health, channel) == 99.9f &&
                        (int)ReadRegionalCup(health, "RecoveryDays") == 1 &&
                        InvokeRegionalCup(injuries, "QuoteTreatment", members[i], day) == null,
                        "Keep each paid injury, remaining rest day and payment lock after reading the converted slot.");
                }
            }
            var checkpoint = InvokeRegionalCup(imported, "CaptureCheckpoint", day);
            var players = (Array)ReadRegionalCup(ReadRegionalCup(checkpoint, "injuries"), "players");
            int index = Array.FindIndex(RegionalCupItems(players), item => (int)ReadRegionalCup(item, "memberId") == members[0]);
            var changed = players.GetValue(index);
            Set(changed, "injuryId", 2);
            players.SetValue(changed, index);
            Reject(() => InvokeRegionalCup(checkpoint, "Restore"));

            var cases = ReadRegionalCup(loaded, "Injuries");
            InvokeRegionalCup(cases, "AdvanceTo", day.AddDays(1));
            var after = RegionalCupItems(ReadRegionalCup(InvokeRegionalCup(cases, "Capture"), "players"));
            foreach (int member in members.Take(2))
            {
                var health = InvokeRegionalCup(cases, "GetHealth", member);
                var state = after.Single(item => (int)ReadRegionalCup(item, "memberId") == member);
                Require(!(bool)ReadRegionalCup(health, "Treated") && (int)ReadRegionalCup(health, "InjuryId") == 0 &&
                    (long)ReadRegionalCup(state, "treatedTicks") == 0 && (int)ReadRegionalCup(health, "RecoveryDays") == 0,
                    "Recovery must clear the original case and payment lock.");
            }
            Require(loaded.Balance == imported.Balance && members.SequenceEqual(MemberIds(loaded)),
                "Treatment and recovery must preserve the club balance and lineup.");
        }

        // Use the actual training rows on disk. Stopping and finishing are different
        // continuations of the same unmodified, already paid original plan.
        private static void VerifySavedCourses(object source, LegacyOpeningLeague league, DateTime day)
        {
            var rows = RegionalCupItems(ReadRegionalCup(source, "squad"));
            int first = (int)ReadRegionalCup(league, "firstPlayerMemberId");
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                var state = ReadRegionalCup(row, "development");
                int plan = (int)ReadRegionalCup(state, "course");
                if (plan == 0) continue;
                int id = first + i;
                var started = new DateTime((long)ReadRegionalCup(state, "courseStarted"));
                var finish = started.AddDays((int)ReadRegionalCup(state, "courseDays"));
                var before = ((float[])ReadRegionalCup(state, "courseBefore")).Take(5).ToArray();
                object Active(object training) => InvokeRegionalCup(training, "GetActive", id);
                object Training(LegacyOpeningLeague club) => ReadRegionalCup(club, "Training");
                void Check(LegacyOpeningLeague club)
                {
                    var player = RegionalCupItems(ReadRegionalCup(club, "AllPlayerMembers"))
                        .Cast<LegacyOpeningLeague.LeagueMember>().Single(member => member.Id == id);
                    var entry = Active(Training(club));
                    Require(player.Experience == (float)ReadRegionalCup(row, "experience") &&
                        player.Draft.Endurance == (int)ReadRegionalCup(row, "endurance") &&
                        (int)ReadRegionalCup(entry, "PlanId") == plan &&
                        (DateTime)ReadRegionalCup(entry, "Started") == started &&
                        (DateTime)ReadRegionalCup(entry, "EndsOn") == finish &&
                        RegionalCupItems(ReadRegionalCup(entry, "Before")).Cast<float>().SequenceEqual(before),
                        "A saved course must keep its payment, original baseline and start date.");
                }
                Check(league);
                var stop = Reload(league, day).League;
                Check(stop);
                Require((bool)InvokeRegionalCup(Training(stop), "TryStop", id, day) &&
                    Active(Training(Reload(stop, day).League)) == null, "A stopped original course restarted.");
                var live = Training(Reload(league, day).League);
                InvokeRegionalCup(live, "AdvanceThrough", finish.AddDays(-1));
                Require(Active(live) != null, "The original course ended a day early.");
                InvokeRegionalCup(live, "AdvanceThrough", finish);
                InvokeRegionalCup(live, "AdvanceThrough", finish);
                var report = RegionalCupItems(InvokeRegionalCup(live, "RecentResults", id, finish))
                    .Single(item => (DateTime)ReadRegionalCup(item, "Day") == finish);
                var result = RegionalCupItems(ReadRegionalCup(report, "Completions")).Single();
                Require(Active(live) == null && (int)ReadRegionalCup(result, "PlanId") == plan &&
                    (DateTime)ReadRegionalCup(result, "Started") == started &&
                    RegionalCupItems(ReadRegionalCup(result, "Before")).Cast<float>().SequenceEqual(before),
                    "The native course must finish once using its saved baseline.");
                Debug.Log($"Native training {league.GameType} {plan} stopped or completed {finish:yyyy-MM-dd}.");
            }
        }

        private static void VerifyOriginalTrainingImport(object source, DateTime day)
        {
            // The February copies have no active plan. Supply only the two decoded training rows in memory.
            const BindingFlags factory = BindingFlags.Static | BindingFlags.NonPublic;
            var create = typeof(LegacyOpeningLeague).GetMethod("FromOriginal", factory);
            LegacyOpeningLeague Open() => (LegacyOpeningLeague)create.Invoke(null, new[] { source });
            var baseline = Open();
            var training = ReadRegionalCup(baseline, "Training");
            var plan = RegionalCupItems(InvokeRegionalCup(training, "PlansOn", day))
                .Cast<LegacyOpeningCoachOptions.TrainingPlan>().First(p => p.Days > 1);
            int slot = ((int[])ReadRegionalCup(source, "lineup"))[0];
            var player = RegionalCupItems(ReadRegionalCup(source, "squad")).ElementAt(slot);
            var state = ReadRegionalCup(player, "development");
            var before = ((float[])ReadRegionalCup(player, "abilities")).ToArray();
            before[0] *= .75f;
            var started = day.AddDays(-1);
            var finish = started.AddDays(plan.Days);
            int coach = baseline.Coach is { } job && job.StartDate <= started ? job.Staff.Id : 0;
            var decode = source.GetType().GetMethod("ReadCourse", factory);
            var rowType = decode.GetParameters()[1].ParameterType;
            const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
            var reader = Activator.CreateInstance(rowType.DeclaringType, instance, null, new object[] { null, false }, null);
            object Row(string type, string[] keys, object[] items) => Activator.CreateInstance(rowType, instance, null,
                new[] { reader, type, keys, items }, null);
            VerifyOriginalTreatmentImport(source, day, Row);
            void SetPlan(int id, DateTime date, int days, int teacher, float scale, float[] initial)
            {
                var course = Row("TrainingData+_trainingPlanItem", new[] { "id", "startTime", "days", "coach", "effect" },
                    new object[] { id, date.Ticks, days, teacher, scale });
                var record = Row("TrainingData", new[] { "_trainingPlan", "_trainPlanData" },
                    new object[] { course, initial.Cast<object>().ToArray() });
                decode.Invoke(null, new[] { state, record });
            }
            void Refuse(DateTime date, int days, int teacher, float scale, float[] initial)
            {
                try
                {
                    SetPlan(plan.Id, date, days, teacher, scale, initial);
                    Open();
                    throw new InvalidOperationException("An invalid original course was accepted.");
                }
                catch (TargetInvocationException ex) when (ex.InnerException is InvalidDataException) { }
            }
            int member = ((LegacyOpeningLeague.LeagueTeam)ReadRegionalCup(baseline, "PlayerTeam")).Members[0].Id;
            void Verify(LegacyOpeningLeague league, int teacher, float multiplier)
            {
                var trainee = ((LegacyOpeningLeague.LeagueTeam)ReadRegionalCup(league, "PlayerTeam")).Members[0];
                var active = InvokeRegionalCup(ReadRegionalCup(league, "Training"), "GetActive", member);
                Require(trainee.Id == member && trainee.Experience == (float)ReadRegionalCup(player, "experience") &&
                    trainee.Draft.Endurance == (int)ReadRegionalCup(player, "endurance") &&
                    trainee.Draft.Abilities.SequenceEqual(((float[])ReadRegionalCup(player, "abilities")).Take(5)) &&
                    (int)ReadRegionalCup(active, "PlanId") == plan.Id && (int)ReadRegionalCup(active, "CoachId") == teacher &&
                    (DateTime)ReadRegionalCup(active, "Started") == started && (DateTime)ReadRegionalCup(active, "EndsOn") == finish &&
                    (float)ReadRegionalCup(active, "EventMultiplier") == multiplier &&
                    RegionalCupItems(ReadRegionalCup(active, "Before")).Cast<float>().SequenceEqual(before.Take(5)),
                    "Course must resume for the original player, without repeat charges or retrospective training.");
            }
            try
            {
                Refuse(day.AddDays(1), plan.Days, 0, 1f, before);
                Refuse(day.AddDays(-plan.Days), plan.Days, 0, 1f, before);
                Refuse(started, plan.Days + 1, 0, 1f, before);
                Refuse(started, plan.Days, int.MaxValue, 1f, before);
                Refuse(started, plan.Days, 0, 1f, before.Take(4).ToArray());
                Refuse(started, plan.Days, 0, float.NaN, before);
                SetPlan(plan.Id, started, plan.Days, 0, 0f, before);
                var stopped = Open();
                Verify(stopped, 0, 1f);
                Require((bool)InvokeRegionalCup(ReadRegionalCup(stopped, "Training"), "TryStop", member, day) &&
                    InvokeRegionalCup(ReadRegionalCup(Reload(stopped, day).League, "Training"), "GetActive", member) == null,
                    "Stopping a converted plan must survive reloading its slot.");
                SetPlan(plan.Id, started, plan.Days, coach, 1.5f, before);
                var converted = Open();
                Verify(converted, coach, 1.5f);
                var loaded = Reload(converted, day).League;
                Verify(loaded, coach, 1.5f);
                var live = ReadRegionalCup(loaded, "Training");
                InvokeRegionalCup(live, "AdvanceThrough", finish.AddDays(-1));
                Require(InvokeRegionalCup(live, "GetActive", member) != null, "The plan ended too early.");
                InvokeRegionalCup(live, "AdvanceThrough", finish);
                InvokeRegionalCup(live, "AdvanceThrough", finish);
                var report = RegionalCupItems(InvokeRegionalCup(live, "RecentResults", member, finish)).Single();
                var result = RegionalCupItems(ReadRegionalCup(report, "Completions")).Single();
                Require(InvokeRegionalCup(live, "GetActive", member) == null &&
                    (DateTime)ReadRegionalCup(report, "Day") == finish && (int)ReadRegionalCup(result, "PlanId") == plan.Id &&
                    (DateTime)ReadRegionalCup(result, "Started") == started &&
                    RegionalCupItems(ReadRegionalCup(result, "Before")).Cast<float>().SequenceEqual(before.Take(5)),
                    "Finish exactly once and compare with the pre-import course baseline.");
                Debug.Log($"Original active plan verified for {loaded.GameType}, days {plan.Days}, guided {coach != 0}.");
            }
            finally
            {
                SetPlan(0, started, plan.Days, coach, 1.5f, before);
            }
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
            object ActiveTerms(object person) => RegionalCupItems(ReadRegionalCup(person, "contracts"))
                .Where(item => (long)ReadRegionalCup(item, "start") <= day.Ticks)
                .OrderByDescending(item => (long)ReadRegionalCup(item, "start")).First();
            void Compare(LegacyOpeningLeague current)
            {
                VerifyManagerJournal(source, current, day);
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
                        (bool)ReadRegionalCup(health, "Treated") == (bool)ReadRegionalCup(state, "treated") &&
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
                    Require(string.IsNullOrEmpty(player.Draft.PlayerIdentity.CustomFigure)
                        ? LegacyRosterPortraits.ResolveFace(player.Draft.PlayerIdentity.Figure).Head != null
                        : LegacyRosterPortraits.ResolvePlayer(player.Draft.PlayerIdentity.CustomFigure) != null,
                        "No player portrait or generated fallback.");
                    var contract = ActiveTerms(row);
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
                    var terms = ActiveTerms(employee);
                    Require(job != null && job.Value.Staff.Id == (int)ReadRegionalCup(employee, "id") &&
                        LegacyRosterPortraits.ResolveStaff(job.Value.Staff.Portrait) != null &&
                        job.Value.MonthlySalary == (long)ReadRegionalCup(terms, "salary") &&
                        job.Value.StartDate.Ticks == (long)ReadRegionalCup(terms, "start") &&
                        job.Value.Penalty == (long)ReadRegionalCup(terms, "penalty") &&
                        job.Value.Staff.Skills.SequenceEqual((int[])ReadRegionalCup(employee, "skills")) &&
                        job.Value.Staff.Functions.SequenceEqual((int[])ReadRegionalCup(employee, "functions")) &&
                        job.Value.Staff.Abilities.SequenceEqual((float[])ReadRegionalCup(employee, "abilities")),
                        "An original staff member lost their contract, abilities or assignments.");
                }
                Require(current.Secretary.Name == (string)ReadRegionalCup(source, "secretaryName") &&
                    (string)ReadRegionalCup(ReadRegionalCup(current, "OriginalManager"), "secretaryPortrait") ==
                        (string)ReadRegionalCup(source, "secretaryPortrait") &&
                    LegacyRosterPortraits.ResolveStaff(current.Secretary.Portrait) != null,
                    "Original secretary identity changed.");
                if (day == new DateTime(2018, 6, 1))
                {
                    VerifyOriginalResultMail(current, day);
                    foreach (var (cutoff, season, rank, points) in new[]
                    {
                        (new DateTime(2017, 5, 31), 2017000211, 12, 21),
                        (new DateTime(2017, 11, 30), 2017001221, 1, 66),
                        (day, 2018000211, 1, 66)
                    })
                    {
                        var table = current.GetStandings(cutoff);
                        var player = table.Rows.Single(row => row.IsPlayer);
                        Require(table.SeasonId == season && table.SettledMatches == 132 && table.SettledAiMatches == 110 &&
                            player.Rank == rank && player.Points == points, "Standings changed for " + season);
                    }
                }
                var registered = RegionalCupItems(InvokeRegionalCup(current, "CalendarCupEntries", day.Year))
                    .Select(cup => (int)ReadRegionalCup(cup, "Id")).OrderBy(id => id);
                Require(registered.SequenceEqual(RegionalCupItems(ReadRegionalCup(source, "cups"))
                    .Select(cup => (int)ReadRegionalCup(cup, "id")).Where(id => id != 37).OrderBy(id => id)),
                    "A registered cup disappeared on reload.");
                foreach (var invitation in RegionalCupItems(ReadRegionalCup(source, "cups")))
                {
                    int id = (int)ReadRegionalCup(invitation, "id");
                    if (id == 37)
                    {
                        var world = current.GetWorldCupStatus(id, day);
                        Require(world.Entry == LegacyOpeningLeague.WorldCupEntry.PlayerQualified &&
                            world.Groups.SelectMany(group => group).Select(team => team.ClubId == int.MaxValue ? 0 : team.ClubId)
                                .SequenceEqual((int[])ReadRegionalCup(invitation, "clubs")) &&
                            world.Groups.Select(group => group.Count)
                                .SequenceEqual((int[])ReadRegionalCup(invitation, "groupSizes")),
                            "Mid-season world groups changed during conversion.");
                        continue;
                    }
                    var edition = InvokeRegionalCup(current, "GetOpeningCupEdition", id, day.Year);
                    Require((bool)ReadRegionalCup(edition, "Completed") == (bool)ReadRegionalCup(invitation, "finished"),
                        "A completed cup reopened.");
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
            var next = date;
            if (day >= new DateTime(2017, 6, 1))
            {
                var registrations = ReadRegionalCup(loaded, "CupRegistration");
                var monthly = RegionalCupItems(InvokeRegionalCup(registrations, "Visible", day)).ToArray();
                if (day == new DateTime(2018, 6, 1))
                    Require(monthly.Any(letter => !(bool)ReadRegionalCup(letter, "IsConfirmed")),
                        "A pending world invitation disappeared.");
                foreach (var letter in monthly)
                {
                    if ((bool)ReadRegionalCup(letter, "IsConfirmed"))
                        continue;
                    if (day == new DateTime(2018, 6, 1))
                        Require(!RegionalCupItems(ReadRegionalCup(letter, "Options")).Any() &&
                            RegionalCupItems(ReadRegionalCup(letter, "Invitations")).Any(item =>
                                (int)ReadRegionalCup(item, "Id") == 37 && (bool)ReadRegionalCup(item, "Entered")) &&
                            !(bool)InvokeRegionalCup(registrations, "Toggle", letter, 37, day),
                            "A mandatory world event must stay entered when the player opens the invitation.");
                    Require((string)InvokeRegionalCup(registrations, "Confirm", letter, day) == "",
                        "A qualified club must be able to acknowledge the original letter.");
                }
                while (loaded.GetDuePlayerFixture(next, _ => false) == null)
                {
                    Require(next < date.AddDays(30), "No new match scheduled after the imported season.");
                    next = next.AddDays(1);
                    InvokeRegionalCup(loaded, "AdvanceManagementDay", next);
                }
                if (day == new DateTime(2018, 6, 1))
                    Require(loaded.GetDuePlayerFixture(next, _ => false).IsWorldCup &&
                        loaded.CupPoints == (int)ReadRegionalCup(source, "cupPoints") &&
                        loaded.Balance == funds, "First world fixture or the imported prize balances changed.");
            }
            else
            {
                next = Enumerable.Range(0, 30).Select(offset => date.AddDays(offset))
                    .First(test => loaded.GetDuePlayerFixture(test, _ => false) != null);
                loaded.AdvanceAiMatchesThrough(next);
            }
            int played = 0;
            if (loaded.GameType == LegacyOpeningConfig.Game.FPS)
            {
                var match = PlayFpsMailFixture(loaded, next, 20272, archiveStatistics: true, managerInput: true);
                Require(match.Replay.Input.FirstForceBuyTendency == ((int[])ReadRegionalCup(source, "instructions"))[1],
                    "The original force-buy preference must drive the first resumed match.");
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
            if (after.GameType == LegacyOpeningConfig.Game.FPS)
            {
                var fixture = RegionalCupItems(InvokeRegionalCup(after, "GetScheduledPlayerFixtures", next))
                    .Cast<LegacyOpeningLeague.PlayerFixture>().Single(item => item.Date.Date == next.Date);
                var input = after.GetFpsMatchResult(fixture).Replay.Input;
                Require(input.FirstForceBuyTendency == ((int[])ReadRegionalCup(source, "instructions"))[1] &&
                    input.SecondForceBuyTendency == (int)InvokeRegionalCup(after, "FpsForceBuyTendency", fixture.Team2Id),
                    "Reloading either changed the original purchase policy or applied it to the other team.");
            }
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
