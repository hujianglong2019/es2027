using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Date = System.DateTime;
using Role = ESportsClub.Club.LegacyOpeningStaff.Role;
using Staff = ESportsClub.Club.LegacyOpeningStaff;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningStaffRecruitment
    {
        private const int RetirementAge = 75;
        private const int ReturnedAge = 25;
        private const int RetirementDays = 60;
        private const int RetirementOrdinal = 365;
        private Date retirementCutover;

        private Date RetirementStart => retirementCutover == default ? league.OpeningDate : retirementCutover;

        private IEnumerable<(Date Retires, Date Returns)> RetirementCycles(int id, Date day)
        {
            Date birth = config.Staff.RecruitBirthDate(id);
            int year = Math.Max(birth.Year + RetirementAge, RetirementStart.Year);
            while (year <= day.Year)
            {
                var retires = new Date(year, 1, 1).AddDays(RetirementOrdinal - 1);
                if (retires < RetirementStart)
                {
                    year++;
                    continue;
                }
                if (retires > day)
                    yield break;
                Date returns = retires.AddDays(RetirementDays);
                yield return (retires, returns);
                year = returns.Year + RetirementAge - ReturnedAge;
            }
        }

        internal bool IsRetired(int id, Date day) =>
            RetirementCycles(id, day.Date).Any(period => day.Date < period.Returns);

        private bool RetiredWhenDrawing(int id, Date day) =>
            RetirementCycles(id, day.Date).Any(period => period.Retires < day.Date && day.Date <= period.Returns);

        internal bool RetiresOn(int id, Date day) =>
            RetirementCycles(id, day.Date).Any(period => period.Retires == day.Date);

        internal Date BirthDateOn(Staff person, Date day)
        {
            Date birth = person.BirthDate;
            var lastReturn = RetirementCycles(person.Id, day.Date).Where(period => period.Returns <= day.Date)
                .Select(period => period.Returns).LastOrDefault();
            return lastReturn == default ? birth : birth.AddYears(lastReturn.Year - ReturnedAge - birth.Year);
        }

        private Date? RetirementEnding(Staff.Appointment tenure, Date day, bool beforeRetirement) =>
            RetirementCycles(tenure.Staff.Id, day.Date).Where(period => period.Retires >= tenure.StartDate.Date &&
                (!beforeRetirement || period.Retires < day.Date)).Select(period => (Date?)period.Retires).FirstOrDefault();

        private Date CooldownEnd(int id, Date departure, Date day)
        {
            Date end = departure.AddDays(DepartureCooldown);
            if (RetirementCycles(id, day.Date).Any(period => period.Retires >= departure && period.Retires < end))
                end = end.AddDays(RetirementDays);
            return end;
        }

        private void RestoreRetirementCutover(long ticks, Date day)
        {
            // Older checkpoints did not process this annual rule. Their recorded employment remains authoritative.
            retirementCutover = ticks == 0 ? day.Date.AddDays(1) : new Date(ticks);
            if (retirementCutover < league.OpeningDate || retirementCutover > day.Date.AddDays(1) ||
                retirementCutover != retirementCutover.Date)
                throw new InvalidDataException("Invalid saved staff retirement calendar.");
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        internal IEnumerable<Staff.Appointment> StaffBeforeRetirementOn(Role role, Date day) =>
            StaffRecruitment.AppointmentsOn(role, day, beforeRetirement: true);
    }
}
