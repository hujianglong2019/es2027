using System;
using System.Collections.Generic;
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
            foreach (var result in outcome.Participants)
            {
                var actor = (LegacyMobaHeroActor)field.GetPlayers(result.Side)[result.Position];
                Require(actor.IsDead != result.IsAlive && actor.Kills == result.Kills && actor.Assists == result.Assists &&
                    actor.Spirit == result.Spirit && actor.Stress == result.Stress,
                    "The outer map must retain the chess result's true deaths, kills, assists, spirit and stress.");
            }
            Require((bool)Invoke(match, "AdvanceTick") && field.TickCount == assembled + 1 && Read(match, "Result") == null,
                "Finishing one chess encounter must resume the real map without fabricating an overall match result.");
            Debug.Log($"Gaint practice map passed: 01:00 fountains, 01:15 first six waves, {request.Kind} {request.Lane} " +
                $"scheduled at {scheduled}s, assembled at tick {assembled}, wave {waveNumber}, {request.Blue.Count}v{request.Red.Count}, " +
                $"board result side {outcome.WinnerSide}, then live tick {field.TickCount}.");
        }

        public static void RunFull() => RunToFinish(playerBenched: true);

        public static void RunStartingPlayer() => RunToFinish(playerBenched: false);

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
                if (request.IsLateTeamfight)
                    Require(request.Blue.Concat(request.Red).All(member => member.SpiritReserve == 0),
                        "Deep-late combatants must retain no spirit reserve.");
                var board = (LegacyCareerChessBoard)Invoke(match, "CreatePendingBoard");
                var outcome = ResolveBoard(board, ref playerMoves, ref playerAttacks, focusFire);
                Require(outcome != null && (bool)Invoke(match, "TryApplyChessOutcome", outcome),
                    $"Practice must resolve the board's actual outcome at tick {field.TickCount}.");
                events.Add((outcome.Kind, field.TickCount, request.IsLateTeamfight));
                observeBoard?.Invoke(board);
            }
            return (events, playerMoves, playerAttacks);
        }

        private static LegacyCareerChessOutcome ResolveAiBoard(LegacyCareerChessBoard board)
        {
            int moves = 0, attacks = 0;
            return ResolveBoard(board, ref moves, ref attacks);
        }

        internal static void ResolveTeamBoard(LegacyCareerChessBoard board)
        {
            int moves = 0, attacks = 0;
            ResolveBoard(board, ref moves, ref attacks, focusFire: true);
        }

        // Only issue commands from the legal button targets of a manually controlled piece.
        private static bool TryFocusFire(LegacyCareerChessBoard board, LegacyCareerChessPiece active)
        {
            var pieces = board.Capture().Pieces.Where(p => p.IsAlive).ToArray();
            var enemies = pieces.Where(p => p.Side != active.Side).OrderBy(p => p.Health).ToArray();
            if (enemies.Length == 0)
                return false;
            var talents = board.GetLegalTalentTargets();
            if (talents.Count != 0 && board.TryUseTalent(talents.OrderBy(cell =>
                pieces.First(piece => piece.Location == cell).Health).First()))
                return true;
            var targets = board.GetLegalAttackTargets();
            var target = enemies.FirstOrDefault(p => targets.Contains(p.Location));
            if (target != null)
                return board.TryAttack(target.Location);
            float range = active.Participant.Combat.AttackRange;
            var moves = board.GetLegalMoves();
            foreach (var enemy in enemies)
            {
                foreach (var cell in moves.Where(m => (m - enemy.Location).sqrMagnitude <= range * range)
                    .OrderByDescending(m => (m - enemy.Location).sqrMagnitude))
                {
                    if (board.TryMove(cell))
                        return board.TryAttack(enemy.Location);
                }
            }
            return false;
        }

        private static LegacyCareerChessOutcome ResolveBoard(LegacyCareerChessBoard board, ref int playerMoves,
            ref int playerAttacks, bool focusFire = false)
        {
            for (int step = 0; step < 10000 && board.Outcome == null; step++)
            {
                board.Advance(0.25f);
                var frame = board.Capture();
                var active = frame.ActivePiece;
                if (active == null || board.TryAutoTurn())
                    continue;
                Require(active.Participant.IsManual, "Only a manually assigned piece may wait for a player command.");
                if (focusFire && TryFocusFire(board, active))
                    continue;
                if (TryAttack())
                {
                    if (active.Participant.MemberId == 0)
                        playerAttacks++;
                    continue;
                }
                var enemies = frame.Pieces.Where(piece => piece.Side != active.Side && piece.IsAlive).ToArray();
                var moves = board.GetLegalMoves();
                if (moves.Count > 0)
                {
                    var move = moves.OrderBy(DistanceToEnemy).First();
                    if (DistanceToEnemy(move) < DistanceToEnemy(active.Location))
                    {
                        Require(board.TryMove(move), "The manual piece could not execute its legal move.");
                        if (active.Participant.MemberId == 0)
                            playerMoves++;
                    }
                }
                if (TryAttack())
                {
                    if (active.Participant.MemberId == 0)
                        playerAttacks++;
                }
                else
                    Require(board.EndTurn(), "The manual piece could not end its turn.");

                int DistanceToEnemy(Vector2Int location) => enemies.Min(piece =>
                    Math.Abs(piece.Location.x - location.x) + Math.Abs(piece.Location.y - location.y));

                bool TryAttack()
                {
                    var targets = board.GetLegalAttackTargets();
                    return targets.Count > 0 && board.TryAttack(targets[0]);
                }
            }
            return board.Outcome;
        }

        private static object CreatePractice(int simulationSeed, bool playerBenched = false)
        {
            var assembly = typeof(LegacyOpeningLeague).Assembly;
            var careerType = assembly.GetType("ESportsClub.Club.LegacyPlayerCareer", true);
            var saveType = careerType.GetNestedType("Checkpoint", BindingFlags.NonPublic);
            string json = PracticeFixture(simulationSeed, playerBenched);
            var saved = JsonUtility.FromJson(json, saveType);
            var constructor = careerType.GetConstructors(Instance).Single();
            var career = constructor.Invoke(new[] { null, saved });
            return Activator.CreateInstance(assembly.GetType("ESportsClub.Simulation.LegacyCareerPracticeMatch", true),
                Instance, null, new object[] { career, simulationSeed }, null);
        }

        internal static string PracticeFixture(int simulationSeed, bool playerBenched)
        {
            return "{\"version\":1,\"chapter\":1,\"position\":4,\"node\":\"practice:chess\"," +
                "\"name\":\"Career\",\"nickname\":\"Live\",\"team\":\"Practice\",\"logo\":\"teamlogo_1\"," +
                "\"training\":{\"plan\":10001,\"hero\":28,\"charged\":true,\"settled\":true},\"researchStep\":20," +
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
