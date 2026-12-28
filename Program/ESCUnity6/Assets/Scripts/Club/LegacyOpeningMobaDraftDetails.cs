using System;
using System.Collections.Generic;
using System.Linq;
using static ESportsClub.Club.LegacyTitleGameSettings;
using UnityEngine;
using UnityEngine.UI;
using Catalog = ESportsClub.Club.LegacyStarterDevelopmentRules.Catalog;
using Team = ESportsClub.Club.LegacyOpeningLeague.LeagueTeam;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningMobaDraftDetails
    {
        private static readonly Color Panel = new(0.09f, 0.14f, 0.20f, 1f);
        private static readonly Color ButtonColor = new(0.21f, 0.31f, 0.43f, 1f);
        private static readonly Color Selected = new(0.28f, 0.46f, 0.64f, 1f);
        private static readonly Color Used = new(0.16f, 0.19f, 0.24f, 1f);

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
        private readonly Button pendingBan;
        private readonly LegacyRosterFaceView targetFace;
        private int targetLane;
        private readonly Side blue, red;
        private Side selectedPool;
        private LegacyOpeningMobaDraft draft;
        private Catalog catalog;
        private int selectedHero;

        private readonly Sprite lineupFrame;
        private readonly CanvasGroup frameInput;
        private RectTransform lineupLayer;
        internal int PlayerLane => targetLane;
        internal bool IsOpen => overlay.gameObject.activeSelf;

        internal LegacyOpeningMobaDraftDetails(Transform parent, Font font, string[] lanes, string[] mastery,
            Func<string, string> localize, Action close, Action<int> chooseHero, Action<int, int> chooseSkill,
            LegacyOpeningMobaSkillHint.Panel skillHint,
            Button banTemplate, LegacyClubBadgeView badgeTemplate, LegacyRosterFaceView faceTemplate,
            LegacyOpeningMobaDraftRow[] ownRows, LegacyOpeningMobaDraftRow[] enemyRows, Sprite lineupArrow, Sprite lineupFrame)
        {
            this.font = font;
            originalLanes = lanes;
            originalMastery = mastery;
            this.localize = localize;
            this.close = close;
            this.chooseHero = chooseHero;
            this.chooseSkill = chooseSkill;
            this.skillHint = skillHint;
            this.lineupFrame = lineupFrame;

            overlay = Rect(parent, "Draft Details", Vector2.zero, Vector2.zero);
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            overlay.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.79f);
            var frame = Rect(overlay, "Details Frame", new Vector2(1510, 844), Vector2.zero);
            frameInput = frame.gameObject.AddComponent<CanvasGroup>();
            frame.gameObject.AddComponent<Image>().color = Panel;
            title = Label(frame, "Title", "", 28, 900, 44, 0, 384);
            closeLabel = Button(frame, "Close Details", "", 100, 40, 681, 384, close).label;
            blue = new Side(this, frame, true, -369, banTemplate, badgeTemplate, ownRows, lineupArrow);
            red = new Side(this, frame, false, 369, banTemplate, badgeTemplate, enemyRows, lineupArrow);
            targetFace = CloneArt(faceTemplate, frame, "Target Starter", -690, -381, 0.78f);
            // UIHeroBanPickDetail.ShowTargetBan marks the empty target until a hero is selected.
            pendingBan = CloneArt(banTemplate, frame, "Pending Ban", -625, -381, 1f);
            pendingBan.enabled = false;
            pendingBan.transform.Find("productIcon").gameObject.SetActive(false);
            pendingBan.transform.Find("select").gameObject.SetActive(true);
            foreach (var graphic in pendingBan.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            target = Rect(frame, "Target Hero", new Vector2(52, 52), new Vector2(-625, -381)).gameObject.AddComponent<Image>();
            target.preserveAspect = true;
            target.raycastTarget = false;
            status = Label(frame, "Selection Status", "", 20, 897, 58, -139, -381);
            (compare, compareLabel) = Button(frame, "Compare Target", "", 218, 44, 433, -381, CompareTarget);
            (confirm, confirmLabel) = Button(frame, "Confirm Selection", "", 154, 44, 640, -381, Confirm);
            Close();
        }

        private static T CloneArt<T>(T source, Transform parent, string name, float x, float y, float scale) where T : Component
        {
            var copy = UnityEngine.Object.Instantiate(source, parent, false);
            copy.name = name;
            var rect = (RectTransform)copy.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.localScale = Vector3.one * scale;
            copy.gameObject.SetActive(true);
            return copy;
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
            targetFace.gameObject.SetActive(draft.IsComplete || draft.CurrentTurn?.StarterPosition != null);
            if (!draft.IsComplete && targetFace.gameObject.activeSelf)
                blue.ShowFace(position);
            UpdateSelection();
        }

        internal void Close()
        {
            CloseLineup();
            skillHint.Hide();
            overlay.gameObject.SetActive(false);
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
        private void OpenLineup(Side side, LegacyOpeningMobaDraftRow[] rows)
        {
            if (!IsOpen || lineupLayer != null)
                return;
            skillHint.Hide();
            frameInput.interactable = false;
            lineupLayer = Rect(overlay, "Member List Layer", Vector2.zero, Vector2.zero);
            lineupLayer.anchorMin = Vector2.zero;
            lineupLayer.anchorMax = Vector2.one;
            var dismiss = CreateButton(lineupLayer, CloseLineup);
            dismiss.image.color = Color.clear;
            dismiss.transition = Selectable.Transition.None;
            var panel = Rect(lineupLayer, "AllPanel", new Vector2(461.04f, 441), new Vector2(side == blue ? -369 : 369, -8));
            panel.gameObject.AddComponent<Image>().color = Panel;
            for (int i = 0; i < rows.Length; i++)
            {
                int position = i;
                var item = Rect(panel, "Starter " + (i + 1), new Vector2(455, 86.7f), new Vector2(0, (2 - i) * 86.7f));
                var button = CreateButton(item, () =>
                {
                    CloseLineup();
                    if (draft.IsComplete)
                    {
                        targetLane = position;
                        CompareTarget();
                    }
                    else
                        side.SelectMember(position);
                });
                button.image.color = i == side.Lane ? Selected : ButtonColor;
                var member = (RectTransform)UnityEngine.Object.Instantiate(rows[i].transform.Find("Member"), item, false);
                member.name = "Member";
                member.anchoredPosition = new Vector2(10, 0);
                member.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
                foreach (var control in member.GetComponentsInChildren<Selectable>(true))
                    control.enabled = false;
                member.Find("Change")?.gameObject.SetActive(false);
                member.Find("HintBtn")?.gameObject.SetActive(false);
            }
            var border = Rect(panel, "Image", panel.sizeDelta, Vector2.zero).gameObject.AddComponent<Image>();
            border.sprite = lineupFrame;
            border.type = Image.Type.Sliced;
            border.fillCenter = false;
            border.color = new Color32(36, 163, 168, 255);
            border.raycastTarget = false;
        }

        private string HeroName(int heroId) => localize(catalog.GetChampion(heroId).NameKey);

        private void UpdateSelection(int unavailable = 0)
        {
            int? picker = draft.CurrentTurn?.StarterPosition;
            bool banning = !draft.IsComplete && !picker.HasValue;
            pendingBan.gameObject.SetActive(banning && selectedHero == 0);
            target.gameObject.SetActive(draft.IsComplete || selectedHero != 0);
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
                status.text = HeroName(unavailable) + " · " + reason + Localize("，请另选英雄。", ". Choose another hero.");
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
            title.text = Localize("己方技巧 · ", "Your team’s skills · ") + Lanes[position] + " · " +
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
        }

        private void InspectHero(Side side, int hero)
        {
            side.Inspect(hero);
            if (draft.RequiresPlayerChoice)
            {
                selectedHero = draft.IsAvailable(hero) ? hero : 0;
                selectedPool = selectedHero == 0 ? null : side;
                if (draft.CurrentTurn?.StarterPosition == null)
                    targetLane = side.Lane;
                UpdateSelection(selectedHero == 0 ? hero : 0);
            }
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
            private readonly Text heading, bans, heroHeading, attributes, matchups, skillStatus;
            private readonly Button previousSkills, nextSkills;
            private readonly (Button control, Text label) counterToggle;
            private readonly Text matchupHint;
            private bool countersOnly;
            private int skillPage;
            private readonly Dropdown masteryFilter, roleFilter;
            private readonly (Button control, Text label) clearFilters;
            private readonly (Button control, Text label)[] members = new (Button, Text)[5];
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
            private readonly Text listLabel;

            internal Side(LegacyOpeningMobaDraftDetails view, Transform parent, bool isBlue, float x, Button banTemplate,
                LegacyClubBadgeView badgeTemplate, LegacyOpeningMobaDraftRow[] rows, Sprite arrow)
            {
                this.view = view;
                this.isBlue = isBlue;
                var pane = Rect(parent, isBlue ? "Blue Details" : "Red Details", new Vector2(704, 694), new Vector2(x, 9));
                pane.gameObject.AddComponent<Image>().color = new Color(0.12f, 0.19f, 0.27f, 1f);
                badge = CloneArt(badgeTemplate, pane, "Club Badge", -304, 305, 0.84f);
                heading = view.Label(pane, "Club Name", "", 23, 284, 34, -116, 321);
                var lineup = view.Button(pane, "Member List", "", 122, 33, 95, 321, () => view.OpenLineup(this, rows));
                lineup.control.image.color = new Color32(76, 159, 179, 255);
                listLabel = lineup.label;
                listLabel.color = new Color32(9, 28, 43, 255);
                listLabel.rectTransform.sizeDelta = new Vector2(90, 31);
                listLabel.rectTransform.anchoredPosition = new Vector2(-11, 0);
                var icon = Rect(lineup.control.transform, "Image", new Vector2(20, 26), new Vector2(45, 0))
                    .gameObject.AddComponent<Image>();
                icon.sprite = arrow;
                icon.color = new Color32(55, 108, 128, 255);
                icon.raycastTarget = false;
                heading.color = isBlue ? new Color(0.56f, 0.80f, 1f) : new Color(1f, 0.63f, 0.57f);
                bans = view.Label(pane, "Club Bans", "", 17, 414, 32, -51, 289);
                for (int i = 0; i < banSlots.Length; i++)
                {
                    int slot = i;
                    var button = banSlots[i] = UnityEngine.Object.Instantiate(banTemplate, pane, false);
                    button.name = "Inspect Ban " + (i + 1);
                    var rect = (RectTransform)button.transform;
                    rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                    rect.anchoredPosition = new Vector2(190 + i * 59, 305);
                    rect.Find("select").gameObject.SetActive(false);
                    button.image.raycastTarget = true;
                    button.onClick.AddListener(() =>
                    {
                        var list = isBlue ? view.draft.PlayerBans : view.draft.OpponentBans;
                        if (slot < list.Count)
                            view.InspectHero(this, list[slot]);
                    });
                }
                for (int i = 0; i < members.Length; i++)
                {
                    int position = i;
                    members[i] = view.Button(pane, "Starter " + (i + 1), "", 129, 49, -272 + i * 136, 242,
                        () => SelectMember(position));
                }
                // Same arrow, checkmark and list hierarchy as UIBanPickDetail/DropdownCharacter.
                var template = Resources.Load<GameObject>("UI/Club/season_finance").GetComponentInChildren<Dropdown>(true);
                masteryFilter = Filter(template, pane, "Mastery Filter", -170);
                roleFilter = Filter(template, pane, "Role Filter", 170);

                var viewport = Rect(pane, "Hero Pool Viewport", new Vector2(675, 228), new Vector2(0, 46));
                viewport.gameObject.AddComponent<Image>().color = new Color(0.07f, 0.12f, 0.18f, 1f);
                viewport.gameObject.AddComponent<RectMask2D>();
                scroll = viewport.gameObject.AddComponent<ScrollRect>();
                scroll.viewport = viewport;
                scroll.horizontal = false;
                scroll.movementType = ScrollRect.MovementType.Clamped;
                scroll.scrollSensitivity = 33;
                pool = Rect(viewport, "Hero Pool", Vector2.zero, Vector2.zero);
                pool.anchorMin = new Vector2(0, 1);
                pool.anchorMax = Vector2.one;
                pool.pivot = new Vector2(0.5f, 1f);
                pool.anchoredPosition = Vector2.zero;
                scroll.content = pool;
                clearFilters = view.Button(pane, "Clear Filters", "", 410, 44, 0, 46, ResetFilters);
                var grid = pool.gameObject.AddComponent<GridLayoutGroup>();
                grid.padding = new RectOffset(6, 6, 6, 6);
                grid.cellSize = new Vector2(160, 47);
                grid.spacing = new Vector2(6, 5);
                grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                grid.constraintCount = 4;

                heroHeading = view.Label(pane, "Inspected Hero", "", 22, 663, 34, 0, -93);
                attributes = view.Label(pane, "Hero Attributes", "", 16, 660, 34, 0, -128);
                matchups = view.Label(pane, "Hero Matchups", "", 16, 660, 54, 0, -171);
                skillStatus = view.Label(pane, "Skill Status", "", 16, 524, 28, 0, -216);
                previousSkills = view.Button(pane, "Previous Skills", "‹", 52, 30, -302, -216, () => ChangeSkillPage(-1)).control;
                nextSkills = view.Button(pane, "Next Skills", "›", 52, 30, 302, -216, () => ChangeSkillPage(1)).control;
                for (int i = 0; i < skills.Length; i++)
                {
                    int slot = i;
                    skills[i] = view.Button(pane, "Hero Skill " + (i + 1), "", 326, 35,
                        i % 2 == 0 ? -170 : 170, -257 - i / 2 * 41, () => SelectSkill(slot));
                }
                if (isBlue)
                    counterToggle = view.Button(pane, "Counter Skills", "", 190, 28, 238, -330, ToggleCounters);
                matchupHint = view.Label(pane, "Skill Matchup", "", 16, isBlue ? 468 : 660, 28, isBlue ? -99 : 0, -330);
            }

            private Dropdown Filter(Dropdown template, Transform parent, string name, float x)
            {
                var filter = UnityEngine.Object.Instantiate(template, parent, false);
                filter.name = name;
                var rect = (RectTransform)filter.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                rect.localScale = Vector3.one;
                rect.sizeDelta = new Vector2(326, 38);
                rect.anchoredPosition = new Vector2(x, 187);
                filter.image.color = new Color32(87, 95, 117, 255);
                rect.Find("Arrow").GetComponent<Image>().color = new Color32(148, 158, 173, 255);
                filter.template.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 256);
                var item = filter.template.GetComponentInChildren<Toggle>(true);
                item.targetGraphic.color = Color.white;
                var colors = item.colors;
                colors.normalColor = Panel;
                colors.highlightedColor = colors.selectedColor = Selected;
                colors.pressedColor = ButtonColor;
                item.colors = colors;
                foreach (var label in new[] { filter.captionText, filter.itemText })
                {
                    label.font = view.font;
                    label.fontSize = 17;
                    label.resizeTextForBestFit = true;
                    label.resizeTextMinSize = 12;
                    label.resizeTextMaxSize = 17;
                }
                filter.onValueChanged.AddListener(_ => RefreshPool());
                return filter;
            }

            private static void SetOptions(Dropdown filter, string prefix, string[] names)
            {
                filter.ClearOptions();
                filter.AddOptions(new[] { Localize("全部", "All") }.Concat(names).Select(name => prefix + name).ToList());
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
                SetOptions(masteryFilter, Localize("熟练度 · ", "Mastery · "), view.Mastery);
                SetOptions(roleFilter, Localize("定位 · ", "Role · "), RoleNames);
                clearFilters.label.text = Localize("没有符合条件的英雄 · 清除筛选", "No matching heroes · Clear filters");
                badge.ShowNamedBadge(team.Name, team.BadgeFigure, palette);
                heading.text = team.Name;
                listLabel.text = Localize("首发阵容", "Starters");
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
                bans.text = banList.Count == 0 ? Localize("禁用 · 暂无", "No bans") : Localize("禁用 · ", "Bans · ") + string.Join(Localize("、", ", "), banList.Select(view.HeroName));
                ShowMember(position);
            }

            internal void ShowFace(int position)
            {
                var identity = team.Members[position].Draft.PlayerIdentity;
                view.targetFace.Show(identity.Figure, identity.CustomFigure);
            }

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
                ShowMember(position);
                Inspect(heroId);
                int row = cards.FindIndex(card => card.id == heroId) / 4;
                float range = pool.rect.height - scroll.viewport.rect.height;
                if (range > 0)
                    scroll.verticalNormalizedPosition = 1f - Mathf.Clamp01(row * 52f / range);
            }

            internal void SelectMember(int position)
            {
                ShowMember(position);
                if (view.draft.IsComplete)
                    view.ShowMatchup(position);
                else if (view.draft.CurrentTurn?.StarterPosition == null && view.selectedHero != 0)
                {
                    view.targetLane = position;
                    view.UpdateSelection();
                }
            }

            private void ShowMember(int position)
            {
                lane = position;
                for (int i = 0; i < members.Length; i++)
                {
                    members[i].label.text = view.Lanes[i] + "\n" + team.Members[i].Draft.PlayerIdentity.Nickname;
                    members[i].control.image.color = i == lane ? Selected : ButtonColor;
                }
                ResetFilters();
                Inspect(Picks[position]?.HeroId ?? 0);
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
                int rows = (heroes.Length + 3) / 4;
                pool.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, rows == 0 ? 12 : rows * 52 + 7);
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
                    card.control.image.color = focused ? Selected
                        : view.draft.IsAvailable(card.id) ? ButtonColor : Used;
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
                    attributes.text = matchups.text = skillStatus.text = "";
                }
                else
                {
                    var hero = view.catalog.GetChampion(heroId);
                    int level = view.catalog.GetHeroSkills(Development, hero).Where(skill => isBlue || skill.HiddenUses <= 0)
                        .Select(skill => skill.Stars).DefaultIfEmpty().Max();
                    heroHeading.text = view.HeroName(heroId) + " · " + view.Mastery[level];
                    attributes.text = string.Join(" / ", hero.Roles.Select(RoleName)) +
                        Localize($"    防御 {hero.Defense}    输出 {hero.Offense}    难度 {hero.Difficulty}",
                            $"    Defense {hero.Defense}    Offense {hero.Offense}    Difficulty {hero.Difficulty}");
                    matchups.text = Localize("搭档 ", "Partners ") + Names(hero.Partners) + Localize("    克制 ", "    Counters ") + Names(hero.Counters) +
                        Localize("\n被克制 ", "\nCountered by ") + Names(view.catalog.GetCounteredBy(heroId));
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

            private static string RoleName(string key)
            {
                int at = Array.IndexOf(Roles, key);
                return at >= 0 ? RoleNames[at] : key;
            }

            private string Names(IEnumerable<int> ids)
            {
                var names = ids.Select(view.HeroName).ToArray();
                return names.Length == 0 ? "—" : string.Join(Localize("、", ", "), names);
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
                ShowInspection();
                view.ShowMatchup(lane);
            }

            private sealed class HeroCard
            {
                internal readonly Button control;
                internal readonly Image portrait;
                private readonly Text label;
                private readonly Side side;
                internal int id;

                internal HeroCard(Side side, Transform parent)
                {
                    this.side = side;
                    var rect = Rect(parent, "Hero Pool Entry", new Vector2(160, 47), Vector2.zero);
                    control = CreateButton(rect, () => side.view.InspectHero(side, id));
                    portrait = Rect(control.transform, "Champion Portrait", new Vector2(36, 36), new Vector2(-57, 0))
                        .gameObject.AddComponent<Image>();
                    portrait.raycastTarget = false;
                    portrait.preserveAspect = true;
                    label = side.view.Label(control.transform, "Champion Name And Mastery", "", 13, 108, 43, 22, 0);
                }

                internal void Show(Catalog.Champion hero, int level)
                {
                    id = hero.Id;
                    control.name = "Hero " + id;
                    portrait.sprite = LegacyRosterPortraits.ResolveHero(hero.Image);
                    label.text = side.view.HeroName(id) + "\n" + side.view.Mastery[level];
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
            var image = rect.gameObject.AddComponent<Image>();
            image.color = ButtonColor;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => action());
            return button;
        }
    }
}
