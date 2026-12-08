using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ESportsClub.Club;
using ESportsClub.Simulation;
using Role = ESportsClub.Club.LegacyOpeningMobaMatchInput.Position;

namespace ESportsClub.Editor
{
    internal static class LegacyMobaHeroTraceComparison
    {
        private const int SideCount = 2;
        private const int StarterCount = 5;
        private const string HeroColumns = "tick,side,role,x,y,targetX,targetY,nextX,nextY,hp";
        private const string FinalColumns = "side,position,hero,kills,deaths,assists,lastHits,gold";

        internal static IEnumerable<string> Compare(string original, string native, int originalEnd, int nativeEnd)
        {
            var originalHeroes = ReadHeroes(Path.Combine(original, "heroes-full.csv"), originalEnd);
            var nativeHeroes = ReadHeroes(Path.Combine(native, "heroes-full.csv"), nativeEnd);
            string ShowHeroKey((int Tick, int Side, int Role) key) => $"tick {key.Tick} {ShowPlayerKey((key.Side, key.Role))}";

            var expectedOriginal = HeroKeysThrough(originalEnd);
            var expectedNative = HeroKeysThrough(nativeEnd);
            yield return $"Hero frame coverage: original ticks {LegacyMobaMatchClock.StartingTick} through {originalEnd}; " +
                $"native ticks {LegacyMobaMatchClock.StartingTick} through {nativeEnd}.";
            yield return Missing("Original missing hero rows", expectedOriginal, originalHeroes.Keys, ShowHeroKey);
            yield return Missing("Native missing hero rows", expectedNative, nativeHeroes.Keys, ShowHeroKey);
            yield return Missing("Hero rows only in original", originalHeroes.Keys, nativeHeroes.Keys, ShowHeroKey);
            yield return Missing("Hero rows only in native", nativeHeroes.Keys, originalHeroes.Keys, ShowHeroKey);

            var sharedFrames = originalHeroes.Keys.Intersect(nativeHeroes.Keys).OrderBy(key => key).ToArray();
            yield return Measure("Hero tile", sharedFrames, originalHeroes, nativeHeroes, frame => frame.Tile, ShowHeroKey);
            yield return Measure("Hero next step", sharedFrames, originalHeroes, nativeHeroes, frame => frame.Next, ShowHeroKey);
            yield return Measure("Hero target", sharedFrames, originalHeroes, nativeHeroes, frame => frame.Target, ShowHeroKey);
            yield return Measure("Hero HP", sharedFrames, originalHeroes, nativeHeroes, frame => frame.Hp, ShowHeroKey);

            var originalPlayers = ReadFinalPlayers(Path.Combine(original, "players.csv"));
            var nativePlayers = ReadFinalPlayers(Path.Combine(native, "players.csv"));
            var expectedPlayers = expectedOriginal.Where(key => key.Tick == originalEnd).Select(key => (key.Side, key.Role));
            yield return Missing("Original missing final players", expectedPlayers, originalPlayers.Keys, ShowPlayerKey);
            yield return Missing("Native missing final players", expectedPlayers, nativePlayers.Keys, ShowPlayerKey);

            var sharedPlayers = originalPlayers.Keys.Intersect(nativePlayers.Keys).OrderBy(key => key).ToArray();
            yield return Measure("Final hero", sharedPlayers, originalPlayers, nativePlayers, player => player.Hero, ShowPlayerKey);
            yield return Measure("Final KDA", sharedPlayers, originalPlayers, nativePlayers,
                player => (player.Kills, player.Deaths, player.Assists), ShowPlayerKey);
            yield return Measure("Final kills", sharedPlayers, originalPlayers, nativePlayers, player => player.Kills, ShowPlayerKey);
            yield return Measure("Final deaths", sharedPlayers, originalPlayers, nativePlayers, player => player.Deaths, ShowPlayerKey);
            yield return Measure("Final assists", sharedPlayers, originalPlayers, nativePlayers, player => player.Assists, ShowPlayerKey);
            yield return Measure("Final last hits", sharedPlayers, originalPlayers, nativePlayers, player => player.LastHits, ShowPlayerKey);
            yield return Measure("Final gold", sharedPlayers, originalPlayers, nativePlayers, player => player.Gold, ShowPlayerKey);
        }

