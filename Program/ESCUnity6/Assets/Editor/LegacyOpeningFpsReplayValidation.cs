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
            ValidateFpsPurchaseCancellation(sim);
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
            var appearances = (Dictionary<int, LegacyOpeningFpsMatchResult>)Invoke(restored, "FpsFirstAppearances", result.Fixture);
            Require(result.Statistics == null && appearances.Count == 5 &&
                movie.Input.First.All(player => appearances.TryGetValue(player.MemberId, out var map) && map == result),
                "A replay-only match must identify the recorded home five for win bonuses without simulating it again.");
            var entry = ((IEnumerable)Invoke(restored, "GetMatchArchive", day)).Cast<object>().Single();
            var archiveType = entry.GetType();
            string history = (string)Invoke(entry, "Describe", restored);
            string mapName = LegacyFpsBattlefield.AvailableMaps.Single(map => map.MapId == result.MapId).Name;
            Require(history.IndexOf(mapName, StringComparison.OrdinalIgnoreCase) >= 0 &&
                history.Contains($"{result.PlayerRounds} : {result.OpponentRounds}"),
                "The archive row must identify the restored map and its actual round score.");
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

        private static void ValidateFpsPurchaseCancellation(LegacyFpsMatchSimulation simulation)
        {
            var draft = Invoke(simulation, "CreateOpeningEquipmentDraft", 0);
            var owned = EquipmentOrders(draft);
            bool Remove(int index) => (bool)Invoke(draft, "TryCancelPurchase", index);
            int Unassigned() => (int)draft.GetType().GetProperty("UnassignedSpend",
                BindingFlags.Instance | BindingFlags.NonPublic).GetValue(draft);
            Require(owned.Length >= 5 && !Remove(-1) && !Remove(0) && !Remove(owned.Length) &&
                EquipmentOrders(draft).SequenceEqual(owned), "Existing pistols cannot be cancelled for cash.");
            Require((bool)Invoke(draft, "TryBuy", 402, 0, 2) && (bool)Invoke(draft, "TryBuy", 402, 1, 2) &&
                Unassigned() == 300 && Remove(owned.Length) && Unassigned() == 0 &&
                (bool)Invoke(draft, "TryBuy", 1001, 0, 0) && !(bool)Invoke(draft, "TryBuy", 1001, 1, 1),
                "Cancelling a displaced gift must restore only its buyer's budget.");
            var remaining = EquipmentOrders(draft).Where(order => order.purchase).ToArray();
            Require(remaining.Length == 2 && remaining[0].itemId == 402 && remaining[0].from == 1 &&
                remaining[0].to == 2 && remaining[1].itemId == 1001 && remaining[1].from == 0 &&
                simulation.ElapsedTicks == 0 && simulation.TacticCommands.Count == 0,
                "Draft edits must leave the second payer, recipient and live round intact.");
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
                int pistolIndex = EquipmentOrders(setup).Length;
                Require(Enumerable.Range(0, 5).All(slot => (int)Invoke(setup, "StartingMoney", slot) == 800) &&
                    (bool)Invoke(setup, "TryBuy", 402, 1, 2) && !(bool)Invoke(setup, "TryBuy", 1001, 1, 1) &&
                    (bool)Invoke(setup, "TryChangeBuyer", pistolIndex, 0, 1001) &&
                    (bool)Invoke(setup, "TryBuy", 1003, 0, 2) && !(bool)Invoke(setup, "TryBuy", 402, 0, 3) &&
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
                    firstTick.Players[1].RoundSpend == 650 && firstTick.Players[2].RoundSpend == 0 &&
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
            int vest = Array.FindIndex(orders, row => row.purchase && row.itemId == 1001);
            Require(vest >= 0 && (int)Invoke(draft, "PurchasePrice", vest + 1) == 350 &&
                (bool)Invoke(draft, "TryCancelPurchase", vest) && (int)Invoke(draft, "PurchasePrice", vest) == 1000 &&
                (bool)Invoke(draft, "TryCancelPurchase", vest) && EquipmentOrders(draft).Count(row => row.purchase) == 4 &&
                (bool)Invoke(draft, "TryReplace", orders) && EquipmentOrders(draft).SequenceEqual(orders),
                "Removing a vest must reprice the helmet bundle. Removing both must leave gifts and utility intact.");
            Require(sim.TrySetNextRoundPlan(0, null, LegacyFpsBuyMode.Custom, orders) && sim.Capture().Players[0].Money == froze.Players[0].Money,
                "Confirming an equipment edit must not spend until the next real round starts.");
            sim.AdvanceTick();
            var next = sim.Capture();
            trace.Add(next);
            void CheckReceipt(LegacyFpsMatchFrame frame)
            {
                var receipt = Invoke(frame, "RoundReceipt", 0);
                if (frame.Round == 2)
                    Require(receipt != null && EquipmentOrders(receipt).SequenceEqual(orders) &&
                        (int)Invoke(receipt, "Cost", vest + 1) == 350 && (int)Invoke(receipt, "Spent", 0) == 1300 &&
                        (int)Invoke(receipt, "Spent", 3) == 0,
                        "The receipt must use the actual upgrade price and distinguish gifts from personal purchases.");
                if (frame.Round == 3)
                    Require(receipt == null, "Standard purchases must not inherit the previous receipt.");
                if (frame.Round == 16)
                    Require(receipt != null && EquipmentOrders(receipt).Single().to == 1 &&
                        (int)Invoke(receipt, "Spent", 0) == 300 && frame.Players[0].Money == 500 &&
                        frame.Players[1].SecondaryWeapon == "P250", "Halftime must issue the gift from the reset budget.");
            }
            CheckReceipt(next);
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
                    Require(Buy(402, 1, 1) && (bool)Invoke(draft, "TryCancelPurchase", 1) &&
                        (bool)Invoke(draft, "TryAssign", 0, 1),
                        "After switching sides a cancelled replacement must leave the first gift available to reassign.");
                    var secondHalf = EquipmentOrders(draft);
                    Require(secondHalf.Length == 1 && sim.TrySetNextRoundPlan(0, null, LegacyFpsBuyMode.Custom, secondHalf),
                        "The new half must start with only its own purchased loadout.");
                }
                sim.AdvanceTick();
                next = sim.Capture();
                if (next.RoundTick == 1)
                    CheckReceipt(next);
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
                var recorded = playback.Capture();
                if (recorded.RoundTick == 1)
                    CheckReceipt(recorded);
                replayed.Add(recorded);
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
            RunCurrentRules();
            RunClutchMovement();
            RunRoundBehavior();
            RunShotgunDamage();
            RunRoundOverall();
            RunCombatContinuity();
            RunSkillCriticalBonus();
            RunAutomaticEconomy();
            RunPresetPurchases();
            RunAutomaticEquipmentTransfers();
            RunOriginalRandomReplay(LegacyFpsRulesVersion.V15, 0x6BE5EC1CAD27F0C6UL);
            // Career replay fixture from Relay-20261215-230000, separate from the original trace comparison.
            RunOriginalRandomReplay(LegacyFpsRulesVersion.V16, 0xA7EF8158B37CE6DBUL);
            RunOriginalRandomReplay(LegacyFpsRulesVersion.V17, 0x01BA353804A8807AUL);
            RunOriginalRandomReplay(LegacyFpsRulesVersion.V18, 0x9CFFC5714D90AE03UL);
            RunOriginalRandomReplay(LegacyFpsRulesVersion.V19, 0x9CFFC5714D90AE03UL);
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
            object[] historyRows = ((IEnumerable)Invoke(loaded, "GetMatchArchive", savedDay)).Cast<object>().ToArray();
            Require(historyRows.Length == 2, "Both friendly results must be in history.");
            string scoreOnlyRow = (string)Invoke(historyRows[0], "Describe", loaded);
            Require(scoreOnlyRow.Contains("Train") && scoreOnlyRow.Contains("16 : 11") &&
                ((string)Invoke(historyRows[1], "Describe", loaded)).Contains($"{result.PlayerRounds} : {result.OpponentRounds}"),
                "History must show the score-only map first and keep the older recording's actual score.");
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
            // Original CSMap._ctTactics then _tTactics, ordered by player and action.
            // Hash each (tactic, slot, index, x, y, wait, aimX, aimY) tuple, including self-aims.
            var aimChecks = new[]
            {
                (Count: 114, Hash: "8DB3DF64BF54A7B402AE9BB7B12B2134B4B98182A0B0F8F7F5AE5ADD5ED53F94"),
                (Count: 71, Hash: "E0B5BEF41DF1F22BF6B8424C11666F503AA4AAE1D5864074D7788BC708904841"),
                (Count: 65, Hash: "5A4B898E40134A7AE41B9E0E92F1DAB51D38B351BE8967FF8BDD0918A29CDAE0"),
                (Count: 48, Hash: "8679631529DE3AF93147F41348E17F47AAD72A8A2E241A86C88F438F5BA56A27"),
                (Count: 59, Hash: "0B1014D735B2CBB6E017C5DAE3D2D17EB7C2E6DA0BE25735445C7075C96D9052")
            };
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
                var aims = new List<string>();
                foreach (bool defense in new[] { true, false })
                    foreach (var option in (IReadOnlyList<LegacyFpsTacticOption>)Invoke(grid, "GetTacticOptions", defense))
                    {
                        var tactic = Invoke(grid, "GetTactic", defense, (int?)option.Id);
                        var players = (IEnumerable)tactic.GetType().GetField("players").GetValue(tactic);
                        foreach (var player in players)
                        {
                            var orders = (IEnumerable)player.GetType().GetField("orders").GetValue(player);
                            int index = -1;
                            foreach (var order in orders)
                            {
                                index++;
                                Type type = order.GetType();
                                if ((int)type.GetField("kind").GetValue(order) == 1)
                                {
                                    var point = type.GetField("aimTarget").GetValue(order);
                                    aims.Add(string.Join(",", option.Id, player.GetType().GetField("slot").GetValue(player), index,
                                        type.GetField("x").GetValue(order), type.GetField("y").GetValue(order), type.GetField("wait").GetValue(order),
                                        point.GetType().GetField("x").GetValue(point), point.GetType().GetField("y").GetValue(point)));
                                }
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
                var expectedAim = aimChecks[map.Map - 1];
                string aimDigest = BitConverter.ToString(sha256.ComputeHash(System.Text.Encoding.ASCII.GetBytes(string.Join(";", aims)))).Replace("-", "");
                Require(aims.Count == expectedAim.Count && aimDigest == expectedAim.Hash, $"The aim points for {grid.Name} changed.");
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
            var resaved = Invoke(future, "CaptureCheckpoint", day);
            string futureJson = JsonUtility.ToJson(resaved);
            var (again, _) = Reload(resaved, futureJson);
            var appearances = (IDictionary)Invoke(again, "FpsFirstAppearances", Result(again, day).Fixture);
            Require(futureJson.Contains("\"rules\":99", StringComparison.Ordinal) && Result(again, day).Replay == null &&
                again.Balance == loaded.Balance && appearances.Count == 5 && first.All(member => appearances.Contains(member.Id)),
                "Resaving must retain the five recorded participants and settlement without enabling playback.");
            var savedMap = ((Array)resaved.GetType().GetField("fpsResults").GetValue(resaved)).GetValue(0);
            var movie = savedMap.GetType().GetField("replay").GetValue(savedMap);
            var home = movie.GetType().GetField("first").GetValue(movie);
            var roster = (Array)home.GetType().GetField("players").GetValue(home);
            roster.SetValue(roster.GetValue(0), 1);
            try
            {
                Reload(resaved, JsonUtility.ToJson(resaved));
                throw new InvalidOperationException("An unsupported recording accepted a repeated starter.");
            }
            catch (TargetInvocationException error) when (error.InnerException is System.IO.InvalidDataException invalid &&
                invalid.Message.Contains("recording teams")) { }
            Debug.Log($"FPS V2 replay validated: {plants} plants, {defuses} defuses at {playback.ElapsedTicks} ticks, opening equipment and unknown rules.");
            return (loaded, result);
        }

        private static void RunCurrentRules()
        {
            const int seed = 102729, mapId = 3;
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("FPS Current Rules", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, 17729, 38467);
            league.SelectLeague(31);
            league.ConfirmTeam();
            var fixture = league.GetDuePlayerFixture(league.FriendlyFixtures[0].Date, _ => false);
            var (first, second) = league.GetFpsLineups(fixture);
            LegacyFpsMatchInput Match(LegacyFpsRulesVersion rules) =>
                new(seed, Input(first), Input(second), mapId: mapId, rules: rules);

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            foreach (var version in new[] { LegacyFpsRulesVersion.V4, LegacyFpsRulesVersion.V5 })
            {
                bool current = version == LegacyFpsRulesVersion.V5;
                var simulation = new LegacyFpsMatchSimulation(Match(version));
                var teams = (Array)simulation.GetType().GetField("teams", flags).GetValue(simulation);
                var ct = (Array)teams.GetValue(0);
                var t = (Array)teams.GetValue(1);
                object player = ct.GetValue(0);
                var type = player.GetType();
                void Set(object item, string field, object value) => type.GetField(field, flags).SetValue(item, value);

                foreach (var (side, slot, price, weapon) in new[] { (0, 0, 3100, "M4A1"), (1, 0, 2700, "AK47") })
                {
                    bool defense = side == 0;
                    var buyer = (defense ? ct : t).GetValue(slot);
                    Set(buyer, "Money", price);
                    Invoke(simulation, "BuyEquipment", buyer, defense, false);
                    Require((simulation.Capture().Players[side * 5 + slot].PrimaryWeapon == weapon) != current,
                        "V5 must refuse an exact-price automatic rifle while V4 retains its original purchase.");
                    buyer = (defense ? ct : t).GetValue(slot + 1);
                    Set(buyer, "Money", price + 1);
                    Invoke(simulation, "BuyEquipment", buyer, defense, false);
                    var paid = simulation.Capture().Players[side * 5 + slot + 1];
                    Require(paid.PrimaryWeapon == weapon && paid.Money == 1, "Both rules must allow a rifle with one dollar left.");
                }
                Set(ct.GetValue(2), "Money", 1000);
                Set(ct.GetValue(3), "Money", 650);
                Set(ct.GetValue(4), "Money", 400);
                for (int slot = 2; slot < 5; slot++)
                    Invoke(simulation, "BuyEquipment", ct.GetValue(slot), true, false);
                var gear = simulation.Capture().Players;
                Require(gear[2].HasHelmet != current && gear[3].Armor == (current ? 0 : 100) &&
                    gear[4].HasDefuseKit != current, "Auto armor and kits must obey the versioned price boundary.");

                // This straight section of Mirage provides visible opponents at 1, 10 and 11 tiles.
                var origin = new Vector2Int(4, 27);
                var atRangeLimit = new Vector2Int(14, 27);
                var beyondRange = new Vector2Int(15, 27);
                var occluded = new Vector2Int(6, 21);
                Require(simulation.Battlefield.IsVisible(origin, beyondRange) &&
                    simulation.Battlefield.IsWalkable(occluded.x, occluded.y) && !simulation.Battlefield.IsVisible(origin, occluded),
                    "The test positions must provide a clear straight section and a walkable tile behind cover.");
                object farther = t.GetValue(0), nearer = t.GetValue(1);
                Set(player, "Position", origin);
                Set(farther, "Position", atRangeLimit);
                Set(nearer, "Position", new Vector2Int(5, 27));
                for (int slot = 2; slot < 5; slot++)
                    Set(t.GetValue(slot), "Health", 0);
                Require(ReferenceEquals(Invoke(simulation, "SelectCombatTarget", player), nearer),
                    "Both versions must initially acquire the closest visible opponent.");
                Set(player, "Target", farther);
                Require(ReferenceEquals(Invoke(simulation, "SelectCombatTarget", player), current ? farther : nearer),
                    "V5 must keep a visible current opponent instead of switching to a closer one.");
                Set(farther, "Position", beyondRange);
                Require((bool)Invoke(simulation, "CanAttack", player, farther) != current &&
                    ReferenceEquals(Invoke(simulation, "SelectCombatTarget", player), nearer),
                    "V5 must stop pursuing a visible opponent outside the original ten-tile range.");
                Set(farther, "Position", occluded);
                Require(ReferenceEquals(Invoke(simulation, "SelectCombatTarget", player), nearer),
                    "A target that breaks line of sight must be replaced.");
                Set(farther, "Position", atRangeLimit);
                Set(farther, "Health", 0);
                Require(ReferenceEquals(Invoke(simulation, "SelectCombatTarget", player), nearer),
                    "An eliminated target must be replaced.");
            }

            VerifyRulesReplay(league, fixture, Match(LegacyFpsRulesVersion.V5), 0x6D443AC28F7B9C23UL);
        }

        private static void RunClutchMovement()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("FPS Clutch", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, 17729, 38467);
            league.SelectLeague(31);
            league.ConfirmTeam();
            var fixture = league.GetDuePlayerFixture(league.FriendlyFixtures[0].Date, _ => false);
            var (first, second) = league.GetFpsLineups(fixture);
            LegacyFpsMatchInput Match(int map) =>
                new(102729, Input(first), Input(second), mapId: map, rules: LegacyFpsRulesVersion.V6);

            foreach (var (mapId, expectedA, expectedB) in new[] { (1, 6, 5), (2, 5, 5), (3, 6, 5), (4, 8, 8), (5, 5, 5) })
            {
                var (played, end, _) = Play(Match(mapId));
                var map = played.Battlefield;
                Require(end.WinnerSide.HasValue && played.Rounds.Any(round => round.Reason == LegacyFpsRoundReason.BombExploded ||
                    round.Reason == LegacyFpsRoundReason.BombDefused), $"{map.Name} must complete a V6 match with a resolved bomb round.");
                foreach (bool a in new[] { true, false })
                {
                    var site = map.GetBombSites(a).Single();
                    var cover = (List<Vector2Int>)Invoke(map, "GetVisibleCover", site);
                    Require(cover.Count == (a ? expectedA : expectedB) &&
                        cover.All(tile => map.IsVisible(site, tile) && map.IsWalkable(tile.x, tile.y)),
                        $"{map.Name} must have the original visible cover on both bomb sites.");
                }
            }

            var input = Match(3);
            var simulation = new LegacyFpsMatchSimulation(input);
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            static void Set(object owner, string field, object value) => owner.GetType().GetField(field, flags).SetValue(owner, value);
            static T Read<T>(object owner, string field) => (T)owner.GetType().GetField(field, flags).GetValue(owner);
            var teams = Read<Array>(simulation, "teams");
            object defuser = ((Array)teams.GetValue(0)).GetValue(0);
            object support = ((Array)teams.GetValue(0)).GetValue(1);
            object attacker = ((Array)teams.GetValue(1)).GetValue(0);
            var bomb = simulation.Battlefield.GetBombSites(true).Single();
            var coverA = (List<Vector2Int>)Invoke(simulation.Battlefield, "GetVisibleCover", bomb);
            Set(simulation, "bombPlanted", true);
            Set(simulation, "bombPosition", bomb);
            Set(simulation, "bombTime", 21);
            Set(simulation, "defenseRetaking", true);
            Set(simulation, "defuser", defuser);
            Set(defuser, "Position", bomb);
            Invoke(simulation, "AdvanceAfterPlant", defuser);
            Require(simulation.Capture().BombAction?.CompletedTicks == 1, "The chosen CT must start defusing at the planted bomb.");
            Invoke(simulation, "AdvanceAfterPlant", support);
            Invoke(simulation, "AdvanceAfterPlant", attacker);
            Require(coverA.Contains(Read<Vector2Int>(support, "Destination")) && coverA.Contains(Read<Vector2Int>(attacker, "Destination")),
                "The other CT and T must move to authored cover visible from the planted site.");

            Set(simulation, "bombTime", 20);
            Set(attacker, "Position", bomb);
            Invoke(simulation, "AdvanceAfterPlant", attacker);
            Require(Read<Vector2Int>(attacker, "Destination") == new Vector2Int(19, 19),
                "At 20 ticks the T must choose the closest visible tile beyond ten tiles from the bomb.");
            var fallback = (Vector2Int)Invoke(simulation.Battlefield, "FindBombEvacuationTile", bomb, bomb, 1600);
            Require(fallback == new Vector2Int(17, 29),
                "Without a tile beyond the safety radius, select the farthest visible tile.");
            Invoke(simulation, "AdvanceAfterPlant", defuser);
            Require(simulation.Capture().BombAction?.CompletedTicks == 2, "The CT must continue an active defuse late in the countdown.");

            Set(simulation, "defenseRetaking", false);
            Set(simulation, "defuseProgress", 0);
            Set(simulation, "bombTime", 21);
            Set(support, "Position", bomb);
            Invoke(simulation, "AdvanceAfterPlant", support);
            var savedSpawn = Read<Vector2Int>(support, "Destination");
            Invoke(simulation, "AdvanceAfterPlant", support);
            Require(simulation.Battlefield.GetSpawns(false).Contains(savedSpawn) &&
                Read<Vector2Int>(support, "Destination") == savedSpawn, "A CT saving a weapon must keep the single selected T spawn.");
            Set(simulation, "bombTime", 20);
            Set(support, "Position", bomb);
            Invoke(simulation, "AdvanceAfterPlant", support);
            Require(Read<Vector2Int>(support, "Destination") == new Vector2Int(19, 19),
                "With no active defuse, nearby CTs saving weapons must leave the blast area on the last 20 ticks.");

            VerifyRulesReplay(league, fixture, input, 0x3B31CAD0FA73AB48UL);
        }

        private static void RunRoundBehavior()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("FPS Round Behavior", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, 17729, 38467);
            league.SelectLeague(31);
            league.ConfirmTeam();
            var fixture = league.GetDuePlayerFixture(league.FriendlyFixtures[0].Date, _ => false);
            var (first, second) = league.GetFpsLineups(fixture);
            LegacyFpsMatchInput Match(int map) =>
                new(102729, Input(first), Input(second), mapId: map, rules: LegacyFpsRulesVersion.V7);
            var input = Match(3);
            var simulation = new LegacyFpsMatchSimulation(input);
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            static void Set(object owner, string field, object value) => owner.GetType().GetField(field, flags).SetValue(owner, value);
            static object Read(object owner, string field) => owner.GetType().GetField(field, flags).GetValue(owner);
            var teams = (Array)Read(simulation, "teams");
            var ct = (Array)teams.GetValue(0);
            var t = (Array)teams.GetValue(1);
            var dropper = ct.GetValue(0);
            var picker = t.GetValue(0);
            var secondPicker = t.GetValue(1);
            var origin = new Vector2Int(4, 27);
            var adjacent = new Vector2Int(5, 27);
            Set(dropper, "Position", adjacent);
            Set(picker, "Position", origin);
            Set(secondPicker, "Position", origin);
            Set(dropper, "Money", 3101);
            Set(picker, "Money", 2701);
            Invoke(simulation, "BuyEquipment", dropper, true, false);
            Invoke(simulation, "BuyEquipment", picker, false, false);
            Invoke(simulation, "DropPrimaryWeapon", dropper);
            Set(simulation, "roundTick", 4);
            Invoke(simulation, "SearchGroundWeapons", picker);
            Require(simulation.Capture().Players[5].PrimaryWeapon == "AK47", "The search must pause after tick three until a kill.");
            Set(simulation, "roundHadKill", true);
            Invoke(simulation, "SearchGroundWeapons", picker);
            Invoke(simulation, "SearchGroundWeapons", secondPicker);
            Invoke(simulation, "SearchGroundWeapons", secondPicker);
            var after = simulation.Capture();
            var pickups = after.Events.Where(item => item.Kind == LegacyFpsMatchEventKind.WeaponPickedUp).ToArray();
            Require(after.Players[5].PrimaryWeapon == "M4A1" && after.Players[5].Money == 1 &&
                after.Players[5].RoundSpend == 0 && after.Players[6].PrimaryWeapon == "AK47" &&
                pickups.Length == 2 && pickups[0].X == adjacent.x && pickups[0].Y == adjacent.y,
                "Nearby players may exchange dropped weapons once without charging a purchase.");

            Set(dropper, "Position", origin);
            Set(picker, "Position", adjacent);
            Set(secondPicker, "Position", new Vector2Int(6, 21));
            foreach (object player in ct.Cast<object>().Concat(t.Cast<object>()))
                Set(player, "OrderIndex", int.MaxValue);
            for (int slot = 2; slot < 5; slot++)
                Set(t.GetValue(slot), "Health", 0f);
            var signal = simulation.GetType().GetNestedType("Stimulation", BindingFlags.NonPublic);
            var combat = Enum.Parse(signal, "Combat");
            Invoke(simulation, "StimulateOpponents", dropper, combat);
            Require(Read(picker, "StimulationTarget") == null && Read(secondPicker, "StimulationTarget") == null,
                "A local signal reaches only the nearest opponent and is ignored if the source is visible.");
            Invoke(simulation, "ReceiveStimulation", secondPicker, origin, combat, 1f);
            Require(Equals(Read(secondPicker, "StimulationTarget"), origin) &&
                (int)Read(secondPicker, "StimulationCooldown") == 10,
                "An eligible opponent behind cover can react to a local signal and must start its cooldown.");
            Invoke(simulation, "ReceiveStimulation", secondPicker, adjacent, combat, 1f);
            Require(Equals(Read(secondPicker, "StimulationTarget"), origin),
                "The local cooldown must prevent a second signal from replacing the destination.");
            Invoke(simulation, "StimulateOpponents", dropper, Enum.Parse(signal, "BombAction"));
            Require(Equals(Read(picker, "StimulationTarget"), origin) &&
                Equals(Read(secondPicker, "StimulationTarget"), origin) && Read(ct.GetValue(1), "StimulationTarget") == null,
                "Bomb signals must reach both eligible opponents and leave the sender's team alone.");
            Require((bool)Invoke(simulation, "RespondToStimulation", picker) &&
                Equals(Read(picker, "Position"), origin) && !(bool)Invoke(simulation, "RespondToStimulation", picker) &&
                Read(picker, "StimulationTarget") == null, "Responding must move to the source and clear the signal on arrival.");

            var site = simulation.Battlefield.GetBombSites(true).Single();
            Set(dropper, "Position", site);
            Invoke(simulation, "FaceHotPoint", dropper);
            var points = (IReadOnlyList<Vector2Int>)Invoke(simulation.Battlefield, "GetVisibleHotPoints", site);
            Require(points.Contains(site + (Vector2Int)Read(dropper, "Facing")),
                "Holding the bomb site must face an authored visible hotspot.");
            foreach (var map in LegacyFpsBattlefield.AvailableMaps.Where(map => map.MapId != input.MapId))
            {
                var (_, end, _) = Play(Match(map.MapId));
                Require(end.WinnerSide.HasValue, $"{map.Name} must finish a V7 match.");
            }
            VerifyRulesReplay(league, fixture, input, 0xC22C8E331AD6B6ACUL);
        }

        private static void RunShotgunDamage()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("FPS Equipment", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, 17729, 38467);
            league.SelectLeague(31);
            league.ConfirmTeam();
            var fixture = league.GetDuePlayerFixture(league.FriendlyFixtures[0].Date, _ => false);
            var (first, second) = league.GetFpsLineups(fixture);
            var firstLineup = Input(first);
            var secondLineup = Input(second);
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;

            foreach (var (item, name, pellets, defense) in new[]
            {
                (501, "Mag7", 8, true), (502, "Nova", 9, true), (503, "SawedOff", 8, false),
                (504, "XM1014", 6, true), (402, "P250", 1, true),
            })
            {
                float legacy = Damage(Prepare(Match(3, LegacyFpsRulesVersion.V7, defense), item, name));
                float restored = Damage(Prepare(Match(3, LegacyFpsRulesVersion.V8, defense), item, name));
                Require(legacy > 0 && Mathf.Abs(restored - legacy * pellets) < 0.001f,
                    $"The original {name} must deal {pellets} projectile(s) of damage per successful burst.");
            }

            var input = Match(3, LegacyFpsRulesVersion.V8, true);
            var trace = new Trace();
            var (live, end, hits) = Finish(input, trace);
            foreach (var map in LegacyFpsBattlefield.AvailableMaps.Where(map => map.MapId != input.MapId))
                hits += Finish(Match(map.MapId, LegacyFpsRulesVersion.V8, true)).Hits;
            Require(hits > 0, "The five live matches must exercise actual Nova hits.");
            var teamA = (LegacyOpeningLeague.LeagueTeam)Invoke(league, "GetMatchTeam", fixture.Team1Id);
            var teamB = (LegacyOpeningLeague.LeagueTeam)Invoke(league, "GetMatchTeam", fixture.Team2Id);
            var recording = LegacyOpeningFpsReplay.Capture(input, teamA, teamB, live.TacticCommands, live.ElapsedTicks);
            Require(end.WinnerSide.HasValue && league.TryRecordFpsMatch(fixture, input.Seed, end.FirstScore, end.SecondScore,
                input.MapId, recording), "The V8 shotgun match must enter the normal career archive.");
            var saved = Invoke(league, "CaptureCheckpoint", fixture.Date.Date);
            var (loaded, day) = Reload(saved, JsonUtility.ToJson(saved));
            var result = Result(loaded, day);
            Require(result.Replay.Input.Rules == LegacyFpsRulesVersion.V8 &&
                result.Replay.Commands.Any(command => command.Equipment.Any(order => order.itemId == 502 && order.purchase)),
                "The reload must preserve the new rule version and the Nova purchase.");
            var playback = result.Replay.CreatePlayback(result.PlayerRounds, result.OpponentRounds);
            var replayed = new Trace();
            replayed.Add(playback.Capture(), includeRoundBehavior: true);
            while (playback.ElapsedTicks < result.Replay.FinishedTick)
            {
                playback.AdvanceTick();
                replayed.Add(playback.Capture(), includeRoundBehavior: true);
            }
            Require(trace.Hash == 0xDA91CC17C9AEF4CCUL && replayed.Hash == trace.Hash,
                "The V8 match with a stored shotgun purchase must retain its established trace.");
            Debug.Log($"FPS V8 shotgun validation passed: four original multipliers, five maps, {hits} Nova hits, and replay {trace.Hash:X16}.");

            LegacyFpsMatchInput Match(int map, LegacyFpsRulesVersion rules, bool defense) =>
                new(102729, firstLineup, secondLineup, mapId: map, firstOnDefense: defense, rules: rules);

            static (LegacyFpsMatchSimulation Simulation, LegacyFpsMatchFrame Frame, int Hits) Finish(
                LegacyFpsMatchInput match, Trace trace = null)
            {
                var simulation = Prepare(match, 502, "Nova", trace);
                var frame = simulation.Capture();
                int hits = 0;
                while (!frame.WinnerSide.HasValue && simulation.ElapsedTicks < 25000)
                {
                    simulation.AdvanceTick();
                    frame = simulation.Capture();
                    trace?.Add(frame, includeRoundBehavior: true);
                    hits += frame.Events.Count(item => item.Kind == LegacyFpsMatchEventKind.Shot &&
                        item.WeaponName == "Nova" && item.HitTarget);
                }
                Require(frame.WinnerSide.HasValue, $"Map {match.MapId} must settle the V8 match with a custom shotgun purchase.");
                return (simulation, frame, hits);
            }

            static LegacyFpsMatchSimulation Prepare(LegacyFpsMatchInput match, int item, string name, Trace trace = null)
            {
                var simulation = new LegacyFpsMatchSimulation(match);
                var startingLoadout = EquipmentOrders(Invoke(simulation, "CreateOpeningEquipmentDraft", 0));
                Require(simulation.TrySetOpeningRoundPlan(0, null, LegacyFpsBuyMode.Custom, startingLoadout),
                    "The opening custom loadout must let the player save for the second round.");
                trace?.Add(simulation.Capture(), includeRoundBehavior: true);
                while (simulation.Rounds.Count == 0 && simulation.ElapsedTicks < 1000)
                {
                    simulation.AdvanceTick();
                    trace?.Add(simulation.Capture(), includeRoundBehavior: true);
                }
                var draft = Invoke(simulation, "CreateNextRoundEquipmentDraft", 0);
                Require(draft != null && (bool)Invoke(draft, "TryBuy", item, 0, 0) &&
                    simulation.TrySetNextRoundPlan(0, null, LegacyFpsBuyMode.Custom, EquipmentOrders(draft)),
                    $"The normal frozen equipment shop must let the player buy {name}.");
                simulation.AdvanceTick();
                var frame = simulation.Capture();
                trace?.Add(frame, includeRoundBehavior: true);
                Require(frame.Players[0].PrimaryWeapon == name || frame.Players[0].SecondaryWeapon == name,
                    $"{name} must enter the second round through the equipment plan.");
                return simulation;
            }

            static float Damage(LegacyFpsMatchSimulation simulation)
            {
                var teams = (Array)Read(simulation, "teams");
                object attacker = ((Array)teams.GetValue(0)).GetValue(0);
                object target = ((Array)teams.GetValue(1)).GetValue(0);
                Set(attacker, "Position", new Vector2Int(4, 27));
                Set(target, "Position", new Vector2Int(5, 27));
                Set(target, "Health", 1000f);
                SetArmor(target, 0f);
                float before = (float)Read(attacker, "Damage");
                for (int shot = 0; shot < 100 && (float)Read(attacker, "Damage") == before; shot++)
                {
                    Set(attacker, "NextShotTick", 0);
                    Invoke(simulation, "Fire", attacker, target);
                }
                return (float)Read(attacker, "Damage") - before;
            }

            static object Read(object owner, string field) => owner.GetType().GetField(field, flags).GetValue(owner);
            static void Set(object owner, string field, object value) => owner.GetType().GetField(field, flags).SetValue(owner, value);
        }

        private static void SetArmor(object player, float value)
        {
            var armor = player.GetType().GetProperty("Armor", BindingFlags.Instance | BindingFlags.NonPublic);
            Require(armor != null && armor.CanWrite, "The combat fixture must set both the vest and its armor value.");
            armor.SetValue(player, value);
        }

        private static void RunRoundOverall()
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            const int mapId = 3;
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("FPS Round Overall", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, 17729, 38467);
            league.SelectLeague(31);
            league.ConfirmTeam();
            var fixture = league.GetDuePlayerFixture(league.FriendlyFixtures[0].Date, _ => false);
            var (first, second) = league.GetFpsLineups(fixture);
            var firstLineup = first.Select((member, slot) => (LegacyFpsStarter)Invoke(league, "CreateFpsStarter", member, slot)).ToArray();
            var secondLineup = second.Select((member, slot) => (LegacyFpsStarter)Invoke(league, "CreateFpsStarter", member, slot)).ToArray();

            var weaker = new[] { 0f, 100f, 40f, 40f, 40f };
            LegacyFpsStarter[] ControlledLineup(LegacyFpsStarter[] lineup, float rating) =>
                lineup.Select(starter => new LegacyFpsStarter(starter.MemberId, starter.Nickname, weaker, rating)).ToArray();
            var strong = ControlledLineup(firstLineup, 80f);
            var weak = ControlledLineup(secondLineup, 40f);
            foreach (var (rules, mine, theirs, equal, hit) in new[]
            {
                (LegacyFpsRulesVersion.V9, 0, 1, false, true),
                (LegacyFpsRulesVersion.V9, 4, 4, false, true),
                (LegacyFpsRulesVersion.V9, 2, 2, false, false),
                (LegacyFpsRulesVersion.V9, 0, 1, true, false),
                (LegacyFpsRulesVersion.V8, 0, 1, false, false)
            })
            {
                var simulation = new LegacyFpsMatchSimulation(new LegacyFpsMatchInput(1729, equal ? ControlledLineup(firstLineup, 40f) : strong,
                    weak, mapId: mapId, rules: rules));
                var teams = (Array)Read(simulation, "teams");
                object attacker = ((Array)teams.GetValue(0)).GetValue(0);
                object target = ((Array)teams.GetValue(1)).GetValue(0);
                Set(attacker, "Position", new Vector2Int(4, 27));
                Set(target, "Position", new Vector2Int(5, 27));
                Set(target, "Health", 1000f);
                var kills = (int[])Read(simulation, "roundKills");
                (kills[0], kills[1]) = (mine, theirs);
                Array.Clear((int[])Read(simulation, "startingEquipment"), 0, 2);
                var random = new HighRollRandom();
                Set(simulation, "random", random);
                Invoke(simulation, "Fire", attacker, target);
                var shot = simulation.Capture().Events.Single(item => item.Kind == LegacyFpsMatchEventKind.Shot);
                Require(shot.HitTarget == hit && random.Calls == (hit ? 4 : 2),
                    $"The {rules} shot at {mine}:{theirs}, same rating {equal}, must follow the original hit and roll sequence.");
            }

            var baseline = new LegacyFpsMatchSimulation(new LegacyFpsMatchInput(1729, strong, weak, mapId: mapId));
            int tacticId = baseline.GetNextRoundTactics(0)[0].Id;
            var inputWithTactic = new LegacyFpsMatchInput(1729, strong, weak, mapId: mapId,
                tacticRatings: new[] { new LegacyFpsTacticRating(0, tacticId, 0.8f) }, rules: LegacyFpsRulesVersion.V9);
            var round = new LegacyFpsMatchSimulation(inputWithTactic);
            var scores = (int[])Read(round, "roundKills");
            var equipment = (int[])Read(round, "startingEquipment");
            (scores[0], scores[1]) = (4, 1);
            Require(!(bool)Invoke(round, "MustHit", 1, 0), "A lower overall rating must never qualify for a guaranteed hit.");
            equipment[1] = 16000;
            float rating = (float)Invoke(round, "GetRoundOverall", 1);
            Require(Mathf.Abs(rating - (0.4f + 0.2f) / 3f) < 0.00001f, "Round equipment must use the original per-starter denominator.");
            Invoke(round, "EndRound", 0, LegacyFpsRoundReason.Elimination);
            Invoke(round, "AdvanceRound");
            float equipped = equipment[0] / 5f / 16000f;
            float secondRoundRating = (float)Invoke(round, "GetRoundOverall", 0);
            Require(scores.All(kills => kills == 0) &&
                Mathf.Abs(secondRoundRating - (0.8f + equipped + 0.64f + 0.16f) / 3f) < 0.00001f,
                "The next round must reset kills and add the previous tactic cost to the current tactic's power.");

            var ratings = (LegacyFpsTacticRating[])Invoke(league, "FpsMatchTacticRatings", fixture, mapId);
            var input = new LegacyFpsMatchInput(1729, firstLineup, secondLineup, mapId: mapId,
                tacticRatings: ratings, rules: LegacyFpsRulesVersion.V9);
            VerifyRulesReplay(league, fixture, input, 0x80714A157D629E6DUL);

            VerifyOtherMapsSettle(league, fixture, input);
            Debug.Log("FPS round overall validation passed: kill disadvantage, 4:4, rating ties, older rules, equipment, tactic cost, roll sequence and five maps.");

            static object Read(object owner, string field) => owner.GetType().GetField(field, flags).GetValue(owner);
            static void Set(object owner, string field, object value) => owner.GetType().GetField(field, flags).SetValue(owner, value);
        }

        private sealed class HighRollRandom : Random
        {
            internal int Calls { get; private set; }

            public override int Next()
            {
                Calls++;
                return 99;
            }
        }

        private static void RunCombatContinuity()
        {
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
            const int mapId = 3;
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("FPS Engagement", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, 17729, 38467);
            league.SelectLeague(31);
            league.ConfirmTeam();
            var fixture = league.GetDuePlayerFixture(league.FriendlyFixtures[0].Date, _ => false);
            var (first, second) = league.GetFpsLineups(fixture);
            var attack = first.Select(member => new LegacyFpsStarter(member.Id, member.Draft.PlayerIdentity.Nickname,
                new[] { 100f, 50f, 40f, 40f, 40f })).ToArray();
            var defense = second.Select(member => new LegacyFpsStarter(member.Id, member.Draft.PlayerIdentity.Nickname,
                new[] { 50f, 50f, 40f, 40f, 40f })).ToArray();
            object awp = typeof(LegacyFpsMatchSimulation).GetField("Awp", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);

            foreach (var rules in new[] { LegacyFpsRulesVersion.V9, LegacyFpsRulesVersion.V10 })
            {
                var simulation = new LegacyFpsMatchSimulation(new LegacyFpsMatchInput(1729, attack, defense, mapId: mapId, rules: rules));
                var teams = (Array)simulation.GetType().GetField("teams", fields).GetValue(simulation);
                object attacker = ((Array)teams.GetValue(0)).GetValue(0);
                var defenders = (Array)teams.GetValue(1);
                object target = defenders.GetValue(0);
                object next = defenders.GetValue(1);
                Set(attacker, "Weapon", awp);
                Set(attacker, "Position", new Vector2Int(4, 27));
                Set(target, "Position", new Vector2Int(5, 27));
                Set(next, "Position", new Vector2Int(5, 26));
                Set(target, "Health", 1000f);
                Set(next, "Health", 1000f);

                FireAt(10, target);
                Require(simulation.Capture().Players[0].Headshots == 1, "The initial AWP engagement must use first-shot critical chance.");
                FireAt(11, next);
                FireAt(12, next);
                FireAt(13, next);
                Require(simulation.Capture().Players[0].Shots == 1, "The AWP must wait until its four-tick cooldown expires.");
                FireAt(14, next);
                int expected = rules == LegacyFpsRulesVersion.V10 ? 1 : 2;
                var frame = simulation.Capture().Players[0];
                Require(frame.Shots == 2 && frame.Hits == 2 && frame.Headshots == expected &&
                    frame.AwpShots == 2 && frame.AwpHits == 2,
                    $"{rules} must use its recorded interpretation of target continuity during cooldown.");
                FireAt(18, target);
                Require(simulation.Capture().Players[0].Headshots == expected + 1,
                    "Acquiring a different target while ready to fire must use first-shot critical chance.");
                foreach (object enemy in defenders)
                    Set(enemy, "Position", Vector2Int.zero);
                Invoke(simulation, "AdvancePlayer", attacker);
                Set(attacker, "Position", new Vector2Int(4, 27));
                Set(target, "Position", new Vector2Int(5, 27));
                FireAt(22, target);
                Require(simulation.Capture().Players[0].Headshots == expected + 2,
                    "Losing sight of the same target must restore first-shot critical chance on reacquisition.");

                void FireAt(int tick, object enemy)
                {
                    Set(simulation, "roundTick", tick);
                    Set(simulation, "random", new CriticalThresholdRandom());
                    Invoke(simulation, "Fire", attacker, enemy);
                }
            }

            var ratings = (LegacyFpsTacticRating[])Invoke(league, "FpsMatchTacticRatings", fixture, mapId);
            var input = new LegacyFpsMatchInput(1729, Input(first), Input(second), mapId: mapId,
                tacticRatings: ratings, rules: LegacyFpsRulesVersion.V10);
            VerifyRulesReplay(league, fixture, input, 0x7AE8685673091764UL);
            VerifyOtherMapsSettle(league, fixture, input);
            Debug.Log("FPS combat continuity validation passed: first contact, target switch during AWP cooldown, reacquisition, older rules and five maps.");

            static void Set(object owner, string field, object value) => owner.GetType().GetField(field, fields).SetValue(owner, value);
        }

        private sealed class CriticalThresholdRandom : Random
        {
            private int calls;
            private readonly int threshold;

            public CriticalThresholdRandom(int threshold = 10) => this.threshold = threshold;

            public override int Next() => calls++ == 2 ? threshold : 0;
        }

        private static void RunSkillCriticalBonus()
        {
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
            const int mapId = 3;
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("FPS Skills", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, 17729, 38467);
            league.SelectLeague(31);
            league.ConfirmTeam();
            var fixture = league.GetDuePlayerFixture(league.FriendlyFixtures[0].Date, _ => false);
            var (first, second) = league.GetFpsLineups(fixture);
            var attack = first.Select(member => new LegacyFpsStarter(member.Id, member.Draft.PlayerIdentity.Nickname,
                new[] { 100f, 50f, 40f, 40f, 40f }, ak47CriticalBonus: .15f)).ToArray();
            var defense = second.Select(member => new LegacyFpsStarter(member.Id, member.Draft.PlayerIdentity.Nickname,
                new[] { 50f, 50f, 40f, 40f, 40f })).ToArray();
            foreach (var (version, weapon, expected) in new[]
            {
                (LegacyFpsRulesVersion.V11, "Ak47", 2),
                (LegacyFpsRulesVersion.V11, "M4A1", 0),
                (LegacyFpsRulesVersion.V10, "Ak47", 0)
            })
            {
                var simulation = new LegacyFpsMatchSimulation(new LegacyFpsMatchInput(1729, attack, defense, mapId: mapId, rules: version));
                var teams = (Array)simulation.GetType().GetField("teams", fields).GetValue(simulation);
                object attacker = ((Array)teams.GetValue(0)).GetValue(0);
                object target = ((Array)teams.GetValue(1)).GetValue(0);
                Set(attacker, "Weapon", simulation.GetType().GetField(weapon, BindingFlags.Static | BindingFlags.NonPublic).GetValue(null));
                Set(attacker, "Position", new Vector2Int(4, 27));
                Set(target, "Position", new Vector2Int(5, 27));
                Set(target, "Health", 1000f);
                Set(simulation, "roundTick", 10);
                Set(simulation, "random", new CriticalThresholdRandom(60));
                Invoke(simulation, "Fire", attacker, target);
                Set(simulation, "roundTick", 11);
                Set(simulation, "random", new CriticalThresholdRandom(25));
                Invoke(simulation, "Fire", attacker, target);
                var frame = simulation.Capture().Players[0];
                Require(frame.Hits == 2 && frame.Headshots == expected,
                    "The learned bonus must apply before the cap for AK47 and again after scaling sustained critical chance under V11.");
            }

            var ratings = (LegacyFpsTacticRating[])Invoke(league, "FpsMatchTacticRatings", fixture, mapId);
            var learned = Input(first).Select((starter, slot) => new LegacyFpsStarter(starter.MemberId, starter.Nickname,
                starter.Abilities, starter.OverallRating, .15f, slot == 0 ? null : new[] { slot * 5 + 2 })).ToArray();
            var input = new LegacyFpsMatchInput(1729, learned, Input(second), mapId: mapId,
                tacticRatings: ratings, rules: LegacyFpsRulesVersion.V11);
            VerifyRulesReplay(league, fixture, input, 0x0E1A8A801C94902DUL);
            var saved = Invoke(league.GetFpsMatchResult(fixture).Replay, "CaptureCheckpoint");
            var json = JsonUtility.ToJson(saved);
            Require(json.Contains("\"skillIds\":[7]"), "The second starter must retain the level-two AK skill.");
            var old = JsonUtility.FromJson(json.Replace("\"skillIds\":[7]", "\"skillIds\":[]"), saved.GetType());
            var oldReplay = (LegacyOpeningFpsReplay)Invoke(old, "Restore", input.Seed, input.MapId);
            Require(oldReplay.Input.First[1].SkillIds.Count == 0 && oldReplay.Input.First[1].Ak47CriticalBonus == .15f,
                "Aggregate-only replays must never infer the original skill family.");
            foreach (int invalid in new[] { 0, 56, 6 })
            {
                var corrupt = JsonUtility.FromJson(json.Replace("\"skillIds\":[7]", $"\"skillIds\":[{invalid}]"), saved.GetType());
                try
                {
                    Invoke(corrupt, "Restore", input.Seed, input.MapId);
                    throw new InvalidOperationException("An invalid skill or a mismatched total must not enter playback.");
                }
                catch (TargetInvocationException error) when (error.InnerException is System.IO.InvalidDataException) { }
            }
            VerifyOtherMapsSettle(league, fixture, input);
            Debug.Log("FPS skill critical validation passed: AK47 first and sustained critical chance, other weapons, V10 and V11 replay, and five maps.");

            static void Set(object owner, string field, object value) => owner.GetType().GetField(field, fields).SetValue(owner, value);
        }

        private static void ValidateFpsBuyerChange(LegacyFpsMatchSimulation simulation)
        {
            var draft = Invoke(simulation, "CreateOpeningEquipmentDraft", 0);
            int first = EquipmentOrders(draft).Length;
            bool Switch(int index, int payer, int armor = 0) => (bool)Invoke(draft, "TryChangeBuyer", index, payer, armor);
            Require((bool)Invoke(draft, "TryBuy", 402, 0, 2) && (bool)Invoke(draft, "TryBuy", 402, 1, 2) &&
                (bool)Invoke(draft, "TryBuy", 1001, 3, 3), "Prepare two identical gifts and a buyer with only $150 left.");
            var before = EquipmentOrders(draft);
            Require(!Switch(-1, 1) && !Switch(0, 1) && !Switch(first, 0) && !Switch(first, 5) &&
                !Switch(first, 3) && !Switch(first + 2, 4) && !Switch(first + 1, 4, 402) &&
                !Switch(first + 1, 4, 1002) && EquipmentOrders(draft).SequenceEqual(before),
                "Reject owned equipment, armor transfers, invalid buyers and unaffordable upgrades without moving either gift.");
            Require(Switch(first, 4) && EquipmentOrders(draft)[first].to == -1 &&
                (bool)Invoke(draft, "TryCancelPurchase", first) && Switch(first, 0, 1001),
                "Move only the displaced charge, cancel it, then free the second buyer's budget for their own vest.");
            var orders = EquipmentOrders(draft);
            Require(orders[first].from == 0 && orders[first].to == 2 && orders.Last().from == 1 && orders.Last().to == 1 &&
                simulation.TrySetOpeningRoundPlan(0, null, LegacyFpsBuyMode.Custom, orders) &&
                EquipmentOrders(Invoke(simulation, "CreateOpeningEquipmentDraft", 0)).SequenceEqual(orders) &&
                simulation.Capture().Players.Take(5).All(player => player.Money == 800),
                "Editing and reopening cannot charge the live round.");
            simulation.AdvanceTick();
            var frame = simulation.Capture();
            Require(frame.Players.Take(5).Select(player => player.RoundSpend).SequenceEqual(new[] { 300, 650, 0, 650, 0 }) &&
                frame.Players[1].Armor == 100 && frame.Players[2].SecondaryWeapon == "P250" &&
                frame.Events.Single(entry => entry.Kind == LegacyFpsMatchEventKind.WeaponPurchased && entry.Side == 0).Slot == 0,
                "Charge each buyer once, credit the new buyer and deliver the pistol to the unchanged recipient.");
        }

        private static void ValidateTeamPurchase(LegacyFpsMatchSimulation simulation)
        {
            var draft = Invoke(simulation, "CreateOpeningEquipmentDraft", 0);
            bool Gift(int item, int payer) => (bool)Invoke(draft, "TryBuy", item, payer, 0);
            Require(Gift(10003, 2) && !Gift(10003, 1) && Gift(1003, 2) && !Gift(1001, 1) &&
                Gift(10001, 3) && Gift(10001, 4) && !Gift(10001, 1),
                "Team purchases must respect the recipient's capacity and never transfer armor.");
            var orders = EquipmentOrders(draft);
            Require(simulation.TrySetOpeningRoundPlan(0, null, LegacyFpsBuyMode.Custom, orders) &&
                EquipmentOrders(Invoke(simulation, "CreateOpeningEquipmentDraft", 0)).SequenceEqual(orders) &&
                simulation.Capture().Players[2].Money == 800, "Reopening the draft must preserve payers without charging them.");
            simulation.AdvanceTick();
            var players = simulation.Capture().Players;
            Require(players[0].HasSmoke && players[0].HasDefuseKit && players[0].Flashbangs == 2 &&
                players[0].RoundSpend == 0 && players[1].RoundSpend == 0 && players[2].RoundSpend == 700 &&
                players[3].RoundSpend == 200 && players[4].RoundSpend == 200 && !players[2].HasSmoke &&
                !players[2].HasDefuseKit, "Only the chosen buyers pay and only the recipient carries the equipment.");
        }

        private static void RunAutomaticEconomy()
        {
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
            const int mapId = 3;
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("FPS Economy", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, 17729, 38467);
            league.SelectLeague(31);
            league.ConfirmTeam();
            var fixture = league.GetDuePlayerFixture(league.FriendlyFixtures[0].Date, _ => false);
            var (first, second) = league.GetFpsLineups(fixture);
            var firstSide = Input(first);
            var secondSide = Input(second);

            LegacyFpsMatchSimulation Start(int tendency = 2) => new(new LegacyFpsMatchInput(1729, firstSide, secondSide,
                mapId: mapId, rules: LegacyFpsRulesVersion.V12, firstForceBuyTendency: tendency));
            LegacyFpsBuyMode Forecast(LegacyFpsMatchSimulation simulation, int side) =>
                (LegacyFpsBuyMode)Invoke(simulation, "GetPredictedPurchase", side, false);
            ValidateTeamPurchase(Start());
            ValidateFpsBuyerChange(Start());
            var match = Start();
            Set(match, "random", new FixedEconomyRoll(.5));
            foreach (object player in Team(match, 1))
                Set(player, "Health", 0f);
            Invoke(match, "EndRound", 0, LegacyFpsRoundReason.Elimination);
            Require(Forecast(match, 0) == LegacyFpsBuyMode.ForceBuy && Forecast(match, 1) == LegacyFpsBuyMode.Eco,
                "The neutral opening winner must force-buy on a 0.5 roll while the losing team saves for a full buy.");
            Invoke(match, "AdvanceRound");
            var frame = match.Capture();
            Require(frame.Players.Take(5).Any(player => player.PrimaryWeapon == "M4A1") &&
                frame.Players.Skip(5).All(player => player.RoundSpend == 0 && player.Money == 2200),
                "Automatic decisions must reach the normal purchase path in the next round on both teams.");

            var thresholds = Start(3);
            Set(thresholds, "stageRound", 5);
            foreach (var (roll, expected) in new[] { (.2, LegacyFpsBuyMode.Eco), (.6, LegacyFpsBuyMode.HalfForceBuy), (.9, LegacyFpsBuyMode.ForceBuy) })
            {
                Set(thresholds, "random", new FixedEconomyRoll(roll));
                Require((LegacyFpsBuyMode)Invoke(thresholds, "ChooseAutomaticPurchase", 0) == expected,
                    "A low-balance aggressive club must use the original three automatic-purchase probabilities.");
            }
            foreach (object player in Team(thresholds, 0))
                Set(player, "Money", 4300);
            Require((LegacyFpsBuyMode)Invoke(thresholds, "ChooseAutomaticPurchase", 0) == LegacyFpsBuyMode.FullBuy,
                "CT must reach full-buy at the threshold using cash and the value of owned equipment.");
            Set(thresholds, "stageRound", LegacyFpsMatchSimulation.RegulationRounds / 2);
            Require((LegacyFpsBuyMode)Invoke(thresholds, "ChooseAutomaticPurchase", 0) == LegacyFpsBuyMode.Auto,
                "Half-time must select the pistol round before testing the old balance.");

            var matchPoint = Start(0);
            Set(matchPoint, "stageRound", 25);
            var stage = (int[])matchPoint.GetType().GetField("stageScore", fields).GetValue(matchPoint);
            (stage[0], stage[1]) = (10, 14);
            Invoke(matchPoint, "EndRound", 1, LegacyFpsRoundReason.Elimination);
            Require(Forecast(matchPoint, 0) == LegacyFpsBuyMode.Eco &&
                (LegacyFpsBuyMode)Invoke(matchPoint, "ChooseAutomaticPurchase", 0) == LegacyFpsBuyMode.ForceBuy,
                "The first club must choose before the second club's last victory is credited, while a known opposing match point takes priority.");

            var manual = Start();
            Require(manual.TrySetOpeningRoundPlan(0, null, LegacyFpsBuyMode.HalfForceBuy), "The live opening plan must accept an override.");
            manual.AdvanceTick();
            Invoke(manual, "EndRound", 0, LegacyFpsRoundReason.Elimination);
            Require(Forecast(manual, 0) == LegacyFpsBuyMode.HalfForceBuy,
                "A manually selected standard preset must survive that round's automatic-purchase update.");

            var ratings = (LegacyFpsTacticRating[])Invoke(league, "FpsMatchTacticRatings", fixture, mapId);
            var input = new LegacyFpsMatchInput(1729, firstSide, secondSide, mapId: mapId, tacticRatings: ratings,
                rules: LegacyFpsRulesVersion.V12, firstForceBuyTendency: 1, secondForceBuyTendency: 3);
            VerifyRulesReplay(league, fixture, input, 0x392EEBDB16DADA14UL);
            VerifyOtherMapsSettle(league, fixture, input);
            Debug.Log("FPS automatic economy validation passed: opening winner, thresholds, side settlement order, preset override, five maps and replay.");

            static Array Team(LegacyFpsMatchSimulation simulation, int side) =>
                (Array)((Array)simulation.GetType().GetField("teams", fields).GetValue(simulation)).GetValue(side);
            static void Set(object owner, string field, object value) => owner.GetType().GetField(field, fields).SetValue(owner, value);
        }

        private static void RunPresetPurchases()
        {
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
            const int mapId = 3;
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("FPS Economy", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, 17729, 38467);
            league.SelectLeague(31);
            league.ConfirmTeam();
            var fixture = league.GetDuePlayerFixture(league.FriendlyFixtures[0].Date, _ => false);
            var (first, second) = league.GetFpsLineups(fixture);
            var ratings = (LegacyFpsTacticRating[])Invoke(league, "FpsMatchTacticRatings", fixture, mapId);
            var input = new LegacyFpsMatchInput(1729, Input(first), Input(second), mapId: mapId, tacticRatings: ratings,
                rules: LegacyFpsRulesVersion.V13, firstForceBuyTendency: 1, secondForceBuyTendency: 3);

            var opening = Start(0.2);
            Require(opening.Capture().Players.All(player => player.Money == 800 && player.RoundSpend == 0),
                "The opening loadout draft must see untouched pistol wallets before the first tick.");
            Require(opening.TrySetOpeningRoundPlan(1, null, LegacyFpsBuyMode.Auto), "The offense must accept an explicit automatic preset.");
            opening.AdvanceTick();
            var pistol = opening.Capture().Players;
            Require(pistol[0].Armor == 100 && pistol[0].RoundSpend == 650 && pistol[0].Money == 150 &&
                pistol[1].HasDefuseKit && pistol[1].Armor == 0 && pistol[1].Flashbangs == 1 && pistol[1].Money == 200 &&
                pistol[6].Flashbangs == 2 && pistol[6].HasSmoke && !pistol[6].HasGrenade && pistol[6].Money == 100,
                "The pistol preset must honor role priority and reject a second CT flash at exact cash.");
            opening.AdvanceTick();
            Require(opening.Capture().Players[1].TotalSpend == 600, "The pistol preset must finish charging on its opening tick.");

            var custom = Start(0.8);
            var draft = Invoke(custom, "CreateOpeningEquipmentDraft", 0);
            Require((bool)Invoke(draft, "TryBuy", 402, 0, 0) &&
                custom.TrySetOpeningRoundPlan(0, null, LegacyFpsBuyMode.Custom, EquipmentOrders(draft)),
                "A pregame custom pistol purchase must still commit against the original wallet.");
            custom.AdvanceTick();
            var withCustom = custom.Capture().Players;
            Require(withCustom[0].SecondaryWeapon == "P250" && withCustom[0].Money == 500 && withCustom[0].RoundSpend == 300 &&
                withCustom[0].Armor == 0 && withCustom[1].Money == 800 && withCustom[6].Flashbangs == 2,
                "Custom purchases must replace the automatic order for only their own side.");

            var halftime = Start(0.8);
            halftime.AdvanceTick();
            Set(halftime, "stageRound", LegacyFpsMatchSimulation.RegulationRounds / 2);
            Invoke(halftime, "EndRound", 0, LegacyFpsRoundReason.Elimination);
            halftime.AdvanceTick();
            var afterSwitch = halftime.Capture().Players;
            Require(afterSwitch[1].Flashbangs == 2 && !afterSwitch[1].HasDefuseKit && afterSwitch[6].HasDefuseKit &&
                afterSwitch[6].HasSmoke && afterSwitch[6].Money == 100,
                "The second-half pistol reset must swap the support player's equipment priorities.");

            var eco = Start(0.2, LegacyFpsBuyMode.Eco, 3600);
            var ecoTeam = Team(eco, 0);
            var fn57 = typeof(LegacyFpsMatchSimulation).GetField("Fn57", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            Set(ecoTeam.GetValue(1), "Money", 3500);
            Set(ecoTeam.GetValue(1), "Secondary", fn57);
            Set(ecoTeam.GetValue(2), "Money", 3501);
            Set(ecoTeam.GetValue(2), "Secondary", fn57);
            eco.AdvanceTick();
            var savings = eco.Capture().Players;
            Require(savings[0].SecondaryWeapon == "P250" && savings[0].Money == 3300 && savings[0].Flashbangs == 0 &&
                savings[1].Money == 3300 && savings[1].Flashbangs == 1 && savings[2].Money == 3101 && savings[2].Flashbangs == 2,
                "Eco must reserve the next buy, including for utility, with strict cash comparison.");

            var half = Start(0.2, LegacyFpsBuyMode.HalfForceBuy, 1901);
            half.AdvanceTick();
            var mixed = half.Capture().Players;
            Require(mixed[0].SecondaryWeapon == "DesertEagle" && mixed[0].Armor == 100 && !mixed[0].HasHelmet &&
                mixed[0].HasGrenade && !mixed[0].HasSmoke && mixed[1].HasSmoke && !mixed[1].HasGrenade && mixed[1].Money == 51,
                "Half-force utility must prefer smoke for support and the grenade for other roles after pistol and armor.");
            var dry = Start(0.6, LegacyFpsBuyMode.HalfForceBuy, 1901);
            dry.AdvanceTick();
            Require(dry.Capture().Players[0].RoundSpend == 0, "Half-force probability boundaries must skip all three orders.");

            var forced = Start(0.2, LegacyFpsBuyMode.ForceBuy, 1880);
            forced.AdvanceTick();
            var forceBuy = forced.Capture().Players[0];
            Require(forceBuy.PrimaryWeapon == "UMP" && forceBuy.Armor == 100 && forceBuy.Money == 30 && !forceBuy.HasDefuseKit,
                "Force-buy must purchase the selected primary and light armor before the CT kit and utility.");

            var full = Start(0.2, LegacyFpsBuyMode.FullBuy, 1500);
            var ump = typeof(LegacyFpsMatchSimulation).GetField("Ump", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            foreach (var player in Team(full, 0))
                Set(player, "Weapon", ump);
            Set(Team(full, 0).GetValue(2), "Money", 4210);
            full.AdvanceTick();
            var fullBuy = full.Capture().Players;
            Require(fullBuy[0].Flashbangs == 2 && !fullBuy[0].HasDefuseKit && fullBuy[0].HasHelmet &&
                fullBuy[1].HasDefuseKit && fullBuy[1].Flashbangs == 0 && fullBuy[1].Money == 100 &&
                fullBuy[2].PrimaryWeapon == "UMP" && fullBuy[2].HasSmoke && fullBuy[2].HasGrenade && fullBuy[2].HasDefuseKit,
                "Full-buy must prefer the support kit, fill available utility before upgrading, and buy the other CT kits last.");

            var armor = Start(0.2, LegacyFpsBuyMode.FullBuy, 650);
            var armorTeam = Team(armor, 0);
            SetArmor(armorTeam.GetValue(0), 100f);
            Set(armorTeam.GetValue(1), "Money", 651);
            SetArmor(armorTeam.GetValue(1), 100f);
            armor.AdvanceTick();
            var vests = armor.Capture().Players;
            Require(vests[0].Armor == 0 && !vests[0].HasHelmet && vests[1].HasHelmet && vests[1].Money == 1,
                "The automatic helmet upgrade must drop the old vest and require more than its reduced price.");

            VerifyRulesReplay(league, fixture, input, 0x03984BA2BA6DBCC4UL);
            VerifyOtherMapsSettle(league, fixture, input);
            Debug.Log("FPS preset purchases validation passed: opening and half-time pistols, custom orders, Eco, HalfForce, Force, Full, five maps and replay.");

            LegacyFpsMatchSimulation Start(double roll, LegacyFpsBuyMode mode = LegacyFpsBuyMode.Auto, int? cash = null)
            {
                var match = new LegacyFpsMatchSimulation(input);
                Set(match, "random", new FixedEconomyRoll(roll));
                if (cash.HasValue)
                    foreach (var player in Team(match, 0))
                        Set(player, "Money", cash.Value);
                if (mode != LegacyFpsBuyMode.Auto)
                    Require(match.TrySetOpeningRoundPlan(0, null, mode), $"The opening must accept {mode}.");
                return match;
            }
            static Array Team(LegacyFpsMatchSimulation simulation, int side) =>
                (Array)((Array)simulation.GetType().GetField("teams", fields).GetValue(simulation)).GetValue(side);
            static void Set(object owner, string field, object value) => owner.GetType().GetField(field, fields).SetValue(owner, value);
        }

        private static void RunAutomaticEquipmentTransfers()
        {
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
            const int mapId = 3;
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("FPS Economy", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, 17729, 38467);
            league.SelectLeague(31);
            league.ConfirmTeam();
            var fixture = league.GetDuePlayerFixture(league.FriendlyFixtures[0].Date, _ => false);
            var (first, second) = league.GetFpsLineups(fixture);
            var ratings = (LegacyFpsTacticRating[])Invoke(league, "FpsMatchTacticRatings", fixture, mapId);
            var input = new LegacyFpsMatchInput(1729, Input(first), Input(second), mapId: mapId, tacticRatings: ratings,
                rules: LegacyFpsRulesVersion.V14, firstForceBuyTendency: 1, secondForceBuyTendency: 3);
            float[] skillBySlot = { 45f, 99f, 75f, 75f, 32f };

            var kickoff = Start(0.2);
            Require(kickoff.Capture().Players.All(player => player.Money == 800 && player.RoundSpend == 0),
                "Squad purchases must wait for the first played tick.");
            kickoff.AdvanceTick();
            var frame = kickoff.Capture();
            var transfers = Gifts(frame).ToArray();
            Require(transfers.Length == 2 && transfers.All(item => item.Slot == 1 && item.TargetSide == item.Side &&
                item.TargetSlot == 2 && item.WeaponName == "P250"),
                "Both support players must gift the best eligible aim, with slot order breaking an aim tie.");
            Require(frame.Players[1].SecondaryWeapon == "USP" && frame.Players[1].HasDefuseKit &&
                frame.Players[1].Money == 100 && frame.Players[1].RoundSpend == 700 && frame.Players[1].Flashbangs == 0 &&
                frame.Players[2].SecondaryWeapon == "P250" && frame.Players[2].RoundSpend == 650 &&
                frame.Players[6].SecondaryWeapon == "Glock18" && frame.Players[6].Flashbangs == 2 && frame.Players[6].Money == 100,
                "The gift must charge its payer before individual buying, leave the default sidearm and credit only the recipient's inventory.");
            kickoff.AdvanceTick();
            Require(kickoff.Capture().Players[1].TotalSpend == 700, "The opening charge must occur once.");
            Set(kickoff, "stageRound", LegacyFpsMatchSimulation.RegulationRounds / 2);
            Invoke(kickoff, "EndRound", 0, LegacyFpsRoundReason.Elimination);
            kickoff.AdvanceTick();
            var halftime = kickoff.Capture();
            Require(!halftime.FirstOnDefense && Gifts(halftime).Count() == 2 &&
                !halftime.Players[1].HasDefuseKit && halftime.Players[6].HasDefuseKit,
                "The halftime economy reset must execute both gifts and swap the support purchase rules.");

            foreach (var (roll, name) in new[] { (0.33, "Tec9"), (0.66, "DesertEagle"), (0.75, (string)null) })
            {
                var offense = Start(roll);
                offense.AdvanceTick();
                Require(Gifts(offense.Capture()).SingleOrDefault(item => item.Side == 1)?.WeaponName == name,
                    "The T pistol gift must use the released threshold and weapon boundaries.");
            }

            var custom = Start(0.2);
            object draft = Invoke(custom, "CreateOpeningEquipmentDraft", 0);
            Require((bool)Invoke(draft, "TryBuy", 402, 0, 0) &&
                custom.TrySetOpeningRoundPlan(0, null, LegacyFpsBuyMode.Custom, EquipmentOrders(draft)), "The normal opening shop must accept the order.");
            custom.AdvanceTick();
            Require(Gifts(custom.Capture()).Single().Side == 1 && custom.Capture().Players[0].RoundSpend == 300,
                "A custom lineup purchase must bypass automatic gifting for only that team.");

            var swap = Start(0.2);
            swap.AdvanceTick();
            Set(Player(swap, 0), "Weapon", Weapon("Awp"));
            Set(Player(swap, 4), "Weapon", Weapon("Ssg"));
            Require(swap.TrySetNextRoundPlan(0, null, LegacyFpsBuyMode.HalfForceBuy), "The next round must accept half-force.");
            Invoke(swap, "EndRound", 0, LegacyFpsRoundReason.Elimination);
            swap.AdvanceTick();
            frame = swap.Capture();
            var swaps = Gifts(frame).Where(item => item.Side == 0).ToArray();
            Require(frame.Round == 2 && frame.Players[0].PrimaryWeapon == "SSG" && frame.Players[4].PrimaryWeapon == "AWP" &&
                swaps.Length == 2 && swaps[0].Slot == 0 && swaps[0].TargetSlot == 4 && swaps[0].WeaponName == "AWP" &&
                swaps[1].Slot == 4 && swaps[1].TargetSlot == 0 && swaps[1].WeaponName == "SSG",
                "A non-sniper's AWP and the sniper's existing weapon must exchange hands in the next round.");

            var eco = Start(0.2, LegacyFpsBuyMode.Eco);
            Set(Player(eco, 0), "Weapon", Weapon("Awp"));
            Invoke(eco, "ApplyOpeningRoundPlans");
            Require(eco.Capture().Players[0].PrimaryWeapon == "AWP" && Gifts(eco.Capture()).All(item => item.Side != 0),
                "An eco round must skip all automatic squad transfers for that side.");

            var sponsored = Start(0.2, LegacyFpsBuyMode.ForceBuy);
            for (int slot = 0; slot < 5; slot++)
                Set(Player(sponsored, slot), "Money", 0);
            Set(Player(sponsored, 1), "Money", 2251);
            Set(Player(sponsored, 1), "Weapon", Weapon("Famas"));
            Invoke(sponsored, "ApplyOpeningRoundPlans");
            frame = sponsored.Capture();
            Require(frame.Players[1].PrimaryWeapon == "FAMAS" && frame.Players[1].RoundSpend == 2250 && frame.Players[1].Money == 1 &&
                frame.Players[2].PrimaryWeapon == "" && Gifts(frame).All(item => item.Side != 0),
                "The released primary sponsorship behavior pays for a new weapon even if the donor owns that model, and the donor holds it.");

            var exact = Start(0.2, LegacyFpsBuyMode.ForceBuy);
            for (int slot = 0; slot < 5; slot++)
                Set(Player(exact, slot), "Money", 0);
            Set(Player(exact, 1), "Money", 2250);
            Set(Player(exact, 1), "Weapon", Weapon("Famas"));
            Set(Player(exact, 0), "Money", 1201);
            Set(Player(exact, 0), "Weapon", Weapon("Ump"));
            Invoke(exact, "ApplyOpeningRoundPlans");
            Require(exact.Capture().Events.All(item => item.Kind != LegacyFpsMatchEventKind.WeaponPurchased || item.Side != 0),
                "A donor chosen at exact cash must fail to buy and must not fall through to a second donor.");

            VerifyRulesReplay(league, fixture, input, 0xF1C90B6E5CE5D63EUL);
            VerifyOtherMapsSettle(league, fixture, input);
            Debug.Log("FPS automatic gifting validation passed: pistol selection, cash order, custom and Eco exclusions, AWP exchange, primary sponsorship, five maps and replay.");

            LegacyFpsMatchSimulation Start(double roll, LegacyFpsBuyMode mode = LegacyFpsBuyMode.Auto)
            {
                var match = new LegacyFpsMatchSimulation(new LegacyFpsMatchInput(input.Seed,
                    input.First.Select(Control).ToArray(), input.Second.Select(Control).ToArray(), mapId: mapId, rules: input.Rules));
                Set(match, "random", new FixedEconomyRoll(roll));
                if (mode != LegacyFpsBuyMode.Auto)
                    Require(match.TrySetOpeningRoundPlan(0, null, mode), $"The test round must accept {mode}.");
                return match;
            }
            LegacyFpsStarter Control(LegacyFpsStarter starter, int slot) => new(starter.MemberId, starter.Nickname,
                new[] { skillBySlot[slot], 40f, 40f, 40f, 40f });
            static IEnumerable<LegacyFpsMatchEvent> Gifts(LegacyFpsMatchFrame value) =>
                value.Events.Where(item => item.Kind == LegacyFpsMatchEventKind.WeaponTransferred);
            static object Player(LegacyFpsMatchSimulation match, int slot) =>
                ((Array)((Array)match.GetType().GetField("teams", fields).GetValue(match)).GetValue(0)).GetValue(slot);
            static object Weapon(string name) => typeof(LegacyFpsMatchSimulation).GetField(name, BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            static void Set(object owner, string field, object value) => owner.GetType().GetField(field, fields).SetValue(owner, value);
        }

        private sealed class FixedEconomyRoll : Random
        {
            private readonly double roll;

            internal FixedEconomyRoll(double roll) => this.roll = roll;

            public override double NextDouble() => roll;
        }

        private static void RunOriginalRandomReplay(LegacyFpsRulesVersion version, ulong digest)
        {
            const int mapId = 3;
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("FPS Economy", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, 17729, 38467);
            league.SelectLeague(31);
            league.ConfirmTeam();
            var fixture = league.GetDuePlayerFixture(league.FriendlyFixtures[0].Date, _ => false);
            var (first, second) = league.GetFpsLineups(fixture);
            var ratings = (LegacyFpsTacticRating[])Invoke(league, "FpsMatchTacticRatings", fixture, mapId);
            var input = new LegacyFpsMatchInput(1729, Input(first), Input(second), mapId: mapId, tacticRatings: ratings,
                rules: version, firstForceBuyTendency: 1, secondForceBuyTendency: 3);
            if (version >= LegacyFpsRulesVersion.V16)
                VerifyTacticOrderTiming(input);
            VerifyRulesReplay(league, fixture, input, digest);
            VerifyOtherMapsSettle(league, fixture, input);
            Debug.Log($"FPS original random validation passed: five maps and archived {version} replay.");
        }

        private static void VerifyTacticOrderTiming(LegacyFpsMatchInput input)
        {
            var match = new LegacyFpsMatchSimulation(new LegacyFpsMatchInput(input.Seed, input.First, input.Second,
                firstDefenseTacticId: 10003, mapId: input.MapId, rules: input.Rules));
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            static object Read(object item, string name) => item.GetType().GetField(name, fields).GetValue(item);
            static void Set(object item, string name, object value) => item.GetType().GetField(name, fields).SetValue(item, value);
            var defenders = (Array)((Array)Read(match, "teams")).GetValue(0);
            // All five authored routes hold and aim. The mid defender has no final throw.
            foreach (object player in defenders)
            {
                var orders = (Array)Read(player, "Orders");
                Require(orders.Length is 2 or 3 && (int)Read(orders.GetValue(1), "kind") == 1,
                    "Expected the Mirage defense hold and aim sequence.");
                var move = orders.GetValue(0);
                Set(player, "Position", new Vector2Int((int)Read(move, "x"), (int)Read(move, "y")));
                bool Step() => (bool)Invoke(match, "FollowTactic", player);
                int Index() => (int)Read(player, "OrderIndex");
                Require(Step() && Index() == 0, "Selection must precede the first wait.");
                for (int i = 0; i < (int)Read(move, "wait"); i++)
                    Require(Step() && Index() == 0, "Every authored hold tick must be consumed.");
                Require(Step() && Index() == 1, "A zero-wait aim must take a separate update.");
                if (orders.Length == 3)
                    Require(Step() && Index() == 2, "The throw can only be selected after aiming.");
                Require(!Step() && Index() == orders.Length && !Step(),
                    "Only the update after selecting the final action can release the route.");
            }
        }

        private static void VerifyOtherMapsSettle(LegacyOpeningLeague league, LegacyOpeningLeague.PlayerFixture fixture,
            LegacyFpsMatchInput input)
        {
            foreach (var map in LegacyFpsBattlefield.AvailableMaps.Where(map => map.MapId != input.MapId))
            {
                var ratings = (LegacyFpsTacticRating[])Invoke(league, "FpsMatchTacticRatings", fixture, map.MapId);
                var simulation = new LegacyFpsMatchSimulation(new LegacyFpsMatchInput(input.Seed, input.First, input.Second,
                    mapId: map.MapId, tacticRatings: ratings, rules: input.Rules,
                    firstForceBuyTendency: input.FirstForceBuyTendency, secondForceBuyTendency: input.SecondForceBuyTendency));
                var frame = simulation.Capture();
                while (!frame.WinnerSide.HasValue && simulation.ElapsedTicks < 25000)
                {
                    simulation.AdvanceTick();
                    frame = simulation.Capture();
                }
                Require(frame.WinnerSide.HasValue, $"Map {map.MapId} must settle under {input.Rules}.");
            }
        }

        private static void VerifyRulesReplay(LegacyOpeningLeague league, LegacyOpeningLeague.PlayerFixture fixture,
            LegacyFpsMatchInput input, ulong expectedTrace = 0)
        {
            var headings = new List<Vector2>();
            var (live, end, trace) = Play(input, headings: headings);
            Debug.Log($"FPS replay {input.Rules} trace 0x{trace.Hash:X16}, score {end.FirstScore}-{end.SecondScore}.");
            Require(end.WinnerSide.HasValue && (expectedTrace == 0 || trace.Hash == expectedTrace),
                $"The {input.Rules} match must settle with its established trace.");
            var teamA = (LegacyOpeningLeague.LeagueTeam)Invoke(league, "GetMatchTeam", fixture.Team1Id);
            var teamB = (LegacyOpeningLeague.LeagueTeam)Invoke(league, "GetMatchTeam", fixture.Team2Id);
            var movie = LegacyOpeningFpsReplay.Capture(input, teamA, teamB, live.TacticCommands, live.ElapsedTicks);
            Require(league.TryRecordFpsMatch(fixture, input.Seed, end.FirstScore, end.SecondScore, input.MapId, movie),
                $"The {input.Rules} match must enter the normal career archive.");
            var saved = Invoke(league, "CaptureCheckpoint", fixture.Date.Date);
            var (loaded, day) = Reload(saved, JsonUtility.ToJson(saved));
            var result = Result(loaded, day);
            Require(result.Replay?.Input.Rules == input.Rules, "A saved match must select its original rules on reload.");
            if (input.Rules >= LegacyFpsRulesVersion.V9)
                Require(result.Replay.Input.First.Concat(result.Replay.Input.Second).Select(starter => starter.OverallRating)
                    .SequenceEqual(input.First.Concat(input.Second).Select(starter => starter.OverallRating)),
                    "A V9 replay must restore the original overall ratings for both teams.");
            if (input.Rules >= LegacyFpsRulesVersion.V11)
            {
                Require(result.Replay.Input.First.Concat(result.Replay.Input.Second).Select(starter => starter.Ak47CriticalBonus)
                    .SequenceEqual(input.First.Concat(input.Second).Select(starter => starter.Ak47CriticalBonus)),
                    "A V11 replay must restore the learned critical bonuses for both teams.");
                Require(result.Replay.Input.First.Concat(result.Replay.Input.Second)
                    .Zip(input.First.Concat(input.Second), (actual, original) => actual.SkillIds.SequenceEqual(original.SkillIds))
                    .All(same => same), "A replay must keep the kickoff skill list in each original slot.");
            }
            if (input.Rules >= LegacyFpsRulesVersion.V12)
                Require(result.Replay.Input.FirstForceBuyTendency == input.FirstForceBuyTendency &&
                    result.Replay.Input.SecondForceBuyTendency == input.SecondForceBuyTendency,
                    "A V12 replay must restore both teams' purchase tendencies.");
            var playback = result.Replay.CreatePlayback(result.PlayerRounds, result.OpponentRounds);
            var replayed = new Trace();
            bool includeRoundBehavior = input.Rules >= LegacyFpsRulesVersion.V7;
            int pickups = 0;
            int transfers = 0;
            replayed.Add(playback.Capture(), includeRoundBehavior: includeRoundBehavior);
            while (playback.ElapsedTicks < result.Replay.FinishedTick)
            {
                playback.AdvanceTick();
                var frame = playback.Capture();
                replayed.Add(frame, includeRoundBehavior: includeRoundBehavior);
                foreach (var player in frame.Players)
                {
                    var actual = player.DisplayFacing;
                    Require(actual == headings[(playback.ElapsedTicks - 1) * 10 + player.Side * 5 + player.Slot] &&
                        (input.Rules >= LegacyFpsRulesVersion.V16 || actual == new Vector2(player.FacingX, player.FacingY)),
                        $"Restore the {input.Rules} spectator heading at tick {playback.ElapsedTicks}.");
                }
                pickups += frame.Events.Count(item => item.Kind == LegacyFpsMatchEventKind.WeaponPickedUp);
                transfers += frame.Events.Count(item => item.Kind == LegacyFpsMatchEventKind.WeaponTransferred);
            }
            Require(replayed.Hash == trace.Hash, $"The archived {input.Rules} match must reproduce the live trace.");
            if (includeRoundBehavior)
                Require(pickups > 0, "The complete replay must include an actual ground weapon pickup.");
            if (input.Rules >= LegacyFpsRulesVersion.V14)
                Require(transfers > 0, "The full replay must include a reconstructed equipment transfer.");
            string transferSummary = transfers > 0 ? $", {transfers} equipment transfers" : "";
            Debug.Log($"FPS {input.Rules} validated: {end.FirstScore}-{end.SecondScore}, {live.ElapsedTicks} ticks, digest {trace.Hash:X16}, {pickups} ground pickups{transferSummary}.");
        }

        private static (LegacyFpsMatchSimulation Simulation, LegacyFpsMatchFrame Frame, Trace Trace) Play(
            LegacyFpsMatchInput input, int lastRoundOrderTick = -1, List<Vector2> headings = null)
        {
            var simulation = new LegacyFpsMatchSimulation(input);
            var trace = new Trace();
            var frame = simulation.Capture();
            bool includeRoundBehavior = input.Rules >= LegacyFpsRulesVersion.V7;
            trace.Add(frame, includeRoundBehavior: includeRoundBehavior);
            var awp = new (int Shots, int Hits)[2, 5];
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
                if (headings != null)
                    foreach (var player in frame.Players)
                        headings.Add(player.DisplayFacing);
                trace.Add(frame, includeRoundBehavior: includeRoundBehavior);
                foreach (var shot in frame.Events)
                {
                    if (shot.Kind != LegacyFpsMatchEventKind.Shot || shot.WeaponName != "AWP")
                        continue;
                    awp[shot.Side, shot.Slot].Shots++;
                    if (shot.HitTarget)
                        awp[shot.Side, shot.Slot].Hits++;
                }
            }
            foreach (var player in frame.Players)
                Require(awp[player.Side, player.Slot] == (player.AwpShots, player.AwpHits),
                    "AWP totals must follow the actual shooter through side swaps and weapon changes.");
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
