using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningFacilityMaintenance
    {
        internal const string Subject = "每月设施维护费";
        internal const string LedgerTitle = "每月维护费";
        private const int BillingDay = 15;

        [Serializable]
        internal struct Entry
        {
            public long dateTicks, paidTicks;
            public bool read;
        }

        internal sealed class Statement
        {
            internal DateTime Day { get; }
            internal IReadOnlyList<(string RoomId, long Cost)> Lines { get; }
            internal long Amount { get; }
            internal DateTime? PaidOn { get; set; }
            internal bool IsPaid => PaidOn.HasValue;
            internal bool IsRead { get; set; }

            internal Statement(DateTime day, (string RoomId, long Cost)[] lines)
            {
                Day = day;
                Lines = Array.AsReadOnly(lines);
                Amount = lines.Sum(line => line.Cost);
            }
        }

        private readonly LegacyOpeningLeague league;
        private readonly SortedDictionary<DateTime, Statement> statements = new();

        internal LegacyOpeningFacilityMaintenance(LegacyOpeningLeague league) => this.league = league;

        internal bool HasPending => statements.Values.Any(statement => !statement.IsPaid);
        internal int UnreadCount => statements.Values.Count(statement => !statement.IsRead);

        internal IEnumerable<Statement> Visible(DateTime day) => statements.Values.Reverse().Where(statement =>
            statement.Day <= day.Date && (!statement.IsPaid || statement.Day >= day.Date.AddDays(-30)));

        internal Statement LatestBill(DateTime day)
        {
            var visible = Visible(day);
            return visible.FirstOrDefault(statement => !statement.IsPaid) ?? visible.FirstOrDefault();
        }

        internal static bool IsBillableRoom(string id) => id != LegacyOpeningFacilityCatalog.Home;

        internal static long RoomFee(string id, long configured) => IsBillableRoom(id) ? configured : 0;

        // A view of today's completed rooms, independent of the monthly invoice and its paid state.
        internal Statement EstimateOn(DateTime day) => BuildStatement(day.Date);

        internal Statement RecordedBill(LegacyOpeningFinanceLedger.Entry cash)
        {
            if (cash.kind != LegacyOpeningFinanceLedger.Kind.Construction || cash.title != LedgerTitle)
                return null;
            // Old ledgers have no invoice ID. Don't guess if multiple bills match.
            var matches = statements.Values.Where(bill => bill.PaidOn == cash.Day && -bill.Amount == cash.amount)
                .Take(2).ToArray();
            return matches.Length == 1 ? matches[0] : null;
        }

        // Today's invoice is already fixed. Preview the next billing day without issuing mail.
        internal (DateTime Day, long Amount)? Forecast(DateTime today, LegacyOpeningConstruction.Quote? proposed)
        {
            if (!league.Settings.IsEmailEnabled(Email.FinanceMaintenanceFee))
                return null;
            var due = new DateTime(today.Year, today.Month, BillingDay);
            if (today.Date >= due)
                due = due.AddMonths(1);
            var active = league.Construction.Active;
            var quote = active?.Quote ?? proposed;
            var completion = active?.CompletionDay ?? today.Date.AddDays(quote?.Terms.Days ?? 0);
            return (due, BuildStatement(due, completion <= due ? quote : null).Amount);
        }

        internal void ProcessDay(DateTime date)
        {
            DateTime day = date.Date;
            if (day.Day != BillingDay || day < league.OpeningDate || statements.ContainsKey(day) ||
                !league.Settings.IsEmailEnabled(Email.FinanceMaintenanceFee))
                return;

            var statement = BuildStatement(day);
            if (statement.Lines.Count > 0)
                statements.Add(day, statement);
        }

        private Statement BuildStatement(DateTime day, LegacyOpeningConstruction.Quote? preview = null)
        {
            var construction = league.Construction;
            var lines = new List<(string, long)>();
            foreach (var (id, _) in LegacyOpeningFacilityCatalog.Rooms)
            {
                if (!IsBillableRoom(id))
                    continue;
                int level = preview is { } project && project.RoomId == id
                    ? project.Level : construction.LevelOn(id, day);
                if (level > 0)
                    lines.Add((id, construction.MonthlyFee(id, level)));
            }
            return new Statement(day, lines.ToArray());
        }

        internal bool TryPay(Statement statement, DateTime date)
        {
            DateTime day = date.Date;
            if (statement == null || statement.IsPaid || day < statement.Day ||
                !statements.TryGetValue(statement.Day, out var known) || statement != known)
                return false;
            league.PostCash(day, LegacyOpeningFinanceLedger.Kind.Construction, -statement.Amount, LedgerTitle);
            statement.PaidOn = day;
            statement.IsRead = true;
            return true;
        }

        internal Entry[] Capture() => statements.Values.Select(statement => new Entry
        {
            dateTicks = statement.Day.Ticks,
            paidTicks = statement.PaidOn?.Ticks ?? 0,
            read = statement.IsRead
        }).ToArray();

        internal void Restore(Entry[] saved, DateTime through)
        {
            if (saved == null)
                return;
            foreach (var entry in saved)
            {
                if (entry.dateTicks < league.OpeningDate.Ticks || entry.dateTicks > through.Date.Ticks ||
                    entry.dateTicks % TimeSpan.TicksPerDay != 0 ||
                    entry.paidTicks != 0 && (!entry.read || entry.paidTicks < entry.dateTicks ||
                        entry.paidTicks > through.Date.Ticks || entry.paidTicks % TimeSpan.TicksPerDay != 0))
                    throw new InvalidDataException("The saved facility maintenance date is invalid.");
                DateTime day = new(entry.dateTicks);
                if (day.Day != BillingDay || statements.ContainsKey(day))
                    throw new InvalidDataException("The saved facility maintenance schedule is invalid.");
                var statement = BuildStatement(day);
                if (statement.Lines.Count == 0)
                    throw new InvalidDataException("The saved facility maintenance statement requires a completed room.");
                statements.Add(day, statement);
                statement.IsRead = entry.read;
                if (entry.paidTicks != 0)
                    TryPay(statement, new DateTime(entry.paidTicks));
            }
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        private LegacyOpeningFacilityMaintenance facilityMaintenance;
        internal LegacyOpeningFacilityMaintenance FacilityMaintenance => facilityMaintenance ??= new LegacyOpeningFacilityMaintenance(this);
    }
}
