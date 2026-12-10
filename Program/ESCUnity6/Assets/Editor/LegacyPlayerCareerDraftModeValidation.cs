using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    [InitializeOnLoad]
    public static class LegacyPlayerCareerDraftModeValidation
    {
        private const string Pending = "ES2027.ValidateCareerDraftModes";
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;
        private static readonly Assembly Gameplay = typeof(LegacyOpeningLeague).Assembly;
        private static readonly Type Career = Gameplay.GetType("ESportsClub.Club.LegacyPlayerCareer", true);
        private static IEnumerator validation;

        static LegacyPlayerCareerDraftModeValidation() => EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Pending, false))
            {
                validation = Validate();
                EditorApplication.update += Step;
            }
            else if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Pending, false))
            {
                SessionState.EraseBool(Pending);
                if (Application.isBatchMode)
                    EditorApplication.Exit(SessionState.GetBool(Pending + ".Failed", false) ? 1 : 0);
            }
        };

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/LegacyOpeningLeaguePreview.unity");
            SessionState.SetBool(Pending, true);
            SessionState.SetBool(Pending + ".Failed", false);
            EditorApplication.EnterPlaymode();
        }

        private static void Step()
        {
            try
            {
                if (validation.MoveNext())
                    return;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                SessionState.SetBool(Pending + ".Failed", true);
            }
            EditorApplication.update -= Step;
            EditorApplication.ExitPlaymode();
        }

        private static IEnumerator Validate()
        {
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            string directory = Path.Combine(Path.GetTempPath(), "es2027-career-bp-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            string path = null;
            var random = UnityEngine.Random.state;
            try
            {
                path = BuildEveningSave(directory);
                string evening = File.ReadAllText(path);
                Call(host, "EnableCareerMenu", directory);
                Call(host, "OpenPlayerCareer");
                object view = Field(host, "playerCareer");
                Click("Continue Player Career");

                const int trainedHero = 28;
                var studied = LearnTechnique(Model(), trainedHero);
                OpenDraft(103, "Hand");
                UnityEngine.Random.InitState(7729);
                Click("Skip Player Career Draft Tutorial");
                double pause = Time.realtimeSinceStartupAsDouble + .4;
                while (Time.realtimeSinceStartupAsDouble < pause)
                    yield return null;
                Require(Turn() == 0 && (bool)Read(Model(), "PracticeDraftNeedsInput") &&
                    !(bool)Call(Model(), "AdvancePracticeDraft"),
                    "The first real hand turn must wait for a blue action and reject auto-completion.");
                Click("Open Player Career Manual Draft Heroes");
                Require(!Button("Lock Player Career Draft Hero").IsInteractable(),
                    "Confirm must be unavailable until a hero is chosen.");
                Click("Select Player Career Manual Draft Hero 30");
                Require(Turn() == 0 && Button("Lock Player Career Draft Hero").IsInteractable(),
                    "A highlighted hero must not consume the ban until explicitly locked.");
                Click("Cancel Player Career Manual Draft Hero");
                Require(Turn() == 0 && Decisions().Length == 0, "Closing the chooser must discard the unconfirmed choice.");
                Lock(30);
                var nextTurn = Until(() => Turn() == 2, "The first red ban must advance itself.");
                while (nextTurn.MoveNext())
                    yield return null;
                string checkpoint = File.ReadAllText(path);
                Call(view, "Show");
                Click("Continue Player Career");
                Require(checkpoint == File.ReadAllText(path) && Turn() == 2 && Hero(Decisions()[0]) == 30 &&
                    (bool)Read(Model(), "PracticeDraftNeedsInput"),
                    "Reopening the career must exactly restore the locked blue ban and preceding AI turn.");
                Click("Open Player Career Manual Draft Heroes");
                Require(!Button("Select Player Career Manual Draft Hero 30").IsInteractable() &&
                    !(bool)Call(Model(), "TryLockPracticeHero", 30), "A previously locked hero must stay unavailable after reload.");
                Click("Cancel Player Career Manual Draft Hero");

                var chosenByPlayer = new List<(int Turn, int Hero)> { (0, 30) };
                while (Turn() < 16)
                {
                    nextTurn = Until(() => Turn() == 16 || (bool)Read(Model(), "PracticeDraftNeedsInput"),
                        "An AI-only turn failed to reach the next manual action.");
                    while (nextTurn.MoveNext())
                        yield return null;
                    if (Turn() == 16)
                        break;
                    int turn = Turn();
                    int latest = 0;
                    if (turn == 6)
                    {
                        var role = Call(Model(), "RoleFor", 0, 0);
                        latest = ((IEnumerable)Field(role, "skills")).Cast<object>()
                            .Select(skill => (int)Field(skill, "hero"))
                            .FirstOrDefault(id => id > 0 && (bool)Call(Model(), "CanLockPracticeHero", id));
                    }
                    if (turn == 14)
                    {
                        Require((bool)Call(Model(), "CanLockPracticeHero", trainedHero),
                            $"The draft must leave researched hero {trainedHero} available. Used: {string.Join(",", Decisions().Select(Hero))}.");
                        latest = trainedHero;
                    }
                    if (latest == 0)
                        latest = Enumerable.Range(1, 30).Reverse().First(id => id != trainedHero &&
                            (bool)Call(Model(), "CanLockPracticeHero", id));
                    chosenByPlayer.Add((turn, latest));
                    Lock(latest);
                }
                var hand = Decisions();
                VerifyBoard(hand);
                Require(chosenByPlayer.Count == 8 && chosenByPlayer.All(lockChoice =>
                    (int)Read(hand[lockChoice.Turn], "Side") == 0 && Hero(hand[lockChoice.Turn]) == lockChoice.Hero),
                    "Every original blue ban and pick must be exactly the user's confirmed hero.");
                RefuseCorruptedManualSave(path);
                Click("Player Career Preparation Tab BP");
                var skills = host.GetComponentsInChildren<Button>().First(button =>
                    button.name.StartsWith("Change Player Career Draft Skill ", StringComparison.Ordinal));
                Click(skills.name);
                Require(host.GetComponentsInChildren<Button>().Any(button =>
                    button.name.StartsWith("Choose Player Career Draft Skill ", StringComparison.Ordinal)),
                    "The original BP review must expose the locked hero's genuinely owned skills.");
                Click("Close Player Career Draft Skills");
                Debug.Log("Evening manual BP verified by mouse: eight blue locks, eight AI actions, uniqueness and mid-draft reload.");
                Click("Change Player Career Draft Skill 4");
                Click($"Select Player Career Learned Skill {studied.Index}");
                Click("Equip Selected Player Career Skill");
                Require((int)Field(Call(Model(), "PracticeMatchSkill", 0, 4), "index") == studied.Index,
                    "Equipping the learned technique in the original management view must return to the BP review with it selected.");
                string equipped = File.ReadAllText(path);
                Call(view, "Show");
                Click("Continue Player Career");
                Require(equipped == File.ReadAllText(path) &&
                    (int)Field(Call(Model(), "PracticeMatchSkill", 0, 4), "index") == studied.Index,
                    "Reloading the completed BP must retain the exact selected learned skill.");
                for (int page = 0; page < 2; page++)
                {
                    Click("Continue Player Career Preparation");
                    yield return null;
                }
                Click("Start Player Career Practice Match");
                Call(view, "AdvancePracticeMatch", 4f);
                var practiceMatch = Field(view, "practiceMatch");
                Require(practiceMatch != null, "The original start button must launch the native evening match.");
                var input = (LegacyOpeningMobaMatchInput)Read(practiceMatch, "Input");
                var starter = input.Player.Starters.Single(player => player.MemberId == 0);
                Require(starter.HeroId == trainedHero && starter.SkillIndex == studied.Index &&
                    starter.ActiveSkillEffectId == studied.Effect,
                    "The actual native kickoff must use the equipped learned skill's real hero, index and effect.");
                VerifyLearnedBoard(practiceMatch, studied.Attack, studied.Effect);
                Debug.Log($"Evening BP research verified: hero {trainedHero}, learned slot {studied.Index}, original attack {studied.Attack}, effect {studied.Effect} reached a real chess board.");


                Call(view, "Show");
                File.WriteAllText(path, evening);
                Call(view, "Show");
                Click("Continue Player Career");
                OpenDraft(102, "CustomAuto", beforeDraft: () =>
                {
                    Click("Edit Player Career Ban Priorities");
                    foreach (int id in new[] { 30, 29, 28 })
                        Click($"Select Player Career Draft Hero {id}");
                    Click("Confirm Player Career Hero Priorities");
                    Click("Edit Player Career Pick Priorities 0");
                    foreach (int id in new[] { 30, 1, 2, 3, 4, 5 })
                        Click($"Select Player Career Draft Hero {id}");
                    Click("Confirm Player Career Hero Priorities");
                });
                Click("Skip Player Career Draft Tutorial");
                nextTurn = Until(() => Turn() == 16, "The custom draft must finish without manual input.", 8);
                while (nextTurn.MoveNext())
                    yield return null;
                var custom = Decisions();
                VerifyBoard(custom);
                for (int index = 0; index < 6; index += 2)
                {
                    int firstAvailable = new[] { 30, 29, 28 }.FirstOrDefault(id => custom.Take(index).All(ban => Hero(ban) != id));
                    Require(firstAvailable == 0 || Hero(custom[index]) == firstAvailable,
                        "Custom mode must use the first open blue ban preference.");
                }
                Require(Hero(custom[6]) == new[] { 30, 1, 2, 3, 4, 5 }.First(id => custom.Take(6).All(ban => Hero(ban) != id)),
                    "Custom mode must pass over an already banned favorite and select the first available priority.");
                checkpoint = File.ReadAllText(path);
                Call(view, "Show");
                Click("Continue Player Career");
                Require(checkpoint == File.ReadAllText(path) && Decisions().Select(Hero).SequenceEqual(custom.Select(Hero)),
                    "A completed custom draft must restore its exact priorities and picks.");
                Debug.Log("Evening custom BP verified by mouse: authored blue priority lists, occupied-hero fallback, unique picks and persisted review.");
            }
            finally
            {
                UnityEngine.Random.state = random;
                if (path != null)
                {
                    File.Delete(path);
                    File.Delete(path + ".lock");
                }
                Directory.Delete(directory);
            }

            object Model() => Field(Field(host, "playerCareer"), "career");
            int Turn() => (int)Read(Model(), "PracticeDraftTurn");
            object[] Decisions() => ((IEnumerable)Read(Model(), "PracticeDraftDecisions")).Cast<object>().ToArray();
            Button Button(string name) => host.GetComponentsInChildren<Button>().Single(button => button.name == name);
            void Click(string name)
            {
                var button = Button(name);
                Require(button.IsInteractable(), $"The player could not use {name}.");
                ExecuteEvents.Execute(button.gameObject, new PointerEventData(EventSystem.current)
                    { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
            }
            void Lock(int hero)
            {
                Click("Open Player Career Manual Draft Heroes");
                Click($"Select Player Career Manual Draft Hero {hero}");
                Click("Lock Player Career Draft Hero");
            }
            void OpenDraft(int team, string mode, Action beforeDraft = null)
            {
                Click("Open Player Career Evening Coach");
                Click("Player Career Coach Choice 3");
                while (host.GetComponentsInChildren<Button>().Any(button => button.name == "Advance Player Career Coach Dialogue"))
                    Click("Advance Player Career Coach Dialogue");
                Click($"Select Player Career Evening Opponent {team}");
                Click("Confirm Player Career Evening Opponent");
                Click("Confirm Player Career Practice Lineup");
                Click("Set Player Career Draft " + mode);
                beforeDraft?.Invoke();
                Click("Proceed to Player Career Draft Tutorial");
            }
        }

        private static string BuildEveningSave(string directory)
        {
            Type storeType = Gameplay.GetType("ESportsClub.Club.LegacyPlayerCareerStore", true);
            var store = storeType.GetMethod("New", Static).Invoke(null, new object[] { directory });
            string path = Path.Combine(directory, (string)Field(store, "FileName"));
            File.WriteAllText(path, LegacyCareerPracticeMatchValidation.PracticeFixture(1, playerBenched: false));
            object career = Career.GetConstructors(Instance).Single().Invoke(new[] { store, Call(store, "Load") });
            Type matchType = Gameplay.GetType("ESportsClub.Simulation.LegacyCareerPracticeMatch", true);
            var match = Activator.CreateInstance(matchType, Instance, null, new[] { career, (object)1 }, null);
            LegacyCareerPracticeMatchValidation.ResolveMatch(match);
            Require((bool)Call(career, "RecordPracticeResult", match), "A real Gaint outcome must unlock the original subsequent story.");
            typeof(LegacyCareerEveningPracticeSimulationValidation).GetMethod("ReachEvening", Static).Invoke(null, new[] { career });
            return path;
        }

        private static (int Index, int Attack, int Effect) LearnTechnique(object career, int hero)
        {
            int balance = (int)Call(career, "ResearchUnderstanding", hero, 0);
            var rules = Career.GetProperty("ResearchRules", Static).GetValue(null);
            var effects = ((IEnumerable)Field(rules, "effects")).Cast<object>().Select(effect => (int)Field(effect, "id"));
            var attacks = ((IEnumerable)Call(career, "ResearchAttacks", hero, 0)).Cast<object>()
                .Select(attack => (int)Field(attack, "id"));
            foreach (int attack in attacks)
                foreach (int effect in effects)
                {
                    if (Call(career, "ResearchBlock", hero, 0, 1, attack, effect) != null)
                        continue;
                    Require((bool)Call(career, "TryStartResearch", hero, 0, 1, attack, effect) &&
                        (bool)Call(career, "TryConfirmResearch") &&
                        (int)Call(career, "ResearchUnderstanding", hero, 0) == balance - 10,
                        "Original training understanding must pay for the real learned technique exactly once.");
                    var learned = ((IEnumerable)Read(career, "ResearchDraftSkills")).Cast<object>().Last();
                    return ((int)Field(learned, "index"), attack, effect);
                }
            throw new InvalidOperationException($"The trained hero {hero} had no valid original research recipe with earned understanding {balance}.");
        }

        private static void VerifyLearnedBoard(object match, int attack, int effect)
        {
            var resolve = typeof(LegacyCareerPracticeMatchValidation).GetMethod("ResolveAiBoard", Static);
            while ((int)Read(match, "TickCount") < 1200 && Read(match, "Result") == null)
            {
                if (Read(match, "PendingEncounter") is not { } encounter)
                {
                    Call(match, "AdvanceTick");
                    continue;
                }

                var request = (LegacyCareerChessEventInput)Read(encounter, "BoardInput");
                var player = request.Blue.SingleOrDefault(participant => participant.MemberId == 0);
                if (player != null)
                {
                    Require(player.Combat.AttackSkillId == attack && (uint)Field(Field(player.Combat, "Technique"), "id") == effect,
                        "The selected researched attack and effect must reach the true career chess combatant.");
                    return;
                }
                var board = Call(match, "CreatePendingBoard");
                var outcome = resolve.Invoke(null, new[] { board });
                Require(outcome != null && (bool)Call(match, "TryApplyChessOutcome", outcome),
                    "The actual match must progress through earlier chess encounters.");
            }
            throw new InvalidOperationException("The chosen hero never reached a real chess encounter.");
        }

        private static void RefuseCorruptedManualSave(string path)
        {
            Type saveType = Career.GetNestedType("Checkpoint", BindingFlags.NonPublic);
            object saved = JsonUtility.FromJson(File.ReadAllText(path), saveType);
            var state = Field(saved, "practice");
            var locks = (Array)Field(state, "heroLocks");
            var repeated = locks.GetValue(1);
            repeated.GetType().GetField("hero", Instance).SetValue(repeated, Field(locks.GetValue(0), "hero"));
            locks.SetValue(repeated, 1);
            Require(!(bool)Career.GetMethod("CanResume", Static).Invoke(null, new[] { saved }),
                "A checkpoint with a duplicate manual ban must fail deterministic replay validation.");
        }

        private static void VerifyBoard(object[] decisions)
        {
            Require(decisions.Length == 16 && decisions.Select(Hero).Distinct().Count() == 16 &&
                decisions.Take(6).All(turn => (bool)Read(turn, "IsBan")) &&
                decisions.Skip(6).All(turn => !(bool)Read(turn, "IsBan")) &&
                decisions.Take(6).Select(turn => (int)Read(turn, "Side")).SequenceEqual(new[] { 0, 1, 0, 1, 0, 1 }) &&
                decisions.Skip(6).Select(turn => (int)Read(turn, "Side") * 10 + (int)Read(turn, "Slot"))
                    .SequenceEqual(new[] { 0, 10, 11, 1, 2, 12, 13, 3, 4, 14 }),
                "The real draft must keep all six bans and ten picks unique and in their original order.");
        }

        private static IEnumerator Until(Func<bool> completed, string message, double timeout = 5)
        {
            double until = Time.realtimeSinceStartupAsDouble + timeout;
            while (!completed() && Time.realtimeSinceStartupAsDouble < until)
                yield return null;
            Require(completed(), message);
        }

        private static int Hero(object decision) => (int)Read(decision, "HeroId");
        private static object Read(object target, string name) => target.GetType().GetProperty(name, Instance).GetValue(target);
        private static object Field(object target, string name) => target.GetType().GetField(name, Instance).GetValue(target);

        private static object Call(object target, string name, params object[] args) =>
            target.GetType().GetMethods(Instance).Single(method => method.Name == name && method.GetParameters().Length == args.Length)
                .Invoke(target, args);

        private static void Require(bool ok, string message)
        {
            if (!ok)
                throw new InvalidOperationException(message);
        }
    }
}
