using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed class LegacyCareerChessView
    {
        private enum Selection { Move, Attack, Talent }

        private static readonly string[] Positions = { "上单", "打野", "中单", "射手", "辅助" };
        private readonly RectTransform root, viewport, progress, healthContainer;
        private readonly RectTransform turnBadge;
        private readonly GameObject actionPanel;
        private readonly Button move, attack, talent, undo, wait, finish, save;
        private readonly Text talentName, talentCost;
        private readonly Image talentIcon;
        private LegacyCareerChessTalentUse lastTalent;
        private readonly Text teams, turn, lastAction;
        private readonly LegacyCareerChessStage stage;
        private readonly RectTransform[] healthBars = new RectTransform[10], speedMarkers = new RectTransform[10];
        private readonly Image[] healthFill = new Image[10];
        private readonly Text[] healthLabels = new Text[10];
        private LegacyCareerChessBoard board;
        private LegacyCareerChessFrame frame;
        private IReadOnlyList<Vector2Int> targets = Array.Empty<Vector2Int>();
        private string[] teamNames;
        private Func<int, int, string> memberName;
        private Action onChanged, onSave;
        private float nextAutoAt, actionClockElapsed;
        private Selection selection;
        private Vector2Int? hovered;

        internal LegacyCareerChessView(Transform parent, Font font, Action close)
        {
            root = Rect("Original Player Career Chess", parent, Vector2.zero, Vector2.one);
            viewport = Rect("Player Career Chess Viewport", root, Vector2.zero, Vector2.one);
            var image = viewport.gameObject.AddComponent<RawImage>();
            stage = new LegacyCareerChessStage();
            image.texture = stage.Texture;
            var driver = viewport.gameObject.AddComponent<LegacyCareerChessViewDriver>();
            driver.Bind(Tick, OnCellClick, OnCellHover, stage.Dispose);

            var hud = (RectTransform)Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/Chess/hud"),
                root, false).transform;
            hud.name = "Original Career Chess HUD";
            hud.anchorMin = Vector2.zero;
            hud.anchorMax = Vector2.one;
            hud.offsetMin = hud.offsetMax = Vector2.zero;
            foreach (var element in hud.GetComponentsInChildren<Transform>(true))
                element.gameObject.layer = parent.gameObject.layer;

            healthContainer = (RectTransform)hud.Find("HeroHud");
            progress = (RectTransform)hud.Find("ActionProgress/Progress");
            var healthTemplate = (RectTransform)healthContainer.Find("Item");
            var actionTemplate = (RectTransform)progress.Find("Item");
            for (int index = 0; index < healthBars.Length; index++)
            {
                var health = index == 0 ? healthTemplate : Object.Instantiate(healthTemplate, healthContainer, false);
                var action = index == 0 ? actionTemplate : Object.Instantiate(actionTemplate, progress, false);
                health.name = $"Career Chess Health {index}";
                action.name = $"Career Chess Action Gauge {index}";
                healthBars[index] = health;
                speedMarkers[index] = action;
            }
            for (int index = 0; index < healthBars.Length; index++)
            {
                var health = healthBars[index];
                var fill = health.Find("HP/value").GetComponent<Image>();
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.fillOrigin = 0;
                healthFill[index] = fill;
                healthLabels[index] = Label($"Career Chess Health Value {index}", health, font, "", 13,
                    new Vector2(-.18f, .92f), new Vector2(1.18f, 1.70f));
                speedMarkers[index].Find("attack").gameObject.SetActive(false);
            }
            foreach (var graphic in hud.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;

            turnBadge = (RectTransform)hud.Find("Turn");
            turn = turnBadge.Find("Text").GetComponent<Text>();
            turn.name = "Player Career Chess Turn";
            turn.supportRichText = false;
            actionPanel = hud.Find("Operate").gameObject;
            var operate = (RectTransform)actionPanel.transform;
            operate.anchoredPosition = Vector2.zero;
            var buttons = operate.Find("Buttons");
            move = Wire("Button_Move", "Player Career Chess Move", "移动", () => Choose(Selection.Move));
            attack = Wire("Button_Attack", "Player Career Chess Attack", "普攻", () => Choose(Selection.Attack));
            var originalTalent = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Chess/talent_button", buttons,
                "Player Career Chess Talent", font);
            originalTalent.transform.SetSiblingIndex(attack.transform.GetSiblingIndex() + 1);
            talent = originalTalent.GetComponent<Button>();
            talentName = originalTalent.transform.Find("Text_NAME").GetComponent<Text>();
            talentCost = originalTalent.transform.Find("Text_SP").GetComponent<Text>();
            talentIcon = originalTalent.transform.Find("icon").GetComponent<Image>();
            talent.targetGraphic = originalTalent.transform.Find("Image").GetComponent<Image>();
            talent.targetGraphic.raycastTarget = true;
            talent.onClick.AddListener(() => Choose(Selection.Talent));
            HideNode(talent.transform, "Red", "Text_None", "Mark", "Lock");
            wait = Wire("Button_Wait", "Player Career Chess Wait", "待机", () => Run(() => board.EndTurn()));
            undo = Wire("Button_Undo", "Player Career Chess Undo", "撤销", () => Run(() => board.TryUndoMove()));
            HideNode(move.transform, "Red", "Text_SP", "Lock");
            HideNode(attack.transform, "Red", "Text_SP", "Text_None", "Mark", "Lock");
            finish = AddButton("Finish Player Career Chess Encounter", root, font, "返回比赛",
                new Vector2(.76f, .05f), new Vector2(.94f, .113f), () =>
                {
                    if (board?.Outcome != null)
                        close();
                });
            save = AddButton("Save Player Career Chess Progress", root, font, "保存并返回",
                new Vector2(.035f, .05f), new Vector2(.23f, .113f), () => onSave?.Invoke());
            save.gameObject.SetActive(false);
            teams = Label("Player Career Chess Teams", root, font, "", 23, new Vector2(.27f, .928f), new Vector2(.73f, .982f));
            teams.supportRichText = false;
            lastAction = Label("Player Career Chess Action", turnBadge, font, "", 22, new Vector2(-.34f, -.90f), new Vector2(1.34f, -.12f));
            lastAction.supportRichText = false;
            foreach (var element in root.GetComponentsInChildren<Transform>(true))
                element.gameObject.layer = parent.gameObject.layer;
            Hide();

            Button Wire(string key, string name, string caption, UnityEngine.Events.UnityAction update)
            {
                var item = buttons.Find(key);
                var button = item.GetComponent<Button>();
                item.name = name;
                item.gameObject.SetActive(true);
                var hit = item.GetComponent<Image>();
                hit.enabled = true;
                hit.raycastTarget = true;
                if (hit.color.a < .01f)
                    hit.color = new Color(1f, 1f, 1f, .012f);
                var label = item.Find("Text_NAME")?.GetComponent<Text>() ??
                    Label(name + " Label", item, font, caption, 17, new Vector2(-.2f, -.43f), new Vector2(1.2f, -.04f));
                label.gameObject.SetActive(true);
                label.text = caption;
                label.raycastTarget = false;
                button.onClick.AddListener(update);
                return button;
            }
        }

        internal bool IsVisible => root.gameObject.activeInHierarchy;

        internal void Show(LegacyCareerChessBoard current, string blueName, string redName,
            Func<int, int, string> memberName = null, Action onChanged = null, Func<int, int, bool> controlsMember = null)
        {
            if (current == null)
                throw new ArgumentNullException(nameof(current));
            var initial = current.Capture();
            if (controlsMember != null && initial.Pieces.Any(piece =>
                controlsMember(piece.Side, piece.Participant.MemberId) != piece.Participant.IsManual))
                throw new ArgumentException("The view and chess board must agree on manually controlled participants.", nameof(controlsMember));
            this.memberName = memberName;
            this.onChanged = onChanged;
            teamNames = new[] { blueName, redName };
            bool changedBoard = board != current;
            board = current;
            frame = initial;
            if (changedBoard)
            {
                stage.Build(frame);
                selection = Selection.Move;
                hovered = null;
                nextAutoAt = Time.unscaledTime + .35f;
                actionClockElapsed = 0f;
                lastAction.text = "";
                lastTalent = null;
            }
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            stage.SetVisible(true);
            teams.text = $"{blueName}    vs    {redName}";
            RenderFrame();
            RefreshTargets();
        }

        internal void SetSaveAction(Action action)
        {
            onSave = action;
            save.gameObject.SetActive(action != null);
        }

        internal void Hide()
        {
            root.gameObject.SetActive(false);
            stage.SetVisible(false);
        }

        private void Tick(float seconds)
        {
            if (board == null || board.Outcome != null)
                return;
            var active = frame.ActivePiece;
            if (active == null)
            {
                // The simulation can suspend an actor pass for an input. Always give
                // each pass the same step so render cadence cannot change turn order.
                actionClockElapsed += seconds;
                if (actionClockElapsed < LegacyCareerChessBoard.ActionClockStepSeconds)
                    return;

                bool started = false;
                while (actionClockElapsed >= LegacyCareerChessBoard.ActionClockStepSeconds && !started && board.Outcome == null)
                {
                    actionClockElapsed -= LegacyCareerChessBoard.ActionClockStepSeconds;
                    started = board.Advance(LegacyCareerChessBoard.ActionClockStepSeconds);
                }
                frame = board.Capture();
                if (started)
                {
                    actionClockElapsed = 0f;
                    selection = Selection.Move;
                    hovered = null;
                    nextAutoAt = Time.unscaledTime + .35f;
                    RefreshTargets();
                }
                RenderFrame();
            }
            else if (!active.Participant.IsManual && Time.unscaledTime >= nextAutoAt)
            {
                nextAutoAt = Time.unscaledTime + .35f;
                Run(() => board.TryAutoTurn());
            }
        }

        private void Choose(Selection next)
        {
            selection = next;
            hovered = null;
            RefreshTargets();
            RenderControls();
        }

        private void OnCellClick(Vector2 view)
        {
            if (frame.ActivePiece?.Participant.IsManual != true || !ReadTarget(view, out var cell))
                return;
            if (selection == Selection.Talent)
                Run(() => board.TryUseTalent(cell));
            else if (selection == Selection.Attack)
                Run(() => board.TryAttack(cell));
            else
                Run(() => board.TryMove(cell));
        }

        private void OnCellHover(Vector2? view)
        {
            if (frame?.ActivePiece?.Participant.IsManual != true || selection != Selection.Move)
                return;
            Vector2Int? cell = view.HasValue && ReadTarget(view.Value, out var target) ? target : (Vector2Int?)null;
            if (cell == hovered)
                return;
            hovered = cell;
            stage.Highlight(targets, false, cell.HasValue ? board.GetMovePath(cell.Value) : null);
        }

        private bool ReadTarget(Vector2 view, out Vector2Int cell)
        {
            if (stage.TryPick(view, out cell) && targets.Contains(cell))
                return true;
            if (selection != Selection.Move)
                foreach (var target in targets)
                {
                    Vector2 icon = stage.Viewport(target, .58f);
                    if (Mathf.Abs(view.x - icon.x) <= .025f && Mathf.Abs(view.y - icon.y) <= .045f)
                    {
                        cell = target;
                        return true;
                    }
                }
            return false;
        }

        private bool Run(Func<bool> change)
        {
            if (!change())
                return false;
            frame = board.Capture();
            selection = Selection.Move;
            hovered = null;
            var hit = board.LastAttack;
            if (board.LastTalent is { } used && !ReferenceEquals(lastTalent, used))
            {
                lastTalent = used;
                var source = LegacyPlayerCareerDraftRules.QualifierTalent(used.TalentId);
                var actor = frame.Pieces.First(piece => piece.Side == used.Side && piece.Participant.Position == used.Position);
                string caster = memberName?.Invoke(used.Side, actor.Participant.MemberId) ?? Positions[used.Position];
                lastAction.text = $"{teamNames[used.Side]}{caster} · {source?.name ?? "天赋"}  精神 -{used.SpiritCost}";
            }
            else if (hit != null)
            {
                string attacker = hit.IsTower ? "防御塔" : Positions[hit.AttackerSlot];
                string damage = hit.Damage > 0 ? $"-{hit.Damage:0}" : "未命中";
                lastAction.text = $"{teamNames[hit.AttackerSide]}{attacker} → " +
                    $"{teamNames[hit.TargetSide]}{Positions[hit.TargetSlot]}  {damage}";
            }
            RenderFrame();
            RefreshTargets();
            onChanged?.Invoke();
            return true;
        }

        private void RefreshTargets()
        {
            targets = frame.ActivePiece?.Participant.IsManual != true ? Array.Empty<Vector2Int>() : selection switch
            {
                Selection.Attack => board.GetLegalAttackTargets(),
                Selection.Talent => board.GetLegalTalentTargets(),
                _ => board.GetLegalMoves()
            };
            stage.Highlight(targets, selection != Selection.Move);
        }

        private void RenderFrame()
        {
            stage.RenderPieces(frame, piece => piece.IsAlive);
            for (int index = 0; index < healthBars.Length; index++)
            {
                bool shown = index < frame.Pieces.Count && frame.Pieces[index].IsAlive;
                var bar = healthBars[index];
                var marker = speedMarkers[index];
                bar.gameObject.SetActive(shown);
                marker.gameObject.SetActive(shown);
                if (!shown)
                    continue;
                var piece = frame.Pieces[index];
                var point = stage.Viewport(piece.Location, 1.19f);
                bar.anchorMin = bar.anchorMax = point;
                bar.anchoredPosition = Vector2.zero;
                float value = Mathf.Clamp01(piece.Health / piece.MaximumHealth);
                healthFill[index].fillAmount = value;
                healthFill[index].color = piece.Side == 0 ? new Color32(66, 158, 38, 255) : new Color32(196, 32, 0, 255);
                healthLabels[index].text = $"{piece.Health:0}/{piece.MaximumHealth:0}";
                float action = Mathf.Clamp01((piece.ActionValue + 25f) / 125f);
                marker.anchorMin = marker.anchorMax = new Vector2(action, .5f);
                marker.anchoredPosition = Vector2.zero;
                var blue = marker.Find("blue");
                var red = marker.Find("red");
                blue.gameObject.SetActive(piece.Side == 0);
                red.gameObject.SetActive(piece.Side == 1);
                (piece.Side == 0 ? blue : red).Find("position/Text").GetComponent<Text>().text = Positions[piece.Participant.Position];
                var icon = marker.Find("heroIcon").GetComponent<Image>();
                icon.sprite = stage.Hero(piece.Participant.HeroId);
                icon.preserveAspect = true;
            }
            RenderControls();
        }

        private void RenderControls()
        {
            var active = frame.ActivePiece;
            bool complete = board.Outcome != null;
            save.interactable = !complete;
            bool manual = !complete && active?.Participant.IsManual == true;
            actionPanel.SetActive(manual);
            if (manual)
            {
                move.interactable = board.GetLegalMoves().Count > 0;
                attack.interactable = board.CanFight && board.GetLegalAttackTargets().Count > 0;
                var source = LegacyPlayerCareerDraftRules.QualifierTalent(board.ActiveTalentId);
                talent.gameObject.SetActive(source != null);
                if (source != null)
                {
                    talentName.text = source.name;
                    talentCost.text = board.ActiveTalentCost.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    talentIcon.sprite = Resources.Load<Sprite>(source.icon);
                    talent.interactable = board.GetLegalTalentTargets().Count > 0;
                    talentCost.color = active.Spirit >= board.ActiveTalentCost ? new Color32(255, 207, 57, 255) : Color.red;
                }
                undo.interactable = board.CanUndoMove;
                wait.interactable = true;
            }
            finish.gameObject.SetActive(complete);
            turnBadge.gameObject.SetActive(true);
            if (complete)
                turn.text = frame.WinnerSide is int victor ? $"{teamNames[victor]} 获胜" : "遭遇战结束";
            else if (active == null)
                turn.text = "行动条积蓄中";
            else
            {
                string player = memberName?.Invoke(active.Side, active.Participant.MemberId) ?? Positions[active.Participant.Position];
                string original = active.Side == 1 ? "对方回合" :
                    active.Participant.MemberId == 0 ? "轮到你了" : "友方回合";
                turn.text = $"{original}  ·  {player}";
            }
        }

        private static void HideNode(Transform parent, params string[] nodes)
        {
            foreach (var name in nodes)
                parent.Find(name)?.gameObject.SetActive(false);
        }

        internal Vector2 CellViewport(Vector2Int cell) => stage.Viewport(cell, .02f);
    }
}
