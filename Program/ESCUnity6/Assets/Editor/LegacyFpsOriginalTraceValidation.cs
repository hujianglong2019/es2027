using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using ESportsClub.Simulation;
using UnityEngine;

namespace ESportsClub.Editor
{
    internal static class LegacyFpsOriginalTraceValidation
    {
        private const string InputHeader = "seed,mapId,side,teamTemplate,tendency,slot,id,memberTemplate,aim,agility,mentality,response,tactics,overall";
        private const string TacticHeader = "side,id,power";
        private const string PlayerHeader = "tick,round,step,side,slot,x,y,hp,armor,money,primary,secondary,kills,shots,hits,defense,planted";
        private const string RoundHeader = "round,lastTick,winner,firstScore,secondScore,reason,firstTactic,secondTactic";
        private const string RandomHeader = "call,phase,kind,value,caller";
        private const string ObservedHeader = RandomHeader + ",side,slot";
        private const string StateHeader = "tick,side,slot,x,y,done,signalX,signalY,facingX,facingY,hotPoints";
        private const string QueueHeader = "tick,side,slot,x,y,moving,nextX,nextY";
        private const string MovementHeader = "tick,side,slot,x,y,destX,destY,pathIndex,pathLength,order,orders,selected,wait,target,streak,signalX,signalY,cooldown";
        private const string TimelineHeader = "tick,side,slot,event,calls";
        private const string HoldHeader = "tick,side,slot,visible,previousCall";
        private const string VisibilityHeader = "x,y,hotPoints";
        private const string OrdersHeader = "side,slot,tactic,order,kind,x,y,wait,aimX,aimY";
        private const int TickLimit = 25000;

        public static void Run()
        {
            RunFixture(RequiredDirectory("ES2027_ORIGINAL_FPS_TRACE"), RequiredDirectory("ES2027_UNITY6_FPS_TRACE"));
            Debug.Log("FPS original match trace comparison completed.");
        }

        public static void RunMatrix()
        {
            string reference = RequiredDirectory("ES2027_ORIGINAL_FPS_TRACE");
            string output = RequiredDirectory("ES2027_UNITY6_FPS_TRACE");
            if (Directory.EnumerateFileSystemEntries(output).Any())
                throw new InvalidOperationException("Use an empty output directory for the FPS matrix.");
            foreach (var (map, seed) in new[] { (1, 1729), (2, 1729), (3, 1729), (4, 1729), (5, 1729), (3, 2027) })
            {
                string name = seed == 1729 ? $"Map{map}" : $"Map{map}-{seed}";
                string target = Path.Combine(output, name);
                Directory.CreateDirectory(target);
                RunFixture(Path.Combine(reference, name), target, map, seed);
            }
            Debug.Log("FPS full-match matrix verified across five maps and two Mirage seeds.");
        }

        private static void RunFixture(string original, string output, int? expectedMap = null, int? expectedSeed = null)
        {
            if (string.Equals(original, output, StringComparison.OrdinalIgnoreCase) ||
                File.Exists(Path.Combine(output, "match-input.csv")) ||
                File.Exists(Path.Combine(output, "trace.csv")))
                throw new InvalidOperationException("Use separate original and Unity 6 trace directories.");

            var starters = ReadCsv(original, "match-input.csv", InputHeader);
            if (starters.Length != 10)
                throw new InvalidDataException("The original trace must contain ten starters and their effective abilities.");
            int seed = Number(starters[0][0]), mapId = Number(starters[0][1]);
            if (expectedMap.HasValue && (mapId != expectedMap || seed != expectedSeed))
                throw new InvalidDataException($"Wrong original fixture in {Path.GetFileName(original)}.");
            if (starters.Any(row => Number(row[0]) != seed || Number(row[1]) != mapId))
                throw new InvalidDataException("The original starters must share one match seed and map.");
            var teams = starters.GroupBy(row => Number(row[2])).OrderBy(group => group.Key)
                .Select(group => group.OrderBy(row => Number(row[5])).ToArray()).ToArray();
            if (teams.Length != 2 || teams.Any(team => !team.Select(row => Number(row[5])).SequenceEqual(Enumerable.Range(0, 5)) ||
                team.Any(row => row[4] != team[0][4])) || !teams.Select(team => Number(team[0][2])).SequenceEqual(new[] { 0, 1 }))
                throw new InvalidDataException("Both original teams must have five distinct slots and one purchase tendency.");
            LegacyFpsStarter[] Lineup(string[][] team) => team.Select(row => new LegacyFpsStarter(Number(row[6]), "",
                row.Skip(8).Take(5).Select(Real).ToArray(), Real(row[13]))).ToArray();
            var ratings = ReadCsv(original, "tactics.csv", TacticHeader)
                .Select(row => new LegacyFpsTacticRating(Number(row[0]), Number(row[1]), Real(row[2]))).ToArray();
            var rules = Environment.GetEnvironmentVariable("ES2027_UNITY6_FPS_RULES") switch
            {
                "14" => LegacyFpsRulesVersion.V14,
                "15" => LegacyFpsRulesVersion.V15,
                "16" => LegacyFpsRulesVersion.V16,
                "17" => LegacyFpsRulesVersion.V17,
                "18" => LegacyFpsRulesVersion.V18,
                null or "" or "19" => LegacyFpsRulesVersion.V19,
                _ => throw new InvalidDataException("Unsupported FPS comparison version.")
            };
            LegacyFpsMatchInput Input(LegacyFpsRulesVersion version) => new LegacyFpsMatchInput(seed, Lineup(teams[0]), Lineup(teams[1]), mapId: mapId, tacticRatings: ratings,
                firstOnDefense: true, rules: version,
                firstForceBuyTendency: Number(teams[0][0][4]), secondForceBuyTendency: Number(teams[1][0][4]));
            if (expectedMap.HasValue && rules < LegacyFpsRulesVersion.V18)
                throw new InvalidDataException("Full-match validation requires V18 or newer.");
            bool mirage = seed == 1729 && mapId == 3;
            string control = null;
            if (mirage && rules >= LegacyFpsRulesVersion.V16)
            {
                control = Path.Combine(output, "V15-control");
                if (Directory.Exists(control))
                    throw new InvalidOperationException("Use a fresh trace output directory.");
                Directory.CreateDirectory(control);
                Trace(Input(LegacyFpsRulesVersion.V15), control);
            }
            Trace(Input(rules), output);
            // Keep both reports even when one of the acceptance checks fails.
            var failures = new List<Exception>();
            void Check(string directory, bool verifyOpening, bool verifyOrders)
            {
                try
                {
                    Compare(original, directory, verifyOpening, verifyOrders, verifyOrders && rules >= LegacyFpsRulesVersion.V17,
                        directory == output && rules >= LegacyFpsRulesVersion.V18, directory == output && rules >= LegacyFpsRulesVersion.V19);
                }
                catch (Exception error) when (error is InvalidOperationException or InvalidDataException)
                {
                    failures.Add(new InvalidOperationException($"Trace comparison failed in {Path.GetFileName(directory)}.", error));
                }
            }
            if (control != null)
                Check(control, true, false);
            Check(output, mirage && rules >= LegacyFpsRulesVersion.V15, mirage && rules >= LegacyFpsRulesVersion.V16);
            if (failures.Count != 0)
                throw new AggregateException(failures);
        }

