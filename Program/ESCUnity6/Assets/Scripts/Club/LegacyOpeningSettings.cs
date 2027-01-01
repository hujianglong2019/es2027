using System.Collections.Generic;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningSettings
    {
        public enum EmailType
        {
            Welcome = 1,
            Event = 2,
            FinanceMonthReport = 100,
            FinanceMaintenanceFee = 101,
            ClubFacilityRomeLevelUp = 201,
            ClubPublicityResult = 202,
            ClubEndorsementResult = 204,
            PlayerMarket = 300,
            StaffRecruitResult = 302,
            StaffEmail = 400,
            PlayerRenewal = 402,
            PlayerInjury = 403,
            PlayerTrainingResult = 404,
            PlayerEmail = 405,
            PlayerResearch = 406,
            PlayerFpsMapResearch = 407,
            PlayerExtraPotential = 408,
            MatchPreAnalyze = 800,
            MatchResult = 801,
            LeagueSponsorGet = 900,
            LeagueRoundResult = 901,
            LeagueSeasonResult = 902,
            LeagueSeasonResultTeam = 903,
            LeagueSponsorPromotion = 904,
            LeagueSponsorNextSeason = 905,
            LeagueSeasonRetirement = 906,
            CupOfficialEnd = 1000,
            CupOfficialBegin = 1001,
            CupSponsorRemind = 1002,
            CupSecretaryBegin = 1003,
            CupSecretaryEnd = 1004,
            CupRegister = 1005,
            TeamBuildResult_Character = 1100,
            TeamBuildResult_Mood = 1101,
            TeamBuildResult_Morale = 1102,
            StaffPositionUnlock = 1200,
            StaffRecruitStyleUnlock = 1201,
            QuickTrainingEnd = 1301,
            Communication_Trade = 1500,
            Communication_Train = 1501
        }

        private readonly HashSet<EmailType> blocked = new();
        private readonly HashSet<EmailType> autoConfirmed = new()
        {
            EmailType.TeamBuildResult_Character,
            EmailType.TeamBuildResult_Mood,
            EmailType.TeamBuildResult_Morale,
            EmailType.ClubFacilityRomeLevelUp,
            EmailType.ClubPublicityResult,
            EmailType.ClubEndorsementResult,
            EmailType.CupSecretaryEnd,
            EmailType.StaffPositionUnlock,
            EmailType.StaffRecruitStyleUnlock
        };

        public bool IsEmailEnabled(EmailType type) => !blocked.Contains(type);
        public bool IsEmailAutoConfirmed(EmailType type) => autoConfirmed.Contains(type);
        public void SetEmailEnabled(EmailType type, bool enabled) => Set(blocked, type, !enabled);
        public void SetEmailAutoConfirmed(EmailType type, bool enabled) => Set(autoConfirmed, type, enabled);

        private static void Set(HashSet<EmailType> types, EmailType type, bool included)
        {
            if (included)
                types.Add(type);
            else
                types.Remove(type);
        }
    }
}
