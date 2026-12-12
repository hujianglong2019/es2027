using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;
using Random = System.Random;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningFpsReplayValidation
    {
        public static void RunKnifeRound()
        {
            var knifeType = typeof(LegacyFpsMatchSimulation).Assembly.GetType("ESportsClub.Simulation.LegacyFpsKnifeRound");
            const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
            object Knife(Random stream) => Activator.CreateInstance(knifeType, instance, null, new object[] { stream }, null);
            var expected = new[]
            {
                (Seed: 1, Winner: 1, Ct: false, Tail: 1104652174, Kills: "0:3>4,1:0>3,1:3>2,0:4>0,1:2>0,1:1>4,0:1>1,0:1>2,1:3>1"),
                (Seed: 2, Winner: 1, Ct: true, Tail: 1472412848, Kills: "1:0>2,1:3>4,0:3>1,0:3>2,0:3>4,1:0>3,1:0>1,0:0>3,1:0>0"),
                (Seed: 3, Winner: 0, Ct: true, Tail: 136914215, Kills: "0:4>3,1:4>3,0:2>4,0:4>1,0:0>2,1:0>2,1:0>0,0:4>0")
            };
            foreach (var sample in expected)
            {
                var stream = new Random(sample.Seed);
                var knife = Knife(stream);
                var events = ((IEnumerable)knifeType.GetProperty("Kills", instance).GetValue(knife)).Cast<object>();
                int Read(object strike, string name) => (int)strike.GetType().GetField(name, instance).GetValue(strike);
                Require(string.Join(",", events.Select(strike =>
                            $"{Read(strike, "Side")}:{Read(strike, "KillerSlot")}>{Read(strike, "DeadSlot")}")) == sample.Kills &&
                    (int)knifeType.GetProperty("WinnerSide", instance).GetValue(knife) == sample.Winner &&
                    (bool)knifeType.GetProperty("FirstOnDefense", instance).GetValue(knife) == sample.Ct &&
                    stream.Next() == sample.Tail,
                    "Knife eliminations, default/opponent sides and the random cursor must match the original sampled sequence.");
            }

            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("FPS Knife", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, 17729, 38467);
            league.SelectLeague(31);
            league.ConfirmTeam();
            var fixture = league.GetDuePlayerFixture(league.FriendlyFixtures[0].Date, _ => false);
            var (first, second) = league.GetFpsLineups(fixture);
            LegacyFpsMatchInput Game(int seed, bool ct) =>
                new(seed, Input(first), Input(second), firstOnDefense: ct, includesKnifeRound: true);
            foreach (var sample in expected.Take(2))
            {
                var forced = new LegacyFpsMatchSimulation(Game(sample.Seed, sample.Ct));
                Require(forced.Capture().FirstOnDefense == sample.Ct, "The knife winner must determine the true engine starting side.");
                bool acceptedWrongSide = true;
                try { _ = new LegacyFpsMatchSimulation(Game(sample.Seed, !sample.Ct)); }
                catch (ArgumentException) { acceptedWrongSide = false; }
                Require(!acceptedWrongSide, "An AI-selected opening side cannot be overridden.");
            }
            var input = Game(3, false);
            var sim = new LegacyFpsMatchSimulation(input);
            var shop = Invoke(sim, "CreateOpeningEquipmentDraft", 0);
            Require(!sim.Capture().FirstOnDefense && sim.Capture().Players[0].SecondaryWeapon == "Glock18" &&
                !(bool)Invoke(shop, "TryBuy", 1003, 0, 0) && (bool)Invoke(shop, "TryBuy", 402, 0, 0) &&
                sim.TrySetOpeningRoundPlan(0, null, LegacyFpsBuyMode.Custom, EquipmentOrders(shop)),
                "A player who wins the knife round can choose T and must get the actual T loadout and shop.");
            var trace = new Trace();
            trace.Add(sim.Capture());
            sim.AdvanceTick();
            var frame = sim.Capture();
            trace.Add(frame);
            Require(frame.Players[0].Money == 500 && frame.Players[0].SecondaryWeapon == "P250" &&
                frame.Events.Single(item => item.Plan?.Round == 1).Plan.IsDefense == false,
                "The original T pistol-round purchase must be executed against the selected side before combat.");
            while (!frame.WinnerSide.HasValue && sim.ElapsedTicks < 60000)
            {
                sim.AdvanceTick();
                frame = sim.Capture();
                trace.Add(frame);
            }
            Require(frame.WinnerSide.HasValue && sim.Rounds.Count > 15 && !sim.Rounds[14].FirstOnDefense && sim.Rounds[15].FirstOnDefense,
                "The full match must start on the selected side and switch at halftime.");
            var a = (LegacyOpeningLeague.LeagueTeam)Invoke(league, "GetMatchTeam", fixture.Team1Id);
            var b = (LegacyOpeningLeague.LeagueTeam)Invoke(league, "GetMatchTeam", fixture.Team2Id);
            var movie = LegacyOpeningFpsReplay.Capture(input, a, b, sim.TacticCommands, sim.ElapsedTicks);
            Require(league.TryRecordFpsMatch(fixture, input.Seed, frame.FirstScore, frame.SecondScore, input.MapId, movie),
                "The actual knife-selected match must enter the historical archive.");
            var saved = Invoke(league, "CaptureCheckpoint", fixture.Date.Date);
            var (restored, day) = Reload(saved, JsonUtility.ToJson(saved));
            var result = Result(restored, day);
            var playback = result.Replay.CreatePlayback(result.PlayerRounds, result.OpponentRounds);
            Require(result.Replay.Input.IncludesKnifeRound && !result.Replay.Input.FirstOnDefense && !playback.Capture().FirstOnDefense,
                "The recording must preserve the exact side and original knife random consumption.");
            var playedTrace = new Trace();
            playedTrace.Add(playback.Capture());
            while (playback.ElapsedTicks < result.Replay.FinishedTick)
            {
                playback.AdvanceTick();
                playedTrace.Add(playback.Capture());
            }
            Require(playedTrace.Hash == trace.Hash, "Full replay must match the original knife-selected game's captured frames.");
            Debug.Log($"FPS KNIFE ROUND VERIFIED starting T, {frame.FirstScore}-{frame.SecondScore} at {sim.ElapsedTicks}, digest {trace.Hash:X16}.");
        }

        public static void RunCustomEquipment() => RunCustomEquipment(false);

        public static void RunOpeningEquipment() => RunCustomEquipment(true);

        private static void RunCustomEquipment(bool withOpening)
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("FPS Equipment", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, 17729, 38467);
            league.SelectLeague(31);
            league.ConfirmTeam();
            var fixture = league.GetDuePlayerFixture(league.FriendlyFixtures[0].Date, _ => false);
            var (first, second) = league.GetFpsLineups(fixture);
            var input = new LegacyFpsMatchInput(102729, Input(first), Input(second));
            var sim = new LegacyFpsMatchSimulation(input);
            Require(!sim.TrySetNextRoundPlan(0, null, LegacyFpsBuyMode.Custom, Array.Empty<LegacyFpsEquipmentOrder>()),
                "A live round cannot open frozen equipment editing.");
            var trace = new Trace();
            trace.Add(sim.Capture());
            LegacyFpsEquipmentOrder[] openingOrders = Array.Empty<LegacyFpsEquipmentOrder>();
            if (withOpening)
            {
                var setup = Invoke(sim, "CreateOpeningEquipmentDraft", 0);
                var attackerSetup = Invoke(sim, "CreateOpeningEquipmentDraft", 1);
                Require(Enumerable.Range(0, 5).All(slot => (int)Invoke(setup, "StartingMoney", slot) == 800) &&
                    (bool)Invoke(setup, "TryBuy", 402, 0, 2) && (bool)Invoke(setup, "TryBuy", 1003, 0, 2) &&
                    (bool)Invoke(setup, "TryBuy", 1001, 1, 1) && !(bool)Invoke(setup, "TryBuy", 402, 0, 3) &&
                    !(bool)Invoke(attackerSetup, "TryBuy", 1003, 0, 1),
                    "The opening pistol round must use each starter's actual $800 wallet, CT-only kits and full transfer rules.");
                openingOrders = EquipmentOrders(setup);
                var route = sim.GetNextRoundTactics(0)[1];
                Require(sim.TrySetOpeningRoundPlan(0, route.Id, LegacyFpsBuyMode.Custom, openingOrders) &&
                    sim.TrySetNextRoundPlan(1, null, LegacyFpsBuyMode.Eco) &&
                    sim.Capture().Players[0].Money == 800 && sim.Capture().RoundTick == 0,
                    "The new round-one instruction and a legacy tick-zero round-two instruction must coexist without spending early.");
                sim.AdvanceTick();
                var firstTick = sim.Capture();
                trace.Add(firstTick);
                Require(firstTick.Round == 1 && firstTick.RoundTick == 1 && firstTick.FirstTactic == route.Name &&
                    firstTick.Players[0].Money == 100 && firstTick.Players[0].RoundSpend == 700 && firstTick.Players[1].Armor == 100 &&
                    firstTick.Players[2].SecondaryWeapon == "P250" && firstTick.Players[2].HasDefuseKit &&
                    firstTick.Events.Any(item => item.Plan?.Round == 1) &&
                    !sim.TrySetOpeningRoundPlan(0, null),
                    "The chosen pistol-round route, paid equipment and gifts must become active before the first live tick.");
            }
            while (sim.Rounds.Count == 0)
            {
                sim.AdvanceTick();
                trace.Add(sim.Capture());
            }
            var froze = sim.Capture();
            var draft = Invoke(sim, "CreateNextRoundEquipmentDraft", 0);
            bool Buy(int item, int buyer, int receiver) => (bool)Invoke(draft, "TryBuy", item, buyer, receiver);
            Require(draft != null && !Buy(202, 0, 1) && !Buy(601, 0, 1) && !Buy(1001, 0, 1),
                "A CT buyer cannot purchase a T gun, overdraw a wallet, or give body armor to a teammate.");
            Require(Buy(402, 0, 2) && Buy(1001, 0, 0) && Buy(1002, 0, 0) && Buy(1003, 1, 2) &&
                Buy(10001, 2, 3) && Buy(10001, 2, 3) && !Buy(10001, 2, 3),
                "The original team equipment edit must allow gifts, vest upgrades, and a two-flash limit.");
            var orders = EquipmentOrders(draft);
            Require(sim.TrySetNextRoundPlan(0, null, LegacyFpsBuyMode.Custom, orders) && sim.Capture().Players[0].Money == froze.Players[0].Money,
                "Confirming an equipment edit must not spend until the next real round starts.");
            sim.AdvanceTick();
            var next = sim.Capture();
            trace.Add(next);
            Require(next.Round == 2 && next.Players[0].RoundSpend == 1300 && next.Players[0].HasHelmet &&
                next.Players[0].Money == froze.Players[0].Money - 1300 && next.Players[1].RoundSpend == 400 &&
                next.Players[2].SecondaryWeapon == "P250" && next.Players[2].HasDefuseKit && next.Players[2].RoundSpend == 400 &&
                next.Players[3].EquipmentValue == 600,
                "The next playable round must receive the real givens, carry two flashes, and charge only the paying players.");
            while (!next.WinnerSide.HasValue && sim.ElapsedTicks < 60000)
            {
                if (sim.Rounds.Count == 15 && (bool)sim.GetType().GetProperty("CanEditNextRoundEquipment",
                    BindingFlags.Instance | BindingFlags.NonPublic).GetValue(sim))
                {
                    draft = Invoke(sim, "CreateNextRoundEquipmentDraft", 0);
                    Require(sim.NextRoundResetsEconomy && !sim.IsNextRoundDefense(0) &&
                        Enumerable.Range(0, 5).All(slot => (int)Invoke(draft, "StartingMoney", slot) == 800) &&
                        !Buy(1003, 0, 1) && Buy(402, 0, 1),
                        "Halftime must switch shop sides, release previous gear and reset each buyer to $800.");
                    var secondHalf = EquipmentOrders(draft);
                    Require(secondHalf.Length == 1 && sim.TrySetNextRoundPlan(0, null, LegacyFpsBuyMode.Custom, secondHalf),
                        "The new half must start with only its own purchased loadout.");
                }
                sim.AdvanceTick();
                next = sim.Capture();
                trace.Add(next);
            }
            Require(next.WinnerSide.HasValue, "The custom-equipped game must settle using actual FPS simulation.");
            var teamA = (LegacyOpeningLeague.LeagueTeam)Invoke(league, "GetMatchTeam", fixture.Team1Id);
            var teamB = (LegacyOpeningLeague.LeagueTeam)Invoke(league, "GetMatchTeam", fixture.Team2Id);
            var recording = LegacyOpeningFpsReplay.Capture(input, teamA, teamB, sim.TacticCommands, sim.ElapsedTicks);
            Require(league.TryRecordFpsMatch(fixture, input.Seed, next.FirstScore, next.SecondScore, input.MapId, recording),
                "The native result with custom equipment must enter the career archive.");
            var saved = Invoke(league, "CaptureCheckpoint", fixture.Date.Date);
            var (loaded, day) = Reload(saved, JsonUtility.ToJson(saved));
            var result = Result(loaded, day);
            Require(result.Replay.Commands.Count == (withOpening ? 4 : 2) &&
                result.Replay.Commands.Single(command => command.Round == 2 && command.Side == 0).Equipment.SequenceEqual(orders) &&
                (!withOpening || result.Replay.Commands.Single(command => command.Round == 1).Equipment.SequenceEqual(openingOrders)),
                "The original buyer and recipient assignments must persist, including the halftime reset.");
            var playback = result.Replay.CreatePlayback(result.PlayerRounds, result.OpponentRounds);
            var replayed = new Trace();
            replayed.Add(playback.Capture());
            while (playback.ElapsedTicks < result.Replay.FinishedTick)
            {
                playback.AdvanceTick();
                replayed.Add(playback.Capture());
            }
            Require(replayed.Hash == trace.Hash, "The whole saved FPS custom equipment trace must replay exactly.");
            Debug.Log($"FPS CUSTOM EQUIPMENT VERIFIED opening {withOpening}, {next.FirstScore}-{next.SecondScore} " +
                $"at {sim.ElapsedTicks}, digest {trace.Hash:X16}.");
        }

        private static LegacyFpsEquipmentOrder[] EquipmentOrders(object draft) =>
            ((IEnumerable)draft.GetType().GetProperty("Orders", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(draft)).Cast<LegacyFpsEquipmentOrder>().ToArray();

        // Captured with input seed 102729 on map 3 before changing any simulation rules.
        // This file must remain independent of the current simulation and of today's roster.
        public static void RunArchivedMirage()
        {
            var type = typeof(LegacyOpeningFpsReplay).GetNestedType("Saved", BindingFlags.NonPublic);
            string json = System.IO.File.ReadAllText("Assets/Editor/mirage-v1.json");
            var replay = (LegacyOpeningFpsReplay)Invoke(JsonUtility.FromJson(json, type), "Restore", 102729, 3);
            Require(replay != null && replay.FinishedTick == 1681 && replay.Commands.Count == 4,
                "Archived V1 Mirage must remain playable, including all four recorded orders.");
            var playback = replay.CreatePlayback(16, 13);
            var trace = new Trace();
            trace.Add(playback.Capture());
            for (int tick = 0; tick < 1681; tick++)
            {
                playback.AdvanceTick();
                trace.Add(playback.Capture());
            }
            var end = playback.Capture();
            Require(end.WinnerSide == 0 && end.FirstScore == 16 && end.SecondScore == 13 &&
                trace.Hash == 0xEBE4F64BA51A723BUL, $"V1 Mirage replay diverged: {trace.Hash:X16}.");
            Debug.Log($"Archived Mirage V1 passed: 16-13, 1681 ticks, digest {trace.Hash:X16}.");
        }

        public static void Run()
        {
            RunArchivedMirage();
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("FPS history", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, 17729, 38467);
            league.SelectLeague(31);
            var edits = league.CapturePlayerEdits();
            for (int slot = 0; slot < edits.Length; slot++)
            {
                var edit = edits[slot];
                edits[slot] = new LegacyOpeningLeague.PlayerEdit(slot == 0 ? "FPS Archive" : $"Archive {slot}",
                    $"Morgan{slot}", $"Lark{slot}", edit.Nation, slot == 0 ? "1.png" : edit.CustomFigure);
            }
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
            string json = JsonUtility.ToJson(checkpoint).Replace("\"firstOnOffense\":false,", "")
                .Replace("\"knifeRound\":false,", "");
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
