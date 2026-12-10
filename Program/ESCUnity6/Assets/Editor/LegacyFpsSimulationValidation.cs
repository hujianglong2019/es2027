using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using ESportsClub.Simulation;
using UnityEngine;

namespace ESportsClub.Editor
{
    public static class LegacyFpsSimulationValidation
    {
        public static void Run()
        {
            var reasons = new HashSet<LegacyFpsRoundReason>();
            int overtimeSeed = -1;
            int replaySeed = 1729;
            string digest = Play(replaySeed, reasons, out int firstScore, out int secondScore, out _);
            string replay = Play(replaySeed, reasons, out int replayFirst, out int replaySecond, out _);
            Require(digest == replay && firstScore == replayFirst && secondScore == replaySecond, "Replay diverged.");
            for (int seed = 0; seed < 24; seed++)
            {
                string other = Play(seed, reasons, out _, out _, out int overtime);
                Require(other != digest, "Changing the seed did not change the match.");
                if (overtime > 0 && overtimeSeed < 0)
                    overtimeSeed = seed;
            }
            var alternate = new LegacyFpsMatchInput(replaySeed, Roster(100), Roster(200),
                firstDefenseTacticId: 10002, secondOffenseTacticId: 2);
            var opening = new LegacyFpsMatchSimulation(alternate).Capture();
            Require(opening.FirstTactic != "A3B2" && opening.SecondTactic != "RUSH A", "Authored tactic selection was ignored.");
            Require(Play(replaySeed, reasons, out _, out _, out _, alternate) != digest, "Authored tactics did not affect play.");
            Require(reasons.Contains(LegacyFpsRoundReason.Elimination) && reasons.Contains(LegacyFpsRoundReason.BombDefused)
                && reasons.Contains(LegacyFpsRoundReason.BombExploded), "Combat and both bomb endings must occur.");
            Require(overtimeSeed >= 0, "Validation samples did not reach original overtime.");
            Debug.Log($"FPS TRAIN VALIDATED seed {replaySeed} score {firstScore}-{secondScore}, replay {digest}, "
                + $"overtime seed {overtimeSeed}, reasons {string.Join(", ", reasons)}.");
        }

        public static void RunMaps()
        {
            var maps = new[]
            {
                new MapExpectation(1, "dust2", 540, 4, new Vector2Int(30, 30), new Vector2Int(8, 32), "212", "RUSH B"),
                new MapExpectation(2, "cache", 377, 4, new Vector2Int(12, 30), new Vector2Int(13, 7), "DEFAULT 212", "DEFAULT"),
                new MapExpectation(3, "mirage", 422, 6, new Vector2Int(20, 9), new Vector2Int(8, 28), "DEFAULT 311", "A3B2"),
                new MapExpectation(4, "train", 420, 4, new Vector2Int(24, 20), new Vector2Int(20, 9), "A3B2", "RUSH A"),
                new MapExpectation(5, "inferno", 361, 3, new Vector2Int(31, 12), new Vector2Int(18, 30), "A3B2", "DEFAULT")
            };
            Require(LegacyFpsBattlefield.AvailableMaps.Count == maps.Length, "Original map count changed.");

            const int seed = 1729;
            var digests = new HashSet<string>();
            foreach (MapExpectation map in maps)
            {
                LegacyFpsMapDefinition definition = LegacyFpsBattlefield.AvailableMaps[map.Id - 1];
                Require(definition.MapId == map.Id && definition.Name == map.Name
                    && definition.TextureResourcePath == "UI/fps_" + map.Name, "Original map registry changed.");
                Sprite texture = Resources.Load<Sprite>(definition.TextureResourcePath);
                Require(texture != null && texture.rect.width == 1024 && texture.rect.height == 1024,
                    $"Missing original {map.Name} map art.");

                var input = new LegacyFpsMatchInput(seed, Roster(100), Roster(200), mapId: map.Id);
                var opening = new LegacyFpsMatchSimulation(input);
                ValidateOriginalMap(opening.Battlefield, map);
                var initial = opening.Capture();
                Require(initial.FirstTactic == map.DefenseTactic && initial.SecondTactic == map.OffenseTactic,
                    $"Original {map.Name} default tactics were not loaded.");

                var reasons = new HashSet<LegacyFpsRoundReason>();
                string digest = Play(seed, reasons, out int first, out int second, out int overtime, input);
                string replay = Play(seed, reasons, out int replayFirst, out int replaySecond, out int replayOvertime, input);
                Require(digest == replay && first == replayFirst && second == replaySecond && overtime == replayOvertime,
                    $"{map.Name} full replay diverged.");
                Require(digests.Add(digest), $"{map.Name} played on another map's grid.");
                if (map.Id == LegacyFpsBattlefield.DefaultMapId)
                    Require(digest == "CA3AF9D0EE5D74FC595A94E427C4493360032ADDAF82F7A46E9B4F9F43138EB8",
                        "Original Train compatibility trace changed.");
                Debug.Log($"FPS MAP VALIDATED {map.Name} seed {seed}, score {first}-{second}, overtime {overtime}, "
                    + $"replay {digest}, reasons {string.Join(", ", reasons)}.");
            }

            var dust2Tactic = new LegacyFpsMatchSimulation(new LegacyFpsMatchInput(seed, Roster(100), Roster(200),
                firstDefenseTacticId: 10008, secondOffenseTacticId: 12, mapId: 1)).Capture();
            Require(dust2Tactic.FirstTactic == "SHORT A PUSH" && dust2Tactic.SecondTactic == "default1",
                "Dust2-specific tactic IDs were not resolved on Dust2.");
            RequireThrowsArgument(() => new LegacyFpsMatchSimulation(new LegacyFpsMatchInput(seed, Roster(100),
                Roster(200), firstDefenseTacticId: 10008, mapId: 4)), "Train accepted a Dust2-only tactic.");
            RequireThrowsArgument(() => new LegacyFpsMatchInput(seed, Roster(100), Roster(200), mapId: 99),
                "An unknown map was accepted.");

            Debug.Log("FPS FIVE ORIGINAL MAPS VALIDATED.");
        }

