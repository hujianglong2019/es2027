using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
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
                var extra = new[] { trade, orders, invite, phone, queue }.Where(file => !string.IsNullOrEmpty(file)).ToArray();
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
                    if (ReadRegionalCup(ReadRegionalCup(resumed, "Node"), "id") as string == "rest")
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
                        if (original == trade)
                        {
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
                        if (original == orders || original == invite)
                            CheckImportedPlan(Resume(entry));
                        int day = (int)ReadRegionalCup(Resume(entry), "CareerDayOffset");
                        if ((bool)official.Invoke(null, new object[] { day }))
                        {
                            string file = Path.Combine(profile, (string)ReadRegionalCup(ReadRegionalCup(entry, "Store"), "FileName"));
                            LegacyPlayerCareerLiveValidation.VerifyImportedMatch(file, date);
                            matchCount++;
                        }
                        else if (original == trade)
                            ExerciseImportedWeekend(() => Resume(entry));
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
