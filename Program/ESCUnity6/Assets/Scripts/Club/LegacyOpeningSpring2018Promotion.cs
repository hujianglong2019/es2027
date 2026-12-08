using System;
using System.Collections.Generic;
using System.Linq;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        private Dictionary<int, SeasonExchange> spring2018Exchanges;

        public DateTime Summer2018StartDate => WinterSeasonStartDate
            .AddDays(config.SeasonStartDays.First(day => day > WinterSeasonStartDate.DayOfYear) - 1);

        internal DateTime? GetSpring2018PlayoffDate(DateTime day) =>
            GetSpring2018EndDate(day) is { } end && day.Date >= end
                ? GetSpring2018Exchanges(end)?.Values.First().Playoff.Date : null;

        internal PlayerFixture GetSpring2018Playoff() =>
            GetSpring2018EndDate(WinterSeasonStartDate) is { } close
                ? GetSpring2018Exchanges(close)?.Values.Select(exchange => exchange.PlayerMatch)
                    .SingleOrDefault(match => match != null)
                : null;

        public NextSeasonMembership? GetSummer2018Membership(DateTime day)
        {
            if (GetSpring2018EndDate(day) is not { } close || day.Date < close ||
                GetSpring2018Exchanges(close) is not { } exchanges)
                return null;
            int currentLeague = GetSpring2018ActiveFixtures(day)[0].SeasonId % 1000;
            return GetPostseasonMembership(exchanges, currentLeague, Summer2018StartDate, day);
        }

        internal IReadOnlyList<PromotionExchange> GetSpring2018PromotionExchanges(int upperLeagueId, DateTime day) =>
            GetCompletedPromotionExchanges(GetSpring2018PlayoffDate(day).HasValue ? spring2018Exchanges : null,
                upperLeagueId, day);

        private void AdvanceSpring2018PromotionThrough(DateTime day) =>
            AdvanceDomesticPlayoffs(GetSpring2018PlayoffDate(day).HasValue ? spring2018Exchanges : null, day);

        internal LegacyOpeningAiMatchResult.Saved[] CaptureSpring2018Playoffs(DateTime day) =>
            CaptureDomesticPlayoffs(spring2018Exchanges, day);

        internal void RestoreSpring2018Playoffs(LegacyOpeningAiMatchResult.Saved[] saved, DateTime day) =>
            RestoreDomesticPlayoffs(GetSpring2018PlayoffDate(day).HasValue ? spring2018Exchanges : null, saved, day);

        private Dictionary<int, SeasonExchange> GetSpring2018Exchanges(DateTime close) =>
            spring2018Exchanges ??= BuildDomesticPlayoffs(GetSpring2018Fixtures, close);
    }
}
