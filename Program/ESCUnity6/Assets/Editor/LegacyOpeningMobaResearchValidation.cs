using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningMobaResearchValidation
    {
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        public static void Run()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("Research Validation", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, identity, 17729, 1729);
            league.SelectLeague(config.LeagueId);
            league.ConfirmTeam();
            var starter = Roster(league)[0];
            int memberId = starter.Id;
            int initialSkills = starter.Draft.Development.Skills.Count;
            var champions = Entries(Read(league, "DevelopmentRules"), "Champions")
                .OrderByDescending(hero => Field<int>(hero, "Id")).ToArray();
            int target = champions.Select(hero => Field<int>(hero, "Id")).First(id =>
                starter.Draft.Development.Skills.All(skill => skill.HeroId != id));
            object model = Read(league, "MobaResearch");
            object diplomacy = Read(league, "Communication");
            string skillType = ((IEnumerable)Invoke(model, "SkillTypes", target)).Cast<string>().First();

            var start = league.OpeningDate;
            Require(!(bool)Invoke(model, "TryStart", memberId, target, skillType, 1, start, null),
                "An unaffordable research attempt leaves the ledger untouched.");
            Require(!(bool)Invoke(model, "TryStart", memberId, -1, "MeleeAttack", 4, start, null),
                "A role-wide skill is capped at three stars.");
            object invitation = null;
            for (int offset = 0; offset < 10 && invitation == null; offset++)
            {
                start = start.AddDays(1);
                invitation = ((IEnumerable)Invoke(diplomacy, "AdvanceThrough", start)).Cast<object>()
                    .FirstOrDefault(offer => Read(offer, "Kind").ToString() == "Training");
            }
            Require(invitation != null, "A real weekly joint training invitation was generated.");
            var selectionType = diplomacy.GetType().GetNestedType("TrainingSelection", BindingFlags.NonPublic);
            var selection = Activator.CreateInstance(selectionType, Instance, null,
                new object[] { memberId, new[] { target } }, null);
            var selections = Array.CreateInstance(selectionType, 1);
            selections.SetValue(selection, 0);
            Require((bool)Invoke(diplomacy, "TryAcceptTraining", Read<int>(invitation, "Id"), start, 7, selections, null),
                "Joint training enrolls the selected starter on the actual target hero.");
            start = start.AddDays(7);
            Invoke(diplomacy, "AdvanceThrough", start);
            int earned = Understanding(league, memberId, target);
            Require(earned >= 10, "Actual joint training supplies the research balance.");

            int coachId = league.Coach.Value.Staff.Id;
            Require(!(bool)Invoke(model, "TryStartWithCoach", memberId, target, skillType, 1, start, int.MaxValue, null) &&
                Understanding(league, memberId, target) == earned,
                "An unavailable selected coach cannot consume understanding.");
            Require((bool)Invoke(model, "TryStartWithCoach", memberId, target, skillType, 1, start, coachId, null) &&
                Understanding(league, memberId, target) == earned - 10,
                "Starting consumes 10 actual hero understanding once.");
            Require(!(bool)Invoke(model, "TryStart", memberId, target, skillType, 1, start, null) &&
                Understanding(league, memberId, target) == earned - 10,
                "The same player cannot duplicate an active project.");
            league = Reload(league, start);
            model = Read(league, "MobaResearch");
            object project = Entries(model, "Projects").Single();
            DateTime due = start.AddDays(3);
            Require(Read<DateTime>(project, "DueOn") == due && Read(project, "Status").ToString() == "Running" &&
                Read<int>(project, "CoachId") == coachId &&
                Understanding(league, memberId, target) == earned - 10,
                "Career save preserves paid project, scheduled finish and actual understanding.");
            Invoke(model, "AdvanceThrough", due.AddDays(-1));
            Require(!Read<bool>(model, "HasPending") && Own(league, memberId).Draft.Development.Skills.Count == initialSkills,
                "No premature unlock or compulsory mail.");
            Invoke(model, "AdvanceThrough", due);
            Require(Read<bool>(model, "HasPending") && Read<int>(model, "UnreadCount") == 1,
                "The due project creates exactly one actionable research report.");
            Invoke(model, "MarkRead", 1);
            Require(Read<bool>(model, "HasPending") && Read<int>(model, "UnreadCount") == 0,
                "Reading the result does not automatically claim it.");

            while (!string.IsNullOrEmpty((string)Invoke(model, "LearnBlocker", 1)))
            {
                var current = Own(league, memberId);
                Require(current.Draft.Development.Skills.Count > 0 &&
                    (bool)Invoke(model, "TryForget", memberId, current.Draft.Development.Skills.Count - 1),
                    "Forgetting an existing skill should release original skill capacity.");
            }
            ValidateParkedLearning(Reload(league, due), due, memberId, target,
                champions.Select(hero => Field<int>(hero, "Id")).ToArray());
            int PoolLevel(bool includeHidden)
            {
                var pool = (IEnumerable)Invoke(Read(league, "DevelopmentRules"), "GetHeroPool",
                    Own(league, memberId).Draft.Development, includeHidden);
                var entry = pool.Cast<object>().Single(row => Field<int>(Field<object>(row, "Item1"), "Id") == target);
                return Field<int>(entry, "Item2");
            }
            int publicLevel = PoolLevel(false);
            int actualLevel = PoolLevel(true);
            Require((bool)Invoke(model, "TryLearn", 1, null) && !(bool)Invoke(model, "TryLearn", 1, null) &&
                !Read<bool>(model, "HasPending"), "Learning once appends a genuine skill and resolves the report.");
            var studied = Own(league, memberId).Draft.Development.Skills.Last();
            Require(studied.HeroId == target && studied.Stars == 1 && studied.Type == skillType && studied.HiddenUses == 5,
                "The club learns a valid hero-specific effect with the original concealment count.");
            Require(PoolLevel(false) == publicLevel && PoolLevel(true) == Math.Max(actualLevel, studied.Stars),
                "Opponent BP filters must omit a newly concealed skill while the owner retains its mastery.");
            league = Reload(league, due);
            model = Read(league, "MobaResearch");
            Require(Own(league, memberId).Draft.Development.Skills.Last().EffectId == studied.EffectId,
                "Learned skill and BP order survive the full career checkpoint.");

            var first = Enumerable.Range(1, 30).Select(offset => league.GetDuePlayerFixture(due.AddDays(offset), _ => false))
                .First(fixture => fixture != null).Date;
            var draft = league.CreateDueMobaDraft(first, _ => false);
            draft.SetMode(LegacyOpeningMobaTactics.BanPickMode.Hand);
            var available = champions.Select(hero => Field<int>(hero, "Id")).ToArray();
            var drafting = new System.Random(1729);
            while (!draft.IsComplete)
            {
                if (draft.RequiresPlayerChoice)
                    draft.ChooseHero(draft.CurrentTurn.Value.StarterPosition == 0 ? target :
                        available.First(id => id != target && (bool)Invoke(draft, "IsAvailable", id)));
                else
                    draft.AdvanceAutomatic(drafting);
            }
            int skill = Own(league, memberId).Draft.Development.Skills.Count;
            draft.SetPlayerSkill(0, skill);
            var input = draft.CreateMatchInput(1729);
            Require(input.Player.Starters[0].HeroId == target && input.Player.Starters[0].ActiveSkillEffectId == studied.EffectId,
                "The real BP selects the learned effect in native match input.");

            int beforeMatch = Understanding(league, memberId, target);
            LegacyOpeningMobaMatchRunResult? finish = null;
            var match = LegacyMobaNativeRunner.Run(input, result => finish = result);
            while (match.MoveNext()) { }
            Require(finish.HasValue && league.TryRecordMobaResult(input, finish.Value.Clock, finish.Value.Player,
                finish.Value.Opponent, finish.Value.Statistics), "Native match completed and posted true statistics.");
            int settled = Understanding(league, memberId, target);
            Require(settled > beforeMatch && Own(league, memberId).Draft.Development.Skills.Last().HiddenUses == 4,
                "A recorded game awards authentic understanding and consumes one concealment use.");
            Require(!league.TryRecordMobaResult(input, finish.Value.Clock, finish.Value.Player, finish.Value.Opponent,
                finish.Value.Statistics) && Understanding(league, memberId, target) == settled,
                "Retrying a settled game cannot award understanding twice.");
            league = Reload(league, first.Date);
            model = Read(league, "MobaResearch");
            Require(Understanding(league, memberId, target) == settled &&
                Own(league, memberId).Draft.Development.Skills.Last().HiddenUses == 4 &&
                (bool)Invoke(model, "TryForget", memberId, skill - 1),
                "After full reload the player can forget the deployed skill.");
            Require(Own(league, memberId).Draft.Development.Skills.All(item => item.HeroId != target) &&
                Understanding(league, memberId, target) == settled, "Forgetting does not regenerate spent understanding.");

            Debug.Log($"Original MOBA research validation passed. Target {target}, effect {studied.EffectId}, genuine game awarded {settled - beforeMatch} understanding.");
        }

        private static void ValidateParkedLearning(LegacyOpeningLeague league, DateTime due, int memberId,
            int target, int[] heroes)
        {
            // With research mail disabled the ready project remains claimable in Training.
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.PlayerResearch, false);
            var model = Read(league, "MobaResearch");
            var day = Enumerable.Range(1, 30).Select(offset => due.AddDays(offset))
                .First(date => league.GetDuePlayerFixture(date, _ => false) != null);
            var draft = league.CreateDueMobaDraft(day, _ => false);
            draft.SetMode(LegacyOpeningMobaTactics.BanPickMode.Hand);
            var random = new System.Random(1729);
            while (!draft.IsComplete)
            {
                if (draft.RequiresPlayerChoice)
                    draft.ChooseHero(draft.CurrentTurn.Value.StarterPosition == 0 ? target :
                        heroes.First(id => id != target && (bool)Invoke(draft, "IsAvailable", id)));
                else
                    draft.AdvanceAutomatic(random);
            }
            typeof(LegacyOpeningLeague).GetProperty("PreparedMobaDraft", Instance).SetValue(league, draft);
            while (draft.PlayerPicks[0].Value.SkillIndex > 0)
            {
                int index = draft.PlayerPicks[0].Value.SkillIndex;
                int count = Own(league, memberId).Draft.Development.Skills.Count;
                Require((bool)Invoke(model, "TryForget", memberId, index - 1) &&
                    Own(league, memberId).Draft.Development.Skills.Count == count - 1,
                    "Forgetting must remove one skill and resolve the next eligible pick.");
            }
            Require((bool)Invoke(model, "TryLearn", 1, null), "Claim the previously completed research.");
            var learned = Own(league, memberId).Draft.Development.Skills;
            var selected = draft.PlayerPicks[0].Value;
            Require(selected.SkillIndex == learned.Count && selected.SkillEffectId == learned.Last().EffectId &&
                draft.CreateMatchInput(1729).Player.Starters[0].SelectedSkillEffectId == selected.SkillEffectId,
                "A new first applicable skill must populate the empty pick without another BP.");
            var saved = Invoke(draft, "CaptureCompleted");
            var restored = Reload(league, day);
            var reopened = (LegacyOpeningMobaDraft)typeof(LegacyOpeningMobaDraft)
                .GetMethod("RestoreCompleted", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, new object[] { restored, day, JsonUtility.FromJson(JsonUtility.ToJson(saved), saved.GetType()) });
            Require(reopened.PlayerPicks.SequenceEqual(draft.PlayerPicks), "Resume the exact updated picks after learning.");
        }

        internal static IEnumerator RunUi()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("Research UI Validation", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, identity, 17729, 1729);
            league.SelectLeague(config.LeagueId);
            league.ConfirmTeam();
            league.WelcomeMail.MarkRead();
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Communication_Trade, false);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Communication_Train, false);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.QuickTrainingEnd, false);
            int memberId = Roster(league)[0].Id;
            object communication = Read(league, "Communication");
            object invitation = null;
            DateTime day = league.OpeningDate;
            for (int offset = 0; offset < 10 && invitation == null; offset++)
            {
                day = day.AddDays(1);
                invitation = ((IEnumerable)Invoke(communication, "AdvanceThrough", day)).Cast<object>()
                    .FirstOrDefault(offer => Read(offer, "Kind").ToString() == "Training");
            }
            Require(invitation != null, "A real joint training invitation is required.");
            var selectionType = communication.GetType().GetNestedType("TrainingSelection", BindingFlags.NonPublic);
            var selection = Activator.CreateInstance(selectionType, Instance, null,
                new object[] { memberId, new[] { -1 } }, null);
            var selections = Array.CreateInstance(selectionType, 1);
            selections.SetValue(selection, 0);
            Require((bool)Invoke(communication, "TryAcceptTraining", Read<int>(invitation, "Id"), day, 3, selections, null),
                "The applicant must be able to join the real training invitation.");
            day = day.AddDays(3);
            Invoke(communication, "AdvanceThrough", day);
            if (league.GetDuePlayerFixture(day.AddDays(2), _ => false) != null)
                day = day.AddDays(1);

            var host = UnityEngine.Object.FindFirstObjectByType<LegacyOpeningPreview>();
            const string language = "ESC2027.Language";
            bool existed = PlayerPrefs.HasKey(language);
            int previous = PlayerPrefs.GetInt(language);
            var home = UnityEngine.Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), host.transform, false);
            try
            {
                PlayerPrefs.SetInt(language, 0);
                void Click(string objectName)
                {
                    var button = home.GetComponentsInChildren<UnityEngine.UI.Button>().SingleOrDefault(item => item.name == objectName);
                    Require(button != null && button.IsInteractable(), $"The game's UI must provide {objectName}.");
                    button.onClick.Invoke();
                }

                Invoke(home, "Show", league, day);
                var trainingNav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(item => item.name == "training");
                Field<UnityEngine.UI.Button>(trainingNav, "button").onClick.Invoke();
                var coach = league.Coach.Value.Staff;
                void ChooseCoach(bool english)
                {
                    var card = home.GetComponentsInChildren<UnityEngine.UI.Button>().Single(item => item.name == "MOBA Research Coach 0");
                    var start = home.GetComponentsInChildren<UnityEngine.UI.Button>().Single(item => item.name == "Start MOBA Research");
                    var marker = card.transform.Find("Select").GetComponent<UnityEngine.UI.Image>();
                    string TextOf(string name) => home.GetComponentsInChildren<UnityEngine.UI.Text>().Single(item => item.name == name).text;
                    int balance = Understanding(league, memberId, -1);
                    Require(card.image.sprite != null && marker.sprite != null && !marker.gameObject.activeSelf &&
                        TextOf("Coach Name") == coach.Name && !start.IsInteractable() &&
                        TextOf("MOBA Research Feedback") == (english ? "Select a coach." : "请选择指导教练。"),
                        "Even a single coach must be explicitly selected after opening the form.");
                    Click(card.name);
                    Require(marker.gameObject.activeInHierarchy && start.IsInteractable() &&
                        TextOf("Research Cost And Duration").EndsWith(coach.Name) &&
                        Understanding(league, memberId, -1) == balance && !Entries(Read(league, "MobaResearch"), "Projects").Any(),
                        "Choosing a coach previews the assignment without spending knowledge.");
                }
                string Label(string name) => home.GetComponentsInChildren<UnityEngine.UI.Text>().Single(item => item.name == name).text;
                int available = (int)Invoke(communication, "HeroUnderstanding", memberId, -1);
                PlayerPrefs.SetInt(language, 1);
                Click("Open MOBA Skill Research");
                Click("Review Research");
                Require(home.GetComponentsInChildren<UnityEngine.UI.Button>().Single(button => button.name == "Research Type 0")
                    .GetComponentInChildren<UnityEngine.UI.Text>().text == "Melee" &&
                    Label("Research Title") == "MOBA skill research" &&
                    Label("Research Cost And Duration").Contains($"Fighter\nKnowledge {available}") &&
                    Label("MOBA Research Feedback") == "Select a skill type.",
                    "Opening research in English must show the selected role and its training balance.");
                Click("Research Type 0");
                ChooseCoach(true);
                Click("Close MOBA Research");
                PlayerPrefs.SetInt(language, 0);
                Click("Open MOBA Skill Research");
                Click("Review Research");
                Require(home.GetComponentsInChildren<UnityEngine.UI.Button>().Single(button => button.name == "Research Type 0")
                    .GetComponentInChildren<UnityEngine.UI.Text>().text == "近身" &&
                    Label("Research Title") == "MOBA 技巧研发" &&
                    Label("Research Cost And Duration").Contains($"战士类\n{available} 理解可用") &&
                    Label("MOBA Research Feedback") == "请选择技巧类型。",
                    "Returning to Chinese must retain the same balance and restore the selection prompt.");
                Click("Close MOBA Research");
                Click("Open MOBA Skill Research");
                Click("Review Research");
                Click("Research Target 0");
                Click("Research Type 0");
                ChooseCoach(false);
                Click("Start MOBA Research");
                object model = Read(league, "MobaResearch");
                var project = Entries(model, "Projects").Single();
                DateTime due = Read<DateTime>(project, "DueOn");
                var saved = Entries(Read(Reload(league, day), "MobaResearch"), "Projects").Single();
                Require(Read(project, "Status").ToString() == "Running" && Read<int>(saved, "CoachId") == coach.Id &&
                    Read<string>(saved, "CoachName") == coach.Name && Read<DateTime>(saved, "DueOn") == due &&
                    !home.GetComponentsInChildren<UnityEngine.UI.Button>().Any(item => item.name == "MOBA Research Coach 0"),
                    "Results hide the picker and the project keeps its coach and deadline after reload.");
                Click("Close MOBA Research");
                Click("Close Club Training");

                Invoke(home, "Show", league, due.AddDays(-1));
                Field<UnityEngine.UI.Button>(home, "continueButton").onClick.Invoke();
                double timeout = Time.realtimeSinceStartupAsDouble + 15;
                while (Read<DateTime>(home, "CurrentDate") < due && Time.realtimeSinceStartupAsDouble < timeout)
                    yield return null;
                yield return null;
                Require(Read<DateTime>(home, "CurrentDate") == due && Read<bool>(model, "HasPending"),
                    "The original calendar must pause on the completed research report.");
                var mailbox = Field<LegacyOpeningMailbox>(home, "mailbox");
                var playerCategory = (int)typeof(LegacyOpeningMailbox).GetField("PlayerCategory",
                    BindingFlags.Static | BindingFlags.NonPublic).GetRawConstantValue();
                Field<UnityEngine.UI.Dropdown>(mailbox, "category").value = playerCategory;
                yield return null;
                Click("View MOBA Research From Mail");
                Click("Review Research Project " + Read<int>(project, "Id"));
                string ResearchText(string name) => home.GetComponentsInChildren<UnityEngine.UI.Text>()
                    .Single(item => item.name == name).text;
                var settings = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyTitleGameSettings");
                var formatted = (string)settings.GetMethod("FormatDate", BindingFlags.Static | BindingFlags.NonPublic)
                    .Invoke(null, new object[] { due, false });
                Require(ResearchText("Research Project Details").Contains(formatted) &&
                    ResearchText("Research Project Details").Contains("100%"), "Check due date and concealment before learning.");

                var blocker = (string)Invoke(model, "LearnBlocker", Read<int>(project, "Id"));
                if (blocker.Length != 0)
                {
                    Click("Mastered Skill 0");
                    Click("Forget MOBA Skill");
                    Click("Forget MOBA Skill");
                }
                Click("Learn MOBA Research");
                Require(Read(project, "Status").ToString() == "Learned" && !Read<bool>(model, "HasPending") &&
                    ResearchText("MOBA Research Feedback").Contains("100%") &&
                    !home.GetComponentsInChildren<UnityEngine.UI.Button>().Any(item => item.name == "Equip Research Skill"),
                    "The mail opens its completed project and learning clears the date gate.");
                Click("Close MOBA Research");
                Click("Close Mailbox");
                Debug.Log("Original MOBA research Home and completion mail UI passed.");
            }
            finally
            {
                if (existed)
                    PlayerPrefs.SetInt(language, previous);
                else
                    PlayerPrefs.DeleteKey(language);
                UnityEngine.Object.DestroyImmediate(home.gameObject);
            }
        }

        private static LegacyOpeningLeague Reload(LegacyOpeningLeague league, DateTime day)
        {
            var save = Invoke(league, "CaptureCheckpoint", day);
            var row = JsonUtility.FromJson(JsonUtility.ToJson(save), save.GetType());
            var (restored, date) = ((LegacyOpeningLeague, DateTime))Invoke(row, "Restore");
            Require(date == day, "Checkpoint restores the actual career date.");
            return restored;
        }

        private static int Understanding(LegacyOpeningLeague league, int member, int target) =>
            (int)Invoke(Read(league, "Communication"), "HeroUnderstanding", member, target);
        private static LegacyOpeningLeague.LeagueMember[] Roster(LegacyOpeningLeague league) =>
            Entries(league, "AllPlayerMembers").Cast<LegacyOpeningLeague.LeagueMember>().ToArray();
        private static LegacyOpeningLeague.LeagueMember Own(LegacyOpeningLeague league, int id) =>
            Roster(league).Single(member => member.Id == id);
        private static object[] Entries(object target, string name) => ((IEnumerable)Read(target, name)).Cast<object>().ToArray();
        private static object Read(object target, string name) => target.GetType().GetProperty(name, Instance).GetValue(target);
        private static T Read<T>(object target, string name) => (T)Read(target, name);
        private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Instance).GetValue(target);
        private static object Invoke(object target, string name, params object[] arguments) =>
            target.GetType().GetMethods(Instance).Single(method => method.Name == name &&
                method.GetParameters().Length == arguments.Length && method.GetParameters().Select((parameter, index) =>
                    arguments[index] == null || parameter.ParameterType.IsInstanceOfType(arguments[index])).All(matches => matches))
                .Invoke(target, arguments);

        private static void Require(bool result, string message)
        {
            if (!result)
                throw new InvalidOperationException(message);
        }
    }
}
