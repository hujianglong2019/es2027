using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningPlayerDetail : MonoBehaviour
    {
        [Serializable]
        private struct NationLabel
        {
            public string code, label;
        }

        [SerializeField] private TMP_Text heading, leagueName;
        [SerializeField] private Text fullName, age, birth, nationRegion, fans, lineup, salaryAndExpiration, playerValue;
        [SerializeField] private Text[] positions;
        [SerializeField] private Image nationFlag;
        [SerializeField] private LegacyRosterFaceView face;
        [SerializeField] private LegacyClubBadgeView badge;
        [SerializeField] private LegacyOpeningPlayerStatus status;
        [SerializeField] private LegacyOpeningPlayerOverview overview;
        [SerializeField] private LegacyOpeningPlayerAbility ability;
        [SerializeField] private Button overviewTab, abilityTab;
        [SerializeField] private GameObject[] overviewSections, abilitySections;
        [SerializeField] private GameObject expiringSoon;
        [SerializeField] private ScrollRect scroll;
        [SerializeField] private float sectionGap;
        [SerializeField] private NationLabel[] nationLabels;
        [SerializeField] private string followersLabel, startingLabel, salaryFormat, valueLabel;

        private void Awake()
        {
            heading.richText = false;
            leagueName.richText = false;
            overviewTab.onClick.AddListener(() => ShowAbility(false));
            abilityTab.onClick.AddListener(() => ShowAbility(true));
            ShowAbility(false);
        }

        private void LateUpdate() => LayoutSections();

        private void ShowAbility(bool show)
        {
            overviewTab.interactable = show;
            abilityTab.interactable = !show;
            foreach (var section in overviewSections)
                section.SetActive(!show);
            foreach (var section in abilitySections)
                section.SetActive(show);
            LayoutSections();
        }

        private void LayoutSections()
        {
            var content = scroll.content;
            float height = 0;
            foreach (RectTransform section in content)
            {
                if (!section.gameObject.activeSelf)
                    continue;
                if (height > 0)
                    height += sectionGap;
                section.anchoredPosition = new Vector2(0, -height);
                height += section.sizeDelta.y;
            }
            if (content.sizeDelta.y != height)
                content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        }

        internal void Show(LegacyOpeningLeague.LeagueMember member, LegacyOpeningLeague league, Func<string, string> positionLabel)
        {
            var date = league.OpeningDate;
            var person = member.Draft.PlayerIdentity;
            heading.text = person.Nickname;
            fullName.text = person.LastName + " " + person.FirstName;
            age.text = (date.Year - person.BirthDate.Year).ToString(CultureInfo.InvariantCulture);
            birth.text = person.BirthDate.ToString("yyyy.M.d", CultureInfo.InvariantCulture);
            int nation = Array.FindIndex(nationLabels, entry => entry.code == person.Nation);
            if (nation < 0 || !LegacyRosterPortraits.TryFindNationFlag(person.Nation, out var flag))
                throw new InvalidOperationException($"Missing original opening player nation '{person.Nation}'.");
            nationFlag.sprite = flag;
            nationRegion.text = nationLabels[nation].label + "," + person.Region;
            fans.text = member.Draft.Fans.ToString("N0", CultureInfo.InvariantCulture) + " " + followersLabel;
            lineup.text = startingLabel;
            face.Show(person.Figure);
            for (int i = 0; i < positions.Length; i++)
            {
                bool show = i < member.Draft.Positions.Count;
                positions[i].transform.parent.gameObject.SetActive(show);
                if (show)
                    positions[i].text = positionLabel(member.Draft.Positions[i]);
            }

            var contract = member.Contract;
            salaryAndExpiration.text = string.Format(CultureInfo.InvariantCulture, salaryFormat,
                Dollars(contract.MonthlySalary), contract.EndDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture));
            playerValue.text = valueLabel + " " + Dollars(contract.PlayerValue);
            expiringSoon.SetActive((contract.EndDate - date).Days <= 90);
            status.Show(member.Draft);
            overview.Show(member.Draft, league.RatingMagnification, league.GrowthRules);
            ability.Show(member, league.RatingMagnification);
            LayoutSections();
        }

        internal void SetClubAndLeague(LegacyOpeningLeague.ClubIdentity club, string competition, Color[] badgePalette)
        {
            badge.ShowNamedBadge(club.Name, club.BadgeFigure, badgePalette);
            leagueName.text = competition;
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1;
        }

        private static string Dollars(long amount) => "$" + amount.ToString("N0", CultureInfo.InvariantCulture);
    }
}
