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
        private Member renewalPlayer;
        private Text renewalSchedule;

        internal void OpenRenewalContract()
        {
            if (renewalSheet != null || !renewing || member == null || !offer.isActiveAndEnabled || !offer.IsInteractable() ||
                viewingCurrent || lineupOnly || league.ContractMarket.RenewalBlock(member, date).Length != 0)
                return;
            var current = league.ContractAt(member, date);
            renewalPlayer = member;
            string value = Localize("身价 ", "Value ") + Money(league.ContractMarket.SquadPlayerValue(member));
            string until = Money(league.SalaryOn(member, date)) + Localize(" / 月\n到期 ", " / month\nExpires ") +
                FormatDate(current.EndDate);
            renewalSheet = new LegacyOpeningPlayerContractSheet(root, font, league, date, null, member,
                CurrentChoice(), value, until, EditRenewalTerm, SendRenewalTerms, SignRenewalTerms, CloseRenewalContract);
            BindRenewalSide(current);
            offerControls.alpha = 0;
            offerControls.interactable = offerControls.blocksRaycasts = false;
            RefreshRenewalSheet();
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
            var quote = league.ContractMarket.QuoteRenewal(member, date, CurrentChoice(), starter);
            string duration = FormatDate(quote.Terms.StartDate) + " – " + FormatDate(quote.Terms.EndDate);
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
            if (renewalSheet == null || !accepted || member != renewalPlayer || !confirm.interactable) return;
            CloseRenewalContract();
            Confirm();
        }

        private void CloseRenewalContract()
        {
            if (renewalSheet == null) return;
            renewalSheet.Close();
            renewalSheet = null;
            renewalPlayer = null;
            renewalSchedule = null;
            offerControls.alpha = 1;
            offerControls.interactable = offerControls.blocksRaycasts = true;
        }
    }
}
