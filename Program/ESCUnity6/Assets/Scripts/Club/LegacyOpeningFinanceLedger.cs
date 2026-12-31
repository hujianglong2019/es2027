using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kind = ESportsClub.Club.LegacyOpeningFinanceLedger.Kind;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningFinanceLedger
    {
        internal enum Kind
        {
            Sponsorship, TournamentPrize, DiplomacyIncome,
            Payroll, Construction, Transfer, DiplomacyExpense,
            MediaExpense, ProductRevenue, TransferIncome, Treatment, MatchRevenue,
            ContractPenalty, OtherIncome, OtherExpense
        }

        // TransactionItem indexes these two lists separately. Keep both stable for imports and the report.
        internal static IReadOnlyList<Kind> OriginalIncome { get; } = Array.AsReadOnly(new[]
        {
            Kind.Sponsorship, Kind.ProductRevenue, Kind.TransferIncome, Kind.MatchRevenue,
            Kind.TournamentPrize, Kind.DiplomacyIncome, Kind.OtherIncome
        });

        internal static IReadOnlyList<Kind> OriginalExpense { get; } = Array.AsReadOnly(new[]
        {
            Kind.Payroll, Kind.Construction, Kind.Transfer, Kind.MediaExpense,
            Kind.DiplomacyExpense, Kind.ContractPenalty, Kind.OtherExpense
        });

        [Serializable]
        internal struct Entry
        {
            public long dateTicks;
            public Kind kind;
            public long amount;
            public string title;
            public long endorsementTicks;
            [NonSerialized] internal bool Imported;

            internal DateTime Day => new(dateTicks);

            internal Entry(DateTime day, Kind kind, long amount, string title) =>
                (dateTicks, this.kind, this.amount, this.title, endorsementTicks, Imported) =
                    (day.Date.Ticks, kind, amount, title, 0, false);
        }

        [Serializable]
        internal sealed class Saved
        {
            public Entry[] entries;
            public long legacyBalance, legacyDayTicks;
            public RiskNotice[] riskNotices;
            public LegacyOpeningFacilityMaintenance.Entry[] maintenance;
            public LegacyOpeningPublicity.Entry[] publicity;
            public LegacyOpeningEndorsements.Saved endorsements;
        }

        internal sealed class SeasonReport
        {
            internal DateTime Start { get; }
            internal DateTime Through { get; }
            internal long Opening { get; }
            internal long Income { get; }
            internal long Expense { get; }
            internal long Net => checked(Income - Expense);
            internal long LegacyAdjustment { get; }
            internal long Closing => checked(Opening + Net + LegacyAdjustment);
            internal IReadOnlyList<Entry> Entries { get; }

            internal SeasonReport(DateTime start, DateTime through, long opening, long adjustment, Entry[] entries)
            {
                (Start, Through, Opening, LegacyAdjustment) = (start, through, opening, adjustment);
                Income = entries.Where(entry => entry.amount > 0).Sum(entry => entry.amount);
                Expense = -entries.Where(entry => entry.amount < 0).Sum(entry => entry.amount);
                Entries = Array.AsReadOnly(entries);
            }
        }

        private readonly LegacyOpeningLeague league;
        private readonly List<Entry> entries = new();
        private long legacyBalance;
        private DateTime legacyDay;

        internal LegacyOpeningFinanceLedger(LegacyOpeningLeague league) => this.league = league;

        internal static bool IncomeKind(Kind kind) =>
            kind is Kind.Sponsorship or Kind.TournamentPrize or Kind.DiplomacyIncome or Kind.ProductRevenue or Kind.TransferIncome or Kind.OtherIncome;

        internal static string Category(Kind kind) => kind switch
        {
            Kind.Sponsorship => "赞助收入",
            Kind.TournamentPrize => "赛事奖金",
            Kind.DiplomacyIncome => "外交收入",
            Kind.Payroll => "选手与职员工资",
            Kind.Construction => "设施建设与维护",
            Kind.Transfer => "转会与签约",
            Kind.DiplomacyExpense => "外交支出",
            Kind.MediaExpense => "媒体宣传",
            Kind.ProductRevenue => "投资与代言",
            Kind.TransferIncome => "转会收入",
            Kind.Treatment => "选手治疗",
            Kind.MatchRevenue => "比赛收入",
            Kind.ContractPenalty => "合同与解约",
            Kind.OtherIncome => "其他收入",
            Kind.OtherExpense => "其他支出",
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };

        internal void Record(DateTime day, Kind kind, long amount, string title) =>
            RecordEntry(new Entry(day, kind, amount, title));

        internal void RecordEntry(Entry entry)
        {
            if (entry.amount == 0)
                return;
            if (!Valid(entry, entry.Day))
                throw new ArgumentException("Invalid cash movement.");
            entries.Add(entry);
        }

        internal DateTime[] SeasonStarts(DateTime through)
        {
            var starts = new List<DateTime> { league.OpeningDate.Date };
            for (int year = league.OpeningDate.Year; year <= through.Year; year++)
            {
                var january = new DateTime(year, 1, 1);
                // The original domestic competition calendar starts its summer split on ordinal day 182.
                var summer = january.AddDays(181);
                if (january > league.OpeningDate.Date && january <= through.Date)
                    starts.Add(january);
                if (summer <= through.Date)
                    starts.Add(summer);
            }
            return starts.ToArray();
        }

        private Entry[] originalEntries;

        // EMFinance stores net match proceeds, including losses, in its income bucket.
        // Keep its category and sign. Deduct the recorded net once when reconstructing
        // the opening balance, since InitialFunds is the wallet at conversion.
        internal void BindHistory(LegacyOriginalManager source)
        {
            if (source.transactions == null)
                return;
            if (source.transactions.Length > 65536)
                throw new InvalidDataException("Invalid original journal length.");
            originalEntries = source.transactions.Select(row =>
            {
                if (row == null || row.category is < 0 or > 6 || row.date < source.start ||
                    row.date > source.day || row.date % TimeSpan.TicksPerDay != 0 || row.amount == long.MinValue ||
                    row.title == null || row.title.Length > 256 || row.title.Any(char.IsControl) ||
                    (row.income ? row.category != 3 && row.amount < 0 : row.amount > 0))
                    throw new InvalidDataException("Invalid original journal entry.");
                var kind = (row.income ? OriginalIncome : OriginalExpense)[row.category];
                return new Entry(new DateTime(row.date), kind, row.amount, row.title) { Imported = true };
            }).ToArray();
            _ = checked(source.funds - originalEntries.Sum(row => row.amount));
        }

        internal SeasonReport Report(DateTime start, DateTime day)
        {
            var periods = SeasonStarts(day);
            int index = Array.IndexOf(periods, start.Date);
            if (index < 0)
                throw new ArgumentOutOfRangeException(nameof(start));
            var end = index + 1 < periods.Length ? periods[index + 1].AddDays(-1) : day.Date;
            var historical = originalEntries ?? Array.Empty<Entry>();
            long opening = checked(league.InitialFunds - historical.Where(entry => entry.dateTicks >= start.Date.Ticks)
                .Sum(entry => entry.amount) + entries.Where(entry => entry.dateTicks < start.Date.Ticks)
                .Sum(entry => entry.amount) + (legacyDay != default && legacyDay < start.Date ? legacyBalance : 0));
            long adjustment = legacyDay >= start.Date && legacyDay <= end ? legacyBalance : 0;
            var periodEntries = historical.Concat(entries)
                .Where(entry => entry.dateTicks >= start.Date.Ticks && entry.dateTicks <= end.Ticks)
                .Reverse().OrderByDescending(entry => entry.dateTicks).ToArray();
            return new SeasonReport(start.Date, end, opening, adjustment, periodEntries);
        }

        internal Saved Capture() => new()
        {
            entries = entries.ToArray(), legacyBalance = legacyBalance, legacyDayTicks = legacyDay.Ticks,
            riskNotices = riskNotices.ToArray(), maintenance = league.FacilityMaintenance.Capture(),
            publicity = league.Publicity.Capture(), endorsements = league.Endorsements.Capture()
        };

        internal void Restore(Saved saved, DateTime day, long recoveredLegacyBalance)
        {
            bool fromOldCheckpoint = saved == null ||
                ((saved.entries?.Length ?? 0) == 0 && saved.legacyDayTicks == 0 && saved.legacyBalance == 0);
            if (fromOldCheckpoint)
            {
                legacyBalance = recoveredLegacyBalance;
                legacyDay = recoveredLegacyBalance == 0 ? default : day.Date;
            }
            else
            {
                var archived = saved.entries ?? Array.Empty<Entry>();
                if (archived.Any(entry => !Valid(entry, day)) || saved.legacyBalance != recoveredLegacyBalance ||
                    (saved.legacyBalance == 0 ? saved.legacyDayTicks != 0 :
                        saved.legacyDayTicks < league.OpeningDate.Ticks || saved.legacyDayTicks > day.Date.Ticks ||
                        saved.legacyDayTicks % TimeSpan.TicksPerDay != 0) ||
                    !Comparable(archived).SequenceEqual(Comparable(entries)))
                {
#if UNITY_EDITOR
                    var expected = Comparable(archived).ToArray();
                    var actual = Comparable(entries).ToArray();
                    int i = 0;
                    while (i < expected.Length && i < actual.Length && expected[i] == actual[i])
                        ++i;
                    string Detail((long Ticks, Kind Type, long Value, string Caption)[] rows) => i >= rows.Length
                        ? "end" : $"{rows[i].Ticks / TimeSpan.TicksPerDay} {rows[i].Type} {rows[i].Value}";
                    throw new InvalidDataException($"The finance journal differs at entry {i}. " +
                        $"Saved {expected.Length} entries ({Detail(expected)}), replayed {actual.Length} ({Detail(actual)}).");
#else
                    throw new InvalidDataException("The finance journal does not match settled club operations.");
#endif
                }
                // A 204 report is unique per due date. Old journals lack this link and retain their original order.
                var reports = entries.Where(entry => entry.endorsementTicks != 0).ToDictionary(entry => entry.endorsementTicks);
                foreach (var entry in archived)
                    if (entry.endorsementTicks != 0 && (!reports.Remove(entry.endorsementTicks, out var posted) ||
                        posted.dateTicks != entry.dateTicks || posted.kind != entry.kind ||
                        posted.amount != entry.amount || posted.title != entry.title))
                        throw new InvalidDataException("Invalid endorsement report in the finance journal.");
                entries.Clear();
                entries.AddRange(archived);
                legacyBalance = saved.legacyBalance;
                legacyDay = new DateTime(saved.legacyDayTicks);
            }
            if (checked(league.InitialFunds + entries.Sum(entry => entry.amount) + legacyBalance) != league.Balance)
                throw new InvalidDataException("The finance journal does not match the saved club balance.");
            RestoreRiskNotices(saved?.riskNotices, day);
        }

        private bool Valid(Entry entry, DateTime day) =>
            entry.dateTicks >= league.OpeningDate.Ticks && entry.dateTicks <= day.Date.Ticks &&
            entry.dateTicks % TimeSpan.TicksPerDay == 0 && !string.IsNullOrWhiteSpace(entry.title) &&
            Enum.IsDefined(typeof(Kind), entry.kind) &&
            (entry.kind == Kind.MatchRevenue ? entry.amount != 0 : IncomeKind(entry.kind) ? entry.amount > 0 : entry.amount < 0);

        private static IEnumerable<(long, Kind, long, string)> Comparable(IEnumerable<Entry> source) =>
            source.OrderBy(entry => entry.dateTicks).ThenBy(entry => entry.kind).ThenBy(entry => entry.amount)
                .ThenBy(entry => entry.title, StringComparer.Ordinal)
                .Select(entry => (entry.dateTicks, entry.kind, entry.amount, entry.title));
    }

    public sealed partial class LegacyOpeningLeague
    {
        private LegacyOpeningFinanceLedger financeLedger;
        internal bool IsReplayingFinance { get; private set; }
        internal event Action<long> CashPosted;
        internal LegacyOpeningFinanceLedger FinanceLedger => financeLedger ??= new LegacyOpeningFinanceLedger(this);

        internal bool CanAffordCash(long cost) => cost >= 0 && (cost == 0 || IsReplayingFinance || Balance >= cost);

        internal bool TrySpend(long cost, DateTime day, Kind kind, string title)
        {
            if (!CanAffordCash(cost))
                return false;
            PostCash(day, kind, -cost, title);
            return true;
        }

        internal void PostCash(DateTime day, Kind kind, long amount, string title) =>
            PostCashEntry(new LegacyOpeningFinanceLedger.Entry(day, kind, amount, title));

        internal void PostCashEntry(LegacyOpeningFinanceLedger.Entry entry)
        {
            long total = checked(Balance + entry.amount);
            FinanceLedger.RecordEntry(entry);
            Balance = total;
            if (entry.amount != 0 && !IsReplayingFinance && Stage == OpeningStage.Confirmed)
            {
                FinanceLedger.CheckForFinanceWarning(entry.Day);
                CashPosted?.Invoke(entry.amount);
            }
        }

        internal bool TryPostDiplomacyCash(DateTime day, string title, long debit, long credit)
        {
            if ((debit > 0 && Balance < debit) || Balance > long.MaxValue - credit)
                return false;
            PostCash(day, Kind.DiplomacyExpense, -debit, title);
            PostCash(day, Kind.DiplomacyIncome, credit, title);
            return true;
        }

        // The checkpoint replays one business type at a time, so a later-replayed income may have funded a purchase.
        internal void BeginFinanceReplay() => IsReplayingFinance = true;

        internal void RestoreFinanceLedger(LegacyOpeningFinanceLedger.Saved saved, DateTime day)
        {
            if (saved?.maintenance is { Length: > 0 } maintenance)
                FacilityMaintenance.Restore(maintenance, day);
            publicity?.CheckFacilityHistory();
            endorsements?.CheckRestoredState();
            if (Communication.AvailableCredit < 0)
                throw new InvalidDataException("Saved club operations spent more credit than was earned.");
            long adjustment = Communication.RestoreTradeCash();
            Balance = checked(Balance + adjustment);
            FinanceLedger.Restore(saved, day, adjustment);
            IsReplayingFinance = false;
        }
    }
}
