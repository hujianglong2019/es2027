using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Sale = ESportsClub.Club.LegacyOpeningLeague.SavedOutgoingSale;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningContractMarketView
    {
        private readonly Button sale, reviewSales, terminate;
        private RectTransform saleReview;
        private Member listingPlayer;
        private Sale pendingWithdrawal;
        internal System.Action<Member> FindSaleCover { get; set; }

        private System.Action refreshListingCaptions;
        private GameObject listingDialog, priceDialog, withdrawalDialog;
        private Text listingMessage, listingTip, listingAmount;
        private Button[] priceButtons;
        private int priceTier;
        private bool directListing;
        private int displayedBuyer;

        internal void ReviewListing(Member player, Member signing)
        {
            if (league.ActiveListing(player.Id) is { } current)
                ReviewSales(current, signing != null && league.Reserves.Contains(signing)
                    ? Localize($"新签替补 {signing.Draft.PlayerIdentity.Nickname}，点击右侧姓名立即换人。",
                        $"New reserve: {signing.Draft.PlayerIdentity.Nickname}. Select a name on the right to substitute now.")
                    : "");
        }

        internal void OpenSelectedListing()
        {
            directListing = true;
            panel.gameObject.SetActive(false);
            OpenListing();
        }

        private void CloseListingDialog()
        {
            listingDialog?.SetActive(false);
            listingWarning?.SetActive(false);
            if (directListing)
            {
                Close();
                returned();
            }
            else if (listingPlayer != null && (league.ActiveListing(listingPlayer.Id) != pendingWithdrawal ||
                (pendingWithdrawal?.buyerId ?? 0) != displayedBuyer))
            {
                Refresh();
                if (saleReview != null && saleReview.gameObject.activeSelf)
                    ReviewSales(league.ActiveListing(listingPlayer.Id));
            }
        }

        private void RefreshListing()
        {
            bool allowSales = renewing && !lineupOnly;
            terminate.gameObject.SetActive(allowSales && member != null);
            terminate.GetComponentInChildren<Text>(true).text = Localize("解约", "Terminate");
            reviewSales.gameObject.SetActive(allowSales);
            if (allowSales)
            {
                var active = ActiveSales();
                int pending = active.Count(item => item.buyerId != 0);
                reviewSales.interactable = active.Length != 0;
                reviewSales.GetComponentInChildren<Text>(true).text = Localize(
                    $"本队挂牌 {active.Length} · 待交割 {pending}", $"Our listings: {active.Length} · Pending sales: {pending}");
            }
            sale.gameObject.SetActive(allowSales && member != null);
            if (!sale.gameObject.activeSelf)
                return;
            var posted = league.ActiveListing(member.Id);
            var label = sale.GetComponentInChildren<Text>(true);
            label.text = posted == null ? Localize("挂牌出售", "List player") : Localize("撤销挂牌  ", "Withdraw  ") + Money(posted.price);
            string blocked = league.OutgoingListingBlock(member, date);
            sale.interactable = blocked.Length == 0;
            if (!sale.interactable)
                label.text = blocked;
        }

        private static readonly Color MarketShade = new(.035f, .05f, .08f, .96f);
        private Member terminating;
        private GameObject terminationExpense;
        private Button payTermination, cancelTermination;
        private Text terminationTitle, terminationEffects;
        private System.Action refreshTerminationCaptions;
        private bool directTermination, terminationPaid;
        private long terminationFee, lostInstallments;
        private Sale cancelledListing;
        private int quotedBuyer;
        private int[] quotedRoster;
        private System.DateTime? quotedRenewal;

        internal void OpenSelectedTermination()
        {
            if (!renewing || member == null)
                return;
            directTermination = true;
            panel.gameObject.SetActive(false);
            root.GetComponent<Image>().color = Color.clear;
            OpenTermination();
        }

        private void OpenTermination()
        {
            if (!renewing || member == null || terminating != null ||
                !directTermination && (!terminate.isActiveAndEnabled || !terminate.IsInteractable()))
                return;
            terminating = member;
            offerControls.interactable = false;
            if (league.TerminationBlock(member, date).Length != 0 || !ShowListingWarnings())
                ShowTerminationExpense();
        }

        private void ResetTermination()
        {
            if (terminating != null)
            {
                offerControls.interactable = true;
                listingWarning?.SetActive(false);
            }
            if (directTermination)
                root.GetComponent<Image>().color = MarketShade;
            directTermination = terminationPaid = false;
            terminating = null;
            cancelledListing = null;
            terminationExpense?.SetActive(false);
        }

        private void CloseTermination()
        {
            if (terminating == null)
                return;
            if (directTermination)
            {
                Close();
                returned();
            }
            else
                ResetTermination();
        }

        private void CreateTerminationExpense()
        {
            terminationExpense = LegacyOpeningCareerMenu.Instantiate("UI/Club/health_treatment_expense", root,
                "Player Termination Expense", font);
            var pane = terminationExpense.transform.Find("Panel");
            cancelTermination = LegacyOpeningCareerMenu.Bind(pane, "btnCancel", "Cancel Player Termination", CloseTermination);
            payTermination = LegacyOpeningCareerMenu.Bind(pane, "btnConfirm", "Confirm Player Termination", ConfirmTermination);
            terminationTitle = pane.Find("title").GetComponent<Text>();
            terminationTitle.rectTransform.sizeDelta = new Vector2(800, 35);
            var content = pane.Find("detailMultiple/Scroll View/Viewport/Content");
            terminationEffects = Label("Termination Effects", content, "", 17, .5f, 0f, .5f, 1f, TextAnchor.UpperLeft);
            // ScrollRect drives its viewport width on the first layout pass. Measure against the authored row.
            var row = (RectTransform)content.Find("detailDouble");
            float halfWidth = row.rect.width * .5f - 12;
            terminationEffects.rectTransform.offsetMin = new Vector2(-halfWidth, 0);
            terminationEffects.rectTransform.offsetMax = new Vector2(halfWidth, -row.rect.height);
            terminationEffects.color = content.Find("detailDouble/name").GetComponent<Text>().color;
            foreach (var label in pane.GetComponentsInChildren<Text>(true))
            {
                label.supportRichText = false;
                label.resizeTextMaxSize = label.fontSize;
                label.resizeTextMinSize = 12;
                label.resizeTextForBestFit = true;
            }
            refreshTerminationCaptions = BindCaptions(terminationExpense);
        }

        private void SetTerminationEffects(string message)
        {
            // Keep the original fee row above the explanation in UIFinanceExpense's scroll content.
            var content = (RectTransform)terminationEffects.transform.parent;
            terminationEffects.text = message;
            terminationEffects.resizeTextForBestFit = false;
            var scroll = content.GetComponentInParent<ScrollRect>(true);
            content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(((RectTransform)scroll.transform).rect.height,
                6 - terminationEffects.rectTransform.offsetMax.y + terminationEffects.preferredHeight));
            scroll.StopMovement();
            content.anchoredPosition = Vector2.zero;
        }

        private long UnissuedOnDeparture() => league.Endorsements.UnissuedFrom(terminating.Id, date);

        private void ShowTerminationExpense()
        {
            if (terminationExpense == null)
                CreateTerminationExpense();
            refreshTerminationCaptions();
            var pane = terminationExpense.transform.Find("Panel");
            var row = pane.Find("detailMultiple/Scroll View/Viewport/Content/detailDouble");
            string name = terminating.Draft.PlayerIdentity.Nickname;
            string blocked = league.TerminationBlock(terminating, date);
            terminationFee = league.ContractAt(terminating, date).Penalty;
            quotedRenewal = league.ContractMarket.PendingContract(terminating, date)?.EndDate;
            cancelledListing = league.ActiveListing(terminating.Id);
            quotedBuyer = cancelledListing?.buyerId ?? 0;
            quotedRoster = league.AllPlayerMembers.Select(player => player.Id).ToArray();
            lostInstallments = UnissuedOnDeparture();
            terminationTitle.text = blocked.Length == 0 ? Localize("解除选手合同", "Terminate player contract") : blocked;
            row.Find("name").GetComponent<Text>().text = name + Localize(" · 违约金", " · Termination fee");
            row.Find("cost").GetComponent<Text>().text = pane.Find("total/cost").GetComponent<Text>().text = Money(-terminationFee);
            pane.Find("current/finance").GetComponent<Text>().text = Money(league.Balance);
            var replacement = league.Reserves.FirstOrDefault();
            string effect = !league.PlayerTeam.Members.Contains(terminating) ? Localize("替补离队，首发不变。", "Reserve leaves. Starters unchanged.") :
                replacement == null ? Localize("首发将缺员，比赛前须补签。", "Sign a replacement before the match.") :
                Localize($"首发顺位前移，{replacement.Draft.PlayerIdentity.Nickname} 补入末位。",
                    $"Starters shift up. {replacement.Draft.PlayerIdentity.Nickname} fills the last slot.");
            if (cancelledListing != null)
                effect += quotedBuyer == 0 ? Localize("\n同时撤销挂牌。", "\nThe listing will be withdrawn.") :
                    Localize($"\n取消待交割交易，不收取 {Money(cancelledListing.price)}。",
                        $"\nForfeit the pending sale fee of {Money(cancelledListing.price)}.");
            if (quotedRenewal != null)
                effect += Localize("\n新合同一并解除，签字费不退。", "\nRenewal cancelled. No signing fee refund.");
            if (league.Training.GetActive(terminating.Id) != null)
                effect += Localize("\n当前专项训练将停止。", "\nSpecial training will stop.");
            bool research = league.GameType == LegacyOpeningConfig.Game.FPS
                ? league.FpsResearch.Active(terminating.Id) != null || league.FpsResearch.AwaitingClaim(terminating.Id) != null
                : league.MobaResearch.Projects.Any(project => project.MemberId == terminating.Id &&
                    project.Status is LegacyOpeningMobaResearch.State.Running or LegacyOpeningMobaResearch.State.Ready);
            if (research)
                effect += Localize("\n研发中止，未领成果失效。", "\nResearch stops. Unclaimed results are lost.");
            var plan = league.TeamRelations.ActivePlans.FirstOrDefault(item => item.MemberIds.Contains(terminating.Id));
            if (plan != null)
                effect += plan.MemberIds[0] == terminating.Id || plan.Activity.Type == LegacyOpeningCoachOptions.ActivityType.Emotion ?
                    Localize("\n该团建将取消。", "\nTeam activity cancelled.") :
                    Localize("\n该选手退出团建，其他人继续。", "\nTeam activity continues without this player.");
            if (lostInstallments > 0)
                effect += Localize($"\n停发代言款 {Money(lostInstallments)}，已出报告的待领款保留。",
                    $"\nLose {Money(lostInstallments)} in endorsements. Unclaimed reports stay payable.");
            string eligible = FormatDate(date.AddDays(30));
            SetTerminationEffects(effect + Localize($"\n解约后 30 天内不能回签，{eligible} 起解除限制。",
                $"\nCannot re-sign for 30 days. Restriction ends {eligible}."));
            cancelTermination.GetComponentInChildren<Text>(true).text = Localize("取消", "Cancel");
            payTermination.GetComponentInChildren<Text>(true).text = Localize("确认解约", "Confirm termination");
            payTermination.gameObject.SetActive(true);
            payTermination.interactable = blocked.Length == 0;
            LegacyOpeningExpenseDialog.Show(pane);
        }

        private void ConfirmTermination()
        {
            if (terminating == null || terminationPaid || !payTermination.isActiveAndEnabled || !payTermination.IsInteractable())
                return;
            var player = terminating;
            if (member != player || !quotedRoster.SequenceEqual(league.AllPlayerMembers.Select(item => item.Id)) ||
                league.ActiveListing(player.Id) != cancelledListing || (cancelledListing?.buyerId ?? 0) != quotedBuyer ||
                quotedRenewal != league.ContractMarket.PendingContract(player, date)?.EndDate ||
                UnissuedOnDeparture() != lostInstallments || !league.TryTerminatePlayer(player, date, terminationFee))
            {
                string reason = league.TerminationBlock(player, date);
                terminationTitle.text = reason.Length != 0 ? reason : Localize("合同或阵容已变化，请返回重新核对。未扣费。",
                    "Terms or lineup changed. Go back to review. No charge.");
                payTermination.interactable = false;
                return;
            }
            terminationPaid = true;
            payTermination.gameObject.SetActive(false);
            cancelTermination.GetComponentInChildren<Text>(true).text = Localize("返回", "Back");
            terminationTitle.text = player.Draft.PlayerIdentity.Nickname + Localize(" 已解约", " · Contract terminated");
            terminationExpense.transform.Find("Panel/current/finance").GetComponent<Text>().text = Money(league.Balance);
            SetTerminationEffects(league.NeedsStartingPlayers ?
                Localize("首发不足五人。请前往自由市场补签。", "Fewer than five starters. Sign a free agent before playing.") :
                Localize("当前首发\n", "Starting lineup\n") +
                    string.Join(" · ", league.PlayerTeam.Members.Select(item => item.Draft.PlayerIdentity.Nickname)));
            page = 0;
            if (!directTermination)
                Select(null, null);
            changed();
        }

        private Sale[] ActiveSales() => league.AllPlayerMembers.Select(player => league.ActiveListing(player.Id))
            .Where(item => item != null).OrderByDescending(item => item.buyerId != 0)
            .ThenBy(item => item.postedTicks).ThenBy(item => item.memberId).ToArray();

        private void ReviewSales(Sale focus, string notice = "")
        {
            var active = ActiveSales();
            if (!renewing || active.Length == 0)
            {
                saleReview?.gameObject.SetActive(false);
                Refresh();
                feedback.text = Localize("当前没有挂牌选手。", "No active listings.");
                return;
            }
            if (saleReview == null)
            {
                saleReview = Rect("Outgoing Sale Review", root, 0, 0, 1, 1);
                Tint(saleReview, new Color(0.035f, 0.05f, 0.08f, 0.98f));
            }
            Clear(saleReview);
            saleReview.SetAsLastSibling();
            saleReview.gameObject.SetActive(true);
            int index = System.Math.Max(0, System.Array.IndexOf(active, focus));
            var item = active[index];
            var player = league.AllPlayerMembers.Single(person => person.Id == item.memberId);
            string name = player.Draft.PlayerIdentity.Nickname;
            string price = Money(item.price);
            bool pending = item.buyerId != 0;
            string status;
            if (pending)
            {
                string buyer = league.GetMatchTeam(item.buyerId).Name;
                string delivery = FormatDate(new System.DateTime(item.offerTicks).AddDays(1));
                status = Localize($"买家 {buyer} · {delivery} 自动交割 · 确认成交邮件后收款",
                    $"Buyer: {buyer} · Automatic transfer on {delivery} · Confirm sale mail to collect");
            }
            else
            {
                string close = FormatDate(league.ContractMarket.WindowCloses(date).GetValueOrDefault(date));
                status = Localize($"暂无买家 · {close} 关窗 · 确定买家次日自动交割",
                    $"No buyer yet · Window closes {close} · Automatic transfer the day after a bid wins");
            }
            Label("Sale Review Player", saleReview, $"{index + 1}/{active.Length}   {name}  ·  {price}", 25,
                0.07f, 0.865f, 0.61f, 0.945f);
            Button("Next Outgoing Sale", saleReview, Localize("下一人", "Next player"),
                () => ReviewSales(active[(index + 1) % active.Length]), 0.63f, 0.87f, 0.77f, 0.94f).interactable = active.Length > 1;
            Button("Close Outgoing Review", saleReview, Localize("返回合同", "Back to contracts"),
                () => saleReview.gameObject.SetActive(false), 0.79f, 0.87f, 0.93f, 0.94f);
            Label("Sale Review Status", saleReview, status, 20, 0.07f, 0.79f, 0.93f, 0.86f);
            string salary = Money(league.SalaryOn(player, date));
            string balance = Money(league.Balance);
            string finances = Localize($"当前月薪 {salary} · 余额 {balance}（未含本笔转会费）",
                $"Current pay: {salary}/month · Balance: {balance} (sale not credited)");
            if (league.ContractMarket.PendingContract(player, date) != null || league.ContractMarket.PreviousSignedContract(player) != null)
                finances += Localize(" · 成交后买方另签新约", " · Buyer signs a new contract");
            Label("Sale Review Finances", saleReview, finances, 18, 0.07f, 0.72f, 0.93f, 0.79f);

            // RemoveRegisteredPlayer shifts starters left and appends the first reserve.
            // Ignore future rolls and unrelated departures when projecting this batch.
            var leaving = active.Where(row => row == item || row.buyerId != 0).Select(row => row.memberId).ToHashSet();
            var projected = league.AllPlayerMembers.Where(person => !leaving.Contains(person.Id))
                .Take(LegacyOpeningMobaTactics.StarterCount).ToArray();
            string projection = pending ? Localize("仅计待交割 · 预计首发", "Projected starters · pending sales only") :
                Localize("假设此人成交，含待交割 · 预计首发", "Projected starters if sold · includes pending sales");
            Label("Sale Review Projection", saleReview, projection, 19, 0.07f, 0.62f, 0.48f, 0.70f);
            for (int i = 0; i < LegacyOpeningMobaTactics.StarterCount; i++)
            {
                float top = 0.61f - i * 0.076f;
                string line = i < projected.Length ? Assignment(projected[i], i) :
                    StartingRole(i) + Localize(" · 缺员，需补签", " · Vacant, sign a player");
                Label("Sale Projected Starter " + i, saleReview, line, 18, 0.07f, top - 0.07f, 0.48f, top);
            }

            int slot = System.Array.IndexOf(league.PlayerTeam.Members.ToArray(), player);
            string action = slot < 0 ? Localize("当前为替补", "Currently on the bench") :
                league.MobaLineupLocked ? Localize("阵容已锁定", "Lineup locked") :
                league.Reserves.Count == 0 ? Localize("暂无替补 · ", "No reserves · ") + StartingRole(slot) :
                Localize("立即换下该选手 · ", "Replace now at ") + StartingRole(slot);
            Label("Sale Cover Action", saleReview, action, 19, 0.51f, 0.62f, 0.93f, 0.70f);
            if (slot >= 0 && !league.MobaLineupLocked)
            {
                for (int i = 0; i < league.Reserves.Count; i++)
                {
                    var reserve = league.Reserves[i];
                    float top = 0.61f - i * 0.076f;
                    string reason = leaving.Contains(reserve.Id) ? Localize(" · 待交割", " · Sale pending") :
                        league.SalaryOn(reserve, date) <= 0 ? Localize(" · 合同失效", " · Inactive contract") :
                        league.ActiveListing(reserve.Id) != null ? Localize(" · 已挂牌", " · Listed") : "";
                    var button = Button("Start Sale Cover " + i, saleReview, Assignment(reserve, slot) + reason,
                        () => StartSaleCover(item, player, slot, reserve), 0.51f, top - 0.068f, 0.93f, top);
                    button.interactable = !leaving.Contains(reserve.Id) && league.SalaryOn(reserve, date) > 0;
                }
            }
            string block = league.OutgoingListingBlock(player, date);
            Label("Sale Review Feedback", saleReview, notice.Length > 0 ? notice : block.Length > 0 ? block :
                Localize("换人立即生效，撤牌不会还原阵容。", "Changes apply now. Withdrawing a listing keeps the new lineup."),
                17, 0.07f, 0.075f, 0.48f, 0.20f);
            if (slot >= 0 && FindSaleCover != null && !directListing && !outsideMarket)
            {
                bool full = league.Recruitment.IsFullOn(date);
                Button("Find Sale Cover", saleReview, full ? Localize("名单已满", "Squad full") : Localize("去市场补强", "Find cover"), () =>
                {
                    if (league.ActiveListing(player.Id) == item && league.PlayerTeam.Members.ElementAtOrDefault(slot) == player)
                        FindSaleCover(player);
                    else
                        ReviewSales(item, Localize("阵容或挂牌已变，请重新选择。", "Lineup or listing changed. Select again."));
                }, 0.51f, 0.09f, 0.69f, 0.175f).interactable = !full;
            }
            Button("Withdraw Reviewed Listing", saleReview, Localize("撤销挂牌", "Withdraw listing"), () =>
            {
                listingPlayer = player;
                pendingWithdrawal = item;
                ShowListingDialog();
            }, 0.71f, 0.09f, 0.93f, 0.175f).interactable = block.Length == 0;
        }

        private void StartSaleCover(Sale item, Member player, int slot, Member reserve)
        {
            if (!saleReview.gameObject.activeInHierarchy || (listingDialog != null && listingDialog.activeSelf))
                return;
            bool applied = league.ActiveListing(player.Id) == item &&
                league.PlayerTeam.Members.ElementAtOrDefault(slot) == player &&
                league.ActiveListing(reserve.Id) is not { buyerId: not 0 } &&
                league.SalaryOn(reserve, date) > 0 && league.TryStartReserve(reserve, slot);
            Refresh();
            string name = reserve.Draft.PlayerIdentity.Nickname;
            ReviewSales(item, applied ? Localize($"{name} 已首发，挂牌不变。", $"{name} now starts. Listing unchanged.") :
                Localize("换人未完成，请核对阵容和挂牌状态。", "Substitution failed. Check the lineup and listings."));
            if (applied)
                changed();
        }

        private void OpenListing()
        {
            listingPlayer = member;
            pendingWithdrawal = league.ActiveListing(member.Id);
            if (pendingWithdrawal == null && ShowListingWarnings())
                return;
            ShowListingDialog();
        }

        private void ShowListingDialog()
        {
            var posted = pendingWithdrawal;
            displayedBuyer = posted?.buyerId ?? 0;
            string name = listingPlayer.Draft.PlayerIdentity.Nickname;
            if (posted == null)
            {
                if (priceDialog == null) CreatePriceDialog();
                listingDialog = priceDialog;
                refreshListingCaptions();
                var pane = priceDialog.transform.Find("Panel");
                pane.Find("title").GetComponent<Text>().text = Localize("出售选手", "Sell player");
                listingMessage = pane.Find("msg").GetComponent<Text>();
                listingAmount.text = Localize("设置选手挂牌价", "Set asking price");
                for (int i = 0; i < priceButtons.Length; i++)
                    priceButtons[i].GetComponentInChildren<Text>(true).text = Money(league.OutgoingListingPrice(listingPlayer, i));
                SelectListingPrice(0);
            }
            else
            {
                // UITeamMemberItemContractSelf uses the common UIDialog for withdrawal, not the four price tiers.
                if (withdrawalDialog == null) CreateWithdrawalDialog();
                listingDialog = withdrawalDialog;
                var box = withdrawalDialog.transform.Find("Animation");
                box.Find("title").GetComponent<Text>().text = Localize("撤销挂牌", "Withdraw listing");
                box.Find("btn/btnCancel/Text").GetComponent<Text>().text = Localize("取消", "Cancel");
                box.Find("btn/btnConfirm/Text").GetComponent<Text>().text = Localize("确认", "Confirm");
                listingMessage = box.Find("content").GetComponent<Text>();
            }
            listingMessage.supportRichText = false;
            listingMessage.resizeTextForBestFit = true;
            listingMessage.resizeTextMinSize = 12;
            listingMessage.resizeTextMaxSize = listingMessage.fontSize;
            listingMessage.text = posted == null ? Localize("确定买家次日自动转会，确认成交邮件后收款。",
                "Automatic transfer the day after a winning bid. Collect via mail.") :
                posted.buyerId != 0 ? Localize($"撤销 {name} 的挂牌并取消 {Money(posted.price)} 的交易？",
                    $"Withdraw {name} and cancel the {Money(posted.price)} sale?") :
                Localize($"确定撤销 {name} 的挂牌？", $"Withdraw the listing for {name}?");
            // An unconfirmed listing cannot transfer before the day after the next bid.
            bool soldTomorrow = displayedBuyer != 0;
            bool canReceiveBid = league.ContractMarket.WindowCloses(date) > date;
            long atRisk = soldTomorrow || canReceiveBid
                ? league.Endorsements.UnissuedFrom(listingPlayer.Id, date.AddDays(soldTomorrow ? 1 : 2)) : 0;
            if (atRisk > 0)
                listingMessage.text += soldTomorrow
                    ? Localize($"\n明日交割将失去代言款 {Money(atRisk)}。", $"\nSelling tomorrow forfeits {Money(atRisk)} in endorsements.")
                    : Localize($"\n成交可能损失代言款，最多 {Money(atRisk)}。", $"\nA sale could cost up to {Money(atRisk)} in endorsements.");
            listingDialog.transform.SetAsLastSibling();
            listingDialog.SetActive(true);
        }

        private void CreateWithdrawalDialog()
        {
            withdrawalDialog = LegacyOpeningCareerMenu.Instantiate("Title/dialog", root, "Withdraw Player Listing", font);
            var shade = withdrawalDialog.GetComponent<Image>();
            shade.enabled = shade.raycastTarget = true;
            shade.color = new Color(0, 0, 0, .6f);
            var box = withdrawalDialog.transform.Find("Animation");
            box.localScale = Vector3.one;
            BindListingActions(withdrawalDialog, box.Find("btn/btnCancel"), box.Find("btn/btnConfirm"));
        }

        private void CreatePriceDialog()
        {
            priceDialog = LegacyOpeningCareerMenu.Instantiate("UI/Club/team_member_listing", root,
                "List Player For Transfer", font);
            var pane = priceDialog.transform.Find("Panel");
            listingTip = pane.Find("content/tip").GetComponent<Text>();
            listingAmount = pane.Find("content").GetComponent<Text>();
            listingAmount.text = "设置选手挂牌价";
            var controls = pane.Find("content/Buttons");
            priceButtons = Enumerable.Range(0, 4).Select(i => controls.Find(i.ToString()).GetComponent<Button>()).ToArray();
            for (int i = 0; i < priceButtons.Length; i++)
            {
                int index = i;
                // The source prefab starts on tier four. Show exactly one selected price from the first frame.
                var colors = priceButtons[i].colors;
                colors.fadeDuration = 0;
                priceButtons[i].colors = colors;
                priceButtons[i].onClick.AddListener(() => SelectListingPrice(index));
            }
            var cancel = pane.Find("btn/BtnCancel");
            var confirm = pane.Find("btn/BtnOK");
            cancel.GetComponentInChildren<Text>().text = "取消";
            confirm.GetComponentInChildren<Text>().text = "确认";
            BindListingActions(priceDialog, cancel, confirm);
            refreshListingCaptions = LegacyTitleGameSettings.BindCaptions(priceDialog);
        }

        private void BindListingActions(GameObject dialog, Transform cancel, Transform confirm)
        {
            cancel.GetComponent<Button>().onClick.AddListener(() =>
            {
                if (listingDialog == dialog && dialog.activeInHierarchy)
                    CloseListingDialog();
            });
            confirm.GetComponent<Button>().onClick.AddListener(() =>
            {
                if (listingDialog == dialog && dialog.activeInHierarchy)
                    ConfirmListing();
            });
        }

        private void SelectListingPrice(int index)
        {
            priceTier = index;
            listingTip.text = Localize("挂牌价格  ", "Asking price  ") + Money(league.OutgoingListingPrice(listingPlayer, index));
            for (int i = 0; i < priceButtons.Length; i++)
                priceButtons[i].interactable = i != index;
        }

        private void ConfirmListing()
        {
            if (!listingDialog.activeInHierarchy)
                return;
            bool posting = pendingWithdrawal == null;
            bool applied = league.ActiveListing(listingPlayer.Id) == pendingWithdrawal &&
                (pendingWithdrawal?.buyerId ?? 0) == displayedBuyer &&
                (posting ? league.TryPostListing(listingPlayer, date, priceTier) : league.TryWithdrawListing(listingPlayer, date));
            if (!applied)
            {
                string reason = league.OutgoingListingBlock(listingPlayer, date);
                listingMessage.text = reason.Length > 0 ? reason : Localize("挂牌状态已变，请取消并重新查看。", "Listing changed. Cancel and reopen.");
                return;
            }
            saleReview?.gameObject.SetActive(false);
            if (directListing)
            {
                CloseListingDialog();
                changed();
                return;
            }
            listingDialog.SetActive(false);
            // A listing change can remove the selected player from the contract search.
            bool removed = renewing && member != null && !SquadResults().Contains(member);
            if (removed)
                ClearFilteredRenewal();
            else
                Refresh();
            string name = listingPlayer.Draft.PlayerIdentity.Nickname;
            string cancelled = removed && feedback.text.Length > 0 ? "\n" + feedback.text : "";
            feedback.text = posting ? Localize($"{name} 已挂牌。点击「本队挂牌」查看递补。", $"{name} listed. Open Our listings to check cover.") :
                Localize($"{name} 的挂牌已撤销。", $"Listing withdrawn for {name}.");
            feedback.text += cancelled;
            changed();
        }
    }
}
