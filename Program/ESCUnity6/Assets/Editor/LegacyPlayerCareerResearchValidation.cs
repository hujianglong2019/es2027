using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ESportsClub.Editor
{
    [InitializeOnLoad]
    public static class LegacyPlayerCareerResearchValidation
    {
        private const string Running = "ESportsClub.ValidateOriginalCareerResearch";
        private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;
        private static readonly Assembly Assembly = typeof(LegacyOpeningPreview).Assembly;
        private static readonly Type Career = Assembly.GetType("ESportsClub.Club.LegacyPlayerCareer", true);
        private static readonly Type Save = Career.GetNestedType("Checkpoint", BindingFlags.NonPublic);
        private static readonly Type Store = Assembly.GetType("ESportsClub.Club.LegacyPlayerCareerStore", true);
        private static readonly Type View = Assembly.GetType("ESportsClub.Club.LegacyPlayerCareerResearchView", true);
        private static bool failed;
        private static IEnumerator validation;

        static LegacyPlayerCareerResearchValidation() => EditorApplication.playModeStateChanged += OnPlayMode;

        [MenuItem("Tools/ESports Club/Validate Original Career Technique Research")]
        public static void Run()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            SessionState.SetBool(Running, true);
            EditorApplication.isPlaying = true;
        }

        private static void OnPlayMode(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(Running, false))
                return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                failed = false;
                validation = Validate();
                EditorApplication.update += Tick;
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.EraseBool(Running);
                if (Application.isBatchMode)
                    EditorApplication.Exit(failed ? 1 : 0);
            }
        }

        private static void Tick()
        {
            try
            {
                if (validation.MoveNext())
                    return;
            }
            catch (Exception error)
            {
                failed = true;
                Debug.LogException(error);
            }
            EditorApplication.update -= Tick;
            EditorApplication.isPlaying = false;
        }

        private static IEnumerator Validate()
        {
            var canvas = new GameObject("Career Research Validation Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            _ = new GameObject("Career Research Validation Event System", typeof(EventSystem));
            yield return null;

            string directory = Path.Combine(Path.GetTempPath(), "es2027-career-research-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            object store = Store.GetMethod("New", Static).Invoke(null, new object[] { directory });
            string path = Path.Combine(directory, (string)Field(store, "FileName"));
            try
            {
                var career = BeginEvening(store, path, out int hero);
                int points = Call<int>(career, "HeroUnderstanding", hero);
                int starting = Count(Property(career, "ResearchDraftSkills"));
                int closed = 0;
                Require(points >= 10 && starting > 0 && starting < 5 &&
                    !Call<bool>(career, "ResearchLevelUnlocked", 0, 2, 1) &&
                    Call<bool>(career, "ResearchLevelUnlocked", hero, 0, 1),
                    "An original old slot should preserve initial inventory and only the source-specific first tier.");
                var view = Activator.CreateInstance(View, Members, null, new object[] { canvas.transform,
                    Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"), (Action)(() => closed++) }, null);

                Call<object>(view, "ShowResearch", career);
                yield return null;
                Pointer("Select Player Career Research Class 2");
                yield return null;
                Pointer("Next Player Career Research Step");
                yield return null;
                Require(!Button("Select Player Career Research Level 1").IsInteractable(),
                    "Unwon common mastery should render as locked in the original level selector.");
                Pointer("Open Player Career Research Hero");
                yield return null;
                Pointer($"Filter Player Career Research Role {ChampionClass(hero)}");
                yield return null;
                Pointer($"Select Player Career Research Hero {hero}");
                yield return null;
                Pointer("Next Player Career Research Step");
                yield return null;
                Require(Button("Select Player Career Research Level 1").IsInteractable() &&
                    !Button("Select Player Career Research Level 2").IsInteractable(),
                    "Only the unlocked and affordable research level can be selected.");
                Pointer("Select Player Career Research Level 1");
                yield return null;
                Pointer("Next Player Career Research Step");
                yield return null;
                var options = ((IEnumerable)Call<object>(career, "ResearchAttacks", hero, 0)).Cast<object>().ToArray();
                var candidate = options.First();
                int attack = (int)Field(candidate, "id");
                Pointer($"Select Player Career Research Attack {attack}");
                yield return null;
                Pointer("Next Player Career Research Step");
                yield return null;
                var effect = canvas.GetComponentsInChildren<Button>().First(item =>
                    item.name.StartsWith("Select Player Career Research Effect ", StringComparison.Ordinal) && item.IsInteractable());
                Pointer(effect.name);
                yield return null;
                Pointer("Next Player Career Research Step");
                yield return null;
                Require(canvas.GetComponentsInChildren<Text>().Any(label => label.text.Contains("10") && label.text.Contains("\u7406\u89e3")),
                    "The actual preview should display the original first-level cost.");
                Pointer("Start Player Career Research");
                yield return null;
                Require(Visible("Original Player Career Research Result"), "Research should open its original result prefab immediately.");
                string unconfirmed = File.ReadAllText(path);
                career = Reopen(store);
                Require(Call<int>(career, "HeroUnderstanding", hero) == points - 10 &&
                    Count(Property(career, "ResearchDraftSkills")) == starting + 1,
                    "Opening an unconfirmed result must retain exactly one charge and one new skill.");
                Call<object>(view, "ShowResearch", career);
                Require(Visible("Original Player Career Research Result") && unconfirmed == File.ReadAllText(path),
                    "The research receipt should restore without replaying the transaction.");
                int index = (int)Field(Property(career, "PendingResearch"), "index");
                Pointer("Manage Player Career Research Result");
                yield return null;
                Call<object>(view, "Hide");
                string settledCoachSlot = File.ReadAllText(path);
                PrepareDraft(career);
                Require((int)Property(career, "PracticeRewardHero") == hero, "The prepared draft must pick the trained champion.");
                Call<object>(view, "ShowSelect", career, hero);
                yield return null;
                Pointer($"Select Player Career Learned Skill {index}");
                yield return null;
                Pointer("Equip Selected Player Career Skill");
                career = Reopen(store);
                Require((int)Field(Call<object>(career, "GetResearchMatchSkill", hero), "index") == index &&
                    Call<bool>(career, "CancelEveningPractice"),
                    "The original select screen must equip the researched skill in a real compatible draft and restore it.");
                // The original friendly returns to its reserved opponent menu. Verify forgetting
                // independently from the same settled coach checkpoint.
                File.WriteAllText(path, settledCoachSlot);
                career = Reopen(store);
                Call<object>(view, "ShowManage", career);
                yield return null;
                Pointer($"Select Player Career Learned Skill {index}");
                yield return null;
                Pointer("Forget Selected Player Career Skill");
                yield return null;
                Pointer("Cancel Forget Player Career Skill");
                yield return null;
                Require(Count(Property(career, "ResearchDraftSkills")) == starting + 1,
                    "Cancelling the confirmation must retain the new technique.");
                Pointer("Forget Selected Player Career Skill");
                yield return null;
                Pointer("Confirm Forget Player Career Skill");
                career = Reopen(store);
                Require(Count(Property(career, "ResearchDraftSkills")) == starting &&
                    Call<int>(career, "HeroUnderstanding", hero) == points - 10 &&
                    !Call<bool>(career, "TryForgetResearchSkill", index) && !Call<bool>(career, "TryConfirmResearch"),
                    "The original forget action must remove one entry without refund or duplicate settlement.");
                Call<object>(view, "ShowManage", career);
                yield return null;
                Pointer("Close Player Career Skill Manage");
                yield return null;
                Require(closed == 2, "The source management screen should return to its parent.");

                VerifyCommonSynthesis(career, starting);
                Debug.Log("Original career technique research passed: common/specific source restrictions, all five original screens, earned understanding, receipt restore, real pregame equipment, confirmed forget and common synthesis with source rewards.");
            }
            finally
            {
                if (File.Exists(path))
                    File.Delete(path);
                if (File.Exists(path + ".lock"))
                    File.Delete(path + ".lock");
                Directory.Delete(directory);
            }

            bool Visible(string name) => canvas.GetComponentsInChildren<RectTransform>().Any(item => item.name == name);
            Button Button(string name) => canvas.GetComponentsInChildren<Button>().Single(item => item.name == name);
            void Pointer(string name)
            {
                Canvas.ForceUpdateCanvases();
                var control = Button(name);
                var rect = (RectTransform)control.transform;
                var input = new PointerEventData(EventSystem.current)
                {
                    button = PointerEventData.InputButton.Left,
                    position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center))
                };
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(input, hits);
                Require(control.IsInteractable() && hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Button>() == control,
                    $"Original button {name} could not be clicked at {input.position} ({string.Join(", ", hits.Take(5).Select(hit => hit.gameObject.name))}; interactable={control.IsInteractable()}; target culled={control.targetGraphic?.canvasRenderer.cull}).");
                ExecuteEvents.Execute(control.gameObject, input, ExecuteEvents.pointerClickHandler);
            }
        }

        private static void VerifyCommonSynthesis(object career, int starting)
        {
            // The later ladder goal is outside the currently playable dates. Apply the actual reward
            // functions to exercise the common synthesis transaction in an isolated checkpoint.
            const int mage = 2;
            var saved = Field(career, "current");
            object[] goal = { Field(saved, "thirdEvening"), 2500 };
            Career.GetMethod("SettleThirdEveningLadderGoals", Static).Invoke(null, goal);
            object[] firstWin = { goal[0], 101, true };
            Career.GetMethod("SettleThirdEveningFirstWin", Static).Invoke(null, firstWin);
            Set(saved, "thirdEvening", firstWin[0]);
            Set(career, "current", saved);

            var attack = ((IEnumerable)Call<object>(career, "ResearchAttacks", 0, mage)).Cast<object>().First();
            int attackId = (int)Field(attack, "id");
            Require(Call<int>(career, "ResearchUnderstanding", 0, mage) == 30 &&
                Call<bool>(career, "ResearchLevelUnlocked", 0, mage, 1) &&
                !Call<bool>(career, "ResearchLevelUnlocked", 0, mage, 2) &&
                Call<bool>(career, "TryStartResearch", 0, mage, 1, attackId, 40409011) &&
                Call<bool>(career, "TryConfirmResearch") &&
                Call<int>(career, "ResearchUnderstanding", 0, mage) == 20 &&
                Count(Property(career, "ResearchDraftSkills")) == starting + 1,
                "Source ladder and first-win rewards must enable and charge one common skill synthesis.");
        }

        private static object BeginEvening(object store, string path, out int hero)
        {
            var opening = JsonUtility.FromJson(LegacyCareerPracticeMatchValidation.PracticeFixture(1, false), Save);
            File.WriteAllText(path, JsonUtility.ToJson(opening));
            var career = Reopen(store);
            var match = Activator.CreateInstance(Assembly.GetType("ESportsClub.Simulation.LegacyCareerPracticeMatch", true),
                Members, null, new[] { career, (object)1 }, null);
            LegacyCareerPracticeMatchValidation.ResolveMatch(match);
            Require(Call<bool>(career, "RecordPracticeResult", match) && Call<bool>(career, "ConfirmPracticeResult"),
                "The validation checkpoint must derive from a completed opening practice match.");
            var saved = JsonUtility.FromJson(File.ReadAllText(path), Save);
            Set(saved, "morningTraining", Field(saved, "training"));
            Set(saved, "node", "evening3:free");
            var unlocked = Field(saved, "thirdEvening");
            Set(unlocked, "unlocked", true);
            Set(saved, "thirdEvening", unlocked);
            File.WriteAllText(path, JsonUtility.ToJson(saved));
            PrepareDraft(Reopen(store));
            hero = (int)Property(Reopen(store), "PracticeRewardHero");

            // Both source practices may select any hero. Use the hero picked by the actual evening
            // draft so the validation can equip a newly researched skill for that draft.
            var training = Field(saved, "training");
            Set(training, "hero", hero);
            Set(saved, "training", training);
            Set(saved, "morningTraining", training);
            File.WriteAllText(path, JsonUtility.ToJson(saved));
            return Reopen(store);
        }

        private static int ChampionClass(int hero)
        {
            var rules = Assembly.GetType("ESportsClub.Club.LegacyPlayerCareerDraftRules", true);
            var table = rules.GetProperty("Original", Static).GetValue(null);
            var champion = ((IEnumerable)Field(table, "champions")).Cast<object>()
                .Single(item => (int)Field(item, "id") == hero);
            return ((int[])Field(champion, "characters")).Last();
        }

        private static void PrepareDraft(object career)
        {
            Require(Call<bool>(career, "SelectPracticeOpponent", 101) &&
                Call<bool>(career, "ConfirmPracticeLineup") && Call<bool>(career, "EnterPracticeTutorial") &&
                Call<bool>(career, "BeginPracticeDraft", 1729), "The original late friendly must reach live ban/pick.");
            for (int turn = 0; turn < 16; turn++)
                Require(Call<bool>(career, "AdvancePracticeDraft"), "The original draft action must confirm.");
        }

        private static object Reopen(object store) =>
            Career.GetConstructors(Members).Single().Invoke(new[] { store, Call<object>(store, "Load") });
        private static int Count(object list) => ((IEnumerable)list).Cast<object>().Count();
        private static T Call<T>(object target, string method, params object[] args) =>
            (T)target.GetType().GetMethods(Members).Single(item => item.Name == method && item.GetParameters().Length == args.Length).Invoke(target, args);
        private static object Property(object target, string name) => target.GetType().GetProperty(name, Members).GetValue(target);
        private static object Field(object target, string name) => target.GetType().GetField(name, Members).GetValue(target);
        private static void Set(object target, string name, object value) => target.GetType().GetField(name, Members).SetValue(target, value);
        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