        internal static void Trace(LegacyFpsMatchInput input, string output)
        {
            var simulation = new LegacyFpsMatchSimulation(input);
            var optionsMethod = typeof(LegacyFpsBattlefield).GetMethod("GetTacticOptions", BindingFlags.Instance | BindingFlags.NonPublic);
            var offense = (IReadOnlyList<LegacyFpsTacticOption>)optionsMethod.Invoke(simulation.Battlefield, new object[] { false });
            var defense = (IReadOnlyList<LegacyFpsTacticOption>)optionsMethod.Invoke(simulation.Battlefield, new object[] { true });
            int TacticId(bool isDefense, string name) => (isDefense ? defense : offense).First(option => option.Name == name).Id;
            using var trace = new StreamWriter(Path.Combine(output, "trace.csv"));
            using var rounds = new StreamWriter(Path.Combine(output, "rounds.csv"));
            trace.WriteLine(PlayerHeader);
            rounds.WriteLine(RoundHeader);
            using var samples = new StreamWriter(Path.Combine(output, "opening-samples.csv"));
            using var movement = new StreamWriter(Path.Combine(output, "opening-movement.csv"));
            using var state = new StreamWriter(Path.Combine(output, "opening-state.csv"));
            using var queue = new StreamWriter(Path.Combine(output, "opening-queue.csv"));
            queue.WriteLine(QueueHeader);
            state.WriteLine(StateHeader);
            using var holds = new StreamWriter(Path.Combine(output, "opening-holds.csv"));
            holds.WriteLine(HoldHeader);
            samples.WriteLine(ObservedHeader);
            movement.WriteLine(MovementHeader);
            int calls = 0;
            using var signals = new StreamWriter(Path.Combine(output, "opening-signals.csv"));
            signals.WriteLine(SignalHeader);
            // Preserve callback order even when several decisions consume no random sample.
            using var timeline = new StreamWriter(Path.Combine(output, "opening-timeline.csv"));
            timeline.WriteLine(TimelineHeader);
            simulation.OpeningOrder = (tick, side, slot, action) =>
                timeline.WriteLine($"{tick},{side},{slot},{action},{calls}");
            simulation.OpeningSignal = row =>
            {
                signals.WriteLine($"{row},{calls}");
                timeline.WriteLine($"{string.Join(",", row.Split(',').Take(4))},{calls}");
            };
            simulation.OpeningHold = (tick, side, slot, count) =>
            {
                holds.WriteLine(FormattableString.Invariant($"{tick},{side},{slot},{count},{calls}"));
                timeline.WriteLine($"{tick},{side},{slot},hold-{count},{calls}");
            };
            simulation.OpeningSample = (tick, kind, value, caller, side, slot) =>
            {
                string phase = tick == 0 ? "round-init" : $"tick-{tick}";
                timeline.WriteLine($"{tick},{side},{slot},{caller},{calls + 1}");
                samples.WriteLine(FormattableString.Invariant($"{++calls},{phase},{kind},{value:R},{caller},{side},{slot}"));
            };
            int settledRounds = 0;
            for (int tick = 1; tick <= TickLimit; tick++)
            {
                simulation.AdvanceTick();
                if (tick == 1)
                {
                    using var orders = new StreamWriter(Path.Combine(output, "opening-orders.csv"));
                    orders.WriteLine(OrdersHeader);
                    simulation.WriteOpeningOrders(orders);
                }
                var frame = simulation.Capture();
                if (settledRounds == 0)
                {
                    simulation.WriteOpeningMovement(movement);
                    simulation.WriteOpeningState(state);
                    simulation.WriteOpeningQueue(queue);
                    if (frame.LastRound != null)
                    {
                        simulation.OpeningSample = null;
                        simulation.OpeningHold = null;
                        simulation.OpeningOrder = null;
                        simulation.OpeningSignal = null;
                    }
                }
                foreach (var player in frame.Players)
                    trace.WriteLine(FormattableString.Invariant($"{tick},{frame.Round},{frame.RoundTick},{player.Side},{player.Slot},{player.X},{player.Y},{player.Health},{player.ArmorStat},{player.Money},{player.PrimaryWeapon},{player.SecondaryWeapon},{player.Kills},{player.Shots},{player.Hits},{((player.Side == 0) == frame.FirstOnDefense ? 1 : 0)},{(frame.BombPlanted ? 1 : 0)}"));
                if (frame.LastRound is { } result && result.Round > settledRounds)
                {
                    settledRounds = result.Round;
                    rounds.WriteLine(FormattableString.Invariant($"{result.Round},{tick},{result.WinnerSide},{result.FirstScore},{result.SecondScore},{result.Reason},{TacticId(frame.FirstOnDefense, frame.FirstTactic)},{TacticId(!frame.FirstOnDefense, frame.SecondTactic)}"));
                }
                if (frame.WinnerSide.HasValue)
                {
                    // Populate the complete visibility table only after the game has finished.
                    using var visibility = new StreamWriter(Path.Combine(output, "opening-visibility.csv"));
                    visibility.WriteLine(VisibilityHeader);
                    simulation.WriteOpeningVisibility(visibility);
                    return;
                }
            }
            throw new InvalidOperationException("The Unity 6 FPS match did not settle within the tick limit.");
        }

