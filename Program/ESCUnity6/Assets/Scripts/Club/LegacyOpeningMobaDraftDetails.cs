using System;
using System.Collections.Generic;
using System.Linq;
using static ESportsClub.Club.LegacyTitleGameSettings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Catalog = ESportsClub.Club.LegacyStarterDevelopmentRules.Catalog;
using Team = ESportsClub.Club.LegacyOpeningLeague.LeagueTeam;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningMobaDraftDetails
    {
        private static readonly Color ButtonColor = new(0.21f, 0.31f, 0.43f, 1f);
        private static readonly Color Selected = new(0.28f, 0.46f, 0.64f, 1f);

        private static readonly string[] Roles = { "Fighters", "Master", "Assassin", "Tank", "Shooter", "Support" };
        private static readonly string[] EnglishRoles = { "Fighter", "Mage", "Assassin", "Tank", "Marksman", "Support" };
        private static string[] RoleNames => English ? EnglishRoles : ChineseRoles;
        private static readonly string[] ChineseRoles = { "战士", "法师", "刺客", "坦克", "射手", "辅助" };

        private readonly string[] originalLanes, originalMastery;
        private string[] Lanes => LegacyMobaEnglish.LaneNames(originalLanes);
        private string[] Mastery => LegacyMobaEnglish.LevelNames(originalMastery);
        private readonly Font font;
        private readonly Func<string, string> localize;
        private readonly Action close;
        private readonly Action<int> chooseHero;
        private readonly Action<int, int> chooseSkill;
        private readonly LegacyOpeningMobaSkillHint.Panel skillHint;
        private readonly RectTransform overlay;
        private readonly Text title, status, closeLabel, confirmLabel;
        private readonly Button confirm;
        private readonly Button compare;
        private readonly Text compareLabel;
        private readonly Image target;
        private readonly RectTransform pendingBan;
        private readonly Transform targetRow;
        private int targetLane;
        private readonly Side blue, red;
        private Side selectedPool;
        private LegacyOpeningMobaDraft draft;
        private Catalog catalog;
        private int selectedHero;

        private readonly LegacyOpeningMobaDraftBoard board;
        private readonly CanvasGroup frameInput;
        private RectTransform lineupLayer;
        private Button lineupSource;
        internal int PlayerLane => targetLane;
        internal bool IsOpen => overlay.gameObject.activeSelf;

        internal LegacyOpeningMobaDraftDetails(Transform parent, Font font, string[] lanes, string[] mastery,
            Func<string, string> localize, Action close, Action<int> chooseHero, Action<int, int> chooseSkill,
            LegacyOpeningMobaSkillHint.Panel skillHint,
            LegacyOpeningMobaDraftRow[] ownRows, LegacyOpeningMobaDraftRow[] enemyRows)
        {
            this.font = font;
            originalLanes = lanes;
            originalMastery = mastery;
            this.localize = localize;
            this.close = close;
            this.chooseHero = chooseHero;
            this.chooseSkill = chooseSkill;
            this.skillHint = skillHint;
            board = parent.GetComponent<LegacyOpeningMobaDraftBoard>();
            overlay = Rect(parent, "Draft Details", Vector2.zero, Vector2.zero);
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            var frame = LegacyOpeningCareerMenu.Instantiate("UI/Club/manager_draft_detail", overlay,
                "Details Frame", font).transform;
            frameInput = frame.gameObject.AddComponent<CanvasGroup>();
            var backdrop = frame.Find("Bg").GetComponent<Image>();
            backdrop.raycastTarget = true;
            backdrop.color = new Color32(16, 18, 28, 255);
            title = frame.Find("Title").GetComponent<Text>();
            title.resizeTextForBestFit = true;
            title.resizeTextMaxSize = 32;
            title.resizeTextMinSize = 18;
            var cancel = Move(frame.Find("Buttons/Cancel"), frame, "Close Details");
            closeLabel = cancel.Find("Text").GetComponent<Text>();
            cancel.GetComponent<Button>().onClick.AddListener(() => close());
            var apply = Move(frame.Find("Buttons/Confirm"), frame, "Confirm Selection");
            confirm = apply.GetComponent<Button>();
            confirm.onClick.AddListener(Confirm);
            confirmLabel = apply.Find("Text").GetComponent<Text>();
            targetRow = frame.Find("Target/Pick");
            targetRow.Find("Member").gameObject.SetActive(false);
            pendingBan = Move(frame.Find("Target/Ban"), frame, "Pending Ban");
            pendingBan.Find("productIcon").gameObject.SetActive(false);
            pendingBan.Find("select").gameObject.SetActive(true);
            pendingBan.Find("add").gameObject.SetActive(false);
            pendingBan.Find("tip").gameObject.SetActive(false);
            target = Rect(frame, "Target Hero", new Vector2(55, 55), Vector2.zero).gameObject.AddComponent<Image>();
            target.preserveAspect = true;
            target.raycastTarget = false;
            status = Label(frame, "Selection Status", "", 17, 347, 89, 412, 410);
            (compare, compareLabel) = Button(frame, "Compare Target", "", 201, 36, 474, -495, CompareTarget);
            blue = new Side(this, frame, true, ownRows);
            red = new Side(this, frame, false, enemyRows);
            Close();
        }

        // Retain the prefab's visual position when grouping controls by team for input and focus.
        private static RectTransform Move(Transform child, Transform parent, string name)
        {
            var rect = (RectTransform)child;
            rect.SetParent(parent, true);
            rect.name = name;
            return rect;
        }

        private static void CopyMember(Transform container, LegacyOpeningMobaDraftRow source)
        {
            var previous = container.Find("Member");
            if (previous != null)
            {
                previous.gameObject.SetActive(false);
                previous.name = "Previous Member";
                UnityEngine.Object.Destroy(previous.gameObject);
            }
            var member = (RectTransform)UnityEngine.Object.Instantiate(source.transform.Find("Member"), container, false);
            member.name = "Member";
            member.anchorMin = member.anchorMax = member.pivot = new Vector2(.5f, .5f);
            member.anchoredPosition = Vector2.zero;
            if (!member.TryGetComponent(out CanvasGroup group))
                group = member.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            foreach (var control in member.GetComponentsInChildren<Selectable>(true))
                control.enabled = false;
            member.Find("Change")?.gameObject.SetActive(false);
            member.Find("HintBtn")?.gameObject.SetActive(false);
            member.gameObject.SetActive(true);
        }

        internal void Show(LegacyOpeningLeague league, LegacyOpeningMobaDraft state, Team opponent, int adviceLane)
        {
            catalog = league.DevelopmentRules;
            draft = state;
            selectedHero = 0;
            selectedPool = null;
            closeLabel.text = Localize("关闭", "Close");
            confirmLabel.text = draft.IsComplete ? Localize("完成", "Done") :
                draft.CurrentTurn?.StarterPosition == null ? Localize("确认禁用", "Confirm ban") : Localize("确认选用", "Confirm pick");
            compareLabel.text = draft.IsComplete ? Localize("查看双方本局技巧", "View matchup skills") :
                Localize("对比双方同位置", "Compare by position");
            overlay.SetAsLastSibling();
            overlay.gameObject.SetActive(true);
            int position = draft.CurrentTurn?.StarterPosition ?? adviceLane;
            targetLane = position;
            if (draft.CurrentTurn?.StarterPosition != null)
                title.text = Localize("为以下选手选用英雄 · ", "Pick for ") + Lanes[position] + " · " +
                        league.PlayerTeam.Members[position].Draft.PlayerIdentity.Nickname;
            blue.Show(league.PlayerTeam, position, league.IdentityEditConfig.Colors);
            red.Show(opponent, position, league.IdentityEditConfig.Colors);
            targetRow.gameObject.SetActive(draft.IsComplete || draft.CurrentTurn?.StarterPosition != null);
            if (!draft.IsComplete && targetRow.gameObject.activeSelf)
                blue.ShowFace(position);
            UpdateSelection();
        }

        internal void Close()
        {
            CloseLineup();
            skillHint.Hide();
            overlay.gameObject.SetActive(false);
        }

        internal bool DismissPicker()
        {
            if (lineupLayer != null)
            {
                CloseLineup();
                if (lineupSource != null && lineupSource.IsInteractable() && EventSystem.current != null)
                    lineupSource.Select();
                return true;
            }
            // uGUI sends Cancel to the open dropdown in the same frame as Escape.
            return overlay.GetComponentsInChildren<Dropdown>().Any(filter => filter.transform.Find("Dropdown List") != null);
        }

        internal void CloseLineup()
        {
            if (lineupLayer == null)
                return;
            lineupLayer.gameObject.SetActive(false);
            lineupLayer.name = "Closing Member List";
            UnityEngine.Object.Destroy(lineupLayer.gameObject);
            lineupLayer = null;
            frameInput.interactable = true;
        }

        // UIBanPickDetail/Member/AllPanel. Snapshot the visible rows only, including the
        // board's skill visibility rules. Reopen from the board after each equipment change.
        private void OpenLineup(Side side, LegacyOpeningMobaDraftRow[] rows, Button source)
        {
            if (!IsOpen || lineupLayer != null)
                return;
            lineupSource = source;
            skillHint.Hide();
            frameInput.interactable = false;
            lineupLayer = Rect(overlay, "Member List Layer", Vector2.zero, Vector2.zero);
            lineupLayer.anchorMin = Vector2.zero;
            lineupLayer.anchorMax = Vector2.one;
            var dismiss = CreateButton(lineupLayer, CloseLineup);
            dismiss.image.color = Color.clear;
            dismiss.transition = Selectable.Transition.None;
            var panel = UnityEngine.Object.Instantiate(side.lineup, side.lineup.parent, false);
            Move(panel, lineupLayer, "AllPanel");
            panel.gameObject.SetActive(true);
            foreach (Transform child in panel)
                if (child.name.StartsWith("Bg", StringComparison.Ordinal))
                    child.GetComponent<Image>().raycastTarget = false;
            panel.Find("Image").GetComponent<Image>().raycastTarget = false;
            for (int i = 0; i < rows.Length; i++)
            {
                int position = i;
                string name = (side == blue ? "Player (" : "AI (") + (i + 1) + ")";
                var item = (RectTransform)panel.Find(name);
                item.name = "Starter " + (i + 1);
                var button = CreateButton(item, () =>
                {
                    CloseLineup();
                    // UIHeroBanPickDetail.OnMemberClick updates only the chosen team's pool.
                    // The central matchup follows the last starter, even when browsing a rival.
                    side.SelectMember(position);
                });
                if (i == side.Lane) button.image.color = Selected;
                CopyMember(item, rows[i]);
            }
        }

        private string HeroName(int heroId) => localize(catalog.GetChampion(heroId).NameKey);

        private void UpdateSelection(int unavailable = 0)
        {
            int? picker = draft.CurrentTurn?.StarterPosition;
            bool banning = !draft.IsComplete && !picker.HasValue;
            pendingBan.gameObject.SetActive(banning);
            pendingBan.Find("select").gameObject.SetActive(selectedHero == 0);
            target.rectTransform.anchoredPosition = banning ? new Vector2(0, 419) : new Vector2(183, 410);
            target.gameObject.SetActive(!draft.IsComplete && selectedHero != 0);
            compare.gameObject.SetActive(draft.IsComplete || selectedHero != 0);
            if (banning)
            {
                title.text = selectedHero == 0 ? Localize("请选择禁用的英雄", "Choose a hero to ban") :
                    Localize("待禁用 · ", "Ban preview · ") + HeroName(selectedHero);
                compareLabel.text = Localize("对比双方 · ", "Compare · ") + Lanes[targetLane];
            }
            if (draft.IsComplete)
                ShowMatchup(targetLane);
            else if (unavailable != 0)
            {
                string reason = draft.PlayerBans.Contains(unavailable) ? Localize("己方已禁用", "Banned by your team") :
                    draft.OpponentBans.Contains(unavailable) ? Localize("对方已禁用", "Banned by your opponent") :
                    draft.PlayerPicks.Any(p => p?.HeroId == unavailable) ? Localize("己方已选用", "Picked by your team") :
                    Localize("对方已选用", "Picked by your opponent");
                status.text = HeroName(unavailable) + " · " + reason + (selectedHero == 0
                    ? Localize("，请另选英雄。", ". Choose another hero.")
                    : (banning ? Localize("\n待禁用 · ", "\nPending ban · ") : Localize("\n待选用 · ", "\nPending pick · ")) +
                      HeroName(selectedHero));
            }
            else if (selectedHero == 0)
                status.text = Localize("请选择一名尚未被禁用或选用的英雄", "Select an available hero.");
            else
            {
                target.sprite = LegacyRosterPortraits.ResolveHero(catalog.GetChampion(selectedHero).Image);
                status.text = picker is int lane ? blue.TargetSummary(lane, selectedHero) :
                    Localize("己方 · ", "Your team · ") + blue.TargetSummary(targetLane, selectedHero) +
                    Localize("\n对方 · ", "\nOpponent · ") + red.TargetSummary(targetLane, selectedHero);
            }
            confirm.interactable = draft.IsComplete || (selectedHero != 0 && draft.RequiresPlayerChoice && draft.IsAvailable(selectedHero));
            blue.ColorCards();
            red.ColorCards();
        }

        private void ShowMatchup(int position)
        {
            targetLane = position;
            title.text = Localize("英雄技巧选择 · ", "Hero skills · ") + Lanes[position] + " · " +
                blue.StarterName(position);
            blue.ShowFace(position);
            int hero = draft.PlayerPicks[position].Value.HeroId;
            target.sprite = LegacyRosterPortraits.ResolveHero(catalog.GetChampion(hero).Image);
            status.text = Localize("己方 · ", "Your team · ") + blue.EquippedSummary(position) +
                Localize("\n对方 · ", "\nOpponent · ") + red.EquippedSummary(position);
        }

        private void CompareTarget()
        {
            if (draft.IsComplete)
            {
                blue.Compare(targetLane, draft.PlayerPicks[targetLane].Value.HeroId);
                red.Compare(targetLane, draft.OpponentPicks[targetLane].Value.HeroId);
                ShowMatchup(targetLane);
                return;
            }
            if (!draft.RequiresPlayerChoice || selectedHero == 0)
                return;
            int lane = draft.CurrentTurn?.StarterPosition ?? targetLane;
            blue.Compare(lane, selectedHero);
            red.Compare(lane, selectedHero);
            UpdateSelection();
        }

        private void InspectHero(Side side, int hero)
        {
            side.Inspect(hero);
            if (!draft.RequiresPlayerChoice)
                return;
            // UIHeroBanPickDetail.OnHeroClick opens a used hero's profile without
            // replacing the pending selection, its highlighted card or its lane.
            if (!draft.IsAvailable(hero))
            {
                UpdateSelection(hero);
                return;
            }
            selectedHero = hero;
            selectedPool = side;
            if (draft.CurrentTurn?.StarterPosition == null)
                targetLane = side.Lane;
            UpdateSelection();
        }

        private void Confirm()
        {
            if (!IsOpen)
                return;
            if (draft.IsComplete)
                close();
            else if (selectedHero != 0 && draft.RequiresPlayerChoice && draft.IsAvailable(selectedHero))
                chooseHero(selectedHero);
        }

        private sealed class Side
        {
            private readonly LegacyOpeningMobaDraftDetails view;
            private readonly bool isBlue;
            private readonly Text heroHeading, skillStatus;
            private readonly Button previousSkills, nextSkills;
            private readonly (Button control, Text label) counterToggle;
            private readonly Text matchupHint;
            private bool countersOnly;
            private int skillPage;
            private readonly Dropdown masteryFilter, roleFilter;
            private readonly (Button control, Text label) clearFilters;
            private readonly (Button control, Text label)[] skills = new (Button, Text)[4];
            private readonly ScrollRect scroll;
            private readonly RectTransform pool;
            private readonly List<HeroCard> cards = new();
            private Team team;
            private int lane, inspectedHero;
            internal int Lane => lane;
            internal string StarterName(int position) => team.Members[position].Draft.PlayerIdentity.Nickname;
            private string Nickname => StarterName(lane);
            private LegacyStarterRoster.Specialization Development => team.Members[lane].Draft.Development;
            private IReadOnlyList<LegacyOpeningMobaDraft.Pick?> Picks =>
                isBlue ? view.draft.PlayerPicks : view.draft.OpponentPicks;

            private readonly Button[] banSlots = new Button[3];

            private readonly LegacyClubBadgeView badge;
            internal readonly RectTransform lineup;
            private readonly Transform activeRow, cardTemplate;
            private readonly LegacyOpeningMobaDraftRow[] rows;
            private readonly Text masteryLabel, roleLabel;
            private readonly LegacyOpeningMobaDraftProfile profile;

            internal Side(LegacyOpeningMobaDraftDetails view, Transform parent, bool isBlue,
                LegacyOpeningMobaDraftRow[] rows)
            {
                this.view = view;
                this.isBlue = isBlue;
                this.rows = rows;
                string team = isBlue ? "Player" : "AI";
                var pane = parent.Find(team);
                pane.name = isBlue ? "Blue Details" : "Red Details";
                var crest = Move(parent.Find(isBlue ? "BP/BlueTeam" : "BP/Red"), pane, "Club Badge");
                badge = LegacyClubBadgeView.BindOriginal(crest);
                for (int i = 0; i < banSlots.Length; i++)
                {
                    int slot = i;
                    string path = (isBlue ? "BP/BanBlue/" : "BP/BanRed/") + (i == 0 ? "banHero" : $"banHero ({i})");
                    var rect = Move(parent.Find(path), pane, "Inspect Ban " + (i + 1));
                    rect.Find("select").gameObject.SetActive(false);
                    rect.Find("add").gameObject.SetActive(false);
                    rect.Find("tip").gameObject.SetActive(false);
                    var button = banSlots[i] = CreateButton(rect, () =>
                    {
                        var list = isBlue ? view.draft.PlayerBans : view.draft.OpponentBans;
                        if (slot < list.Count) view.InspectHero(this, list[slot]);
                    });
                    button.transition = Selectable.Transition.None;
                }
                var member = pane.Find("Member");
                lineup = (RectTransform)member.Find("AllPanel");
                lineup.gameObject.SetActive(false);
                activeRow = member.Find(team);
                var open = Move(member.Find("Button"), pane, "Member List").GetComponent<Button>();
                open.onClick.AddListener(() => view.OpenLineup(this, rows, open));
                masteryLabel = member.Find("Proficiency/Text").GetComponent<Text>();
                roleLabel = member.Find("Character/Text").GetComponent<Text>();
                masteryFilter = Filter(member.Find("Proficiency/DropdownProficiency"), pane, "Mastery Filter");
                roleFilter = Filter(member.Find("Character/DropdownCharacter"), pane, "Role Filter");

                var viewport = pane.Find(team + "Heroes");
                viewport.name = "Hero Pool Viewport";
                scroll = viewport.GetComponent<ScrollRect>();
                scroll.horizontal = false;
                scroll.scrollSensitivity = 60;
                scroll.movementType = ScrollRect.MovementType.Clamped;
                var clip = (RectTransform)viewport.Find("Viewport");
                pool = (RectTransform)clip.Find("Content");
                pool.name = "Hero Pool";
                cardTemplate = pool.Find("BigItem");
                cardTemplate.gameObject.SetActive(false);
                scroll.viewport = clip;
                scroll.content = pool;
                clearFilters = view.Button(pane, "Clear Filters", "", 410, 44, 0, -75, ResetFilters);
                var grid = pool.gameObject.AddComponent<GridLayoutGroup>();
                grid.padding = new RectOffset(12, 10, 8, 5);
                grid.cellSize = new Vector2(100, 148);
                grid.spacing = new Vector2(10, 12);
                grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                grid.constraintCount = 5;

                var sidebar = Move(parent.Find(team + "HeroMember"), pane, "Hero Profile");
                profile = new LegacyOpeningMobaDraftProfile(sidebar, view.board);
                heroHeading = profile.HeroName;
                var section = profile.Skills;
                skillStatus = view.Label(section, "Skill Status", "", 16, 260, 33, 0, 113);
                previousSkills = view.Button(section, "Previous Skills", "‹", 38, 30, -149, 114, () => ChangeSkillPage(-1)).control;
                nextSkills = view.Button(section, "Next Skills", "›", 38, 30, 149, 114, () => ChangeSkillPage(1)).control;
                for (int i = 0; i < skills.Length; i++)
                {
                    int slot = i;
                    skills[i] = profile.CreateSkill(i, () => SelectSkill(slot));
                }
                if (isBlue)
                    counterToggle = view.Button(section, "Counter Skills", "", 205, 28, 0, -152, ToggleCounters);
                matchupHint = view.Label(section, "Skill Matchup", "", 15, 330, 33, 0, -121);
            }

            private Dropdown Filter(Transform source, Transform parent, string name)
            {
                var filter = Move(source, parent, name).GetComponent<Dropdown>();
                filter.image.raycastTarget = true;
                var item = filter.itemText.transform.parent.GetComponent<Toggle>();
                var hit = item.transform.Find("Item Background").GetComponent<Image>();
                hit.enabled = hit.raycastTarget = true;
                hit.color = new Color32(87, 95, 117, 255);
                item.targetGraphic = hit;
                filter.template.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 252);
                foreach (var label in new[] { filter.captionText, filter.itemText })
                {
                    label.font = view.font;
                    label.resizeTextForBestFit = true;
                    label.resizeTextMinSize = 11;
                    label.resizeTextMaxSize = 16;
                }
                filter.onValueChanged.AddListener(_ => RefreshPool());
                return filter;
            }

            private static void SetOptions(Dropdown filter, string[] names)
            {
                filter.ClearOptions();
                filter.AddOptions(new[] { Localize("所有", "All") }.Concat(names).ToList());
            }

            private void ResetFilters()
            {
                masteryFilter.SetValueWithoutNotify(0);
                roleFilter.SetValueWithoutNotify(0);
                RefreshPool();
            }

            internal void Show(Team newTeam, int position, Color[] palette)
            {
                team = newTeam;
                masteryLabel.text = Localize("英雄熟练度", "Mastery");
                roleLabel.text = Localize("英雄定位", "Role");
                SetOptions(masteryFilter, view.Mastery);
                SetOptions(roleFilter, RoleNames);
                clearFilters.label.text = Localize("没有符合条件的英雄 · 清除筛选", "No matching heroes · Clear filters");
                badge.ShowNamedBadge(team.Name, team.BadgeFigure, palette);
                var banList = isBlue ? view.draft.PlayerBans : view.draft.OpponentBans;
                for (int i = 0; i < banSlots.Length; i++)
                {
                    var slot = banSlots[i];
                    slot.gameObject.SetActive(true);
                    slot.interactable = i < banList.Count;
                    var icon = slot.transform.Find("productIcon").GetComponent<Image>();
                    icon.gameObject.SetActive(slot.interactable);
                    if (slot.interactable)
                        icon.sprite = LegacyRosterPortraits.ResolveHero(view.catalog.GetChampion(banList[i]).Image);
                }
                ShowMember(position);
            }

            internal void ShowFace(int position) => CopyMember(view.targetRow, rows[position]);

            internal string EquippedSummary(int position)
            {
                var pick = Picks[position].Value;
                var starter = team.Members[position].Draft;
                string skill = Localize("未装备技巧", "No skill equipped");
                if (pick.SkillIndex > 0)
                {
                    var equipped = starter.Development.Skills[pick.SkillIndex - 1];
                    skill = !isBlue && equipped.HiddenUses > 0 ? Localize("技巧未公开", "Undisclosed skill") :
                        view.localize(view.catalog.GetSkillNameKey(equipped.EffectId));
                }
                return TargetSummary(position, pick.HeroId) + " · " + skill;
            }

            internal string TargetSummary(int position, int heroId)
            {
                var starter = team.Members[position].Draft;
                int level = view.catalog.GetHeroSkills(starter.Development, view.catalog.GetChampion(heroId))
                    .Where(skill => isBlue || skill.HiddenUses <= 0)
                    .Select(skill => skill.Stars).DefaultIfEmpty().Max();
                return view.Lanes[position] + " · " + starter.PlayerIdentity.Nickname + " → " +
                    view.HeroName(heroId) + " · " + view.Mastery[level];
            }

            internal void Compare(int position, int heroId)
            {
                ShowMember(position, heroId);
                int row = cards.FindIndex(card => card.id == heroId) / 5;
                float range = pool.rect.height - scroll.viewport.rect.height;
                if (range > 0)
                    scroll.verticalNormalizedPosition = 1f - Mathf.Clamp01(row * 160f / range);
            }

            internal void SelectMember(int position)
            {
                if (view.draft.IsComplete)
                {
                    Compare(position, Picks[position].Value.HeroId);
                    view.ShowMatchup(position);
                    return;
                }
                ShowMember(position);
                if (view.draft.CurrentTurn?.StarterPosition == null && view.selectedHero != 0)
                    view.targetLane = position;
                view.UpdateSelection();
            }

            private void ShowMember(int position, int? focusHero = null)
            {
                lane = position;
                CopyMember(activeRow, rows[lane]);
                ResetFilters();
                Inspect(focusHero ?? Picks[position]?.HeroId ?? 0);
            }

            private void RefreshPool()
            {
                int masterySelection = masteryFilter.value;
                int role = roleFilter.value;
                var heroes = view.catalog.GetHeroPool(Development, includeHidden: isBlue)
                    .Where(entry => (masterySelection == 0 || entry.Level == masterySelection - 1) &&
                        (role == 0 || Array.IndexOf(entry.Hero.Roles, Roles[role - 1]) >= 0)).ToArray();
                clearFilters.control.gameObject.SetActive(heroes.Length == 0);
                for (int i = 0; i < heroes.Length; i++)
                {
                    if (cards.Count <= i)
                        cards.Add(new HeroCard(this, pool));
                    var (champion, level) = heroes[i];
                    cards[i].Show(champion, level);
                }
                for (int i = heroes.Length; i < cards.Count; i++)
                    cards[i].control.gameObject.SetActive(false);
                int rows = (heroes.Length + 4) / 5;
                pool.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, rows == 0 ? 12 : rows * 160 + 5);
                scroll.StopMovement();
                scroll.verticalNormalizedPosition = 1;
                ColorCards();
            }

            internal void ColorCards()
            {
                foreach (var card in cards)
                {
                    if (!card.control.gameObject.activeSelf)
                        continue;
                    bool focused = view.draft.IsComplete ? card.id == inspectedHero :
                        view.selectedPool == this && card.id == view.selectedHero;
                    card.control.image.color = focused ? new Color32(46, 157, 166, 170)
                        : view.draft.IsAvailable(card.id) ? Color.clear : new Color32(141, 36, 47, 150);
                    card.portrait.color = focused || view.draft.IsAvailable(card.id) ? Color.white : new Color(0.72f, 0.72f, 0.72f, 1f);
                }
            }

            internal void Inspect(int heroId)
            {
                inspectedHero = heroId;
                countersOnly = false;
                if (view.draft.IsComplete)
                    ColorCards();
                var banList = isBlue ? view.draft.PlayerBans : view.draft.OpponentBans;
                bool banning = view.draft.CurrentTurn is { StarterPosition: null } turn && turn.IsPlayer == isBlue;
                for (int i = 0; i < banSlots.Length; i++)
                    banSlots[i].transform.Find("select").gameObject.SetActive(
                        i < banList.Count ? banList[i] == heroId : banning && i == banList.Count);
                ShowInspection(focusEquipped: true);
            }

            private void ChangeSkillPage(int step)
            {
                skillPage += step;
                ShowInspection();
            }

            private void ToggleCounters()
            {
                if (!view.IsOpen || !counterToggle.control.isActiveAndEnabled || !counterToggle.control.IsInteractable())
                    return;
                countersOnly = !countersOnly;
                if (countersOnly && view.draft.OpponentPicks[lane] is { } opponent)
                {
                    view.red.Compare(lane, opponent.HeroId);
                    if (CanEditSkill)
                        view.ShowMatchup(lane);
                }
                ShowInspection(focusEquipped: true);
            }

            private void ShowCounterFilter()
            {
                matchupHint.text = inspectedHero == 0 ? "" : Localize("悬停技巧查看效果和克制关系", "Hover over a skill for effects and counters");
                if (!isBlue)
                    return;
                bool paired = inspectedHero != 0 && view.draft.OpponentPicks[lane].HasValue;
                counterToggle.control.gameObject.SetActive(paired);
                if (!paired)
                    return;
                var enemy = view.draft.OpposingSkill(lane);
                counterToggle.control.interactable = enemy.HasValue;
                counterToggle.control.image.color = countersOnly ? Selected : ButtonColor;
                counterToggle.label.text = countersOnly ? Localize("显示全部技巧", "Show all skills") :
                    Localize("仅看克制技巧", "Show counters");
                if (!enemy.HasValue)
                {
                    matchupHint.text = Localize("对位技巧未公开，无法判断克制关系", "Opposing skill undisclosed · Counters unknown");
                    return;
                }
                string opponent = view.Lanes[lane] + " · " + LegacyOpeningMobaSkillHint.Panel.TypeName(enemy.Value.Type);
                var own = view.draft.PreviewSkill(true, lane, inspectedHero, 0);
                matchupHint.text = countersOnly
                    ? Localize($"对位 {opponent} · 本局熟练度 {own.Level} 对 {enemy.Value.Level}",
                        $"Versus {opponent} · Match mastery {own.Level} vs {enemy.Value.Level}")
                    : Localize("对位 " + opponent + " · 悬停查看效果", "Versus " + opponent + " · Hover for effects");
            }

            private void ShowInspection(bool focusEquipped = false)
            {
                view.skillHint.Hide();
                int heroId = inspectedHero;
                profile.Show(view.catalog, heroId);
                ShowCounterFilter();
                var options = Skills();
                if (focusEquipped)
                {
                    int selected = Picks[lane] is { } pick && pick.HeroId == heroId
                        ? Array.FindIndex(options, entry => entry.index == pick.SkillIndex) : -1;
                    skillPage = Math.Max(0, selected) / skills.Length;
                }
                int lastPage = Math.Max(0, (options.Length - 1) / skills.Length);
                skillPage = Math.Clamp(skillPage, 0, lastPage);
                previousSkills.gameObject.SetActive(lastPage > 0);
                nextSkills.gameObject.SetActive(lastPage > 0);
                previousSkills.interactable = skillPage > 0;
                nextSkills.interactable = skillPage < lastPage;
                if (heroId == 0)
                {
                    heroHeading.text = Localize("选择英雄以查看详情", "Select a hero for details");
                    skillStatus.text = "";
                }
                else
                {
                    var hero = view.catalog.GetChampion(heroId);
                    int level = view.catalog.GetHeroSkills(Development, hero).Where(skill => isBlue || skill.HiddenUses <= 0)
                        .Select(skill => skill.Stars).DefaultIfEmpty().Max();
                    heroHeading.text = view.HeroName(heroId) + " · " + view.Mastery[level];

                    if (options.Length == 0)
                        skillStatus.text = countersOnly ?
                            Localize("当前熟练度和士气下没有克制技巧", "No counters at current mastery and morale") :
                            Localize("无适用技巧", "No skills available");
                    else
                        skillStatus.text = CanEditSkill ? Nickname +
                            Localize(" · 点击装备本局技巧", " · Select a skill to equip for this game") :
                            Localize("该选手的适用技巧", "Available skills");
                    if (lastPage > 0)
                        skillStatus.text += $" · {skillPage + 1}/{lastPage + 1}";
                }

                for (int i = 0; i < skills.Length; i++)
                {
                    var (button, label) = skills[i];
                    int option = skillPage * skills.Length + i;
                    button.gameObject.SetActive(option < options.Length);
                    if (option >= options.Length)
                        continue;
                    var (skill, index) = options[option];
                    profile.ShowSkill(button, view.catalog, skill);
                    LegacyOpeningMobaSkillHint.Bind(button, view.skillHint, skill,
                        view.draft.PreviewSkill(isBlue, lane, heroId, skill.EffectId));
                    bool equipped = Picks[lane]?.HeroId == heroId && Picks[lane]?.SkillIndex == index;
                    string stars = Localize($"{skill.Stars} 星", skill.Stars == 1 ? "1 star" : $"{skill.Stars} stars");
                    label.text = (equipped ? Localize("已选 · ", "Equipped · ") : "") +
                        view.localize(view.catalog.GetSkillNameKey(skill.EffectId)) + " · " + stars +
                        (skill.HiddenUses > 0 ? Localize(" · 隐藏", " · Hidden") : "");
                    button.image.color = equipped ? Selected : ButtonColor;
                    button.interactable = CanEditSkill;
                }
            }



            private bool CanEditSkill => isBlue && view.draft.IsComplete && Picks[lane]?.HeroId == inspectedHero;

            private (LegacyStarterRoster.HeroSkill skill, int index)[] Skills()
            {
                if (inspectedHero == 0)
                    return Array.Empty<(LegacyStarterRoster.HeroSkill, int)>();
                var hero = view.catalog.GetChampion(inspectedHero);
                return Development.Skills.Select((skill, i) => (skill, index: i + 1))
                    .Where(entry => (isBlue || entry.skill.HiddenUses <= 0) && Catalog.AppliesTo(entry.skill, hero) &&
                        (!countersOnly || CountersOpponent(entry.skill))).ToArray();
            }

            private bool CountersOpponent(LegacyStarterRoster.HeroSkill skill)
            {
                if (view.draft.OpposingSkill(lane) is not { } enemy)
                    return false;
                var own = view.draft.PreviewSkill(true, lane, inspectedHero, skill.EffectId);
                // The battle treats lower mastery as NONE, even when that player equipped a skill.
                return own.Level >= enemy.Level && view.catalog.Counters(own.Type,
                    own.Level > enemy.Level ? "NONE" : enemy.Type);
            }

            private void SelectSkill(int slot)
            {
                if (!CanEditSkill)
                    return;
                var options = Skills();
                int option = skillPage * skills.Length + slot;
                if (option >= options.Length)
                    return;
                view.chooseSkill(lane, options[option].index);
                CopyMember(activeRow, rows[lane]);
                ShowInspection();
                view.ShowMatchup(lane);
            }

            private sealed class HeroCard
            {
                internal readonly Button control;
                internal readonly Image portrait;
                private readonly LegacyOpeningMobaDraftHero icon;
                private readonly Text label;
                private readonly Side side;
                internal int id;

                internal HeroCard(Side side, Transform parent)
                {
                    this.side = side;
                    var rect = (RectTransform)UnityEngine.Object.Instantiate(side.cardTemplate, parent, false);
                    control = CreateButton(rect, () => side.view.InspectHero(side, id));
                    control.transition = Selectable.Transition.None;
                    var art = (RectTransform)rect.Find("HeroIcon");
                    art.anchorMin = art.anchorMax = art.pivot = new Vector2(.5f, .5f);
                    art.anchoredPosition = Vector2.zero;
                    art.Find("Hide").gameObject.SetActive(false);
                    art.Find("select").gameObject.SetActive(false);
                    art.Find("disable").gameObject.SetActive(false);
                    var oldButton = art.GetComponent<Button>();
                    if (oldButton != null) oldButton.enabled = false;
                    foreach (var image in art.GetComponentsInChildren<Graphic>(true)) image.raycastTarget = false;
                    icon = LegacyOpeningMobaDraftHero.BindSwapChoice(rect);
                    portrait = icon.Portrait;
                    label = art.Find("Name").GetComponent<Text>();
                    label.resizeTextForBestFit = true;
                    label.resizeTextMinSize = 10;
                    label.resizeTextMaxSize = 16;
                }

                internal void Show(Catalog.Champion hero, int level)
                {
                    id = hero.Id;
                    control.name = "Hero " + id;
                    var name = side.view.HeroName(id);
                    icon.Show(id, LegacyRosterPortraits.ResolveHero(hero.Image), name, side.view.Mastery[level],
                        LegacyOpeningMobaPickSelector.MasteryColor(level));
                    label.text = name;
                    control.gameObject.SetActive(true);
                }
            }
        }

        private static RectTransform Rect(Transform parent, string name, Vector2 size, Vector2 at)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = size;
            rect.anchoredPosition = at;
            return rect;
        }

        private Text Label(Transform parent, string name, string copy, int size, float width, float height, float x, float y)
        {
            var text = Rect(parent, name, new Vector2(width, height), new Vector2(x, y)).gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = Math.Min(size, 12);
            text.resizeTextMaxSize = size;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleCenter;
            text.supportRichText = false;
            text.raycastTarget = false;
            text.text = copy;
            return text;
        }

        private (Button control, Text label) Button(Transform parent, string name, string copy,
            float width, float height, float x, float y, Action action)
        {
            var rect = Rect(parent, name, new Vector2(width, height), new Vector2(x, y));
            var label = Label(rect, "Label", copy, 17, width - 8, height - 2, 0, 0);
            return (CreateButton(rect, action), label);
        }

        private static Button CreateButton(RectTransform rect, Action action)
        {
            if (!rect.TryGetComponent(out Image image))
            {
                image = rect.gameObject.AddComponent<Image>();
                image.color = ButtonColor;
            }
            image.raycastTarget = true;
            if (!rect.TryGetComponent(out Button button))
                button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => action());
            return button;
        }
    }
}
