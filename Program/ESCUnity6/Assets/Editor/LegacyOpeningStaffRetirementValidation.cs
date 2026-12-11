using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEditor;
using UnityEngine;
using Staff = ESportsClub.Club.LegacyOpeningStaff;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningStaffRetirementValidation
    {
        [MenuItem("Tools/ESports Club/Validate Staff Retirement")]
        public static void Run() => LegacyOpeningRegularSeasonValidation.ValidateStaffRetirement();
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static void ValidateStaffRetirement()
        {
            var (league, model) = StaffRetirementClub();
            var city = RetireProperty(model, "City");
            var original = ((int[])RecruitmentField(city, "Pool")).Select(id => StaffCandidate(model, id))
                .First(staff => staff.BirthDate.Year == 1975 && staff.Id != league.Observer.Value.Staff.Id);
            DateTime retirement = new(2050, 12, 31);
            DateTime returned = retirement.AddDays(60);
            DateTime hired = RetirementCampaignDate(model, city, original.Id, retirement.AddDays(-45), retirement.AddDays(-15));
            var firstReport = StartRetirementCampaign(model, city, hired);
            var choice = StaffRenewalChoice(model, original);
            Require((bool)InvokeRetirement(model, "TryOffer", firstReport, original.Id, choice.Salary, choice.Seasons, choice.Penalty, hired) &&
                (bool)InvokeRetirement(model, "Finish", firstReport), "The released city candidate must sign normally before retirement.");
            var signed = (Staff.Appointment)InvokeRetirement(model, "TermsFor", original.Id, hired);
            Require(signed.EndDate > retirement, "The forced retirement must occur while an original contract is still active.");
            Debug.Log("Staff retirement scenario: original analyst signed before the annual check.");

            var scouting = RetireProperty(league, "Scouting");
            int[] rivals = league.Teams.First(team => team.Id != signed.TeamId).Members.Take(2).Select(member => member.Id).ToArray();
            int duration = (int)RetireProperty(scouting, "Duration");
            Require((bool)InvokeRetirement(scouting, "TryAssignTo", rivals[0], retirement.AddDays(-duration), original.Id) &&
                (bool)InvokeRetirement(scouting, "TryAssignTo", rivals[1], retirement.AddDays(-1), original.Id),
                "The analyst must have existing investigations on both sides of the retirement deadline.");
            long balance = league.Balance;
            InvokeRetirement(model, "AdvanceThrough", retirement.AddDays(-1));
            Require(InvokeRetirement(model, "TermsFor", original.Id, retirement.AddDays(-1)) != null &&
                !(bool)InvokeRetirement(model, "IsRetired", original.Id, retirement.AddDays(-1)),
                "The 75-year check must take place on ordinal day 365.");
            InvokeRetirement(model, "AdvanceThrough", retirement);
            Require((bool)InvokeRetirement(model, "IsRetired", original.Id, retirement) &&
                InvokeRetirement(model, "TermsFor", original.Id, retirement) == null &&
                league.Balance == balance &&
                !StaffNotices(model, retirement).Any(notice => (DateTime)RetireProperty(notice, "Day") == retirement),
                "The original retirement silently vacates the seat without a contract penalty.");
            var payroll = RetireProperty(league, "Payroll");
            InvokeRetirement(payroll, "ProcessDay", retirement);
            var payrollLine = ((IEnumerable)InvokeRetirement(payroll, "VisibleStatements", retirement)).Cast<object>().Single();
            Require(((IEnumerable)RetireProperty(payrollLine, "Salaries")).Cast<object>().Any(line =>
                    (string)RecruitmentField(line, "name") == original.Name && (long)RecruitmentField(line, "salary") == signed.MonthlySalary),
                "The final month-end finance run must still include the analyst who retires later that day.");
            Require((int)RecruitmentField(InvokeRetirement(scouting, "GetReport", rivals[0], retirement), "Completed") == 1 &&
                (int)RecruitmentField(InvokeRetirement(scouting, "GetReport", rivals[1], retirement), "Remaining") == 0,
                "A report completed before the retirement check survives, but an unfinished task is dropped.");

            DateTime saved = retirement.AddDays(28);
            InvokeRetirement(model, "AdvanceThrough", saved);
            Debug.Log("Staff retirement scenario: month-end wages and the morning investigation recorded.");
            var old = RestoreStaffRetirementSections(league, saved, oldFormat: true);
            Require(!(bool)InvokeRetirement(old.Model, "IsRetired", original.Id, saved) &&
                InvokeRetirement(old.Model, "TermsFor", original.Id, saved) != null,
                "A v1 archive from before the retirement feature must keep its valid recorded employment.");
            (league, model) = RestoreStaffRetirementSections(league, saved, oldFormat: false);
            Require((bool)InvokeRetirement(model, "IsRetired", original.Id, saved) &&
                InvokeRetirement(model, "TermsFor", original.Id, saved) == null && league.Balance == balance,
                "The v1 staff, scouting and salary replay must retain a retirement without charging again.");
            var checkpointScouting = RetireProperty(league, "Scouting");
            Require((int)RecruitmentField(InvokeRetirement(checkpointScouting, "GetReport", rivals[0], saved), "Completed") == 1,
                "The completed investigation must remain available after retirement and reload.");

            Require((bool)InvokeRetirement(model, "RetiredWhenDrawing", original.Id, returned) &&
                !(bool)InvokeRetirement(model, "RetiredWhenDrawing", original.Id, returned.AddDays(1)) &&
                (DateTime)InvokeRetirement(model, "BirthDateOn", original, returned.AddDays(-1)) == original.BirthDate,
                "On day 60 the search resolves before retirement processing returns the staff member.");
            var birth = (DateTime)InvokeRetirement(model, "BirthDateOn", original, returned);
            Require(birth.Year == returned.Year - 25 && birth.Month == original.BirthDate.Month && birth.Day == original.BirthDate.Day,
                "Return must change only the original staff member's birth year.");

            DateTime newHiringWindow = RetirementCampaignDate(model, city, original.Id, returned.AddDays(1), retirement.AddDays(89));
            var report = StartRetirementCampaign(model, city, newHiringWindow);
            Require((string)InvokeRetirement(model, "SignBlock", report, original.Id, retirement.AddDays(89)) != "" &&
                (string)InvokeRetirement(model, "SignBlock", report, original.Id, retirement.AddDays(90)) == "",
                "The original dismissal cooldown resumes after the 60 days away, so an earlier hire must be rejected.");
            var same = StaffCandidate(model, original.Id);
            Require(same.Name == original.Name && same.Portrait == original.Portrait &&
                same.Abilities.SequenceEqual(original.Abilities) && same.Functions.SequenceEqual(original.Functions) &&
                (bool)InvokeRetirement(model, "TryOffer", report, original.Id, choice.Salary, choice.Seasons, choice.Penalty,
                    retirement.AddDays(90)),
                "The returning candidate must be re-hireable under the same identity, source data and role.");
            (league, model) = RestoreStaffRetirementSections(league, retirement.AddDays(90), oldFormat: false);
            Require(InvokeRetirement(model, "TermsFor", original.Id, retirement.AddDays(90)) is Staff.Appointment active &&
                active.Staff.Id == original.Id &&
                (int)RecruitmentField(InvokeRetirement(RetireProperty(league, "Scouting"), "GetReport", rivals[1],
                    retirement.AddDays(90)), "Completed") == 0,
                "A new appointment with the same ID must not resurrect the old assignment.");

            var leap = StaffCandidate(model, 112006);
            DateTime leapRetirement = new DateTime(leap.BirthDate.Year + 75, 1, 1).AddDays(364);
            Require(DateTime.IsLeapYear(leapRetirement.Year) && leapRetirement.Day == 30 &&
                (bool)InvokeRetirement(model, "IsRetired", leap.Id, leapRetirement),
                "Ordinal 365 in a leap year must retire staff on December 30.");
            Debug.Log("Staff retirement passed: shipped identity, exact date, wage ordering, scouting, 60-day return, renewal cooldown and v1.");
        }

        private static (LegacyOpeningLeague Club, object Model) StaffRetirementClub()
        {
            var league = CreateLeague();
            foreach (var fixture in league.FriendlyFixtures)
                SettleStaffFixture(league, fixture.Date);
            SettleStaffFixture(league, league.RegularFixtures[0].Date);
            for (var year = new DateTime(2024, 1, 1); year.Year <= 2051; year = year.AddYears(1))
            {
                RetainStaffTestDivision(league, year);
                RetainStaffTestDivision(league, year.AddDays(181));
            }
            return (league, RetireProperty(league, "StaffRecruitment"));
        }

        private static void RetainStaffTestDivision(LegacyOpeningLeague league, DateTime day)
        {
            // Use the opening club's real division in the distant Staff fixture without simulating 33 years of matches.
            // This supplies league eligibility only. No result or published fixture is used for the retirement calculation.
            var leagueType = typeof(LegacyOpeningLeague);
            var seasonType = leagueType.GetNestedType("CareerSeason", BindingFlags.NonPublic);
            DateTime start = league.GetCareerSeasonStart(day);
            var membership = Activator.CreateInstance(typeof(LegacyOpeningLeague.NextSeasonMembership), Internal, null,
                new object[] { league.SupportedLeagueId, 0, start }, null);
            var fixtures = new Dictionary<int, IReadOnlyList<LegacyRegularSchedule.Fixture>>
                { [league.SupportedLeagueId] = league.RegularFixtures };
            var season = Activator.CreateInstance(seasonType, Internal, null, new object[]
            {
                start, league.GetCareerSeasonStart(start.AddMonths(7)), membership, fixtures,
                new Dictionary<DateTime, LegacyOpeningLeague.PlayerFixture>()
            }, null);
            ((IDictionary)leagueType.GetField("careerSeasons", Internal).GetValue(league)).Add(start, season);
        }

        private static Staff StaffCandidate(object model, int id) => (Staff)InvokeRetirement(model, "Candidate", id);

        private static DateTime RetirementCampaignDate(object model, object method, int staffId, DateTime start, DateTime end)
        {
            int days = (int)RecruitmentField(method, "Days");
            int methodId = (int)RecruitmentField(method, "Id");
            var campaignType = model.GetType().GetNestedType("Campaign", BindingFlags.NonPublic);
            var campaign = Activator.CreateInstance(campaignType, true);
            campaignType.GetField("methodId").SetValue(campaign, methodId);
            for (var day = start; day <= end; day = day.AddDays(1))
            {
                campaignType.GetField("started").SetValue(campaign, day.AddDays(-days).Ticks);
                if (((int[])InvokeRetirement(model, "DrawCandidates", campaign)).Contains(staffId))
                    return day;
            }
            throw new InvalidOperationException("The fixed city campaign should contain this original staff member in the tested interval.");
        }

        private static object StartRetirementCampaign(object model, object method, DateTime delivery)
        {
            DateTime posted = delivery.AddDays(-(int)RecruitmentField(method, "Days"));
            Require((bool)InvokeRetirement(model, "TryStartMethod", method, posted), "The original city campaign must post successfully.");
            InvokeRetirement(model, "AdvanceThrough", delivery);
            return ((IEnumerable)InvokeRetirement(model, "Visible", delivery)).Cast<object>()
                .Single(item => (long)RecruitmentField(item, "started") == posted.Ticks);
        }

        private static (LegacyOpeningLeague Club, object Model) RestoreStaffRetirementSections(LegacyOpeningLeague league,
            DateTime day, bool oldFormat)
        {
            // The 75-year rule first occurs in 2050. Exercise the real v1 section readers without simulating 33 years of fixtures.
            var type = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningSave+Checkpoint");
            var checkpoint = Activator.CreateInstance(type, true);
            type.GetField("days").SetValue(checkpoint, (day.Date - league.OpeningDate).Days);
            type.GetField("staffRecruitment").SetValue(checkpoint, InvokeRetirement(league, "CaptureStaffRecruitment"));
            type.GetField("scouting").SetValue(checkpoint, InvokeRetirement(RetireProperty(league, "Scouting"), "Capture"));
            type.GetField("payroll").SetValue(checkpoint, InvokeRetirement(RetireProperty(league, "Payroll"), "Capture"));
            type.GetField("financeLedger").SetValue(checkpoint, InvokeRetirement(RetireProperty(league, "FinanceLedger"), "Capture"));
            string json = JsonUtility.ToJson(checkpoint);
            if (oldFormat)
                json = System.Text.RegularExpressions.Regex.Replace(json, "\"retirementFromTicks\":[0-9]+,", "");
            var saved = JsonUtility.FromJson(json, type);
            Debug.Log("Staff retirement scenario: v1 JSON decoded (old format " + oldFormat + ").");
            var (reopened, state) = StaffRetirementClub();
            Debug.Log("Staff retirement scenario: replay club ready.");
            InvokeRetirement(reopened, "BeginFinanceReplay");
            InvokeRetirement(state, "Restore", type.GetField("staffRecruitment").GetValue(saved), day);
            Debug.Log("Staff retirement scenario: staff journal replayed.");
            InvokeRetirement(RetireProperty(reopened, "Scouting"), "Restore", type.GetField("scouting").GetValue(saved), day);
            Debug.Log("Staff retirement scenario: scouting journal replayed.");
            InvokeRetirement(RetireProperty(reopened, "Payroll"), "Restore", type.GetField("payroll").GetValue(saved), day);
            Debug.Log("Staff retirement scenario: payroll journal replayed.");
            InvokeRetirement(reopened, "RestoreFinanceLedger", type.GetField("financeLedger").GetValue(saved), day);
            return (reopened, state);
        }
    }
}
