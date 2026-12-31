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
            if (!keepComparedTerms && !negotiated && !league.Recruitment.LastRefusal(candidate, date).HasValue)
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
                ChangeClause, SubmitPlayerTerms, ConfirmPlayerTerms, CancelPlayerContract);
            ShowFreeAgentSide(contractSheet.Root, selected);
            RefreshPlayerContract();
        }

        private void ChangeClause(int clause, int value)
        {
            if (contractSheet == null || selected != offeredAgent || !CanOffer(selected)) return;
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
            contractSheet.Refresh(Choice(), negotiated, true, status.text, negotiate.GetComponentInChildren<Text>(true).text,
                negotiated ? sign.interactable : negotiate.interactable);
        }

        private void SubmitPlayerTerms()
        {
            if (contractSheet == null || !contractSheet.CanSend) return;
            if (negotiated)
            {
                ConfirmPlayerTerms();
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

        private void ConfirmPlayerTerms()
        {
            if (contractSheet == null || selected != offeredAgent || !negotiated) return;
            Sign();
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
