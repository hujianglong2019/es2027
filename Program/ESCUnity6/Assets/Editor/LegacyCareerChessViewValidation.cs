using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    [InitializeOnLoad]
    public static class LegacyCareerChessViewValidation
    {
        private const string Running = "ESportsClub.CareerChessViewValidation";
        private const string Failed = Running + ".Failed";
        private static IEnumerator validation;

        static LegacyCareerChessViewValidation() => EditorApplication.playModeStateChanged += OnModeChanged;

        [MenuItem("Tools/ESports Club/Validate Original Career Chess Controls")]
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/LegacyOpeningLeaguePreview.unity");
            SessionState.SetBool(Running, true);
            SessionState.SetBool(Failed, false);
            EditorApplication.isPlaying = true;
        }

        private static void OnModeChanged(PlayModeStateChange change)
        {
            if (!SessionState.GetBool(Running, false))
                return;
            if (change == PlayModeStateChange.EnteredPlayMode)
            {
                validation = Validate();
                EditorApplication.update += Step;
            }
            else if (change == PlayModeStateChange.EnteredEditMode)
            {
                bool failed = SessionState.GetBool(Failed, false);
                SessionState.EraseBool(Running);
                SessionState.EraseBool(Failed);
                if (Application.isBatchMode)
                    EditorApplication.Exit(failed ? 1 : 0);
            }
        }

        private static void Step()
        {
            try
            {
                if (validation.MoveNext())
                    return;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                SessionState.SetBool(Failed, true);
            }
            EditorApplication.update -= Step;
            EditorApplication.isPlaying = false;
        }

        private static IEnumerator Validate()
        {
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var canvas = host.GetComponentInChildren<Canvas>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var assembly = host.GetType().Assembly;
            var viewType = assembly.GetType("ESportsClub.Club.LegacyCareerChessView", true);
            const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
            const BindingFlags source = BindingFlags.Static | BindingFlags.NonPublic;
            var fixture = (LegacyCareerChessEventInput)typeof(LegacyCareerChessValidation)
                .GetMethod("OriginalGankFixture", source).Invoke(null, null);
            var combat = new LegacyCareerChessEventInput(fixture.Kind, fixture.AttackingSide, fixture.DefenderAttitude,
                fixture.Blue.Select(WithCombat).ToArray(), fixture.Red.Select(WithCombat).ToArray());
            var board = new LegacyCareerChessBoard(new LegacyMobaRandom(1729), combat);
            int changes = 0, finished = 0;
            var view = viewType.GetConstructor(instance, null, new[] { typeof(Transform), typeof(Font), typeof(Action) }, null)
                .Invoke(new object[] { canvas.transform, font, (Action)(() => finished++) });
            viewType.GetMethod("Show", instance).Invoke(view, new object[] { board, "Blue Test", "Gaint",
                (Func<int, int, string>)((side, id) => $"Player {id}"), (Action)(() => changes++),
                (Func<int, int, bool>)((side, _) => side == 0) });
            yield return null;
            Canvas.ForceUpdateCanvases();

            var root = canvas.GetComponentsInChildren<RectTransform>().Single(node => node.name == "Original Player Career Chess");
            var field = (RectTransform)root.Find("Player Career Chess Viewport");
            var frame = board.Capture();
            Require(GameObject.Find("Original Grass, Dirt and Obstacle Meshes").GetComponentsInChildren<MeshRenderer>()
                .Count(renderer => renderer.name.StartsWith("Career Chess Terrain", StringComparison.Ordinal) &&
                    renderer.sharedMaterial != null && renderer.sharedMaterial.mainTexture != null) == frame.Width * frame.Height,
                "Every original map cell must use a recovered terrain mesh and textured material.");
            var originalPieces = GameObject.Find("Original Chess Hero Portraits").GetComponentsInChildren<SpriteRenderer>()
                .Where(renderer => renderer.name.StartsWith("Career Chess Hero", StringComparison.Ordinal)).ToArray();
            Require(originalPieces.Length == 5 && originalPieces.All(renderer => renderer.sprite != null),
                "The original encounter must render its five authentic champion sprites.");
            Require(Enumerable.Range(1, 30).All(id => Resources.Load<Sprite>($"PlayerCareer/Chess/Heroes/hero_{id}") != null),
                "The original sprite pool must be ready for all career draft heroes.");
            Require(root.GetComponentsInChildren<Text>().Count(text => text.name.StartsWith("Career Chess Health Value", StringComparison.Ordinal)) == 5 &&
                root.GetComponentsInChildren<RectTransform>().Count(node => node.name.StartsWith("Career Chess Action Gauge", StringComparison.Ordinal)) == 5,
                "The original HUD must display HP and initiative for the five actual participants.");
            Require(!root.GetComponentsInChildren<Button>().Any(button => button.name == "Finish Player Career Chess Encounter"),
                "An unresolved encounter must not allow returning to the match.");
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                CheckRenderedTerrain((RenderTexture)field.GetComponent<RawImage>().texture);

            double timeout = EditorApplication.timeSinceStartup + 16;
            while (board.Capture().ActivePiece?.Participant.IsManual != true && EditorApplication.timeSinceStartup < timeout)
                yield return null;
            frame = board.Capture();
            Require(frame.ActivePiece?.Participant.IsManual == true, "The live clock and AI must reach the first manual turn.");
            var reference = new LegacyCareerChessBoard(new LegacyMobaRandom(1729), combat);
            for (int step = 0; step < 64 && reference.Capture().ActivePiece?.Participant.IsManual != true; step++)
            {
                reference.Advance(.25f);
                reference.TryAutoTurn();
            }
            var expected = reference.Capture();
            Require(frame.ActiveIndex == expected.ActiveIndex && frame.Pieces.Select(ClockState).SequenceEqual(expected.Pieces.Select(ClockState)),
                "The desktop clock must reach the same first manual turn as fixed-step validation.");

            static (Vector2Int, float, float, int) ClockState(LegacyCareerChessPiece piece) =>
                (piece.Location, piece.ActionValue, piece.Health, piece.TurnsTaken);

            var attackLabel = root.GetComponentsInChildren<Button>().Single(button => button.name == "Player Career Chess Attack")
                .transform.Find("Text_NAME").GetComponent<Text>();
            var turnLabel = root.GetComponentsInChildren<Text>().Single(label => label.name == "Player Career Chess Turn");
            var actionLabel = root.GetComponentsInChildren<Text>().Single(label => label.name == "Player Career Chess Action");
            Canvas.ForceUpdateCanvases();
            var turnCorners = new Vector3[4];
            var actionCorners = new Vector3[4];
            turnLabel.rectTransform.GetWorldCorners(turnCorners);
            actionLabel.rectTransform.GetWorldCorners(actionCorners);
            Require(attackLabel.isActiveAndEnabled && attackLabel.text == "普攻" && attackLabel.cachedTextGenerator.vertexCount > 4 &&
                actionCorners[1].y < turnCorners[0].y,
                "The basic attack label must render, and the damage line must sit below the turn and result badge.");
            Vector2Int destination = board.GetLegalMoves().First();
            Vector2Int origin = frame.ActivePiece.Location;
            ClickButton("Player Career Chess Move");
            ClickCell(destination);
            Require(board.Capture().ActivePiece.Location == destination && board.CanUndoMove,
                "The original legal world cell must physically reach the Move handler.");
            ClickButton("Player Career Chess Undo");
            Require(board.Capture().ActivePiece.Location == origin && !board.CanUndoMove,
                "The original Undo control must restore the actual position and move range.");
            int active = frame.ActiveIndex, before = frame.ActivePiece.TurnsTaken;
            ClickButton("Player Career Chess Wait");
            Require(board.Capture().Pieces[active].TurnsTaken == before + 1 && board.Capture().ActivePiece == null && finished == 0,
                "Wait must commit only the active turn and must not finish the encounter.");

            timeout = EditorApplication.timeSinceStartup + 25;
            bool playerAttacked = false;
            while (board.Outcome == null && EditorApplication.timeSinceStartup < timeout)
            {
                var current = board.Capture();
                if (current.ActivePiece?.Participant.IsManual != true)
                {
                    yield return null;
                    continue;
                }
                var attacks = board.GetLegalAttackTargets();
                if (attacks.Count == 0 && board.GetLegalMoves() is { Count: > 0 } movement)
                {
                    var rivals = current.Pieces.Where(piece => piece.IsAlive && piece.Side != current.ActivePiece.Side).ToArray();
                    var step = movement.OrderBy(cell => rivals.Min(rival => (rival.Location - cell).sqrMagnitude)).First();
                    ClickButton("Player Career Chess Move");
                    ClickCell(step);
                    attacks = board.GetLegalAttackTargets();
                }
                if (attacks.Count == 0)
                {
                    ClickButton("Player Career Chess Wait");
                    yield return null;
                    continue;
                }
                var target = current.Pieces.Single(piece => piece.IsAlive && piece.Location == attacks[0]);
                ClickButton("Player Career Chess Attack");
                ClickCell(attacks[0]);
                Require(board.LastAttack != null && board.Capture().Pieces.Any(piece => piece.Participant.MemberId == target.Participant.MemberId &&
                    piece.Health < target.Health), "An actual attack click must go through the original damage calculation.");
                playerAttacked = true;
                break;
            }
            Require(playerAttacked, "The original encounter did not reach a manual attack.");
            timeout = EditorApplication.timeSinceStartup + 10;
            while (board.Outcome == null && !board.Capture().Pieces.Any(piece => piece.Side == 1 && piece.TurnsTaken > 0) &&
                EditorApplication.timeSinceStartup < timeout)
            {
                if (board.Capture().ActivePiece?.Participant.IsManual == true)
                    ClickButton("Player Career Chess Wait");
                yield return null;
            }
            Require(changes >= 4 && board.Capture().Pieces.Any(piece => piece.Side == 1 && piece.TurnsTaken > 0),
                "The original opponent must execute an actual AI turn.");
            var automatic = new LegacyCareerChessEventInput(combat.Kind, combat.AttackingSide, combat.DefenderAttitude,
                combat.Blue.Select(AsObserver).ToArray(), combat.Red);
            var resolved = new LegacyCareerChessBoard(new LegacyMobaRandom(1729), automatic);
            for (int tick = 0; tick < 4000 && resolved.Outcome == null; tick++)
            {
                if (resolved.Capture().ActivePiece == null)
                    resolved.Advance(.04f);
                else
                    resolved.TryAutoTurn();
            }
            Require(resolved.Outcome != null, "The genuine automatic Gank should reach a confirmed outcome.");
            viewType.GetMethod("Show", instance).Invoke(view, new object[] { resolved, "Blue Test", "Gaint", null, null, null });
            yield return null;
            ClickButton("Finish Player Career Chess Encounter");
            Require(finished == 1, "The return control must acknowledge a genuine result.");
            var casters = combat.Blue.Select(player => new LegacyCareerChessParticipant(player.MemberId, player.HeroId, player.Position,
                player.DutyValues, player.SkillStars, player.Kills, player.Consciousness, player.Judgement, player.ActionSpeed,
                player.MoveRange, player.Health, true, player.Combat, 30001, spirit: 50, spiritLimit: 50)).ToArray();
            board = new LegacyCareerChessBoard(new LegacyMobaRandom(1729), new LegacyCareerChessEventInput(
                combat.Kind, combat.AttackingSide, combat.DefenderAttitude, casters, combat.Red));
            for (int tick = 0; tick < 4000 && board.Capture().ActivePiece?.Participant.IsManual != true; tick++)
                if (board.Capture().ActivePiece == null)
                    board.Advance(.04f);
                else
                    board.TryAutoTurn();
            int casterIndex = board.Capture().ActiveIndex;
            viewType.GetMethod("Show", instance).Invoke(view, new object[] { board, "Blue Test", "FFG", null, null, null });
            yield return null;
            Require(board.ActiveTalentId == 30001 && board.GetLegalTalentTargets().Count == 1,
                "The imported talent button must appear for the actual supported manual caster.");
            ClickButton("Player Career Chess Talent");
            ClickCell(board.GetLegalTalentTargets().Single());
            Require(board.LastTalent?.TalentId == 30001 && board.Capture().Pieces[casterIndex].Spirit == 0 &&
                root.GetComponentsInChildren<Text>().Any(label => label.text.Contains("大声声援", StringComparison.Ordinal)),
                "The original talent control must spend 50 spirit and report the actual cast.");
            viewType.GetMethod("Hide", instance).Invoke(view, null);
            Require(!root.gameObject.activeInHierarchy && GameObject.Find("Original Career Chess Camera") == null,
                "Closing the overlay must stop both the board view and its rendering camera.");
            Debug.Log($"Original career chess UI passed with {frame.Width * frame.Height} recovered tiles, 3v2, actual HP, AI, move, undo, wait, attack, the original talent control and outcome acknowledgement.");

            LegacyCareerChessParticipant WithCombat(LegacyCareerChessParticipant player)
            {
                var stats = LegacyCareerChessCombatStats.LoadOriginal(player.HeroId, 1, 901, 6, 6, 1);
                return new LegacyCareerChessParticipant(player.MemberId, player.HeroId, player.Position, player.DutyValues,
                    player.SkillStars, player.Kills, player.Consciousness, player.Judgement, player.ActionSpeed,
                    player.MoveRange, player.Health, player.IsManual, stats);
            }

            LegacyCareerChessParticipant AsObserver(LegacyCareerChessParticipant player) =>
                new LegacyCareerChessParticipant(player.MemberId, player.HeroId, player.Position, player.DutyValues,
                    player.SkillStars, player.Kills, player.Consciousness, player.Judgement, player.ActionSpeed,
                    player.MoveRange, player.Health, false, player.Combat);

            void ClickButton(string name)
            {
                Canvas.ForceUpdateCanvases();
                var button = root.GetComponentsInChildren<Button>().Single(control => control.name == name);
                Require(button.IsInteractable(), $"Original button '{name}' must be interactable.");
                var rect = (RectTransform)button.transform;
                ClickAt(rect, rect.rect.center, hit => hit.GetComponentInParent<Button>() == button, name);
            }

            void ClickCell(Vector2Int cell)
            {
                var normalized = (Vector2)viewType.GetMethod("CellViewport", instance).Invoke(view, new object[] { cell });
                ClickAt(field, Rect.NormalizedToPoint(field.rect, normalized), hit => hit == field.gameObject, cell.ToString());
            }

            void ClickAt(RectTransform rect, Vector2 local, Func<GameObject, bool> matches, string label)
            {
                var raycastCamera = rect.GetComponentInParent<Canvas>().worldCamera;
                var pointer = new PointerEventData(EventSystem.current)
                {
                    button = PointerEventData.InputButton.Left,
                    position = RectTransformUtility.WorldToScreenPoint(raycastCamera, rect.TransformPoint(local))
                };
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(pointer, hits);
                Require(hits.Count != 0 && matches(hits[0].gameObject),
                    $"Chess input {label} must physically reach its original control (observed {hits.FirstOrDefault().gameObject?.name}).");
                pointer.pointerPressRaycast = hits[0];
                ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerClickHandler);
            }
        }

        private static void CheckRenderedTerrain(RenderTexture target)
        {
            Require(target.IsCreated(), "The isolated original chess camera must render to the gameplay surface.");
            RenderTexture previous = RenderTexture.active;
            var image = new Texture2D(128, 128, TextureFormat.RGB24, false);
            try
            {
                RenderTexture.active = target;
                image.ReadPixels(new Rect(target.width / 2 - 64, target.height / 2 - 64, 128, 128), 0, 0);
                Require(image.GetPixels32().Distinct().Take(32).Count() == 32,
                    "The graphical chess camera must draw the original textured terrain.");
            }
            finally
            {
                RenderTexture.active = previous;
                Object.Destroy(image);
            }
        }

        private static void Require(bool ok, string message)
        {
            if (!ok)
                throw new InvalidOperationException(message);
        }
    }
}
