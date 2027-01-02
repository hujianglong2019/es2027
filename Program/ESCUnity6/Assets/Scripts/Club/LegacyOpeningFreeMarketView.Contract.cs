using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Candidate = ESportsClub.Club.LegacyOpeningRecruitment.Candidate;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningFreeMarketView
    {
        private LegacyOpeningPlayerContractSheet contractSheet;
        private Candidate offeredAgent;
        private bool fromReportRow;
        private GameObject signingExpense, signingCancelled;
        private CanvasGroup signingControls;
        private Action<bool> signingDecision;

        private System.Action returnToMarketList;

        internal void OpenMarketAgent(Candidate agent, LegacyOpeningContractMarketView.AgentAction action, System.Action resume)
        {
            ShowTasks(false);
            if (!CanBrowseAgents || !league.Recruitment.Market(date).Contains(agent))
            {
                SetContractOpen(true);
                resume();
                return;
            }
            if (action == LegacyOpeningContractMarketView.AgentAction.Scout)
            {
                ShowProspect(agent);
                return;
            }
            RevealProspect(agent);
            OpenPlayerContract(agent);
            returnToMarketList = resume;
        }

        internal void OpenReportCandidate(Candidate candidate)
        {
            if (report == null || !CanOffer(candidate)) return;
            OpenPlayerContract(candidate);
            fromReportRow = contractSheet != null && offeredAgent == candidate;
        }

        private void OpenPlayerContract(Candidate candidate, bool keepComparedTerms = false)
        {
            if (contractSheet != null || (!CanBrowseAgents && report == null) || !Available().Contains(candidate))
                return;
            ShowAgentTerms(candidate);
            // UIContractPlayerNew uses the first option for each untried clause.
            if (league.ContractMarket.PausedSigning(candidate, date).HasValue)
            {
                ResetTerms();
                Refresh();
            }
            else if (!keepComparedTerms && !negotiated && !league.Recruitment.LastRefusal(candidate, date).HasValue)
            {
                contractRole.SetValueWithoutNotify(0);
                Array.Clear(options, 0, options.Length);
                Refresh();
            }
            offeredAgent = candidate;
            // Keep the same transaction and lineup controls available when switching to placement.
            marketControls.interactable = false;
            marketControls.alpha = 0;
            marketControls.blocksRaycasts = false;
            var value = KnownValue(selected) is long amount ? Dollars(amount) : Localize("待考察", "Unknown");
            contractSheet = new LegacyOpeningPlayerContractSheet(root, font, league, date, selected, null, Choice(),
                Localize("身价 ", "Value ") + value, Localize("自由选手", "Free agent"),
                ChangeClause, SubmitPlayerTerms, ReviewSigningPayment, CancelPlayerContract);
            ShowFreeAgentSide(contractSheet.Root, selected);
            RefreshPlayerContract();
        }

        private void ChangeClause(int clause, int value)
        {
            if (contractSheet == null || signingControls != null || selected != offeredAgent || !CanOffer(selected) ||
                league.ContractMarket.PausedSigning(selected, date).HasValue) return;
            if (clause == 0)
                contractRole.SetValueWithoutNotify(value);
            else
                options[clause - 1] = value;
            InvalidateOffer();
            RefreshPlayerContract();
        }

        private void RefreshPlayerContract()
        {
            root.GetComponent<Image>().color = new Color(.035f, .05f, .08f, .32f);
            bool paused = league.ContractMarket.PausedSigning(selected, date).HasValue;
            contractSheet.Refresh(Choice(), negotiated, !paused, status.text, negotiate.GetComponentInChildren<Text>(true).text,
                negotiated ? sign.interactable : negotiate.interactable, paymentCancelled: paused);
        }

        private void SubmitPlayerTerms()
        {
            if (contractSheet == null || signingControls != null || !contractSheet.CanSend) return;
            if (negotiated)
            {
                ReviewSigningPayment();
                return;
            }
            int left = league.Recruitment.OffersLeft(selected, date);
            Negotiate();
            if (selected != offeredAgent)
            {
                CancelPlayerContract();
                return;
            }
            RefreshPlayerContract();
            if (!negotiated && left == league.Recruitment.OffersLeft(selected, date)) return;
            contractSheet.ShowResult(negotiated, Choice());
        }

        private void ReviewSigningPayment()
        {
            if (signingControls != null || !negotiated || selected == null || !CanSubmitContract(sign)) return;
            var player = selected;
            var market = league.Recruitment;
            var terms = Choice();
            var offeredOn = date;
            var quote = market.Quote(player, date, terms);
            bool Current() => selected == player && league.Recruitment == market && offeredOn == date &&
                negotiated && terms.Equals(Choice()) && market.CanNegotiate(player, date, terms) &&
                quote.Accepted && quote.Equals(market.Quote(player, date, terms)) && market.CanAfford(quote);
            void Invalid()
            {
                negotiated = false;
                status.text = Localize("签约条件已变化，请重新报价。未扣费。", "Terms changed. No charge. Submit another offer.");
                Refresh();
                if (contractSheet != null) RefreshPlayerContract();
            }
            contractSheet?.Form.Find("ResultPanel").gameObject.SetActive(false);
            if (!Current())
            {
                Invalid();
                return;
            }
            if (plannedSlot >= 0 && !PlacementValid())
            {
                DiscardChangedPlacement();
                Refresh();
                if (contractSheet != null) RefreshPlayerContract();
                return;
            }
            signingExpense ??= LegacyOpeningPlayerContractSheet.CreatePayment(root, font, "Free Signing", Decide);
            string name = player.Player.PlayerIdentity.Nickname;
            int days = LegacyOpeningContractMarket.CancelledNegotiationDays;
            var pane = LegacyOpeningPlayerContractSheet.PreparePayment(signingExpense, "Free Signing",
                Localize($"{name} · 签约付款", $"{name} · Signing payment"), Localize("确认签约", "Confirm signing"),
                Localize($"取消付款后，选手将在 {days} 天内拒绝谈判。", $"Cancelling payment stops talks for {days} days."),
                quote.SigningFee, league.Balance);
            signingDecision = pay =>
            {
                if (!Current() || (!pay && !league.ContractMarket.TryCancelFreeSigning(player, date, terms)))
                {
                    Invalid();
                    return;
                }
                if (pay)
                {
                    FinishSigning();
                    return;
                }
                negotiated = false;
                Refresh();
                if (contractSheet != null) RefreshPlayerContract();
                ShowCancelledSigning();
                changed();
            };
            LockSigningControls();
            LegacyOpeningExpenseDialog.Show(pane);
        }

        private void Decide(bool pay)
        {
            if (!signingExpense.activeInHierarchy || signingDecision == null) return;
            var decision = signingDecision;
            CloseSigningPayment();
            decision(pay);
        }

        private void LockSigningControls()
        {
            signingControls = contractSheet == null ? marketControls :
                contractSheet.Root.GetComponent<CanvasGroup>() ?? contractSheet.Root.gameObject.AddComponent<CanvasGroup>();
            signingControls.interactable = signingControls.blocksRaycasts = false;
        }

        private void ShowCancelledSigning()
        {
            if (signingCancelled == null)
            {
                signingCancelled = LegacyOpeningCareerMenu.Instantiate("Title/dialog", root, "Free Signing Cancelled", font);
                var shade = signingCancelled.GetComponent<Image>();
                shade.enabled = shade.raycastTarget = true;
                shade.color = new Color(0, 0, 0, .6f);
                var panel = signingCancelled.transform.Find("Animation");
                panel.Find("btn/btnCancel").gameObject.SetActive(false);
                var ok = LegacyOpeningCareerMenu.Bind(panel, "btn/btnConfirm", "Acknowledge Cancelled Signing", () =>
                {
                    if (signingCancelled.activeInHierarchy) CloseSigningPayment();
                });
                ((RectTransform)ok.transform).anchoredPosition = Vector2.zero;
            }
            var box = signingCancelled.transform.Find("Animation");
            LegacyOpeningPlayerContractSheet.ContractText(box, "title", Localize("签约未完成", "Signing cancelled"));
            LegacyOpeningPlayerContractSheet.ContractText(box, "content", status.text);
            LegacyOpeningPlayerContractSheet.ContractText(box, "btn/Acknowledge Cancelled Signing/Text", Localize("知道了", "OK"));
            LockSigningControls();
            signingCancelled.transform.SetAsLastSibling();
            signingCancelled.SetActive(true);
        }

        private void CloseSigningPayment()
        {
            if (signingControls == null) return;
            signingDecision = null;
            signingExpense?.SetActive(false);
            signingCancelled?.SetActive(false);
            signingControls.interactable = signingControls.blocksRaycasts = true;
            signingControls = null;
        }

        private void FinishSigning()
        {
            Sign();
            if (contractSheet == null) return;
            if (selected == offeredAgent)
            {
                RefreshPlayerContract();
                return;
            }
            var signed = league.Recruitment.WasSigned(offeredAgent);
            ClosePlayerContract();
            if (signed && lastSigning != null && CanBrowseAgents)
            {
                string receipt = status.text;
                ShowAgentList();
                ShowNewSigning(lastSigning, receipt);
            }
        }

        private void CancelPlayerContract()
        {
            if (signingControls != null) return;
            var resume = returnToMarketList;
            bool returnToLetter = fromReportRow;
            ClosePlayerContract();
            negotiated = false;
            status.text = "";
            if (returnToLetter)
            {
                back.onClick.Invoke();
                return;
            }
            ShowAgentList();
            if (resume == null) return;
            SetContractOpen(true);
            resume();
        }

        private void ClosePlayerContract()
        {
            CloseSigningPayment();
            if (contractSheet == null) return;
            contractSheet.Close();
            contractSheet = null;
            returnToMarketList = null;
            offeredAgent = null;
            fromReportRow = false;
            marketControls.interactable = true;
            marketControls.alpha = 1;
            marketControls.blocksRaycasts = true;
            LegacyOpeningTransferWindow.Resize(root, shell, false);
        }
    }
}
