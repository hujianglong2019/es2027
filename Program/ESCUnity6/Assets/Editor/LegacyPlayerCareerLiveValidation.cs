using System;
using System.IO;
using System.Linq;
using System.Reflection;
using ESportsClub.Simulation;
using UnityEngine;

namespace ESportsClub.Editor
{
    // The input saves may contain earlier story fixtures. Outcomes for the match under test
    // always come from the native simulation and never from WriteWinReceipt.
    public static class LegacyPlayerCareerLiveValidation
    {
        private const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        private static string directory;
        private static readonly string[] Teams = { "CrazyPink", "KingBilil", "ACGame", "IBOX", "LG" };
        private static readonly int[] ReleaseBans = { 8, 12, 9 };
        // Fixed draws for newly seeded role-attribute battles. Check the prior draws on
        // their actual December saves in RunPreparedRoute, without starting a new draft.
        private static readonly (string Team, int Trial, int Seed, int Tick, int Target, int DaysOff) ReleaseApril =
            ("CrazyPink", 2, 1720500717, 510, 0, 0);

        internal static void Capture(string key, string path)
        {
            if (directory == null)
                return;
            var folder = Directory.CreateDirectory(Path.Combine(directory, key));
            File.Copy(path, Path.Combine(folder.FullName, Path.GetFileName(path)));
        }

        public static void CaptureInputs()
        {
            directory = Path.GetFullPath(Path.Combine("Builds", "CareerInputs-" + Guid.NewGuid().ToString("N")));
            try
            {
                Debug.Log("Career validation inputs: " + directory);
                LegacyPlayerCareerAprilValidation.Run();
                LegacyPlayerCareerMayKnockoutValidation.Run();
                LegacyPlayerCareerMayAcGameValidation.Run();
                LegacyPlayerCareerJuneValidation.Run();
            }
            finally { directory = null; }
        }

        // Continue from a witnessed April victory. Every warm-up is a real, once-per-day
        // friendly. Optional allocation uses only points available at the level-up dialog.
        public static void RunTraining()
        {
            string source = Environment.GetEnvironmentVariable("ES2027_CAREER_INPUTS");
            string team = Environment.GetEnvironmentVariable("ES2027_LIVE_TEAM");
            int.TryParse(Environment.GetEnvironmentVariable("ES2027_TRAIN_TEAM"), out int preferred);
            Train(source, team, Environment.GetEnvironmentVariable("ES2027_TRAIN_INVEST") == "1", preferred,
                Environment.GetEnvironmentVariable("ES2027_TRAIN_RESEARCH") == "1",
                Environment.GetEnvironmentVariable("ES2027_TRAIN_REST") == "1",
                int.TryParse(Environment.GetEnvironmentVariable("ES2027_TRAIN_DAYS_OFF"), out int days) ? days : 0,
                int.TryParse(Environment.GetEnvironmentVariable("ES2027_TRAIN_LADDER"), out int target) ? target : 0);
        }

