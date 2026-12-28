using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        // EMCompetition.Continue flags the current contracts the morning after the playoff close.
        // Reconstruct that day from results even if season mail was disabled, expired or already claimed.
        internal DateTime? LeagueTitleDay(DateTime payrollDay)
        {
            var first = payrollDay.AddDays(1 - payrollDay.Day);
            for (var day = first; day <= payrollDay; day = day.AddDays(1))
            {
                var close = day.AddDays(-1);
                if (!IsPostseasonClose(close))
                    continue;
                var schedule = GetActiveRegularFixtures(close);
                var standings = CalculateStandings(schedule, close);
                if (standings.SettledMatches == schedule.Count && standings.Rows[0].IsPlayer)
                    return day;
            }
            return null;
        }
    }

    internal sealed class LegacyOpeningPayroll
    {
        [Serializable]
        internal struct Line
        {
            public string name;
            public long salary, seasonBonus;
            public int bonusMemberId;

            internal Line(string name, long salary, int bonusMemberId = 0, long seasonBonus = 0) =>
                (this.name, this.salary, this.bonusMemberId, this.seasonBonus) = (name, salary, bonusMemberId, seasonBonus);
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
                Amount = salaries.Sum(line => checked(line.salary + line.seasonBonus));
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

            var players = league.AllPlayerMembers.Select(member => (member, terms: league.ContractAt(member, day))).ToArray();
            var titleDay = players.Any(row => row.terms.SeasonBonus > 0) ? league.LeagueTitleDay(day) : null;
            var salaries = new List<Line>();
            foreach (var (member, terms) in players)
            {
                var name = member.Draft.PlayerIdentity.Nickname;
                long salary = day <= terms.EndDate ? terms.MonthlySalary : 0;
                // Substitutions do not change eligibility. A player signed after the flag, or a
                // successor contract taking effect before payroll, cannot inherit a title bonus.
                if (titleDay is DateTime earned && member.Contract.StartDate < earned &&
                    terms.SeasonBonus > 0 && day <= terms.EndDate)
                {
                    var original = league.ContractAt(member, earned);
                    if (original.StartDate == terms.StartDate && original.EndDate == terms.EndDate)
                    {
                        salaries.Add(new Line(name, salary, member.Id, terms.SeasonBonus));
                        continue;
                    }
                }
                salaries.Add(new Line(name, salary));
            }
            // Original monthly finance runs before the annual staff retirement check.
            salaries.AddRange(league.StaffBeforeRetirementOn(LegacyOpeningStaff.Role.Coach, day)
                .Concat(league.StaffBeforeRetirementOn(LegacyOpeningStaff.Role.Observer, day))
                .Select(staff => new Line(staff.Staff.Name, staff.MonthlySalary)));
            statements.Add(new Statement(day, salaries.ToArray()));
        }

        internal IEnumerable<Statement> VisibleStatements(DateTime now) =>
            statements.Where(statement => !statement.IsPaid || statement.Day >= now.Date.AddDays(-30))
                .OrderByDescending(statement => statement.Day);

        private const string LedgerTitle = "月末工资账单";

        internal Statement RecordedBill(LegacyOpeningFinanceLedger.Entry cash)
        {
            if (cash.kind != LegacyOpeningFinanceLedger.Kind.Payroll || cash.title != LedgerTitle)
                return null;
            // ProcessDay and Restore enforce one statement per month end. Payment posts to that date.
            return statements.FirstOrDefault(item => item.IsPaid && item.Day == cash.Day && -item.Amount == cash.amount);
        }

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
                    entry.salaries.Any(line => string.IsNullOrWhiteSpace(line.name) || line.salary < 0 ||
                        line.seasonBonus < 0 || (line.seasonBonus == 0) != (line.bonusMemberId == 0)) ||
                    (entry.paid && !entry.read))
                    throw new InvalidDataException("Invalid opening payroll journal.");

                var bonuses = entry.salaries.Where(line => line.seasonBonus > 0).ToArray();
                if (bonuses.Length != 0 && (bonuses.Length > LegacyOpeningRecruitment.RosterLimit ||
                    bonuses.Select(line => line.bonusMemberId).Distinct().Count() != bonuses.Length ||
                    league.LeagueTitleDay(day) is not DateTime earned ||
                    bonuses.Any(line => !league.ContractMarket.HasTitleBonus(line.bonusMemberId, earned, day, line.seasonBonus))))
                    throw new InvalidDataException("Invalid league title bonus in payroll journal.");
                restored.Add(new Statement(day, (Line[])entry.salaries.Clone(), entry.read, entry.paid));
            }

            foreach (var statement in restored.Where(statement => statement.IsPaid))
                PostStatement(statement);
            statements.AddRange(restored);
        }

        private void PostStatement(Statement statement) => league.PostCash(statement.Day,
            LegacyOpeningFinanceLedger.Kind.Payroll, -statement.Amount, LedgerTitle);
    }
}
