using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningPayroll
    {
        [Serializable]
        internal struct Line
        {
            public string name;
            public long salary;

            internal Line(string name, long salary) => (this.name, this.salary) = (name, salary);
        }

        [Serializable]
        internal struct Entry
        {
            public long dueTicks;
            public Line[] salaries;
            public bool read, paid;
        }

        internal sealed class Statement
        {
            internal DateTime Day { get; }
            internal IReadOnlyList<Line> Salaries { get; }
            internal long Amount { get; }
            internal bool IsRead { get; set; }
            internal bool IsPaid { get; set; }

            internal Statement(DateTime day, Line[] salaries, bool isRead = false, bool isPaid = false)
            {
                Day = day;
                Salaries = Array.AsReadOnly(salaries);
                Amount = salaries.Sum(line => line.salary);
                IsRead = isRead;
                IsPaid = isPaid;
            }

            internal Entry Capture() => new()
            {
                dueTicks = Day.Ticks,
                salaries = Salaries.ToArray(),
                read = IsRead,
                paid = IsPaid
            };
        }

        private readonly LegacyOpeningLeague league;
        private readonly List<Statement> statements = new();

        internal bool HasPending => statements.Any(statement => !statement.IsPaid);
        internal int UnreadCount => statements.Count(statement => !statement.IsRead);

        internal LegacyOpeningPayroll(LegacyOpeningLeague league) => this.league = league;

        // EMFinance.Continue creates a report on the last calendar day.
        internal void ProcessDay(DateTime date)
        {
            var day = date.Date;
            if (day < league.OpeningDate || day.Day != DateTime.DaysInMonth(day.Year, day.Month) ||
                !league.Settings.IsEmailEnabled(Email.FinanceMonthReport) ||
                statements.Any(statement => statement.Day == day))
                return;

            var salaries = league.AllPlayerMembers.Select(member =>
                new Line(member.Draft.PlayerIdentity.Nickname, league.SalaryOn(member, day))).ToList();
            // Original monthly finance runs before the annual staff retirement check.
            salaries.AddRange(league.StaffBeforeRetirementOn(LegacyOpeningStaff.Role.Coach, day)
                .Concat(league.StaffBeforeRetirementOn(LegacyOpeningStaff.Role.Observer, day))
                .Select(staff => new Line(staff.Staff.Name, staff.MonthlySalary)));
            statements.Add(new Statement(day, salaries.ToArray()));
        }

        internal IEnumerable<Statement> VisibleStatements(DateTime now) =>
            statements.Where(statement => !statement.IsPaid || statement.Day >= now.Date.AddDays(-30))
                .OrderByDescending(statement => statement.Day);

        internal bool TryPay(Statement statement)
        {
            if (statement == null || statement.IsPaid || !statements.Contains(statement))
                return false;
            PostStatement(statement);
            statement.IsRead = statement.IsPaid = true;
            return true;
        }

        internal Entry[] Capture() => statements.Select(statement => statement.Capture()).ToArray();

        internal void Restore(Entry[] entries, DateTime checkpointDay)
        {
            if (entries == null || entries.Length == 0)
                return;
            if (statements.Count != 0)
                throw new InvalidOperationException("Restore payroll only into a fresh opening club.");

            var restored = new List<Statement>();
            var days = new HashSet<DateTime>();
            foreach (var entry in entries)
            {
                var day = new DateTime(entry.dueTicks);
                if (day != day.Date || day < league.OpeningDate || day > checkpointDay.Date ||
                    day.Day != DateTime.DaysInMonth(day.Year, day.Month) || !days.Add(day) ||
                    entry.salaries == null || entry.salaries.Length < 2 ||
                    entry.salaries.Length > LegacyOpeningRecruitment.RosterLimit +
                        league.StaffCapacity(LegacyOpeningStaff.Role.Coach, day) + league.StaffObserverCapacity(day) ||
                    entry.salaries.Any(line => string.IsNullOrWhiteSpace(line.name) || line.salary < 0) ||
                    (entry.paid && !entry.read))
                    throw new InvalidDataException("Invalid opening payroll journal.");

                restored.Add(new Statement(day, (Line[])entry.salaries.Clone(), entry.read, entry.paid));
            }

            foreach (var statement in restored.Where(statement => statement.IsPaid))
                PostStatement(statement);
            statements.AddRange(restored);
        }

        private void PostStatement(Statement statement) => league.PostCash(statement.Day,
            LegacyOpeningFinanceLedger.Kind.Payroll, -statement.Amount, "月末工资账单");
    }
}
