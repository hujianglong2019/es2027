using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Staff = ESportsClub.Club.LegacyOpeningStaff;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningStaffRecruitmentValidation
    {
        [MenuItem("Tools/ESports Club/Validate Observer Recruitment")]
        public static void Run() => LegacyOpeningRegularSeasonValidation.ValidateStaffRecruitment();
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static void ValidateStaffRecruitment()
        {
            var league = CreateLeague();
            var fixtures = league.FriendlyFixtures.Select(item => item.Date).Concat(
                league.RegularFixtures.Select(item => item.Date).Distinct().Take(1)).ToArray();
            foreach (DateTime fixture in fixtures)
                SettleStaffFixture(league, fixture);
            DateTime start = fixtures[^1].Date.AddDays(1);
            Require((int)InvokeRetirement(league, "StaffObserverCapacity", fixtures[1].Date) == 1 &&
                (int)InvokeRetirement(league, "StaffObserverCapacity", start) == 2,
                "Three completed player fixtures must unlock the second analyst slot.");
            var canvas = new GameObject("Staff Recruitment QA", typeof(Canvas), typeof(GraphicRaycaster));
            try
            {
                var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), canvas.transform, false);
                home.gameObject.SetActive(true);
                if (!Application.isPlaying)
                    InvokeRetirement(home, "Awake");
                SetStaffHome(home, league, start);
                InvokeRetirement(home, "CreateNavigation");
                InvokeRetirement(home, "OpenManagerStaff");
                SaleButton(home, "Open City Observer Recruitment").onClick.Invoke();
                SaleButton(home, "Select City Observer Recruitment").onClick.Invoke();
                SaleButton(home, "Post City Observer Recruitment").onClick.Invoke();
                long before = league.Balance;
                SaleButton(home, "Cancel Staff Recruitment Expense").onClick.Invoke();
                Require(league.Balance == before && RetireProperty(RetireProperty(league, "StaffRecruitment"), "Active") == null,
                    "Cancel must leave the unposted recruitment unchanged.");
                SaleButton(home, "Post City Observer Recruitment").onClick.Invoke();
                SaleButton(home, "Confirm Staff Recruitment Expense").onClick.Invoke();
                Require(league.Balance == before - 3000, "The true first observer campaign costs 3,000.");
                SaleButton(home, "Close Staff Center").onClick.Invoke();
                (league, _) = Reload(league, start.AddDays(1));
                var model = RetireProperty(league, "StaffRecruitment");
                Require(RetireProperty(model, "Active") != null && league.Balance == before - 3000,
                    "An in-flight campaign must survive without repeating its fee.");

                DateTime signing = start.AddDays(2);
                InvokeRetirement(model, "AdvanceThrough", signing);
                var campaign = ((IEnumerable)InvokeRetirement(model, "Visible", signing)).Cast<object>().Single();
                var pool = (int[])campaign.GetType().GetField("candidates").GetValue(campaign);
                Require(pool.Length == 2 && pool.Distinct().Count() == 2 && pool.All(id => id >= 112001 && id <= 112015),
                    "The source city recruitment draws exactly two distinct original observers.");
                Require((bool)RetireProperty(model, "HasPending") &&
                    ((string)InvokeRetirement(model, "SignBlock", campaign, pool[0], signing)).Length == 0,
                    "The completed campaign must require a reply and permit the unlocked appointment.");
                SetStaffHome(home, league, signing);
                var mailbox = TestStaffMailbox(home);
                mailbox.Show(league, signing);
                var signup = mailbox.GetComponentsInChildren<Button>().Where(button => button.name == "Open Staff Candidate Contract").ToArray();
                Require(signup.Length == 2, "The original 302 body must expose both eligible recruitment records.");
                signup[0].onClick.Invoke();
                var salary = StaffDropdown(home, "Staff Contract Salary");
                var seasons = StaffDropdown(home, "Staff Contract Duration");
                var penalty = StaffDropdown(home, "Staff Contract Penalty");
                salary.value = salary.options.Count - 1;
                seasons.value = RecruitAttitude(model, pool[0]) == 3 ? 0 : seasons.options.Count - 1;
                penalty.value = penalty.options.Count - 1;
                SaleButton(home, "Submit Staff Contract").onClick.Invoke();
                SaleButton(home, "Acknowledge Staff Signing").onClick.Invoke();
                var observers = ((IEnumerable)InvokeRetirement(league, "ObserversOn", signing)).Cast<Staff.Appointment>().ToArray();
                Require(observers.Length == 2 && observers[1].Staff.Id == pool[0] && observers[1].MonthlySalary > 0,
                    "The original accepted offer must seat that candidate under its agreed live salary.");
                SaleButton(mailbox, "Finish Staff Recruitment").onClick.Invoke();
                SaleButton(mailbox, "Confirm Finish Staff Recruitment").onClick.Invoke();
                Require(!(bool)RetireProperty(model, "HasPending"), "Finishing the original reply must release the calendar.");
                var finished = mailbox.GetComponentsInChildren<Button>()
                    .Where(button => button.name == "Open Staff Candidate Contract").ToArray();
                Require(finished.Length == 2 && finished.All(button => !button.interactable) &&
                    finished[0].GetComponentInChildren<Text>().text == "已招聘",
                    "The closed original mail must retain the hired candidate status and disable new offers.");

                var scouting = RetireProperty(league, "Scouting");
                var rival = league.Teams.First(team => team.Id != observers[0].TeamId).Members[0];
                Require((bool)InvokeRetirement(scouting, "TryAssignTo", rival.Id, signing, pool[0]),
                    "The hired analyst must accept a real assignment.");
                var prior = InvokeRetirement(scouting, "GetReport", rival.Id, signing);
                int duration = (int)RetireProperty(scouting, "Duration");
                var result = InvokeRetirement(scouting, "GetReport", rival.Id, signing.AddDays(duration));
                float expected = Math.Min(1f, (float)RecruitmentField(prior, "Current") + observers[1].Staff.Abilities[0] / 100f);
                Require(Math.Abs((float)RecruitmentField(result, "Current") - expected) < 0.00001f,
                    "The new analyst's actual ability must determine the completed report.");
                DateTime payrollDay = new(signing.Year, signing.Month, DateTime.DaysInMonth(signing.Year, signing.Month));
                var payroll = RetireProperty(league, "Payroll");
                InvokeRetirement(payroll, "ProcessDay", payrollDay);
                var statement = ((IEnumerable)InvokeRetirement(payroll, "VisibleStatements", payrollDay)).Cast<object>().Single();
                Require((long)RetireProperty(statement, "Amount") == (long)RetireProperty(league, "MonthlyPayroll"),
                    "The staff appointment and the month-end payroll must share the agreed salary.");
                var (restored, _) = Reload(league, payrollDay);
                var restoredObserver = ((IEnumerable)InvokeRetirement(restored, "ObserversOn", signing)).Cast<Staff.Appointment>().Last();
                Require(restoredObserver.Staff.Id == pool[0] && restoredObserver.MonthlySalary == observers[1].MonthlySalary &&
                    restored.Balance == before - 3000 &&
                    Math.Abs((float)RecruitmentField(InvokeRetirement(RetireProperty(restored, "Scouting"), "GetReport", rival.Id,
                        signing.AddDays(duration)), "Current") - expected) < 0.00001f,
                    "The original offer, charge and assigned analyst must recover together from v1.");

                DateTime expires = observers[1].EndDate;
                var another = league.Teams.First(team => team.Id != observers[0].TeamId).Members[1];
                var startingReport = InvokeRetirement(scouting, "GetReport", another.Id, expires.AddDays(-1));
                Require((bool)InvokeRetirement(scouting, "TryAssignTo", another.Id, expires.AddDays(-1), pool[0]),
                    "An analyst can accept an assignment while their first appointment is still active.");
                // Isolate the adjacent appointment boundary from the randomness of a new campaign.
                InvokeRetirement(model, "Sign", observers[1].Staff, expires, salary.value, seasons.value, penalty.value);
                var expiredReport = InvokeRetirement(scouting, "GetReport", another.Id, expires.AddDays(duration));
                Require((int)RecruitmentField(expiredReport, "Completed") == 0 &&
                    (float)RecruitmentField(expiredReport, "Current") == (float)RecruitmentField(startingReport, "Current"),
                    "A later appointment cannot resurrect an investigation from the expired contract.");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
            Debug.Log("Staff recruitment passed: original city panel, expense, 302, selectable offer, appointment, scouting and payroll after reload.");
        }

        private static int RecruitAttitude(object model, int id) =>
            ((Staff)InvokeRetirement(model, "Candidate", id)).ContractAttitude;

        private static object RecruitmentField(object item, string field) =>
            item.GetType().GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetValue(item);

        private static Dropdown StaffDropdown(Component parent, string name) =>
            parent.GetComponentsInChildren<Dropdown>().Single(dropdown => dropdown.name == name);

        private static void SetStaffHome(LegacyOpeningHomeView home, LegacyOpeningLeague league, DateTime day)
        {
            typeof(LegacyOpeningHomeView).GetField("league", Internal).SetValue(home, league);
            typeof(LegacyOpeningHomeView).GetField("currentDate", Internal).SetValue(home, day);
        }

        private static LegacyOpeningMailbox TestStaffMailbox(LegacyOpeningHomeView home)
        {
            var mailbox = Object.Instantiate(Resources.Load<LegacyOpeningMailbox>("UI/Club/mailbox"), home.transform, false);
            mailbox.gameObject.SetActive(true);
            if (!Application.isPlaying)
                InvokeRetirement(mailbox, "Awake");
            typeof(LegacyOpeningHomeView).GetField("mailbox", Internal).SetValue(home, mailbox);
            var created = typeof(LegacyOpeningMailbox).GetEvent("StaffCandidateRequested", Internal);
            var route = typeof(LegacyOpeningHomeView).GetMethod("OpenStaffCandidateContract", Internal);
            created.GetAddMethod(true).Invoke(mailbox, new object[] { Delegate.CreateDelegate(created.EventHandlerType, home, route) });
            return mailbox;
        }

        private static void SettleStaffFixture(LegacyOpeningLeague league, DateTime date)
        {
            var draft = league.CreateDueMobaDraft(date, _ => false);
            draft.PassRemainingTurns();
            var random = new System.Random(draft.Fixture.Team2Id);
            while (!draft.IsComplete)
                draft.AdvanceAutomatic(random);
            var clock = new LegacyMobaMatchClock(false);
            clock.BeginTick(false, true, 0, 0);
            Require(league.TryRecordMobaResult(draft.CreateMatchInput(1), clock, default, default),
                "Normal player fixtures must count toward staff eligibility.");
        }
    }
}
