using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
    public static class LegacyPlayerCareerLadderValidation
    {
        private const string Key = "ESportsClub.PlayerCareerLadder";
        private static IEnumerator test;

        static LegacyPlayerCareerLadderValidation() => EditorApplication.playModeStateChanged += OnModeChanged;

        [MenuItem("Tools/ESports Club/Validate Original Career Ladder")]
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/LegacyOpeningLeaguePreview.unity");
            SessionState.SetBool(Key, true);
            SessionState.SetBool(Key + ".Failed", false);
            EditorApplication.isPlaying = true;
        }

        private static void OnModeChanged(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(Key, false))
                return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                test = LegacyOpeningRegularSeasonValidation.ValidatePlayerCareerLadder();
                EditorApplication.update += Step;
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                bool failed = SessionState.GetBool(Key + ".Failed", false);
                SessionState.EraseBool(Key);
                SessionState.EraseBool(Key + ".Failed");
                if (Application.isBatchMode)
                    EditorApplication.Exit(failed ? 1 : 0);
            }
        }

        private static void Step()
        {
            try
            {
                if (test.MoveNext())
                    return;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                SessionState.SetBool(Key + ".Failed", true);
            }
            EditorApplication.update -= Step;
            EditorApplication.isPlaying = false;
        }
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static IEnumerator ValidatePlayerCareerLadder()
        {
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var random = UnityEngine.Random.state;
            string directory = Path.Combine(Path.GetTempPath(), "es2027-career-ladder-check-" + Guid.NewGuid().ToString("N"));
            string file = Path.Combine(directory, "legacy-player-career." + Guid.NewGuid().ToString("N") + ".json");
            Directory.CreateDirectory(directory);
            try
            {
                // This opens an older April 10 checkpoint with no ladder state. A preexisting Gaint
                // result supplies the evening stage; every later ladder result is produced by real board actions.
                var day = LegacyCareerPracticeMatchValidation.PracticeFixture(1, false).Replace("practice:chess", "evening3:free");
                day = day[..^1] + ",\"practiceResult\":{\"tick\":800,\"winnerSide\":0,\"reason\":0,\"playerStress\":25}," +
                    "\"morningTraining\":{\"plan\":10001,\"hero\":28,\"charged\":true,\"settled\":true}," +
                    "\"thirdEvening\":{\"unlocked\":true}}";
                File.WriteAllText(file, day);
                InvokeRegionalCup(host, "EnableCareerMenu", directory);
                InvokeRegionalCup(host, "OpenPlayerCareer");
                var view = ReadRegionalCup(host, "playerCareer");
                Open();
                OpenLadder();
                Require(Visible("Original Player Career Evening Ladder") && Value<int>("LadderScore") == 2000,
                    "An older checkpoint must open the original ladder with its original starting rank.");
                int initialStamina = Value<int>("Stamina");
                float initialStress = Value<float>("Stress");
                int initialMoney = Value<int>("Money");
                float initialExperience = ValueWithArg<float>("AccumulatedExperience", 0);
                int initialUnderstanding = ValueWithArg<int>("HeroUnderstanding", 1);
                Click("Start Player Career Ladder");
                Require(Visible("Original Player Career Ladder Heroes"), "Ladder Start must use the original champion picker.");
                Click("Select Player Career Ladder Hero 1");
                UnityEngine.Random.InitState(1729);
                Click("Confirm Player Career Ladder Hero");
                Require(Visible("Original Player Career Ladder Encounter Offer") && Value<int>("Stamina") == initialStamina,
                    "The randomly selected encounter prompt must appear before any stamina is charged.");
                string offered = File.ReadAllText(file);
                Open();
                EnsureOpen();
                Require(Visible("Original Player Career Ladder Encounter Offer") && File.ReadAllText(file) == offered,
                    "Reloading the offer must not reroll the encounter.");
                yield return null;
                Click("Player Career Ladder Control Automatic");

                double deadline = Time.realtimeSinceStartupAsDouble + 20;
                int pendingPoints;
                using (File.Open(file + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None))
                {
                    while (!Visible("Player Career Ladder Save Error") && Time.realtimeSinceStartupAsDouble < deadline)
                        yield return null;
                    Require(Visible("Player Career Ladder Save Error") && Value<int>("Stamina") == initialStamina,
                        "A real save lock must leave the finished battle recoverable and the checkpoint untouched.");
                    pendingPoints = (int)ReadRegionalCup(ReadRegionalCup(Career(), "ladderReceipt"), "points");
                }
                Click("Retry Player Career Ladder Save");
                Require(Visible("Original Player Career Ladder Result"), "The fully automatic board must finish to the original ladder receipt.");
                var ladder = ReadRegionalCup(view, "eveningLadder");
                var board = (LegacyCareerChessBoard)ReadRegionalCup(ladder, "board");
                var outcome = board.Outcome;
                Require(outcome != null && outcome.Participants.Any(actor => actor.DamageDealt > 0) &&
                    outcome.Participants.Single(actor => actor.MemberId == 0).HeroId == 1,
                    "The actual terminal board must contain a played outcome for the chosen hero.");
                var pointsText = host.GetComponentsInChildren<Text>().Single(label => label.name == "Player Career Ladder Result Points");
                int points = int.Parse(pointsText.text);
                bool won = outcome.WinnerSide == 0;
                Require(points == pendingPoints && (won ? points is >= 15 and <= 19 : points is >= -5 and <= -1) &&
                    pointsText.verticalOverflow == VerticalWrapMode.Overflow &&
                    host.GetComponentsInChildren<Text>().Single(label => label.name == "Player Career Ladder Result Score").verticalOverflow == VerticalWrapMode.Overflow,
                    "The original score roll must survive a write retry and remain visible in the original receipt.");
                string beforeConfirm = File.ReadAllText(file);
                Require(Value<int>("Stamina") == initialStamina - 10 && Mathf.Approximately(Value<float>("Stress"), initialStress + 10)
                    && Value<int>("LadderScore") == 2000 && ValueWithArg<float>("AccumulatedExperience", 0) == initialExperience,
                    "The terminal board must charge resources once and keep payout pending confirmation.");
                Open();
                EnsureOpen();
                Require(Visible("Original Player Career Ladder Result") && File.ReadAllText(file) == beforeConfirm,
                    "The pending receipt must reload without simulating a second match.");
                Click("Confirm Player Career Ladder Result");
                Require(Value<int>("LadderScore") == 2000 + points && Value<int>("Money") == initialMoney &&
                    ValueWithArg<float>("AccumulatedExperience", 0) == initialExperience + (won ? 1 : 0) &&
                    ValueWithArg<int>("HeroUnderstanding", 1) == initialUnderstanding + (won ? 1 : 0),
                    "Confirming must commit the actual rank, experience and selected hero understanding once.");
                Require(!(bool)InvokeRegionalCup(Career(), "TryConfirmLadderResult"),
                    "The same receipt must not be claimable twice.");
                string confirmed = File.ReadAllText(file);
                Open();
                Require(Value<int>("LadderScore") == 2000 + points && File.ReadAllText(file) == confirmed,
                    "The settled balance must survive loading without any rewrite.");

                OpenLadder();
                Click("Start Player Career Ladder");
                Click("Select Player Career Ladder Hero 1");
                Click("Confirm Player Career Ladder Hero");
                yield return null;
                Click("Player Career Ladder Control Player");
                var manual = (LegacyCareerChessBoard)ReadRegionalCup(ReadRegionalCup(view, "eveningLadder"), "board");
                var pieces = manual.Capture().Pieces;
                Require(Visible("Original Player Career Chess") &&
                    pieces.Count(piece => piece.Participant.IsManual) == 1 &&
                    pieces.Single(piece => piece.Participant.IsManual).Participant.MemberId == 0,
                    "Focus on oneself must open the actual board with only the player under manual control.");
                Open();
                EnsureOpen();
                var restarted = (LegacyCareerChessBoard)ReadRegionalCup(ReadRegionalCup(view, "eveningLadder"), "board");
                Require(restarted.Capture().Pieces.Select(piece => (piece.Participant.HeroId, piece.Location))
                    .SequenceEqual(pieces.Select(piece => (piece.Participant.HeroId, piece.Location))) &&
                    Value<int>("Stamina") == initialStamina - 10,
                    "Reloading a live board must reconstruct the same offer, starting positions and uncharged cost.");
                // Save an actual action phase rather than a freshly created encounter.
                for (int step = 0; step < 1000 && (restarted.Capture().ActivePiece?.Participant.IsManual != true ||
                    restarted.GetLegalMoves().Count == 0); step++)
                    Followup(restarted);
                Require(restarted.Capture().ActivePiece?.Participant.IsManual == true &&
                    restarted.TryMove(restarted.GetLegalMoves().First()) && restarted.CanUndoMove,
                    "The resumption fixture must include a genuine, undoable player move.");
                var storedFrame = restarted.Capture();
                var targets = restarted.GetLegalAttackTargets().ToArray();
                var talents = restarted.GetLegalTalentTargets().ToArray();
                Click("Save Player Career Chess Progress");
                string duringBattle = File.ReadAllText(file);
                Require(duringBattle.Contains("\"replayVersion\":1") && !Visible("Original Player Career Chess"),
                    "The board save action must write the in-progress journal and return to the career.");
                Open();
                EnsureOpen();
                var resumed = (LegacyCareerChessBoard)ReadRegionalCup(ReadRegionalCup(view, "eveningLadder"), "board");
                var resumedFrame = resumed.Capture();
                Require(resumedFrame.Map == storedFrame.Map && resumedFrame.Formation == storedFrame.Formation &&
                    resumedFrame.Turn == storedFrame.Turn && resumedFrame.ActiveIndex == storedFrame.ActiveIndex &&
                    resumedFrame.Tiles.SequenceEqual(storedFrame.Tiles) &&
                    PieceState(resumedFrame).SequenceEqual(PieceState(storedFrame)) && resumed.CanUndoMove &&
                    resumed.GetLegalAttackTargets().SequenceEqual(targets) && resumed.GetLegalTalentTargets().SequenceEqual(talents) &&
                    Value<int>("Stamina") == initialStamina - 10,
                    "A loaded move must preserve terrain, turn, range, health, action and undo without charging another encounter.");

                Require(restarted.TryUndoMove() && resumed.TryUndoMove(), "Both boards must be able to undo the saved move.");
                for (int step = 0; step < 5000 && !restarted.IsComplete && !resumed.IsComplete; step++)
                {
                    Followup(restarted);
                    Followup(resumed);
                }
                Require(restarted.Outcome != null && resumed.Outcome != null &&
                    restarted.Outcome.WinnerSide == resumed.Outcome.WinnerSide &&
                    PieceState(restarted.Capture()).SequenceEqual(PieceState(resumed.Capture())),
                    "Equal commands after the save must produce the same terminal result and state.");
                string migrationBackup = file + ".pre-release.bak";
                Require(File.ReadAllText(migrationBackup) == day,
                    "The first player career change must retain the exact old data through further writes.");
                File.WriteAllText(file, "{");
                InvokeRegionalCup(view, "Show");
                Require(Visible("Continue Player Career") == false || !host.GetComponentsInChildren<Button>()
                    .Single(item => item.name == "Continue Player Career").IsInteractable(),
                    "A damaged active archive must be rejected.");
                File.Copy(migrationBackup, file, true);
                InvokeRegionalCup(view, "Show");
                Open();
                Require(Value<int>("LadderScore") == 2000 && Value<int>("Stamina") == initialStamina,
                    "Restoring the retained old checkpoint must recover the original rank and action points.");
                Debug.Log($"Original career ladder Play Mode passed. Board winner side {outcome.WinnerSide}, score change {points}, saved manual move, deterministic outcome and old checkpoint recovery.");

                static IEnumerable<(int Hero, Vector2Int Cell, int Moves, int Turns, float Action, float Hp, float Spirit, float Stress)>
                    PieceState(LegacyCareerChessFrame frame) => frame.Pieces.Select(piece =>
                        (piece.Participant.HeroId, piece.Location, piece.MovesRemaining, piece.TurnsTaken, piece.ActionValue,
                            piece.Health, piece.Spirit, piece.Stress));

                static void Followup(LegacyCareerChessBoard chess)
                {
                    var frame = chess.Capture();
                    var active = frame.ActivePiece;
                    if (active == null)
                    {
                        chess.Advance(.25f);
                        return;
                    }
                    if (!active.Participant.IsManual)
                    {
                        chess.TryAutoTurn();
                        return;
                    }
                    var attacks = chess.GetLegalAttackTargets();
                    if (attacks.Count > 0)
                    {
                        chess.TryAttack(attacks[0]);
                        return;
                    }
                    var enemy = frame.Pieces.Where(piece => piece.Side != active.Side && piece.IsAlive)
                        .OrderBy(piece => (piece.Location - active.Location).sqrMagnitude).FirstOrDefault();
                    var moves = chess.GetLegalMoves();
                    if (enemy != null && moves.Count > 0)
                        chess.TryMove(moves.OrderBy(cell => (cell - enemy.Location).sqrMagnitude).First());
                    chess.EndTurn();
                }

                object Career() => ReadRegionalCup(view, "career");
                T Value<T>(string property) => (T)ReadRegionalCup(Career(), property);
                T ValueWithArg<T>(string method, int argument) => (T)InvokeRegionalCup(Career(), method, argument);
                bool Visible(string name) => host.GetComponentsInChildren<RectTransform>().Any(item => item.name == name);
                void Click(string name)
                {
                    var button = host.GetComponentsInChildren<Button>().Single(item => item.name == name);
                    Require(button.IsInteractable(), name + " must be enabled.");
                    if (name.StartsWith("Player Career Ladder Control ", StringComparison.Ordinal))
                    {
                        Canvas.ForceUpdateCanvases();
                        var graphic = button.targetGraphic.rectTransform;
                        var camera = button.GetComponentInParent<Canvas>().worldCamera;
                        var pointer = new PointerEventData(EventSystem.current)
                        {
                            button = PointerEventData.InputButton.Left,
                            position = RectTransformUtility.WorldToScreenPoint(camera, graphic.TransformPoint(graphic.rect.center))
                        };
                        var hits = new List<RaycastResult>();
                        EventSystem.current.RaycastAll(pointer, hits);
                        Require(hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Button>() == button,
                            "A real raycast must reach " + name);
                        ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
                    }
                    else
                        button.onClick.Invoke();
                }
                void Open()
                {
                    if (!Visible("Continue Player Career"))
                        InvokeRegionalCup(view, "Show");
                    Click("Continue Player Career");
                }
                void EnsureOpen()
                {
                    if (!Visible("Original Player Career Evening Ladder") && Visible("Open Player Career Evening Coach"))
                        OpenLadder();
                }
                void OpenLadder()
                {
                    if (Visible("Open Player Career Evening Coach"))
                        Click("Open Player Career Evening Coach");
                    Click("Player Career Coach Choice 2");
                    Click("Advance Player Career Coach Dialogue");
                }
            }
            finally
            {
                UnityEngine.Random.state = random;
                foreach (string item in Directory.GetFiles(directory))
                    File.Delete(item);
                Directory.Delete(directory);
            }
        }
    }
}
