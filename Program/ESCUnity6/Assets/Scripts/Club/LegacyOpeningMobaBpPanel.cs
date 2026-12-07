using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using LocalizedCopy = ESportsClub.Club.LegacyOpeningMobaHeroDetail.LocalizedCopy;
using Mode = ESportsClub.Club.LegacyOpeningMobaTactics.BanPickMode;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningMobaBpPanel : MonoBehaviour
    {
        [Serializable]
        private struct ModeOption
        {
            public Mode mode;
            public Toggle toggle;
            public string hint;
        }

        [Serializable]
        internal struct Preference
        {
            [SerializeField] private GameObject empty, filled;
            [SerializeField] private Image portrait;
            [SerializeField] private Text label;

            internal void Show(int heroId, Func<int, (Sprite Portrait, string Label)> resolveHero)
            {
                if (heroId != 0)
                    (portrait.sprite, label.text) = resolveHero(heroId);
                empty.SetActive(heroId == 0);
                filled.SetActive(heroId != 0);
            }
        }

        [SerializeField] private ModeOption[] modes;
        [SerializeField] private Text hint;
        [SerializeField] private GameObject mask;
        [SerializeField] private Preference[] bans;
        [SerializeField] private Button[] banEdits;
        [SerializeField] private ScrollRect lineup;
        [SerializeField] private LegacyOpeningMobaBpRow rowTemplate;
        [SerializeField] private LegacyOpeningMobaBanSelector banSelectorPrefab;
        [SerializeField] private LegacyOpeningMobaPickSelector pickSelectorPrefab;
        [SerializeField] private float rowGap;
        [SerializeField] private string[] positionLabels;
        [SerializeField] private string benchLabel;
        [SerializeField] private LocalizedCopy[] heroLabels;

        private readonly List<LegacyOpeningMobaBpRow> rows = new();
        private LegacyOpeningLeague league;
        private CanvasGroup panelInput, ownerInput;
        private RectTransform selectorLayer;
        private LegacyOpeningMobaBanSelector banSelector;
        private LegacyOpeningMobaPickSelector pickSelector;

        private void Awake()
        {
            panelInput = gameObject.AddComponent<CanvasGroup>();
            foreach (var button in banEdits)
                button.onClick.AddListener(OpenBanSelector);
            foreach (var option in modes)
                option.toggle.onValueChanged.AddListener(selected =>
                {
                    if (selected)
                        ChangeMode(option.mode);
                });
        }

        public void Show(LegacyOpeningLeague state) => Show(state, null);

        internal void Show(LegacyOpeningLeague state, CanvasGroup pregameInput)
        {
            if (state == null)
                throw new ArgumentNullException(nameof(state));
            if (state.Stage != LegacyOpeningLeague.OpeningStage.Confirmed)
                throw new InvalidOperationException("Confirm the lineup before displaying opening BP settings.");

            league = state;
            gameObject.SetActive(true);
            ownerInput = pregameInput != null ? pregameInput : panelInput;
            ShowMode();
            RefreshPreferences();
            lineup.StopMovement();
            lineup.verticalNormalizedPosition = 1f;
        }

        private void ChangeMode(Mode mode)
        {
            league.SetMobaBanPickMode(mode);
            ShowMode();
        }

        private void ShowMode()
        {
            int index = Array.FindIndex(modes, option => option.mode == league.MobaBanPickMode);
            if (index < 0)
                throw new InvalidOperationException($"Missing BP controls for {league.MobaBanPickMode}.");
            var mode = modes[index];
            mode.toggle.SetIsOnWithoutNotify(true);
            hint.text = mode.hint;
            bool editable = league.CanEditMobaPreferences;
            mask.SetActive(!editable);
            foreach (var button in banEdits)
                button.interactable = editable;
            foreach (var row in rows)
                row.SetPickEditable(editable);
        }

        private void RefreshPreferences()
        {
            var team = league.PlayerTeam;
            for (int i = 0; i < bans.Length; i++)
                bans[i].Show(team.MobaTactics.BanPreferences[i], ResolveHero);

            int count = team.Members.Count;
            float height = ((RectTransform)rowTemplate.transform).rect.height;
            for (int i = 0; i < count; i++)
            {
                if (rows.Count == i)
                {
                    var row = Instantiate(rowTemplate, lineup.content, false);
                    var rect = (RectTransform)row.transform;
                    rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
                    rect.anchoredPosition = new Vector2(0f, -i * (height + rowGap));
                    int starterPosition = i;
                    row.BindPickEditor(() => OpenPickSelector(starterPosition));
                    rows.Add(row);
                }
                rows[i].Show(team.Members[i].Draft, league.RatingMagnification,
                    i < positionLabels.Length ? positionLabels[i] : benchLabel,
                    positionLabels, team.MobaTactics.GetPickPreferences(i), ResolveHero);
                rows[i].SetPickEditable(league.CanEditMobaPreferences);
                rows[i].gameObject.SetActive(true);
            }
            for (int i = count; i < rows.Count; i++)
                rows[i].gameObject.SetActive(false);
            lineup.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                count == 0 ? 0f : count * (height + rowGap) - rowGap);
        }

        private bool TryOpenSelectorLayer()
        {
            if (!league.CanEditMobaPreferences || (selectorLayer != null && selectorLayer.gameObject.activeSelf))
                return false;
            if (selectorLayer == null)
            {
                var layer = new GameObject("BP selector layer", typeof(RectTransform), typeof(Image));
                selectorLayer = (RectTransform)layer.transform;
                var canvas = GetComponentInParent<Canvas>().rootCanvas;
                selectorLayer.SetParent(canvas.transform, false);
                selectorLayer.anchorMin = Vector2.zero;
                selectorLayer.anchorMax = Vector2.one;
                selectorLayer.offsetMin = selectorLayer.offsetMax = Vector2.zero;
                var blocker = layer.GetComponent<Image>();
                blocker.color = Color.clear;
                blocker.canvasRenderer.cullTransparentMesh = false;
            }
            selectorLayer.SetAsLastSibling();
            selectorLayer.gameObject.SetActive(true);
            ownerInput.interactable = false;
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
            return true;
        }

        private void OpenBanSelector()
        {
            if (!TryOpenSelectorLayer())
                return;
            if (banSelector == null)
            {
                banSelector = Instantiate(banSelectorPrefab, selectorLayer, false);
                banSelector.Closed += OnSelectorClosed;
            }
            banSelector.Show(league);
        }

        private void OpenPickSelector(int position)
        {
            if (!TryOpenSelectorLayer())
                return;
            if (pickSelector == null)
            {
                pickSelector = Instantiate(pickSelectorPrefab, selectorLayer, false);
                pickSelector.Closed += OnSelectorClosed;
            }
            pickSelector.Show(league, position);
        }

        private void OnSelectorClosed()
        {
            selectorLayer.gameObject.SetActive(false);
            ownerInput.interactable = true;
            if (isActiveAndEnabled)
                RefreshPreferences();
        }

        private void OnDisable()
        {
            if (banSelector != null)
                banSelector.Cancel();
            if (pickSelector != null)
                pickSelector.Close();
        }

        private void OnDestroy()
        {
            if (selectorLayer != null)
                Destroy(selectorLayer.gameObject);
        }

        private (Sprite Portrait, string Label) ResolveHero(int heroId)
        {
            var champion = league.DevelopmentRules.GetChampion(heroId);
            return (LegacyRosterPortraits.ResolveHero(champion.Image), LocalizedCopy.Resolve(heroLabels, champion.NameKey));
        }
    }
}
