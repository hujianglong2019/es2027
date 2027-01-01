using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Champion = ESportsClub.Club.LegacyPlayerCareerDraftRules.Champion;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    // UICareerNavHero lists the career catalog, independently of the selected player's learned skills.
    internal sealed class LegacyPlayerCareerHeroCatalogView
    {
        private readonly RectTransform root, frame;
        private readonly Transform navigation, list, detail, help;
        private readonly Button back, previous, next, inspect, hint;
        private readonly Button[] filters = new Button[7];
        private readonly Text[] filterNames = new Text[7];
        private readonly Transform marker;
        private readonly Text summary;
        private readonly HeroHint hover;
        private readonly ScrollRect scroll;
        private readonly Dictionary<int, Transform> cards = new();
        private readonly Dictionary<int, LegacyPlayerCareer.Hero> portraits =
            LegacyPlayerCareer.Training.heroes.ToDictionary(hero => hero.id);
        private readonly Dictionary<int, Champion> champions =
            LegacyPlayerCareerDraftRules.Original.champions.ToDictionary(hero => hero.id);
        private readonly List<int> filtered = new(), history = new();
        private readonly List<Transform> levels = new(), economy = new(), links = new();
        private readonly Font font;
        private readonly Action<int> goToContact;
        private LegacyPlayerCareerRelationView relationships;
        private readonly LegacyCareerTalentWindow talentWindow;
        private readonly Button toggleEffects, changeLevel;
        private LegacyPlayerCareerDraftRules.Talent rewardTalent;
        private bool showEffects;
        private List<int> compatible;
        private int compatibleHero;
        private List<int> Pages => compatible ?? filtered;
        private LegacyPlayerCareer career;
        private int selected;
        internal bool IsOpen => root.gameObject.activeInHierarchy;
        internal bool ShowingRelationships => navigation != null && navigation.gameObject.activeSelf && !list.gameObject.activeSelf;
        private Action openSettings;
        internal void BindSettings(Action open) => openSettings = open;
        internal Action Closed { get; set; }

        private readonly Action returnToPicker;
        private Combatants combatants;

        // Index the assembled participants, not the draft. The same hero can appear on both sides.
        internal sealed class Combatants
        {
            internal readonly struct Member
            {
                internal readonly LegacyCareerChessCombatStats Stats;
                internal readonly string Name;
                internal readonly int Side, Level, Gold;
                internal readonly bool Alive;

                internal Member(LegacyCareerChessParticipant player, int side, string name,
                    int? level = null, float earned = 0, bool alive = true)
                {
                    Stats = player.Combat;
                    Name = name;
                    Side = side;
                    Level = level ?? Stats.HeroLevel;
                    Gold = Mathf.FloorToInt(Stats.EntryGold + earned);
                    Alive = alive;
                }
            }

            private readonly LegacyPlayerCareerHeroCatalogView catalog;
            private readonly Button changeTeam, compare, showBase, showBattle;
            private readonly Transform battlePanel;
            private readonly Action<int, Transform> paintBattle;
            private readonly Text identity, progress;
            private readonly Action<int> inspect, comparePlayers;
            private Member[] members;
            private int index;
            private bool onBoard, linksEnabled, goldEnabled;
            private Member Current => members[index];
            internal bool Open => catalog.IsOpen;

            internal Combatants(Transform parent, Font font, Action back, Action<int> inspect,
                Action<int, Transform> paintBattle = null, Action<int> comparePlayers = null)
            {
                this.inspect = inspect;
                this.paintBattle = paintBattle;
                this.comparePlayers = comparePlayers;
                catalog = new LegacyPlayerCareerHeroCatalogView(parent, font, back) { combatants = this };
                var frame = catalog.frame;
                catalog.root.name = "Career Combatant Sheet";
                identity = Label("Career Combatant Identity", frame, font, "", 30,
                    new Vector2(.05f, .94f), new Vector2(.95f, .995f));
                progress = Label("Career Combatant Progress", frame, font, "", 22,
                    new Vector2(.01f, .008f), new Vector2(.31f, .084f), TextAnchor.MiddleLeft);
                var battle = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Chess/champion_battle", frame,
                    "Champion Battle", font).transform;
                battlePanel = battle.Find("DetailPanel");
                foreach (var graphic in battle.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
                foreach (var text in battle.GetComponentsInChildren<Text>(true))
                    Fit(text);
                EnableScroll(battlePanel.Find("Buffs").GetComponent<ScrollRect>());
                var bar = battle.Find("Buttons");
                changeTeam = Command("BtnChangeTeam", "Switch Career Combatant Team", -230, SwitchTeam);
                compare = Command("BtnChangeToMember", "Inspect Career Combatant", 40, InspectMember);
                showBase = Command("BtnBase", comparePlayers != null ? "Compare Career Combatant" : "Show Career Combatant Base",
                    310, () => Shortcut(KeyCode.Space));
                showBattle = Command("BtnDetail", "Show Career Combatant Battle", 310, () => ChangePage(true));
                foreach (var button in frame.GetComponentsInChildren<Button>(true))
                    button.navigation = new Navigation { mode = Navigation.Mode.None };

                Button Command(string path, string name, float x, Action click)
                {
                    var node = (RectTransform)bar.Find(path);
                    node.name = name;
                    node.anchorMin = node.anchorMax = node.pivot = new Vector2(.5f, .5f);
                    node.anchoredPosition = new Vector2(x, 0);
                    var text = node.GetComponentInChildren<Text>(true);
                    var button = Bind(node, click);
                    button.targetGraphic = text;
                    return button;
                }
            }

            internal void Show(Member[] participants, int selected, LegacyCareerChessBoard board = null, bool playerProfile = false)
            {
                members = participants;
                onBoard = board != null;
                linksEnabled = board?.HeroLinksEnabled ?? false;
                goldEnabled = board?.GoldBonusesEnabled ?? true;
                catalog.root.SetAsLastSibling();
                catalog.root.gameObject.SetActive(true);
                catalog.Resize();
                catalog.back.GetComponentInChildren<Text>(true).text = Localize("返回", "Back");
                changeTeam.GetComponentInChildren<Text>(true).text = Localize("切换队伍", "Switch team");
                compare.GetComponentInChildren<Text>(true).text = playerProfile ? Localize("选手资料", "Player profile") :
                    onBoard ? Localize("参战详情", "Combatants") :
                    Localize("对比选手", "Compare players");
                showBase.GetComponentInChildren<Text>(true).text = comparePlayers != null
                    ? Localize("对比选手", "Compare players") : Localize("基础属性", "Base stats");
                showBattle.GetComponentInChildren<Text>(true).text = Localize("战斗属性", "Combat stats");
                battlePanel.gameObject.SetActive(onBoard);
                Select(selected);
            }

            private void ChangePage(bool battle)
            {
                catalog.detail.Find("BasePanel").gameObject.SetActive(!battle);
                battlePanel.gameObject.SetActive(battle);
                showBase.gameObject.SetActive(battle || comparePlayers != null);
                showBattle.gameObject.SetActive(onBoard && !battle);
                if (battle)
                    paintBattle(index, battlePanel);
            }

            private void Select(int selected)
            {
                index = selected;
                var player = Current;
                string side = player.Side == 0 ? Localize("我方", "Allies") : Localize("敌方", "Enemies");
                identity.text = Localize($"{side} · {player.Name} · {player.Level} 级 · 局内金币 {player.Gold}",
                    $"{side} · {player.Name} · Lv. {player.Level} · Match gold {player.Gold}");
                if (!player.Alive)
                    identity.text += Localize(" · 阵亡", " · Defeated");
                identity.color = player.Side == 0 ? new Color32(140, 222, 255, 255) : new Color32(255, 169, 158, 255);
                var levels = player.Stats.LevelBonuses.Select(step => step.Level).Distinct().ToArray();
                int reached = levels.Count(level => level <= player.Level);
                int gold = player.Stats.GoldSteps.Count(step => step.Gold <= player.Gold);
                progress.text = Localize($"关键等级已达 {reached}/{levels.Length}", $"Level milestones met {reached}/{levels.Length}") +
                    (goldEnabled ? Localize($"\n金币档位已达 {gold}/{player.Stats.GoldSteps.Count}",
                        $"\nGold milestones met {gold}/{player.Stats.GoldSteps.Count}") :
                        Localize("\n旧局未启用金币加成", "\nGold bonuses off in legacy encounter"));
                catalog.Draw(player.Stats.HeroId);
                ChangePage(battlePanel.gameObject.activeSelf);
                int count = members.Count(item => item.Side == player.Side);
                int ordinal = members.Take(index).Count(item => item.Side == player.Side) + 1;
                var arrows = catalog.detail.Find("BtnChangeHero");
                arrows.gameObject.SetActive(count > 1);
                Set(arrows, "Text (1)", Localize($"选手 {ordinal}/{count}", $"Player {ordinal}/{count}"));
                changeTeam.gameObject.SetActive(count < members.Length);
            }

            internal void Move(int delta)
            {
                int candidate = index;
                do
                    candidate = (candidate + delta + members.Length) % members.Length;
                while (members[candidate].Side != Current.Side);
                if (candidate != index)
                    Select(candidate);
            }

            private void SwitchTeam()
            {
                int other = Array.FindIndex(members, item => item.Side != Current.Side);
                if (other >= 0)
                    Select(other);
            }

            private void InspectMember()
            {
                Hide();
                inspect(index);
            }

            private static readonly KeyCode[] Keys = { KeyCode.LeftArrow, KeyCode.RightArrow, KeyCode.Q, KeyCode.T, KeyCode.Space };

            internal void UpdateShortcuts()
            {
                catalog.Resize();
                foreach (var key in Keys)
                    if (Input.GetKeyDown(key))
                    {
                        Shortcut(key);
                        break;
                    }
            }

            internal bool Shortcut(KeyCode key)
            {
                if (!Open)
                    return false;
                switch (key)
                {
                    case KeyCode.LeftArrow: Move(-1); break;
                    case KeyCode.RightArrow: Move(1); break;
                    case KeyCode.Q: SwitchTeam(); break;
                    case KeyCode.T: InspectMember(); break;
                    case KeyCode.Space when comparePlayers != null:
                        Hide();
                        comparePlayers(index);
                        break;
                    case KeyCode.Space when onBoard: ChangePage(!battlePanel.gameObject.activeSelf); break;
                }
                return true;
            }

            internal bool TryBack() => catalog.TryBack();
            internal void Resize() => catalog.Resize();
            internal void Hide() => catalog.Hide();
            internal void Dispose()
            {
                Hide();
                Object.Destroy(catalog.root.gameObject);
            }

            internal LegacyCareerChessCombatStats Stats => Current.Stats;
            internal bool AtLevel(int level) => Current.Level >= level;
            internal bool AtGold(int gold) => goldEnabled && Current.Gold >= gold;

            internal void ShowLink(Transform row, LegacyCareerChessCombatStats.Link link, bool ally)
            {
                int side = ally ? Current.Side : 1 - Current.Side;
                int other = Array.FindIndex(members, item => item.Side == side && item.Stats.HeroId == link.Hero);
                bool paired = other >= 0 && Current.Alive && members[other].Alive && linksEnabled;
                row.Find("Enable").gameObject.SetActive(paired);
                string state = other < 0 ? Localize("未参战", "Absent") :
                    !onBoard ? Localize("本次参战", "In this encounter") :
                    !linksEnabled ? Localize("旧局未启用", "Off in legacy encounter") :
                    !paired ? Localize("阵亡失效", "Inactive after death") :
                    link.Ability == 0 ? Localize("不改变生命", "HP unchanged") :
                    link.Ability is 1 or 2 ? Localize("仅面板", "Stats only") : Localize("生效", "Active");
                Set(row, "Condition", catalog.portraits[link.Hero].DisplayName + "\n" + state);
                var icon = row.Find("Icon");
                icon.GetComponent<Image>().raycastTarget = other >= 0;
                if (other >= 0)
                    Bind(icon, () => Select(other));
            }
        }

        // Training and ladder use the same champion sheet without the outing tabs or reward previews.
        internal LegacyPlayerCareerHeroCatalogView(Transform parent, Font font, Action returnToPicker)
        {
            this.returnToPicker = returnToPicker;
            this.font = font;
            root = Rect("Career Hero Catalog", parent, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = new Color(.04f, .04f, .08f, .96f);
            frame = Rect("Career Hero Frame", root, Vector2.one * .5f, Vector2.one * .5f);
            frame.sizeDelta = new Vector2(1920, 1080);
            detail = Load("hero_details", frame);
            // The localized Ally/Enemy caption shares a row with the activation
            // dot. Keep the dot in its ring and reserve a separate hit area for the hero.
            var link = detail.Find("BasePanel/Collocation/Viewport/Content/Item");
            ((RectTransform)link.Find("Enable")).anchoredPosition = ((RectTransform)link.Find("Image")).anchoredPosition;
            ((RectTransform)link.Find("Text")).anchoredPosition = new Vector2(-238, 0);
            ((RectTransform)link.Find("Icon")).anchoredPosition = new Vector2(-174, 0);
            var condition = (RectTransform)link.Find("Condition");
            condition.anchoredPosition = new Vector2(-15, 0);
            condition.sizeDelta = new Vector2(246, 60);
            var arrows = detail.Find("BtnChangeHero");
            var left = (RectTransform)arrows.Find("BtnL");
            var right = (RectTransform)left.Find("BtnR");
            right.SetParent(arrows, false);
            left.anchoredPosition = Vector2.zero;
            right.anchoredPosition = new Vector2(58, 0);
            var exchange = (RectTransform)arrows.Find("Text (1)");
            exchange.anchoredPosition = new Vector2(115, 0);
            exchange.sizeDelta = new Vector2(138, 70);
            previous = Bind(left, () => Move(-1));
            next = Bind(right, () => Move(1));
            previous.name = "Previous Career Catalog Hero";
            next.name = "Next Career Catalog Hero";
            var close = (RectTransform)detail.Find("Buttons/BtnBack");
            close.SetParent(frame, false);
            close.anchorMin = close.anchorMax = close.pivot = new Vector2(1, .5f);
            close.anchoredPosition = new Vector2(0, -490);
            back = Bind(close, () => TryBack());
            back.name = "Back from Career Hero Catalog";
            foreach (var area in detail.GetComponentsInChildren<ScrollRect>(true))
                EnableScroll(area);
            Hide();
        }

        private Transform Load(string asset, Transform owner)
        {
            var content = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/FreeTime/" + asset, owner, asset, font).transform;
            foreach (var graphic in content.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            foreach (var group in content.GetComponentsInChildren<CanvasGroup>(true))
                group.alpha = 1;
            foreach (var text in content.GetComponentsInChildren<Text>(true))
                Fit(text);
            return content;
        }

        internal LegacyPlayerCareerHeroCatalogView(Transform parent, Font font, Action<bool> team, Action bag,
            Action<int> goToContact) : this(parent, font, null)
        {
            this.goToContact = goToContact;
            navigation = Load("hero_navigation", frame);
            root.GetComponent<Image>().color = Color.clear;
            list = Load("hero_catalog", navigation);
            LegacyPlayerCareerPanelEntrance.Attach(list.gameObject);
            help = Load("skill_help", frame);
            LegacyPlayerCareerResearchView.AddFooter(frame, font, "Close Career Catalog", null);
            back.transform.SetAsLastSibling();
            var tabs = navigation.Find("Buttons");
            tabs.GetComponent<HorizontalLayoutGroup>().enabled = true;
            tabs.Find("BtnMap").gameObject.SetActive(false);
            Bind(tabs.Find("BtnSetting"), () => openSettings?.Invoke());
            Bind(tabs.Find("BtnL"), () =>
            {
                if (ShowingRelationships) SelectTab(false);
                else { Hide(); team(false); }
            });
            Bind(tabs.Find("BtnR"), () =>
            {
                if (!ShowingRelationships) SelectTab(true);
                else if (career.CanOpenFoodBag) { Hide(); bag(); }
            });
            Bind(tabs.Find("BtnStatus"), () => { Hide(); team(true); });
            Bind(tabs.Find("BtnTeam"), () => { Hide(); team(false); });
            Bind(tabs.Find("BtnBag"), () => { Hide(); bag(); });
            Bind(tabs.Find("BtnHeroPool"), () => SelectTab(false));
            Bind(tabs.Find("BtnRelation"), () => SelectTab(true));
            var buttons = (RectTransform)list.Find("Pool/Buttons");
            buttons.anchoredPosition += Vector2.up * 18; // Leave room for the role captions above the divider.
            marker = buttons.Find("Selected");
            string[] names = { "NONE", "Fighters", "Master", "Assassin", "Tank", "Shooter", "Support" };
            for (int i = 0; i < names.Length; i++)
            {
                int role = i;
                var node = buttons.Find(names[i]);
                filters[i] = Bind(node, () => Filter(role), heroRole: true);
                node.name = "Career Hero Filter " + i;
                filterNames[i] = Label("Role", node, font, "", 18, new Vector2(-.5f, -.39f), new Vector2(1.5f, -.02f));
                filterNames[i].raycastTarget = true;
            }
            scroll = list.Find("Pool/Heros").GetComponent<ScrollRect>();
            EnableScroll(scroll);
            var grid = scroll.content.GetComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 8;
            hover = new HeroHint(frame, font);
            var template = scroll.content.Find("Item");
            template.gameObject.SetActive(false);
            foreach (int id in champions.Keys.OrderBy(value => value))
            {
                var item = Object.Instantiate(template, scroll.content, false);
                cards.Add(id, item);
                item.name = "Career Catalog Hero " + id;
                item.Find("Hint").gameObject.SetActive(false);
                item.Find("Icon").GetComponent<Image>().sprite = Resources.Load<Sprite>(portraits[id].portrait);
                Bind(item, () => Inspect(id));
                item.gameObject.AddComponent<LegacyCareerHeroPointer>().Bind(() => SelectHero(id), () => Inspect(id));
                hover.Bind(item, id);
            }
            summary = Label("Career Catalog Preview", list.Find("Detail"), font, "", 26,
                new Vector2(.04f, .02f), new Vector2(.96f, .25f));
            inspect = Bind(list.Find("BtnDetail"), () => Inspect(selected));
            hint = Bind(list.Find("BtnHint"), ShowHelp);
            inspect.name = "Inspect Career Catalog Hero";
            hint.name = "Career Catalog Skill Help";
            foreach (var button in new[] { inspect, hint })
                ((RectTransform)button.transform.Find("Text (1)")).pivot = new Vector2(0, .5f);

            var economyArea = (RectTransform)detail.Find("BasePanel/Eco");
            talentWindow = new LegacyCareerTalentWindow(economyArea.parent, font, "Career Catalog Talent Effects");
            var window = talentWindow.Root;
            window.anchorMin = economyArea.anchorMin;
            window.anchorMax = economyArea.anchorMax;
            window.pivot = economyArea.pivot;
            window.sizeDelta = economyArea.sizeDelta;
            window.anchoredPosition = economyArea.anchoredPosition;
            toggleEffects = PreviewButton("Toggle Career Catalog Talent", .36f, () =>
            {
                showEffects = !showEffects;
                DrawTalent();
            });
            changeLevel = PreviewButton("Cycle Career Catalog Talent Level", .545f, () =>
            {
                talentWindow.CycleLevel();
                DrawTalent();
            });

            Button PreviewButton(string name, float left, Action action)
            {
                // BtnDetail mirrors shubiao2 to advertise right-click. Restore
                // the original left button and replace the hero-open command.
                var button = Object.Instantiate(inspect, detail, false);
                button.name = name;
                button.onClick = new Button.ButtonClickedEvent();
                var rect = (RectTransform)button.transform;
                rect.anchorMin = new Vector2(left, 0);
                rect.anchorMax = new Vector2(left + .18f, 0);
                rect.offsetMin = new Vector2(0, 15);
                rect.offsetMax = new Vector2(0, 85);
                var glyph = rect.Find("Image").GetComponent<Image>();
                glyph.rectTransform.localScale = Vector3.one;
                glyph.rectTransform.anchoredPosition = new Vector2(-144, 0);
                glyph.raycastTarget = false;
                var label = button.GetComponentInChildren<Text>(true);
                label.rectTransform.anchoredPosition = new Vector2(56, 0);
                label.rectTransform.sizeDelta = new Vector2(286, 70);
                label.resizeTextMaxSize = 24;
                label.supportRichText = false;
                label.text = "";
                button.targetGraphic = label;
                return Bind(rect, action);
            }
        }

        internal static void EnableScroll(ScrollRect area)
        {
            var surface = area.GetComponent<Image>() ?? area.gameObject.AddComponent<Image>();
            surface.enabled = true;
            surface.color = Color.clear;
            surface.raycastTarget = true;
            area.horizontal = false;
            area.vertical = true;
            area.movementType = ScrollRect.MovementType.Clamped;
            if (area.verticalScrollbar != null)
            {
                if (area.verticalScrollbar.TryGetComponent<Image>(out var track))
                    track.raycastTarget = true;
                if (area.verticalScrollbar.targetGraphic != null)
                    area.verticalScrollbar.targetGraphic.raycastTarget = true;
            }
        }

        private static Button Bind(Transform node, Action action, bool heroRole = false)
        {
            var button = node.GetComponent<Button>();
            node.GetComponent<Image>().raycastTarget = true;
            button.interactable = true;
            if (heroRole)
                LegacyPlayerCareerInterfaceAudio.Bind(button, LegacyPlayerCareerInterfaceAudio.Cue.HeroRole);
            else
                button.onClick.AddListener(LegacyTitleSettingsView.PlayClick);
            button.onClick.AddListener(() => action());
            return button;
        }

        internal static void Fit(Text text)
        {
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 13;
            text.resizeTextMaxSize = Math.Max(18, text.fontSize);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
        }

        private static void Set(Transform owner, string path, string value) =>
            owner.Find(path).GetComponent<Text>().text = value;

        private static string Role(int role) => role == 0 ? Localize("全部英雄", "All heroes") :
            LegacyPlayerCareer.ResearchRules.roles.Single(entry => entry.character == role).DisplayName;

        internal void Show(LegacyPlayerCareer state, bool showRelationships)
        {
            career = state;
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            Resize();
            LegacyOpeningModalBackdrop.Show(root, .86f);
            LegacyPlayerCareerResearchView.RefreshFooter(frame, state);
            history.Clear();
            compatible = null;
            help.gameObject.SetActive(false);
            detail.gameObject.SetActive(false);
            navigation.gameObject.SetActive(true);
            var tabs = navigation.Find("Buttons");
            bool team = !string.IsNullOrEmpty(state.TeamName);
            tabs.Find("BtnStatus").gameObject.SetActive(team);
            tabs.Find("BtnTeam").gameObject.SetActive(team);
            Set(tabs, "BtnStatus/Text", Localize("状态", "Status"));
            Set(tabs, "BtnTeam/Text", Localize("我的战队", "My team"));
            Set(tabs, "BtnBag/Text", Localize("背包", "Bag"));
            tabs.Find("BtnSetting").gameObject.SetActive(openSettings != null);
            Set(tabs, "BtnSetting/Text", Localize("设置", "Settings"));
            tabs.Find("BtnBag").GetComponent<Button>().interactable = career.CanOpenFoodBag;
            Set(tabs, "BtnHeroPool/Text", Localize("英雄", "Heroes"));
            Set(tabs, "BtnRelation/Text", Localize("关系", "Relationships"));
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)tabs);
            SelectTab(showRelationships);
            for (int i = 0; i < filters.Length; i++)
                filterNames[i].text = i == 0 ? Localize("全部", "All") : Role(i);
            back.GetComponentInChildren<Text>(true).text = Localize("返回", "Back");
            hint.GetComponentInChildren<Text>(true).text = Localize("技巧克制", "Skill matchups");
            inspect.GetComponentInChildren<Text>(true).text = Localize("查看详情", "View details");
            foreach (var pair in cards)
                Set(pair.Value, "Name", portraits[pair.Key].DisplayName);
            Filter(0);
        }

        private void SelectTab(bool contacts)
        {
            list.gameObject.SetActive(!contacts);
            if (contacts)
            {
                relationships ??= new LegacyPlayerCareerRelationView(navigation, font, goToContact, InspectCompatible);
                relationships.Show(career);
            }
            else
                relationships?.Hide();
            var tabs = navigation.Find("Buttons");
            Select("BtnHeroPool", !contacts);
            Select("BtnRelation", contacts);

            void Select(string path, bool active)
            {
                var tab = tabs.Find(path);
                tab.GetComponent<Button>().interactable = !active;
                var inactive = new Color(.5f, .5f, .5f, .5f);
                tab.Find("Image").GetComponent<Image>().color = active ? new Color(118f / 255, 97f / 255, 76f / 255) : inactive;
                tab.Find("Text").GetComponent<Text>().color = active ? Color.white : inactive;
                if (active)
                    tabs.Find("Select").localPosition = tab.localPosition;
            }
        }

        private void InspectCompatible(LegacyPlayerCareerDraftRules.Talent talent)
        {
            var matches = champions.Keys.Where(id => career.PracticeTalentEligible(talent, id)).OrderBy(id => id).ToList();
            if (matches.Count == 0)
                return;
            compatible = matches;
            rewardTalent = talent;
            showEffects = true;
            talentWindow.ResetLevel();
            Inspect(matches[0]);
        }

        private void DrawTalent()
        {
            if (returnToPicker != null)
            {
                detail.Find("BasePanel/Eco").gameObject.SetActive(true);
                Set(detail, "BasePanel/Bg/Image (2)/Eco", Localize("金币加成", "Gold bonuses"));
                return;
            }
            bool fromReward = compatible != null && history.Count == 0;
            bool visible = fromReward && showEffects;
            toggleEffects.gameObject.SetActive(fromReward);
            toggleEffects.GetComponentInChildren<Text>(true).text = visible
                ? Localize("查看金币加成", "Show gold bonuses") : Localize("查看天赋效果", "Show talent effects");
            changeLevel.gameObject.SetActive(visible);
            talentWindow.Root.gameObject.SetActive(visible);
            var panel = detail.Find("BasePanel");
            panel.Find("Eco").gameObject.SetActive(!visible);
            Set(panel, "Bg/Image (2)/Eco", visible ? Localize("天赋效果", "Talent effects") : Localize("金币加成", "Gold bonuses"));
            if (!visible)
                return;
            changeLevel.GetComponentInChildren<Text>(true).text = talentWindow.LevelCaption;
            talentWindow.Show(rewardTalent, compatibleHero);
        }

        internal void Resize()
        {
            var size = root.rect.size;
            float scale = Mathf.Min(size.x / 1920f, size.y / 1080f);
            if (scale > 0 && !Mathf.Approximately(frame.localScale.x, scale))
                frame.localScale = Vector3.one * scale;
        }

        private void Filter(int role)
        {
            for (int i = 0; i < filters.Length; i++)
                filters[i].interactable = i != role;
            marker.localPosition = filters[role].transform.localPosition;
            filtered.Clear();
            foreach (var hero in champions.Values.OrderBy(entry => entry.id))
            {
                bool visible = role == 0 || hero.characters.Contains(role);
                cards[hero.id].gameObject.SetActive(visible);
                if (visible)
                    filtered.Add(hero.id);
            }
            scroll.StopMovement();
            scroll.content.anchoredPosition = Vector2.zero;
            Set(list, "Detail/Text", $"{Role(role)}  ·  {filtered.Count}");
            SelectHero(filtered[0]);
        }

        private void SelectHero(int id)
        {
            selected = id;
            foreach (var pair in cards)
                pair.Value.Find("Image").gameObject.SetActive(pair.Key == id);
            string roles = string.Join(" / ", champions[id].characters.Select(Role));
            int knowledge = career.HeroUnderstanding(id);
            var skill = career.GetAutomaticResearchSkill(id);
            string best = skill == null ? Localize("暂无适用技巧", "No compatible skill") :
                Localize($"最高星级适用技巧  {skill.DisplayName} {skill.level} ★", $"Best compatible skill  {skill.DisplayName} {skill.level} ★");
            summary.text = $"{portraits[id].DisplayName}  ·  {roles}\n" +
                Localize($"英雄理解 {knowledge}\n{best}\n左键或右键查看详情",
                    $"Hero knowledge {knowledge}\n{best}\nClick or right-click for details");
        }

        internal void ShowPickerDetails(IReadOnlyList<int> visible, int id)
        {
            filtered.Clear();
            filtered.AddRange(visible);
            history.Clear();
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            Resize();
            back.GetComponentInChildren<Text>(true).text = Localize("返回", "Back");
            Inspect(id);
        }

        private void Inspect(int id)
        {
            if (returnToPicker != null)
                selected = id;
            else if (compatible == null)
                SelectHero(id);
            else
                compatibleHero = id;
            navigation?.gameObject.SetActive(false);
            detail.gameObject.SetActive(true);
            Draw(id);
        }

        private void Move(int delta)
        {
            if (combatants != null)
            {
                combatants.Move(delta);
                return;
            }
            int index = Pages.IndexOf(compatible == null ? selected : compatibleHero) + delta;
            if (history.Count == 0 && index >= 0 && index < Pages.Count)
                Inspect(Pages[index]);
        }

        internal void UpdateShortcuts()
        {
            Resize();
            hover?.Reposition();
            if (Input.GetKeyDown(KeyCode.H)) Shortcut(KeyCode.H);
            else if (Input.GetKeyDown(KeyCode.LeftArrow)) Shortcut(KeyCode.LeftArrow);
            else if (Input.GetKeyDown(KeyCode.RightArrow)) Shortcut(KeyCode.RightArrow);
        }

        internal void Shortcut(KeyCode key)
        {
            if (navigation != null && navigation.gameObject.activeSelf)
            {
                if (key == KeyCode.H && list.gameObject.activeSelf)
                    ShowHelp();
                else if (key is KeyCode.LeftArrow or KeyCode.RightArrow)
                    navigation.Find(key == KeyCode.LeftArrow ? "Buttons/BtnL" : "Buttons/BtnR")
                        .GetComponent<Button>().onClick.Invoke();
            }
            else if (detail.gameObject.activeSelf && key is KeyCode.LeftArrow or KeyCode.RightArrow)
                Move(key == KeyCode.LeftArrow ? -1 : 1);
        }

        internal bool TryBack()
        {
            if (!IsOpen)
                return false;
            if (history.Count > 0)
            {
                int last = history.Count - 1;
                int id = history[last];
                history.RemoveAt(last);
                Draw(id);
            }
            else if (returnToPicker != null)
            {
                Hide();
                returnToPicker();
            }
            else if (!navigation.gameObject.activeSelf)
            {
                compatible = null;
                help.gameObject.SetActive(false);
                detail.gameObject.SetActive(false);
                navigation.gameObject.SetActive(true);
            }
            else
            {
                Hide();
                Closed?.Invoke();
            }
            return true;
        }

        internal void Hide() => root.gameObject.SetActive(false);

        // UICareerChampionWindow shares the profile fields with the full champion sheet.
        internal sealed class HeroHint
        {
            private readonly RectTransform frame;
            private readonly Font font;
            private RectTransform window, target;

            internal HeroHint(RectTransform frame, Font font)
            {
                this.frame = frame;
                this.font = font;
            }

            internal void Bind(Transform card, int id)
            {
                var pointer = card.GetComponent<LegacyCareerHeroHover>() ?? card.gameObject.AddComponent<LegacyCareerHeroHover>();
                pointer.Bind(this, id);
            }

            internal void Show(RectTransform card, int id)
            {
                if (window == null)
                {
                    window = (RectTransform)LegacyOpeningCareerMenu.Instantiate("PlayerCareer/FreeTime/hero_hint",
                        frame, "UICareerChampionWindow", font).transform;
                    foreach (var text in window.GetComponentsInChildren<Text>(true))
                        Fit(text);
                    window.GetComponent<CanvasGroup>().blocksRaycasts = false;
                    window.anchorMin = window.anchorMax = window.pivot = Vector2.one * .5f;
                }
                target = card;
                DrawProfile(window, LegacyPlayerCareerDraftRules.Original.champions.Single(item => item.id == id),
                    LegacyPlayerCareer.Training.heroes.Single(item => item.id == id),
                    LegacyCareerChessCombatStats.LoadOriginal(id, 1, 901, 0, 0), true);
                window.SetAsLastSibling();
                window.gameObject.SetActive(true);
                Reposition();
            }

            internal void Reposition()
            {
                if (target == null || window == null || !window.gameObject.activeSelf)
                    return;
                // Keep the hint outside the masked list and beside the moving card.
                var bounds = frame.rect;
                var center = frame.InverseTransformPoint(target.TransformPoint(target.rect.center));
                bool left = center.x < bounds.center.x;
                float vertical = (center.y - bounds.center.y) / bounds.height;
                float align = vertical > 1f / 6 ? 1 : vertical < -1f / 6 ? -1 : 0;
                var edge = target.rect.center + Vector2.Scale(target.rect.size * .5f, new Vector2(left ? 1 : -1, align));
                var anchor = frame.InverseTransformPoint(target.TransformPoint(edge));
                var half = window.rect.size * .5f;
                float x = anchor.x + (left ? half.x : -half.x);
                float y = anchor.y - align * half.y;
                window.localPosition = new Vector3(Mathf.Clamp(x, bounds.xMin + half.x, bounds.xMax - half.x),
                    Mathf.Clamp(y, bounds.yMin + half.y, bounds.yMax - half.y), 0);
            }

            internal void Leave(Transform card)
            {
                if (target != card)
                    return;
                target = null;
                if (window != null)
                    window.gameObject.SetActive(false);
            }
        }

        private static void DrawProfile(Transform detail, Champion hero, LegacyPlayerCareer.Hero portrait,
            LegacyCareerChessCombatStats stats, bool compact)
        {
            var bg = detail.Find(compact ? "bg" : "Bg");
            detail.Find("Icon").GetComponent<Image>().sprite = Resources.Load<Sprite>(portrait.portrait);
            Set(detail, "Name", portrait.DisplayName);
            Set(bg, "Survival/Text", Localize("伤害类型", "Damage"));
            Set(bg, "Survival/DefenseAbility", stats.IsMagic ? Localize("魔法", "Magic") : Localize("物理", "Physical"));
            bg.Find("Survival/Bg").GetComponent<Image>().color =
                stats.IsMagic ? new Color32(210, 28, 255, 100) : new Color32(238, 211, 26, 100);
            Set(bg, "OutPut/Text (1)", Localize("攻击范围", "Range"));
            Set(bg, "OutPut/OffenseAbility", Tiles(stats.AttackRange));
            Set(bg, "Move/Text (1)", Localize("移动范围", "Movement"));
            Set(bg, compact ? "Move/Move" : "Move/MoveAbility", Tiles(stats.MoveRange));
            Set(bg, "STRONGPERIOD", Localize("强势期", "Power spike"));
            Set(bg, "STRONGPERIOD/Value", hero.strongPeriod switch
            {
                0 => Localize("前期", "Early game"), 1 => Localize("中期", "Mid game"),
                2 => Localize("后期", "Late game"), _ => "—"
            });
            Set(bg, "Image (10)/Text", Localize("英雄职业", "Roles"));
            bool single = hero.characters.Length == 1;
            detail.Find("Major/Single").gameObject.SetActive(single);
            detail.Find("Major/Double").gameObject.SetActive(!single);
            for (int i = 0; i < hero.characters.Length; i++)
            {
                var role = detail.Find(single ? "Major/Single/Item" : i == 0 ? "Major/Double/Item" : "Major/Double/Item (1)");
                Set(role, "Name", Role(hero.characters[i]));
                Set(role, "Image/Value", LegacyCareerChessBoard.HeroRoleScore(hero.id, hero.characters[i]).ToString());
            }
        }

        // UICareerChampionLevelItem and EcoItem colour just the effects.
        // CollocationItem uses the opposing team, not the sign, to choose red.
        private static string CatalogBonus(int ability, float value, bool opponent = false)
        {
            string tint = opponent ? "#F14343" : "#FD8B0E";
            return $"<color={tint}>{LegacyCareerChessView.Bonus(ability, value)}</color>";
        }

        private void Draw(int id)
        {
            var hero = champions[id];
            // 901 has no range override. The catalog displays the unmodified level-one profile.
            var stats = combatants?.Stats ?? LegacyCareerChessCombatStats.LoadOriginal(id, 1, 901, 0, 0);
            DrawProfile(detail, hero, portraits[id], stats, false);
            Set(detail, "Bg/Title", Localize("英雄资料", "Hero details"));

            var panel = detail.Find("BasePanel");
            Set(panel, "Bg/Image (3)/Attribute", Localize("基础属性与成长", "Base stats and growth"));
            Set(panel, "Bg/Image (7)/Level", Localize("关键等级", "Level bonuses"));
            DrawTalent();
            Set(panel, "Bg/Image (11)/Collocation", Localize("英雄搭配", "Hero synergies"));
            string[] fields = { "Hp", "AD", "AP", "DEF", "RES" };
            for (int i = 0; i < fields.Length; i++)
            {
                var (initial, increase) = stats.BaseGrowth(i);
                Set(panel, fields[i] + "/Text", LegacyCareerChessView.AbilityLabel(i));
                Set(panel, "Attribute/" + fields[i], $"{initial:0.##} + <color=#FFC613>{increase:0.##}" +
                    Localize("/级", "/Lv") + "</color>");
            }
            Set(panel, "MoveRange/Text", Localize("移动范围", "Movement"));
            Set(panel, "Attribute/MoveRange", Tiles(stats.MoveRange));

            var bonuses = stats.LevelBonuses.GroupBy(step => step.Level).OrderBy(group => group.Key).ToArray();
            Fill("Level", levels, bonuses.Length, (row, i) =>
            {
                var group = bonuses[i];
                row.Find("Enable").gameObject.SetActive(combatants?.AtLevel(group.Key) == true);
                var label = row.GetComponent<Text>();
                label.supportRichText = true;
                label.text = Localize($"{group.Key} 级", $"Lv. {group.Key}") + "   " +
                    string.Join("  /  ", group.Select(step => CatalogBonus(step.Ability, step.Value)));
            });
            Fill("Eco", economy, stats.GoldSteps.Count, (row, i) =>
            {
                var step = stats.GoldSteps[i];
                row.Find("Enable").gameObject.SetActive(combatants?.AtGold(step.Gold) == true);
                var label = row.GetComponent<Text>();
                label.supportRichText = true;
                label.text = Localize($"{step.Gold} 金币", $"{step.Gold} gold") + "   " + CatalogBonus(step.Ability, step.Value);
            });
            Fill("Collocation", links, stats.Enemy.Hero == 0 ? 1 : 2, (row, i) =>
            {
                var link = i == 0 ? stats.Ally : stats.Enemy;
                var icon = row.Find("Icon");
                icon.GetComponent<Image>().sprite = Resources.Load<Sprite>(portraits[link.Hero].portrait);
                icon.GetComponent<Button>().onClick.RemoveAllListeners();
                Set(row, "Text", i == 0 ? Localize("友方", "Ally") : Localize("敌方", "Enemy"));
                Set(row, "Condition", portraits[link.Hero].DisplayName);
                var effect = row.Find("Effect").GetComponent<Text>();
                effect.supportRichText = true;
                effect.text = CatalogBonus(link.Ability, link.Value, i != 0);
                if (combatants != null)
                    combatants.ShowLink(row, link, i == 0);
                else
                    Bind(icon, () =>
                    {
                        history.Add(id);
                        Draw(link.Hero);
                    });
            });
            if (combatants != null)
                return;
            var arrows = detail.Find("BtnChangeHero");
            arrows.gameObject.SetActive(history.Count == 0);
            int index = Pages.IndexOf(id);
            previous.interactable = index > 0;
            next.interactable = index >= 0 && index + 1 < Pages.Count;
            Set(arrows, "Text (1)", $"{index + 1} / {Pages.Count}");
        }

        private static string Tiles(float value) => Localize($"{value:0.##} 格", value == 1 ? "1 tile" : $"{value:0.##} tiles");

        private void Fill(string name, List<Transform> rows, int count, Action<Transform, int> paint)
        {
            var area = detail.Find("BasePanel/" + name).GetComponent<ScrollRect>();
            var template = area.content.GetChild(0);
            while (rows.Count < count)
            {
                var row = Object.Instantiate(template, area.content, false);
                row.name = "Career Catalog " + name + " " + rows.Count;
                row.Find("Enable").gameObject.SetActive(false);
                rows.Add(row);
            }
            for (int i = 0; i < rows.Count; i++)
            {
                rows[i].gameObject.SetActive(i < count);
                if (i < count)
                    paint(rows[i], i);
            }
            area.StopMovement();
            area.content.anchoredPosition = Vector2.zero;
        }

        private void ShowHelp()
        {
            navigation.gameObject.SetActive(false);
            help.gameObject.SetActive(true);
            Set(help, "Bg/Title", Localize("技巧克制", "Skill matchups"));
            // Keep the original diagram and replace its legacy TMP components with the career UI font.
            void Explain(string path, string text, int size = 25)
            {
                var node = help.Find(path);
                var label = node.GetComponent<Text>() ?? node.gameObject.AddComponent<Text>();
                label.font = font;
                label.fontSize = size;
                label.alignment = TextAnchor.MiddleCenter;
                label.color = Color.white;
                Fit(label);
                label.text = text;
            }
            Explain("Panel (1)/Text_dart", Localize("爆发", "Burst"));
            Explain("Panel (1)/Text_melee", Localize("近身", "Melee"));
            Explain("Panel (1)/Text_poke", Localize("远程", "Poke"));
            foreach (int index in new[] { 1, 2, 4 })
                Explain($"Panel (1)/Text ({index})", Localize("克制", "Counters"), 19);
            Explain("Panel (1)/Text (6)", Localize(
                "近身克制爆发，爆发克制远程，远程克制近身。\n\n使用这三类技巧攻击时，克制对方则伤害增加 20%，被对方克制则伤害降低 10%。",
                "Melee counters burst, burst counters poke, and poke counters melee.\n\nThese skills deal 20% more damage when they counter the opposing skill and 10% less when countered."));
            Explain("Panel (2)/Text (3)_SUP", Localize("辅助", "Support"));
            Explain("Panel (2)/Text (7)_SUP", Localize("辅助技巧不克制其他技巧，也不受其他技巧克制。",
                "Support skills neither counter other skills nor get countered."));
            Explain("Panel (2)/Text (4)_Common", Localize("普通技巧", "Basic skill"));
            Explain("Panel (2)/Text (6)_Common", Localize(
                "使用普通技巧攻击时不计算克制。装备普通技巧时，受到近身、爆发、远程技巧的伤害增加 20%。",
                "Attacks with a basic skill ignore matchup modifiers. With a basic skill equipped, you take 20% more damage from melee, burst and poke skills."));
        }
    }
}