        private static void Compare(string original, string output, bool verifyOpening, bool verifyOrders,
            bool parallelActions, bool fullMatch, bool replanEachStep)
        {
            var originalRows = ReadCsv(original, "trace.csv", PlayerHeader);
            var migratedRows = ReadCsv(output, "trace.csv", PlayerHeader);
            var originalRounds = ReadCsv(original, "rounds.csv", RoundHeader);
            var migratedRounds = ReadCsv(output, "rounds.csv", RoundHeader);
            if (originalRows.Length == 0 || migratedRows.Length == 0 || originalRounds.Length == 0 || migratedRounds.Length == 0)
                throw new InvalidDataException("Both engines must produce a complete match trace.");
            var opening = originalRows.Where(row => row[1] == "1").Zip(migratedRows.Where(row => row[1] == "1"), (left, right) =>
            {
                if (!left.Take(5).SequenceEqual(right.Take(5)))
                    throw new InvalidDataException("The opening rows must align by round tick, team and slot.");
                return (original: left, migrated: right);
            }).ToArray();

            using var comparison = new StreamWriter(Path.Combine(output, "comparison.txt"));
            Write($"Rule comparison: {Path.GetFileName(output)}.");
            Write($"Original {EndSummary(originalRounds[^1])}");
            Write($"Unity 6  {EndSummary(migratedRounds[^1])}");
            Write($"Opening tactics CT/T: original {originalRounds[0][6]}/{originalRounds[0][7]}, Unity 6 {migratedRounds[0][6]}/{migratedRounds[0][7]}.");
            if (fullMatch)
            {
                CheckAllRows("player", originalRows, migratedRows);
                CheckAllRows("round", originalRounds, migratedRounds);

                void CheckAllRows(string kind, string[][] expected, string[][] actual)
                {
                    int prefix = 0;
                    while (prefix < expected.Length && prefix < actual.Length && expected[prefix].SequenceEqual(actual[prefix]))
                        prefix++;
                    Write($"Full match {kind} rows: {prefix}/{expected.Length} exact, {actual.Length} observed.");
                    if (prefix == expected.Length && prefix == actual.Length)
                        return;
                    string Row(string[][] rows) => prefix < rows.Length ? string.Join(",", rows[prefix]) : "<end>";
                    throw new InvalidOperationException($"Original {kind} row {prefix + 1} [{Row(expected)}] != Unity 6 [{Row(actual)}].");
                }
            }
            Write($"Opening observations compared: {opening.Length}.");
            int firstTickMatches = opening.Take(10).Count(row => row.original.SequenceEqual(row.migrated));
            Write($"First tick exact rows: {firstTickMatches}/10.");
            int secondTickMatches = opening.Skip(10).Take(10).Count(row => row.original.SequenceEqual(row.migrated));
            Write($"Second tick exact rows: {secondTickMatches}/10.");
            int matchingOpeningRows = opening.TakeWhile(row => row.original.SequenceEqual(row.migrated)).Count();
            Write($"Exact opening prefix: {matchingOpeningRows} starter rows.");
            foreach (var (label, columns) in new[] { ("position", new[] { 5, 6 }), ("equipment and cash", new[] { 8, 9, 10, 11 }),
                ("health", new[] { 7 }), ("fire and hit totals", new[] { 13, 14 }), ("kill totals", new[] { 12 }), ("objective state", new[] { 16 }) })
            {
                var difference = opening.FirstOrDefault(row => columns.Any(index => row.original[index] != row.migrated[index]));
                if (difference.original == null)
                {
                    Write($"Opening {label}: matched on all aligned rows.");
                    continue;
                }
                string Values(string[] row) => string.Join("/", columns.Select(index => row[index]));
                var from = difference.original;
                Write($"Opening {label}: first difference at tick {from[0]}, side {from[3]}, slot {from[4]}, original {Values(from)}, Unity 6 {Values(difference.migrated)}.");
            }
            Write($"First shot: original {FirstTick(originalRows, 13)}, Unity 6 {FirstTick(migratedRows, 13)}.");
            Write($"First kill: original {FirstTick(originalRows, 12)}, Unity 6 {FirstTick(migratedRows, 12)}.");
            Write($"First round: original {EndSummary(originalRounds[0])}, Unity 6 {EndSummary(migratedRounds[0])}.");
            CompareOrders(original, output, Write);
            CompareState(original, output, Write);
            // The archived trace has positions but no queue. Show the lead-in without
            // treating a later tile as evidence of what the original had queued.
            var divergences = opening.Where(pair => pair.original[5] != pair.migrated[5] ||
                pair.original[6] != pair.migrated[6]).Select(pair => pair.original)
                .GroupBy(row => (row[3], row[4])).Select(group => group.First()).ToArray();
            var queues = ReadCsv(output, "opening-queue.csv", QueueHeader).ToLookup(row => (row[1], row[2]));
            foreach (var divergence in divergences)
            {
                int tick = Number(divergence[2]);
                var queue = queues[(divergence[3], divergence[4])].ToDictionary(row => row[0]);
                var actor = opening.Where(pair => pair.original[3] == divergence[3] &&
                    pair.original[4] == divergence[4]).ToArray();
                var before = actor.SingleOrDefault(pair => Number(pair.original[2]) == tick - 1);
                if (before.original != null && Number(before.original[7]) > 0 && Number(before.migrated[7]) > 0)
                {
                    string Departure(IEnumerable<string[]> frames)
                    {
                        int last = tick - 1;
                        foreach (var frame in frames.Where(frame => Number(frame[2]) >= tick))
                        {
                            if (Number(frame[2]) != last + 1)
                                throw new InvalidDataException("Missing step in opening displacement comparison.");
                            if (Number(frame[7]) <= 0)
                                return $"dead at {frame[2]}";
                            if (frame[5] != before.original[5] || frame[6] != before.original[6])
                                return $"{frame[2]} to {frame[5]}/{frame[6]}";
                            last++;
                        }
                        return $"stationary through {last}";
                    }
                    Write($"First departure {divergence[3]}/{divergence[4]} from {before.original[5]}/{before.original[6]}: " +
                        $"original {Departure(actor.Select(pair => pair.original))}, Unity 6 {Departure(actor.Select(pair => pair.migrated))}.");
                }
                foreach (var (left, right) in opening.Where(pair => pair.original[3] == divergence[3] &&
                    pair.original[4] == divergence[4] && Math.Abs(Number(pair.original[2]) - tick) <= 3))
                {
                    string next = queue.TryGetValue(left[2], out var row) && row[5] == "1"
                        ? $"{row[6]}/{row[7]}" : "-";
                    Write($"Position {left[2]}/{left[3]}/{left[4]}: original {left[5]}/{left[6]}, Unity 6 {right[5]}/{right[6]}, moving next {next}.");
                }
            }
            CompareMovementQueue(original, output, Write);
            var events = ReadCsv(output, "opening-timeline.csv", TimelineHeader);
            if (verifyOrders)
            {
                CheckOrderTimeline(output, events);
                CheckWaypointWaits(output, events, originalRows, Write, parallelActions);
                CheckHoldResponses(events, Write);
                CheckTargetPhases(events, migratedRows, Write, parallelActions);
            }
            foreach (var first in divergences.Take(1))
            {
                int end = Number(first[2]);
                foreach (var group in events.Where(row => Number(row[0]) >= end - 3 && Number(row[0]) <= end)
                    .GroupBy(row => row[0]))
                    Write($"Decision order tick {group.Key} (side/slot event @ cumulative calls): " +
                        string.Join(" | ", group.Select(row => $"{row[1]}/{row[2]} {row[3]}@{row[4]}")));
            }
            if (verifyOpening || File.Exists(Path.Combine(original, "opening-random.csv")))
                CompareSamples(original, output, Write, verifyOpening, verifyOrders, parallelActions, replanEachStep);
            if (parallelActions && (matchingOpeningRows < 300 || opening.Length < 300))
                throw new InvalidOperationException("Parallel movement and combat must reproduce the first 30 complete Mirage ticks.");
            if (verifyOrders && (matchingOpeningRows < 230 || opening.Length < 260 ||
                opening.Take(260).Any(row => row.original[5] != row.migrated[5] || row.original[6] != row.migrated[6])))
                throw new InvalidOperationException("Mirage action timing must preserve the first 23 ticks and positions through tick 26.");
            if (verifyOpening && (matchingOpeningRows < 220 ||
                originalRounds[0][6] != migratedRounds[0][6] || originalRounds[0][7] != migratedRounds[0][7]))
                throw new InvalidOperationException("The Mirage reference must reproduce both opening tactics and the first 22 ticks.");

            void Write(string line)
            {
                comparison.WriteLine(line);
                Debug.Log("FPS trace " + line);
            }
        }

        // MoveTactic consumes at most one selected action per update. The following action
        // may be selected in that same update, but even a zero-wait aim cannot finish then.
        private static void CheckOrderTimeline(string output, string[][] events)
        {
            var orders = ReadCsv(output, "opening-orders.csv", OrdersHeader).ToLookup(row => (row[0], row[1]));
            var transitions = events.Where(row => row[3] is "select" or "advance" or "complete")
                .ToLookup(row => (row[1], row[2]));
            if (!transitions.Any() || transitions.Any(group => !orders.Contains(group.Key)))
                throw new InvalidDataException("Missing or unknown opening tactic actor.");
            foreach (var actor in transitions)
            {
                int length = orders[actor.Key].Count();
                int selected = 0, started = -1, advanced = -1;
                foreach (var row in actor)
                {
                    int tick = Number(row[0]);
                    if (row[3] == "select")
                    {
                        if (selected >= length || started >= 0 || selected > 0 && advanced != tick)
                            throw new InvalidDataException($"Unexpected tactic selection for {actor.Key} at tick {tick}.");
                        selected++;
                        started = tick;
                        advanced = -1;
                    }
                    else
                    {
                        if (started < 0 || tick <= started || (row[3] == "complete") != (selected == length))
                            throw new InvalidDataException($"Invalid tactic transition for {actor.Key} at tick {tick}.");
                        started = -1;
                        if (row[3] == "advance")
                            advanced = tick;
                    }
                }
                // A player can die or finish the round with an action still pending.
                if (advanced >= 0)
                    throw new InvalidDataException($"Missing next tactic action for {actor.Key} at tick {advanced}.");
            }
        }

        // Timeline order disambiguates a signal arriving before the receiver acts from
        // one sent after its hold. End-of-tick coordinates cannot establish that order.
        private static void CheckHoldResponses(string[][] events, Action<string> write)
        {
            foreach (var actor in events.GroupBy(row => (row[1], row[2])))
            {
                string released = null, lastHold = null, accepted = null, queued = null;
                string[] source = null;
                foreach (var row in actor)
                {
                    string action = row[3];
                    string stamp = $"{row[0]}@{row[4]}";
                    if (action.StartsWith("hold-", StringComparison.Ordinal))
                    {
                        if (source == null || source[0] != row[0] || source[4] != row[4])
                            throw new InvalidDataException($"Hotspot source mismatch for {actor.Key} at {stamp}.");
                        lastHold = $"{source[3]} {stamp} visible {action.Substring(5)}";
                        source = null;
                        continue;
                    }
                    if (source != null)
                        throw new InvalidDataException($"Interrupted hotspot choice for {actor.Key} at {stamp}.");
                    if (action.StartsWith("face-", StringComparison.Ordinal))
                        source = row;
                    else if (action == "complete")
                        released = stamp;
                    else if (action == "accepted")
                    {
                        write($"Signal accepted {actor.Key} (tick@calls): release {released ?? "-"}, " +
                            $"last hotspot {lastHold ?? "-"}, accepted {stamp}, replaced {accepted ?? "-"}.");
                        accepted = stamp;
                        queued = null;
                    }
                    else if (action == "queued")
                        queued = stamp;
                    else if (action is "moved" or "arrived" or "unreachable")
                    {
                        if (accepted != null)
                            write($"Signal response {actor.Key} (tick@calls): accepted {accepted}, " +
                                $"queued {queued ?? "-"}, {action} {stamp}.");
                        accepted = queued = null;
                    }
                }
                if (source != null)
                    throw new InvalidDataException($"Missing final hotspot choice for {actor.Key}.");
            }
        }