        private static string ShowPlayerKey((int Side, int Role) key) =>
            $"side {key.Side} {(Role)key.Role}";

        private static IEnumerable<(int Tick, int Side, int Role)> HeroKeysThrough(int end)
        {
            for (int tick = LegacyMobaMatchClock.StartingTick; tick <= end; tick++)
                for (int side = 0; side < SideCount; side++)
                    for (int role = 0; role < StarterCount; role++)
                        yield return (tick, side, role);
        }

        private static string Missing<TKey>(string label, IEnumerable<TKey> expected, IEnumerable<TKey> actual,
            Func<TKey, string> showKey)
        {
            var missing = expected.Except(actual).OrderBy(key => key).ToArray();
            return missing.Length == 0 ? $"{label}: 0." : $"{label}: {missing.Length}; first at {showKey(missing[0])}.";
        }

        private static string Measure<TKey, TRow, TValue>(string label, IReadOnlyList<TKey> shared,
            Dictionary<TKey, TRow> original, Dictionary<TKey, TRow> native, Func<TRow, TValue> field, Func<TKey, string> showKey)
        {
            var changed = shared.Where(key => !EqualityComparer<TValue>.Default.Equals(field(original[key]), field(native[key])))
                .ToArray();
            string count = $"{label}: {changed.Length}/{shared.Count} shared rows differ.";
            if (changed.Length == 0)
                return count;

            TKey first = changed[0];
            return $"{count} First at {showKey(first)}: original {ShowValue(field(original[first]))}, " +
                $"native {ShowValue(field(native[first]))}.";
        }

        private static string ShowValue<TValue>(TValue value) => value switch
        {
            float scalar => scalar.ToString("R", CultureInfo.InvariantCulture),
            ValueTuple<float, float> pair => FormattableString.Invariant($"({pair.Item1:R}, {pair.Item2:R})"),
            _ => Convert.ToString(value, CultureInfo.InvariantCulture)
        };

        private static Dictionary<(int Tick, int Side, int Role),
            ((float X, float Y) Tile, (float X, float Y) Target, (float X, float Y) Next, float Hp)>
            ReadHeroes(string path, int terminalTick) => ReadRows(path, HeroColumns, cells =>
            {
                int tick = Integer(cells[0]), side = Integer(cells[1]), role = Integer(cells[2]);
                if (tick < LegacyMobaMatchClock.StartingTick || tick > terminalTick)
                    throw new InvalidDataException($"Hero frame tick {tick} is outside the scoreboard timeline.");
                ValidateLineupSlot(side, role);
                return ((tick, side, role), ((Number(cells[3]), Number(cells[4])), (Number(cells[5]), Number(cells[6])),
                    (Number(cells[7]), Number(cells[8])), Number(cells[9])));
            });

        private static Dictionary<(int Side, int Role), (int Hero, int Kills, int Deaths, int Assists, int LastHits, float Gold)>
            ReadFinalPlayers(string path) => ReadRows(path, FinalColumns, cells =>
            {
                int side = Integer(cells[0]);
                if (!Enum.TryParse(cells[1], ignoreCase: true, out Role role))
                    throw new InvalidDataException($"Unknown starter position '{cells[1]}'.");
                ValidateLineupSlot(side, (int)role);
                return ((side, (int)role), (Integer(cells[2]), Integer(cells[3]), Integer(cells[4]), Integer(cells[5]),
                    Integer(cells[6]), Number(cells[7])));
            });

