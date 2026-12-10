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

        private static string Play(int seed, ISet<LegacyFpsRoundReason> reasons,
            out int firstScore, out int secondScore, out int overtime, LegacyFpsMatchInput input = null)
        {
            var sim = new LegacyFpsMatchSimulation(input ?? new LegacyFpsMatchInput(seed, Roster(100), Roster(200)));
            LegacyFpsBattlefield grid = sim.Battlefield;
            Require(grid.Name == "train" && grid.Width == 40 && grid.Height == 40 && grid.WalkableTileCount == 420,
                "Original Train walkability import changed.");
            Require(grid.GetSpawns(true).Count == 4 && grid.GetSpawns(false).Count == 4
                && grid.GetBombSites(true)[0] == new Vector2Int(24, 20)
                && grid.GetBombSites(false)[0] == new Vector2Int(20, 9), "Original Train zones changed.");
            Vector2Int origin = grid.GetSpawns(false)[0];
            Vector2Int site = grid.GetBombSites(true)[0];
            Vector2Int[] path = grid.FindPath(origin, site);
            Require(path.Length > 10 && path[path.Length - 1] == site && !grid.IsVisible(origin, site),
                "Train path must reach A through its authored blocked grid.");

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
