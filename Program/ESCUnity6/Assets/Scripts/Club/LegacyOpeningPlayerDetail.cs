using System;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using PotentialStage = ESportsClub.Club.LegacyOpeningTraining.PotentialStage;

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
        private RectTransform potentialTask;
        private Text taskTitle, taskDescription;
        private Button finishPotential;
        private RectTransform teamClaims;
        private readonly System.Collections.Generic.List<RectTransform> claimRows = new();
        private bool showTeamClaims;
        private Button contractListingButton, contractRenewalButton, contractTerminationButton;
        private Text contractListingLabel, contractRenewalLabel, contractListingTip, terminationLabel;
        private GameObject contractCover;
        private LegacyOpeningLeague.LeagueMember contractMember;
        private Action<LegacyOpeningLeague.LeagueMember> openListing, openRenewal, openTermination;
        private Action<int> openEmotion;
        private int displayedMemberId;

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
        internal void BindRenewal(Action<LegacyOpeningLeague.LeagueMember> handler) => openRenewal = handler;
        internal void BindTermination(Action<LegacyOpeningLeague.LeagueMember> handler) => openTermination = handler;
        internal void BindEmotion(Action<int> handler) => openEmotion = handler;
        internal void ShowOverview() => ShowAbility(false);

        private void ShowAbility(bool show)
        {
            overviewTab.interactable = show;
            abilityTab.interactable = !show;
            foreach (var section in overviewSections)
                section.SetActive(!show);
            foreach (var section in abilitySections)
                section.SetActive(show && (hasHeroes || !ability.IsHeroSection(section)));
            if (teamClaims != null)
                teamClaims.gameObject.SetActive(!show && showTeamClaims);
            LayoutSections();
        }

        private void LayoutSections() => LegacyRosterPanelLayout.Arrange(scroll.content, sectionGap);

        private void LocalizeSections()
        {
            // Shared by the draft, roster, medical center and the match-day sidebar.
            void Caption(string path, string original, string english)
            {
                if (scroll.content.Find(path)?.GetComponent<Text>() is not { } label)
                    return;
                label.text = Localize(original, english);
                FitIdentity(label);
            }
            Caption("evaluation/Title", "潜力", "Potential");
            Caption("evaluation/content/current", "当前评分", "Current rating");
            Caption("evaluation/content/upgrade/futureText/futureText (1)", "未来潜力", "Potential rating");
            Caption("evaluation/content/upgrade/futureText/NoEvaluation", "无潜力", "No further growth");
            Caption("status/Title", "状态", "Condition");
            Caption("characteristic/Title", "特性", "Traits");
            Caption("abilitiesandstates/Title", "能力", "Abilities");
            Caption("abilitiesandstates/content/rating", "评分", "Rating");
            Caption("experience/Text", "经验", "Experience");
            Caption("heroPool/Title", "英雄池", "Hero pool");
            Caption("heroPool/Text", "深度", "Depth");
            Caption("heroPool/DetailBtn/Text", "更多", "More");
            Caption("person/editBtn/Text", "编辑", "Edit");
        }

        internal static void FitIdentity(Text label, bool region = false)
        {
            // The original country label uses unrestricted overflow into the game emblem.
            // Two lines fit between the name and the date even on the narrow 720p sidebar.
            label.supportRichText = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.resizeTextMinSize = 11;
            label.resizeTextMaxSize = Math.Max(12, label.fontSize);
            label.resizeTextForBestFit = true;
            label.lineSpacing = .92f;
            if (region)
                label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 125);
        }

        internal void SetVisible(bool visible) => scroll.gameObject.SetActive(visible);

        internal void Show(LegacyOpeningLeague.LeagueMember member, LegacyOpeningLeague league,
            Func<string, string> positionLabel, DateTime date, bool retired = false)
        {
            LocalizeSections();
            displayedMemberId = member.Id;
            var person = member.Draft.PlayerIdentity;
            heading.text = person.Nickname;
            FitIdentity(fullName);
            FitIdentity(nationRegion, true);
            fullName.text = person.Name;
            age.text = (date.Year - person.BirthDate.Year).ToString(CultureInfo.InvariantCulture);
            birth.text = FormatDate(person.BirthDate);
            birth.resizeTextForBestFit = true;
            birth.resizeTextMinSize = 12;
            birth.resizeTextMaxSize = birth.fontSize;
            int nation = Array.FindIndex(nationLabels, entry => entry.code == person.Nation);
            if (nation < 0)
                throw new InvalidOperationException($"Missing original opening player nation '{person.Nation}'.");
            LegacyRosterPortraits.ShowNationFlag(nationFlag, person.Nation);
            nationRegion.text = LegacyRegionLabels.Origin(league.IdentityEditConfig.NationLabel(person.Nation,
                nationLabels[nation].label), person.Nation, person.Region);
            int fanCount = league.Endorsements.Fans(member, date);
            fans.text = fanCount.ToString("N0", CultureInfo.InvariantCulture) + " " + Localize(followersLabel, fanCount == 1 ? "fan" : "fans");
            var state = new LegacyOpeningPlayerCardState(league, member, date, retired);
            retired = state.Retired;
            lineup.text = retired ? Localize("已退役", "Retired") : state.Owned ?
                (state.Starter ? Localize(startingLabel, "Starter") : Localize("替补", "Reserve")) :
                member.TeamId == 0 || member.TeamId == league.PlayerTeam.Id ? Localize("自由选手", "Free agent") : Localize("已转会", "Transferred");
            face.Show(person.Figure, person.CustomFigure);
            for (int i = 0; i < positions.Length; i++)
            {
                bool show = i < member.Draft.Positions.Count;
                positions[i].transform.parent.gameObject.SetActive(show);
                if (show)
                    positions[i].text = positionLabel(member.Draft.Positions[i]);
            }

            var contract = state.Contract;
            salaryAndExpiration.text = retired ? FormatDate(date) + Localize(" 退役", " Retired") :
                state.Confirmed && !state.Owned && member.TeamId == 0 ? Localize("无生效合同", "No active contract") :
                string.Format(CultureInfo.InvariantCulture, Localize(salaryFormat, "{0} per month\nExpires {1}"),
                    Dollars(contract.MonthlySalary), LegacyTitleGameSettings.FormatDate(contract.EndDate));
            long valuation = retired ? league.RetiredMarketValue(member) : league.PlayerValuation(member, date, contract.PlayerValue);
            playerValue.text = Localize(valueLabel, "Value") + " " + Dollars(valuation);
            if (state.Confirmed && state.Owned)
            {
                if (state.PendingContract is { } pending)
                {
                    string from = FormatDate(pending.PayrollStartAfter(contract));
                    salaryAndExpiration.text += Localize($"\n{from} 起月薪 {Dollars(pending.MonthlySalary)}",
                        $"\n{Dollars(pending.MonthlySalary)}/month from {from}");
                }
                else
                    salaryAndExpiration.text += Localize($"\n{FormatDate(contract.RenewalWindowStart)} 起可协商续约",
                        $"\nRenewals open {FormatDate(contract.RenewalWindowStart)}");
            }
            expiringSoon.SetActive(state.Expiring);
            RefreshContractActions(member, league, date, state);
            status.Show(member.Draft, state.MoraleAdjustment);
            ShowEmotion(member.Id, state);
            overview.Show(member.Draft, league.RatingMagnification, league.GrowthRules);
            bool owned = !retired && state.Confirmed && state.Owned;
            if (owned)
                overview.ShowPotential(league.Training, member);
            ShowPotentialTask(owned ? member : null, league, positionLabel, date);
            ShowTeamClaims(state.Confirmed && !state.Retired ? member : null, league, date);
            hasHeroes = league.GameType == LegacyOpeningConfig.Game.MOBA;
            ability.Show(member, league);
            ShowAbility(!abilityTab.interactable);
        }

        // UITeamMember/Scroll View/Viewport/Content/upgrade precedes the name and both tabs.
        private void ShowPotentialTask(LegacyOpeningLeague.LeagueMember member, LegacyOpeningLeague league,
            Func<string, string> positionLabel, DateTime day)
        {
            var task = member == null ? default : league.Training.PotentialFor(member.Id);
            if (task.stage is not (PotentialStage.Active or PotentialStage.Success))
            {
                if (potentialTask != null)
                {
                    finishPotential.onClick.RemoveAllListeners();
                    potentialTask.gameObject.SetActive(false);
                }
                return;
            }

            if (potentialTask == null)
            {
                var prefab = Resources.Load<GameObject>("UI/Club/player_potential_task");
                potentialTask = (RectTransform)Instantiate(prefab, scroll.content, false).transform;
                potentialTask.name = "Player Potential Task";
                potentialTask.SetAsFirstSibling();
                taskTitle = potentialTask.Find("Image/Title").GetComponent<Text>();
                taskDescription = potentialTask.Find("content/content").GetComponent<Text>();
                taskDescription.resizeTextForBestFit = true;
                taskDescription.resizeTextMinSize = 14;
                taskDescription.resizeTextMaxSize = 18;
                finishPotential = potentialTask.Find("content/btnFinish").GetComponent<Button>();
                finishPotential.name = "Finish Potential Task";
            }
            potentialTask.gameObject.SetActive(true);
            taskTitle.text = Localize("潜力突破任务", "Potential breakthrough");
            string goal = league.Training.DescribePotential(member, task);
            bool complete = task.stage == PotentialStage.Success;
            taskDescription.text = complete ? goal : goal + "\n" + league.Training.ProgressText(task);
            finishPotential.onClick.RemoveAllListeners();
            var home = GetComponentInParent<LegacyOpeningHomeView>();
            finishPotential.gameObject.SetActive(complete && home != null);
            if (!complete || home == null)
                return;

            finishPotential.GetComponentInChildren<Text>(true).text = Localize("完成任务", "Complete task");
            finishPotential.onClick.AddListener(() =>
            {
                if (displayedMemberId != member.Id || !finishPotential.gameObject.activeInHierarchy)
                    return;
                home.OpenPotentialResult(member.Id, () =>
                {
                    // The reward can replace the immutable roster entry. Bind the current record, never the old draft.
                    if (this != null && isActiveAndEnabled && displayedMemberId == member.Id &&
                        league.AllPlayerMembers.FirstOrDefault(player => player.Id == member.Id) is { } updated)
                        Show(updated, league, positionLabel, day);
                });
            });
        }

        private void ShowTeamClaims(LegacyOpeningLeague.LeagueMember member, LegacyOpeningLeague league, DateTime day)
        {
            // UITeamMember shows the player's requirements against the manager's club, including transfer candidates.
            showTeamClaims = member != null && member.TeamClaims.Count > 0;
            if (!showTeamClaims)
                return;
            if (teamClaims == null)
            {
                var prefab = Resources.Load<GameObject>("UI/Club/player_team_claims");
                teamClaims = (RectTransform)Instantiate(prefab, scroll.content, false).transform;
                teamClaims.name = "Player Team Claims";
                teamClaims.SetSiblingIndex(scroll.content.Find("characteristic").GetSiblingIndex() + 1);
                teamClaims.Find("Title/Button").name = "Toggle Player Team Claims";
                claimRows.Add((RectTransform)teamClaims.Find("content/Item"));
            }

            teamClaims.Find("Title").GetComponent<Text>().text = Localize("战队要求", "Team requirements");
            var content = (RectTransform)teamClaims.Find("content");
            float height = ((RectTransform)content.Find("empty")).sizeDelta.y;
            while (claimRows.Count < member.TeamClaims.Count)
                claimRows.Add(Instantiate(claimRows[0], content, false));
            for (int i = 0; i < claimRows.Count; i++)
            {
                var row = claimRows[i];
                row.gameObject.SetActive(i < member.TeamClaims.Count);
                if (!row.gameObject.activeSelf)
                    continue;
                int id = member.TeamClaims[i];
                var label = row.Find("content").GetComponent<Text>();
                label.text = league.ContractMarket.RenewalRequirement(member, id);
                var rect = label.rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
                rect.anchoredPosition = new Vector2(60f, -10f);
                rect.sizeDelta = new Vector2(360f, 30f);
                float lines = Mathf.Max(31f, Mathf.Ceil(label.preferredHeight));
                LegacyRosterFoldout.SetHeight(rect, lines);
                LegacyOpeningPublicityView.ApplySprite(rect.Find("icon").GetComponent<Image>(),
                    league.ContractMarket.ClaimAchieved(member, id, day) ? "face_1" : "face_3");
                row.anchoredPosition = new Vector2(0, -height);
                LegacyRosterFoldout.SetHeight(row, lines + 20f);
                height += row.sizeDelta.y;
            }
            LegacyRosterFoldout.SetHeight(content, height);
            teamClaims.GetComponentInChildren<LegacyRosterFoldout>(true).ResizeExpanded(37f + height, reset: true);
        }

        internal void RefreshEmotion(LegacyOpeningLeague league, DateTime date)
        {
            var member = league.AllPlayerMembers.FirstOrDefault(player => player.Id == displayedMemberId);
            if (member == null)
                return;
            var state = new LegacyOpeningPlayerCardState(league, member, date);
            status.ShowMorale(member.Draft, state.MoraleAdjustment);
            ShowEmotion(member.Id, state);
        }

        private void ShowEmotion(int memberId, LegacyOpeningPlayerCardState state) =>
            status.ShowEmotion(state, state.Confirmed && state.Owned && openEmotion != null
                ? () => openEmotion(memberId)
                : null);

        private void RefreshContractActions(LegacyOpeningLeague.LeagueMember member, LegacyOpeningLeague league, DateTime day,
            LegacyOpeningPlayerCardState state)
        {
            // team_init retains the original contractSelf controls, including the expiry glow.
            if (contractRenewalButton == null)
            {
                var contract = salaryAndExpiration.transform.parent;
                contractCover = contract.parent.Find("Cover").gameObject;
                expiringSoon.GetComponent<Image>().raycastTarget = false;
                contractListingTip = contract.Find("listingTip").GetComponent<Text>();
                contractListingTip.font = salaryAndExpiration.font;
                contractListingButton = contract.Find("btnSell").GetComponent<Button>();
                contractRenewalButton = contract.Find("btnRenewal").GetComponent<Button>();
                contractListingLabel = FitLabel(contractListingButton);
                contractRenewalLabel = FitLabel(contractRenewalButton);
                contractTerminationButton = contract.Find("btnTerminate").GetComponent<Button>();
                terminationLabel = FitLabel(contractTerminationButton);
                contractTerminationButton.onClick.AddListener(() =>
                {
                    if (contractTerminationButton.isActiveAndEnabled && contractTerminationButton.IsInteractable())
                        openTermination?.Invoke(contractMember);
                });
                contractListingButton.onClick.AddListener(() =>
                {
                    if (contractListingButton.isActiveAndEnabled && contractListingButton.IsInteractable())
                        openListing?.Invoke(contractMember);
                });
                contractRenewalButton.onClick.AddListener(() =>
                {
                    if (contractRenewalButton.isActiveAndEnabled && contractRenewalButton.IsInteractable())
                        openRenewal?.Invoke(contractMember);
                });
                salaryAndExpiration.resizeTextMaxSize = salaryAndExpiration.fontSize;
                salaryAndExpiration.resizeTextMinSize = 12;
                salaryAndExpiration.resizeTextForBestFit = true;
            }
            contractMember = state.Confirmed && state.Owned ? member : null;
            contractListingTip.text = Localize("挂牌中", "Listed");
            contractListingTip.gameObject.SetActive(state.Listed);
            bool listing = contractMember != null && openListing != null;
            bool renewal = contractMember != null && openRenewal != null;
            bool termination = contractMember != null && openTermination != null;
            // The team setup overlay intercepts clicks across the entire row.
            contractCover.SetActive(!listing && !renewal && !termination);
            contractListingButton.gameObject.SetActive(listing);
            string block = listing ? league.OutgoingListingBlock(member, day) : "";
            contractListingButton.interactable = listing && block.Length == 0;
            if (contractListingButton.TryGetComponent<LegacySponsorSigningHint>(out var hint) || block.Length > 0)
            {
                if (!hint) hint = contractListingButton.gameObject.AddComponent<LegacySponsorSigningHint>();
                hint.BindListing(contractListingButton.transform.parent, salaryAndExpiration.font, block);
            }
            contractListingLabel.text = state.Listed ? Localize("撤销挂牌", "Withdraw listing") : Localize("挂牌出售", "List for transfer");
            contractRenewalButton.gameObject.SetActive(renewal);
            contractRenewalButton.interactable = renewal;
            contractRenewalLabel.text = state.PendingContract != null ? Localize("查看新合同", "New contract") :
                state.Expiring ? Localize("协商续约", "Renew contract") : Localize("查看现合同", "Current contract");
            contractTerminationButton.gameObject.SetActive(termination);
            contractTerminationButton.interactable = termination;
            terminationLabel.text = Localize("解约", "Terminate");

            Text FitLabel(Button button)
            {
                var label = button.GetComponentInChildren<Text>(true);
                label.font = salaryAndExpiration.font;
                label.resizeTextMaxSize = label.fontSize;
                label.resizeTextMinSize = 12;
                label.resizeTextForBestFit = true;
                return label;
            }
        }

        internal void SetPlayerClub(LegacyOpeningLeague.LeagueTeam club, Color[] badgePalette) =>
            badge.ShowNamedBadge(club.Name, club.BadgeFigure, badgePalette);

        internal void SetMatchTeam(LegacyOpeningLeague.LeagueTeam team, Color[] palette, string competition, bool starter)
        {
            SetPlayerClub(team, palette);
            leagueName.text = competition;
            lineup.text = starter ? Localize(startingLabel, "Starter") : Localize("替补", "Reserve");
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1;
        }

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
