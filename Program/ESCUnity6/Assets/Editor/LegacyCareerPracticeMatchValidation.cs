using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;

namespace ESportsClub.Editor
{
    public static class LegacyCareerPracticeMatchValidation
    {
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        public static void Run()
        {
            var match = CreatePractice(0);
            var input = (LegacyOpeningMobaMatchInput)Read(match, "Input");
            var field = (LegacyMobaBattlefield)Read(match, "Battlefield");
            Require(input.Player.Starters.Count == 5 && input.Opponent.Starters.Count == 5 &&
                input.Player.Starters[4].MemberId == 0 && input.Opponent.Starters.All(starter => starter.MemberId < 0),
                "The original five drafted Gaint opponents and selected blue lineup must enter the live map.");
            Require(field.Map.Columns == 18 && field.Map.Rows == 18 && field.TickCount == 20 && field.WaveNumber == 0 &&
                field.GetPlayers(0).All(player => player.Position == Vector2Int.zero) &&
                field.GetPlayers(1).All(player => player.Position == new Vector2Int(17, 17)),
                "The original start must place both five-person lineups in their own fountains at 01:00.");
            Require(field.GetPlayers(0).Concat(field.GetPlayers(1)).Cast<LegacyMobaHeroActor>().All(
                player => player.Spirit == 50 && player.SpiritLimit == 50 && player.Stress == 0 &&
                    player.StressLimit == (player.MemberId == 0 ? 90 : 51)),
                "Both starting lineups must carry their original level-one spirit and stress into the practice map.");
            for (int tick = 21; tick <= 25; tick++)
            {
                Require((bool)Invoke(match, "AdvanceTick") && field.TickCount == tick &&
                    field.WaveNumber == (tick < 25 ? 0 : 1), "The first six lane waves must begin exactly at 01:15.");
            }
            Require(field.GetPlayers(0).Any(player => player.Position != Vector2Int.zero) &&
                field.GetPlayers(1).Any(player => player.Position != new Vector2Int(17, 17)),
                "Real actor pathfinding must leave the fountains during the opening.");

            while (Read(match, "PendingEncounter") == null && field.TickCount < 300)
                Invoke(match, "AdvanceTick");
            var encounter = Read(match, "PendingEncounter");
            Require(encounter != null, "The original Early scheduler must reach a real assembled first encounter.");
            var request = (LegacyCareerChessEventInput)Read(encounter, "BoardInput");
            int assembled = (int)Read(encounter, "Tick");
            int scheduled = (int)Read(encounter, "ScheduledSeconds");
            int waveNumber = field.WaveNumber;
            Require(request.Kind is LegacyCareerChessEventKind.Duel or LegacyCareerChessEventKind.Gank &&
                scheduled >= 120 && assembled * 3 >= scheduled && field.TickCount == assembled &&
                !(bool)Invoke(match, "AdvanceTick") && field.TickCount == assembled,
                "The actual early event must be scheduled, assembled, and pause the identical outer live tick.");
            foreach (var (side, players) in new[] { (0, request.Blue), (1, request.Red) })
                foreach (var participant in players)
                {
                    var actor = (LegacyMobaHeroActor)field.GetPlayers(side)[participant.Position];
                    Require(participant.MemberId == actor.MemberId && participant.HeroId == actor.Starter.HeroId &&
                        participant.Health == actor.CurrentHealth && participant.Combat?.HeroLevel == actor.ChampionLevel &&
                        participant.Combat.EntryGold == actor.Gold && participant.Combat.MaximumHealth == actor.MaximumHealth &&
                        participant.Spirit == actor.Spirit && participant.SpiritLimit == actor.SpiritLimit &&
                        participant.Stress == actor.Stress && participant.StressLimit == actor.StressLimit &&
                        participant.SpiritReserve == 60 && !participant.IsManual,
                        "The first board must use the actual combatants and their original early mental resources.");
                }
            var board = (LegacyCareerChessBoard)Invoke(match, "CreatePendingBoard");
            Require(ReferenceEquals(board, Invoke(match, "CreatePendingBoard")) && board.CanFight,
                "The ready event must initialize one board with the shared simulation RNG and real combat rules.");
            var outcome = ResolveAiBoard(board);
            Require(outcome != null && (bool)Invoke(match, "TryApplyChessOutcome", outcome) &&
                !(bool)Invoke(match, "TryApplyChessOutcome", outcome) && Read(match, "PendingEncounter") == null,
                "A resolved board must commit its actual outcome once and resume outside the paused event.");
            CheckMapRewards(field, request, outcome);
            foreach (var result in outcome.Participants)
            {
                var actor = (LegacyMobaHeroActor)field.GetPlayers(result.Side)[result.Position];
                Require(actor.IsDead != result.IsAlive && actor.Kills == result.Kills && actor.Assists == result.Assists &&
                    actor.Spirit == result.Spirit && actor.Stress == result.Stress,
                    "The outer map must retain the chess result's true deaths, kills, assists, spirit and stress.");
            }
            Require((bool)Invoke(match, "AdvanceTick") && field.TickCount == assembled + 1 && Read(match, "Result") == null,
                "Finishing one chess encounter must resume the real map without fabricating an overall match result.");
            CheckLiveOrders();
            Debug.Log($"Gaint practice map passed: 01:00 fountains, 01:15 first six waves, {request.Kind} {request.Lane} " +
                $"scheduled at {scheduled}s, assembled at tick {assembled}, wave {waveNumber}, {request.Blue.Count}v{request.Red.Count}, " +
                $"board result side {outcome.WinnerSide}, then live tick {field.TickCount}.");
        }

