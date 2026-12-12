using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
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
    public static class LegacyPlayerCareerValidation
    {
        private const string Running = "ESportsClub.ValidateStandalonePlayerCareer";
        private const string Failed = Running + ".Failed";
        private static IEnumerator validation;

        static LegacyPlayerCareerValidation() => EditorApplication.playModeStateChanged += PlayModeChanged;

        // Captured by calling both UICareerStartMatchBP AutoSelect methods in Steam build 3483620.
        [MenuItem("Tools/ESports Club/Validate Standalone Player Career Draft Parity")]
        public static void RunDraftParity()
        {
            ValidateDraftParity();
            if (Application.isBatchMode)
                EditorApplication.Exit(0);
        }

        internal static void ValidateDraftParity()
        {
            const string path = "Assets/Editor/LegacyPlayerCareerOriginalDraft.csv";
            var reference = AssetDatabase.LoadAssetAtPath<TextAsset>(path).text;
            var rules = typeof(LegacyOpeningPreview).Assembly.GetType("ESportsClub.Club.LegacyPlayerCareerDraftRules", true);
            var play = rules.GetMethod("Play", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            var lineup = new[] { 17, 20, 18, 21, 19, 0 };
            int cases = 0;
            foreach (string line in reference.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] fields = line.Split(',');
                int role = int.Parse(fields[0]), slot = int.Parse(fields[1]), seed = int.Parse(fields[2]);
                var members = (int[])lineup.Clone();
                (members[slot], members[5]) = (members[5], members[slot]);
                var moves = (IEnumerable)play.Invoke(null, new object[] { seed, members, role, 16 });
                string[] actual = moves.Cast<object>().Select(move =>
                {
                    const System.Reflection.BindingFlags flags =
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                    var type = move.GetType();
                    int hero = (int)type.GetProperty("HeroId", flags).GetValue(move);
                    if ((bool)type.GetProperty("IsBan", flags).GetValue(move))
                        return hero.ToString();
                    var skill = type.GetProperty("Skill", flags).GetValue(move);
                    int index = skill == null ? 0 : (int)skill.GetType().GetField("index").GetValue(skill);
                    return $"{hero}:{index}";
                }).ToArray();
                if (!actual.SequenceEqual(fields.Skip(3)))
                    throw new InvalidOperationException($"Career draft differs for role {role}, slot {slot}, seed {seed}: " +
                        $"actual {string.Join(",", actual)}; original {string.Join(",", fields.Skip(3))}.");
                cases++;
            }
            if (cases != 150)
                throw new InvalidOperationException($"Expected 150 original draft cases, found {cases}.");
            Debug.Log($"Standalone player career draft matched the original Steam runtime for {cases} cases.");
        }

        [MenuItem("Tools/ESports Club/Validate Standalone Player Career")]
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/LegacyOpeningLeaguePreview.unity");
            SessionState.SetBool(Running, true);
            SessionState.SetBool(Failed, false);
            EditorApplication.isPlaying = true;
        }

        private static void PlayModeChanged(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(Running, false))
                return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                validation = LegacyOpeningRegularSeasonValidation.ValidateStandalonePlayerCareer();
                EditorApplication.update += Step;
            }
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                bool failed = SessionState.GetBool(Failed, false);
                SessionState.EraseBool(Running);
                SessionState.EraseBool(Failed);
                if (Application.isBatchMode)
                    EditorApplication.Exit(failed ? 1 : 0);
            }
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
                SessionState.SetBool(Failed, true);
            }
            EditorApplication.update -= Step;
            EditorApplication.isPlaying = false;
        }
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static IEnumerator ValidateStandalonePlayerCareer()
        {
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            string directory = Path.Combine(Path.GetTempPath(), "es2027-player-validation-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                T Control<T>(string name) where T : Component =>
                    host.GetComponentsInChildren<T>().Single(control => control.name == name);
                void Click(string name)
                {
                    var control = Control<Button>(name);
                    Require(control.IsInteractable(), $"Player career action {name} must be available.");
                    control.onClick.Invoke();
                }
                void PointerClick(string name) => Pointer<Button>(name);
                void Pointer<T>(string name) where T : Selectable
                {
                    Canvas.ForceUpdateCanvases();
                    var control = Control<T>(name);
                    var rect = (RectTransform)control.transform;
                    var input = new PointerEventData(EventSystem.current)
                    {
                        button = PointerEventData.InputButton.Left,
                        position = RectTransformUtility.WorldToScreenPoint(control.GetComponentInParent<Canvas>().worldCamera,
                            rect.TransformPoint(rect.rect.center))
                    };
                    var hits = new System.Collections.Generic.List<RaycastResult>();
                    EventSystem.current.RaycastAll(input, hits);
                    Require(hits.Count != 0 && hits[0].gameObject.GetComponentInParent<T>() == control,
                        $"The original {name} must receive pointer input. Top hit: {hits.FirstOrDefault().gameObject?.name}.");
                    ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, input, ExecuteEvents.pointerClickHandler);
                }

                InvokeRegionalCup(host, "EnableCareerMenu", directory);
                Control<Button>("Back To Game Modes").onClick.Invoke();
                Control<Button>("Open Career Story Mode").onClick.Invoke();
                InvokeRegionalCup(host, "ShowCareerMenu", "");
                Click("Open Player Career");
                Require(!Control<Button>("Select Player Career Chapter 1").IsInteractable(),
                    "A clean career library must show the original first chapter qualification.");
                Click("Return from Player Career");

                var club = CreateLeague();
                var checkpoint = InvokeRegionalCup(club, "CaptureCheckpoint", club.OpeningDate);
                string clubFile = Path.Combine(directory, "legacy-opening.json");
                string clubData = JsonUtility.ToJson(checkpoint);
                File.WriteAllText(clubFile, clubData);
                Click("Open Player Career");
                Click("Select Player Career Chapter 1");
                Require(Control<Text>("Player Career Date").text.StartsWith("2017/04/08", StringComparison.Ordinal),
                    "The story must open on the original April 8 evening.");
                for (int i = 0; i < 4; i++) Click("Advance Player Career Story");
                Click("Player Career Dialogue Choice 0");
                for (int i = 0; i < 5; i++) Click("Advance Player Career Story");
                Click("Player Career Dialogue Choice 1");
                for (int i = 0; i < 5; i++) Click("Advance Player Career Story");
                Require(Directory.GetFiles(directory, "legacy-player-career.*.json").Length == 0,
                    "The phone and alternate dialogue branch must reach registration without a partial save.");
                var position = Control<Dropdown>("Player Career Position");
                Require(position.options.Count == 5 && !host.GetComponentsInChildren<Button>().Any(button => button.name == "Create Player Career Player"),
                    "Original registration must have five MOBA roles and require both names.");
                position.value = 4;
                void CheckRegistrationText(string fieldName, string value)
                {
                    var field = Control<InputField>(fieldName);
                    field.text = value;
                    LegacyCareerPreviewValidation.CheckText(field, value);
                }
                void SubmitRegistration() => InvokeRegionalCup(ReadRegionalCup(host, "playerCareer"), "ConfirmPreparationFromKeyboard");
                CheckRegistrationText("Player Career Name", "林舟");
                SubmitRegistration();
                Require(Directory.GetFiles(directory, "legacy-player-career.*.json").Length == 0,
                    "Return must not submit a registration with a missing ID.");
                CheckRegistrationText("Player Career ID", "Pilot");
                // The form was activated in this editor step. Dropdown.Start creates its fade runner.
                yield return null;
                position.Show();
                SubmitRegistration();
                Require(Directory.GetFiles(directory, "legacy-player-career.*.json").Length == 0,
                    "Return in the position list must not create a player.");
                position.Hide();
                float deadline = Time.realtimeSinceStartup + 3f;
                while (position.transform.Find("Dropdown List") != null && Time.realtimeSinceStartup < deadline)
                    yield return null;
                SubmitRegistration();

                string playerFile = Directory.GetFiles(directory, "legacy-player-career.*.json").Single();
                string slot = File.ReadAllText(playerFile);
                Require(slot.Contains("\"position\":4") && slot.Contains("\"node\":\"invite:40\"") &&
                    Control<Text>("Player Career Profile").text.Contains("2000") &&
                    Control<Text>("Player Career Profile").text.Contains("90/90"),
                    "Registration must capture the original selected position and starting player resources.");
                Click("Return to Player Career Chapters");
                Click("Open Player Career Saves");
                Click("Player Career Save Slot 0");
                Require(Control<Text>("Player Career Line").text.Contains("\u660e\u5929\u51c6\u65f6") && File.ReadAllText(playerFile) == slot,
                    "Loading the independent slot must resume the exact authored line.");
                for (int i = 0; i < 5; i++) Click("Advance Player Career Story");
                Require(Control<Text>("Player Career Date").text.StartsWith("2017/04/09", StringComparison.Ordinal),
                    "Rest must advance one day to the original morning at the club base.");
                for (int i = 0; i < 12; i++) Click("Advance Player Career Story");
                CheckRegistrationText("Player Career Team Name", "New Five");
                Click("Select Player Career Team Logo 3");
                SubmitRegistration();
                for (int i = 0; i < 5; i++) Click("Advance Player Career Story");
                yield return null;

                string final = File.ReadAllText(playerFile);
                string profile = Control<Text>("Player Career Profile").text;
                Require(final.Contains("\"node\":\"openingComplete\"") && final.Contains("\"logo\":\"teamlogo_8\"") &&
                    profile.Contains("New Five") && profile.Contains("\u8f85\u52a9    Pilot") && profile.Contains("\u66ff\u8865    \u9648\u7136") &&
                    File.ReadAllText(clubFile) == clubData,
                    "Team creation must preserve the original logo order and move only the replaced teammate to reserve.");
                Click("Return to Player Career Chapters");
                Click("Continue Player Career");
                Require(Control<Text>("Player Career Profile").text == profile,
                    "Continuing the standalone story must reload the real roster and terminal opening state.");

                void ReopenStory()
                {
                    InvokeRegionalCup(ReadRegionalCup(host, "playerCareer"), "Show");
                    Click("Continue Player Career");
                }
                object CurrentCareer() => ReadRegionalCup(ReadRegionalCup(host, "playerCareer"), "career");
                int Experience(int member) => (int)InvokeRegionalCup(CurrentCareer(), "GameExperience", member);
                int Understanding(int hero) => (int)InvokeRegionalCup(CurrentCareer(), "HeroUnderstanding", hero);
                int Stamina() => (int)ReadRegionalCup(CurrentCareer(), "Stamina");

                string oldSlot = Regex.Replace(final, ",\"(?:training|morningTraining|practice|practiceResult)\":\\{[^}]+\\}|,\"researchStep\":0", "");
                Require(!oldSlot.Contains("\"training\"") && !oldSlot.Contains("\"practice\""),
                    "The career validation must exercise the old v1 JSON shape.");
                File.WriteAllText(playerFile, oldSlot);
                ReopenStory();
                for (int i = 0; i < 6; i++) Click("Advance Player Career Story");
                Require(Stamina() == 90 && Experience(0) == 0 &&
                    host.GetComponentsInChildren<Text>().Any(text => text.text == "\u57fa\u672c\u8bad\u7ec3\u65b9\u68481"),
                    "An old founding checkpoint must reach the original training plan before changing resources.");
                Click("Confirm Player Career Training Plan");
                Require(host.GetComponentsInChildren<Button>().Count(button =>
                    button.name.StartsWith("Select Player Career Training Hero ", StringComparison.Ordinal)) == 30 &&
                    !host.GetComponentsInChildren<Button>().Any(button => button.name == "Confirm Player Career Training Hero"),
                    "Original plan 10001 must expose the full career hero roster and require a choice.");
                Click("Return to Player Career Training Plan");
                Click("Confirm Player Career Training Plan");
                ReopenStory();
                yield return null;
                Canvas.ForceUpdateCanvases();
                var tile = Control<Button>("Select Player Career Training Hero 28");
                tile.GetComponentInParent<ScrollRect>().verticalNormalizedPosition = 0f;
                Canvas.ForceUpdateCanvases();
                var tileRect = (RectTransform)tile.transform;
                var canvas = tile.GetComponentInParent<Canvas>();
                var pointer = new PointerEventData(EventSystem.current)
                {
                    position = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, tileRect.TransformPoint(tileRect.rect.center))
                };
                var hits = new System.Collections.Generic.List<RaycastResult>();
                EventSystem.current.RaycastAll(pointer, hits);
                Require(hits.Count != 0 && hits[0].gameObject.GetComponentInParent<Button>() == tile,
                    $"Hero pointer {pointer.position}, screen {Screen.width}x{Screen.height}, " +
                    $"tile bounds {tileRect.rect}, card bounds {((RectTransform)tileRect.parent).rect}, " +
                    $"target {tile.targetGraphic?.name}/{tile.targetGraphic?.raycastTarget}, " +
                    $"depth {tile.targetGraphic?.depth}, culled {tile.targetGraphic?.canvasRenderer.cull}, " +
                    $"hits {string.Join(", ", hits.Take(8).Select(hit => hit.gameObject.name))}.");
                Click("Select Player Career Training Hero 28");
                Click("Confirm Player Career Training Hero");
                Require(Stamina() == 90 && Understanding(28) == 0,
                    "Selecting the hero must persist it without pre-awarding training.");
                for (int i = 0; i < 4; i++) Click("Advance Player Career Story");
                Require(Stamina() == 50 && Experience(0) == 0 &&
                    host.GetComponentsInChildren<RectTransform>().Count(row =>
                        row.name.StartsWith("Player Career Training Receipt ", StringComparison.Ordinal)) == 6,
                    "Opening the original result must charge 40 action points and display all six team members.");
                string pendingReceipt = File.ReadAllText(playerFile);
                ReopenStory();
                Require(Stamina() == 50 && File.ReadAllText(playerFile) == pendingReceipt,
                    "Reloading the receipt before confirmation must not charge it twice.");
                Click("Confirm Player Career Training Result");
                var members = RegionalCupItems(InvokeRegionalCup(CurrentCareer(), "TeamMembers")).Cast<int>().ToArray();
                Require(Experience(0) == 4 && members.All(member => Experience(member) == 4) &&
                    Understanding(28) == 5 && Understanding(1) == 0 && Stamina() == 50,
                    "Confirmation must award the original experience to all six and five understanding only to the chosen hero.");
                for (int i = 0; i < 4; i++) Click("Advance Player Career Story");
                for (int i = 0; i < 7; i++) Click("Advance Player Career Research Tutorial");
                ReopenStory();
                Require(Control<Text>("Player Career Research Preview").text.Contains("500") &&
                    Control<Text>("Player Career Research Step").text == "8 / 20" && Understanding(1) == 0,
                    "The original temporary research demonstration must resume without minting 500 understanding.");
                for (int i = 7; i < 20; i++) Click("Advance Player Career Research Tutorial");
                for (int i = 0; i < 3; i++) Click("Advance Player Career Story");
                ReopenStory();
                Require(Control<Text>("Player Career Line").text.Contains("\u665a\u4e0a") &&
                    Stamina() == 50 && Understanding(28) == 5 && Understanding(1) == 0 && Experience(0) == 4 &&
                    File.ReadAllText(clubFile) == clubData,
                    "Finishing the tutorial must retain only earned rewards and land at the real first training-match boundary.");
                string prePractice = Regex.Replace(File.ReadAllText(playerFile), ",\"practice\":\\{[^}]+\\}", "");
                File.WriteAllText(playerFile, prePractice);
                ReopenStory();
                for (int i = 0; i < 5; i++) Click("Advance Player Career Story");
                Require(Control<Text>("Times").text.EndsWith("1/3", StringComparison.Ordinal) &&
                    host.GetComponentsInChildren<Text>().Any(text => text.text == "Gaint") &&
                    host.GetComponentsInChildren<RectTransform>().Count(item =>
                        item.name.StartsWith("Career Practice Opponent ", StringComparison.Ordinal)) == 5,
                    "The evening scene must offer the original single BO1 opponent with five named roles, and show the original practice count.");
                yield return null;
                PointerClick("Confirm Player Career Practice Opponent");
                Require(Control<RectTransform>("Career Practice Starter 0").Find("Name").GetComponent<Text>().text == "FFFFire" &&
                    Control<RectTransform>("Career Practice Rival 4").Find("Name").GetComponent<Text>().text == "BigEye" &&
                    Control<Text>("BO").text == "BO1", "The pre-match overview must expose both real five-player lineups.");
                yield return null;
                PointerClick("Swap Player Career Starter 0");
                Click("Choose Player Career Lineup Slot 5");
                ReopenStory();
                Require(Control<RectTransform>("Career Practice Starter 0").Find("Name").GetComponent<Text>().text == "Get" &&
                    Control<Text>("Player Career Practice Reserve").text.EndsWith("FFFFire", StringComparison.Ordinal),
                    "Swapping one starter with reserve must update both positions and persist through reload.");
                Click("Confirm Player Career Practice Lineup");
                Require(!Control<Button>("Edit Player Career Ban Priorities").IsInteractable(),
                    "The original automatic mode must leave manual priorities locked.");
                yield return null;
                PointerClick("Set Player Career Draft CustomAuto");
                Click("Edit Player Career Ban Priorities");
                yield return null;
                PointerClick("Select Player Career Draft Hero 9");
                Click("Select Player Career Draft Hero 5");
                Click("Confirm Player Career Hero Priorities");
                Click("Edit Player Career Pick Priorities 0");
                Click("Select Player Career Draft Hero 17");
                Click("Select Player Career Draft Hero 21");
                Click("Confirm Player Career Hero Priorities");
                ReopenStory();
                var bans = RegionalCupItems(ReadRegionalCup(CurrentCareer(), "PracticeBans")).Cast<int>();
                var picks = RegionalCupItems(InvokeRegionalCup(CurrentCareer(), "PracticePicks", 19)).Cast<int>();
                Require(bans.SequenceEqual(new[] { 9, 5 }) && picks.SequenceEqual(new[] { 17, 21 }),
                    "Confirming custom automatic BP must persist ordered ban and per-member pick preferences.");
                Click("Proceed to Player Career Draft Tutorial");
                ReopenStory();
                Require(ReadRegionalCup(CurrentCareer(), "EffectivePracticeDraftMode").ToString() == "Hand" &&
                    Control<Text>("Player Career First Draft Phase").text.Contains("Gaint") &&
                    Stamina() == 50 && Experience(0) == 4 && Understanding(28) == 5 &&
                    File.ReadAllText(clubFile) == clubData,
                    "The original first tutorial must open in Hand mode and resume without simulating or awarding a match.");
                yield return null;
                var originalRandom = UnityEngine.Random.state;
                UnityEngine.Random.InitState(20170409);
                PointerClick("Skip Player Career Draft Tutorial");
                UnityEngine.Random.state = originalRandom;
                var draftTimeout = EditorApplication.timeSinceStartup + 10;
                int Turn() => (int)ReadRegionalCup(CurrentCareer(), "PracticeDraftTurn");
                string[] Decisions() => RegionalCupItems(ReadRegionalCup(CurrentCareer(), "PracticeDraftDecisions"))
                    .Select(item => $"{ReadRegionalCup(item, "IsBan")}:{ReadRegionalCup(item, "Side")}:" +
                        $"{ReadRegionalCup(item, "Slot")}:{ReadRegionalCup(item, "HeroId")}").ToArray();
                while (Turn() < 4 && EditorApplication.timeSinceStartup < draftTimeout)
                    yield return null;
                int pausedTurn = Turn();
                var pausedHistory = Decisions();
                string pausedCheckpoint = File.ReadAllText(playerFile);
                Require(pausedTurn is >= 4 and < 16 && pausedHistory.Length == pausedTurn &&
                    pausedCheckpoint.Contains($"\"draftTurn\":{pausedTurn}"),
                    "The tutorial skip must commit each original draft turn before proceeding.");
                ReopenStory();
                Require(Turn() == pausedTurn && Decisions().SequenceEqual(pausedHistory) &&
                    File.ReadAllText(playerFile) == pausedCheckpoint,
                    "Reloading a partially played BP must retain the exact committed turns.");
                draftTimeout = EditorApplication.timeSinceStartup + 10;
                while (Turn() < 16 && EditorApplication.timeSinceStartup < draftTimeout)
                    yield return null;
                var completed = Decisions();
                var banOrder = new[] { "True:0:0", "True:1:0", "True:0:1", "True:1:1", "True:0:2", "True:1:2" };
                var pickOrder = new[] { "False:0:0", "False:1:0", "False:1:1", "False:0:1", "False:0:2",
                    "False:1:2", "False:1:3", "False:0:3", "False:0:4", "False:1:4" };
                Require(Turn() == 16 && completed.Take(6).Select(WithoutHero).SequenceEqual(banOrder) &&
                    completed.Skip(6).Select(WithoutHero).SequenceEqual(pickOrder) &&
                    completed.Select(item => int.Parse(item.Split(':')[3])).Distinct().Count() == 16,
                    "First practice must produce six legal bans and ten unique picks in original order.");
                string completedCheckpoint = Regex.Replace(File.ReadAllText(playerFile),
                    ",\"(?:setupUnlocked|talent|talentChanged|duties|tactics|customLanes)\":(?:null|0|false|\\[\\])", "");
                File.WriteAllText(playerFile, completedCheckpoint);
                ReopenStory();
                Require(completedCheckpoint.Contains("\"node\":\"practice:duty\"") &&
                    Control<Text>("Player Career Practice Duty Assignments").text.Contains("\u804c\u8d23") &&
                    Decisions().SequenceEqual(completed) && File.ReadAllText(playerFile) == completedCheckpoint,
                    "The original duties panel must resume from a checkpoint written before preparation fields existed.");
                Require(Enumerable.Range(0, 5).Select(position => Control<Dropdown>($"Player Career Duty {position}").value)
                    .SequenceEqual(new[] { 2, 1, 0, 3, 4 }), "The first practice loads the authored default duties.");
                var originalDuty = Control<Text>("Player Career Practice Duty Assignments").transform.parent.parent;
                var assignments = originalDuty.Find("Content").Cast<Transform>()
                    .Select(item => item.Find("Text").GetComponent<Text>().text);
                Require(assignments.SequenceEqual(Control<Dropdown>("Player Career Duty 0").options.Select(option => option.text)) &&
                    Control<Dropdown>("Player Career Duty 0").transform.parent.Find("Role/Name").gameObject.activeInHierarchy,
                    "Every original duty heading and starter name must be visible with its matching data.");
                Control<Dropdown>("Player Career Duty 0").value = 0;
                Control<Dropdown>("Player Career Duty 1").value = 0;
                Require(Control<Dropdown>("Player Career Duty 1").value == 1,
                    "The original rear assault duty must have at most two players.");
                ReopenStory();
                Require(Control<Dropdown>("Player Career Duty 0").value == 0 &&
                    File.ReadAllText(playerFile).Contains("\"duties\":[0,1,0,3,4]"),
                    "The accepted duty changes must survive reopening the slot.");
                yield return null;
                PointerClick("Player Career Preparation Tab BP");
                Require(Control<RectTransform>("Player Career Draft 1 Pick 4").Find("Hero/Hero/Icon").GetComponent<Image>().sprite != null,
                    "A completed draft must be reviewable from the original preparation tabs.");
                yield return null;
                PointerClick("Return to Player Career Preparation");
                yield return null;
                PointerClick("Continue Player Career Preparation");
                Require(Control<Text>("Player Career Preparation Tutorial Dialogue").text.Contains("\u5929\u8d4b"),
                    "The original talent tutorial must follow the duties tutorial.");
                var offered = Control<Button>("Select Player Career Talent");
                Require(offered.transform.Find("Skill/Icon").GetComponent<Image>().sprite != null &&
                    offered.transform.Find("Skill/Cost").GetComponent<Text>().text.StartsWith("\u7cbe\u795e"),
                    "The authored talent must show its original icon and spirit cost.");
                bool eligible = offered.IsInteractable();
                if (eligible)
                {
                    yield return null;
                    PointerClick("Remove Player Career Talent");
                    ReopenStory();
                    Require((int)InvokeRegionalCup(CurrentCareer(), "PracticeSelectedTalent", 0, 4) == 0,
                        "Removing a talent from the player slot must survive reopening.");
                    yield return null;
                    PointerClick("Select Player Career Talent");
                    Require((int)InvokeRegionalCup(CurrentCareer(), "PracticeSelectedTalent", 0, 4) == 5004,
                        "A compatible original talent must be selectable again.");
                }
                else
                    Require(offered.transform.Find("Disabled").gameObject.activeInHierarchy,
                        "The original hero-class requirement must disable an incompatible talent.");
                yield return null;
                PointerClick("Player Career Talent Player 0");
                Require(!host.GetComponentsInChildren<Button>().Any(button => button.name == "Select Player Career Talent"),
                    "Career mode permits editing only the personally controlled player's talent.");
                PointerClick("Continue Player Career Preparation");
                Require(Control<Toggle>("Player Career Tactic Control 1").isOn &&
                    Control<Dropdown>("Player Career Tactic MidRoam").value == 2,
                    "The original tutorial defaults to controlling the whole team and choosing roams based on the match.");
                yield return null;
                Pointer<Toggle>("Player Career Tactic Control 0");
                Pointer<Toggle>("Player Career Tactic KeyPeriod 1");
                Control<Dropdown>("Player Career Tactic MidRoam").value = 0;
                Control<Dropdown>("Player Career Tactic Defense").value = 2;
                Pointer<Toggle>("Player Career Tactic CustomLane 1");
                yield return null;
                Pointer<Toggle>("Player Career Custom Lane 2 0");
                Pointer<Toggle>("Player Career Custom Lane 1 2");
                ReopenStory();
                Require(Control<Toggle>("Player Career Tactic Control 0").isOn &&
                    Control<Toggle>("Player Career Tactic KeyPeriod 1").isOn &&
                    Control<Toggle>("Player Career Custom Lane 2 0").isOn &&
                    !Control<Toggle>("Player Career Custom Lane 1 2").isOn &&
                    Control<Dropdown>("Player Career Tactic MidRoam").value == 0 &&
                    Control<Dropdown>("Player Career Tactic Defense").value == 2,
                    "The serialized tactics and custom-lane toggles must round-trip on the authentic panel.");
                yield return null;
                originalRandom = UnityEngine.Random.state;
                UnityEngine.Random.InitState(1729);
                PointerClick("Start Player Career Practice Match");
                UnityEngine.Random.state = originalRandom;
                var setup = ReadRegionalCup(CurrentCareer(), "PracticeChessSetup");
                var blue = RegionalCupItems(ReadRegionalCup(setup, "Blue")).ToArray();
                var red = RegionalCupItems(ReadRegionalCup(setup, "Red")).ToArray();
                var plan = RegionalCupItems(ReadRegionalCup(setup, "TeamInstruction")).Cast<int>().ToArray();
                Require((int)ReadRegionalCup(setup, "OpponentId") == 100 && blue.Length == 5 && red.Length == 5 &&
                    (int)ReadRegionalCup(blue[0], "Duty") == 0 && (int)ReadRegionalCup(blue[4], "TalentId") == (eligible ? 5004 : 0) &&
                    (int)ReadRegionalCup(red[0], "Duty") == 0 &&
                    plan.SequenceEqual(new[] { 0, 1, 0, 0, 0, 1, 25664, 2, 1, 0 }),
                    "Entering the practice must hand off the locked original roles, heroes, talents and raw tactical instruction.");
                var readyCheckpoint = File.ReadAllText(playerFile);
                ReopenStory();
                Require(readyCheckpoint.Contains("\"node\":\"practice:chess\"") &&
                    ReadRegionalCup(CurrentCareer(), "PracticeChessSetup") != null &&
                    File.ReadAllText(playerFile) == readyCheckpoint && Stamina() == 50 && Experience(0) == 4 &&
                    Understanding(28) == 5 && File.ReadAllText(clubFile) == clubData,
                    "The prepared handoff must resume without awarding an unplayed practice match.");
                var careerView = ReadRegionalCup(host, "playerCareer");
                var loading = Control<RectTransform>("Original Player Career Match Loading");
                Require(loading.GetComponent<CanvasGroup>() != null &&
                    loading.Find("GameBoard/txt_hintInfo").GetComponent<Text>().text.StartsWith("技巧与提示"),
                    "Starting a confirmed practice must use the original loading screen and tips.");
                InvokeRegionalCup(careerView, "AdvancePracticeMatch", 2f);
                Require(loading.gameObject.activeSelf && loading.GetComponent<CanvasGroup>().alpha == 1f,
                    "The original loading screen must fade in and hold for three seconds.");
                InvokeRegionalCup(careerView, "AdvancePracticeMatch", 1.1f);
                var spectator = Control<RectTransform>("Original Player Career Match Spectator");
                var clock = spectator.Find("GameScoreBoard/stat/Time").GetComponent<Text>();
                Require(!loading.gameObject.activeSelf &&
                    spectator.Find("Map Area/Battlefield/Heroes").childCount == 10 && clock.text == "01:00",
                    "The original career HUD must open on the live map with ten starters at the original starting minute.");
                InvokeRegionalCup(careerView, "AdvancePracticeMatch", .5f);
                Require(clock.text != "01:00", "The visible clock must advance only with live simulation ticks.");
                var replaySeed = (int)InvokeRegionalCup(CurrentCareer(), "PreparePracticeSimulationSeed");
                Require(replaySeed > 0 && readyCheckpoint.Contains($"\"simulationSeed\":{replaySeed}"),
                    "The practice simulation seed must be written independently of the draft seed.");
                var practiceStart = ReadRegionalCup(careerView, "practiceMatch");
                var startTick = (int)ReadRegionalCup(practiceStart, "TickCount");
                InvokeRegionalCup(careerView, "ExitPracticeMatch");
                Require(!spectator.gameObject.activeSelf, "Returning from live practice must release the old spectator.");
                ReopenStory();
                InvokeRegionalCup(careerView, "AdvancePracticeMatch", 3.1f);
                Require((int)InvokeRegionalCup(CurrentCareer(), "PreparePracticeSimulationSeed") == replaySeed &&
                    (int)ReadRegionalCup(ReadRegionalCup(careerView, "practiceMatch"), "TickCount") < startTick &&
                    File.ReadAllText(playerFile) == readyCheckpoint,
                    "Continuing after a stopped match must restart the same prepared match without awarding progress.");
                practiceStart = ReadRegionalCup(careerView, "practiceMatch");
                for (int i = 0; i < 60 && ReadRegionalCup(practiceStart, "PendingEncounter") == null; i++)
                    InvokeRegionalCup(careerView, "AdvancePracticeMatch", 4f);
                Require(ReadRegionalCup(practiceStart, "PendingEncounter") != null,
                    $"The authored starting roster must reach a real combat event in the early map (seed {replaySeed}).");
                int encounterTick = (int)ReadRegionalCup(practiceStart, "TickCount");
                InvokeRegionalCup(careerView, "AdvancePracticeMatch", 1.1f);
                var encounter = Control<RectTransform>("Original Player Career Encounter");
                var eventInput = (LegacyCareerChessEventInput)ReadRegionalCup(
                    ReadRegionalCup(practiceStart, "PendingEncounter"), "BoardInput");
                Require(encounter.Find("Blue").Cast<Transform>().Count(item => item.gameObject.activeSelf) == eventInput.Blue.Count &&
                    encounter.Find("Red").Cast<Transform>().Count(item => item.gameObject.activeSelf) == eventInput.Red.Count,
                    "The original battle prompt must use the real event participants instead of the entire draft.");
                InvokeRegionalCup(careerView, "AdvancePracticeMatch", .85f);
                yield return null;
                var buttons = encounter.Find("Buttons");
                var attack = eventInput.AttackingSide == 0 && eventInput.Kind != LegacyCareerChessEventKind.Teamfight
                    ? buttons.Find("BtnAttack") : buttons.Find("BtnConfirm");
                PointerClick(attack.name);
                var board = (LegacyCareerChessBoard)ReadRegionalCup(careerView, "practiceBoard");
                Require(board != null && board.CanFight && eventInput.Blue.All(actor => !actor.IsManual),
                    "This mid-game-focus setup must enter a playable early fight in automatic mode.");
                InvokeRegionalCup(careerView, "AdvancePracticeMatch", 4f);
                Require((int)ReadRegionalCup(practiceStart, "TickCount") == encounterTick,
                    "The real map must remain frozen while the event board is open.");
                var chessView = ReadRegionalCup(careerView, "practiceChess");
                Func<bool> simulateAction = () =>
                {
                    board.Advance(.25f);
                    return board.TryAutoTurn() || board.IsComplete;
                };
                for (int i = 0; i < 2000 && board.Outcome == null; i++)
                    InvokeRegionalCup(chessView, "Run", simulateAction);
                Require(board.Outcome != null && board.Outcome.Participants.Any(actor => actor.DamageDealt > 0f),
                    "The real event must earn a chess outcome from actual damage.");
                yield return null;
                PointerClick("Finish Player Career Chess Encounter");
                Require(ReadRegionalCup(practiceStart, "PendingEncounter") == null &&
                    File.ReadAllText(playerFile) == readyCheckpoint,
                    "Accepting the board result must resume the map without completing the entire practice checkpoint.");
                InvokeRegionalCup(careerView, "AdvancePracticeMatch", .5f);
                Require((int)ReadRegionalCup(practiceStart, "TickCount") > encounterTick,
                    "The same map must advance after writing back the actual board outcome.");
                Debug.Log($"Standalone career Play Mode passed: original preparation and loading, live map event at tick {encounterTick}, chess and return to practice.");

                string WithoutHero(string item) => item.Substring(0, item.LastIndexOf(':'));
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}
