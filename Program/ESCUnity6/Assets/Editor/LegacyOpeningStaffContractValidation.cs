using System;
using System.Collections;
using System.Linq;
using ESportsClub.Club;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Staff = ESportsClub.Club.LegacyOpeningStaff;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningStaffContractValidation
    {
        [MenuItem("Tools/ESports Club/Validate Staff Contract Lifecycle")]
        public static void Run() => LegacyOpeningRegularSeasonValidation.ValidateStaffContracts(verifyUi: false);

        [MenuItem("Tools/ESports Club/Validate Staff Contract Interface")]
        public static void RunUi() => LegacyOpeningRegularSeasonValidation.ValidateStaffContracts(verifyUi: true);

        [MenuItem("Tools/ESports Club/Validate Staff Contract Mail")]
        public static void RunMail() => LegacyOpeningRegularSeasonValidation.ValidateStaffContractMail();
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static void ValidateStaffContractMail()
        {
            var league = CreateLeague();
            var coach = league.Coach.Value;
            DateTime day = coach.EndDate.AddDays(-90);
            InvokeRetirement(RetireProperty(league, "StaffRecruitment"), "AdvanceThrough", day);
            var canvas = new GameObject("Staff 400 Mail QA", typeof(Canvas), typeof(GraphicRaycaster));
            try
            {
                var prefab = Resources.Load<GameObject>("UI/Club/game_main");
                var home = Object.Instantiate(prefab, canvas.transform, false).GetComponent<LegacyOpeningHomeView>();
                Require(home != null, "The manager Home prefab must load its original controller.");
                home.gameObject.SetActive(true);
                if (!Application.isPlaying)
                    InvokeRetirement(home, "Awake");
                SetStaffHome(home, league, day);
                InvokeRetirement(home, "CreateNavigation");
                var mail = TestStaffMailbox(home);
                var profileRequested = typeof(LegacyOpeningMailbox).GetEvent("StaffContractProfileRequested", Internal);
                var profileRoute = typeof(LegacyOpeningHomeView).GetMethod("OpenStaffContractProfile", Internal);
                profileRequested.GetAddMethod(true).Invoke(mail,
                    new object[] { Delegate.CreateDelegate(profileRequested.EventHandlerType, home, profileRoute) });
                InvokeRetirement(home, "OpenEmail");
                var model = RetireProperty(league, "StaffRecruitment");
                var coachNotice = StaffNotices(model, day).Single(notice => (int)RecruitmentField(notice, "staffId") == coach.Staff.Id);
                var groups = (IDictionary)mail.GetType().GetField("staffContractGroups", Internal).GetValue(mail);
                InvokeRetirement(groups[coachNotice], "Open");
                var description = mail.GetComponentsInChildren<Text>().Single(label =>
                    label.text.Contains(coach.Staff.Name + (PlayerPrefs.GetInt("ESC2027.Language") == 1
                        ? "'s Contract is about to end." : "合同即将到期")));
                Require(description.gameObject.activeInHierarchy && (bool)RecruitmentField(coachNotice, "read"),
                    "Original type 400 must show the correct staff sender and mark the selected reminder as read.");
                SaleButton(home, "Open Staff Contract Mail Profile").onClick.Invoke();
                Require(SaleButton(home, "Open Staff Renewal Offer").gameObject.activeInHierarchy,
                    "The original staff mailbox must open the correct live contract profile through Home.");
                SaleButton(home, "Close Staff Contract Profile").onClick.Invoke();
                Require(description.gameObject.activeInHierarchy, "Closing the staff profile must return to the same mail.");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
            Debug.Log("Staff 400 mail and the linked Home contract UI passed.");
        }

        internal static void ValidateStaffContracts(bool verifyUi)
        {
            var league = Enumerable.Range(17729, 20).Select(seed => CreateLeague(seed)).First(candidate =>
                (int)RetireProperty(RetireProperty(candidate, "Recruitment"), "PlayerImpression") >= -5);
            SettleControlledSeason(league, league.RegularFixtures, 1);
            var (promoted, july) = Reload(league, league.NextSeasonStartDate);
            league = promoted;
            var coach = league.Coach.Value;
            var analyst = league.Observer.Value;
            DateTime expiry = coach.EndDate.Date;
            DateTime warning = expiry.AddDays(-90);
            SettleStaffRegularDays(league, july, july, warning);
            var model = RetireProperty(league, "StaffRecruitment");
            InvokeRetirement(model, "AdvanceThrough", warning.AddDays(-1));
            Require(!StaffNotices(model, warning.AddDays(-1)).Any() &&
                (string)InvokeRetirement(model, "RenewalBlock", coach.Staff.Id, warning.AddDays(-1)) != "",
                "The original renewal window and email must not open a day early.");
            InvokeRetirement(model, "AdvanceThrough", warning);
            var notices = StaffNotices(model, warning);
            Require(notices.Length == 2 && notices.All(notice => RecruitmentField(notice, "kind").ToString() == "Expiring") &&
                (string)InvokeRetirement(model, "RenewalBlock", coach.Staff.Id, warning) == "",
                "Both original StaffEmail 400 warnings must appear exactly 90 days before their contracts end.");
            Require((bool)InvokeRetirement(model, "ReadContractNotice", notices[0]) &&
                !(bool)InvokeRetirement(model, "ReadContractNotice", notices[0]),
                "Read state must be idempotent.");
            var (departureBranch, _) = Reload(league, warning);
            Require(StaffNotices(RetireProperty(departureBranch, "StaffRecruitment"), warning)
                    .Count(notice => (bool)RecruitmentField(notice, "read")) == 1,
                "Only the read notice should remain read after reload.");

            var choice = StaffRenewalChoice(model, coach.Staff);
            if (verifyUi)
                VerifyStaffContractInterface(league, warning, coach, analyst, choice);
            else
                Require((bool)InvokeRetirement(model, "TryRenew", coach.Staff.Id, choice.Salary, choice.Seasons, choice.Penalty, warning),
                    "A satisfactory renewal offer must succeed.");
            long afterRenewal = league.Balance;
            var pending = (Staff.Appointment)InvokeRetirement(model, "PendingTerms", coach.Staff.Id, warning);
            Require(pending.StartDate > warning && pending.EndDate > expiry &&
                (string)InvokeRetirement(model, "RenewalBlock", coach.Staff.Id, warning) != "" &&
                ((Staff.Appointment)InvokeRetirement(model, "TermsFor", coach.Staff.Id, warning)).MonthlySalary == coach.MonthlySalary,
                "The original renewal must queue future terms and retain the current wage.");
            Require(StaffNotices(model, warning).Any(notice => RecruitmentField(notice, "kind").ToString() == "Renewed"),
                "An accepted renewal must deliver the original staff receipt.");
            (league, _) = Reload(league, warning);
            model = RetireProperty(league, "StaffRecruitment");
            Require(league.Balance == afterRenewal &&
                ((Staff.Appointment)InvokeRetirement(model, "PendingTerms", coach.Staff.Id, warning)).EndDate == pending.EndDate,
                "Renewal and its signed terms must restore with no signing fee.");

            SettleStaffRegularDays(league, july, warning.AddDays(1), expiry);
            InvokeRetirement(model, "AdvanceThrough", expiry.AddDays(1));
            var nextCoach = (Staff.Appointment)InvokeRetirement(model, "TermsFor", coach.Staff.Id, expiry.AddDays(1));
            Require(nextCoach.EndDate == pending.EndDate && nextCoach.MonthlySalary == pending.MonthlySalary,
                "The signed term must take over as soon as the previous one no longer governs pay.");
            Require(InvokeRetirement(model, "TermsFor", analyst.Staff.Id, expiry) == null &&
                StaffNotices(model, expiry.AddDays(1)).Any(notice =>
                    (int)RecruitmentField(notice, "staffId") == analyst.Staff.Id && RecruitmentField(notice, "kind").ToString() == "Left") &&
                !StaffNotices(model, expiry.AddDays(1)).Any(notice =>
                    (int)RecruitmentField(notice, "staffId") == coach.Staff.Id && RecruitmentField(notice, "kind").ToString() == "Left"),
                "Only the unsigned analyst should leave and receive an expiry notice.");
            var payroll = RetireProperty(league, "Payroll");
            DateTime monthEnd = new(expiry.Year, expiry.Month, DateTime.DaysInMonth(expiry.Year, expiry.Month));
            InvokeRetirement(payroll, "ProcessDay", monthEnd);
            var statement = ((IEnumerable)InvokeRetirement(payroll, "VisibleStatements", monthEnd)).Cast<object>().Single();
            var salaries = ((IEnumerable)RetireProperty(statement, "Salaries")).Cast<object>().ToArray();
            Require(salaries.Any(line => (string)RecruitmentField(line, "name") == coach.Staff.Name &&
                (long)RecruitmentField(line, "salary") == nextCoach.MonthlySalary) &&
                !salaries.Any(line => (string)RecruitmentField(line, "name") == analyst.Staff.Name),
                "Month-end payroll must use renewed salary and omit the departed analyst.");

            var (legacyBranch, _) = Reload(departureBranch, warning);
            VerifyCoachDismissal(departureBranch, warning, coach);
            VerifyDismissal(departureBranch, warning, analyst);
            SettleStaffRegularDays(legacyBranch, july, warning.AddDays(1), expiry);
            var dormant = RetireProperty(legacyBranch, "StaffRecruitment");
            InvokeRetirement(dormant, "AdvanceThrough", expiry.AddDays(1));
            var checkpoint = InvokeRetirement(legacyBranch, "CaptureCheckpoint", expiry.AddDays(1));
            checkpoint.GetType().GetField("staffRecruitment").SetValue(checkpoint, null);
            var decoded = JsonUtility.FromJson(JsonUtility.ToJson(checkpoint), checkpoint.GetType());
            var (oldClub, _) = ((LegacyOpeningLeague, DateTime))InvokeRetirement(decoded, "Restore");
            var oldModel = RetireProperty(oldClub, "StaffRecruitment");
            Require(InvokeRetirement(oldModel, "TermsFor", coach.Staff.Id, expiry.AddDays(1)) != null,
                "Old saves must preserve the former perpetual staff through their existing checkpoint.");
            InvokeRetirement(oldModel, "AdvanceThrough", expiry.AddDays(2));
            Require(InvokeRetirement(oldModel, "TermsFor", coach.Staff.Id, expiry.AddDays(2)) == null,
                "The compatibility cutoff may not create an indefinite extension in a legacy club.");
            Debug.Log(verifyUi ? "Original Staff contract UI and lifecycle passed." : "Staff contract lifecycle and old v1 cutover passed.");
        }

        private static void VerifyDismissal(LegacyOpeningLeague league, DateTime day, Staff.Appointment analyst)
        {
            var model = RetireProperty(league, "StaffRecruitment");
            var scouting = RetireProperty(league, "Scouting");
            int rival = league.Teams.First(team => team.Id != analyst.TeamId).Members[0].Id;
            Require((bool)InvokeRetirement(scouting, "TryAssign", rival, day),
                "The current analyst must be able to accept an actual investigation.");
            long balance = league.Balance;
            Require((bool)InvokeRetirement(model, "TryDismiss", analyst.Staff.Id, day) &&
                !(bool)InvokeRetirement(model, "TryDismiss", analyst.Staff.Id, day) &&
                league.Balance == balance - analyst.Penalty &&
                (int)RecruitmentField(InvokeRetirement(scouting, "GetReport", rival, day), "Remaining") == 0,
                "Dismissal must charge the contract fee once and cancel the unfinished investigation.");
            var (restored, _) = Reload(league, day);
            var state = RetireProperty(restored, "StaffRecruitment");
            Require(restored.Balance == league.Balance && InvokeRetirement(state, "TermsFor", analyst.Staff.Id, day) == null &&
                (bool)InvokeRetirement(state, "RecentlyDeparted", analyst.Staff.Id, day.AddDays(29)) &&
                !(bool)InvokeRetirement(state, "RecentlyDeparted", analyst.Staff.Id, day.AddDays(30)),
                "The dismissal, cash and original thirty-day refusal must survive reload.");
        }

        private static void VerifyCoachDismissal(LegacyOpeningLeague league, DateTime day, Staff.Appointment coach)
        {
            var training = RetireProperty(league, "Training");
            var plans = ((IEnumerable)InvokeRetirement(training, "PlansOn", day)).Cast<object>().ToArray();
            var members = league.Teams.Single(team => team.Id == coach.TeamId).Members;
            var course = (from member in members
                from plan in plans
                let id = (int)RecruitmentField(plan, "Id")
                where (string)InvokeRetirement(training, "StartBlockWithCoach", member.Id, id, coach.Staff.Id, day) == ""
                select (MemberId: member.Id, PlanId: id)).First();
            Require((bool)InvokeRetirement(training, "TryStartWithCoach", course.MemberId, course.PlanId, coach.Staff.Id, day),
                "The outgoing coach must have an actual ongoing course.");
            var model = RetireProperty(league, "StaffRecruitment");
            Require((bool)InvokeRetirement(model, "TryDismiss", coach.Staff.Id, day) &&
                (int)RetireProperty(InvokeRetirement(training, "GetActive", course.MemberId), "CoachId") == 0,
                "A dismissed coach must stop guiding immediately while the player's course continues.");
            var (restored, _) = Reload(league, day);
            Require((int)RetireProperty(InvokeRetirement(RetireProperty(restored, "Training"), "GetActive", course.MemberId), "CoachId") == 0,
                "An ongoing course with its coach dismissed the same day must restore as independent training.");
        }

        private static void SettleStaffRegularDays(LegacyOpeningLeague league, DateTime summer, DateTime begin, DateTime end)
        {
            league.AdvanceAiMatchesThrough(end);
            foreach (var day in league.GetNextSeasonFixtures(summer).Select(item => item.Date.Date).Distinct()
                .Where(day => day >= begin.Date && day <= end.Date))
                SettleStaffFixture(league, day);
        }

        private static object[] StaffNotices(object model, DateTime day) =>
            ((IEnumerable)InvokeRetirement(model, "ContractNotices", day)).Cast<object>().ToArray();

        private static (int Salary, int Seasons, int Penalty) StaffRenewalChoice(object model, Staff staff)
        {
            int Count(int clause) => ((float[])InvokeRetirement(model, "Options", clause)).Length;
            return (from salary in Enumerable.Range(0, Count(0)).Reverse()
                from seasons in Enumerable.Range(0, Count(1))
                from penalty in Enumerable.Range(0, Count(2)).Reverse()
                where (bool)InvokeRetirement(model, "Accepts", staff, salary, seasons, penalty)
                select (salary, seasons, penalty)).First();
        }

        private static void VerifyStaffContractInterface(LegacyOpeningLeague league, DateTime day,
            Staff.Appointment coach, Staff.Appointment analyst, (int Salary, int Seasons, int Penalty) choice)
        {
            var canvas = new GameObject("Staff Contracts QA", typeof(Canvas), typeof(GraphicRaycaster));
            try
            {
                var type = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningStaffCenterView");
                var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                var center = Activator.CreateInstance(type, Internal, null,
                    new object[] { canvas.transform, font, (Action)(() => { }), (Action)(() => { }) }, null);
                InvokeRetirement(center, "OpenProfile", league, day, analyst.Staff.Id, false, null);
                var scouting = canvas.GetComponentInChildren<LegacyOpeningObserverArea>();
                Require(scouting != null && scouting.GetComponentsInChildren<LegacyOpeningObserverAreaRow>().Length ==
                    analyst.Staff.ScoutingAreas.Count && scouting.GetComponentInParent<ScrollRect>().content.Find("area") == scouting.transform &&
                    scouting.GetComponentInParent<ScrollRect>().content.Find("Original Staff Contract Summary").gameObject.activeInHierarchy,
                    "An analyst must show all assigned scouting leagues in the contract panel.");
                SaleButton(canvas.transform, "Open Staff Dismissal Expense").onClick.Invoke();
                long before = league.Balance;
                SaleButton(canvas.transform, "Cancel Staff Dismissal").onClick.Invoke();
                Require(league.Balance == before && InvokeRetirement(RetireProperty(league, "StaffRecruitment"),
                    "TermsFor", analyst.Staff.Id, day) != null, "Canceling the original expense dialog must retain staff and funds.");
                InvokeRetirement(center, "OpenProfile", league, day, coach.Staff.Id, false, null);
                Require(!scouting.gameObject.activeInHierarchy, "A coach must not inherit the analyst's scouting section.");
                SaleButton(canvas.transform, "Open Staff Renewal Offer").onClick.Invoke();
                StaffDropdown(canvas.transform, "Staff Contract Salary").value = choice.Salary;
                StaffDropdown(canvas.transform, "Staff Contract Duration").value = choice.Seasons;
                StaffDropdown(canvas.transform, "Staff Contract Penalty").value = choice.Penalty;
                SaleButton(canvas.transform, "Submit Staff Contract").onClick.Invoke();
                SaleButton(canvas.transform, "Acknowledge Staff Signing").onClick.Invoke();
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }
    }
}
