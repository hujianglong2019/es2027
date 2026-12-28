using System;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        internal void AdvanceManagementDay(DateTime day)
        {
            bool isFps = GameType == LegacyOpeningConfig.Game.FPS;
            CupRegistration.ProcessDay(day);
            AdvanceAiMatchesThrough(day);
            if (!isFps)
            {
                AdvancePromotionThrough(day);
                AdvanceWinterPromotionThrough(day);
            }
            else if (day >= RegularSeasonEndDate)
                AdvancePromotionThrough(day);
            DrawIntercontinentalCups(day);
            AdvanceOpeningCupThrough(day);
            if (isFps)
                AdvanceWorldCupCareerThrough(day);
            AdvanceWorldCupRewardsThrough(day);
            AdvanceCupNotices(day);
            AdvanceLeagueResultMail(day);
            AdvanceRetirements(day);
            MatchMail.AdvanceThrough(day);
            Publicity.Advance(day);
            AdvanceLeagueSponsors(day);
            IssueLeagueSponsorOffer(day);
            if (day.Day == 1 || day.Month == 1)
                CupSponsors.ProcessCalendarDay(day);
            Construction.AdvanceThrough(day);
            FacilityMaintenance.ProcessDay(day);
            StaffRecruitment.AdvanceThrough(day);
            StaffRecruitment.AdvanceStaffUnlocks(day);
            Scouting.AdvanceSeek(day);
            Training.AdvanceThrough(day);
            Payroll.ProcessDay(day);
            ProcessContractDepartures(day);
            AdvanceOutgoingSales(day);
            Endorsements.Advance(day);
            AdvanceAiReserveDeals(day);
            BackfillAiTransferReserves(day);
            CheckAiRetirementRequests(day);
            if (!isFps)
                ProcessWinterTransferWindow(day);
            TeamRelations.AdvanceThrough(day);
            if (isFps)
                FpsResearch.AdvanceThrough(day);
            else
            {
                MemberEvents.AdvanceThrough(day);
                Communication.AdvanceThrough(day);
                MobaResearch.AdvanceThrough(day);
            }
            FinanceLedger.CheckForBankruptcy(day);
        }
    }
}