        private static void CheckLiveOrders()
        {
            const int seed = 734;
            var directory = Path.Combine(Path.GetTempPath(), "ES2027-LiveOrders-" + Guid.NewGuid().ToString("N"));
            const string file = "orders.json";
            var assembly = typeof(LegacyOpeningLeague).Assembly;
            var store = Activator.CreateInstance(assembly.GetType("ESportsClub.Club.LegacyPlayerCareerStore", true),
                Instance, null, new object[] { directory, file }, null);
            try
            {
                var story = CreateCareer(seed, false, store: store);
                var match = Activator.CreateInstance(assembly.GetType("ESportsClub.Simulation.LegacyCareerPracticeMatch", true),
                    Instance, null, new[] { story, (object)seed }, null);
                var field = (LegacyMobaBattlefield)Read(match, "Battlefield");
                int start = field.TickCount;
                int[] initial = ((IEnumerable<int>)Read(match, "Instructions")).ToArray();
                int[] orders = { 2, 1, 2, 2, 1, 1, 1 | (2 << 5) | (28 << 10), 2, 0, 0 };
                int[] lanes = { 0, 1, 2, 2, 2 };
                Require((bool)Invoke(match, "TryOpenTactics") && !(bool)Invoke(match, "TryOpenTactics") &&
                    !(bool)Invoke(match, "AdvanceTick") && field.TickCount == start &&
                    !(bool)Invoke(match, "CloseTactics", initial, lanes) && (bool)Read(match, "TacticsOpen"),
                    "A paused map must reject both a second pause and an inconsistent lane mask.");
                Require((bool)Invoke(match, "CloseTactics", orders, lanes) && (int)Read(match, "TacticsCooldown") == 300 &&
                    ((IEnumerable<int>)Read(story, "PracticeTactics")).SequenceEqual(initial),
                    "The new plan must belong only to the live match until settlement.");
                var runtime = match.GetType().GetField("runtime", Instance).GetValue(match);
                var team = Invoke(runtime, "GetSide", 0);
                Require(team is LegacyMobaEventSide side && side.DefenseAttitude == 2 && side.JungleRoam == 2, "The battle runtime ignored the new defense order.");

                int encounters = 0;
                while (field.TickCount < start + 100 || Read(match, "PendingEncounter") != null)
                {
                    if (Read(match, "PendingEncounter") != null)
                    {
                        Require(!(bool)Invoke(match, "TryOpenTactics"), "An encounter cannot be covered by new orders.");
                        var board = (LegacyCareerChessBoard)Invoke(match, "CreatePendingBoard");
                        Require((bool)Invoke(match, "TryApplyChessOutcome", ResolveAiBoard(board)), "Failed to resume the map.");
                        encounters++;
                        continue;
                    }
                    Require(!(bool)Invoke(match, "TryOpenTactics") && (bool)Invoke(match, "AdvanceTick"),
                        "Tactics became available before five game minutes.");
                }
                Require(encounters > 0 && (int)Read(match, "TacticsCooldown") == 0 && (bool)Invoke(match, "TryOpenTactics") &&
                    (bool)Invoke(match, "CloseTactics", null, null) && (int)Read(match, "TacticsCooldown") == 300 &&
                    ((IEnumerable<int>)Read(match, "Instructions")).SequenceEqual(orders) &&
                    ((IEnumerable<int>)Read(match, "LaneAssignments")).SequenceEqual(lanes),
                    "Cancelling the next pause must restore the committed plan and restart its cooldown.");

                ResolveMatch(match);
                Require(!File.Exists(Path.Combine(directory, file)) && !(bool)Invoke(match, "TryOpenTactics") &&
                    (bool)Invoke(story, "RecordPracticeResult", match), "Only settlement can write the changed plan.");
                var checkpoint = Invoke(store, "Load");
                var restored = story.GetType().GetConstructors(Instance).Single().Invoke(new[] { store, checkpoint });
                Require(((IEnumerable<int>)Read(restored, "PracticeTactics")).SequenceEqual(orders) &&
                    ((IEnumerable<int>)Read(restored, "PracticeCustomLanes")).SequenceEqual(lanes),
                    "Post-match reload lost a tactical adjustment.");
                Debug.Log($"Career live tactics passed: {encounters} encounters in 300 game seconds, applied, cancelled and reloaded.");
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    File.Delete(Path.Combine(directory, file));
                    File.Delete(Path.Combine(directory, file + ".lock"));
                    Directory.Delete(directory);
                }
            }
        }