        private static void ValidateLineupSlot(int side, int role)
        {
            if ((uint)side >= SideCount || (uint)role >= StarterCount)
                throw new InvalidDataException($"Invalid hero trace slot ({side}, {role}).");
        }

        private static int Integer(string cell) => int.Parse(cell, CultureInfo.InvariantCulture);

        private static float Number(string cell)
        {
            float value = float.Parse(cell, CultureInfo.InvariantCulture);
            if (float.IsNaN(value) || float.IsInfinity(value))
                throw new InvalidDataException($"Expected a finite trace value, found '{cell}'.");
            return value;
        }

        private static Dictionary<TKey, TValue> ReadRows<TKey, TValue>(string path, string requiredColumns,
            Func<string[], (TKey Key, TValue Value)> parse)
        {
            if (!File.Exists(path))
                throw new FileNotFoundException("A complete hero trace is required. Rerun the original league probe.", path);

            using var lines = File.ReadLines(path).GetEnumerator();
            if (!lines.MoveNext())
                throw new InvalidDataException($"The hero trace '{path}' is empty.");

            string[] header = lines.Current.Split(',');
            var columns = requiredColumns.Split(',').Select(name => Array.IndexOf(header, name)).ToArray();
            if (columns.Any(index => index < 0) || header.Distinct().Count() != header.Length)
                throw new InvalidDataException($"The hero trace '{path}' does not have the required unique columns.");

            var rows = new Dictionary<TKey, TValue>();
            int lineNumber = 1;
            while (lines.MoveNext())
            {
                lineNumber++;
                string[] cells = lines.Current.Split(',');
                if (cells.Length != header.Length)
                    throw new InvalidDataException($"Invalid field count in '{path}' at line {lineNumber}.");

                var (key, value) = parse(columns.Select(index => cells[index]).ToArray());
                if (!rows.TryAdd(key, value))
                    throw new InvalidDataException($"Duplicate hero row {key} in '{path}' at line {lineNumber}.");
            }
            if (rows.Count == 0)
                throw new InvalidDataException($"The hero trace '{path}' has no data rows.");
            return rows;
        }

        internal static void WriteHeroFrames(TextWriter full, TextWriter opening, LegacyMobaMatchSimulation match, int openingLastTick)
        {
            for (int side = 0; side < SideCount; side++)
                foreach (var hero in match.Battlefield.GetPlayers(side).Cast<LegacyMobaHeroActor>())
                {
                    string frame = FormattableString.Invariant(
                        $"{match.Clock.TickCount},{side},{(int)hero.Role},{hero.Position.x},{hero.Position.y},{hero.Travel.Target.x},{hero.Travel.Target.y}");
                    if (match.Clock.TickCount <= openingLastTick)
                        opening.WriteLine(frame);
                    full.WriteLine(FormattableString.Invariant($"{frame},{hero.Travel.NextPosition.x},{hero.Travel.NextPosition.y},{hero.CurrentHealth:R}"));
                }
        }

        internal static TextWriter OpenHeroTrace(string directory)
        {
            var writer = File.CreateText(Path.Combine(directory, "heroes-full.csv"));
            writer.NewLine = "\n";
            writer.WriteLine(HeroColumns);
            return writer;
        }

        internal static void WriteFinalPlayers(string directory, LegacyMobaMatchSimulation match)
        {
            using var writer = File.CreateText(Path.Combine(directory, "players.csv"));
            writer.NewLine = "\n";
            writer.WriteLine(FinalColumns);
            for (int side = 0; side < SideCount; side++)
                foreach (var hero in match.Battlefield.GetPlayers(side).Cast<LegacyMobaHeroActor>())
                    writer.WriteLine(FormattableString.Invariant(
                        $"{side},{hero.Role.ToString().ToLowerInvariant()},{hero.Starter.HeroId},{hero.Kills},{hero.Deaths},{hero.Assists},{hero.LastHits},{hero.Gold:R}"));
        }
    }
}
