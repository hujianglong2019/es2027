using System;
using System.Collections.Generic;
using ESportsClub.Simulation;
using UnityEngine;
using Random = System.Random;

namespace ESportsClub.Editor
{
    public static class LegacyCareerChessValidation
    {
        public static void Run()
        {
            var sourceEvent = OriginalGankFixture();
            var seen = new HashSet<string>();
            for (int seed = 0; seed < 48; seed++)
            {
                var game = new LegacyCareerChessBoard(new Random(seed), sourceEvent);
                LegacyCareerChessFrame initial = game.Capture();
                ValidateDeployment(initial);
                seen.Add(initial.Map);
            }
            Require(seen.Count == 4, "The original map catalog did not expose all four terrain templates.");

            const int fixtureSeed = 1729;
            var board = new LegacyCareerChessBoard(new Random(fixtureSeed), sourceEvent);
            var replay = new LegacyCareerChessBoard(new Random(fixtureSeed), sourceEvent);
            LegacyCareerChessFrame start = board.Capture();
            Compare(start, replay.Capture());
            Require(start.Kind == LegacyCareerChessEventKind.Gank && start.AttackingSide == 0
                && start.Pieces.Count == 5 && start.Formation == null, "The original three-versus-two Gank changed.");
            Require(start.Pieces[3].ActionValue >= 70 && start.Pieces[3].ActionValue < 80
                && start.Pieces[4].ActionValue >= 60 && start.Pieces[4].ActionValue < 70,
                "The original defender awareness initiative was lost.");

            string firstMove = "";
            for (int turn = 1; turn <= 15; turn++)
            {
                WaitForTurn(board);
                WaitForTurn(replay);
                LegacyCareerChessFrame turnStart = board.Capture();
                Compare(turnStart, replay.Capture());
                Require(turnStart.Turn == turn && !board.Advance(0.02f),
                    "The initiative queue advanced while a piece was acting.");
                int active = turnStart.ActiveIndex;
                Vector2Int origin = turnStart.ActivePiece.Location;
                Require(!board.TryMove(new Vector2Int(-1, 0)) && !board.TryMove(origin),
                    "Off-grid movement or movement to the current square was accepted.");
                foreach (LegacyCareerChessPiece piece in turnStart.Pieces)
                    Require(!board.TryMove(piece.Location), "A piece could finish movement in an occupied square.");

                IReadOnlyList<Vector2Int> moves = board.GetLegalMoves();
                if (moves.Count > 0)
                {
                    Vector2Int destination = moves[moves.Count - 1];
                    IReadOnlyList<Vector2Int> path = board.GetMovePath(destination);
                    Require(path[0] == origin && path[path.Count - 1] == destination
                        && path.Count - 1 <= turnStart.ActivePiece.MovesRemaining, "Invalid original movement path.");
                    for (int index = 1; index < path.Count; index++)
                    {
                        Vector2Int step = path[index] - path[index - 1];
                        Require(Mathf.Abs(step.x) + Mathf.Abs(step.y) == 1
                            && turnStart.Tiles[path[index].y * turnStart.Width + path[index].x] == LegacyCareerChessTile.Ground,
                            "The original path crossed a blocked square or used a diagonal.");
                    }
                    Require(board.TryMove(destination) && replay.TryMove(destination), "An available move was rejected.");
                    Compare(board.Capture(), replay.Capture());
                    if (firstMove.Length == 0)
                        firstMove = $"{turnStart.ActivePiece.Participant.HeroId} {origin} -> {destination}";
                    if (turnStart.ActivePiece.Participant.IsManual)
                    {
                        Require(board.GetLegalMoves().Count == 0 && board.TryUndoMove() && replay.TryUndoMove(),
                            "Original manual movement did not allow one move and undo.");
                        Compare(turnStart, board.Capture());
                        Require(board.TryMove(destination) && replay.TryMove(destination), "An undone move could not be repeated.");
                    }
                }

                Require(board.EndTurn() && replay.EndTurn(), "The waiting action did not finish the current turn.");
                LegacyCareerChessFrame settled = board.Capture();
                Require(settled.ActivePiece == null && settled.Pieces[active].TurnsTaken == turnStart.Pieces[active].TurnsTaken + 1,
                    "Waiting did not reset the original action queue.");
                LegacyCareerChessParticipant player = settled.Pieces[active].Participant;
                Require(Mathf.Abs(settled.Pieces[active].ActionValue - player.Judgement / 5) < 0.001f,
                    "Original judgement-based wait reset was changed.");
                Compare(settled, replay.Capture());
            }

            Require(firstMove.Length > 0, "The original event did not lead to any legal movement.");
            ValidateOtherEventTerrain(sourceEvent);
            ValidateGankReset(sourceEvent);
            ValidateWaitJudgement();
            Debug.Log($"CAREER CHESS VALIDATED {start.Map}, original 3v2 Gank, first move {firstMove}, "
                + $"15 repeated turns, four original map templates, teamfight formations and tower occupancy.");
        }

