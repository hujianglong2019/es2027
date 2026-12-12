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
                int.TryParse(Environment.GetEnvironmentVariable("ES2027_TRAIN_DAYS_OFF"), out int days) ? days : 0);
        }

        private static string Train(string source, string team, bool invest, int preferred = 0, bool research = false,
            bool rest = false, int daysOff = 0)
        {
            int index = string.IsNullOrEmpty(team) ? 1 : Array.IndexOf(Teams, team);
            if (index < 1)
                throw new ArgumentException("Choose a target from KingBilil through LG.");
            string input = Directory.GetFiles(Path.Combine(source, Teams[index - 1]), "*.json").Single();
            if (index > 1 && (!File.Exists(input + ".prepared") || !File.Exists(input + ".receipt")))
                throw new InvalidOperationException("Pass the preceding Live win directory, including its prepared and receipt snapshots.");
            var output = Directory.CreateDirectory(Path.Combine("Builds", "Training-" + Guid.NewGuid().ToString("N")));
            string path = Path.Combine(output.CreateSubdirectory(Teams[index]).FullName, Path.GetFileName(input));
            Debug.Log("Training inputs: " + output.FullName);
            File.Copy(input, path);
            var random = UnityEngine.Random.state;
            try
            {
                UnityEngine.Random.InitState(1);
                if (index == 1)
                    typeof(LegacyPlayerCareerAprilValidation).GetMethod("VerifyLiveVictory", Static)
                        .Invoke(null, new[] { Load(path), path });
                var matchDay = new DateTime(2017, 4, 29).AddDays(14 * index);
                for (var date = matchDay.AddDays(-13); date < matchDay; date = date.AddDays(1))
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
                string stage = new[] { "", "knockout", "acgame", "ibox", "lg" }[index];
                AdvanceTo(ref final, matchDay, $"may:{stage}:lineup");
                Debug.Log($"{Teams[index]} checkpoint invest={invest} available={Property(final, "AvailableAbilityPoints")} stress={Property(final, "Stress")}");
                Debug.Log($"Friendly training path passed: {Teams[index]} on {matchDay:MM/dd}.");
                return output.FullName;

                void AdvanceTo(ref object career, DateTime date, string node)
                {
                    if (index == 1)
                        LegacyPlayerCareerMayValidation.ReachWithAllocation(path, ref career, date, node, 1, invest);
                    else
                        LegacyPlayerCareerJuneValidation.Reach(path, ref career, date, node, invest: invest, rest: rest);
                    career = Load(path);
                }
            }
            finally { UnityEngine.Random.state = random; }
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

        public static void RunCityRoute()
        {
            var random = UnityEngine.Random.state;
            try
            {
                string source = Path.GetFullPath(Path.Combine("Builds", "Route-" + Guid.NewGuid().ToString("N")));
                directory = source;
                LegacyPlayerCareerAprilValidation.Run();
                directory = null;
                string king = Train(source, "KingBilil", true);
                string winner = Search(king, new[] { "KingBilil" }, 21, 1, true, null, 482084547, 687);
                var bans = new[] { 8, 12, 9 };
                string acGame = Train(winner, "ACGame", true, research: true);
                winner = Search(acGame, new[] { "ACGame" }, 1, 1, true, bans, 752298621, 693, prefer28: true);
                string ibox = Train(winner, "IBOX", true, research: true);
                winner = Search(ibox, new[] { "IBOX" }, 1, 1, true, bans, 743183925, 685, prefer28: true);
                string next = Train(winner, "LG", true, research: true, rest: true, daysOff: 2);
                Debug.Log("City route passed through IBOX. LG inputs: " + next);
            }
            finally
            {
                directory = null;
                UnityEngine.Random.state = random;
            }
        }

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
                        string setup = DescribeSetup(career);
                        object match = typeof(LegacyPlayerCareerQualifierValidation).GetMethod("OpenMatch", Static)
                            .Invoke(null, new object[] { career, seed });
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
            if (bans is { Length: > 0 } || prefer28)
            {
                Invoke(career, "SetPracticeDraftMode", Enum.Parse(Property(career, "PreferredDraftMode").GetType(), "CustomAuto"));
                if (bans is { Length: > 0 })
                    Invoke(career, "SavePracticeBans", bans);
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