        // Use the behavior target, not the combat target selected after everyone moved.
        // V16 waits for a free behavior update. In V17 the separate MoveTactic
        // task advances on the current tile even when Move is blocked by combat.
        private static void CheckWaypointWaits(string output, string[][] events, string[][] original,
            Action<string> write, bool parallelActions)
        {
            var orders = ReadCsv(output, "opening-orders.csv", OrdersHeader)
                .ToDictionary(row => (row[0], row[1], row[3]));
            var frames = ReadCsv(output, "opening-movement.csv", MovementHeader)
                .ToDictionary(row => (Number(row[0]), row[1], row[2]));
            var reference = original.Where(row => row[1] == "1")
                .ToDictionary(row => (Number(row[2]), row[3], row[4]));
            foreach (var action in events.Where(row => row[3].StartsWith("behavior-", StringComparison.Ordinal)))
            {
                int tick = Number(action[0]);
                var key = (tick, action[1], action[2]);
                if (!frames.TryGetValue((tick - 1, action[1], action[2]), out var before) ||
                    !frames.TryGetValue(key, out var after) || !bool.TryParse(before[11], out bool selected) ||
                    !bool.TryParse(after[11], out bool nextSelected))
                    throw new InvalidDataException($"Missing waypoint state at {key}.");
                if (nextSelected && (!selected || before[9] != after[9]) &&
                    (!orders.TryGetValue((action[1], action[2], after[9]), out var next) || after[12] != next[7]))
                    throw new InvalidDataException($"Selected waypoint must retain its full wait at {key}.");
                if (!selected)
                    continue;
                if (!orders.TryGetValue((action[1], action[2], before[9]), out var order))
                    throw new InvalidDataException($"Missing selected waypoint at {key}.");
                bool atWaypoint = before[3] == order[5] && before[4] == order[6];
                int remaining = Number(before[12]);
                bool free = action[3] == "behavior--1";
                bool advance = free || parallelActions;
                if (atWaypoint && advance && remaining <= 0)
                {
                    if (Number(after[9]) != Number(before[9]) + 1)
                        throw new InvalidDataException($"Waypoint not released at {key}.");
                    if (after[9] == after[10])
                    {
                        // The archive records positions, not which action was active. Compare
                        // continuous occupancy only while the original actor is alive.
                        int first = tick, last = tick - 1;
                        bool Occupied(int step) => reference.TryGetValue((step, action[1], action[2]), out var row) &&
                            Number(row[7]) > 0 && row[5] == before[3] && row[6] == before[4];
                        if (Occupied(tick - 1))
                        {
                            while (Occupied(first - 1))
                                first--;
                            while (Occupied(last + 1))
                                last++;
                        }
                        string presence = last >= first ? $"{first}..{last}" : "no aligned living actor";
                        write($"Final waypoint released at {key} on {before[3]}/{before[4]}, configured wait {order[7]}, " +
                            $"end position {after[3]}/{after[4]}, signal {after[15]}/{after[16]}, original occupancy {presence}.");
                    }
                }
                else if (atWaypoint || !free || before[9] == after[9])
                {
                    int expected = atWaypoint && advance ? remaining - 1 : remaining;
                    if (!nextSelected || before[9] != after[9] || Number(after[12]) != expected)
                        throw new InvalidDataException($"Waypoint wait changed incorrectly at {key}.");
                }
            }
        }

        private static void CompareOrders(string original, string output, Action<string> write)
        {
            const string file = "opening-orders.csv";
            string Key(string[] row) => string.Join("/", row.Take(4));
            var orders = ReadCsv(output, file, OrdersHeader).ToDictionary(Key);
            if (orders.Values.Select(row => (row[0], row[1])).Distinct().Count() != 10)
                throw new InvalidDataException("Expected one opening route per starter.");
            if (!File.Exists(Path.Combine(original, file)))
                return;
            var source = ReadCsv(original, file, OrdersHeader).ToDictionary(Key);
            foreach (var pair in source)
            {
                var row = pair.Value;
                if (!orders.TryGetValue(pair.Key, out var migrated) || !row.Take(8).SequenceEqual(migrated.Take(8)))
                    write($"Opening route differs at side/slot/tactic/order {pair.Key}.");
                if (row[4] == "1")
                    write($"Original aim {pair.Key}: {row[5]}/{row[6]} to {row[8]}/{row[9]}.");
            }
            foreach (string extra in orders.Keys.Except(source.Keys))
                write($"Additional Unity 6 order {extra}.");
        }

        private static void CompareState(string original, string output, Action<string> write)
        {
            const string file = "opening-state.csv";
            var rows = ReadCsv(output, file, StateHeader);
            string Key(string[] row) => string.Join("/", row.Take(3));
            var observed = rows.ToDictionary(Key);
            CompareVisibility(original, output, rows, write);
            foreach (var group in rows.Where(row => row[5] == "1").GroupBy(row => row[1] + "/" + row[2]))
            {
                var row = group.First();
                write($"First completed orders (tick/side/slot) {Key(row)}, tile {row[3]}/{row[4]}, visible hotspots [{row[10]}], signal [{row[6]}/{row[7]}].");
            }
            // Archived captures predate this optional sidecar. Never modify the reference.
            if (!File.Exists(Path.Combine(original, file)))
                return;
            var reference = ReadCsv(original, file, StateHeader);
            foreach (var column in new[] { 5, 6, 7, 8, 9, 10 })
            {
                foreach (var row in reference)
                {
                    if (!observed.TryGetValue(Key(row), out var actual) || row[3] != actual[3] || row[4] != actual[4] ||
                        row[column] == actual[column])
                        continue;
                    write($"First same-tile {StateHeader.Split(',')[column]} difference at {Key(row)}: original [{row[column]}], Unity 6 [{actual[column]}].");
                    break;
                }
            }
        }

        private static void CompareVisibility(string original, string output, string[][] states, Action<string> write)
        {
            const string file = "opening-visibility.csv";
            Dictionary<string, string> Read(string directory) => ReadCsv(directory, file, VisibilityHeader)
                .ToDictionary(row => row[0] + "/" + row[1], row => row[2]);
            var actual = Read(output);
            foreach (var state in states)
                if (!actual.TryGetValue(state[3] + "/" + state[4], out string points) || points != state[10])
                    throw new InvalidDataException("Opening player visibility disagrees with the battlefield.");
            foreach (var hold in ReadCsv(output, "opening-holds.csv", HoldHeader, allowEmpty: true)
                .Where(row => Number(row[3]) == 0).GroupBy(row => row[1] + "/" + row[2]))
                write($"First hold without a hotspot for {hold.Key}: tick {hold.First()[0]}.");
            if (!File.Exists(Path.Combine(original, file)))
            {
                write($"Visibility: {actual.Count} Unity 6 walkable tiles. Original tile table unavailable.");
                return;
            }
            var expected = Read(original);
            var changed = expected.Keys.Intersect(actual.Keys).Where(tile => expected[tile] != actual[tile]).ToArray();
            var missing = expected.Keys.Except(actual.Keys).ToArray();
            var extra = actual.Keys.Except(expected.Keys).ToArray();
            write($"Visibility: missing tiles {missing.Length}, extra tiles {extra.Length}, different ordered lists {changed.Length}.");
            foreach (string tile in missing.Concat(extra).Concat(changed).Take(8))
                write($"Tile {tile}: original [{(expected.TryGetValue(tile, out string left) ? left : "blocked")}], Unity 6 [{(actual.TryGetValue(tile, out string right) ? right : "blocked")}].");
        }

