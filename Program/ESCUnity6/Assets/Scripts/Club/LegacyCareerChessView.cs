using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Object = UnityEngine.Object;
using EffectSource = ESportsClub.Simulation.LegacyCareerChessBoard.EffectSource;
using EffectKind = ESportsClub.Simulation.LegacyCareerChessBoard.TalentBuffKind;
using PreviewKind = ESportsClub.Simulation.LegacyCareerChessBoard.PreviewKind;
using TalentTarget = ESportsClub.Simulation.LegacyCareerChessBoard.TalentTarget;
using Combatants = ESportsClub.Club.LegacyPlayerCareerHeroCatalogView.Combatants;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyCareerChessView
    {
        internal static string AbilityLabel(int ability) =>
            ability switch
            {
                0 => Localize("生命", "HP"), 1 => Localize("物攻", "AD"), 2 => Localize("魔攻", "AP"),
                3 => Localize("护甲", "Armor"), 4 => Localize("魔抗", "Magic resist"),
                5 => Localize("物穿", "Armor pen."), 6 => Localize("法穿", "Magic pen."),
                _ => Localize($"属性 {ability}", $"Attribute {ability}")
            };

        internal static string Bonus(int ability, float value)
        {
            if (ability == 6 && value > 1)
                return Localize("法穿达到上限 100%", "Magic pen. capped at 100%");
            return AbilityLabel(ability) + " " + value.ToString(ability is 5 or 6 ? "+0.#%;-0.#%;0%" : "+0.##;-0.##;0");
        }

        private enum Selection { Move, Attack, Talent }

        private static readonly string[] ChinesePositions = { "上单", "打野", "中单", "射手", "辅助" };
        private static string[] Positions => LegacyMobaEnglish.LaneNames(ChinesePositions);
        private readonly Action refreshCaptions;
        private readonly RectTransform root, viewport, progress, healthContainer;
        private readonly RectTransform turnBadge, commandRow;
        private readonly CanvasGroup commandInput;
        private readonly Image progressEnd;
        private readonly GameObject actionPanel, moveLock;
        private readonly Button move, attack, talent, undo, wait, finish, save, retreat;
        private readonly Text retreatHint, retreatCaption, detail;
        private readonly Button exitMove;
        private readonly RectTransform towerMarker;
        private readonly Sprite[] towerIcons;
        private readonly Button towerTarget;
        private readonly Text towerCaption;
        private readonly Button rotateView, resetView;
        private readonly Text dangerHint, exitCaption;
        private Vector2Int? suggestedExit;
        private readonly bool ladder;
        private readonly Text talentName, talentCost, talentEmpty;
        private readonly Image talentIcon, attackIcon;
        private readonly Text attackName;
        private readonly RectTransform commandSelection;
        private readonly GameObject attackMark;
        private readonly float attackRight;
        private uint displayedAttack = uint.MaxValue;
        private bool attackLanguage;
        private LegacyCareerChessTalentUse lastTalent, chargingTalent;
        internal bool ChargingTalent => chargingTalent != null;
        private LegacyCareerChessAttack lastAttack;
        private readonly Text teams, turn, lastAction, targetHint;
        private readonly CanvasGroup openingBanner;
        private readonly Text openingCaption;
        private float openingRemaining;
        private readonly LegacyCareerChessStage stage;
        private readonly LegacyCareerChessPopText popText;
        private readonly Roster roster;
        private LegacyPlayerCareer career;
        private bool replay;
        internal void SetCareer(LegacyPlayerCareer source, bool replay = false)
        {
            career = source;
            this.replay = replay;
        }
        private readonly Results results;
        private float pausedAt;
        private readonly RectTransform[] healthBars = new RectTransform[10], speedMarkers = new RectTransform[10];
        private readonly GaugeHit[] gaugeHits = new GaugeHit[10];
        private readonly Image[] healthFill = new Image[10];
        private readonly Text[] healthLabels = new Text[10];
        private LegacyCareerChessBoard board;
        private LegacyCareerChessFrame frame;
        private IReadOnlyList<Vector2Int> targets = Array.Empty<Vector2Int>();
        private IReadOnlyList<Vector2Int> moveWarnings = Array.Empty<Vector2Int>();
        private string[] teamNames;
        private Func<int, int, string> memberName;
        private Action onChanged, onSave;
        private float nextAutoAt, actionClockElapsed;
        // ShowOperate slides in the current player's card over half a second even on AI turns.
        // Leave it available for inspection before committing the automatic command.
        private float AutoTurnDelay => replay || board.QuickPass ? .35f : 1f;
        private LegacyCareerChessPiece CurrentActor => board.QuickPass || board.IsComplete ? null : frame.ActivePiece;
        private const float ResultDelay = 1.5f, RetreatFade = 1f;
        private float resultRemaining;
        private bool Retreating => resultRemaining > 0 && board.Outcome?.AttackerEscaped == true;
        private Selection selection;
        private Vector2Int? hovered;
        private Vector2? pointer;

        internal LegacyCareerChessView(Transform parent, Font font, Action close)
            : this(parent, font, close, false) { }

        internal LegacyCareerChessView(Transform parent, Font font, Action close, bool ladder)
        {
            this.ladder = ladder;
            root = Rect("Original Player Career Chess", parent, Vector2.zero, Vector2.one);
            viewport = Rect("Player Career Chess Viewport", root, Vector2.zero, Vector2.one);
            var image = viewport.gameObject.AddComponent<RawImage>();
            var hud = (RectTransform)Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/Chess/hud"),
                root, false).transform;
            // bg_white_yuanjiao is shared by the original turn gauge and ground overlay.
            var ground = hud.Find("ActionProgress/Progress/Item/blue/position").GetComponent<Image>().sprite;
            stage = new LegacyCareerChessStage(ground);
            var fade = Rect("Original Chess Edge Fade", viewport, Vector2.zero, Vector2.one)
                .gameObject.AddComponent<RawImage>();
            fade.texture = stage.EdgeFade;
            fade.raycastTarget = false;
            popText = new LegacyCareerChessPopText(viewport, font, stage);
            image.texture = stage.Texture;
            var driver = viewport.gameObject.AddComponent<LegacyCareerChessViewDriver>();
            driver.Bind(Tick, OnCellClick, OnCellHover, stage.Dispose, InspectParticipant, AdjustView);

            hud.name = "Original Career Chess HUD";
            hud.anchorMin = Vector2.zero;
            hud.anchorMax = Vector2.one;
            hud.offsetMin = hud.offsetMax = Vector2.zero;
            foreach (var element in hud.GetComponentsInChildren<Transform>(true))
                element.gameObject.layer = parent.gameObject.layer;

            healthContainer = (RectTransform)hud.Find("HeroHud");
            progress = (RectTransform)hud.Find("ActionProgress/Progress");
            progressEnd = progress.Find("End").GetComponent<Image>();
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
                healthLabels[index] = Label($"Career Chess Health Value {index}", health, font, "", 15,
                    new Vector2(-.18f, .92f), new Vector2(1.18f, 2.30f));
                var outline = healthLabels[index].gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0, 0, 0, .96f);
                outline.effectDistance = new Vector2(1.1f, -1.1f);
                gaugeHits[index] = new GaugeHit(speedMarkers[index]);
            }
            towerMarker = Object.Instantiate(actionTemplate, progress, false);
            towerMarker.name = "Career Chess Tower Gauge";
            for (int i = 0; i < gaugeValues.Length; i++)
            {
                var marker = i == speedMarkers.Length ? towerMarker : speedMarkers[i];
                var value = Label("Career Chess Gauge Value", marker, font, "", 15,
                    new Vector2(0, .34f), new Vector2(1, .66f));
                value.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, .95f);
                value.gameObject.SetActive(false);
                gaugeValues[i] = value;
            }
            var atlas = Resources.LoadAll<Sprite>("PlayerCareer/CareerUI2");
            var tip = atlas.Single(sprite => sprite.name == "bg_12");
            var enemyTip = atlas.Single(sprite => sprite.name == "icon_attack3");
            var allyTip = atlas.Single(sprite => sprite.name == "icon_znegyi");
            for (int i = 0; i < targetTips.Length; i++)
                targetTips[i] = new TargetTip(healthBars[i], tip, enemyTip, allyTip);
            effectIcons = atlas.Where(sprite => sprite.name.StartsWith("buff_", StringComparison.Ordinal))
                .ToDictionary(sprite => sprite.name);
            effectStrip = Resources.Load<RectTransform>("PlayerCareer/Chess/hero_effects");
            towerIcons = new[] { atlas.Single(s => s.name == "icon_tower1"), atlas.Single(s => s.name == "icon_tower2") };
            foreach (var graphic in hud.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;

            turnBadge = (RectTransform)hud.Find("Turn");
            turnBadge.anchorMin = turnBadge.anchorMax = new Vector2(.5f, 0);
            turnBadge.anchoredPosition = new Vector2(0, TurnRestY);
            turn = turnBadge.Find("Text").GetComponent<Text>();
            turn.name = "Player Career Chess Turn";
            turn.supportRichText = false;
            actionPanel = hud.Find("Operate").gameObject;
            commandRow = (RectTransform)actionPanel.transform;
            commandInput = actionPanel.AddComponent<CanvasGroup>();
            // The imported button row is offset from the centre of a 1080-high canvas.
            commandRow.anchorMin = commandRow.anchorMax = new Vector2(.5f, 0);
            commandRow.anchoredPosition = new Vector2(0, 540);
            var buttons = commandRow.Find("Buttons");
            commandSelection = (RectTransform)buttons.Find("Select");
            move = Wire("Button_Move", "Player Career Chess Move", "移动", () => Choose(Selection.Move));
            // Leave dynamic skill names out of the static caption refresh on re-entry.
            attack = Wire("Button_Attack", "Player Career Chess Attack", null, () => Choose(Selection.Attack));
            var originalTalent = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Chess/talent_button", buttons,
                "Player Career Chess Talent", font);
            originalTalent.transform.SetSiblingIndex(attack.transform.GetSiblingIndex() + 1);
            talent = originalTalent.GetComponent<Button>();
            talentEmpty = originalTalent.transform.Find("Text_None").GetComponent<Text>();
            talentName = originalTalent.transform.Find("Text_NAME").GetComponent<Text>();
            talentName.resizeTextForBestFit = true;
            talentName.resizeTextMinSize = 12;
            talentName.resizeTextMaxSize = 18;
            talentCost = originalTalent.transform.Find("Text_SP").GetComponent<Text>();
            talentIcon = originalTalent.transform.Find("icon").GetComponent<Image>();
            talent.targetGraphic = originalTalent.transform.Find("Image").GetComponent<Image>();
            talent.targetGraphic.raycastTarget = true;
            talent.onClick.AddListener(() => Choose(Selection.Talent));
            HideNode(talent.transform, "Red", "Mark", "Lock");
            wait = Wire("Button_Wait", "Player Career Chess Wait", null, () => Run(() => board.EndTurn()));
            undo = Wire("Button_Undo", "Player Career Chess Undo", null, () => Run(() => board.TryUndoMove()));
            HideNode(move.transform, "Red", "Text_SP");
            moveLock = move.transform.Find("Lock").gameObject;
            HideNode(attack.transform, "Red", "Text_SP", "Text_None", "Lock");
            attackName = attack.transform.Find("Text_NAME").GetComponent<Text>();
            attackName.resizeTextForBestFit = true;
            attackName.resizeTextMinSize = 12;
            attackName.resizeTextMaxSize = 18;
            attackName.horizontalOverflow = HorizontalWrapMode.Wrap;
            attackRight = attackName.rectTransform.offsetMax.x;
            attackIcon = attack.transform.Find("icon").GetComponent<Image>();
            attackIcon.raycastTarget = false;
            attackMark = attack.transform.Find("Mark").gameObject;
            attackMark.GetComponent<Image>().raycastTarget = false;
            save = ViewButton("Save Player Career Chess Progress", font, "保存并返回",
                new Vector2(.025f, .696f), new Vector2(.15f, .752f), () => onSave?.Invoke());
            save.gameObject.SetActive(false);
            actorCard = new ParticipantCard(this, font, false);
            targetCard = new ParticipantCard(this, font, true);
            retreat = LoadCommand("retreat", "Player Career Chess Retreat", font, () =>
            {
                LegacyTitleSettingsView.PlayClick();
                Retreat();
            });
            Place(retreat.transform, .624f, .015f, .719f, .08f);
            Place(retreat.transform.Find("Image"), .04f, .2f, .29f, .8f);
            Place(retreat.transform.Find("Text"), .3f, 0, 1, 1);
            retreatCaption = retreat.GetComponentInChildren<Text>(true);
            exitMove = ViewButton("Player Career Chess Exit Move", font, "",
                new Vector2(.084f, .824f), new Vector2(.205f, .875f), MoveToSafety);
            exitCaption = exitMove.GetComponentInChildren<Text>(true);
            dangerHint = PanelText("Player Career Chess Danger Hint",
                new Vector2(.211f, .802f), new Vector2(.819f, .881f));
            retreatHint = PanelText("Player Career Chess Retreat Hint",
                new Vector2(.612f, .094f), new Vector2(.726f, .147f));
            skillPanel = (RectTransform)LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Chess/skill_window",
                root, "Original Chess Skill", font).transform;
            // Keep the original detail window over the actor card, clear of the central tiles.
            skillPanel.anchorMin = skillPanel.anchorMax = skillPanel.pivot = Vector2.zero;
            skillPanel.anchoredPosition = new Vector2(32, 344);
            skillPanel.GetComponent<VerticalLayoutGroup>().enabled = false;
            foreach (var fit in skillPanel.GetComponentsInChildren<ContentSizeFitter>(true))
                fit.enabled = false;
            foreach (var graphic in skillPanel.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            skillTitle = skillPanel.Find("ContentName/Name").GetComponent<Text>();
            detail = skillPanel.Find("ContentDesc/Desc").GetComponent<Text>();
            effectTitle = skillPanel.Find("ContentEffectName/Name").GetComponent<Text>();
            effectDetail = skillPanel.Find("ContentEffectDesc/Desc").GetComponent<Text>();
            skillPanel.gameObject.SetActive(false);
            BindHint(move, () =>
            {
                if (moveLock.activeInHierarchy)
                    ShowActionHint(Localize("移动被封锁至本回合结束。攻击和天赋不受影响。",
                        "Movement is locked until this turn ends. Attacks and talents are unaffected."),
                        Localize("无法移动", "Cannot move"));
            });
            BindHint(attack, () => ShowSkillHint(Selection.Attack));
            BindHint(talent, () => ShowSkillHint(Selection.Talent));
            BindHint(wait, () => ShowActionHint(Localize("待机：结束当前棋子的行动。", "Wait to end this unit's turn.")));
            BindHint(undo, () => ShowActionHint(board.CanUndoMove ?
                Localize("撤销移动，回到出发格。", "Undo the move and return to the starting tile.") :
                Localize("当前没有可撤销的移动。", "There is no move to undo.")));
            teams = Label("Player Career Chess Teams", root, font, "", 23, new Vector2(.24f, .829f), new Vector2(.76f, .878f));
            teams.supportRichText = false;
            teams.resizeTextForBestFit = true;
            teams.resizeTextMinSize = 14;
            teams.resizeTextMaxSize = 23;
            // MobaWarChess/Advantage shares this strip with the team names in the migrated HUD.
            var opening = Rect("Original Chess Advantage", root, new Vector2(.5f, .5f), new Vector2(.5f, .5f));
            opening.anchoredPosition = new Vector2(0, 350.71f);
            opening.sizeDelta = new Vector2(636.8f, 74.05f);
            var backdrop = opening.gameObject.AddComponent<Image>();
            backdrop.sprite = Resources.LoadAll<Sprite>("PlayerCareer/CareerUI").Single(sprite => sprite.name == "bg_jianbian2");
            backdrop.raycastTarget = false;
            openingBanner = opening.gameObject.AddComponent<CanvasGroup>();
            openingBanner.blocksRaycasts = false;
            openingCaption = Label("Original Chess Opening", opening, font, "", 40, Vector2.zero, Vector2.one);
            openingCaption.rectTransform.anchoredPosition = new Vector2(0, -4);
            // Keep hit reports and targeting prompts readable while Turn bounces into place.
            var commandCaption = Rect("Career Chess Command Caption", hud, turnBadge.anchorMin, turnBadge.anchorMax);
            commandCaption.anchoredPosition = turnBadge.anchoredPosition;
            commandCaption.sizeDelta = turnBadge.sizeDelta;
            lastAction = Label("Player Career Chess Action", commandCaption, font, "", 22, new Vector2(-.34f, -.90f), new Vector2(1.34f, -.12f));
            lastAction.supportRichText = false;
            targetHint = Label("Player Career Chess Target Hint", commandCaption, font, "", 21,
                lastAction.rectTransform.anchorMin, lastAction.rectTransform.anchorMax);
            targetHint.color = new Color32(255, 225, 123, 255);
            rotateView = LoadCommand("change_view", "Player Career Chess Rotate", font, () => SelectView(fullBoard: false));
            Place(rotateView.transform, .029f, .887f, .077f, .927f);
            Place(rotateView.transform.Find("icon"), .32f, .19f, .68f, .81f);
            rotateView.transform.Find("Text").gameObject.SetActive(false);
            BindHint(rotateView, ShowCameraHint);
            resetView = ViewButton("Player Career Chess Reset View", font, "",
                new Vector2(.83f, .824f), new Vector2(.931f, .875f), () => SelectView(fullBoard: true));
            BindHint(resetView, ShowCameraHint);
            towerTarget = ViewButton("Player Career Chess Tower Target", font, "",
                new Vector2(.83f, .673f), new Vector2(.975f, .754f), () => OpenRoster(board.TowerTargetIndex));
            towerCaption = towerTarget.GetComponentInChildren<Text>(true);
            towerCaption.resizeTextForBestFit = true;
            towerCaption.resizeTextMinSize = 11;
            towerCaption.resizeTextMaxSize = 19;
            results = new Results(this, font);
            finish = results.Back;
            LegacyPlayerCareerInterfaceAudio.Bind(finish);
            finish.onClick.AddListener(Finish);

            void Finish()
            {
                if (board?.Outcome != null && !roster.Open)
                    close();
            }

            help = LoadCommand("change_view", "Open Chess Tutorial", font, OpenTutorial);
            help.transform.Find("icon").gameObject.SetActive(false);
            Place(help.transform, .029f, .829f, .077f, .869f);
            Place(help.transform.Find("Text"), 0, 0, 1, 1);
            roster = new Roster(this, font);
            tutorial = CreateTutorial(font);
            refreshCaptions = BindCaptions(root.gameObject);
            foreach (var element in root.GetComponentsInChildren<Transform>(true))
                element.gameObject.layer = parent.gameObject.layer;
            Hide();

            Text PanelText(string name, Vector2 min, Vector2 max)
            {
                var panel = Rect(name + " Background", root, min, max);
                var background = panel.gameObject.AddComponent<Image>();
                background.color = new Color(.06f, .11f, .18f, .88f);
                background.raycastTarget = false;
                return Label(name, panel, font, "", 18, new Vector2(.025f, .04f), new Vector2(.975f, .96f));
            }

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
                // Wait and undo use the original icons above the command bar.
                if (item.Find("Text_NAME") is { } text)
                {
                    var label = text.GetComponent<Text>();
                    label.gameObject.SetActive(true);
                    label.text = caption;
                    label.raycastTarget = false;
                }
                button.onClick.AddListener(LegacyTitleSettingsView.PlayClick);
                button.onClick.AddListener(update);
                return button;
            }
        }

        internal bool IsVisible => root.gameObject.activeInHierarchy;

        // Extra board controls use the shipped BtnChangeView frame and its pressed/disabled states.
        private Button ViewButton(string name, Font font, string caption, Vector2 min, Vector2 max,
            UnityEngine.Events.UnityAction click)
        {
            var button = LoadCommand("change_view", name, font, click);
            Place(button.transform, min.x, min.y, max.x, max.y);
            button.transform.Find("icon").gameObject.SetActive(false);
            var text = button.transform.Find("Text").GetComponent<Text>();
            Place(text.transform, .03f, .035f, .97f, .965f);
            text.alignment = TextAnchor.MiddleCenter;
            text.text = caption;
            text.resizeTextMaxSize = 20;
            return button;
        }

        private void ShowCameraHint() => ShowActionHint(
            Localize("右键点击棋子查看资料\n右键拖动旋转 · 滚轮缩放\n拉近后跟随行动者",
                "Right-click a unit to inspect it.\nRight-drag to rotate.\nScroll to zoom.\nZoom in to follow the active unit."),
            Localize("战棋视角", "Battle camera"),
            Localize("固定视角", "Preset views"),
            Localize("转动90°或查看全盘时，\n会重置缩放。",
                "Rotate 90° or show the full board. Both reset the zoom."));

        private void BindHint(Button button, Action show)
        {
            var trigger = button.gameObject.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            enter.callback.AddListener(_ => show());
            exit.callback.AddListener(_ => skillPanel.gameObject.SetActive(false));
            trigger.triggers.Add(enter);
            trigger.triggers.Add(exit);
        }

        private void ShowSkillHint(Selection skill)
        {
            var active = frame?.ActivePiece;
            if (active?.Participant.IsManual != true || board.IsComplete || !board.CanFight)
                return;
            if (skill == Selection.Attack)
            {
                var info = AttackHint(board, frame.ActiveIndex, active.Participant.Combat);
                ShowActionHint(info.Description, info.Title, info.Effect, info.Notes);
                return;
            }
            if (talentEmpty.gameObject.activeSelf)
            {
                ShowActionHint(Localize("未装备天赋", "No talent equipped"), Localize("天赋", "Talent"));
                return;
            }
            int cost = board.ActiveTalentCost;
            string scope = TalentReachText(board.ActiveTalentTarget, board.ActiveTalentRange, board.ActiveTalentArea, "\n");
            string text = scope + "\n" +
                Localize($"精神消耗 {cost} · 当前 {Mathf.FloorToInt(active.Spirit)}",
                    $"Spirit cost {cost} · Available {Mathf.FloorToInt(active.Spirit)}");
            if (active.Spirit < cost)
                text += Localize("\n精神不足", "\nNot enough spirit");
            var notes = string.Join("\n", board.PreviewTalentEffects(frame.ActiveIndex, board.ActiveTalentId)
                .Select(effect => MemberPool.EffectLine(effect)));
            ShowActionHint(text, talentName.text, notes.Length == 0 ? null : Localize("技能效果", "Effects"), notes);
        }

        internal static string TalentReachText(TalentTarget? target, float? range, float area, string separator = " · ") =>
            target == TalentTarget.Self ? TalentScope(target) : TalentScope(target) + separator + ReachText(range, area);

        private static string TalentScope(TalentTarget? target) => target switch
        {
            TalentTarget.AllAllies => Localize("全体友方", "All allies"),
            TalentTarget.AllEnemies => Localize("全体敌方", "All enemies"),
            TalentTarget.EnemyArea => Localize("目标周围的敌方", "Enemies around the target"),
            TalentTarget.Enemy => Localize("单个敌方", "One enemy"),
            TalentTarget.Ally => Localize("单个友方", "One ally"),
            TalentTarget.Any => Localize("单个友方或敌方", "One ally or enemy"),
            _ => Localize("仅自己", "Caster only")
        };

        internal static string AttackText(LegacyCareerChessCombatStats combat,
            LegacyCareerChessBoard board = null, int index = 0)
        {
            var hint = AttackHint(board, index, combat);
            return string.Join("\n", new[] { hint.Title, hint.Description, hint.Effect, hint.Notes }
                .Where(line => !string.IsNullOrEmpty(line)));
        }

        private static (string Title, string Description, string Effect, string Notes) AttackHint(
            LegacyCareerChessBoard board, int index, LegacyCareerChessCombatStats combat)
        {
            var rules = LegacyPlayerCareer.ResearchRules;
            var basic = rules.attacks.First(item => item.id == combat.AttackSkillId);
            string title = $"{basic.DisplayName} · {ReachText(combat.AttackRange, 0)}";
            string effectName = null, notes = null;
            string text =
                (combat.Attack.target == 1 ? Localize("单个敌方", "One enemy") :
                    Localize("可选友方，对友方不造成伤害", "Can target allies without damaging them"));
            // The pre-encounter sheet has no live combatants yet.
            if (board != null)
            {
                var formula = board.InspectAttack(index);
                string attribute = combat.Attack.kind == 0 ? Localize("（物攻 + 魔攻）", "(AD + AP)") :
                    formula.Magic ? Localize("魔攻", "AP") : Localize("物攻", "AD");
                string damage = formula.Magic ? Localize("基础魔法伤害", "Base magic damage") :
                    Localize("基础物理伤害", "Base physical damage");
                text += $"\n{damage}\n{attribute} × {formula.Factor:0.#} = {Mathf.FloorToInt(formula.Power)}";
            }
            if (combat.Technique != null)
            {
                var effect = rules.effects.First(item => item.id == combat.Technique.id);
                effectName = Localize($"装备效果：{effect.DisplayName}", $"Equipped effect: {effect.DisplayName}");
                // Show the trigger before rolling it, including temporary buffs and ally transfers.
                if (board != null && HasBurstMark(combat))
                    notes = Localize("比赛模拟中进入爆发状态。战棋中显示爆发标记，攻击倍率不变。",
                        "Triggers burst in simulated matches. In chess, the icon appears but the attack multiplier stays the same.");
                else if (board != null && combat.Technique.timing == LegacyCareerChessTechnique.Phase.BeforeAttack)
                    notes = BeforeAttackHint(combat.Technique);
                else if ((board != null && combat.Technique.timing == LegacyCareerChessTechnique.Phase.AfterAttack) ||
                    (combat.Technique.timing == LegacyCareerChessTechnique.Phase.Simulation &&
                    combat.Technique.changes.All(change => change.type is LegacyCareerChessTechnique.ChangeKind.PassiveAttribute
                        or LegacyCareerChessTechnique.ChangeKind.PassiveScale)))
                    notes = effect.DisplayDescription;
            }
            return (title, text, effectName, notes);
        }

        private static string BeforeAttackHint(LegacyCareerChessTechnique effect)
        {
            string target = effect.condition switch
            {
                LegacyCareerChessTechnique.Check.TargetHealthPercent =>
                    Localize($"目标生命值不高于 {effect.conditionValue:0}%", $"a target at {effect.conditionValue:0}% HP or less"),
                LegacyCareerChessTechnique.Check.TargetAction =>
                    Localize($"目标行动值不高于 {effect.conditionValue:0}", $"a target with {effect.conditionValue:0} action or less"),
                LegacyCareerChessTechnique.Check.TargetSkillKind => effect.targetSkillType switch
                {
                    1 => Localize("目标使用近身系技巧", "a Melee target"),
                    2 => Localize("目标使用爆发系技巧", "a Burst target"),
                    3 => Localize("目标使用远程系技巧", "a Ranged target"),
                    _ => null
                },
                _ => null
            };
            if (target == null)
                return null;
            // All five PreAction effects list identical instant AD and AP scales.
            // LaunchSkill rolls them, but they leave no buff and the hit reads base power.
            float percent = LegacyCareerChessTechnique.Amount(effect.changes[0].values) * 100;
            return Localize($"攻击前，{target}时触发。标注的物攻和魔攻 +{percent:0}% 不计入战棋伤害。",
                $"Triggers before attacking {target}. The listed +{percent:0}% AD/AP does not affect chess damage.");
        }

        internal static string PlayerTalentText(LegacyCareerChessBoard board, int index,
            LegacyCareerChessParticipant player, LegacyPlayerCareerDraftRules.Talent talent)
        {
            uint id = (uint)talent.id;
            if (LegacyCareerChessBoard.TalentCost(id) is not int cost)
                return Localize("本局无法使用", "Unavailable in this encounter");
            var lines = new List<string>
            {
                (player.TalentId == id ? Localize("已装备", "Equipped") : Localize("未装备", "Not equipped")) +
                    Localize($" · 消耗 {cost} 精神", $" · Cost {cost} spirit")
            };
            if (player.TalentId == id && LegacyCareerChessBoard.InspectTalent(player) is { } skill)
                lines.Add(TalentReachText(skill.Target, skill.Range, skill.Area));
            else if (talent.characters != null && LegacyPlayerCareer.TalentRequirement(talent) is { Length: > 0 } requirement)
                lines.Add(requirement);
            var effects = board == null ? LegacyCareerChessBoard.PreviewEncounterTalent(player.Combat, id) :
                board.PreviewTalentEffects(index, id);
            lines.AddRange(effects.Select(MemberPool.EffectLine));
            return string.Join("\n", lines);
        }

        internal static string[] HeroTalentLines(int hero, int level, uint talent) =>
            LegacyCareerChessBoard.PreviewHeroTalent(hero, level, talent).Select(MemberPool.EffectLine).ToArray();

        internal static string ReachText(float? range, float area)
        {
            string reach = !range.HasValue ? Localize("全场", "Global") :
                range == 0f ? Localize("自身", "Self") : Localize($"射程 {range:0.##} 格",
                    range == 1f ? "Range 1 tile" : $"Range {range:0.##} tiles");
            return area > 0 ? reach + Localize($" · 半径 {area:0.##} 格",
                area == 1f ? " · Radius 1 tile" : $" · Radius {area:0.##} tiles") : reach;
        }

        internal void Show(LegacyCareerChessBoard current, string blueName, string redName,
            Func<int, int, string> memberName = null, Action onChanged = null, Func<int, int, bool> controlsMember = null)
        {
            if (current == null)
                throw new ArgumentNullException(nameof(current));
            CloseRoster();
            var initial = current.Capture();
            refreshCaptions();
            rotateView.GetComponentInChildren<Text>(true).text = Localize("转动 90°", "Rotate 90°");
            resetView.GetComponentInChildren<Text>(true).text = Localize("查看全盘", "Full board");
            if (controlsMember != null && initial.Pieces.Any(piece =>
                controlsMember(piece.Side, piece.Participant.MemberId) != piece.Participant.IsManual))
                throw new ArgumentException("The view and chess board must agree on manually controlled participants.", nameof(controlsMember));
            this.memberName = memberName;
            this.onChanged = onChanged;
            teamNames = new[] { blueName, redName };
            bool changedBoard = board != current;
            ClearGaugeReturn();
            board = current;
            frame = initial;
            // Returning to a saved turn must not replay the entrance or delay its first click.
            if (changedBoard || !IsVisible)
            {
                turnElapsed = 1f;
                commandElapsed = ManualTurn ? CommandSeconds : 0;
            }
            ClearCards();
            pointer = null;
            foreach (var tip in targetTips)
                tip.Hide();
            if (changedBoard)
            {
                resultRemaining = 0;
                popText.Clear();
                foreach (var gauge in gaugeHits)
                    gauge.Clear();
                stage.Build(frame, board);
                BindOverheadAttacks();
                selection = DefaultSelection();
                nextAutoAt = Time.unscaledTime + AutoTurnDelay;
                actionClockElapsed = 0f;
                lastAction.text = "";
                lastTalent = null;
                chargingTalent = null;
                lastAttack = null;
                ShowOpening();
            }
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            stage.SetVisible(true);
            teams.text = $"{blueName}    vs    {redName}";
            RenderFrame(false);
            if (changedBoard && !replay && career is { SeenChessTutorial: false } &&
                frame.Pieces.Any(piece => piece.Participant.IsManual))
                OpenTutorial();
        }

        internal void SetMatchLogos(string blue, string red) => results.SetLogos(blue, red);

        internal void SetSaveAction(Action action)
        {
            onSave = action;
            save.gameObject.SetActive(action != null);
        }

        internal void Hide()
        {
            ClearGaugeReturn();
            CloseRoster();
            tutorial.gameObject.SetActive(false);
            openingBanner.gameObject.SetActive(false);
            root.gameObject.SetActive(false);
            stage.SetVisible(false);
            chargingTalent = null;
            resultRemaining = 0;
            popText.Clear();
            foreach (var gauge in gaugeHits)
                gauge.Clear();
        }

        private void ShowOpening()
        {
            bool show = !replay && !board.QuickPass && !board.IsComplete &&
                frame.Kind == LegacyCareerChessEventKind.Teamfight && frame.Turn == 0;
            openingBanner.gameObject.SetActive(show);
            if (!show)
                return;

            // Display the same roll that assigned the formation, including the late-game attitude bonus.
            openingCaption.text = board.Opening switch
            {
                LegacyCareerChessOpening.BigAdvantage => Localize("大优开战", "Major advantage"),
                LegacyCareerChessOpening.Advantage => Localize("优势开战", "Advantage"),
                LegacyCareerChessOpening.SmallAdvantage => Localize("小优开局", "Slight advantage"),
                LegacyCareerChessOpening.SmallDisadvantage => Localize("小劣开战", "Slight disadvantage"),
                LegacyCareerChessOpening.Disadvantage => Localize("劣势开战", "Disadvantage"),
                LegacyCareerChessOpening.BigDisadvantage => Localize("大劣开战", "Major disadvantage"),
                _ => Localize("均势开战", "Evenly matched")
            };
            openingCaption.color = (int)board.Opening < 0 ? new Color32(255, 28, 97, 255) : new Color32(255, 226, 28, 255);
            openingRemaining = 4f;
            openingBanner.alpha = 1f;
        }

        private void PositionSelection()
        {
            if (!actionPanel.activeInHierarchy || !ManualTurn)
                return;
            var command = selection == Selection.Talent ? talent : selection == Selection.Attack ? attack : move;
            var position = ((RectTransform)command.transform).anchoredPosition;
            if (commandSelection.anchoredPosition != position)
                commandSelection.anchoredPosition = position;
        }

        private void Tick(float seconds)
        {
            AdvanceGaugeReturn(seconds);
            bool relayout = false;
            foreach (var gauge in gaugeHits)
                relayout |= gauge.Tick(seconds);
            if (relayout)
                LayoutGauges();
            // The original action row lays out again when the equipped talent changes.
            PositionSelection();
            if (Teaching)
            {
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                    AdvanceTutorial();
                return;
            }
            if (!roster.Open && (turnElapsed < 1f || CommandsSliding))
                AdvanceTurnHud(seconds);
            if (openingBanner.gameObject.activeSelf)
            {
                openingRemaining -= seconds;
                openingBanner.alpha = Mathf.Clamp01(openingRemaining / 2f);
                if (openingRemaining <= 0 || board.IsComplete)
                {
                    openingBanner.gameObject.SetActive(false);
                    teams.gameObject.SetActive(true);
                }
            }
            results.AdvanceEntrance(seconds);
            popText.Tick(seconds);
            foreach (var tip in targetTips)
                tip.Tick(seconds);
            TickCards(seconds);
            bool wasFiring = stage.FiringTower;
            if (stage.Animate(seconds) && frame != null)
                PositionHealthBars();
            if (wasFiring)
            {
                if (!stage.FiringTower)
                {
                    // RoleDie starts DelayToEnd on impact. Keep the damage and death visible
                    // before the result backdrop blurs the board. Restored outcomes skip this path.
                    if (!replay && !board.QuickPass && board.IsComplete && board.LastAttack is { IsTower: true, Killed: true })
                        resultRemaining = ResultDelay;
                    ShowAdvancedFrame();
                }
                return;
            }
            if (roster.Open)
            {
                roster.Fit();
                foreach (var key in RosterKeys)
                    if (Input.GetKeyDown(key))
                    {
                        TryRosterShortcut(key);
                        break;
                    }
                return;
            }
            if (board == null)
                return;
            if (ChargingTalent)
            {
                if (!stage.Charging)
                    RenderFrame();
                return;
            }
            if (board.Outcome != null)
            {
                if (resultRemaining > 0)
                {
                    resultRemaining = Mathf.Max(0, resultRemaining - seconds);
                    if (board.Outcome.AttackerEscaped)
                        RenderRetreatingPieces();
                    if (resultRemaining <= 0)
                        RenderControls();
                }
                results.Fit();
                return;
            }
            if (board.QuickPass && !ladder)
            {
                board.AdvanceQuickPass();
                frame = board.Capture();
                if (board.IsComplete)
                    RenderFrame();
                else
                    results.UpdateProgress();
                return;
            }
            // HideOperate holds the next turn until the outgoing controls have left the board.
            if (stage.Striking || CommandsSliding)
                return;
            var active = frame.ActivePiece;
            if (active == null)
            {
                // The simulation can suspend an actor pass for an input. Always give
                // each pass the same step so render cadence cannot change turn order.
                actionClockElapsed += seconds;
                if (actionClockElapsed < LegacyCareerChessBoard.ActionClockStepSeconds)
                    return;

                var previousAttack = board.LastAttack;
                bool started = false;
                while (actionClockElapsed >= LegacyCareerChessBoard.ActionClockStepSeconds && !started && board.Outcome == null)
                {
                    actionClockElapsed -= LegacyCareerChessBoard.ActionClockStepSeconds;
                    started = board.Advance(LegacyCareerChessBoard.ActionClockStepSeconds);
                    // The command is complete. Keep the pre-hit health, target and result on screen
                    // until FireAndWait finishes, even if this shot ends the encounter.
                    if (board.LastAttack is { IsTower: true } hit && !ReferenceEquals(previousAttack, hit))
                    {
                        stage.BeginTowerShot(hit);
                        return;
                    }
                }
                ShowAdvancedFrame();
            }
            else if (!active.Participant.IsManual && Time.unscaledTime >= nextAutoAt)
            {
                nextAutoAt = Time.unscaledTime + AutoTurnDelay;
                Run(() => board.TryAutoTurn());
            }
        }

        private void ShowAdvancedFrame()
        {
            frame = board.Capture();
            if (frame.ActivePiece != null)
            {
                actionClockElapsed = 0f;
                selection = DefaultSelection();
                nextAutoAt = Time.unscaledTime + AutoTurnDelay;
                // Only the action clock starts a turn. Moving, undoing, inspecting and
                // changing cards all redraw the same turn without restarting its controls.
                if (!replay && !board.QuickPass)
                    turnElapsed = commandElapsed = 0;
            }
            RenderFrame();
        }

        private Selection DefaultSelection() =>
            board.CanFight && (board.ActiveMovementLocked || !board.ClearingDanger) &&
                frame.ActivePiece is { MovesRemaining: 0 } active && active.Participant.IsManual
                ? Selection.Attack : Selection.Move;

        private void Choose(Selection next)
        {
            if (roster.Open)
                return;
            skillPanel.gameObject.SetActive(false);
            selection = next;
            RefreshTargets();
            InspectAt(pointer);
        }

        private void SelectView(bool fullBoard)
        {
            if (!CanReadPointer || roster.Open || board.IsComplete)
                return;
            if (fullBoard)
                stage.ResetView();
            else
                stage.ChangeView();
            RefreshProjection(null);
        }

        // DeactivateModule can dispatch a final pointer move while the EventSystem is shutting down.
        private bool CanReadPointer => root != null && IsVisible && stage.CanPick &&
            EventSystem.current != null && EventSystem.current.isActiveAndEnabled;

        private void AdjustView(float degrees, float scroll, Vector2? view)
        {
            if (!CanReadPointer || roster.Open || board.IsComplete)
                return;
            stage.AdjustView(degrees, scroll);
            RefreshProjection(view);
        }

        private void RefreshProjection(Vector2? view)
        {
            // Reproject only the overlays. Keep the chosen action and its legal
            // targets, and never submit a board command for a camera gesture.
            PositionHealthBars();
            OnCellHover(view);
        }

        private void OnCellClick(Vector2 view)
        {
            if (!CanReadPointer || roster.Open || frame.ActivePiece?.Participant.IsManual != true || !ReadTarget(view, out var cell))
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
            if (!CanReadPointer || frame == null || board.Outcome != null || roster.Open)
                return;
            pointer = view;
            InspectAt(view);
            if (frame.ActivePiece?.Participant.IsManual != true)
                return;
            Vector2Int? cell = view.HasValue && ReadTarget(view.Value, out var target) ? target : (Vector2Int?)null;
            if (cell == hovered)
                return;
            hovered = cell;
            HighlightSelection();
        }

        private void InspectAt(Vector2? view)
        {
            LegacyCareerChessPiece inspected = null;
            if (view.HasValue && PickPieceCell(view.Value, out var location))
                inspected = frame.Pieces.FirstOrDefault(piece => piece.IsAlive && piece.Location == location);
            InspectTarget(inspected);
        }

        // As in WarChessRender's hero raycast, the visible portrait covers the ground
        // behind it. A portrait can be inspected or attacked, but never clicked through to move.
        private bool PickPieceCell(Vector2 view, out Vector2Int cell)
        {
            int front = -1;
            float nearest = float.PositiveInfinity;
            for (int index = 0; index < frame.Pieces.Count; index++)
            {
                if (!frame.Pieces[index].IsAlive || !stage.HitPortrait(index, view, out float distance) ||
                    distance >= nearest)
                    continue;
                nearest = distance;
                front = index;
            }
            if (front < 0)
                return stage.TryPick(view, out cell);
            cell = frame.Pieces[front].Location;
            return true;
        }

        private bool ReadTarget(Vector2 view, out Vector2Int cell) =>
            PickPieceCell(view, out cell) && targets.Contains(cell);

        private bool Run(Func<bool> change)
        {
            if (Teaching || roster.Open || ChargingTalent || stage.FiringTower || !change())
                return false;
            var previous = frame;
            frame = board.Capture();
            BeginGaugeReturn(previous);
            selection = DefaultSelection();
            RenderFrame();
            onChanged?.Invoke();
            return true;
        }

        private void RenderRetreatingPieces()
        {
            float opacity = Mathf.Clamp01(1 - (ResultDelay - resultRemaining) / RetreatFade);
            for (int i = 0; i < frame.Pieces.Count; i++)
            {
                var piece = frame.Pieces[i];
                if (piece.IsAlive && piece.Side == frame.AttackingSide)
                {
                    healthBars[i].gameObject.SetActive(false);
                    gaugeHits[i].Clear();
                    speedMarkers[i].gameObject.SetActive(false);
                    stage.FadeRetreat(i, opacity * opacity);
                }
            }
        }

        private void ShowCast(LegacyCareerChessTalentUse used, bool begin)
        {
            int index = Enumerable.Range(0, frame.Pieces.Count).Single(i =>
                frame.Pieces[i].Side == used.Side && frame.Pieces[i].Participant.Position == used.Position);
            var actor = frame.Pieces[index];
            string caster = memberName?.Invoke(used.Side, actor.Participant.MemberId) ?? Positions[used.Position];
            var source = LegacyPlayerCareerDraftRules.QualifierTalent(used.TalentId);
            string skill = source?.DisplayName ?? Localize("天赋", "Talent");
            lastAction.text = $"{teamNames[used.Side]} {caster} · {skill}  {Localize("精神", "Spirit")} -{used.SpiritCost}";
            if (begin)
            {
                stage.BeginCharge(board, frame, index);
                popText.Add(actor.Location, skill, Color.white);
            }
        }

        // EMMobaWarChessProgressItem.OnDamage flashes the portrait in five 0.1s legs.
        // OnDead also fades its parent over one second. Keep both clocks local to the victim.
        private sealed class GaugeHit
        {
            private readonly CanvasGroup badge;
            private readonly Image overlay;
            private float elapsed;
            internal bool Dying { get; private set; }
            internal float Opacity { set => badge.alpha = value; }

            internal GaugeHit(RectTransform marker)
            {
                badge = marker.GetComponent<CanvasGroup>();
                overlay = marker.Find("attack").GetComponent<Image>();
                overlay.raycastTarget = false;
                Clear();
            }

            internal void Clear()
            {
                if (Dying)
                    badge.gameObject.SetActive(false);
                Dying = false;
                badge.alpha = 1;
                overlay.gameObject.SetActive(false);
                overlay.color = new Color(1, 0, 0, 0);
            }

            internal void Play(bool killed)
            {
                elapsed = 0;
                Dying = killed;
                overlay.color = new Color(1, 0, 0, 0);
                overlay.gameObject.SetActive(true);
            }

            internal bool Tick(float seconds)
            {
                if (!Dying && !overlay.gameObject.activeSelf)
                    return false;
                elapsed += seconds;
                if (elapsed < .5f)
                {
                    float t = Mathf.PingPong(elapsed / .1f, 1);
                    overlay.color = new Color(1, 0, 0, .5f * t * (2 - t));
                }
                else if (overlay.gameObject.activeSelf)
                {
                    overlay.gameObject.SetActive(false);
                    overlay.color = new Color(1, 0, 0, 0);
                }
                if (!Dying)
                    return false;
                if (elapsed < 1)
                {
                    badge.alpha = (1 - elapsed) * (1 - elapsed);
                    return false;
                }
                Clear();
                return true;
            }
        }

        private void ShowImpact(LegacyCareerChessAttack hit)
        {
            popText.Hit(hit);
            // A shield can absorb the entire hit. Misses and non-damaging friendly effects skip OnDamage.
            if (!hit.Hit || !hit.DealsDamage)
                return;
            for (int i = 0; i < frame.Pieces.Count; i++)
            {
                var piece = frame.Pieces[i];
                if (piece.Side == hit.TargetSide && piece.Participant.Position == hit.TargetSlot)
                {
                    if (i == returningGauge)
                        ClearGaugeReturn();
                    gaugeHits[i].Play(!piece.IsAlive);
                    break;
                }
            }
        }

        private void RenderAction(bool animate)
        {
            var hit = board.LastAttack;
            if (board.Outcome?.AttackerEscaped == true)
            {
                lastAction.text = teamNames[frame.AttackingSide] + Localize(" 已撤退", " retreated");
                // Persist immediately. A ladder save redraws the same board before the result sheet opens.
                if (animate && !replay && resultRemaining <= 0)
                {
                    resultRemaining = ResultDelay;
                    stage.PlayRetreat();
                    foreach (var piece in frame.Pieces)
                        if (piece.IsAlive && piece.Side == frame.AttackingSide)
                            popText.Add(piece.Location, Localize("撤退", "Retreat"), Color.white, lift: 64f);
                }
            }
            else if (board.LastTalent is { } used && !ReferenceEquals(lastTalent, used))
            {
                lastTalent = used;
                ShowCast(used, false);
                if (animate)
                {
                    if (used.Impacts != null)
                        foreach (var damageEvent in used.Impacts)
                            ShowImpact(damageEvent);
                    ShowActionChanges();
                }
            }
            else if (hit != null && !ReferenceEquals(lastAttack, hit))
            {
                if (animate)
                {
                    ShowImpact(hit);
                    ShowActionChanges();
                }
                string attacker = hit.IsTower ? Localize("防御塔", "Tower") : Positions[hit.AttackerSlot];
                string damage = !hit.Hit ? Localize("未命中", "Miss") :
                    hit.Damage > 0 ? $"-{hit.Damage:0.##}" : hit.ShieldAbsorbed > 0 ?
                    Localize("护盾吸收", "Blocked") : Localize("伤害为 0", "0 damage");
                lastAction.text = $"{teamNames[hit.AttackerSide]} {attacker} → " +
                    $"{teamNames[hit.TargetSide]} {Positions[hit.TargetSlot]}  {damage}";
            }
            lastAttack = hit;
        }

        private void ShowActionChanges()
        {
            foreach (var change in board.LastActionChanges)
            {
                string source = change.Technique == 0 ? "" :
                    LegacyPlayerCareer.ResearchRules.effects.First(item => item.id == change.Technique).DisplayName + "\n";
                int value = (int)change.Amount;
                string text = change.Reset ? Localize($"下回合行动值 {value}", $"Next action {value}") :
                    Localize("行动值 ", "Action ") + value.ToString("+0;-0;0");
                popText.Add(change.Cell, source + text, Color.white, actionChange: true);
            }
        }

        private void RefreshTargets()
        {
            PositionSelection();
            bool manual = !board.IsComplete && frame.ActivePiece?.Participant.IsManual == true;
            moveWarnings = manual && selection == Selection.Move ? board.GetMoveWarnings() : Array.Empty<Vector2Int>();
            targets = !manual ? Array.Empty<Vector2Int>() : selection switch
            {
                Selection.Attack => board.GetLegalAttackTargets(),
                Selection.Talent => board.GetLegalTalentTargets(),
                _ => board.GetLegalMoves()
            };
            if (!board.IsComplete)
                stage.FitAction(frame, targets, viewport.rect.size);
            PositionHealthBars();
            hovered = manual && pointer.HasValue && ReadTarget(pointer.Value, out var target) ? target : (Vector2Int?)null;
            HighlightSelection();
        }

        private void HighlightSelection()
        {
            bool aiming = !board.IsComplete && frame.ActivePiece?.Participant.IsManual == true && selection != Selection.Move;
            bool showDanger = !board.IsComplete && frame.Kind != LegacyCareerChessEventKind.Teamfight &&
                frame.ActivePiece?.Participant.IsManual == true;
            bool clearing = board.ClearingDanger;
            bool showHint = showDanger && (!aiming || (frame.ActivePiece.Side == frame.AttackingSide &&
                (board.InDanger(frame.ActivePiece.Location) || clearing)));
            teams.gameObject.SetActive(!showHint && !openingBanner.gameObject.activeSelf);
            dangerHint.transform.parent.gameObject.SetActive(showHint);
            exitMove.gameObject.SetActive(!aiming && showDanger && suggestedExit.HasValue);
            if (showHint)
                ShowDangerHint(aiming);
            targetHint.gameObject.SetActive(aiming);
            lastAction.gameObject.SetActive(!aiming && !Retreating);
            IReadOnlyList<Vector2Int> recipients = Array.Empty<Vector2Int>();
            if (!aiming)
            {
                var destination = hovered ?? suggestedExit;
                Vector2Int? origin = !board.IsComplete && frame.ActivePiece?.Participant.IsManual == true
                    ? frame.ActivePiece.Location : null;
                stage.HighlightMoves(origin, targets, moveWarnings,
                    destination.HasValue ? board.GetMovePath(destination.Value) : null, showDanger);
                if (board.Outcome?.AttackerEscaped == true)
                    RenderRetreatingPieces();
            }
            else
            {
                var active = frame.ActivePiece;
                bool casting = selection == Selection.Talent;
                float? range = casting ? board.ActiveTalentRange : active.Participant.Combat.AttackRange;
                float area = casting ? board.ActiveTalentArea : 0f;
                if (hovered.HasValue)
                    recipients = casting ? board.PreviewTalentTargets(hovered.Value) : new[] { hovered.Value };
                stage.HighlightSkill(frame, casting ? board.ActiveTalentRingRadius : range, targets, hovered, area, recipients);
                string action = casting ? talentName.text : attackName.text;
                string prompt = targets.Count == 0 ? Localize("无可选目标", "No valid targets") :
                    !hovered.HasValue && casting && board.ActiveTalentTarget == TalentTarget.Self ?
                        Localize("点击自己的英雄", "Click your hero") :
                    !hovered.HasValue ? Localize("选择目标", "Select a target") :
                    Localize($"目标 {recipients.Count} 人", recipients.Count == 1 ? "1 target" : $"{recipients.Count} targets");
                if (!casting && hovered.HasValue)
                {
                    var target = frame.Pieces.First(piece => piece.IsAlive && piece.Location == hovered.Value);
                    if (target.Side == active.Side)
                        prompt = Localize("友方目标 · 不造成伤害", "Ally · No damage");
                    else
                    {
                        float multiplier = board.MatchupMultiplier(active.Participant.Combat, target.Participant.Combat);
                        if (!board.SkillMatchupsEnabled)
                            prompt = Localize($"旧局倍率 ×{multiplier:0.#}", $"Legacy ×{multiplier:0.#}");
                        else
                            prompt = multiplier > 1 ? Localize("克制 +20%", "Advantage +20%") :
                                multiplier < 1 ? Localize("被克制 -10%", "Countered -10%") : Localize("无克制", "Neutral");
                    }
                }
                targetHint.text = $"{action} · {ReachText(range, area)} · {prompt}";
            }

            for (int i = 0; i < frame.Pieces.Count; i++)
            {
                var piece = frame.Pieces[i];
                if (!aiming || !piece.IsAlive)
                    targetTips[i].Hide();
                if (!piece.IsAlive)
                    continue;
                bool affected = recipients.Contains(piece.Location);
                if (aiming)
                    targetTips[i].Aim(affected && (hovered == piece.Location || board.ActiveTalentArea > 0),
                        piece.Side != frame.ActivePiece.Side);
                bool exposed = clearing && board.InDanger(piece.Location);
                healthLabels[i].color = affected ? targetHint.color : exposed ? new Color(1f, .65f, .25f) : Color.white;
                healthLabels[i].text = (exposed ? "! " : "") + HealthText(piece);
            }
            if (aiming)
                PositionTargetTips();
        }

        private void MoveToSafety()
        {
            if (suggestedExit is Vector2Int cell && selection == Selection.Move && !roster.Open &&
                (board.ClearingDanger || board.GetTowerExitMove() == cell))
                Run(() => board.TryMove(cell));
        }

        private void ShowDangerHint(bool aiming)
        {
            var active = frame.ActivePiece;
            bool preview = !aiming && hovered.HasValue;
            var cell = preview ? hovered.Value : active.Location;
            string location = (preview ? Localize("落点", "Destination") : Localize("当前位置", "Current tile")) +
                " · " + ZoneText(cell, active.Side);
            if (!board.ClearingDanger)
            {
                if (suggestedExit.HasValue && !aiming)
                    exitCaption.text = Localize("移出塔射程", "Leave tower range");
                bool tower = frame.Tiles.Contains(LegacyCareerChessTile.Tower);
                bool defending = active.Side != frame.AttackingSide;
                string legend = (tower, defending) switch
                {
                    (true, true) => Localize("红框为我方塔射程，橙框为射程外的我方安全区",
                        "Red: allied tower range. Orange: allied safe zone beyond tower range."),
                    (true, false) => Localize("红框为塔射程，橙框为射程外的敌方安全区",
                        "Red: tower range. Orange: enemy safe zone beyond tower range."),
                    (false, true) => Localize("橙框为我方安全区", "Orange: allied safe zone."),
                    _ => Localize("橙框为敌方安全区", "Orange: enemy safe zone.")
                };
                dangerHint.text = aiming ? location : location + "\n" + legend;
                return;
            }

            int remaining = frame.Pieces.Count(piece => piece.IsAlive && board.InDanger(piece.Location));
            string goal = Localize($"清场后还需 {remaining} 人移出危险区",
                remaining == 1 ? "1 survivor must move out to win" : $"{remaining} survivors must move out to win");
            string next;
            if (aiming && suggestedExit.HasValue)
                next = Localize("选择移动查看路线", "Select Move to see the route");
            else if (suggestedExit.HasValue)
            {
                bool partialMove = board.InDanger(suggestedExit.Value);
                exitCaption.text = partialMove ? Localize("向外移动", "Move toward safety") : Localize("移出危险区", "Move out of danger");
                next = partialMove ? Localize("本步落点", "This step") + " · " + ZoneText(suggestedExit.Value, active.Side) :
                    Localize("可沿金色路线移出", "Follow the gold path out");
            }
            else if (!board.InDanger(active.Location))
                next = Localize("待机让队友移出", "Wait for allies to move out");
            else if (board.CanUndoMove)
                next = Localize("撤销重选或待机", "Undo or wait");
            else
                next = Localize("暂无推荐路线，可待机", "No suggested route. You can wait.");
            dangerHint.text = goal + "\n" + location + (preview ? "" : " · " + next);
        }

        private string ZoneText(Vector2Int cell, int side)
        {
            if (side != frame.AttackingSide)
            {
                if (board.InTowerRange(cell))
                    return board.InDefenderZone(cell) ? Localize("我方塔射程内、我方安全区", "Allied tower range + allied safe zone")
                        : Localize("我方塔射程内", "In allied tower range");
                return board.InDefenderZone(cell) ? Localize("我方安全区", "Allied safe zone")
                    : Localize("普通地格", "Open ground");
            }
            if (board.InTowerRange(cell))
                return board.InDefenderZone(cell) ? Localize("塔射程内、敌方安全区", "Tower range + enemy safe zone")
                    : Localize("防御塔射程内", "In tower range");
            return board.InDefenderZone(cell) ? Localize("敌方安全区", "Enemy safe zone")
                : Localize("危险区外", "Outside danger zones");
        }

        // The board and its save already contain the result. Hold the visible
        // health, effects and result panel until the caster finishes charging.
        private bool WaitingForImpact(bool animate)
        {
            if (ChargingTalent)
            {
                if (stage.Charging)
                    return true;
                chargingTalent = null;
                return false;
            }
            if (!animate || board.QuickPass && !ladder || board.LastTalent is not { } cast ||
                ReferenceEquals(lastTalent, cast))
                return false;

            chargingTalent = cast;
            ShowCast(cast, true);
            AdvanceTurnHud(0);
            skillPanel.gameObject.SetActive(false);
            ClearCards();
            RefreshTargets();
            return true;
        }

        private void RenderFrame(bool animate = true)
        {
            if (WaitingForImpact(animate))
                return;
            if (returningGauge >= 0 && (board.IsComplete || frame.ActiveIndex == returningGauge))
                ClearGaugeReturn();
            if (board.IsComplete)
                stage.ResetView();
            stage.RenderPieces(frame, piece => piece.IsAlive);
            stage.Observe(board, frame, board.QuickPass && !ladder);
            RenderAction(animate && (!board.QuickPass || ladder));
            for (int index = 0; index < healthBars.Length; index++)
            {
                bool shown = index < frame.Pieces.Count && frame.Pieces[index].IsAlive;
                var bar = healthBars[index];
                var marker = speedMarkers[index];
                bar.gameObject.SetActive(shown);
                marker.gameObject.SetActive(shown || gaugeHits[index].Dying);
                if (!shown)
                    continue;
                var piece = frame.Pieces[index];
                RenderOverheadEffects(index);
                float value = Mathf.Clamp01(piece.Health / piece.MaximumHealth);
                healthFill[index].fillAmount = value;
                healthFill[index].color = piece.Side == 0 ? new Color32(66, 158, 38, 255) : new Color32(196, 32, 0, 255);
                SetGauge(marker, piece.ActionValue, piece.Side, Positions[piece.Participant.Position],
                    stage.Hero(piece.Participant.HeroId));
            }
            RenderTower();
            LayoutGauges();
            RenderControls();
            RefreshTargets();
            skillPanel.gameObject.SetActive(false);
            if (board.IsComplete)
                ClearCards();
            else
            {
                actorCard.Show(this, CurrentActor);
                if (targetCard.Piece is { } target)
                    targetCard.Show(this, frame.Pieces.FirstOrDefault(piece => piece.Participant == target.Participant));
                InspectAt(pointer);
            }
        }

        private static void SetGauge(RectTransform marker, float value, int side, string label, Sprite portrait)
        {
            marker.anchorMin = marker.anchorMax = new Vector2(Mathf.Clamp01((value + 25f) / 125f), .5f);
            marker.anchoredPosition = Vector2.zero;
            var blue = marker.Find("blue");
            var red = marker.Find("red");
            blue.gameObject.SetActive(side == 0);
            red.gameObject.SetActive(side == 1);
            var position = (side == 0 ? blue : red).Find("position/Text").GetComponent<Text>();
            position.resizeTextForBestFit = true;
            position.resizeTextMinSize = 12;
            position.resizeTextMaxSize = position.fontSize;
            position.text = label;
            var icon = marker.Find("heroIcon").GetComponent<Image>();
            icon.sprite = portrait;
            icon.preserveAspect = true;
        }

        private void RenderTower()
        {
            int index = board.QuickPass ? -1 : board.TowerTargetIndex;
            towerMarker.gameObject.SetActive(index >= 0);
            towerTarget.gameObject.SetActive(index >= 0);
            if (index < 0)
                return;
            int side = 1 - frame.AttackingSide;
            SetGauge(towerMarker, board.TowerActionValue, side, Localize("塔", "Tower"), towerIcons[side]);
            string lane = Positions[frame.Pieces[index].Participant.Position];
            string owner = side == 0 ? Localize("我方塔", "Allied tower") : Localize("敌方塔", "Enemy tower");
            string charge = Mathf.FloorToInt(board.TowerActionValue) + "%";
            towerCaption.text = Localize($"{owner} · 蓄力 {charge}\n查看预计目标 · {lane}",
                $"{owner} · {charge} charged\nView likely target · {lane}");
        }

        private static string HealthText(LegacyCareerChessPiece piece) =>
            $"{Mathf.CeilToInt(piece.Health)}/{Mathf.CeilToInt(piece.MaximumHealth)}";

        private string PlayerName(LegacyCareerChessPiece piece) =>
            memberName?.Invoke(piece.Side, piece.Participant.MemberId) ?? Positions[piece.Participant.Position];

        private string PieceText(LegacyCareerChessPiece piece, LegacyCareerChessParticipantResult result = null)
        {
            string role = Positions[piece.Participant.Position];
            string name = PlayerName(piece);
            string title = name == role ? role : $"{name} · {role}";
            string info = $"{teamNames[piece.Side]} · {title}\n" +
                $"Lv.{piece.HeroLevel}   {Localize("生命", "HP")} {HealthText(piece)}\n" +
                $"{Localize("精神", "Spirit")} {result?.Spirit ?? piece.Spirit:0}/{piece.SpiritLimit:0}   " +
                $"{Localize("压力", "Stress")} {result?.Stress ?? piece.Stress:0}/{piece.StressLimit:0}";
            if (piece.Participant.Combat != null)
            {
                var stats = board.InspectCombat(piece);
                info += $"\n{Localize("物攻", "AD")} {stats.Attack:0.##}   {Localize("魔攻", "AP")} {stats.Power:0.##}" +
                    $"\n{Localize("护甲", "Armor")} {stats.Armor:0}   {Localize("魔抗", "Magic resist")} {stats.Resist:0}" +
                    $"\n{Localize("物穿", "Armor pen.")} {stats.PhysicalPen:0.#%}   {Localize("法穿", "Magic pen.")} {stats.MagicPen:0.#%}";
            }
            return info;
        }

        private void InspectParticipant(Vector2 view)
        {
            if (!CanReadPointer || frame == null || roster.Open || board.IsComplete || !PickPieceCell(view, out var cell))
                return;
            for (int i = 0; i < frame.Pieces.Count; i++)
                if (frame.Pieces[i].IsAlive && frame.Pieces[i].Location == cell)
                {
                    OpenRoster(i, RosterPage.Profile);
                    return;
                }
        }

        private enum RosterPage { Stats, Milestones, Profile }

        private void InspectCurrentActor()
        {
            if (CurrentActor != null && !Teaching && !ChargingTalent)
                OpenRoster(frame.ActiveIndex, RosterPage.Profile);
        }

        private void OpenRoster(int index, RosterPage page = RosterPage.Stats)
        {
            if (stage.FiringTower || roster.Open || (uint)index >= frame.Pieces.Count)
                return;
            pausedAt = Time.unscaledTime;
            pointer = null;
            skillPanel.gameObject.SetActive(false);
            roster.Show(index, page);
            actionPanel.SetActive(false);
            finish.interactable = false;
            rotateView.interactable = resetView.interactable = false;
            save.interactable = retreat.interactable = exitMove.interactable = towerTarget.interactable = false;
        }

        private static readonly KeyCode[] RosterKeys =
            { KeyCode.LeftArrow, KeyCode.RightArrow, KeyCode.Q, KeyCode.T, KeyCode.Space };

        internal bool TryRosterShortcut(KeyCode key) =>
            root.gameObject.activeInHierarchy && !Teaching && roster.Open && roster.Shortcut(key);

        private bool TryCloseRoster() => Teaching || roster.TryCloseProfile() || CloseRoster();

        internal bool TryBack()
        {
            if (!root.gameObject.activeInHierarchy)
                return false;
            if (stage.FiringTower || TryCloseRoster())
                return true;
            if (board?.Outcome == null)
                return false;
            // The outcome exists before the final animation ends. Wait for the result
            // button and use its normal confirmation cue and return path exactly once.
            if (finish.isActiveAndEnabled && finish.IsInteractable())
                finish.onClick.Invoke();
            return true;
        }

        private bool CloseRoster()
        {
            if (!roster.Open)
                return false;
            roster.Hide();
            finish.interactable = true;
            rotateView.interactable = resetView.interactable = true;
            nextAutoAt += Time.unscaledTime - pausedAt;
            RenderControls();
            RefreshTargets();
            InspectAt(null);
            return true;
        }

        private static void Place(Transform node, float x, float y, float right, float top)
        {
            var rect = (RectTransform)node;
            rect.anchorMin = new Vector2(x, y);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private Sprite MemberHead(LegacyCareerChessParticipant actor)
        {
            // Anonymous ladder roles have no club identity.
            var squad = actor.MemberId >= 0 ? LegacyPlayerCareer.Practice.squad :
                ladder ? null : career?.ActivePracticeOpponent?.opponents;
            var art = squad?.FirstOrDefault(m => m.id == actor.MemberId)?.portrait;
            var head = string.IsNullOrEmpty(art) ? null : Resources.Load<Sprite>(art);
            return head != null ? head : Resources.Load<Sprite>("PlayerCareer/Training/blackRoleHead");
        }

        // The portrait opens the original hero pool. Keep the rest of the row for the short skill preview.
        internal static Button PoolPortrait(Transform row, Action open, Action inspect)
        {
            var icon = row.Find("HeroIcon/Icon").GetComponent<Image>();
            var button = icon.GetComponent<Button>() ?? icon.gameObject.AddComponent<Button>();
            icon.raycastTarget = true;
            button.targetGraphic = icon;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(() => { LegacyTitleSettingsView.PlayClick(); open(); });
            (icon.GetComponent<LegacyCareerHeroPointer>() ?? icon.gameObject.AddComponent<LegacyCareerHeroPointer>())
                .Bind(() => { }, inspect);
            return button;
        }

        // Match gold and XP belong to the map. Ladder battles have a separate career receipt.
        private sealed class Results
        {
            private readonly LegacyCareerChessView view;
            private readonly RectTransform panel;
            private readonly Text title, warning, progress, reason;
            private readonly GameObject quick, content;
            private readonly Button[] rows = new Button[10];
            private readonly Material gray = Resources.Load<Material>("UI/UIGray");
            private readonly AudioSource resultSound;
            private LegacyCareerChessOutcome displayed;
            private float elapsed;
            private readonly Image[] logos = new Image[2];
            internal readonly Button Back;

            internal Results(LegacyCareerChessView view, Font font)
            {
                this.view = view;
                var cover = Rect("Player Career Chess Results", view.root, Vector2.zero, Vector2.one);
                cover.gameObject.AddComponent<Image>().color = new Color32(8, 17, 29, 85);
                panel = (RectTransform)Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/Chess/battle_result"),
                    cover, false).transform;
                panel.name = "BattleResult";
                // Keep the two result cues separate from action feedback cleared by quick play.
                resultSound = panel.gameObject.AddComponent<AudioSource>();
                resultSound.playOnAwake = false;
                resultSound.spatialBlend = 0;
                panel.anchorMin = panel.anchorMax = new Vector2(.5f, .5f);
                panel.sizeDelta = new Vector2(1920, 1080);
                content = panel.Find("Content").gameObject;
                // DeepBlackBg shares the result header and its live club icons.
                quick = Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/Chess/quick_pass"), panel, false);
                quick.name = "DeepBlackBg";
                quick.transform.SetSiblingIndex(1);
                progress = quick.transform.Find("Content/Text").GetComponent<Text>();
                progress.rectTransform.anchoredPosition = new Vector2(0, 90);
                reason = quick.transform.Find("Content/Warning").GetComponent<Text>();
                reason.gameObject.SetActive(true);
                foreach (var label in panel.GetComponentsInChildren<Text>(true))
                {
                    label.font = font;
                    label.supportRichText = false;
                    label.resizeTextForBestFit = true;
                    label.resizeTextMinSize = 16;
                }
                title = panel.Find("Top/Text").GetComponent<Text>();
                title.resizeTextMaxSize = 38;
                warning = panel.Find("Warning/Warning (1)").GetComponent<Text>();
                warning.rectTransform.sizeDelta = new Vector2(940, 60);
                warning.resizeTextMaxSize = 28;
                Back = panel.Find("BtnBack").GetComponent<Button>();
                Back.name = "Finish Player Career Chess Encounter";
                Back.GetComponent<Image>().raycastTarget = true;
                Back.GetComponentInChildren<Text>(true).text = "返回比赛";
                for (int side = 0; side < 2; side++)
                {
                    var club = panel.Find($"Top/clubicon{side + 1}");
                    logos[side] = club.Find("logo").GetComponent<Image>();
                    logos[side].color = Color.white;
                    logos[side].preserveAspect = true;
                    var team = (RectTransform)panel.Find(side == 0 ? "Content/TeamBlue" : "Content/TeamRed");
                    // The old layout scripts sized the team to fit the occupied slots.
                    // Leave room for all five and for a mirrored readout on the red side.
                    var layout = team.GetComponent<VerticalLayoutGroup>();
                    var template = (RectTransform)team.Find("Player");
                    float step = template.sizeDelta.y + layout.spacing;
                    float height = 5 * step - layout.spacing;
                    layout.enabled = false;
                    team.GetComponent<ContentSizeFitter>().enabled = false;
                    team.anchoredPosition = new Vector2(side == 0 ? -890 : 40, 346);
                    team.sizeDelta = new Vector2(850, height);
                    team.gameObject.AddComponent<RectMask2D>().padding = new Vector4(0, 0, 0, -15);
                    for (int slot = 0; slot < 5; slot++)
                    {
                        var card = Object.Instantiate(template, team, false);
                        float top = 1f - slot * step / height;
                        Place(card, 0, top - template.sizeDelta.y / height, 1, top);
                        var body = (RectTransform)card.Find("Content");
                        body.anchoredPosition = new Vector2(side == 0 ? -134 : 134, 0);
                        // Preserve both differently authored frames, including their masks.
                        var player = body.Find(side == 0 ? "PlayerInfo" : "PlayerInfo (1)");
                        player.name = "PlayerInfo";
                        foreach (var graphic in card.GetComponentsInChildren<Graphic>(true))
                            graphic.raycastTarget = false;
                        var background = card.gameObject.AddComponent<Image>();
                        var button = card.gameObject.AddComponent<Button>();
                        button.targetGraphic = background;
                        var colors = button.colors;
                        colors.fadeDuration = 0f;
                        colors.normalColor = Color.clear;
                        colors.highlightedColor = new Color(1, 1, 1, .12f);
                        colors.pressedColor = new Color(1, 1, 1, .2f);
                        colors.selectedColor = Color.clear;
                        button.colors = colors;
                        float left = side == 0 ? .69f : 0f, right = side == 0 ? 1f : .31f;
                        Label("Summary", card, font, "", 23, new Vector2(left, .49f), new Vector2(right, 1));
                        foreach (string key in new[] { "Spirit", "Stress" })
                        {
                            var delta = body.Find(key);
                            if (delta == null)
                                delta = Object.Instantiate(panel.Find("Content/TeamBlue/Player/Content/" + key), card, false);
                            else
                                delta.SetParent(card, false);
                            delta.name = key;
                            float bottom = key == "Spirit" ? .25f : 0f;
                            Place(delta, left, bottom, right, bottom + .25f);
                            var value = delta.GetComponent<Text>();
                            value.raycastTarget = false;
                            value.alignment = TextAnchor.MiddleCenter;
                            value.resizeTextMinSize = 14;
                            value.resizeTextMaxSize = 22;
                        }
                        rows[side * 5 + slot] = button;
                    }
                }
                cover.gameObject.SetActive(false);
            }

            internal void SetLogos(string blue, string red)
            {
                logos[0].sprite = Resources.Load<Sprite>(blue);
                logos[1].sprite = Resources.Load<Sprite>(red);
            }

            internal void Fit()
            {
                var size = view.root.rect.size;
                panel.localScale = Vector3.one * Mathf.Min(size.x / 1920f, size.y / 1080f);
            }

            internal void UpdateProgress()
            {
                Fit();
                progress.text = Localize($"行动次数 {view.frame.Turn}", $"Actions: {view.frame.Turn}");
            }

            // EMMobaWarChessUIResult slides matching slots in together, from opposite sides.
            internal void AdvanceEntrance(float seconds)
            {
                const float delay = .1f, duration = .2f;
                if (displayed == null || elapsed >= 4 * delay + duration)
                    return;
                elapsed += seconds;
                for (int i = 0; i < rows.Length; i++)
                {
                    if (!rows[i].gameObject.activeSelf)
                        continue;
                    float remaining = 1 - Mathf.Clamp01((elapsed - i % 5 * delay) / duration);
                    var row = (RectTransform)rows[i].transform;
                    row.anchoredPosition = new Vector2((i < 5 ? -700 : 700) * remaining * remaining, 0);
                }
            }

            internal void Show(LegacyCareerChessOutcome outcome)
            {
                // Returning from a participant profile redraws the same outcome.
                bool entering = outcome != null && !ReferenceEquals(displayed, outcome);
                displayed = outcome;
                bool resolving = !view.ladder && view.board.QuickPass && outcome == null;
                panel.parent.gameObject.SetActive(resolving || outcome != null);
                if (outcome != null)
                    LegacyOpeningModalBackdrop.ShowChess(panel.parent);
                quick.SetActive(resolving);
                content.SetActive(outcome != null);
                if (!resolving && outcome == null)
                    return;
                Fit();
                for (int side = 0; side < 2; side++)
                {
                    logos[side].transform.parent.gameObject.SetActive(!view.ladder);
                    logos[side].enabled = logos[side].sprite != null;
                    foreach (var name in logos[side].transform.parent.GetComponentsInChildren<Text>(true))
                        if (name.name == "name")
                            name.text = view.teamNames[side];
                }
                title.text = resolving ? view.turn.text : view.turn.text +
                    (outcome.AttackerEscaped ? " · " + view.lastAction.text : "") +
                    Localize(" · 点击选手查看详情", " · Select a player for details");
                Back.GetComponentInChildren<Text>(true).text = view.ladder
                    ? Localize("查看积分", "View points") : Localize("返回比赛", "Back to match");
                warning.transform.parent.gameObject.SetActive(!view.ladder && !resolving && view.board.QuickPass);
                string explanation = view.frame.Pieces.Any(piece => piece.Side == 0 && piece.Participant.MemberId == 0)
                    ? Localize("当前阶段不是战术重点", "Outside your tactical focus period")
                    : Localize("你未参加本次遭遇战", "Your player was not in this encounter");
                warning.text = Localize("快速结算 · ", "Auto-resolved · ") + explanation;
                if (resolving)
                {
                    reason.text = explanation;
                    UpdateProgress();
                    return;
                }
                foreach (var row in rows)
                    row.gameObject.SetActive(false);
                var counts = new int[2];
                for (int i = 0; i < outcome.Participants.Count; i++)
                {
                    var result = outcome.Participants[i];
                    var piece = view.frame.Pieces[i];
                    int side = result.Side;
                    var row = rows[side * 5 + counts[side]++];
                    row.name = $"Player Career Chess Result {i}";
                    row.gameObject.SetActive(true);
                    int index = i;
                    row.onClick.RemoveAllListeners();
                    row.onClick.AddListener(() => view.OpenRoster(index));
                    var body = row.transform.Find("Content");
                    var info = body.Find("PlayerInfo");
                    var actor = piece.Participant;
                    info.Find("Icon").GetComponent<Image>().sprite = view.MemberHead(actor);
                    info.Find("champion").GetComponent<Image>().sprite = view.stage.Hero(actor.HeroId);
                    foreach (var image in info.GetComponentsInChildren<Image>())
                        image.material = result.IsAlive ? null : gray;
                    SetText(info, "lv/lv", piece.HeroLevel.ToString(), 24);
                    SetText(info, "eco/txt_tip", Mathf.FloorToInt((actor.Combat?.EntryGold ?? 0) + result.Gold).ToString(), 22);
                    SetText(body, "PositionBg/position", Positions[actor.Position], 19);
                    SetText(body, "TextExp", Localize("经验", "XP"), 23);
                    SetText(body, "TextEco", Localize("金币", "Gold"), 23);
                    SetText(body, "Exp", Mathf.FloorToInt(result.Experience).ToString(), 28);
                    SetText(body, "Eco", Mathf.FloorToInt(result.Gold).ToString(), 28);
                    body.Find("Statuts/Spirit/Progress/SpiritValue").localScale =
                        new Vector3(Mathf.Clamp01(result.Spirit / piece.SpiritLimit), 1, 1);
                    body.Find("Statuts/Stress/Progress/StressValue").localScale =
                        new Vector3(1, Mathf.Clamp01(result.Stress / piece.StressLimit), 1);
                    bool escaped = result.IsAlive && outcome.AttackerEscaped && side == outcome.AttackingSide;
                    body.Find("Escape").gameObject.SetActive(escaped);
                    string state = !result.IsAlive ? Localize("阵亡", "Defeated") :
                        escaped ? Localize("已撤退", "Retreated") : HealthText(piece);
                    var summary = row.transform.Find("Summary").GetComponent<Text>();
                    summary.supportRichText = false;
                    summary.text = $"{view.PlayerName(piece)} · {Roster.HeroName(piece)}\n{state}";
                    // Net changes include talent spending and caps. The map applies these final values on Back.
                    Change(row, "Spirit", Localize("精神", "Spirit"), piece.Participant.Spirit, result.Spirit, true);
                    Change(row, "Stress", Localize("压力", "Stress"), piece.Participant.Stress, result.Stress, false);
                }
                if (entering)
                {
                    elapsed = 0;
                    AdvanceEntrance(0);
                    if (!view.replay)
                        PlayResult(outcome.WinnerSide);
                }
            }

            private void PlayResult(int winner)
            {
                const string audio = "PlayerCareer/Chess/Feedback/Audio/UI_";
                resultSound.Stop();
                resultSound.volume = LegacyTitleSettingsView.EffectVolume;
                if (resultSound.volume > 0)
                {
                    resultSound.clip = Resources.Load<AudioClip>(audio + (winner == 0 ? "战斗胜利欢呼" : "战斗失败倒彩"));
                    resultSound.Play();
                    resultSound.PlayOneShot(Resources.Load<AudioClip>(audio + "战斗结束界面"));
                }
            }

            private static void SetText(Transform parent, string path, string text, int max)
            {
                var label = parent.Find(path).GetComponent<Text>();
                label.text = text;
                label.resizeTextMinSize = 13;
                label.resizeTextMaxSize = max;
            }

            private static void Change(Button row, string key, string caption, float before, float after, bool higherIsBetter)
            {
                var text = row.transform.Find(key).GetComponent<Text>();
                float delta = Mathf.Round((after - before) * 10f) / 10f;
                text.text = $"{caption} {before:0.#} → {after:0.#}" +
                    (delta == 0 ? "" : $" ({delta:+0.#;-0.#;0})");
                text.color = delta == 0 ? new Color32(255, 255, 255, 255) : (delta > 0) == higherIsBetter
                    ? new Color32(134, 255, 176, 255) : new Color32(255, 173, 155, 255);
            }
        }

        private static Button RosterCommand(string name, Transform parent, Font font, Vector2 min,
            Vector2 max, UnityEngine.Events.UnityAction click, Sprite sprite = null)
        {
            var command = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Chess/change_view", parent, name, font);
            Place(command.transform, min.x, min.y, max.x, max.y);
            command.transform.Find("icon").gameObject.SetActive(false);
            var label = command.transform.Find("Text").GetComponent<Text>();
            label.gameObject.SetActive(true);
            label.raycastTarget = label.supportRichText = false;
            label.text = "";
            label.alignment = TextAnchor.MiddleCenter;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 15;
            label.resizeTextMaxSize = 23;
            Place(label.transform, .08f, .04f, .90f, .96f);
            var button = command.GetComponent<Button>();
            button.enabled = true;
            button.targetGraphic = command.GetComponent<Image>();
            button.image.raycastTarget = true;
            button.image.color = Color.white;
            if (sprite != null)
            {
                button.image.sprite = sprite;
                button.image.type = Image.Type.Simple;
            }
            button.onClick.AddListener(() => { LegacyTitleSettingsView.PlayClick(); click(); });
            command.SetActive(true);
            return button;
        }

        // Reuse the original team sheet row. Only ladder encounters allow drilling into a hero.
        private sealed class MemberPool
        {
            private readonly RectTransform panel;
            private readonly Button[] rows = new Button[4];
            private readonly Button[] portraits = new Button[4];
            private readonly Button previous, next;
            private readonly Text pageLabel;
            private (int Hero, LegacyPlayerCareerDraftRules.DraftSkill[] Skills)[] entries;
            private LegacyPlayerCareerDraftRules.DraftSkill[] learned;
            private int page, selected = -1, listPage;
            private bool canInspect;
            private readonly Text caption;

            private readonly Transform[] talentRows = new Transform[4];
            private LegacyPlayerCareerDraftRules.Talent[] talents;
            private LegacyCareerChessParticipant owner;
            private readonly Button[] talentButtons = new Button[4];
            private readonly Text talentCaption;
            private LegacyCareerChessBoard board;
            private int actorIndex;
            private readonly List<LegacyCareerChessBoard.TalentPreview>[] previews = new List<LegacyCareerChessBoard.TalentPreview>[4];
            private readonly string[] summaries = new string[4];
            private List<LegacyCareerChessBoard.TalentPreview> preview;

            internal MemberPool(Transform parent, Font font, Text caption, Text talentCaption, Action<int[], int> inspectHero,
                Action<int, int> openMemberHeroes)
            {
                this.talentCaption = talentCaption;
                this.caption = caption;
                panel = Rect("Chess Hero Pool", parent, new Vector2(.28f, .13f), new Vector2(.72f, .71f));
                var roster = Resources.Load<GameObject>("PlayerCareer/CoachScout/roster").transform;
                var template = roster.Find("HeroPanel/Scroll/Viewport/HeroPool/item");
                var talentTemplate = roster.Find("TelentPanel/Scroll/Viewport/TalentPool/Item");
                for (int i = 0; i < rows.Length; i++)
                {
                    int slot = i;
                    var row = Object.Instantiate(template, panel, false);
                    row.name = "Chess Pool Row " + i;
                    float top = .99f - .22f * i;
                    var talentRow = talentRows[i] = Object.Instantiate(talentTemplate, panel, false);
                    talentRow.name = "Chess Talent Row " + i;
                    var inspect = talentButtons[i] = talentRow.GetComponent<Button>() ?? talentRow.gameObject.AddComponent<Button>();
                    inspect.targetGraphic = talentRow.Find("Bg").GetComponent<Image>();
                    inspect.targetGraphic.raycastTarget = true;
                    inspect.transition = Selectable.Transition.ColorTint;
                    var trigger = talentRow.gameObject.AddComponent<EventTrigger>();
                    var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                    var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
                    enter.callback.AddListener(_ => HoverTalent(slot, true));
                    exit.callback.AddListener(_ => HoverTalent(slot, false));
                    trigger.triggers.Add(enter);
                    trigger.triggers.Add(exit);
                    inspect.onClick = new Button.ButtonClickedEvent();
                    inspect.onClick.AddListener(() =>
                    {
                        if (talents == null || selected >= 0 || !inspect.interactable)
                            return;
                        int index = page * rows.Length + slot;
                        if (index >= talents.Length)
                            return;
                        LegacyTitleSettingsView.PlayClick();
                        preview = previews[slot];
                        listPage = page;
                        selected = index;
                        Render(0);
                    });
                    Place(talentRow, .01f, top - .21f, .99f, top);
                    Place(talentRow.Find("Bg"), 0, 0, 1, 1);
                    Place(talentRow.Find("Icon"), .02f, .1f, .15f, .9f);
                    Place(talentRow.Find("Name"), .17f, .51f, .99f, .99f);
                    Place(talentRow.Find("Desc"), .17f, .01f, .99f, .51f);
                    talentRow.Find("Desc").gameObject.SetActive(true);
                    foreach (var text in talentRow.GetComponentsInChildren<Text>(true))
                    {
                        text.font = font;
                        text.supportRichText = false;
                        text.alignment = TextAnchor.MiddleLeft;
                        text.resizeTextForBestFit = true;
                        text.resizeTextMinSize = 15;
                        text.resizeTextMaxSize = 23;
                    }
                    Place(row, .01f, top - .21f, .99f, top);
                    var button = rows[i] = row.GetComponent<Button>();
                    button.onClick = new Button.ButtonClickedEvent();
                    button.targetGraphic = row.Find("Bg").GetComponent<Image>();
                    button.transition = Selectable.Transition.ColorTint;
                    var colors = ColorBlock.defaultColorBlock;
                    colors.disabledColor = Color.white;
                    colors.highlightedColor = new Color(1f, .86f, .6f);
                    button.colors = colors;
                    inspect.colors = colors;
                    int HeroIndex() => selected >= 0 ? selected : page * rows.Length + slot;
                    void Inspect()
                    {
                        if (!canInspect || talents != null || !button.isActiveAndEnabled || !button.IsInteractable())
                            return;
                        LegacyTitleSettingsView.PlayClick();
                        inspectHero(entries.Select(item => item.Hero).ToArray(), entries[HeroIndex()].Hero);
                    }
                    portraits[i] = PoolPortrait(row, () => openMemberHeroes(actorIndex, entries[HeroIndex()].Hero), Inspect);
                    var shortcut = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
                    shortcut.callback.AddListener(data =>
                    {
                        if (data is PointerEventData pointer && pointer.button == PointerEventData.InputButton.Right && selected < 0)
                            Inspect();
                    });
                    (row.GetComponent<EventTrigger>() ?? row.gameObject.AddComponent<EventTrigger>()).triggers.Add(shortcut);
                    button.onClick.AddListener(() =>
                    {
                        if (!canInspect || talents != null || !button.isActiveAndEnabled)
                            return;
                        LegacyTitleSettingsView.PlayClick();
                        if (selected >= 0)
                        {
                            inspectHero(entries.Select(item => item.Hero).ToArray(), entries[selected].Hero);
                            return;
                        }
                        listPage = page;
                        selected = page * rows.Length + slot;
                        // UICareerHeroPool.OnHeroSelect groups the star-sorted skills only in the detail view.
                        learned = entries[selected].Skills.OrderBy(skill => skill.hero == 0).ToArray();
                        Render(0);
                    });
                    foreach (Transform child in row)
                        child.gameObject.SetActive(child.name is "Bg" or "HeroIcon" or "Skill");
                    foreach (Transform child in row.Find("HeroIcon"))
                        child.gameObject.SetActive(child.name is "Bg" or "Icon" or "select");
                    foreach (Transform child in row.Find("Skill"))
                        child.gameObject.SetActive(child.name is "Name" or "Type");
                    Place(row.Find("Bg"), 0, 0, 1, 1);
                    button.targetGraphic.raycastTarget = true;
                    Place(row.Find("HeroIcon"), .02f, .09f, .15f, .91f);
                    // The source background spans an entire profile row. Constrain it to this portrait.
                    Place(row.Find("HeroIcon/Bg"), 0, 0, 1, 1);
                    Place(row.Find("HeroIcon/Icon"), .03f, .03f, .97f, .97f);
                    Place(row.Find("Skill"), .17f, 0, 1, 1);
                    Place(row.Find("Skill/Type"), .87f, .18f, .99f, .82f);
                    Place(row.Find("Skill/Name"), .01f, .05f, .86f, .95f);
                    var label = row.Find("Skill/Name").GetComponent<Text>();
                    label.font = font;
                    label.color = Color.white;
                    label.alignment = TextAnchor.MiddleLeft;
                    label.supportRichText = false;
                    label.horizontalOverflow = HorizontalWrapMode.Wrap;
                    label.resizeTextForBestFit = true;
                    label.resizeTextMinSize = 15;
                    label.resizeTextMaxSize = 23;
                }
                previous = RosterCommand("Previous Chess Pool", panel, font, Vector2.zero,
                    new Vector2(.22f, .11f), () => Render(page - 1));
                next = RosterCommand("Next Chess Pool", panel, font, new Vector2(.78f, 0),
                    new Vector2(1, .11f), () => Render(page + 1));
                pageLabel = Label("Chess Pool Page", panel, font, "", 21, new Vector2(.23f, 0), new Vector2(.77f, .11f));
                LegacyPlayerCareerHeroCatalogView.Fit(pageLabel);
            }

            internal void Show(LegacyPlayerCareer career, LegacyCareerChessParticipant player, bool ladder, bool showTalents,
                LegacyCareerChessBoard board, int actorIndex)
            {
                this.board = board;
                this.actorIndex = actorIndex;
                preview = null;
                panel.gameObject.SetActive(career != null);
                if (career == null)
                    return;
                owner = player;
                talents = showTalents ? career.ChessOwnedTalents(player.MemberId, ladder) : null;
                entries = showTalents ? null : career.ChessHeroPool(player.MemberId, ladder);
                canInspect = ladder;
                selected = -1;
                Render(0);
            }

            internal bool BackToList()
            {
                if (selected < 0)
                    return false;
                selected = -1;
                Render(listPage);
                return true;
            }

            private void HoverTalent(int slot, bool hovering)
            {
                if (talents == null || selected >= 0 || !talentButtons[slot].interactable || previews[slot] == null)
                    return;
                var first = previews[slot][0];
                talentRows[slot].Find("Desc").GetComponent<Text>().text = hovering
                    ? EffectLine(first)
                    : summaries[slot];
            }

            private static string EffectSubject(LegacyCareerChessBoard.TalentPreview effect)
            {
                string subject = effect.Self ? Localize("施法者", "Caster") : Localize("目标", "Target");
                if (effect.OnDeath)
                    subject += Localize(" · 目标死亡时", " · On target death");
                else if (effect.Chance < 1)
                    subject += Localize($" · 触发率 {effect.Chance:0.##%}", $" · {effect.Chance:0.##%} chance");
                if (effect.Turns > 0)
                    subject += Localize($" · {effect.Turns} 回合", effect.Turns == 1 ? " · 1 turn" : $" · {effect.Turns} turns");
                return subject;
            }

            internal static string EffectLine(LegacyCareerChessBoard.TalentPreview effect) =>
                EffectSubject(effect) + " · " + EffectText(effect);

            private static string EffectText(LegacyCareerChessBoard.TalentPreview effect)
            {
                if (effect.ShieldFormula is { } shield)
                    return LegacyPlayerCareerRelationView.ShieldDescription(shield.Source, effect.Value.ToString("0.##"),
                        calculated: shield.Result);
                string damage = effect.Magic ? Localize("魔法伤害", "Magic damage") : Localize("物理伤害", "Physical damage");
                return effect.Kind switch
                {
                    PreviewKind.Damage => Localize($"{damage} {effect.Value:0.##}（基础值）",
                        $"{damage} {effect.Value:0.##} (base)"),
                    PreviewKind.Action => Localize("行动值 ", "Action ") + effect.Value.ToString("+0.##;-0.##;0"),
                    PreviewKind.Shift => Localize("尝试移至目标身边", "Try to move next to the target"),
                    PreviewKind.Push => Localize("有概率改变目标位置", "Chance to displace the target"),
                    _ => Roster.DescribeEffect(effect.Modifier, effect.Ability, effect.Value)
                };
            }

            private void RenderTalentEffects(int requested)
            {
                int pages = Math.Max(1, (preview.Count + rows.Length - 1) / rows.Length);
                page = Mathf.Clamp(requested, 0, pages - 1);
                previous.interactable = page > 0;
                next.interactable = page + 1 < pages;
                talentCaption.text = Localize("返回天赋", "Back to talents");
                pageLabel.text = talents[selected].DisplayName + $"  {page + 1}/{pages}";
                for (int i = 0; i < rows.Length; i++)
                {
                    int index = page * rows.Length + i;
                    var row = talentRows[i];
                    row.gameObject.SetActive(index < preview.Count);
                    talentButtons[i].interactable = false;
                    if (index >= preview.Count)
                        continue;
                    var effect = preview[index];
                    var icon = row.Find("Icon").GetComponent<Image>();
                    string path = talents[selected].icon;
                    icon.sprite = string.IsNullOrEmpty(path) ? null : Resources.Load<Sprite>(path);
                    icon.enabled = icon.sprite != null;
                    icon.preserveAspect = true;
                    var name = row.Find("Name").GetComponent<Text>();
                    name.color = new Color32(255, 219, 135, 255);
                    name.text = EffectSubject(effect);
                    row.Find("Desc").GetComponent<Text>().text = EffectText(effect);
                }
            }

            private void Render(int requested)
            {
                bool list = selected < 0;
                if (talents != null && !list)
                {
                    RenderTalentEffects(requested);
                    return;
                }
                if (talents != null)
                    talentCaption.text = Localize("返回资料", "Back to details");
                if (talents == null)
                    caption.text = list ? Localize("返回资料", "Back to details") : Localize("返回英雄池", "Back to pool");
                int count = talents?.Length ?? (list ? entries.Length : learned.Length);
                int pages = Math.Max(1, (count + rows.Length - 1) / rows.Length);
                page = Mathf.Clamp(requested, 0, pages - 1);
                previous.interactable = page > 0;
                next.interactable = page + 1 < pages;
                previous.GetComponentInChildren<Text>().text = Localize("上一页", "Previous");
                next.GetComponentInChildren<Text>().text = Localize("下一页", "Next");
                for (int i = 0; i < rows.Length; i++)
                {
                    int index = page * rows.Length + i;
                    talentRows[i].gameObject.SetActive(talents != null && index < count);
                    if (talents == null)
                        continue;
                    rows[i].gameObject.SetActive(false);
                    if (index >= count)
                        continue;
                    var talent = talents[index];
                    previews[i] = board.PreviewTalentEffects(actorIndex, (uint)talent.id);
                    talentButtons[i].interactable = previews[i].Count > 0;
                    var icon = talentRows[i].Find("Icon").GetComponent<Image>();
                    icon.sprite = string.IsNullOrEmpty(talent.icon) ? null : Resources.Load<Sprite>(talent.icon);
                    icon.enabled = icon.sprite != null;
                    icon.preserveAspect = true;
                    bool equipped = owner.TalentId == talent.id;
                    var name = talentRows[i].Find("Name").GetComponent<Text>();
                    name.text = talent.DisplayName + (equipped ? Localize(" · 已装备", " · Equipped") : "");
                    if (talentButtons[i].interactable)
                        name.text += Localize(" · 查看效果", " · View effects");
                    name.color = equipped ? new Color32(255, 219, 135, 255) : Color.white;
                    string detail = equipped && LegacyCareerChessBoard.InspectTalent(owner) is { } skillInfo
                        ? TalentReachText(skillInfo.Target, skillInfo.Range, skillInfo.Area)
                        : LegacyPlayerCareer.TalentRequirement(talent);
                    string cost = LegacyCareerChessBoard.TalentCost((uint)talent.id) is int spirit
                        ? Localize($"消耗 {spirit} 精神", $"Cost {spirit} spirit")
                        : Localize("本局无法使用", "Unavailable in this encounter");
                    talentRows[i].Find("Desc").GetComponent<Text>().text = summaries[i] =
                        detail.Length == 0 ? cost : $"{cost} · {detail}";
                }
                if (talents != null)
                {
                    pageLabel.text = count == 0 ? Localize("暂无比赛天赋", "No match talents") :
                        Localize("持有的比赛天赋", "Owned match talents") + $"  {page + 1}/{pages}";
                    return;
                }
                pageLabel.text = count == 0 ? Localize("暂无已学技巧", "No learned skills") :
                    (list ? canInspect ? Localize("头像看英雄池 · 右键看资料", "Portrait for pool · Right-click for details") :
                        Localize("最高星级技巧", "Top skills by star rating") :
                        Localize("已学技巧 · 点击查看英雄", "Learned skills · Click for hero details")) + $"  {page + 1}/{pages}";
                for (int i = 0; i < rows.Length; i++)
                {
                    int index = page * rows.Length + i;
                    var row = rows[i].transform;
                    row.gameObject.SetActive(index < count);
                    if (index >= count)
                        continue;
                    rows[i].interactable = canInspect;
                    portraits[i].enabled = canInspect;
                    portraits[i].targetGraphic.raycastTarget = canInspect;
                    var entry = entries[list ? index : selected];
                    var hero = LegacyPlayerCareer.Training.heroes.First(item => item.id == entry.Hero);
                    var skill = list ? entry.Skills[0] : learned[index];
                    var rules = LegacyPlayerCareer.ResearchRules;
                    var attack = Array.Find(rules.attacks, item => item.id == skill.id);
                    var effect = Array.Find(rules.effects, item => item.id == skill.effect);
                    row.Find("HeroIcon/select").gameObject.SetActive(!list);
                    row.Find("HeroIcon/Bg").GetComponent<Image>().color = LegacyOpeningMobaPickSelector.MasteryColor(skill.level);
                    row.Find("HeroIcon/Icon").GetComponent<Image>().sprite = Resources.Load<Sprite>(hero.portrait);
                    var icon = row.Find("Skill/Type").GetComponent<Image>();
                    icon.sprite = string.IsNullOrEmpty(attack?.icon) ? null : Resources.Load<Sprite>(attack.icon);
                    icon.preserveAspect = true;
                    icon.enabled = icon.sprite != null;
                    string bonus = string.IsNullOrEmpty(skill.DisplayEffect) ? "" : " · " + skill.DisplayEffect;
                    string description = list || effect == null ? "" : "\n" + effect.DisplayDescription;
                    string group = list ? "" : skill.hero == 0 ? Localize(" · 通用", " · General") :
                        Localize(" · 专属", " · Hero-specific");
                    row.Find("Skill/Name").GetComponent<Text>().text =
                        $"{hero.DisplayName}   {skill.level} ★{group}\n{skill.DisplayName}{bonus}{description}";
                }
            }
        }

        // Read the suspended frame. Browsing either team must never advance the action clock.
        private sealed class Roster
        {
            private readonly LegacyCareerChessView view;
            private readonly RectTransform overlay;
            private readonly RectTransform sheet, changeMember;
            private readonly Button entry, summary, current, previous, next, changeTeam, resume, toggle, goldToggle, ally, enemy;
            private readonly Text memberNumber;
            private readonly Text milestones, economy;
            private int selectedIndex;
            private enum Tab { Details, Effects, Heroes, Talents }
            private Tab tab;
            private bool showingHero, showingGold, resumeFromProfile;
            private readonly MemberPool pool;
            private readonly Button poolToggle, talentsToggle;
            private readonly Button effectsToggle, effectsPrevious, effectsNext;
            private readonly RectTransform effectsPanel;
            private readonly RectTransform[] effectRows = new RectTransform[5];
            private readonly Text effectPageLabel;
            private int effectPage;
            // BattleResult authors different frames for the two teams. A short
            // encounter can have its first red participant well before index 5.
            private readonly Button[] slots = new Button[10], members = new Button[10];
            private readonly Material gray = Resources.Load<Material>("UI/UIGray");
            private readonly Sprite tabNormal, tabActive, blueLink, redLink;
            private readonly Text heading, hero, stats, encounter, skills;
            private readonly Image portrait;
            private readonly Button profile;
            private Combatants champions;
            private LegacyPlayerCareerHeroCatalogView poolDetails;
            private LegacyPlayerCareerMemberHeroes memberHeroes;
            private RectTransform memberLayer;
            private LegacyPlayerCareerCoachRosterView.Battle players;
            private bool HasPlayers => view.career != null &&
                view.frame.Pieces.All(piece => piece.Participant.Combat?.RoleLevel != null);
            internal bool Open => overlay.gameObject.activeSelf;

            private static Button MemberCard(Transform panel, Transform body, Font font, bool blue, int slot, Sprite selection)
            {
                var info = (RectTransform)Object.Instantiate(body.Find(blue ? "PlayerInfo" : "PlayerInfo (1)"), panel, false);
                info.anchorMin = info.anchorMax = new Vector2(blue ? .142f : .858f, .778f - slot * .148f);
                info.anchoredPosition = Vector2.zero;
                // Keep level, portrait, hero and the original frame, replacing
                // the result-only gold line with this encounter's live state.
                info.Find("eco").gameObject.SetActive(false);
                var label = info.Find("txt_name").GetComponent<Text>();
                label.gameObject.SetActive(true);
                label.transform.SetAsLastSibling();
                label.color = Color.white;
                Place(label.transform, blue ? .21f : .34f, .08f, blue ? .66f : .79f, .92f);
                info.Find("lv").SetAsLastSibling();
                var lane = Object.Instantiate(body.Find("PositionBg"), info, false);
                lane.name = "PositionBg";
                Place(lane, blue ? .68f : .12f, .79f, blue ? .88f : .32f, 1.06f);
                Place(lane.Find("position"), .08f, .05f, .92f, .95f);
                foreach (var text in info.GetComponentsInChildren<Text>(true))
                {
                    text.font = font;
                    text.supportRichText = false;
                    text.alignment = TextAnchor.MiddleCenter;
                    text.resizeTextForBestFit = true;
                    text.resizeTextMinSize = 13;
                    text.resizeTextMaxSize = text == label ? 23 : 20;
                    text.text = "";
                }
                foreach (var graphic in info.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
                var mark = info.Find("selected").GetComponent<Image>();
                mark.transform.SetAsLastSibling();
                mark.sprite = selection;
                mark.type = Image.Type.Sliced;
                mark.color = new Color32(255, 204, 107, 255);
                // TeamRed/Bg is mirrored. A single forward-facing hit surface
                // keeps the complete card clickable on either side.
                var hit = Rect("Hit", info, Vector2.zero, Vector2.one).gameObject.AddComponent<Image>();
                var button = info.gameObject.AddComponent<Button>();
                button.targetGraphic = hit;
                var colors = button.colors;
                colors.fadeDuration = 0f;
                colors.normalColor = colors.selectedColor = Color.clear;
                colors.highlightedColor = new Color(1, 1, 1, .12f);
                colors.pressedColor = new Color(1, 1, 1, .2f);
                button.colors = colors;
                return button;
            }

            internal Roster(LegacyCareerChessView view, Font font)
            {
                this.view = view;
                overlay = Rect("Player Career Chess Roster Overlay", view.root, Vector2.zero, Vector2.one);
                overlay.gameObject.AddComponent<Image>().color = new Color(.015f, .035f, .07f, .48f);
                sheet = (RectTransform)LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Chess/combatants",
                    overlay, "UICareerTeamMember", font).transform;
                foreach (var text in sheet.GetComponentsInChildren<Text>(true))
                {
                    text.supportRichText = false;
                    text.resizeTextForBestFit = true;
                    text.resizeTextMinSize = 16;
                    text.resizeTextMaxSize = 30;
                    text.alignment = TextAnchor.MiddleCenter;
                }
                // Both WarChessUI triggers must remain outside the suspended team sheet.
                // The original ShowAllDetail and ShowCurrentPlayerDetail both
                // immediately switch UICareerTeamMember to UICareerChampion.
                entry = LegacyOpeningCareerMenu.Bind(sheet, "BtnOverview", "Player Career Chess Roster",
                    () => view.OpenRoster(0, RosterPage.Profile));
                summary = view.ViewButton("Player Career Chess Overview", font, "",
                    new Vector2(.83f, .762f), new Vector2(.975f, .813f), () =>
                    {
                        bool clearing = view.board.ClearingDanger;
                        int actor = clearing || view.frame.ActivePiece?.Participant.IsManual == true ?
                            Mathf.Max(0, view.frame.ActiveIndex) : 0;
                        view.OpenRoster(actor, clearing ? RosterPage.Stats : RosterPage.Milestones);
                    });
                current = LegacyOpeningCareerMenu.Bind(sheet, "Button_Detail", "Player Career Chess Current Hero",
                    view.InspectCurrentActor);
                entry.transform.SetParent(view.root, false);
                current.transform.SetParent(view.root, false);
                Place(entry.transform, .029f, .944f, .077f, .984f);
                Place(entry.transform.Find("icon"), .31f, .19f, .69f, .81f);
                entry.transform.Find("Text").gameObject.SetActive(false);
                view.BindHint(entry, () => view.ShowActionHint(Localize("查看双方选手和英雄资料。", "Inspect players and heroes on both teams."),
                    Localize("参战详情", "Combatants")));
                Place(current.transform, .936f, .819f, .975f, .88f);
                Place(current.transform.Find("icon"), .28f, .25f, .72f, .75f);
                overlay.SetAsLastSibling();
                heading = sheet.Find("Bg/Title").GetComponent<Text>();
                heading.name = "Player Career Chess Paused";
                var panel = Rect("Roster", sheet, new Vector2(.02f, .01f), new Vector2(.98f, .99f));
                var atlas = Resources.LoadAll<Sprite>("PlayerCareer/CareerUI");
                Sprite Art(string name) => atlas.Single(sprite => sprite.name == name);
                tabNormal = Art("button_4");
                tabActive = Art("button_5");
                blueLink = Art("kuang_blue");
                redLink = Art("kuang_red");
                var selection = Art("kuang_xuanze1");
                var result = Resources.Load<GameObject>("PlayerCareer/Chess/battle_result").transform.Find("Content");
                for (int side = 0; side < 2; side++)
                {
                    var body = result.Find((side == 0 ? "TeamBlue" : "TeamRed") + "/Player/Content");
                    for (int slot = 0; slot < 5; slot++)
                        slots[side * 5 + slot] = MemberCard(panel, body, font, side == 0, slot, selection);
                }
                var backdrop = Rect("Encounter Sheet", panel, new Vector2(.28f, .12f),
                    new Vector2(.72f, .851f)).gameObject.AddComponent<Image>();
                backdrop.sprite = Art("bg_fuchuang");
                backdrop.type = Image.Type.Sliced;
                backdrop.raycastTarget = false;
                portrait = Rect("Hero Portrait", panel, new Vector2(.298f, .775f),
                    new Vector2(.347f, .847f)).gameObject.AddComponent<Image>();
                portrait.preserveAspect = true;
                profile = RosterCommand("Player Career Chess Full Profile", panel, font,
                    new Vector2(.28f, .72f), new Vector2(.394f, .768f), ShowChampion, Art("button_3"));
                var portraitButton = portrait.gameObject.AddComponent<Button>();
                portraitButton.targetGraphic = portrait;
                portraitButton.onClick.AddListener(ShowChampion);
                hero = Label("Player Career Chess Hero", panel, font, "", 24,
                    new Vector2(.35f, .773f), new Vector2(.70f, .85f));
                effectsToggle = RosterCommand("Toggle Player Career Chess Effects", panel, font,
                    new Vector2(.606f, .72f), new Vector2(.72f, .768f), () =>
                    {
                        tab = tab == Tab.Effects ? Tab.Details : Tab.Effects;
                        Select(selectedIndex);
                    }, tabNormal);
                effectsPanel = Rect("Player Career Chess Effects", panel, new Vector2(.28f, .13f), new Vector2(.72f, .71f));
                for (int i = 0; i < effectRows.Length; i++)
                {
                    var row = (RectTransform)LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Chess/battle_effect",
                        effectsPanel, "Battle Effect " + i, font).transform;
                    effectRows[i] = row;
                    float top = .98f - .17f * i;
                    Place(row, 0, top - .15f, 1, top);
                    Place(row.Find("IconBg"), .01f, .13f, .09f, .87f);
                    Place(row.Find("IconBg/Kuang"), -.03f, -.03f, 1.03f, 1.03f);
                    Place(row.Find("Icon"), .02f, .22f, .08f, .78f);
                    row.Find("Icon").GetComponent<Image>().preserveAspect = true;
                    Place(row.Find("Desc"), .12f, .05f, .74f, .95f);
                    Place(row.Find("TimeBg"), .75f, .2f, 1, .8f);
                    Place(row.Find("Time"), .76f, .21f, .99f, .79f);
                    foreach (var label in row.GetComponentsInChildren<Text>(true))
                    {
                        label.resizeTextForBestFit = true;
                        label.resizeTextMinSize = 16;
                        label.resizeTextMaxSize = 24;
                    }
                }
                effectsPrevious = RosterCommand("Previous Chess Effects", effectsPanel, font,
                    Vector2.zero, new Vector2(.23f, .11f), () => ShowEffects(effectPage - 1));
                effectsNext = RosterCommand("Next Chess Effects", effectsPanel, font,
                    new Vector2(.77f, 0), new Vector2(1, .11f), () => ShowEffects(effectPage + 1));
                effectPageLabel = Label("Chess Effects Page", effectsPanel, font, "", 22,
                    new Vector2(.23f, 0), new Vector2(.77f, .11f));
                stats = Label("Player Career Chess Attributes", panel, font, "", 21,
                    new Vector2(.30f, .49f), new Vector2(.70f, .71f));
                encounter = Label("Player Career Chess Totals", panel, font, "", 19,
                    new Vector2(.30f, .345f), new Vector2(.70f, .48f));
                encounter.color = new Color32(255, 219, 135, 255);
                skills = Label("Player Career Chess Skills", panel, font, "", 19,
                    new Vector2(.29f, .125f), new Vector2(.71f, .335f));
                milestones = Label("Player Career Chess Milestones", panel, font, "", 19,
                    new Vector2(.28f, .465f), new Vector2(.72f, .715f));
                economy = Label("Player Career Chess Economy", panel, font, "", 18,
                    new Vector2(.28f, .36f), new Vector2(.72f, .46f));
                economy.color = encounter.color;
                ally = Link("Player Career Chess Ally", .245f, true);
                enemy = Link("Player Career Chess Enemy", .13f, false);
                var bar = sheet.Find("BottomBar");
                changeMember = (RectTransform)bar.Find("BtnChangeMember");
                Place(changeMember, .02f, .08f, .21f, .92f);
                memberNumber = changeMember.GetComponentInChildren<Text>();
                Place(memberNumber.transform, .25f, 0, .75f, 1);
                previous = LegacyOpeningCareerMenu.Bind(changeMember, "BtnL", "Previous Player Career Chess Member", () => Cycle(-1));
                next = LegacyOpeningCareerMenu.Bind(changeMember, "BtnR", "Next Player Career Chess Member", () => Cycle(1));
                Place(previous.transform, 0, .15f, .24f, .85f);
                Place(next.transform, .76f, .15f, 1, .85f);
                previous.image.preserveAspect = next.image.preserveAspect = true;
                changeTeam = Command("BtnChangeTeam", "Switch Player Career Chess Team", .22f, () =>
                {
                    var pieces = view.frame.Pieces;
                    for (int i = 0; i < pieces.Count; i++)
                        if (pieces[i].Side != pieces[selectedIndex].Side)
                        {
                            Select(i);
                            break;
                        }
                });
                toggle = Command("BtnChangeToHero", "Toggle Player Career Chess Hero", .41f, () =>
                {
                    showingGold = false;
                    tab = Tab.Details;
                    showingHero = !showingHero;
                    Select(selectedIndex);
                });
                goldToggle = Command("BtnHero", "Toggle Player Career Chess Gold", .60f, () =>
                {
                    tab = Tab.Details;
                    showingGold = !showingGold;
                    showingHero = true;
                    Select(selectedIndex);
                });
                // The source Space glyph switches talent/hero pools, not gold milestones.
                goldToggle.transform.Find("Image").gameObject.SetActive(false);
                Place(goldToggle.GetComponentInChildren<Text>().transform, 0, 0, 1, 1);
                poolToggle = PoolTab("Toggle Chess Hero Pool", .388f, Tab.Heroes);
                talentsToggle = PoolTab("Toggle Chess Talents", .497f, Tab.Talents);
                pool = new MemberPool(panel, font, poolToggle.GetComponentInChildren<Text>(true),
                    talentsToggle.GetComponentInChildren<Text>(true), InspectPoolHero, OpenMemberHeroes);
                resume = Command("BtnBack", "Resume Player Career Chess", .79f, () => view.TryCloseRoster());
                foreach (var button in sheet.GetComponentsInChildren<Button>(true))
                    button.navigation = new Navigation { mode = Navigation.Mode.None };
                Hide();

                Button PoolTab(string name, float left, Tab page) => RosterCommand(name, panel, font,
                    new Vector2(left, .72f), new Vector2(left + .115f, .768f), () =>
                    {
                        if (tab == page && pool.BackToList())
                            return;
                        tab = tab == page ? Tab.Details : page;
                        Select(selectedIndex);
                    }, tabNormal);

                Button Link(string name, float bottom, bool sameSide)
                {
                    var link = RosterCommand(name, panel, font, new Vector2(.288f, bottom),
                        new Vector2(.712f, bottom + .105f), () => Follow(sameSide), blueLink);
                    var icon = Rect("Linked Hero", link.transform, new Vector2(.04f, .13f),
                        new Vector2(.15f, .87f)).gameObject.AddComponent<Image>();
                    icon.preserveAspect = true;
                    icon.raycastTarget = false;
                    Place(link.transform.Find("Text"), .16f, .05f, .95f, .95f);
                    return link;
                }

                Button Command(string path, string name, float left, UnityEngine.Events.UnityAction action)
                {
                    var button = LegacyOpeningCareerMenu.Bind(bar, path, name, action);
                    Place(button.transform, left, .08f, left + .18f, .92f);
                    Place(button.GetComponentInChildren<Text>().transform, .24f, 0, 1, 1);
                    var icon = button.transform.Find("Image") ?? button.transform.Find("Btn");
                    Place(icon, .025f, .24f, .23f, .76f);
                    icon.GetComponent<Image>().preserveAspect = true;
                    button.targetGraphic = button.GetComponentInChildren<Text>();
                    button.targetGraphic.raycastTarget = true;
                    return button;
                }
            }

            internal void Fit()
            {
                if (memberHeroes?.IsOpen == true)
                {
                    FitMemberLayer();
                    memberHeroes.UpdateShortcuts();
                    return;
                }
                if (poolDetails?.IsOpen == true)
                {
                    poolDetails.Resize();
                    return;
                }
                if (players?.Open == true)
                {
                    players.Resize();
                    return;
                }
                if (champions?.Open == true)
                {
                    champions.Resize();
                    return;
                }
                var size = view.root.rect.size;
                sheet.localScale = Vector3.one * Mathf.Min(size.x / 1920f, size.y / 1080f);
            }

            private void ShowChampion()
            {
                if (!profile.interactable || !Open)
                    return;
                champions ??= new Combatants(overlay, hero.font, CloseChampion,
                    InspectPlayer, ShowBattle);
                var participants = view.frame.Pieces.Select((piece, i) =>
                    new Combatants.Member(piece.Participant, piece.Side, view.PlayerName(piece), piece.HeroLevel,
                        view.board.InspectEncounter(i).Gold, piece.IsAlive)).ToArray();
                champions.Show(participants, selectedIndex, view.board, HasPlayers);
                sheet.gameObject.SetActive(false);
            }

            private void CloseChampion()
            {
                if (resumeFromProfile)
                    view.CloseRoster();
                else
                    sheet.gameObject.SetActive(true);
            }

            private void InspectPlayer(int index)
            {
                if (!HasPlayers)
                {
                    // With no career role data the combat sheet itself is the player page.
                    resumeFromProfile = false;
                    BackToRoster(index);
                    return;
                }
                players ??= new LegacyPlayerCareerCoachRosterView.Battle(overlay, hero.font, ClosePlayer, selected =>
                {
                    if (selected != selectedIndex)
                        Select(selected);
                    ShowChampion();
                }, AimTalent, InspectPoolHero, OpenMemberHeroes);
                players.Show(view.career, view.frame, view.board, index, view.ladder);
            }

            private void FitMemberLayer() => memberLayer.localScale = Vector3.one *
                Mathf.Min(overlay.rect.width / 1920f, overlay.rect.height / 1080f);

            private void OpenMemberHeroes(int index, int heroId)
            {
                if (!Open || !view.ladder || view.career == null || memberHeroes?.IsOpen == true)
                    return;
                if (memberLayer == null)
                {
                    memberLayer = Rect("Chess Full Hero Pool", overlay, Vector2.one * .5f, Vector2.one * .5f);
                    memberLayer.sizeDelta = new Vector2(1920, 1080);
                    memberLayer.gameObject.AddComponent<Image>().color = new Color(.015f, .035f, .07f, .95f);
                    memberHeroes = new LegacyPlayerCareerMemberHeroes(memberLayer, hero.font, () =>
                    {
                        memberLayer.gameObject.SetActive(false);
                        EventSystem.current?.SetSelectedGameObject(null);
                        Fit();
                    });
                }
                EventSystem.current?.SetSelectedGameObject(null);
                memberLayer.gameObject.SetActive(true);
                memberLayer.SetAsLastSibling();
                FitMemberLayer();
                var actor = view.frame.Pieces[index].Participant;
                memberHeroes.Show(view.career, heroId, view.MemberHead(actor),
                    view.career.LadderMemberSkills(actor.MemberId), actor.MemberId == 0, readOnly: true);
            }

            // Keep the source list mounted under the modal so its scroll, selected skill and page survive Back.
            private void InspectPoolHero(int[] heroes, int id)
            {
                if (!Open || !view.ladder || poolDetails?.IsOpen == true)
                    return;
                EventSystem.current?.SetSelectedGameObject(null);
                poolDetails ??= new LegacyPlayerCareerHeroCatalogView(overlay, hero.font, Fit);
                poolDetails.ShowPickerDetails(heroes, id);
            }

            private void ClosePlayer(int index)
            {
                if (resumeFromProfile)
                    view.CloseRoster();
                else
                    BackToRoster(index);
            }

            private void BackToRoster(int index)
            {
                sheet.gameObject.SetActive(true);
                tab = Tab.Details;
                showingHero = showingGold = false;
                Select(index);
            }

            private void AimTalent(int index, uint talent)
            {
                if (players?.Open != true || view.frame.ActiveIndex != index ||
                    view.frame.ActivePiece?.Participant.IsManual != true || view.board.ActiveTalentId != talent ||
                    view.board.GetLegalTalentTargets().Count == 0)
                    return;
                // This is a shortcut to the HUD selection only. The board records the target click.
                view.CloseRoster();
                view.Choose(Selection.Talent);
            }

            internal bool TryCloseProfile()
            {
                if (memberHeroes?.IsOpen == true)
                {
                    memberHeroes.Back();
                    return true;
                }
                return poolDetails?.TryBack() == true ||
                    players?.Shortcut(KeyCode.Escape) == true || champions?.TryBack() == true;
            }

            // UICareerChampionBattleInfo compares the current panel with unmodified growth at this level.
            private void ShowBattle(int index, Transform panel)
            {
                var piece = view.frame.Pieces[index];
                var combat = piece.Participant.Combat;
                var stats = view.board.InspectCombat(piece);
                var effects = view.board.InspectEffects(index);
                Write("Bg/Attribute", Localize("战斗属性", "Combat stats"));
                Write("LevelText", Localize("等级", "Level"));
                Write("LevelText/Level", piece.HeroLevel.ToString());
                Write("HPText", AbilityLabel(0));
                Write("HPText/HP", HealthText(piece));
                Write("MoveText", Localize("移动范围", "Movement"));
                int tiles = piece.Participant.MoveRange;
                Write("MoveText/MoveRange", Localize($"{tiles} 格", tiles == 1 ? "1 tile" : $"{tiles} tiles"));
                Stat("HPMax", 0, piece.MaximumHealth);
                Stat("AD", 1, stats.Attack);
                Stat("AP", 2, stats.Power);
                Stat("DEF", 3, stats.Armor);
                Stat("RES", 4, stats.Resist);
                Stat("ADP", 5, stats.PhysicalPen);
                Stat("APP", 6, stats.MagicPen);

                var area = panel.Find("Buffs").GetComponent<ScrollRect>();
                var content = area.content;
                var template = content.Find("Item");
                while (content.childCount <= effects.Count)
                {
                    var row = Object.Instantiate(template, content, false);
                    row.name = $"Champion Effect {content.childCount - 2}";
                }
                for (int i = 1; i < content.childCount; i++)
                {
                    var row = content.GetChild(i);
                    row.gameObject.SetActive(i <= effects.Count);
                    if (i <= effects.Count)
                        DrawEffect(row, effects[i - 1]);
                }
                var summary = panel.Find("Champion Effects Summary")?.GetComponent<Text>() ??
                    Label("Champion Effects Summary", panel, hero.font, "", 22,
                        new Vector2(.41f, .91f), new Vector2(.96f, .98f), TextAnchor.MiddleRight);
                summary.text = effects.Count == 0 ? Localize("暂无战斗效果", "No battle effects") :
                    Localize($"战斗效果 {effects.Count}", $"Battle effects: {effects.Count}");
                area.StopMovement();
                LayoutRebuilder.ForceRebuildLayoutImmediate(content);
                area.verticalNormalizedPosition = 1;

                void Write(string path, string text) => panel.Find(path).GetComponent<Text>().text = text;

                void Stat(string field, int ability, float total)
                {
                    var (initial, growth) = combat.BaseGrowth(ability);
                    float raw = initial + growth * (piece.HeroLevel - 1);
                    bool percent = ability is 5 or 6;
                    string unit = percent ? "%" : "";
                    float Display(float number) => percent ? Mathf.Round(number * 10000) / 100 :
                        ability == 0 ? Mathf.Ceil(number) : Mathf.Floor(number);
                    float baseline = Display(raw);
                    float value = Display(total);
                    float delta = value - baseline;
                    string color = delta < 0 ? "FF6868" : "E8B418";
                    Write(field + "Text", ability == 0 ? Localize("生命上限", "Max HP") : AbilityLabel(ability));
                    Write(field + "Text/" + field, $"{value:0.##}{unit}  <color=#{color}>" +
                        $"({baseline:0.##}{delta:+0.##;-0.##;+0}){unit}</color>");
                }
            }

            // Escape is routed once through ExitPracticeMatch for both ladder and match boards.
            internal bool Shortcut(KeyCode key)
            {
                if (memberHeroes?.IsOpen == true)
                    return true;
                if (poolDetails?.IsOpen == true)
                {
                    poolDetails.Shortcut(key);
                    return true;
                }
                if (players?.Shortcut(key) == true || champions?.Shortcut(key) == true)
                    return true;
                Button button = key switch
                {
                    KeyCode.LeftArrow => previous,
                    KeyCode.RightArrow => next,
                    KeyCode.Q => changeTeam,
                    KeyCode.T => toggle,
                    KeyCode.Space => tab == Tab.Talents ? poolToggle : talentsToggle,
                    _ => null
                };
                if (!Open || button == null || !button.isActiveAndEnabled || !button.IsInteractable())
                    return false;
                button.onClick.Invoke();
                return true;
            }

            private void Cycle(int direction)
            {
                var pieces = view.frame.Pieces;
                int index = selectedIndex;
                do
                {
                    index = (index + pieces.Count + direction) % pieces.Count;
                } while (pieces[index].Side != pieces[selectedIndex].Side);
                Select(index);
            }

            internal void UpdateEntry(bool available)
            {
                entry.gameObject.SetActive(available);
                summary.gameObject.SetActive(available);
                summary.GetComponentInChildren<Text>(true).text = Localize("战场总览", "Overview");
                current.gameObject.SetActive(available && view.CurrentActor != null);
                entry.GetComponentInChildren<Text>(true).text = Localize("参战详情", "Combatants");
            }

            internal void Hide()
            {
                memberHeroes?.Hide();
                if (memberLayer != null)
                    memberLayer.gameObject.SetActive(false);
                poolDetails?.Hide();
                players?.Hide();
                champions?.Hide();
                overlay.gameObject.SetActive(false);
                sheet.gameObject.SetActive(true);
            }

            internal void Show(int selected, RosterPage page)
            {
                Fit();
                EventSystem.current?.SetSelectedGameObject(null);
                tab = Tab.Details;
                showingHero = page == RosterPage.Milestones;
                showingGold = false;
                overlay.gameObject.SetActive(true);
                LegacyOpeningModalBackdrop.ShowChess(overlay);
                profile.interactable = view.frame.Pieces.All(piece => piece.Participant.Combat != null);
                resumeFromProfile = page == RosterPage.Profile && profile.interactable;
                profile.GetComponentInChildren<Text>().text = Localize("完整资料", "Full profile");
                changeTeam.GetComponentInChildren<Text>(true).text = Localize("切换队伍", "Switch team");
                bool complete = view.board.IsComplete;
                heading.text = complete ? Localize("遭遇战详情", "Encounter details") : Localize("遭遇战已暂停", "Encounter paused");
                resume.GetComponentInChildren<Text>().text = complete ? Localize("返回战果", "Back to results") :
                    Localize("返回战棋", "Resume encounter");
                var rows = new int[2];
                foreach (var card in slots)
                    card.gameObject.SetActive(false);
                for (int i = 0; i < view.frame.Pieces.Count; i++)
                {
                    var piece = view.frame.Pieces[i];
                    var card = members[i] = slots[piece.Side * 5 + rows[piece.Side]++];
                    card.name = $"Player Career Chess Participant {i}";
                    int index = i;
                    card.onClick.RemoveAllListeners();
                    card.onClick.AddListener(() => { LegacyTitleSettingsView.PlayClick(); Select(index); });
                    var info = card.transform;
                    var face = info.Find("Icon").GetComponent<Image>();
                    var champion = info.Find("champion").GetComponent<Image>();
                    face.sprite = view.MemberHead(piece.Participant);
                    champion.sprite = view.stage.Hero(piece.Participant.HeroId);
                    face.material = champion.material = piece.IsAlive ? null : gray;
                    info.Find("lv/lv").GetComponent<Text>().text = piece.HeroLevel.ToString();
                    info.Find("PositionBg/position").GetComponent<Text>().text = Positions[piece.Participant.Position];
                    string state = !piece.IsAlive ? Localize("阵亡", "Defeated") :
                        !complete && i == view.frame.ActiveIndex ? Localize("行动中", "Acting") : HealthText(piece);
                    if (piece.IsAlive && view.board.Outcome is { AttackerEscaped: true } outcome && piece.Side == outcome.AttackingSide)
                        state = Localize("已撤退", "Retreated");
                    else if (!complete && piece.IsAlive && view.board.ClearingDanger && view.board.InDanger(piece.Location))
                        state = Localize("需移出", "Must move out");
                    info.Find("txt_name").GetComponent<Text>().text =
                        $"{view.teamNames[piece.Side]} · {view.PlayerName(piece)}\n{HeroName(piece)}\n{state}";
                    card.gameObject.SetActive(true);
                }
                Select(selected);
                if (resumeFromProfile)
                    ShowChampion();
            }

            internal static string HeroName(LegacyCareerChessPiece piece) =>
                LegacyPlayerCareer.Training.heroes.First(item => item.id == piece.Participant.HeroId).DisplayName;

            private void Select(int index)
            {
                selectedIndex = index;
                var pieces = view.frame.Pieces;
                for (int i = 0; i < pieces.Count; i++)
                    members[i].transform.Find("selected").gameObject.SetActive(i == index);
                var piece = pieces[index];
                int count = pieces.Count(other => other.Side == piece.Side);
                int number = pieces.Take(index).Count(other => other.Side == piece.Side) + 1;
                memberNumber.text = Localize($"选手 {number}/{count}", $"Player {number}/{count}");
                changeMember.gameObject.SetActive(count > 1);
                changeTeam.gameObject.SetActive(count < pieces.Count);
                var player = piece.Participant;
                var totals = view.board.InspectEncounter(index);
                portrait.sprite = view.stage.Hero(player.HeroId);
                hero.text = $"{view.teamNames[piece.Side]} · {view.PlayerName(piece)}\n{HeroName(piece)}\n" +
                    Localize($"技巧星级 {player.SkillStars}", $"Skill stars {player.SkillStars}");
                showingHero &= player.Combat != null;
                showingGold &= showingHero;
                goldToggle.gameObject.SetActive(player.Combat != null && view.board.GoldBonusesEnabled);
                goldToggle.GetComponentInChildren<Text>(true).text = showingGold ? Localize("关键等级", "Level bonuses") :
                    Localize("金币加成", "Gold bonuses");
                toggle.interactable = player.Combat != null;
                toggle.GetComponentInChildren<Text>().text = showingHero ? Localize("战斗数值", "Combat stats") :
                    Localize("英雄资料", "Hero details");
                bool showingEffects = tab == Tab.Effects;
                bool showingPool = tab is Tab.Heroes or Tab.Talents;
                effectsToggle.GetComponentInChildren<Text>().text = showingEffects
                    ? Localize("返回资料", "Back to details") : Localize("战斗效果", "Battle effects");
                poolToggle.gameObject.SetActive(view.career != null);
                talentsToggle.gameObject.SetActive(view.career != null);
                talentsToggle.GetComponentInChildren<Text>(true).text = tab == Tab.Talents
                    ? Localize("返回资料", "Back to details") : Localize("比赛天赋", "Match talents");
                Place(effectsToggle.transform, view.career == null ? .388f : .606f, .72f, .72f, .768f);
                effectsToggle.image.sprite = showingEffects ? tabActive : tabNormal;
                poolToggle.image.sprite = tab == Tab.Heroes ? tabActive : tabNormal;
                talentsToggle.image.sprite = tab == Tab.Talents ? tabActive : tabNormal;
                poolToggle.GetComponentInChildren<Text>(true).text = Localize("英雄池", "Hero pool");
                pool.Show(showingPool ? view.career : null, player, view.ladder, tab == Tab.Talents, view.board, index);
                bool details = !showingPool && !showingEffects;
                effectsPanel.gameObject.SetActive(showingEffects);
                stats.gameObject.SetActive(details && !showingHero);
                encounter.gameObject.SetActive(details && !showingHero);
                skills.gameObject.SetActive(details && !showingHero);
                milestones.gameObject.SetActive(details && showingHero);
                economy.gameObject.SetActive(details && showingHero);
                ally.gameObject.SetActive(details && showingHero);
                enemy.gameObject.SetActive(details && showingHero && player.Combat.Enemy.Hero != 0);
                if (showingPool)
                    return;
                if (showingEffects)
                {
                    ShowEffects(0);
                    return;
                }
                if (showingHero)
                {
                    ShowHero(piece, totals.Gold);
                    return;
                }
                stats.text = view.PieceText(piece, view.board.Outcome?.Participants[index]);
                if (piece.IsAlive && view.frame.Kind != LegacyCareerChessEventKind.Teamfight &&
                    view.board.InDanger(piece.Location))
                    stats.text += "\n" + view.ZoneText(piece.Location, 0);
                int earned = Mathf.FloorToInt(totals.Gold);
                encounter.text = Localize(
                    $"行动值 {piece.ActionValue:0.#} · 行动速度 {totals.Speed:0.#}\n本次击杀 {totals.Kills} · 助攻 {totals.Assists} · 本次金币 +{earned}\n造成伤害 {totals.Dealt:0.#} · 承受伤害 {totals.Taken:0.#}",
                    $"Action gauge {piece.ActionValue:0.#} · Speed {totals.Speed:0.#}\nEncounter kills {totals.Kills} · Assists {totals.Assists} · Gold earned +{earned}\nDamage dealt {totals.Dealt:0.#} · Taken {totals.Taken:0.#}");
                string talent = Localize("未装备天赋", "No talent equipped");
                if (player.TalentId != 0)
                {
                    var skill = LegacyPlayerCareerDraftRules.QualifierTalent(player.TalentId);
                    talent = skill != null && LegacyCareerChessBoard.TalentCost(player.TalentId) is int cost
                        ? Localize($"天赋 {skill.DisplayName} · 消耗 {cost} 精神",
                            $"Talent {skill.DisplayName} · Cost {cost} spirit")
                        : Localize("本局无法使用该天赋", "Talent unavailable in this encounter");
                }
                skills.text = (player.Combat == null ? "" : AttackText(player.Combat, view.board, index) + "\n") + talent;
            }

            private void ShowEffects(int page)
            {
                var effects = view.board.InspectEffects(selectedIndex);
                int pages = Math.Max(1, (effects.Count + effectRows.Length - 1) / effectRows.Length);
                effectPage = Mathf.Clamp(page, 0, pages - 1);
                effectsPrevious.gameObject.SetActive(pages > 1);
                effectsNext.gameObject.SetActive(pages > 1);
                effectsPrevious.interactable = effectPage > 0;
                effectsNext.interactable = effectPage + 1 < pages;
                effectsPrevious.GetComponentInChildren<Text>(true).text = Localize("上一页", "Previous");
                effectsNext.GetComponentInChildren<Text>(true).text = Localize("下一页", "Next");
                effectPageLabel.text = effects.Count == 0 ? Localize("暂无战斗效果", "No battle effects") :
                    Localize("战斗效果", "Battle effects") + $"  {effectPage + 1}/{pages}";
                Place(effectPageLabel.transform, .23f, effects.Count == 0 ? .4f : 0, .77f, effects.Count == 0 ? .6f : .11f);
                for (int i = 0; i < effectRows.Length; i++)
                {
                    int index = effectPage * effectRows.Length + i;
                    var row = effectRows[i];
                    row.gameObject.SetActive(index < effects.Count);
                    if (index >= effects.Count)
                        continue;
                    DrawEffect(row, effects[index]);
                }
            }

            private void DrawEffect(Transform row, (EffectKind, int, float, int, EffectSource, int) effect)
            {
                var (kind, ability, value, turns, source, threshold) = effect;
                string description = DescribeEffect(kind, ability, value);
                view.PaintEffect(row.Find("Icon").GetComponent<Image>(), row.Find("IconBg").GetComponent<Image>(),
                    row.Find("IconBg/Kuang").GetComponent<Image>(), kind, ability, value);
                if (source == EffectSource.Gold && ability == 0)
                    description += Localize("（升级或重置生命时更新）", " (on level-up or HP reset)");
                row.Find("Desc").GetComponent<Text>().text = description;
                row.Find("Time").GetComponent<Text>().text = source switch
                {
                    EffectSource.Level => Localize($"{threshold} 级", $"Lv. {threshold}"),
                    EffectSource.Gold => Localize($"{threshold} 金币", $"{threshold} gold"),
                    EffectSource.Passive => Localize("被动技巧", "Passive skill"),
                    EffectSource.HeroLink => Localize("英雄搭配", "Hero link"),
                    _ => Localize($"剩余 {turns} 回合", turns == 1 ? "1 turn left" : $"{turns} turns left")
                };
            }

            internal static string DescribeEffect(EffectKind kind, int ability, float value)
            {
                string amount = value.ToString("0.##");
                string percent = value.ToString("+0.##%;-0.##%;0%");
                switch (kind)
                {
                    case EffectKind.PlayerTransfer:
                        string transfer = value.ToString("+0.##;-0.##;0");
                        return ability == 1
                            ? Localize($"单杀转移 {transfer}（仅标记）", $"Solo Kill transfer {transfer} (display only)")
                            : Localize($"团战转移 {transfer}（仅标记）", $"Teamfight transfer {transfer} (display only)");
                    case EffectKind.ActionReset: return Localize($"回合结束行动值设为 {amount}", $"End-of-turn action set to {amount}");
                    case EffectKind.MoveLock: return Localize("无法移动", "Cannot move");
                    case EffectKind.Shield: return Localize($"通用护盾 {amount}", $"Universal shield {amount}");
                    case EffectKind.PhysicalShield: return Localize($"物理护盾 {amount}", $"Physical shield {amount}");
                    case EffectKind.MagicShield: return Localize($"魔法护盾 {amount}", $"Magic shield {amount}");
                    case EffectKind.Speed: return Localize($"行动速度修正 {percent}", $"Action speed modifier {percent}");
                }
                return kind == EffectKind.AttributeScale
                    ? AbilityLabel(ability) + " " + percent
                    : Bonus(ability, value);
            }

            private void ShowHero(LegacyCareerChessPiece piece, float earned)
            {
                var combat = piece.Participant.Combat;
                var levels = combat.LevelBonuses.GroupBy(b => b.Level).OrderBy(group => group.Key);
                milestones.text = Localize($"关键等级 · 当前 {piece.HeroLevel} 级", $"Level milestones · Lv. {piece.HeroLevel}") +
                    "\n" + string.Join("\n", levels.Select(group =>
                        (group.Key <= piece.HeroLevel ? Localize("已达", "Met") : Localize("未达", "Not reached")) +
                        $"  Lv. {group.Key}   " + string.Join(" · ", group.Select(b => Bonus(b.Ability, b.Value)))));
                int gold = Mathf.FloorToInt(combat.EntryGold + earned);
                int reached = combat.GoldSteps.Count(step => step.Gold <= gold);
                int count = combat.GoldSteps.Count;
                string bands = view.board.GoldBonusesEnabled ? string.Join(" / ", combat.GoldSteps.Select(step => step.Gold)) :
                    Localize("旧对局未启用金币加成", "Gold bonuses off in legacy encounter");
                if (showingGold)
                {
                    milestones.text = Localize("金币加成", "Gold bonuses") + "\n" +
                        string.Join("\n", combat.GoldSteps.Select(step =>
                            (gold >= step.Gold ? Localize("已达", "Met") : Localize("未达", "Not reached")) +
                            $"  {step.Gold}   " + Bonus(step.Ability, step.Value)));
                    bands = combat.GoldSteps.Any(step => step.Ability == 0)
                        ? Localize("生命上限在升级或重置生命时更新", "Max HP updates on level-up or HP reset")
                        : Localize("各档加成累积，穿透上限为 100%", "Bonuses stack. Penetration caps at 100%.");
                }
                economy.text = Localize($"局内金币 {gold} · 已达 {reached}/{count} 档\n{bands}",
                    $"Match gold {gold} · Milestones {reached}/{count}\n{bands}");
                ShowLink(ally, combat.Ally, true);
                if (combat.Enemy.Hero != 0)
                    ShowLink(enemy, combat.Enemy, false);
            }

            private void ShowLink(Button button, LegacyCareerChessCombatStats.Link link, bool sameSide)
            {
                int other = view.board.LinkedParticipant(selectedIndex, sameSide);
                string name = LegacyPlayerCareer.Training.heroes.First(h => h.id == link.Hero).DisplayName;
                string team = sameSide ? Localize("同队", "Ally") : Localize("对阵", "Enemy");
                string state = !view.board.HeroLinksEnabled ? Localize("旧对局未启用", "Off in legacy encounter") :
                    other < 0 ? Localize("未参战", "Absent") :
                    !view.frame.Pieces[selectedIndex].IsAlive || !view.frame.Pieces[other].IsAlive ? Localize("阵亡失效", "Inactive after death") :
                    link.Ability == 0 ? Localize("配置值，不改变生命", "Listed only · HP unchanged") :
                    link.Ability is 1 or 2 ? Localize("仅面板，普攻用基础值", "Stats only · Attacks use base power") :
                    Localize("生效", "Active");
                button.interactable = other >= 0;
                button.image.sprite = (view.frame.Pieces[selectedIndex].Side == 0) == sameSide ? blueLink : redLink;
                button.transform.Find("Linked Hero").GetComponent<Image>().sprite = view.stage.Hero(link.Hero);
                string effect = Bonus(link.Ability, link.Value);
                button.GetComponentInChildren<Text>(true).text = Localize($"{team} · {name}   自身{effect}", $"{team} · {name}   {effect} (self)") +
                    "\n" + state +
                    (other >= 0 ? Localize(" · 查看该英雄", " · View hero") : "");
            }

            private void Follow(bool sameSide)
            {
                int other = view.board.LinkedParticipant(selectedIndex, sameSide);
                if (other >= 0)
                    Select(other);
            }
        }

        private void Retreat()
        {
            var active = frame.ActivePiece;
            if (active?.Participant.IsManual == true && active.Side == 0)
                Run(() => board.TryRetreat(active.Side));
        }

        private void RenderRetreat(bool manual)
        {
            bool show = manual && frame.ActivePiece.Side == 0 && !board.ClearingDanger;
            retreat.gameObject.SetActive(show);
            retreatHint.transform.parent.gameObject.SetActive(show);
            if (!show)
                return;
            var blocker = board.GetRetreatBlocker(0);
            retreat.interactable = blocker == LegacyCareerChessRetreatBlocker.None;
            retreatCaption.text = Localize("撤退", "Retreat");
            retreatHint.text = blocker switch
            {
                LegacyCareerChessRetreatBlocker.Teamfight => Localize("团战中无法撤退", "No retreat in teamfights"),
                LegacyCareerChessRetreatBlocker.DefendingSide => Localize("防守方无法撤退", "Defenders cannot retreat"),
                LegacyCareerChessRetreatBlocker.RecentlyHurt => RecoveryHint(),
                LegacyCareerChessRetreatBlocker.None when ladder => Localize("撤退将判负并扣除天梯积分",
                    "Retreat counts as a loss and costs ladder points."),
                LegacyCareerChessRetreatBlocker.None when frame.Kind == LegacyCareerChessEventKind.Gank =>
                    Localize($"我方参战者压力 +{LegacyCareerChessBoard.GankRetreatStress}\n敌方参战者精神 +{LegacyCareerChessBoard.GankDefenseSpirit}",
                        $"Allies in combat: +{LegacyCareerChessBoard.GankRetreatStress} stress\nEnemies in combat: +{LegacyCareerChessBoard.GankDefenseSpirit} spirit"),
                LegacyCareerChessRetreatBlocker.None => Localize("撤退后对方赢得本次遭遇战", "Retreat concedes this encounter."),
                _ => Localize("当前无法撤退", "Retreat unavailable")
            };
        }

        private string RecoveryHint()
        {
            var ally = frame.Pieces.Where(piece => piece.Side == 0 && piece.IsAlive)
                .OrderBy(piece => piece.SafeRounds).First();
            return Localize("存活队员均需连续无伤行动", "All survivors need consecutive turns without damage") +
                $"\n{PlayerName(ally)}  {ally.SafeRounds}/{LegacyCareerChessBoard.RetreatSafeRounds}";
        }

        // EMMobaWarChessUI checks the equipped effect, not the attack family. The released
        // role starts with BurstCD == 0 and its chess damage formula uses the regular coefficient.
        private static bool HasBurstMark(LegacyCareerChessCombatStats combat) =>
            combat?.Technique?.changes?.Any(change => change.type == LegacyCareerChessTechnique.ChangeKind.BurstState) == true;

        private void RenderAttack(LegacyCareerChessCombatStats combat)
        {
            uint id = combat?.AttackSkillId ?? 0;
            if (displayedAttack != id || attackLanguage != English)
            {
                displayedAttack = id;
                attackLanguage = English;
                var action = Array.Find(LegacyPlayerCareer.ResearchRules.attacks, entry => entry.id == id);
                attackName.text = action?.DisplayName ?? Localize("普攻", "Attack");
                attackIcon.sprite = AttackSprite(action?.icon);
                attackIcon.gameObject.SetActive(attackIcon.sprite != null);
            }
            bool marked = HasBurstMark(combat);
            attackMark.SetActive(marked);
            attackName.rectTransform.offsetMax = new Vector2(marked ? attackRight - 25 : attackRight,
                attackName.rectTransform.offsetMax.y);
        }

        private void RenderControls()
        {
            if (ChargingTalent || stage.FiringTower)
                return;
            var active = frame.ActivePiece;
            bool complete = board.Outcome != null;
            roster.UpdateEntry(!complete);
            rotateView.gameObject.SetActive(!complete);
            resetView.gameObject.SetActive(!complete);
            help.gameObject.SetActive(!complete && !board.QuickPass && !replay);
            help.GetComponentInChildren<Text>(true).text = Localize("教学", "Help");
            save.interactable = !complete;
            bool manual = ManualTurn;
            towerTarget.interactable = !complete;
            suggestedExit = manual ? board.GetExitMove() ?? board.GetTowerExitMove() : null;
            exitMove.interactable = suggestedExit.HasValue;
            AdvanceTurnHud(0);
            // WarChessUI shows the original padlock only for LockMove, never for a spent move.
            moveLock.SetActive(manual && board.ActiveMovementLocked);
            RenderRetreat(manual);
            if (manual)
            {
                move.interactable = active.MovesRemaining > 0 && board.GetLegalMoves().Count > 0;
                RenderAttack(active.Participant.Combat);
                attack.interactable = board.CanFight;
                var source = LegacyPlayerCareerDraftRules.QualifierTalent(board.ActiveTalentId);
                bool equipped = source != null;
                int cost = board.ActiveTalentCost;
                talent.interactable = equipped && active.Spirit >= cost;
                talentEmpty.gameObject.SetActive(!equipped);
                talentEmpty.text = Localize("无", "None");
                talentName.gameObject.SetActive(equipped);
                talentName.text = equipped ? source.DisplayName : "";
                talentCost.gameObject.SetActive(equipped);
                talentCost.text = equipped && cost > 0 ? cost.ToString(System.Globalization.CultureInfo.InvariantCulture) : "";
                talentCost.color = active.Spirit >= cost ? new Color32(255, 207, 57, 255) : Color.red;
                talentIcon.gameObject.SetActive(equipped);
                talentIcon.sprite = equipped ? Resources.Load<Sprite>(source.icon) : null;
                undo.interactable = board.CanUndoMove;
                wait.interactable = true;
            }
            finish.gameObject.SetActive(complete && resultRemaining <= 0);
            turnBadge.gameObject.SetActive(true);
            if (Retreating)
                turn.text = lastAction.text;
            else if (complete)
                turn.text = frame.WinnerSide is int victor ? teamNames[victor] + Localize(" 获胜", " wins") :
                    Localize("遭遇战结束", "Encounter over");
            else if (board.QuickPass)
                turn.text = Localize("正在快速结算…", "Resolving encounter…");
            else if (active == null)
                turn.text = Localize("行动条积蓄中", "Charging action gauges");
            else
            {
                string player = PlayerName(active);
                string original = active.Side == 1 ? Localize("对方回合", "Enemy turn") :
                    active.Participant.MemberId == 0 ? Localize("轮到你了", "Your turn") : Localize("友方回合", "Ally turn");
                turn.text = $"{original}  ·  {player}";
            }
            results.Show(resultRemaining > 0 ? null : board.Outcome);
        }

        private static void HideNode(Transform parent, params string[] nodes)
        {
            foreach (var name in nodes)
                parent.Find(name)?.gameObject.SetActive(false);
        }

        internal Vector2 CellViewport(Vector2Int cell)
        {
            // Aim at the visible face of an occupied cell. Its projected floor can
            // belong to a different portrait further down the screen.
            for (int index = 0; index < frame.Pieces.Count; index++)
                if (frame.Pieces[index].IsAlive && frame.Pieces[index].Location == cell)
                    return stage.PortraitViewport(index);
            // A pointer check must use exposed ground. The centre can be under a portrait,
            // especially one row behind the moving player after rotating the camera.
            var centre = stage.Viewport(cell, .02f);
            if (Exposed(centre))
                return centre;
            foreach (float amount in new[] { .32f, .44f })
            for (int y = -1; y <= 1; y++)
            for (int x = -1; x <= 1; x++)
            {
                if (x == 0 && y == 0)
                    continue;
                var neighbour = stage.Viewport(cell + new Vector2Int(x, y), .02f);
                var point = Vector2.Lerp(centre, neighbour, amount);
                if (Exposed(point))
                    return point;
            }
            throw new InvalidOperationException($"No exposed ground at chess cell {cell}.");

            bool Exposed(Vector2 point) => point.x > 0 && point.y > 0 && point.x < 1 && point.y < 1 &&
                PickPieceCell(point, out var picked) && picked == cell;
        }
    }
}
