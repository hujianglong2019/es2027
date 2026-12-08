using System;
using System.Collections.Generic;
using System.Linq;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        private Dictionary<int, SeasonExchange> spring2019Exchanges;

        public DateTime Summer2019StartDate => Spring2019StartDate
            .AddDays(config.SeasonStartDays.First(day => day > Spring2019StartDate.DayOfYear) - 1);

        public NextSeasonMembership? GetSummer2019Membership(DateTime day)
        {
            if (GetSpring2019Exchanges(day) is not { } exchanges)
                return null;
            int currentLeague = GetSpring2019ActiveFixtures(day)[0].SeasonId % 1000;
            return GetPostseasonMembership(exchanges, currentLeague, Summer2019StartDate, day);
        }

        internal DateTime? GetSpring2019PlayoffDate(DateTime day) =>
            GetSpring2019Exchanges(day)?.Values.First().Playoff.Date;

        internal PlayerFixture GetSpring2019Playoff() => GetDomesticPlayerPlayoff(GetSpring2019Exchanges(Summer2019StartDate));

        internal IReadOnlyList<PromotionExchange> GetSpring2019PromotionExchanges(int upperLeagueId, DateTime day) =>
            GetCompletedPromotionExchanges(GetSpring2019Exchanges(day), upperLeagueId, day);

        private void AdvanceSpring2019PromotionThrough(DateTime day) =>
            AdvanceDomesticPlayoffs(GetSpring2019Exchanges(day), day);

        internal LegacyOpeningAiMatchResult.Saved[] CaptureSpring2019Playoffs(DateTime day) =>
            CaptureDomesticPlayoffs(spring2019Exchanges, day);

        internal void RestoreSpring2019Playoffs(LegacyOpeningAiMatchResult.Saved[] saved, DateTime day) =>
            RestoreDomesticPlayoffs(GetSpring2019Exchanges(day), saved, day);

        private Dictionary<int, SeasonExchange> GetSpring2019Exchanges(DateTime day) =>
            ResolveDomesticPlayoffs(day, GetSpring2019EndDate(day), GetSpring2019Fixtures, ref spring2019Exchanges);

        private Dictionary<int, SeasonExchange> ResolveDomesticPlayoffs(DateTime day, DateTime? regularEnd,
            Func<int, DateTime, IReadOnlyList<LegacyRegularSchedule.Fixture>> getSchedule, ref Dictionary<int, SeasonExchange> exchanges)
        {
            if (regularEnd is not { } close || day.Date < close)
                return null;
            return exchanges ??= BuildDomesticPlayoffs(getSchedule, close);
        }

        private static PlayerFixture GetDomesticPlayerPlayoff(Dictionary<int, SeasonExchange> exchanges) =>
            exchanges?.Values.Select(exchange => exchange.PlayerMatch).SingleOrDefault(match => match != null);
    }
}