        private static void CompareMovementQueue(string original, string output, Action<string> write)
        {
            const string file = "opening-queue.csv";
            if (!File.Exists(Path.Combine(original, file)))
                return;
            string Key(string[] row) => string.Join("/", row.Take(3));
            var observed = ReadCsv(output, file, QueueHeader).ToDictionary(Key);
            var reported = new HashSet<string>();
            foreach (var source in ReadCsv(original, file, QueueHeader))
            {
                if (!observed.TryGetValue(Key(source), out var row) || source[3] != row[3] || source[4] != row[4])
                    continue;
                // An idle original player may still hold an obsolete next position.
                if (source[5] == row[5] && (row[5] == "0" || source[6] == row[6] && source[7] == row[7]))
                    continue;
                if (reported.Add(source[1] + "/" + source[2]))
                    write($"First movement queue difference at {Key(source)} on {row[3]}/{row[4]} (moving,nextX,nextY): " +
                        $"original {string.Join(",", source.Skip(5))}, Unity 6 {string.Join(",", row.Skip(5))}.");
            }
        }

        private const string SignalHeader = "tick,side,slot,decision,x,y,originX,originY,order,orders,cooldown,pathIndex,chance,previousCall";

        // CSPlayerStimulation values from the original enum. The migrated bomb action
        // combines both objectives. Never conflate a nearest-only call with a broadcast.
        private static string SignalKind(string value) => value switch
        {
            "1" => "Move", "2" => "Combat", "10003" => "TacticCombat",
            "10001" or "10002" => "BombAction",
            _ => throw new InvalidDataException($"Unknown original signal {value}.")
        };

        // The original capture stops at 80 samples, potentially halfway through a tick.
        // Do not assign missing or repeated draws to a player by their ordinal alone.
        private static bool CompareSignalActors(string original, string[][] expected, string[][] signals, Action<string> write)
        {
            const string file = "opening-signal-actors.csv";
            if (!File.Exists(Path.Combine(original, file)))
                return false;
            var actors = ReadCsv(original, file, "call,phase,side,slot,x,y,originX,originY,kind,chance", allowEmpty: true);
            var samples = expected.Where(row => row[4] == "CSPlayer.StimulatePlayer").ToArray();
            const string attempts = "opening-signal-attempts.csv";
            if (File.Exists(Path.Combine(original, attempts)))
                CompareSignalAttempts(original, expected, signals, actors, write);
            if (actors.Length != samples.Length)
                throw new InvalidDataException("Original signal receiver count differs from its random trace.");
            string Key(string[] actor) => $"{actor[1]} {SignalKind(actor[8])} {actor[2]}/{actor[3]} from {actor[6]}/{actor[7]}";
            var sources = actors.ToLookup(Key);
            // CompareSamples has already checked the synchronous entry/outcome pairs.
            var migrated = signals.Select((row, i) => (row, i))
                .Where(pair => pair.row[3] is "Combat" or "TacticCombat" or "BombAction")
                .ToLookup(pair => $"tick-{pair.row[0]} {pair.row[3]} {pair.row[1]}/{pair.row[2]} from {pair.row[6]}/{pair.row[7]}",
                    pair => signals[pair.i + 1]);
            for (int index = 0; index < actors.Length; index++)
            {
                var actor = actors[index];
                var sample = samples[index];
                float chance = Real(actor[9]);
                if (actor[0] != sample[0] || actor[1] != sample[1] || sample[2] != "NextDouble" ||
                    (uint)Number(actor[2]) >= 2 || (uint)Number(actor[3]) >= 5 || !float.IsFinite(chance))
                    throw new InvalidDataException("Invalid original signal receiver or sample identity.");
                string key = Key(actor);
                bool pass = (float)double.Parse(sample[3], CultureInfo.InvariantCulture) <= chance;
                string comparison = "no unique counterpart";
                if (sources[key].Count() == 1 && migrated[key].Count() == 1)
                {
                    var row = migrated[key].Single();
                    comparison = row[3] is "accepted" or "miss"
                        ? $"Unity 6 call {row[13]} at {row[4]}/{row[5]}, chance {row[12]}, {row[3]}"
                        : $"Unity 6 skipped before draw at {row[4]}/{row[5]}, {row[3]}, order {row[8]}/{row[9]}, cooldown {row[10]}";
                }
                write($"Signal receiver {key}: original call {actor[0]} at {actor[4]}/{actor[5]}, kind {actor[8]}, " +
                    $"value {sample[3]}, chance {actor[9]}, threshold {(pass ? "passed" : "missed")}. {comparison}.");
            }
            foreach (var group in migrated)
            {
                string phase = "tick-" + group.First()[0];
                if (phase != expected[^1][1] && samples.Any(row => row[1] == phase) && !sources.Contains(group.Key) &&
                    group.Any(row => row[3] is "accepted" or "miss"))
                    write($"Additional Unity 6 receiver {group.Key}.");
            }
            return true;
        }

        private static void CompareSignalAttempts(string original, string[][] expected, string[][] signals,
            string[][] actors, Action<string> write)
        {
            var entries = ReadCsv(original, "opening-signal-attempts.csv",
                "previousCall,phase,side,slot,x,y,originX,originY,kind,chance,drawCall", allowEmpty: true);
            int next = 0, previous = -1;
            foreach (var entry in entries)
            {
                int before = Number(entry[0]);
                if (before < previous || (uint)before >= expected.Length || (uint)Number(entry[2]) >= 2 ||
                    (uint)Number(entry[3]) >= 5 || !float.IsFinite(Real(entry[9])))
                    throw new InvalidDataException("Invalid original signal attempt.");
                previous = before;
                if (entry[10] == "0")
                    continue;
                if (next >= actors.Length || Number(entry[10]) != before + 1 || actors[next][0] != entry[10] ||
                    !entry.Skip(1).Take(9).SequenceEqual(actors[next].Skip(1)))
                    throw new InvalidDataException("Original signal draw does not match its receiver at entry.");
                next++;
            }
            if (next != actors.Length)
                throw new InvalidDataException("Missing original signal entry.");
            if (!expected[^1][1].StartsWith("tick-", StringComparison.Ordinal))
                return;
            int limit = Number(expected[^1][1].Substring(5));
            var source = entries.ToLookup(row => row[1]);
            var actual = signals.Select((row, i) => (row, i))
                .Where(pair => pair.row[3] is "Combat" or "TacticCombat" or "BombAction")
                .ToLookup(pair => "tick-" + pair.row[0]);
            // Compare ordered attempts, including repeated origins. A skipped draw alone
            // does not identify which original eligibility check returned early.
            foreach (string phase in source.Select(g => g.Key).Union(actual.Select(g => g.Key)))
            {
                if (!phase.StartsWith("tick-", StringComparison.Ordinal) || Number(phase.Substring(5)) >= limit)
                    continue;
                string left = string.Join(" | ", source[phase].Select(r =>
                    $"{SignalKind(r[8])} {r[2]}/{r[3]} from {r[6]}/{r[7]} {(r[10] == "0" ? "skip" : "draw")}"));
                string right = string.Join(" | ", actual[phase].Select(pair =>
                {
                    var r = pair.row;
                    string outcome = signals[pair.i + 1][3] is "accepted" or "miss" ? "draw" : "skip";
                    return $"{r[3]} {r[1]}/{r[2]} from {r[6]}/{r[7]} {outcome}";
                }));
                if (left != right)
                    write($"Signal attempts {phase}: original [{left}], Unity 6 [{right}].");
                else
                {
                    // A matching receiver sequence can still be on opposite sides of a hold draw.
                    var referenceCalls = source[phase].Select(r => Number(r[0])).ToArray();
                    var migratedCalls = actual[phase].Select(pair => Number(pair.row[13])).ToArray();
                    if (!referenceCalls.SequenceEqual(migratedCalls))
                        write($"Signal timing {phase} [{left}]: previous calls original [{string.Join(",", referenceCalls)}], " +
                            $"Unity 6 [{string.Join(",", migratedCalls)}].");
                }
            }
        }

