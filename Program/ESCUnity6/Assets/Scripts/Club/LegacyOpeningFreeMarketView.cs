using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Candidate = ESportsClub.Club.LegacyOpeningRecruitment.Candidate;
using Seek = ESportsClub.Club.LegacyOpeningScouting.Seek;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    // UIContractPlayerNew.UpdateShowSmile reveals only options tried in earlier negotiations.
    internal sealed class LegacyPlayerOfferReactions
    {
        // This migrated prefab already references all three UI/common sprites.
        private static readonly Lazy<Sprite[]> Faces = new(() => Resources.Load<GameObject>(
            "UI/Club/mail_content_publicity_result").GetComponentsInChildren<Image>(true)
            .Select(image => image.sprite).Where(sprite => sprite != null).Distinct().ToArray());
        internal static Sprite Face(int reaction)
        {
            string sprite = reaction switch { 1 => "face_1", -1 => "face_3", _ => "face_2" };
            return Faces.Value.First(face => face.name == sprite);
        }

        private readonly Image[] icons = new Image[7];
        private GameObject refusal;
        private CanvasGroup form;

        internal void ShowRefusal(Transform root, CanvasGroup controls, Font font, string name, int left)
        {
            // Both original contract forms have the same ResultPanel/RefusePanel hierarchy.
            var source = Resources.Load<GameObject>("UI/Club/staff_contract_offer").transform.Find("ResultPanel/RefusePanel");
            var panel = (RectTransform)UnityEngine.Object.Instantiate(source, root, false);
            panel.anchoredPosition = Vector2.zero;
            var message = panel.Find("RefuseText").GetComponent<Text>();
            message.font = font;
            message.supportRichText = false;
            message.resizeTextForBestFit = true;
            message.resizeTextMinSize = 13;
            message.resizeTextMaxSize = 20;
            message.rectTransform.sizeDelta = new Vector2(445, 72);
            message.text = Localize($"{name} 拒绝了报价，未扣费。\n剩余协商机会 {left}",
                $"{name} declined the offer.\nNo fee charged. Offers left: {left}");
            var ok = LegacyOpeningCareerMenu.Bind(panel, "Button", "Acknowledge Player Refusal", CloseRefusal)
                .GetComponentInChildren<Text>(true);
            ok.font = font;
            ok.text = Localize("确定", "OK");
            refusal = panel.gameObject;
            form = controls;
            form.interactable = false;
            refusal.SetActive(true);
        }

        internal void CloseRefusal()
        {
            if (refusal == null)
                return;
            refusal.SetActive(false);
            UnityEngine.Object.Destroy(refusal);
            refusal = null;
            form.interactable = true;
        }

        internal void Attach(int clause, Text caption, int size)
        {
            var icon = new GameObject("Clause Reaction " + clause, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            icons[clause] = icon;
            var rect = icon.rectTransform;
            rect.SetParent(caption.transform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(1, .5f);
            rect.sizeDelta = Vector2.one * size;
            rect.anchoredPosition = Vector2.right * (size * .5f + 2);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.gameObject.SetActive(false);
        }

        internal void Refresh(int?[] reactions)
        {
            for (int i = 0; i < icons.Length; i++)
            {
                var icon = icons[i];
                var caption = (RectTransform)icon.transform.parent;
                bool known = reactions[i].HasValue;
                caption.offsetMax = new Vector2(known ? -icon.rectTransform.sizeDelta.x - 5 : 0, 0);
                icon.gameObject.SetActive(known);
                if (known)
                    icon.sprite = Face(reactions[i].Value);
            }
        }
    }

    // UIContractPlayer / Item1 (6) uses the same dropdown frame as the role selector.
    internal sealed class LegacyPlayerSeasonBonus
    {
        private readonly Dropdown dropdown;
        private long baseSalary;
        private LegacyCurrency currency;

        internal LegacyPlayerSeasonBonus(Transform parent, Font font, string name, Vector2 center, float scale,
            Action<int> select)
        {
            dropdown = LegacyOpeningCareerMenu.Instantiate("UI/Club/player_contract_role", parent, name, font)
                .GetComponent<Dropdown>();
            var rect = (RectTransform)dropdown.transform;
            rect.anchorMin = rect.anchorMax = center;
            rect.anchoredPosition = Vector2.zero;
            rect.localScale = Vector3.one * scale;
            foreach (var label in new[] { dropdown.captionText, dropdown.itemText })
            {
                label.resizeTextMaxSize = label.fontSize;
                label.resizeTextMinSize = 14;
                label.resizeTextForBestFit = true;
            }
            dropdown.onValueChanged.AddListener(index => select(index));
        }

        internal void Refresh(LegacyOpeningRecruitment.OfferRules rules, LegacyOpeningRecruitment.Offer offer,
            int index, bool enabled)
        {
            if (baseSalary != offer.BaseSalary || currency != Currency || dropdown.options.Count != rules.Choices[5].Length)
            {
                baseSalary = offer.BaseSalary;
                currency = Currency;
                dropdown.ClearOptions();
                dropdown.AddOptions(Enumerable.Range(0, rules.Choices[5].Length)
                    .Select(i => FormatMoney(rules.SeasonBonus(baseSalary, i))).ToList());
            }
            dropdown.SetValueWithoutNotify(index);
            dropdown.RefreshShownValue();
            dropdown.interactable = enabled;
        }
    }

    internal sealed class LegacyPlayerOfferBudget
    {
        private GameObject dialog;
        private CanvasGroup source;
        private long roster, proposed, due, balance;
        private long Remaining => balance - roster - proposed - due;

        internal void Refresh(Button button, LegacyOpeningLeague league, DateTime day, LegacyOpeningRecruitment.Offer offer)
        {
            // PayFeeWarning and GetMaxFeeForThisSeason use different win counts.
            // Preserve integer division before the original calendar adjustment.
            int factor = 7 - day.Month % 6;
            roster = league.AllPlayerMembers.Sum(player =>
            {
                var terms = league.ContractAt(player, day);
                return day.Date > terms.EndDate ? 0L :
                    (terms.MonthlySalary * 6 + terms.MatchBonus * 22 + terms.SeasonBonus) / 6 * factor;
            });
            proposed = (offer.Terms.MonthlySalary * 6 + offer.Terms.MatchBonus + offer.Terms.SeasonBonus) / 6 * factor;
            due = offer.SigningFee;
            balance = league.Balance;
            button.gameObject.SetActive(true);
            var caption = button.GetComponentInChildren<Text>(true);
            caption.text = Remaining < 0 ? Localize("赛季预算不足", "Over budget") : Localize("赛季预算", "Season budget");
            caption.color = Remaining < 0 ? new Color(1f, .76f, .35f) : Color.white;
        }

        internal void Close()
        {
            if (dialog == null)
                return;
            source.interactable = true;
            dialog.SetActive(false);
            UnityEngine.Object.Destroy(dialog);
            dialog = null;
        }

        internal void Show(Transform parent, CanvasGroup controls, Font font, int[] options, Action<int> lower,
            bool exhausted = false, bool concern = false)
        {
            if (dialog != null || !controls.interactable)
                return;
            dialog = LegacyOpeningCareerMenu.Instantiate("Title/dialog", parent, "Player Offer Budget", font);
            source = controls;
            source.interactable = false;
            var shade = dialog.GetComponent<Image>();
            shade.enabled = shade.raycastTarget = true;
            shade.color = new Color(0, 0, 0, .6f);
            var box = dialog.transform.Find("Animation");
            foreach (var label in box.GetComponentsInChildren<Text>(true))
            {
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 14;
                label.resizeTextMaxSize = label.fontSize;
            }
            box.Find("title").GetComponent<Text>().text = Remaining < 0
                ? Localize("赛季估算缺口 ", "Estimated shortfall ") + FormatMoney(-Remaining)
                : Localize("赛季估算结余 ", "Estimated surplus ") + FormatMoney(Remaining);
            var content = box.Find("content").GetComponent<Text>();
            content.name = "Player Budget Breakdown";
            content.text = Localize(
                $"余额 {FormatMoney(balance)} · 签字费即付 {FormatMoney(due)}\n全队现合同（22 场胜奖） {FormatMoney(roster)}\n拟签合同（1 场胜奖） {FormatMoney(proposed)}\n均含联赛冠军奖估算，续约计入新旧合同。\n夺冠时的合同须持续到月末，奖金随工资支付。",
                $"Balance {FormatMoney(balance)} · Signing fee due now {FormatMoney(due)}\nCurrent squad (22 wins) {FormatMoney(roster)}\nProposed deal (1 win) {FormatMoney(proposed)}\nBoth include title bonuses. Renewals count both deals.\nTitle bonuses require the same contract at month-end.");
            LegacyOpeningCareerMenu.Bind(box, "btn/btnCancel", "Close Player Budget", Close)
                .GetComponentInChildren<Text>().text = Localize("返回报价", "Back to offer");
            bool feeBlocked = due > 0 && due > balance;
            int clause = options[3] > 0 && due > 0 ? 3 : feeBlocked ? -1 :
                options[0] > 0 ? 0 : options[4] > 0 ? 4 : options[5] > 0 ? 5 : -1;
            if (concern)
                content.text += "\n" + Localize("选手仍有不满，仅可查看。", "Unresolved player concern. Review only.");
            else if (exhausted)
                content.text += "\n" + Localize("协商机会已用完，仅可查看。", "No offers left. Review only.");
            else if (feeBlocked)
                content.text += "\n" + LegacyOpeningFreeMarketView.FeeShortfall(due - balance, options[3] > 0);
            var reduce = LegacyOpeningCareerMenu.Bind(box, "btn/btnConfirm", "Reduce Player Offer", () =>
            {
                Close();
                if (!exhausted && !concern && clause >= 0)
                    lower(clause);
            });
            reduce.gameObject.SetActive(!exhausted && !concern);
            reduce.interactable = clause >= 0;
            reduce.GetComponentInChildren<Text>().text = clause switch
            {
                3 => Localize("签字费降一档", "Lower signing fee"),
                0 => Localize("月薪降一档", "Lower salary"),
                4 => Localize("胜奖降一档", "Lower win bonus"),
                5 => Localize("冠军奖降一档", "Lower title bonus"),
                _ when feeBlocked => Localize("签字费已最低", "Minimum fee"),
                _ => Localize("已是最低档", "At minimum")
            };
        }
    }

    internal sealed partial class LegacyOpeningFreeMarketView
    {
        private static readonly Color ButtonColor = new(0.16f, 0.23f, 0.34f);
        private static readonly Color Highlight = new(0.18f, 0.38f, 0.53f);
        private static readonly Color Muted = new(0.69f, 0.77f, 0.86f);
        private static readonly string[] Roles = { "上路", "打野", "中路", "下路", "辅助" };

        private readonly Action refreshCaptions;
        private readonly RectTransform root, candidateViewport, candidates, reserves, contract, slotPicker;
        private readonly ScrollRect candidateScroll;
        private readonly CanvasGroup marketControls;
        private readonly LegacyPlayerOfferBudget budget = new();
        private readonly Button budgetButton;
        private readonly Font font;
        private readonly Action changed;
        private readonly Text count, details, total, status, reserveHeading;
        private readonly Text[] clauses = new Text[5];
        private readonly Button[] clauseButtons = new Button[10];
        private readonly LegacyPlayerOfferReactions reactions = new();
        private readonly RectTransform chances;
        private readonly Text offersLeft;
        private readonly Button negotiate, sign, placementButton, reviewSigning;
        private readonly Button transfers, unlisted, renewals, back, scoutFilter;
        private readonly Button editFilters, toggleFilters;
        private bool useMarketFilters, followedFreeAgents;
        internal Action<bool, Action> FreeAgentFiltersRequested { get; set; }
        private readonly RectTransform shell, marketBody, taskBody, tabs;
        private readonly Button freeTab, taskTab, historyTab;
        private readonly Text marketHeading;
        private readonly Text reportHeading, availableHeading, emptyList;
        private Seek report;
        private Member requester;
        private int teammateClaim;
        private int analystId;
        private int reportAnalystId;
        private readonly Button chooseAnalyst, startSearch;
        private readonly Button marketSearch;
        private LegacyOpeningScoutSearchView searchPicker;
        private readonly Text searchInfo, renewalBudget;
        private long? renewalFee;
        private LegacyOpeningContractMarketView squadListings;
        private bool fromRelations;
        private bool scoutedOnly, showStarters;
        private enum FollowOrder { Default, First, Last }
        private FollowOrder followOrder;
        // Copy only the displayed order. Filters and signing eligibility always use the live market.
        private Dictionary<Candidate, int> comparisonRanks;
        private readonly Button sortFollows;
        private readonly Button switchRoster;
        private Member lastSigning;
        private Member coverFor, coverSigning;
        private bool filterCover;
        private readonly Button coverFilter, returnToListing;
        internal Action<Member, Member> ReviewListingRequested { get; set; }
        internal Action<LegacyOpeningContractMarket.Listing> TaskListingRequested { get; set; }
        internal Action DirectMarketRequested { get; set; }
        internal Action<Member> ReviewSigningRequested { get; set; }
        private readonly int[] options = new int[6];
        private readonly LegacyPlayerSeasonBonus titleBonus;
        private LegacyOpeningLeague league;
        private Candidate selected;
        private DateTime date;
        private bool negotiated;
        private readonly Dropdown contractRole;
        private readonly Text roleLabel;
        private LegacyOpeningTransferHistoryView history;
        private int plannedSlot = -1;
        private Member plannedStarter;
        private Action<int, Member> chooseSlot;
        private RectTransform slotComparison;
        private readonly CanvasGroup slotControls;

        internal bool IsOpen => root.gameObject.activeInHierarchy;
        internal void SetContractOpen(bool open) => LegacyOpeningTransferWindow.Cover(root, open);

        // UITransfers/PlayerMarket/Filter/condition. Keep the original search and reset artwork.
        internal static Button FilterAction(Transform panel, Font font, string path, string name, float left, float right, Action click)
        {
            var strip = Resources.Load<GameObject>("UI/Club/market_filter_conditions").transform;
            var rect = (RectTransform)UnityEngine.Object.Instantiate(strip.Find(path), panel, false);
            rect.name = name;
            rect.anchorMin = new Vector2(left, .90f);
            rect.anchorMax = new Vector2(right, .96f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var caption = rect.Find("Text").GetComponent<Text>();
            caption.font = font;
            caption.rectTransform.anchorMin = Vector2.zero;
            caption.rectTransform.anchorMax = Vector2.one;
            caption.rectTransform.offsetMin = caption.rectTransform.offsetMax = Vector2.zero;
            FitLabels(rect);
            var button = rect.GetComponent<Button>();
            button.onClick.AddListener(() => click());
            return button;
        }

        internal LegacyOpeningFreeMarketView(Transform parent, Font font, Action changed, Action closed,
            Action openTransfers, Action openRenewals)
        {
            this.font = font;
            this.changed = changed;
            root = Rect("Club Free Market", parent, 0, 0, 1, 1);
            root.gameObject.AddComponent<Image>().color = new Color(0.035f, 0.05f, 0.08f, 0.88f);
            shell = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/business_publicity_shell", root,
                "Market Panel", font).transform;
            shell.anchoredPosition = Vector2.zero;
            shell.sizeDelta = new Vector2(1095, 795);
            shell.Find("Time").gameObject.SetActive(false);
            marketControls = shell.gameObject.AddComponent<CanvasGroup>();
            marketHeading = shell.Find("Title/Text").GetComponent<Text>();
            marketHeading.name = "Market Heading";
            LegacyOpeningCareerMenu.Bind(shell, "Btn_Close", "Dismiss Free Market", () => closed());
            tabs = (RectTransform)shell.Find("TabsBg");
            tabs.Find("Btn_Select").GetComponent<Image>().raycastTarget = false;
            Button Tab(int index, string name, Action action)
            {
                var button = LegacyOpeningCareerMenu.Bind(tabs, $"1 ({index})", name, () => action());
                var label = button.GetComponentInChildren<Text>(true);
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 13;
                label.resizeTextMaxSize = 20;
                return button;
            }
            freeTab = Tab(0, "Free Market Tab", ShowAgentList);
            taskTab = Tab(1, "Market Analyst Tasks", () => ShowTasks(true));
            transfers = Tab(2, "Open Listed Transfers", () =>
            {
                if (requester == null)
                    openTransfers?.Invoke();
                else
                    OpenSquadListings(false);
            });
            historyTab = Tab(3, "Open Transfer History", OpenHistory);
            unlisted = Tab(4, "Open Unlisted Transfers", () =>
            {
                if (requester == null)
                    DirectMarketRequested?.Invoke();
                else
                    OpenSquadListings(true);
            });
            taskBody = Rect("Market Tasks", shell, 0, 0, 1, .93f);
            marketBody = Rect("Free Market Content", shell, 0, 0, 1, .93f);
            var panel = marketBody;
            compare = Button("Compare Free Agents", panel, "", OpenComparison, .025f, .90f, .20f, .96f);
            renewals = Button("Open Contract Renewals", panel, "合同续约", openRenewals, .215f, .90f, .38f, .96f);
            editFilters = FilterAction(panel, font, "btnSearch", "Open Free Agent Filters", .39f, .50f, OpenFreeAgentFilters);
            toggleFilters = FilterAction(panel, font, "btnReset", "Toggle Free Agent Filters", .51f, .61f, () =>
            {
                bool enable = !useMarketFilters && !followedFreeAgents;
                followedFreeAgents = false;
                useMarketFilters = enable && league.ContractMarket.HasActiveFilters;
                RefreshFilteredOffers();
            });
            reportHeading = Label("Scout Report Source", panel, "", 17, .215f, .895f, .615f, .985f);
            budgetButton = Button("Free Agent Budget", panel, "", () =>
                budget.Show(root, marketControls, font, options, index => Change(index, -1),
                    selected != null && league.Recruitment.OffersLeft(selected, date) == 0), .62f, .90f, .775f, .96f);
            count = Label("Roster Count", panel, "", 15, 0.79f, 0.9f, 0.86f, 0.98f);
            back = Button("Close Free Market", panel, "返回", closed, 0.87f, 0.9f, 0.975f, 0.96f);

            availableHeading = Label("Available Heading", panel, "自由选手", 19, 0.025f, 0.81f, 0.15f, 0.9f);
            availableHeading.color = Muted;
            scoutFilter = Button("Toggle Scout Candidates", panel, "", ToggleScoutCandidates, 0.025f, 0.82f, 0.15f, 0.885f);
            sortFollows = Button("Sort Free Agent Follows", panel, "", () =>
            {
                if (comparisonRanks != null)
                {
                    comparisonRanks = null;
                    ResetScroll();
                    Refresh();
                    return;
                }
                followOrder = followOrder switch
                {
                    FollowOrder.Default => FollowOrder.First,
                    FollowOrder.First => FollowOrder.Last,
                    _ => FollowOrder.Default
                };
                ResetScroll();
                Refresh();
            }, .155f, .82f, .38f, .885f);
            renewalBudget = Label("Renewal Search Budget", panel, "", 16, 0.155f, 0.815f, 0.38f, 0.895f);
            reviewSigning = Button("Review Signed Player", panel, "", () =>
            {
                if (lastSigning != null && league.AllPlayerMembers.Contains(lastSigning))
                    ReviewSigningRequested?.Invoke(lastSigning);
            }, 0.155f, 0.82f, 0.38f, 0.885f);
            reserveHeading = Label("Reserve Heading", panel, "俱乐部替补 · 点击换入推荐位置", 17, 0.025f, 0.41f, 0.283f, 0.48f);
            switchRoster = Button("Switch Market Roster", panel, "", () =>
            {
                showStarters = !showStarters;
                RefreshRoster();
            }, 0.29f, 0.418f, 0.38f, 0.475f);
            reserveHeading.color = Muted;
            candidateViewport = Rect("Free Player Viewport", panel, 0.025f, 0.49f, 0.38f, 0.81f);
            candidateViewport.gameObject.AddComponent<RectMask2D>();
            candidateViewport.gameObject.AddComponent<Image>().color = Color.clear;
            emptyList = Label("No Scout Candidates", candidateViewport, "", 18, 0, 0, 1, 1, TextAnchor.MiddleCenter);
            candidates = Rect("Free Players", candidateViewport, 0f, 1f, 1f, 1f);
            candidates.pivot = Vector2.up;
            candidateScroll = candidateViewport.gameObject.AddComponent<ScrollRect>();
            candidateScroll.viewport = candidateViewport;
            candidateScroll.content = candidates;
            candidateScroll.horizontal = false;
            candidateScroll.movementType = ScrollRect.MovementType.Clamped;
            candidateScroll.scrollSensitivity = 35f;
            reserves = Rect("Signed Reserves", panel, 0.025f, 0.065f, 0.38f, 0.41f);
            coverFilter = Button("Filter Sale Cover", panel, "", () =>
            {
                filterCover = !filterCover;
                ResetScroll();
                var available = Available();
                if (available.Contains(selected))
                    Refresh();
                else
                    Select(available.FirstOrDefault());
            }, 0.025f, 0.006f, 0.38f, 0.058f);
            returnToListing = Button("Return To Sale Review", panel, "", () =>
            {
                if (coverFor != null && league.ActiveListing(coverFor.Id) != null)
                    ReviewListingRequested?.Invoke(coverFor, coverSigning);
                else
                {
                    ResumeMarket();
                    status.text = Localize("挂牌已结束，请重新查看名单。", "Listing closed. Check the squad again.");
                }
            }, 0.41f, 0.006f, 0.975f, 0.058f);

            marketSearch = Button("Market Scout Search", panel, "", OpenSearch, 0.025f, 0.006f, 0.38f, 0.058f);
            chooseAnalyst = Button("Renewal Search Analyst", panel, "", NextAnalyst, 0.025f, 0.006f, 0.25f, 0.058f);
            startSearch = Button("Start Renewal Search", panel, "", StartSearch, 0.26f, 0.006f, 0.45f, 0.058f);
            searchInfo = Label("Renewal Search Status", panel, "", 16, 0.46f, 0.006f, 0.975f, 0.058f);
            contract = Rect("Free Agent Contract", panel, 0.41f, 0.065f, 0.975f, 0.87f);
            details = Label("Candidate Details", contract, "", 21, 0, 0.84f, .745f, 1);
            // UIContractStaff shares UIContractPlayer's chance1–3 layout, crossed boxes and common atlas.
            var chance = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("UI/Club/staff_contract_offer")
                .transform.Find("Player/chance"), contract, false);
            var chanceRect = (RectTransform)chance;
            chanceRect.anchorMin = chanceRect.anchorMax = new Vector2(.875f, .91f);
            chanceRect.anchoredPosition = Vector2.zero;
            foreach (var graphic in chance.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            chances = (RectTransform)chance.Find("Position");
            offersLeft = chance.Find("Text").GetComponent<Text>();
            offersLeft.name = "Free Agent Offers Left";
            offersLeft.font = font;
            offersLeft.color = Color.white;
            offersLeft.resizeTextForBestFit = true;
            offersLeft.resizeTextMinSize = 13;
            offersLeft.resizeTextMaxSize = 18;
            offersLeft.rectTransform.sizeDelta = new Vector2(150, 30);
            roleLabel = Label("Contract Role Label", contract, "", 18, 0, .755f, .38f, .835f);
            reactions.Attach(0, roleLabel, 26);
            contractRole = LegacyOpeningCareerMenu.Instantiate("UI/Club/player_contract_role", contract,
                "Free Agent Contract Role", font).GetComponent<Dropdown>();
            var roleRect = (RectTransform)contractRole.transform;
            roleRect.anchorMin = roleRect.anchorMax = new Vector2(.69f, .795f);
            roleRect.anchoredPosition = Vector2.zero;
            contractRole.onValueChanged.AddListener(_ => InvalidateOffer());

            string[] terms = { "月薪", "合同赛季", "违约金", "签字费", "胜场奖金" };
            for (int i = 0; i < clauses.Length; i++)
            {
                int index = i;
                float top = .748f - i * .063f;
                float bottom = top - .057f;
                reactions.Attach(i + 1, Label("Clause " + i, contract, terms[i], 18, 0, bottom, 0.38f, top), 26);
                clauseButtons[i * 2] = Button("Previous Clause " + i, contract, "‹", () => Change(index, -1), 0.38f, bottom, 0.47f, top);
                clauses[i] = Label("Contract Value " + i, contract, "", 18, 0.48f, bottom, 0.89f, top, TextAnchor.MiddleCenter);
                clauseButtons[i * 2 + 1] = Button("Next Clause " + i, contract, "›", () => Change(index, 1), 0.91f, bottom, 1, top);
            }
            reactions.Attach(6, Label("Clause 5", contract, "联赛冠军奖", 18, 0, .367f, .38f, .433f), 26);
            titleBonus = new LegacyPlayerSeasonBonus(contract, font, "Free Agent Title Bonus", new Vector2(.69f, .40f),
                .85f, index => Change(5, index - options[5]));

            total = Label("Signing Summary", contract, "", 18, 0, 0.25f, 1, 0.366f);
            status = Label("Market Status", panel, "", 17, 0.41f, 0.035f, 0.975f, 0.13f);
            status.color = Muted;
            negotiate = Button("Submit Free Agent Offer", contract, "提交报价", Negotiate, 0, 0.13f, 0.31f, 0.23f);
            placementButton = Button("Plan Free Agent Placement", contract, "", PlanPlacement, 0.33f, 0.13f, 0.67f, 0.23f);
            sign = Button("Confirm Free Agent Signing", contract, "确认签约", Sign, 0.69f, 0.13f, 1, 0.23f);
            slotPicker = Rect("Reserve Slot Picker", root, 0, 0, 1, 1);
            slotControls = slotPicker.gameObject.AddComponent<CanvasGroup>();
            slotPicker.gameObject.AddComponent<Image>().color = new Color(0.035f, 0.05f, 0.08f, 0.95f);
            refreshCaptions = LegacyTitleGameSettings.BindCaptions(root.gameObject);
            Close();
        }

        internal void Show(LegacyOpeningLeague state, DateTime day) => ShowMarket(state, day, null);

        internal void ShowTeammates(LegacyOpeningLeague state, DateTime day, Member player, int claim, long? fee,
            bool returnToRelations = false)
        {
            fromRelations = returnToRelations;
            requester = player;
            teammateClaim = claim;
            renewalFee = fee;
            ReviewSigningRequested = ReviewSquadPlayer;
            analystId = state.ObserversOn(day).FirstOrDefault().Staff?.Id ?? 0;
            ShowMarket(state, day, null);
        }

        private LegacyOpeningContractMarketView SquadMarket =>
            squadListings ??= new LegacyOpeningContractMarketView(root, font, changed, ResumeSquadSearch)
            {
                SlotRequested = ChoosePurchasedSlot
            };

        private void ReviewSquadPlayer(Member player)
        {
            if (requester == null || !shell.gameObject.activeInHierarchy || !league.AllPlayerMembers.Contains(player))
                return;
            shell.gameObject.SetActive(false);
            SquadMarket.ShowSquadLineup(league, date, player);
        }

        private void OpenSquadListings(bool direct)
        {
            var tab = direct ? unlisted : transfers;
            if (!tab.isActiveAndEnabled || !tab.IsInteractable() || !league.AllPlayerMembers.Contains(requester) ||
                league.ContractMarket.SatisfiesTeammateClaim(requester, teammateClaim, date))
                return;
            shell.gameObject.SetActive(false);
            SquadMarket.ShowSquadListings(league, date, requester, teammateClaim, renewalFee);
            if (direct)
                squadListings.SwitchOffers(true);
        }

        private void ResumeSquadSearch()
        {
            shell.gameObject.SetActive(true);
            ShowTasks(false);
            ResumeMarket();
            freeTab.Select();
        }

        internal void ShowTasks(bool show)
        {
            SetContractOpen(false);
            marketBody.gameObject.SetActive(!show);
            taskBody.gameObject.SetActive(show);
            includeIdleAnalysts = false;
            searchList = investigationList = default;
            ArrangeFreeMarket(!show && showFreeList && CanBrowseAgents);
            freeTab.GetComponent<Image>().color = new Color(1, 1, 1, show ? 0 : .2f);
            taskTab.GetComponent<Image>().color = new Color(1, 1, 1, show ? .2f : 0);
            HighlightMarketTab(tabs, show ? taskTab : freeTab);
            if (show)
                RefreshTasks();
        }

        internal static void HighlightMarketTab(RectTransform tabs, Button selected)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(tabs);
            var highlight = (RectTransform)tabs.Find("Btn_Select");
            var current = (RectTransform)selected.transform;
            highlight.anchorMin = current.anchorMin;
            highlight.anchorMax = current.anchorMax;
            highlight.pivot = current.pivot;
            highlight.anchoredPosition = current.anchoredPosition;
            highlight.sizeDelta = current.sizeDelta;
        }

        private bool includeIdleAnalysts;
        private const int AnalystHeight = 160;
        private (ScrollRect Scroll, (int Staff, int Report)[] Analysts) searchList, investigationList;

        // Rebuilding one task must not move the other list. Track staff rather than row numbers
        // because cancelling a last task may also remove a card above the current viewport.
        private static float AnalystOffset((ScrollRect Scroll, (int Staff, int Report)[] Analysts) previous,
            (int Staff, int Report)[] next)
        {
            if (!previous.Scroll || next.Length == 0)
                return 0;
            float y = previous.Scroll.content.anchoredPosition.y;
            for (int i = Mathf.Max(0, Mathf.FloorToInt(y / AnalystHeight)); i < previous.Analysts.Length; i++)
            {
                int row = Array.IndexOf(next, previous.Analysts[i]);
                if (row >= 0)
                    return row * AnalystHeight + Mathf.Max(0, y - i * AnalystHeight);
            }
            return y;
        }

        private void RefreshTasks()
        {
            var scouting = league.Scouting;
            var analysts = league.ObserversOn(date).Select(a => new
            {
                a.Staff,
                Search = scouting.CurrentSeek(a.Staff.Id),
                Tasks = scouting.InvestigationsFor(date, a.Staff.Id).Where(t => includeIdleAnalysts || t.Remaining > 0).ToArray()
            }).ToArray();
            var searchesBy = analysts.Where(a => includeIdleAnalysts || a.Search != null)
                .Select(a => (a.Staff.Id, 0)).ToArray();
            // Keep every analyst's live slots above the historical groups. A finished
            // report never occupies an available slot and there is no three-report cutoff.
            var rows = new List<(int Analyst, int Start, int Count, bool History)>();
            for (int i = 0; i < analysts.Length; i++)
            {
                int active = analysts[i].Tasks.Count(t => t.Remaining > 0);
                if (includeIdleAnalysts || active > 0) rows.Add((i, 0, active, false));
            }
            if (includeIdleAnalysts)
                for (int i = 0; i < analysts.Length; i++)
                {
                    var all = analysts[i].Tasks;
                    for (int j = all.Count(t => t.Remaining > 0); j < all.Length; j += LegacyOpeningScouting.Capacity)
                        rows.Add((i, j, Math.Min(LegacyOpeningScouting.Capacity, all.Length - j), true));
                }
            var investigationsBy = rows.Select(r => (analysts[r.Analyst].Staff.Id,
                r.History ? analysts[r.Analyst].Tasks[r.Start].MemberId : 0)).ToArray();
            float searchOffset = AnalystOffset(searchList, searchesBy);
            float investigationOffset = AnalystOffset(investigationList, investigationsBy);
            Clear(taskBody);
            var desk = LegacyOpeningSocialPanel.LoadPanel("analyst_tasks", taskBody, "UITransfers Task", font);
            // Reserve the footer even when the last analyst scrolls fully into view.
            desk.anchorMin = new Vector2(0, .115f);
            desk.anchorMax = Vector2.one;
            desk.offsetMin = desk.offsetMax = Vector2.zero;

            ScrollRect Column(string page, float left, string name, string heading, int count, float offset)
            {
                var section = (RectTransform)desk.Find(page);
                section.gameObject.SetActive(true);
                section.anchorMin = Vector2.zero;
                section.anchorMax = Vector2.up;
                section.offsetMin = new Vector2(left, 0);
                section.offsetMax = new Vector2(left + 520, -10);
                var title = LegacyOpeningSocialPanel.Copy(section, "title");
                title.name = name;
                title.text = heading;
                var empty = LegacyOpeningSocialPanel.Copy(section, "empty");
                empty.text = analysts.Length == 0 ? Localize("暂无在任分析师", "No analysts employed") :
                    Localize("暂无任务", "No active tasks");
                empty.gameObject.SetActive(count == 0);
                empty.raycastTarget = false;
                if (left < 100)
                    empty.name = "No Market Analysts";
                section.Find("Item").gameObject.SetActive(false);
                var scroll = section.Find("Scroll View").GetComponent<ScrollRect>();
                scroll.horizontal = false;
                scroll.vertical = true;
                scroll.movementType = ScrollRect.MovementType.Clamped;
                scroll.scrollSensitivity = 34;
                scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, AnalystHeight * count);
                var viewport = scroll.viewport ? scroll.viewport : (RectTransform)scroll.transform;
                float end = Mathf.Max(0, scroll.content.rect.height - viewport.rect.height);
                scroll.content.anchoredPosition = Vector2.up * Mathf.Clamp(offset, 0, end);
                return scroll;
            }

            // UITransferTask lists only assigned staff, independently in each column.
            int searches = 0;
            var seeking = Column("Seek", 19, "Search Tasks", Localize("搜寻选手任务", "Player searches"),
                searchesBy.Length, searchOffset);
            var investigating = Column("Investigate", 557, "Investigation Tasks",
                includeIdleAnalysts ? Localize("考察与历史报告", "Investigations and past reports") :
                    Localize("考察选手任务", "Player investigations"),
                investigationsBy.Length, investigationOffset);
            searchList = (seeking, searchesBy);
            investigationList = (investigating, investigationsBy);
            RectTransform Card(ScrollRect owner, string key, int row, int analyst, bool report = false)
            {
                var staff = analysts[analyst].Staff;
                var card = LegacyOpeningSocialPanel.Clone(owner.transform.parent.Find("Item"), owner.content, key);
                LegacyOpeningSocialPanel.Place(card, 0, AnalystHeight * row + 2, 508, AnalystHeight - 4);
                var icon = card.Find("Icon");
                icon.GetComponent<Image>().sprite = LegacyRosterPortraits.ResolveStaff(staff.Portrait);
                var name = LegacyOpeningSocialPanel.Copy(icon, "Name");
                name.supportRichText = false;
                name.resizeTextForBestFit = true;
                name.resizeTextMinSize = 10;
                name.resizeTextMaxSize = name.fontSize;
                name.horizontalOverflow = HorizontalWrapMode.Wrap;
                name.text = staff.Name;
                name.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 90);
                if (report)
                {
                    // Keep the full name above the report label, clear of the third row.
                    icon.Find("Overall").gameObject.SetActive(false);
                    var caption = UnityEngine.Object.Instantiate(name, icon, false);
                    caption.name = "Completed Reports";
                    caption.rectTransform.anchoredPosition = new Vector2(0, -87);
                    caption.rectTransform.sizeDelta = new Vector2(90, 19);
                    caption.color = new Color32(133, 213, 255, 255);
                    caption.text = Localize("已完成", "Completed");
                }
                else
                    LegacyOpeningScoutSearchView.Stars(icon.Find("Overall"), staff.Abilities.Average());
                return card;
            }

            for (int i = 0; i < analysts.Length; i++)
            {
                var staff = analysts[i].Staff;

                var search = analysts[i].Search;
                if (includeIdleAnalysts || search != null)
                {
                    var seek = Card(seeking, $"Analyst Search {i}", searches++, i).Find("Task");
                    var manage = LegacyOpeningSocialPanel.Wire(seek, "Manage Market Search " + i, () => OpenSearchFor(staff.Id));
                    var action = LegacyOpeningSocialPanel.Copy(seek, "title");
                    action.name = "Market Search Status " + i;
                    manage.interactable = search != null || scouting.CanSeek(staff.Id, date);
                    seek.Find("Left").gameObject.SetActive(search != null);
                    var cancel = seek.Find("btncancel");
                    cancel.gameObject.SetActive(search != null);
                    if (search != null)
                    {
                        var due = search.Start.AddDays(scouting.SeekDays);
                        action.text = Localize("搜寻中…", "Searching…");
                        Remaining(seek, "Market Search Deadline " + i, (due - date).Days);
                        LegacyOpeningSocialPanel.Copy(cancel, "cancel").text = Localize("取消", "Cancel");
                        LegacyOpeningSocialPanel.Wire(cancel, $"Cancel Market Search {i}",
                            () => CancelMarketSearch(staff.Id, staff.Name, search));
                    }
                    else
                        action.text = manage.interactable ? Localize("安排搜寻", "Set up search") :
                            Localize("暂不可搜寻", "Search unavailable");
                    LegacyOpeningScoutSearchView.TaskProgress(seek, search == null ? 0 :
                        (float)(date - search.Start).TotalDays / scouting.SeekDays);
                }
            }
            for (int row = 0; row < rows.Count; row++)
            {
                var (i, first, count, history) = rows[row];
                var staff = analysts[i].Staff;
                var tasks = analysts[i].Tasks;
                var investigation = Card(investigating, history ? $"Analyst Reports {i} {first}" :
                    $"Analyst Investigations {i}", row, i, history);
                for (int slot = 0; slot < LegacyOpeningScouting.Capacity; slot++)
                {
                    var cell = investigation.Find($"Task{slot + 1}");
                    var item = cell.Find("Task");
                    var blank = LegacyOpeningSocialPanel.Copy(cell, "Empty");
                    bool filled = slot < count;
                    if (history || !includeIdleAnalysts)
                    {
                        cell.gameObject.SetActive(filled);
                        if (!filled) continue;
                        // UITransferTaskItem centres one or two assignments against the analyst portrait.
                        var rect = (RectTransform)cell;
                        if (count < 3 && (history || !includeIdleAnalysts))
                            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x,
                                count == 1 ? 18.2f : slot == 0 ? 39f : -19f);
                    }
                    item.gameObject.SetActive(filled);
                    blank.gameObject.SetActive(!filled);
                    blank.text = Localize("空闲", "Available");
                    // Leave the portrait caption clear on the third task row as well.
                    LegacyOpeningSocialPanel.Place(blank.transform, 36, 9, 274, 34);
                    if (!filled)
                        continue;
                    int index = first + slot;
                    var task = tasks[index];
                    string key = i + " " + index;
                    var player = scouting.TaskRival(task.MemberId, date);
                    var prospect = scouting.Prospect(task.MemberId);
                    var line = LegacyOpeningSocialPanel.Copy(item, "Name");
                    line.name = "Market Investigations " + i + (index == 0 ? "" : " " + index);
                    line.supportRichText = false;
                    line.resizeTextForBestFit = true;
                    line.resizeTextMinSize = 13;
                    line.resizeTextMaxSize = 17;
                    line.horizontalOverflow = HorizontalWrapMode.Wrap;
                    bool available = prospect != null || player != null;
                    var cancel = item.Find("btncancel");
                    bool active = task.Remaining > 0;
                    cancel.gameObject.SetActive(active && available);
                    var flag = item.Find("Nation").GetComponent<Image>();
                    LegacyOpeningSocialPanel.Place(flag.transform, 35, 13, 42, 25);
                    flag.gameObject.SetActive(available);
                    item.Find("Left").gameObject.SetActive(active && available);
                    LegacyOpeningScoutSearchView.TaskProgress(item, 1f - (float)task.Remaining / scouting.Duration);
                    LegacyOpeningSocialPanel.Place(line.transform, 82, active ? 4 : 2, active ? 124 : 315, active ? 43 : 46);
                    if (!available)
                    {
                        line.text = Localize("选手已离开考察名单", "Player no longer available to scout");
                        continue;
                    }
                    var identity = prospect != null ? prospect.Player.PlayerIdentity : player.Draft.PlayerIdentity;
                    flag.name = "Investigation Nation " + key;
                    flag.preserveAspect = true;
                    flag.raycastTarget = false;
                    LegacyRosterPortraits.ShowNationFlag(flag, identity.Nation);
                    string name = identity.Nickname;
                    line.raycastTarget = true;
                    line.color = new Color32(133, 213, 255, 255);
                    var link = line.gameObject.AddComponent<Button>();
                    link.targetGraphic = line;
                    link.onClick.AddListener(() =>
                    {
                        if (link != null && link.isActiveAndEnabled && link.IsInteractable())
                            OpenTaskPlayer(staff.Id, task.MemberId, prospect, player);
                    });
                    if (active)
                    {
                        line.text = player == null ? name : LegacyOpeningScoutingView.InvestigationName(league, player, date);
                        Remaining(item, "Market Investigation Deadline " + key, task.Remaining);
                        LegacyOpeningSocialPanel.Copy(cancel, "cancel").text = Localize("取消", "Cancel");
                        LegacyOpeningSocialPanel.Wire(cancel, "Cancel Market Investigation " + key,
                            () => CancelInvestigation(staff.Id, task.MemberId, name, prospect != null));
                    }
                    else
                    {
                        var report = prospect != null ? scouting.ProspectReport(prospect, date) : scouting.GetReport(task.MemberId, date);
                        string ability = LegacyOpeningScoutingView.Percent(report.Current);
                        string potential = LegacyOpeningScoutingView.Percent(report.Potential);
                        line.text = name + " · " + FormatDate(task.Due) + "\n" + Localize($"能力了解 {ability} · 潜力了解 {potential}",
                            $"Ability known {ability} · Potential known {potential}");
                    }
                }
            }
            void Remaining(Transform task, string key, int days)
            {
                var left = LegacyOpeningSocialPanel.Copy(task, "Left");
                left.name = key;
                left.gameObject.SetActive(true);
                left.raycastTarget = false;
                left.resizeTextForBestFit = true;
                left.resizeTextMinSize = 12;
                left.resizeTextMaxSize = 16;
                left.text = Localize($"剩余 {days} 天", days == 1 ? "1 day left" : $"{days} days left") +
                    "\n" + FormatDate(date.AddDays(days));
                LegacyOpeningSocialPanel.Place(left.transform, 208, 4, 104, 44);
            }

            taskFeedback = Label("Market Task Feedback", taskBody, "", 17, .03f, .02f, .46f, .11f);
            Button("Toggle Market Task History", taskBody,
                includeIdleAnalysts ? Localize("仅进行中", "Active tasks only") :
                    Localize("全部分析师与报告", "All analysts and reports"), () =>
                {
                    includeIdleAnalysts = !includeIdleAnalysts;
                    RefreshTasks();
                }, .47f, .025f, .73f, .105f);
            Button("Return to Market Offer", taskBody, Localize("返回自由市场", "Back to free agents"),
                () => ShowTasks(false), .75f, .025f, .97f, .105f);
        }

        private GameObject investigationDialog;
        private Text taskFeedback;

        internal void ShowRivalReport(int analyst, int id)
        {
            ShowTasks(true);
            OpenTaskPlayer(analyst, id, null, league.Scouting.TaskRival(id, date));
        }

        private void OpenTaskPlayer(int analyst, int id, Candidate prospect, Member rival)
        {
            if (!marketControls.interactable || !taskBody.gameObject.activeInHierarchy || comparison != null)
                return;
            var scouting = league.Scouting;
            bool Current() => (prospect != null || rival != null && scouting.TaskRival(id, date) == rival) &&
                league.ObserverOn(analyst, date) != null && scouting.Prospect(id) == prospect &&
                scouting.InvestigationsFor(date, analyst).Any(task => task.MemberId == id);
            void Expired()
            {
                CloseComparison();
                RefreshTasks();
                taskFeedback.text = Localize("任务已变化，请重新选择。", "Tasks have changed. Select again.");
            }
            if (!Current())
            {
                Expired();
                return;
            }

            var draft = prospect != null ? prospect.Player : league.ContractMarket.PlayerAfterAgingOn(rival, date).Draft;
            var knowledge = prospect != null ? scouting.ProspectReport(prospect, date) : scouting.GetReport(id, date);
            comparison = Rect("Investigation Profile", root, 0, 0, 1, 1);
            comparison.gameObject.AddComponent<Image>().color = new Color(.035f, .05f, .08f, .95f);
            marketControls.interactable = false;
            var profile = ComparisonShell("Investigation Player");
            profile.Find("TabsBg").gameObject.SetActive(false);
            profile.Find("Title/Text").GetComponent<Text>().text = Localize("考察资料", "Scouting profile");
            LegacyOpeningCareerMenu.Bind(profile, "Btn_Close", "Close Investigation Profile", CloseComparison);
            FillInvestigationProfile(profile, font, league, date, draft, id, knowledge, rival);
            var hint = Label("Investigation Offer Status", profile, "", 18, .04f, .16f, .96f, .23f, TextAnchor.MiddleCenter);
            bool retiring = rival != null && league.IsAiPendingRetirement(id, date);
            if (rival != null)
            {
                string club = league.GetMatchTeam(rival.TeamId).Name;
                var market = league.ContractMarket;
                var offer = market.FindOffer(rival.TeamId, id, date);
                if (offer != null)
                    Label("Investigation Transfer Price", profile, LegacyOpeningScoutingView.InvestigationPrice(market, offer, date),
                        18, .04f, .85f, .96f, .92f, TextAnchor.MiddleCenter);
                string availability = retiring ? market.UnavailableReason(id, date)
                    : market.WindowCloses(date) is not { } closing
                    ? Localize("转会窗口已关闭", "Transfer window closed")
                    : offer == null ? market.UnavailableReason(id, date)
                    : offer.Direct ? Localize($"未挂牌 · 可直接洽谈至 {FormatDate(closing)}", $"Unlisted · Approach by {FormatDate(closing)}")
                    : Localize($"已挂牌 · 窗口截止 {FormatDate(closing)}", $"Listed · Window closes {FormatDate(closing)}");
                string change = LegacyOpeningScoutingView.InvestigationMove(league, rival, date);
                hint.text = change == null
                    ? club + " · " + (offer == null ? "" : offer.Division.LeagueDisplayName + "\n") + availability
                    : change + "\n" + availability;
            }
            var controls = ProfileControls(profile);
            bool Visible() => profile != null && profile.gameObject.activeInHierarchy && controls.interactable;
            Button follow = null;
            follow = Button("Follow Investigation Player", profile, "", () =>
            {
                if (!Visible()) return;
                if (!Current()) { Expired(); return; }
                bool followed = league.ContractMarket.ToggleFollow(id);
                // Keep the same live report open so negotiations can follow without a second lookup.
                LegacyOpeningHomeView.StyleMarketFollow(follow, followed);
                Refresh();
                string name = draft.PlayerIdentity.Nickname;
                taskFeedback.text = followed ? Localize($"已关注 {name}。", $"Now following {name}.") :
                    Localize($"已取消关注 {name}。", $"Unfollowed {name}.");
                changed();
            }, .04f, .055f, .29f, .15f);
            LegacyOpeningHomeView.StyleMarketFollow(follow, league.ContractMarket.IsFollowed(id));
            bool active = knowledge.Remaining > 0;
            var investigate = Button("Manage Report Investigation", profile,
                active ? Localize("管理考察", "Manage investigation") :
                knowledge.FullKnowledge ? Localize("已完全了解", "Fully scouted") : Localize("再次考察", "Investigate again"), () =>
            {
                if (!Visible()) return;
                if (!Current() || scouting.ActiveInvestigator(id, date, prospect != null).HasValue != active)
                {
                    Expired();
                    return;
                }
                searchPicker = new LegacyOpeningScoutSearchView(comparison, controls, font, league, date, 0, _ =>
                {
                    CloseComparison();
                    RefreshTasks();
                    string name = draft.PlayerIdentity.Nickname;
                    var end = date.AddDays(scouting.Duration);
                    string due = FormatDate(end);
                    taskFeedback.text = active
                        ? Localize($"已取消对 {name} 的考察，空出 1 个名额。", $"Investigation of {name} cancelled. One slot freed.")
                        : prospect != null && end >= prospect.Expires
                        ? Localize($"已安排考察，但 {name} 将在报告出具前离市。", $"Investigation started, but {name} will leave before the report is available.")
                        : Localize($"已安排再次考察 {name}，预计 {due} 完成。", $"Investigating {name} again. Due {due}.");
                    changed();
                }, prospect, rival);
                searchPicker.PlayerEdited = () =>
                {
                    CloseComparison();
                    RefreshTasks();
                    if (Current()) OpenTaskPlayer(analyst, id, prospect, rival);
                    changed();
                };
            }, .31f, .055f, .62f, .15f);
            investigate.interactable = active || !knowledge.FullKnowledge;
            var review = Button("Review Investigation Offer", profile, prospect != null ? Localize("查看合同报价", "Review contract offer") :
                Localize("查看转会报价", "Review transfer offer"), () =>
            {
                if (!Visible()) return;
                if (!Current()) { Expired(); return; }
                if (prospect != null)
                {
                    if (!league.Recruitment.Market(date).Contains(prospect))
                    {
                        hint.text = Localize("该选手已不可签约。", "This player is no longer available.");
                        return;
                    }
                    CloseComparison();
                    ShowTasks(false);
                    RevealProspect(prospect);
                    if (selected != prospect) Select(prospect);
                    else Refresh();
                    ScrollToOffer(Array.IndexOf(Available(), prospect));
                    return;
                }
                var market = league.ContractMarket;
                if (!market.WindowOpen(date))
                {
                    hint.text = Localize("转会窗口已关闭。", "The transfer window is closed.");
                    return;
                }
                var listing = market.FindOffer(rival.TeamId, id, date);
                if (listing == null)
                {
                    hint.text = market.UnavailableReason(id, date);
                    return;
                }
                if (TaskListingRequested == null)
                {
                    hint.text = Localize("暂时无法打开报价。", "Offer unavailable.");
                    return;
                }
                CloseComparison();
                TaskListingRequested(listing);
            }, .64f, .055f, .96f, .15f);
            review.interactable = !retiring;
            FitLabels(profile);
        }

        internal static string InvestigationRole(LegacyOpeningLeague league, string role)
        {
            if (league.GameType == LegacyOpeningConfig.Game.FPS)
                return LegacyOpeningFpsPresentation.RoleLabel(role);
            int index = Array.IndexOf(LegacyStarterRoster.MobaSlots, role);
            return index < 0 ? role : Position(role, Roles[index]);
        }

        internal static void FillInvestigationProfile(RectTransform profile, Font font, LegacyOpeningLeague league,
            DateTime date, LegacyStarterRoster.Starter draft, int id, LegacyOpeningScouting.Report knowledge,
            LegacyOpeningLeague.LeagueMember rival)
        {
            BindCandidateRelations(profile, font, league, date, draft, id, knowledge, rival, .035f, .53f);
            var source = Resources.Load<GameObject>("UI/Club/team_init").transform
                .Find("Detail/Member/Scroll View/Viewport/Content/person");
            var slots = league.GameType == LegacyOpeningConfig.Game.FPS ? LegacyStarterRoster.FpsSlots : LegacyStarterRoster.MobaSlots;
            ShowPerson(ProfilePerson(source, profile, .5f, font), draft, league, date, slots,
                i => InvestigationRole(league, slots[i]), knowledge.Current >= 1f);
            MarketLabel(font, "Investigation Name", profile, draft.PlayerIdentity.Nickname, 25,
                .05f, .77f, .95f, .85f, TextAnchor.MiddleCenter);
            string ability = LegacyOpeningScoutingView.Percent(knowledge.Current);
            string potential = LegacyOpeningScoutingView.Percent(knowledge.Potential);
            MarketLabel(font, "Investigation Knowledge", profile, Localize($"能力了解 {ability} · 潜力了解 {potential}",
                $"Ability known {ability} · Potential known {potential}"), 20, .04f, .31f, .96f, .38f, TextAnchor.MiddleCenter);
            MarketLabel(font, "Investigation Attributes", profile, ScoutedAbilities(league, draft, id, knowledge),
                18, .04f, .235f, .96f, .31f, TextAnchor.MiddleCenter);
        }

        private void CancelMarketSearch(int analyst, string name, Seek expected)
        {
            if (!marketControls.interactable || !taskBody.gameObject.activeInHierarchy)
                return;
            investigationDialog = LegacyOpeningScoutSearchView.ConfirmStop(root, marketControls, shell.localScale, font,
                true, name, () =>
                {
                    investigationDialog = null;
                    var scouting = league.Scouting;
                    bool cancelled = league.ObserverOn(analyst, date) != null &&
                        scouting.CurrentSeek(analyst) == expected && scouting.StopSeek(analyst, date);
                    RefreshTasks();
                    RefreshMarketSearch();
                    taskFeedback.text = cancelled
                        ? Localize($"已停止 {name} 的搜寻。", $"{name} stopped searching.")
                        : Localize("任务已变化，请重新选择。", "Tasks have changed. Select again.");
                    if (cancelled)
                        changed();
                });
        }

        private void CancelInvestigation(int analyst, int member, string name, bool freeAgent)
        {
            if (!marketControls.interactable || !taskBody.gameObject.activeInHierarchy)
                return;
            investigationDialog = LegacyOpeningScoutSearchView.ConfirmStop(root, marketControls, shell.localScale, font,
                false, name, () =>
                {
                    investigationDialog = null;
                    var scouting = league.Scouting;
                    bool cancelled = league.ObserverOn(analyst, date) != null &&
                        scouting.ActiveInvestigator(member, date, freeAgent) == analyst && scouting.Cancel(member, date);
                    RefreshTasks();
                    taskFeedback.text = cancelled
                        ? Localize($"已取消对 {name} 的考察，空出 1 个名额。", $"Investigation of {name} cancelled. One slot freed.")
                        : Localize("任务已变化，请重新选择。", "Tasks have changed. Select again.");
                    if (cancelled)
                        changed();
                });
        }

        private void CloseInvestigationDialog()
        {
            if (investigationDialog == null)
                return;
            investigationDialog.SetActive(false);
            UnityEngine.Object.Destroy(investigationDialog);
            investigationDialog = null;
            marketControls.interactable = true;
        }

        private void OpenSearch()
        {
            if ((seekButton == null || !seekButton.isActiveAndEnabled || !seekButton.IsInteractable()) &&
                (!marketSearch.IsInteractable() || !marketSearch.gameObject.activeInHierarchy))
                return;
            // UITransferObserver.SeekPlayer shows a single-button UIDialog before opening Seek.
            if (!league.ObserversOn(date).Any())
            {
                investigationDialog = LegacyOpeningCareerMenu.Instantiate("Title/dialog", root, "Analyst Required", font);
                marketControls.interactable = false;
                var shade = investigationDialog.GetComponent<Image>();
                shade.enabled = shade.raycastTarget = true;
                shade.color = new Color(0, 0, 0, .6f);
                var box = (RectTransform)investigationDialog.transform.Find("Animation");
                box.localScale = shell.localScale;
                box.Find("title").GetComponent<Text>().text = Localize("搜寻自由选手", "Scout free agents");
                box.Find("content").GetComponent<Text>().text = Localize("请先聘用分析师。", "Hire an analyst first.");
                box.Find("btn/btnCancel").gameObject.SetActive(false);
                var ok = LegacyOpeningCareerMenu.Bind(box, "btn/btnConfirm", "Dismiss Analyst Required", CloseInvestigationDialog);
                ((RectTransform)ok.transform).anchoredPosition = Vector2.zero;
                ok.GetComponentInChildren<Text>().text = Localize("确定", "OK");
                return;
            }
            OpenSearchFor(report == null ? 0 : ReportSearchAnalyst());
        }

        // A retained report can outlive its analyst. Only offer today's staff.
        private int ReportSearchAnalyst()
        {
            var scouting = league.Scouting;
            var ids = league.ObserversOn(date).Select(a => a.Staff.Id).ToArray();
            if (ids.Contains(reportAnalystId) && scouting.CurrentSeek(reportAnalystId) != null)
                return reportAnalystId;
            return ids.OrderByDescending(id => scouting.CurrentSeek(id) != null)
                .ThenBy(id => scouting.CurrentSeek(id)?.Start ?? DateTime.MaxValue)
                .ThenByDescending(id => scouting.CanSeek(id, date))
                .ThenByDescending(id => id == reportAnalystId)
                .FirstOrDefault();
        }

        private void OpenSearchFor(int preferred)
        {
            searchPicker?.Close();
            searchPicker = new LegacyOpeningScoutSearchView(root, marketControls, font, league, date, preferred, staffId =>
            {
                // Leave the candidate, negotiated terms, selected starter and scroll position untouched.
                if (report != null)
                    reportAnalystId = staffId;
                RefreshMarketSearch();
                if (taskBody.gameObject.activeSelf)
                    RefreshTasks();
                else if (originalList.gameObject.activeInHierarchy)
                    RefreshAnalystDesk();
                changed();
            }, replaceList: showFreeList && CanBrowseAgents && !taskBody.gameObject.activeSelf);
        }

        private void RefreshMarketSearch()
        {
            bool visible = requester == null && coverFor == null;
            marketSearch.gameObject.SetActive(visible);
            if (!visible)
                return;
            var scouting = league.Scouting;
            if (report != null)
            {
                int analyst = ReportSearchAnalyst();
                var active = analyst == 0 ? null : scouting.CurrentSeek(analyst);
                var caption = marketSearch.GetComponentInChildren<Text>(true);
                if (active != null)
                {
                    string deadline = FormatDate(active.Start.AddDays(scouting.SeekDays));
                    caption.text = scouting.ScoutName(active) + Localize($" · 管理搜寻 · 预计 {deadline}", $" · Manage search · Due {deadline}");
                }
                else
                    caption.text = analyst == 0 ? Localize("暂无分析师 · 查看详情", "No analyst · Details") :
                        Localize("再次搜寻自由选手", "Scout free agents again");
                return;
            }
            var tasks = league.ObserversOn(date).Select(a => scouting.CurrentSeek(a.Staff.Id))
                .Where(task => task != null).OrderBy(task => task.Start).ToArray();
            string due = tasks.Length == 0 ? "" : FormatDate(tasks[0].Start.AddDays(scouting.SeekDays));
            marketSearch.GetComponentInChildren<Text>(true).text = tasks.Length == 0
                ? Localize("搜寻自由选手", "Scout free agents")
                : Localize($"管理搜寻 · {tasks.Length} 项 · 最早 {due}", $"Manage searches ({tasks.Length}) · Next due {due}");
            if (seekButton != null)
                SyncMarketSearch(tasks.Length != 0);
        }

        private void NextAnalyst()
        {
            var ids = league.ObserversOn(date).Select(slot => slot.Staff.Id).ToArray();
            if (ids.Length == 0)
                return;
            analystId = ids[(Array.IndexOf(ids, analystId) + 1) % ids.Length];
            RefreshSearch(true);
        }

        private void StartSearch()
        {
            if (requester == null || !startSearch.IsInteractable())
                return;
            bool started = league.Scouting.TrySeek(analystId, date);
            RefreshSearch(true);
            if (started)
                changed();
        }

        private void RefreshSearch(bool visible)
        {
            chooseAnalyst.gameObject.SetActive(visible);
            startSearch.gameObject.SetActive(visible);
            searchInfo.gameObject.SetActive(visible);
            if (!visible)
                return;

            var scouting = league.Scouting;
            var analyst = league.ObserverOn(analystId, date);
            bool multiple = league.ObserversOn(date).Skip(1).Any();
            chooseAnalyst.interactable = multiple;
            chooseAnalyst.GetComponentInChildren<Text>(true).text = analyst == null ? Localize("无分析师", "No analyst") :
                analyst.Value.Staff.Name + (multiple ? Localize(" · 切换", " · Switch") : "");
            var active = scouting.CurrentSeek(analystId);
            startSearch.interactable = analyst != null && scouting.CanSeek(analystId, date);
            startSearch.GetComponentInChildren<Text>(true).text = active == null ? Localize("搜寻自由选手", "Scout free agents") :
                Localize("搜寻中", "Searching");
            var due = (active?.Start ?? date).AddDays(scouting.SeekDays);
            string when = FormatDate(due);
            searchInfo.text = analyst == null ? Localize("请先聘用分析师。", "Hire an analyst first.") :
                active == null && !startSearch.interactable ? Localize("该分析师目前无法搜寻。", "This analyst cannot search now.") :
                due > league.ContractAt(requester, date).EndDate ?
                    Localize($"预计 {when} 完成，晚于合同到期日。", $"Expected {when}, after the contract expires.") :
                    Localize($"预计 {when} 完成，不保证有人达标。", $"Expected {when}. No match guaranteed.");
        }

        internal void ShowMailReturn() => back.GetComponentInChildren<Text>(true).text = Localize("返回邮箱", "Back to mail");
        internal void ShowTeamReturn() => back.GetComponentInChildren<Text>(true).text = Localize("返回战队", "Back to team");

        internal void ShowMarket(LegacyOpeningLeague state, DateTime day, Seek source)
        {
            analystProfile?.Close();
            reactions.CloseRefusal();
            CloseInvestigationDialog();
            searchPicker?.Close();
            CloseComparison();
            CloseSlots();
            refreshCaptions();
            league = state;
            date = day.Date;
            lastSigning = null;
            ClearPlacement();
            coverFor = null;
            coverSigning = null;
            filterCover = false;
            reviewSigning.gameObject.SetActive(false);
            report = source;
            reportAnalystId = source?.observerId ?? 0;
            showFreeList = CanBrowseAgents;
            freeSort = null;
            freeDescending = false;
            freeSort = null;
            if (agentRows != null) agentRows.anchoredPosition = Vector2.zero;
            scoutedOnly = followedFreeAgents = false;
            useMarketFilters = report == null && requester == null && FreeAgentFiltersRequested != null &&
                !league.NeedsStartingPlayers && league.ContractMarket.FreeAgentsOnly;
            followOrder = FollowOrder.Default;
            comparisonRanks = null;
            showStarters = false;
            marketHeading.text = Localize("转会中心", "Transfers");
            freeTab.GetComponentInChildren<Text>(true).text = Localize("自由市场", "Free agents");
            taskTab.GetComponentInChildren<Text>(true).text = Localize("分析师任务", "Analyst tasks");
            transfers.GetComponentInChildren<Text>(true).text = Localize("挂牌转会", "Listed players");
            unlisted.GetComponentInChildren<Text>(true).text = Localize("未挂牌转会", "Unlisted");
            unlisted.gameObject.SetActive(report == null && (requester != null || DirectMarketRequested != null));
            historyTab.GetComponentInChildren<Text>(true).text = Localize("转会历史", "Transfer history");
            taskTab.gameObject.SetActive(report == null && requester == null);
            transfers.gameObject.SetActive(report == null);
            renewals.gameObject.SetActive(report == null && requester == null);
            reportHeading.gameObject.SetActive(report != null || requester != null);
            if (report != null)
                reportHeading.text = $"{league.Scouting.ScoutName(report)} · {FormatDate(report.End)}";
            back.GetComponentInChildren<Text>(true).text = report == null ? Localize("返回", "Back") : Localize("返回邮箱", "Back to mail");
            if (requester != null)
                back.GetComponentInChildren<Text>(true).text = fromRelations ? Localize("队内关系", "Relationships") :
                    Localize("返回合同", "Back to contract");
            selected = Available().FirstOrDefault();
            ResetScroll();
            roleLabel.text = Localize("合同定位", "Contract role");
            contractRole.ClearOptions();
            contractRole.AddOptions(new System.Collections.Generic.List<string>
            {
                Localize("首发", "Starter"), Localize("替补", "Bench")
            });
            ResetTerms();
            negotiated = false;
            status.text = league.NeedsStartingPlayers ? LegacyTitleGameSettings.Localize("战队需要最少5人", "At least five players are required.") : "";
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            var size = root.rect.size;
            shell.localScale = Vector3.one * (size.x > 0 && size.y > 0 ? Mathf.Min(1, size.x / 1120, size.y / 810) : 1);
            ShowTasks(false);
            Refresh();
        }

        internal void FindCover(Member player)
        {
            if (coverFor != player)
                coverSigning = null;
            coverFor = player;
            useMarketFilters = followedFreeAgents = false;
            ShowTasks(false);
            filterCover = false;
            ResumeMarket();
        }

        private int CoverSlot()
        {
            if (coverFor == null || league.ActiveListing(coverFor.Id) == null)
            {
                coverFor = null;
                filterCover = false;
                return -1;
            }
            int slot = Array.IndexOf(league.PlayerTeam.Members.ToArray(), coverFor);
            if (slot < 0)
                filterCover = false;
            return slot;
        }

        private Candidate[] Available()
        {
            var offers = MatchingOffers();
            if (comparisonRanks != null)
                return offers.OrderBy(c => comparisonRanks.TryGetValue(c, out int rank) ? rank : int.MaxValue).ToArray();
            // Keep the market order within each group, including when selecting the next player after signing.
            return followOrder switch
            {
                FollowOrder.First => offers.OrderByDescending(IsFollowed).ToArray(),
                FollowOrder.Last => offers.OrderBy(IsFollowed).ToArray(),
                _ => offers
            };
        }

        private Candidate[] WithReportHistory(Candidate[] available) => report == null ? available :
            available.Concat(league.Scouting.SeekResults(report).Except(available)).ToArray();

        private Candidate[] MatchingOffers()
        {
            int slot = CoverSlot();
            if (report != null)
                return league.Scouting.SeekResults(report).Where(candidate => league.Recruitment.CanListScoutCandidate(candidate, date)).ToArray();
            var market = league.Recruitment.Market(date);
            if (requester != null && league.ContractMarket.SatisfiesTeammateClaim(requester, teammateClaim, date))
                return Array.Empty<Candidate>();
            return market.Where(candidate => (!scoutedOnly || candidate.ScoutKnowledge.HasValue) &&
                (!followedFreeAgents || IsFollowed(candidate)) &&
                (!useMarketFilters || league.ContractMarket.MatchesFreeAgentFilters(candidate, date)) &&
                (requester == null || league.ContractMarket.MatchesTeammateClaim(candidate.Player, teammateClaim)) &&
                (!filterCover || candidate.Player.Positions.Contains(Slots[slot]))).ToArray();
        }

        private void OpenFreeAgentFilters()
        {
            if (!editFilters.isActiveAndEnabled || !editFilters.IsInteractable() || FreeAgentFiltersRequested == null)
                return;
            marketControls.interactable = false;
            FreeAgentFiltersRequested(followedFreeAgents, () =>
            {
                marketControls.interactable = true;
                editFilters.Select();
            });
        }

        // A report links to a specific live player. Bypass conflicting view filters without deleting saved rules.
        private void RevealProspect(Candidate prospect)
        {
            if (!Available().Contains(prospect) && league.Recruitment.Market(date).Contains(prospect))
                scoutedOnly = filterCover = useMarketFilters = followedFreeAgents = false;
        }

        internal void ApplyFreeAgentSearch(bool followed)
        {
            ShowTasks(false);
            followedFreeAgents = followed;
            useMarketFilters = league.ContractMarket.HasActiveFilters;
            RefreshFilteredOffers();
            editFilters.Select();
        }

        private void RefreshFilteredOffers()
        {
            var offers = Available();
            int index = Array.IndexOf(offers, selected);
            if (index < 0)
            {
                bool cancelled = negotiated || plannedSlot >= 0;
                Select(offers.FirstOrDefault());
                if (cancelled)
                    status.text = Localize("原选手已不在名单中，报价和首发预选已取消，未扣费。",
                        "Player no longer on the list. Offer and lineup plan cleared. No fee charged.");
            }
            else
                Refresh();
            ScrollToOffer(Math.Max(0, index));
        }

        private void ResetScroll()
        {
            candidateScroll.StopMovement();
            candidates.anchoredPosition = Vector2.zero;
        }

        private void ToggleScoutCandidates()
        {
            scoutedOnly = !scoutedOnly;
            RefreshFilteredOffers();
        }

        internal void ResumeMarket()
        {
            // A purchase or a sale may change the bench. Keep the report and the last signing in view.
            if (useMarketFilters)
                useMarketFilters = league.ContractMarket.HasActiveFilters;
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            if (taskBody.gameObject.activeSelf)
                RefreshTasks();
            if (lastSigning != null && !league.AllPlayerMembers.Contains(lastSigning))
            {
                lastSigning = null;
                reviewSigning.gameObject.SetActive(false);
            }
            string receipt = signingReceipt;
            if (selected == null || !Available().Contains(selected))
                RefreshFilteredOffers();
            else
            {
                // Recheck cash and roster space without dropping pending terms.
                status.text = "";
                if (negotiated && !league.Recruitment.IsFull && league.RunningMobaDraft == null)
                    ShowOfferResult();
                Refresh();
            }
            if (receipt != null && lastSigning != null && showFreeList && CanBrowseAgents)
                ShowNewSigning(lastSigning, receipt);
        }

        internal void Close()
        {
            analystProfile?.Close();
            ClosePlayerContract();
            CloseAgentCard();
            SetContractOpen(false);
            squadListings?.Close();
            shell.gameObject.SetActive(true);
            reactions.CloseRefusal();
            budget.Close();
            CloseInvestigationDialog();
            searchPicker?.Close();
            CloseComparison();
            if (requester != null)
                ReviewSigningRequested = null;
            requester = null;
            teammateClaim = 0;
            renewalFee = null;
            CloseSlots();
            history?.Close();
            root.gameObject.SetActive(false);
        }

        private void OpenHistory()
        {
            history ??= new LegacyOpeningTransferHistoryView(root, font);
            history.Show(league, date);
        }

        private LegacyOpeningRecruitment.Choice Choice() =>
            new(options[0], options[1], options[2], options[3], options[4], contractRole.value == 0, options[5]);

        private void ResetTerms()
        {
            var previous = selected == null ? null : league.Recruitment.LastRefusal(selected, date);
            contractRole.SetValueWithoutNotify(previous?.Option(0) ?? 1);
            for (int i = 0; i < options.Length; i++)
                options[i] = previous?.Option(i + 1) ?? 0;
        }

        // UITransfers / UITransferFreeMarket._bgColor
        private Color32 CandidateRowColor(Candidate candidate, int index) =>
            candidate == selected ? new Color32(21, 212, 255, 64) :
            index % 2 == 0 ? new Color32(98, 157, 171, 64) : new Color32(73, 102, 127, 64);

        private bool IsFollowed(Candidate candidate) =>
            league.ContractMarket.IsFollowed(league.RecruitedMemberId(candidate.Sequence));

        private void LayoutFollowSort()
        {
            // Keep sorting available beside the receipt, but leave the renewal budget its full row.
            sortFollows.gameObject.SetActive(requester == null);
            bool split = reviewSigning.gameObject.activeSelf && requester == null;
            ((RectTransform)sortFollows.transform).anchorMax = new Vector2(split ? .255f : .38f, .885f);
            ((RectTransform)reviewSigning.transform).anchorMin = new Vector2(split ? .26f : .155f, .82f);
        }

        private void ToggleFreeFollow(Candidate candidate)
        {
            var available = Available();
            if (!available.Contains(candidate))
            {
                Select(available.FirstOrDefault());
                status.text = Localize("该选手已不可签约。", "This player is no longer available.");
                return;
            }
            league.ContractMarket.ToggleFollow(league.RecruitedMemberId(candidate.Sequence));
            if (followedFreeAgents)
                RefreshFilteredOffers();
            else
                Refresh();
            changed();
        }

        private void Refresh()
        {
            ArrangeFreeMarket(false);
            RefreshTerms();
            if (!showFreeList || !CanBrowseAgents || taskBody.gameObject.activeSelf)
                return;
            ArrangeFreeMarket(true);
            RefreshAgentList(Available());
        }

        private void RefreshTerms()
        {
            var market = league.Recruitment;
            var available = Available();
            LayoutFollowSort();
            bool canFilter = FreeAgentFiltersRequested != null && requester == null && report == null;
            bool filtering = useMarketFilters || followedFreeAgents;
            editFilters.gameObject.SetActive(canFilter);
            toggleFilters.gameObject.SetActive(canFilter && (filtering || league.ContractMarket.HasActiveFilters));
            editFilters.GetComponentInChildren<Text>(true).text = followedFreeAgents
                ? Localize($"已关注 {available.Length}", $"Followed ({available.Length})")
                : useMarketFilters ? Localize($"筛选 {available.Length} 人", $"Filters ({available.Length})") : Localize("筛选", "Filters");
            toggleFilters.GetComponentInChildren<Text>(true).text = filtering
                ? Localize("退出筛选", "Turn off filters") : Localize("套用条件", "Apply rules");
            compare.interactable = available.Length > 0;
            compare.GetComponentInChildren<Text>(true).text = Localize("比较选手", "Compare players");
            sortFollows.GetComponentInChildren<Text>(true).text = comparisonRanks != null
                ? Localize("恢复默认排序", "Reset order") : followOrder switch
            {
                FollowOrder.First => Localize("已关注在前", "Followed first"),
                FollowOrder.Last => Localize("已关注在后", "Followed last"),
                _ => Localize("按关注排序", "Sort by follow status")
            };
            var rows = WithReportHistory(available);
            int coverSlot = CoverSlot();
            coverFilter.gameObject.SetActive(coverSlot >= 0 && report == null);
            if (coverSlot >= 0)
                coverFilter.GetComponentInChildren<Text>(true).text = filterCover ? Localize("不限位置", "All roles") :
                    Localize("只看擅长位置 · ", "Filter by role · ") + SlotLabel(coverSlot);
            returnToListing.gameObject.SetActive(coverFor != null);
            bool raised = coverFor != null || requester != null;
            status.rectTransform.anchorMin = new Vector2(0.41f, raised ? 0.064f : 0.035f);
            status.rectTransform.anchorMax = new Vector2(0.975f, raised ? 0.16f : 0.13f);
            if (coverFor != null)
                returnToListing.GetComponentInChildren<Text>(true).text = Localize("返回查看挂牌 · ", "Back to listing · ") +
                    coverFor.Draft.PlayerIdentity.Nickname;
            bool filter = report == null && (scoutedOnly || available.Any(candidate => candidate.ScoutKnowledge.HasValue));
            scoutFilter.gameObject.SetActive(filter);
            scoutFilter.GetComponentInChildren<Text>(true).text = scoutedOnly
                ? filtering || filterCover ? Localize("不限来源", "All sources") : Localize("显示全部", "Show all")
                : Localize("球探推荐", "Scouted only");
            availableHeading.gameObject.SetActive(!filter);
            int open = report == null ? 0 : available.Count(CanOffer);
            availableHeading.text = report == null ? Localize("自由选手", "Free agents") :
                Localize($"可报价 {open}/{rows.Length}", $"Open to offers {open}/{rows.Length}");
            emptyList.gameObject.SetActive(rows.Length == 0);
            emptyList.text = filtering ? Localize("没有符合条件的自由选手。请调整条件或退出筛选。",
                "No free agents match. Edit the rules or turn off filters.") : filterCover ? Localize("没有符合条件的选手，请放宽筛选。", "No matches. Widen the filters.") :
                Localize("暂无可签约选手", "No players available");
            bool fulfilled = requester != null && league.ContractMarket.SatisfiesTeammateClaim(requester, teammateClaim, date);
            RefreshMarketSearch();
            RefreshSearch(requester != null && !fulfilled);
            unlisted.interactable = transfers.interactable = !fulfilled;
            renewalBudget.gameObject.SetActive(requester != null && renewalFee.HasValue);
            if (requester != null)
            {
                if (renewalFee is long fee)
                    renewalBudget.text = Localize($"续约签字费 {Dollars(fee)}", $"Renewal fee: {Dollars(fee)}");
                var progress = league.ContractMarket.TeammateProgress(teammateClaim);
                string role = SlotLabel(Array.IndexOf(Slots, progress.Role));
                string name = requester.Draft.PlayerIdentity.Nickname;
                reportHeading.text = Localize($"{name} · 主位置 {role}\n至少 {progress.Stars} 星 · 已有 {progress.Have}/{progress.Required} 人",
                    $"{name} · Primary role: {role}\nMin. stars: {progress.Stars} · Players: {progress.Have}/{progress.Required}");
                emptyList.text = fulfilled
                    ? fromRelations ? Localize("已满足此项要求，请返回队内关系。", "Requirement met. Return to relationships.") :
                        Localize("已满足此项要求，请返回合同。", "Requirement met. Return to the contract.")
                    : scoutedOnly ? Localize("球探推荐中无人达标，请点「显示全部」。", "No scouted matches. Select Show all.")
                    : league.ContractMarket.WindowOpen(date)
                        ? Localize("暂无达标自由选手。可查看挂牌或未挂牌选手，也可派球探搜寻。",
                            "No matching free agents. Check listed or unlisted players, or send a scout.")
                        : Localize("暂无达标自由选手。转会窗已关闭，可派球探搜寻。", "No matching free agents. The transfer window is closed. Scout for more.");
            }
            count.text = $"{LegacyTitleGameSettings.Localize("队员", "Squad")} {league.AllPlayerMembers.Count()}/{LegacyOpeningRecruitment.RosterLimit}";
            Clear(candidates);
            int candidateRows = Math.Max(5, rows.Length);
            candidates.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, candidateViewport.rect.height * candidateRows / 5f);
            for (int i = 0; i < rows.Length; i++)
            {
                var candidate = rows[i];
                var player = candidate.Player;
                float top = 1f - (float)i / candidateRows;
                string label = $"{player.PlayerIdentity.Nickname}  ·  {Role(player)}";
                if (coverSlot >= 0 && player.Positions.Contains(Slots[coverSlot]) && player.Positions[0] != Slots[coverSlot])
                    label += Localize(" · 兼任 ", " · Also plays ") + SlotLabel(coverSlot);
                if (report != null && !available.Contains(candidate))
                {
                    bool signed = market.WasSigned(candidate);
                    var member = signed ? league.AllPlayerMembers.FirstOrDefault(item => item.Id == league.RecruitedMemberId(candidate.Sequence)) : null;
                    string state = member != null ? Localize("查看合同", "View contract") :
                        signed ? Localize("签约后已离队", "Signed, then left") :
                        Localize("已过期 · 最后签约日 ", "Expired · Last day to sign ") + FormatDate(candidate.Expires.AddDays(-1));
                    var previous = Button("Past Scout Candidate", candidates, $"{label} · {state}",
                        () => ReviewSigningRequested?.Invoke(member), 0, top - 0.9f / candidateRows, 1, top);
                    previous.interactable = member != null && ReviewSigningRequested != null;
                    continue;
                }
                if (candidate.ScoutKnowledge.HasValue)
                {
                    string deadline = FormatDate(candidate.Expires.AddDays(-1));
                    label += Localize($" · 签约截止 {deadline}", $" · Sign by {deadline}");
                }
                if (!CanOffer(candidate))
                    label += Localize(" · 机会用完", " · No offers left");
                var button = Button("Free Agent", candidates, label,
                    () => Select(candidate), 0, top - 0.9f / candidateRows, .735f, top);
                var follow = Button("Follow Free Agent", candidates, "", () => ToggleFreeFollow(candidate),
                    .745f, top - .9f / candidateRows, 1, top);
                LegacyOpeningHomeView.StyleMarketFollow(follow, IsFollowed(candidate));
                button.image.color = CandidateRowColor(candidate, i);
            }

            RefreshRoster();

            budget.Close();
            budgetButton.gameObject.SetActive(selected != null);
            contract.gameObject.SetActive(selected != null);
            if (selected == null)
                return;

            if (plannedSlot >= 0 && !PlacementValid())
                DiscardChangedPlacement();
            var draft = selected.Player;
            var identity = draft.PlayerIdentity;
            string origin = LegacyRegionLabels.Origin(league.IdentityEditConfig.DisplayNation(identity.Nation, identity.Nation),
                identity.Nation, identity.Region);
            details.text = $"{identity.Nickname}  ·  {Role(draft)}\n" +
                $"{origin}  |  {LegacyTitleGameSettings.Localize("能力", "Rating")} {draft.GetOverallRating(league.RatingMagnification):0.0}";
            if (selected.ScoutKnowledge.HasValue)
            {
                var info = league.Scouting.ProspectReport(selected, date);
                string ability = LegacyOpeningScoutingView.Percent(info.Current);
                string potential = LegacyOpeningScoutingView.Percent(info.Potential);
                details.text += Localize($"\n能力了解 {ability} · 潜力了解 {potential}", $"\nAbility known {ability} · Potential known {potential}");
                if (info.Remaining > 0)
                    details.text += Localize(" · 预计完成 ", " · Due ") + FormatDate(date.AddDays(info.Remaining));
            }
            var offer = market.Quote(selected, date, Choice());
            budget.Refresh(budgetButton, league, date, offer);
            if (requester != null && renewalFee.HasValue)
            {
                long combined = renewalFee.Value + offer.SigningFee;
                renewalBudget.text += combined > league.Balance
                    ? Localize($"\n两笔合计还差 {Dollars(combined - league.Balance)}",
                        $"\nShort by {Dollars(combined - league.Balance)} for both fees")
                    : Localize($"\n两笔合计 {Dollars(combined)}", $"\nBoth fees: {Dollars(combined)}");
            }
            clauses[0].text = Dollars(offer.Terms.MonthlySalary);
            string expiry = FormatDate(offer.Terms.EndDate);
            clauses[1].text = FormatContractSeasons(offer.Terms.Seasons) + Localize($" · {expiry} 到期", $" · Ends {expiry}");
            clauses[2].text = Dollars(offer.Terms.Penalty);
            clauses[3].text = Dollars(offer.SigningFee);
            clauses[4].text = Dollars(offer.Terms.MatchBonus);
            int left = market.OffersLeft(selected, date);
            ShowChances(draft.Growth.Patience, left);
            reactions.Refresh(market.KnownReactions(selected, date, Choice()));
            if (left == 0)
                ClearPlacement();
            bool planned = plannedSlot >= 0;
            placementButton.gameObject.SetActive(!league.NeedsStartingPlayers);
            placementButton.interactable = left > 0 && !market.IsFull && !league.MobaLineupLocked;
            placementButton.GetComponentInChildren<Text>(true).text = league.MobaLineupLocked ? Localize("阵容已锁定", "Lineup locked") :
                planned ? Localize("更改去向", "Change placement") : Localize("预选首发位置", "Pick starting slot");
            sign.GetComponentInChildren<Text>(true).text = planned ? Localize("签约并首发", "Sign and start") : Localize("确认签约", "Sign player");
            string placement;
            if (planned)
            {
                string role = AssignedRole(draft, plannedSlot);
                string outgoing = plannedStarter.Draft.PlayerIdentity.Nickname;
                placement = Localize($"\n首发 · {role} · {outgoing} 转替补", $"\nStarts at {role} · {outgoing} to bench");
            }
            else
                placement = " · " + (league.NeedsStartingPlayers ? Localize("补入首发 · ", "Starts at ") +
                    AssignedRole(draft, league.PlayerTeam.Members.Count) : Localize("加入替补", "Joins the bench"));
            string promise = offer.Terms.IsStarting ? Localize("首发合同", "Starter contract") : Localize("替补合同", "Bench contract");
            total.text = promise + Localize($" · 免转会费{placement}\n账户 {Dollars(league.Balance)}  |  签约即付 {Dollars(offer.SigningFee)}",
                $" · No transfer fee{placement}\nBalance {Dollars(league.Balance)}  |  Due now {Dollars(offer.SigningFee)}");
            total.rectTransform.anchorMin = new Vector2(0, coverSlot >= 0 || planned ? 0.232f : 0.25f);
            if (coverSlot >= 0)
            {
                string difference = FormatMoney(offer.Terms.MonthlySalary - league.SalaryOn(coverFor, date), true);
                if (planned)
                    details.text += Localize($"\n与待售选手月薪差额 {difference}", $"\nMonthly pay vs. listed player: {difference}");
                else
                {
                    string targetRole = AssignedRole(draft, coverSlot);
                    total.text += Localize($"\n拟补位 {targetRole} · 与待售选手月薪差额 {difference}",
                        $"\nCover at {targetRole} · Monthly pay vs. listed player: {difference}");
                }
            }
            bool usable = left > 0 && !market.IsFull && league.RunningMobaDraft == null;
            foreach (var button in clauseButtons)
                button.interactable = usable;
            contractRole.interactable = usable;
            titleBonus.Refresh(market.Rules, offer, options[5], usable);
            bool affordable = market.CanAfford(offer);
            negotiate.interactable = usable && affordable;
            negotiate.GetComponentInChildren<Text>(true).text = left == 0 ? Localize("机会已用完", "No offers left") :
                market.IsFull ? Localize("队伍已满（10 人）", "Squad full (10/10)") : affordable
                ? Localize("提交报价", "Make offer") : Localize("签字费不足", "Insufficient funds");
            sign.interactable = usable && affordable && negotiated && offer.Accepted;
            if (left == 0 && status.text.Length == 0)
                status.text = NoOffersMessage(selected);
            if (usable && !affordable && status.text.Length == 0)
                status.text = FeeShortfall(offer.SigningFee - league.Balance);
            if (market.IsFull && status.text.Length == 0)
                status.text = Localize("队伍已达 10 人。挂牌不会立即腾出名额，需等选手离队后再签约。",
                    "Squad full. Listing a player does not free a slot until they leave.");
            else if (league.RunningMobaDraft != null && status.text.Length == 0)
                status.text = Localize("选禁已开始，暂时无法签约。", "Signing is unavailable during the draft.");
        }

        private bool CanOffer(Candidate candidate) => league.Recruitment.OffersLeft(candidate, date) > 0;

        private string NoOffersMessage(Candidate candidate) =>
            league.GetCareerSeasonStart(candidate.Expires.AddDays(-1)) == league.GetCareerSeasonStart(date)
                ? Localize("该选手的协商机会已用完，签约截止前无法再报价。", "No offers left for this player before the deadline.")
                : Localize("本期协商机会已用完。下个转会期可再报价。", "No offers left. Try again next transfer window.");

        private void ShowChances(int initial, int left)
        {
            offersLeft.text = Localize($"协商机会 {left}/{initial}", $"Offers left: {left}/{initial}");
            chances.anchoredPosition = Vector2.right * (initial == 1 ? 50 : initial == 2 ? 23 : 0);
            for (int i = 0; i < chances.childCount; i++)
            {
                var box = chances.GetChild(i);
                box.gameObject.SetActive(i < initial);
                box.GetComponent<Image>().color = i < initial - left
                    ? new Color32(216, 0, 0, 255) : new Color32(134, 135, 142, 255);
            }
        }

        private void RefreshRoster()
        {
            Clear(reserves);
            bool starters = showStarters || league.Reserves.Count == 0;
            switchRoster.gameObject.SetActive(league.Reserves.Count > 0);
            switchRoster.GetComponentInChildren<Text>(true).text = starters ? Localize("看替补", "Bench") : Localize("看首发", "Starters");
            reserveHeading.text = league.MobaLineupLocked ? Localize("本局阵容已锁定，赛后可换人", "Lineup locked until this game ends.") :
                starters ? Localize("首发 · 点击查合同或换位", "Starters · Contracts and positions") :
                Localize("替补 · 点击姓名换入主位置", "Bench · Click to start in primary role");
            if (starters)
            {
                for (int i = 0; i < league.PlayerTeam.Members.Count; i++)
                {
                    var player = league.PlayerTeam.Members[i];
                    float top = 1f - i / 5f;
                    string role = AssignedRole(player.Draft, i);
                    var row = Button("Review Market Starter " + i, reserves, $"{role}  ·  {player.Draft.PlayerIdentity.Nickname}", () =>
                    {
                        if (league.AllPlayerMembers.Contains(player))
                            ReviewSigningRequested?.Invoke(player);
                    }, 0, top - 0.18f, 1, top);
                    row.interactable = ReviewSigningRequested != null;
                }
                return;
            }

            // The embedded teammate search must return to its existing negotiation.
            var contractTemplate = ReviewSigningRequested == null || league.Reserves.Count == 0 ? null :
                Resources.Load<GameObject>("UI/Club/free_market_results").transform.Find("Item/signbtn");
            for (int i = 0; i < league.Reserves.Count; i++)
            {
                var reserve = league.Reserves[i];
                float top = 1f - i / 5f;
                long salary = league.SalaryOn(reserve, date);
                var quick = Button("Start Reserve", reserves, $"{reserve.Draft.PlayerIdentity.Nickname} · {Role(reserve.Draft)}\n" +
                    $"{Dollars(salary)}/{Localize("月", "mo")}",
                    () => Promote(reserve, RoleIndex(reserve.Draft)), 0, top - 0.18f, contractTemplate == null ? .73f : .52f, top);
                var choose = Button("Choose Reserve Slot", reserves, Localize("指定位置", "Pick slot"),
                    () => OpenSlots(reserve), contractTemplate == null ? .74f : .53f, top - 0.18f, contractTemplate == null ? 1 : .75f, top);
                quick.interactable = choose.interactable = !league.MobaLineupLocked && salary > 0;
                if (contractTemplate == null)
                    continue;

                var contract = (RectTransform)UnityEngine.Object.Instantiate(contractTemplate, reserves, false);
                contract.name = "Review Market Reserve " + i;
                contract.anchorMin = new Vector2(.76f, top - .18f);
                contract.anchorMax = new Vector2(1, top);
                contract.offsetMin = contract.offsetMax = Vector2.zero;
                var caption = contract.Find("Text").GetComponent<Text>();
                caption.font = font;
                caption.resizeTextForBestFit = true;
                caption.resizeTextMinSize = 12;
                caption.resizeTextMaxSize = 17;
                caption.text = Localize("合同", "Contract");
                contract.GetComponent<Button>().onClick.AddListener(() =>
                {
                    if (contract != null && contract.gameObject.activeInHierarchy && league.Reserves.Contains(reserve))
                        ReviewSigningRequested?.Invoke(reserve);
                });
            }
        }

        private void Change(int clause, int direction)
        {
            if (selected == null || !CanOffer(selected))
                return;
            int count = league.Recruitment.Rules.Choices[clause].Length;
            options[clause] = (options[clause] + count + direction) % count;
            InvalidateOffer();
        }

        private void InvalidateOffer()
        {
            status.text = negotiated ? Localize("合同条款已变更，请重新报价。未扣费。",
                "Terms changed. Submit a new offer. No fee charged.") : "";
            negotiated = false;
            Refresh();
        }

        private void Select(Candidate player) => SelectCandidate(player, keepSettings: false);

        private void SelectCandidate(Candidate player, bool keepSettings)
        {
            ClearPlacement();
            selected = player;
            if (!keepSettings || player == null || !CanOffer(player))
                ResetTerms();
            negotiated = false;
            status.text = "";
            Refresh();
        }

        private bool CanSubmitContract(Button action) => action.isActiveAndEnabled &&
            (contractSheet == null ? action.IsInteractable() : selected == offeredAgent && action.interactable);

        private void Negotiate()
        {
            if (selected == null || !CanSubmitContract(negotiate))
                return;
            if (!league.Recruitment.TrySubmitOffer(selected, date, Choice()))
            {
                negotiated = false;
                status.text = "";
                var available = Available();
                if (!available.Contains(selected))
                {
                    Select(available.FirstOrDefault());
                    status.text = Localize("该选手已不可签约。", "This player is no longer available.");
                }
                else
                    Refresh();
                return;
            }
            ShowOfferResult();
            Refresh();
            if (!negotiated)
            {
                if (contractSheet == null)
                    reactions.ShowRefusal(root, marketControls, font, selected.Player.PlayerIdentity.Nickname,
                        league.Recruitment.OffersLeft(selected, date));
                changed();
            }
        }

        private void ShowOfferResult()
        {
            var offer = league.Recruitment.Quote(selected, date, Choice());
            negotiated = offer.Accepted;
            status.text = !offer.Accepted ? Localize("选手拒绝了这份报价，未扣费。", "Offer rejected. No fee charged. ") +
                (CanOffer(selected) ? Localize("可根据条款旁的表情调整报价。", "Use the faces beside the terms to revise your offer.")
                    : NoOffersMessage(selected)) :
                league.Recruitment.CanAfford(offer) ? Localize("选手已接受报价。确认后立即加入俱乐部。", "Offer accepted. Confirm to sign the player.") :
                Localize("选手已接受报价。", "Offer accepted. ") + FeeShortfall(offer.SigningFee - league.Balance);
        }

        private string FeeShortfall(long amount) => FeeShortfall(amount, options[3] > 0);

        internal static string FeeShortfall(long amount, bool canReduce)
        {
            string missing = Dollars(amount);
            if (!canReduce)
                return Localize($"签字费还差 {missing}，已是最低档，请补足资金。",
                    $"Short by {missing}. The fee is at minimum. Raise funds to proceed.");
            return Localize($"签字费还差 {missing}，请降低签字费或补足资金。", $"Short by {missing}. Reduce the signing fee or raise funds.");
        }

        private void Sign()
        {
            if (!negotiated || selected == null || !CanSubmitContract(sign))
                return;
            if (!Available().Contains(selected))
            {
                RefreshFilteredOffers();
                return;
            }
            if (plannedSlot >= 0 && !PlacementValid())
            {
                DiscardChangedPlacement();
                Refresh();
                return;
            }
            string name = selected.Player.PlayerIdentity.Nickname;
            long before = league.Balance;
            int sequence = selected.Sequence;
            if (!league.Recruitment.TrySign(selected, date, Choice()))
            {
                negotiated = false;
                var offer = league.Recruitment.Quote(selected, date, Choice());
                status.text = !league.Recruitment.CanAfford(offer)
                    ? FeeShortfall(offer.SigningFee - league.Balance)
                    : Localize("签约未完成，请重新选择选手并报价。", "Signing failed. Select the player and submit a new offer.");
                Refresh();
                return;
            }
            int id = league.RecruitedMemberId(sequence);
            lastSigning = league.AllPlayerMembers.Single(player => player.Id == id);
            var outgoing = plannedStarter;
            int slot = plannedSlot;
            bool started = outgoing != null && league.TryStartReserve(lastSigning, slot);
            if (CoverSlot() >= 0)
                coverSigning = lastSigning;
            showStarters = league.PlayerTeam.Members.Contains(lastSigning);
            ResetScroll();
            Select(Available().FirstOrDefault());
            if (started)
                status.text = Localize($"{name} 首发 · {AssignedRole(lastSigning.Draft, slot)}，{outgoing.Draft.PlayerIdentity.Nickname} 转替补。",
                    $"{name} starts at {AssignedRole(lastSigning.Draft, slot)}. {outgoing.Draft.PlayerIdentity.Nickname} moved to the bench.");
            else if (outgoing != null)
                status.text = Localize($"{name} 已签约，换人未完成，请从替补名单换入。", $"{name} signed. Substitution failed. Start the player from the bench.");
            else
                status.text = showStarters ? Localize($"{name} 已签约并补入首发 · ", $"{name} signed and starts at ") +
                    AssignedRole(lastSigning.Draft, league.PlayerTeam.Members.Count - 1) :
                    Localize($"{name} 已签约并加入替补名单。", $"{name} joined the bench.");
            if (lastSigning.Contract.IsStarting && !showStarters && outgoing == null)
                status.text += Localize(" 首发承诺仍有效，可在替补名单换入。", " Starter role promised. Use the bench list to make the switch.");
            status.text += Localize($"\n已付签字费 {Dollars(before - league.Balance)} · 余额 {Dollars(league.Balance)}",
                $"\nSigning fee paid: {Dollars(before - league.Balance)} · Balance: {Dollars(league.Balance)}");
            reviewSigning.GetComponentInChildren<Text>(true).text = Localize($"查看新签合同 · {name}", $"View contract · {name}");
            // The embedded search uses this space for the pending renewal fee.
            reviewSigning.gameObject.SetActive(ReviewSigningRequested != null && !renewalBudget.gameObject.activeSelf);
            LayoutFollowSort();
            changed();
        }

        private void CloseSlotComparison() =>
            LegacyOpeningContractMarketView.DismissComparison(ref slotComparison, slotControls);

        private void CloseSlots()
        {
            CloseSlotComparison();
            chooseSlot = null;
            marketControls.interactable = true;
            slotPicker.gameObject.SetActive(false);
            Clear(slotPicker);
        }

        internal void ChoosePurchasedSlot(Member reserve)
        {
            if (!league.Reserves.Contains(reserve) || league.MobaLineupLocked || league.SalaryOn(reserve, date) <= 0)
            {
                status.text = Localize("暂时无法换入这名选手，请重新查看替补名单。", "Player unavailable. Check the bench again.");
                return;
            }
            OpenSlots(reserve);
        }

        private void ClearPlacement()
        {
            plannedSlot = -1;
            plannedStarter = null;
        }

        private bool PlacementValid() => !league.NeedsStartingPlayers && !league.MobaLineupLocked &&
            league.PlayerTeam.Members.ElementAtOrDefault(plannedSlot) == plannedStarter;

        private void DiscardChangedPlacement()
        {
            ClearPlacement();
            negotiated = false;
            status.text = Localize("阵容已变化，已取消预选，未扣费。请重新选择去向并提交报价。",
                "Lineup changed. Placement cleared. No fee charged. Check placement and resubmit the offer.");
        }

        private void PlanPlacement()
        {
            if (selected == null || !placementButton.IsInteractable() || league.NeedsStartingPlayers)
                return;
            var candidate = selected;
            ShowSlots(candidate.Player, null, (slot, outgoing) => SetPlacement(candidate, slot, outgoing));
        }

        private void SetPlacement(Candidate candidate, int slot, Member outgoing)
        {
            if (selected != candidate || !CanOffer(candidate))
                return;
            plannedSlot = slot;
            plannedStarter = outgoing;
            if (negotiated)
                ShowOfferResult();
            Refresh();
        }

        private string PlacementHint() => contractRole.value == 0
            ? Localize("确认签约后才换人。选择替补也不会取消首发承诺。",
                "The swap happens on signing. Choosing the bench keeps the starter promise.")
            : Localize("仅预选位置，确认签约后换人。合同承诺仍为替补。",
                "The swap happens on signing. The contract still promises a bench role.");

        private void OpenSlots(Member reserve) =>
            ShowSlots(reserve.Draft, reserve, (slot, outgoing) => Promote(reserve, slot, outgoing));

        private void ShowSlots(LegacyStarterRoster.Starter draft, Member reserve, Action<int, Member> selectSlot)
        {
            bool planning = reserve == null;
            CloseSlots();
            chooseSlot = selectSlot;
            marketControls.interactable = false;
            string name = draft.PlayerIdentity.Nickname;
            string preferred = Role(draft);
            Label("Reserve Slot Heading", slotPicker, Localize($"为 {name} 选择首发位置 · 主位置 {preferred}",
                $"Start {name} · Primary role: {preferred}"), 24, 0.21f, 0.78f, 0.79f, 0.88f, TextAnchor.MiddleCenter);
            Label("Reserve Slot Hint", slotPicker, planning ? PlacementHint() :
                Localize("点位置直接换人，或先比较双方资料与胜场奖金。",
                "Select a role to swap now, or compare profiles and win bonuses first."),
                17, 0.21f, 0.71f, 0.79f, 0.78f, TextAnchor.MiddleCenter).color = Muted;
            for (int i = 0; i < league.PlayerTeam.Members.Count; i++)
            {
                int slot = i;
                var outgoing = league.PlayerTeam.Members[slot];
                float top = 0.69f - slot * 0.096f;
                bool preferredSlot = slot == RoleIndex(draft);
                void ApplySlot()
                {
                    if (chooseSlot != selectSlot || slotComparison != null)
                        return;
                    CloseSlots();
                    selectSlot(slot, outgoing);
                }
                var button = Button((planning ? "Plan Free Agent Slot " : "Replace Starter ") + slot, slotPicker,
                    $"{SlotLabel(slot)}  ·  {outgoing.Draft.PlayerIdentity.Nickname}" +
                    (preferredSlot ? Localize("  ·  推荐", "  ·  Recommended") : RoleWarning(draft, slot, league.GameType == LegacyOpeningConfig.Game.FPS)),
                    ApplySlot, planning ? .28f : .20f, top - .08f, planning ? .72f : .66f, top);
                if (!planning)
                    LegacyOpeningContractMarketView.LineupButton(font, "Compare Reserve Slot " + slot, slotPicker,
                        Localize("比较", "Compare"), () =>
                        {
                            if (chooseSlot != selectSlot || slotComparison != null)
                                return;
                            string caption = ReserveComparison(reserve, outgoing, slot);
                            slotComparison = LegacyOpeningContractMarketView.OpenComparison(root, slotControls, font,
                                league, date, reserve, outgoing, caption, league.SalaryOn(reserve, date) > 0,
                                CloseSlotComparison, ApplySlot);
                        }, .67f, top - .08f, .80f, top);
                if (preferredSlot)
                    button.image.color = Highlight;
            }
            if (planning)
                Button("Plan Free Agent Bench", slotPicker, Localize("加入替补", "Join the bench"), () =>
                {
                    if (chooseSlot != selectSlot)
                        return;
                    CloseSlots();
                    selectSlot(-1, null);
                }, 0.28f, 0.10f, 0.49f, 0.18f);
            Button("Cancel Reserve Slot", slotPicker, Localize("取消", "Cancel"), CloseSlots,
                planning ? 0.51f : 0.41f, 0.10f, planning ? 0.72f : 0.59f, 0.18f);
            slotPicker.SetAsLastSibling();
            slotPicker.gameObject.SetActive(true);
        }

        private string ReserveComparison(Member incoming, Member outgoing, int slot)
        {
            string roles = $"{incoming.Draft.PlayerIdentity.Nickname} → {AssignedRole(incoming.Draft, slot)}  ·  " +
                outgoing.Draft.PlayerIdentity.Nickname + Localize(" → 替补", " → Bench");
            var previous = league.ContractAt(outgoing, date);
            long before = previous.EndDate.Date < date ? 0L : previous.MatchBonus;
            long after = league.ContractAt(incoming, date).MatchBonus;
            string bonus = $"{Dollars(before)} → {Dollars(after)} ({FormatMoney(after - before, true)})";
            return roles + Localize($"\n胜场奖金（原首发 → 新首发） {bonus}", $"\nWin bonus (out → in) {bonus}");
        }

        private void Promote(Member reserve, int slot, Member expected = null)
        {
            var outgoing = league.PlayerTeam.Members.ElementAtOrDefault(slot);
            if (outgoing == null || (expected != null && expected != outgoing) || !league.Reserves.Contains(reserve) ||
                league.SalaryOn(reserve, date) <= 0 || !league.TryStartReserve(reserve, slot))
            {
                status.text = league.MobaLineupLocked ? Localize("本局阵容已锁定，赛后可换人", "Lineup locked until this game ends.") :
                    league.Reserves.Contains(reserve) && league.ContractAt(reserve, date).EndDate.Date < date ?
                    Localize("替补合同已到期，无法换入。", "Substitution failed. The reserve’s contract has expired.") :
                    Localize("换人未完成，请重新选择替补和位置。", "Substitution failed. Select the reserve and slot again.");
                Refresh();
                return;
            }
            string role = AssignedRole(reserve.Draft, slot);
            status.text = Localize($"{reserve.Draft.PlayerIdentity.Nickname} 首发 · {role}，{outgoing.Draft.PlayerIdentity.Nickname} 转为替补。",
                $"{reserve.Draft.PlayerIdentity.Nickname} starts at {role}. {outgoing.Draft.PlayerIdentity.Nickname} moves to the bench.");
            Refresh();
            changed();
        }

        private static string Dollars(long amount) => LegacyTitleGameSettings.FormatMoney(amount);

        private string[] Slots => league.GameType == LegacyOpeningConfig.Game.FPS
            ? LegacyStarterRoster.FpsSlots : LegacyStarterRoster.MobaSlots;

        private int RoleIndex(LegacyStarterRoster.Starter player)
        {
            int index = Array.IndexOf(Slots, player.Positions[0]);
            return index >= 0 ? index : throw new InvalidOperationException("The original player has no supported role.");
        }

        internal static string RoleWarning(LegacyStarterRoster.Starter player, int slot, bool fps)
        {
            if (fps)
                return player.Positions.Contains(LegacyStarterRoster.FpsSlots[slot]) ? "" : Localize("（非擅长 −10%）", " (off-role −10%)");
            return LegacyOpeningMobaTactics.PositionIndex(player.Positions[0]) == slot ? "" : Localize("（非主位置）", " (not primary)");
        }

        private string AssignedRole(LegacyStarterRoster.Starter player, int slot) =>
            SlotLabel(slot) + RoleWarning(player, slot, league.GameType == LegacyOpeningConfig.Game.FPS);

        private string SlotLabel(int slot) => league.GameType == LegacyOpeningConfig.Game.FPS
            ? LegacyOpeningFpsPresentation.RoleLabel(Slots[slot]) : Position(Slots[slot], Roles[slot]);

        private string Role(LegacyStarterRoster.Starter player) => SlotLabel(RoleIndex(player));

        private Button Button(string name, Transform parent, string text, Action click,
            float left, float bottom, float right, float top)
        {
            var rect = Rect(name, parent, left, bottom, right, top);
            var background = rect.gameObject.AddComponent<Image>();
            background.color = ButtonColor;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.onClick.AddListener(() => click());
            Label("Label", rect, text, 17, 0.02f, 0, 0.98f, 1, TextAnchor.MiddleCenter);
            return button;
        }

        private Text Label(string name, Transform parent, string value, int size,
            float left, float bottom, float right, float top, TextAnchor alignment = TextAnchor.MiddleLeft) =>
            MarketLabel(font, name, parent, value, size, left, bottom, right, top, alignment);

        private static Text MarketLabel(Font font, string name, Transform parent, string value, int size,
            float left, float bottom, float right, float top, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            var text = Rect(name, parent, left, bottom, right, top).gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.color = Color.white;
            text.alignment = alignment;
            text.supportRichText = false;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 12;
            text.resizeTextMaxSize = size;
            text.raycastTarget = false;
            text.text = value;
            return text;
        }

        private static RectTransform Rect(string name, Transform parent, float left, float bottom, float right, float top)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static void Clear(Transform rows)
        {
            for (int i = rows.childCount - 1; i >= 0; i--)
            {
                var row = rows.GetChild(i).gameObject;
                row.SetActive(false);
                if (Application.isPlaying)
                    UnityEngine.Object.Destroy(row);
                else
                    UnityEngine.Object.DestroyImmediate(row);
            }
        }
    }

    public sealed partial class LegacyOpeningHomeView
    {
        [SerializeField] private Sprite followEye, followedEye;

        internal static void StyleMarketFollow(Button button, bool followed)
        {
            var home = button.GetComponentInParent<LegacyOpeningHomeView>(true);
            var label = button.GetComponentInChildren<Text>(true);
            label.text = followed ? LegacyTitleGameSettings.Localize("取消关注", "Unfollow") :
                LegacyTitleGameSettings.Localize("关注", "Follow");
            if (followed)
                button.image.color = new Color(0.18f, 0.38f, 0.53f);
            if (home == null || home.followEye == null || home.followedEye == null)
                return;
            label.rectTransform.anchorMin = new Vector2(.27f, 0);
            void Eye(Sprite sprite)
            {
                if (button.transform.Find(sprite.name) is { } existing)
                {
                    existing.gameObject.SetActive(true);
                    return;
                }
                var rect = (RectTransform)new GameObject(sprite.name, typeof(RectTransform)).transform;
                rect.SetParent(button.transform, false);
                rect.anchorMin = new Vector2(.03f, .15f);
                rect.anchorMax = new Vector2(.26f, .85f);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                var icon = rect.gameObject.AddComponent<Image>();
                icon.sprite = sprite;
                icon.preserveAspect = true;
                icon.raycastTarget = false;
            }
            Eye(home.followEye);
            if (followed)
                Eye(home.followedEye);
            else if (button.transform.Find(home.followedEye.name) is { } selectedEye)
                selectedEye.gameObject.SetActive(false);
        }

        private LegacyOpeningFreeMarketView recruitment;
        private LegacyOpeningContractMarketView contractMarketView;
        private bool returnToRenewalMail, returnToScoutMail, returnToSaleMail, returnToPayments;
        private int? rosterContractMember, rivalContractMember;

        private void OpenRecruitment() => ShowRecruitment(null);

        private void OpenMarketStaffCenter()
        {
            if (advancing != null || DraftOpen || recruitment?.IsOpen != true || staffCenter?.IsOpen == true)
                return;
            bool fromHome = marketFromHome, fromTeam = returnToTeamRecruitment, fromMail = returnToScoutMail;
            bool overScouting = scouting?.IsOpen == true;
            OpenStaffCenter();
            staffCenter.OnDismissed = () =>
            {
                if (overScouting)
                {
                    OpenScouting();
                    scouting?.SetMarketOpen(true);
                }
                marketFromHome = fromHome;
                returnToTeamRecruitment = fromTeam;
                returnToScoutMail = fromMail;
                recruitment.SetHomePage(fromHome);
                if (fromHome)
                    scoutingNav.SetSelected(true);
                // Re-evaluate the desk and balance without clearing the user's list order and filters.
                recruitment.ResumeMarket();
            };
        }
        private bool marketFromHome;

        // UIGameMain routes the scouting icon to UITransfer.OnFreeMarket.
        private void OpenTransferCenter()
        {
            if (advancing != null || DraftOpen || recruitment?.IsOpen == true)
                return;
            if (league.NeedsStartingPlayers)
            {
                OpenScouting();
                return;
            }
            if (scouting?.IsOpen == true)
                CloseScouting();
            OpenRecruitment();
            marketFromHome = true;
            recruitment.SetHomePage(true);
            scoutingNav.SetSelected(true);
        }


        private bool returnToTeamRecruitment;

        private void OpenTeamRecruitment()
        {
            // UITeamHome pushes UITransfer, which starts on its free-agent tab.
            if (advancing != null || DraftOpen || recruitment?.IsOpen == true)
                return;
            CloseRoster();
            OpenRecruitment();
            returnToTeamRecruitment = recruitment?.IsOpen == true;
            if (returnToTeamRecruitment)
                recruitment.ShowTeamReturn();
        }

        private void OpenScoutReportFromMail(Seek report)
        {
            if (league.Scouting.OwnsReport(report))
                ShowRecruitment(report);
        }

        private void OpenScoutCandidateFromMail(Seek report, Candidate candidate)
        {
            if (advancing != null || DraftOpen || recruitment?.IsOpen == true ||
                !league.Scouting.OwnsReport(report) || !league.Scouting.SeekResults(report).Contains(candidate) ||
                !league.Recruitment.CanListScoutCandidate(candidate, currentDate))
                return;
            ShowRecruitment(report);
            recruitment.OpenReportCandidate(candidate);
        }

        private void OpenSaleMarket()
        {
            if (advancing != null || DraftOpen || recruitment?.IsOpen == true)
                return;
            OpenRecruitment();
            returnToSaleMail = true;
            mailbox.gameObject.SetActive(false);
            recruitment.ShowMailReturn();
        }

        private void ShowRecruitment(Seek report)
        {
            if (advancing != null || DraftOpen || recruitment?.IsOpen == true)
                return;
            recruitment ??= new LegacyOpeningFreeMarketView(transform, date.font, () =>
            {
                RefreshBalance();
                CheckpointChanged?.Invoke(currentDate);
            }, () => ReturnToScouting(null), () => OpenContractMarket(false), () => OpenContractMarket(true))
            {
                RivalClubsRequested = OpenScouting,
                StaffCenterRequested = OpenMarketStaffCenter,
                FreeAgentFiltersRequested = (followed, onClose) =>
                    GetContractMarket().ShowFreeAgentFilters(league, currentDate, followed, onClose),
                DirectMarketRequested = () =>
                {
                    OpenContractMarket(false);
                    contractMarketView.SwitchOffers(true);
                },
                ReviewSigningRequested = player =>
                {
                    OpenContractMarket(true);
                    contractMarketView.ReviewCurrentContract(player);
                },
                TaskListingRequested = row =>
                {
                    OpenContractMarket(false);
                    contractMarketView.FocusScoutedListing(row);
                },
                ReviewListingRequested = (player, signing) =>
                {
                    OpenContractMarket(true);
                    contractMarketView.ReviewListing(player, signing);
                }
            };
            returnToScoutMail = report != null;
            if (returnToScoutMail)
                mailbox.gameObject.SetActive(false);
            recruitment.ShowMarket(league, currentDate, report);
            scouting?.SetMarketOpen(true);
        }

        private void ReturnToScouting(int? memberId)
        {
            if (returnToSaleMail && memberId.HasValue)
                email.SetSelected(false);
            bool showMail = returnToScoutMail && !memberId.HasValue;
            bool showSale = returnToSaleMail && !memberId.HasValue;
            bool showTeam = returnToTeamRecruitment;
            CloseRecruitment();
            if (showTeam)
            {
                OpenTeamHome();
                return;
            }
            if (showMail || showSale)
            {
                if (showSale)
                    mailbox.RefreshSalePayment();
                else
                    mailbox.RefreshScoutReport();
                mailbox.gameObject.SetActive(true);
                return;
            }
            // Winter mail and a depleted roster can open recruitment without a scouting panel underneath.
            if (memberId.HasValue && scouting?.IsOpen != true)
                OpenScouting();
            if (scouting?.IsOpen == true)
                scouting.ReloadRoster(memberId);
        }

        private void OpenRivalListing(LegacyOpeningContractMarket.Listing row)
        {
            if (teamHome?.IsOpen != true || teamHome.TeamId != row.Seller.Id ||
                advancing != null || DraftOpen || recruitment?.IsOpen == true)
                return;
            OpenScoutedListing(row);
            if (contractMarketView?.IsOpen != true) return;
            rivalContractMember = row.Player.Id;
            teamHome.SetRivalMarketOpen(true);
            contractMarketView.ShowProfileReturn();
        }

        private void OpenScoutedListing(LegacyOpeningContractMarket.Listing row)
        {
            OpenRecruitment();
            if (recruitment?.IsOpen != true)
                return;
            OpenContractMarket(false);
            contractMarketView.FocusScoutedListing(row);
        }

        private LegacyOpeningContractMarketView GetContractMarket() =>
            contractMarketView ??= new LegacyOpeningContractMarketView(transform, date.font,
                OnClubMailSettlement, ReturnFromContractMarket)
            {
                MarketTabRequested = tasks => recruitment.ShowTasks(tasks),
                FreeAgentSearchRequested = followed => recruitment.ApplyFreeAgentSearch(followed),
                FreeAgentRequested = (agent, action, resume) => recruitment.OpenMarketAgent(agent, action, resume),
                DiscussConcernRequested = (id, resume) =>
                {
                    appearanceDialogue ??= CreatePlayerDialogueView();
                    appearanceDialogue.OpenRenewalConcern(league, id, resume);
                },
                RelationsRequested = OpenTeamRelationsForPlayer,
                ScoutingRequested = id => ReturnToScouting(id),
                FindSaleCover = player =>
                {
                    contractMarketView.Close();
                    recruitment.FindCover(player);
                },
                SlotRequested = player => recruitment.ChoosePurchasedSlot(player)
            };

        private void OpenContractMarket(bool renew)
        {
            GetContractMarket().Show(league, currentDate, renew);
            if (recruitment?.IsOpen == true) recruitment.SetContractOpen(true);
        }

        private void OpenEndorserContract(LegacyOpeningLeague.LeagueMember player, bool withdraw)
        {
            if (returnToPayments || endorsementView?.IsOpen != true || advancing != null || DraftOpen ||
                !league.AllPlayerMembers.Contains(player) || withdraw && (league.ActiveListing(player.Id) == null ||
                league.OutgoingListingBlock(player, currentDate).Length != 0))
                return;
            returnToPayments = true;
            OpenContractMarket(true);
            contractMarketView.ShowPaymentReturn();
            contractMarketView.SelectRenewalMember(player);
            if (withdraw)
                contractMarketView.OpenSelectedListing();
        }

        private void OpenRenewalFromMail(LegacyOpeningLeague.LeagueMember player)
        {
            if (advancing != null || DraftOpen || !league.AllPlayerMembers.Contains(player))
                return;
            returnToRenewalMail = true;
            mailbox.gameObject.SetActive(false);
            OpenContractMarket(true);
            contractMarketView.ShowMailReturn();
            contractMarketView.SelectRenewalMember(player);
            contractMarketView.OpenRenewalContract();
        }

        private void OpenRosterContract(Member player, bool listing, bool terminate = false)
        {
            if (advancing != null || DraftOpen || rosterContractMember.HasValue || roster == null ||
                !roster.gameObject.activeInHierarchy || player == null || !league.AllPlayerMembers.Contains(player) ||
                (listing && league.OutgoingListingBlock(player, currentDate).Length != 0))
                return;
            rosterContractMember = player.Id;
            OpenContractMarket(true);
            contractMarketView.ShowProfileReturn();
            contractMarketView.SelectRenewalMember(player);
            if (terminate)
                contractMarketView.OpenSelectedTermination();
            else if (listing)
                contractMarketView.OpenSelectedListing();
            else
                contractMarketView.OpenRenewalContract();
        }

        private void ReturnFromContractMarket()
        {
            recruitment?.SetContractOpen(false);
            if (rivalContractMember is int rivalId)
            {
                if (!league.AllPlayerMembers.Any(member => member.Id == rivalId))
                {
                    CloseRecruitment();
                    return;
                }
                // Keep the market available for assigning the new signing. Refresh the seller behind it.
                rivalContractMember = null;
                teamHome.RefreshAfterProfile();
                recruitment.ShowTeamReturn();
            }
            if (returnToPayments)
            {
                returnToPayments = false;
                endorsementView.RefreshPayments();
                return;
            }
            if (rosterContractMember is int playerId)
            {
                rosterContractMember = null;
                if (returnToTeamHome && !league.AllPlayerMembers.Any(member => member.Id == playerId))
                {
                    var released = league.ContractDepartures.LastOrDefault(item =>
                        item.Day == currentDate && item.Member.Id == playerId && item.Record.terminated);
                    CloseRosterPanel();
                    teamHome.RefreshAfterProfile();
                    if (released != null)
                        teamHome.ShowReleased(released, () => CheckpointChanged?.Invoke(currentDate));
                    return;
                }
                roster.ReturnToContract(playerId);
                return;
            }
            if (returnToRenewalMail)
            {
                returnToRenewalMail = false;
                mailbox.RefreshRenewalAction();
                mailbox.gameObject.SetActive(true);
                return;
            }
            recruitment?.ResumeMarket();
        }

        private void CloseRecruitment()
        {
            if (rivalContractMember.HasValue)
            {
                rivalContractMember = null;
                teamHome.SetRivalMarketOpen(false);
            }
            if (marketFromHome)
            {
                marketFromHome = false;
                scoutingNav.SetSelected(false);
                recruitment.SetHomePage(false);
            }
            scouting?.SetMarketOpen(false);
            returnToTeamRecruitment = false;
            returnToPayments = false;
            returnToScoutMail = false;
            returnToSaleMail = false;
            returnToRenewalMail = false;
            rosterContractMember = null;
            contractMarketView?.Close();
            recruitment?.Close();
        }
    }
}
