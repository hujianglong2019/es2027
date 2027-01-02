using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.Events;

namespace ESportsClub.Editor
{
    // Supply a read-only folder of authorized original copies. No fixture or identifying
    // content is checked in. All writes go to this test's own temporary profile.
    public static class LegacyOriginalStoryImportValidation
    {
        public static void Run() => LegacyOpeningRegularSeasonValidation.ValidateOriginalStoryImport();
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        private static void ValidateImportedTeammates(object career)
        {
            var checkpoint = ReadRegionalCup(career, "current");
            var initial = ReadRegionalCup(checkpoint, "imported");
            foreach (var member in RegionalCupItems(ReadRegionalCup(initial, "members")))
            {
                int id = (int)ReadRegionalCup(member, "id");
                if (id == 0)
                    continue;
                var (ability, spirit, stress) = ((float[], float, float))InvokeRegionalCup(career, "TeamMemberAttributes", id);
                var skills = RegionalCupItems(InvokeRegionalCup(career, "TeamMemberSkills", id)).ToArray();
                var expected = RegionalCupItems(ReadRegionalCup(member, "skills")).ToArray();
                Require(ability.SequenceEqual((float[])ReadRegionalCup(member, "abilities")) &&
                    spirit == (float)ReadRegionalCup(member, "spiritLimit") &&
                    stress == (float)ReadRegionalCup(member, "stressLimit") &&
                    skills.Length == expected.Length && skills.Select((skill, i) =>
                        (int)ReadRegionalCup(skill, "id") == (int)ReadRegionalCup(expected[i], "attack") &&
                        (int)ReadRegionalCup(skill, "effect") == (int)ReadRegionalCup(expected[i], "effect") &&
                        (int)ReadRegionalCup(skill, "hero") == (int)ReadRegionalCup(expected[i], "hero")).All(equal => equal),
                    "Imported lineup must retain each teammate's abilities, limits and learned techniques.");
            }
        }

        // Optional original-player fixture, generated in a disposable Unity 5 profile:
        // May 19 evening, one custom skill, two foods, partially sold stock and one ladder reward.
        private static void ExerciseImportedEvening(Func<object> resume)
        {
            int Number(string name, params object[] args) => (int)InvokeRegionalCup(resume(), name, args);
            bool Try(string name, params object[] args) => (bool)InvokeRegionalCup(resume(), name, args);
            int Count(string property) => RegionalCupItems(ReadRegionalCup(resume(), property)).Count();
            var plans = RegionalCupItems(ReadRegionalCup(resume(), "AvailableCareerTrainingPlans"))
                .Select(plan => (int)ReadRegionalCup(plan, "id")).OrderBy(id => id);
            Require(plans.SequenceEqual(new[] { 10001, 10101, 20103 }) && Try("IsTrainingOfferSold", 12001) &&
                Number("FoodCount", 1) == 2 && Number("FoodCount", 3) == 1 && Number("FoodStock", 1) == 1 &&
                Number("ResearchUnderstanding", 0, 1) == 24 && Number("ResearchUnderstanding", 5, 0) == 65 &&
                (int)ReadRegionalCup(resume(), "LadderScore") == 2290 && Count("EarnedLadderGoals") == 1 &&
                (float)InvokeRegionalCup(resume(), "CareerBattleAbility", 1) == 6,
                "Original inventory, paid plans, talents, score and training must survive import.");
            Require(Try("TryGiftFood", 1, 0) && Number("FoodCount", 1) == 1 &&
                Count("ResearchDraftSkills") == 1 && Try("TryForgetResearchSkill", 2) &&
                Count("ResearchDraftSkills") == 0 && !Try("TryForgetResearchSkill", 2) &&
                Try("TryStartResearch", 5, 0, 1, 301, 40409013) && Try("TryConfirmResearch") &&
                !Try("TryConfirmResearch") && Count("ResearchDraftSkills") == 1 &&
                Number("ResearchUnderstanding", 5, 0) == 55,
                "Forgetting the last technique and learning another must charge exactly once after reload.");
        }

        // Use a real ladder victory on each side of midnight. Never change the original v05 copy.
        private static void ExerciseImportedMeal(Func<object> resume, string path, int experience, int understanding)
        {
            object starter = resume();
            float Exp(object state) => (float)InvokeRegionalCup(state, "AccumulatedExperience", 0);
            int Knowledge(object state) => (int)InvokeRegionalCup(state, "HeroUnderstanding", 1);
            int cash = (int)ReadRegionalCup(starter, "Money");
            int stamina = (int)ReadRegionalCup(starter, "Stamina");
            float priorExp = Exp(starter);
            int priorKnowledge = Knowledge(starter);
            string original = File.ReadAllText(path);
            var automatic = Enum.Parse(starter.GetType().GetNestedType("LadderControl", BindingFlags.NonPublic), "Automatic");
            for (int seed = 19000; seed < 19016; seed++)
            {
                if (seed != 19000) File.WriteAllText(path, original);
                var career = resume();
                Require((bool)InvokeRegionalCup(career, "TrySelectLadderHero", 1, seed),
                    "An imported free evening must allow a ladder match.");
                var board = (LegacyCareerChessBoard)InvokeRegionalCup(career, "TryStartLadderBoard", automatic);
                for (int tick = 0; tick < 6000 && !board.IsComplete; tick++)
                    if (board.Capture().ActiveIndex < 0) board.Advance(1f);
                    else board.TryAutoTurn();
                Require(board.IsComplete, "Finish the imported ladder match.");
                if (board.Outcome.WinnerSide != 0) continue;
                Require((bool)InvokeRegionalCup(career, "TryRecordLadderResult", board), "Save the actual victory.");
                var result = resume();
                Require((bool)InvokeRegionalCup(result, "TryConfirmLadderResult") &&
                        !(bool)InvokeRegionalCup(resume(), "TryConfirmLadderResult"), "Confirm a reloaded win exactly once.");
                var saved = resume();
                Require(Mathf.Approximately(Exp(saved), priorExp + experience) &&
                        Knowledge(saved) == priorKnowledge + understanding &&
                        (int)ReadRegionalCup(saved, "Money") == cash && (int)ReadRegionalCup(saved, "Stamina") == stamina - 10,
                    $"Expected +{experience} XP, +{understanding} hero knowledge and one ladder charge after reload.");
                LegacyPlayerCareerAbilityAllocationValidation.DismissSettlementAllocation(saved);
                Debug.Log($"Imported dinner bonus passed: +{experience} XP, +{understanding} understanding.");
                return;
            }
            throw new InvalidOperationException("No imported ladder victory to check.");
        }

