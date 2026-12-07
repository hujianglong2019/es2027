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
        private LegacyOpeningMobaTactics tactics;
        private LegacyStarterRoster.Specialization development;
        private LegacyOpeningMobaHeroDrag drag;
        private RectTransform[] dropTargets;
        private int position, draggedHero;
        private float relationsHeight;
        private bool relationsExpanded = true, skillsExpanded = true;

        internal event Action Closed;

        private void Awake()
        {
            close.onClick.AddListener(Close);
            for (int i = 0; i < slots.Length; i++)
            {
                int slot = i;
                slots[i].remove.onClick.AddListener(() =>
                {
                    tactics.RemovePick(position, slot);
                    RefreshPicks();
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
            if (starterPosition < 0 || starterPosition >= team.Members.Count)
                throw new ArgumentOutOfRangeException(nameof(starterPosition));

            gameObject.SetActive(true);
            league = state;
            tactics = team.MobaTactics;
            position = starterPosition;
            development = team.Members[position].Draft.Development;
            pool = league.DevelopmentRules.GetHeroPool(development);
            CreateRows((pool.Count + columns - 1) / columns);
            levelFilters[0].SetIsOnWithoutNotify(true);
            roleFilters[0].SetIsOnWithoutNotify(true);
            RefreshGrid();
            detailScroll.gameObject.SetActive(pool.Count != 0);
            if (pool.Count != 0)
                SelectHero(pool[0].Hero.Id);
            detailScroll.StopMovement();
            detailScroll.verticalNormalizedPosition = 1f;
            transform.SetAsLastSibling();
        }

        private void CreateRows(int count)
        {
            for (int i = rows.Count; i < count; i++)
            {
                var row = Instantiate(rowTemplate, grid.content, false);
                row.anchorMin = row.anchorMax = row.pivot = Vector2.up;
                row.anchoredPosition = new Vector2(0f, -i * (row.rect.height + rowGap));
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
        }

        private void RefreshGrid()
        {
            int levelIndex = Array.FindIndex(levelFilters, toggle => toggle.isOn);
            int level = levelIndex == 0 ? -1 : LevelColors.Length - levelIndex;
            string role = roles[Array.FindIndex(roleFilters, toggle => toggle.isOn)];
            var visible = pool.Where(entry => (level < 0 || entry.Level == level) &&
                (string.IsNullOrEmpty(role) || Array.IndexOf(entry.Hero.Roles, role) >= 0)).ToList();
            for (int i = 0; i < cards.Count; i++)
            {
                if (i < visible.Count)
                {
                    var (hero, stars) = visible[i];
                    cards[i].Show(hero.Id, LegacyRosterPortraits.ResolveHero(hero.Image), Localize(hero.NameKey),
                        levelLabels[stars], MasteryColor(stars));
                }
                else
                    cards[i].gameObject.SetActive(false);
            }
            int visibleRows = (visible.Count + columns - 1) / columns;
            for (int i = 0; i < rows.Count; i++)
                rows[i].gameObject.SetActive(i < visibleRows);
            grid.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                visibleRows == 0 ? 0f : visibleRows * (rowTemplate.rect.height + rowGap) - rowGap);
            grid.StopMovement();
            grid.verticalNormalizedPosition = 1f;
            RefreshPicks();
        }

        internal void SelectHero(int heroId)
        {
            var catalog = league.DevelopmentRules;
            var hero = catalog.GetChampion(heroId);
            detail.Show(catalog, hero, Localize);
            int count = 0;
            foreach (var skill in catalog.GetHeroSkills(development, hero))
            {
                if (count == skillCards.Count)
                {
                    var card = Instantiate(skillTemplate, skills.panel, false);
                    var rect = (RectTransform)card.transform;
                    var templateRect = (RectTransform)skillTemplate.transform;
                    rect.anchoredPosition = templateRect.anchoredPosition + Vector2.down * count * templateRect.rect.height;
                    skillCards.Add(card);
                }
                var target = skill.HeroId == 0 ? Icon(characterIcons, skill.Character) : LegacyRosterPortraits.ResolveHero(hero.Image);
                var type = Array.Exists(typeIcons, entry => entry.key == skill.Type) ? skill.Type : "Common";
                skillCards[count++].Show(Localize(catalog.GetSkillNameKey(skill.EffectId)), Icon(typeIcons, type), target, skill.Stars);
            }
            for (int i = count; i < skillCards.Count; i++)
                skillCards[i].gameObject.SetActive(false);
            skillsExpanded = true;
            LayoutDetails();
        }

        private void LayoutDetails()
        {
            relations.Show(relationsExpanded, relationsHeight);
            float skillHeight = ((RectTransform)skillTemplate.transform).rect.height * Math.Max(1, skillCards.Count);
            skills.Show(skillsExpanded, skills.closedHeight + skillHeight);
            skills.panel.anchoredPosition = new Vector2(skills.panel.anchoredPosition.x, -baseInfo.rect.height - relations.panel.rect.height);
            detailScroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                baseInfo.rect.height + relations.panel.rect.height + skills.panel.rect.height);
        }

        internal bool BeginHeroDrag(int heroId, Sprite portrait, PointerEventData pointer)
        {
            if (tactics.GetPickPreferences(position).Contains(heroId))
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
            if (slot >= 0 && draggedHero != 0)
            {
                if (tactics.GetPickPreferences(position)[slot] == 0)
                    tactics.AddPick(position, draggedHero);
                else
                    tactics.ReplacePick(position, slot, draggedHero);
                RefreshPicks();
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

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
                Close();
        }

        private void OnDisable() => CancelHeroDrag();
        private string Localize(string key) => LocalizedCopy.Resolve(labels, key);

        private static Sprite Icon(SkillIcon[] entries, string key)
        {
            int index = Array.FindIndex(entries, entry => entry.key == key);
            return index >= 0 && entries[index].sprite != null ? entries[index].sprite :
                throw new InvalidOperationException($"Missing original MOBA skill icon '{key}'.");
        }
    }
}
