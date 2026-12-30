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

        [MenuItem("Tools/ESports Club/Validate Coach and Recruitment Tiers")]
        public static void RunCoach() => LegacyOpeningRegularSeasonValidation.ValidateCoachRecruitment();

        [MenuItem("Tools/ESports Club/Validate Staff Unlock Mail")]
        public static void RunUnlocks() => LegacyOpeningRegularSeasonValidation.ValidateStaffUnlockMail();

        [MenuItem("Tools/ESports Club/Validate Higher Staff Recruitment Tiers")]
        public static void RunOptions() => LegacyOpeningRegularSeasonValidation.ValidateStaffRecruitmentTiers();
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        private static void ValidateStaffMailLanguage()
        {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
            var copy = typeof(LegacyOpeningMailbox).GetMethod("StaffContractCopy", flags);
            var kinds = copy.GetParameters()[1].ParameterType;
            var subject = typeof(LegacyOpeningMailbox).GetProperty("StaffRecruitmentSubject", flags);
            const string key = "ESC2027.Language";
            bool existed = PlayerPrefs.HasKey(key);
            int previous = PlayerPrefs.GetInt(key);
            try
            {
                foreach (int language in new[] { 0, 1, 0 })
                {
                    PlayerPrefs.SetInt(key, language);
                    bool english = language == 1;
                    Require((string)subject.GetValue(null) == (english ? "Staff Recruit Result" : "职员招聘结果"),
                        "Recruitment mail must follow the current language.");
                    foreach (var role in new[] { Staff.Role.Coach, Staff.Role.Observer })
                    foreach (var entry in new[] { ("Expiring", "合同即将到期", " Contract About to End"),
                        ("Left", "离职", " Left"), ("Renewed", "已续约", " Contract Renewed") })
                    {
                        string title = role == Staff.Role.Coach ? (english ? "Coach" : "教练") : (english ? "Analyst" : "分析师");
                        var message = ((string Subject, string Body))copy.Invoke(null,
                            new object[] { role, Enum.Parse(kinds, entry.Item1), "Test 42" });
                        Require(message.Subject == title + (english ? entry.Item3 : entry.Item2) &&
                            message.Body.Contains(title + (english ? " " : "") + "Test 42"),
                            "All staff contract states must retain the role, name and event in either language.");
                    }
                }
            }
            finally
            {
                if (existed) PlayerPrefs.SetInt(key, previous);
                else PlayerPrefs.DeleteKey(key);
            }
        }

        internal static void ValidateStaffUnlockMail()
        {
            ValidateStaffMailLanguage();
            var league = CreateLeague();
            var model = RetireProperty(league, "StaffRecruitment");
            var dates = league.RegularFixtures.Select(fixture => fixture.Date.Date).Distinct().ToArray();
            var type = LegacyOpeningSettings.EmailType.StaffPositionUnlock;
            league.Settings.SetEmailAutoConfirmed(type, false);

            object[] Notices(DateTime date) => RegionalCupItems(InvokeRetirement(model, "VisibleUnlocks", date));
            void Advance(DateTime date)
            {
                InvokeRetirement(model, "AdvanceThrough", date);
                InvokeRetirement(model, "AdvanceStaffUnlocks", date);
            }

            foreach (DateTime date in dates.Take(2))
            {
                league.AdvanceAiMatchesThrough(date);
                SettleStaffFixture(league, date);
                Advance(date);
                Require(Notices(date).Length == 0, "Fewer than three matches must not unlock the second observer slot.");
            }
            DateTime third = dates[2];
            league.AdvanceAiMatchesThrough(third);
            Advance(third);
            SettleStaffFixture(league, third);
            DateTime delivered = third.AddDays(1);
            Advance(delivered);
            Advance(delivered);
            Require(Notices(delivered).Length == 1 &&
                ((int[])RecruitmentField(Notices(delivered).Single(), "slots")).SequenceEqual(new[] { 1 }) &&
                (bool)RetireProperty(model, "HasPending"), "The next day must announce the second observer slot once.");

            (league, _) = Reload(league, delivered);
            model = RetireProperty(league, "StaffRecruitment");
            var pending = Notices(delivered).Single();
            void CheckLanguage(object[] items)
            {
                const string key = "ESC2027.Language";
                int previousLanguage = PlayerPrefs.GetInt(key);
                bool hadLanguage = PlayerPrefs.HasKey(key);
                string Subject(object notice) => (string)RetireProperty(notice, "Subject");
                string Body(object notice) => (string)InvokeRetirement(model, "UnlockBody", notice);
                var before = items.Select(notice => (bool)RetireProperty(notice, "Pending")).ToArray();
                try
                {
                    PlayerPrefs.SetInt(key, 0);
                    var originals = items.Select(notice => (Subject(notice), Body(notice))).ToArray();
                    Require(items.All(notice => Subject(notice).EndsWith("解锁") && Body(notice).Length > 0),
                        "Slot and method unlocks must retain their Chinese subjects.");
                    PlayerPrefs.SetInt(key, 1);
                    foreach (object item in items)
                    {
                        bool coach = (Staff.Role)RecruitmentField(item, "role") == Staff.Role.Coach;
                        bool slot = (int)RecruitmentField(item, "methodId") == 0;
                        Require(Subject(item) == (coach ? "Coach" : "Analyst") +
                            (slot ? " slot unlocked" : " recruitment method unlocked") &&
                            (slot ? ((int[])RecruitmentField(item, "slots")).All(index => Body(item).Contains((index + 1).ToString()))
                                : Body(item).Contains(coach ? "coaches" : "analysts")),
                            "English recruitment notices must preserve role, method and one-based seat numbers.");
                    }
                    PlayerPrefs.SetInt(key, 0);
                    Require(items.Select(notice => (Subject(notice), Body(notice))).SequenceEqual(originals) &&
                        items.Select(notice => (bool)RetireProperty(notice, "Pending")).SequenceEqual(before),
                        "Reading translated subjects must not confirm the notices.");
                }
                finally
                {
                    if (hadLanguage) PlayerPrefs.SetInt(key, previousLanguage);
                    else PlayerPrefs.DeleteKey(key);
                }
            }
            CheckLanguage(new[] { pending });
            Require((bool)InvokeRetirement(pending, "Confirm") && !(bool)InvokeRetirement(pending, "Confirm"),
                "The restored unlock must accept one response.");

            for (int i = 3; i < 5; i++)
            {
                league.AdvanceAiMatchesThrough(dates[i]);
                SettleStaffFixture(league, dates[i]);
                Advance(dates[i]);
            }
            Require(Notices(dates[4]).Length == 2 && (bool)RetireProperty(model, "HasPending"),
                "The fifth win must announce the third observer slot.");

            for (int i = 5; i < dates.Length; i++)
            {
                league.AdvanceAiMatchesThrough(dates[i]);
                SettleStaffFixture(league, dates[i]);
            }
            DateTime next = league.NextSeasonStartDate;
            InvokeRetirement(league, "AdvancePromotionThrough", next);
            Advance(next);
            var promotion = Notices(next).Where(notice => (DateTime)RetireProperty(notice, "Day") == next).ToArray();
            CheckLanguage(promotion);
            Require(promotion.Length == 3 && promotion.Count(notice => (int)RecruitmentField(notice, "methodId") != 0) == 2,
                "Promotion must announce the regional methods for both roles and the fourth observer slot.");
            (league, _) = Reload(league, next);
            model = RetireProperty(league, "StaffRecruitment");
            Advance(next);
            Require(Notices(next).Count(notice => (DateTime)RetireProperty(notice, "Day") == next) == 3 &&
                Notices(next).Count(notice => (bool)InvokeRetirement(notice, "Confirm")) == 4 &&
                !(bool)RetireProperty(model, "HasPending"),
                "Reload and repeated processing must preserve the three promotion notices and one unconfirmed earlier slot.");
            Debug.Log("Staff unlock mail validated: three matches, five wins, promotion slot and methods, single response and reload.");
        }

        internal static void ValidateStaffRecruitmentTiers()
        {
            var league = CreateLeague();
            league = ValidateStaffTier(league, league.OpeningDate, 2);
            SettleControlledSeason(league, league.RegularFixtures, 1);
            var (promoted, july) = Reload(league, league.NextSeasonStartDate);
            promoted = ValidateStaffTier(promoted, july, 3);
            SettleControlledSeason(promoted, promoted.GetNextSeasonFixtures(july), 1);
            var (superLeague, january) = Reload(promoted, promoted.WinterSeasonStartDate);
            ValidateStaffTier(superLeague, january, 4);

            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("Recruiting Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var fps = new LegacyOpeningLeague(config, identity, gameSeed: 1729, unitySeed: 1729);
            fps.SelectLeague(config.LeagueId);
            fps.ConfirmTeam();
            fps = ValidateStaffTier(fps, fps.OpeningDate, 2);
            var summer = fps.NextSeasonStartDate;
            DateTime winter = new(2018, 1, 1);
            for (DateTime day = fps.OpeningDate; day <= winter; day = day.AddDays(1))
            {
                fps.AdvanceAiMatchesThrough(day);
                InvokeRetirement(fps, "AdvancePromotionThrough", day);
                var next = fps.GetDuePlayerFixture(day, _ => false);
                if (next != null)
                    Require(fps.TryRecordFpsMatch(next, 443, 16, 9), "The official FPS fixture must accept the controlled win.");
                if (day == summer)
                    fps = ValidateStaffTier(fps, day, 3);
            }
            ValidateStaffTier(fps, winter, 4);
            Debug.Log("Staff tiers passed: original promotions in both games, rank gates, cash, duration, candidate pools and v1.");
        }

        private static LegacyOpeningLeague ValidateStaffTier(LegacyOpeningLeague league, DateTime posted, int level)
        {
            var model = RetireProperty(league, "StaffRecruitment");
            var options = ((IEnumerable)RetireProperty(model, "Methods")).Cast<object>().ToArray();
            Require(options.Length == 6, "Both jobs must report the original three recruitment tiers.");
            foreach (var option in options)
            {
                int cost = (int)RecruitmentField(option, "Cost");
                int tier = cost == 3000 ? 2 : cost == 8000 ? 3 : cost == 15000 ? 4 : 0;
                Require(tier != 0 && (int)RecruitmentField(option, "Days") == (tier - 1) * 2 &&
                    (bool)InvokeRetirement(model, "IsAvailable", option, posted) == (level >= tier),
                    "The campaign rules, charges and actual league gates must agree for each game.");
            }
            var selected = options.Where(option => (int)RecruitmentField(option, "Cost") ==
                (level == 2 ? 3000 : level == 3 ? 8000 : 15000)).ToArray();
            long funds = league.Balance;
            foreach (var option in selected)
                Require((bool)InvokeRetirement(model, "TryStartMethod", option, posted),
                    "An eligible league must be able to post both campaigns.");
            int charge = selected.Sum(option => (int)RecruitmentField(option, "Cost"));
            var due = posted.AddDays((level - 1) * 2);
            InvokeRetirement(model, "AdvanceThrough", due.AddDays(-1));
            Require(!(bool)RetireProperty(model, "HasPending"), "No new campaign should deliver before the configured duration.");
            InvokeRetirement(model, "AdvanceThrough", due);
            var (restored, _) = Reload(league, due);
            var recovered = RetireProperty(restored, "StaffRecruitment");
            var reports = ((IEnumerable)InvokeRetirement(recovered, "Visible", due)).Cast<object>()
                .Where(report => new DateTime((long)RecruitmentField(report, "started")) == posted.Date).ToArray();
            Require(reports.Length == 2 && restored.Balance == funds - charge,
                "Both roles must recover their notices and the correct original charge.");
            foreach (var report in reports)
            {
                var method = InvokeRetirement(recovered, "MethodFor", report);
                var pool = (int[])RecruitmentField(method, "Pool");
                var candidates = (int[])RecruitmentField(report, "candidates");
                Require(candidates.Length >= (int)RecruitmentField(method, "Minimum") &&
                    candidates.Length < (int)RecruitmentField(method, "Maximum") &&
                    candidates.Distinct().Count() == candidates.Length && candidates.All(pool.Contains),
                    "Candidate draws must preserve each original method's distinct pool and exclusive maximum.");
                foreach (int candidate in candidates)
                    Require(((Staff)InvokeRetirement(recovered, "Candidate", candidate)).Abilities.Count > 0,
                        "The actual candidate identity and attributes must resolve in every original pool.");
                Require((bool)InvokeRetirement(recovered, "Finish", report), "Each completed hiring report must allow a reply.");
            }
            return restored;
        }

        internal static void ValidateCoachRecruitment()
        {
            const int cityCup = 6;
            var league = CreateLeague();
            var coachRole = Staff.Role.Coach;
            var model = RetireProperty(league, "StaffRecruitment");
            Require((int)InvokeRetirement(league, "StaffCapacity", coachRole, league.OpeningDate) == 1,
                "The original second coach slot must start locked.");
            foreach (var game in league.FriendlyFixtures)
                SettleStaffFixture(league, game.Date);
            var registration = new DateTime(2017, 2, 1);
            RegisterRegionalCup(league, registration, cityCup);
            var competitionDay = RegionalCupFirstMatch(league, 2017, cityCup).Date;
            OpenRegionalCupRound(league, competitionDay);
            PlayRegionalGame(league, competitionDay, native: false, win: true);
            Require((int)InvokeRetirement(league, "StaffCapacity", coachRole, competitionDay) == 1,
                "Winning the first round of a city cup must not unlock the seat.");
            PlayRegionalGame(league, competitionDay, native: false, win: true);
            DateTime posted = competitionDay.AddDays(1);
            Require((int)InvokeRetirement(league, "StaffCapacity", coachRole, posted) == 2,
                "The real city cup champion must unlock the second seat.");

            var canvas = new GameObject("Staff Coach QA", typeof(Canvas), typeof(GraphicRaycaster));
            try
            {
                var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), canvas.transform, false);
                home.gameObject.SetActive(true);
                if (!Application.isPlaying)
                    InvokeRetirement(home, "Awake");
                SetStaffHome(home, league, posted);
                InvokeRetirement(home, "CreateNavigation");
                InvokeRetirement(home, "OpenStaffCenter");
                SaleButton(home, "Open Coach Recruitment").onClick.Invoke();
                Require(!SaleButton(home, "Select Regional Coach Recruitment").interactable &&
                    !SaleButton(home, "Select Global Coach Recruitment").interactable,
                    "The three original tiers must be visible but the higher methods require the real league tiers.");
                SaleButton(home, "Select City Coach Recruitment").onClick.Invoke();
                SaleButton(home, "Post Coach Recruitment").onClick.Invoke();
                long beforePosting = league.Balance;
                SaleButton(home, "Confirm Staff Recruitment Expense").onClick.Invoke();
                SaleButton(home, "Open City Observer Recruitment").onClick.Invoke();
                SaleButton(home, "Select City Observer Recruitment").onClick.Invoke();
                SaleButton(home, "Post City Observer Recruitment").onClick.Invoke();
                SaleButton(home, "Confirm Staff Recruitment Expense").onClick.Invoke();
                Require(league.Balance == beforePosting - 6000,
                    "Both distinct roles must permit original parallel city searches and charge only once each.");
                SaleButton(home, "Close Staff Center").onClick.Invoke();

                var (restored, _) = Reload(league, posted.AddDays(1));
                league = restored;
                model = RetireProperty(league, "StaffRecruitment");
                Require(InvokeRetirement(model, "ActiveFor", Staff.Role.Coach) != null &&
                    InvokeRetirement(model, "ActiveFor", Staff.Role.Observer) != null &&
                    league.Balance == beforePosting - 6000, "Parallel campaigns must round-trip independently through v1.");
                var delivery = posted.AddDays(2);
                InvokeRetirement(model, "AdvanceThrough", delivery);
                SetStaffHome(home, league, delivery);
                var mailbox = TestStaffMailbox(home);
                mailbox.Show(league, delivery);
                var coachMail = mailbox.GetComponentsInChildren<LegacyOpeningMailGroup>(true)
                    .Single(group => group.name == "Coach Recruitment Mail");
                InvokeRetirement(coachMail, "Open");
                var campaign = ((IEnumerable)InvokeRetirement(model, "Visible", delivery)).Cast<object>()
                    .Single(item => (Staff.Role)RecruitmentField(InvokeRetirement(model, "MethodFor", item), "Role") == coachRole);
                var candidates = (int[])RecruitmentField(campaign, "candidates");
                Require(candidates.Length == 2 && candidates.All(id => id is >= 10001 and <= 10010 && id != league.Coach.Value.Staff.Id),
                    "City coaching must draw two available people from the original city coach pool.");
                mailbox.GetComponentsInChildren<Button>().First(button => button.name == "Open Staff Candidate Contract").onClick.Invoke();
                var salary = StaffDropdown(home, "Staff Contract Salary");
                var seasons = StaffDropdown(home, "Staff Contract Duration");
                var penalty = StaffDropdown(home, "Staff Contract Penalty");
                salary.value = salary.options.Count - 1;
                seasons.value = RecruitAttitude(model, candidates[0]) == 3 ? 0 : seasons.options.Count - 1;
                penalty.value = penalty.options.Count - 1;
                SaleButton(home, "Submit Staff Contract").onClick.Invoke();
                SaleButton(home, "Acknowledge Staff Signing").onClick.Invoke();
                SaleButton(mailbox, "Finish Staff Recruitment").onClick.Invoke();
                SaleButton(mailbox, "Confirm Finish Staff Recruitment").onClick.Invoke();
                var coaches = ((IEnumerable)InvokeRetirement(league, "CoachesOn", delivery)).Cast<Staff.Appointment>().ToArray();
                Require(coaches.Length == 2 && coaches[1].Staff.Id == candidates[0] &&
                    (bool)RetireProperty(model, "HasPending"),
                    "Only the replied coach mail should close, leaving the independent analyst result pending.");
                typeof(LegacyOpeningHomeView).GetMethod("OpenMobaResearch", Internal, null, Type.EmptyTypes, null)
                    .Invoke(home, null);
                SaleButton(home, "New Original Research").onClick.Invoke();
                SaleButton(home, "Original Research Application Player 0").onClick.Invoke();
                SaleButton(home, "Choose Research Subject").onClick.Invoke();
                SaleButton(home, "Research Hero 0").onClick.Invoke();
                SaleButton(home, "Close Research Heroes").onClick.Invoke();
                SaleButton(home, "Research Category 0").onClick.Invoke();
                var firstCoach = SaleButton(home, "Research Guide 0");
                var secondCoach = SaleButton(home, "Research Guide 1");
                firstCoach.onClick.Invoke();
                secondCoach.onClick.Invoke();
                SaleButton(home, "Research Mastery 2").onClick.Invoke();
                Require(!firstCoach.transform.Find("Select").gameObject.activeSelf &&
                    secondCoach.transform.Find("Select").gameObject.activeInHierarchy &&
                    secondCoach.transform.Find("Head/Name").GetComponent<Text>().text == coaches[1].Staff.Name &&
                    home.GetComponentsInChildren<Text>().Any(label => label.name == "Content" && label.text.Contains(coaches[1].Staff.Name)),
                    "The new coach stays selected in the application and its summary when mastery changes.");
                SaleButton(home, "Original Research Application Cancel").onClick.Invoke();
                Require(!secondCoach.gameObject.activeInHierarchy, "Returning to skill history hides coach selection.");
                SaleButton(home, "Close MOBA Research").onClick.Invoke();
                var training = RetireProperty(league, "Training");
                var plans = ((IEnumerable)InvokeRetirement(training, "PlansOn", delivery)).Cast<object>().ToArray();
                var plansById = plans.Select(plan => (int)RecruitmentField(plan, "Id")).ToHashSet();
                Require(coaches[1].Staff.TrainingPlans.Count > 0 &&
                    coaches[1].Staff.TrainingPlans.All(plan => plansById.Contains(plan.Id)),
                    "The hired coach's original techniques must appear in the available training plans.");
                int trainee = 0, planId = 0;
                foreach (var member in league.Teams.Single(team => team.Id == coaches[0].TeamId).Members)
                {
                    var available = plansById.FirstOrDefault(id =>
                        (string)InvokeRetirement(training, "StartBlockWithCoach", member.Id, id, coaches[1].Staff.Id, delivery) == "");
                    if (available != 0)
                    {
                        trainee = member.Id;
                        planId = available;
                        break;
                    }
                }
                Require(planId != 0 && (bool)InvokeRetirement(training, "TryStartWithCoach", trainee, planId, coaches[1].Staff.Id, delivery),
                    "The second coach must be selectable for a real eligible course.");
                long monthly = (long)InvokeRetirement(league, "MonthlyPayrollOn", delivery);
                (league, _) = Reload(league, delivery);
                var course = InvokeRetirement(RetireProperty(league, "Training"), "GetActive", trainee);
                Require((int)RetireProperty(course, "CoachId") == coaches[1].Staff.Id &&
                    (long)InvokeRetirement(league, "MonthlyPayrollOn", delivery) == monthly &&
                    league.Balance == beforePosting - 6000,
                    "The signed coach, wage, campaign fee and assigned course must survive the same v1 checkpoint.");
                var sample = Environment.GetEnvironmentVariable("ES2027_TWO_COACH_SAMPLE");
                if (!string.IsNullOrWhiteSpace(sample))
                {
                    var state = InvokeRetirement(league, "CaptureCheckpoint", delivery);
                    using var file = new System.IO.FileStream(sample, System.IO.FileMode.CreateNew, System.IO.FileAccess.Write);
                    using var writer = new System.IO.StreamWriter(file);
                    writer.Write(JsonUtility.ToJson(state));
                }
                DateTime monthEnd = new(delivery.Year, delivery.Month, DateTime.DaysInMonth(delivery.Year, delivery.Month));
                var payroll = RetireProperty(league, "Payroll");
                InvokeRetirement(payroll, "ProcessDay", monthEnd);
                var statement = ((IEnumerable)InvokeRetirement(payroll, "VisibleStatements", monthEnd)).Cast<object>().Single();
                var salaries = ((IEnumerable)RetireProperty(statement, "Salaries")).Cast<object>();
                Require(salaries.Any(line => (string)RecruitmentField(line, "name") == coaches[1].Staff.Name &&
                    (long)RecruitmentField(line, "salary") == coaches[1].MonthlySalary) &&
                    (long)RetireProperty(statement, "Amount") == monthly,
                    "The actual month-end wage statement must contain the named second coach and their agreed wage.");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
            Debug.Log("Coach recruitment passed: actual city cup, original controls and 302, two campaigns, wage, training and v1.");
        }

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
                InvokeRetirement(home, "OpenStaffCenter");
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
                const string language = "ESC2027.Language";
                bool hadLanguage = PlayerPrefs.HasKey(language);
                int priorLanguage = PlayerPrefs.GetInt(language);
                try
                {
                    PlayerPrefs.SetInt(language, 1);
                    InvokeRetirement(mailbox, "RefreshStaffCandidates");
                    Require(mailbox.GetComponentsInChildren<Button>().Count(button => button.name == "Open Staff Candidate Contract" &&
                        button.GetComponentInChildren<Text>().text == "Recruit") == 2 &&
                        SaleButton(mailbox, "Finish Staff Recruitment").GetComponentInChildren<Text>().text == "End Recruiting" &&
                        (bool)RetireProperty(model, "HasPending"), "Changing language cannot end the pending recruitment.");
                }
                finally
                {
                    if (hadLanguage) PlayerPrefs.SetInt(language, priorLanguage);
                    else PlayerPrefs.DeleteKey(language);
                    InvokeRetirement(mailbox, "RefreshStaffCandidates");
                }
                signup = mailbox.GetComponentsInChildren<Button>().Where(button => button.name == "Open Staff Candidate Contract").ToArray();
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
                    finished[0].GetComponentInChildren<Text>().text == (priorLanguage == 1 ? "Recruited" : "已招聘"),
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
                var checkpoint = InvokeRetirement(league, "CaptureCheckpoint", payrollDay);
                string oldFormat = JsonUtility.ToJson(checkpoint).Replace("\"methodId\":1,", "");
                Require(!oldFormat.Contains("\"methodId\""), "This replay must represent the previous analyst-only v1 format.");
                var decoded = JsonUtility.FromJson(oldFormat, checkpoint.GetType());
                var (restored, _) = ((LegacyOpeningLeague, DateTime))InvokeRetirement(decoded, "Restore");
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
            // This isolated fixture injects state without Show(). It must provide the same
            // initial match predicate before the mandatory mail calendar runs.
            typeof(LegacyOpeningHomeView).GetField("isFixtureFinished", Internal)
                .SetValue(home, new System.Predicate<LegacyOpeningLeague.PlayerFixture>(_ => false));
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
