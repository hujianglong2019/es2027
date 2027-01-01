using System;
using System.Collections.Generic;
using System.IO;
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
        [Serializable]
        internal struct SavedArrivalLetter
        {
            public int memberId;
            public long dayTicks;
            public bool read;
        }

        internal sealed class ArrivalLetter
        {
            internal readonly Member Player;
            internal readonly DateTime Day;
            internal bool Read;

            internal ArrivalLetter(Member player, DateTime day, bool read = false) =>
                (Player, Day, Read) = (player, day.Date, read);
        }

        private readonly List<ArrivalLetter> arrivalLetters = new();

        // TransferToTeam sends 405 only when a new player joins our club. Journal replay
        // must not turn a suppressed letter or a signing from an older checkpoint into mail.
        internal void SendMemberJoined(Member player, DateTime day)
        {
            if (IsReplayingFinance || player.TeamId != PlayerTeam.Id ||
                !Settings.IsEmailEnabled(LegacyOpeningSettings.EmailType.PlayerEmail) ||
                arrivalLetters.Any(item => item.Player.Id == player.Id && item.Day == day.Date))
                return;
            arrivalLetters.Insert(0, new ArrivalLetter(player, day));
        }

        internal IEnumerable<ArrivalLetter> ArrivalLettersOn(DateTime day)
        {
            var first = day.Date.AddDays(-30);
            return arrivalLetters.Where(item => item.Day <= day.Date && item.Day >= first);
        }

        internal int UnreadArrivalLetters => ArrivalLettersOn(StaffDate).Count(item => !item.Read);

        internal SavedArrivalLetter[] CaptureArrivalLetters(DateTime day) => ArrivalLettersOn(day)
            .Select(item => new SavedArrivalLetter { memberId = item.Player.Id, dayTicks = item.Day.Ticks, read = item.Read }).ToArray();

        internal void RestoreArrivalLetters(SavedArrivalLetter[] saved, DateTime day)
        {
            if (saved == null || saved.Length == 0) return;
            var arrivals = CompletedArrivals().ToDictionary(item => (item.Member.Id, item.Date.Ticks));
            var restored = new List<ArrivalLetter>();
            foreach (var item in saved)
            {
                if (item.dayTicks < day.Date.AddDays(-30).Ticks || item.dayTicks > day.Date.Ticks ||
                    !arrivals.Remove((item.memberId, item.dayTicks), out var signing))
                    throw new InvalidDataException("The arrival letter does not match a unique player signing.");
                restored.Add(new ArrivalLetter(signing.Member, signing.Date, item.read));
            }
            arrivalLetters.AddRange(restored);
        }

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

        private IEnumerable<LegacyOpeningTransferHistory.Entry> CompletedArrivals()
        {
            var arrivals = Enumerable.Empty<LegacyOpeningTransferHistory.Entry>();
            if (contractMarket != null)
                arrivals = contractMarket.CompletedTransfers;
            if (recruitment != null)
                arrivals = arrivals.Concat(recruitment.CompletedSignings);
            return arrivals;
        }

        internal LegacyOpeningTransferHistory.Snapshot GetTransferHistory(LegacyOpeningTransferHistory.Season season)
        {
            var sales = outgoingSales.Where(item => item.Sold && InSeason(new DateTime(item.closedTicks))).Select(item =>
                new LegacyOpeningTransferHistory.Entry(SoldPlayerProfile(item), new DateTime(item.closedTicks),
                    GetMatchTeam(item.buyerId), item.price));
            var departures = contractDepartures.Where(item => InSeason(item.Day)).Select(item =>
                new LegacyOpeningTransferHistory.Entry(item.Member, item.Day, null, 0));

            return new LegacyOpeningTransferHistory.Snapshot(
                CompletedArrivals().Where(item => InSeason(item.Date)).OrderBy(item => item.Date).ToArray(),
                sales.Concat(departures).OrderBy(item => item.Date).ToArray());

            bool InSeason(DateTime date) => date >= season.From && date <= season.Through;
        }
    }
}
