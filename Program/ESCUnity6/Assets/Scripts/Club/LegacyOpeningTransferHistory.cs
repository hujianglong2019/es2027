using System;
using System.Collections.Generic;
using System.Linq;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Team = ESportsClub.Club.LegacyOpeningLeague.LeagueTeam;

namespace ESportsClub.Club
{
    internal static class LegacyOpeningTransferHistory
    {
        internal readonly struct Entry
        {
            internal string Player => Member.Draft.PlayerIdentity.Nickname;
            internal readonly Member Member;
            internal readonly DateTime Date;
            internal readonly Team OtherClub;
            internal readonly long Cash;

            internal Entry(Member member, DateTime date, Team otherClub, long cash) =>
                (Member, Date, OtherClub, Cash) = (member, date, otherClub, cash);
        }

        internal readonly struct Season
        {
            internal readonly int Id;
            internal readonly DateTime From, Through, FirstRound, FinalRound;

            internal Season(int id, DateTime from, DateTime through, DateTime firstRound, DateTime finalRound) =>
                (Id, From, Through, FirstRound, FinalRound) = (id, from, through, firstRound, finalRound);
        }

        internal sealed class Snapshot
        {
            internal readonly IReadOnlyList<Entry> Incoming, Outgoing;

            internal Snapshot(IReadOnlyList<Entry> incoming, IReadOnlyList<Entry> outgoing) =>
                (Incoming, Outgoing) = (incoming, outgoing);

            internal long Expense => Incoming.Sum(item => item.Cash);
            internal long Income => Outgoing.Sum(item => item.Cash);
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        internal IReadOnlyList<LegacyOpeningTransferHistory.Season> GetTransferHistorySeasons(DateTime day)
        {
            var periods = FinanceLedger.SeasonStarts(day.Date);
            var seasons = new List<LegacyOpeningTransferHistory.Season>(3);
            for (int index = Math.Max(0, periods.Length - 3); index < periods.Length; index++)
            {
                DateTime start = periods[index];
                int leagueId = GetEnrolledLeagueId(start);
                var schedule = GetDomesticFixturesOn(leagueId, start);
                if (schedule.Count == 0)
                    continue;

                DateTime through = index + 1 < periods.Length ? periods[index + 1].AddDays(-1) : day.Date;
                var middle = GetMiddleRoster().Config;
                var top = GetTopRoster().Config;
                var division = leagueId == config.LeagueId ? config : leagueId == middle.LeagueId ? middle : top;
                DateTime final = schedule[^1].Date.Date.AddDays(Math.Max(1, division.RelegationRoundGaps.Sum()));
                if (division.HigherLeagueId != 0)
                {
                    var upper = division.HigherLeagueId == middle.LeagueId ? middle : top;
                    var upperSchedule = GetDomesticFixturesOn(upper.LeagueId, start);
                    if (upperSchedule.Count > 0)
                    {
                        var promotion = upperSchedule[^1].Date.Date.AddDays(Math.Max(1, upper.RelegationRoundGaps.Sum()));
                        if (promotion > final)
                            final = promotion;
                    }
                }

                seasons.Add(new LegacyOpeningTransferHistory.Season(schedule[0].SeasonId, start, through, schedule[0].Date.Date, final));
            }
            return seasons;
        }

        internal LegacyOpeningTransferHistory.Snapshot GetTransferHistory(LegacyOpeningTransferHistory.Season season)
        {
            var arrivals = Enumerable.Empty<LegacyOpeningTransferHistory.Entry>();
            if (contractMarket != null)
                arrivals = contractMarket.CompletedTransfers;
            if (recruitment != null)
                arrivals = arrivals.Concat(recruitment.CompletedSignings);

            var sales = outgoingSales.Where(item => item.Sold && InSeason(new DateTime(item.closedTicks))).Select(item =>
                new LegacyOpeningTransferHistory.Entry(SoldPlayerProfile(item), new DateTime(item.closedTicks),
                    GetMatchTeam(item.buyerId), item.price));
            var departures = contractDepartures.Where(item => InSeason(item.Day)).Select(item =>
                new LegacyOpeningTransferHistory.Entry(item.Member, item.Day, null, 0));

            return new LegacyOpeningTransferHistory.Snapshot(
                arrivals.Where(item => InSeason(item.Date)).OrderBy(item => item.Date).ToArray(),
                sales.Concat(departures).OrderBy(item => item.Date).ToArray());

            bool InSeason(DateTime date) => date >= season.From && date <= season.Through;
        }
    }
}
