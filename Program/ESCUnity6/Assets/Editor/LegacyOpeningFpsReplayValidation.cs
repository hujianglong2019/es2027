using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;
using Trace = ESportsClub.Club.LegacyMirageValidation.Trace;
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
            var entry = ((IEnumerable)Invoke(restored, "GetMatchArchive", day)).Cast<object>().Single();
            var archiveType = entry.GetType();
            const BindingFlags recordFields = BindingFlags.Instance | BindingFlags.NonPublic;
            Require(ReferenceEquals(archiveType.GetField("Fps", recordFields).GetValue(entry), result) &&
                (bool)archiveType.GetProperty("HasReplay", recordFields).GetValue(entry) &&
                ((IEnumerable)Invoke(restored, "GetMatchArchive", day.AddDays(-1))).Cast<object>().Count() == 0,
                "Manager history must use the exact restored FPS score and recording on its recorded date.");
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
            LegacyMirageValidation.CheckArchived(System.IO.File.ReadAllText("Assets/Editor/mirage-v1.json"),
                Environment.GetEnvironmentVariable("ES2027_MIRAGE_TRACE"));
        }

        public static void Run()
        {
            RunArchivedMirage();
            RunTacticTargets();
            RunMatchActions();
            RunUtilityReplay();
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

            string oldRules = json.Replace("\"rules\":" + (int)LegacyFpsRulesVersion.V1, "\"rules\":-1");
            var (outdated, _) = Reload(checkpoint, oldRules);
            Require(Result(outdated, fixture.Date.Date) is { Replay: null, MapId: 3 },
                "An unsupported replay revision must keep its original historical score and suppress the recording.");
            Debug.Log($"FPS replay validated: Mirage {result.PlayerRounds}-{result.OpponentRounds} at {replay.FinishedTick} ticks, " +
                $"{replay.Commands.Count} instructions, digest {received.Hash:X16}, original portraits, revised roster and legacy scores.");
        }

        private static void RunTacticTargets()
        {
            var expected = new[]
            {
                (Map: 1, Count: 56, Hash: "DEB536A67263F5F3A3026C509A87BE79E2246CD2BB7F550B5D927901A434817F"),
                (Map: 2, Count: 50, Hash: "D17C54426A801E96C9BF34F70434B15FAD65D3E38D11E7CFA644DBD91EC845CD"),
                (Map: 3, Count: 39, Hash: "94FA72141D073359D0DF363557A587D0391E5DECCB554E764CA3DF57970D63FA"),
                (Map: 4, Count: 37, Hash: "9C095AD703412297DA4588018F509E228A7527353929BEA4D78413B140A8B544"),
                (Map: 5, Count: 72, Hash: "EE8D336F01CEEA445697F133847E754E80EED8B209082EA46BBD6E536BC23CA5")
            };
            var constructor = typeof(LegacyFpsBattlefield).GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance,
                null, new[] { typeof(int) }, null);
            using var sha256 = System.Security.Cryptography.SHA256.Create();
            foreach (var map in expected)
            {
                var grid = (LegacyFpsBattlefield)constructor.Invoke(new object[] { map.Map });
                var targets = new List<string>();
                foreach (bool defense in new[] { true, false })
                    foreach (var option in (IReadOnlyList<LegacyFpsTacticOption>)Invoke(grid, "GetTacticOptions", defense))
                    {
                        var tactic = Invoke(grid, "GetTactic", defense, (int?)option.Id);
                        var players = (IEnumerable)tactic.GetType().GetField("players").GetValue(tactic);
                        foreach (var player in players)
                        {
                            var orders = (IEnumerable)player.GetType().GetField("orders").GetValue(player);
                            foreach (var order in orders)
                            {
                                Type type = order.GetType();
                                if ((int)type.GetField("kind").GetValue(order) is not (2 or 3 or 4))
                                    continue;
                                var target = type.GetField("throwTarget").GetValue(order);
                                int x = (int)target.GetType().GetField("x").GetValue(target);
                                int y = (int)target.GetType().GetField("y").GetValue(target);
                                Require(x != (int)type.GetField("x").GetValue(order) ||
                                    y != (int)type.GetField("y").GetValue(order), "A throw endpoint must not be replaced by the player's waypoint.");
                                targets.Add($"{x},{y}");
                            }
                        }
                    }
                byte[] sequence = System.Text.Encoding.ASCII.GetBytes(string.Join(";", targets));
                string digest = BitConverter.ToString(sha256.ComputeHash(sequence)).Replace("-", "");
                Require(targets.Count == map.Count && digest == map.Hash, $"The throw destinations for {grid.Name} changed.");
            }
            Debug.Log($"FPS tactic data validated: {expected.Sum(map => map.Count)} throw destinations across five original maps.");
        }

        internal static (LegacyOpeningLeague League, LegacyOpeningFpsMatchResult Result) RunUtilityReplay()
        {
            const int seed = 102729, mapId = 4, route = 1;
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("FPS Utility", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, 17729, 38467);
            league.SelectLeague(31);
            league.ConfirmTeam();
            var fixture = league.GetDuePlayerFixture(league.FriendlyFixtures[0].Date, _ => false);
            var (first, second) = league.GetFpsLineups(fixture);
            var input = new LegacyFpsMatchInput(seed, Input(first), Input(second), mapId: mapId,
                firstOnDefense: false, rules: LegacyFpsRulesVersion.V3);
            var simulation = new LegacyFpsMatchSimulation(input);
            var draft = Invoke(simulation, "CreateOpeningEquipmentDraft", 0);
            var equipment = new[] { (Id: 10001, Slot: 0), (Id: 10001, Slot: 1), (Id: 10003, Slot: 2),
                (Id: 10001, Slot: 3), (Id: 10002, Slot: 3), (Id: 10003, Slot: 3) };
            foreach (var item in equipment)
                Require((bool)Invoke(draft, "TryBuy", item.Id, item.Slot, item.Slot), "The opening utility purchases must fit their actual wallets.");
            Require(simulation.TrySetOpeningRoundPlan(0, route, LegacyFpsBuyMode.Custom, EquipmentOrders(draft)),
                "Record the purchases and the authored throw tactic before kickoff.");
            var map = simulation.Battlefield;
            var tactic = Invoke(map, "GetTactic", false, (int?)route);
            var authored = ReadUtilityWaypoints(tactic);
            var observed = new HashSet<(int, int, int, int, int, int)>();
            int landings = 0;
            var trace = new Trace();
            var old = simulation.Capture();
            trace.AddUtility(old);
            LegacyFpsMatchFrame frame;
            do
            {
                Require(simulation.ElapsedTicks < 25000, "The V3 test match must finish.");
                simulation.AdvanceTick();
                frame = simulation.Capture();
                trace.AddUtility(frame);
                foreach (var action in frame.Events.Where(entry => entry.Kind == LegacyFpsMatchEventKind.UtilityLanded))
                {
                    landings++;
                    if (frame.Round != 1)
                        continue;
                    var key = (action.Slot, (int)action.Utility.Value, action.X, action.Y, action.TargetX, action.TargetY);
                    Require(action.Side == 0 && authored.Contains(key) && observed.Add(key),
                        "Only a stocked player reaching an authored throw waypoint can emit each landing.");
                    var before = old.Players[action.Slot];
                    var after = frame.Players[action.Slot];
                    bool equipDecreased = action.Utility switch
                    {
                        LegacyFpsUtility.Flashbang => after.Flashbangs == before.Flashbangs - 1 &&
                            after.HasGrenade == before.HasGrenade && after.HasSmoke == before.HasSmoke,
                        LegacyFpsUtility.Grenade => before.HasGrenade && !after.HasGrenade &&
                            after.Flashbangs == before.Flashbangs && after.HasSmoke == before.HasSmoke,
                        LegacyFpsUtility.Smoke => before.HasSmoke && !after.HasSmoke &&
                            after.Flashbangs == before.Flashbangs && after.HasGrenade == before.HasGrenade,
                        _ => false
                    };
                    Require(before.IsAlive && (!after.IsAlive || equipDecreased) && after.Money == before.Money,
                        "Each live throw must consume only its corresponding item without charging again.");
                    Debug.Log($"V3 landing: tick={simulation.ElapsedTicks}, slot={action.Slot}, item={action.Utility}, " +
                        $"waypoint=({action.X},{action.Y}), landing=({action.TargetX},{action.TargetY}).");
                }
                old = frame;
            } while (!frame.WinnerSide.HasValue);
            Require(observed.Select(landing => landing.Item2).Distinct().Count() == 3,
                $"The opening must use all three items. Saw {string.Join(",", observed.Select(item => item.Item2))}.");

            var noStock = new LegacyFpsMatchSimulation(input);
            Require(noStock.TrySetOpeningRoundPlan(0, route), "The same tactic must be available without purchases.");
            do
            {
                Require(noStock.ElapsedTicks < 400, "The no-purchase opening round must end.");
                noStock.AdvanceTick();
                var withoutPurchases = noStock.Capture();
                Require(!withoutPurchases.Events.Any(e => e.Kind == LegacyFpsMatchEventKind.UtilityLanded),
                    "A player without the required item must not produce a landing.");
            } while (noStock.Rounds.Count == 0);

            var teamA = (LegacyOpeningLeague.LeagueTeam)Invoke(league, "GetMatchTeam", fixture.Team1Id);
            var teamB = (LegacyOpeningLeague.LeagueTeam)Invoke(league, "GetMatchTeam", fixture.Team2Id);
            var movie = LegacyOpeningFpsReplay.Capture(input, teamA, teamB, simulation.TacticCommands, simulation.ElapsedTicks);
            Require(league.TryRecordFpsMatch(fixture, seed, frame.FirstScore, frame.SecondScore, mapId, movie),
                "The current rules must be saved through match settlement.");
            var checkpoint = Invoke(league, "CaptureCheckpoint", fixture.Date.Date);
            var (loaded, day) = Reload(checkpoint, JsonUtility.ToJson(checkpoint));
            var result = Result(loaded, day);
            Require(result.Replay?.Input.Rules == LegacyFpsRulesVersion.V3,
                "Career reload must select the saved V3 rules.");
            var recovered = (LegacyOpeningFpsScorecard)Invoke(result, "DisplayStatistics");
            Require(result.Statistics == null && recovered.Players.Count == 10 &&
                recovered.Players.Sum(player => player.Kills) == frame.Players.Sum(player => player.Kills) &&
                recovered.Players.Sum(player => player.TotalSpend) == frame.Players.Sum(player => player.TotalSpend) &&
                ReferenceEquals(recovered, Invoke(result, "DisplayStatistics")),
                "A replay-only result must recover and cache the original ten players' settled statistics.");
            string tracePath = Environment.GetEnvironmentVariable("ES2027_MIRAGE_TRACE");
            string directory = tracePath == null ? null : System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(tracePath));
            string archive = LegacyMirageValidation.WriteUtilityFixture(result.Replay, result.PlayerRounds, result.OpponentRounds,
                landings, trace.Hash);
            LegacyMirageValidation.CheckUtilityArchive(archive, directory == null ? null : System.IO.Path.Combine(directory, "train-v3-frames.txt"));
            if (directory != null)
                System.IO.File.WriteAllText(System.IO.Path.Combine(directory, "train-v3-utility.json"), archive);
            return (loaded, result);
        }

        private static HashSet<(int, int, int, int, int, int)> ReadUtilityWaypoints(object tactic)
        {
            var result = new HashSet<(int, int, int, int, int, int)>();
            foreach (var player in (IEnumerable)tactic.GetType().GetField("players").GetValue(tactic))
            {
                int slot = (int)player.GetType().GetField("slot").GetValue(player);
                foreach (var order in (IEnumerable)player.GetType().GetField("orders").GetValue(player))
                {
                    Type type = order.GetType();
                    int kind = (int)type.GetField("kind").GetValue(order);
                    if (kind is not (2 or 3 or 4))
                        continue;
                    var target = type.GetField("throwTarget").GetValue(order);
                    result.Add((slot, kind, (int)type.GetField("x").GetValue(order), (int)type.GetField("y").GetValue(order),
                        (int)target.GetType().GetField("x").GetValue(target), (int)target.GetType().GetField("y").GetValue(target)));
                }
            }
            return result;
        }

        internal static (LegacyOpeningLeague League, LegacyOpeningFpsMatchResult Result) RunMatchActions()
        {
            const int seed = 102729, mapId = 3;
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("FPS Actions", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, 17729, 38467);
            league.SelectLeague(31);
            league.ConfirmTeam();
            var fixture = league.GetDuePlayerFixture(league.FriendlyFixtures[0].Date, _ => false);
            var (first, second) = league.GetFpsLineups(fixture);
            var input = new LegacyFpsMatchInput(seed, Input(first), Input(second), mapId: mapId, rules: LegacyFpsRulesVersion.V2);
            var simulation = new LegacyFpsMatchSimulation(input);
            var draft = Invoke(simulation, "CreateOpeningEquipmentDraft", 0);
            var equipment = new[] { (Id: 10001, Payer: 0), (Id: 10002, Payer: 1), (Id: 10003, Payer: 2) };
            foreach (var item in equipment)
                Require((bool)Invoke(draft, "TryBuy", item.Id, item.Payer, 0), "All three opening purchases must reach the selected player.");
            Require(simulation.TrySetOpeningRoundPlan(0, null, LegacyFpsBuyMode.Custom, EquipmentOrders(draft)),
                "The first-round equipment must be recorded as a replay command.");

            var liveTrace = new Trace();
            var progress = new List<LegacyFpsBombAction?>();
            var inventories = new List<(int Flashbangs, bool HasGrenade, bool HasSmoke)[]>();
            int plants = 0, defuses = 0;
            var frame = simulation.Capture();
            while (true)
            {
                liveTrace.Add(frame);
                progress.Add(frame.BombAction);
                inventories.Add(frame.Players.Select(player => (player.Flashbangs, player.HasGrenade, player.HasSmoke)).ToArray());
                if (simulation.ElapsedTicks == 1)
                    Require(inventories[1][0] == (1, true, true) && inventories[0][0] == (0, false, false),
                        "The captured inventory must reflect purchases only when the first round advances.");
                if (frame.BombAction is { } action)
                {
                    var actor = frame.Players[action.Side * 5 + action.Slot];
                    int requiredTicks = action.Kind == LegacyFpsBombActionKind.Plant ? 4 : actor.HasDefuseKit ? 6 : 11;
                    Require(actor.IsAlive && action.CompletedTicks > 0 && action.CompletedTicks < requiredTicks &&
                        action.RequiredTicks == requiredTicks && frame.BombPlanted == (action.Kind == LegacyFpsBombActionKind.Defuse),
                        "The action must describe a living player, the correct phase and the actual number of required ticks.");
                }
                foreach (var entry in frame.Events.Where(entry => entry.Kind is LegacyFpsMatchEventKind.BombPlanted or LegacyFpsMatchEventKind.BombDefused))
                {
                    LegacyFpsBombActionKind kind = entry.Kind == LegacyFpsMatchEventKind.BombPlanted
                        ? LegacyFpsBombActionKind.Plant : LegacyFpsBombActionKind.Defuse;
                    var previous = progress[^2];
                    Require(previous.HasValue && previous.Value.Kind == kind && previous.Value.Side == entry.Side &&
                        previous.Value.Slot == entry.Slot && previous.Value.CompletedTicks + 1 == previous.Value.RequiredTicks &&
                        !frame.BombAction.HasValue, "Completing the action must clear the progress of the last active player.");
                    if (kind == LegacyFpsBombActionKind.Plant) plants++;
                    else defuses++;
                }
                if (frame.WinnerSide.HasValue)
                    break;
                Require(simulation.ElapsedTicks < 25000, "The V2 reference must end.");
                simulation.AdvanceTick();
                frame = simulation.Capture();
            }
            Require(plants > 0 && defuses > 0, $"Expected both actions in the reference match. Plants={plants}, defuses={defuses}.");
            var teamA = (LegacyOpeningLeague.LeagueTeam)Invoke(league, "GetMatchTeam", fixture.Team1Id);
            var teamB = (LegacyOpeningLeague.LeagueTeam)Invoke(league, "GetMatchTeam", fixture.Team2Id);
            var recording = LegacyOpeningFpsReplay.Capture(input, teamA, teamB, simulation.TacticCommands, simulation.ElapsedTicks);
            Require(league.TryRecordFpsMatch(fixture, seed, frame.FirstScore, frame.SecondScore, mapId, recording),
                "The league must settle and store a V2 match.");
            var checkpoint = Invoke(league, "CaptureCheckpoint", fixture.Date.Date);
            string json = JsonUtility.ToJson(checkpoint);
            var (loaded, day) = Reload(checkpoint, json);
            var result = Result(loaded, day);
            Require(result.Replay.Input.Rules == LegacyFpsRulesVersion.V2 && result.Replay.Commands.Count == 1 && json.Contains("\"rules\":2", StringComparison.Ordinal),
                "The replay must retain the V2 rules and opening commands.");
            var playback = result.Replay.CreatePlayback(result.PlayerRounds, result.OpponentRounds);
            var replayTrace = new Trace();
            for (int tick = 0; tick <= result.Replay.FinishedTick; tick++)
            {
                var played = playback.Capture();
                replayTrace.Add(played);
                Require(Nullable.Equals(played.BombAction, progress[tick]) && inventories[tick].SequenceEqual(
                        played.Players.Select(player => (player.Flashbangs, player.HasGrenade, player.HasSmoke))),
                    $"Saved V2 action progress and equipment must reproduce tick {tick}.");
                if (tick < result.Replay.FinishedTick)
                    playback.AdvanceTick();
            }
            Require(replayTrace.Hash == liveTrace.Hash, "The V2 match must reproduce the score, economy, combat and round results.");
            var (future, _) = Reload(checkpoint, json.Replace("\"rules\":2", "\"rules\":99"));
            var unsupported = Result(future, day);
            Require(unsupported.Replay == null && unsupported.PlayerRounds == result.PlayerRounds &&
                unsupported.OpponentRounds == result.OpponentRounds, "Future rules must keep the original score.");
            Debug.Log($"FPS V2 replay validated: {plants} plants, {defuses} defuses at {playback.ElapsedTicks} ticks, opening equipment and unknown rules.");
            return (loaded, result);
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
    }
}