        private static void ExerciseImportedWeekend(Func<object> resume)
        {
            bool Try(string name, params object[] args) => (bool)InvokeRegionalCup(resume(), name, args);
            int Money() => (int)ReadRegionalCup(resume(), "Money");
            int Count(string name) => (int)InvokeRegionalCup(resume(), name, 1);
            void Check(bool value, string action)
            {
                if (value)
                    return;
                var id = ReadRegionalCup(ReadRegionalCup(resume(), "Node"), "id");
                throw new InvalidOperationException($"Imported Saturday {action} failed at {id}, money {Money()}, " +
                    $"owned {Count("FoodCount")}, stock {Count("FoodStock")}.");
            }
            Check(Try("Advance", 0) && Try("Advance", 0) && Try("TryContinueCareerCalendarTransition"), "noon");
            Check(Money() == 2000 && Count("FoodCount") == 1 && Count("FoodStock") == 1, "Friday balance");
            Check(Try("TryBuyFood", 10, 1, 1) && !Try("TryBuyFood", 10, 1, 1) &&
                Money() == 1900 && Count("FoodStock") == 0 && Count("FoodCount") == 2, "last portion");
            Check(Try("TrySellFood", 10, 1, 1) && Money() == 1950 && Count("FoodCount") == 1 &&
                Count("FoodStock") == 0, "half-price sale");
            Debug.Log("Imported free evening passed: inventory, research, reward, weekend purchases and sale.");
        }

        private static void ExerciseImportedPhone(Func<object> resume, bool twoCalls, string file)
        {
            bool Try(string name, params object[] args) => (bool)InvokeRegionalCup(resume(), name, args);
            bool Has(string name) => (bool)ReadRegionalCup(resume(), name);
            string Line() => (string)ReadRegionalCup(ReadRegionalCup(resume(), "ActiveNpcLine"), "text");
            Require(Try("Advance", 0) && Try("Advance", 0) && Try("TryContinueCareerCalendarTransition") &&
                Has("IsNoonFreeTime"), "Reach the Saturday lunch break before the invitation.");
            string folder = Environment.GetEnvironmentVariable("ES2027_STORY_PHONE_SAMPLES");
            if (!twoCalls && !string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
                File.Copy(file, Path.Combine(folder, "PhoneVisit.json"));
            }

            Require(Try("TryStartNpcAppointment") && Has("InNpcDialogue") && !Has("NpcDialoguePhone") &&
                !Try("TryStartNpcAppointment") && Try("Advance", 0) && Has("NpcDialoguePhone") &&
                Line().Contains("{npc:18:nickname}") && Try("Advance", 0) && !Try("Advance", 2),
                "IceSword must send one message with two options, surviving a reload at each step.");
            object response = resume();
            Require((bool)InvokeRegionalCup(response, "Advance", twoCalls ? 1 : 0) &&
                (int)ReadRegionalCup(response, "NpcArrival") == (twoCalls ? 2 : 6) && !Has("InNpcDialogue"),
                "Accepting should open the internet café. Declining should leave the training room in view.");
            if (twoCalls)
            {
                Require(Try("TryStartNpcAppointment") && Try("Advance", 0) && Line().Contains("{npc:12:name}") &&
                    Try("Advance", 0) && Try("Advance", 0) && Try("Advance", 1),
                    "The second eligible message must follow the first.");
            }
            Require(!Has("InNpcDialogue") && !Try("TryStartNpcAppointment") && Try("TryStartNpc", 6, 18),
                "Do not repeat a delivered invitation or hide the visitor after a reply.");
            Debug.Log("Imported phone invitations passed: " + (twoCalls ? "queue" : "prior notice"));
        }

        private static void AdvanceToActivity(Func<object> resume, string target)
        {
            bool Try(string name, params object[] args) => (bool)InvokeRegionalCup(resume(), name, args);
            string Action() => (string)ReadRegionalCup(ReadRegionalCup(resume(), "Node"), "action");
            for (int i = 0; i < 96; i++)
            {
                string action = Action();
                if (action == target)
                    return;
                Require(action switch
                {
                    "CareerCalendarTransition" => Try("TryContinueCareerCalendarTransition"),
                    "QualifierAllocatePoints" => Try("TryFinishQualifierAllocation", new int[5]),
                    _ => Try("Advance", 0)
                }, "Cannot advance an imported save at " + action);
            }
            throw new InvalidOperationException("Did not reach " + target);
        }

        private static DateTime ExerciseImportedFeed(object career, Func<object> reload, string path)
        {
            void Verify(object state)
            {
                var posts = ((IEnumerable)ReadRegionalCup(state, "CareerSocialHistory")).Cast<object>().ToArray();
                int[] Fields(string key) => posts.Select(post => (int)ReadRegionalCup(post, key)).ToArray();
                Require(Fields("level").SequenceEqual(new[] { 0, 3, 0, 2, 0, 3 }) &&
                    Fields("change").SequenceEqual(new[] { 0, 1, 200, -1, -200, 1 }) &&
                    Fields("day").SequenceEqual(new[] { 6, 4, 4, 3, 3, 2 }) &&
                    (string)ReadRegionalCup(posts[2], "post") == "在经常去的网吧忙了一天，充实！" &&
                    (int)ReadRegionalCup(state, "CareerFans") == 500,
                    "Keep authored posts and rank changes newest first without applying fan rewards again.");
            }
            Verify(career);
            var payday = new DateTime(2017, 4, 18);
            LegacyPlayerCareerAprilValidation.Reach(career, payday, "CalendarNoonFree", path);
            var paid = reload();
            Verify(paid);
            Require((int)ReadRegionalCup(paid, "Money") == 6700, "Pay once for the imported fan balance.");
            Debug.Log("Social copy: 3 original posts, 2 promotions, 1 demotion, 500 fans after save and reload.");
            return payday;
        }

