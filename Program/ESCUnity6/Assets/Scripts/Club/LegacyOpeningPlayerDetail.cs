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
        [SerializeField] private Button edit;
        [SerializeField] private GameObject[] overviewSections, abilitySections;
        [SerializeField] private GameObject expiringSoon;
        [SerializeField] private ScrollRect scroll;
        [SerializeField] private float sectionGap;
        [SerializeField] private NationLabel[] nationLabels;
        [SerializeField] private string followersLabel, startingLabel, salaryFormat, valueLabel;
        private bool hasHeroes = true;
        private Button contractListingButton;
        private Text contractListingLabel, contractListingTip;
        private LegacyOpeningLeague.LeagueMember listingMember;
        private Action<LegacyOpeningLeague.LeagueMember> openListing;

        internal Button TutorialOverviewTab => overviewTab;
        internal Button TutorialAbilityTab => abilityTab;
        internal RectTransform TutorialProfile => scroll.viewport;
        internal RectTransform TutorialAbilitySummary => (RectTransform)ability.transform;

        private void Awake()
        {
            heading.richText = false;
            leagueName.richText = false;
            overviewTab.onClick.AddListener(() => ShowAbility(false));
            abilityTab.onClick.AddListener(() => ShowAbility(true));
            ShowAbility(false);
        }

        private void LateUpdate() => LayoutSections();

        internal void BindEdit(UnityEngine.Events.UnityAction open) => edit.onClick.AddListener(open);
        internal void SetEditVisible(bool visible) => edit.gameObject.SetActive(visible);
        internal void BindListing(Action<LegacyOpeningLeague.LeagueMember> handler) => openListing = handler;

        private void ShowAbility(bool show)
        {
            overviewTab.interactable = show;
            abilityTab.interactable = !show;
            foreach (var section in overviewSections)
                section.SetActive(!show);
            foreach (var section in abilitySections)
                section.SetActive(show && (hasHeroes || !ability.IsHeroSection(section)));
            LayoutSections();
        }

        private void LayoutSections() => LegacyRosterPanelLayout.Arrange(scroll.content, sectionGap);

        internal void SetVisible(bool visible) => scroll.gameObject.SetActive(visible);

        internal void Show(LegacyOpeningLeague.LeagueMember member, LegacyOpeningLeague league,
            Func<string, string> positionLabel, DateTime date, bool retired = false)
        {
            var person = member.Draft.PlayerIdentity;
            heading.text = person.Nickname;
            fullName.text = person.Name;
            age.text = (date.Year - person.BirthDate.Year).ToString(CultureInfo.InvariantCulture);
            birth.text = person.BirthDate.ToString("yyyy.M.d", CultureInfo.InvariantCulture);
            int nation = Array.FindIndex(nationLabels, entry => entry.code == person.Nation);
            if (nation < 0)
                throw new InvalidOperationException($"Missing original opening player nation '{person.Nation}'.");
            LegacyRosterPortraits.TryFindNationFlag(person.Nation, out var flag);
            nationFlag.sprite = flag;
            nationRegion.text = nationLabels[nation].label + "," + person.Region;
            fans.text = league.Endorsements.Fans(member, date).ToString("N0", CultureInfo.InvariantCulture) + " " + followersLabel;
            var state = new LegacyOpeningPlayerCardState(league, member, date, retired);
            retired = state.Retired;
            lineup.text = retired ? "已退役" : state.Owned ? (state.Starter ? startingLabel : "替补") :
                member.TeamId == 0 || member.TeamId == league.PlayerTeam.Id ? "自由选手" : "已转会";
            face.Show(person.Figure, person.CustomFigure);
            for (int i = 0; i < positions.Length; i++)
            {
                bool show = i < member.Draft.Positions.Count;
                positions[i].transform.parent.gameObject.SetActive(show);
                if (show)
                    positions[i].text = positionLabel(member.Draft.Positions[i]);
            }

            var contract = state.Contract;
            salaryAndExpiration.text = retired ? LegacyTitleGameSettings.FormatDate(date) + " 退役" :
                string.Format(CultureInfo.InvariantCulture, salaryFormat,
                    Dollars(contract.MonthlySalary), LegacyTitleGameSettings.FormatDate(contract.EndDate));
            long valuation = retired ? league.RetiredMarketValue(member) : league.PlayerValuation(member, date, contract.PlayerValue);
            playerValue.text = valueLabel + " " + Dollars(valuation);
            if (state.Confirmed && state.Owned)
            {
                if (state.PendingContract is { } pending)
                    salaryAndExpiration.text += FormattableString.Invariant($"\n新合同 {LegacyTitleGameSettings.FormatDate(pending.StartDate)} 生效 · {Dollars(pending.MonthlySalary)}/月");
                else
                    salaryAndExpiration.text += FormattableString.Invariant($"\n{LegacyTitleGameSettings.FormatDate(contract.RenewalWindowStart)} 起可协商续约");
            }
            expiringSoon.SetActive(state.Expiring);
            RefreshContractListing(member, league, date, state);
            status.Show(member.Draft, state.MoraleAdjustment);
            status.ShowEmotion(state);
            overview.Show(member.Draft, league.RatingMagnification, league.GrowthRules);
            hasHeroes = league.GameType == LegacyOpeningConfig.Game.MOBA;
            ability.Show(member, league);
            ShowAbility(!abilityTab.interactable);
        }

        private void RefreshContractListing(LegacyOpeningLeague.LeagueMember member, LegacyOpeningLeague league, DateTime day,
            LegacyOpeningPlayerCardState state)
        {
            var contract = salaryAndExpiration.transform.parent;
            bool canOpen = state.Confirmed && state.Owned && openListing != null;
            if ((state.Listed || canOpen) && contractListingTip == null)
            {
                contractListingTip = Instantiate(Resources.Load<GameObject>("UI/Club/player_contract_listing_tip"), contract, false)
                    .GetComponent<Text>();
                contractListingTip.font = salaryAndExpiration.font;
                contractListingTip.text = "挂牌中";
            }
            if (contractListingTip != null)
                contractListingTip.gameObject.SetActive(state.Listed);

            if (canOpen && contractListingButton == null)
            {
                contractListingButton = Instantiate(Resources.Load<GameObject>("UI/Club/player_contract_listing_button"), contract, false)
                    .GetComponent<Button>();
                contractListingLabel = contractListingButton.GetComponentInChildren<Text>(true);
                contractListingLabel.font = salaryAndExpiration.font;
                contractListingButton.onClick.AddListener(() => openListing?.Invoke(listingMember));
            }
            if (contractListingButton == null)
                return;
            contractListingButton.gameObject.SetActive(canOpen);
            if (!canOpen)
                return;

            listingMember = member;
            contractListingButton.interactable = league.OutgoingListingBlock(member, day).Length == 0;
            contractListingLabel.text = state.Listed ? "撤销挂牌" : "挂牌出售";
        }

        internal void SetPlayerClub(LegacyOpeningLeague.LeagueTeam club, Color[] badgePalette) =>
            badge.ShowNamedBadge(club.Name, club.BadgeFigure, badgePalette);

        internal void SetClubAndLeague(LegacyOpeningLeague.ClubIdentity club, string competition, Color[] badgePalette)
        {
            badge.ShowNamedBadge(club.Name, club.BadgeFigure, badgePalette);
            leagueName.text = competition;
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1;
        }

        private static string Dollars(long amount) => LegacyTitleGameSettings.FormatMoney(amount);
    }
}