        // Behavior can suppress a move even when combat later selects a different target.
        // A player killed between phases has no combat decision.
        private static void CheckTargetPhases(string[][] events, string[][] trace, Action<string> write, bool parallelActions)
        {
            var firstChange = new HashSet<(string, string)>();
            var positions = trace.Where(row => row[1] == "1").ToDictionary(
                row => (Number(row[2]), row[3], row[4]), row => (row[5], row[6]));
            var alive = trace.Where(row => row[1] == "1" && Number(row[7]) > 0)
                .ToLookup(row => Number(row[2]), row => (row[3], row[4]));
            bool observed = false;
            foreach (var tick in events.GroupBy(row => row[0]))
            {
                bool fighting = false;
                var targets = new Dictionary<(string, string), int>();
                var combat = new Dictionary<(string, string), int>();
                var reactionOrder = new List<(string, string)>();
                int lastReaction = -1;
                foreach (var row in tick)
                {
                    var actor = (row[1], row[2]);
                    string action = row[3];
                    if (action.StartsWith("behavior-", StringComparison.Ordinal))
                    {
                        int target = Number(action.Substring("behavior-".Length));
                        if (fighting || target < -1 || target >= 5 || !targets.TryAdd(actor, target))
                            throw new InvalidDataException($"Invalid behavior phase at {tick.Key} for {actor}.");
                        reactionOrder.Add(actor);
                    }
                    else if (action.StartsWith("combat-", StringComparison.Ordinal))
                    {
                        fighting = true;
                        int target = Number(action.Substring("combat-".Length));
                        if (!targets.TryGetValue(actor, out int before) || target < -1 || target >= 5 ||
                            !combat.TryAdd(actor, target))
                            throw new InvalidDataException($"Invalid combat phase at {tick.Key} for {actor}.");
                        // Combat traverses the same reaction order, skipping players killed earlier in this tick.
                        int reaction = reactionOrder.IndexOf(actor);
                        if (reaction <= lastReaction)
                            throw new InvalidDataException($"Combat order changed at {tick.Key} for {actor}.");
                        lastReaction = reaction;
                        if (before != target && firstChange.Add(actor))
                            write($"First target change {actor} tick {tick.Key}: behavior {before}, combat {target} (-1 means none).");
                    }
                    else if (action == "CSPlayer.IsHitTarget")
                    {
                        if (!combat.TryGetValue(actor, out int target) || target < 0)
                            throw new InvalidDataException($"Shot without a combat target at {tick.Key} for {actor}.");
                    }
                    else if (action == "select" && tick.Key == "1")
                    {
                        if (fighting || !positions.ContainsKey((1, row[1], row[2])))
                            throw new InvalidDataException($"Unknown first tactic actor at spawn: {actor}.");
                    }
                    else if (action.StartsWith("hold-", StringComparison.Ordinal) || action is "queued" or "moved" or "select")
                    {
                        if (fighting || !targets.TryGetValue(actor, out int target))
                            throw new InvalidDataException($"Unexpected {action} outside behavior at {tick.Key} for {actor}.");
                        if (target == -1)
                            continue;
                        // In the parallel tree a stationary player can select a new action
                        // or face a hotspot in combat. A movement order may never move them.
                        int stepIndex = Number(tick.Key);
                        if (!parallelActions || action is "queued" or "moved" ||
                            !positions.TryGetValue((stepIndex - 1, row[1], row[2]), out var previous) ||
                            !positions.TryGetValue((stepIndex, row[1], row[2]), out var current) || current != previous)
                            throw new InvalidDataException($"Unexpected {action} with combat priority at {tick.Key} for {actor}.");
                    }
                }
                if (targets.Count == 0)
                    continue; // Buy and spawn do not run the behavior loop.
                observed = true;
                int step = Number(tick.Key);
                if (!targets.Keys.ToHashSet().SetEquals(alive[step - 1]) ||
                    alive[step].Any(actor => !combat.ContainsKey(actor)))
                    throw new InvalidDataException($"Incomplete behavior or combat phase at {step}.");
            }
            if (!observed)
                throw new InvalidDataException("Missing opening combat decisions.");
        }

        private static void CompareHoldAttempts(string original, string[][] expected, string[][] holds, Action<string> write)
        {
            const string file = "opening-hold-attempts.csv";
            if (!File.Exists(Path.Combine(original, file)))
                return;
            var attempts = ReadCsv(original, file, HoldHeader, allowEmpty: true);
            const string comparisons = "opening-hold-comparisons.csv";
            if (File.Exists(Path.Combine(original, comparisons)))
            {
                var checks = ReadCsv(original, comparisons, "tick,side,slot,x,y,targetX,targetY,matched,previousCall", allowEmpty: true);
                // Other actions (MoveAwaySite and MoveToC4Cover) can also choose a hotspot.
                // Require one distinct attempt per successful Hold, not the converse.
                var available = attempts.GroupBy(row => (row[0], row[1], row[2], row[4]))
                    .ToDictionary(group => group.Key, group => group.Count());
                var migrated = holds.ToLookup(row => (row[0], row[1], row[2]));
                foreach (var check in checks)
                {
                    if (Number(check[0]) <= 0 || (uint)Number(check[1]) >= 2 || (uint)Number(check[2]) >= 5 ||
                        check[7] is not ("0" or "1") || (uint)Number(check[8]) >= expected.Length ||
                        check.Skip(3).Take(4).Any(value => !float.IsFinite(Real(value))))
                        throw new InvalidDataException("Invalid original Hold comparison.");
                    var key = (check[0], check[1], check[2], check[8]);
                    if (check[7] == "1")
                    {
                        if (!available.TryGetValue(key, out int count) || count == 0)
                            throw new InvalidDataException("Matched Hold did not enter ChooseHotPoint.");
                        available[key] = count - 1;
                    }
                    var current = migrated[(check[0], check[1], check[2])];
                    write($"Original Hold tick {check[0]} actor {check[1]}/{check[2]} at {check[3]}/{check[4]} " +
                        $"target {check[5]}/{check[6]} matched {check[7]} after call {check[8]}, Unity 6 attempts {current.Count()}.");
                }
            }
            var calls = new HashSet<int>();
            foreach (var row in attempts)
            {
                int previous = Number(row[4]);
                if ((uint)previous >= expected.Length || Number(row[0]) <= 0 || (uint)Number(row[1]) >= 2 ||
                    (uint)Number(row[2]) >= 5 || Number(row[3]) < 0)
                    throw new InvalidDataException("Invalid original hold attempt.");
                if (Number(row[3]) == 0)
                    continue;
                var draw = expected[previous];
                if (!calls.Add(previous) || draw[1] != "tick-" + row[0] || draw[4] != "CSPlayer.ChooseHotPoint")
                    throw new InvalidDataException("Original nonempty hold must immediately draw a hotspot.");
            }
            if (calls.Count != expected.Count(row => row[1].StartsWith("tick-", StringComparison.Ordinal) &&
                row[4] == "CSPlayer.ChooseHotPoint"))
                throw new InvalidDataException("Missing original hold attempt.");
            // The final phase may be truncated at the capture limit. Compare completed ticks only.
            if (!expected[^1][1].StartsWith("tick-", StringComparison.Ordinal))
                return;
            int limit = Number(expected[^1][1].Substring(5));
            string Summary(IEnumerable<string[]> rows) => string.Join(" | ", rows.Select(row => $"{row[1]}/{row[2]} visible {row[3]}"));
            var source = attempts.ToLookup(row => Number(row[0]));
            var actual = holds.ToLookup(row => Number(row[0]));
            foreach (int tick in source.Select(group => group.Key).Union(actual.Select(group => group.Key)).OrderBy(t => t))
                if (tick < limit && Summary(source[tick]) != Summary(actual[tick]))
                    write($"Hold attempts tick {tick}: original [{Summary(source[tick])}], Unity 6 [{Summary(actual[tick])}].");
        }

