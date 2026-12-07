using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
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
        private struct HeroLabel
        {
            public string key, label;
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
        [SerializeField] private ScrollRect lineup;
        [SerializeField] private LegacyOpeningMobaBpRow rowTemplate;
        [SerializeField] private float rowGap;
        [SerializeField] private string[] positionLabels;
        [SerializeField] private string benchLabel;
        [SerializeField] private HeroLabel[] heroLabels;

        private readonly List<LegacyOpeningMobaBpRow> rows = new();
        private LegacyOpeningLeague league;

        private void Awake()
        {
            foreach (var option in modes)
                option.toggle.onValueChanged.AddListener(selected =>
                {
                    if (selected)
                        ChangeMode(option.mode);
                });
        }

        public void Show(LegacyOpeningLeague state)
        {
            if (state == null)
                throw new ArgumentNullException(nameof(state));
            if (state.Stage != LegacyOpeningLeague.OpeningStage.Confirmed)
                throw new InvalidOperationException("Confirm the lineup before displaying opening BP settings.");

            league = state;
            gameObject.SetActive(true);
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
            mask.SetActive(!league.CanEditMobaPreferences);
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
                    rows.Add(row);
                }
                rows[i].Show(team.Members[i].Draft, league.RatingMagnification,
                    i < positionLabels.Length ? positionLabels[i] : benchLabel,
                    positionLabels, team.MobaTactics.GetPickPreferences(i), ResolveHero);
                rows[i].gameObject.SetActive(true);
            }
            for (int i = count; i < rows.Count; i++)
                rows[i].gameObject.SetActive(false);
            lineup.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                count == 0 ? 0f : count * (height + rowGap) - rowGap);
        }

        private (Sprite Portrait, string Label) ResolveHero(int heroId)
        {
            var champion = league.DevelopmentRules.GetChampion(heroId);
            int index = Array.FindIndex(heroLabels, hero => hero.key == champion.NameKey);
            if (index < 0)
                throw new InvalidOperationException($"Missing original display label for champion {heroId}.");
            return (LegacyRosterPortraits.ResolveHero(champion.Image), heroLabels[index].label);
        }
    }
}
