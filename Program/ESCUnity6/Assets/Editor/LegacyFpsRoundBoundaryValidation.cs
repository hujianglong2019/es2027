using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using ESportsClub.Simulation;
using UnityEngine;
using Random = System.Random;

namespace ESportsClub.Editor
{
    internal static class LegacyFpsRoundBoundaryValidation
    {
        private const string ReleaseHash = "7B0F596D0691169921934B8D9C10A485515EC5888771B4CEE0A2276C397F502A";
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        public static void Run()
        {
            string path = Environment.GetEnvironmentVariable("ES2027_FPS_ROUND_BOUNDARIES");
            if (string.IsNullOrWhiteSpace(path))
                throw new InvalidOperationException("Set ES2027_FPS_ROUND_BOUNDARIES to the fixture exported from the original release.");
            var export = JsonUtility.FromJson<Export>(File.ReadAllText(path));
            if (export?.releaseSha256 != ReleaseHash || export.cases is not { Length: > 0 })
                throw new InvalidDataException("The fixtures must include round boundaries from the verified original release.");

            var differences = new List<string>();
            foreach (var fixture in export.cases)
            {
                var output = AdvanceBoundary(fixture);
                var expected = fixture.expected;
                int before = differences.Count;
                Compare(fixture.id, "reason", expected.reason, output.reason);
                Compare(fixture.id, "winner", expected.winner, output.winner);
                Compare(fixture.id, "match ended", expected.matchEnded, output.matchEnded);
                CompareSequence(fixture.id, "score", expected.scores, output.scores);
                CompareSequence(fixture.id, "loss streak", expected.lossStreaks, output.lossStreaks);
                CompareSequence(fixture.id, "next preset", expected.nextPresets, output.nextPresets);
                CompareSequence(fixture.id, "cash by slot", expected.cash, output.cash);
                Compare(fixture.id, "next random value", expected.nextRandom, output.nextRandom);
                if (differences.Count == before)
                    Debug.Log($"FPS boundary matched {fixture.id}: {output.reason}, winner {output.winner}, " +
                        $"score {string.Join("-", output.scores)}, next presets {string.Join("/", output.nextPresets)}.");
            }

            if (differences.Count != 0)
                throw new InvalidOperationException("FPS round boundary comparison failed.\n" + string.Join("\n", differences));
            Debug.Log($"FPS round boundary comparison passed: {export.cases.Length} cases, 8 fields per case.");

            void Compare<T>(string id, string field, T original, T migrated)
            {
                if (!EqualityComparer<T>.Default.Equals(original, migrated))
                    differences.Add($"{id}, {field}: original {original}, Unity 6 {migrated}.");
            }

            void CompareSequence(string id, string field, int[] original, int[] migrated)
            {
                if (!original.SequenceEqual(migrated))
                    differences.Add($"{id}, {field}: original [{string.Join(",", original)}], Unity 6 [{string.Join(",", migrated)}].");
            }
        }

        private static Result AdvanceBoundary(Fixture fixture)
        {
            var sides = new[] { fixture.first, fixture.second };
            LegacyFpsStarter[] Lineup(int side) => Enumerable.Range(0, 5).Select(slot =>
                new LegacyFpsStarter(5 * side + slot + 1, "", new[] { 40f, 40f, 40f, 40f, 40f })).ToArray();
            var simulation = new LegacyFpsMatchSimulation(new LegacyFpsMatchInput(fixture.seed, Lineup(0), Lineup(1),
                mapId: 3, firstOnDefense: fixture.firstOnDefense, rules: LegacyFpsRulesVersion.V14,
                firstForceBuyTendency: fixture.first.tendency, secondForceBuyTendency: fixture.second.tendency));
            var random = new Random(fixture.seed);
            Set(simulation, "random", random);
            Set(simulation, "stageRound", fixture.round);
            Set(simulation, "overtime", fixture.stageLength == LegacyFpsMatchSimulation.OvertimeRounds ? 1 : 0);
            Set(simulation, "roundTime", fixture.roundTime);
            Set(simulation, "bombTime", fixture.bombTime);
            Set(simulation, "bombPlanted", fixture.bombPlanted);
            Set(simulation, "bombDefused", fixture.bombDefused);
            simulation.GetType().GetProperty(nameof(LegacyFpsMatchSimulation.ElapsedTicks), Instance).SetValue(simulation, 1);

            var lineups = (Array)Field(simulation, "teams").GetValue(simulation);
            if (fixture.bombPlanted)
                Set(simulation, "carrier", ((Array)lineups.GetValue(fixture.firstOnDefense ? 1 : 0)).GetValue(0));
            var stageScore = (int[])Field(simulation, "stageScore").GetValue(simulation);
            var score = (int[])Field(simulation, "score").GetValue(simulation);
            var lossStreak = (int[])Field(simulation, "lossStreak").GetValue(simulation);
            var manualPreset = (bool[])Field(simulation, "manualPreset").GetValue(simulation);
            var nextPreset = (LegacyFpsBuyMode[])Field(simulation, "automaticPurchase").GetValue(simulation);
            for (int side = 0; side < sides.Length; side++)
            {
                var input = sides[side];
                stageScore[side] = score[side] = input.wins;
                lossStreak[side] = input.lossStreak;
                manualPreset[side] = input.preset >= 0;
                if (manualPreset[side])
                    nextPreset[side] = (LegacyFpsBuyMode)input.preset;
                var players = (Array)lineups.GetValue(side);
                for (int slot = 0; slot < players.Length; slot++)
                {
                    object player = players.GetValue(slot);
                    Set(player, "Money", input.cash[slot]);
                    Set(player, "Health", (input.alive & (1 << slot)) != 0 ? 100f : 0f);
                    FieldInfo secondary = Field(player, "Secondary");
                    secondary.SetValue(player, Activator.CreateInstance(secondary.FieldType));
                }
            }

            simulation.AdvanceTick();
            var frame = simulation.Capture();
            return new Result
            {
                reason = frame.LastRound?.Reason.ToString() ?? "Unsettled",
                winner = frame.LastRound?.WinnerSide ?? -1,
                matchEnded = frame.WinnerSide.HasValue,
                scores = stageScore,
                lossStreaks = lossStreak,
                nextPresets = nextPreset.Select(mode => (int)mode).ToArray(),
                cash = frame.Players.Select(player => player.Money).ToArray(),
                nextRandom = random.Next()
            };
        }

        private static FieldInfo Field(object owner, string name) => owner.GetType().GetField(name, Instance);
        private static void Set(object owner, string name, object value) => Field(owner, name).SetValue(owner, value);

        [Serializable]
        private sealed class Export
        {
            public string releaseSha256;
            public Fixture[] cases;
        }

        [Serializable]
        private sealed class Fixture
        {
            public string id;
            public int seed, round, stageLength, roundTime, bombTime;
            public bool firstOnDefense, bombPlanted, bombDefused;
            public Side first, second;
            public Result expected;
        }

        [Serializable]
        private sealed class Side
        {
            public int[] cash;
            public int alive, wins, lossStreak, tendency, preset;
        }

        [Serializable]
        private sealed class Result
        {
            public string reason;
            public int winner, nextRandom;
            public bool matchEnded;
            public int[] scores, lossStreaks, nextPresets, cash;
        }
    }
}