        public static void RunFull() => RunToFinish(playerBenched: true);

        public static void RunStartingPlayer() => RunToFinish(playerBenched: false);

        public static void RunStarterTalents()
        {
            var originalIds = new Dictionary<int, int>
            {
                { 1001, 10001 }, { 2001, 20001 }, { 3001, 30001 },
                { 4001, 40001 }, { 4003, 40003 }, { 5004, 50004 }
            };
            var oldCareer = CreateCareer(734, playerBenched: false);
            var newCareer = CreateCareer(734, playerBenched: false, starterTalentVersion: 1);
            var legacy = Members(oldCareer);
            var released = Members(newCareer);
            CheckLockedDraft(newCareer);
            Require(legacy.Any(member => originalIds.ContainsKey(member.TalentId)), "The old fixture needs an eligible starter talent.");
            Require(legacy.Zip(released, (before, after) => before.HeroId == after.HeroId &&
                after.TalentId == originalIds.GetValueOrDefault(before.TalentId, before.TalentId)).All(match => match),
                "Release talents must enter the real match with the same drafted heroes and legacy saves must keep their rule version.");

            var expected = released.Select(member => (uint)member.TalentId).Where(id => id != 0).ToHashSet();
            var match = CreatePractice(734, starterTalentVersion: 1);
            for (int tick = 0; tick < 280 && Read(match, "PendingEncounter") == null; tick++)
                Invoke(match, "AdvanceTick");
            var encounter = Read(match, "PendingEncounter");
            Require(encounter != null, "The practice match must reach an actual starter-talent board.");
            var request = (LegacyCareerChessEventInput)Read(encounter, "BoardInput");
            var boardTalents = request.Blue.Concat(request.Red).Select(member => member.TalentId).Where(id => id != 0).ToArray();
            Require(boardTalents.Length > 0 && boardTalents.All(expected.Contains), "The live board must receive the released talent IDs.");
            var field = (LegacyMobaBattlefield)Read(match, "Battlefield");
            var board = (LegacyCareerChessBoard)Invoke(match, "CreatePendingBoard");
            CheckChessProfiles(newCareer, board);
            var outcome = ResolveAiBoard(board);
            CheckChessProfiles(newCareer, board);
            Require(outcome != null && (bool)Invoke(match, "TryApplyChessOutcome", outcome) &&
                !(bool)Invoke(match, "TryApplyChessOutcome", outcome), "Starter combat rewards must commit only once.");
            CheckMapRewards(field, request, outcome);
            Debug.Log("Released starter talents reached live practice chess; old checkpoint talents remained deterministic.");

            static (int HeroId, int TalentId)[] Members(object career)
            {
                var setup = Read(career, "PracticeChessSetup");
                return ((IEnumerable<object>)Read(setup, "Blue")).Concat((IEnumerable<object>)Read(setup, "Red"))
                    .Select(member => ((int)Read(member, "HeroId"), (int)Read(member, "TalentId"))).ToArray();
            }
        }

        private static void CheckLockedDraft(object career)
        {
            var setup = Read(career, "PracticeChessSetup");
            foreach (var player in (IEnumerable<object>)Read(setup, "Blue"))
            {
                int slot = (int)Read(player, "Position");
                int hero = (int)Read(player, "HeroId");
                var equipped = Invoke(career, "PracticeMatchSkill", 0, slot);
                int index = equipped == null ? 0 : (int)equipped.GetType().GetField("index", Instance).GetValue(equipped);
                Require((int)Read(player, "SkillIndex") == index &&
                    !(bool)Invoke(career, "TryEquipDraftSkill", slot, hero, index + 1),
                    "Chess must use the reviewed skill and cannot accept another BP selection after kickoff.");
            }
        }