        private static DateTime ExerciseThirdEvening(object career, Func<object> reload, object preview, string path)
        {
            var evening = new DateTime(2017, 4, 10);
            float Experience(object state) => (float)InvokeRegionalCup(state, "AccumulatedExperience", 0);
            int Money(object state) => (int)ReadRegionalCup(state, "Money");
            float start = Experience(career);
            // The 02C copy completed plan 10001 with hero 1 before opening the dorm computer.
            Require(Mathf.Approximately(start, 4) && (int)InvokeRegionalCup(career, "HeroUnderstanding", 1) == 5,
                "The third morning's training results must survive the original save.");
            Require((DateTime)ReadRegionalCup(career, "Date") == evening &&
                (int)ReadRegionalCup(career, "CareerDayOffset") == 0 &&
                (int)ReadRegionalCup(ReadRegionalCup(career, "SavedFreeTimeLocation"), "id") == 5 &&
                (bool)ReadRegionalCup(career, "CanVisitEveningCoach") &&
                (int)ReadRegionalCup(career, "Stamina") == (int)ReadRegionalCup(preview, "Stamina") &&
                Money(career) == (long)ReadRegionalCup(preview, "Funds") &&
                (int)ReadRegionalCup(career, "LadderScore") == (int)ReadRegionalCup(preview, "LadderScore"),
                "The third evening must reopen in the dorm with the original balances.");
            string samples = Environment.GetEnvironmentVariable("ES2027_STORY_THIRD_EVENING_SAMPLES");
            if (!string.IsNullOrEmpty(samples))
                File.Copy(path, Path.Combine(Directory.CreateDirectory(samples).FullName, "April10Room.json"));
            Require((bool)InvokeRegionalCup(career, "TryBeginDormActivity", false), "The bed must be usable.");
            for (int step = 0; step < 8 && (bool)ReadRegionalCup(reload(), "InEveningDorm"); step++)
                Require((bool)InvokeRegionalCup(reload(), "Advance", 0), "Resume each line of the third evening rest.");
            var morning = reload();
            Require((DateTime)ReadRegionalCup(morning, "Date") == evening.AddDays(1) &&
                Mathf.Approximately(start, Experience(morning)), "Sleeping must not replay the April 10 training.");
            var qualifier = new DateTime(2017, 4, 15);
            LegacyPlayerCareerAprilValidation.Reach(morning, qualifier, "PracticeLineup", path);
            var lineup = reload();
            Require((string)ReadRegionalCup(ReadRegionalCup(lineup, "Node"), "id") == "qualifier:lineup" &&
                !(bool)ReadRegionalCup(lineup, "QualifiedForPreliminaries") && Money(lineup) == Money(career) &&
                Mathf.Approximately(Experience(lineup) - start, 42.4f),
                "Four mornings and the April 11 award must settle exactly once before FFG.");
            Debug.Log("April 10 dorm reloaded with 4 XP and 5 hero knowledge. Four mornings to the FFG lineup added 42.4 XP.");
            return qualifier;
        }

        // Four isolated Unity 5 SaveData fixtures carry 500 fans and 2,000 G. The original GetSalary adds 4,700.
        private static DateTime ExerciseBeforeQualifier(object career, Func<object> reload, string input, string path)
        {
            string label = Path.GetFileNameWithoutExtension(input);
            var date = new DateTime(2017, 4, int.Parse(label.Substring(5, 2)));
            bool noon = label.EndsWith("Noon", StringComparison.Ordinal);
            int Money(object state) => (int)ReadRegionalCup(state, "Money");
            float Experience(object state) => (float)InvokeRegionalCup(state, "AccumulatedExperience", 0);
            float start = Experience(career);
            Require((DateTime)ReadRegionalCup(career, "Date") == date && Money(career) == 2000 &&
                (int)ReadRegionalCup(career, "CareerFans") == 500 &&
                (bool)ReadRegionalCup(career, "IsNoonFreeTime") == noon &&
                (bool)ReadRegionalCup(career, "CanVisitFreeTime") &&
                !(bool)ReadRegionalCup(career, "QualifiedForPreliminaries"),
                "An imported free period may not prepay the salary or assume a qualification.");
            var qualifier = new DateTime(2017, 4, 15);
            LegacyPlayerCareerAprilValidation.Reach(career, qualifier, "PracticeLineup", path);
            var lineup = reload();
            Require(Money(lineup) == 2000 && !(bool)ReadRegionalCup(lineup, "QualifiedForPreliminaries") &&
                (string)ReadRegionalCup(ReadRegionalCup(lineup, "Node"), "id") == "qualifier:lineup" &&
                Mathf.Approximately(Experience(lineup) - start, date.Day switch
                {
                    11 => 18.4f, 12 => 11.2f, 13 => 7.2f, _ => 0f
                }),
                "Replay only the remaining training days and reach the unplayed FFG qualifier.");
            Debug.Log($"Before qualifier {label}: 2,000 G, {Experience(lineup) - start} new experience, FFG lineup.");
            if (label != "April11Noon")
                return qualifier;

            LegacyPlayerCareerLiveValidation.WinImportedQualifier(path);
            var winner = reload();
            Require(Money(winner) == 2500 && (bool)ReadRegionalCup(winner, "QualifiedForPreliminaries") &&
                !(bool)InvokeRegionalCup(winner, "ConfirmPracticeResult"), "A reloaded qualifier pays the prize once.");
            var payday = new DateTime(2017, 4, 18);
            LegacyPlayerCareerAprilValidation.Reach(winner, payday, "CalendarNoonFree", path);
            var paid = reload();
            Require((bool)ReadRegionalCup(paid, "QualifiedForPreliminaries") && Money(paid) == 7200 &&
                (int)ReadRegionalCup(paid, "CareerSalary") == 4700, "Retain the qualifier and pay a single salary.");
            LegacyPlayerCareerAprilValidation.Reach(paid, payday.AddDays(1), "CalendarNoonFree", path);
            Require(Money(reload()) == 7200, "Do not repeat either receipt after the first payday.");
            Debug.Log("Imported qualifier and first payday reloaded: 2,000 + 500 + 4,700 G.");
            return payday.AddDays(1);
        }

        private static DateTime ExerciseFirstWeekend(object career, Func<object> reload, string input, string path)
        {
            string label = Path.GetFileNameWithoutExtension(input);
            bool noon = label.EndsWith("Noon", StringComparison.Ordinal);
            int day = label.StartsWith("April16", StringComparison.Ordinal) ? 16 : 17;
            var payday = new DateTime(2017, 4, 18);
            int Money(object state) => (int)ReadRegionalCup(state, "Money");
            int Fans(object state) => (int)ReadRegionalCup(state, "CareerFans");
            Require((DateTime)ReadRegionalCup(career, "Date") == new DateTime(2017, 4, day) &&
                (bool)ReadRegionalCup(career, "IsNoonFreeTime") == noon &&
                (bool)ReadRegionalCup(career, "CanVisitFreeTime") && Money(career) == 2000 && Fans(career) == 500,
                "Resume in the original free period without granting salary ahead of time.");
            LegacyPlayerCareerAprilValidation.Reach(career, payday, "CalendarNoonFree", path);
            var paid = reload();
            Require(Fans(paid) is >= 500 and < 1000 && (day != 17 || Fans(paid) == 500) &&
                Money(paid) == 6700 && (int)ReadRegionalCup(paid, "CareerSalary") == 4700,
                "The first payday must include imported fans once without replaying a completed interview.");
            LegacyPlayerCareerAprilValidation.Reach(paid, payday.AddDays(1), "CalendarNoonFree", path);
            Require(Money(reload()) == 6700, "Reload and the next morning may not pay the same salary again.");
            Debug.Log($"Before payday {label}: 2,000 + 4,700 G, {Fans(paid)} fans after the interview.");
            return payday.AddDays(1);
        }