        private static void CheckSignalSteps(string output, string[][] signals, Action<string> write, bool replanEachStep)
        {
            // A queue snapshot excludes players killed later in this tick. Movement records
            // still include them. Only compare consecutive responses to the same destination.
            var frames = ReadCsv(output, "opening-movement.csv", MovementHeader)
                .ToDictionary(row => (Number(row[0]), row[1], row[2]));
            var queue = ReadCsv(output, "opening-queue.csv", QueueHeader)
                .ToDictionary(row => (Number(row[0]), row[1], row[2]));
            foreach (var actor in signals.Where(row => row[3] is "queued" or "moved").GroupBy(row => (row[1], row[2])))
            {
                string[] prior = null;
                foreach (var step in actor)
                {
                    int tick = Number(step[0]);
                    var key = (tick, step[1], step[2]);
                    if (!frames.TryGetValue(key, out var frame) || frame[3] != step[4] || frame[4] != step[5] ||
                        frame[5] != step[6] || frame[6] != step[7] || frame[7] != step[11] ||
                        Number(frame[7]) > Number(frame[8]) || (step[3] == "queued" && Number(frame[7]) != 0) ||
                        (replanEachStep && (Number(frame[7]) != 0 || Number(frame[8]) > 1)))
                        throw new InvalidDataException($"Signal path and frame disagree at {key}.");
                    if (prior != null && Number(prior[0]) == tick - 1 && prior[6] == step[6] && prior[7] == step[7])
                    {
                        if (!queue.TryGetValue((tick - 1, step[1], step[2]), out var previous) || previous[5] != "1" ||
                            previous[6] != step[4] || previous[7] != step[5] ||
                            (!replanEachStep && Number(step[11]) != Number(prior[11]) + 1))
                            throw new InvalidDataException($"Signal response did not consume its queued tile at {key}.");
                        if (prior[3] == "queued")
                            write($"Signal first step {actor.Key}: queued at {prior[0]} on {prior[4]}/{prior[5]}, " +
                                $"entered {step[4]}/{step[5]} at {tick}, destination {step[6]}/{step[7]}.");
                    }
                    prior = step;
                }
            }
        }