        private static string Train(string source, string team, bool invest, int preferred = 0, bool research = false,
            bool rest = false, int daysOff = 0, int ladderTarget = 0)
        {
            team = string.IsNullOrEmpty(team) ? "KingBilil" : team;
            int index = Array.IndexOf(Teams, team);
            if (index < 0 && team != "FFG")
                throw new ArgumentException("Unknown career match.");
            string input = index < 0 ? source : Directory.GetFiles(Path.Combine(source, index == 0 ? "FFG" : Teams[index - 1]), "*.json").Single();
            bool fromResult = File.Exists(input + ".prepared") && File.Exists(input + ".receipt");
            if (index >= 0 && index != 1 && !fromResult)
                throw new InvalidOperationException("Pass the preceding Live win directory, including its prepared and receipt snapshots.");
            var output = Directory.CreateDirectory(Path.Combine("Builds", "Training-" + Guid.NewGuid().ToString("N")));
            string path = Path.Combine(output.CreateSubdirectory(team).FullName, Path.GetFileName(input));
            Debug.Log("Training inputs: " + output.FullName);
            File.Copy(input, path);
            var random = UnityEngine.Random.state;
            try
            {
                UnityEngine.Random.InitState(1);
                if (index == 1 && !fromResult)
                    typeof(LegacyPlayerCareerAprilValidation).GetMethod("VerifyLiveVictory", Static)
                        .Invoke(null, new[] { Load(path), path });
                var matchDay = new DateTime(2017, 4, 29).AddDays(14 * index);
                for (var date = matchDay.AddDays(index < 0 ? -5 : -13); date < matchDay; date = date.AddDays(1))
                {
                    object career = Load(path);
                    if (date == new DateTime(2017, 5, 9))
                    {
                        AdvanceTo(ref career, date, "may:exam:10");
                        typeof(LegacyPlayerCareerMayValidation).GetMethod("AnswerExam", Static)
                            .Invoke(null, new object[] { path, career, new[] { 1, 0, 0, 1, 1 } });
                        career = Load(path);
                    }
                    AdvanceTo(ref career, date, "evening3:free");
                    if (date >= matchDay.AddDays(-daysOff))
                    {
                        Invoke(career, "TryAdvanceEveningCalendar");
                        continue;
                    }
                    if (research && date == matchDay.AddDays(-13) && Technique28(career) == null)
                    {
                        Invoke(career, "TryStartResearch", 28, 0, 1, 302, 40409011);
                        career = Load(path);
                        Invoke(career, "TryConfirmResearch");
                        career = Load(path);
                        Debug.Log($"Research completed on {date:MM/dd}: hero 28, skill 302, effect 40409011.");
                    }
                    if (ladderTarget > 0)
                        PlayLadder(path, ref career, date, ladderTarget, invest);
                    Invoke(career, "TryOpenEveningPracticeOpponents");
                    var teams = (System.Collections.IEnumerable)Property(career, "EveningOpponents");
                    int[] options = teams.Cast<object>().Select(t => (int)t.GetType().GetField("id").GetValue(t)).ToArray();
                    int id = options.Contains(preferred) ? preferred : options.Last();
                    Invoke(career, "SelectPracticeOpponent", id);
                    int seed = Prepare(career, date.Day, true, prefer28: research);
                    career = Load(path);
                    object match = typeof(LegacyPlayerCareerQualifierValidation).GetMethod("OpenMatch", Static)
                        .Invoke(null, new object[] { career, seed });
                    LegacyCareerPracticeMatchValidation.ResolveMatch(match, focusFire: true);
                    Invoke(career, "RecordPracticeResult", match);
                    var receipt = Load(path);
                    var experience = receipt.GetType().GetMethod("PracticeExperienceReward", BindingFlags.Instance | BindingFlags.NonPublic);
                    float teammate = (float)experience.Invoke(receipt, new object[] { 17 });
                    float player = (float)experience.Invoke(receipt, new object[] { 0 });
                    int winner = ((LegacyMobaMatchClock.Finish)Property(match, "Result")).WinnerSide;
                    Invoke(receipt, "ConfirmPracticeResult");
                    career = Load(path);
                    LegacyPlayerCareerAbilityAllocationValidation.SettleAllocation(career, invest);
                    Invoke(career, "TryAdvanceEveningCalendar");
                    Debug.Log($"Friendly {date:MM/dd} opponent={id} seed={seed} winner={winner} xp17={teammate:F3} xp0={player:F3} saved.");
                }
                object final = Load(path);
                string stage = new[] { "qualifier", "april:prelim", "may:knockout", "may:acgame", "may:ibox", "may:lg" }[index + 1];
                AdvanceTo(ref final, matchDay, stage + ":lineup");
                Debug.Log($"{team} checkpoint invest={invest} available={Property(final, "AvailableAbilityPoints")} stress={Property(final, "Stress")}");
                Debug.Log($"Friendly training path passed: {team} on {matchDay:MM/dd}.");
                return output.FullName;

                void AdvanceTo(ref object career, DateTime date, string node)
                {
                    if (index == 1 && !fromResult)
                        LegacyPlayerCareerMayValidation.ReachWithAllocation(path, ref career, date, node, 1, invest);
                    else
                        LegacyPlayerCareerJuneValidation.Reach(path, ref career, date, node, invest: invest, rest: rest,
                            useEarnedPlans: ladderTarget > 0);
                    career = Load(path);
                }
            }
            finally { UnityEngine.Random.state = random; }
        }

        private static void PlayLadder(string path, ref object career, DateTime date, int target, bool invest)
        {
            var control = Enum.Parse(career.GetType().GetNestedType("LadderControl", BindingFlags.NonPublic), "Team");
            // Fixed daily encounters for both legs of this route. Keep every loss and charge.
            int leg = date < new DateTime(2017, 5, 14) ? 2017000 : 2017200;
            var seeds = new System.Random(leg + date.DayOfYear);
            while ((int)Property(career, "LadderScore") < target && Property(career, "LadderStartBlock") == null)
            {
                int seed = seeds.Next(1, int.MaxValue);
                int score = (int)Property(career, "LadderScore");
                Invoke(career, "TrySelectLadderHero", 28, seed);
                career = Load(path);
                var board = (LegacyCareerChessBoard)career.GetType().GetMethod("TryStartLadderBoard", Instance)
                    .Invoke(career, new[] { control });
                LegacyCareerPracticeMatchValidation.ResolveTeamBoard(board);
                Invoke(career, "TryRecordLadderResult", board);
                career = Load(path);
                Invoke(career, "TryConfirmLadderResult");
                career = Load(path);
                LegacyPlayerCareerAbilityAllocationValidation.SettleAllocation(career, invest);
                int after = (int)Property(career, "LadderScore");
                if (score == after || (bool)Property(career, "HasPendingLadder"))
                    throw new InvalidOperationException("Ladder match did not settle.");
                Debug.Log($"Ladder {date:MM/dd} seed={seed} score={score}->{after} stress={Property(career, "Stress")}.");
            }
        }

        private static object Property(object instance, string name) => instance.GetType()
            .GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).GetValue(instance);

