using System;
using UnityEngine;
using UnityEngine.UI;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using static ESportsClub.Club.LegacyOpeningPlayerContractSheet;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningContractMarketView
    {
        private LegacyOpeningPlayerContractSheet renewalSheet;
        private CanvasGroup renewalControls;
        private bool fromRenewalMail, returnFromRenewal;
        private Member renewalPlayer;
        private Text renewalSchedule;
        private GameObject renewalExpense, renewalCancelled;
        private Action<bool> renewalDecision;

        // The squad manager combines UITransfers rows with UIContractPlayer's original signed terms.
        private readonly Transform contractForm = Resources.Load<GameObject>("UI/Club/player_contract").transform;
        private readonly Transform squadRow = Resources.Load<GameObject>("UI/Club/free_market_results").transform.Find("Item");
        private RectTransform agreementFace;

        private static void FitMarketRow(RectTransform rect, float x, float y, float right, float top)
        {
            rect.anchorMin = new Vector2(x, y);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private Button ContractAction(string name, Transform parent, string caption, Action action, float x, float y,
            float right, float top, bool primary = false)
        {
            var rect = (RectTransform)UnityEngine.Object.Instantiate(contractForm.Find(primary ? "BtnOffer" : "BtnCancel"),
                parent, false);
            rect.name = name;
            rect.gameObject.SetActive(true);
            FitMarketRow(rect, x, y, right, top);
            var title = ContractText(rect, "Text", caption);
            title.font = font;
            title.resizeTextMaxSize = 19;
            title.resizeTextForBestFit = true;
            FitMarketRow(title.rectTransform, .02f, 0, .98f, 1);
            var actionButton = rect.GetComponent<Button>();
            actionButton.onClick.AddListener(action.Invoke);
            return actionButton;
        }

        private RectTransform ContractFace(Transform parent, bool interactive)
        {
            var rect = (RectTransform)UnityEngine.Object.Instantiate(contractForm.Find("Player/head"), parent, false);
            rect.name = interactive ? "Review Signed Contract" : "Contract Row Portrait";
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchorMin = rect.anchorMax = new Vector2(0, .5f);
            rect.anchoredPosition = new Vector2(interactive ? -48 : 19, interactive ? 10 : 0);
            rect.localScale = Vector3.one * (interactive ? 1 : .35f);
            rect.gameObject.SetActive(true);
            rect.Find("name").gameObject.SetActive(interactive);
            var button = rect.GetComponent<Button>();
            button.enabled = interactive;
            if (interactive)
            {
                button.interactable = true;
                button.onClick.AddListener(ReviewSquadAgreement);
                var label = ContractText(rect, "name");
                label.font = font;
                label.rectTransform.sizeDelta = new Vector2(90, 28);
                label.resizeTextMaxSize = 16;
                label.resizeTextForBestFit = true;
            }
            return rect;
        }

        private Button SquadCandidate(Member player, string summary, float bottom, float top, bool concern)
        {
            var row = (RectTransform)UnityEngine.Object.Instantiate(squadRow, entries, false);
            row.name = "Contract Candidate";
            row.gameObject.SetActive(true);
            FitMarketRow(row, 0, bottom, .745f, top);
            foreach (Transform child in row)
                child.gameObject.SetActive(child.name == "nickName");
            var label = row.Find("nickName").GetComponent<Text>();
            label.transform.SetAsFirstSibling();
            label.font = font;
            label.alignment = TextAnchor.MiddleLeft;
            label.supportRichText = label.raycastTarget = false;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = 17;
            label.resizeTextForBestFit = true;
            label.text = player.Draft.PlayerIdentity.Nickname + summary;
            FitMarketRow(label.rectTransform, .13f, 0, .99f, 1);
            if (!concern)
                LegacyOpeningContractPortrait.Show(ContractFace(row, false), player.Draft.PlayerIdentity);
            var button = row.GetComponent<Button>();
            button.onClick.AddListener(() => OpenCandidate(player, null));
            return button;
        }

        private void RefreshAgreementFace()
        {
            bool show = renewing && member != null && !lineupOnly;
            details.rectTransform.anchorMin = new Vector2(show ? .53f : .44f, .70f);
            if (show)
            {
                agreementFace ??= ContractFace(details.transform, true);
                LegacyOpeningContractPortrait.Show(agreementFace, member.Draft.PlayerIdentity);
                ContractText(agreementFace, "name", Localize("查合同", "Contract"));
            }
            if (agreementFace != null)
                agreementFace.gameObject.SetActive(show);
        }

        private void ReviewSquadAgreement()
        {
            if (!renewing || lineupOnly || member == null || renewalSheet != null || renewalDecision != null ||
                !agreementFace.gameObject.activeInHierarchy || !offerControls.interactable)
                return;
            var current = league.ContractAt(member, date);
            var agreement = viewingCurrent ? current : league.ContractMarket.PendingContract(member, date) ?? current;
            CreateRenewalSheet(false, agreement);
        }

        internal void OpenRenewalContract() => BeginRenewal(outsideMarket);

        private void BeginRenewal(bool direct)
        {
            if (renewalSheet != null || !renewing || member == null || lineupOnly || renewalDecision != null)
                return;
            var market = league.ContractMarket;
            // A profile can request a signed agreement before the renewal window or after a renewal.
            var pending = market.PendingContract(member, date);
            if (direct && !fromRenewalMail && (viewingCurrent || pending.HasValue))
            {
                CreateRenewalSheet(true, viewingCurrent ? league.ContractAt(member, date) : pending);
                return;
            }
            if (!offer.isActiveAndEnabled || viewingCurrent)
                return;
            bool paused = direct && market.PausedRenewal(member, date).HasValue &&
                date <= league.ContractAt(member, date).EndDate && !market.PendingContract(member, date).HasValue;
            if (!paused && (!offer.IsInteractable() || market.RenewalBlock(member, date).Length != 0))
                return;
            CreateRenewalSheet(direct);
        }

        private void CreateRenewalSheet(bool direct, LegacyOpeningContracts.Terms? signed = null)
        {
            var current = league.ContractAt(member, date);
            renewalPlayer = member;
            returnFromRenewal = direct;
            string value = Localize("身价 ", "Value ") + Money(league.ContractMarket.SquadPlayerValue(member));
            string until = Money(signed?.MonthlySalary ?? league.SalaryOn(member, date)) +
                Localize(" / 月\n到期 ", " / month\nExpires ") + FormatDate(signed?.EndDate ?? current.EndDate);
            Action submit = signed.HasValue ? CloseRenewalContract : SendRenewalTerms;
            renewalSheet = new LegacyOpeningPlayerContractSheet(root, font, league, date, null, member,
                CurrentChoice(), value, until, EditRenewalTerm, submit, SignRenewalTerms, DismissRenewal, signed);
            renewalControls = renewalSheet.Root.gameObject.AddComponent<CanvasGroup>();
            // The reminder also links to squad planning and budget tools. They stay optional.
            if (direct && fromRenewalMail && !league.ContractMarket.RenewalPausedUntil(member, date).HasValue)
            {
                var center = renewalSheet.Root.Find("Contract Center");
                var manage = (RectTransform)UnityEngine.Object.Instantiate(renewalSheet.Form.Find("Cancel Player Contract"), center, false);
                manage.anchorMin = manage.anchorMax = Vector2.one;
                manage.pivot = new Vector2(1, .5f);
                manage.anchoredPosition = new Vector2(-102, -33);
                manage.sizeDelta = new Vector2(195, 30);
                ContractText(manage, "Text", Localize("续约管理", "Manage renewals"));
                LegacyOpeningCareerMenu.Bind(center, manage.name, "Open Renewal Management", () =>
                {
                    if (manage.gameObject.activeInHierarchy && renewalControls.interactable)
                        CloseRenewalContract();
                });
            }
            BindRenewalSide(current);
            offerControls.alpha = 0;
            offerControls.interactable = offerControls.blocksRaycasts = false;
            if (signed is { } agreement)
            {
                bool next = !viewingCurrent && league.ContractMarket.PendingContract(member, date).HasValue;
                string title = next ? Localize("新合同", "New contract") : Localize("现合同", "Current contract");
                string notice = next
                    ? Localize($"新月薪从 {FormatDate(agreement.PayrollStartAfter(current))} 起结算。",
                        $"New salary applies from {FormatDate(agreement.PayrollStartAfter(current))}.")
                    : league.ContractMarket.RenewalBlock(member, date);
                if (string.IsNullOrEmpty(notice))
                    notice = Localize("可返回合同管理协商续约。", "Return to contract management to negotiate a renewal.");
                renewalSheet.ShowAgreement(title, notice);
                renewalSchedule.text = title + "\n" + FormatDate(agreement.StartDate) + " – " +
                    FormatDate(agreement.EndDate) + "\n" + notice;
                return;
            }
            RefreshRenewalSheet();
        }

        private void DismissRenewal()
        {
            if (renewalSheet == null || !renewalControls.interactable) return;
            if (returnFromRenewal) Return();
            else CloseRenewalContract();
        }

        private void BindRenewalSide(LegacyOpeningContracts.Terms current)
        {
            var profile = OwnedProfile(renewalSheet.Root, league, member, date, null, out var side, out var scroll);
            var body = scroll.content;
            body.Find("buttonType/Ability").name = "Renewal Player Ability";
            body.Find("buttonType/Overview").name = "Renewal Player Overview";
            var payments = Rect("Existing Contract Bonuses", body, 0, 1, 1, 1);
            payments.pivot = new Vector2(.5f, 1);
            payments.sizeDelta = new Vector2(0, 145);
            LegacyOpeningScheduleView.Label("Existing Bonuses", payments, font,
                Localize($"胜场奖金　{Money(current.MatchBonus)}\n联赛冠军奖　{Money(current.SeasonBonus)}\n违约金　{Money(current.Penalty)}",
                    $"Win bonus   {Money(current.MatchBonus)}\nLeague title bonus   {Money(current.SeasonBonus)}\nRelease clause   {Money(current.Penalty)}"),
                21, new Vector2(.05f, .03f), new Vector2(.97f, .97f), TextAnchor.UpperLeft);

            var comparison = Rect("Next Contract", body, 0, 1, 1, 1);
            comparison.pivot = new Vector2(.5f, 1);
            comparison.sizeDelta = new Vector2(0, 192);
            renewalSchedule = LegacyOpeningScheduleView.Label("Renewal Schedule", comparison, font, "", 21,
                new Vector2(.05f, .03f), new Vector2(.97f, .97f), TextAnchor.UpperLeft);
            profile.ShowOverview();
            scroll.verticalNormalizedPosition = 1;
            renewalSheet.BindProfile(side);
        }

        private void EditRenewalTerm(int clause, int value)
        {
            if (renewalSheet == null || member != renewalPlayer || accepted || ConcernBlocksOffer ||
                league.ContractMarket.RenewalPausedUntil(member, date).HasValue ||
                league.ContractMarket.PatienceRemaining(member, date) == 0)
                return;
            if (clause == 0)
                starter = value == 0;
            else
                choice[clause - 1] = value;
            feedback.text = "";
            Refresh();
            RefreshRenewalSheet();
        }

        private void RefreshRenewalSheet()
        {
            if (renewalSheet == null || member != renewalPlayer)
                return;
            var market = league.ContractMarket;
            var quote = market.QuoteRenewal(member, date, CurrentChoice(), starter);
            string duration = FormatDate(quote.Terms.StartDate) + " – " + FormatDate(quote.Terms.EndDate);
            if (market.PausedRenewal(member, date) is { } paused)
            {
                renewalSheet.Root.Find("Contract Center/Open Renewal Management")?.gameObject.SetActive(false);
                // Cancelled records preserve option indices. Training and publicity can change later prices.
                bool later = paused.OfferedOn < date;
                string heading = later ? Localize("原条款 · 按今日估算", "Previous terms at today's rates") :
                    Localize("未签约", "Unsigned offer");
                renewalSchedule.text = heading + "\n" + duration + "\n" + Localize(
                    $"未扣费 · 余额 {Money(league.Balance)}", $"No charge · Balance {Money(league.Balance)}");
                if (later)
                {
                    ContractText(renewalSheet.Form, "Fee/Text", Localize("预估签字费", "Est. signing fee"));
                    ContractText(renewalSheet.Form, "Fee/Text (2)", Localize("预估总计", "Est. total"));
                }
                string next = FormatDate(paused.Resume);
                renewalSheet.Refresh(CurrentChoice(), false, false, Localize($"已取消付款，未扣费。{next} 前暂停续约。",
                    $"Payment cancelled. No charge. Talks paused until {next}."),
                    Localize("续约暂停", "On hold"), false, paymentCancelled: true);
                return;
            }
            renewalSchedule.text = Localize(
                $"拟签合同\n{duration}\n签约即付 {Money(quote.SigningFee)} · 余额 {Money(league.Balance)}\n约定定位不会自动调整阵容。",
                $"Proposed contract\n{duration}\nDue now {Money(quote.SigningFee)} · Balance {Money(league.Balance)}\nThe promised role does not change the lineup.");
            renewalSheet.Refresh(CurrentChoice(), accepted, !ConcernBlocksOffer, feedback.text,
                Localize("提交续约报价", "Make offer"), accepted ? confirm.interactable : offer.interactable);
        }

        private void SendRenewalTerms()
        {
            if (renewalSheet == null || renewalPlayer != member || !renewalSheet.CanSend) return;
            if (accepted)
            {
                SignRenewalTerms();
                return;
            }
            int before = league.ContractMarket.PatienceRemaining(member, date);
            Submit();
            if (renewalSheet == null || member != renewalPlayer) return;
            RefreshRenewalSheet();
            if (accepted || before > league.ContractMarket.PatienceRemaining(member, date))
                renewalSheet.ShowResult(accepted, CurrentChoice());
        }

        private void SignRenewalTerms()
        {
            if (renewalSheet == null || !renewalControls.interactable || !accepted ||
                member != renewalPlayer || !confirm.interactable) return;
            Confirm();
        }

        private void CreateRenewalExpense()
        {
            renewalExpense = LegacyOpeningCareerMenu.Instantiate("UI/Club/health_treatment_expense", root,
                "Renewal Expense", font);
            var pane = renewalExpense.transform.Find("Panel");
            LegacyOpeningCareerMenu.Bind(pane, "btnCancel", "Cancel Renewal Payment", () => Decide(false));
            LegacyOpeningCareerMenu.Bind(pane, "btnConfirm", "Confirm Renewal Payment", () => Decide(true));
            var content = pane.Find("detailMultiple/Scroll View/Viewport/Content");
            var fee = (RectTransform)content.Find("detailDouble");
            var transfer = UnityEngine.Object.Instantiate(fee, content, false);
            transfer.name = "Renewal Transfer Fee";
            transfer.anchorMin = transfer.anchorMax = transfer.pivot = Vector2.up;
            transfer.anchoredPosition = Vector2.down * fee.rect.height;
            var warning = Label("Renewal Cancellation Warning", content, "", 18, 0, 1, 0, 1, TextAnchor.MiddleLeft);
            warning.rectTransform.offsetMin = new Vector2(10, -150);
            warning.rectTransform.offsetMax = new Vector2(fee.rect.width - 10, -2 * fee.rect.height);
            warning.color = new Color32(255, 193, 113, 255);
            foreach (var text in pane.GetComponentsInChildren<Text>(true))
            {
                text.supportRichText = false;
                LegacyOpeningExpenseDialog.FitLine(text, 12, text.fontSize);
            }

            void Decide(bool pay)
            {
                if (!renewalExpense.activeInHierarchy || renewalDecision == null) return;
                var decision = renewalDecision;
                CloseRenewalPayment();
                decision(pay);
            }
        }

        // UIContractPlayerNew.Transfer shows two expense lines even on renewals, which have
        // no transfer fee. Only cancelling this payment triggers CanceledNegotiation.
        private void ReviewRenewalPayment()
        {
            if (!accepted || renewalDecision != null) return;
            var market = league.ContractMarket;
            var player = member;
            var offeredOn = date;
            var terms = CurrentChoice();
            var quote = market.QuoteRenewal(player, date, terms, terms.Starter);
            bool Current() => member == player && date == offeredOn && league.ContractMarket == market &&
                accepted && terms.Equals(CurrentChoice()) &&
                market.RenewalBlock(player, date).Length == 0 && quote.Accepted && league.Recruitment.CanAfford(quote) &&
                quote.Equals(market.QuoteRenewal(player, date, terms, terms.Starter));
            void Invalid()
            {
                CloseRenewalContract();
                accepted = false;
                feedback.text = Localize("续约未完成，请重新报价。未扣费。", "Renewal failed. No charge. Submit a new offer.");
                Refresh();
            }
            if (!Current())
            {
                Invalid();
                return;
            }
            // Reopen the accepted terms if payment was requested from the management list.
            if (renewalSheet == null) CreateRenewalSheet(false);
            renewalSheet.Form.Find("ResultPanel").gameObject.SetActive(false);
            if (renewalExpense == null) CreateRenewalExpense();
            var pane = renewalExpense.transform.Find("Panel");
            var list = pane.Find("detailMultiple/Scroll View").GetComponent<ScrollRect>();
            var row = list.content.Find("detailDouble");
            string name = player.Draft.PlayerIdentity.Nickname;
            pane.Find("title").GetComponent<Text>().text = Localize($"{name} · 续约付款", $"{name} · Renewal payment");
            row.Find("name").GetComponent<Text>().text = Localize("签字费", "Signing fee");
            row.Find("cost").GetComponent<Text>().text = pane.Find("total/cost").GetComponent<Text>().text = Money(-quote.SigningFee);
            list.content.Find("Renewal Transfer Fee/name").GetComponent<Text>().text = Localize("转会费", "Transfer fee");
            list.content.Find("Renewal Transfer Fee/cost").GetComponent<Text>().text = Money(0);
            int days = LegacyOpeningContractMarket.CancelledRenewalDays;
            list.content.Find("Renewal Cancellation Warning").GetComponent<Text>().text = Localize(
                $"取消付款后，选手将在 {days} 天内拒绝续约。", $"Cancelling payment stops renewal talks for {days} days.");
            pane.Find("current/finance").GetComponent<Text>().text = Money(league.Balance);
            pane.Find("Cancel Renewal Payment/Text").GetComponent<Text>().text = Localize("取消付款", "Cancel payment");
            pane.Find("Confirm Renewal Payment/Text").GetComponent<Text>().text = Localize("确认续约", "Confirm renewal");
            list.StopMovement();
            list.content.anchoredPosition = Vector2.zero;
            renewalDecision = pay =>
            {
                if (!Current() || !(pay ? market.TryRenew(player, date, terms, terms.Starter) :
                    market.TryCancelRenewal(player, date, terms)))
                {
                    Invalid();
                    return;
                }
                accepted = false;
                Refresh();
                if (pay)
                {
                    string fee = Money(quote.SigningFee);
                    feedback.text = Localize($"续约成功，已付签字费 {fee}。当前阵容不变。", $"Renewed. Signing fee paid: {fee}. Lineup unchanged.");
                }
                else
                {
                    RefreshRenewalSheet();
                    ShowCancelledRenewal();
                }
                changed();
                if (pay) DismissRenewal();
            };
            renewalControls.interactable = renewalControls.blocksRaycasts = false;
            LegacyOpeningExpenseDialog.Show(pane);
        }

        private void ShowCancelledRenewal()
        {
            if (renewalCancelled == null)
            {
                renewalCancelled = LegacyOpeningCareerMenu.Instantiate("Title/dialog", root, "Renewal Cancelled", font);
                var shade = renewalCancelled.GetComponent<Image>();
                shade.enabled = shade.raycastTarget = true;
                shade.color = new Color(0, 0, 0, .6f);
                var panel = renewalCancelled.transform.Find("Animation");
                panel.Find("btn/btnCancel").gameObject.SetActive(false);
                var ok = LegacyOpeningCareerMenu.Bind(panel, "btn/btnConfirm", "Acknowledge Cancelled Renewal", () =>
                {
                    if (renewalCancelled.activeInHierarchy) CloseRenewalPayment();
                });
                ((RectTransform)ok.transform).anchoredPosition = Vector2.zero;
            }
            var box = renewalCancelled.transform.Find("Animation");
            ContractText(box, "title", Localize("续约未完成", "Renewal cancelled"));
            ContractText(box, "content", feedback.text);
            ContractText(box, "btn/Acknowledge Cancelled Renewal/Text", Localize("知道了", "OK"));
            renewalControls.interactable = renewalControls.blocksRaycasts = false;
            renewalCancelled.transform.SetAsLastSibling();
            renewalCancelled.SetActive(true);
        }

        private void CloseRenewalPayment()
        {
            if (renewalDecision == null && renewalCancelled?.activeSelf != true) return;
            renewalDecision = null;
            renewalExpense?.SetActive(false);
            renewalCancelled?.SetActive(false);
            renewalControls.interactable = renewalControls.blocksRaycasts = true;
        }

        private void CloseRenewalContract()
        {
            CloseRenewalPayment();
            if (renewalSheet == null) return;
            renewalSheet.Close();
            renewalSheet = null;
            renewalControls = null;
            returnFromRenewal = false;
            renewalPlayer = null;
            renewalSchedule = null;
            offerControls.alpha = 1;
            offerControls.interactable = offerControls.blocksRaycasts = true;
        }
    }
}