        // Calendar variants of a freshly loaded April 28 QA slot. The original copy and its import stay untouched.
        private static void ExerciseImportedApril(object source, string profile)
        {
            const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
            var checkpoint = ReadRegionalCup(source, "current");
            var initial = ReadRegionalCup(checkpoint, "imported");
            var calendar = ReadRegionalCup(checkpoint, "calendar");
            var valid = source.GetType().GetMethod("CanResume", BindingFlags.Static | BindingFlags.NonPublic);
            bool Valid(object data) => (bool)valid.Invoke(null, new[] { data });
            float Experience(object career) => (float)InvokeRegionalCup(career, "AccumulatedExperience", 0);
            float baseline = Experience(source);
            int funds = (int)ReadRegionalCup(source, "Money");
            void SetDay(int day)
            {
                initial.GetType().GetField("day").SetValue(initial, day);
                calendar.GetType().GetField("dayOffset").SetValue(calendar, day);
                checkpoint.GetType().GetField("calendar").SetValue(checkpoint, calendar);
            }
            foreach (int day in new[] { 5, 6, 7, 8, 17, 19 })
            {
                SetDay(day);
                Require(Valid(checkpoint) == (day is 6 or 7 or 8 or 17),
                    "Free periods start on the first weekend and must exclude official match days.");
            }

            // April 26 noon. Choose the player's bonus tomorrow and keep the two earlier awards in the baseline.
            SetDay(16);
            initial.GetType().GetField("startAtNoon").SetValue(initial, true);
            checkpoint.GetType().GetField("node").SetValue(checkpoint, "calendar:noon:free");
            string path = Path.Combine(profile, $"april-training-{Guid.NewGuid():N}.json");
            var store = Activator.CreateInstance(ReadRegionalCup(source, "store").GetType(), instance, null,
                new object[] { profile, Path.GetFileName(path) }, null);
            InvokeRegionalCup(store, "Write", checkpoint);
            object Resume() => Activator.CreateInstance(source.GetType(), instance, null,
                new[] { store, InvokeRegionalCup(store, "Load") }, null);
            var resumed = Resume();
            var day26 = (DateTime)ReadRegionalCup(resumed, "Date");
            Require(day26.Day == 26 && Mathf.Approximately(Experience(resumed), baseline) &&
                (int)ReadRegionalCup(resumed, "Money") == funds,
                "Noon import must keep salary and prior training exactly once.");
            LegacyPlayerCareerAprilValidation.Reach(resumed, day26.AddDays(1), "CalendarNoonFree", path);
            var after = ReadRegionalCup(Resume(), "current");
            var awards = (int[])ReadRegionalCup(ReadRegionalCup(after, "april"), "trainingAwards");
            Require(awards.SequenceEqual(new[] { 0, 0, 1 }) && Mathf.Approximately(Experience(resumed), baseline + 7.2f) &&
                !(bool)InvokeRegionalCup(resumed, "SettleTraining"), "Only the April 27 special training can settle.");
            awards[0] = 1;
            Require(!Valid(after), "An award already included in the original experience cannot be replayed.");
            awards[0] = awards[2] = 0;
            Require(!Valid(after), "A completed special training must keep its award after import.");
            LegacyPlayerCareerAprilValidation.Reach(resumed, day26.AddDays(2), "CalendarNoonFree", path);
            Require(Mathf.Approximately(Experience(Resume()), baseline + 11.2f), "April 28 must add only regular training.");
        }

        private static void ExerciseBallot(Func<object> resume, string file, bool eligible)
        {
            bool Try(string name, params object[] args) => (bool)InvokeRegionalCup(resume(), name, args);
            object Property(string name) => ReadRegionalCup(resume(), name);
            object Result(string name) => ReadRegionalCup(Property("CurrentBallot"), name);
            // May 29 starts with a media interview. Avoid fan gains so the two
            // original copies can exercise both sides of the threshold at noon.
            for (int i = 0; i < 80; i++)
            {
                var node = Property("Node");
                if (node.GetType().Name != "InterviewNode")
                    break;
                var scores = (int[])ReadRegionalCup(node, "scoreDelta");
                int index = scores is { Length: > 0 } ? Array.IndexOf(scores, scores.Min()) : 0;
                Require(Try("Advance", index), "Complete the May 29 interview.");
            }
            AdvanceToActivity(resume, "CalendarNoonFree");
            Require((DateTime)Property("Date") == new DateTime(2017, 5, 29) &&
                (bool)Property("RegisteredForVote") && !Try("TryRegisterForVote") &&
                (int)Property("CareerFans") == (eligible ? 5000 : 4999),
                $"Verify May ticket. Date {Property("Date")}, registered {Property("RegisteredForVote")}, fans {Property("CareerFans")}.");
            int money = (int)Property("Money");
            string folder = Environment.GetEnvironmentVariable("ES2027_BALLOT_SAMPLES");
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
                File.Copy(file, Path.Combine(folder, eligible ? "BallotEligible.json" : "BallotLoss.json"));
            }
            var before = UnityEngine.Random.state;
            try
            {
                // Select a reproducible winning draw without changing the gameplay odds.
                for (int seed = 0; seed < 256; seed++)
                {
                    UnityEngine.Random.InitState(seed);
                    if (UnityEngine.Random.Range(1, 101) > 35)
                        continue;
                    UnityEngine.Random.InitState(seed);
                    break;
                }
                Require(Try("TryCheckVoteResult") && (bool)Result("Won") == eligible,
                    "At 4,999 fans even a winning draw must fail. At 5,000 it can win.");
                int roll = (int)Result("roll");
                Require((eligible ? roll is >= 1 and <= 35 : roll == 0) &&
                    !Try("TryCheckVoteResult") && !Try("TryRegisterForVote") &&
                    (int)Result("roll") == roll && (int)Property("Money") == money + (eligible ? 3000 : 0),
                    "Reading a vote result after reload must neither reroll nor credit a second prize.");
            }
            finally
            {
                UnityEngine.Random.state = before;
            }
            Debug.Log("Imported city vote passed, eligible=" + eligible);
        }

