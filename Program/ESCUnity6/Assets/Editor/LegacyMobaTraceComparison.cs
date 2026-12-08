using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;

namespace ESportsClub.Editor
{
    internal static class LegacyMobaTraceComparison
    {
        private const string OutputVariable = "ES2027_NATIVE_LEAGUE_DIAGNOSTICS";
        private const string OriginalTraceVariable = "ES2027_ORIGINAL_LEAGUE_TRACE";
        private const int OpeningHeroLastTick = 80;
        private const BindingFlags RuntimeMembers = BindingFlags.Instance | BindingFlags.NonPublic;

        internal static void Run(LegacyOpeningMobaMatchInput input)
        {
            string output = Environment.GetEnvironmentVariable(OutputVariable);
            if (string.IsNullOrWhiteSpace(output))
                return;
            string originalTrace = Environment.GetEnvironmentVariable(OriginalTraceVariable);
            if (string.IsNullOrWhiteSpace(originalTrace))
                throw new InvalidOperationException("A native diagnostics run requires the original league trace.");

            string original = Path.GetDirectoryName(Path.GetFullPath(originalTrace));
            if (string.Equals(Path.GetFullPath(output).TrimEnd(Path.DirectorySeparatorChar), original, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Write the native trace to a separate directory from the original trace.");
            LegacyMobaReferenceSettlement.Read(input);

            Directory.CreateDirectory(output);
            var runtimeType = typeof(LegacyMobaNativeRunner).Assembly.GetType("ESportsClub.Simulation.LegacyMobaNativeRuntime", true);
            var runtime = (ILegacyMobaMatchRuntime)Activator.CreateInstance(runtimeType, RuntimeMembers, null, new object[] { input }, null);
            var match = (LegacyMobaMatchSimulation)runtimeType.GetProperty("Match", RuntimeMembers).GetValue(runtime);
            WriteNativeTraces(output, runtime, match);

            var report = new[]
            {
                "February 3 league BO1, seed 1729",
                FirstDifference("Initial event plan", original, output, "opening-plan.csv", 7),
                FirstDifference("Opening hero tile", original, output, "opening-heroes.csv", 5),
                FirstDifference("Opening hero tile and target", original, output, "opening-heroes.csv", 7),
                FirstDifference("Active event", original, output, "active-events.csv", 7),
                FirstDifference("Active event identity", original, output, "active-events.csv", 5),
                FirstDifference("Scoreboard and nexus", original, output, "trace.csv", 7),
                $"Original first active event: {FirstActiveEvent(original)}",
                $"Native first active event: {FirstActiveEvent(output)}",
                $"Original first nonzero combat totals: {FirstCombatTotals(original)}",
                $"Native first nonzero combat totals: {FirstCombatTotals(output)}",
                $"Native terminal tick: {match.Clock.TickCount}"
            };
            File.WriteAllLines(Path.Combine(output, "original-native-diff.txt"), report);
            Debug.Log(string.Join(Environment.NewLine, report));
            if (!File.ReadAllBytes(originalTrace).SequenceEqual(File.ReadAllBytes(Path.Combine(output, "trace.csv"))))
                throw new InvalidOperationException("The native seed-1729 scoreboard differs from the original trace. See original-native-diff.txt.");
        }

        private static void WriteNativeTraces(string directory, ILegacyMobaMatchRuntime runtime, LegacyMobaMatchSimulation match)
        {
            using (var plan = File.CreateText(Path.Combine(directory, "opening-plan.csv")))
            {
                plan.WriteLine("index,type,side,lane,scheduledSeconds,attackers,defenders");
                for (int index = 0; index < match.Events.PendingEvents.Count; index++)
                    WriteEvent(plan, index, match.Events.PendingEvents[index]);
            }

            using var events = File.CreateText(Path.Combine(directory, "active-events.csv"));
            events.WriteLine("tick,type,side,lane,scheduledSeconds,attackers,defenders");
            using var heroes = File.CreateText(Path.Combine(directory, "opening-heroes.csv"));
            heroes.WriteLine("tick,side,position,x,y,targetX,targetY");
            using var totals = File.CreateText(Path.Combine(directory, "trace.csv"));
            totals.NewLine = "\n";
            totals.WriteLine("tick,side,kills,towers,dragons,score,nexusHp");
            WriteHeroes(heroes, match);
            do
            {
                match.AdvanceTick();
                WriteEvent(events, match.Clock.TickCount, match.Events.ActiveEvent);
                if (match.Clock.TickCount <= OpeningHeroLastTick)
                    WriteHeroes(heroes, match);
                for (int side = 0; side < 2; side++)
                {
                    // The original clock records a provisional score of 1 for both sides until the match ends.
                    int score = match.Clock.Result is not { } finish || finish.WinnerSide == side ? 1 : 0;
                    float nexusHealth = match.Battlefield.GetTower(side, LegacyMobaTowerType.Nexus).CurrentHealth;
                    totals.WriteLine(FormattableString.Invariant(
                        $"{match.Clock.TickCount},{side},{runtime.GetSide(side).Kills},{match.Battlefield.TowerKills(side)},{match.Battlefield.DragonKills(side)},{score},{nexusHealth:R}"));
                }
            } while (!match.Clock.Result.HasValue);
        }

        private static void WriteEvent(TextWriter writer, int index, LegacyMobaScheduledEvent action)
        {
            if (action == null)
            {
                writer.WriteLine(FormattableString.Invariant($"{index},,,,,,"));
                return;
            }
            writer.WriteLine(FormattableString.Invariant(
                $"{index},{action.Type},{action.AttackingSide},{action.Lane},{action.ScheduledSeconds},{EncodePositions(action.Attackers)},{EncodePositions(action.Defenders)}"));
        }

        private static string EncodePositions(IEnumerable<LegacyOpeningMobaMatchInput.Position> positions) =>
            string.Join("|", positions.Select(position => ((int)position).ToString(CultureInfo.InvariantCulture)));

        private static void WriteHeroes(TextWriter writer, LegacyMobaMatchSimulation match)
        {
            for (int side = 0; side < 2; side++)
            {
                foreach (var actor in match.Battlefield.GetPlayers(side))
                {
                    var hero = (LegacyMobaHeroActor)actor;
                    writer.WriteLine(FormattableString.Invariant(
                        $"{match.Clock.TickCount},{side},{(int)hero.Role},{hero.Position.x},{hero.Position.y},{hero.Travel.Target.x},{hero.Travel.Target.y}"));
                }
            }
        }

        private static string FirstActiveEvent(string directory) =>
            File.ReadLines(Path.Combine(directory, "active-events.csv")).Skip(1)
                .FirstOrDefault(row => row.Split(',')[1].Length != 0) ?? "none";

        private static string FirstCombatTotals(string directory)
        {
            var ticks = File.ReadLines(Path.Combine(directory, "trace.csv")).Skip(1).Select(row => row.Split(','))
                .GroupBy(fields => fields[0]);
            var initial = ticks.FirstOrDefault(tick => tick.Any(fields => fields.Skip(2).Take(3).Any(value => value != "0")));
            return initial == null ? "none" : string.Join(" / ", initial.Select(fields => string.Join(",", fields)));
        }

        private static string FirstDifference(string label, string original, string native, string file, int comparedFields)
        {
            string[] left = File.ReadAllLines(Path.Combine(original, file));
            string[] right = File.ReadAllLines(Path.Combine(native, file));
            if (left.Length < 2 || right.Length < 2 || left[0] != right[0])
                throw new InvalidDataException($"The {file} traces do not share a valid header and data.");

            int rows = Math.Min(left.Length, right.Length);
            for (int row = 1; row < rows; row++)
            {
                string[] originalCells = left[row].Split(',');
                string[] nativeCells = right[row].Split(',');
                if (originalCells.Length != nativeCells.Length || originalCells.Length < comparedFields)
                    throw new InvalidDataException($"Unexpected CSV fields in {file}, row {row + 1}.");
                if (!originalCells.Take(comparedFields).SequenceEqual(nativeCells.Take(comparedFields)))
                    return $"{label}: original [{left[row]}], native [{right[row]}]";
            }
            return left.Length != right.Length
                ? $"{label}: first {rows - 1} rows agree; original has {left.Length - 1}, native has {right.Length - 1}."
                : $"{label}: all {rows - 1} rows agree.";
        }
    }
}
