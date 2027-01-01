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
    public sealed class LegacyOpeningMobaBanSelector : MonoBehaviour
    {
        [Serializable]
        private struct DraftSlot
        {
            public RectTransform area;
            public Button remove;
            public Image portrait;
        }

        [Serializable]
        private struct RoleFilter
        {
            public Toggle toggle;
            public string role;
        }

        [SerializeField] private Button confirm;
        [SerializeField] private RoleFilter[] filters;
        [SerializeField] private DraftSlot[] slots;
        [SerializeField] private ScrollRect grid;
        [SerializeField] private RectTransform rowTemplate;
        [SerializeField] private float rowGap;
        [SerializeField] private LegacyOpeningMobaHeroDetail detail;
        [SerializeField] private LocalizedCopy[] labels;

        private readonly List<RectTransform> rows = new();
        private readonly List<LegacyOpeningMobaBanCard> cards = new();
        private LegacyOpeningLeague league;
        private int[] draft;
        private int focusedHero, draggedHero;
        private LegacyOpeningMobaHeroDrag drag;
        private RectTransform[] dropTargets;

        internal event Action Closed;
        internal event Action Changed;

        private System.Action refreshCaptions;

        private void Awake()
        {
            confirm.onClick.AddListener(Confirm);
            for (int i = 0; i < slots.Length; i++)
            {
                int slot = i;
                slots[i].remove.onClick.AddListener(() => RemoveFromDraft(slot));
            }
            foreach (var filter in filters)
                filter.toggle.onValueChanged.AddListener(selected =>
                {
                    if (selected && league != null)
                        RebuildGrid();
                });
            drag = new LegacyOpeningMobaHeroDrag((RectTransform)transform);
            dropTargets = slots.Select(slot => slot.area).ToArray();
        }

        public void Show(LegacyOpeningLeague state)
        {
            if (state == null)
                throw new ArgumentNullException(nameof(state));
            if (state.Stage != LegacyOpeningLeague.OpeningStage.Confirmed || !state.CanEditMobaPreferences)
                throw new InvalidOperationException("Ban preferences can only be edited in Custom Auto after confirming the lineup.");

            refreshCaptions ??= LegacyTitleGameSettings.BindCaptions(gameObject);
            refreshCaptions();
            league = state;
            draft = new int[slots.Length];
            league.PlayerTeam.MobaTactics.CreateBanDraft().CopyTo(draft);
            int columns = rowTemplate.GetComponentsInChildren<LegacyOpeningMobaBanCard>(true).Length;
            if (columns == 0)
                throw new InvalidOperationException("The original Ban grid must provide a champion row template.");
            CreateRows((league.DevelopmentRules.Champions.Count + columns - 1) / columns);
            focusedHero = 0;
            gameObject.SetActive(true);
            var tip = transform.Find("TipText").GetComponent<Text>();
            tip.resizeTextForBestFit = true;
            tip.resizeTextMinSize = 14;
            tip.resizeTextMaxSize = tip.fontSize;
            tip.text = LegacyTitleGameSettings.Localize("拖动头像设置禁用优先级，点击已选头像移除。确定后生效，按 Esc 取消。",
                "Drag portraits to set ban priorities. Click a selected portrait to remove it. Confirm to apply or press Esc to cancel.");
            RebuildGrid();
            RefreshDraft();
            transform.SetAsLastSibling();
        }

        private void CreateRows(int count)
        {
            float height = rowTemplate.rect.height;
            for (int i = rows.Count; i < count; i++)
            {
                var row = Instantiate(rowTemplate, grid.content, false);
                row.anchorMin = row.anchorMax = row.pivot = Vector2.up;
                row.anchoredPosition = new Vector2(0f, -i * (height + rowGap));
                foreach (var card in row.GetComponentsInChildren<LegacyOpeningMobaBanCard>(true))
                {
                    card.Bind(this, grid);
                    cards.Add(card);
                }
                rows.Add(row);
            }
        }

        private void RebuildGrid()
        {
            string role = filters.First(filter => filter.toggle.isOn).role;
            var heroes = league.DevelopmentRules.Champions.Where(hero => string.IsNullOrEmpty(role) ||
                Array.IndexOf(hero.Roles, role) >= 0).ToList();
            for (int i = 0; i < cards.Count; i++)
            {
                if (i < heroes.Count)
                {
                    var hero = heroes[i];
                    cards[i].Show(hero.Id, LegacyRosterPortraits.ResolveHero(hero.Image), Localize(hero.NameKey));
                }
                else
                    cards[i].gameObject.SetActive(false);
            }
            int columns = cards.Count / rows.Count;
            int visibleRows = (heroes.Count + columns - 1) / columns;
            for (int i = 0; i < rows.Count; i++)
                rows[i].gameObject.SetActive(i < visibleRows);
            grid.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                visibleRows == 0 ? 0f : visibleRows * (rowTemplate.rect.height + rowGap) - rowGap);
            grid.StopMovement();
            grid.verticalNormalizedPosition = 1f;
            detail.gameObject.SetActive(heroes.Count != 0);
            if (heroes.Count != 0 && !heroes.Any(hero => hero.Id == focusedHero))
                SelectHero(heroes[0].Id);
            else
                RefreshMarks();
        }

        internal void SelectHero(int heroId)
        {
            focusedHero = heroId;
            var catalog = league.DevelopmentRules;
            detail.EnableHints(transform);
            detail.Show(catalog, catalog.GetChampion(heroId), Localize);
            RefreshMarks();
        }

        internal bool BeginHeroDrag(int heroId, Sprite portrait, PointerEventData eventData)
        {
            if (Array.IndexOf(draft, heroId) >= 0)
                return false;
            SelectHero(heroId);
            draggedHero = heroId;
            drag.Start(portrait, eventData);
            return true;
        }

        internal void MoveHeroDrag(PointerEventData eventData) => drag.Move(eventData);

        internal void EndHeroDrag(PointerEventData eventData)
        {
            int nearest = drag.Finish(eventData, dropTargets);
            if (nearest >= 0 && draggedHero != 0)
            {
                draft[nearest] = draggedHero;
                RefreshDraft();
            }
            draggedHero = 0;
        }

        internal void CancelHeroDrag()
        {
            draggedHero = 0;
            drag?.Stop();
        }

        private void RemoveFromDraft(int slot)
        {
            draft[slot] = 0;
            RefreshDraft();
        }

        private void RefreshDraft()
        {
            for (int i = 0; i < draft.Length; i++)
            {
                int id = draft[i];
                if (id != 0)
                    slots[i].portrait.sprite = LegacyRosterPortraits.ResolveHero(league.DevelopmentRules.GetChampion(id).Image);
                slots[i].remove.gameObject.SetActive(id != 0);
            }
            RefreshMarks();
        }

        private void RefreshMarks()
        {
            foreach (var card in cards)
                if (card.gameObject.activeSelf)
                    card.SetMarks(card.HeroId == focusedHero, Array.IndexOf(draft, card.HeroId) >= 0);
        }

        private void Confirm()
        {
            bool changed = !league.PlayerTeam.MobaTactics.BanPreferences.SequenceEqual(draft);
            league.PlayerTeam.MobaTactics.ApplyBanDraft(draft);
            Cancel();
            if (changed)
                Changed?.Invoke();
        }

        public void Cancel()
        {
            if (!gameObject.activeSelf)
                return;
            gameObject.SetActive(false);
            Closed?.Invoke();
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
                Cancel();
        }

        private void OnDisable() => CancelHeroDrag();
        private string Localize(string key) => LocalizedCopy.Resolve(labels, key);
    }
}
