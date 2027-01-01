using System;
using System.Collections.Generic;
using System.Linq;
using static ESportsClub.Club.LegacyTitleGameSettings;
using UnityEngine;
using UnityEngine.UI;
using MarketProfile = ESportsClub.Club.LegacyOpeningFreeMarketView;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Listing = ESportsClub.Club.LegacyOpeningContractMarket.Listing;
using Choice = ESportsClub.Club.LegacyOpeningRecruitment.Choice;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningHomeView
    {
        [SerializeField] private Sprite listedSortArrow;
        internal Sprite ListedSortArrow => listedSortArrow;
    }

    internal sealed partial class LegacyOpeningContractMarketView
    {
        private const int PageSize = 10;
        private readonly LegacyPlayerOfferBudget budget = new();
        private readonly Button budgetButton;
        private readonly Font font;
        private readonly Action changed, returned, refreshCaptions;
        private readonly RectTransform root, panel, entries, clauses;
        internal bool IsOpen => root.gameObject.activeInHierarchy;
        private readonly Text heading, details, costs, feedback, pages, backLabel;
        private readonly Text[] selections = new Text[6];
        private readonly LegacyPlayerOfferReactions reactions = new();
        private readonly CanvasGroup offerControls;
        private readonly Button[] renewalSteps = new Button[12];
        private readonly Button previous, next, offer, confirm, followFilter;
        private readonly Button renewalSearch, renewalReset;
        private bool useRenewalFilters, followedSquad;
        private enum SquadOrder { Default, Name, Age, Position, Expiry, Nation, Styles, Rating, Value, Follow }
        private readonly RectTransform squadHeader;
        private SquadOrder squadOrder;
        private bool squadDescending;
        private readonly Button freeMarketTab, tasksTab, listedTab, historyTab, directTab;
        private readonly RectTransform marketTabs;
        internal Action<bool> MarketTabRequested { get; set; }
        private bool followedOnly, directOffers;
        // UITransfers / UITransferMarket._bgColor: alternating rows, then selected.
        private static readonly Color[] ListingColors =
        {
            new Color(.38657442f, .6189493f, .67058825f, .2509804f),
            new Color(.28710496f, .40333405f, .49803925f, .2509804f),
            new Color(.08235294f, .83137256f, 1f, .2509804f)
        };

        internal static Color ListingRowColor(int index, bool selected) => ListingColors[selected ? 2 : index % 2];

        private enum ListingOrder { Default, Name, Age, Position, Club, Nation, Styles, Ability, Value, Follow }
        private readonly RectTransform sortHeader;
        private ListingOrder order;
        private bool descending;
        private LegacyOpeningTransferHistoryView history;
        private readonly int[] choice = new int[6];
        private readonly LegacyPlayerSeasonBonus titleBonus;
        private LegacyOpeningLeague league;
        private DateTime date;
        private int page;
        private bool renewing, starter, accepted;
        private Member member;
        private Listing listing, scoutedListing;
        internal Action<int> ScoutingRequested { get; set; }
        private readonly Text reportDetails;
        private RectTransform listedProfile;
        private LegacyOpeningScoutSearchView listedInvestigation;
        private readonly Button compareListed, scoutPlayer, startPurchase, planPurchase;
        private int purchaseSlot = -1;
        private Member displacedStarter;
        private readonly Button reviewPurchase;
        private RectTransform transferReview;
        private long quotedCash;
        private int quotedPoints;
        private readonly Button nextDue, adjustLineup, toggleContract;
        private readonly Button findTeammate;
        private readonly Button discussConcern, viewRelations, planAppearances;
        internal Action<int, Action> DiscussConcernRequested { get; set; }
        internal Action<int> RelationsRequested { get; set; }
        private LegacyOpeningFreeMarketView teammateMarket;
        private Member squadRequester;
        private bool lineupOnly;
        private int squadClaim;
        private long? squadRenewalFee;
        private bool viewingCurrent, outsideMarket;
        private readonly RectTransform swaps;
        private RectTransform lineupComparison;
        private readonly Text signedTerms;
        private Member purchasedPlayer;
        internal Action<Member> SlotRequested { get; set; }

        internal LegacyOpeningContractMarketView(Transform parent, Font font, Action changed, Action returned)
        {
            this.font = font;
            this.changed = changed;
            this.returned = returned;
            root = Rect("Opening Contract Market", parent, 0f, 0f, 1f, 1f);
            Tint(root, MarketShade);
            panel = MarketProfile.ComparisonShell("Contract Market Panel", root, root, font);
            panel.sizeDelta = new Vector2(1095, 795);
            LegacyOpeningCareerMenu.Bind(panel, "Btn_Close", "Dismiss Contract Market", Return);
            marketTabs = (RectTransform)panel.Find("TabsBg");
            void SwitchTab(bool tasks)
            {
                if (!tasks && squadRequester == null && scoutedListing == null &&
                    FreeAgentSearchRequested != null && league.ContractMarket.FreeAgentsOnly)
                {
                    Close();
                    FreeAgentSearchRequested(followedOnly);
                    return;
                }
                Return();
                if (squadRequester == null)
                    MarketTabRequested?.Invoke(tasks);
            }
            freeMarketTab = LegacyOpeningCareerMenu.Bind(marketTabs, "1 (0)", "Listed To Free Market", () => SwitchTab(false));
            tasksTab = LegacyOpeningCareerMenu.Bind(marketTabs, "1 (1)", "Listed To Tasks", () => SwitchTab(true));
            listedTab = LegacyOpeningCareerMenu.Bind(marketTabs, "1 (2)", "Listed Players Tab", () => SwitchOffers(false));
            directTab = LegacyOpeningCareerMenu.Bind(marketTabs, "1 (4)", "Unlisted Players Tab", () => SwitchOffers(true));
            historyTab = LegacyOpeningCareerMenu.Bind(marketTabs, "1 (3)", "Open Listed Transfer History", OpenHistory);
            MarketProfile.FitLabels(panel);
            var body = marketBody = Rect("Contract Market Content", panel, 0, 0, 1, .93f);
            heading = Label("Contract Market Heading", body, "", 27, 0.025f, 0.90f, 0.70f, 0.985f);
            backLabel = Button("Close Contract Market", body, "返回市场", () =>
            {
                if (HasMarketList)
                    Select(null, null);
                else
                    Return();
            }, 0.87f, 0.9f, 0.975f, 0.96f)
                .GetComponentInChildren<Text>(true);
            filterButton = Button("Open Listed Transfer Filters", body, "筛选", OpenFilters, 0.705f, 0.9f, 0.85f, 0.96f);
            filterStatus = Label("Listed Transfer Filter Result", body, "", 15, 0.025f, 0.008f, 0.235f, 0.056f);
            // UITransfers / favourites. The two offer tabs replace the original toggle group.
            var favourites = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/market_favourites",
                body, "Toggle Followed Listings", font).transform;
            favourites.anchorMin = new Vector2(.24f, .008f);
            favourites.anchorMax = new Vector2(.41f, .056f);
            favourites.offsetMin = favourites.offsetMax = Vector2.zero;
            followFilter = favourites.GetComponent<Button>();
            followFilter.onClick.AddListener(ToggleFollowedOffers);
            renewalSearch = MarketProfile.FilterAction(body, font, "btnSearch", "Open Renewal Filters", .025f, .25f, OpenFilters);
            renewalReset = MarketProfile.FilterAction(body, font, "btnReset", "Show All Squad Members", .26f, .41f,
                () => ApplySquadSearch(false, false));
            foreach (var control in new[] { renewalSearch, renewalReset })
            {
                var rect = (RectTransform)control.transform;
                rect.anchorMin = new Vector2(rect.anchorMin.x, .815f);
                rect.anchorMax = new Vector2(rect.anchorMax.x, .88f);
            }
            entries = Rect("Contract Candidates", body, 0.025f, 0.14f, 0.41f, 0.88f);
            sortHeader = Rect("Listed Transfer Sort", body, .025f, .765f, .41f, .88f);
            BuildSortHeader(parent.GetComponentInParent<LegacyOpeningHomeView>(true)?.ListedSortArrow);
            squadHeader = Rect("Renewal Squad Sort", body, .025f, .705f, .41f, .805f);
            BuildSquadHeader();
            previous = Button("Previous Contract Page", body, "上一页", () => ChangePage(-1), 0.025f, 0.067f, 0.14f, 0.126f);
            next = Button("Next Contract Page", body, "下一页", () => ChangePage(1), 0.295f, 0.067f, 0.41f, 0.126f);
            pages = Label("Contract Pages", body, "", 17, 0.145f, 0.067f, 0.29f, 0.126f, TextAnchor.MiddleCenter);
            details = Label("Contract Details", body, "", 21, 0.44f, 0.70f, 0.975f, 0.88f);
            reportDetails = Label("Listed Scouting Report", body, "", 17, 0.44f, 0.515f, 0.80f, 0.695f);
            compareListed = Button("Compare Listed Player", body, "", OpenListedProfile, .81f, .535f, .975f, .675f);
            scoutPlayer = Button("Scout Listed Player", body, "", ScoutSelected, 0.44f, 0.415f, 0.70f, 0.50f);
            planPurchase = Button("Plan Transfer Lineup", body, "", PlanPurchase, 0.715f, 0.415f, 0.975f, 0.50f);
            startPurchase = Button("Choose Purchased Slot", body, "", ChoosePurchasedSlot, 0.44f, 0.415f, 0.975f, 0.50f);
            costs = Label("Contract Costs", body, "", 17, 0.44f, 0.265f, 0.975f, 0.39f);
            feedback = Label("Contract Status", body, "", 17, 0.44f, 0.055f, 0.975f, 0.18f);
            offer = ContractAction("Submit Renewal Offer", body, "续约谈判", () => BeginRenewal(false), 0.44f, 0.18f, 0.68f, 0.255f, primary: true);
            reviewPurchase = Button("Review Transfer Terms", body, "", () => OpenTransferReview(returnToMarket: false),
                .44f, .18f, .68f, .255f);
            confirm = Button("Confirm Contract Transaction", body, "确认", Confirm, 0.705f, 0.18f, 0.975f, 0.255f);

            sale = ContractAction("Manage Player Listing", body, "挂牌出售", OpenListing,
                0.44f, 0.39f, 0.68f, 0.44f);
            reviewSales = ContractAction("Review Outgoing Sales", body, "", () => ReviewSales(member == null ? null : league.ActiveListing(member.Id)),
                0.025f, 0.008f, 0.29f, 0.056f);
            var terminationTemplate = Resources.Load<GameObject>("UI/Club/team_init").transform
                .Find("Detail/Member/Scroll View/Viewport/Content/contract/contractSelf/btnTerminate");
            var terminationRect = (RectTransform)UnityEngine.Object.Instantiate(terminationTemplate, body, false);
            terminationRect.name = terminationTemplate.name;
            terminationRect.anchorMin = new Vector2(.30f, .008f);
            terminationRect.anchorMax = new Vector2(.41f, .056f);
            terminationRect.offsetMin = terminationRect.offsetMax = Vector2.zero;
            terminate = LegacyOpeningCareerMenu.Bind(body, "btnTerminate", "Terminate Player Contract", OpenTermination);
            var terminationLabel = terminate.GetComponentInChildren<Text>(true);
            terminationLabel.font = font;
            terminationLabel.resizeTextMaxSize = terminationLabel.fontSize;
            terminationLabel.resizeTextMinSize = 12;
            terminationLabel.resizeTextForBestFit = true;
            offerControls = panel.gameObject.AddComponent<CanvasGroup>();
            budgetButton = ContractAction("Renewal Budget", body, "", () =>
                budget.Show(root, offerControls, font, choice, index => Alter(index + 1, -1),
                    member != null && league.ContractMarket.PatienceRemaining(member, date) == 0, ConcernBlocksOffer), .36f, .90f, .52f, .96f);
            nextDue = ContractAction("Next Expiring Contract", body, "", SelectNextDue, 0.705f, 0.90f, 0.85f, 0.96f);
            toggleContract = ContractAction("Toggle Current Contract", body, "", ToggleContract, 0.53f, 0.90f, 0.695f, 0.96f);
            adjustLineup = ContractAction("Adjust Renewed Lineup", body, "", ShowSwaps, 0.705f, 0.39f, 0.975f, 0.44f);
            findTeammate = ContractAction("Find Renewal Teammate", body, "", FindTeammate, 0.705f, 0.39f, 0.975f, 0.44f);
            var talk = Resources.Load<GameObject>("UI/Club/salary_emotion").transform.Find("Items/EmotionItem/Content/Button");
            Button ConcernButton(string name, float left, float right, Action open)
            {
                var rect = (RectTransform)UnityEngine.Object.Instantiate(talk, body, false);
                rect.name = name;
                rect.anchorMin = new Vector2(left, .005f);
                rect.anchorMax = new Vector2(right, .052f);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                var label = rect.GetComponentInChildren<Text>(true);
                // The original 50px emotion button shows only its speech icon. These wider
                // actions share its background but must expose their distinct captions.
                var icon = (RectTransform)rect.Find("Image");
                icon.anchorMin = icon.anchorMax = new Vector2(0, .5f);
                icon.anchoredPosition = new Vector2(20, 0);
                label.gameObject.SetActive(true);
                label.font = font;
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.offsetMin = new Vector2(38, 0);
                label.rectTransform.offsetMax = new Vector2(-5, 0);
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 12;
                label.resizeTextMaxSize = label.fontSize = 17;
                var button = rect.GetComponent<Button>();
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() =>
                {
                    if (button.isActiveAndEnabled && button.IsInteractable() && ConcernBlocksOffer)
                    {
                        LegacyTitleSettingsView.PlayClick();
                        open();
                    }
                });
                return button;
            }
            discussConcern = ConcernButton("Discuss Renewal Concern", .44f, .68f, () =>
            {
                offerControls.interactable = false;
                DiscussConcernRequested(member.Id, () =>
                {
                    offerControls.interactable = true;
                    RefreshAfterConcern();
                });
            });
            planAppearances = ConcernButton("Plan Promised Playing Time", .44f, .68f, () =>
            {
                if (!viewingCurrent && league.TeamRelations.PromisedPlayingTime(member.Id))
                {
                    ToggleContract();
                    ShowSwaps();
                }
            });
            viewRelations = ConcernButton("Renewal Team Relations", .705f, .975f, () => RelationsRequested?.Invoke(member.Id));
            swaps = Rect("Renewal Substitutions", body, 0.44f, 0.45f, 0.975f, 0.88f);
            signedTerms = Label("Renewal Agreement", body, "", 18, 0.44f, 0.46f, 0.975f, 0.70f);
            clauses = Rect("Renewal Clauses", body, 0.44f, 0.445f, 0.975f, 0.70f);
            string[] labels = { "阵容承诺", "月薪", "合同长度", "违约金", "签字费", "胜场奖金" };
            for (int i = 0; i < selections.Length; i++)
            {
                int index = i;
                float top = 1f - i * .135f;
                float bottom = top - .128f;
                reactions.Attach(i, Label("Renewal Clause " + i, clauses, labels[i], 17, 0, bottom, 0.32f, top), 19);
                renewalSteps[i * 2] = Button("Previous Renewal Clause " + i, clauses, "‹", () => Alter(index, -1), 0.32f, bottom, 0.43f, top);
                selections[i] = Label("Renewal Value " + i, clauses, "", 17, 0.44f, bottom, 0.88f, top, TextAnchor.MiddleCenter);
                renewalSteps[i * 2 + 1] = Button("Next Renewal Clause " + i, clauses, "›", () => Alter(index, 1), 0.89f, bottom, 1, top);
            }
            reactions.Attach(6, Label("Renewal Clause 6", clauses, "联赛冠军奖", 17, 0, 0, .39f, .19f), 19);
            titleBonus = new LegacyPlayerSeasonBonus(clauses, font, "Renewal Title Bonus", new Vector2(.66f, .095f),
                .75f, index => Alter(6, index - choice[5]));
            refreshCaptions = BindCaptions(panel.gameObject);
            Close();
        }

        internal void Show(LegacyOpeningLeague state, DateTime today, bool renew)
        {
            CloseMarketSide();
            CloseRenewalContract();
            reactions.CloseRefusal();
            CloseTransferReview();
            CloseListedProfile();
            refreshCaptions();
            league = state;
            date = today.Date;
            ResetMarketPage();
            renewing = renew;
            useRenewalFilters = followedSquad = false;
            squadOrder = SquadOrder.Default;
            squadDescending = false;
            order = ListingOrder.Default;
            descending = false;
            followedOnly = false;
            pendingRules = null;
            directOffers = includeUnlisted = false;
            purchasedPlayer = null;
            scoutedListing = null;
            panel.Find("Title/Text").GetComponent<Text>().text = renew ? Localize("合同续约", "Renewals") : Localize("转会中心", "Transfers");
            marketTabs.gameObject.SetActive(!renew);
            tasksTab.gameObject.SetActive(squadRequester == null);
            freeMarketTab.interactable = squadRequester != null || MarketTabRequested != null;
            tasksTab.interactable = MarketTabRequested != null;
            freeMarketTab.GetComponentInChildren<Text>(true).text = Localize("自由市场", "Free agents");
            tasksTab.GetComponentInChildren<Text>(true).text = Localize("分析师任务", "Analyst tasks");
            listedTab.GetComponentInChildren<Text>(true).text = Localize("挂牌转会", "Listed players");
            directTab.gameObject.SetActive(!renew);
            directTab.GetComponentInChildren<Text>(true).text = Localize("未挂牌转会", "Unlisted");
            historyTab.GetComponentInChildren<Text>(true).text = Localize("转会历史", "Transfer history");
            filterStatus.gameObject.SetActive(!renew);
            directListing = false;
            ResetTermination();
            outsideMarket = fromRenewalMail = false;
            backLabel.text = squadRequester == null ? Localize("返回市场", "Back to market") : Localize("自由市场", "Free agents");
            saleReview?.gameObject.SetActive(false);
            panel.gameObject.SetActive(true);
            Select(null, null);
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            ResizeMarket(InMarketList);
            if (!renew)
                HighlightOffers();
        }

        private void HighlightOffers()
        {
            // In the original list Favourites is a filter inside Transfer Market.
            // The comparison panel has a separate cross-tab favourites toggle.
            bool showSource = InMarketList || !followedOnly;
            foreach (var tab in new[] { listedTab, directTab })
            {
                var hit = tab.GetComponent<Image>();
                hit.enabled = true;
                hit.color = showSource && tab == (directOffers && !CombinedList ? directTab : listedTab) ? new Color(1, 1, 1, .2f) : Color.clear;
            }
            marketTabs.Find("Btn_Select").gameObject.SetActive(showSource);
            if (showSource)
                MarketProfile.HighlightMarketTab(marketTabs, directOffers && !CombinedList ? directTab : listedTab);
        }

        private void ToggleFollowedOffers()
        {
            if (!followFilter.isActiveAndEnabled || !followFilter.IsInteractable())
                return;
            // Return to the current player's source even if the search began on the other tab.
            ShowOffers(listing?.Direct ?? directOffers, !followedOnly);
        }

        internal void SwitchOffers(bool direct)
        {
            if (renewing || !panel.gameObject.activeInHierarchy ||
                directOffers == direct && !includeUnlisted && scoutedListing == null && !followedOnly && listing == null)
                return;
            ShowOffers(direct, false);
        }

        private void ShowOffers(bool direct, bool followed, bool all = false)
        {
            includeUnlisted = all;
            var market = league.ContractMarket;
            var quote = listing;
            bool locate = quote != null && (followed ? market.IsFollowed(quote.Player.Id) :
                all || (direct ? quote.Direct : !quote.Direct && market.Listings(date).Contains(quote)));
            followedOnly = followed;
            directOffers = direct;
            scoutedListing = null;
            ResetMarketPage();
            if (!locate)
                Select(null, null);
            else if (!market.CurrentOffer(quote, date))
            {
                Select(null, null);
                feedback.text = OfferUnavailable(quote);
            }
            else if (!market.MatchesFilters(quote, date))
            {
                // A scout lookup ignores saved filters. Never leave an invisible quote payable.
                Select(null, null);
                feedback.text = Localize("当前筛选条件已排除这名选手。请调整筛选后再选择。",
                    "Your filters exclude this player. Adjust the filters to find them.");
            }
            else
                Refresh();
            HighlightOffers();
        }

        internal void ShowMailReturn()
        {
            outsideMarket = fromRenewalMail = true;
            backLabel.text = Localize("返回邮箱", "Back to mail");
        }

        // Only the embedded listing picker carries a squad request. The ordinary market
        // keeps its saved filters and independent navigation.
        internal void ShowSquadListings(LegacyOpeningLeague state, DateTime day, Member requester, int claim, long? fee)
        {
            lineupOnly = false;
            squadRequester = requester;
            squadClaim = claim;
            squadRenewalFee = fee;
            Show(state, day, false);
        }

        // The parent negotiation owns its quote. Only inspect contracts and change today's lineup here.
        internal void ShowSquadLineup(LegacyOpeningLeague state, DateTime day, Member player)
        {
            squadRequester = null;
            lineupOnly = true;
            Show(state, day, true);
            panel.Find("Title/Text").GetComponent<Text>().text = Localize("合同与阵容", "Contracts and lineup");
            backLabel.text = Localize("返回补强", "Back to search");
            ReviewCurrentContract(player);
        }

        internal void ShowPaymentReturn()
        {
            outsideMarket = true;
            backLabel.text = Localize("返回期款", "Payments");
        }

        internal void ShowProfileReturn()
        {
            outsideMarket = true;
            marketTabs.gameObject.SetActive(false);
            backLabel.text = Localize("返回资料", "Back to profile");
        }

        private void Return()
        {
            if (!panel.gameObject.activeInHierarchy)
                return;
            Close();
            returned();
        }

        internal void Close()
        {
            CloseMarketSide();
            CloseRenewalContract();
            reactions.CloseRefusal();
            CloseTransferReview();
            CloseLineupComparison();
            budget.Close();
            CloseListedProfile();
            teammateMarket?.Close();
            history?.Close();
            CloseFilters();
            listingDialog?.SetActive(false);
            listingWarning?.SetActive(false);
            ResetTermination();
            saleReview?.gameObject.SetActive(false);
            root.gameObject.SetActive(false);
        }

        private void OpenHistory()
        {
            history ??= new LegacyOpeningTransferHistoryView(root, font);
            history.Show(league, date);
        }

        internal void FocusScoutedListing(Listing row)
        {
            // A direct lookup is independent of the saved search, including an empty result set.
            followedOnly = false;
            scoutedListing = row;
            directOffers = row.Direct;
            ResetMarketPage();
            Select(row.Player, row);
            HighlightOffers();
        }

        private bool CanStartPurchase() => !league.MobaLineupLocked && !league.NeedsStartingPlayers &&
            league.Stage == LegacyOpeningLeague.OpeningStage.Confirmed && listing.Contract.EndDate >= date &&
            listing.Contract.MonthlySalary > 0 && league.ContractMarket.MeetsTransferRequirement(listing, date);

        private bool PlacementChanged() => purchaseSlot >= 0 && (!CanStartPurchase() ||
            league.PlayerTeam.Members.ElementAtOrDefault(purchaseSlot) != displacedStarter);

        private void CloseListedProfile()
        {
            listedInvestigation?.Close();
            listedInvestigation = null;
            if (listedProfile == null)
                return;
            listedProfile.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(listedProfile.gameObject);
            listedProfile = null;
            panel.gameObject.SetActive(true);
        }

        private void OpenCandidate(Member player, Listing row)
        {
            if (listedProfile != null || !panel.gameObject.activeInHierarchy)
                return;
            if (renewing)
            {
                if (player != member)
                    Select(player, null);
                return;
            }
            if (!league.ContractMarket.CurrentOffer(row, date))
            {
                scoutedListing = null;
                Select(null, null);
                feedback.text = OfferUnavailable(row);
                return;
            }
            // Revisiting the same profile must not discard the proposed starting slot.
            if (listing != row)
                Select(player, row);
            else
                Refresh();
            OpenListedProfile();
        }

        private static string OfferUnavailable(Listing quote) => quote?.Direct == true
            ? Localize("该选手已无法直接转会，未扣费。", "Direct transfer unavailable. No charge.")
            : Localize("该选手已不在挂牌名单中，未扣费。", "This player is no longer listed. No charge.");

        private string ListedOrigin()
        {
            var identity = member.Draft.PlayerIdentity;
            string nation = league.IdentityEditConfig.DisplayNation(identity.Nation, identity.Nation);
            return LegacyRegionLabels.Origin(nation, identity.Nation, identity.Region);
        }

        private void OpenListedProfile()
        {
            if (listing == null || !compareListed.isActiveAndEnabled || listedProfile != null)
                return;
            var quote = listing;
            var players = league.PlayerTeam.Members.ToArray();
            var slots = IsFps ? LegacyStarterRoster.FpsSlots : LegacyStarterRoster.MobaSlots;
            var report = league.Scouting.GetSpectatorReport(member.Id, date);
            var shell = listedProfile = MarketProfile.ComparisonShell("Listed Player Profile", root, root, font);
            panel.gameObject.SetActive(false);
            shell.Find("Title/Text").GetComponent<Text>().text = quote.Direct
                ? Localize("未挂牌选手资料", "Unlisted player profile") : Localize("挂牌选手资料", "Listed player profile");
            LegacyOpeningCareerMenu.Bind(shell, "Btn_Close", "Close Listed Profile", CloseListedProfile);
            var source = Resources.Load<GameObject>("UI/Club/team_init").transform
                .Find("Detail/Member/Scroll View/Viewport/Content/person");
            var incoming = MarketProfile.ProfilePerson(source, shell, .26f, font);
            var current = MarketProfile.ProfilePerson(source, shell, .74f, font);
            var arriving = league.ContractMarket.PlayerAfterAgingOn(member, date).Draft;
            MarketProfile.ShowPerson(incoming, arriving, league, date, slots, StartingRole, report.Current >= 1f);
            Label("Listed Name", shell, member.Draft.PlayerIdentity.Nickname, 25, .04f, .794f, .48f, .84f, TextAnchor.MiddleCenter);
            Label("Listed Origin", shell, quote.Division.LeagueAbbreviation + " · " + ListedOrigin(),
                17, .04f, .765f, .48f, .794f, TextAnchor.MiddleCenter);
            var starterName = Label("Listed Starter", shell, "", 25, .52f, .765f, .96f, .84f, TextAnchor.MiddleCenter);
            var knowledge = Label("Listed Knowledge", shell, reportDetails.text, 18, .03f, .33f, .49f, .46f, TextAnchor.MiddleCenter);
            var starterInfo = Label("Listed Starter Terms", shell, "", 18, .51f, .33f, .97f, .46f, TextAnchor.MiddleCenter);
            string estimates = MarketProfile.ScoutedAbilities(league, arriving, member.Id, report);
            Label("Listed Attributes", shell, (quote.Direct ? Localize("未挂牌 · ", "Unlisted · ") : Localize("挂牌 · ", "Listed · ")) + estimates,
                17, .03f, .291f, .97f, .33f, TextAnchor.MiddleCenter);
            var starterAttributes = Label("Starter Attributes", shell, "", 17, .03f, .252f, .97f, .291f, TextAnchor.MiddleCenter);
            var terms = quote.Contract;
            string pay = Money(terms.MonthlySalary);
            string fee = Money(league.ContractMarket.FeeFor(quote, date).Cash);
            string expiry = FormatDate(terms.EndDate);
            int points = league.ContractMarket.CupPointsFor(quote, date);
            string unit = points == 1 ? "cup point" : "cup points";
            Label("Listed Price", shell, Localize($"月薪 {pay} · 合同到期 {expiry} · 转会费 {fee} + {points} 杯赛积分",
                $"Monthly pay {pay} · Expires {expiry} · Transfer fee {fee} + {points} {unit}"),
                18, .03f, .205f, .97f, .252f, TextAnchor.MiddleCenter);
            var tabs = (RectTransform)shell.Find("TabsBg");
            int slot = -1;
            void Compare(int index)
            {
                slot = index;
                MarketProfile.HighlightMarketTab(tabs, tabs.Find($"1 ({index})").GetComponent<Button>());
                var player = players[index];
                MarketProfile.ShowPerson(current, player.Draft, league, date, slots, StartingRole, true);
                starterName.text = Localize("首发 · ", "Starter · ") + player.Draft.PlayerIdentity.Nickname;
                starterAttributes.text = Localize("首发 · ", "Starter · ") + MarketProfile.ScoutedAbilities(league,
                    player.Draft, player.Id);
                string salary = Money(league.SalaryOn(player, date));
                string role = AssignedRole(member, index);
                starterInfo.text = !CanStartPurchase() ? Localize($"首发月薪 {salary}", $"Starter monthly pay {salary}") :
                    Localize($"首发月薪 {salary}\n新援出任 {role}，原首发转替补",
                    $"Starter monthly pay {salary}\nSigning at {role}, starter moves to bench");
            }
            for (int i = 0; i < slots.Length; i++)
            {
                int index = i;
                var tab = tabs.Find($"1 ({i})").GetComponent<Button>();
                tab.gameObject.SetActive(i < players.Length);
                tab.GetComponentInChildren<Text>(true).text = StartingRole(index);
                tab.onClick.AddListener(() => Compare(index));
            }
            tabs.gameObject.SetActive(players.Length > 0);
            current.gameObject.SetActive(players.Length > 0);
            if (players.Length > 0)
            {
                int preferred = purchaseSlot >= 0 ? purchaseSlot : Array.IndexOf(slots, member.Draft.Positions[0]);
                Compare(preferred >= 0 && preferred < players.Length ? preferred : 0);
            }
            bool available = slot >= 0 && CanStartPurchase();
            string hint = !league.ContractMarket.MeetsTransferRequirement(quote, date)
                ? Localize($"须在{LegacyOpeningContractMarket.RequiredLeague(quote)}才能签入，可先考察。",
                    $"Signing requires the {LegacyOpeningContractMarket.RequiredLeague(quote)}. You can still scout this player.")
                : available ? Localize("预选不扣费，确认转会后才调整阵容。",
                "No charge for planning. The lineup changes only when you confirm the transfer.") :
                league.NeedsStartingPlayers ? Localize("签约后自动补入首发 · ", "The signing fills the vacancy at ") + AssignedRole(member, players.Length) :
                planPurchase.GetComponentInChildren<Text>(true).text;
            Label("Listed Plan Hint", shell, hint, 17, .03f, .15f, .69f, .205f, TextAnchor.MiddleCenter);
            MarketProfile.BindCandidateRelations(shell, font, league, date, arriving, member.Id, report, member, .7f, .15f);
            Button("Back To Listing", shell, Localize("查看报价", "View quote"), CloseListedProfile, .04f, .055f, .25f, .145f);
            var controls = MarketProfile.ProfileControls(shell);
            Button investigate = null;
            investigate = Button("Investigate Listed Player", shell, "", Investigate, .26f, .055f, .53f, .145f);
            void RefreshInvestigation()
            {
                var currentReport = league.Scouting.GetSpectatorReport(member.Id, date);
                bool eligible = CanScoutListing();
                investigate.interactable = eligible && (!currentReport.FullKnowledge || currentReport.Remaining > 0);
                investigate.GetComponentInChildren<Text>(true).text =
                    !eligible ? Localize("已无法考察", "Unavailable") :
                    currentReport.Remaining > 0 ? Localize("管理考察", "Manage investigation") :
                    currentReport.FullKnowledge ? Localize("已完全了解", "Fully scouted") : Localize("安排考察", "Investigate");
            }
            void Investigate()
            {
                if (shell == null || listedProfile != shell || !shell.gameObject.activeInHierarchy ||
                    !investigate.IsInteractable() || listing != quote || !CanScoutListing())
                    return;
                listedInvestigation = new LegacyOpeningScoutSearchView(root, controls, font, league, date, 0, _ =>
                {
                    ShowScoutingReport();
                    knowledge.text = reportDetails.text;
                    RefreshInvestigation();
                    changed();
                }, rival: member);
            }
            RefreshInvestigation();
            Button("Use Listed Slot", shell, Localize("预选此位置并查看报价", "Plan this slot and review quote"), () =>
            {
                if (shell == null || listedProfile != shell || slot < 0 || !available)
                    return;
                CloseListedProfile();
                if (listing == quote && !league.ContractMarket.CurrentOffer(quote, date))
                {
                    scoutedListing = null;
                    Select(null, null);
                    feedback.text = OfferUnavailable(quote);
                    return;
                }
                if (listing != quote || !CanStartPurchase() || league.PlayerTeam.Members.ElementAtOrDefault(slot) != players[slot])
                {
                    Refresh();
                    feedback.text = Localize("报价或阵容已变化，未更改去向，未扣费。请重新选择。",
                        "Offer or lineup changed. Placement unchanged. No charge. Please select again.");
                    return;
                }
                purchaseSlot = slot;
                displacedStarter = players[slot];
                Refresh();
            }, .54f, .055f, .96f, .145f).interactable = available;
            MarketProfile.FitLabels(shell);
        }

        private string PurchasePlacement() => purchaseSlot >= 0 ? AssignedRole(member, purchaseSlot) + " · " +
            displacedStarter.Draft.PlayerIdentity.Nickname + Localize(" 转替补", " to bench") :
            league.NeedsStartingPlayers ? Localize("补入首发 · ", "Starts at ") + AssignedRole(member, league.PlayerTeam.Members.Count) :
            Localize("加入替补", "Joins the bench");

        private void CloseTransferReview()
        {
            if (transferReview == null)
                return;
            CloseMarketSide();
            transferReview.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(transferReview.gameObject);
            transferReview = null;
            panel.gameObject.SetActive(true);
        }

        private void OpenTransferReview(bool returnToMarket)
        {
            if (listing == null || !reviewPurchase.isActiveAndEnabled || transferReview != null)
                return;
            var quote = listing;
            var market = league.ContractMarket;
            Refresh();
            var fee = market.FeeFor(quote, date);
            var terms = quote.Contract;
            var shell = transferReview = MarketProfile.ComparisonShell("Transfer Terms", root, root, font);
            shell.Find("TabsBg").gameObject.SetActive(false);
            shell.Find("Title/Text").GetComponent<Text>().text = Localize("带合同转会", "Transfer terms");
            var form = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/contract_transfer",
                shell, "UIContractTransfer", font).transform;
            form.anchoredPosition = Vector2.zero;
            shell.sizeDelta = form.sizeDelta;
            var size = root.rect.size;
            float scale = size.x > 0 && size.y > 0 ? Mathf.Min(size.x / 1920f, size.y / 1080f) : 1;
            shell.localScale = Vector3.one * scale;
            shell.anchoredPosition = new Vector2(-76, -8) * scale;
            panel.gameObject.SetActive(false);

            Text Field(string path) => form.Find(path).GetComponent<Text>();
            void Term(string key, string title, string value)
            {
                Field("Contract/Bg/" + key + "Label").text = title;
                Field("Contract/" + key).text = value;
            }
            Field("Contract/Bg/Title").text = quote.Direct ? Localize("未挂牌 · 原合同与费用", "Unlisted · Contract and fees")
                : Localize("原合同与本次费用", "Contract and fees");
            Term("StartDate", Localize("合同开始", "Start date"), FormatDate(terms.StartDate));
            Term("EndDate", Localize("合同到期", "End date"), FormatDate(terms.EndDate));
            Term("Salary", Localize("月薪", "Monthly salary"), Money(terms.MonthlySalary));
            // Terms has no historical signing fee. A transfer charges only cash and cup points.
            Term("SignFee", Localize("本次签字费", "Signing fee now"), Money(0));
            Term("TransferFee", Localize("本次转会费", "Transfer fee now"), Money(fee.Cash));
            Term("Penalty", Localize("违约金", "Release fee"), Money(terms.Penalty));
            Term("MatchBonus", Localize("胜场奖金", "Win bonus"), Money(terms.MatchBonus));
            Term("SeasonBonus", Localize("联赛冠军奖", "League title bonus"), Money(terms.SeasonBonus));

            var identity = member.Draft.PlayerIdentity;
            var head = form.Find("Member/Head");
            head.GetComponent<LegacyRosterFaceView>().Show(identity.Figure, identity.CustomFigure ?? "");
            Field("Member/Head/name").text = identity.Nickname;
            Field("Member/Head/Position").text = PositionLabel(member.Draft.Positions[0]);
            var stars = head.Find("overall").GetComponent<LegacyRosterStars>();
            stars.gameObject.SetActive(league.Scouting.GetSpectatorReport(member.Id, date).FullKnowledge);
            if (stars.gameObject.activeSelf)
            {
                var draft = market.PlayerAfterAgingOn(member, date).Draft;
                stars.Show(draft.GetPotentialRating(league.RatingMagnification), draft.GetOverallRating(league.RatingMagnification));
            }
            LegacyClubBadgeView.BindOriginal(form.Find("Team/clubicon")).ShowNamedBadge(
                quote.Seller.Name, quote.Seller.BadgeFigure, league.IdentityEditConfig.Colors);
            var attitude = form.Find("Team/attitude/Image").GetComponent<Image>();
            var requirement = form.Find("TeamRequire/content/Item/icon").GetComponent<Image>();
            bool eligible = market.MeetsTransferRequirement(quote, date);
            bool enough = fee.HasCash(league.Balance);
            int remainder = league.CupPoints - quotedPoints;
            // UIContractPlayerItem uses a smile for a met claim. The seller's ClubInterested
            // response in CfgTransferSetting uses the neutral face instead.
            LegacyOpeningPublicityView.ApplySprite(requirement, eligible ? "face_1" : "face_3");
            LegacyOpeningPublicityView.ApplySprite(attitude, confirm.interactable ? "face_2" : "face_3");
            Field("Team/communicate/msg").text = confirm.interactable
                ? Localize("我们对这笔交易很感兴趣。", "We're very interested in this deal.")
                : !eligible ? Localize("我们俱乐部对这笔交易有一些最低要求，你们应该多关注一下。",
                    "Please check our club's minimum requirements for this deal.")
                : !enough ? Localize("这笔交易需要不少转会费呢，看起来贵俱乐部并不能负担得起……",
                    "That's a steep transfer fee. It looks like your club can't afford it…")
                : remainder < 0 ? Localize("没有足够的杯赛积分的话，交易就无法进行了。",
                    "We can't proceed without enough cup points.") : feedback.text;
            if (squadRequester != null && confirm.interactable)
                Label("Transfer Squad Check", form, SquadQuote(quote, fee.Cash), 16, .035f, .01f, .62f, .098f);
            else if (!confirm.interactable)
                Label("Transfer Review Status", form, feedback.text, 17, .035f, .01f, .62f, .092f);
            Field("TeamRequire/title/Text").text = Localize("转会要求", "Transfer requirement");
            string division = LegacyOpeningContractMarket.RequiredLeague(quote);
            Field("TeamRequire/content/Item/item1").text = division + (eligible ?
                Localize(" · 已满足", " · Met") : Localize(" · 未满足", " · Unmet"));
            string promise = terms.IsStarting ? Localize("首发", "Starter") : Localize("替补", "Bench");
            Label("Transfer Placement", form, Localize($"原合同承诺 · {promise}\n本次安排 · {PurchasePlacement()}",
                $"Contract role · {promise}\nPlacement · {PurchasePlacement()}"), 18, .31f, .62f, .64f, .755f);

            Field("CostRequire/title/Text").text = Localize("确认时扣除", "Due on confirmation");
            void Cost(string key, string title, string amount, string status, bool shortfall)
            {
                string row = "CostRequire/" + key + "/item/";
                var caption = Field(row + "Text");
                caption.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 290);
                caption.text = title;
                Field(row + "value/Label").text = amount;
                var hint = Field(row + "NotEnough");
                hint.text = status;
                hint.color = shortfall ? (Color)new Color32(255, 135, 115, 255) : Color.white;
            }
            Cost("ItemCup", Localize($"杯赛积分 · 现有 {league.CupPoints}", $"Cup points · Have {league.CupPoints}"),
                quotedPoints.ToString(), remainder < 0 ? Localize($"还差 {-remainder}", $"Short by {-remainder}") :
                    Localize($"扣除后剩余 {remainder}", $"Remaining {remainder}"), remainder < 0);
            long balance = league.Balance - fee.Cash;
            Cost("ItemMoney", Localize("转会费 · 余额 ", "Transfer fee · Balance ") + Money(league.Balance), Money(fee.Cash),
                enough ? Localize("扣除后剩余 ", "Remaining ") + Money(balance) :
                balance == 0 ? Localize("按取整前的费用核验，余额不足", "Insufficient for the unrounded fee") :
                Localize("还差 ", "Short by ") + Money(fee.MinimumBalance - league.Balance), !enough);
            string adjustment = FormatMoney(fee.Cash - fee.BaseCash, true);
            Label("Club Adjusted Fee", form, Localize($"基础转会费 {Money(fee.BaseCash)} · 当日俱乐部好感调整 {adjustment} · 应付 {Money(fee.Cash)}",
                $"Base fee {Money(fee.BaseCash)} · Club reputation adjustment {adjustment} · Due {Money(fee.Cash)}"),
                18, .04f, .11f, .96f, .185f, TextAnchor.MiddleCenter);
            Field("BtnCancel/Text").text = returnToMarket ? Localize("返回名单", "Back to list") :
                Localize("返回报价", "Back to quote");
            Field("BtnOffer/Text").text = league.Recruitment.IsFullOn(date) ? Localize("队伍已满员", "Squad full") :
                confirm.GetComponentInChildren<Text>(true).text;
            void Back()
            {
                if (transferReview != shell)
                    return;
                CloseTransferReview();
                if (returnToMarket)
                    Select(null, null);
                else
                    reviewPurchase.Select();
            }
            LegacyOpeningCareerMenu.Bind(shell, "Btn_Close", "Close Transfer Terms", Back);
            var cancel = LegacyOpeningCareerMenu.Bind(form, "BtnCancel", "Cancel Transfer Review", Back);
            var pay = LegacyOpeningCareerMenu.Bind(form, "BtnOffer", "Accept Listed Transfer", () =>
            {
                if (transferReview != shell || listing != quote || !confirm.interactable)
                    return;
                CloseTransferReview();
                Confirm();
            });
            pay.interactable = confirm.interactable;
            MarketProfile.FitLabels(shell);
            ShowMarketSide(quote, shell, true);
            cancel.Select();
        }

        private void PlanPurchase()
        {
            if (listing == null || !planPurchase.isActiveAndEnabled || !planPurchase.interactable)
                return;
            var quote = listing;
            details.gameObject.SetActive(false);
            reportDetails.gameObject.SetActive(false);
            compareListed.gameObject.SetActive(false);
            scoutPlayer.gameObject.SetActive(false);
            planPurchase.gameObject.SetActive(false);
            reviewPurchase.gameObject.SetActive(false);
            confirm.interactable = false;
            swaps.gameObject.SetActive(true);
            feedback.text = Localize("选择新援去向。确认转会时才扣费并调整阵容。",
                "Choose where the signing will play. Payment and lineup changes happen on confirmation.");
            void Option(string key, int row, string text, Action choose)
            {
                float top = 1f - row / 7f;
                Button(key, swaps, text, () =>
                {
                    if (listing != quote || !swaps.gameObject.activeInHierarchy)
                        return;
                    choose();
                    Refresh();
                }, 0, top - 0.13f, 1, top);
            }
            for (int i = 0; i < league.PlayerTeam.Members.Count; i++)
            {
                int slot = i;
                var outgoing = league.PlayerTeam.Members[slot];
                Option("Plan Transfer Slot " + slot, slot, Assignment(member, slot) + " · " +
                    outgoing.Draft.PlayerIdentity.Nickname + Localize(" 转替补", " to bench"), () =>
                {
                    purchaseSlot = slot;
                    displacedStarter = outgoing;
                });
            }
            Option("Plan Transfer Bench", 5, Localize("新援加入替补", "Sign for the bench"), () =>
            {
                purchaseSlot = -1;
                displacedStarter = null;
            });
            Option("Cancel Transfer Plan", 6, Localize("返回，不更改选择", "Back without changes"), () => { });
        }

        private void ChoosePurchasedSlot()
        {
            var player = purchasedPlayer;
            if (player == null)
                return;
            if (!league.AllPlayerMembers.Contains(player) || league.MobaLineupLocked || league.SalaryOn(player, date) <= 0)
            {
                feedback.text = league.MobaLineupLocked ? Localize("阵容已锁定", "Lineup locked") :
                    Localize("选手已不可用，请重新查看名单。", "Player unavailable. Check the roster again.");
                return;
            }
            if (league.PlayerTeam.Members.Contains(player))
            {
                if (squadRequester != null)
                {
                    ShowSquadLineup(league, date, player);
                    return;
                }
                Show(league, date, true);
                ReviewCurrentContract(player);
                return;
            }
            purchasedPlayer = null;
            Close();
            returned();
            SlotRequested?.Invoke(player);
        }

        private void ScoutSelected()
        {
            if (!renewing && listing != null && scoutPlayer.interactable)
            {
                if (!UseScoutingDesk())
                    OpenListedProfile();
                else
                    ScoutingRequested?.Invoke(listing.Player.Id);
            }
        }

        private bool UseScoutingDesk() => squadRequester == null && ScoutingRequested != null &&
            league.Scouting.OpponentsOn(date).Any(team => team.Id == listing.Seller.Id &&
                team.Members.Any(player => player.Id == listing.Player.Id));

        private bool CanScoutListing() => listing.Seller.Id != league.PlayerTeam.Id &&
            league.ContractMarket.CurrentOffer(listing, date) &&
            league.GetAiRosterOn(listing.Seller, date).Members.Any(player => player.Id == member.Id);

        private void ShowScoutingReport()
        {
            scoutPlayer.interactable = CanScoutListing();
            scoutPlayer.GetComponentInChildren<Text>(true).text = !scoutPlayer.interactable
                ? Localize("已无法考察", "Unavailable")
                : UseScoutingDesk() ? Localize("前往球探考察", "Open scouting") : Localize("查看资料与考察", "Profile and scouting");
            var report = league.Scouting.GetSpectatorReport(member.Id, date);
            string ability = LegacyOpeningScoutingView.Percent(report.Current);
            string potential = LegacyOpeningScoutingView.Percent(report.Potential);
            string value = report.FullKnowledge ? Money(league.ContractMarket.ListedPlayerValue(listing, date)) :
                Localize("完全了解后可见", "Requires full knowledge");
            reportDetails.text = Localize($"当前能力了解 {ability} · 潜力了解 {potential}\n身价 {value}",
                $"Ability known: {ability} · Potential known: {potential}\nMarket value: {value}");
            if (scoutPlayer.interactable)
                reportDetails.text += "\n" + (report.FullKnowledge ? Localize("已完全了解", "Fully scouted") :
                    LegacyOpeningScoutingView.InvestigationStatus(report.Remaining, report.Completed, league.Scouting.Duration));
        }

        private IEnumerable<Member> SquadResults()
        {
            var market = league.ContractMarket;
            var players = league.AllPlayerMembers.Where(player =>
                (!followedSquad || market.IsFollowed(player.Id)) &&
                (!useRenewalFilters || market.MatchesSquadFilters(player, date)));
            // Stable ties keep lineup order. The sort never changes starters or the offer owner.
            IEnumerable<Member> Sort<T>(Func<Member, T> key) =>
                squadDescending ? players.OrderByDescending(key) : players.OrderBy(key);
            return squadOrder switch
            {
                SquadOrder.Name => Sort(p => p.Draft.PlayerIdentity.Nickname),
                SquadOrder.Age => Sort(p => date.Year - p.Draft.PlayerIdentity.BirthDate.Year),
                SquadOrder.Position when IsFps => Sort(p => p.Draft.Positions[0]),
                SquadOrder.Position => Sort(p => Array.IndexOf(MobaPositions, p.Draft.Positions[0])),
                SquadOrder.Expiry => Sort(p => league.ContractAt(p, date).EndDate),
                SquadOrder.Nation => Sort(p => p.Draft.PlayerIdentity.Nation),
                SquadOrder.Styles => Sort(p => p.Draft.Development.Styles.Count),
                SquadOrder.Rating => Sort(p => p.Draft.GetOverallRating(league.RatingMagnification)),
                SquadOrder.Value => Sort(market.SquadPlayerValue),
                SquadOrder.Follow => Sort(p => market.IsFollowed(p.Id)),
                _ => players
            };
        }

        private void BuildSquadHeader()
        {
            // UITransfers / FreeMarket / TeamMember: reuse the title buttons and their arrow sprites.
            var title = Resources.Load<GameObject>("UI/Club/free_market_results").transform.Find("title");
            foreach (SquadOrder field in Enum.GetValues(typeof(SquadOrder)))
            {
                string source = field switch
                {
                    SquadOrder.Name => "id",
                    SquadOrder.Default or SquadOrder.Styles or SquadOrder.Expiry => "salary",
                    SquadOrder.Value => "fee",
                    _ => field.ToString().ToLowerInvariant()
                };
                int index = (int)field;
                float left = index % 5 * .2f, top = 1f - index / 5 * .5f;
                var rect = (RectTransform)UnityEngine.Object.Instantiate(title.Find(source), squadHeader, false);
                rect.name = "Sort Squad " + field;
                rect.anchorMin = new Vector2(left, top - .5f);
                rect.anchorMax = new Vector2(left + .2f, top);
                rect.offsetMin = new Vector2(11, 0);
                rect.offsetMax = new Vector2(-2, 0);
                var label = rect.GetComponent<Text>();
                label.font = font;
                label.resizeTextMinSize = 12;
                label.resizeTextMaxSize = 17;
                label.resizeTextForBestFit = true;
                var arrow = rect.Find("Image").GetComponent<Image>();
                arrow.raycastTarget = false;
                arrow.rectTransform.anchorMin = arrow.rectTransform.anchorMax = new Vector2(0, .5f);
                arrow.rectTransform.anchoredPosition = new Vector2(-5, 0);
                var button = rect.GetComponent<Button>();
                button.onClick.AddListener(() =>
                {
                    if (!renewing || !button.isActiveAndEnabled || !button.IsInteractable())
                        return;
                    squadDescending = field == squadOrder ? field != SquadOrder.Default && !squadDescending :
                        field is SquadOrder.Follow or SquadOrder.Rating or SquadOrder.Value;
                    squadOrder = field;
                    RefreshCandidates(DueContracts(), member != null);
                });
            }
        }

        private void RefreshSquadHeader()
        {
            string[] captions = English
                ? new[] { "Default", "Name", "Age", "Main role", "Expiry", "Nation", "Styles", "Rating", "Value", "Followed" }
                : new[] { "默认", "昵称", "年龄", "主位置", "到期日", "国家/地区", "风格数", "能力", "身价", "关注" };
            for (int i = 0; i < captions.Length; i++)
            {
                var cell = squadHeader.GetChild(i);
                bool selected = i == (int)squadOrder;
                var label = cell.GetComponent<Text>();
                label.text = captions[i];
                label.color = selected ? new Color(.08f, .83f, 1f) : new Color(.92f, .95f, 1f);
                var arrow = cell.Find("Image");
                arrow.gameObject.SetActive(selected && squadOrder != SquadOrder.Default);
                arrow.localEulerAngles = new Vector3(0, 0, squadDescending ? -90 : 90);
            }
        }

        private string SquadSortDetail(Member player)
        {
            var draft = player.Draft;
            var identity = draft.PlayerIdentity;
            return squadOrder switch
            {
                SquadOrder.Age => Localize($"{date.Year - identity.BirthDate.Year} 岁", $"Age {date.Year - identity.BirthDate.Year}"),
                SquadOrder.Position => Localize("主位置 ", "Main role: ") + PositionLabel(draft.Positions[0]),
                SquadOrder.Nation => league.IdentityEditConfig.DisplayNation(identity.Nation, identity.Nation),
                SquadOrder.Styles => Localize($"风格数 {draft.Development.Styles.Count}", $"Styles: {draft.Development.Styles.Count}"),
                SquadOrder.Rating => Localize("能力 ", "Rating: ") + $"{draft.GetOverallRating(league.RatingMagnification):0.0}",
                SquadOrder.Value => Localize("身价 ", "Value: ") + Money(league.ContractMarket.SquadPlayerValue(player)),
                _ => ""
            };
        }

        private void ClearFilteredRenewal()
        {
            bool cancelled = accepted;
            Select(null, null);
            if (cancelled)
                feedback.text = Localize("该选手已不在筛选结果中。续约确认已取消，未扣费。",
                    "The player no longer matches. Renewal confirmation cancelled. No fee charged.");
        }

        private void ApplySquadSearch(bool rules, bool onlyFollowed)
        {
            useRenewalFilters = rules;
            followedSquad = onlyFollowed;
            int index = Array.IndexOf(SquadResults().ToArray(), member);
            page = Math.Max(0, index) / PageSize;
            // Keep negotiated terms only while their owner is still in the results.
            if (index < 0)
                ClearFilteredRenewal();
            else
                Refresh();
        }

        private void ToggleSquadFollow(Member player)
        {
            if (!renewing || !league.AllPlayerMembers.Contains(player))
                return;
            bool followed = league.ContractMarket.ToggleFollow(player.Id);
            if (followedSquad && !followed && member == player)
                ClearFilteredRenewal();
            else
                RefreshCandidates(DueContracts());
            changed();
        }

        internal void SelectRenewalMember(Member player)
        {
            int index = Array.IndexOf(SquadResults().ToArray(), player);
            if (renewing && index < 0 && league.AllPlayerMembers.Contains(player))
            {
                useRenewalFilters = followedSquad = false;
                index = Array.IndexOf(SquadResults().ToArray(), player);
            }
            if (renewing && index >= 0)
            {
                page = index / PageSize;
                Select(player, null);
            }
        }

        internal void ReviewCurrentContract(Member player)
        {
            SelectRenewalMember(player);
            if (member == player && !viewingCurrent)
                ToggleContract();
        }

        private void ChangePage(int direction)
        {
            if (InMarketList && marketRows != null)
            {
                SetMarketOffset((page + direction) * PageSize * RowHeight);
                return;
            }
            page += direction;
            if (renewing)
                Refresh();
            else
                Select(null, null);
        }

        // Include blocked negotiations so the player can inspect the reason before expiry.
        private Member[] DueContracts() => SquadResults()
            .Select(player => (Player: player, Terms: league.ContractAt(player, date)))
            .Where(row => row.Terms.RenewalWindowStart <= date && date <= row.Terms.EndDate &&
                league.ContractMarket.PendingContract(row.Player, date) == null)
            .OrderBy(row => row.Terms.EndDate).ThenBy(row => row.Player.Id).Select(row => row.Player).ToArray();

        private void SelectNextDue()
        {
            if (!renewing || !nextDue.interactable)
                return;
            var due = DueContracts();
            if (due.Length > 0)
                SelectRenewalMember(due[(Array.IndexOf(due, member) + 1) % due.Length]);
        }

        private string StartingRole(int slot) => PositionLabel((IsFps ? LegacyStarterRoster.FpsSlots : LegacyStarterRoster.MobaSlots)[slot]);

        private void ToggleContract()
        {
            if (!renewing || member == null)
                return;
            viewingCurrent = !viewingCurrent;
            feedback.text = "";
            Refresh();
        }

        private string AssignedRole(Member player, int slot) =>
            StartingRole(slot) + LegacyOpeningFreeMarketView.RoleWarning(player.Draft, slot, IsFps);

        private string Assignment(Member player, int slot) =>
            $"{player.Draft.PlayerIdentity.Nickname} → {AssignedRole(player, slot)}";

        private void CloseLineupComparison() =>
            DismissComparison(ref lineupComparison, panel.GetComponent<CanvasGroup>());

        internal static void DismissComparison(ref RectTransform lineupComparison, CanvasGroup controls)
        {
            if (lineupComparison == null)
                return;
            var overlay = lineupComparison.gameObject;
            lineupComparison = null;
            overlay.SetActive(false);
            controls.interactable = controls.blocksRaycasts = true;
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(overlay);
            else
                UnityEngine.Object.DestroyImmediate(overlay);
        }

        internal static Button LineupButton(Font font, string key, Transform parent, string text, Action clicked,
            float left, float bottom, float right, float top)
        {
            var template = Resources.Load<GameObject>("UI/Club/free_market_results").transform.Find("Item/signbtn");
            var rect = (RectTransform)UnityEngine.Object.Instantiate(template, parent, false);
            rect.name = key;
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var highlight = (RectTransform)rect.Find("green");
            highlight.anchorMin = Vector2.zero;
            highlight.anchorMax = Vector2.one;
            highlight.offsetMin = highlight.offsetMax = Vector2.zero;
            var label = rect.Find("Text").GetComponent<Text>();
            label.font = font;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = 17;
            label.text = text;
            var button = rect.GetComponent<Button>();
            button.onClick.AddListener(() =>
            {
                if (button != null && button.isActiveAndEnabled && button.IsInteractable())
                    clicked();
            });
            return button;
        }

        private void CompareLineup(Member first, Member second, string caption, bool enabled, Action commit)
        {
            if (lineupComparison != null || !swaps.gameObject.activeInHierarchy)
                return;
            lineupComparison = OpenComparison(root, panel.GetComponent<CanvasGroup>(), font, league, date,
                first, second, caption, enabled, CloseLineupComparison, commit);
        }

        internal static RectTransform OpenComparison(RectTransform root, CanvasGroup controls, Font font,
            LegacyOpeningLeague league, DateTime date, Member first, Member second, string caption,
            bool enabled, Action closeComparison, Action commit)
        {
            var overlay = Rect("Renewal Comparison", root, 0, 0, 1, 1);
            Tint(overlay, new Color(.025f, .04f, .07f, .97f));
            controls.interactable = controls.blocksRaycasts = false;
            var cards = Rect("Lineup Profiles", overlay, 0, 0, 1, 1);
            var input = cards.gameObject.AddComponent<CanvasGroup>();
            LegacyOpeningMobaPickSelector pool = null;
            ShowCard(first, "First Lineup Profile", .34f);
            ShowCard(second, "Second Lineup Profile", .66f);
            MakeLabel(font, "Proposed Lineup", cards, caption, 22, .04f, .092f, .96f, .153f, TextAnchor.MiddleCenter);
            LineupButton(font, "Back To Substitutions", cards, Localize("返回阵容", "Back to lineup"),
                CloseCurrent, .24f, .018f, .47f, .086f);
            var confirm = LineupButton(font, "Apply Compared Lineup", cards, enabled ? Localize("确认调整", "Confirm change") :
                Localize("合同无效，无法调整", "No active contract"), () =>
            {
                if (overlay == null || !overlay.gameObject.activeInHierarchy || !enabled || !input.interactable)
                    return;
                CloseCurrent();
                commit();
            }, .53f, .018f, .76f, .086f);
            confirm.interactable = enabled;
            return overlay;

            void CloseCurrent()
            {
                if (cards != null && cards.gameObject.activeInHierarchy)
                    closeComparison();
            }

            void ShowCard(Member player, string name, float x)
            {
                var profile = LegacyOpeningFpsTacticManagerView.CreateProfile(cards, out var window);
                window.name = name;
                window.SetActive(true);
                var frame = (RectTransform)window.transform;
                frame.anchorMin = frame.anchorMax = new Vector2(x, .57f);
                frame.anchoredPosition = Vector2.zero;
                frame.localScale = Vector3.one * Mathf.Min(root.rect.width * .30f / frame.rect.width,
                    root.rect.height * .81f / frame.rect.height);
                BindCaptions(window)();
                var title = frame.Find("Title/Text").GetComponent<Text>();
                title.supportRichText = false;
                title.resizeTextMaxSize = title.fontSize;
                title.resizeTextMinSize = 12;
                title.resizeTextForBestFit = true;
                title.text = player.Draft.PlayerIdentity.Nickname;
                var close = frame.Find("Btn_Close");
                close.SetAsLastSibling();
                close.GetComponent<Button>().onClick.AddListener(CloseCurrent);
                profile.SetVisible(true);
                profile.SetClubAndLeague(league.PlayerClub, league.GetDomesticLeagueName(league.GetEnrolledLeagueId(date)),
                    league.IdentityEditConfig.Colors);
                profile.Show(player, league, LegacyOpeningCoachView.TrainingPositionName, date);
                profile.GetComponentInParent<ScrollRect>(true).verticalNormalizedPosition = 1f;
                if (league.GameType == LegacyOpeningConfig.Game.FPS)
                    return;
                var more = profile.GetComponentInChildren<LegacyOpeningHeroPool>(true).transform.Find("DetailBtn").GetComponent<Button>();
                more.interactable = true;
                more.onClick.AddListener(() =>
                {
                    if (!more.isActiveAndEnabled || !more.IsInteractable())
                        return;
                    if (pool == null)
                    {
                        pool = UnityEngine.Object.Instantiate(
                            Resources.Load<LegacyOpeningMobaPickSelector>("UI/Club/moba_pick_preferences"), overlay, false);
                        pool.name = "Lineup Hero Pool";
                        pool.GetComponent<Image>().raycastTarget = true;
                        pool.Closed += () => input.interactable = input.blocksRaycasts = true;
                    }
                    pool.InspectPool(league, player);
                    input.interactable = input.blocksRaycasts = false;
                });
            }
        }

        private void ShowSwaps()
        {
            if (!renewing || member == null || !adjustLineup.isActiveAndEnabled || !adjustLineup.interactable)
                return;
            if (swaps.gameObject.activeSelf)
            {
                feedback.text = "";
                Refresh();
                return;
            }
            signedTerms.gameObject.SetActive(false);
            details.gameObject.SetActive(false);
            swaps.gameObject.SetActive(true);
            feedback.text = Localize("点位置立即调整，点比较先看双方资料。合同不变。", "Select a role to swap now or compare players first. Contracts stay unchanged.");
            adjustLineup.GetComponentInChildren<Text>().text = Localize("取消调整", "Cancel changes");
            var selected = member;
            var starters = league.PlayerTeam.Members.ToArray();
            int currentSlot = Array.IndexOf(starters, selected);
            int row = 0;
            void AddOption(string key, Member first, Member second, string caption, bool enabled, Func<bool> apply)
            {
                // At most four other starters and five reserves.
                float top = 1f - row++ / 9f;
                void Commit()
                {
                    if (member != selected || lineupComparison != null || !swaps.gameObject.activeInHierarchy)
                        return;
                    bool applied = enabled && apply();
                    // Keep an open negotiation independent of today's actual positions.
                    Refresh();
                    if (!applied)
                    {
                        feedback.text = league.MobaLineupLocked ? Localize("本局阵容已锁定，赛后可换人。", "Lineup locked until this game ends.") :
                            Localize("换人未完成，请重新选择队员。", "Substitution failed. Select the player again.");
                        return;
                    }
                    feedback.text = Localize($"阵容已更新。{caption}。合同不变。", $"Lineup updated. {caption}. Contracts unchanged.");
                    if (league.TeamRelations.PromisedPlayingTime(selected.Id))
                        feedback.text += Localize("\n换人不会改变上月出场记录，续约仍需兑现承诺。",
                            "\nThis change does not affect last month's starts. Renewal remains on hold.");
                    changed();
                }
                var option = Button(key, swaps, caption, Commit, 0, top - 0.102f, .833f, top);
                option.interactable = enabled;
                LineupButton(font, "Compare " + key, swaps, Localize("比较", "Compare"),
                    () => CompareLineup(first, second, caption, enabled, Commit), .84f, top - .102f, 1, top);
            }

            if (currentSlot >= 0)
            {
                for (int i = 0; i < starters.Length; i++)
                {
                    if (i == currentSlot)
                        continue;
                    int target = i;
                    var other = starters[target];
                    string caption = Assignment(selected, target) + "  ·  " + Assignment(other, currentSlot);
                    AddOption("Renewal Exchange " + target, selected, other, caption, league.SalaryOn(selected, date) > 0 && league.SalaryOn(other, date) > 0, () =>
                    {
                        var live = league.PlayerTeam.Members;
                        if (league.Stage != LegacyOpeningLeague.OpeningStage.Confirmed || league.MobaLineupLocked ||
                            live.ElementAtOrDefault(currentSlot) != selected || live.ElementAtOrDefault(target) != other ||
                            league.SalaryOn(selected, date) <= 0 || league.SalaryOn(other, date) <= 0)
                            return false;
                        league.ExchangeMobaStarters(currentSlot, target);
                        return true;
                    });
                }
            }

            var options = currentSlot < 0 ? starters : league.Reserves.ToArray();
            for (int i = 0; i < options.Length; i++)
            {
                int slot = currentSlot < 0 ? i : currentSlot;
                var incoming = currentSlot < 0 ? selected : options[i];
                var outgoing = starters[slot];
                string caption = Assignment(incoming, slot) + "  ·  " + outgoing.Draft.PlayerIdentity.Nickname + Localize(" → 替补", " → Bench");
                AddOption("Renewal Swap " + i, incoming, outgoing, caption, league.SalaryOn(incoming, date) > 0, () =>
                    league.PlayerTeam.Members.ElementAtOrDefault(slot) == outgoing && league.Reserves.Contains(incoming) &&
                    league.SalaryOn(incoming, date) > 0 && league.TryStartReserve(incoming, slot));
            }
        }

        private void Select(Member player, Listing row, Member signing = null)
        {
            CloseRenewalContract();
            purchasedPlayer = signing;
            member = player;
            listing = row;
            purchaseSlot = -1;
            displacedStarter = null;
            viewingCurrent = renewing && player != null && (lineupOnly ||
                date < league.ContractAt(player, date).RenewalWindowStart && league.ContractMarket.PendingContract(player, date) == null);
            starter = player != null && league.PlayerTeam.Members.Contains(player);
            accepted = false;
            Array.Clear(choice, 0, choice.Length);
            if (renewing && player != null && (league.ContractMarket.PausedRenewal(player, date)?.Offer ??
                league.ContractMarket.LastRefusal(player, date)) is { } previousOffer)
            {
                starter = previousOffer.Starter;
                for (int i = 0; i < choice.Length; i++)
                    choice[i] = previousOffer.Option(i + 1);
            }
            feedback.text = "";
            Refresh();
        }

        private void ToggleListedFollow(Listing row)
        {
            var market = league.ContractMarket;
            if (!market.CurrentOffer(row, date))
            {
                scoutedListing = null;
                Select(null, null);
                feedback.text = OfferUnavailable(row);
                return;
            }
            ToggleMarketFollow(row.Player.Id, row);
        }

        private void ToggleMarketFollow(int id, Listing row = null)
        {
            bool followed = league.ContractMarket.ToggleFollow(id);
            // Keep the quote, planned position and receipt unless the selected row disappears.
            if (followedOnly && !followed && (listing == row || (listing == null && purchasedPlayer == null)))
                Select(null, null);
            else
                RefreshCandidates(Array.Empty<Member>(), (followedOnly || order == ListingOrder.Follow) && listing != null);
            changed();
        }

        private void BuildSortHeader(Sprite arrow)
        {
            foreach (ListingOrder field in Enum.GetValues(typeof(ListingOrder)))
            {
                int index = (int)field;
                float left = index % 5 * .2f, top = 1f - index / 5 * .5f;
                var button = Button("Sort Listings " + field, sortHeader, "", () => SortOffers(field),
                    left, top - .46f, left + .194f, top);
                var icon = Rect("Direction", button.transform, .80f, .26f, .98f, .74f).gameObject.AddComponent<Image>();
                icon.sprite = arrow;
                icon.preserveAspect = true;
                icon.raycastTarget = false;
            }
        }

        private void RefreshSortHeader()
        {
            bool visible = !renewing && scoutedListing == null;
            sortHeader.gameObject.SetActive(visible);
            squadHeader.gameObject.SetActive(renewing);
            entries.anchorMax = new Vector2(.41f, renewing ? .70f : visible ? .755f : .88f);
            if (!visible)
                return;
            string[] captions = English
                ? new[] { "Default", "Name", "Age", "Role", "Club", "Nation", "Styles", "Ability", "Value", "Followed" }
                : new[] { "默认", "昵称", "年龄", "位置", "俱乐部", "国家/地区", "风格数", "能力", "身价", "关注" };
            for (int i = 0; i < captions.Length; i++)
            {
                var button = sortHeader.GetChild(i).GetComponent<Button>();
                bool selected = i == (int)order;
                bool directional = selected && order != ListingOrder.Default;
                button.image.color = selected ? new Color(.18f, .38f, .53f) : new Color(.16f, .23f, .34f);
                var arrow = button.transform.Find("Direction").GetComponent<Image>();
                arrow.gameObject.SetActive(directional && arrow.sprite != null);
                arrow.rectTransform.localRotation = Quaternion.Euler(0, 0, descending ? -90 : 90);
                var label = button.GetComponentInChildren<Text>(true);
                label.rectTransform.anchorMax = new Vector2(arrow.gameObject.activeSelf ? .79f : .98f, 1);
                label.text = captions[i] + (directional && arrow.sprite == null ? (descending ? " ↓" : " ↑") : "");
            }
        }

        private bool SquadTargetMet => league.ContractMarket.SatisfiesTeammateClaim(squadRequester, squadClaim, date);

        private bool KnownRating(Listing row) => league.Scouting.GetSpectatorReport(row.Player.Id, date).FullKnowledge;

        private string SquadQuote(Listing row, long cash)
        {
            string rating = KnownRating(row) ? Localize("星级达标", "Rating meets the target") :
                Localize("星级未确认，转会后可能仍未达标。", "Rating unconfirmed. This signing may fall short.");
            if (!squadRenewalFee.HasValue)
                return rating;
            long fee = squadRenewalFee.Value;
            long total = cash + fee;
            return rating + Localize($"\n续约时另付 {Money(fee)} · 两笔合计 {Money(total)}",
                $"\nDue separately on renewal: {Money(fee)} · Both fees: {Money(total)}") +
                (total > league.Balance ? Localize($" · 还差 {Money(total - league.Balance)}",
                    $" · Short by {Money(total - league.Balance)}") : "");
        }

        private IEnumerable<Listing> MarketOffers()
        {
            var market = league.ContractMarket;
            // DirectOffers excludes every live listing. Keep both quote objects intact for CurrentOffer.
            if (followedOnly || includeUnlisted)
                return market.AllListings(date).Concat(market.DirectOffers(date));
            return directOffers ? market.DirectOffers(date) : market.Listings(date);
        }

        private IEnumerable<Listing> FilteredListings()
        {
            var market = league.ContractMarket;
            if (scoutedListing != null)
                return market.CurrentOffer(scoutedListing, date) ? new[] { scoutedListing } : Array.Empty<Listing>();
            var available = MarketOffers();
            IEnumerable<Listing> filtered;
            if (squadRequester != null)
            {
                if (SquadTargetMet)
                    return Enumerable.Empty<Listing>();
                string role = market.TeammateProgress(squadClaim).Role;
                // The request picker is for immediate signings. No hidden rating may be
                // inferred from inclusion, but the seller's public league rule applies.
                var eligibleTiers = new Dictionary<int, bool>();
                bool CanApproach(Listing row)
                {
                    if (!eligibleTiers.TryGetValue(row.SellerLevel, out bool eligible))
                        eligibleTiers[row.SellerLevel] = eligible = market.MeetsTransferRequirement(row, date);
                    return eligible;
                }
                filtered = available.Where(row => row.Player.Draft.Positions[0] == role && CanApproach(row) &&
                    (!KnownRating(row) || market.ListedTeammateQualifies(row, date, squadClaim)));
            }
            else
                filtered = available.Where(row => (!followedOnly || market.IsFollowed(row.Player.Id)) &&
                    market.MatchesFilters(row, date));
            return filtered;
        }

        // Own players and free agents share the original list, but neither has a seller quote.
        private IEnumerable<MarketRow> MarketRows()
        {
            foreach (var offer in FilteredListings())
                yield return new MarketRow(offer.Player, offer);
            if (!InMarketList || !CombinedList)
                yield break;

            var market = league.ContractMarket;
            // A closed window removes offers, not registered players or their scouting reports.
            if (!market.WindowOpen(date))
                foreach (var (team, division) in league.DirectTransferSellers(date))
                    foreach (var player in team.Members)
                        if ((!followedOnly || market.IsFollowed(player.Id)) && market.MatchesRivalFilters(player, division, date))
                            yield return new MarketRow(player, team, division);
            foreach (var player in league.AllPlayerMembers)
                if ((!followedOnly || market.IsFollowed(player.Id)) && market.MatchesSquadFilters(player, date))
                    yield return new MarketRow(player);
            foreach (var agent in league.Recruitment.Market(date))
            {
                int id = league.RecruitedMemberId(agent.Sequence);
                if ((!followedOnly || market.IsFollowed(id)) && market.MatchesFreeAgentFilters(agent, date))
                    yield return new MarketRow(agent, id);
            }
        }

        private IEnumerable<MarketRow> SortedRows()
        {
            var rows = MarketRows();
            IEnumerable<MarketRow> Sort<T>(Func<MarketRow, T> key) =>
                descending ? rows.OrderByDescending(key) : rows.OrderBy(key);
            // UITransferMarket's potential header compares known current ability, not potential.
            float Ability(MarketRow row) => MarketKnowledge(row).Current <= 0 ? float.NegativeInfinity :
                MarketDraft(row).GetOverallRating(MarketRating(row));
            return order switch
            {
                ListingOrder.Name => Sort(row => row.Draft.PlayerIdentity.Nickname),
                ListingOrder.Age => Sort(row => date.Year - row.Draft.PlayerIdentity.BirthDate.Year),
                ListingOrder.Position when IsFps => Sort(row => row.Draft.Positions[0]),
                ListingOrder.Position => Sort(row => Array.IndexOf(MobaPositions, row.Draft.Positions[0])),
                ListingOrder.Club => Sort(row => MarketClub(row)?.Name ?? ""),
                ListingOrder.Nation => Sort(row => row.Draft.PlayerIdentity.Nation),
                ListingOrder.Styles => Sort(row => row.Draft.Development.Styles.Count),
                ListingOrder.Ability => Sort(Ability),
                ListingOrder.Value => Sort(row => MarketValue(row) ?? 0L),
                ListingOrder.Follow => Sort(row => league.ContractMarket.IsFollowed(row.Id)),
                _ => rows
            };
        }

        private string SortDetail(Listing row)
        {
            var draft = row.Player.Draft;
            var identity = draft.PlayerIdentity;
            return order switch
            {
                ListingOrder.Age => Localize($"{date.Year - identity.BirthDate.Year} 岁", $"Age {date.Year - identity.BirthDate.Year}"),
                ListingOrder.Position => PositionLabel(draft.Positions[0]),
                ListingOrder.Nation => league.IdentityEditConfig.DisplayNation(identity.Nation, identity.Nation),
                ListingOrder.Styles => Localize($"风格数 {draft.Development.Styles.Count}", $"Styles: {draft.Development.Styles.Count}"),
                ListingOrder.Value => league.Scouting.GetSpectatorReport(row.Player.Id, date).FullKnowledge
                    ? Money(league.ContractMarket.ListedPlayerValue(row, date)) : Localize("身价未知", "Value unknown"),
                ListingOrder.Ability => Localize("能力了解 ", "Ability known: ") +
                    LegacyOpeningScoutingView.Percent(league.Scouting.GetSpectatorReport(row.Player.Id, date).Current),
                _ => ""
            };
        }

        private int RefreshCandidates(Member[] due, bool locateSelection = false)
        {
            var market = league.ContractMarket;
            var rows = renewing
                ? SquadResults().Select(player => new MarketRow(player)).ToArray()
                : SortedRows().ToArray();
            renewalSearch.gameObject.SetActive(renewing);
            renewalReset.gameObject.SetActive(renewing);
            if (renewing)
            {
                RefreshSquadHeader();
                renewalSearch.GetComponentInChildren<Text>(true).text = followedSquad
                    ? Localize($"已关注 · 筛选（{rows.Length}）", $"Followed · Filter ({rows.Length})")
                    : Localize($"筛选本队（{rows.Length}）", $"Filter squad ({rows.Length})");
                renewalReset.GetComponentInChildren<Text>(true).text = Localize("显示全部", "Show all");
                renewalReset.interactable = useRenewalFilters || followedSquad;
            }
            RefreshSortHeader();
            if (locateSelection)
                page = Math.Max(0, Array.FindIndex(rows, row => renewing ? row.Player == member : listing != null && row.Listing == listing)) / PageSize;
            int totalPages = Math.Max(1, (rows.Length + PageSize - 1) / PageSize);
            page = Math.Clamp(page, 0, totalPages - 1);
            previous.interactable = page > 0;
            next.interactable = page + 1 < totalPages;
            pages.text = $"{page + 1} / {totalPages}";
            filterStatus.text = market.WindowOpen(date) || InMarketList && CombinedList ? Localize($"符合条件 {rows.Length} 人", $"Players found: {rows.Length}") : "";
            filterButton.gameObject.SetActive(!renewing && scoutedListing == null && squadRequester == null);
            followFilter.gameObject.SetActive(!renewing && scoutedListing == null && squadRequester == null);
            followFilter.GetComponentInChildren<Text>(true).text = followedOnly
                ? Localize("清除关注筛选", "Clear follow filter") : Localize("已关注选手", "Followed players");
            followFilter.transform.Find("Background/Checkmark").gameObject.SetActive(followedOnly);
            filterStatus.rectTransform.anchorMax = new Vector2(scoutedListing == null && squadRequester == null ? .235f : .41f, .056f);
            if (squadRequester != null && market.WindowOpen(date))
                filterStatus.text = Localize($"主位置候选 {rows.Length} 人 · 未套用市场筛选", $"Candidates by role: {rows.Length} · Market filters off");
            if (scoutedListing != null)
                filterStatus.text = Localize("球探选定 · 未套用筛选", "Scouted player · Filters not applied");
            Clear(entries);
            DisplayMarket(InMarketList);
            if (InMarketList)
            {
                DrawMarket(rows);
                return rows.Length;
            }
            var starters = renewing ? league.PlayerTeam.Members.ToArray() : null;
            // Give smaller squads room for both the contract status and the active sort value.
            float step = renewing ? 1f / Math.Clamp(rows.Length, 7, PageSize) : 1f / PageSize;
            int i = 0;
            foreach (var row in rows.Skip(page * PageSize).Take(PageSize))
            {
                int rowIndex = i++;
                float top = 1f - rowIndex * step;
                float bottom = top - step + .008f;
                int cost = renewing ? 0 : market.CupPointsFor(row.Listing, date);
                string end = renewing ? FormatDate(league.ContractAt(row.Player, date).EndDate) : "";
                string source = renewing
                    ? Localize($" · {end} 到期", $" · Ends {end}")
                    : $" · {row.Listing.Seller.Name} · {cost} {Localize("分", cost == 1 ? "pt" : "pts")}";
                if (row.Listing?.Direct == true)
                    source = " · " + row.Listing.Division.LeagueAbbreviation + source;
                if (row.Listing?.Direct == true && !followedOnly)
                    source += league.GetAiRosterOn(row.Listing.Seller, date).Members.Take(LegacyOpeningMobaTactics.StarterCount)
                        .Contains(row.Player) ? Localize(" · 首发", " · Starter") : Localize(" · 替补", " · Bench");
                if (followedOnly)
                    source += row.Listing.Direct ? Localize(" · 未挂牌", " · Unlisted") : Localize(" · 挂牌", " · Listed");
                if (renewing)
                {
                    int slot = Array.IndexOf(starters, row.Player);
                    source = " · " + (slot >= 0 ? StartingRole(slot) : Localize("替补", "Bench")) + source;
                }
                if (renewing && league.ActiveListing(row.Player.Id) is { } posted)
                    source += posted.buyerId != 0 ? Localize(" · 待交割", " · Sale pending") : Localize(" · 已挂牌", " · Listed");
                if (renewing && market.PendingContract(row.Player, date) != null)
                    source += Localize(" · 已续约", " · Renewed");
                else if (due.Contains(row.Player))
                    source += Localize(" · 待续约", " · Due");
                if (sortHeader.gameObject.activeSelf && SortDetail(row.Listing) is { Length: > 0 } detail)
                    source += " · " + detail;
                if (renewing && SquadSortDetail(row.Player) is { Length: > 0 } squadDetail)
                    source += " · " + squadDetail;
                if (squadRequester != null)
                    source += KnownRating(row.Listing) ? Localize(" · 达标", " · Meets target") : Localize(" · 星级待核", " · Unconfirmed");
                bool concern = renewing && due.Contains(row.Player) && league.TeamRelations.HasDiscontent(row.Player.Id);
                var button = renewing ? SquadCandidate(row.Player, source, bottom, top, concern) :
                    Button("Contract Candidate", entries, row.Player.Draft.PlayerIdentity.Nickname + source,
                        () => OpenCandidate(row.Player, row.Listing), 0, bottom, .745f, top);
                var follow = Button(renewing ? "Follow Squad Player" : "Follow Listed Player", entries, "", () =>
                {
                    if (renewing) ToggleSquadFollow(row.Player);
                    else ToggleListedFollow(row.Listing);
                }, .755f, bottom, 1, top);
                LegacyOpeningHomeView.StyleMarketFollow(follow, market.IsFollowed(row.Player.Id));
                button.image.color = ListingRowColor(rowIndex, renewing ? member == row.Player : listing == row.Listing);
                if (concern)
                {
                    var state = league.GetPlayerCardEmotion(row.Player.Id);
                    var icon = Rect("Renewal Concern Icon", button.transform, .015f, .15f, .10f, .85f)
                        .gameObject.AddComponent<Image>();
                    icon.sprite = LegacyOpeningPlayerCardArt.EmotionIcon(state.Mood, state.Discontent, state.Angry);
                    icon.preserveAspect = true;
                    icon.raycastTarget = false;
                    button.GetComponentInChildren<Text>(true).rectTransform.anchorMin = new Vector2(.11f, 0);
                }
            }
            return rows.Length;
        }

        private void Refresh()
        {
            CloseLineupComparison();
            var market = league.ContractMarket;
            swaps.gameObject.SetActive(false);
            Clear(swaps);
            details.gameObject.SetActive(true);
            RefreshAgreementFace();
            signedTerms.gameObject.SetActive(false);
            adjustLineup.gameObject.SetActive(false);
            findTeammate.gameObject.SetActive(false);
            discussConcern.gameObject.SetActive(false);
            viewRelations.gameObject.SetActive(false);
            planAppearances.gameObject.SetActive(false);
            budget.Close();
            budgetButton.gameObject.SetActive(false);
            nextDue.gameObject.SetActive(renewing && !lineupOnly);
            toggleContract.gameObject.SetActive(renewing && !lineupOnly && member != null);
            var due = renewing ? DueContracts() : Array.Empty<Member>();
            if (renewing)
            {
                nextDue.GetComponentInChildren<Text>(true).text = Localize($"待续约（{due.Length}）", $"Due ({due.Length})");
                nextDue.interactable = due.Any(player => player != member);
            }
            heading.text = lineupOnly ? Localize("本队 · 当前阵容", "Current lineup") :
                renewing ? Localize("俱乐部合同 · 续约", "Contract renewals") :
                market.WindowCloses(date) is { } closing
                    ? Localize($"转会中心 · 挂牌转会  {FormatDate(closing)} 截止", $"Listed transfers · Closes {FormatDate(closing)}")
                    : Localize("转会中心 · 挂牌转会", "Listed transfers");
            if (followedOnly)
                heading.text = market.WindowCloses(date) is { } until
                    ? Localize($"已关注的选手 · {FormatDate(until)} 截止", $"Followed players · Closes {FormatDate(until)}")
                    : Localize("已关注的选手", "Followed players");
            else if (directOffers)
                heading.text = market.WindowCloses(date) is { } end
                    ? Localize($"未挂牌转会 · {FormatDate(end)} 截止", $"Unlisted players · Closes {FormatDate(end)}")
                    : Localize("未挂牌转会", "Unlisted players");
            heading.rectTransform.anchorMax = new Vector2(renewing ? 0.35f : 0.69f, 0.985f);
            int resultCount = RefreshCandidates(due, listing != null);
            if (squadRequester != null)
            {
                var target = market.TeammateProgress(squadClaim);
                string name = squadRequester.Draft.PlayerIdentity.Nickname;
                string position = PositionLabel(target.Role);
                heading.fontSize = heading.resizeTextMaxSize = 21;
                heading.text += Localize($"\n{name} · 主位置 {position} · 至少 {target.Stars} 星 · 已有 {target.Have}/{target.Required} 人",
                    $"\n{name} · Primary role: {position} · Min. stars: {target.Stars} · Players: {target.Have}/{target.Required}");
            }

            startPurchase.gameObject.SetActive(false);
            compareListed.gameObject.SetActive(!renewing && member != null);
            compareListed.GetComponentInChildren<Text>(true).text = Localize("资料与对比", "View & compare");
            reportDetails.gameObject.SetActive(!renewing && member != null);
            scoutPlayer.gameObject.SetActive(!renewing && member != null);
            planPurchase.gameObject.SetActive(!renewing && member != null && !league.NeedsStartingPlayers);
            RefreshListing();
            offer.gameObject.SetActive(renewing && !lineupOnly && member != null);
            reviewPurchase.gameObject.SetActive(!renewing && listing != null);
            reviewPurchase.GetComponentInChildren<Text>(true).text = Localize("核对合同与费用", "Review terms and fees");
            clauses.gameObject.SetActive(renewing && member != null);
            confirm.gameObject.SetActive(!lineupOnly && member != null);
            confirm.GetComponentInChildren<Text>(true).text = renewing ? Localize("确认续约", "Renew") : Localize("确认带合同转会", "Confirm transfer");
            if (member == null)
            {
                costs.text = "";
                details.text = !renewing && !market.WindowOpen(date) ? Localize("当前处于转会窗外。", "The transfer window is closed.") :
                    renewing ? Localize("选择队员查看合同。点击「待续约」按到期日逐人查看 90 天内到期的未续合同。",
                        "Select a player or click Due to review contracts expiring within 90 days, earliest first.") : Localize($"可用杯赛积分 {league.CupPoints}\n选择挂牌选手查看原合同与转会费用。",
                        $"Cup points: {league.CupPoints}\nChoose a player to see contract terms and transfer costs.");
                if (lineupOnly)
                    details.text = Localize("选择队员查看现合同或调整阵容。", "Select a player to check their contract or adjust the lineup.");
                if (renewing && resultCount == 0)
                    details.text = Localize("本队无人符合条件。请调整筛选或点击「显示全部」。",
                        "No squad members match. Change the filters or select Show all.");
                if (directOffers && market.WindowOpen(date))
                    details.text = resultCount == 0
                        ? Localize("没有符合条件的未挂牌选手。请调整筛选或查看挂牌转会。",
                            "No unlisted rivals match. Change the filters or check Listed players.")
                        : Localize($"可用杯赛积分 {league.CupPoints}\n按联赛筛选首发或替补。基础转会费为身价的 20%，另需杯赛积分。签入前须满足联赛要求。",
                            $"Cup points: {league.CupPoints}\nFilter starters and reserves by league. The base fee is 20% of market value, plus cup points. Check the league requirement before signing.");
                if (followedOnly)
                    details.text = !market.WindowOpen(date)
                        ? Localize("转会窗口已关闭。仍可查看资料、考察选手或协商自由选手的合同。",
                            "The window is closed. You can still view profiles, scout players and negotiate with free agents.")
                        : resultCount == 0
                            ? Localize("暂无符合条件的关注报价。可点击「清除关注筛选」或调整其他筛选。",
                                "No matching offers for followed players. Select Clear follow filter or change the other filters.")
                            : Localize($"可用杯赛积分 {league.CupPoints}\n包含挂牌和未挂牌选手。请选择选手核对合同与费用。",
                                $"Cup points: {league.CupPoints}\nIncludes listed and unlisted players. Select a player to review terms and fees.");
                if (!renewing && squadRequester == null && scoutedListing == null && !CombinedList && market.FreeAgentsOnly)
                    details.text = Localize("筛选已限定为自由选手。请前往自由市场查看，或重置条件后查找在约选手。",
                        "Only free agents match the contract filter. Go to Free agents or reset filters to find players under contract.");
                if (squadRequester != null && market.WindowOpen(date))
                    details.text = SquadTargetMet ? Localize("已满足此项要求。", "Requirement met.") :
                        resultCount == 0 ? Localize("此页暂无符合位置和联赛要求的人选，可切换市场。", "No matches for this role and league requirement. Try another tab.") :
                        Localize("按主位置和联赛要求列出候选。星级待核的选手可能不达标。\n点选选手查看资料、原合同与转会费用。",
                            "Candidates match the role and league requirement. Unconfirmed ratings may fall short.\nSelect a player to review the profile, contract and fees.");
                return;
            }

            var current = renewing ? league.ContractAt(member, date) : listing.Contract;
            string role = renewing ? PositionLabel(member.Draft.Positions[0]) :
                string.Join(Localize("、", ", "), member.Draft.Positions.Select(PositionLabel));
            string contract = Localize($"现合同 {FormatDate(current.StartDate)} 至 {FormatDate(current.EndDate)}，月薪 {Money(current.MonthlySalary)}",
                $"{FormatDate(current.StartDate)} – {FormatDate(current.EndDate)} · {Money(current.MonthlySalary)}/month");
            details.text = renewing ? $"{member.Draft.PlayerIdentity.Nickname}  ·  {role}\n{contract}" :
                $"{member.Draft.PlayerIdentity.Nickname}  ·  {date.Year - member.Draft.PlayerIdentity.BirthDate.Year} {Localize("岁", "years old")} · {listing.Division.LeagueDisplayName}\n{role} · {ListedOrigin()}\n{contract}";
            if (!renewing)
            {
                ShowScoutingReport();
                int points = market.CupPointsFor(listing, date);
                var fee = market.FeeFor(listing, date);
                quotedCash = fee.Cash;
                quotedPoints = points;
                planPurchase.interactable = CanStartPurchase();
                planPurchase.GetComponentInChildren<Text>(true).text = league.MobaLineupLocked ? Localize("阵容已锁定", "Lineup locked") :
                    !market.MeetsTransferRequirement(listing, date) ? Localize("联赛要求未满足", "League requirement unmet") :
                    !planPurchase.interactable ? Localize("合同不可用", "Contract unavailable") :
                    purchaseSlot < 0 ? Localize("预选首发位置", "Pick starting slot") : Localize("更改去向", "Change placement");
                if (purchaseSlot >= 0)
                    confirm.GetComponentInChildren<Text>(true).text = Localize("确认转会并首发", "Sign and start");
                string placement = PurchasePlacement();
                costs.text = Localize($"{listing.Seller.Name} · 保留原合同 · {placement}\n转会费 {Money(fee.Cash)} · 余额 {Money(league.Balance)}\n杯赛积分 · 需 {points} · 现有 {league.CupPoints}",
                    $"{listing.Seller.Name} · Keeps contract · {placement}\nTransfer fee {Money(fee.Cash)} · Balance {Money(league.Balance)}\nCup points required: {points} · Available: {league.CupPoints}");
                string blocked = market.TransferBlock(listing, date);
                if (PlacementChanged())
                    blocked = Localize("阵容或合同已变，未扣费。请重新选择去向。",
                        "Lineup or contract changed. No charge. Choose a placement again.");
                confirm.interactable = blocked.Length == 0;
                feedback.text = blocked;
                if (points > league.CupPoints)
                {
                    int missing = points - league.CupPoints;
                    feedback.text += Localize($"\n还差 {missing} 杯赛积分。", missing == 1 ?
                        "\nYou need 1 more cup point." : $"\nYou need {missing} more cup points.");
                }
                if (!fee.HasCash(league.Balance) && league.Balance == fee.Cash)
                    feedback.text += Localize("\n资金校验使用取整前的转会费。", "\nThe balance check uses the unrounded fee.");
                if (squadRequester != null)
                    feedback.text += (feedback.text.Length == 0 ? "" : "\n") + SquadQuote(listing, fee.Cash);
                return;
            }

            RefreshRenewal(market, current);
        }

        private bool ConcernBlocksOffer => renewing && member != null && league.TeamRelations.HasDiscontent(member.Id);

        internal void RefreshAfterConcern()
        {
            if (!renewing || !viewRelations.gameObject.activeInHierarchy || member == null ||
                !league.AllPlayerMembers.Contains(member))
                return;
            root.SetAsLastSibling();
            accepted = false;
            feedback.text = Localize("请核对合同条款后报价。", "Review the terms before submitting an offer.");
            Refresh();
        }

        private void RefreshRenewal(LegacyOpeningContractMarket market, LegacyOpeningContracts.Terms current)
        {
            int actualSlot = Array.IndexOf(league.PlayerTeam.Members.ToArray(), member);
            string actual = actualSlot < 0 ? Localize("替补", "Bench") : Localize("首发", "Starter") + " · " + AssignedRole(member, actualSlot);
            details.text += Localize($"\n当前阵容 · {actual}", $"\nCurrent lineup · {actual}");
            if (league.ActiveListing(member.Id) is { buyerId: not 0 } salePending)
            {
                string transferDay = FormatDate(new DateTime(salePending.offerTicks).AddDays(1));
                details.text += Localize($"\n{transferDay} 自动交割，续约不会撤销挂牌。",
                    $"\nTransfer on {transferDay}. Renewal does not cancel the sale.");
            }
            string reason = market.RenewalBlock(member, date);
            var pending = market.PendingContract(member, date);
            if (!lineupOnly && pending == null && date >= current.RenewalWindowStart && date <= current.EndDate && ConcernBlocksOffer)
            {
                accepted = false;
                var dialogue = league.TeamRelations.RenewalDialogueFor(member.Id);
                discussConcern.gameObject.SetActive(dialogue.HasValue && DiscussConcernRequested != null);
                discussConcern.GetComponentInChildren<Text>(true).text = dialogue?.Kind switch
                {
                    LegacyOpeningTeamRelations.Concern.Teammate => Localize("谈阵容要求", "Discuss the squad"),
                    LegacyOpeningTeamRelations.Concern.Appearance => Localize("谈出场机会", "Discuss playing time"),
                    _ => Localize("谈薪资", "Discuss salary")
                };
                viewRelations.gameObject.SetActive(RelationsRequested != null);
                bool plan = !viewingCurrent && league.TeamRelations.PromisedPlayingTime(member.Id);
                bool split = plan && discussConcern.gameObject.activeSelf;
                void Place(Button button, float left, float right)
                {
                    var area = (RectTransform)button.transform;
                    area.anchorMin = new Vector2(left, .005f);
                    area.anchorMax = new Vector2(right, .052f);
                }
                Place(discussConcern, .44f, split ? .603f : .68f);
                Place(planAppearances, split ? .614f : .44f, split ? .777f : .68f);
                Place(viewRelations, split ? .788f : .705f, .975f);
                viewRelations.GetComponentInChildren<Text>(true).text = split ? Localize("队内关系", "Team relationships") :
                    Localize("队内关系与团建", "Relationships & activities");
                planAppearances.gameObject.SetActive(plan);
                if (plan)
                    SetLineupAction(planAppearances, actualSlot);
                string promise = league.TeamRelations.RenewalPromise(member, date);
                if (promise.Length > 0)
                    reason += "\n" + promise;
            }
            toggleContract.GetComponentInChildren<Text>(true).text = !viewingCurrent ? Localize("查看现合同", "Current contract") :
                pending != null ? Localize("查看新合同", "New contract") : Localize("续约报价", "Renewal offer");
            if (viewingCurrent || pending != null)
            {
                var terms = viewingCurrent ? current : pending.Value;
                string title = viewingCurrent ? Localize("现合同", "Current contract") : Localize("新合同", "New contract");
                string promise = terms.IsStarting ? Localize("首发", "Starter") : Localize("替补", "Bench");
                signedTerms.text = Localize(
                    $"{title} {FormatDate(terms.StartDate)} 至 {FormatDate(terms.EndDate)}\n阵容承诺 · {promise}（不会自动换人）\n月薪 {Money(terms.MonthlySalary)} · 胜场奖金 {Money(terms.MatchBonus)}\n联赛冠军奖 {Money(terms.SeasonBonus)} · 违约金 {Money(terms.Penalty)}",
                    $"{title} {FormatDate(terms.StartDate)} – {FormatDate(terms.EndDate)}\nPromised role · {promise} (no automatic substitutions)\nSalary {Money(terms.MonthlySalary)}/month · Win bonus {Money(terms.MatchBonus)}\nLeague title bonus {Money(terms.SeasonBonus)} · Release fee {Money(terms.Penalty)}");
                signedTerms.gameObject.SetActive(true);
                costs.text = Localize($"余额 {Money(league.Balance)}", $"Balance {Money(league.Balance)}");
                if (pending is { } nextTerms)
                {
                    var payrollStart = nextTerms.PayrollStartAfter(current);
                    costs.text += Localize($"\n自 {FormatDate(payrollStart)} 起按新月薪结算", $"\nNew salary applies from {FormatDate(payrollStart)}");
                }
                adjustLineup.gameObject.SetActive(true);
                SetLineupAction(adjustLineup, actualSlot);
                clauses.gameObject.SetActive(false);
                if (lineupOnly)
                {
                    offer.interactable = confirm.interactable = false;
                    feedback.text = Localize("换人不改变合同，也不收取费用。", "Lineup changes are free and keep existing contracts.");
                    return;
                }
                if (viewingCurrent && reason.Length == 0)
                    reason = accepted ? Localize("报价已接受，返回「续约报价」确认签约。", "Offer accepted. Return to Renewal offer to confirm.") :
                        Localize("点击「续约报价」协商下一份合同。", "Select Renewal offer to negotiate the next contract.");
            }
            else
            {
                var quote = market.QuoteRenewal(member, date, CurrentChoice(), starter);
                budget.Refresh(budgetButton, league, date, quote);
                bool paused = market.RenewalPausedUntil(member, date).HasValue;
                budgetButton.interactable = !paused;
                selections[0].text = starter ? Localize("首发", "Starter") : Localize("替补", "Bench");
                selections[1].text = Money(quote.Terms.MonthlySalary);
                selections[2].text = FormatContractSeasons(quote.Terms.Seasons);
                selections[3].text = Money(quote.Terms.Penalty);
                selections[4].text = Money(quote.SigningFee);
                selections[5].text = Money(quote.Terms.MatchBonus);
                int left = market.PatienceRemaining(member, date);
                reactions.Refresh(market.KnownReactions(member, date, CurrentChoice()));
                bool editable = left > 0 && !paused && !ConcernBlocksOffer;
                foreach (var step in renewalSteps)
                    step.interactable = editable;
                titleBonus.Refresh(league.Recruitment.Rules, quote, choice[5], editable);
                costs.text = $"拟签合同 {FormatDate(quote.Terms.StartDate)} 至 {FormatDate(quote.Terms.EndDate)}\n" +
                    $"协商机会 {left}";
                if (English)
                    costs.text = $"{FormatDate(quote.Terms.StartDate)} – {FormatDate(quote.Terms.EndDate)}\nOffers left: {left}";
                costs.text += Localize($"\n签约即付 {Money(quote.SigningFee)} · 余额 {Money(league.Balance)}",
                    $"\nDue now {Money(quote.SigningFee)} · Balance {Money(league.Balance)}");
                if (reason.Length == 0 && !league.Recruitment.CanAfford(quote))
                    reason = LegacyOpeningFreeMarketView.FeeShortfall(quote.SigningFee - league.Balance, choice[3] > 0);
            }
            // Transfer windows can close before renewal negotiations even open.
            int claim = date <= current.EndDate ? league.TeamRelations.SquadSearchClaim(member, date) : 0;
            bool splitActions = claim > 0 && adjustLineup.gameObject.activeSelf;
            ((RectTransform)sale.transform).anchorMax = new Vector2(splitActions ? .61f : .68f, .44f);
            var change = (RectTransform)adjustLineup.transform;
            change.anchorMin = new Vector2(splitActions ? .62f : .705f, .39f);
            change.anchorMax = new Vector2(splitActions ? .79f : .975f, .44f);
            if (claim > 0)
            {
                findTeammate.gameObject.SetActive(true);
                ((RectTransform)findTeammate.transform).anchorMin = new Vector2(splitActions ? .80f : .705f, .39f);
                findTeammate.GetComponentInChildren<Text>(true).text = Localize("按要求补强", "Find teammates");
                var progress = market.TeammateProgress(claim);
                string position = PositionLabel(progress.Role);
                reason += Localize($"\n主位置 {position} · 最低星级 {progress.Stars} · 已有 {progress.Have}/{progress.Required} 人",
                    $"\nPrimary role: {position} · Minimum stars: {progress.Stars} · Players: {progress.Have}/{progress.Required}");
            }
            bool canNegotiate = !viewingCurrent && pending == null && reason.Length == 0;
            offer.GetComponentInChildren<Text>(true).text = Localize("续约谈判", "Negotiate renewal");
            offer.interactable = !accepted && canNegotiate;
            confirm.interactable = accepted && canNegotiate;
            if (reason.Length != 0)
                feedback.text = reason;
            else if (accepted)
                feedback.text = Localize("选手接受报价，请确认签约。", "Offer accepted. Confirm to sign.");
        }

        private void SetLineupAction(Button action, int actualSlot)
        {
            bool available = actualSlot < 0 ? league.PlayerTeam.Members.Count > 0 && league.SalaryOn(member, date) > 0 :
                (league.SalaryOn(member, date) > 0 && league.PlayerTeam.Members.Any(player => player != member && league.SalaryOn(player, date) > 0)) ||
                league.Reserves.Any(player => league.SalaryOn(player, date) > 0);
            action.interactable = available && !league.MobaLineupLocked;
            action.GetComponentInChildren<Text>(true).text = league.MobaLineupLocked ? Localize("阵容已锁定", "Lineup locked") :
                !available ? Localize("无人可换", "No lineup changes available") : Localize("调整当前阵容", "Adjust lineup");
        }

        private void FindTeammate()
        {
            if (member == null || !findTeammate.isActiveAndEnabled || !league.AllPlayerMembers.Contains(member))
                return;
            int claim = league.TeamRelations.SquadSearchClaim(member, date);
            if (claim == 0)
            {
                feedback.text = "";
                Refresh();
                return;
            }
            // Keep the original renewal terms and return destination, including direct mail entry.
            teammateMarket ??= new LegacyOpeningFreeMarketView(root, font, changed, ResumeRenewal, null, null);
            panel.gameObject.SetActive(false);
            var market = league.ContractMarket;
            long? fee = date >= league.ContractAt(member, date).RenewalWindowStart && market.PendingContract(member, date) == null
                ? market.QuoteRenewal(member, date, CurrentChoice(), starter).SigningFee : null;
            teammateMarket.ShowTeammates(league, date, member, claim, fee);
        }

        private void ResumeRenewal()
        {
            teammateMarket.Close();
            panel.gameObject.SetActive(true);
            accepted = false;
            if (!league.AllPlayerMembers.Contains(member))
            {
                Select(null, null);
                return;
            }
            feedback.text = "";
            Refresh();
            if (offer.interactable)
                feedback.text = Localize("已满足队友要求，请提交续约报价。", "Teammate requirements met. Submit a renewal offer.");
        }

        private void Alter(int index, int direction)
        {
            if (member == null || ConcernBlocksOffer || league.ContractMarket.PatienceRemaining(member, date) == 0 ||
                league.ContractMarket.RenewalPausedUntil(member, date).HasValue)
                return;
            if (index == 0)
                starter = !starter;
            else
            {
                int length = league.Recruitment.Rules.Choices[index - 1].Length;
                choice[index - 1] = (choice[index - 1] + direction + length) % length;
            }
            feedback.text = accepted ? Localize("合同条款已变更，请重新报价。未扣费。",
                "Terms changed. Submit a new offer. No fee charged.") : "";
            accepted = false;
            Refresh();
        }

        private Choice CurrentChoice() => new(choice[0], choice[1], choice[2], choice[3], choice[4], starter, choice[5]);

        private void Submit()
        {
            if (member == null || !renewing || renewalSheet == null || member != renewalPlayer || !offer.interactable)
                return;
            int before = league.ContractMarket.PatienceRemaining(member, date);
            accepted = league.ContractMarket.TryOfferRenewal(member, date, CurrentChoice(), starter);
            Refresh();
            int left = league.ContractMarket.PatienceRemaining(member, date);
            if (accepted || left >= before)
                return;
            feedback.text = left == 0
                ? Localize("选手拒绝了报价，未扣费。本期协商机会已用完。", "Offer rejected. No fee charged. No offers left this window.")
                : Localize("选手拒绝了报价，未扣费。可根据条款旁的表情调整报价。",
                    "Offer rejected. No fee charged. Use the faces beside the terms to revise your offer.");
            changed();
        }

        private void Confirm()
        {
            if (member == null || !confirm.interactable || !panel.gameObject.activeInHierarchy)
                return;
            if (renewing)
            {
                ReviewRenewalPayment();
                return;
            }
            else
            {
                long balance = league.Balance;
                int points = league.CupPoints;
                int slot = purchaseSlot;
                var outgoing = displacedStarter;
                if (!league.ContractMarket.CurrentOffer(listing, date))
                {
                    var stale = listing;
                    scoutedListing = null;
                    Select(null, null);
                    feedback.text = OfferUnavailable(stale);
                    return;
                }
                if (squadRequester != null && (!league.AllPlayerMembers.Contains(squadRequester) || SquadTargetMet ||
                    KnownRating(listing) && !league.ContractMarket.ListedTeammateQualifies(listing, date, squadClaim)))
                {
                    Select(null, null);
                    feedback.text = Localize("阵容要求或报价已变化，未扣费。请重新核对。", "Squad needs or offers changed. No charge. Review the list again.");
                    return;
                }
                if (PlacementChanged())
                {
                    Refresh();
                    return;
                }
                if (league.ContractMarket.FeeFor(listing, date).Cash != quotedCash ||
                    league.ContractMarket.CupPointsFor(listing, date) != quotedPoints)
                {
                    Refresh();
                    feedback.text = Localize("费用已变，未扣费。请核对新报价。", "Costs changed. No charge. Review the new quote.") +
                        "\n" + feedback.text;
                    return;
                }
                if (!league.ContractMarket.TryBuy(listing, date))
                {
                    Refresh();
                    if (feedback.text.Length == 0)
                        feedback.text = Localize("转会未完成，请重新选择选手。", "Transfer failed. Select the player again.");
                    return;
                }
                string name = member.Draft.PlayerIdentity.Nickname;
                int id = member.Id;
                // MoveTransfer creates a new member for the buying club. Swap before the single checkpoint.
                var signing = league.AllPlayerMembers.FirstOrDefault(player => player.Id == id);
                if (slot >= 0 && signing != null)
                    league.TryStartReserve(signing, slot);
                int assignedSlot = Array.FindIndex(league.PlayerTeam.Members.ToArray(), player => player.Id == id);
                bool starts = assignedSlot >= 0;
                scoutedListing = null;
                // Keep the payment receipt visible when the last matching offer disappears.
                Select(null, null, signing);
                string paid = Money(balance - league.Balance);
                string remaining = Money(league.Balance);
                int spent = points - league.CupPoints;
                costs.text = Localize($"已付转会费 {paid} · 余额 {remaining}\n杯赛积分 · 已用 {spent} · 剩余 {league.CupPoints}",
                    $"Transfer fee paid: {paid} · Balance: {remaining}\nCup points spent: {spent} · Remaining: {league.CupPoints}");
                details.text = name;
                if (purchasedPlayer != null && SlotRequested != null && !league.MobaLineupLocked && league.SalaryOn(purchasedPlayer, date) > 0)
                {
                    startPurchase.GetComponentInChildren<Text>(true).text = starts
                        ? Localize($"查看合同与阵容 · {name}", $"Contract and lineup · {name}")
                        : Localize($"为 {name} 指定首发位置", $"Pick a starting slot for {name}");
                    startPurchase.gameObject.SetActive(true);
                }
                if (starts && slot >= 0)
                {
                    string role = AssignedRole(signing, assignedSlot);
                    string benched = outgoing.Draft.PlayerIdentity.Nickname;
                    feedback.text = Localize($"{name} 保留原合同，首发位置为{role}。{benched} 转替补。",
                        $"{name} kept the original contract and starts at {role}. {benched} moved to the bench.");
                }
                else
                {
                    feedback.text = starts ? Localize($"{name} 已携原合同补入首发 · ", $"{name} kept the original contract and starts at ") +
                        AssignedRole(purchasedPlayer, assignedSlot) :
                        Localize($"{name} 已携原合同加入替补。", $"{name} joined the bench on the existing contract.");
                    if (slot >= 0)
                        feedback.text += Localize("未能换人，请重新指定位置。", " Could not swap players. Pick a slot again.");
                }
                if (squadRequester != null)
                    feedback.text += SquadTargetMet ? Localize("\n已满足此项要求。", "\nRequirement met.") :
                        Localize("\n仍未满足此项要求，请核对主位置、星级和人数。", "\nRequirement still unmet. Check the primary role, rating and player count.");
            }
            changed();
        }

        private static string Money(long amount) => LegacyTitleGameSettings.FormatMoney(amount);

        private Button Button(string name, Transform parent, string title, Action click, float x, float y, float right, float top)
        {
            var rect = Rect(name, parent, x, y, right, top);
            var image = Tint(rect, new Color(0.16f, 0.23f, 0.34f));
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => click());
            Label("Label", rect, title, 17, 0.02f, 0, 0.98f, 1, TextAnchor.MiddleCenter);
            return button;
        }

        private Text Label(string name, Transform parent, string title, int size, float x, float y, float right, float top,
            TextAnchor anchor = TextAnchor.MiddleLeft) =>
            MakeLabel(font, name, parent, title, size, x, y, right, top, anchor);

        private static Text MakeLabel(Font font, string name, Transform parent, string title, int size,
            float x, float y, float right, float top, TextAnchor anchor)
        {
            var label = Rect(name, parent, x, y, right, top).gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.color = Color.white;
            label.supportRichText = label.raycastTarget = false;
            label.alignment = anchor;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = size;
            label.text = title;
            return label;
        }

        private static Image Tint(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        private static RectTransform Rect(string name, Transform parent, float x, float y, float right, float top)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(x, y);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static void Clear(Transform list)
        {
            for (int index = list.childCount - 1; index >= 0; index--)
            {
                var row = list.GetChild(index).gameObject;
                row.SetActive(false);
                if (Application.isPlaying)
                    UnityEngine.Object.Destroy(row);
                else
                    UnityEngine.Object.DestroyImmediate(row);
            }
        }
    }
}
