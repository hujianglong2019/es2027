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
        // friendly. No experience, ability, lineup result or seed is written into the checkpoint.
        public static void RunMayTraining()
        {
            string source = Environment.GetEnvironmentVariable("ES2027_CAREER_INPUTS");
            string input = Directory.GetFiles(Path.Combine(source, "CrazyPink"), "*.json").Single();
            var output = Directory.CreateDirectory(Path.Combine("Builds", "MayTraining-" + Guid.NewGuid().ToString("N")));
            string path = Path.Combine(output.CreateSubdirectory("KingBilil").FullName, Path.GetFileName(input));
            Debug.Log("May training inputs: " + output.FullName);
            File.Copy(input, path);
            var random = UnityEngine.Random.state;
            try
            {
                typeof(LegacyPlayerCareerAprilValidation).GetMethod("VerifyLiveVictory", Static)
                    .Invoke(null, new[] { Load(path), path });
                var may = typeof(LegacyPlayerCareerMayValidation);
                for (var date = new DateTime(2017, 4, 30); date < new DateTime(2017, 5, 13); date = date.AddDays(1))
                {
                    object career = Load(path);
                    if (date.Day == 9)
                    {
                        Reach("may:exam:10");
                        may.GetMethod("AnswerExam", Static).Invoke(null, new object[] { path, career, new[] { 1, 0, 0, 1, 1 } });
                        career = Load(path);
                    }
                    Reach("evening3:free");
                    Invoke(career, "TryOpenEveningPracticeOpponents");
                    var teams = (System.Collections.IEnumerable)Property(career, "EveningOpponents");
                    var opponent = teams.Cast<object>().Last();
                    var id = (int)opponent.GetType().GetField("id").GetValue(opponent);
                    Invoke(career, "SelectPracticeOpponent", id);
                    int seed = Prepare(career, date.Day, true);
                    career = Load(path);
                    object match = typeof(LegacyPlayerCareerQualifierValidation).GetMethod("OpenMatch", Static)
                        .Invoke(null, new object[] { career, seed });
                    LegacyCareerPracticeMatchValidation.ResolveMatch(match, focusFire: true);
                    Invoke(career, "RecordPracticeResult", match);
                    Invoke(Load(path), "ConfirmPracticeResult");
                    career = Load(path);
                    LegacyPlayerCareerAbilityAllocationValidation.DismissSettlementAllocation(career);
                    Invoke(career, "TryAdvanceEveningCalendar");
                    Debug.Log($"Friendly {date:MM/dd} opponent={id} seed={seed} saved.");

                    void Reach(string node)
                    {
                        may.GetMethod("Reach", Static).Invoke(null, new object[] { path, career, date, node, 1 });
                        career = Load(path);
                    }
                }
                may.GetMethod("Reach", Static).Invoke(null, new object[] { path, Load(path), new DateTime(2017, 5, 13), "may:knockout:lineup", 1 });
                Load(path);
                Debug.Log("Full April 30 to May 13 friendly training path passed.");
            }
            finally { UnityEngine.Random.state = random; }
        }

        private static object Property(object instance, string name) => instance.GetType()
            .GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).GetValue(instance);

        public static void Run()
        {
            string source = Environment.GetEnvironmentVariable("ES2027_CAREER_INPUTS");
            if (string.IsNullOrEmpty(source))
                throw new InvalidOperationException("Run CaptureInputs first and pass its directory via ES2027_CAREER_INPUTS.");
            var output = Directory.CreateDirectory(Path.Combine("Builds", "Live-" + Guid.NewGuid().ToString("N")));
            var random = UnityEngine.Random.state;
            int limit = int.TryParse(Environment.GetEnvironmentVariable("ES2027_LIVE_TRIALS"), out int value) && value > 0 ? value : 8;
            bool focus = Environment.GetEnvironmentVariable("ES2027_LIVE_FOCUS") == "1";
            int start = int.TryParse(Environment.GetEnvironmentVariable("ES2027_LIVE_FIRST"), out var first) && first > 0 ? first : 1;
            var selectedTeam = Environment.GetEnvironmentVariable("ES2027_LIVE_TEAM");
            var selected = string.IsNullOrEmpty(selectedTeam) ? Teams : new[] { Teams.Single(name => name == selectedTeam) };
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
                        int seed = Prepare(career, trial, focus);
                        career = Load(path);
                        object match = typeof(LegacyPlayerCareerQualifierValidation).GetMethod("OpenMatch", Static)
                            .Invoke(null, new object[] { career, seed });
                        var (encounters, _, _) = LegacyCareerPracticeMatchValidation.ResolveMatch(match, focusFire: focus);
                        var finish = (LegacyMobaMatchClock.Finish)Property(match, "Result");
                        var frame = match.GetType().GetMethod("Capture", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(match, null);
                        var tick = Property(match, "TickCount");
                        int Kills(string side) => ((ESportsClub.Club.LegacyOpeningMobaResult.TeamTotals)frame.GetType()
                            .GetField(side, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(frame)).Kills;
                        Debug.Log($"LIVE {team} trial={trial} focus={focus} seed={seed} encounters={encounters.Count} " +
                            $"winner={finish.WinnerSide} reason={finish.Reason} tick={tick} kills={Kills("Blue")}-{Kills("Red")}");
                        if (finish.WinnerSide != 0)
                            continue;
                        File.Copy(path, path + ".prepared");
                        Invoke(career, "RecordPracticeResult", match);
                        Invoke(Load(path), "ConfirmPracticeResult");
                        Load(path);
                        wins++;
                        break;
                    }
                }
                if (wins != selected.Length)
                    throw new InvalidOperationException($"Native wins {wins}/{selected.Length}. Inspect LIVE results for remaining opponents.");
            }
            finally { UnityEngine.Random.state = random; }
        }

        internal static int Prepare(object career, int trial, bool focus)
        {
            UnityEngine.Random.InitState(trial);
            Invoke(career, "ConfirmPracticeLineup");
            Invoke(career, "EnterPracticeTutorial");
            Invoke(career, "BeginPracticeDraft");
            for (int turn = 0; turn < 16; turn++)
                Invoke(career, "AdvancePracticeDraft");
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
