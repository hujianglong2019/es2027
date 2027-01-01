using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Catalog = ESportsClub.Club.LegacyStarterDevelopmentRules.Catalog;
using LocalizedCopy = ESportsClub.Club.LegacyOpeningMobaHeroDetail.LocalizedCopy;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningMobaPickSelector : MonoBehaviour
    {
        [Serializable]
        private struct PickSlot
        {
            public RectTransform area;
            public GameObject empty;
            public Button remove;
            public Image portrait;
        }

        [Serializable]
        private struct Foldout
        {
            public Button toggle;
            public RectTransform panel, arrow;
            public float closedHeight;

            internal void Show(bool expanded, float expandedHeight)
            {
                panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, expanded ? expandedHeight : closedHeight);
                arrow.localEulerAngles = new Vector3(0f, 0f, expanded ? 270f : 0f);
            }
        }

        [Serializable]
        private struct SkillIcon
        {
            public string key;
            public Sprite sprite;
        }

        internal static Color32 MasteryColor(int level) => LevelColors[level];

        private static readonly Color32[] LevelColors =
        {
            new(86, 89, 104, 255), new(77, 156, 54, 255), new(40, 160, 147, 255),
            new(33, 125, 192, 255), new(130, 44, 201, 255), new(201, 113, 45, 255)
        };

        [SerializeField] private Button close;
        [SerializeField] private Toggle[] levelFilters, roleFilters;
        [SerializeField] private Image[] levelSwatches;
        [SerializeField] private string[] levelLabels, roles;
        [SerializeField] private PickSlot[] slots;
        [SerializeField] private ScrollRect grid, detailScroll;
        [SerializeField] private RectTransform rowTemplate, baseInfo;
        [SerializeField] private LegacyOpeningMobaPickCard cardTemplate;
        [SerializeField] private LegacyOpeningMobaHeroDetail detail;
        [SerializeField] private LegacyOpeningMobaPickSkill skillTemplate;
        [SerializeField] private int columns;
        [SerializeField] private float columnGap, rowGap;
        [SerializeField] private Foldout relations, skills;
        [SerializeField] private SkillIcon[] typeIcons, characterIcons;
        [SerializeField] private LocalizedCopy[] labels;

        private readonly List<RectTransform> rows = new();
        private readonly List<LegacyOpeningMobaPickCard> cards = new();
        private readonly List<LegacyOpeningMobaPickSkill> skillCards = new();
        private List<(Catalog.Champion Hero, int Level)> pool;
        private LegacyOpeningLeague league;
        private LegacyStarterRoster.Starter inspectedDraft;
        private bool viewingProspect;
        private LegacyOpeningMobaSkillHint.Panel skillHint;
        private Button priorityAction;
        private Text priorityLabel;
        private int memberId;
        private string memberName;
        private float RowHeight => rowTemplate.rect.height;
        private Transform poolHeader;
        private readonly List<(RectTransform Rect, Vector2 Position, Vector2 Size)> pickerLayout = new();
        private LegacyOpeningMobaTactics tactics;
        private LegacyStarterRoster.Specialization development;
        private LegacyOpeningMobaHeroDrag drag;
        private RectTransform[] dropTargets;
        private int position, draggedHero, focusedHero;
        private int openedFrame;
        private float relationsHeight;
        private RectTransform categoryHeader;
        private Image categoryIcon;
        private Text categoryName;
        private int visibleSkills;
        private bool relationsExpanded = true, skillsExpanded = true;

        internal event Action Closed;
        internal event Action Changed;
        internal event Action<int> EditHero;

        private System.Action refreshCaptions;

        private void Awake()
        {
            close.onClick.AddListener(Close);
            for (int i = 0; i < slots.Length; i++)
            {
                int slot = i;
                slots[i].remove.onClick.AddListener(() =>
                {
                    if (tactics == null)
                        return;
                    tactics.RemovePick(position, slot);
                    RefreshPicks();
                    Changed?.Invoke();
                });
            }
            foreach (var filter in levelFilters.Concat(roleFilters))
                filter.onValueChanged.AddListener(selected =>
                {
                    if (selected && pool != null)
                        RefreshGrid();
                });
            for (int i = 0; i < levelSwatches.Length; i++)
                levelSwatches[i].color = MasteryColor(i);
            relationsHeight = relations.panel.rect.height;
            relations.toggle.onClick.AddListener(() => { relationsExpanded = !relationsExpanded; LayoutDetails(); });
            skills.toggle.onClick.AddListener(() => { skillsExpanded = !skillsExpanded; LayoutDetails(); });
            detailScroll.onValueChanged.AddListener(_ => skillHint?.Hide());
            dropTargets = slots.Select(slot => slot.area).ToArray();
            drag = new LegacyOpeningMobaHeroDrag((RectTransform)transform);
        }

        public void Show(LegacyOpeningLeague state, int starterPosition)
        {
            if (state == null)
                throw new ArgumentNullException(nameof(state));
            if (state.Stage != LegacyOpeningLeague.OpeningStage.Confirmed || !state.CanEditMobaPreferences)
                throw new InvalidOperationException("Pick preferences can only be edited in Custom Auto after confirming the lineup.");
            var team = state.PlayerTeam;
            int reserve = starterPosition - LegacyOpeningMobaTactics.StarterCount;
            if (starterPosition < 0 || (starterPosition >= team.Members.Count &&
                (reserve < 0 || reserve >= state.Reserves.Count)))
                throw new ArgumentOutOfRangeException(nameof(starterPosition));

            ShowHeroes(state, reserve < 0 ? team.Members[starterPosition] : state.Reserves[reserve], starterPosition);
        }

        internal void InspectPool(LegacyOpeningLeague state, LegacyOpeningLeague.LeagueMember member)
        {
            if (!state.AllPlayerMembers.Contains(member))
                throw new ArgumentException("Only the current lineup and bench can be inspected.", nameof(member));
            ShowHeroes(state, member, -1);
        }

        private void ShowHeroes(LegacyOpeningLeague state, LegacyOpeningLeague.LeagueMember member, int preferenceSlot) =>
            ShowHeroes(state, member.Id, member.Draft, preferenceSlot, false);

        internal void InspectProspect(LegacyOpeningLeague state, int id, LegacyStarterRoster.Starter draft)
        {
            close.name = "Close Scouted Hero Pool";
            ShowHeroes(state, id, draft, -1, true);
        }

        private void ShowHeroes(LegacyOpeningLeague state, int id, LegacyStarterRoster.Starter draft,
            int preferenceSlot, bool prospect)
        {
            gameObject.SetActive(true);
            refreshCaptions ??= LegacyTitleGameSettings.BindCaptions(gameObject);
            refreshCaptions();
            league = state;
            inspectedDraft = draft;
            memberId = id;
            memberName = draft.PlayerIdentity.Nickname;
            viewingProspect = prospect;
            position = preferenceSlot;
            tactics = position < 0 ? null : state.PlayerTeam.MobaTactics;
            development = draft.Development;
            transform.Find("Select").gameObject.SetActive(tactics != null);
            LayoutPool(draft);
            pool = league.DevelopmentRules.GetHeroPool(development, includeHidden: !viewingProspect);
            int capacity = pool.Count + (tactics == null ? roles.Length - 1 : 0);
            CreateRows((capacity + columns - 1) / columns);
            levelFilters[0].SetIsOnWithoutNotify(true);
            roleFilters[0].SetIsOnWithoutNotify(true);
            focusedHero = 0;
            RefreshGrid();
            transform.SetAsLastSibling();
        }

        private void LayoutPool(LegacyStarterRoster.Starter draft)
        {
            bool viewing = tactics == null;
            var title = transform.Find("Tittle").GetComponent<Text>();
            var tip = transform.Find("TipText").GetComponent<Text>();
            title.gameObject.SetActive(!viewing);
            tip.gameObject.SetActive(!viewing);
            transform.Find("bg").gameObject.SetActive(!viewing);
            if (poolHeader != null)
                poolHeader.gameObject.SetActive(viewing);
            foreach (var value in pickerLayout)
            {
                value.Rect.anchoredPosition = value.Position;
                value.Rect.sizeDelta = value.Size;
            }
            pickerLayout.Clear();
            if (!viewing)
                return;

            if (poolHeader == null)
            {
                poolHeader = LegacyOpeningCareerMenu.Instantiate("UI/Club/moba_pool_header", transform,
                    "Original Member Hero Pool", title.font).transform;
                poolHeader.SetAsFirstSibling();
                // The original uses a blurred background. Keep the roster below it from bleeding through.
                poolHeader.Find("bg").GetComponent<Image>().color = new Color32(34, 39, 56, 255);
                poolHeader.Find("Member/id").gameObject.SetActive(false);
                foreach (var art in poolHeader.GetComponentsInChildren<Graphic>(true))
                    art.raycastTarget = art.transform.name == "bg";
            }
            var head = poolHeader.Find("Member");
            head.gameObject.SetActive(true);
            LegacyOpeningContractPortrait.Show(head, draft.PlayerIdentity);
            var heading = poolHeader.Find("MemberText").GetComponent<Text>();
            heading.gameObject.SetActive(true);
            heading.supportRichText = false;
            heading.resizeTextForBestFit = true;
            heading.resizeTextMinSize = 14;
            heading.resizeTextMaxSize = heading.fontSize;
            heading.text = LegacyTitleGameSettings.Localize(memberName + "的英雄池", memberName + "'s hero pool");
            close.GetComponentInChildren<Text>(true).text = LegacyTitleGameSettings.Localize("确定", "OK");

            // Authored UIMemberHeroPool dimensions at 1920 x 1080. The BP picker has an extra row of slots.
            void Position(Transform target, float x, float y, float width, float height)
            {
                var rect = (RectTransform)target;
                pickerLayout.Add((rect, rect.anchoredPosition, rect.sizeDelta));
                rect.anchoredPosition = new Vector2(x, y);
                rect.sizeDelta = new Vector2(width, height);
            }
            var levels = transform.Find("ToggleLevel");
            Position(levels, -134, 388, 1185, 45);
            Position(levels.Find("ALL"), -497, 0, 158, 30);
            for (int i = 0; i < levelSwatches.Length; ++i)
                Position(levels.Find(i.ToString()), 500 - i * 162.5f, 0, 140, 30);
            Position(transform.Find("TouggleType"), -190, 320, 1302, 46);
            Position(grid.transform, -190, -80, 1304, 729);
            Position(detailScroll.transform, 665, 15, 359, 790);
            Position(close.transform, 1631, -960, 328, 26);
            Position(tip.transform, -190, -100, 1200, 46);
        }

        private Sprite SkillTarget(LegacyStarterRoster.HeroSkill skill) =>
            skill.HeroId == 0 ? Icon(characterIcons, skill.Character) :
                LegacyRosterPortraits.ResolveHero(league.DevelopmentRules.GetChampion(skill.HeroId).Image);

        // Keep the pool read-only. Only the Custom Auto profile can open the editor from here.
        private void RefreshPriorityAction()
        {
            if (focusedHero == 0 || (tactics == null && EditHero == null))
            {
                if (priorityAction != null)
                    priorityAction.gameObject.SetActive(false);
                return;
            }
            if (priorityAction == null)
            {
                priorityAction = Instantiate(close, transform, false);
                priorityAction.name = "Hero Priority";
                priorityAction.onClick = new Button.ButtonClickedEvent();
                priorityAction.onClick.AddListener(ApplyPriority);
                var rect = (RectTransform)priorityAction.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
                rect.anchoredPosition = new Vector2(665f, 421f);
                priorityLabel = priorityAction.GetComponentInChildren<Text>(true);
                priorityLabel.resizeTextForBestFit = true;
                priorityLabel.resizeTextMinSize = 14;
                priorityLabel.resizeTextMaxSize = priorityLabel.fontSize;
            }
            priorityAction.gameObject.SetActive(true);
            var order = tactics?.GetPickPreferences(position);
            bool first = order != null && order[0] == focusedHero;
            bool full = order != null && !order.Contains(focusedHero) && !order.Contains(0);
            priorityAction.interactable = league.CanEditMobaPreferences && !first && !full;
            priorityLabel.text = order == null ? LegacyTitleGameSettings.Localize("编辑此英雄的优先级", "Edit hero priority") :
                first ? LegacyTitleGameSettings.Localize("已是首选", "First choice") :
                full ? LegacyTitleGameSettings.Localize("已满，拖动头像替换", "Full · Drag to replace") :
                LegacyTitleGameSettings.Localize("设为首选", "Make first choice");
        }

        private void ApplyPriority()
        {
            if (!isActiveAndEnabled || focusedHero == 0 || !league.CanEditMobaPreferences ||
                !priorityAction.IsInteractable())
                return;
            if (tactics == null)
            {
                EditHero?.Invoke(focusedHero);
                return;
            }
            if (!tactics.TryPromotePick(position, focusedHero))
                return;
            RefreshPicks();
            Changed?.Invoke();
        }

        internal void FocusPriorityAction()
        {
            if (EventSystem.current != null && priorityAction != null && priorityAction.IsInteractable())
                EventSystem.current.SetSelectedGameObject(priorityAction.gameObject);
        }

        private void ShowFirstHero(List<(Catalog.Champion Hero, int Level)> visible)
        {
            detailScroll.gameObject.SetActive(visible.Count != 0);
            if (visible.Count != 0)
                SelectHero(visible[0].Hero.Id);
            else
            {
                focusedHero = 0;
                MarkInspected(null);
                RefreshPriorityAction();
                skillHint?.Hide();
            }
        }

        private void CreateRows(int count)
        {
            for (int i = rows.Count; i < count; i++)
            {
                var row = Instantiate(rowTemplate, grid.content, false);
                row.anchorMin = row.anchorMax = row.pivot = Vector2.up;
                var first = row.GetComponentInChildren<LegacyOpeningMobaPickCard>(true);
                var firstRect = (RectTransform)first.transform;
                for (int column = 0; column < columns; column++)
                {
                    var card = column == 0 ? first : Instantiate(first, row, false);
                    var rect = (RectTransform)card.transform;
                    rect.anchoredPosition = firstRect.anchoredPosition + Vector2.right * column * (firstRect.rect.width + columnGap);
                    card.Bind(this, grid);
                    cards.Add(card);
                }
                rows.Add(row);
            }
            for (int i = 0; i < count; i++)
                rows[i].anchoredPosition = new Vector2(0f, -i * (RowHeight + rowGap));
        }

        private void RefreshGrid()
        {
            int levelIndex = Array.FindIndex(levelFilters, toggle => toggle.isOn);
            int level = levelIndex == 0 ? -1 : LevelColors.Length - levelIndex;
            string role = roles[Array.FindIndex(roleFilters, toggle => toggle.isOn)];
            var visible = pool.Where(entry => (level < 0 || entry.Level == level) &&
                (string.IsNullOrEmpty(role) || Array.IndexOf(entry.Hero.Roles, role) >= 0)).ToList();
            // UIMemberHeroPool keeps class cards independent of the mastery filter.
            int offset = 0;
            if (tactics == null)
                foreach (string entry in roles)
                    if (!string.IsNullOrEmpty(entry) && (string.IsNullOrEmpty(role) || role == entry))
                    {
                        var card = cards[offset++];
                        card.ShowCategory(entry, Icon(characterIcons, entry), CategoryName(entry));
                        if (!viewingProspect)
                            card.ShowKnowledge(league.Communication.HeroUnderstanding(memberId, -Array.IndexOf(roles, entry)));
                    }
            for (int i = offset; i < cards.Count; i++)
            {
                if (i - offset < visible.Count)
                {
                    var (hero, stars) = visible[i - offset];
                    cards[i].Show(hero.Id, LegacyRosterPortraits.ResolveHero(hero.Image), Localize(hero.NameKey),
                        LegacyMobaEnglish.LevelNames(levelLabels)[stars], MasteryColor(stars));
                    if (tactics == null && !viewingProspect)
                        cards[i].ShowKnowledge(league.Communication.HeroUnderstanding(memberId, hero.Id));
                }
                else
                    cards[i].gameObject.SetActive(false);
            }
            int visibleRows = (offset + visible.Count + columns - 1) / columns;
            for (int i = 0; i < rows.Count; i++)
                rows[i].gameObject.SetActive(i < visibleRows);
            grid.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                visibleRows == 0 ? 0f : visibleRows * (RowHeight + rowGap) - rowGap);
            grid.StopMovement();
            grid.verticalNormalizedPosition = 1f;
            if (tactics != null)
            {
                if (!visible.Any(entry => entry.Hero.Id == focusedHero))
                    ShowFirstHero(visible);
                else
                    MarkInspected(null);
                RefreshPicks();
                var tip = transform.Find("TipText").GetComponent<Text>();
                tip.resizeTextForBestFit = true;
                tip.resizeTextMinSize = 14;
                tip.resizeTextMaxSize = tip.fontSize;
                tip.supportRichText = false;
                tip.text = visible.Count == 0
                    ? LegacyTitleGameSettings.Localize($"{memberName} · 无匹配英雄，请调整筛选。", $"{memberName} · No matching heroes. Change the filters.")
                    : LegacyTitleGameSettings.Localize($"{memberName} · 选英雄后点“设为首选”。拖到上方添加或替换，点上方头像移除。修改立即生效。",
                        $"{memberName} · Select a hero, then click Make first choice. Drag to add or replace. Click a top slot to remove. Changes apply immediately.");
            }
            else
            {
                foreach (var card in cards)
                    card.MarkPicked(false);
                var tip = transform.Find("TipText").GetComponent<Text>();
                tip.gameObject.SetActive(visible.Count == 0);
                tip.text = LegacyTitleGameSettings.Localize("无匹配英雄。", "No matching heroes.");
                // ResetCurrentSkill refreshes the grid. Keep the displayed hero when it still matches.
                if (EditHero == null && visible.Any(entry => entry.Hero.Id == focusedHero))
                    MarkInspected(null);
                else if (string.IsNullOrEmpty(role))
                    ShowFirstHero(visible);
                else
                    SelectCategory(role);
            }
        }

        private string CategoryName(string role) => Localize(league.DevelopmentRules.GetHeroCopy(role).NameKey);

        internal void SelectCategory(string role)
        {
            if (tactics != null)
                return;
            // UIMemberHeroPool.OnHeroClick opens shared skills without changing either filter or scroll position.
            detailScroll.gameObject.SetActive(true);
            focusedHero = 0;
            MarkInspected(role);
            RefreshPriorityAction();
            if (categoryHeader == null)
            {
                // UIMemberHeroPool and UICommunicationTrainHeroSelect share the original CharacterDetail.
                var template = Resources.Load<RectTransform>("UI/Club/communication_heroes").Find("CharacterDetail");
                BindCategoryHeader((RectTransform)Instantiate(template, detailScroll.content, false));
            }
            categoryHeader.gameObject.SetActive(true);
            categoryIcon.sprite = Icon(characterIcons, role);
            categoryName.text = CategoryName(role);
            baseInfo.gameObject.SetActive(false);
            relations.panel.gameObject.SetActive(false);
            ShowSkills(development.Skills.Where(skill => skill.HeroId == 0 && skill.Character == role));
            if (visibleSkills == 0)
                categoryName.text += LegacyTitleGameSettings.Localize("\n暂无该类别通用技巧", "\nNo shared skills for this class");
        }

        private void BindCategoryHeader(RectTransform panel)
        {
            categoryHeader = panel;
            panel.name = "CharacterDetail";
            panel.SetParent(detailScroll.content, false);
            panel.anchorMin = panel.pivot = Vector2.up;
            panel.anchorMax = Vector2.one;
            panel.anchoredPosition = Vector2.zero;
            panel.sizeDelta = new Vector2(0, baseInfo.rect.height);
            panel.gameObject.SetActive(false);
            categoryIcon = panel.Find("CharacterIcon/Icon").GetComponent<Image>();
            categoryName = panel.Find("CharacterIcon/Name").GetComponent<Text>();
            categoryName.font = transform.Find("Tittle").GetComponent<Text>().font;
            // The shipped label fits one line. Grow the optional skill note away from the portrait.
            var caption = categoryName.rectTransform;
            caption.anchorMin = caption.anchorMax = caption.pivot = new Vector2(.5f, 1);
            caption.anchoredPosition = Vector2.zero;
            categoryName.alignment = TextAnchor.UpperCenter;
            categoryName.supportRichText = false;
            categoryName.resizeTextForBestFit = true;
            categoryName.resizeTextMinSize = 14;
            categoryName.resizeTextMaxSize = 20;
        }

        private void MarkInspected(string role)
        {
            foreach (var card in cards)
                if (card.gameObject.activeSelf)
                    card.MarkInspected(focusedHero, role);
        }

        internal void SelectHero(int heroId)
        {
            var catalog = league.DevelopmentRules;
            var hero = catalog.GetChampion(heroId);
            focusedHero = heroId;
            MarkInspected(null);
            RefreshPriorityAction();
            detailScroll.gameObject.SetActive(true);
            if (categoryHeader != null)
                categoryHeader.gameObject.SetActive(false);
            baseInfo.gameObject.SetActive(true);
            relations.panel.gameObject.SetActive(true);
            detail.EnableHints(transform);
            detail.Show(catalog, hero, Localize);
            ShowSkills(catalog.GetHeroSkills(development, hero));
        }

        private void ShowSkills(IEnumerable<LegacyStarterRoster.HeroSkill> entries)
        {
            var catalog = league.DevelopmentRules;
            int count = 0;
            foreach (var skill in entries)
            {
                if (viewingProspect && skill.HiddenUses > 0)
                    continue;
                if (count == skillCards.Count)
                {
                    var card = Instantiate(skillTemplate, skills.panel, false);
                    var rect = (RectTransform)card.transform;
                    var templateRect = (RectTransform)skillTemplate.transform;
                    rect.anchoredPosition = templateRect.anchoredPosition + Vector2.down * count * templateRect.rect.height;
                    skillCards.Add(card);
                }
                var type = catalog.LaneSkill(skill.EffectId).Type;
                var view = skillCards[count++];
                view.Show(Localize(catalog.GetSkillNameKey(skill.EffectId)), Icon(typeIcons, type), SkillTarget(skill), skill.Stars);
                view.EnableHint();
                skillHint ??= new LegacyOpeningMobaSkillHint.Panel((RectTransform)transform,
                    transform.Find("TipText").GetComponent<Text>().font, catalog, Localize,
                    key => Icon(typeIcons, key), SkillTarget);
                var preview = focusedHero == 0 ? (0, type) :
                    LegacyOpeningMobaDraft.PreviewPlayerSkill(league, inspectedDraft, memberId, !viewingProspect,
                        focusedHero, skill.EffectId);
                LegacyOpeningMobaSkillHint.Bind(view, skillHint, skill, preview, focusedHero == 0);
            }
            for (int i = count; i < skillCards.Count; i++)
                skillCards[i].gameObject.SetActive(false);
            visibleSkills = count;
            skillsExpanded = true;
            LayoutDetails();
            detailScroll.StopMovement();
            detailScroll.verticalNormalizedPosition = 1f;
        }

        private void LayoutDetails()
        {
            skillHint?.Hide();
            relations.Show(relationsExpanded, relationsHeight);
            float top = baseInfo.rect.height + (relations.panel.gameObject.activeSelf ? relations.panel.rect.height : 0f);
            skills.panel.gameObject.SetActive(visibleSkills != 0 || baseInfo.gameObject.activeSelf);
            if (categoryHeader != null)
            {
                // CharacterDetail and HeroMember both carry a translucent backdrop. Draw only one.
                bool fullCategory = categoryHeader.gameObject.activeSelf && visibleSkills == 0;
                detailScroll.transform.Find("bg").gameObject.SetActive(!fullCategory);
                categoryHeader.Find("bg").gameObject.SetActive(fullCategory);
                if (fullCategory)
                    top = Mathf.Max(top, ((RectTransform)detailScroll.transform).rect.height);
                categoryHeader.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, top);
            }
            float skillHeight = ((RectTransform)skillTemplate.transform).rect.height * Math.Max(1, visibleSkills);
            skills.Show(skillsExpanded, skills.closedHeight + skillHeight);
            skills.panel.anchoredPosition = new Vector2(skills.panel.anchoredPosition.x, -top);
            detailScroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                top + (skills.panel.gameObject.activeSelf ? skills.panel.rect.height : 0f));
        }

        internal bool BeginHeroDrag(int heroId, Sprite portrait, PointerEventData pointer)
        {
            if (tactics == null || tactics.GetPickPreferences(position).Contains(heroId))
                return false;
            SelectHero(heroId);
            draggedHero = heroId;
            drag.Start(portrait, pointer);
            return true;
        }

        internal void MoveHeroDrag(PointerEventData pointer) => drag.Move(pointer);

        internal void EndHeroDrag(PointerEventData pointer)
        {
            int slot = drag.Finish(pointer, dropTargets);
            if (tactics != null && slot >= 0 && draggedHero != 0)
            {
                if (tactics.GetPickPreferences(position)[slot] == 0)
                    tactics.AddPick(position, draggedHero);
                else
                    tactics.ReplacePick(position, slot, draggedHero);
                RefreshPicks();
                Changed?.Invoke();
            }
            draggedHero = 0;
        }

        internal void CancelHeroDrag()
        {
            draggedHero = 0;
            drag?.Stop();
        }

        private void RefreshPicks()
        {
            RefreshPriorityAction();
            var picks = tactics.GetPickPreferences(position);
            for (int i = 0; i < slots.Length; i++)
            {
                int id = picks[i];
                if (id != 0)
                    slots[i].portrait.sprite = LegacyRosterPortraits.ResolveHero(league.DevelopmentRules.GetChampion(id).Image);
                slots[i].empty.SetActive(id == 0);
                slots[i].remove.gameObject.SetActive(id != 0);
            }
            foreach (var card in cards)
                if (card.gameObject.activeSelf)
                    card.MarkPicked(picks.Contains(card.HeroId));
        }

        public void Close()
        {
            if (!gameObject.activeSelf)
                return;
            gameObject.SetActive(false);
            Closed?.Invoke();
        }

        // Escape from the priority editor can reactivate the pool in this same frame.
        private void OnEnable() => openedFrame = Time.frameCount;

        private void Update()
        {
            if (Time.frameCount != openedFrame && Input.GetKeyDown(KeyCode.Escape))
                Close();
        }

        private void OnDisable()
        {
            skillHint?.Hide();
            CancelHeroDrag();
        }
        internal string Localize(string key) => LocalizedCopy.Resolve(labels, key);

        internal string MasteryName(int level) => LegacyMobaEnglish.LevelNames(levelLabels)[level];

        // Quick training uses the same UIMemberHeroPool details (matchups, skills and hover hints).
        // Keep the training dialog's own picker, close action and selection rules.
        internal void PrepareTrainingDetails(RectTransform slot, RectTransform category)
        {
            gameObject.SetActive(true);
            enabled = false;
            var rect = (RectTransform)transform;
            rect.anchorMin = rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = rect.anchoredPosition = Vector2.zero;
            foreach (var graphic in GetComponents<Graphic>())
                graphic.enabled = false;
            var detailRect = (RectTransform)detailScroll.transform;
            detailRect.SetParent(rect, false);
            foreach (Transform child in rect)
                child.gameObject.SetActive(child == detailRect);
            detailRect.anchorMin = slot.anchorMin;
            detailRect.anchorMax = slot.anchorMax;
            detailRect.pivot = slot.pivot;
            detailRect.sizeDelta = slot.sizeDelta;
            detailRect.anchoredPosition = slot.anchoredPosition;
            slot.gameObject.SetActive(false);
            BindCategoryHeader(category);
        }

        internal void ShowTrainingDetail(LegacyOpeningLeague state, LegacyOpeningLeague.LeagueMember member, int target)
        {
            refreshCaptions ??= LegacyTitleGameSettings.BindCaptions(detailScroll.gameObject);
            refreshCaptions();
            league = state;
            inspectedDraft = member.Draft;
            viewingProspect = false;
            memberId = member.Id;
            development = member.Draft.Development;
            skillHint?.Hide();
            if (target > 0)
                SelectHero(target);
            else
            {
                roleFilters[-target].SetIsOnWithoutNotify(true);
                SelectCategory(roles[-target]);
            }
            detailScroll.StopMovement();
            detailScroll.content.anchoredPosition = Vector2.zero;
        }

        internal Sprite RolePortrait(string role) => Icon(characterIcons, role);

        private static Sprite Icon(SkillIcon[] entries, string key)
        {
            int index = Array.FindIndex(entries, entry => entry.key == key);
            return index >= 0 && entries[index].sprite != null ? entries[index].sprite :
                throw new InvalidOperationException($"Missing original MOBA skill icon '{key}'.");
        }
    }
}
