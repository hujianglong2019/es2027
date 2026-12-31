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

        private static readonly string[] ChineseRanks = { "路人", "普通职业", "职业高手", "职业顶级", "王者级", "传奇级" };
        private static readonly string[] EnglishRanks = { "Amateur", "Pro", "Expert Pro", "Elite Pro", "Master", "Legendary" };
        private static string[] Ranks => PlayerPrefs.GetInt("ESC2027.Language") == 1 ? EnglishRanks : ChineseRanks;

        private static IEnumerator Validate()
        {
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            string directory = Path.Combine(Path.GetTempPath(), "es2027-career-bp-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            string path = null;
            var random = UnityEngine.Random.state;
            const string language = "ESC2027.Language";
            bool hadLanguage = PlayerPrefs.HasKey(language);
            int previousLanguage = PlayerPrefs.GetInt(language);
            try
            {
                PlayerPrefs.SetInt(language, 1);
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
                int ClockValue(string side)
                {
                    var root = host.GetComponentsInChildren<RectTransform>()
                        .Single(item => item.name == "Original Player Career Draft Board");
                    var timer = root.Find(side + "Timer");
                    var label = timer.GetComponentInChildren<Text>(true);
                    Require(!label.raycastTarget && timer.GetComponent<Image>().sprite != null, "Original BP clock art.");
                    return timer.gameObject.activeInHierarchy ? int.Parse(label.text) : 0;
                }
                Require(ClockValue("Blue") == 3 && ClockValue("Red") == 0, "Show only the acting team's clock.");
                double pause = Time.realtimeSinceStartupAsDouble + 3.25;
                while (Time.realtimeSinceStartupAsDouble < pause)
                    yield return null;
                Require(Turn() == 0 && (bool)Read(Model(), "PracticeDraftNeedsInput") && ClockValue("Blue") == 3 &&
                    !(bool)Call(Model(), "AdvancePracticeDraft"),
                    "The first real hand turn must wait for a blue action and reject auto-completion.");
                string beforePreview = File.ReadAllText(path);
                var firstSuggestions = SuggestedHeroes("Ban");
                foreach (var frame in CheckSynergy(host, Model(), Click, path, true))
                    yield return frame;
                Require(Turn() == 0 && (bool)Read(Model(), "PracticeDraftNeedsInput") &&
                    SuggestedHeroes("Ban").SequenceEqual(firstSuggestions),
                    "Leaving the empty links page must return to the pending ban.");
                var browse = Button("Open Player Career Draft Details");
                Require(browse.transform.Find("Text").GetComponent<Text>().text == "Draft details" &&
                    Button("Open Player Career Manual Draft Heroes").transform.Find("Text").GetComponent<Text>().text == "All heroes" &&
                    browse.transform.Find("Image").GetComponent<Image>().sprite.name == "space",
                    "Space opens the original comparison. All heroes and immediate suggestions remain separate.");
                Click("Open Player Career Manual Draft Heroes");
                CheckBanFilters();
                Require(!Button("Lock Player Career Draft Hero").IsInteractable(),
                    "Confirm must be unavailable until a hero is chosen.");
                Click("Select Player Career Manual Draft Hero 30");
                Require(Turn() == 0 && Button("Lock Player Career Draft Hero").IsInteractable(),
                    "A highlighted hero must not consume the ban until explicitly locked.");
                string preview = Caption("Draft Hero Preview");
                Click("Compare Player Career Draft Pools");
                Require(Button("Draft Detail BtnConfirm").GetComponentInChildren<Text>().text == "Ban hero" &&
                    Caption("Draft Detail Status").Contains("Press Space to confirm") &&
                    Button("Draft Detail Blue Hero 30").transform.Find("Image").gameObject.activeSelf,
                    "Comparison must start with the uncommitted all-heroes choice.");
                Click("Draft Detail Red Hero 1");
                Click("Draft Detail BtnDetail");
                Click("Next Career Catalog Hero");
                Call(view, "ExitPracticeMatch");
                Call(view, "ExitPracticeMatch");
                Require(Caption("Draft Hero Preview") == preview && File.ReadAllText(path) == beforePreview &&
                    Button("Lock Player Career Draft Hero").IsInteractable(),
                    "Backing out of hero details and comparison must restore the previous uncommitted hero.");
                Click("Cancel Player Career Manual Draft Hero");
                Require(Turn() == 0 && Decisions().Length == 0 && File.ReadAllText(path) == beforePreview,
                    "Previewing, filtering and closing must leave the checkpoint untouched.");
                PlayerPrefs.SetInt(language, 0);
                Lock(30);
                foreach (int seconds in new[] { 3, 2, 1 })
                {
                    var tick = Until(() => ClockValue("Red") == seconds, $"Red ban must show {seconds}.");
                    while (tick.MoveNext())
                        yield return null;
                    Require(Turn() == 1 && ClockValue("Blue") == 0, "Only red may act before this ban finishes.");
                }
                var nextTurn = Until(() => Turn() == 2, "The first red ban must advance itself.");
                while (nextTurn.MoveNext())
                    yield return null;
                string checkpoint = File.ReadAllText(path);
                Call(view, "Show");
                Click("Continue Player Career");
                Require(checkpoint == File.ReadAllText(path) && Turn() == 2 && Hero(Decisions()[0]) == 30 &&
                    (bool)Read(Model(), "PracticeDraftNeedsInput"),
                    "Reopening the career must exactly restore the locked blue ban and preceding AI turn.");
                Click("Open Player Career Draft Details");
                Click("Draft Detail Red Hero 30");
                Require(Caption("Draft Detail Status").Contains("已禁用") &&
                    !host.GetComponentsInChildren<Button>().Any(item => item.name is "Draft Detail BtnConfirm" or
                        "Draft Detail BtnSelect" or "Draft Detail BtnSkill") &&
                    Button("Draft Detail Blue Hero 30").transform.Find("Disable").gameObject.activeSelf,
                    "Already banned heroes on either side are inspectable but never selectable.");
                Click("Draft Detail BtnDetail");
                Click("Back from Career Hero Catalog");
                Click("Draft Detail BtnBack");
                Require(File.ReadAllText(path) == checkpoint, "Inspecting a ban after reload cannot change the turn.");
                Click("Open Player Career Manual Draft Heroes");
                Require(!Button("Select Player Career Manual Draft Hero 30").IsInteractable() &&
                    !(bool)Call(Model(), "TryLockPracticeHero", 30), "A previously locked hero must stay unavailable after reload.");
                var availability = DraftDropdown("Filter");
                Require(availability.value == 0 && availability.options[1].text == "可选英雄" &&
                    Button("Lock Player Career Draft Hero").GetComponentInChildren<Text>().text == "确认禁用",
                    "Opening the next ban must refresh the language and reset the filters.");
                availability.value = 1;
                Require(Cards().Length == 28 && Cards().All(card => card.IsInteractable()),
                    "Only the 28 remaining heroes may appear after the first two bans.");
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
                Require((bool)Read(Model(), "AwaitingDraftConfirmation"), "Manual BP must stop on the completed board.");
                Click("Confirm Player Career Draft");
                Click("Player Career Preparation Tab BP");
                foreach (var frame in CheckSynergy(host, Model(), Click, path, false))
                    yield return frame;
                int skilledSlot = Enumerable.Range(0, 4).First(slot => Call(Model(), "PracticeMatchSkill", 0, slot) != null);
                Click($"Change Player Career Draft Skill {skilledSlot}");
                Require(host.GetComponentsInChildren<Button>().Any(button =>
                    button.name.StartsWith("Choose Player Career Draft Skill ", StringComparison.Ordinal)),
                    "The original BP review must expose the locked hero's genuinely owned skills.");
                Click("Close Player Career Draft Skills");
                foreach (var frame in CheckFinishedDraft(host, Model(), Click, path, false))
                    yield return frame;
                Debug.Log("Evening manual BP verified by mouse: eight blue locks, eight AI actions, uniqueness and mid-draft reload.");
                Click("Change Player Career Draft Skill 4");
                var skillList = Button($"Choose Player Career Draft Skill {studied.Index}").GetComponentInParent<ScrollRect>();
                Require(skillList.content.name == "Skills" && skillList.transform.parent.name == "Skill" &&
                    skillList.transform.parent.parent.name == "Suggestion", "Use the original coach list in BP.");
                var starting = skillList.content.GetComponentsInChildren<Button>()
                    .Single(item => item.name != $"Choose Player Career Draft Skill {studied.Index}");
                if (starting.IsInteractable())
                    Click(starting.name);
                Click($"Choose Player Career Draft Skill {studied.Index}");
                Require((int)Field(Call(Model(), "PracticeMatchSkill", 0, 4), "index") == studied.Index,
                    "The coach list must equip the actual learned skill, including a tie on stars.");
                string equipped = File.ReadAllText(path);
                Call(view, "Show");
                Click("Continue Player Career");
                Require(equipped == File.ReadAllText(path) &&
                    (int)Field(Call(Model(), "PracticeMatchSkill", 0, 4), "index") == studied.Index,
                    "Reloading the completed BP must retain the exact selected learned skill.");
                Click("Player Career Preparation Tab BP");
                Click("Change Player Career Draft Skill 4");
                Require(!Button($"Choose Player Career Draft Skill {studied.Index}").IsInteractable(),
                    "Reload must mark the equipped technique on the original coach list.");
                string heading = Caption("Draft Skill Heading");
                Click("Manage Player Career Draft Skills");
                var equip = Button("Equip Selected Player Career Skill");
                Require(!equip.IsInteractable() && equip.GetComponentInChildren<Text>().text == "已装备" &&
                    equip.transform.parent.parent.Find("Top/SelectTitle/Title (1)").GetComponent<Text>().text.Contains("只能装备"),
                    "The coach list must never offer to equip the current skill again.");
                Require(Button($"Select Player Career Learned Skill {studied.Index}").transform.Find("Skill/Select").gameObject.activeSelf,
                    "The original management row must highlight the equipped skill after reload.");
                Click("Close Player Career Skill Manage");
                Require(File.ReadAllText(path) == equipped && Caption("Draft Skill Heading") == heading,
                    "Returning from all skills must preserve the starter and checkpoint.");
                Call(view, "ExitPracticeMatch");
                Require(!host.GetComponentsInChildren<Button>().Any(b => b.name == "Close Player Career Draft Skills") &&
                    File.ReadAllText(path) == equipped, "Escape must close the list without leaving BP or saving.");
                Click("Change Player Career Draft Skill 0");
                Click("Exchange From Draft Skills");
                Click("Receive Player Career Hero 4");
                Require((int)Field(Field(Field(Field(Model(), "current"), "research"), "matchSkill"), "index") == 0 &&
                    Hero(Call(Model(), "PracticePick", 0, 0)) == trainedHero,
                    "A swap must clear the learned override before assigning the hero to a teammate.");
                Call(view, "Show");
                Click("Continue Player Career");
                Click("Player Career Preparation Tab BP");
                Require(Hero(Call(Model(), "PracticePick", 0, 0)) == trainedHero,
                    "The manual draft must keep the new assignment on reload.");
                Click("Exchange Player Career Hero 0");
                Click("Receive Player Career Hero 4");
                Click("Change Player Career Draft Skill 4");
                var alternate = Button($"Choose Player Career Draft Skill {studied.Index}").GetComponentInParent<ScrollRect>()
                    .content.GetComponentsInChildren<Button>().Single(item => item.name != $"Choose Player Career Draft Skill {studied.Index}");
                if (alternate.IsInteractable())
                    Click(alternate.name);
                Click("Open Player Career Draft Details");
                Click("Draft Detail Change Red");
                Click("Draft Detail Red Starter 1");
                Click("Draft Detail Red Hero 1");
                string beforeEquip = File.ReadAllText(path);
                Require(!(bool)Call(Model(), "TryEquipDraftSkill", 4, Hero(Call(Model(), "PracticePick", 1, 1)), studied.Index) &&
                    !(bool)Call(Model(), "TryEquipDraftSkill", 4, trainedHero, int.MaxValue) &&
                    File.ReadAllText(path) == beforeEquip, "An opponent hero or unknown index cannot replace the blue skill.");
                Click("Draft Detail BtnSkill");
                Click($"Select Player Career Learned Skill {studied.Index}");
                Click("Equip Selected Player Career Skill");
                Require(Caption("Draft Detail Status").Contains("已装备") &&
                    (int)Field(Call(Model(), "PracticeMatchSkill", 0, 4), "index") == studied.Index &&
                    Decisions().Select(Hero).SequenceEqual(hand.Select(Hero)),
                    "Equipping after inspecting red must change only the locked blue starter's skill.");
                Click("Draft Detail BtnBack");
                Require(!Button($"Choose Player Career Draft Skill {studied.Index}").IsInteractable(),
                    "Returning to the coach must show the newly equipped skill.");
                string detailCheckpoint = File.ReadAllText(path);
                Call(view, "Show");
                Click("Continue Player Career");
                Require(detailCheckpoint == File.ReadAllText(path) &&
                    (int)Field(Call(Model(), "PracticeMatchSkill", 0, 4), "index") == studied.Index,
                    "The selection from BP details must survive reopening before kickoff.");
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


                // Replay the same temporary hand checkpoint using only the original coach buttons.
                Call(view, "Show");
                File.WriteAllText(path, beforePreview);
                Call(view, "Show");
                Click("Continue Player Career");
                Require(SuggestedHeroes("禁用").SequenceEqual(firstSuggestions),
                    "Language and reload must not reroll the opening suggestions.");
                var accepted = new List<(int Turn, int Hero)>();
                while (Turn() < 16)
                {
                    nextTurn = Until(() => Turn() == 16 || (bool)Read(Model(), "PracticeDraftNeedsInput"),
                        "A coach lock must leave automatic red turns running.");
                    while (nextTurn.MoveNext())
                        yield return null;
                    if (Turn() == 16)
                        break;
                    int pending = Turn();
                    int hero = SuggestedHeroes(pending < 6 ? "禁用" : "选用")[0];
                    Click($"Lock Player Career Suggested Hero {hero}");
                    Require(Turn() == pending + 1 && Hero(Decisions()[pending]) == hero &&
                        !(bool)Call(Model(), "TryLockPracticeHero", hero),
                        "The recommendation must lock exactly once and never reuse an occupied hero.");
                    accepted.Add((pending, hero));
                }
                checkpoint = File.ReadAllText(path);
                Call(view, "Show");
                Click("Continue Player Career");
                var advised = Decisions();
                Require(accepted.Count == 8 && accepted.All(item => Hero(advised[item.Turn]) == item.Hero) &&
                    File.ReadAllText(path) == checkpoint, "All three suggested bans and five picks must survive reload.");
                VerifyBoard(advised);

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
                string customStart = File.ReadAllText(path);
                Require(!host.GetComponentsInChildren<Button>().Any(b => b.name.StartsWith("Lock Player Career Suggested Hero ")),
                    "Custom automatic BP must not accept coach locks.");
                nextTurn = Until(() => Turn() == 16, "The custom draft must finish without manual input.", 60);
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
                // Take the same first ban by hand. Switching back must preserve priority lists,
                // random draws and the exact kickoff after the later hero exchange.
                Call(view, "Show");
                File.WriteAllText(path, customStart);
                Call(view, "Show");
                Click("Continue Player Career");
                Toggle Mode(string name) => host.GetComponentsInChildren<Toggle>().Single(toggle => toggle.name == name);
                Mode("Hand").isOn = true;
                Lock(30);
                Mode("CustomAuto").isOn = true;
                Click("BtnStep");
                Require(Turn() == 16 && Decisions().Select(Hero).SequenceEqual(custom.Select(Hero)),
                    "Auto-finish in custom mode must match timed drafting with the same first ban.");
                checkpoint = File.ReadAllText(path);
                PlayerPrefs.SetInt(language, 1);
                Call(view, "Show");
                Click("Continue Player Career");
                Require(checkpoint == File.ReadAllText(path) && Decisions().Select(Hero).SequenceEqual(custom.Select(Hero)),
                    "A completed custom draft must restore its exact priorities and picks.");
                Require((bool)Read(Model(), "AwaitingDraftConfirmation"), "A custom review should restore the ready button.");
                Click("Confirm Player Career Draft");
                Click("Player Career Preparation Tab BP");
                foreach (var frame in CheckSynergy(host, Model(), Click, path, true))
                    yield return frame;
                foreach (var frame in CheckFinishedDraft(host, Model(), Click, path, true))
                    yield return frame;
                Click("Change Player Career Draft Skill 0");
                Require(Call(Model(), "PracticeMatchSkill", 0, 0) == null
                    ? Caption("Draft Skill Empty").Contains("no compatible skill")
                    : host.GetComponentsInChildren<Button>().Any(button =>
                        button.name.StartsWith("Choose Player Career Draft Skill ", StringComparison.Ordinal) &&
                        button.GetComponentInChildren<Text>().text.Contains("Equipped")),
                    "The English skill view must match the current top hero.");
                Click("Close Player Career Draft Skills");
                Click("Exchange Player Career Hero 4");
                var selectedCard = Button("Receive Player Career Hero 4").transform;
                var exchangeTip = selectedCard.parent.parent.parent.Find("Tips").GetComponent<Text>();
                Require(selectedCard.Find("Select").gameObject.activeSelf &&
                    exchangeTip.text.Contains("Skills auto-selected for both") && exchangeTip.text.Contains("cancel"),
                    "The English exchange must identify cancellation and automatic skill selection.");
                var legend = Resources.Load<LegacyOpeningMobaPickSelector>("UI/Club/moba_pick_preferences");
                var pool = (IDictionary)Call(Model(), "PracticeDraftPool", 0, 4);
                for (int i = 0; i < 5; i++)
                {
                    var card = Button($"Receive Player Career Hero {i}").transform;
                    var skill = pool[Hero(Call(Model(), "PracticePick", 0, i))];
                    int stars = skill == null ? 0 : (int)Field(skill, "level");
                    Require(card.Find("Hero/Level").GetComponent<Text>().text == (string)Call(legend, "MasteryName", stars) &&
                        card.Find("Select").gameObject.activeSelf == (i == 4),
                        "Every rank must be calculated for the initiating support, including the current hero.");
                    ExecuteEvents.Execute(card.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
                    Require(i == 4 ? exchangeTip.text.EndsWith("Cancel") : exchangeTip.text.Split('\n').Length == 2,
                        "Pointing at another card must preview both technique assignments.");
                }
                Click("Receive Player Career Hero 0");
                var expected = custom.Select(Hero).ToArray();
                (expected[6], expected[14]) = (expected[14], expected[6]);
                Require(Decisions().Select(Hero).SequenceEqual(expected),
                    "Exchanging top and support must preserve every ban and the opponent's draft.");
                var swappedSave = JsonUtility.FromJson(File.ReadAllText(path), Career.GetNestedType("Checkpoint", BindingFlags.NonPublic));
                var order = (int[])Field(Field(swappedSave, "practice"), "bluePickOrder");
                order[0] = order[1];
                Require(!(bool)Career.GetMethod("CanResume", Static).Invoke(null, new[] { swappedSave }),
                    "A repeated assignment must never duplicate a drafted hero.");
                Call(view, "Show");
                Click("Continue Player Career");
                Require(Decisions().Select(Hero).SequenceEqual(expected), "Reload lost the exchanged heroes.");
                for (int page = 0; page < 2; page++)
                {
                    Click("Continue Player Career Preparation");
                    yield return null;
                }
                Click("Start Player Career Practice Match");
                Call(view, "AdvancePracticeMatch", 4f);
                var swappedInput = (LegacyOpeningMobaMatchInput)Read(Field(view, "practiceMatch"), "Input");
                Require(swappedInput.Player.Starters.Single(player => player.MemberId == 0).HeroId == expected[14],
                    "Kickoff must use the player's exchanged hero.");
                Debug.Log("Evening custom BP verified by mouse: authored blue priority lists, occupied-hero fallback, unique picks and persisted review.");
            }
            finally
            {
                if (hadLanguage)
                    PlayerPrefs.SetInt(language, previousLanguage);
                else
                    PlayerPrefs.DeleteKey(language);
                UnityEngine.Random.state = random;
                foreach (string file in Directory.GetFiles(directory))
                    File.Delete(file);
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
            Dropdown DraftDropdown(string suffix) => host.GetComponentsInChildren<Dropdown>()
                .Single(item => item.name == "Player Career Draft Mastery " + suffix);
            Button[] Cards() => host.GetComponentsInChildren<Button>()
                .Where(item => item.name.StartsWith("Select Player Career Manual Draft Hero ", StringComparison.Ordinal))
                .OrderBy(item => item.transform.parent.GetSiblingIndex()).ToArray();
            int Level(Button card)
            {
                string caption = card.transform.parent.Find("Level").GetComponent<Text>().text;
                int rank = Array.IndexOf(Ranks, caption);
                Require(rank >= 0, $"Unknown mastery rank on {card.name}: {caption}");
                return rank;
            }
            string Caption(string name) => host.GetComponentsInChildren<Text>().Single(item => item.name == name).text;

            int[] SuggestedHeroes(string action)
            {
                const string prefix = "Lock Player Career Suggested Hero ";
                var buttons = host.GetComponentsInChildren<Button>()
                    .Where(b => b.name.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
                var ids = buttons.Select(b => int.Parse(b.name.Substring(prefix.Length))).ToArray();
                Require(ids.Length is >= 1 and <= 3 && ids.Distinct().Count() == ids.Length &&
                    ids.All(id => (bool)Call(Model(), "CanLockPracticeHero", id)) &&
                    buttons.All(b => b.IsInteractable() && b.transform.parent.parent.name == "Heroes" &&
                        b.transform.parent.Find("Hero/Icon").GetComponent<Image>().sprite != null &&
                        b.GetComponentInChildren<Text>().text == action), "Coach cards must show available heroes and the actual lock action.");
                if (Turn() < 6)
                {
                    var pools = Enumerable.Range(0, 5).Select(slot => (IDictionary)Call(Model(), "PracticeDraftPool", 1, slot)).ToArray();
                    int Best(int hero) => pools.Max(pool => pool[hero] is object skill ? (int)Field(skill, "level") : 0);
                    Require(ids.Select(Best).SequenceEqual(Enumerable.Range(1, 30)
                        .Where(id => (bool)Call(Model(), "CanLockPracticeHero", id)).Select(Best)
                        .OrderByDescending(level => level).Take(3)), "Ban advice must target the highest remaining opposing mastery.");
                }
                return ids;
            }

            void CheckBanFilters()
            {
                var filter = DraftDropdown("Filter");
                var sort = DraftDropdown("Sort");
                Require(Cards().Length == 30 && filter.options[1].text == "Available" &&
                    Button("Lock Player Career Draft Hero").GetComponentInChildren<Text>().text == "Ban hero",
                    "The English manual ban must expose all heroes before filtering.");
                sort.value = 1;
                var levels = Cards().Select(Level).ToArray();
                Require(levels[0] > 0 && levels.SequenceEqual(levels.OrderByDescending(value => value)),
                    "Ban cards must be sorted by the opposing starters' highest mastery.");
                Click(Cards()[0].name);
                Require(Enumerable.Range(5, 5).Any(index => Caption($"Draft Technique {index}").StartsWith($"Lv. {levels[0]} · ")) &&
                    Caption("Draft Hero Preview").EndsWith(" · " + Ranks[levels[0]]),
                    "The strongest opposing skill must match the highlighted card.");
                filter.value = 7;
                Require(Cards().All(card => Level(card) == 0) && !Button("Lock Player Career Draft Hero").IsInteractable(),
                    "Filtering out the preview must clear confirmation without advancing the ban.");
                filter.value = 0;
                Click("Filter Player Career Manual Draft Role 1");
                Require(Cards().Length is > 0 and < 30, "The role filter must narrow the mastery order.");
                Click("Filter Player Career Manual Draft Role 0");
            }

            void CheckTalentFilters(int slot)
            {
                var filter = DraftDropdown("Filter");
                var owned = ((IEnumerable)Call(Model(), "PracticeOwnedTalents", 0, slot)).Cast<object>().ToArray();
                var choices = Cards().Where(card => card.IsInteractable()).Select(card =>
                    (Card: card, Id: int.Parse(card.name.Split(' ').Last()))).ToArray();
                var eligible = choices.Where(entry => owned.Any(talent =>
                    (bool)Call(Model(), "PracticeTalentEligible", talent, entry.Id))).ToArray();
                filter.value = 8;
                Require(Cards().SequenceEqual(eligible.Select(entry => entry.Card)),
                    "The talent filter must use the same starter and class requirements as preparation.");
                filter.value = 9;
                Require(Cards().SequenceEqual(eligible.Where(entry => Level(entry.Card) > 0).Select(entry => entry.Card)),
                    "The combined filter must also require a compatible skill.");
                filter.value = 0;
                var unmatched = choices.Select(entry => entry.Card).Except(eligible.Select(entry => entry.Card)).FirstOrDefault();
                if (unmatched != null)
                {
                    Click(unmatched.name);
                    Require(Caption("Draft Mastery Hint").Contains("仍可选用") && Button("Lock Player Career Draft Hero").IsInteractable(),
                        "Talent incompatibility must not prevent a legal manual pick.");
                }
            }

            void Lock(int hero)
            {
                int turn = Turn();
                Click("Open Player Career Manual Draft Heroes");
                if (turn == 6 || turn == 14)
                    CheckTalentFilters(turn == 6 ? 0 : 4);
                Click($"Select Player Career Manual Draft Hero {hero}");
                int level = Level(Button($"Select Player Career Manual Draft Hero {hero}"));
                Require(Caption("Draft Hero Preview").EndsWith(" · " + Ranks[level]) &&
                    Button("Lock Player Career Draft Hero").GetComponentInChildren<Text>().text == (turn < 6 ? "确认禁用" : "确认选用"),
                    "The preview must describe the action and mastery before committing.");
                if (turn is 6 or 14)
                    ConfirmComparedPick(turn == 6 ? 0 : 4, hero, level);
                else
                    Click("Lock Player Career Draft Hero");
                if (turn >= 6)
                {
                    var pick = Decisions()[turn];
                    var skill = Read(pick, "Skill");
                    Require(Hero(pick) == hero && level == (skill == null ? 0 : (int)Field(skill, "level")),
                        "The locked starter must receive the skill level previewed for this pick.");
                }
            }
            void ConfirmComparedPick(int slot, int hero, int mastery)
            {
                var before = File.ReadAllText(path);
                Click("Compare Player Career Draft Pools");
                var detail = host.GetComponentsInChildren<RectTransform>().Single(item => item.name == "UICareerBanPickDetail");
                var acting = detail.Find("Top/Current/Pick");
                string nickname = acting.Find("Role/Name").GetComponent<Text>().text;
                Click("Draft Detail Change Blue");
                Click($"Draft Detail Blue Starter {4 - slot}");
                Click("Draft Detail Change Red");
                Click("Draft Detail Red Starter 2");
                int other = Enumerable.Range(1, 30).First(id => id != hero && (bool)Call(Model(), "CanLockPracticeHero", id));
                Click($"Draft Detail Blue Hero {other}");
                Require(acting.Find("Hero/Hero/Icon").GetComponent<Image>().sprite ==
                    Button($"Draft Detail Blue Hero {other}").transform.Find("Icon").GetComponent<Image>().sprite,
                    "Previewing another legal hero must replace the previous preview without committing it.");
                Click($"Draft Detail Red Hero {hero}");
                var icon = Button($"Draft Detail Red Hero {hero}").transform.Find("Icon").GetComponent<Image>().sprite;
                Require(acting.gameObject.activeInHierarchy && acting.Find("Role/Name").GetComponent<Text>().text == nickname &&
                    acting.Find("Hero/Hero/Icon").GetComponent<Image>().sprite == icon &&
                    acting.Find("Hero/Hero/Level").GetComponent<Text>().text == (mastery > 0 ? $"Lv. {mastery}" : "") &&
                    Button("Draft Detail BtnConfirm").GetComponentInChildren<Text>().text == "确认选用",
                    "Browsing two other starters must keep the real picker's name, hero and mastery in the header.");
                int locked = Hero(Decisions()[0]);
                Click($"Draft Detail Red Hero {locked}");
                Click("Draft Detail BtnDetail");
                var sheet = Button("Next Career Catalog Hero");
                var otherPage = sheet.IsInteractable() ? sheet : Button("Previous Career Catalog Hero");
                var page = host.GetComponentsInChildren<RectTransform>().Single(item => item.name == "BtnChangeHero")
                    .Find("Text (1)").GetComponent<Text>();
                string inspected = page.text;
                Click(otherPage.name);
                Require(page.text != inspected, "The hero sheet must turn to another visible hero.");
                Click("Back from Career Hero Catalog");
                Require(acting.Find("Hero/Hero/Icon").GetComponent<Image>().sprite == icon && File.ReadAllText(path) == before,
                    "A disabled hero and paging through the catalog cannot replace or save a pending pick.");
                Click("Draft Detail BtnConfirm");
                Require(Hero(Call(Model(), "PracticePick", 0, slot)) == hero &&
                    !detail.gameObject.activeInHierarchy && File.ReadAllText(path) != before,
                    "Only confirmation should lock the hero for the original blue slot and dismiss both overlays.");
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

        internal static void CheckMixedDraftSave(string path)
        {
            var saved = JsonUtility.FromJson(File.ReadAllText(path), Career.GetNestedType("Checkpoint", BindingFlags.NonPublic));
            var state = Field(saved, "practice");
            var changes = (Array)Field(state, "modeChanges");
            bool Resumable() => (bool)Career.GetMethod("CanResume", Static).Invoke(null, new[] { saved });
            Require(Resumable() && (int)Field(state, "draftRules") == 2 &&
                changes.Cast<object>().Select(entry => (int)Field(entry, "turn")).SequenceEqual(new[] { 2, 6, 9 }) &&
                ((Array)Field(state, "heroLocks")).Cast<object>().Select(entry => (int)Field(entry, "turn"))
                    .SequenceEqual(new[] { 0, 6 }), "Only manually confirmed blue turns may have hero locks.");
            object original = changes.GetValue(1);
            foreach (int turn in new[] { -1, 2, 7, 16 })
            {
                object altered = changes.GetValue(1);
                altered.GetType().GetField("turn", Instance).SetValue(altered, turn);
                changes.SetValue(altered, 1);
                Require(!Resumable(), "Invalid switch order or a manual pick on an automatic turn must fail validation.");
                changes.SetValue(original, 1);
            }
            var first = changes.GetValue(0);
            first.GetType().GetField("turn", Instance).SetValue(first, 4);
            changes.SetValue(first, 0);
            Require(!Resumable(), "Extending manual control over a missing ban must fail validation.");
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

        private static IEnumerator Until(Func<bool> completed, string message, double timeout = 10)
        {
            double until = Time.realtimeSinceStartupAsDouble + timeout;
            while (!completed() && Time.realtimeSinceStartupAsDouble < until)
                yield return null;
            Require(completed(), message);
        }

        internal static IEnumerable CheckFinishedDraft(LegacyOpeningPreview host, object career, Action<string> click,
            string path, bool english)
        {
            string before = File.ReadAllText(path);
            var moves = ((IEnumerable)Read(career, "PracticeDraftDecisions")).Cast<object>().ToArray();
            var locked = moves.Select(Hero).ToHashSet();
            Button Key(string name) => host.GetComponentsInChildren<Button>().Single(item => item.name == name);
            const string open = "Open Player Career Draft Details";
            Require(Key(open).transform.Find("Text").GetComponent<Text>().text == (english ? "Draft details" : "禁选详情"),
                "The completed BP must offer inspection instead of another lock.");
            yield return null;
            click(open);
            var detail = host.GetComponentsInChildren<RectTransform>().Single(item => item.name == "UICareerBanPickDetail");
            Require(!detail.GetComponentsInChildren<Button>().Any(item => item.name is "Draft Detail BtnSelect" or "Draft Detail BtnConfirm") &&
                !detail.Find("Top/Current/Pick").gameObject.activeSelf && !detail.Find("Top/Current/Ban").gameObject.activeSelf,
                "The completed draft cannot retain an old manual selection or lock button.");
            foreach (string color in new[] { "Blue", "Red" })
            {
                int side = color == "Blue" ? 0 : 1;
                int slot = side == 0 ? 0 : 3;
                yield return null;
                click("Draft Detail Change " + color);
                yield return null;
                click($"Draft Detail {color} Starter {slot}");
                var pool = (IDictionary)Call(career, "PracticeDraftPool", side, slot);
                var picked = Hero(Call(career, "PracticePick", side, slot));
                var current = detail.Find($"Center/{color}/Player/Current{color}/Hero/Hero/Icon").GetComponent<Image>();
                Require(current.sprite != null && Key($"Draft Detail {color} Hero {picked}").transform.Find("Icon")
                    .GetComponent<Image>().sprite == current.sprite, "Each side must show its own actual pick.");
                foreach (int id in pool.Keys)
                {
                    var card = Key($"Draft Detail {color} Hero {id}").transform;
                    string mastery = Ranks[pool[id] == null ? 0 : (int)Field(pool[id], "level")];
                    Require(card.Find("Level").GetComponent<Text>().text == mastery &&
                        card.Find("Disable").gameObject.activeSelf == locked.Contains(id),
                        "Mastery belongs to the inspected starter. The six bans and ten picks are marked on both sides.");
                }
            }
            yield return null;
            click("Draft Detail Blue Hero 1");
            var filter = detail.GetComponentsInChildren<Dropdown>().Single(item => item.name == "Draft Detail Blue Level");
            filter.value = 6;
            Require(!detail.GetComponentsInChildren<Button>().Any(item => item.name == "Draft Detail BtnDetail") &&
                detail.GetComponentsInChildren<Button>().Count(item => item.name.StartsWith("Draft Detail Red Hero ")) == 30,
                "Filtering must clear the previous hero without filtering the opposing side.");
            filter.value = 0;
            yield return null;
            click("Draft Detail Red Hero 1");
            yield return null;
            click("Draft Detail BtnDetail");
            yield return null;
            click("Next Career Catalog Hero");
            yield return null;
            click("Back from Career Hero Catalog");
            if ((bool)Read(career, "CanChoosePracticeDraftSkills"))
            {
                yield return null;
                click("Draft Detail BtnSkill");
                var skills = ((IEnumerable)Call(career, "PracticeDraftSkills", 0)).Cast<object>()
                    .Select(item => (int)Field(item, "index")).ToHashSet();
                var role = Call(career, "RoleFor", 0, 0);
                foreach (var skill in (IEnumerable)Field(role, "skills"))
                {
                    int index = (int)Field(skill, "index");
                    Require(Key($"Select Player Career Learned Skill {index}").IsInteractable() == skills.Contains(index),
                        "The teammate's own matching techniques alone can be selected.");
                }
                Require(!Key("Equip Selected Player Career Skill").IsInteractable(), "Opening the list cannot reapply the current skill.");
                yield return null;
                click("Close Player Career Skill Manage");
            }
            else
                Require(!detail.GetComponentsInChildren<Button>().Any(item => item.name == "Draft Detail BtnSkill"),
                    "The automatic tutorial must stay read-only.");
            yield return null;
            click("Draft Detail BtnBack");
            Require(!detail.gameObject.activeInHierarchy && File.ReadAllText(path) == before,
                "Inspecting players, paging and cancelling cannot write the checkpoint.");
        }

        internal static IEnumerable CheckSynergy(LegacyOpeningPreview host, object career, Action<string> click,
            string path, bool english)
        {
            string before = File.ReadAllText(path);
            var board = host.GetComponentsInChildren<RectTransform>().Single(t => t.name == "Original Player Career Draft Board");
            var panel = board.Find("ColloactionPanel");
            var picks = board.Find("PickPanel");
            var moves = ((IEnumerable)Read(career, "PracticeDraftDecisions")).Cast<object>().ToArray();
            string tip = board.Find("Tips").GetComponent<Text>().text;
            Button swap = null;
            int source = -1;
            yield return null;
            click("BtnCollocationView");
            Require(!picks.gameObject.activeSelf && panel.gameObject.activeInHierarchy &&
                board.Find("Bottom/BtnHeroView/Text").GetComponent<Text>().text ==
                    (english ? "Back to draft" : "返回禁选"),
                "The original BP switch must replace picks and expose the localized return action.");
            for (int side = 0; side < 2; side++)
            {
                string team = side == 0 ? "Blue" : "Red";
                var rows = panel.Find(team).GetComponent<ScrollRect>().content.Cast<Transform>()
                    .Where(t => t.gameObject.activeSelf).ToArray();
                var lineup = moves.Where(m => !(bool)Read(m, "IsBan") && (int)Read(m, "Side") == side)
                    .OrderBy(m => (int)Read(m, "Slot")).ToArray();
                int index = 0;
                foreach (var move in lineup)
                {
                    var stats = LegacyCareerChessCombatStats.LoadOriginal(Hero(move), 1, 401, 0, 0);
                    int partner = (int)Read(Read(stats, "Ally"), "Hero");
                    var ally = lineup.SingleOrDefault(other => Hero(other) == partner);
                    if (ally == null)
                        continue;
                    Transform Card(object pick) => picks.Find(side == 0 ? "PickBlue" : "PickRed")
                        .Find($"Player Career Draft {side} Pick {Read(pick, "Slot")}/Hero/Hero");
                    Require(index < rows.Length, "A same-team hero link is missing.");
                    var row = rows[index++];
                    string text = row.Find("Desc").GetComponent<Text>().text;
                    if (side == 0 && moves.Length == 16 && (bool)Read(career, "CanExchangePracticeHeroes"))
                    {
                        swap = row.Find("Exchange").GetComponent<Button>();
                        source = (int)Read(move, "Slot");
                        Require(swap.gameObject.activeInHierarchy && swap.IsInteractable(),
                            "A completed blue synergy must offer its owner's exchange button.");
                    }
                    else
                        Require(row.Find("Exchange") == null || !row.Find("Exchange").gameObject.activeSelf,
                            "Opponent and unfinished links must never offer a swap.");
                    Require(row.Find("Hero/Icon").GetComponent<Image>().sprite == Card(move).Find("Icon").GetComponent<Image>().sprite &&
                        row.Find("Hero/Level").GetComponent<Text>().text == Card(move).Find("Level").GetComponent<Text>().text &&
                        text.Contains(Card(ally).Find("Name").GetComponent<Text>().text) && text.Contains(english ? "Self:" : "自身"),
                        "Link owner, partner, language and mastery must follow the actual assignments.");
                }
                Require(index == rows.Length && panel.Find(team + "Empty").gameObject.activeSelf == (index == 0),
                    "Bans, opponents and stale links must not appear as allies.");
            }
            yield return null;
            click("BtnHeroView");
            Require(picks.gameObject.activeInHierarchy && !panel.gameObject.activeSelf &&
                board.Find("Tips").GetComponent<Text>().text == tip && before == File.ReadAllText(path),
                "Closing synergy must restore the draft without writing the slot.");
            if (swap != null)
            {
                yield return null;
                click("BtnCollocationView");
                swap.onClick.Invoke();
                Require(host.GetComponentsInChildren<Button>().Single(b => b.name == $"Receive Player Career Hero {source}")
                    .transform.Find("Select").gameObject.activeInHierarchy,
                    "The synergy arrow must offer the current owner, even after swapping and reloading.");
                yield return null;
                click($"Receive Player Career Hero {source}");
                Require(before == File.ReadAllText(path), "Cancelling from synergy must preserve the slot.");
            }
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
