using System;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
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
        private RectTransform appearancePopup;
        private LegacyOpeningTrainingHint appearanceHint;
        private ContractHint contractHint;
        private RectTransform potentialTask;
        private Text taskTitle, taskDescription;
        private Button finishPotential;
        private RectTransform teamClaims;
        private LegacyOpeningPlayerRequirements requirements;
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
        internal void BindPregameContracts(Action<LegacyOpeningLeague.LeagueMember, PlayerContractAction> open)
        {
            BindRenewal(open == null ? null : player => open(player, PlayerContractAction.Renewal));
            BindListing(open == null ? null : player => open(player, PlayerContractAction.Listing));
            BindTermination(open == null ? null : player => open(player, PlayerContractAction.Termination));
        }

        internal void BindEmotion(Action<int> handler) => openEmotion = handler;
        internal void ShowOverview() => ShowAbility(false);

        internal void BindProfileLeague(LegacyOpeningLeague league, LegacyOpeningLeague.LeagueMember member,
            DateTime viewDate, CanvasGroup inputs, Transform host, Font font)
        {
            var competition = PlayerCompetition(league, member, viewDate);
            if (competition == null)
            {
                BindTeamLeague(null, null);
                return;
            }
            BindTeamLeague(competition.DisplayName, () =>
            {
                if (displayedMemberId == member.Id && gameObject.activeInHierarchy)
                    ShowProfileLeague(league, competition, member.TeamId, viewDate, inputs, host, font);
            });
        }

        private static LegacyOpeningConfig.LeagueOption PlayerCompetition(LegacyOpeningLeague league,
            LegacyOpeningLeague.LeagueMember member, DateTime day)
        {
            if (member == null || member.TeamId <= 0) return null;
            if (league.AllPlayerMembers.Any(item => item.Id == member.Id))
                return league.LeagueOptions.Single(option => option.Id == league.GetEnrolledLeagueId(day));
            // Use the club's current registration, not the original slot or the reader's division.
            var entry = league.DirectTransferSellers(day).FirstOrDefault(pair => pair.Team.Id == member.TeamId &&
                pair.Team.Members.Any(item => item.Id == member.Id));
            return entry.Division?.Competition;
        }

        // Transfer and scouting panels reuse UITeamMember with a Unity Text caption.
        internal static void BindRivalLeague(Text label, LegacyOpeningLeague league,
            LegacyOpeningLeague.LeagueMember member, DateTime day, RectTransform host, Font font)
        {
            var competition = PlayerCompetition(league, member, day);
            if (competition == null) return;
            label.text = competition.DisplayName;
            label.raycastTarget = true;
            var link = label.gameObject.AddComponent<Button>();
            link.targetGraphic = label;
            var colors = link.colors;
            colors.highlightedColor = new Color32(136, 224, 255, 255);
            link.colors = colors;
            link.onClick.AddListener(() =>
            {
                if (!link.isActiveAndEnabled || !link.IsInteractable()) return;
                label.GetComponentInParent<ScrollRect>().StopMovement();
                LegacyTitleSettingsView.PlayClick();
                var controls = LegacyOpeningFreeMarketView.ProfileControls(host);
                // Keep nested club links attached to the live date and identity save callback.
                var home = host.GetComponentInParent<LegacyOpeningHomeView>();
                var parent = home != null && home.transform != host
                    ? home.transform : host.GetComponentInParent<Canvas>().rootCanvas.transform;
                ShowProfileLeague(league, competition, member.TeamId, day, controls, parent, font);
            });
        }

        private static void ShowProfileLeague(LegacyOpeningLeague league, LegacyOpeningConfig.LeagueOption competition,
            int teamId, DateTime viewDate, CanvasGroup inputs, Transform host, Font font)
        {
            if (!inputs.interactable) return;
            var other = competition.Id == league.GetEnrolledLeagueId(viewDate)
                ? null : league.GetTransferDivision(competition.Id, viewDate);
            var table = other?.Table ?? league.GetStandings(viewDate);
            if (table.SeasonId % 1000 != competition.Id || !table.Rows.Any(row => row.TeamId == teamId)) return;
            bool wasBlocking = inputs.blocksRaycasts;
            var shade = LegacyOpeningScheduleView.Rect("Player League Details", host, Vector2.zero, Vector2.one);
            shade.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .68f);
            shade.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups = true;
            var center = Vector2.one * .5f;
            var frame = LegacyOpeningScheduleView.Rect("Player Competition", shade, center, center);
            frame.sizeDelta = new Vector2(1095, 875);
            var size = shade.rect.size;
            LegacyOpeningSocialPanel.PlacePanel(frame, Vector2.zero, size, Mathf.Min(1, size.x / 1120, size.y / 900));
            LegacyOpeningSocialPanel.Shell(frame, font, competition.DisplayName,
                "Player League Title", "Close Team Member League", () =>
                {
                    shade.gameObject.SetActive(false);
                    Destroy(shade.gameObject);
                    inputs.interactable = true;
                    inputs.blocksRaycasts = wasBlocking;
                });
            var title = LegacyOpeningSocialPanel.Copy(frame, "UICenter/Title/Player League Title");
            var details = new LegacyOpeningStandingsView(frame, font, table.Rows.Count, title, null, null);
            var regular = other?.Fixtures ?? league.GetActiveRegularFixtures(viewDate);
            var result = other == null ? league.GetRegularSeasonResult(table) : null;
            bool complete = other == null && !result.HasValue && viewDate.Date > regular[^1].Date.Date && table.SettledMatches == regular.Count;
            details.Show(league, table, null, "", result, null, complete, other);
            inputs.interactable = inputs.blocksRaycasts = false;
        }

        // The manager's UITeamMember links the competition name. Team setup uses the same
        // layout but intentionally leaves the label outside the raycast targets.
        private void BindTeamLeague(string caption, Action open)
        {
            var link = leagueName.GetComponent<Button>();
            leagueName.raycastTarget = open != null;
            if (link != null)
            {
                link.onClick.RemoveAllListeners();
                link.enabled = open != null;
            }
            if (open == null) return;
            leagueName.text = caption;
            leagueName.fontSizeMax = 16;
            leagueName.fontSizeMin = 11;
            leagueName.enableAutoSizing = true;
            if (link == null)
            {
                link = leagueName.gameObject.AddComponent<Button>();
                link.name = "Open Team Member League";
                link.targetGraphic = leagueName;
                var colors = link.colors;
                colors.highlightedColor = new Color32(136, 224, 255, 255);
                link.colors = colors;
            }
            link.onClick.AddListener(() =>
            {
                if (!link.isActiveAndEnabled || !link.IsInteractable()) return;
                scroll.StopMovement();
                LegacyTitleSettingsView.PlayClick();
                open();
            });
        }

        private void ShowAbility(bool show)
        {
            contractHint?.Hide();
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
            Caption("evaluation/content/upgrade/futureText/NoEvaluation", "暂无潜力目标", "No potential goals");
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

        internal static void ShowGameIcon(Transform person, LegacyOpeningLeague league)
        {
            var game = person.Find("gameType").GetComponent<Image>();
            game.sprite = Resources.Load<GameObject>("UI/Club/create_club").transform
                .Find("Info/Foucs/Toggle" + league.GameType + "/Background").GetComponent<Image>().sprite;
            game.gameObject.SetActive(true);
            game.preserveAspect = true;
            game.raycastTarget = false;
        }

        internal void Show(LegacyOpeningLeague.LeagueMember member, LegacyOpeningLeague league,
            Func<string, string> positionLabel, DateTime date, bool retired = false)
        {
            LocalizeSections();
            ShowGameIcon(scroll.content.Find("person"), league);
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
            BindAppearance(state.Confirmed && state.Owned
                ? () => league.TeamRelations.AppearanceHint(member, date) : null);
            face.Show(person.Figure, person.CustomFigure);
            LegacyOpeningRoleTags.Bind(positions[0].transform.parent.parent, member.Draft.Positions, positionLabel, true);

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
            status.BindEndurance(scroll.transform, fullName.font, state.Owned ? member.Draft : null);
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
                requirements = new LegacyOpeningPlayerRequirements(teamClaims);
            }

            requirements.Show(league.ContractMarket, member.Draft, member, day);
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
            BindContractHint(league, day, state.Listed);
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

        private sealed class ContractHint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
        {
            internal RectTransform Window;
            internal Action Show;
            public void OnPointerEnter(PointerEventData eventData) => Show?.Invoke();
            public void OnPointerExit(PointerEventData eventData) => Hide();
            private void OnDisable() => Hide();
            internal void Hide()
            {
                if (Window) Window.gameObject.SetActive(false);
            }
        }

        private void BindContractHint(LegacyOpeningLeague league, DateTime day, bool listed)
        {
            if (contractMember == null)
            {
                if (contractHint) contractHint.gameObject.SetActive(false);
                return;
            }
            if (!contractHint)
            {
                // UITeamMember uses a disabled text label and the active tip2 graphic as its hover target.
                var icon = new GameObject("contractDetail", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                icon.transform.SetParent(salaryAndExpiration.transform.parent, false);
                icon.gameObject.layer = salaryAndExpiration.gameObject.layer;
                icon.sprite = Resources.Load<GameObject>("UI/Club/team_init").transform
                    .Find("Detail/Staff/Coach/Viewport/Content/trainingplan/content/Program/i").GetComponent<Image>().sprite;
                icon.rectTransform.sizeDelta = new Vector2(23, 23);
                icon.raycastPadding = new Vector4(-10, -8, -10, -8);
                contractHint = icon.gameObject.AddComponent<ContractHint>();
            }
            contractHint.gameObject.SetActive(true);
            ((RectTransform)contractHint.transform).anchoredPosition = new Vector2(175.3f, listed ? 20 : 59.86f);
            contractHint.Show = () => ShowContractHint(league, day);
        }

        private void ShowContractHint(LegacyOpeningLeague league, DateTime day)
        {
            if (contractMember == null || !league.AllPlayerMembers.Any(player => player.Id == contractMember.Id)) return;
            var parent = (RectTransform)scroll.transform;
            if (!contractHint.Window)
            {
                // The original transfer form contains the same 351 x 285 eight-row contract insert.
                var template = Resources.Load<GameObject>("UI/Club/contract_transfer").transform.Find("Contract");
                var card = contractHint.Window = (RectTransform)Instantiate(template, parent, false);
                card.name = "Player Contract Details";
                foreach (var graphic in card.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
                foreach (var text in card.GetComponentsInChildren<Text>(true))
                {
                    text.font = salaryAndExpiration.font;
                    text.resizeTextMinSize = 12;
                    text.resizeTextMaxSize = text.fontSize;
                    text.resizeTextForBestFit = true;
                }
            }
            var panel = contractHint.Window;
            var current = league.ContractAt(contractMember, day);
            var fees = league.PlayerContractFees(contractMember, current, day);
            string Fee(long? value) => value.HasValue ? Dollars(value.Value) : Localize("未记录", "Not recorded");
            void Row(string key, string label, string value)
            {
                panel.Find("Bg/" + key + "Label").GetComponent<Text>().text = label;
                panel.Find(key).GetComponent<Text>().text = value;
            }
            panel.Find("Bg/Title").GetComponent<Text>().text = Localize("现合同详情", "Current contract");
            Row("StartDate", Localize("开始日期", "Start date"), FormatDate(current.StartDate));
            Row("EndDate", Localize("到期日期", "End date"), FormatDate(current.EndDate));
            Row("Salary", Localize("月薪", "Monthly salary"), Dollars(current.MonthlySalary));
            Row("SignFee", Localize("签字费", "Signing fee"), Fee(fees.Signing));
            Row("TransferFee", Localize("转会费", "Transfer fee"), Fee(fees.Transfer));
            Row("Penalty", Localize("违约金", "Release clause"), Dollars(current.Penalty));
            Row("MatchBonus", Localize("胜场奖金", "Win bonus"), Dollars(current.MatchBonus));
            Row("SeasonBonus", Localize("联赛冠军奖", "League title bonus"), Dollars(current.SeasonBonus));
            Vector2 pos = parent.InverseTransformPoint(contractHint.transform.position);
            pos += new Vector2(-221.1f, -64);
            Vector2 half = panel.rect.size * .5f;
            panel.localPosition = new Vector2(Mathf.Clamp(pos.x, parent.rect.xMin + half.x, parent.rect.xMax - half.x),
                Mathf.Clamp(pos.y, parent.rect.yMin + half.y, parent.rect.yMax - half.y));
            panel.SetAsLastSibling();
            panel.gameObject.SetActive(true);
        }

        private void BindAppearance(Func<string> describe)
        {
            lineup.raycastTarget = describe != null;
            if (describe == null)
            {
                if (appearanceHint)
                {
                    appearanceHint.enabled = false;
                    appearanceHint.BindText(appearancePopup, null, null);
                }
                return;
            }
            if (!appearanceHint)
            {
                appearancePopup = LegacyOpeningTrainingHint.Create(scroll.transform, lineup.font, "Appearance Rate Hint");
                appearanceHint = lineup.gameObject.AddComponent<LegacyOpeningTrainingHint>();
            }
            appearanceHint.BindText(appearancePopup, null, null, describe);
            appearanceHint.enabled = true;
        }

        internal void SetPlayerClub(LegacyOpeningLeague.LeagueTeam club, Color[] badgePalette)
        {
            badge.gameObject.SetActive(club != null);
            if (club != null)
                badge.ShowNamedBadge(club.Name, club.BadgeFigure, badgePalette);
            else
                leagueName.text = Localize("自由选手", "Free agent");
        }

        internal void SetMatchTeam(LegacyOpeningLeague.LeagueTeam team, Color[] palette, string competition, bool starter)
        {
            if (contractHint) contractHint.gameObject.SetActive(false);
            BindAppearance(null);
            SetPlayerClub(team, palette);
            leagueName.text = competition;
            lineup.text = starter ? Localize(startingLabel, "Starter") : Localize("替补", "Reserve");
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1;
        }

        internal void SetClubAndLeague(LegacyOpeningLeague.ClubIdentity club, string competition, Color[] badgePalette)
        {
            badge.gameObject.SetActive(true);
            badge.ShowNamedBadge(club.Name, club.BadgeFigure, badgePalette);
            leagueName.text = competition;
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1;
        }

        private static string Dollars(long amount) => LegacyTitleGameSettings.FormatMoney(amount);
    }
}