        private static DateTime ExerciseMentorTraining(Func<object> resume, string file)
        {
            bool Try(string name, params object[] args) => (bool)InvokeRegionalCup(resume(), name, args);
            int Integrity() => (int)InvokeRegionalCup(resume(), "OutingTrait", 0);
            bool HasPlan(int id) => RegionalCupItems(ReadRegionalCup(resume(), "AvailableCareerTrainingPlans"))
                .Any(item => (int)ReadRegionalCup(item, "id") == id);
            void Sample(string name)
            {
                var folder = Environment.GetEnvironmentVariable("ES2027_MENTOR_SAMPLES");
                if (string.IsNullOrEmpty(folder))
                    return;
                Directory.CreateDirectory(folder);
                File.Copy(file, Path.Combine(folder, name + ".json"));
            }

            AdvanceToActivity(resume, "CalendarNoonFree");
            Require(Integrity() == 125 && HasPlan(20101) && !HasPlan(20104), "Keep existing traits and awards.");
            Sample("MentorVisit");
            ExerciseImportedQuiz(resume, file);
            Require(!Try("TryLearnMentorLesson", 6, 20105) && !Try("TryLearnMentorLesson", 16, 20404) &&
                Try("TryLearnMentorLesson", 6, 20104) && !Try("TryLearnMentorLesson", 6, 20104) &&
                Try("TryLearnMentorLesson", 6, 20105) && !Try("TryLearnMentorLesson", 6, 20105) &&
                Try("TryLearnMentorLesson", 14, 20204) && !Try("TryLearnMentorLesson", 14, 20205) &&
                Try("TryLearnMentorLesson", 2, 40201), "Check stage order, paired awards and exact skill requirements.");
            AdvanceToActivity(resume, "TrainingPlan");
            Require(HasPlan(20104) && HasPlan(20105) && HasPlan(20204) && HasPlan(20604) && HasPlan(40201) &&
                !HasPlan(20404) && !HasPlan(20205), "Monday training must list all and only the awards earned.");
            Sample("MentorTrain");
            Require(Try("ChooseTrainingPlan", 20105) && Try("ChooseTrainingHero", 1), "Choose the fighter plan.");
            AdvanceToActivity(resume, "TrainingResult");
            Require(Integrity() == 120 && Convert.ToSingle(ReadRegionalCup(resume(), "Stress")) == 5f &&
                Try("SettleTraining") && !Try("SettleTraining"), "Charge the five trait points and stress just once.");
            AdvanceToActivity(resume, "CalendarNoonFree");
            Require(Integrity() == 120 && Convert.ToSingle(ReadRegionalCup(resume(), "Stress")) == 5f,
                "Reloading after the result may not change the cost.");
            var date = (DateTime)ReadRegionalCup(resume(), "Date");
            Require(date == new DateTime(2017, 5, 22), "Expected the first Monday after the Friday import.");
            Debug.Log("Mentor training passed: Friday import, Saturday lessons, Monday payment, settlement and noon.");
            return date;
        }

        private static void ExerciseImportedQuiz(Func<object> resume, string file)
        {
            byte[] lunch = File.ReadAllBytes(file);
            var random = UnityEngine.Random.state;
            object Property(string name) => ReadRegionalCup(resume(), name);
            bool Try(string name, params object[] args) => (bool)InvokeRegionalCup(resume(), name, args);
            float Exp(int member) => (float)InvokeRegionalCup(resume(), "AccumulatedExperience", member);
            float baseline = Exp(0), teammate = Exp(1), stress = (float)Property("Stress");
            int level = (int)InvokeRegionalCup(resume(), "SettledMemberLevel", 0);
            float levelExp = Mathf.CeilToInt(18f * Mathf.Pow(1.1f, level - 1));
            try
            {
                for (int score = 0; score <= 3; score++)
                {
                    File.WriteAllBytes(file, lunch);
                    Require(Try("TryStartQuiz") && !Try("TryStartQuiz"), "Do not replace a quiz after reload.");
                    var seen = new System.Collections.Generic.HashSet<int>();
                    for (int i = 0; i < 3; i++)
                    {
                        var question = Property("CurrentQuestion");
                        int id = (int)ReadRegionalCup(question, "id");
                        bool right = (bool)ReadRegionalCup(question, "yes");
                        Require(seen.Add(id) && (bool)Property("InQuiz") && !Try("TryRegisterForVote") &&
                            !Try("TryAnswerQuiz", 0, right) && Mathf.Approximately(Exp(0), baseline) &&
                            Try("TryAnswerQuiz", id, i < score ? right : !right) && !Try("TryAnswerQuiz", id, right),
                            "Questions must be unique and a stale reply may not change the score.");
                    }

                    float gain = levelExp * .25f * new[] { 0f, .4f, .7f, 1f }[score];
                    float penalty = new[] { 30f, 10f, 0f, 0f }[score];
                    Require(!(bool)Property("InQuiz") && !(bool)Property("IsNoonFreeTime") &&
                        (int)ReadRegionalCup(Property("LastQuiz"), "Correct") == score &&
                        Mathf.Approximately(Exp(0), baseline + gain) && Mathf.Approximately(Exp(1), teammate) &&
                        Mathf.Approximately((float)Property("Stress"), Mathf.Min(stress + penalty, (float)Property("StressLimit"))) &&
                        !Try("TryStartQuiz"), "Incorrect quiz settlement after reopening score " + score);
                    if ((bool)Property("HasPendingSettlementAllocation"))
                        Require(Try("Advance", 0) && Try("TryFinishQualifierAllocation", new int[5]),
                            "Settle the level-up earned by the quiz.");
                    Require(Try("TryContinueCareerCalendarTransition") && Mathf.Approximately(Exp(0), baseline + gain),
                        "Continue to the evening without duplicating rewards.");
                }
                Debug.Log("Career quiz passed: four grades, unique questions, stale replies, reload, EXP and stress.");
            }
            finally
            {
                File.WriteAllBytes(file, lunch);
                UnityEngine.Random.state = random;
            }
        }

        private static void CheckImportedPlan(object career)
        {
            int[] Values(string name) => ((IEnumerable)ReadRegionalCup(career, name)).Cast<int>().ToArray();
            Require(Values("PracticeTactics").SequenceEqual(new[] { 4, 3, 1, 2, 1, 1, 9300, 2, 1, 0 }) &&
                Values("PracticeCustomLanes").SequenceEqual(new[] { 2, 1, 0, 2, 0 }) &&
                (int)ReadRegionalCup(career, "CoachRelationLevel") == 1,
                "The original team orders, lane assignments and coach relationship must survive.");
        }