        private static string DescribeSetup(object career)
        {
            var setup = Property(career, "PracticeChessSetup");
            string Lineup(string side) => string.Join(" ", ((System.Collections.IEnumerable)Property(setup, side))
                .Cast<object>().Select(player => string.Join("/", new[]
                {
                    "Position", "MemberId", "Level", "HeroId", "TalentId", "SkillId", "Duty"
                }.Select(field => Property(player, field)))));
            var draft = ((System.Collections.IEnumerable)Property(career, "PracticeDraftDecisions")).Cast<object>();
            string bans = string.Join(",", draft.Where(d => (bool)Property(d, "IsBan"))
                .Select(d => $"{Property(d, "Side")}/{Property(d, "HeroId")}"));
            string tactics = string.Join(",", (System.Collections.Generic.IEnumerable<int>)Property(setup, "TeamInstruction"));
            return $"draft={Property(setup, "Seed")} bans={bans} tactics={tactics} available={Property(career, "AvailableAbilityPoints")} " +
                $"position/member/level/hero/talent/skill/duty blue=[{Lineup("Blue")}] red=[{Lineup("Red")}]";
        }

        // Use the normal constructor to obtain the new-game rules. No scores or prior matches
        // exist in the Gaint kickoff fixture, so all subsequent receipts come from live play.
        private static string ReleaseOpening()
        {
            const BindingFlags instance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            var folder = Directory.CreateDirectory(Path.Combine("Builds", "Opening-" + Guid.NewGuid().ToString("N")));
            var type = typeof(ESportsClub.Club.LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyPlayerCareer", true);
            var store = type.Assembly.GetType("ESportsClub.Club.LegacyPlayerCareerStore", true)
                .GetMethod("New", Static).Invoke(null, new object[] { folder.FullName });
            object fresh = type.GetConstructors(instance).Single().Invoke(new[] { store, null });
            object state = type.GetField("current", instance).GetValue(fresh);
            int build = (int)state.GetType().GetField("rosterVersion").GetValue(state);
            if (build != 3483620)
                throw new InvalidOperationException("The new-game constructor did not select the release roster.");
            var opening = JsonUtility.FromJson(LegacyCareerPracticeMatchValidation.PracticeFixture(1, false), state.GetType());
            state.GetType().GetField("rosterVersion").SetValue(opening, build);
            string path = Path.Combine(folder.FullName, (string)store.GetType().GetField("FileName", instance).GetValue(store));
            File.WriteAllText(path, JsonUtility.ToJson(opening));
            var career = Load(path);
            object match = typeof(LegacyPlayerCareerQualifierValidation).GetMethod("OpenMatch", Static)
                .Invoke(null, new object[] { career, 1 });
            LegacyCareerPracticeMatchValidation.ResolveMatch(match);
            Invoke(career, "RecordPracticeResult", match);
            return path;
        }

        public static void RunReleaseRoute() => RunReleaseRouteCore(stopAtFinalLineup: false);

        private static void RunReleaseRouteCore(bool stopAtFinalLineup)
        {
            var random = UnityEngine.Random.state;
            try
            {
                UnityEngine.Random.InitState(1);
                var bans = ReleaseBans;
                string winner = WinReleaseQualifier();
                foreach (var (team, trial, seed, tick, target, daysOff) in new[]
                {
                    ReleaseApril,
                    ("KingBilil", 3, 809141566, 711, 2250, 0),
                    ("ACGame", 1, 752298621, 635, 2500, 0),
                    ("IBOX", 1, 743183925, 867, 2750, 0),
                    ("LG", 1, 1071936507, 655, 2750, 3)
                })
                {
                    string input = Train(winner, team, true, research: true, rest: true, daysOff: daysOff, ladderTarget: target);
                    string path = Directory.GetFiles(Path.Combine(input, team), "*.json").Single();
                    var lineup = Load(path);
                    VerifyRoster(lineup, 3483620);
                    if (target > 0 && (int)Property(lineup, "LadderScore") < target)
                        throw new InvalidOperationException("The recorded ladder route missed its training reward.");
                    if (!ReferenceEquals(Property(lineup, "ActivePracticeOpponent"), Property(lineup, "UpcomingScoutOpponent")))
                        throw new InvalidOperationException("Scouting shows a different roster from the match.");
                    if (team == "LG" && stopAtFinalLineup)
                    {
                        Debug.Log("City route passed through IBOX. LG inputs: " + input);
                        return;
                    }
                    VerifyReleaseLoss(path, team);
                    if (team == "LG")
                        Debug.Log("Release LG inputs: " + input);
                    winner = Search(input, new[] { team }, trial, 1, true, bans, seed, tick,
                        prefer28: true, position: team is "CrazyPink" or "LG" ? 2 : -1);
                }
                VerifyChampion(winner);
            }
            finally { UnityEngine.Random.state = random; }
        }

        private static string WinReleaseQualifier()
        {
            string input = Train(ReleaseOpening(), "FFG", true, rest: true);
            // The old opening is now a reproducible defeat. Keep it next to the current winning plan.
            string original = Directory.GetFiles(Path.Combine(input, "FFG"), "*.json").Single();
            string copy = Path.Combine(Directory.CreateDirectory(Path.Combine(input, "opening-loss")).FullName,
                Path.GetFileName(original));
            File.Copy(original, copy);
            int seed = Prepare(Load(copy), 1, true);
            object state = Load(copy);
            object match = typeof(LegacyPlayerCareerQualifierValidation).GetMethod("OpenMatch", Static)
                .Invoke(null, new object[] { state, seed });
            var (encounters, _, _) = LegacyCareerPracticeMatchValidation.ResolveMatch(match, focusFire: true);
            var finish = (LegacyMobaMatchClock.Finish)Property(match, "Result");
            if (seed != 199432973 || !(bool)Property(state, "UsesRoleAttributes") ||
                finish.WinnerSide != 1 || finish.Reason != LegacyMobaMatchClock.EndReason.NexusDestroyed ||
                (int)Property(match, "TickCount") != 625 || encounters.Count != 9)
                throw new InvalidOperationException("The previous opening should lose to FFG under the new combat rules.");
            Debug.Log("FFG previous draft on current rules: loss at tick 625, 9 encounters.");
            return Search(input, new[] { "FFG" }, 5, 1, true, null, 934760956, 814);
        }

        internal static (string Receipt, int Money) CaptureReleaseAprilVictory()
        {
            var random = UnityEngine.Random.state;
            try
            {
                UnityEngine.Random.InitState(1);
                var (team, trial, seed, tick, _, _) = ReleaseApril;
                string lineup = Train(WinReleaseQualifier(), team, true, research: true, rest: true);
                Capture(team, Directory.GetFiles(Path.Combine(lineup, team), "*.json").Single());
                string results = Search(lineup, new[] { team }, trial, 1, true, ReleaseBans, seed, tick,
                    prefer28: true, position: 2);
                string folder = Path.Combine(results, team);
                string prepared = Directory.GetFiles(folder, "*.json.prepared").Single();
                return (Directory.GetFiles(folder, "*.json.receipt").Single(), (int)Property(Load(prepared), "Money"));
            }
            finally { UnityEngine.Random.state = random; }
        }

        internal static void WinImportedQualifier(string path)
        {
            var random = UnityEngine.Random.state;
            try
            {
                int seed = Prepare(Load(path), 1, true);
                object career = Load(path);
                object match = typeof(LegacyPlayerCareerQualifierValidation).GetMethod("OpenMatch", Static)
                    .Invoke(null, new object[] { career, seed });
                LegacyCareerPracticeMatchValidation.ResolveMatch(match, focusFire: true);
                if (((LegacyMobaMatchClock.Finish)Property(match, "Result")).WinnerSide != 0)
                    throw new InvalidOperationException("The imported FFG lineup did not qualify.");
                Invoke(career, "RecordPracticeResult", match);
                career = Load(path);
                if ((int)Property(career, "Money") != 2000)
                    throw new InvalidOperationException("Do not pay the qualifier prize before confirmation.");
                Invoke(career, "ConfirmPracticeResult");
                Debug.Log($"Imported qualifier won: seed {seed}, {Property(match, "TickCount")} ticks.");
            }
            finally { UnityEngine.Random.state = random; }
        }

        internal static void VerifyImportedMatch(string path, DateTime date)
        {
            var random = UnityEngine.Random.state;
            try
            {
                object career = Load(path);
                var node = Property(career, "Node");
                string morning = (string)node.GetType().GetField("id").GetValue(node);
                const string suffix = "morning:6";
                if (!morning.EndsWith(suffix, StringComparison.Ordinal) || (DateTime)Property(career, "Date") != date)
                    throw new InvalidOperationException("The imported evening did not reach its scheduled match.");
                string prefix = morning.Substring(0, morning.Length - suffix.Length);
                var orders = (System.Collections.Generic.IReadOnlyList<int>)Property(career, "PracticeTactics");
                LegacyPlayerCareerJuneValidation.Reach(path, ref career, date, prefix + "lineup");
                if (!orders.SequenceEqual((System.Collections.Generic.IReadOnlyList<int>)Property(Load(path), "PracticeTactics")))
                    throw new InvalidOperationException("Entering a new match dropped the imported instructions.");
                VerifyReleaseLoss(path, date.ToString("MM-dd"));
            }
            finally { UnityEngine.Random.state = random; }
        }

        private static void VerifyReleaseLoss(string source, string team)
        {
            var folder = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(source), "retry"));
            string path = Path.Combine(folder.FullName, Path.GetFileName(source));
            for (int trial = 1; trial <= 8; trial++)
            {
                File.Copy(source, path, true);
                object career = Load(path);
                string prefix = (string)Property(career, "Node").GetType().GetField("id").GetValue(Property(career, "Node"));
                prefix = prefix.Substring(0, prefix.Length - "lineup".Length);
                var date = (DateTime)Property(career, "Date");
                int before = (int)Property(career, "Money");
                int seed = Prepare(career, trial, false);
                career = Load(path);
                object match = typeof(LegacyPlayerCareerQualifierValidation).GetMethod("OpenMatch", Static)
                    .Invoke(null, new object[] { career, seed });
                LegacyCareerPracticeMatchValidation.ResolveMatch(match);
                if (((LegacyMobaMatchClock.Finish)Property(match, "Result")).WinnerSide != 1)
                    continue;
                Invoke(career, "RecordPracticeResult", match);
                career = Load(path);
                LegacyPlayerCareerJuneValidation.Reach(path, ref career, date, prefix + "loss:options");
                if ((int)Property(career, "Money") != before)
                    throw new InvalidOperationException(team + " loss paid a prize.");
                File.Copy(path, path + ".lost");
                Invoke(career, "TryRetryQualifier");
                career = Load(path);
                var node = Property(career, "Node");
                if ((string)node.GetType().GetField("id").GetValue(node) != prefix + "morning:6" ||
                    (int)Property(career, "Money") != before || (DateTime)Property(career, "Date") != date)
                    throw new InvalidOperationException(team + " failed to roll back its real defeat.");
                Debug.Log($"RETRY {team} seed={seed} money={before} loss and reload passed.");
                return;
            }
            throw new InvalidOperationException("No natural defeat for " + team);
        }

        private static void VerifyChampion(string winner)
        {
            string source = Directory.GetFiles(Path.Combine(winner, "LG"), "*.json").Single();
            int before = (int)Property(Load(source + ".prepared"), "Money");
            var folder = Directory.CreateDirectory(Path.Combine(winner, "ending"));
            string path = Path.Combine(folder.FullName, Path.GetFileName(source));
            File.Copy(source, path);
            object career = Load(path);
            var date = new DateTime(2017, 6, 24);
            LegacyPlayerCareerJuneValidation.Reach(path, ref career, date, "may:lg:win:options");
            career = Load(path);
            if ((string)Property(career, "QualifierTitle") != "城市冠军" || (int)Property(career, "Money") != before + 500)
                throw new InvalidOperationException("The live champion title or payout did not survive reload.");
            File.Copy(path, path + ".champion");
            Invoke(career, "TryRetryQualifier");
            career = Load(path);
            var node = Property(career, "Node");
            if ((string)node.GetType().GetField("id").GetValue(node) != "may:lg:morning:6" ||
                (int)Property(career, "Money") != before || (string)Property(career, "QualifierTitle") == "城市冠军")
                throw new InvalidOperationException("Returning from the championship failed to undo the reward.");
            Debug.Log("Release champion route and rollback passed. Ending: " + folder.FullName);
        }

        // Exercise a save written by the pre-version player, including pending official payouts.
        // Exercise the actual prepared checkpoint before comparing the new route. Do not start a
        // fresh draft or copy its random seed into another save, either of which would hide drift.
        public static void RunPreparedFinal()
        {
            string fixture = Environment.GetEnvironmentVariable("ES2027_PREPARED_FINAL");
            if (!File.Exists(fixture))
                throw new FileNotFoundException("Set ES2027_PREPARED_FINAL to the archived June 24 LG save.");
            CheckPrepared(fixture, "LG", 693492941, 594, 11);
            Debug.Log("Prepared LG retained 11 encounters, tick 594 and a single 500 payout.");
        }

        public static void RunPreparedRoute()
        {
            string folder = Environment.GetEnvironmentVariable("ES2027_PREPARED_ROUTE");
            if (!Directory.Exists(folder))
                throw new DirectoryNotFoundException("Set ES2027_PREPARED_ROUTE to the six December 29 pre-match saves.");
            foreach (var (team, seed, tick, battles, blue, red) in new[]
            {
                ("FFG", 199432973, 638, 9, 9, 5),
                ("CrazyPink", 1720500717, 542, 10, 18, 6),
                ("KingBilil", 237274705, 686, 8, 13, 6),
                ("ACGame", 138080317, 879, 11, 26, 24),
                ("IBOX", 1621695414, 606, 9, 14, 4),
                ("LG", 1744128715, 872, 13, 25, 18)
            })
                CheckPrepared(Path.Combine(folder, team + ".json"), team, seed, tick, battles, blue, red);
            Debug.Log("Six archived city matches passed.");
        }

        private static void CheckPrepared(string fixture, string team, int expectedSeed, int expectedTick, int expectedBattles,
            int? blue = null, int? red = null)
        {
            var folder = Directory.CreateDirectory(Path.Combine("Builds", "PreparedFinal-" + Guid.NewGuid().ToString("N")));
            string path = Path.Combine(folder.FullName, "legacy-player-career." + Guid.NewGuid().ToString("N") + ".json");
            File.Copy(fixture, path);
            var random = UnityEngine.Random.state;
            try
            {
                object career = Load(path);
                int seed = (int)career.GetType().GetMethod("PreparePracticeSimulationSeed", Instance).Invoke(career, null);
                object match = typeof(LegacyPlayerCareerQualifierValidation).GetMethod("OpenMatch", Static)
                    .Invoke(null, new object[] { career, seed });
                bool duties = blue.HasValue;
                if (seed != expectedSeed || (bool)Property(match, "OriginalDuties") != duties ||
                    (bool)Property(match, "ReleasedBalance") || (bool)Property(match, "OriginalWaitJudgement") ||
                    (bool)Property(match, "OriginalDamageAttributes") || (bool)Property(match, "ReleasedEffects") ||
                    !File.ReadAllBytes(path).SequenceEqual(File.ReadAllBytes(fixture)))
                    throw new InvalidOperationException("An archived match was rewritten or given new battle rules.");
                var (battles, _, _) = LegacyCareerPracticeMatchValidation.ResolveMatch(match, focusFire: true);
                var finish = (LegacyMobaMatchClock.Finish)Property(match, "Result");
                int tick = (int)Property(match, "TickCount");
                if (finish.WinnerSide != 0 || finish.Reason != LegacyMobaMatchClock.EndReason.NexusDestroyed ||
                    tick != expectedTick || battles.Count != expectedBattles)
                    throw new InvalidOperationException($"The old {team} save ended at {tick}, side {finish.WinnerSide}, {battles.Count} encounters.");
                if (duties)
                {
                    var frame = match.GetType().GetMethod("Capture", Instance).Invoke(match, null);
                    int Kills(string side) => ((ESportsClub.Club.LegacyOpeningMobaResult.TeamTotals)frame.GetType()
                        .GetField(side, Instance).GetValue(frame)).Kills;
                    if (Kills("Blue") != blue || Kills("Red") != red)
                        throw new InvalidOperationException($"Archived {team} kill totals changed.");
                }
                int money = (int)Property(career, "Money");
                Invoke(career, "RecordPracticeResult", match);
                Invoke(Load(path), "ConfirmPracticeResult");
                if ((int)Property(Load(path), "Money") != money + 500)
                    throw new InvalidOperationException("Archived final payout changed.");
                Debug.Log($"Prepared {team} seed {seed}, tick {tick}, {battles.Count} encounters, payout 500.");
            }
            finally { UnityEngine.Random.state = random; }
        }

        public static void RunArchivedRosters()
        {
            string root = Environment.GetEnvironmentVariable("ES2027_CAREER_INPUTS");
            var output = Directory.CreateDirectory(Path.Combine("Builds", "RosterCheck-" + Guid.NewGuid().ToString("N")));
            string legacy = Directory.GetFiles(Path.Combine(root, "lineup", "LG"), "*.json").Single();
            if (File.ReadAllText(legacy).Contains("\"rosterVersion\""))
                throw new InvalidOperationException("Expected an archived pre-version LG checkpoint.");
            VerifyRoster(Load(legacy), 0);
            var random = UnityEngine.Random.state;
            try
            {
                VerifyRoster(Load(ReleaseOpening()), 3483620);
                foreach (string team in new[] { "KingBilil", "ACGame", "IBOX" })
                {
                    string source = Directory.GetFiles(Path.Combine(root, "results", team), "*.json").Single();
                    string copy = Path.Combine(output.CreateSubdirectory(team).FullName, Path.GetFileName(source));
                    File.Copy(source + ".receipt", copy);
                    var pending = Load(copy);
                    VerifyRoster(pending, 0);
                    int before = (int)Property(pending, "Money");
                    Invoke(pending, "ConfirmPracticeResult");
                    object after = Load(copy);
                    if ((int)Property(after, "Money") != before + 500 || (int)Property(after, "Money") != (int)Property(Load(source), "Money") ||
                        (bool)after.GetType().GetMethod("ConfirmPracticeResult", Instance).Invoke(after, null))
                        throw new InvalidOperationException("Archived reward failed single payout: " + team);
                    Debug.Log($"Old {team} receipt confirmed once, {before} -> {before + 500}.");
                }
                VerifyRoster(Load(legacy), 0);
                Debug.Log("Archived LG, three pending payouts and interleaved roster versions passed.");
            }
            finally { UnityEngine.Random.state = random; }
        }

        private const BindingFlags Instance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        private static void VerifyRoster(object career, int build)
        {
            var type = career.GetType();
            object state = type.GetField("current", Instance).GetValue(career);
            var version = state.GetType().GetField("rosterVersion");
            bool release = build == 3483620;
            if ((int)version.GetValue(state) != build)
                throw new InvalidOperationException("Roster version changed across reload.");
            var opponent = type.GetMethod("PracticeOpponentFor", Static);
            var ids = Enumerable.Range(101, 9).Concat(Enumerable.Range(9901, 6)).ToArray();
            int[] levels = release ? new[] { 7,7,7,13,13,13,23,23,23,3,8,11,15,20,25 }
                : new[] { 3,3,3,16,16,16,25,25,25,3,8,13,17,22,25 };
            for (int i = 0; i < ids.Length; i++)
            {
                object team = opponent.Invoke(null, new object[] { ids[i], build });
                var members = (Array)team.GetType().GetField("opponents").GetValue(team);
                if (members.Length != 5 || members.Cast<object>().Any(m =>
                    (int)m.GetType().GetField("level").GetValue(m) != levels[i] ||
                    (float)m.GetType().GetField("stressLimit").GetValue(m) != (!release && i < 3 ? 52f : 90f)))
                    throw new InvalidOperationException($"Wrong roster {ids[i]} for build {build}.");
            }
            // Mutate a boxed copy only. A different version must not validate an incompatible receipt history.
            var resume = type.GetMethod("CanResume", Static);
            version.SetValue(state, -1);
            if ((bool)resume.Invoke(null, new[] { state }))
                throw new InvalidOperationException("Unknown roster version accepted.");
            if ((int)Property(career, "CompletedEveningPracticeCount") > 0)
            {
                version.SetValue(state, release ? 0 : 3483620);
                if ((bool)resume.Invoke(null, new[] { state }))
                    throw new InvalidOperationException("Cross-version experience unexpectedly accepted.");
            }
        }

        public static void RunCityRoute() => RunReleaseRouteCore(stopAtFinalLineup: true);

        public static void Run()
        {
            string source = Environment.GetEnvironmentVariable("ES2027_CAREER_INPUTS");
            if (string.IsNullOrEmpty(source))
                throw new InvalidOperationException("Run CaptureInputs first and pass its directory via ES2027_CAREER_INPUTS.");
            int limit = int.TryParse(Environment.GetEnvironmentVariable("ES2027_LIVE_TRIALS"), out int value) && value > 0 ? value : 8;
            bool focus = Environment.GetEnvironmentVariable("ES2027_LIVE_FOCUS") == "1";
            var bans = (Environment.GetEnvironmentVariable("ES2027_LIVE_BANS") ?? "")
                .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();
            int start = int.TryParse(Environment.GetEnvironmentVariable("ES2027_LIVE_FIRST"), out var first) && first > 0 ? first : 1;
            var selectedTeam = Environment.GetEnvironmentVariable("ES2027_LIVE_TEAM");
            var selected = string.IsNullOrEmpty(selectedTeam) ? Teams : new[] { Teams.Single(name => name == selectedTeam) };
            int position = int.TryParse(Environment.GetEnvironmentVariable("ES2027_LIVE_POSITION"), out int slot) ? slot : -1;
            Search(source, selected, start, limit, focus, bans,
                prefer28: Environment.GetEnvironmentVariable("ES2027_TRAIN_RESEARCH") == "1", position: position);
        }

        private static string Search(string source, string[] selected, int start, int limit, bool focus,
            int[] bans, int expectedSeed = 0, int expectedTick = 0, bool prefer28 = false, int position = -1)
        {
            var output = Directory.CreateDirectory(Path.Combine("Builds", "Live-" + Guid.NewGuid().ToString("N")));
            var random = UnityEngine.Random.state;
            int wins = 0;
            try
            {
                Debug.Log("Live match results: " + output.FullName);
                foreach (var team in selected)
                {
                    string input = Directory.GetFiles(Path.Combine(source, team), "*.json").Single();
                    string path = Path.Combine(output.CreateSubdirectory(team).FullName, Path.GetFileName(input));
                    for (int trial = start; trial < start + limit; trial++)
                    {
                        File.Copy(input, path, true);
                        object career = Load(path);
                        if (position >= 0)
                        {
                            var members = (System.Collections.Generic.IEnumerable<int>)career.GetType()
                                .GetMethod("TeamMembers", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(career, null);
                            int current = Array.IndexOf(members.ToArray(), 0);
                            if (current != position)
                                Invoke(career, "SwapPracticeLineup", current, position);
                        }
                        int seed = Prepare(career, trial, focus, bans, prefer28);
                        career = Load(path);
                        if (!(bool)Property(career, "UsesOriginalChessDuties") || !(bool)Property(career, "UsesRoleAttributes") ||
                            !(bool)Property(career, "UsesFinishingPrediction") || !(bool)Property(career, "UsesGuardPriorities") ||
                            !(bool)Property(career, "UsesOriginalAutoTargets") || !(bool)Property(career, "UsesOriginalWaitJudgement") ||
                            !(bool)Property(career, "UsesOriginalDamageAttributes") || !(bool)Property(career, "UsesReleasedEffects"))
                            throw new InvalidOperationException("A newly confirmed match must retain the new combat rules after reload.");
                        string setup = DescribeSetup(career);
                        object match = typeof(LegacyPlayerCareerQualifierValidation).GetMethod("OpenMatch", Static)
                            .Invoke(null, new object[] { career, seed });
                        if (!(bool)Property(match, "OriginalWaitJudgement") || !(bool)Property(match, "OriginalDamageAttributes") ||
                            !(bool)Property(match, "ReleasedEffects"))
                            throw new InvalidOperationException("Match construction dropped the saved wait or damage rules.");
                        var (encounters, _, _) = LegacyCareerPracticeMatchValidation.ResolveMatch(match, focusFire: focus);
                        var finish = (LegacyMobaMatchClock.Finish)Property(match, "Result");
                        var frame = match.GetType().GetMethod("Capture", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(match, null);
                        int tick = (int)Property(match, "TickCount");
                        int Kills(string side) => ((ESportsClub.Club.LegacyOpeningMobaResult.TeamTotals)frame.GetType()
                            .GetField(side, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(frame)).Kills;
                        Debug.Log($"LIVE {team} trial={trial} focus={focus} seed={seed} encounters={encounters.Count} " +
                            $"winner={finish.WinnerSide} reason={finish.Reason} tick={tick} kills={Kills("Blue")}-{Kills("Red")} {setup}");
                        if (finish.WinnerSide != 0)
                            continue;
                        if (expectedSeed != 0 && (seed != expectedSeed || tick != expectedTick ||
                            finish.Reason != LegacyMobaMatchClock.EndReason.NexusDestroyed))
                            throw new InvalidOperationException("Archived city win no longer matches its seed, tick and finish.");
                        File.Copy(path, path + ".prepared");
                        int before = (int)Property(career, "Money");
                        Invoke(career, "RecordPracticeResult", match);
                        var receipt = Load(path);
                        int reward = (int)Property(receipt, "PracticeMoneyReward");
                        if (reward != 500 || (int)Property(receipt, "Money") != before)
                            throw new InvalidOperationException("Unexpected city tournament receipt or premature payout.");
                        File.Copy(path, path + ".receipt");
                        Invoke(receipt, "ConfirmPracticeResult");
                        var after = Load(path);
                        int money = (int)Property(after, "Money");
                        if (money != before + reward || (bool)after.GetType()
                            .GetMethod("ConfirmPracticeResult", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(after, null) ||
                            (int)Property(Load(path), "Money") != money)
                            throw new InvalidOperationException("The official payout must survive reload exactly once.");
                        Debug.Log($"PAYOUT {team} trial={trial} money={before}->{money} reward={reward} reload passed");
                        wins++;
                        break;
                    }
                }
                if (wins != selected.Length)
                    throw new InvalidOperationException($"Native wins {wins}/{selected.Length}. Inspect LIVE results for remaining opponents.");
                return output.FullName;
            }
            finally { UnityEngine.Random.state = random; }
        }

        private static object Technique28(object career) =>
            ((System.Collections.IEnumerable)Property(career, "ResearchDraftSkills")).Cast<object>().FirstOrDefault(s =>
                (int)s.GetType().GetField("hero").GetValue(s) == 28 && (int)s.GetType().GetField("id").GetValue(s) == 302 &&
                (int)s.GetType().GetField("effect").GetValue(s) == 40409011);

        internal static int Prepare(object career, int trial, bool focus, int[] bans = null, bool prefer28 = false)
        {
            UnityEngine.Random.InitState(trial);
            Invoke(career, "ConfirmPracticeLineup");
            // Reproduce the recorded route's inputs explicitly. In particular, an evening practice
            // with hero 28 did not use the bans saved for the preceding tournament match.
            bool custom = bans is { Length: > 0 } || prefer28;
            Invoke(career, "SetPracticeDraftMode", Enum.Parse(Property(career, "PreferredDraftMode").GetType(),
                custom ? "CustomAuto" : "FullAuto"));
            if (custom)
            {
                Invoke(career, "SavePracticeBans", bans ?? Array.Empty<int>());
                if (prefer28)
                    Invoke(career, "SavePracticePicks", 0, new[] { 28 });
            }
            Invoke(career, "EnterPracticeTutorial");
            Invoke(career, "BeginPracticeDraft");
            for (int turn = 0; turn < 16; turn++)
                Invoke(career, "AdvancePracticeDraft");
            if (prefer28 && (int)Property(career, "PracticeRewardHero") == 28)
            {
                var skill = Technique28(career) ?? throw new InvalidOperationException("Run Training with -Research28 first.");
                Invoke(career, "TrySelectResearchMatchSkill", 28, (int)skill.GetType().GetField("index").GetValue(skill));
            }
            Invoke(career, "AdvancePracticePreparation");
            Invoke(career, "AdvancePracticePreparation");
            var tactic = career.GetType().GetNestedType("PracticeTactic", BindingFlags.NonPublic);
            var set = career.GetType().GetMethod("SetPracticeTactic", BindingFlags.NonPublic | BindingFlags.Instance);
            var settings = new System.Random(trial);
            foreach (var field in new[] { "JungleRoam", "MidRoam", "TopAttitude", "MidAttitude", "BottomAttitude", "Defense", "KeyPeriod", "Control" })
            {
                int option = field switch
                {
                    "JungleRoam" => settings.Next(5),
                    "MidRoam" => settings.Next(1, 5),
                    "Control" when focus => 1,
                    "KeyPeriod" when focus => trial % 2,
                    "Control" or "KeyPeriod" => settings.Next(2),
                    _ => settings.Next(3)
                };
                set.Invoke(career, new[] { Enum.Parse(tactic, field), (object)option });
            }
            Invoke(career, "AdvancePracticePreparation");
            return (int)career.GetType().GetMethod("PreparePracticeSimulationSeed", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(career, null);
        }

        private static object Load(string path) => typeof(LegacyPlayerCareerQualifierValidation).GetMethod("Load", Static)
            .Invoke(null, new object[] { path });

        private static void Invoke(object target, string name, params object[] args)
        {
            var method = target.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .Single(m => m.Name == name && m.GetParameters().Length == args.Length);
            if (!(bool)method.Invoke(target, args))
                throw new InvalidOperationException(name);
        }
    }
}