        private static void CheckChessProfiles(object career, LegacyCareerChessBoard board)
        {
            var setup = Read(career, "PracticeChessSetup");
            var frame = board.Capture();
            for (int i = 0; i < frame.Pieces.Count; i++)
            {
                var piece = frame.Pieces[i];
                var result = board.Outcome?.Participants[i];
                var team = (IEnumerable<object>)Read(setup, piece.Side == 0 ? "Blue" : "Red");
                var member = team.Single(item => (int)Read(item, "MemberId") == piece.Participant.MemberId);
                var profile = Invoke(career, "ChessProfile", frame, board.Outcome, i, false);
                Require((int)Read(profile, "Level") == (int)Read(member, "Level") &&
                    ((IEnumerable<float>)Read(profile, "Abilities")).SequenceEqual((IEnumerable<float>)Read(member, "Ability")) &&
                    (float)Read(profile, "Spirit") == (result?.Spirit ?? piece.Spirit) &&
                    (float)Read(profile, "Stress") == (result?.Stress ?? piece.Stress) &&
                    (int)Read(profile, "RemainingExperience") >= 0 && (string)Read(profile, "Nickname") != "???",
                    "Match profiles must use the actual role and all five abilities, with final condition only after settlement.");
            }
            Require(frame.Turn == board.Capture().Turn, "Reading profiles cannot start a turn.");
        }

        private static void RunToFinish(bool playerBenched)
        {
            var match = CreatePractice(0, playerBenched);
            var field = (LegacyMobaBattlefield)Read(match, "Battlefield");
            var (events, playerMoves, playerAttacks) = ResolveMatch(match);
            var result = Read(match, "Result");
            Require(result is LegacyMobaMatchClock.Finish && events.Any(e => e.Kind == LegacyCareerChessEventKind.Gank) &&
                events.Any(e => e.Kind == LegacyCareerChessEventKind.Teamfight && e.Tick >= 300 && !e.DeepLate) &&
                events.Any(e => e.DeepLate),
                "The continued original career maps and battles must naturally reach a terminal result.");
            var finish = (LegacyMobaMatchClock.Finish)result;
            Require(finish.Reason == LegacyMobaMatchClock.EndReason.NexusDestroyed &&
                field.GetTower(1 - finish.WinnerSide, LegacyMobaTowerType.Nexus).IsDead && !(bool)Invoke(match, "AdvanceTick"),
                "The seeded practice must finish and stop ticking on actual opposing nexus destruction.");
            Require(playerBenched ? playerMoves == 0 && playerAttacks == 0 : playerMoves > 0 && playerAttacks > 0,
                "The starting-player run must move and attack with the actual player piece.");
            Debug.Log($"Gaint practice finished at tick {field.TickCount}, {finish.Reason}, winner side {finish.WinnerSide}. " +
                $"Player moves {playerMoves}, attacks {playerAttacks}. " +
                $"Events {string.Join(", ", events.Select(e => $"{e.Kind}@{e.Tick}{(e.DeepLate ? " deep late" : "")}"))}.");
        }

        internal static (List<(LegacyCareerChessEventKind Kind, int Tick, bool DeepLate)> Events, int Moves, int Attacks)
            ResolveMatch(object match, Action<LegacyCareerChessBoard> observeBoard = null, bool focusFire = false)
        {
            var field = (LegacyMobaBattlefield)Read(match, "Battlefield");
            var events = new List<(LegacyCareerChessEventKind Kind, int Tick, bool DeepLate)>();
            int playerMoves = 0, playerAttacks = 0;
            while (Read(match, "Result") == null && field.TickCount < 2400)
            {
                while (Read(match, "PendingEncounter") == null && Read(match, "Result") == null && field.TickCount < 2400)
                    Require((bool)Invoke(match, "AdvanceTick") || Read(match, "Result") != null,
                        "Unpaused career map must advance until a board or the original terminal rule.");
                var encounter = Read(match, "PendingEncounter");
                if (encounter == null)
                    break;
                var request = (LegacyCareerChessEventInput)Read(encounter, "BoardInput");
                Require(request.QuickPass == !(bool)Read(encounter, "RequiresPlayerControl") &&
                    (!request.QuickPass || !request.IsLateTeamfight && request.Blue.All(member => !member.IsManual)),
                    "Quick resolution must respect tactical focus, manual control and deep-late battles.");
                if (request.IsLateTeamfight)
                    Require(request.Blue.Concat(request.Red).All(member => member.SpiritReserve == 0),
                        "Deep-late combatants must retain no spirit reserve.");
                var board = (LegacyCareerChessBoard)Invoke(match, "CreatePendingBoard");
                var outcome = LegacyCareerBoardValidation.ResolveBoard(board, ref playerMoves, ref playerAttacks, focusFire);
                Require(outcome != null && (bool)Invoke(match, "TryApplyChessOutcome", outcome),
                    $"Practice must resolve the board's actual outcome at tick {field.TickCount}.");
                CheckMapRewards(field, request, outcome);
                events.Add((outcome.Kind, field.TickCount, request.IsLateTeamfight));
                observeBoard?.Invoke(board);
            }
            return (events, playerMoves, playerAttacks);
        }