        internal static void ValidateOriginalStoryImport()
        {
            string fixtures = Environment.GetEnvironmentVariable("ES2027_STORY_COPIES");
            if (!Directory.Exists(fixtures))
                throw new InvalidOperationException("Set ES2027_STORY_COPIES to a folder of v05 story copies.");
            string profile = Path.Combine(Path.GetTempPath(), "ESC-Story-Import-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(profile);
            try
            {
                var assembly = typeof(LegacyOpeningLeague).Assembly;
                const BindingFlags hidden = BindingFlags.NonPublic | BindingFlags.Static;
                var storeType = assembly.GetType("ESportsClub.Club.LegacyPlayerCareerStore", true);
                var careerType = assembly.GetType("ESportsClub.Club.LegacyPlayerCareer", true);
                var title = assembly.GetType("ESportsClub.Club.LegacyOpeningTitleSaves", true).GetMethod("OriginalSlot", hidden);
                var import = storeType.GetMethod("ImportOriginal", hidden);
                var discover = storeType.GetMethod("Discover", hidden);
                object[] Slots() => ((IEnumerable)discover.Invoke(null, new object[] { profile })).Cast<object>().ToArray();
                object Resume(object record)
                {
                    var store = ReadRegionalCup(record, "Store");
                    var data = InvokeRegionalCup(store, "Load");
                    return Activator.CreateInstance(careerType, BindingFlags.NonPublic | BindingFlags.Instance,
                        null, new[] { store, data }, null);
                }

                string copies = Directory.CreateDirectory(Path.Combine(profile, "OriginalCopies")).FullName;
                int converted = 0, unsupported = 0, total = 0, matchCount = 0;
                var readPreview = assembly.GetType("ESportsClub.Club.LegacyOriginalSavePreview", true).GetMethod("Read", hidden);
                bool advanced = false;
                var official = careerType.GetMethod("IsOfficialDay", hidden);
                string trade = Environment.GetEnvironmentVariable("ES2027_STORY_GOODS_COPY");
                string orders = Environment.GetEnvironmentVariable("ES2027_STORY_ORDERS_COPY");
                string invite = Environment.GetEnvironmentVariable("ES2027_STORY_INVITE_COPY");
                string phone = Environment.GetEnvironmentVariable("ES2027_STORY_PHONE_COPY");
                string queue = Environment.GetEnvironmentVariable("ES2027_STORY_QUEUE_COPY");
                string mentor = Environment.GetEnvironmentVariable("ES2027_STORY_MENTOR_COPY");
                string high = Environment.GetEnvironmentVariable("ES2027_STORY_BALLOT_HIGH_COPY");
                string low = Environment.GetEnvironmentVariable("ES2027_STORY_BALLOT_LOW_COPY");
                string nights = Environment.GetEnvironmentVariable("ES2027_STORY_LOCATIONS");
                var places = string.IsNullOrEmpty(nights) ? Array.Empty<string>() :
                    new[] { 1, 2, 7, 14, 15, 16 }.Select(id => Path.Combine(nights, $"Night{id}.savCareer")).ToArray();
                string afternoons = Environment.GetEnvironmentVariable("ES2027_STORY_AFTERNOONS");
                var noonPlaces = string.IsNullOrEmpty(afternoons) ? Array.Empty<string>() :
                    new[] { 2, 4, 5, 6, 7, 10, 11, 12, 14, 15, 16 }.Select(id => Path.Combine(afternoons, $"Noon{id}.savCareer")).ToArray();
                string feed = Environment.GetEnvironmentVariable("ES2027_STORY_SOCIAL_COPIES");
                var feedSlots = string.IsNullOrEmpty(feed) ? Array.Empty<string>() :
                    new[] { "Social", "FuturePost", "InvalidAmount", "Unknown" }
                        .Select(label => Path.Combine(feed, label + ".savCareer")).ToArray();
                string early = Environment.GetEnvironmentVariable("ES2027_STORY_BEFORE_QUALIFIER");
                string third = Environment.GetEnvironmentVariable("ES2027_STORY_THIRD_EVENING");
                var thirdSlots = string.IsNullOrEmpty(third) ? Array.Empty<string>() :
                    new[] { "April10Room", "NoonTutorial", "BeforeDialogue", "BeforeResearch" }
                        .Select(label => Path.Combine(third, label + ".savCareer")).ToArray();
                var earlySlots = string.IsNullOrEmpty(early) ? Array.Empty<string>() :
                    Enumerable.Range(11, 5).SelectMany(day => new[] { "Noon", "Evening" }
                        .Select(period => Path.Combine(early, $"April{day}{period}.savCareer"))).ToArray();
                string weekend = Environment.GetEnvironmentVariable("ES2027_STORY_FIRST_WEEKEND");
                var weekendSlots = string.IsNullOrEmpty(weekend) ? Array.Empty<string>() :
                    new[] { "April16Noon", "April16Evening", "April17Noon", "April17Evening" }
                        .Select(label => Path.Combine(weekend, label + ".savCareer")).ToArray();
                string mealCopies = Environment.GetEnvironmentVariable("ES2027_STORY_MEAL_COPIES");
                string Meal(string label) => string.IsNullOrEmpty(mealCopies) ? null : Path.Combine(mealCopies, label + ".savCareer");
                string noodles = Meal("Noodles"), diner = Meal("Diner"), invalidMeal = Meal("Invalid");
                var extra = new[] { trade, orders, invite, phone, queue, mentor, high, low, noodles, diner, invalidMeal }
                    .Where(file => !string.IsNullOrEmpty(file)).Concat(places).Concat(noonPlaces)
                    .Concat(weekendSlots).Concat(feedSlots).Concat(earlySlots).Concat(thirdSlots).ToArray();
                var originals = Directory.EnumerateFiles(fixtures, "*.savCareer").OrderBy(path => path).Concat(extra);
                foreach (string original in originals)
                {
                    int count = Slots().Length;
                    string path = Path.Combine(copies, $"Story{++total}.savCareer");
                    File.Copy(original, path);
                    byte[] before = File.ReadAllBytes(path);
                    object entry = null;
                    string identity = null;
                    Action<string, string> open = (file, signature) =>
                    {
                        identity = signature;
                        entry = import.Invoke(null, new object[] { profile, file, identity });
                    };
                    object Preview() => title.Invoke(null, new object[] { path, open });
                    object slot = Preview();
                    Require(ReadRegionalCup(slot, "Delete") == null && ReadRegionalCup(slot, "Overwrite") == null &&
                        Slots().Length == count, "Preview may not create, overwrite or delete a game.");
                    if (thirdSlots.Contains(original) && original != thirdSlots[0])
                    {
                        Require(ReadRegionalCup(slot, "Open") == null && before.SequenceEqual(File.ReadAllBytes(path)),
                            "Noon and unfinished third evening events must remain read-only.");
                        unsupported++;
                        continue;
                    }
                    if (feedSlots.Contains(original) && original != feedSlots[0])
                    {
                        Require(ReadRegionalCup(slot, "Open") == null && before.SequenceEqual(File.ReadAllBytes(path)),
                            "A future post, unknown caption or mismatched fan reward must not create a playable slot.");
                        unsupported++;
                        continue;
                    }
                    if (earlySlots.Skip(8).Contains(original))
                    {
                        Require(ReadRegionalCup(slot, "Open") == null && before.SequenceEqual(File.ReadAllBytes(path)),
                            "No free period is available on the qualifier day.");
                        unsupported++;
                        continue;
                    }
                    if (original == invalidMeal)
                    {
                        Require(ReadRegionalCup(slot, "Open") == null && before.SequenceEqual(File.ReadAllBytes(path)),
                            "A time-slot buff is not the daily restaurant bonus.");
                        unsupported++;
                        continue;
                    }
                    if (ReadRegionalCup(slot, "Open") is not UnityAction selected)
                    {
                        Require(!extra.Contains(original), "The supplied story fixture must be playable.");
                        unsupported++;
                        Require(before.SequenceEqual(File.ReadAllBytes(path)), "Unsupported story copies must remain unchanged.");
                        continue;
                    }

                    selected.Invoke();
                    var resumed = Resume(entry);
                    DateTime date = (DateTime)ReadRegionalCup(resumed, "Date");
                    Require(date == (DateTime)ReadRegionalCup(slot, "Day") && Slots().Length == count + 1 &&
                        ((IEnumerable)InvokeRegionalCup(resumed, "TeamMembers")).Cast<int>().Count() == 6,
                        "Imported story must reopen in a new slot at the original date with a full roster.");
                    if (thirdSlots.Contains(original))
                    {
                        string file = Path.Combine(profile, (string)ReadRegionalCup(ReadRegionalCup(entry, "Store"), "FileName"));
                        date = ExerciseThirdEvening(resumed, () => Resume(entry), readPreview.Invoke(null, new object[] { original }), file);
                    }
                    else if (feedSlots.Contains(original))
                    {
                        string file = Path.Combine(profile, (string)ReadRegionalCup(ReadRegionalCup(entry, "Store"), "FileName"));
                        date = ExerciseImportedFeed(resumed, () => Resume(entry), file);
                    }
                    else if (earlySlots.Contains(original))
                    {
                        string file = Path.Combine(profile, (string)ReadRegionalCup(ReadRegionalCup(entry, "Store"), "FileName"));
                        date = ExerciseBeforeQualifier(resumed, () => Resume(entry), original, file);
                    }
                    else if (weekendSlots.Contains(original))
                    {
                        string file = Path.Combine(profile, (string)ReadRegionalCup(ReadRegionalCup(entry, "Store"), "FileName"));
                        date = ExerciseFirstWeekend(resumed, () => Resume(entry), original, file);
                    }
                    else if (ReadRegionalCup(ReadRegionalCup(resumed, "Node"), "id") as string == "rest")
                    {
                        Require((bool)InvokeRegionalCup(resumed, "Advance", 0), "Resume must reach the next morning.");
                        date = date.AddDays(1);
                        advanced = true;
                    }
                    else
                    {
                        var preview = readPreview.Invoke(null, new object[] { original });
                        Require((int)ReadRegionalCup(resumed, "Money") == (long)ReadRegionalCup(preview, "Funds") &&
                            (int)ReadRegionalCup(resumed, "Stamina") == (int)ReadRegionalCup(preview, "Stamina") &&
                            (int)ReadRegionalCup(resumed, "LadderScore") == (int)ReadRegionalCup(preview, "LadderScore") &&
                            (int)ReadRegionalCup(resumed, "AvailableAbilityPoints") == (int)ReadRegionalCup(preview, "GamerPoints") &&
                            (int)InvokeRegionalCup(resumed, "SettledMemberLevel", 0) == (int)ReadRegionalCup(preview, "Level"),
                            "The original money, stamina, ladder, unspent points and level must match the new slot.");
                        ValidateImportedTeammates(resumed);
                        if (date.Month == 4 && date.Day == 28 && (int)ReadRegionalCup(preview, "ScheduleIndex") == 2 &&
                            (uint)ReadRegionalCup(preview, "SceneId") == 2)
                            ExerciseImportedApril(Resume(entry), profile);
                        bool noon = noonPlaces.Contains(original);
                        if (places.Contains(original) || noon)
                        {
                            string period = noon ? "Noon" : "Night";
                            int expected = int.Parse(Path.GetFileNameWithoutExtension(original).Substring(period.Length));
                            int Site(object state) => (int)ReadRegionalCup(ReadRegionalCup(state, "SavedFreeTimeLocation"), "id");
                            Require(Site(resumed) == expected && (bool)ReadRegionalCup(resumed, "CanVisitFreeTime") &&
                                (bool)ReadRegionalCup(resumed, "IsNoonFreeTime") == noon,
                                "Restore the original free-time period and exact room.");
                            string samples = Environment.GetEnvironmentVariable(noon ? "ES2027_STORY_NOON_SAMPLES" : "ES2027_STORY_LOCATION_SAMPLES");
                            if (!string.IsNullOrEmpty(samples))
                            {
                                string file = Path.Combine(profile, (string)ReadRegionalCup(ReadRegionalCup(entry, "Store"), "FileName"));
                                File.Copy(file, Path.Combine(Directory.CreateDirectory(samples).FullName, $"{period}{expected}.json"));
                            }
                            InvokeRegionalCup(resumed, "RememberFreeTimeLocation", noon ? 1 : 6);
                            Require(Site(resumed) == expected, "A closed scene cannot replace the current one.");
                            int destination = expected == 2 ? 7 : 2;
                            InvokeRegionalCup(resumed, "RememberFreeTimeLocation", destination);
                            Require(Site(Resume(entry)) == expected && Site(resumed) == destination &&
                                (bool)InvokeRegionalCup(resumed, "TryGiftFood", 1, 0) && Site(Resume(entry)) == destination,
                                "Browsing must not write, but the next transaction must save the new room.");
                            resumed = Resume(entry);
                            Debug.Log($"Imported free-time location {expected} -> {destination} saved and reloaded.");
                            if (noon)
                            {
                                int stamina = (int)ReadRegionalCup(resumed, "Stamina");
                                if (expected is 10 or 11 or 12)
                                {
                                    int balance = (int)ReadRegionalCup(resumed, "Money");
                                    InvokeRegionalCup(resumed, "RememberFreeTimeLocation", expected);
                                    var kind = resumed.GetType().GetNestedType("MealKind", BindingFlags.NonPublic);
                                    Require((bool)InvokeRegionalCup(resumed, "TryDine", Enum.ToObject(kind, expected - 9)),
                                        "The original meal should be available at noon.");
                                    stamina = Math.Min(90, stamina + 40);
                                    resumed = Resume(entry);
                                    Require((int)ReadRegionalCup(resumed, "Money") == balance - 50 &&
                                        (int)ReadRegionalCup(resumed, "Stamina") == stamina,
                                        "Apply the meal recovery to the imported stamina once.");
                                }
                                AdvanceToActivity(() => Resume(entry), "ThirdEveningFree");
                                resumed = Resume(entry);
                                Require((DateTime)ReadRegionalCup(resumed, "Date") == date &&
                                    (int)ReadRegionalCup(resumed, "Stamina") == stamina &&
                                    ReadRegionalCup(resumed, "SavedFreeTimeLocation") == null &&
                                    (bool)ReadRegionalCup(resumed, "CanAdvanceEveningCalendar"),
                                    "An imported afternoon cannot grant a second training session.");
                            }
                        }
                        bool dinner = original == noodles || original == diner;
                        if (dinner)
                        {
                            string file = Path.Combine(profile, (string)ReadRegionalCup(ReadRegionalCup(entry, "Store"), "FileName"));
                            ExerciseImportedMeal(() => Resume(entry), file, original == noodles ? 2 : 1, original == diner ? 2 : 1);
                            resumed = Resume(entry);
                        }
                        if (original == trade)
                        {
                            string samples = Environment.GetEnvironmentVariable("ES2027_RESEARCH_SAMPLES");
                            if (!string.IsNullOrEmpty(samples))
                            {
                                string file = Path.Combine(profile, (string)ReadRegionalCup(ReadRegionalCup(entry, "Store"), "FileName"));
                                File.Copy(file, Path.Combine(Directory.CreateDirectory(samples).FullName, "HeroResearch.json"));
                            }
                            ExerciseImportedEvening(() => Resume(entry));
                            resumed = Resume(entry);
                        }
                        if (original == orders || original == invite)
                        {
                            CheckImportedPlan(resumed);
                            Require((bool)ReadRegionalCup(resumed, "CoachAppointmentAvailable") == (original == invite),
                                "An invitation must appear only if the original coach had not already asked.");
                            if (original == invite)
                            {
                                Require((bool)InvokeRegionalCup(resumed, "TryAnswerCoachAppointment", true),
                                    "The pending appointment must accept a reply.");
                                resumed = Resume(entry);
                                Require(!(bool)ReadRegionalCup(resumed, "CoachAppointmentAvailable") &&
                                    !(bool)InvokeRegionalCup(resumed, "TryAnswerCoachAppointment", false),
                                    "A reply may not repeat when reopening.");
                            }
                        }
                        Require((bool)InvokeRegionalCup(resumed, "TryAdvanceEveningCalendar") &&
                            (bool)InvokeRegionalCup(Resume(entry), "TryContinueCareerCalendarTransition"),
                            "A saved evening must reopen and advance to the next day.");
                        date = date.AddDays(1);
                        if (places.Contains(original))
                            Require(ReadRegionalCup(Resume(entry), "SavedFreeTimeLocation") == null,
                                "Yesterday's room cannot override a new day.");
                        if (original == orders || original == invite)
                            CheckImportedPlan(Resume(entry));
                        int day = (int)ReadRegionalCup(Resume(entry), "CareerDayOffset");
                        if ((bool)official.Invoke(null, new object[] { day }))
                        {
                            string file = Path.Combine(profile, (string)ReadRegionalCup(ReadRegionalCup(entry, "Store"), "FileName"));
                            LegacyPlayerCareerLiveValidation.VerifyImportedMatch(file, date);
                            matchCount++;
                        }
                        else if (dinner)
                        {
                            string file = Path.Combine(profile, (string)ReadRegionalCup(ReadRegionalCup(entry, "Store"), "FileName"));
                            AdvanceToActivity(() => Resume(entry), "ThirdEveningFree");
                            ExerciseImportedMeal(() => Resume(entry), file, 1, 1);
                        }
                        else if (original == trade)
                            ExerciseImportedWeekend(() => Resume(entry));
                        else if (original == high || original == low)
                        {
                            string file = Path.Combine(profile, (string)ReadRegionalCup(ReadRegionalCup(entry, "Store"), "FileName"));
                            ExerciseBallot(() => Resume(entry), file, original == high);
                        }
                        else if (original == mentor)
                        {
                            string file = Path.Combine(profile, (string)ReadRegionalCup(ReadRegionalCup(entry, "Store"), "FileName"));
                            date = ExerciseMentorTraining(() => Resume(entry), file);
                        }
                        else if (original == phone || original == queue)
                        {
                            string file = Path.Combine(profile, (string)ReadRegionalCup(ReadRegionalCup(entry, "Store"), "FileName"));
                            ExerciseImportedPhone(() => Resume(entry), original == queue, file);
                        }
                    }
                    string fileName = (string)ReadRegionalCup(ReadRegionalCup(entry, "Store"), "FileName");
                    byte[] progress = File.ReadAllBytes(Path.Combine(profile, fileName));
                    selected.Invoke();
                    Require(Slots().Length == count + 1 && (DateTime)ReadRegionalCup(Resume(entry), "Date") == date &&
                        progress.SequenceEqual(File.ReadAllBytes(Path.Combine(profile, fileName))) &&
                        before.SequenceEqual(File.ReadAllBytes(path)) && before.SequenceEqual(File.ReadAllBytes(original)),
                        "Repeat import must preserve the new progress and the input bytes.");

                    // Corrupt only this test's disposable copy, never the supplied fixture.
                    File.WriteAllBytes(path, before.Take(before.Length - 1).ToArray());
                    Require(ReadRegionalCup(Preview(), "Open") == null, "A truncated story cannot be imported.");
                    bool rejected = false;
                    try { selected.Invoke(); }
                    catch (TargetInvocationException error) when (error.InnerException is InvalidDataException) { rejected = true; }
                    Require(rejected && Slots().Length == count + 1 && progress.SequenceEqual(File.ReadAllBytes(Path.Combine(profile, fileName))),
                        "A stale confirmation must not overwrite a good slot after its source changes.");
                    converted++;
                }
                Require(advanced && converted > 0, "No original opening copy survived import, reload and advance.");
                Debug.Log($"Original story import passed: {converted} resumed, {unsupported} unsupported, {total} copies, {matchCount} live fixtures.");
            }
            finally
            {
                Directory.Delete(profile, true);
            }
        }
    }
}