        private static void ValidateOriginalMap(LegacyFpsBattlefield grid, MapExpectation map)
        {
            Require(grid.MapId == map.Id && grid.Name == map.Name && grid.Width == 40 && grid.Height == 40
                && grid.WalkableTileCount == map.TileCount, $"Original {map.Name} walkability import changed.");
            Require(grid.GetSpawns(true).Count == map.SpawnCount && grid.GetSpawns(false).Count == map.SpawnCount
                && grid.GetBombSites(true).Count == 1 && grid.GetBombSites(false).Count == 1
                && grid.GetBombSites(true)[0] == map.SiteA && grid.GetBombSites(false)[0] == map.SiteB,
                $"Original {map.Name} zones changed.");
            foreach (bool defense in new[] { false, true })
                foreach (Vector2Int spawn in grid.GetSpawns(defense))
                {
                    foreach (Vector2Int site in new[] { map.SiteA, map.SiteB })
                    {
                        Vector2Int[] path = grid.FindPath(spawn, site);
                        Require(path.Length > 1 && path[path.Length - 1] == site,
                            $"{map.Name} has no authored route from {spawn} to {site}.");
                        foreach (Vector2Int tile in path)
                            Require(grid.IsWalkable(tile.x, tile.y), $"{map.Name} path crossed a blocked tile.");
                    }
                }
        }

        private static void RequireThrowsArgument(Action call, string message)
        {
            try
            {
                call();
            }
            catch (ArgumentException)
            {
                return;
            }
            throw new InvalidOperationException(message);
        }

        private sealed class MapExpectation
        {
            internal int Id { get; }
            internal string Name { get; }
            internal int TileCount { get; }
            internal int SpawnCount { get; }
            internal Vector2Int SiteA { get; }
            internal Vector2Int SiteB { get; }
            internal string DefenseTactic { get; }
            internal string OffenseTactic { get; }

            internal MapExpectation(int id, string name, int tileCount, int spawnCount, Vector2Int siteA,
                Vector2Int siteB, string defenseTactic, string offenseTactic)
            {
                Id = id;
                Name = name;
                TileCount = tileCount;
                SpawnCount = spawnCount;
                SiteA = siteA;
                SiteB = siteB;
                DefenseTactic = defenseTactic;
                OffenseTactic = offenseTactic;
            }
        }

