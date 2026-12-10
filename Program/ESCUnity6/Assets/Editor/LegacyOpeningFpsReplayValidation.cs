using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningFpsReplayValidation
    {
        public static void Run()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("FPS history", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, 17729, 38467);
            league.SelectLeague(31);
            var edits = league.CapturePlayerEdits();
            var edit = edits[0];
            edits[0] = new LegacyOpeningLeague.PlayerEdit("FPS Archive", edit.FirstName, edit.LastName, edit.Nation, "1.png");
            Require(league.ApplyPlayerEdits(edits) == LegacyOpeningLeague.PlayerEditRejection.None, "The match must use the live custom player portrait.");
            league.ConfirmTeam();

            var fixture = league.GetDuePlayerFixture(league.FriendlyFixtures[0].Date, _ => false);
            var (first, second) = league.GetFpsLineups(fixture);
            int seed = 102729;
            int mapId = 3;
            var input = new LegacyFpsMatchInput(seed, Input(first), Input(second), firstDefenseTacticId: 10003, mapId: mapId);
            var baseline = Play(input);
            var (live, frame, expected) = Play(input, baseline.Simulation.ElapsedTicks - 1);
            Require(frame.WinnerSide.HasValue && live.TacticCommands.Count == 4 &&
                live.TacticCommands[^1].Round == frame.LastRound.Round + 1 && baseline.Trace.Hash == expected.Hash,
                "The original match must retain an accepted last-round order even though its target round never starts.");
            var firstTeam = (LegacyOpeningLeague.LeagueTeam)Invoke(league, "GetMatchTeam", fixture.Team1Id);
            var secondTeam = (LegacyOpeningLeague.LeagueTeam)Invoke(league, "GetMatchTeam", fixture.Team2Id);
            var snapshot = LegacyOpeningFpsReplay.Capture(input, firstTeam, secondTeam, live.TacticCommands, live.ElapsedTicks);
            Require(!league.TryRecordFpsMatch(fixture, seed + 1, frame.FirstScore, frame.SecondScore, mapId, snapshot) &&
                !league.TryRecordFpsMatch(fixture, seed, frame.FirstScore, frame.SecondScore, 4, snapshot) &&
                league.TryRecordFpsMatch(fixture, seed, frame.FirstScore, frame.SecondScore, mapId, snapshot),
                "A native FPS archive must match the simulated seed and map before settlement.");

            var firstMember = first[0];
            var altered = firstMember.Draft.Abilities.Select(ability => ability / 2).ToArray();
            Invoke(league, "ReplaceTrainingMember", firstMember, firstMember.Experience, Array.AsReadOnly(altered), firstMember.Draft.Endurance);
            var secondFriendly = league.GetDuePlayerFixture(league.FriendlyFixtures[1].Date, _ => false);
            Require(league.TryRecordFpsMatch(secondFriendly, 222, 16, 11), "An existing score-only result must remain supported.");
            DateTime savedDay = secondFriendly.Date.Date;
            var checkpoint = Invoke(league, "CaptureCheckpoint", savedDay);
            string json = JsonUtility.ToJson(checkpoint);
            var (loaded, loadedDay) = Reload(checkpoint, json);
            var result = Result(loaded, fixture.Date.Date);
            var replay = result.Replay;
            var archive = Result(loaded, secondFriendly.Date.Date);
            var changedRoster = loaded.GetFpsLineups(result.Fixture).Player;
            Require(loadedDay == savedDay && result.MapId == mapId && archive is { MapId: 4, Replay: null } &&
                replay.FirstTeam.Name == club.Name && replay.FirstTeam.BadgeFigure == club.BadgeFigure &&
                replay.FirstTeam.Portraits[0].CustomFigure == "1.png" && replay.Input.First[0].Nickname == "FPS Archive" &&
                changedRoster[0].Draft.Abilities.SequenceEqual(altered) && replay.Input.First[0].Abilities.SequenceEqual(input.First[0].Abilities),
                "Replay must use its frozen original input and portraits even when the saved current lineup abilities changed.");
            Require(replay.Commands.Select(CommandKey).SequenceEqual(live.TacticCommands.Select(CommandKey)), "All accepted instruction metadata must survive JSON.");

            var playback = replay.CreatePlayback(result.PlayerRounds, result.OpponentRounds);
            var received = new Trace();
            received.Add(playback.Capture());
            while (playback.ElapsedTicks < replay.FinishedTick)
            {
                playback.AdvanceTick();
                received.Add(playback.Capture());
            }
            Require(received.Hash == expected.Hash && playback.ElapsedTicks == live.ElapsedTicks &&
                playback.Capture().WinnerSide == frame.WinnerSide,
                "Replaying the serialized snapshot must reproduce every captured tick of the original native battle.");

            string oldRules = json.Replace("\"rules\":" + LegacyFpsMatchSimulation.ReplayRulesVersion, "\"rules\":-1");
            var (outdated, _) = Reload(checkpoint, oldRules);
            Require(Result(outdated, fixture.Date.Date) is { Replay: null, MapId: 3 },
                "An unsupported replay revision must keep its original historical score and suppress the recording.");
            Debug.Log($"FPS replay validated: Mirage {result.PlayerRounds}-{result.OpponentRounds} at {replay.FinishedTick} ticks, " +
                $"{replay.Commands.Count} instructions, digest {received.Hash:X16}, original portraits, revised roster and legacy scores.");
        }

        private static (LegacyFpsMatchSimulation Simulation, LegacyFpsMatchFrame Frame, Trace Trace) Play(
            LegacyFpsMatchInput input, int lastRoundOrderTick = -1)
        {
            var simulation = new LegacyFpsMatchSimulation(input);
            var trace = new Trace();
            var frame = simulation.Capture();
            trace.Add(frame);
            for (int tick = 0; tick < 25000 && !frame.WinnerSide.HasValue; tick++)
            {
                if (tick == 11)
                {
                    bool defense = simulation.IsNextRoundDefense(0);
                    Require(simulation.TrySetNextRoundPlan(0, defense ? 10001 : 1, LegacyFpsBuyMode.Eco) &&
                        simulation.TrySetNextRoundPlan(0, defense ? 10002 : 2, LegacyFpsBuyMode.HalfForceBuy) &&
                        simulation.TrySetNextRoundPlan(1, null, LegacyFpsBuyMode.ForceBuy),
                        "The history must contain each accepted same-tick command in its original order.");
                }
                if (tick == lastRoundOrderTick)
                    Require(simulation.TrySetNextRoundPlan(0, null, LegacyFpsBuyMode.FullBuy),
                        "The final in-progress round can still accept a plan for a possible next round.");
                simulation.AdvanceTick();
                frame = simulation.Capture();
                trace.Add(frame);
            }
            return (simulation, frame, trace);
        }

        private static (int, int, int, bool, int?, LegacyFpsBuyMode) CommandKey(LegacyFpsTacticCommand command) =>
            (command.Tick, command.Round, command.Side, command.IsDefense, command.TacticId, command.BuyMode);

        private static LegacyFpsStarter[] Input(IEnumerable<LegacyOpeningLeague.LeagueMember> members) => members
            .Select(member => new LegacyFpsStarter(member.Id, member.Draft.PlayerIdentity.Nickname, member.Draft.Abilities)).ToArray();

        private static LegacyOpeningFpsMatchResult Result(LegacyOpeningLeague league, DateTime day) =>
            league.GetFpsMatchResult((LegacyOpeningLeague.PlayerFixture)Invoke(league, "GetScheduledPlayerFixture", day));

        private static (LegacyOpeningLeague, DateTime) Reload(object checkpoint, string json) =>
            ((LegacyOpeningLeague, DateTime))Invoke(JsonUtility.FromJson(json, checkpoint.GetType()), "Restore");

        private static object Invoke(object target, string method, params object[] args) =>
            target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, args);

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }

        private sealed class Trace
        {
            internal ulong Hash { get; private set; } = 14695981039346656037UL;

            private void Add(int number) => Hash = unchecked((Hash ^ (uint)number) * 1099511628211UL);

            internal void Add(LegacyFpsMatchFrame frame)
            {
                Add(frame.Round);
                Add(frame.RoundTick);
                Add(frame.TicksRemaining);
                Add(frame.FirstScore);
                Add(frame.SecondScore);
                Add(frame.FirstOnDefense ? 1 : 0);
                Add(frame.BombPlanted ? 1 : 0);
                Add(frame.BombX);
                Add(frame.BombY);
                Add(frame.WinnerSide ?? -1);
                Add((int?)frame.LastRound?.Reason ?? -1);
                foreach (var player in frame.Players)
                {
                    Add(player.MemberId);
                    Add(player.X);
                    Add(player.Y);
                    Add(player.Health);
                    Add(player.Armor);
                    Add(player.Money);
                    Add(player.RoundSpend);
                    Add(player.TotalSpend);
                    Add(player.Kills);
                    Add(player.Deaths);
                    Add(player.Assists);
                    Add(player.Shots);
                    Add(player.Hits);
                    Add(BitConverter.SingleToInt32Bits(player.Damage));
                    Add(BitConverter.SingleToInt32Bits(player.Rating));
                }
                foreach (var item in frame.Events)
                {
                    Add((int)item.Kind);
                    Add(item.Side);
                    Add(item.Slot);
                }
            }
        }
    }
}