        private static void CheckMapRewards(LegacyMobaBattlefield field, LegacyCareerChessEventInput request,
            LegacyCareerChessOutcome outcome)
        {
            foreach (var result in outcome.Participants)
            {
                var actor = (LegacyMobaHeroActor)field.GetPlayers(result.Side)[result.Position];
                var member = (result.Side == 0 ? request.Blue : request.Red).Single(item => item.Position == result.Position);
                Require(Mathf.Approximately(actor.Gold, member.Combat.EntryGold + result.Gold) &&
                    Mathf.Approximately(actor.MaximumHealth, result.MaximumHealth),
                    "A board must credit only its gold delta and retain its active HP pool on the map.");
            }
        }

        private static LegacyCareerChessOutcome ResolveAiBoard(LegacyCareerChessBoard board)
        {
            int moves = 0, attacks = 0;
            return LegacyCareerBoardValidation.ResolveBoard(board, ref moves, ref attacks);
        }

        internal static void ResolveTeamBoard(LegacyCareerChessBoard board)
        {
            int moves = 0, attacks = 0;
            LegacyCareerBoardValidation.ResolveBoard(board, ref moves, ref attacks, focusFire: true);
        }

        private static object CreatePractice(int simulationSeed, bool playerBenched = false, int starterTalentVersion = 0)
        {
            var assembly = typeof(LegacyOpeningLeague).Assembly;
            var career = CreateCareer(simulationSeed, playerBenched, starterTalentVersion);
            return Activator.CreateInstance(assembly.GetType("ESportsClub.Simulation.LegacyCareerPracticeMatch", true),
                Instance, null, new object[] { career, simulationSeed }, null);
        }

        private static object CreateCareer(int simulationSeed, bool playerBenched, int starterTalentVersion = 0, object store = null)
        {
            var assembly = typeof(LegacyOpeningLeague).Assembly;
            var careerType = assembly.GetType("ESportsClub.Club.LegacyPlayerCareer", true);
            var saveType = careerType.GetNestedType("Checkpoint", BindingFlags.NonPublic);
            string json = PracticeFixture(simulationSeed, playerBenched);
            var saved = JsonUtility.FromJson(json, saveType);
            if (starterTalentVersion != 0)
                saveType.GetField("starterTalentVersion").SetValue(saved, starterTalentVersion);
            var constructor = careerType.GetConstructors(Instance).Single();
            return constructor.Invoke(new[] { store, saved });
        }

        internal static string PracticeFixture(int simulationSeed, bool playerBenched, bool releasedOpening = false)
        {
            return "{\"version\":1,\"chapter\":1,\"position\":4,\"node\":\"practice:chess\"," +
                "\"name\":\"Career\",\"nickname\":\"Live\",\"team\":\"Practice\",\"logo\":\"teamlogo_1\"," +
                (releasedOpening ? "\"openingSchedule\":1,\"rosterVersion\":3483620," :
                    "\"training\":{\"plan\":10001,\"hero\":28,\"charged\":true,\"settled\":true},\"researchStep\":20,") +
                "\"practice\":{\"opponent\":100,\"lineup\":[17,20,18,21," + (playerBenched ? "19,0" : "0,19") +
                "],\"draftSeed\":1729,\"draftTurn\":16,\"setupUnlocked\":3,\"tactics\":[0,3,0,0,0,0,0,0,1," +
                (playerBenched ? "0" : "1") + "],\"simulationSeed\":" + simulationSeed + "}}";
        }

        private static object Read(object target, string property) =>
            target.GetType().GetProperty(property, Instance).GetValue(target);

        private static object Invoke(object target, string name, params object[] args) =>
            target.GetType().GetMethod(name, Instance).Invoke(target, args);

        private static void Require(bool condition, string text)
        {
            if (!condition)
                throw new InvalidOperationException(text);
        }
    }
}