        private static void ValidateWaitJudgement()
        {
            // Chapter one has fractional judgements even before the stress multiplier.
            var blue = new[] { Player(1, 23, 3, new int[6], 5, 7.6f, 425, true) };
            var red = new[] { Player(2, 18, 4, new int[6], 5, 7.6f, 435, true) };
            LegacyCareerChessBoard Duel(bool current) => new(new Random(1729),
                new LegacyCareerChessEventInput(LegacyCareerChessEventKind.Duel, 0, 0, blue, red,
                    originalWaitJudgement: current));
            var board = Duel(true);
            var previous = Duel(false);
            WaitForTurn(board);
            WaitForTurn(previous);
            Compare(board.Capture(), previous.Capture());
            int index = board.Capture().ActiveIndex;
            Require(board.EndTurn() && previous.EndTurn(), "Both wait rules must finish the active turn.");
            var piece = board.Capture().Pieces[index];
            Require(Mathf.Abs(piece.ActionValue - 1.4f) < .001f &&
                Mathf.Abs(previous.Capture().Pieces[index].ActionValue - 1.52f) < .001f &&
                Mathf.Abs(piece.Participant.ActionSpeed - 31.52f) < .001f,
                "Wait truncates judgement before division. Existing matches keep the fractional reset and speed.");
        }

        private static void ValidateOtherEventTerrain(LegacyCareerChessEventInput gank)
        {
            var towerInput = new LegacyCareerChessEventInput(LegacyCareerChessEventKind.Duel, 0, 0,
                new[] { gank.Blue[1] }, new[] { gank.Red[1] }, LegacyCareerChessLane.Top, defenderHasTower: true);
            LegacyCareerChessFrame tower = new LegacyCareerChessBoard(new Random(1729), towerInput).Capture();
            ValidateDeployment(tower);
            for (int x = 9; x < 11; x++)
                for (int y = 4; y < 6; y++)
                    Require((tower.Tiles[y * tower.Width + x] & LegacyCareerChessTile.Tower) != 0,
                        "The original defender tower did not occupy its four lane squares.");

            var formationInput = new LegacyCareerChessEventInput(LegacyCareerChessEventKind.Teamfight, 0, 0,
                new[] { gank.Blue[1], gank.Blue[2] }, gank.Red);
            var balance = new HashSet<string>();
            for (int seed = 0; seed < 16; seed++)
            {
                var frame = new LegacyCareerChessBoard(new Random(seed), formationInput).Capture();
                ValidateDeployment(frame);
                Require(frame.Formation == "Balance1" || frame.Formation == "Balance2",
                    "The original teamfight strength selected the wrong formation category.");
                balance.Add(frame.Formation);
            }
            Require(balance.Count == 2, "One of the original equivalent formations went missing.");
        }

        private static void ValidateGankReset(LegacyCareerChessEventInput original)
        {
            var reversal = new LegacyCareerChessEventInput(LegacyCareerChessEventKind.Gank, 1, 0,
                original.Blue, original.Red);
            var board = new LegacyCareerChessBoard(new Random(1729), reversal);
            var attackers = new HashSet<int>();
            for (int turn = 0; turn < 10 && attackers.Count < 2; turn++)
            {
                WaitForTurn(board);
                LegacyCareerChessFrame frame = board.Capture();
                int index = frame.ActiveIndex;
                LegacyCareerChessPiece piece = frame.ActivePiece;
                Require(board.EndTurn(), "The Gank initiative did not end its action.");
                if (piece.Side != 1)
                    continue;

                LegacyCareerChessPiece settled = board.Capture().Pieces[index];
                if (attackers.Add(piece.Participant.MemberId))
                {
                    float expected = (10f - (5 + 5 + 6) / 3f) * 5 + 20;
                    Require(Mathf.Abs(settled.ActionValue - expected) < 0.001f,
                        "Original attacking awareness did not reset the first Gank action.");
                }
                else
                    Require(Mathf.Abs(settled.ActionValue - piece.Participant.Judgement / 5) < 0.001f,
                        "The Gank initiative reset buff persisted after the first action.");
            }
            Require(attackers.Count == 2, "The original attacking side did not enter the action queue.");
        }

