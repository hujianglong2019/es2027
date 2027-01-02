#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Random = System.Random;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private static void CheckChessLandscape(Action<bool, string> require)
        {
            var lens = GameObject.Find("Original Career Chess Camera").GetComponent<Camera>();
            var ground = GameObject.Find("Distant Chess Terrain").GetComponent<MeshRenderer>();
            var paths = GameObject.Find("Distant Chess Paths").GetComponent<MeshRenderer>();
            var trees = GameObject.Find("Distant Chess Forest").GetComponent<MeshRenderer>();
            var fade = GameObject.Find("Original Chess Edge Fade").GetComponent<RawImage>();
            var boundary = ground.transform.parent.GetComponentsInChildren<SpriteRenderer>();
            require(Mathf.Approximately(lens.fieldOfView, 30) && ground.receiveShadows && trees.enabled &&
                GameObject.Find("WarChess key light").GetComponent<Light>().shadows == LightShadows.Soft &&
                boundary.Count(item => item.name == "Original Chess Boundary") == 4 &&
                boundary.Count(item => item.name == "Original Chess Boundary Glow" && item.sprite.name == "line_1") == 4 &&
                fade.isActiveAndEnabled && !fade.raycastTarget && fade.texture.height == 256,
                "Missing chess shadows, camera falloff or original perimeter.");
            var footprint = ground.bounds;
            footprint.Encapsulate(paths.bounds);
            var plane = new Plane(Vector3.up, ground.transform.position);
            foreach (var corner in new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one })
            {
                Ray ray = lens.ViewportPointToRay(corner);
                require(plane.Raycast(ray, out float distance), "Chess camera lost sight of the board.");
                Vector3 point = ray.GetPoint(distance);
                require(point.x > footprint.min.x && point.x < footprint.max.x &&
                    point.z > footprint.min.z && point.z < footprint.max.z,
                    $"Chess terrain ends before the corner {corner} at {point}, bounds {footprint}.");
            }
        }

        private static void CheckChessSelection(Transform command, Action<bool, string> require)
        {
            var cursor = command.parent.Find("Select").GetComponent<Image>();
            require(cursor.isActiveAndEnabled && cursor.sprite != null && !cursor.raycastTarget &&
                cursor.GetComponent<LayoutElement>().ignoreLayout &&
                Vector3.Distance(cursor.transform.position, command.position) < .5f,
                "Wrong chess command highlight: " + command.name);
        }

        private static void CheckChessAttack(Transform row, LegacyCareerChessCombatStats combat, Action<bool, string> require)
        {
            var action = LegacyPlayerCareer.ResearchRules.attacks.Single(item => item.id == combat.AttackSkillId);
            var icon = row.Find("icon").GetComponent<Image>();
            var title = row.Find("Text_NAME").GetComponent<Text>();
            var mark = row.Find("Mark").GetComponent<Image>();
            bool burst = combat.Technique?.id == 40402012u;
            require(icon.isActiveAndEnabled && icon.sprite != null && icon.sprite == Resources.Load<Sprite>(action.icon) &&
                title.text == action.DisplayName && title.cachedTextGenerator.characterCountVisible >= title.text.Length &&
                mark.isActiveAndEnabled == burst && (!burst || mark.sprite != null) &&
                !icon.raycastTarget && !mark.raycastTarget, $"Wrong chess attack {action.DisplayName}: " +
                $"text={title.text} visible={title.cachedTextGenerator.characterCountVisible} " +
                $"icon={icon.sprite?.name} burst={mark.isActiveAndEnabled}/{burst}");
        }

        private void TapChessCell(LegacyCareerChessView view, Vector2Int cell, bool inspect, Action<bool, string> require,
            Vector2? point = null)
        {
            Canvas.ForceUpdateCanvases();
            var driver = GetComponentsInChildren<LegacyCareerChessViewDriver>()
                .Single(item => item.name == "Player Career Chess Viewport");
            var viewport = (RectTransform)driver.transform;
            Vector2 local = Rect.NormalizedToPoint(viewport.rect, point ?? view.CellViewport(cell));
            var input = new PointerEventData(EventSystem.current)
            {
                button = inspect ? PointerEventData.InputButton.Right : PointerEventData.InputButton.Left,
                position = RectTransformUtility.WorldToScreenPoint(
                    viewport.GetComponentInParent<Canvas>().worldCamera, viewport.TransformPoint(local))
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(input, hits);
            require(hits.Count > 0 && ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject)
                == driver.gameObject, "Cell blocked: " + cell + " by " + hits.FirstOrDefault().gameObject);
            input.pointerPressRaycast = input.pointerCurrentRaycast = hits[0];
            Debug.Log($"Standalone pointer chess {cell} at {input.position}");
            ExecuteEvents.Execute(driver.gameObject, input, ExecuteEvents.pointerClickHandler);
        }

        private IEnumerator InspectChessFeedback(Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require, bool lowQuality)
        {
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            LegacyTitleSettingsView.SetTitleAudioActive(false);
            int previous = QualitySettings.GetQualityLevel();
            try
            {
                if (lowQuality)
                {
                    // Match the title settings' Low preset, without writing a preference.
                    QualitySettings.SetQualityLevel(1);
                    yield return null;
                    require(QualitySettings.GetQualityLevel() == 1 && QualitySettings.shadows == ShadowQuality.Disable,
                        "Run with the actual low preset and no realtime shadows.");
                }
                var test = RunChessFeedback(press, button, snapshot, require);
                while (test.MoveNext()) yield return test.Current;
                Debug.Log($"Chess preset: {QualitySettings.names[QualitySettings.GetQualityLevel()]}, shadows {QualitySettings.shadows}.");
            }
            finally
            {
                if (lowQuality)
                    QualitySettings.SetQualityLevel(previous);
            }
        }

        private IEnumerator RunChessFeedback(Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            void Command(string name)
            {
                int before = LegacyTitleSettingsView.PlayedClicks;
                press("Player Career Chess " + name);
                require(LegacyTitleSettingsView.PlayedClicks == before + 1, "One click1 per chess command: " + name);
            }

            const string path = "PlayerCareer/Chess/Feedback/";
            foreach (string effect in new[] { "Hit", "Die_Blue", "Die_Red", "BulletBlue", "BulletRed", "MagicChargeBlue" })
            {
                var prefab = Resources.Load<GameObject>(path + effect);
                var systems = prefab.GetComponentsInChildren<ParticleSystem>();
                require(systems.Length >= 2 && systems.All(s => !s.main.playOnAwake && s.gameObject.layer == 31),
                    "Missing original effect or incorrect layer: " + effect);
                foreach (var renderer in prefab.GetComponentsInChildren<ParticleSystemRenderer>())
                {
                    var material = renderer.sharedMaterial;
                    require(material != null && material.shader.isSupported &&
                        !material.shader.name.Contains("Error") && material.mainTexture != null,
                        "Missing particle material: " + renderer.name);
                }
            }
            var clips = Resources.LoadAll<AudioClip>(path + "Audio");
            require(clips.Length == 11 && clips.All(c => c.samples > 0 && c.length > 0 && c.length < 10) &&
                clips.Count(c => c.name.StartsWith("SFX_", StringComparison.Ordinal)) == 7 &&
                new[] { "UI_战斗结束界面", "UI_战斗胜利欢呼", "UI_战斗失败倒彩", "UI_撤退" }.All(id => clips.Any(c => c.name == id)),
                "Original chess sound cues are incomplete.");

            int returns = 0;
            var view = new LegacyCareerChessView(transform, status.font, () => returns++);
            string commandSample = null;
            LegacyCareerChessParticipant Player(int member, int hero, int slot, uint skill, int stars, float solo,
                float team, float awareness, float judgement, int[] duties, bool manual, uint talent = 0, uint technique = 0, float? health = null)
            {
                if (commandSample != null && member == 4)
                {
                    // The first actor normally uses AP. A physical assassin gives skill 101 a nonzero baseline.
                    hero = 3;
                    skill = commandSample == "Normal" ? 901u : 101u;
                    technique = commandSample == "Burst" ? 40402012u : 0u;
                }
                var combat = LegacyCareerChessCombatStats.LoadOriginal(hero, 1, skill, solo, team, effectId: technique);
                return new LegacyCareerChessParticipant(member, hero, slot, duties, stars, 0, awareness, judgement,
                    30 + judgement / 5, combat.MoveRange, health ?? combat.MaximumHealth, manual, combat, talent, 50);
            }
            LegacyCareerChessEventInput Gank(bool manual, bool skip = false, uint ability = 30001)
            {
                uint talent = manual ? ability : 0;
                var blue = new[]
                {
                    Player(1, 23, 3, 201, 0, 4, 6, 5, 4, new[] { 0, 0, 9, 100, 0, 1 }, manual, talent),
                    Player(2, 4, 1, 301, 1, 6, 4, 5, 6, new[] { 0, 0, 0, 104, 6, 0 }, manual, talent),
                    Player(3, 22, 4, 401, 1, 4, 4, 6, 6, new[] { 0, 4, 0, 100, 0, 6 }, manual, talent)
                };
                var red = new[]
                {
                    Player(4, talent == 30002 ? 14 : 18, 4, manual ? 901u : 401u, 0, 10, 10, 10, 20,
                        new[] { 0, 0, 2, 100, 0, 8 }, manual, talent),
                    Player(5, 23, 3, 201, 0, 10, 10, 10, 20, new[] { 0, 0, 9, 100, 0, 1 }, manual, talent)
                };
                return new LegacyCareerChessEventInput(LegacyCareerChessEventKind.Gank, 0, 0, blue, red, quickPass: skip);
            }
            void Show(LegacyCareerChessBoard value) => view.Show(value, "Blue", "Red",
                (side, id) => "Player " + id);
            void Tap(Vector2Int cell, bool inspect = false) => TapChessCell(view, cell, inspect, require);
            Image GaugeHit(int index) => GameObject.Find($"Career Chess Action Gauge {index}")
                .transform.Find("attack").GetComponent<Image>();
            void CheckOverheadAttacks(LegacyCareerChessFrame frame)
            {
                for (int i = 0; i < frame.Pieces.Count; i++)
                {
                    var piece = frame.Pieces[i];
                    if (!piece.IsAlive)
                        continue;
                    var bar = GameObject.Find("Career Chess Health " + i).transform;
                    var icon = bar.Find("skill/value")?.GetComponent<Image>();
                    uint id = piece.Participant.Combat.AttackSkillId;
                    var attack = LegacyPlayerCareer.ResearchRules.attacks.Single(item => item.id == id);
                    require(icon != null && icon.isActiveAndEnabled && !icon.raycastTarget && icon.sprite != null &&
                        icon.sprite == Resources.Load<Sprite>(attack.icon) && icon.rectTransform.rect.size == Vector2.one * 34,
                        $"Expected the non-blocking attack icon {id} on chess participant {i}.");
                    var skill = RectTransformUtility.CalculateRelativeRectTransformBounds(bar, icon.transform);
                    var hp = RectTransformUtility.CalculateRelativeRectTransformBounds(bar, bar.Find("HP"));
                    require(skill.center.x < hp.min.x && Mathf.Abs(skill.center.y - hp.center.y) < 1,
                        $"The attack icon must sit on the left edge of health bar {i}.");
                }
            }

            var board = new LegacyCareerChessBoard(new Random(1729), Gank(true));
            IEnumerable AwaitActorCard()
            {
                float limit = Time.realtimeSinceStartup + 8;
                while (!board.IsComplete && board.Capture().ActivePiece == null && Time.realtimeSinceStartup < limit)
                    yield return null;
                require(board.Capture().ActivePiece != null, "Expected an active chess turn.");
                var card = (RectTransform)GameObject.Find("Original Chess Actor").transform;
                var detail = card.Find("BtnDetail").GetComponent<Image>();
                float deadline = Time.realtimeSinceStartup + 2;
                var row = (RectTransform)card.parent.Find("Original Career Chess HUD/Operate");
                var input = row.GetComponent<CanvasGroup>();
                while ((card.anchoredPosition.x != 0 || !view.ReadyForChessInput) &&
                    Time.realtimeSinceStartup < deadline)
                {
                    if (card.anchoredPosition.x != 0)
                        require(!detail.raycastTarget, "The sliding actor card intercepted the board pointer.");
                    if (row.anchoredPosition.x < 0)
                        require(!input.interactable, "Sliding commands accepted a premature action.");
                    yield return null;
                }
                // Finish the command layout and the EventSystem pass for the newly
                // stationary card before sending a single hover or command.
                yield return null;
                require(card.gameObject.activeInHierarchy && card.anchoredPosition.x == 0 && detail.raycastTarget,
                    "The actor card must accept inspection only once it has reached its resting position.");
                if (board.Capture().ActivePiece?.Participant.IsManual == true)
                    require(view.ReadyForChessInput && row.gameObject.activeInHierarchy && row.anchoredPosition.x == 0 &&
                        input.interactable && input.blocksRaycasts, "The command row must land with the manual turn.");
                var surface = (RectTransform)card.parent.Find("Player Career Chess Viewport");
                foreach (var piece in board.Capture().Pieces.Where(p => p.IsAlive))
                {
                    var point = Rect.NormalizedToPoint(surface.rect, view.CellViewport(piece.Location));
                    var local = detail.rectTransform.InverseTransformPoint(surface.TransformPoint(point));
                    require(!detail.rectTransform.rect.Contains(local),
                        $"The actor detail button covers the portrait at {piece.Location}.");
                }
            }
            Show(board);
            var openingBanner = GameObject.Find("Player Career Chess Viewport").transform.parent
                .Find("Original Chess Advantage").GetComponent<CanvasGroup>();
            require(!openingBanner.gameObject.activeSelf, "An ambush is not a formation-based teamfight.");
            foreach (var step in AwaitActorCard()) yield return step;
            Canvas.ForceUpdateCanvases();
            var health = GetComponentsInChildren<Text>()
                .Where(t => t.name.StartsWith("Career Chess Health Value", StringComparison.Ordinal)).ToArray();
            require(health.Length == 5 && health.All(t => t.cachedTextGenerator.vertexCount > 0 &&
                t.cachedTextGenerator.lineCount == 1), "Five visible health counters in the first encounter.");
            CheckOverheadAttacks(board.Capture());
            var effects = GameObject.Find("Original Chess Effects");
            var sound = effects.GetComponent<AudioSource>();
            bool Has(string name) => effects.GetComponentsInChildren<ParticleSystem>()
                .Any(s => s.name.StartsWith(name, StringComparison.Ordinal) && s.IsAlive(true));
            bool Silent() => !sound.isPlaying && effects.GetComponentsInChildren<ParticleSystem>().Length == 0;
            var active = board.Capture().ActivePiece;
            var hero = GameObject.Find($"Career Chess Hero {active.Side} {active.Participant.Position}").transform;
            Vector3 origin = hero.position;
            var portraits = GameObject.Find("Original Chess Hero Portraits").transform;
            var markers = portraits.GetComponentsInChildren<SpriteRenderer>()
                .Where(item => item.name == "Original Chess Side Pin").ToArray();
            var pointerMesh = portraits.GetComponentsInChildren<MeshFilter>()
                .Single(item => item.name == "Original Chess Turn Pointer");
            require(markers.Length == board.Capture().Pieces.Count && markers.All(pin =>
                    pin.sprite.name == (pin.transform.parent.name.StartsWith("Career Chess Hero 0 ") ? "bg_heroblue" : "bg_herored")) &&
                pointerMesh.transform.parent == hero && pointerMesh.sharedMesh.vertexCount > 0,
                "Missing team colors or the turn pointer does not follow the active unit.");
            require(Silent(), "A new board played an action.");
            void CheckCard(string name, LegacyCareerChessPiece piece)
            {
                var panel = GameObject.Find(name).transform;
                Text Read(string node) => panel.Find(node).GetComponent<Text>();
                bool Order(string meter)
                {
                    var current = Read(meter + "/" + meter + "Current").rectTransform;
                    var slash = Read(meter + "/Text").rectTransform;
                    var limit = Read(meter + "/" + meter + "Limit").rectTransform;
                    return current.position.x < slash.position.x && slash.position.x < limit.position.x;
                }
                require(Order("spirit") && Order("stress") &&
                    panel.Find("Champion/HeroIcon/Bg").GetComponent<Image>().color != Color.white &&
                    panel.Find("Head").GetComponent<Image>().sprite != null &&
                    panel.Find("Champion/HeroIcon/Icon").GetComponent<Image>().sprite != null &&
                    Read("Champion/LevelBg/Level").text == piece.HeroLevel.ToString() &&
                    Read("Champion/HPText").text == $"{Mathf.CeilToInt(piece.Health)}/{Mathf.CeilToInt(piece.MaximumHealth)}" &&
                    Read("spirit/spiritCurrent").text == $"{piece.Spirit:0}" &&
                    Read("stress/stressCurrent").text == $"{piece.Stress:0}" &&
                    Enumerable.Range(1, 6).All(i => Read($"Champion/Ability/spirit ({i})/value")
                        .cachedTextGenerator.vertexCount > 0), name + " has missing values.");
            }
            press("Open Chess Tutorial");
            for (int page = 1; page <= 3; page++)
            {
                yield return null;
                var overlay = GameObject.Find("Original Chess Tutorial").transform;
                var slide = overlay.Find("UICareerTutorialBattle/Panel" + page);
                foreach (var item in WaitForScreen(snapshot("ChessGuide" + page))) yield return item;
                require(slide.gameObject.activeInHierarchy &&
                    slide.GetComponentsInChildren<Text>().All(label => label.cachedTextGenerator.vertexCount > 0) &&
                    slide.GetComponentsInChildren<Image>().Count(image => image.sprite != null) == (page == 2 ? 2 : 1) &&
                    board.Capture().ActivePiece.Location == active.Location && !board.CanUndoMove,
                    "Missing illustrated guide or action committed during lesson " + page);
                press("Confirm Chess Tutorial");
            }
            yield return null;
            require(GameObject.Find("Original Chess Tutorial") == null, "The guide must return to the live match.");
            var inspectedRival = board.Capture().Pieces.First(piece => piece.Side != active.Side);
            var field = GetComponentInChildren<LegacyCareerChessViewDriver>();
            var viewportRect = (RectTransform)field.transform;
            var cursor = new PointerEventData(EventSystem.current);
            void AimAt(Vector2 point)
            {
                Canvas.ForceUpdateCanvases();
                cursor.position = RectTransformUtility.WorldToScreenPoint(viewportRect.GetComponentInParent<Canvas>().worldCamera,
                    viewportRect.TransformPoint(Rect.NormalizedToPoint(viewportRect.rect, point)));
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(cursor, hits);
                require(hits.Count > 0 && ExecuteEvents.GetEventHandler<IPointerMoveHandler>(hits[0].gameObject) ==
                    field.gameObject, $"Chess hover blocked at {cursor.position} by {hits.FirstOrDefault().gameObject}.");
                cursor.pointerCurrentRaycast = hits[0];
                field.OnPointerMove(cursor);
            }
            void Aim(Vector2Int cell) => AimAt(view.CellViewport(cell));
            PointerEventData CommandPointer(GameObject control)
            {
                Canvas.ForceUpdateCanvases();
                var rect = (RectTransform)control.transform;
                var input = new PointerEventData(EventSystem.current)
                {
                    position = RectTransformUtility.WorldToScreenPoint(rect.GetComponentInParent<Canvas>().worldCamera,
                        rect.TransformPoint(rect.rect.center))
                };
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(input, hits);
                require(hits.Count > 0 && ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject) ==
                    control, $"{control.name} must keep the pointer off the board. Hit {hits.FirstOrDefault().gameObject}.");
                input.pointerPressRaycast = input.pointerCurrentRaycast = hits[0];
                return input;
            }
            Transform Tip(int index) => GameObject.Find("Career Chess Health " + index).transform.Find("Tip");
            IEnumerable WaitForTargetAnimation()
            {
                // TargetArrows and TargetTip both tween for 0.1 s in the driver's Update.
                // Work after a screenshot can advance real time before the next Update.
                // Count the same frame deltas, with the same 0.15 s budget for both cues.
                float elapsed = 0;
                while (elapsed < .15f)
                {
                    yield return null;
                    elapsed += Time.unscaledDeltaTime;
                }
            }
            void RequireTip(int index, bool againstEnemy)
            {
                Canvas.ForceUpdateCanvases();
                var tip = Tip(index);
                var op = tip.Find("Button/Op");
                var allyIcon = tip.Find("Button/Self");
                require(tip.gameObject.activeInHierarchy && Mathf.Approximately(tip.localScale.y, 1) &&
                    tip.GetComponent<Image>().sprite.name == "bg_12" && op.gameObject.activeSelf == againstEnemy &&
                    allyIcon.gameObject.activeSelf != againstEnemy && op.GetComponent<Image>().sprite.name == "icon_attack3" &&
                    allyIcon.GetComponent<Image>().sprite.name == "icon_znegyi" &&
                    tip.GetComponentsInChildren<Graphic>(true).All(graphic => !graphic.raycastTarget),
                    $"Use the original target cue without blocking the board. Piece {index}, active " +
                    $"{tip.gameObject.activeInHierarchy}, scale {tip.localScale.y}, enemy {op.gameObject.activeSelf}.");
            }
            Aim(inspectedRival.Location);
            yield return new WaitForSecondsRealtime(.55f);
            foreach (var item in WaitForScreen(snapshot("ChessCards"))) yield return item;
            CheckCard("Original Chess Actor", active);
            CheckCard("Original Chess Target", inspectedRival);
            field.OnPointerExit(cursor);
            yield return null;
            require(GameObject.Find("Original Chess Target") != null && board.Capture().ActivePiece.Location == active.Location,
                "Inspecting a unit must keep the floating card without committing an action.");
            foreach (var command in new[] { "Wait", "Undo" })
            {
                var control = GameObject.Find("Player Career Chess " + command);
                var icon = control.transform.Find("icon").GetComponent<Image>();
                require(icon.isActiveAndEnabled && icon.sprite != null, command + " icon.");
                var hover = new PointerEventData(EventSystem.current);
                ExecuteEvents.Execute(control, hover, ExecuteEvents.pointerEnterHandler);
                yield return null;
                foreach (var item in WaitForScreen(snapshot("ChessHint" + command))) yield return item;
                string key = command == "Wait" ? LegacyTitleGameSettings.Localize("待机", "Wait") :
                    LegacyTitleGameSettings.Localize("撤销", "undo");
                var hint = GameObject.Find("Original Chess Skill").transform.Find("ContentDesc/Desc").GetComponent<Text>();
                require(hint.text.Contains(key) && hint.cachedTextGenerator.vertexCount > 0,
                    command + " should explain the original icon without playing an action.");
                ExecuteEvents.Execute(control, hover, ExecuteEvents.pointerExitHandler);
            }
            foreach (var command in new[] { "Attack", "Talent" })
            {
                var control = GameObject.Find("Player Career Chess " + command);
                ExecuteEvents.Execute(control, cursor, ExecuteEvents.pointerEnterHandler);
                yield return null;
                foreach (var item in WaitForScreen(snapshot("ChessHint" + command))) yield return item;
                var window = GameObject.Find("Original Chess Skill").transform;
                var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(viewportRect, window);
                require(bounds.max.x < viewportRect.rect.center.x && bounds.min.x >= viewportRect.rect.xMin &&
                    bounds.max.y <= viewportRect.rect.yMax, "Keep the command hint on screen and off the centre of the board.");
                require(window.Find("ContentName/Name").GetComponent<Text>().cachedTextGenerator.vertexCount > 0 &&
                    window.Find("ContentDesc/Desc").GetComponent<Text>().cachedTextGenerator.vertexCount > 0,
                    command + " needs a visible name and description.");
                if (command == "Attack")
                {
                    var main = window.Find("ContentDesc/Desc").GetComponent<Text>();
                    require(main.text.Contains($"× {4.8f:0.#} = 230") &&
                        main.cachedTextGenerator.characterCountVisible >= main.text.TrimEnd().Length - 1 &&
                        board.LastAttack == null, "Common attack must show floor((0 + 48) * 4.8) without attacking.");
                }
                if (command == "Talent")
                {
                    var body = window.Find("ContentEffectDesc/Desc").GetComponent<Text>();
                    var title = window.Find("ContentEffectName/Name").GetComponent<Text>();
                    var main = window.Find("ContentDesc/Desc").GetComponent<Text>();
                    require(body.isActiveAndEnabled && title.isActiveAndEnabled &&
                        title.cachedTextGenerator.vertexCount > 0 && body.cachedTextGenerator.vertexCount > 0 &&
                        Mathf.Abs(window.InverseTransformPoint(title.transform.position).z) < .01f &&
                        Mathf.Abs(window.InverseTransformPoint(body.transform.position).z) < .01f &&
                        main.rectTransform.position.y > title.rectTransform.position.y &&
                        title.rectTransform.position.y > body.rectTransform.position.y &&
                        ((RectTransform)window).rect.height < 370f,
                        "Talent preview has lost its effect or retained a blank content section.");
                }
                press("Player Career Chess " + command);
                require(!window.gameObject.activeInHierarchy && board.LastAttack == null && board.LastTalent == null,
                    "Selecting a command must dismiss the hover hint before aiming or moving the pointer.");
                ExecuteEvents.Execute(control, cursor, ExecuteEvents.pointerExitHandler);
            }
            yield return new WaitForSecondsRealtime(3.6f);
            require(GameObject.Find("Original Chess Target") == null && GameObject.Find("Original Chess Skill") == null &&
                GameObject.Find("Original Chess Actor") != null && Silent(), "Target or skill card failed to close.");
            Rect HealthArea(Text number)
            {
                var bar = number.transform.parent;
                var border = RectTransformUtility.CalculateRelativeRectTransformBounds(viewportRect, bar.Find("HP/kuang"));
                var label = RectTransformUtility.CalculateRelativeRectTransformBounds(viewportRect, number.transform);
                var icon = RectTransformUtility.CalculateRelativeRectTransformBounds(viewportRect, bar.Find("skill/value"));
                var area = Rect.MinMaxRect(Mathf.Min(icon.min.x, border.min.x), Mathf.Min(icon.min.y, border.min.y),
                    border.max.x, Mathf.Max(label.max.y, icon.max.y));
                require(number.isActiveAndEnabled && number.cachedTextGenerator.vertexCount > 0 &&
                    label.center.y > border.max.y && area.width > 0, "Hidden health or invalid frame: " + number.name);
                return area;
            }
            void CheckFloatingPaths(params Text[] captions)
            {
                Canvas.ForceUpdateCanvases();
                var bars = GetComponentsInChildren<Text>().Where(t =>
                    t.name.StartsWith("Career Chess Health Value", StringComparison.Ordinal)).Select(HealthArea).ToArray();
                var shown = new List<Rect>();
                foreach (var caption in captions)
                {
                    var box = caption.rectTransform;
                    Vector2 center = viewportRect.InverseTransformPoint(box.TransformPoint(box.rect.center));
                    float half = Mathf.Min(box.rect.width, caption.preferredWidth) * .5f;
                    var area = new Rect(center.x - half, center.y + box.rect.yMin, half * 2, box.rect.height);
                    var marker = box.Find("Attack Advantage");
                    if (marker.gameObject.activeSelf)
                        area.xMin = RectTransformUtility.CalculateRelativeRectTransformBounds(viewportRect, marker).min.x;
                    require(!bars.Any(other => area.Overlaps(other)) && !shown.Any(other => area.Overlaps(other)),
                        $"Floating result {caption.text} at {area} overlaps health or another caption.");
                    shown.Add(area);
                }
            }
            void CheckHealthSpacing()
            {
                Canvas.ForceUpdateCanvases();
                var areas = new Rect[health.Length];
                for (int i = 0; i < health.Length; i++)
                {
                    var number = health[i];
                    areas[i] = HealthArea(number);
                    for (int j = 0; j < i; j++)
                        require(!areas[i].Overlaps(areas[j]),
                            $"Overlapping chess health frames: {number.name} {areas[i]} and {health[j].name} {areas[j]}.");
                }
            }
            CheckChessLandscape(require);
            var viewFrame = Resources.Load<GameObject>("PlayerCareer/Chess/change_view").GetComponent<Image>().sprite;
            Button CheckViewFrame(string name)
            {
                var control = button("Player Career Chess " + name);
                require(control != null && control.image.sprite == viewFrame &&
                    control.image.type == Image.Type.Sliced && !control.transform.Find("icon").gameObject.activeSelf,
                    $"Use the original view frame without the rotate glyph for {name}.");
                return control;
            }
            var reset = CheckViewFrame("Reset View").gameObject;
            var resetPointer = CommandPointer(reset);
            ExecuteEvents.Execute(reset, resetPointer, ExecuteEvents.pointerEnterHandler);
            yield return null;
            var cameraPopup = GameObject.Find("Original Chess Skill");
            var cameraText = cameraPopup.GetComponentsInChildren<Text>();
            require(GameObject.Find("Player Career Chess Camera Hint Background") == null &&
                cameraText.Any(t => t.text.Contains(LegacyTitleGameSettings.Localize("滚轮", "Scroll"))) &&
                cameraText.Any(t => t.text.Contains("90°")) &&
                cameraText.All(t => t.cachedTextGenerator.characterCountVisible >= t.text.Replace("\n", "").Length),
                "Both mouse controls and preset views belong in the hover detail without permanent board text.");
            foreach (var item in WaitForScreen(snapshot("ChessCameraHelp"))) yield return item;
            ExecuteEvents.Execute(reset, resetPointer, ExecuteEvents.pointerExitHandler);
            require(!cameraPopup.activeSelf, "The camera hint must close on exit.");
            press("Player Career Chess Reset View");
            yield return null;
            CheckChessLandscape(require);
            CheckHealthSpacing();
            foreach (var item in WaitForScreen(snapshot("ChessOverview"))) yield return item;
            var beforeTurn = view.CellViewport(inspectedRival.Location);
            var cameraPose = GameObject.Find("Original Career Chess Camera").transform;
            var startingAngle = cameraPose.rotation;
            var orbit = CommandPointer(field.gameObject);
            orbit.button = PointerEventData.InputButton.Right;
            orbit.delta = Vector2.right * (Screen.width / 12f);
            for (int step = 1; step <= 4; step++)
            {
                if (step == 2)
                {
                    var beforeDrag = cameraPose.rotation;
                    orbit.eligibleForClick = true;
                    field.OnBeginDrag(orbit);
                    field.OnDrag(orbit);
                    field.OnEndDrag(orbit);
                    require(!orbit.eligibleForClick && Mathf.Abs(Quaternion.Angle(beforeDrag, cameraPose.rotation) - 30) < .1f,
                        "A right drag must orbit freely between the first and second preset views.");
                }
                press("Player Career Chess Rotate");
                yield return null;
                require(Quaternion.Angle(cameraPose.rotation, Quaternion.AngleAxis(-90 * step, Vector3.up) * startingAngle) < .1f,
                    "Change View must return to the next fixed bearing after a free drag.");
                CheckChessLandscape(require);
                CheckHealthSpacing();
                if (step == 1)
                    foreach (var item in WaitForScreen(snapshot("ChessQuarterTurn"))) yield return item;
                float delta = Vector2.Distance(beforeTurn, view.CellViewport(inspectedRival.Location));
                require(step == 4 ? delta < .001f : delta > .01f, "Quarter turn did not reproject the board.");
            }
            orbit.scrollDelta = Vector2.up * 100;
            field.OnScroll(orbit);
            var closeUp = cameraPose.position;
            var focusPoint = closeUp + cameraPose.forward * 15f;
            orbit.scrollDelta = Vector2.down * 100;
            field.OnScroll(orbit);
            require(Vector3.Distance(cameraPose.position, closeUp) > 1f, "The wheel must zoom away from the acting unit.");
            press("Player Career Chess Rotate");
            yield return null;
            require(Vector3.Distance(cameraPose.position + cameraPose.forward * 15f, focusPoint) < .01f &&
                Vector2.Distance(view.CellViewport(active.Location), Vector2.one * .5f) < .1f &&
                Quaternion.Angle(cameraPose.rotation, Quaternion.AngleAxis(-90, Vector3.up) * startingAngle) < .1f,
                "Change View must restore the original near limit and follow the actor after manual zoom.");
            press("Player Career Chess Reset View");
            yield return null;
            CheckChessSelection(button("Player Career Chess Talent").transform, require);
            require(Vector2.Distance(beforeTurn, view.CellViewport(inspectedRival.Location)) < .001f &&
                GameObject.Find("Distant Chess Terrain") != null && board.Capture().ActivePiece.Location == active.Location &&
                !board.CanUndoMove && board.LastAttack == null && board.LastTalent == null,
                "The camera lost its terrain or committed an action.");
            var destination = board.GetLegalMoves().OrderByDescending(cell => board.GetMovePath(cell).Count).First();
            Command("Move");
            yield return null;
            CheckChessSelection(button("Player Career Chess Move").transform, require);
            var previewPath = board.GetMovePath(destination);
            Aim(destination);
            yield return null;
            var arrows = GameObject.Find("Career Chess Battlefield").GetComponentsInChildren<SpriteRenderer>()
                .Where(item => item.name == "Original Chess Walk Path").ToArray();
            require(arrows.Length == previewPath.Count && arrows.First().sprite.name == "path_0" &&
                arrows.Last().sprite.name == "path_3" && arrows.All(item => item.sprite.name.StartsWith("path_")) &&
                board.Capture().ActivePiece.Location == active.Location && !board.CanUndoMove,
                $"Wrong hover path before moving: {arrows.Length} for {previewPath.Count}.");
            foreach (var cell in board.GetLegalMoves().Concat(board.GetMoveWarnings()))
            {
                var tile = GameObject.Find($"Career Chess Target {cell.x} {cell.y}").GetComponent<SpriteRenderer>();
                bool legal = board.GetMovePath(cell).Count > 0;
                require(tile.sprite.name == "bg_white_yuanjiao" && tile.color.a > .3f &&
                    (legal ? tile.color.b > tile.color.r : tile.color.r > tile.color.b) &&
                    tile.GetComponentsInChildren<SpriteRenderer>().Any(s => s.sprite.name ==
                        (cell == destination ? "kuang_13" : "kuang_12")), "Wrong movement mark at " + cell);
            }
            foreach (var item in WaitForScreen(snapshot("ChessMovePath"))) yield return item;
            Tap(destination);
            require(board.LastMovePath.SequenceEqual(previewPath) && arrows.All(item => !item.isVisible ||
                !item.gameObject.activeInHierarchy), "The preview differs from the move or arrows survived it.");
            require(board.CanUndoMove && board.LastMovePath[0] == active.Location &&
                board.LastMovePath.Last() == destination, "Wrong walk path.");
            yield return null;
            require(hero.position != origin, "The walking portrait never left the starting cell.");
            bool audioPlayed = sound.isPlaying;
            foreach (var item in WaitForScreen(snapshot("ChessWalk"))) yield return item;
            yield return new WaitForSecondsRealtime(.28f);
            Tap(destination, true);
            yield return null;
            require(button("Show Career Combatant Base") != null, "Right click did not open the combat sheet.");
            foreach (var item in WaitForScreen(snapshot("ChessStats"))) yield return item;
            press("Show Career Combatant Base");
            yield return null;
            foreach (var item in WaitForScreen(snapshot("ChessBase"))) yield return item;
            press("Switch Career Combatant Team");
            yield return null;
            foreach (var item in WaitForScreen(snapshot("ChessSwitch"))) yield return item;
            press("Back from Career Hero Catalog");
            yield return null;
            require(board.CanUndoMove && board.Capture().ActivePiece.Location == destination,
                "Combatant details consumed a pending action.");
            Command("Undo");
            yield return null;
            require(board.Capture().ActivePiece.Location == active.Location && hero.position == origin,
                "Undo left the portrait in motion.");
            int caster = board.Capture().ActiveIndex;
            press("Player Career Chess Talent");
            yield return null;
            CheckChessSelection(button("Player Career Chess Talent").transform, require);
            CheckCircle("Original Chess Cast Range", active.Location, 1f);
            press("Player Career Chess Current Hero");
            yield return null;
            require(button("Show Career Combatant Base") != null, "Current hero did not open the original battle panel.");
            foreach (var item in WaitForScreen(snapshot("ChessHero"))) yield return item;
            press("Back from Career Hero Catalog");
            yield return null;
            press("Player Career Chess Roster");
            yield return null;
            require(GetComponentsInChildren<Text>().Single(t => t.name == "Career Combatant Identity").text.Contains("Player 1"),
                "The overview trigger must select the first allied hero.");
            foreach (var item in WaitForScreen(snapshot("ChessFirstAlly"))) yield return item;
            press("Back from Career Hero Catalog");
            yield return null;
            CheckViewFrame("Overview");
            press("Player Career Chess Overview");
            yield return null;
            require(button("Player Career Chess Full Profile") != null, "Expanded summary unavailable.");
            press("Resume Player Career Chess");
            yield return null;
            Tap(board.GetLegalTalentTargets().Single());
            require(board.LastTalent?.TalentId == 30001 && Has("MagicChargeBlue"), "Talent charge was missing.");
            yield return null;
            audioPlayed |= sound.isPlaying;
            yield return new WaitForSecondsRealtime(.47f);
            bool Floating() => GetComponentsInChildren<Text>().Any(t => t.name == "Career Chess Floating Result" &&
                t.GetComponent<CanvasGroup>().alpha > .1f && !string.IsNullOrEmpty(t.text));
            require(Floating(), "Missing the cast caption.");
            void CheckMarkers(int index, string expected = null)
            {
                Canvas.ForceUpdateCanvases();
                var bar = GameObject.Find($"Career Chess Health {index}").transform;
                var strip = bar.Find("buffers");
                var current = board.InspectEffects(index).Where(effect => effect.Source is
                    LegacyCareerChessBoard.EffectSource.Temporary or LegacyCareerChessBoard.EffectSource.HeroLink).Take(4).ToArray();
                require((strip != null && strip.gameObject.activeInHierarchy) == (current.Length != 0),
                    "Show only current combat effects above the unit.");
                if (current.Length == 0)
                    return;
                var cells = strip.Cast<Transform>().Where(item => item.gameObject.activeInHierarchy).ToArray();
                require(cells.Length == current.Length && strip.childCount == 4 &&
                    cells.All(cell => cell.Find("Icon").GetComponent<Image>().sprite != null) &&
                    strip.GetComponentsInChildren<Graphic>(true).All(graphic => !graphic.raycastTarget),
                    "Restore the four non-blocking status slots.");
                if (expected != null)
                    require(cells.Any(cell => cell.Find("Icon").GetComponent<Image>().sprite.name == expected),
                        "Missing battle status " + expected);
                var healthValue = bar.Find($"Career Chess Health Value {index}");
                var a = RectTransformUtility.CalculateRelativeRectTransformBounds(bar, healthValue);
                var b = RectTransformUtility.CalculateRelativeRectTransformBounds(bar, strip);
                require(a.min.y >= b.max.y, "Health text overlaps battle icons.");
                var skill = RectTransformUtility.CalculateRelativeRectTransformBounds(bar, bar.Find("skill/value"));
                require(skill.max.x <= b.min.x, "The attack icon overlaps the status strip.");
            }
            require(view.ChargingTalent, "The cast must not land halfway through the charge.");
            foreach (var item in WaitForScreen(snapshot("ChessTalent"))) yield return item;
            while (view.ChargingTalent) yield return null;
            CheckMarkers(caster, "buff_wk");
            CheckHealthSpacing();
            foreach (var item in WaitForScreen(snapshot("ChessTalentImpact"))) yield return item;
            view.Hide();
            Show(board);
            require(Silent() && !Floating(), "Resuming replayed the last talent.");
            CheckMarkers(caster, "buff_wk");

            board = new LegacyCareerChessBoard(new Random(1729), Gank(true, ability: 30002));
            Show(board);
            foreach (var step in AwaitActorCard()) yield return step;
            caster = board.Capture().ActiveIndex;
            CheckMarkers(caster);
            var shieldButton = GameObject.Find("Player Career Chess Talent");
            ExecuteEvents.Execute(shieldButton, cursor, ExecuteEvents.pointerEnterHandler);
            yield return null;
            var shieldHint = GameObject.Find("Original Chess Skill").transform.Find("ContentEffectDesc/Desc").GetComponent<Text>();
            // Hero 14 at level 1 has Tank 7 and 55 combined attack. Only two points can actually be absorbed.
            require(shieldHint.text.StartsWith(LegacyTitleGameSettings.Localize("施法者", "Caster")) &&
                shieldHint.text.Contains(LegacyTitleGameSettings.Localize("实战最多吸收 2 点伤害", "Absorbs up to 2 damage in battle")) &&
                shieldHint.text.EndsWith(" = 485") && shieldHint.cachedTextGenerator.vertexCount > 0 &&
                board.LastTalent == null, "Show the spell formula separately from the caster's actual shield.");
            foreach (var item in WaitForScreen(snapshot("ChessShieldHint"))) yield return item;
            ExecuteEvents.Execute(shieldButton, cursor, ExecuteEvents.pointerExitHandler);
            press("Player Career Chess Talent");
            yield return null;
            var beforeShield = board.Capture().ActivePiece;
            var self = beforeShield.Location;
            CheckCircle("Original Chess Cast Range", self, 1f);
            // Formation rolls may leave all four adjacent cells empty. Check both
            // a cell on the ring and an actual teammate in this player's formation.
            var shieldAlly = board.Capture().Pieces.Where(piece => piece.IsAlive && piece.Side == beforeShield.Side &&
                piece.Location != self).OrderBy(piece => (piece.Location - self).sqrMagnitude).First();
            var neighbor = self + (self.x > 0 ? Vector2Int.left : Vector2Int.right);
            Aim(neighbor);
            Tap(neighbor);
            require(board.LastTalent == null && board.Capture().ActivePiece.Spirit == beforeShield.Spirit &&
                GameObject.Find("Original Chess Cast Range") != null, "Clicking the edge cannot cast a self shield.");
            Aim(shieldAlly.Location);
            Tap(shieldAlly.Location);
            require(board.GetLegalTalentTargets().SequenceEqual(new[] { self }) &&
                GameObject.Find("Original Chess Effect Area") == null &&
                GameObject.Find("Player Career Chess Target Hint").GetComponent<Text>().text.Contains(
                    LegacyTitleGameSettings.Localize("点击自己的英雄", "Click your hero")),
                "A teammate cannot receive a self shield.");
            foreach (var item in WaitForScreen(snapshot("ChessShieldRange"))) yield return item;
            press("Player Career Chess Move");
            require(GameObject.Find("Original Chess Cast Range") == null && board.LastTalent == null &&
                board.Capture().ActivePiece.Spirit == beforeShield.Spirit, "Canceling shield aim must be free.");
            press("Player Career Chess Talent");
            Aim(self);
            CheckCircle("Original Chess Cast Range", self, 1f);
            require(Tip(caster).gameObject.activeInHierarchy, "The shield must aim at its caster immediately.");
            foreach (var step in WaitForTargetAnimation()) yield return step;
            RequireTip(caster, false);
            foreach (var item in WaitForScreen(snapshot("ChessShieldAim"))) yield return item;
            Tap(self);
            yield return null;
            bool Shielded() => board.InspectEffects(caster).Any(impact =>
                impact.Kind == LegacyCareerChessBoard.TalentBuffKind.MagicShield && impact.Value == 2);
            require(Shielded() && view.ChargingTalent && !Tip(caster).gameObject.activeSelf,
                "Commit the shield immediately, clear aiming and play the charge.");
            foreach (var item in WaitForScreen(snapshot("ChessShieldCharge"))) yield return item;
            while (view.ChargingTalent) yield return null;
            CheckMarkers(caster, "buff_hp");
            foreach (var item in WaitForScreen(snapshot("ChessShield"))) yield return item;
            view.Hide();
            for (int tick = 0; tick < 1000 && !board.IsComplete && Shielded(); tick++)
            {
                if (board.Capture().ActivePiece != null)
                    board.EndTurn();
                else
                    board.Advance(.25f);
            }
            require(!Shielded() && !board.IsComplete, "Expire the temporary shield by advancing turns.");
            Show(board);
            yield return null;
            CheckMarkers(caster);
            foreach (var item in WaitForScreen(snapshot("ChessExpired"))) yield return item;

            // Two casts of 50007 can absorb a low-level Protect attack. Use
            // real growth and gold bonuses. Seven kills offset four mastery stars
            // in the formation roll so this uses the same opening as LockMove.
            view.Hide();
            var guardStats = LegacyCareerChessCombatStats.LoadOriginal(17, 18, 402, 6, 4, 12, entryGold: 8000);
            var strikeStats = LegacyCareerChessCombatStats.LoadOriginal(22, 1, 401, 6, 4, 1);
            var guard = new LegacyCareerChessParticipant(1, 17, 1, new[] { 0, 0, 0, 104, 6, 0 }, 5, 0,
                5, 6, 31.2f, guardStats.MoveRange, guardStats.MaximumHealth, true, guardStats, 50007);
            var striker = new LegacyCareerChessParticipant(2, 22, 3, new[] { 0, 0, 9, 100, 0, 1 }, 1, 7,
                5, 6, 31.2f, strikeStats.MoveRange, strikeStats.MaximumHealth, true, strikeStats);
            board = new LegacyCareerChessBoard(new Random(1729), new LegacyCareerChessEventInput(
                LegacyCareerChessEventKind.Teamfight, 0, 0, new[] { guard }, new[] { striker }));
            for (int tick = 0; tick < 1000; tick++)
            {
                var turn = board.Capture();
                if (turn.ActivePiece == null)
                    board.Advance(.1f);
                else if (turn.ActiveIndex == 0 && turn.ActivePiece.Spirit >= 50)
                {
                    if (turn.ActivePiece.Spirit == 100)
                        require(board.TryMove(board.GetLegalMoves().First(cell =>
                            (turn.Pieces[1].Location - cell).sqrMagnitude == 2)), "Approach before shielding.");
                    require(board.TryUseTalent(board.Capture().Pieces[0].Location), "Cast 50007 on the defender.");
                }
                else if (turn.ActiveIndex == 1 && turn.Pieces[0].Spirit == 0)
                    break;
                else
                    board.EndTurn();
            }
            float ShieldLeft() => board.InspectEffects(0)
                .Where(effect => effect.Kind == LegacyCareerChessBoard.TalentBuffKind.Shield).Sum(effect => effect.Value);
            var guarded = board.Capture().Pieces[0];
            require(ShieldLeft() == 20 && board.GetLegalAttackTargets().Contains(guarded.Location),
                "Both shields must be present before the physical attack.");
            Show(board);
            foreach (var step in AwaitActorCard()) yield return step;
            CheckMarkers(0, "buff_hp");
            Command("Attack");
            yield return null;
            Tap(guarded.Location);
            var blocked = board.LastAttack;
            require(blocked is { Hit: true, IsMagic: false, Damage: 0, ShieldAbsorbed: > 10 and < 20 } &&
                board.Capture().Pieces[0].Health == guarded.Health && Mathf.Approximately(ShieldLeft(), 20 - blocked.ShieldAbsorbed),
                "Break the first shield and spend part of the second without losing HP.");
            string absorbed = LegacyTitleGameSettings.Localize($"护盾吸收 {blocked.ShieldAbsorbed:0.##}", $"Blocked {blocked.ShieldAbsorbed:0.##}");
            Text ReadHit(string value) => GetComponentsInChildren<Text>().FirstOrDefault(label =>
                label.name == "Career Chess Floating Result" && label.text == value && label.GetComponent<CanvasGroup>().alpha > .25f);
            float blockDeadline = Time.realtimeSinceStartup + 3;
            while (ReadHit("0") == null && Time.realtimeSinceStartup < blockDeadline) yield return null;
            var zero = ReadHit("0");
            var absorbedText = ReadHit(absorbed);
            require(zero != null && absorbedText != null && zero.color == new Color32(238, 211, 26, 255),
                "A blocked hit must show both the shield cost and the original yellow zero.");
            CheckFloatingPaths(absorbedText, zero);
            CheckMarkers(0, "buff_hp");
            foreach (var item in WaitForScreen(snapshot("ChessShieldBlock"))) yield return item;

            board = new LegacyCareerChessBoard(new Random(1729), Gank(true, ability: 0));
            Show(board);
            foreach (var step in AwaitActorCard()) yield return step;
            CheckCard("Original Chess Actor", board.Capture().ActivePiece);
            var empty = GameObject.Find("Player Career Chess Talent").GetComponent<Button>();
            var none = empty.transform.Find("Text_None").GetComponent<Text>();
            foreach (var item in WaitForScreen(snapshot("ChessNoTalent"))) yield return item;
            require(!empty.interactable && none.isActiveAndEnabled && none.cachedTextGenerator.vertexCount > 0 &&
                none.text == LegacyTitleGameSettings.Localize("无", "None") &&
                !empty.transform.Find("Text_NAME").gameObject.activeSelf &&
                !empty.transform.Find("Text_SP").gameObject.activeSelf &&
                !empty.transform.Find("icon").gameObject.activeSelf && empty.transform.Find("icon").GetComponent<Image>().sprite == null,
                "A combatant without a talent must keep an empty disabled slot without the previous icon or cost.");
            ExecuteEvents.Execute(empty.gameObject, cursor, ExecuteEvents.pointerEnterHandler);
            foreach (var item in WaitForScreen(snapshot("ChessEmptyHint"))) yield return item;
            var blankHint = GameObject.Find("Original Chess Skill").transform;
            require(blankHint.Find("ContentDesc/Desc").GetComponent<Text>().text ==
                    LegacyTitleGameSettings.Localize("未装备天赋", "No talent equipped") &&
                !blankHint.Find("ContentEffectDesc").gameObject.activeSelf && board.LastAttack == null,
                "The empty slot must not offer a cast or repeat the previous effect.");
            ExecuteEvents.Execute(empty.gameObject, cursor, ExecuteEvents.pointerExitHandler);
            view.Hide();

            void CheckCircle(string name, Vector2Int center, float radius)
            {
                var overlay = GameObject.Find(name)?.GetComponent<SpriteRenderer>();
                require(overlay != null && overlay.enabled && overlay.sharedMaterial.shader.name == "Custom/MapCircle" &&
                    overlay.sharedMaterial.shader.isSupported, "Missing map circle " + name);
                var settings = new MaterialPropertyBlock();
                overlay.GetPropertyBlock(settings);
                Vector3 point = settings.GetVector("_Center");
                Vector3 tile = GameObject.Find($"Career Chess Terrain {center.x} {center.y}").transform.position;
                require(Mathf.Approximately(settings.GetFloat("_Radius"), radius) &&
                    Mathf.Abs(point.x - tile.x) < .001f && Mathf.Abs(point.z - tile.z) < .001f &&
                    Vector3.Distance(point, overlay.transform.position) < .001f,
                    "Wrong radius or center on " + name);
            }
            board = new LegacyCareerChessBoard(new Random(1729), Gank(true, ability: 40001));
            Show(board);
            foreach (var step in AwaitActorCard()) yield return step;
            var beforeAim = board.Capture().ActivePiece;
            var aimCell = board.GetLegalTalentTargets().First();
            press("Player Career Chess Talent");
            Aim(aimCell);
            yield return null;
            CheckCircle("Original Chess Cast Range", beforeAim.Location, 2.5f);
            CheckCircle("Original Chess Effect Area", aimCell, 1.5f);
            yield return new WaitForSecondsRealtime(.6f);
            int aimedIndex = board.Capture().Pieces.ToList().FindIndex(p => p.IsAlive && p.Location == aimCell);
            string arrowName = "Original Chess Target Arrows " + aimedIndex;
            var groundMarkers = GameObject.Find(arrowName);
            var planes = groundMarkers.GetComponentsInChildren<MeshRenderer>();
            var selectedTile = GameObject.Find($"Career Chess Terrain {aimCell.x} {aimCell.y}").transform.position;
            require(planes.Length == 4 && planes.All(m => m.enabled && m.gameObject.layer == 31 &&
                    m.sharedMaterial.shader.isSupported && m.sharedMaterial.mainTexture.name == "bg_sanjiao") &&
                groundMarkers.GetComponentsInChildren<Collider>().Length == 0 &&
                Mathf.Approximately(groundMarkers.transform.localScale.x, .1f) &&
                Mathf.Abs(groundMarkers.transform.position.x - selectedTile.x) < .001f &&
                Mathf.Abs(groundMarkers.transform.position.y - selectedTile.y - .53f) < .001f &&
                Mathf.Abs(groundMarkers.transform.position.z - selectedTile.z) < .001f,
                "The four original selector meshes belong to the direct target only.");
            foreach (var item in WaitForScreen(snapshot("ChessAreaRange"))) yield return item;
            field.OnPointerExit(cursor);
            yield return null;
            CheckCircle("Original Chess Cast Range", beforeAim.Location, 2.5f);
            require(GameObject.Find("Original Chess Effect Area") == null, "Area preview survived pointer exit.");
            foreach (var step in WaitForTargetAnimation()) yield return step;
            require(!groundMarkers.activeSelf && groundMarkers.transform.localScale == Vector3.zero, "Target arrows survived pointer exit.");
            press("Player Career Chess Move");
            require(GameObject.Find("Original Chess Cast Range") == null && board.LastTalent == null &&
                board.LastAttack == null && board.Capture().ActivePiece.Spirit == beforeAim.Spirit,
                "Switching commands must clear both circles without casting.");
            view.Hide();

            // 49001 retains 20 action. Sample both legs of the original reset between updates
            // so a slow screenshot cannot advance the board before the landing is measured.
            board = new LegacyCareerChessBoard(new Random(1742), Gank(true, ability: 49001));
            Show(board);
            foreach (var step in AwaitActorCard()) yield return step;
            int shooter = board.Capture().ActiveIndex;
            var returning = (RectTransform)GaugeHit(shooter).transform.parent;
            var portraitFade = returning.GetComponent<CanvasGroup>();
            float trackWidth = ((RectTransform)returning.parent).rect.width;
            float BadgeX() => returning.anchorMin.x * trackWidth + returning.anchoredPosition.x;
            press("Player Career Chess Talent");
            Tap(board.GetLegalTalentTargets().First());
            require(view.ChargingTalent && portraitFade.alpha == 1, "Do not reset a portrait during the cast.");
            while (view.ChargingTalent) yield return null;
            float retained = board.Capture().Pieces[shooter].ActionValue;
            view.AdvanceGaugeReturn(.25f);
            require(retained == 20 && Mathf.Approximately(portraitFade.alpha, .25f) && BadgeX() > trackWidth * .75f,
                "Fade the acting portrait at the end of the track before moving it.");
            view.AdvanceGaugeReturn(.35f);
            float slideX = BadgeX();
            var retainedLabel = returning.Find("Career Chess Gauge Value").GetComponent<Text>();
            require(Mathf.Approximately(portraitFade.alpha, .5f) && retainedLabel.isActiveAndEnabled &&
                retainedLabel.text == "20%" && Mathf.Approximately(returning.anchorMin.x, (retained + 25) / 125),
                "Land on the actual talent reset instead of zero or the next charge step.");
            view.AdvanceGaugeReturn(.06f);
            require(BadgeX() > slideX && BadgeX() - slideX <= 3.01f &&
                board.Capture().Pieces[shooter].ActionValue == retained, "Slide the badge without advancing the board.");
            foreach (var item in WaitForScreen(snapshot("ChessGaugeReset"))) yield return item;
            view.AdvanceGaugeReturn(.05f);
            require(portraitFade.alpha == 1 && Mathf.Approximately(returning.anchorMin.x,
                Mathf.Clamp01((board.Capture().Pieces[shooter].ActionValue + 25) / 125)), "Restore the live charge after landing.");

            // The first legal area target in this formation has a second victim on the next tile.
            board = new LegacyCareerChessBoard(new Random(1742), Gank(true, ability: 40001));
            Show(board);
            foreach (var step in AwaitActorCard()) yield return step;
            var volley = board.Capture();
            var overlays = Enumerable.Range(0, volley.Pieces.Count).Select(GaugeHit).ToArray();
            var center = board.GetLegalTalentTargets().First();
            var victims = board.PreviewTalentTargets(center);
            press("Player Career Chess Talent");
            Tap(center);
            require(victims.Count == 2 && view.ChargingTalent && overlays.All(o => !o.gameObject.activeSelf),
                "An area preview or charge must not flash a portrait before impact.");
            while (view.ChargingTalent) yield return null;
            var struck = overlays.Where(o => o.gameObject.activeInHierarchy).ToArray();
            require(struck.Length == 2 && overlays.Select((o, i) =>
                    o.gameObject.activeSelf == victims.Contains(volley.Pieces[i].Location)).All(match => match),
                "Both area victims must flash independently, including the first hit.");
            while (struck[0].gameObject.activeSelf && struck[0].color.a < .25f) yield return null;
            require(struck.All(o => o.gameObject.activeInHierarchy && !o.raycastTarget && o.sprite != null &&
                    o.color.r == 1 && o.color.g == 0 && o.color.b == 0 && o.color.a is >= .25f and <= .5f),
                "Use the original translucent red overlay without intercepting the pointer.");
            foreach (var item in WaitForScreen(snapshot("ChessGaugeDamage"))) yield return item;

            // Quiet Song may be aimed at the caster. The distant ally receives it but cannot start it.
            var singer = Player(1, 9, 4, 401, 1, 4, 4, 20, 20, new[] { 0, 4, 0, 100, 0, 6 }, true, 50004);
            var ally = Player(2, 5, 3, 201, 0, 4, 6, 5, 4, new[] { 0, 0, 9, 100, 0, 1 }, true);
            var opponent = Player(3, 4, 1, 301, 1, 6, 4, 5, 6, new[] { 0, 0, 0, 104, 6, 0 }, true);
            board = new LegacyCareerChessBoard(new Random(1742), new LegacyCareerChessEventInput(
                LegacyCareerChessEventKind.Gank, 0, 0, new[] { singer, ally }, new[] { opponent }));
            Show(board);
            require(overlays.All(o => !o.gameObject.activeSelf && o.transform.parent.GetComponent<CanvasGroup>().alpha == 1),
                "A different board inherited an impact flash or a fading turn portrait.");
            foreach (var step in AwaitActorCard()) yield return step;
            var beforeSong = board.Capture();
            self = beforeSong.ActivePiece.Location;
            var distant = beforeSong.Pieces[1];
            require(beforeSong.ActiveIndex == 0 && (self - distant.Location).sqrMagnitude == 16 &&
                board.GetLegalTalentTargets().SequenceEqual(new[] { self }), "Expected a teammate four tiles away.");
            press("Player Career Chess Talent");
            Aim(distant.Location);
            yield return null;
            CheckCircle("Original Chess Cast Range", self, 3.5f);
            Tap(distant.Location);
            require(board.LastTalent == null && !view.ChargingTalent && board.Capture().ActivePiece.Spirit == 50 &&
                GameObject.Find("Original Chess Target Arrows 1") == null, "A far ally cannot anchor Quiet Song.");
            Aim(self);
            foreach (var step in WaitForTargetAnimation()) yield return step;
            RequireTip(0, false);
            var castHint = GameObject.Find("Player Career Chess Target Hint").GetComponent<Text>();
            require(castHint.text.Contains(LegacyTitleGameSettings.Localize("射程 3.5 格", "Range 3.5 tiles")) &&
                castHint.text.Contains(LegacyTitleGameSettings.Localize("目标 2 人", "2 targets")) &&
                board.PreviewTalentTargets(self).SequenceEqual(new[] { self, distant.Location }),
                "Quiet Song must distinguish its manual range from the two recipients.");
            foreach (var item in WaitForScreen(snapshot("ChessGlobalAllies"))) yield return item;
            Tap(self);
            var afterSong = board.Capture();
            require(board.LastTalent?.TalentId == 50004 && afterSong.Pieces[0].Spirit == 20 &&
                Mathf.Approximately(afterSong.Pieces[1].ActionValue, distant.ActionValue + 32) &&
                afterSong.Pieces[2].ActionValue == beforeSong.Pieces[2].ActionValue,
                "Casting on self must apply Quiet Song once to the distant ally only on our side.");
            while (view.ChargingTalent) yield return null;
            require(overlays.All(o => !o.gameObject.activeSelf), "A friendly action bonus is not a damage event.");
            view.Hide();

            void CheckOpening(string chinese, string english, bool inferior)
            {
                Canvas.ForceUpdateCanvases();
                var caption = openingBanner.GetComponentInChildren<Text>(true);
                var color = inferior ? new Color32(255, 28, 97, 255) : new Color32(255, 226, 28, 255);
                require(openingBanner.gameObject.activeInHierarchy && openingBanner.alpha == 1 &&
                    !openingBanner.blocksRaycasts && openingBanner.GetComponentsInChildren<Graphic>().All(g => !g.raycastTarget) &&
                    openingBanner.GetComponent<Image>().sprite.name == "bg_jianbian2" && caption.color == (Color)color &&
                    caption.text == LegacyTitleGameSettings.Localize(chinese, english) && caption.cachedTextGenerator.vertexCount > 0 &&
                    GameObject.Find("Player Career Chess Teams") == null && board.Capture().Turn == 0,
                    "Show the original opening from our side without covering team names or intercepting input: " + english);
            }

            // Three versus one with two extra skill stars gives a 16–20 power gap, including both rolls.
            var sides = Gank(true);
            var lone = new[] { sides.Red[0] };
            board = new LegacyCareerChessBoard(new Random(1729), new LegacyCareerChessEventInput(
                LegacyCareerChessEventKind.Teamfight, 1, 0, sides.Blue, lone));
            Show(board);
            CheckOpening("大优开战", "Major advantage", false);
            view.Hide();
            board = new LegacyCareerChessBoard(new Random(1729), new LegacyCareerChessEventInput(
                LegacyCareerChessEventKind.Teamfight, 0, 0, lone, sides.Blue));
            Show(board);
            CheckOpening("大劣开战", "Major disadvantage", true);
            foreach (var item in WaitForScreen(snapshot("ChessOpeningDisadvantage"))) yield return item;
            view.Hide();
            var automatic = Gank(false);
            Show(new LegacyCareerChessBoard(new Random(1729), new LegacyCareerChessEventInput(
                LegacyCareerChessEventKind.Teamfight, 0, 0, automatic.Blue, automatic.Red, quickPass: true)));
            require(!openingBanner.gameObject.activeSelf, "Quick teamfights must skip the formation banner.");
            view.Hide();

            // Both players are manual, so the assertions are independent of initiative.
            var first = Player(1, 4, 1, 301, 1, 6, 4, 5, 6, new[] { 0, 0, 0, 104, 6, 0 }, true, 29003, 40401011);
            var second = Player(2, 14, 3, 301, 1, 6, 4, 5, 6, new[] { 0, 0, 9, 100, 0, 1 }, true, 29003, 40401011);
            board = new LegacyCareerChessBoard(new Random(1729), new LegacyCareerChessEventInput(
                LegacyCareerChessEventKind.Teamfight, 0, 0, new[] { first }, new[] { second }));
            Show(board);
            CheckOpening("均势开战", "Evenly matched", false);
            foreach (var step in AwaitActorCard()) yield return step;
            var start = board.Capture();
            int enemyIndex = 1 - start.ActiveIndex;
            var enemy = start.Pieces[enemyIndex];
            var learned = LegacyPlayerCareer.ResearchRules.effects.Single(effect => effect.id == 40401011);
            var attackButton = GameObject.Find("Player Career Chess Attack");
            ExecuteEvents.Execute(attackButton, cursor, ExecuteEvents.pointerEnterHandler);
            yield return null;
            var techniqueHint = GameObject.Find("Original Chess Skill").transform;
            var condition = techniqueHint.Find("ContentEffectDesc/Desc").GetComponent<Text>();
            require(techniqueHint.Find("ContentEffectName/Name").GetComponent<Text>().text.Contains(learned.DisplayName) &&
                condition.text == learned.DisplayDescription && condition.cachedTextGenerator.vertexCount > 0 &&
                board.LastAttack == null, "Hovering must explain the learned action effect without triggering it.");
            foreach (var item in WaitForScreen(snapshot("ChessTechniqueHint"))) yield return item;
            ExecuteEvents.Execute(attackButton, cursor, ExecuteEvents.pointerExitHandler);
            press("Player Career Chess Talent");
            Aim(enemy.Location);
            yield return null;
            CheckCircle("Original Chess Cast Range", start.ActivePiece.Location, 1.5f);
            Tap(enemy.Location);
            require(board.GetLegalTalentTargets().Count == 0 && board.LastTalent == null &&
                board.Capture().ActivePiece.Spirit == start.ActivePiece.Spirit && board.LastActionChanges.Count == 0,
                "Searing Harassment needs a nearby enemy before it can hit the whole opposing side.");
            foreach (var item in WaitForScreen(snapshot("ChessGlobalOutOfRange"))) yield return item;
            press("Player Career Chess Move");
            var approach = board.GetLegalMoves().First(cell => (enemy.Location - cell).sqrMagnitude <= 2);
            Tap(approach);
            yield return new WaitForSecondsRealtime(.45f);
            require(board.CanUndoMove && board.Capture().ActivePiece.Location == approach &&
                board.GetLegalTalentTargets().SequenceEqual(new[] { enemy.Location }),
                "Moving into range must enable the primary target on the same turn.");
            press("Player Career Chess Talent");
            Aim(enemy.Location);
            CheckCircle("Original Chess Cast Range", approach, 1.5f);
            yield return new WaitForSecondsRealtime(.6f);
            RequireTip(enemyIndex, true);
            var enemyMarker = GameObject.Find("Original Chess Target Arrows " + enemyIndex);
            require(enemyMarker != null, "Single-target attacks also need the original marker.");
            foreach (var item in WaitForScreen(snapshot("ChessTechniqueAim"))) yield return item;
            field.OnPointerExit(cursor);
            void CheckCanceledAim()
            {
                var now = board.Capture();
                require(board.LastTalent == null && board.LastAttack == null && board.LastActionChanges.Count == 0 &&
                    now.ActivePiece?.Spirit == start.ActivePiece.Spirit && now.Pieces[enemyIndex].ActionValue == enemy.ActionValue,
                    $"Leaving the target must not cast. Spirit {now.ActivePiece?.Spirit}/{start.ActivePiece.Spirit}, " +
                    $"action {now.Pieces[enemyIndex].ActionValue}/{enemy.ActionValue}, changes {board.LastActionChanges.Count}.");
                require(castHint.text.Contains(LegacyTitleGameSettings.Localize("选择目标", "Select a target")),
                    "Pointer exit must clear the target immediately. Current prompt " + castHint.text);
            }
            CheckCanceledAim();
            foreach (var step in WaitForTargetAnimation()) yield return step;
            CheckCanceledAim();
            var enemyTip = Tip(enemyIndex);
            require(!enemyMarker.activeSelf && enemyMarker.transform.localScale == Vector3.zero &&
                GameObject.Find("Original Chess Target Arrows " + enemyIndex) == null &&
                !enemyTip.gameObject.activeSelf && enemyTip.localScale.y == 0,
                $"Target cues must retract on exit. Arrows {enemyMarker.activeSelf}/{enemyMarker.transform.localScale.x}, " +
                $"tip {enemyTip.gameObject.activeSelf}/{enemyTip.localScale.y}.");
            Aim(enemy.Location);
            Tap(enemy.Location);
            var end = board.Capture();
            require(view.ChargingTalent && !Has("Hit"), "Do not show the damage before the charge.");
            foreach (var item in WaitForScreen(snapshot("ChessStrikeCharge"))) yield return item;
            while (view.ChargingTalent) yield return null;
            require(Has("Hit"), "Show the talent hit on release.");
            foreach (var item in WaitForScreen(snapshot("ChessStrikeImpact"))) yield return item;
            require(board.LastTalent?.TalentId == 29003 && board.LastAttack is { Hit: true, Killed: false } &&
                end.Pieces[start.ActiveIndex].Spirit == 0 && end.Pieces[enemyIndex].Health < enemy.Health &&
                Mathf.Approximately(end.Pieces[enemyIndex].ActionValue, Mathf.Max(-25, enemy.ActionValue - 60)) &&
                board.LastActionChanges.Count == 2 && board.LastActionChanges[0] == (enemy.Location, -20f, 0u, false) &&
                board.LastActionChanges[1] == (enemy.Location, -40f, 40401011u, false) && !Tip(enemyIndex).gameObject.activeSelf,
                "Searing Harassment and its learned follow-up must hit the selected target exactly once.");
            string source = learned.DisplayName;
            string counter = LegacyTitleGameSettings.Localize("行动值 ", "Action ");
            Text VisibleChange(string text) => GetComponentsInChildren<Text>().FirstOrDefault(t => t.name == "Career Chess Floating Result" &&
                t.text == text && t.GetComponent<CanvasGroup>().alpha > .1f && t.cachedTextGenerator.vertexCount > 0);
            float until = Time.realtimeSinceStartup + 3f;
            string followUp = source + "\n" + counter + "-40";
            while (VisibleChange(followUp) == null && Time.realtimeSinceStartup < until) yield return null;
            var primaryText = VisibleChange(counter + "-20");
            var followUpText = VisibleChange(followUp);
            require(primaryText != null && followUpText != null &&
                primaryText.rectTransform.anchoredPosition.y - followUpText.rectTransform.anchoredPosition.y >=
                followUpText.rectTransform.rect.height - .1f,
                "Show both localized action changes without overlapping the triggered technique.");
            CheckFloatingPaths(primaryText);
            CheckFloatingPaths(followUpText);
            foreach (var item in WaitForScreen(snapshot("ChessTechniqueHit"))) yield return item;
            float openingLimit = Time.realtimeSinceStartup + 5;
            while (openingBanner.gameObject.activeSelf && Time.realtimeSinceStartup < openingLimit)
                yield return null;
            require(!openingBanner.gameObject.activeSelf && GameObject.Find("Player Career Chess Teams") != null,
                "The opening must fade and restore the team names during play.");
            view.Hide();
            Show(board);
            require(!openingBanner.gameObject.activeSelf && !Floating() && Silent(),
                "Reopening the encounter repeated the opening, the talent or its follow-up.");
            view.Hide();

            // Put the rear unit's feet over the front enemy's portrait, as in the LG final.
            var mage = Player(1, 15, 1, 102, 1, 6, 4, 5, 6, new[] { 0, 0, 0, 104, 6, 0 }, true);
            board = new LegacyCareerChessBoard(new Random(1729), new LegacyCareerChessEventInput(
                LegacyCareerChessEventKind.Teamfight, 0, 0, new[] { mage }, new[] { second }));
            Show(board);
            foreach (var step in AwaitActorCard()) yield return step;
            enemyIndex = 1 - board.Capture().ActiveIndex;
            enemy = board.Capture().Pieces[enemyIndex];
            approach = board.GetLegalMoves().First(cell => (enemy.Location - cell).sqrMagnitude == 2);
            press("Player Career Chess Move");
            var lens = GameObject.Find("Original Career Chess Camera").GetComponent<Camera>();
            Transform Face(LegacyCareerChessPiece piece) =>
                GameObject.Find($"Career Chess Hero {piece.Side} {piece.Participant.Position}").transform;
            void LookAlong(Vector3 direction)
            {
                float facing = Quaternion.LookRotation(direction).eulerAngles.y;
                var drag = new PointerEventData(EventSystem.current)
                {
                    button = PointerEventData.InputButton.Right,
                    delta = Vector2.right * (Mathf.DeltaAngle(lens.transform.eulerAngles.y, facing) * Screen.width / 360f)
                };
                field.OnBeginDrag(drag);
                field.OnDrag(drag);
                field.OnEndDrag(drag);
            }

            // Look through the moving player's portrait at a legal neighbouring tile.
            // Only the exposed part of that same tile may preview and spend the move.
            var originalFacing = lens.transform.forward;
            var mover = board.Capture().ActivePiece;
            var moves = board.GetLegalMoves();
            var covered = moves.First(cell => (cell - mover.Location).sqrMagnitude == 1);
            var stepDelta = covered - mover.Location;
            var direction = new Vector3(stepDelta.x, 0, stepDelta.y);
            LookAlong(direction);
            Vector2 behindFace = lens.WorldToViewportPoint(Face(mover).position + direction -
                Vector3.up * (LegacyCareerChessFeedback.Height - .02f));
            AimAt(behindFace);
            yield return new WaitForSecondsRealtime(.56f);
            CheckCard("Original Chess Target", mover);
            require(GameObject.Find("Original Chess Walk Path") == null && Vector2.Distance(behindFace, view.CellViewport(covered)) > .001f,
                "A foreground portrait must suppress the path to the tile behind it.");
            TapChessCell(view, covered, false, require, behindFace);
            require(!board.CanUndoMove && board.Capture().ActivePiece.Location == mover.Location &&
                moves.SequenceEqual(board.GetLegalMoves()), "Clicking a portrait must not spend or change the move.");
            Aim(covered);
            require(GameObject.Find("Original Chess Walk Path") != null, "Preview the visible corner of that same tile.");
            Tap(covered);
            require(board.CanUndoMove && board.Capture().ActivePiece.Location == covered,
                "Walk to the exposed part of the tile behind the portrait.");
            yield return new WaitForSecondsRealtime(.6f);
            Command("Undo");
            require(!board.CanUndoMove && board.Capture().ActivePiece.Location == mover.Location &&
                moves.SequenceEqual(board.GetLegalMoves()), "Undo must restore all original destinations.");
            LookAlong(originalFacing);
            Tap(approach);
            yield return new WaitForSecondsRealtime(.6f);
            var duel = board.Capture();
            require(duel.ActivePiece.Location == approach && board.GetLegalAttackTargets().Contains(enemy.Location),
                "Move next to the front enemy using a legal step.");
            ExecuteEvents.Execute(attackButton, cursor, ExecuteEvents.pointerEnterHandler);
            require(GameObject.Find("Original Chess Skill") != null, "Show the attack hint on hover.");
            Command("Attack");
            require(GameObject.Find("Original Chess Skill") == null, "Clear the hint before choosing the target.");
            var front = Face(enemy);
            var rear = Face(duel.ActivePiece);
            void VerifyFrontCue(bool crowded)
            {
                RequireTip(enemyIndex, true);
                var tip = (RectTransform)Tip(enemyIndex);
                // Button is just an oversized transparent holder. Measure the actual bubble
                // independently of its local rotation and the perspective of the rear portrait.
                Vector2 Point(Vector3 world) => viewportRect.InverseTransformPoint(world);
                Vector2 Project(Vector3 local) => Rect.NormalizedToPoint(viewportRect.rect,
                    lens.WorldToViewportPoint(rear.TransformPoint(local)));
                var portrait = rear.GetComponent<SpriteRenderer>().sprite.bounds;
                var face = new Rect(Project(portrait.min), Project(portrait.max) - Project(portrait.min));
                var corners = new Vector3[4];
                tip.GetWorldCorners(corners);
                var min = Vector2.Min(Point(corners[0]), Point(corners[2]));
                var max = Vector2.Max(Point(corners[0]), Point(corners[2]));
                var bubble = new Rect(min, max - min);
                var number = tip.parent.Find($"Career Chess Health Value {enemyIndex}").GetComponent<Text>();
                var hp = HealthArea(number);
                var original = new Rect(Point(number.transform.position).x - tip.rect.width * .5f,
                    hp.yMax + 2, tip.rect.width, tip.rect.height);
                var anchor = Point(tip.position);
                require(original.Overlaps(face) == crowded && !bubble.Overlaps(face) && !bubble.Overlaps(hp) &&
                    !bubble.Overlaps(HealthArea(Tip(duel.ActiveIndex).parent
                        .Find($"Career Chess Health Value {duel.ActiveIndex}").GetComponent<Text>())) &&
                    Quaternion.Angle(tip.Find("Button/Op").rotation, viewportRect.rotation) < .1f &&
                    (crowded ? Mathf.Abs(anchor.y - Point(tip.parent.position).y) < 1 && Mathf.Abs(anchor.x - hp.center.x) >= hp.width * .5f
                        : Vector2.Distance(bubble.center, original.center) < 1),
                    $"Keep the upright sword on the target, clear of the rear portrait and health. {bubble}, {face}, {hp}.");
            }
            LookAlong(Vector3.Cross(Vector3.up, rear.position - front.position));
            AimAt(lens.WorldToViewportPoint(front.position));
            yield return new WaitForSecondsRealtime(.56f);
            VerifyFrontCue(false);
            foreach (var item in WaitForScreen(snapshot("ChessClearTarget"))) yield return item;
            LookAlong(rear.position - front.position);
            Vector2 facePoint = lens.WorldToViewportPoint(front.position + front.up * .22f);
            Vector2 foot = lens.WorldToViewportPoint(rear.position - Vector3.up * (LegacyCareerChessFeedback.Height - .02f));
            Vector2 oldCenter = lens.WorldToViewportPoint(front.position + Vector3.up * .04f);
            require(Vector2.Distance(facePoint, foot) < Vector2.Distance(facePoint, oldCenter),
                "The pointer must be closer to the rear tile than the front portrait's centre.");
            AimAt(facePoint);
            yield return new WaitForSecondsRealtime(.56f);
            CheckCard("Original Chess Target", enemy);
            VerifyFrontCue(true);
            require(board.LastAttack == null && board.CanUndoMove, "Aiming at a portrait must not submit an attack.");
            foreach (var item in WaitForScreen(snapshot("ChessFrontTarget"))) yield return item;
            TapChessCell(view, enemy.Location, false, require, facePoint);
            require(board.LastAttack?.TargetPosition == enemy.Location && board.LastAttack.TargetSide == enemy.Side &&
                board.LastAttack.TargetSlot == enemy.Participant.Position, "Hit the visible enemy on the first click.");
            require(overlays[enemyIndex].gameObject.activeInHierarchy && !overlays[duel.ActiveIndex].gameObject.activeSelf,
                "A basic attack must flash the portrait of the selected victim only.");
            view.Hide();
            require(overlays.All(o => !o.gameObject.activeSelf), "Leaving mid-hit must clear the portrait overlay.");

            // The five lower-initiative teammates start within five points of each other.
            var preAttack = new (uint Skill, uint Effect, string Trigger)[]
            {
                (102, 40402014, LegacyTitleGameSettings.Localize("生命值不高于 50%", "50% HP or less")),
                (301, 40401017, LegacyTitleGameSettings.Localize("爆发系技巧", "Burst target")),
                (101, 40402016, LegacyTitleGameSettings.Localize("行动值不高于 60", "60 action or less")),
                (201, 40403017, LegacyTitleGameSettings.Localize("近身系技巧", "Melee target")),
                (102, 40402017, LegacyTitleGameSettings.Localize("远程系技巧", "Ranged target"))
            };
            LegacyCareerChessParticipant[] Team(int offset, int awareness) => new[] { 18, 4, 14, 23, 22 }
                .Select((id, slot) => Player(offset + slot, id, slot, preAttack[slot].Skill, 1, 6, 4, awareness, 6,
                    new[] { 0, 0, 0, 104, 6, 0 }, true, technique: preAttack[slot].Effect)).ToArray();
            board = new LegacyCareerChessBoard(new Random(1729), new LegacyCareerChessEventInput(
                LegacyCareerChessEventKind.Gank, 0, 0, Team(1, 5), Team(6, 16)));
            Show(board);
            foreach (var step in AwaitActorCard()) yield return step;
            Canvas.ForceUpdateCanvases();
            var packed = board.Capture();
            float right = float.NegativeInfinity;
            int shifted = 0;
            foreach (int index in Enumerable.Range(0, packed.Pieces.Count)
                .OrderBy(i => packed.Pieces[i].ActionValue))
            {
                var marker = (RectTransform)GameObject.Find($"Career Chess Action Gauge {index}").transform;
                var piece = packed.Pieces[index];
                var lane = marker.Find((piece.Side == 0 ? "blue" : "red") + "/position/Text").GetComponent<Text>();
                var value = marker.Find("Career Chess Gauge Value").GetComponent<Text>();
                float track = ((RectTransform)marker.parent).rect.width;
                float x = marker.anchorMin.x * track + marker.anchoredPosition.x;
                require(Mathf.Approximately(marker.anchorMin.x, Mathf.Clamp01((piece.ActionValue + 25) / 125)) &&
                    x >= 0 && x <= track + .01f && x + marker.rect.xMin > right && lane.isActiveAndEnabled &&
                    lane.cachedTextGenerator.characterCountVisible >= lane.text.Length && lane.text.Length > 0,
                    $"Keep action order, charge and unobscured lane names on the crowded track at {index}.");
                right = x + marker.rect.xMax;
                if (Mathf.Abs(marker.anchoredPosition.x) < track / 125f)
                    continue;
                require(value.isActiveAndEnabled && value.text == Mathf.FloorToInt(Mathf.Min(piece.ActionValue, 100)) + "%" &&
                    value.cachedTextGenerator.characterCountVisible >= value.text.Length &&
                    (value.rectTransform.position.y < lane.rectTransform.position.y) == (piece.Side == 0),
                    "Displaced portraits need the true charge opposite their lane name.");
                shifted++;
            }
            require(packed.Pieces.Count == 10 && shifted >= 4, "Exercise a crowded ten-player action track.");
            foreach (var item in WaitForScreen(snapshot("ChessCrowdedGauges"))) yield return item;
            void CheckPreAttack(Text text, int slot)
            {
                var sample = preAttack[slot];
                require(text.isActiveAndEnabled && text.cachedTextGenerator.characterCountVisible >= text.text.Length &&
                    text.text.Contains(sample.Trigger) && text.text.Contains("+25%") &&
                    text.text.Contains(LegacyTitleGameSettings.Localize("不计入战棋伤害", "does not affect chess damage")),
                    $"Missing pre-attack condition or damage explanation for {sample.Effect}.");
            }
            var attackPointer = CommandPointer(attackButton);
            ExecuteEvents.Execute(attackButton, attackPointer, ExecuteEvents.pointerEnterHandler);
            yield return null;
            CheckPreAttack(condition, packed.ActivePiece.Participant.Position);
            foreach (var item in WaitForScreen(snapshot("ChessPreAttackHint"))) yield return item;
            ExecuteEvents.Execute(attackButton, attackPointer, ExecuteEvents.pointerExitHandler);
            press("Player Career Chess Overview");
            yield return null;
            press("Toggle Player Career Chess Hero");
            yield return null;
            var equipped = GameObject.Find("Player Career Chess Skills").GetComponent<Text>();
            for (int index = 0; index < preAttack.Length; index++)
            {
                press("Player Career Chess Participant " + index);
                yield return null;
                int slot = packed.Pieces[index].Participant.Position;
                CheckPreAttack(equipped, slot);
                require(equipped.text.Contains(LegacyPlayerCareer.ResearchRules.effects
                    .Single(effect => effect.id == preAttack[slot].Effect).DisplayName), "Wrong equipped technique.");
            }
            press("Resume Player Career Chess");
            require(board.Capture().ActiveIndex == packed.ActiveIndex && board.LastAttack == null &&
                board.LastTalent == null && !board.CanUndoMove, "Inspecting techniques must leave the turn untouched.");
            view.Hide();

            // Quiet Song creates five simultaneous action captions in the LG final.
            var singers = Team(6, 16);
            singers[4] = Player(10, 9, 4, 301, 1, 6, 4, 20, 6, new[] { 0, 0, 0, 104, 6, 0 }, true, 50004);
            board = new LegacyCareerChessBoard(new Random(1729), new LegacyCareerChessEventInput(
                LegacyCareerChessEventKind.Gank, 0, 0, Team(1, 5), singers));
            Show(board);
            foreach (var step in AwaitActorCard()) yield return step;
            press("Player Career Chess Talent");
            yield return null;
            self = board.Capture().ActivePiece.Location;
            require(board.GetLegalTalentTargets().Contains(self) && board.PreviewTalentTargets(self).Count == 5,
                "The singer must be able to target itself and reach all five allies.");
            Tap(self);
            while (view.ChargingTalent) yield return null;
            var chorus = GetComponentsInChildren<Text>().Where(t => t.name == "Career Chess Floating Result" &&
                t.text.StartsWith(counter + "+", StringComparison.Ordinal)).ToArray();
            require(board.LastTalent?.TalentId == 50004 && board.LastActionChanges.Count == 5 && chorus.Length == 5,
                "Show each ally's action gain once.");
            CheckFloatingPaths(chorus);
            until = Time.realtimeSinceStartup + 3;
            while (chorus.Any(t => t.GetComponent<CanvasGroup>().alpha < .3f) && Time.realtimeSinceStartup < until)
                yield return null;
            require(chorus.All(t => t.isActiveAndEnabled && t.GetComponent<CanvasGroup>().alpha >= .3f),
                "All five action gains must appear together.");
            CheckFloatingPaths(chorus);
            orbit.scrollDelta = Vector2.down * 100;
            field.OnScroll(orbit);
            CheckFloatingPaths(chorus);
            foreach (var item in WaitForScreen(snapshot("ChessTeamActionGain"))) yield return item;
            view.Hide();

            // Chen Ran and Luo Han both teach a one-turn LockMove. Exhausting the
            // caster's ordinary steps must not look like being locked by the enemy.
            foreach (uint lockTalent in new[] { 30006u, 30009u })
            {
                var blocker = Player(1, 14, 1, 301, 1, 6, 4, 5, 6, new[] { 0, 0, 0, 104, 6, 0 }, true, lockTalent);
                var trapped = Player(2, 15, 3, 102, 1, 6, 4, 5, 6, new[] { 0, 0, 9, 100, 0, 1 }, true, 30001);
                board = new LegacyCareerChessBoard(new Random(1729), new LegacyCareerChessEventInput(
                    LegacyCareerChessEventKind.Teamfight, 0, 0, new[] { blocker }, new[] { trapped }));
                Show(board);
                IEnumerable AwaitControl(int index)
                {
                    foreach (var step in AwaitActorCard()) yield return step;
                    require(board.Capture().ActiveIndex == index, $"Expected turn {index} during {lockTalent}.");
                }
                foreach (var step in AwaitControl(0)) yield return step;
                var moveButton = button("Player Career Chess Move");
                var padlock = moveButton.transform.Find("Lock").GetComponent<Image>();
                var lockIcon = padlock.transform.Find("Image").GetComponent<Image>();
                var victim = board.Capture().Pieces[1].Location;
                var nextTo = board.GetLegalMoves().First(cell => (victim - cell).sqrMagnitude == 2);
                Command("Move");
                Tap(nextTo);
                yield return new WaitForSecondsRealtime(.55f);
                require(board.CanUndoMove && !moveButton.IsInteractable() && !padlock.gameObject.activeSelf &&
                    board.GetLegalTalentTargets().Contains(victim), "Spent steps are not a movement lock.");
                press("Player Career Chess Talent");
                Tap(victim);
                foreach (var step in AwaitControl(1)) yield return step;
                require(board.LastTalent?.TalentId == lockTalent && board.Capture().Pieces[0].Spirit == 0 &&
                    !moveButton.IsInteractable() && board.GetLegalMoves().Count == 0 && !board.CanUndoMove &&
                    padlock.isActiveAndEnabled && padlock.sprite.name == "bg_Red" && !padlock.raycastTarget &&
                    lockIcon.isActiveAndEnabled && lockIcon.sprite.name == "icon_lock3" && !lockIcon.raycastTarget &&
                    !lockIcon.canvasRenderer.cull && board.GetLegalAttackTargets().Contains(nextTo),
                    "Lock movement for the victim's turn, leaving a legal counterattack.");
                var lockPointer = CommandPointer(moveButton.gameObject);
                int beforeLockClick = board.CaptureCommands().Length;
                ExecuteEvents.Execute(moveButton.gameObject, lockPointer, ExecuteEvents.pointerClickHandler);
                require(board.CaptureCommands().Length == beforeLockClick && board.Capture().ActiveIndex == 1,
                    "Clicking a locked move must not submit a command or spend the turn.");
                CheckChessSelection(attackButton.transform, require);
                ExecuteEvents.Execute(moveButton.gameObject, lockPointer, ExecuteEvents.pointerEnterHandler);
                yield return null;
                var lockHint = GameObject.Find("Original Chess Skill").transform;
                require(lockHint.Find("ContentName/Name").GetComponent<Text>().text ==
                    LegacyTitleGameSettings.Localize("无法移动", "Cannot move") &&
                    lockHint.Find("ContentDesc/Desc").GetComponent<Text>().cachedTextGenerator.vertexCount > 0,
                    "Explain the disabled move on hover.");
                foreach (var item in WaitForScreen(snapshot("ChessMoveLocked" + lockTalent))) yield return item;
                ExecuteEvents.Execute(moveButton.gameObject, lockPointer, ExecuteEvents.pointerExitHandler);
                press("Player Career Chess Talent");
                yield return null;
                require(padlock.isActiveAndEnabled && board.GetLegalTalentTargets().Contains(victim),
                    "Movement lock must leave the equipped defensive talent usable.");
                Command("Attack");
                Tap(nextTo);
                require(board.LastAttack?.TargetPosition == nextTo && board.Capture().Pieces[1].Spirit == 50,
                    "Counterattack without consuming the previewed talent.");
                foreach (var step in AwaitControl(0)) yield return step;
                Command("Wait");
                foreach (var step in AwaitControl(1)) yield return step;
                require(!padlock.gameObject.activeSelf && moveButton.IsInteractable() && board.GetLegalMoves().Count > 0,
                    "A one-turn lock must clear on the victim's following turn.");
                Command("Move");
                var restoredStep = board.GetLegalMoves().First();
                Tap(restoredStep);
                yield return new WaitForSecondsRealtime(.55f);
                require(board.CanUndoMove && board.Capture().ActivePiece.Location == restoredStep,
                    "Actually move after the lock expires.");
                Command("Undo");
                require(board.Capture().ActivePiece.Location == victim && !padlock.gameObject.activeSelf,
                    "Undo must not reinstate the expired lock.");
                view.Hide();
            }

            // Hero 9 is both Fighter and Support. With 401 equipped, Ruthless Rend and
            // 40404015 can reduce the same tank's armor during a single counterattack.
            IEnumerable CheckStackedDefense()
            {
                var tank = Player(1, 5, 1, 301, 1, 6, 4, 10, 10, new[] { 0, 0, 0, 104, 6, 0 }, true, 30009);
                var fighter = Player(2, 9, 4, 401, 1, 6, 4, 8, 6, new[] { 0, 4, 0, 100, 0, 6 }, true, 20009, 40404015);
                var archer = Player(3, 23, 3, 201, 1, 6, 4, 5, 4, new[] { 0, 0, 9, 100, 0, 1 }, true);
                board = new LegacyCareerChessBoard(new Random(1701), new LegacyCareerChessEventInput(
                    LegacyCareerChessEventKind.Gank, 1, 0, new[] { tank }, new[] { fighter, archer }));
                Show(board);
                IEnumerable AwaitTurn(int index)
                {
                    foreach (var step in AwaitActorCard()) yield return step;
                    require(board.Capture().ActiveIndex == index, $"Expected participant {index} in defense stack.");
                }

                void Defense(float armor, float resist, int count)
                {
                    var stats = board.InspectCombat(board.Capture().Pieces[0]);
                    require(Mathf.Approximately(stats.Armor, armor) && Mathf.Approximately(stats.Resist, resist) &&
                        board.InspectEffects(0).Count == count, $"Expected {count} effects and {armor}/{resist} defense.");
                    CheckMarkers(0);
                }

                foreach (var step in AwaitTurn(0)) yield return step;
                var setup = board.Capture();
                var victim = setup.Pieces[0].Location;
                press("Player Career Chess Talent");
                Tap(setup.Pieces[1].Location);
                foreach (var step in AwaitTurn(1)) yield return step;
                require(board.LastTalent?.TalentId == 30009 && board.GetLegalMoves().Count == 0 &&
                    board.GetLegalTalentTargets().Contains(victim), "Movement lock must still allow the counterattack.");
                Defense(26, 33, 2);
                press("Player Career Chess Talent");
                Tap(victim);
                foreach (var step in AwaitTurn(2)) yield return step;
                // The 150-power hit uses the old armor. Only the following attack sees
                // 10 * (1 - .18 - .30) + 16 armor and 17 * (1 - .30) + 16 resistance.
                require(board.LastTalent?.TalentId == 20009 && board.LastAttack is { SkillId: 20009 } counter &&
                    Mathf.Abs(counter.Damage - 150 * 1.018f / 1.26f) < .001f, "Reduction applied to its own hit.");
                Defense(21.2f, 27.9f, 5);
                // The original overhead strip has four slots. It must retain both
                // negative armor icons alongside the tank's two positive modifiers.
                var icons = GameObject.Find("Career Chess Health 0").transform.Find("buffers").Cast<Transform>().ToArray();
                require(icons.Select(cell => cell.Find("Icon").GetComponent<Image>().sprite.name)
                    .SequenceEqual(new[] { "buff_wk", "buff_mk", "buff_wk", "buff_wk" }) &&
                    icons.Select(cell => cell.Find("IconBg/Kuang").GetComponent<Image>().color)
                        .Select(color => color.r > color.g).SequenceEqual(new[] { false, false, true, true }),
                    "The four overhead effects must retain application order and polarity.");
                press("Player Career Chess Overview");
                yield return null;
                press("Player Career Chess Participant 0");
                yield return null;
                press("Toggle Player Career Chess Effects");
                yield return null;
                Canvas.ForceUpdateCanvases();
                void Row(int index, int ability, string amount, int turns)
                {
                    var row = GameObject.Find("Battle Effect " + index).transform;
                    var desc = row.Find("Desc").GetComponent<Text>();
                    var time = row.Find("Time").GetComponent<Text>();
                    require(desc.text == LegacyCareerChessView.AbilityLabel(ability) + " " + amount &&
                        time.text == LegacyTitleGameSettings.Localize($"剩余 {turns} 回合", turns == 1 ? "1 turn left" : $"{turns} turns left") &&
                        desc.cachedTextGenerator.characterCountVisible >= desc.text.Length &&
                        time.cachedTextGenerator.characterCountVisible >= time.text.Length,
                        $"Wrong or clipped combat effect in row {index}.");
                }
                Row(0, 3, "+16", 3);
                Row(1, 4, "+16", 3);
                Row(2, 3, "-18%", 2);
                Row(3, 3, "-30%", 1);
                Row(4, 4, "-30%", 1);
                foreach (var item in WaitForScreen(snapshot("ChessStackedDefense"))) yield return item;
                press("Resume Player Career Chess");
                foreach (var step in AwaitTurn(2)) yield return step;
                float hp = board.Capture().Pieces[0].Health;
                Command("Attack");
                Tap(victim);
                // 50 AD, one-star shot, Solo 6, ranged vs melee, zero penetration.
                float damage = 50 * 5.8f * 1.018f * 1.2f / 1.212f;
                require(board.LastAttack is { SkillId: 201, Hit: true, Killed: false } hit &&
                    Mathf.Abs(hit.Damage - damage) < .001f && Mathf.Abs(hp - board.Capture().Pieces[0].Health - damage) < .001f,
                    "The ranged follow-up must use the two overlapping reductions and the tank's flat bonus.");
                foreach (var step in AwaitTurn(0)) yield return step;
                Defense(24.2f, 33, 3);
                for (int round = 0; round < 2; round++)
                {
                    foreach (int next in new[] { 1, 2, 0 })
                    {
                        Command("Wait");
                        foreach (var step in AwaitTurn(next)) yield return step;
                    }
                    if (round == 0) Defense(26, 33, 2);
                    else Defense(10, 17, 0);
                }
                view.Hide();
            }
            foreach (var step in CheckStackedDefense()) yield return step;

            board = new LegacyCareerChessBoard(new Random(1729), Gank(false));
            Show(board);
            bool impact = false, death = false;
            while (!board.IsComplete && !death)
            {
                yield return null;
                if (!impact && Has("Hit"))
                {
                    impact = true;
                    audioPlayed |= sound.isPlaying;
                    foreach (var item in WaitForScreen(snapshot("ChessImpact"))) yield return item;
                }
                if (Has("Die_"))
                {
                    death = true;
                    require(board.Capture().Pieces.Any(piece => !piece.IsAlive), "Unjustified death effect.");
                    yield return new WaitForSecondsRealtime(.16f);
                    foreach (var item in WaitForScreen(snapshot("ChessDefeat"))) yield return item;
                }
            }
            require(impact && death, "The gank did not play both impact and death.");
            view.Hide();
            Show(board);
            require(Silent(), "Resuming replayed damage or a death.");

            foreach (uint transferId in new[] { 40404012u, 40404013u })
            {
                view.Hide();
                int stat = transferId == 40404012 ? 1 : 2;
                var donors = new[]
                {
                    Player(1, 18, 4, 401, 1, 6, 4, 18, 6, new[] { 0, 4, 0, 100, 0, 6 }, true, 0, transferId),
                    Player(2, 4, 1, 301, 1, 4, 6, 5, 6, new[] { 0, 0, 0, 104, 6, 0 }, true)
                };
                var rivals = new[] { Player(3, 23, 3, 201, 0, 8, 8, 10, 6, new[] { 0, 0, 9, 100, 0, 1 }, true) };
                board = new LegacyCareerChessBoard(new Random(1729), new LegacyCareerChessEventInput(
                    LegacyCareerChessEventKind.Gank, 1, 0, donors, rivals));
                Show(board);
                foreach (var step in AwaitActorCard()) yield return step;
                Canvas.ForceUpdateCanvases();
                var setup = board.Capture();
                var partner = setup.Pieces[1].Location;
                require(setup.ActiveIndex == 0 && board.GetLegalAttackTargets().Contains(partner),
                    $"Cannot reach partner: {setup.ActiveIndex} {setup.Pieces[0].Location} -> {partner}.");
                var initialStats = setup.Pieces.Select(board.InspectCombat).ToArray();
                bool IsTransfer(int index, float expected) => board.InspectEffects(index).Any(effect =>
                    effect.Kind == LegacyCareerChessBoard.TalentBuffKind.PlayerTransfer &&
                    effect.Ability == stat && effect.Value == expected && effect.Turns == 1);
                int amount = stat == 1 ? 3 : 2;
                var transferButton = GameObject.Find("Player Career Chess Attack");
                ExecuteEvents.Execute(transferButton, cursor, ExecuteEvents.pointerEnterHandler);
                yield return null;
                var description = LegacyPlayerCareer.ResearchRules.effects.Single(e => e.id == transferId);
                require(condition.text == description.DisplayDescription &&
                    condition.cachedTextGenerator.characterCountVisible >= condition.text.Length,
                    "The skill should disclose the marker-only effect.");
                string suffix = stat == 1 ? "Solo" : "Team";
                foreach (var item in WaitForScreen(snapshot("ChessTransferHint" + suffix))) yield return item;
                ExecuteEvents.Execute(transferButton, cursor, ExecuteEvents.pointerExitHandler);
                Command("Attack");
                yield return null;
                Tap(partner);
                require(board.LastAttack != null && IsTransfer(0, -amount) && IsTransfer(1, amount) &&
                    board.Capture().Pieces.Select(board.InspectCombat).SequenceEqual(initialStats),
                    "A transfer must mark both players without changing the hero stats.");
                yield return new WaitForSecondsRealtime(.7f);
                foreach (int index in new[] { 0, 1 })
                {
                    CheckMarkers(index, "buff_qita");
                    var strip = GameObject.Find("Career Chess Health " + index).transform.Find("buffers");
                    var marker = strip.Cast<Transform>().Single(slot => slot.gameObject.activeInHierarchy &&
                        slot.Find("Icon").GetComponent<Image>().sprite.name == "buff_qita");
                    var border = marker.Find("IconBg/Kuang").GetComponent<Image>().color;
                    require(index == 0 ? border.r > border.g : border.g > border.r, "Wrong transfer polarity.");
                }
                // A full-size PNG can take longer than the remaining charge on the recipient.
                // Capture this exact frame and restore hit testing before the right click.
                field.enabled = false;
                try
                {
                    foreach (var item in WaitForScreen(snapshot("ChessTransfer" + suffix))) yield return item;
                }
                finally
                {
                    field.enabled = true;
                }
                require(IsTransfer(0, -amount) && IsTransfer(1, amount),
                    "The selected transfer must still be active when opening its details.");
                Tap(partner, true);
                yield return null;
                var note = GameObject.Find("Career Combatant Sheet").GetComponentsInChildren<Text>()
                    .SingleOrDefault(label => label.text.Contains("+" + amount) &&
                        (label.text.Contains("仅标记") || label.text.Contains("display only")));
                require(note != null && note.cachedTextGenerator.characterCountVisible >= note.text.Length,
                    "Transfer effect detail clipped.");
                foreach (var item in WaitForScreen(snapshot("ChessTransferDetail" + suffix))) yield return item;
                press("Back from Career Hero Catalog");
                view.Hide();
                bool donorExpired = false, partnerExpired = false;
                for (int tick = 0; tick < 500 && !(donorExpired && partnerExpired); tick++)
                {
                    board.Advance(.02f);
                    int acting = board.Capture().ActiveIndex;
                    if (acting < 0) continue;
                    donorExpired |= acting == 0;
                    partnerExpired |= acting == 1;
                    require(IsTransfer(0, -amount) == !donorExpired && IsTransfer(1, amount) == !partnerExpired,
                        "Each marker must expire at the start of its owner's next turn.");
                    board.EndTurn();
                }
                require(donorExpired && partnerExpired, "Incomplete transfer turn cycle.");
            }

            var attacker = Player(1, 4, 1, 301, 1, 6, 4, 5, 6, new[] { 0, 0, 0, 104, 6, 0 }, true);
            var defender = Player(2, 23, 3, 201, 0, 10, 10, 10, 20, new[] { 0, 0, 9, 100, 0, 1 }, true);
            var solo = new LegacyCareerChessBoard(new Random(1729), new LegacyCareerChessEventInput(
                LegacyCareerChessEventKind.Duel, 0, 0, new[] { attacker }, new[] { defender }, defenderHasTower: true));
            string allyName = LegacyTitleGameSettings.Localize("深蓝海岸战术分析师九号", "ThunderWolves_2027");
            string rivalName = LegacyTitleGameSettings.Localize("北方临海竞技俱乐部中路替补", "NorthernCoastReserve_2017");
            view.Show(solo, "Blue", "Red", (side, _) => side == 0 ? allyName : rivalName);
            yield return null;
            press("Player Career Chess Roster");
            yield return null;
            var soloName = GetComponentsInChildren<Text>().Single(label => label.name == "Career Combatant Identity");
            bool ShowsName(string expected) => soloName.isActiveAndEnabled && soloName.text.Contains(expected) &&
                soloName.cachedTextGenerator.characterCountVisible >= soloName.text.Length;
            require(ShowsName(allyName) && button("Previous Career Catalog Hero") == null &&
                button("Next Career Catalog Hero") == null, "One combatant per side must hide the cycle controls.");
            foreach (var step in WaitForScreen(snapshot("ChessSoloAlly"))) yield return step;
            var savedSolo = solo.Capture();
            foreach (var key in new[] { KeyCode.LeftArrow, KeyCode.RightArrow })
                require(view.TryRosterShortcut(key) && soloName.text.Contains(allyName),
                    "A member shortcut cannot move across teams.");
            require(view.TryRosterShortcut(KeyCode.Q), "A duel still has another team to inspect.");
            yield return null;
            foreach (var step in WaitForScreen(snapshot("ChessSoloOpponent"))) yield return step;
            require(ShowsName(rivalName), "Display the entire opposing player's name.");
            require(view.TryRosterShortcut(KeyCode.Space), "Switch to duel attributes.");
            yield return null;
            foreach (var step in WaitForScreen(snapshot("ChessSoloAttributes"))) yield return step;
            press("Switch Career Combatant Team");
            yield return null;
            require(ShowsName(allyName), "The team button must return to the ally without changing the roster.");
            press("Back from Career Hero Catalog");
            yield return null;
            foreach (var step in WaitForScreen(snapshot("ChessSoloResume"))) yield return step;
            require(!soloName.isActiveAndEnabled && solo.Capture().ActiveIndex == savedSolo.ActiveIndex &&
                solo.Capture().Pieces.Select(p => p.Location).SequenceEqual(savedSolo.Pieces.Select(p => p.Location)),
                "Return to the same duel with no movement or turn consumed.");
            view.Hide();

            board = new LegacyCareerChessBoard(new Random(1729), new LegacyCareerChessEventInput(
                LegacyCareerChessEventKind.Gank, 0, 0, Gank(true).Blue, Gank(false).Red));
            require(board.BeginRecording(null), "Could not record the mixed encounter.");
            Show(board);
            while (board.Capture().ActivePiece == null) yield return null;
            var enemyTurn = board.Capture();
            int commands = board.CaptureCommands().Length;
            foreach (var step in AwaitActorCard()) yield return step;
            require(enemyTurn.ActivePiece.Side == 1 && !enemyTurn.ActivePiece.Participant.IsManual &&
                button("Player Career Chess Current Hero") != null && button("Player Career Chess Attack") == null,
                "An automatic opponent needs inspection controls only.");
            CheckCard("Original Chess Actor", enemyTurn.ActivePiece);
            string actorScreen = snapshot("ChessAutoActor");
            yield return null;
            ClickStandalone(GameObject.Find("Original Chess Actor").transform.Find("BtnDetail").GetComponent<Button>());
            yield return null;
            foreach (var step in WaitForScreen(actorScreen)) yield return step;
            string expectedActor = "Player " + enemyTurn.ActivePiece.Participant.MemberId;
            require(ShowsName(expectedActor), "The actor card opened the wrong automatic opponent.");
            foreach (var step in WaitForScreen(snapshot("ChessAutoProfile"))) yield return step;
            yield return new WaitForSecondsRealtime(1.1f);
            require(board.Capture().ActiveIndex == enemyTurn.ActiveIndex && board.CaptureCommands().Length == commands,
                "An automatic command ran while the current hero's profile was open.");
            press("Back from Career Hero Catalog");
            yield return null;
            press("Player Career Chess Current Hero");
            yield return null;
            require(ShowsName(expectedActor), "The current hero button lost the paused opponent.");
            press("Back from Career Hero Catalog");
            float resumeLimit = Time.unscaledTime + 3f;
            while (board.Capture().ActiveIndex == enemyTurn.ActiveIndex && Time.unscaledTime < resumeLimit)
                yield return null;
            var resumed = board.CaptureCommands();
            require(!soloName.isActiveAndEnabled && resumed.Length == commands + 1 &&
                resumed[commands].kind == LegacyCareerChessBoard.CommandKind.Automatic &&
                board.Capture().Pieces[enemyTurn.ActiveIndex].TurnsTaken == enemyTurn.ActivePiece.TurnsTaken + 1,
                "Closing the automatic actor's profile must resume exactly one unchanged turn.");
            view.Hide();

            board = new LegacyCareerChessBoard(new Random(1729), new LegacyCareerChessEventInput(
                LegacyCareerChessEventKind.Duel, 0, 0, new[] { attacker }, new[] { defender }, defenderHasTower: true));
            void EnterTowerRange(int side)
            {
                var map = board.Capture();
                Vector2 center = new Vector2(side == 0 ? map.Width - 2.5f : 2.5f, map.Height / 2 + .5f);
                for (int step = 0; step < 3000 && board.TowerTargetIndex < 0; ++step)
                {
                    board.Advance(.02f);
                    var turn = board.Capture().ActivePiece;
                    if (turn == null) continue;
                    if (turn.Side == side)
                    {
                        var target = board.GetLegalMoves().OrderBy(cell => ((Vector2)cell - center).sqrMagnitude).First();
                        require(board.TryMove(target), "Tower approach failed.");
                    }
                    board.EndTurn();
                }
                require(board.LastAttack == null && board.TowerTargetIndex >= 0, "Tower must still be charged.");
            }
            EnterTowerRange(0);
            Show(board);
            CheckViewFrame("Tower Target");
            var towerVictim = GaugeHit(board.TowerTargetIndex);
            var targetHealth = GameObject.Find("Career Chess Health " + board.TowerTargetIndex)
                .transform.Find("HP/value").GetComponent<Image>();
            var tower = GameObject.Find("Original Defense Tower").transform;
            var towerShadow = GameObject.Find("Original Tower Shadow").transform;
            float fullHealth = targetHealth.fillAmount, low = tower.position.y, wide = towerShadow.localScale.x;
            while (board.LastAttack == null) yield return null;
            require(board.LastAttack.IsTower && Has("BulletRed"), "Wrong tower projectile.");
            var redShot = board.LastAttack;
            var trail = effects.GetComponentsInChildren<ParticleSystem>()
                .First(s => s.name.StartsWith("BulletRed", StringComparison.Ordinal)).transform;
            Vector3 originShot = trail.position;
            string towerShot = snapshot("ChessTower");
            string flying = null;
            float flight = 0;
            require(view.TryBack(), "Do not leave an encounter before the projectile reaches its target.");
            while (Has("BulletRed") && flight < 3f)
            {
                require(targetHealth.fillAmount == fullHealth && !Floating() && !Has("Hit") && !towerVictim.gameObject.activeSelf,
                    "Do not reveal tower damage before impact.");
                if (flight < .49f)
                    require((trail.position - originShot).sqrMagnitude < .0001f, "Charge at the launch point.");
                if (flight > .6f && flying == null && (trail.position - originShot).sqrMagnitude > .01f)
                    flying = snapshot("ChessTowerFlight");
                yield return null;
                flight += Time.unscaledDeltaTime;
            }
            require(flight >= .99f && Has("Hit") && targetHealth.fillAmount < fullHealth && towerVictim.gameObject.activeInHierarchy,
                "Update health once on impact after the original half-second charge and flight.");
            require(tower.position.y > low && towerShadow.localScale.x < wide && flying != null,
                "Lift the tower, contract its shadow and fly the projectile independently.");
            // PopText waits .2s, then fades in over .5s of the view's unscaled clock. Check this
            // shot's own rendered digits during that fade, without racing a real-time sleep.
            string redDamage = ((int)redShot.Damage).ToString();
            var redCaption = GetComponentsInChildren<Text>().Single(t =>
                t.name == "Career Chess Floating Result" && t.text == redDamage);
            CheckFloatingPaths(redCaption);
            bool RedDamageVisible() => VisibleChange(redDamage) is { isActiveAndEnabled: true } label &&
                !label.canvasRenderer.cull && label.cachedTextGenerator.characterCountVisible >= redDamage.Length &&
                label.GetComponent<CanvasGroup>().alpha >= .5f;
            double peak = Time.unscaledTimeAsDouble + .7;
            while (ReferenceEquals(board.LastAttack, redShot) && Time.unscaledTimeAsDouble < peak && !RedDamageVisible())
                yield return null;
            require(ReferenceEquals(board.LastAttack, redShot) && Floating() && RedDamageVisible(),
                $"The tower caption must show its actual damage ({redDamage}) on the first impact.");
            CheckFloatingPaths(redCaption);
            foreach (var item in WaitForScreen(snapshot("ChessTowerHit"))) yield return item;
            foreach (var item in WaitForScreen(towerShot)) yield return item;
            foreach (var item in WaitForScreen(flying)) yield return item;
            view.Hide();
            Show(board);
            yield return null;
            require(!Has("BulletRed") && !Floating() && !towerVictim.gameObject.activeSelf,
                "Reopening a board must not repeat a tower hit.");
            view.Hide();
            board = new LegacyCareerChessBoard(new Random(1729), Gank(true));
            for (int step = 0; step < 1000 && board.Capture().ActivePiece?.Side != 0; step++)
            {
                if (board.Capture().ActivePiece != null)
                    board.EndTurn();
                else
                    board.Advance(.25f);
            }
            Show(board);
            yield return null;
            float Opacity(int side, int slot) => GameObject.Find($"Career Chess Hero {side} {slot}")
                .GetComponent<SpriteRenderer>().color.a;
            bool Sheet() => GameObject.Find("Player Career Chess Results") != null;
            Command("Retreat");
            require(board.Outcome is { AttackerEscaped: true, WinnerSide: 1 } && !Sheet() && sound.isPlaying,
                "Retreat must decide the battle and play the cue before the result sheet.");
            yield return new WaitForSecondsRealtime(.55f);
            require(view.TryBack() && returns == 0, "Escape must not leave while the retreat is still playing.");
            float fading = Opacity(0, 3);
            Show(board);
            require(GameObject.Find("Player Career Chess Action") == null && fading > 0 && fading < 1 &&
                Mathf.Approximately(Opacity(0, 3), fading) && Opacity(1, 3) == 1 &&
                GetComponentsInChildren<Text>().Count(t => t.name == "Career Chess Floating Result" &&
                    t.GetComponent<CanvasGroup>().alpha > .1f && (t.text == "撤退" || t.text == "Retreat")) == 3,
                "Only the three departing attackers should fade and announce retreat across a ladder redraw.");
            foreach (var item in WaitForScreen(snapshot("ChessRetreat"))) yield return item;
            double cutoff = Time.realtimeSinceStartupAsDouble + 5;
            while (!Sheet() && Time.realtimeSinceStartupAsDouble < cutoff) yield return null;
            require(Sheet() && Opacity(0, 1) == 0 && Opacity(0, 3) == 0 && Opacity(0, 4) == 0 &&
                Opacity(1, 3) == 1 && Opacity(1, 4) == 1 && !Floating(), "Retreat left the wrong combatants visible.");
            require(view.TryBack() && returns == 1, "Escape should return once when the result is visible.");
            view.Hide();
            require(!view.TryBack() && returns == 1, "A hidden battle must not consume the next Escape.");
            Show(board);
            require(Sheet() && Opacity(0, 3) == 0 && Silent(), "A recorded retreat must not play the departure again.");
            view.Hide();
            var wounded = Player(3, 4, 1, 301, 1, 6, 4, 5, 6, new[] { 0, 0, 0, 104, 6, 0 }, true, health: 30);
            board = new LegacyCareerChessBoard(new Random(1729), new LegacyCareerChessEventInput(
                LegacyCareerChessEventKind.Duel, 1, 0, new[] { defender }, new[] { wounded }, defenderHasTower: true));
            EnterTowerRange(1);
            Show(board);
            var lastBar = GameObject.Find("Career Chess Health 1");
            var lastSkill = lastBar.transform.Find("skill/value").GetComponent<Image>();
            var lastOverlay = GaugeHit(1);
            var lastBadge = lastOverlay.transform.parent.GetComponent<CanvasGroup>();
            while (board.LastAttack == null) yield return null;
            require(board.LastAttack is { IsTower: true, Killed: true, AttackerSide: 0 } &&
                board.Outcome is { WinnerSide: 0 } && Has("BulletBlue"), "Expected a lethal allied tower shot.");
            require(view.TryBack() && returns == 1, "Escape skipped a lethal tower shot.");
            var towerCaption = GameObject.Find("Player Career Chess Action").GetComponent<Text>();
            string lethal = snapshot("ChessTowerLastShot");
            while (Has("BulletBlue"))
            {
                require(lastBar.activeInHierarchy && lastSkill.isActiveAndEnabled && !Sheet() && !Has("Hit") && !Has("Die_Red") &&
                    towerCaption.text.Length == 0 && !Floating(),
                    "The defeated unit or outcome revealed a future tower hit.");
                yield return null;
            }
            require(!lastBar.activeInHierarchy && !lastSkill.isActiveAndEnabled && Has("Hit") && Has("Die_Red") && !Sheet() &&
                lastOverlay.gameObject.activeInHierarchy && lastBadge.alpha == 1 &&
                view.TryBack() && returns == 1, "The tower kill must play before returning or showing results.");
            double impactAt = Time.unscaledTimeAsDouble;
            // The action text is assigned on impact. Check its rendered glyphs and the floating damage
            // together before the original DelayToEnd covers the board with the victory backdrop.
            yield return new WaitForSecondsRealtime(.6f);
            require(!lastOverlay.gameObject.activeSelf && (!lastBadge.gameObject.activeSelf || lastBadge.alpha < .5f),
                "The five flashes must finish before the defeated portrait fades away.");
            string towerLine = LegacyTitleGameSettings.Localize("Blue 防御塔 → Red 打野", "Blue Tower → Red Jungler") +
                $"  -{board.LastAttack.Damage:0.##}";
            require(!Sheet() && towerCaption.isActiveAndEnabled && towerCaption.text == towerLine &&
                !towerCaption.canvasRenderer.cull && towerCaption.cachedTextGenerator.vertexCount > 0 &&
                towerCaption.cachedTextGenerator.characterCountVisible >= towerLine.Length &&
                VisibleChange(((int)board.LastAttack.Damage).ToString()) != null,
                "The final tower hit must visibly identify the tower, victim and damage before settlement.");
            string lastHitScreen = snapshot("ChessTowerLastHit");
            foreach (var item in WaitForScreen(lethal)) yield return item;
            foreach (var item in WaitForScreen(lastHitScreen)) yield return item;
            double resultDeadline = Time.realtimeSinceStartupAsDouble + 5;
            while (!Sheet() && Time.realtimeSinceStartupAsDouble < resultDeadline) yield return null;
            require(Sheet() && Time.unscaledTimeAsDouble - impactAt >= 1.49 && !Floating() && !lastBadge.gameObject.activeSelf,
                "Tower victory must follow the full 1.5-second impact interval.");
            yield return new WaitForSecondsRealtime(.75f);
            foreach (var item in WaitForScreen(snapshot("ChessTowerVictory"))) yield return item;
            require(view.TryBack() && returns == 2, "Return exactly once after the tower victory.");
            view.Hide();
            require(!view.TryBack() && returns == 2, "Dismissed victory consumed a second Escape.");
            Show(board);
            yield return null;
            require(Sheet() && Silent() && !Has("BulletBlue") && !Has("Die_Red"),
                "Resuming the victory sheet replayed a tower kill.");
            view.Hide();

            board = new LegacyCareerChessBoard(new Random(1729), Gank(false, true));
            Show(board);
            while (!board.IsComplete) yield return null;
            require(Silent() && !Floating(), "Quick pass replayed combat effects.");
            foreach (var item in WaitForScreen(snapshot("ChessQuick"))) yield return item;
            var crowd = button("Finish Player Career Chess Encounter").transform.parent.GetComponent<AudioSource>();
            string cue = board.Outcome.WinnerSide == 0 ? "UI_战斗胜利欢呼" : "UI_战斗失败倒彩";
            require(crowd.clip.name == cue && crowd.isPlaying &&
                Mathf.Approximately(crowd.volume, LegacyTitleSettingsView.EffectVolume),
                "Quick play should start the result cue at the configured effect volume.");
            int sample = crowd.timeSamples;
            Show(board);
            require(crowd.timeSamples >= sample, "Redrawing the same result must not restart the crowd.");
            view.Hide();
            require(!crowd.isPlaying, "Leaving the board must stop the result cue.");
            // Keep the attack unchanged when removing the burst effect, then change the skill as well.
            string burstDamage = null;
            var effectHeading = techniqueHint.Find("ContentEffectName/Name").GetComponent<Text>();
            var attackDamage = techniqueHint.Find("ContentDesc/Desc").GetComponent<Text>();
            foreach (string mode in new[] { "Burst", "NoBurst", "Normal" })
            {
                commandSample = mode;
                board = new LegacyCareerChessBoard(new Random(1729), Gank(true));
                Show(board);
                foreach (var step in AwaitActorCard()) yield return step;
                var row = button("Player Career Chess Attack");
                Canvas.ForceUpdateCanvases();
                var commandFrame = board.Capture();
                CheckOverheadAttacks(commandFrame);
                CheckChessAttack(row.transform, commandFrame.ActivePiece.Participant.Combat, require);
                require(commandFrame.ActivePiece.Participant.Combat.AttackSkillId == (mode == "Normal" ? 901u : 101u) &&
                    board.InspectAttack(commandFrame.ActiveIndex).Power > 0, "Compare the same physical attacker at nonzero power.");
                var hover = CommandPointer(row.gameObject);
                ExecuteEvents.Execute(row.gameObject, hover, ExecuteEvents.pointerEnterHandler);
                yield return null;
                require(attackDamage.isActiveAndEnabled && attackDamage.text.Contains(" × "), "Show the actual attack formula.");
                if (mode == "Burst")
                {
                    burstDamage = attackDamage.text;
                    require(effectHeading.isActiveAndEnabled && effectHeading.text.Contains(
                            LegacyPlayerCareer.ResearchRules.effects.Single(item => item.id == 40402012).DisplayName) &&
                        condition.isActiveAndEnabled && condition.cachedTextGenerator.characterCountVisible >= condition.text.Length &&
                        condition.text.Contains(LegacyTitleGameSettings.Localize("进入爆发状态", "Triggers burst in simulated matches")) &&
                        condition.text.Contains(LegacyTitleGameSettings.Localize("攻击倍率不变", "attack multiplier stays the same")),
                        "Explain the simulation effect and the unchanged chess multiplier on the marked attack.");
                    foreach (var item in WaitForScreen(snapshot("ChessBurstHint"))) yield return item;
                }
                else
                    require(!effectHeading.isActiveAndEnabled && !condition.isActiveAndEnabled &&
                        (mode != "NoBurst" || attackDamage.text == burstDamage),
                        "Unequipping Dual Nature must remove its hint without changing the same attack's damage.");
                ExecuteEvents.Execute(row.gameObject, hover, ExecuteEvents.pointerExitHandler);
                Command("Attack");
                yield return null;
                CheckChessSelection(row.transform, require);
                var actingPiece = board.Capture().ActivePiece;
                CheckCircle("Original Chess Cast Range", actingPiece.Location, actingPiece.Participant.Combat.AttackRange);
                foreach (var item in WaitForScreen(snapshot("ChessCommand" + mode))) yield return item;
                Command("Wait");
                view.Hide();
            }
            Debug.Log($"Standalone chess effects passed: impact, talent, both resets, tower, retreat and quick pass. AudioSource={audioPlayed}.");
        }
    }
}
#endif