        private static void CompareSamples(string original, string output, Action<string> write, bool verifyOpening, bool verifyOrders,
            bool parallelActions, bool replanEachStep)
        {
            var expected = ReadCsv(original, "opening-random.csv", RandomHeader);
            var observed = ReadCsv(output, "opening-samples.csv", ObservedHeader);
            var holds = ReadCsv(output, "opening-holds.csv", HoldHeader, allowEmpty: true);
            CompareHoldAttempts(original, expected, holds, write);
            var visible = holds.Where(row => Number(row[3]) > 0).ToArray();
            var choices = observed.Where(row => row[4] == "CSPlayer.ChooseHotPoint").ToArray();
            if (choices.Length != visible.Length || choices.Where((draw, i) =>
                Number(draw[0]) != Number(visible[i][4]) + 1 || draw[1] != "tick-" + visible[i][0] ||
                draw[2] != "Next" || draw[5] != visible[i][1] || draw[6] != visible[i][2]).Any())
                throw new InvalidDataException("Each nonempty hold must immediately draw one hotspot for the same player and tick.");
            // The archived probe has callers even when it has no actor files. Align by
            // tick and caller occurrence so an extra draw cannot shift every later tick.
            if (expected[^1][1].StartsWith("tick-", StringComparison.Ordinal))
            {
                int cutoff = Number(expected[^1][1].Substring(5));
                var reference = expected.ToLookup(r => r[1]);
                var current = observed.ToLookup(r => r[1]);
                for (int tick = 1; tick < cutoff; tick++)
                {
                    string phase = "tick-" + tick;
                    var left = reference[phase].ToArray();
                    var right = current[phase].ToArray();
                    if (left.Select(r => r[4]).SequenceEqual(right.Select(r => r[4])))
                        continue;
                    write($"Caller order {phase}: original [{string.Join(" | ", left.Select(r => $"{r[0]} {r[4]}"))}], " +
                        $"Unity 6 [{string.Join(" | ", right.Select(r => $"{r[0]} {r[4]} {r[5]}/{r[6]}"))}].");
                }
            }
            var signals = ReadCsv(output, "opening-signals.csv", SignalHeader, allowEmpty: true);
            if (verifyOrders)
                CheckSignalSteps(output, signals, write, replanEachStep);
            var draws = observed.Where(row => row[4] == "CSPlayer.StimulatePlayer").ToArray();
            // ReceiveStimulation is synchronous. Even a rejection must close its own attempt,
            // without consuming a draw or borrowing the next receiver's decision.
            for (int i = 0; i < signals.Length; i++)
            {
                var start = signals[i];
                if (start[3] is "queued" or "moved" or "arrived" or "unreachable")
                    continue;
                if (start[3] is not ("Combat" or "TacticCombat" or "BombAction") || ++i == signals.Length)
                    throw new InvalidDataException("Unpaired opening signal attempt.");
                var end = signals[i];
                bool rolled = end[3] is "accepted" or "miss";
                if (!start.Take(3).SequenceEqual(end.Take(3)) ||
                    !start.Skip(4).Take(6).SequenceEqual(end.Skip(4).Take(6)) ||
                    Number(end[13]) != Number(start[13]) + (rolled ? 1 : 0) ||
                    !rolled && end[3] is not ("busy" or "global" or "visible" or "cooldown") ||
                    start[3] == "BombAction" && !rolled && end[3] != "busy")
                    throw new InvalidDataException($"Signal receiver or decision mismatch at tick {start[0]}.");
                if (Number(start[13]) < expected.Length)
                    write($"Receiver {start[1]}/{start[2]} tick {start[0]} {start[3]} from {start[6]}/{start[7]} " +
                        $"after call {start[13]}: {end[3]}, order {start[8]}/{start[9]}, cooldown {start[10]}.");
            }
            var outcomes = signals.Where(row => row[3] is "accepted" or "miss").ToArray();
            if (draws.Length != outcomes.Length || draws.Where((draw, i) =>
                draw[0] != outcomes[i][13] || draw[2] != "NextDouble" || draw[1] != "tick-" + outcomes[i][0] ||
                draw[5] != outcomes[i][1] || draw[6] != outcomes[i][2]).Any())
                throw new InvalidDataException("Each opening signal roll must resolve once for the same player and tick.");
            // Each accepted destination remains in force until a replacement, arrival or reset.
            // Include the originating roll in the first queued step and first movement report.
            var pending = new Dictionary<(string Side, string Slot), string[]>();
            foreach (var signal in signals)
            {
                var key = (signal[1], signal[2]);
                if (signal[3] == "accepted")
                    pending[key] = signal;
                else if (signal[3] is "arrived" or "unreachable")
                    pending.Remove(key);
                else if ((signal[3] is "queued" or "moved") && pending.TryGetValue(key, out var accepted))
                {
                    if (accepted[6] != signal[6] || accepted[7] != signal[7])
                        throw new InvalidDataException("Opening movement changed signal destination without a replacement.");
                    if (Number(accepted[13]) <= expected.Length)
                        write($"Signal call {accepted[13]} to {signal[1]}/{signal[2]} at tick {accepted[0]}: " +
                            $"{signal[3]} at tick {signal[0]} on {signal[4]}/{signal[5]} toward {signal[6]}/{signal[7]}.");
                    if (signal[3] == "moved")
                        pending.Remove(key);
                }
            }
            bool hasReceivers = CompareSignalActors(original, expected, signals, write);
            var originalSignals = expected.Where(row => row[4] == "CSPlayer.StimulatePlayer" && row[2] == "NextDouble")
                .ToLookup(row => row[1]);
            var migratedSignals = draws.ToLookup(row => row[1]);
            for (int i = 0; i < outcomes.Length; i++)
            {
                var row = outcomes[i];
                float chance = float.Parse(row[12], CultureInfo.InvariantCulture);
                float sample = (float)double.Parse(draws[i][3], CultureInfo.InvariantCulture);
                if (!(chance >= 0 && chance <= 1) || (sample <= chance) != (row[3] == "accepted"))
                    throw new InvalidDataException($"Signal probability mismatch at opening call {row[13]}.");
                string phase = draws[i][1];
                // A unique sample in a complete phase is useful for diagnosis, but the old reference
                // has no receiver identity. Never feed this value back into the match or the prefix gate.
                if (hasReceivers || phase == expected[^1][1] || originalSignals[phase].Count() != 1 || migratedSignals[phase].Count() != 1)
                    continue;
                var other = originalSignals[phase].Single();
                if (other[0] == row[13] && other[3] == draws[i][3])
                    continue;
                bool alternative = (float)double.Parse(other[3], CultureInfo.InvariantCulture) <= chance;
                write($"Single signal at {phase}, Unity 6 {row[1]}/{row[2]} from {row[6]}/{row[7]}: " +
                    $"call {row[13]} value {draws[i][3]} vs chance {row[12]}, {row[3]}. " +
                    $"Original call {other[0]} value {other[3]} would {(alternative ? "pass" : "fail")} this threshold (receiver unverified).");
            }
            int prefix = 0;
            for (; prefix < expected.Length && prefix < observed.Length; prefix++)
            {
                var left = expected[prefix];
                var right = observed[prefix];
                if (!left.Take(3).SequenceEqual(right.Take(3)) || left[4] != right[4] ||
                    !double.Parse(left[3], CultureInfo.InvariantCulture).Equals(double.Parse(right[3], CultureInfo.InvariantCulture)))
                    break;
            }
            write($"Opening random prefix (phase, kind, value and source): {prefix}/{expected.Length}.");
            if (prefix < expected.Length)
            {
                string actual = prefix < observed.Length ? string.Join(",", observed[prefix]) : "end of round";
                write($"First random difference: expected {string.Join(",", expected[prefix])}, observed {actual}.");
                const string callers = "opening-callers.csv";
                if (File.Exists(Path.Combine(original, callers)))
                {
                    var chains = ReadCsv(original, callers, "call,phase,chain");
                    if (chains.Length != expected.Length || chains.Where((row, i) =>
                        row[0] != expected[i][0] || row[1] != expected[i][1]).Any())
                        throw new InvalidDataException("Original call chains do not match the random trace.");
                    write($"Original caller chain at call {expected[prefix][0]}: {chains[prefix][2]}.");
                }
                if (expected[prefix][1].StartsWith("tick-", StringComparison.Ordinal))
                {
                    int tick = Number(expected[prefix][1].Substring(5));
                    // Even the legacy capture without actor IDs can identify the last
                    // common tiles. Report every visible option, not an inferred caller.
                    if (expected[prefix][4] == "CSPlayer.ChooseHotPoint")
                    {
                        var states = ReadCsv(output, "opening-state.csv", StateHeader)
                            .Where(row => Number(row[0]) == tick && row[10].Length > 0);
                        var movementAtDraw = ReadCsv(output, "opening-movement.csv", MovementHeader)
                            .Where(row => Number(row[0]) == tick).ToDictionary(row => (row[1], row[2]));
                        var decisions = ReadCsv(output, "opening-timeline.csv", TimelineHeader)
                            .Where(row => Number(row[0]) == tick).ToLookup(row => (row[1], row[2]));
                        foreach (var state in states)
                        {
                            var step = movementAtDraw[(state[1], state[2])];
                            var sequence = decisions[(state[1], state[2])].Select(row => $"{row[3]}@{row[4]}");
                            write($"Visible hotspots after tick {tick} for Unity 6 {state[1]}/{state[2]} at {state[3]}/{state[4]}: " +
                                $"[{state[10]}], order {step[9]}/{step[10]}, wait {step[12]}, target [{step[13]}], done {state[5]}, " +
                                $"decisions [{string.Join(" | ", sequence)}].");
                        }
                    }
                    const string actors = "opening-hold-actors.csv";
                    if (File.Exists(Path.Combine(original, actors)))
                    {
                        var movement = ReadCsv(output, "opening-movement.csv", MovementHeader);
                        var actorCalls = new HashSet<int>();
                        foreach (var actor in ReadCsv(original, actors, "call,phase,side,slot,x,y,visible", allowEmpty: true))
                        {
                            int call = Number(actor[0]) - 1;
                            if ((uint)call >= expected.Length || !actorCalls.Add(call) ||
                                (uint)Number(actor[2]) > 1 || (uint)Number(actor[3]) >= 5 || expected[call][1] != actor[1] ||
                                expected[call][4] != "CSPlayer.ChooseHotPoint" || Number(actor[6]) <= 0)
                                throw new InvalidDataException("Original hold actor does not match a hotspot draw.");
                            if (actor[1] != expected[prefix][1])
                                continue;
                            write($"Original hold (call,phase,side,slot,x,y,visible): {string.Join(",", actor)}");
                            // Compare the same actor, including attempts with zero visible points.
                            // A later draw by another player is not evidence of an order delay.
                            bool SameActor(string[] row) => row[1] == actor[2] && row[2] == actor[3];
                            var attempts = holds.Where(SameActor).Where(row => Number(row[0]) >= tick).ToArray();
                            var draw = attempts.FirstOrDefault(row => Number(row[3]) > 0);
                            write($"Unity 6 {actor[2]}/{actor[3]} first hold at/after tick {tick}: " +
                                (attempts.Length == 0 ? "none in capture" : $"tick {attempts[0][0]}, visible {attempts[0][3]}") +
                                (draw == null ? ", no draw in capture." : $", draw offset {Number(draw[0]) - tick}, call {Number(draw[4]) + 1}."));
                            foreach (var step in movement.Where(SameActor).Where(row =>
                                Number(row[0]) >= tick - 2 && Number(row[0]) <= tick + 2))
                                write($"Hold actor after tick {step[0]} at {step[3]}/{step[4]}, order {step[9]}/{step[10]}, " +
                                    $"selected {step[11]}, wait {step[12]}, path {step[7]}/{step[8]}, target [{step[13]}].");
                        }
                    }
                    foreach (var row in ReadCsv(output, "opening-queue.csv", QueueHeader)
                        .Where(row => Number(row[0]) >= tick && Number(row[0]) <= tick + 2 && row[5] == "1"))
                        write($"Moving (tick,side,slot,x,y,moving,nextX,nextY): {string.Join(",", row)}");
                    foreach (var row in signals.Where(row => Number(row[0]) >= tick - 1 && Number(row[0]) <= tick + 2))
                        write($"Opening signal: {string.Join(",", row)}");
                    foreach (var hold in holds.Where(row => Math.Abs(Number(row[0]) - tick) <= 1))
                        write($"Hold ({HoldHeader}): {string.Join(",", hold)}");
                    foreach (var row in ReadCsv(output, "opening-state.csv", StateHeader)
                        .Where(row => Math.Abs(Number(row[0]) - tick) <= 1))
                        write($"Opening state: {string.Join(",", row)}");
                }
            }
            // The reference ends in the middle of a tick. Check only complete phases at the current milestone.
            if (parallelActions && prefix < 80)
                throw new InvalidOperationException("The first 80 original calls must match in phase, operation, value and caller.");
            string nextPhase = verifyOrders ? "tick-24" : "tick-22";
            int required = Array.FindIndex(expected, row => row[1] == nextPhase);
            if (verifyOpening && (expected.Length < 80 || required <= 0 || prefix < required))
                throw new InvalidOperationException($"Mirage random stream diverged before {nextPhase} or reference is incomplete.");
        }

        private static string EndSummary(string[] row) => $"{row[3]}–{row[4]} at tick {row[1]}, round {row[0]}, {row[5]}";
        private static string FirstTick(string[][] rows, int column) => rows.FirstOrDefault(row => Number(row[column]) > 0)?[0] ?? "none";
        private static int Number(string value) => int.Parse(value, CultureInfo.InvariantCulture);
        private static float Real(string value) => float.Parse(value, CultureInfo.InvariantCulture);

        private static string[][] ReadCsv(string directory, string filename, string header, bool allowEmpty = false)
        {
            var lines = File.ReadAllLines(Path.Combine(directory, filename));
            if (lines.Length < (allowEmpty ? 1 : 2) || lines[0] != header)
                throw new InvalidDataException($"Invalid FPS data header in {filename}.");
            int columns = header.Count(character => character == ',') + 1;
            var rows = lines.Skip(1).Select(line => line.Split(',')).ToArray();
            if (rows.Any(row => row.Length != columns))
                throw new InvalidDataException($"Invalid FPS data row in {filename}.");
            return rows;
        }

        private static string RequiredDirectory(string variable)
        {
            string path = Environment.GetEnvironmentVariable(variable);
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
                throw new InvalidOperationException($"Set {variable} to an existing trace directory.");
            string fullPath = Path.GetFullPath(path);
            return fullPath.Length == Path.GetPathRoot(fullPath).Length
                ? fullPath : fullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
    }
}