        private static string Play(int seed, ISet<LegacyFpsRoundReason> reasons,
            out int firstScore, out int secondScore, out int overtime, LegacyFpsMatchInput input = null)
        {
            var sim = new LegacyFpsMatchSimulation(input ?? new LegacyFpsMatchInput(seed, Roster(100), Roster(200)));
            LegacyFpsBattlefield grid = sim.Battlefield;
            var state = new StringBuilder();
            var shotsByPlayer = new int[10];
            var deathsByPlayer = new int[10];
            var ratingDeaths = new int[10];
            var roundKills = new int[10];
            var roundKillSquares = new int[10];
            var spending = new int[10];
            int ratingTime = 1;
            int installations = 0;
            LegacyFpsMatchFrame frame = sim.Capture();
            foreach (LegacyFpsPlayerFrame player in frame.Players)
            {
                Require(grid.IsWalkable(player.X, player.Y) && player.Health == 100 && player.Money == 800,
                    "Invalid initial player state.");
                Require(grid.GetSpawns(player.Side == 0).ContainsCell(player.X, player.Y), "Starter used a wrong-side spawn.");
                Require(player.PrimaryWeapon == "" && player.SecondaryWeapon == (player.Side == 0 ? "USP" : "Glock18")
                    && player.EquipmentValue == 200 && player.RoundSpend == 0 && player.TotalSpend == 0,
                    "Original opening loadout changed.");
            }

            for (int tick = 0; !frame.WinnerSide.HasValue && tick < 25000; tick++)
            {
                LegacyFpsMatchFrame previous = frame;
                sim.AdvanceTick();
                frame = sim.Capture();
                bool newRound = frame.Round != previous.Round;
                bool settledRound = frame.FirstScore != previous.FirstScore || frame.SecondScore != previous.SecondScore;
                if (newRound)
                    ratingTime++;
                if (!settledRound)
                    ratingTime++;
                state.Append(frame.Round).Append('/').Append(frame.RoundTick).Append('/').Append(frame.TicksRemaining)
                    .Append('/').Append(frame.FirstScore).Append('/').Append(frame.SecondScore)
                    .Append('/').Append(frame.BombX).Append('/').Append(frame.BombY);
                foreach (LegacyFpsPlayerFrame player in frame.Players)
                {
                    Require(grid.IsWalkable(player.X, player.Y), "A player moved through a blocked tile.");
                    Require(player.Health >= 0 && player.Health <= 100 && player.Money >= 0 && player.Money <= 16000,
                        "Invalid player HP or money.");
                    Require(player.Hits <= player.Shots && player.Headshots <= player.Hits
                        && player.HeadshotKills <= player.Headshots && player.HeadshotKills <= player.Kills && player.Damage >= 0,
                        "Combat counting was inconsistent.");
                    Require(player.RoundSpend >= 0 && player.Armor >= 0 && player.Armor <= 100
                        && (player.IsAlive || player.EquipmentValue == 0), "Equipment state was inconsistent.");
                    int playerIndex = player.Side * 5 + player.Slot;
                    if (newRound)
                        spending[playerIndex] += player.RoundSpend;
                    Require(player.TotalSpend == spending[playerIndex], "Total spending diverged from round purchases.");
                    state.Append('|').Append(player.X).Append(',').Append(player.Y).Append(',').Append(player.Health)
                        .Append(',').Append(player.Money).Append(',').Append(player.Kills).Append(',')
                        .Append(player.Deaths).Append(',').Append(player.Assists).Append(',').Append(player.Shots)
                        .Append(',').Append(player.Hits).Append(',').Append(player.RoundSpend).Append(',')
                        .Append(player.EquipmentValue).Append(',').Append(BitConverter.SingleToInt32Bits(player.Damage));
                }
                foreach (LegacyFpsMatchEvent item in frame.Events)
                {
                    if (item.Kind == LegacyFpsMatchEventKind.Shot)
                        shotsByPlayer[item.Side * 5 + item.Slot]++;
                    if (item.Kind == LegacyFpsMatchEventKind.Kill)
                    {
                        int killerIndex = item.Side * 5 + item.Slot;
                        int victimIndex = item.TargetSide * 5 + item.TargetSlot;
                        roundKills[killerIndex]++;
                        deathsByPlayer[victimIndex]++;
                        ratingDeaths[victimIndex] = deathsByPlayer[killerIndex];
                    }
                    if (item.Kind == LegacyFpsMatchEventKind.BombPlanted)
                    {
                        installations++;
                        Require(frame.BombPlanted && frame.TicksRemaining == 80
                            && (grid.GetBombSites(true).ContainsCell(item.X, item.Y) || grid.GetBombSites(false).ContainsCell(item.X, item.Y)),
                            "Plant did not occur at an original Train site.");
                    }
                    state.Append('#').Append((int)item.Kind).Append(',').Append(item.Side).Append(',')
                        .Append(item.Slot).Append(',').Append(item.TargetSide).Append(',').Append(item.TargetSlot);
                }
                if (settledRound)
                {
                    for (int index = 0; index < roundKills.Length; index++)
                    {
                        roundKillSquares[index] += roundKills[index] * roundKills[index];
                        roundKills[index] = 0;
                    }
                }
                state.Append('\n');
            }
            Require(frame.WinnerSide.HasValue, $"FPS match seed {seed} never reached a legal finish.");
            Require(sim.Rounds.Count == frame.FirstScore + frame.SecondScore, "Round ledger and final score diverged.");
            Require(frame.FirstScore != frame.SecondScore && frame.WinnerSide.Value == (frame.FirstScore > frame.SecondScore ? 0 : 1),
                "Winner did not match earned rounds.");
            Require(frame.Overtime == 0 ? Mathf.Max(frame.FirstScore, frame.SecondScore) == 16
                : Mathf.Max(frame.FirstScore, frame.SecondScore) == 16 + 3 * frame.Overtime, "Wrong winning score.");
            int objectiveFinishes = 0;
            bool firstOnDefense = true;
            int kills = 0;
            int deaths = 0;
            foreach (LegacyFpsPlayerFrame player in frame.Players)
            {
                kills += player.Kills;
                deaths += player.Deaths;
                int index = player.Side * 5 + player.Slot;
                float expectedRating = (player.Kills + 0.7f * (ratingTime - ratingDeaths[index]) + roundKillSquares[index])
                    / (2.7f * ratingTime);
                Require(Mathf.Abs(player.Rating - expectedRating) < 0.000001f,
                    "Player rating diverged from the original event-based scorecard.");
                Require(player.Shots == shotsByPlayer[index],
                    "Shot events did not match the earned player totals.");
                Require((player.Kills == 0 || player.Damage > 0) && (player.Hits > 0 || player.Damage == 0),
                    "Damage totals did not match the earned kills and hits.");
            }
            Require(kills > 0 && kills == deaths, "No genuine combat kills or deaths diverged from kills.");
            foreach (LegacyFpsRoundResult round in sim.Rounds)
            {
                if (round.Round == 16 || (round.Round >= 34 && (round.Round - 34) % 6 == 0))
                    firstOnDefense = !firstOnDefense;
                Require(round.FirstOnDefense == firstOnDefense, "Sides did not switch on the original half boundary.");
                if (round.Reason == LegacyFpsRoundReason.BombDefused || round.Reason == LegacyFpsRoundReason.BombExploded)
                    objectiveFinishes++;
                reasons.Add(round.Reason);
            }
            Require(objectiveFinishes <= installations, "An objective finish had no preceding plant.");
            firstScore = frame.FirstScore;
            secondScore = frame.SecondScore;
            overtime = frame.Overtime;

            using (SHA256 sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(state.ToString()))).Replace("-", "");
        }

        private static LegacyFpsStarter[] Roster(int startingId)
        {
            var roster = new LegacyFpsStarter[5];
            for (int slot = 0; slot < roster.Length; slot++)
                roster[slot] = new LegacyFpsStarter(startingId + slot, "FPS " + (startingId + slot),
                    new[] { 69f + slot * 2f, 71f - slot, 65f, 70f + slot, 67f });
            return roster;
        }

        private static bool ContainsCell(this IReadOnlyList<Vector2Int> cells, int x, int y)
        {
            foreach (Vector2Int cell in cells)
                if (cell.x == x && cell.y == y)
                    return true;
            return false;
        }

        private static void Require(bool valid, string message)
        {
            if (!valid)
                throw new InvalidOperationException(message);
        }
    }
}