        private static void ValidateDeployment(LegacyCareerChessFrame frame)
        {
            Require(frame.Width == 12 && frame.Height == 7 && frame.Tiles.Count == 84, "Original chess board size changed.");
            var occupied = new HashSet<Vector2Int>();
            int obstacle = 0;
            foreach (LegacyCareerChessTile tile in frame.Tiles)
                if ((tile & LegacyCareerChessTile.Obstacle) != 0)
                    obstacle++;
            Require(obstacle > 0, "A registered original map did not create obstacles.");
            foreach (LegacyCareerChessPiece piece in frame.Pieces)
            {
                Vector2Int cell = piece.Location;
                Require(cell.x >= 0 && cell.x < frame.Width && cell.y >= 0 && cell.y < frame.Height
                    && frame.Tiles[cell.y * frame.Width + cell.x] == LegacyCareerChessTile.Ground && occupied.Add(cell),
                    "A deployed piece occupied the original board's blocked or duplicate square.");
            }
        }

        private static void WaitForTurn(LegacyCareerChessBoard board)
        {
            for (int frame = 0; frame < 300; frame++)
                if (board.Advance(0.02f))
                    return;
            throw new InvalidOperationException("The original queue did not reach its next turn.");
        }

        private static void Compare(LegacyCareerChessFrame left, LegacyCareerChessFrame right)
        {
            Require(left.Map == right.Map && left.Formation == right.Formation && left.Kind == right.Kind
                && left.Turn == right.Turn && left.ActiveIndex == right.ActiveIndex && left.Pieces.Count == right.Pieces.Count,
                "The seeded chess event state diverged.");
            for (int index = 0; index < left.Tiles.Count; index++)
                Require(left.Tiles[index] == right.Tiles[index], "Seeded chess terrain diverged.");
            for (int index = 0; index < left.Pieces.Count; index++)
            {
                LegacyCareerChessPiece a = left.Pieces[index];
                LegacyCareerChessPiece b = right.Pieces[index];
                Require(a.Participant.HeroId == b.Participant.HeroId && a.Side == b.Side && a.Location == b.Location
                    && a.ActionValue == b.ActionValue && a.MovesRemaining == b.MovesRemaining && a.TurnsTaken == b.TurnsTaken,
                    "Seeded chess movement or initiative diverged.");
            }
        }

        // Original 0_TEST/TeamBattleData/GankTest_a/WarChessTestData_gank_gv_less-2.asset participant order.
        // Awareness and judgement are authored ability slots 4 and 5, with base movement and HP from ChampionData.
        private static LegacyCareerChessEventInput OriginalGankFixture()
        {
            var blue = new[]
            {
                Player(1, 23, 3, new[] { 0, 0, 9, 100, 0, 1 }, 5, 4, 425, true),
                Player(2, 4, 1, new[] { 0, 0, 0, 104, 6, 0 }, 5, 6, 500, true),
                Player(3, 22, 4, new[] { 0, 4, 0, 100, 0, 6 }, 6, 6, 525, true)
            };
            var red = new[]
            {
                Player(4, 18, 4, new[] { 0, 0, 2, 100, 0, 8 }, 10, 20, 435, false),
                Player(5, 23, 3, new[] { 0, 0, 9, 100, 0, 1 }, 10, 20, 425, false)
            };
            return new LegacyCareerChessEventInput(LegacyCareerChessEventKind.Gank, 0, 0, blue, red);
        }

        private static LegacyCareerChessParticipant Player(int member, int hero, int position, int[] duty,
            float consciousness, float judgement, float hp, bool manual) =>
            new LegacyCareerChessParticipant(member, hero, position, duty, 0, 0, consciousness, judgement,
                30 + judgement / 5, 2, hp, manual);

        private static void Require(bool valid, string message)
        {
            if (!valid)
                throw new InvalidOperationException(message);
        }
    }
}
