using System;
using System.Collections.Generic;
using System.Linq;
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

        private DateTime lineupDay;
        private RectTransform profile, profileViewport;
        private LegacyOpeningPlayerDetail detail;
        private Button moreHeroes, editPriority, returnButton;
        private LegacyOpeningMobaPickSelector heroPool;
        private bool returnToPool;
        private Action refreshProfileCaptions;
        private int profileRow;
        private LegacyOpeningLeague.LeagueMember inspectedMember;
        private System.Action refreshCaptions;
        internal event Action Changed;

        private void Awake()
        {
            panelInput = gameObject.AddComponent<CanvasGroup>();
            foreach (var button in banEdits)
                button.onClick.AddListener(() => OpenBanSelector(button));
            foreach (var option in modes)
                option.toggle.onValueChanged.AddListener(selected =>
                {
                    if (selected)
                        ChangeMode(option.mode);
                });
        }

        public void Show(LegacyOpeningLeague state) => Show(state, null, state?.OpeningDate ?? default);

        internal void Show(LegacyOpeningLeague state, CanvasGroup pregameInput, DateTime day)
        {
            if (state == null)
                throw new ArgumentNullException(nameof(state));
            if (state.Stage != LegacyOpeningLeague.OpeningStage.Confirmed)
                throw new InvalidOperationException("Confirm the lineup before displaying opening BP settings.");

            refreshCaptions ??= LegacyTitleGameSettings.BindCaptions(gameObject);
            refreshCaptions();
            league = state;
            lineupDay = day;
            gameObject.SetActive(true);
            ownerInput = pregameInput != null ? pregameInput : panelInput;
            ShowMode();
            RefreshPreferences();
            lineup.StopMovement();
            lineup.verticalNormalizedPosition = 1f;
        }

        private void ChangeMode(Mode mode)
        {
            if (league.MobaBanPickMode == mode)
                return;
            league.SetMobaBanPickMode(mode);
            ShowMode();
            Changed?.Invoke();
        }

        private void ShowMode()
        {
            int index = Array.FindIndex(modes, option => option.mode == league.MobaBanPickMode);
            if (index < 0)
                throw new InvalidOperationException($"Missing BP controls for {league.MobaBanPickMode}.");
            var mode = modes[index];
            mode.toggle.SetIsOnWithoutNotify(true);
            hint.text = !LegacyTitleGameSettings.English ? mode.hint : mode.mode switch
            {
                Mode.Hand => "Choose bans and picks manually during the match.",
                Mode.FullAuto => "Automatically ban and pick based on both teams' hero mastery.",
                Mode.CustomAuto => "Automatically ban and pick using the priorities below.",
                _ => mode.hint
            };
            bool editable = league.CanEditMobaPreferences;
            mask.SetActive(!editable);
            foreach (var button in banEdits)
                button.interactable = editable;
            foreach (var row in rows)
            {
                row.SetPickEditable(editable);
                row.GetComponent<Button>().interactable = editable;
            }
        }

        private void RefreshPreferences()
        {
            var team = league.PlayerTeam;
            for (int i = 0; i < bans.Length; i++)
                bans[i].Show(team.MobaTactics.BanPreferences[i], ResolveHero);

            var positions = LegacyMobaEnglish.LaneNames(positionLabels);
            int count = team.Members.Count + league.Reserves.Count;
            float height = ((RectTransform)rowTemplate.transform).rect.height;
            for (int i = 0; i < count; i++)
            {
                if (rows.Count == i)
                {
                    var row = Instantiate(rowTemplate, lineup.content, false);
                    var rect = (RectTransform)row.transform;
                    rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
                    rect.anchoredPosition = new Vector2(0f, -i * (height + rowGap));
                    int rowIndex = i;
                    // UITeamBPSettingMoba/Item (11489482) opens the member, independently of the hero slots.
                    var memberButton = row.GetComponent<Button>();
                    memberButton.transition = Selectable.Transition.ColorTint;
                    memberButton.onClick.AddListener(() => OpenProfile(rowIndex));
                    row.BindPickEditor(() => OpenPickSelector(PreferenceSlot(rowIndex), memberButton));
                    rows.Add(row);
                }
                bool starter = i < team.Members.Count;
                var member = starter ? team.Members[i] : league.Reserves[i - team.Members.Count];
                rows[i].Show(member.Draft, league.RatingMagnification,
                    starter ? positions[i] : LegacyTitleGameSettings.Localize(benchLabel, "Bench"),
                    positions, team.MobaTactics.GetPickPreferences(PreferenceSlot(i)), ResolveHero);
                rows[i].SetPickEditable(league.CanEditMobaPreferences);
                rows[i].GetComponent<Button>().interactable = league.CanEditMobaPreferences;
                rows[i].gameObject.SetActive(true);
            }
            for (int i = count; i < rows.Count; i++)
                rows[i].gameObject.SetActive(false);
            lineup.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                count == 0 ? 0f : count * (height + rowGap) - rowGap);
        }

        private bool TryOpenSelectorLayer(Button source)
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
            lineup.StopMovement();
            returnButton = source;
            selectorLayer.SetAsLastSibling();
            selectorLayer.gameObject.SetActive(true);
            ownerInput.interactable = false;
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
            return true;
        }

        private void OpenProfile(int index)
        {
            var member = index < league.PlayerTeam.Members.Count ? league.PlayerTeam.Members[index] :
                league.Reserves[index - league.PlayerTeam.Members.Count];
            if (!TryOpenSelectorLayer(rows[index].GetComponent<Button>()))
                return;
            profileRow = index;
            inspectedMember = member;
            if (profile == null)
            {
                profile = (RectTransform)Instantiate(Resources.Load<GameObject>("UI/Club/fps_lineup_profile_frame"),
                    selectorLayer, false).transform;
                profile.name = "MOBA BP Member Profile";
                LegacyOpeningMobaTacticsPanel.PlaceMemberProfile(profile, transform);
                refreshProfileCaptions = LegacyOpeningMobaTacticsPanel.BindMemberProfile(profile, CloseProfile,
                    InspectHeroes, EditProfilePriority, out detail, out profileViewport, out moreHeroes, out editPriority);
                profileViewport.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, profile.rect.height - 120f);
                profileViewport.anchoredPosition = new Vector2(0f, 1f);
            }
            profile.gameObject.SetActive(true);
            refreshProfileCaptions();
            profile.Find("Title/Text").GetComponent<Text>().text = member.Draft.PlayerIdentity.Nickname;
            editPriority.GetComponentInChildren<Text>(true).text =
                LegacyTitleGameSettings.Localize("编辑选用优先级", "Edit pick priority");
            detail.SetVisible(true);
            detail.SetClubAndLeague(league.PlayerClub, league.GetDomesticLeagueName(league.GetEnrolledLeagueId(lineupDay)),
                league.IdentityEditConfig.Colors);
            var lanes = LegacyMobaEnglish.LaneNames(positionLabels);
            GetComponentInParent<LegacyOpeningMobaOverview>()?.BindProfileContract(profile, detail, row =>
            {
                RefreshPreferences();
                CloseProfile();
                if (row >= 0) OpenProfile(row);
            });
            detail.Show(member, league, position => lanes[LegacyOpeningMobaTactics.PositionIndex(position)], lineupDay);
            var scroll = detail.GetComponentInParent<ScrollRect>();
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1f;
        }

        private void InspectHeroes()
        {
            if (heroPool == null)
            {
                heroPool = Instantiate(pickSelectorPrefab, selectorLayer, false);
                heroPool.name = "MOBA BP Hero Pool";
                heroPool.EditHero += EditInspectedHero;
                heroPool.Closed += () =>
                {
                    if (isActiveAndEnabled && selectorLayer.gameObject.activeSelf)
                    {
                        profile.gameObject.SetActive(true);
                        if (EventSystem.current != null)
                            EventSystem.current.SetSelectedGameObject(moreHeroes.gameObject);
                    }
                };
            }
            heroPool.InspectPool(league, inspectedMember);
            profile.gameObject.SetActive(false);
        }

        private void EditProfilePriority()
        {
            var source = returnButton;
            CloseProfile();
            OpenPickSelector(PreferenceSlot(profileRow), source);
        }

        private void EditInspectedHero(int hero)
        {
            if (!league.CanEditMobaPreferences || !heroPool.isActiveAndEnabled ||
                league.AllPlayerMembers.ElementAtOrDefault(profileRow) != inspectedMember)
                return;
            // Preserve the pool's role filter, scroll position and profile underneath it.
            returnToPool = true;
            heroPool.gameObject.SetActive(false);
            ShowPickSelector(PreferenceSlot(profileRow));
            pickSelector.SelectHero(hero);
            pickSelector.FocusPriorityAction();
        }

        private void CloseProfile()
        {
            profile.gameObject.SetActive(false);
            ReleaseLayer();
        }

        private void OpenBanSelector(Button source)
        {
            if (!TryOpenSelectorLayer(source))
                return;
            if (banSelector == null)
            {
                banSelector = Instantiate(banSelectorPrefab, selectorLayer, false);
                banSelector.Closed += OnSelectorClosed;
                banSelector.Changed += () => Changed?.Invoke();
            }
            banSelector.Show(league);
        }

        private int PreferenceSlot(int row) => row < league.PlayerTeam.Members.Count ? row :
            LegacyOpeningMobaTactics.StarterCount + row - league.PlayerTeam.Members.Count;

        private void OpenPickSelector(int position, Button source)
        {
            if (!TryOpenSelectorLayer(source))
                return;
            ShowPickSelector(position);
        }

        private void ShowPickSelector(int position)
        {
            if (pickSelector == null)
            {
                pickSelector = Instantiate(pickSelectorPrefab, selectorLayer, false);
                pickSelector.Closed += OnSelectorClosed;
                pickSelector.Changed += () => Changed?.Invoke();
            }
            pickSelector.Show(league, position);
        }

        private void OnSelectorClosed()
        {
            if (isActiveAndEnabled)
                RefreshPreferences();
            if (returnToPool && isActiveAndEnabled)
            {
                returnToPool = false;
                heroPool.gameObject.SetActive(true);
                heroPool.FocusPriorityAction();
                return;
            }
            ReleaseLayer();
        }

        private void ReleaseLayer()
        {
            selectorLayer.gameObject.SetActive(false);
            ownerInput.interactable = true;
            if (isActiveAndEnabled && returnButton != null && returnButton.IsInteractable() && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(returnButton.gameObject);
            returnButton = null;
            inspectedMember = null;
        }

        private void OnDisable()
        {
            returnToPool = false;
            if (heroPool != null)
                heroPool.Close();
            if (profile != null)
                profile.gameObject.SetActive(false);
            if (banSelector != null)
                banSelector.Cancel();
            if (pickSelector != null)
                pickSelector.Close();
            if (selectorLayer != null && selectorLayer.gameObject.activeSelf)
                ReleaseLayer();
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
