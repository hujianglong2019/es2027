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

        internal static IEnumerable WaitForResultRows(Transform root)
        {
            // This runner advances on EditorApplication.update, not a coroutine scheduler.
            var scoreRows = root.GetComponentsInChildren<Button>()
                .Where(button => button.name.StartsWith("Player Career Chess Result ", StringComparison.Ordinal))
                .Select(button => (RectTransform)button.transform).ToArray();
            double deadline = EditorApplication.timeSinceStartup + 5;
            while (scoreRows.Any(row => Mathf.Abs(row.anchoredPosition.x) > .01f))
            {
                Require(EditorApplication.timeSinceStartup < deadline, "Result rows must finish sliding into their slots.");
                yield return null;
            }
            Canvas.ForceUpdateCanvases();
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

            var row = (RectTransform)root.Find("Original Career Chess HUD/Operate");
            var input = row.GetComponent<CanvasGroup>();
            var badge = (RectTransform)root.Find("Original Career Chess HUD/Turn");
            bool CommandsReady() => row.gameObject.activeInHierarchy && row.anchoredPosition.x == 0 &&
                input.interactable && input.blocksRaycasts;
            double timeout = EditorApplication.timeSinceStartup + 16;
            while ((board.Capture().ActivePiece?.Participant.IsManual != true || !CommandsReady()) &&
                EditorApplication.timeSinceStartup < timeout)
                yield return null;
            frame = board.Capture();
            Require(frame.ActivePiece?.Participant.IsManual == true && CommandsReady(),
                "The live clock and AI must reach the first manual turn with a clickable command row.");
            viewType.GetMethod("AdvanceTurnHud", instance).Invoke(view, new object[] { .5f });
            Require(Mathf.Approximately(badge.localScale.x, .8f) && badge.anchoredPosition.y == 240 &&
                root.Find("Original Career Chess HUD/ActionProgress/Progress/End").GetComponent<Image>().color.a == .5f,
                "The turn badge must settle above the action caption and the end pulse must stop.");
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
            var attackIcon = attackLabel.transform.parent.Find("icon").GetComponent<Image>();
            Require(frame.ActivePiece.Participant.Combat.AttackSkillId == 901 &&
                attackIcon.isActiveAndEnabled && attackIcon.sprite == Resources.Load<Sprite>("PlayerCareer/Research/AttackIcons/901") &&
                attackIcon.sprite != null && !attackIcon.raycastTarget &&
                attackLabel.isActiveAndEnabled && attackLabel.text == "普通技巧" &&
                attackLabel.cachedTextGenerator.characterCountVisible >= attackLabel.text.Length &&
                actionCorners[1].y < turnCorners[0].y,
                "The basic attack label must render, and the damage line must sit below the turn and result badge.");
            Vector2Int destination = board.GetLegalMoves().First();
            Vector2Int origin = frame.ActivePiece.Location;
            ClickButton("Player Career Chess Move");
            ClickCell(destination);
            Require(CommandsReady() && board.Capture().ActivePiece.Location == destination && board.CanUndoMove &&
                root.GetComponentsInChildren<Text>().Single(item => item.name == "Player Career Chess Target Hint")
                    .text.StartsWith("普通技巧 · 射程 "),
                "The original legal world cell must physically reach the Move handler.");
            var moved = board.Capture();
            ClickCell(destination, PointerEventData.InputButton.Right);
            // Batch Mode registers the newly enabled overlay in the next rendered frame.
            yield return null;
            Require(root.GetComponentsInChildren<Text>().Single(item => item.name == "Career Combatant Identity")
                .text.StartsWith("我方 · ") && root.GetComponentsInChildren<Button>().Any(item =>
                    item.name == "Show Career Combatant Base"),
                "Right-click on the moved unit must open the live combat page.");
            ClickButton("Back from Career Hero Catalog");
            yield return null;
            Require(board.CanUndoMove && board.Capture().ActiveIndex == moved.ActiveIndex &&
                board.Capture().Pieces.Select(ClockState).SequenceEqual(moved.Pieces.Select(ClockState)) &&
                root.GetComponentsInChildren<Text>().Single(item => item.name == "Player Career Chess Target Hint")
                    .text.StartsWith("普通技巧 · 射程 "),
                "Back must resume targeting on the same turn, preserving movement and undo.");
            ClickButton("Player Career Chess Undo");
            Require(CommandsReady() && board.Capture().ActivePiece.Location == origin && !board.CanUndoMove,
                "The original Undo control must restore the actual position and move range.");
            int active = frame.ActiveIndex, before = frame.ActivePiece.TurnsTaken;
            ClickButton("Player Career Chess Wait");
            Require(!input.interactable && !input.blocksRaycasts &&
                board.Capture().Pieces[active].TurnsTaken == before + 1 && board.Capture().ActivePiece == null && finished == 0,
                "Wait must commit only the active turn and must not finish the encounter.");
            viewType.GetMethod("AdvanceTurnHud", instance).Invoke(view, new object[] { .25f });
            Require(row.anchoredPosition.x == -600 && !input.blocksRaycasts && !input.interactable,
                "Outgoing controls must slide linearly without intercepting clicks.");

            timeout = EditorApplication.timeSinceStartup + 25;
            bool playerAttacked = false;
            while (board.Outcome == null && EditorApplication.timeSinceStartup < timeout)
            {
                var current = board.Capture();
                if (current.ActivePiece?.Participant.IsManual != true || !CommandsReady())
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
                if (!board.CanUndoMove)
                    ClickButton("Player Career Chess Attack");
                var aim = viewType.GetMethod("CellViewport", instance).Invoke(view, new object[] { attacks[0] });
                var lastHit = board.LastAttack;
                viewType.GetMethod("OnCellHover", instance).Invoke(view, new[] { aim });
                Require(root.GetComponentsInChildren<Text>().Single(item => item.name == "Player Career Chess Target Hint")
                    .text.EndsWith("无克制") && ReferenceEquals(lastHit, board.LastAttack) &&
                    board.Capture().ActiveIndex == current.ActiveIndex,
                    "Aiming with 901 must show a neutral multiplier without resolving the attack.");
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
                if (board.Capture().ActivePiece?.Participant.IsManual == true && CommandsReady())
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
            var reward = resolved.Outcome.Participants[0];
            var score = root.GetComponentsInChildren<Button>().Single(item => item.name == "Player Career Chess Result 0")
                .transform.Find("Content");
            Require(score.Find("TextExp").GetComponent<Text>().text == "经验" &&
                score.Find("TextEco").GetComponent<Text>().text == "金币" &&
                score.Find("Exp").GetComponent<Text>().text == Mathf.FloorToInt(reward.Experience).ToString() &&
                score.Find("Eco").GetComponent<Text>().text == Mathf.FloorToInt(reward.Gold).ToString(),
                "Chinese results must distinguish match gains from career rewards.");
            foreach (var step in WaitForResultRows(root)) yield return step;
            ClickButton("Player Career Chess Result 0");
            yield return null;
            ClickButton("Toggle Player Career Chess Hero");
            Require(root.GetComponentsInChildren<Text>().Single(item => item.name == "Player Career Chess Economy")
                .text.StartsWith($"局内金币 {Mathf.FloorToInt(reward.Gold)} ·") && finished == 0,
                "A finished encounter must include its gold exactly once before returning to the match.");
            Require(root.GetComponentsInChildren<Button>().Single(item => item.name == "Resume Player Career Chess")
                .GetComponentInChildren<Text>().text == "返回战果" && finished == 0,
                "Inspecting a finished encounter must not return to the map.");
            ClickButton("Resume Player Career Chess");
            yield return null;
            ClickButton("Finish Player Career Chess Encounter");
            Require(finished == 1, "The return control must acknowledge a genuine result.");
            var navigation = CheckHeroNavigation();
            while (navigation.MoveNext()) yield return navigation.Current;
            var tower = CheckTowerControls();
            while (tower.MoveNext()) yield return tower.Current;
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
            ClickButton("Player Career Chess Current Hero");
            yield return null;
            Require(root.GetComponentsInChildren<Button>().Any(b => b.name == "Show Career Combatant Base") &&
                board.Capture().ActiveIndex == casterIndex, "The active character must open directly on the combat sheet.");
            ClickButton("Back from Career Hero Catalog");
            yield return null;
            ClickButton("Player Career Chess Overview");
            yield return null;
            Require(root.GetComponentsInChildren<Text>().Any(item => item.name == "Player Career Chess Milestones" &&
                item.text.StartsWith("关键等级")) && board.Capture().ActiveIndex == casterIndex,
                "The current caster must open on hero details without spending the selected talent.");
            ClickButton("Resume Player Career Chess");
            yield return null;
            ClickCell(board.GetLegalTalentTargets().Single());
            Require(board.LastTalent?.TalentId == 30001 && board.Capture().Pieces[casterIndex].Spirit == 0 &&
                root.GetComponentsInChildren<Text>().Any(label => label.text.Contains("大声声援", StringComparison.Ordinal)),
                "The original talent control must spend 50 spirit and report the actual cast.");
            int afterCast = board.Capture().Turn;
            ClickButton("Player Career Chess Overview");
            yield return null;
            ClickButton($"Player Career Chess Participant {casterIndex}");
            yield return null;
            ClickButton("Toggle Player Career Chess Effects");
            yield return null;
            bool ArmorVisible() => root.GetComponentsInChildren<Text>().Any(text => text.name == "Desc" &&
                text.text.StartsWith("护甲 +") && text.transform.parent.Find("Time").GetComponent<Text>().text == "剩余 2 回合" &&
                text.transform.parent.Find("Icon").GetComponent<Image>().sprite.name == "buff_wk");
            Require(ArmorVisible(), "Show the caster's live armor bonus, original icon and duration.");
            ClickButton("Switch Player Career Chess Team");
            yield return null;
            Require(!ArmorVisible(), "The caster's armor effect must not leak to the opponent.");
            ClickButton($"Player Career Chess Participant {casterIndex}");
            yield return null;
            Require(ArmorVisible() && board.Capture().Turn == afterCast, "Inspection must not consume effects or turns.");
            ClickButton("Toggle Player Career Chess Effects");
            yield return null;
            ClickButton("Resume Player Career Chess");
            viewType.GetMethod("Hide", instance).Invoke(view, null);
            Require(!root.gameObject.activeInHierarchy && GameObject.Find("Original Career Chess Camera") == null,
                "Closing the overlay must stop both the board view and its rendering camera.");
            Debug.Log($"Original career chess UI passed with {frame.Width * frame.Height} recovered tiles, 3v2, actual HP, AI, move, undo, wait, attack, the original talent control and outcome acknowledgement.");

            IEnumerator CheckTowerControls()
            {
                var duel = LegacyCareerChessTalentValidation.TowerTurn();
                int edits = 0;
                viewType.GetMethod("Show", instance).Invoke(view, new object[] { duel, "Blue", "Red", null,
                    (Action)(() => edits++), null });
                var gauge = root.GetComponentsInChildren<RectTransform>().Single(node => node.name == "Career Chess Tower Gauge");
                yield return null;
                Require(gauge.Find("heroIcon").GetComponent<Image>().sprite.name == "icon_tower2" &&
                    gauge.Find("red").gameObject.activeInHierarchy && !gauge.Find("blue").gameObject.activeSelf,
                    "The defending red tower must have its own original initiative icon.");
                ClickButton("Player Career Chess Tower Target");
                yield return null;
                Require(root.GetComponentsInChildren<Text>().Any(label => label.text.StartsWith("Blue · ")) && edits == 0,
                    "Inspecting the expected target must pause on the attacker without recording a turn.");
                ClickButton("Resume Player Career Chess");
                yield return null;
                var exit = duel.GetTowerExitMove();
                ClickButton("Player Career Chess Exit Move");
                yield return null;
                Require(exit.HasValue && duel.Capture().ActivePiece.Location == exit.Value && !gauge.gameObject.activeSelf &&
                    GameObject.Find("Player Career Chess Tower Target") == null && edits == 1,
                    "One move must hide the tower controls once no attacker is in range.");
                ClickButton("Player Career Chess Undo");
                Require(gauge.gameObject.activeInHierarchy && duel.TowerTargetIndex == 0 && edits == 2,
                    "Undo must restore the gauge and target on the same turn.");
            }

            IEnumerator CheckHeroNavigation()
            {
                LegacyCareerChessParticipant Role(int id, int slot, float gold)
                {
                    var stats = LegacyCareerChessCombatStats.LoadOriginal(id, 6, 401, 5, 5, entryGold: gold);
                    return new LegacyCareerChessParticipant(id, id, slot, new[] { 0, 0, 0, 100, 0, 0 },
                        0, 0, 5, 5, 30, stats.MoveRange, stats.MaximumHealth, true, stats);
                }
                var links = new LegacyCareerChessBoard(new LegacyMobaRandom(1729),
                    new LegacyCareerChessEventInput(LegacyCareerChessEventKind.Teamfight, 0, 0,
                        new[] { Role(4, 0, 1000), Role(26, 1, 999) }, new[] { Role(15, 0, 2000) }));
                viewType.GetMethod("Show", instance).Invoke(view, new object[] { links, "Blue", "Red", null, null, null });
                yield return null;
                ClickButton("Player Career Chess Overview");
                yield return null;
                Require(root.GetComponentsInChildren<Button>().Single(item => item.name == "Switch Player Career Chess Team")
                    .GetComponentInChildren<Text>().text == "切换队伍", "The team switch must use the current language.");
                string Gold() => root.GetComponentsInChildren<Text>().Single(item => item.name == "Player Career Chess Economy").text;
                Require(Gold().StartsWith("局内金币 1000 · 已达 2/4 档"), "Exact gold thresholds must count.");
                ClickButton("Player Career Chess Full Profile");
                yield return null;
                var battlePanel = root.GetComponentsInChildren<RectTransform>().Single(item => item.name == "Champion Battle")
                    .Find("DetailPanel");
                var progress = root.GetComponentsInChildren<Text>().Single(item => item.name == "Career Combatant Progress");
                Require(battlePanel.gameObject.activeInHierarchy && progress.text.EndsWith("金币档位已达 2/4") &&
                    battlePanel.Find("Buffs/Viewport/Content").GetComponentsInChildren<Text>()
                        .Any(label => label.name == "Time" && label.text == "1000 金币"),
                    "The real battle panel must include the newly reached 1000 gold bonus.");
                ClickButton("Show Career Combatant Base");
                yield return null;
                var basePanel = root.GetComponentsInChildren<RectTransform>().Single(item => item.name == "hero_details")
                    .Find("BasePanel");
                int GoldMarkers() => basePanel.Find("Eco/Viewport/Content").Cast<Transform>().Count(row =>
                    row.gameObject.activeInHierarchy && row.Find("Enable").gameObject.activeSelf);
                var link = basePanel.Find("Collocation/Viewport/Content/Career Catalog Collocation 0");
                Require(!battlePanel.gameObject.activeInHierarchy && GoldMarkers() == 2 &&
                    link.Find("Enable").gameObject.activeInHierarchy && link.Find("Icon").GetComponent<Image>().raycastTarget,
                    "Reached milestones and the living ally must use the original markers.");
                link.Find("Icon").GetComponent<Button>().onClick.Invoke();
                Require(progress.text.EndsWith("金币档位已达 0/4") && GoldMarkers() == 0,
                    "Following the allied hero at 999 must clear the previous hero's gold markers.");
                ClickButton("Show Career Combatant Battle");
                yield return null;
                Require(!battlePanel.Find("Buffs/Viewport/Content").GetComponentsInChildren<Text>()
                    .Any(label => label.name == "Time" && label.text.EndsWith(" 金币")),
                    "The reused effect list must not show bonuses from the last hero.");
                ClickButton("Back from Career Hero Catalog");
                yield return null;
                Require(Gold().StartsWith("局内金币 1000 ·") && links.Capture().Turn == 0,
                    "Back must restore the same participant and keep the battle paused.");
                ClickButton("Toggle Player Career Chess Effects");
                yield return null;
                Require(root.GetComponentsInChildren<Text>().Any(item => item.name == "Chess Effects Page") &&
                    !root.GetComponentsInChildren<Text>().Any(item => item.name == "Player Career Chess Economy"),
                    "Only one detail page may be visible.");
                bool EffectTime(string caption) => root.GetComponentsInChildren<Text>().Any(item =>
                    item.name == "Time" && item.text == caption && item.transform.parent.name.StartsWith("Battle Effect "));
                bool firstGold = EffectTime("500 金币"), secondGold = EffectTime("1000 金币");
                int page = 1;
                while (root.GetComponentsInChildren<Button>().Any(item => item.name == "Next Chess Effects" && item.IsInteractable()))
                {
                    Require(++page <= 10, "Effect paging must stop at the last page.");
                    ClickButton("Next Chess Effects");
                    yield return null;
                    firstGold |= EffectTime("500 金币");
                    secondGold |= EffectTime("1000 金币");
                }
                Require(firstGold && secondGold && !EffectTime("2000 金币"), "Only reached gold steps appear as effects.");
                while (page-- > 1)
                    ClickButton("Previous Chess Effects");
                ClickButton("Toggle Player Career Chess Effects");
                yield return null;
                Require(Gold().StartsWith("局内金币 1000 ·") && links.Capture().Turn == 0,
                    "Closing battle effects must restore the same hero without advancing play.");
                ClickButton("Toggle Player Career Chess Gold");
                yield return null;
                string Steps() => root.GetComponentsInChildren<Text>().Single(item => item.name == "Player Career Chess Milestones").text;
                Require(Steps().Contains("已达  1000   物攻 +9") && Steps().Contains("未达  2000   生命 +288") &&
                    Gold().Contains("生命上限在升级或重置生命时更新"), "Show actual gold effects and delayed HP updates.");
                ClickButton("Previous Player Career Chess Member");
                Require(Gold().StartsWith("局内金币 999 ·") && Steps().StartsWith("金币加成") &&
                    root.GetComponentsInChildren<Text>().Any(item => item.text == "选手 2/2"),
                    "Previous from the first member must wrap within blue and preserve the gold tab.");
                ClickButton("Next Player Career Chess Member");
                Require(Gold().StartsWith("局内金币 1000 ·"), "Next from the last member must wrap to the first.");
                ClickButton("Switch Player Career Chess Team");
                yield return null;
                Require(Gold().StartsWith("局内金币 2000 ·") &&
                    !root.GetComponentsInChildren<Button>().Any(item => item.name == "Previous Player Career Chess Member"),
                    "Red has one combatant. Do not show arrows or change the tab.");
                ClickButton("Switch Player Career Chess Team");
                yield return null;
                Require(Gold().StartsWith("局内金币 1000 ·") && Steps().StartsWith("金币加成"),
                    "Changing sides must select the first team member.");
                var roster = viewType.GetField("roster", instance).GetValue(view);
                bool Shortcut(KeyCode key) => (bool)roster.GetType().GetMethod("Shortcut", instance)
                    .Invoke(roster, new object[] { key });
                Require(Shortcut(KeyCode.LeftArrow) && Gold().StartsWith("局内金币 999 ·") &&
                    Shortcut(KeyCode.RightArrow) && Gold().StartsWith("局内金币 1000 ·"),
                    "Arrow shortcuts must select the same members as the original buttons.");
                ClickButton("Player Career Chess Ally");
                yield return null;
                Require(Steps().Contains("未达  1000   魔抗 +18"), "Gold steps must follow the selected ally.");
                Require(Gold().StartsWith("局内金币 999 · 已达 0/4 档"), "Follow the actual ally on the hero sheet.");
                ClickButton("Player Career Chess Participant 0");
                yield return null;
                ClickButton("Player Career Chess Enemy");
                yield return null;
                Require(Gold().StartsWith("局内金币 2000 · 已达 1/5 档") && Steps().Contains("已达  2000   法穿 +7%") && links.Capture().Turn == 0,
                    "Follow the opposing hero without advancing the battle.");
                ClickButton("Resume Player Career Chess");
            }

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

            void ClickCell(Vector2Int cell, PointerEventData.InputButton button = PointerEventData.InputButton.Left)
            {
                var normalized = (Vector2)viewType.GetMethod("CellViewport", instance).Invoke(view, new object[] { cell });
                ClickAt(field, Rect.NormalizedToPoint(field.rect, normalized), hit => hit == field.gameObject, cell.ToString(), button);
            }

            void ClickAt(RectTransform rect, Vector2 local, Func<GameObject, bool> matches, string label,
                PointerEventData.InputButton button = PointerEventData.InputButton.Left)
            {
                var raycastCamera = rect.GetComponentInParent<Canvas>().worldCamera;
                var pointer = new PointerEventData(EventSystem.current)
                {
                    button = button,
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
