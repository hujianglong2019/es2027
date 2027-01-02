using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
    public static class LegacyPlayerCareerLadderValidation
    {
        private const string Key = "ESportsClub.PlayerCareerLadder";
        private static IEnumerator test;

        static LegacyPlayerCareerLadderValidation() => EditorApplication.playModeStateChanged += OnModeChanged;

        [MenuItem("Tools/ESports Club/Validate Original Career Ladder")]
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/LegacyOpeningLeaguePreview.unity");
            SessionState.SetBool(Key, true);
            SessionState.SetBool(Key + ".Failed", false);
            EditorApplication.isPlaying = true;
        }

        private static void OnModeChanged(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(Key, false))
                return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                test = LegacyOpeningRegularSeasonValidation.ValidatePlayerCareerLadder();
                EditorApplication.update += Step;
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                bool failed = SessionState.GetBool(Key + ".Failed", false);
                SessionState.EraseBool(Key);
                SessionState.EraseBool(Key + ".Failed");
                if (Application.isBatchMode)
                    EditorApplication.Exit(failed ? 1 : 0);
            }
        }

        private static void Step()
        {
            try
            {
                if (test.MoveNext())
                    return;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                SessionState.SetBool(Key + ".Failed", true);
            }
            EditorApplication.update -= Step;
            EditorApplication.isPlaying = false;
        }
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        private static string LadderEveningFixture()
        {
            var day = LegacyCareerPracticeMatchValidation.PracticeFixture(1, false).Replace("practice:chess", "evening3:free");
            return day[..^1] + ",\"practiceResult\":{\"tick\":800,\"winnerSide\":0,\"reason\":0,\"playerStress\":25}," +
                "\"morningTraining\":{\"plan\":10001,\"hero\":28,\"charged\":true,\"settled\":true}," +
                "\"thirdEvening\":{\"unlocked\":true}}";
        }

        internal static IEnumerator ValidatePlayerCareerLadder()
        {
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var random = UnityEngine.Random.state;
            const string languageKey = "ESC2027.Language";
            bool hadLanguage = PlayerPrefs.HasKey(languageKey);
            int originalLanguage = PlayerPrefs.GetInt(languageKey);
            string directory = Path.Combine(Path.GetTempPath(), "es2027-career-ladder-check-" + Guid.NewGuid().ToString("N"));
            string file = Path.Combine(directory, "legacy-player-career." + Guid.NewGuid().ToString("N") + ".json");
            Directory.CreateDirectory(directory);
            try
            {
                // This opens an older April 10 checkpoint with no ladder state. A preexisting Gaint
                // result supplies the evening stage; every later ladder result is produced by real board actions.
                PlayerPrefs.SetInt(languageKey, 0);
                var day = LadderEveningFixture();
                File.WriteAllText(file, day);
                InvokeRegionalCup(host, "EnableCareerMenu", directory);
                InvokeRegionalCup(host, "OpenPlayerCareer");
                var view = ReadRegionalCup(host, "playerCareer");
                Open();
                OpenLadder();
                Require(Visible("Original Player Career Evening Ladder") && Value<int>("LadderScore") == 2000,
                    "An older checkpoint must open the original ladder with its original starting rank.");
                int initialStamina = Value<int>("Stamina");
                float initialStress = Value<float>("Stress");
                int initialMoney = Value<int>("Money");
                float initialExperience = ValueWithArg<float>("AccumulatedExperience", 0);
                int initialUnderstanding = ValueWithArg<int>("HeroUnderstanding", 1);
                Click("Start Player Career Ladder");
                Require(Visible("Original Player Career Ladder Heroes"), "Ladder Start must use the original champion picker.");
                Click("Filter Player Career Ladder Role 1");
                Click("Filter Player Career Ladder Role 0");
                int previewStars = ValueWithArg<int>("PlayerHeroMastery", 1);
                var ranks = new[] { "路人", "普通职业", "职业高手", "职业顶级", "王者级", "传奇级" };
                Require(host.GetComponentsInChildren<Button>()
                    .Single(button => button.name == "Select Player Career Ladder Hero 1")
                    .transform.parent.Find("Level").GetComponent<Text>().text == ranks[previewStars],
                    "The original ladder card must display the advertised mastery tier.");
                Click("Select Player Career Ladder Hero 1");
                Click("Filter Player Career Ladder Role 2");
                var ladderPicker = ReadRegionalCup(ReadRegionalCup(view, "eveningLadder"), "heroes");
                var ladderSort = (Dropdown)ReadRegionalCup(ladderPicker, "sort");
                ladderSort.value = 1;
                var mageOrder = new[] { 1, 2, 11, 12, 13, 14, 15, 16, 17, 18, 30 }
                    .OrderByDescending(id => ValueWithArg<int>("PlayerHeroMastery", id)).ThenBy(id => id).ToArray();
                // Let newly shown graphics register before raycasting in batch Play Mode.
                yield return null;
                var hovered = host.GetComponentsInChildren<Button>().Single(button =>
                    button.name == $"Select Player Career Ladder Hero {mageOrder[0]}");
                ExecuteEvents.Execute(hovered.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
                Click("Inspect Player Career Ladder Hero");
                var ladderSheet = ReadRegionalCup(ladderPicker, "details");
                Require((int)ReadRegionalCup(ladderSheet, "selected") == mageOrder[0] && Visible("Career Hero Catalog"),
                    "The detail button must follow the hovered hero without replacing the ranked pick.");
                yield return null;
                Click("Next Career Catalog Hero");
                InvokeRegionalCup(view, "ConfirmPreparationFromKeyboard");
                Require((int)ReadRegionalCup(ladderSheet, "selected") == mageOrder[1] && !Value<bool>("HasPendingLadder"),
                    "Page in mastery order within the mage filter. Return on a sheet must not roll an encounter.");
                InvokeRegionalCup(view, "ExitPracticeMatch");
                Require(Visible("Original Player Career Ladder Heroes") && !Visible("Career Hero Catalog") &&
                    (int)ReadRegionalCup(ladderPicker, "chosen") == 1 && ladderSort.value == 1 &&
                    (int)ReadRegionalCup(ladderPicker, "category") == 2 && File.ReadAllText(file) == day,
                    "Escape must leave only the sheet, keeping the choice, category, sort and unspent save.");
                UnityEngine.Random.InitState(1729);
                int expectedSeed = UnityEngine.Random.Range(1, int.MaxValue);
                UnityEngine.Random.InitState(1729);
                using (File.Open(file + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None))
                {
                    Click("Confirm Player Career Ladder Hero");
                    InvokeRegionalCup(view, "ConfirmPreparationFromKeyboard");
                    yield return null;
                    Click("Retry Player Career Ladder Save");
                    Require(Visible("Player Career Ladder Save Error") && !Value<bool>("HasPendingLadder") &&
                        File.ReadAllText(file) == day, "A failed hero retry must keep the original save and block the picker.");
                }
                yield return null;
                Click("Retry Player Career Ladder Save");
                Require((int)ReadRegionalCup(ReadRegionalCup(Career(), "ActiveLadderAttempt"), "seed") == expectedSeed,
                    "Retry must not reroll the encounter.");
                Require(Visible("Original Player Career Ladder Encounter Offer") && Value<int>("Stamina") == initialStamina,
                    "The randomly selected encounter prompt must appear before any stamina is charged.");
                string offered = File.ReadAllText(file);
                yield return null;
                Click("Return From Saved Ladder");
                Require(Visible("Continue Player Career"), "The offer must return to the menu without starting a board.");
                Open();
                EnsureOpen();
                Require(Visible("Original Player Career Ladder Encounter Offer") && File.ReadAllText(file) == offered,
                    "Reloading the offer must not reroll the encounter.");
                yield return null;
                using (File.Open(file + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None))
                {
                    Click("Player Career Ladder Control Team");
                    yield return null;
                    Click("Cancel Player Career Ladder Save");
                    Require(Visible("Original Player Career Ladder Encounter Offer") && File.ReadAllText(file) == offered,
                        "Cancel must keep the saved offer, without starting the selected control mode.");
                    yield return null;
                    Click("Player Career Ladder Control Automatic");
                    Require(!Visible("Running Player Career Ladder Match") && Value<int>("Stamina") == initialStamina,
                        "Autoplay cannot run before the control choice commits.");
                }
                yield return null;
                Click("Retry Player Career Ladder Save");
                Require(Visible("Save Automatic Ladder Progress"), "Retry must start the selected automatic board.");

                double deadline = Time.realtimeSinceStartupAsDouble + 20;
                int pendingPoints;
                using (File.Open(file + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None))
                {
                    while (!Visible("Player Career Ladder Save Error") && Time.realtimeSinceStartupAsDouble < deadline)
                        yield return null;
                    Require(Visible("Player Career Ladder Save Error") && Value<int>("Stamina") == initialStamina,
                        "A real save lock must leave the finished battle recoverable and the checkpoint untouched.");
                    pendingPoints = (int)ReadRegionalCup(ReadRegionalCup(Career(), "ladderReceipt"), "points");
                }
                yield return null;
                Click("Retry Player Career Ladder Save");
                string savedBattle = File.ReadAllText(file);
                var battleSheet = host.GetComponentsInChildren<RectTransform>().Single(item => item.name == "BattleResult");
                Require(Visible("Player Career Chess Results") && !Visible("Original Player Career Ladder Result") &&
                    !Visible("Save Automatic Ladder Progress") && !battleSheet.Find("Warning").gameObject.activeSelf &&
                    !battleSheet.Find("Top/clubicon1").gameObject.activeSelf && !battleSheet.Find("Top/clubicon2").gameObject.activeSelf,
                    "Retry must open the completed battle before points, without the autoplay overlay.");
                yield return null;
                foreach (var frame in LegacyCareerChessViewValidation.WaitForResultRows(battleSheet))
                    yield return frame;
                Click("Player Career Chess Result 0");
                Require(Visible("Resume Player Career Chess") &&
                    !host.GetComponentsInChildren<Button>().Single(item => item.name == "Finish Player Career Chess Encounter").IsInteractable(),
                    "Reviewing a ladder participant must block the underlying receipt action.");
                yield return null;
                Click("Player Career Chess Full Profile");
                yield return null;
                Click("Show Career Combatant Base");
                InvokeRegionalCup(view, "ExitPracticeMatch");
                Require(!Visible("Career Combatant Sheet") && Visible("Resume Player Career Chess") &&
                    !Visible("Original Player Career Ladder Result") && File.ReadAllText(file) == savedBattle,
                    "Leaving a result profile must restore the roster before points without confirming the receipt.");
                InvokeRegionalCup(view, "ExitPracticeMatch");
                Require(!Visible("Resume Player Career Chess") && Visible("Player Career Chess Results"),
                    "Back must return to battle results before showing points.");
                yield return null;
                Click("Finish Player Career Chess Encounter");
                Require(File.ReadAllText(file) == savedBattle, "Reviewing a result must not reroll or confirm ladder rewards.");
                Require(Visible("Original Player Career Ladder Result"), "The fully automatic board must finish to the original ladder receipt.");
                var ladder = ReadRegionalCup(view, "eveningLadder");
                var board = (LegacyCareerChessBoard)ReadRegionalCup(ladder, "board");
                var outcome = board.Outcome;
                Require(board.Capture().Pieces.Single(piece => piece.Participant.MemberId == 0).Participant.SkillStars == previewStars,
                    "After reloading the offer, the ladder participant must have the mastery advertised by the hero card.");
                Require(outcome != null && outcome.Participants.Any(actor => actor.DamageDealt > 0) &&
                    outcome.Participants.Single(actor => actor.MemberId == 0).HeroId == 1,
                    "The actual terminal board must contain a played outcome for the chosen hero.");
                var pointsText = host.GetComponentsInChildren<Text>().Single(label => label.name == "Player Career Ladder Result Points");
                int points = int.Parse(pointsText.text);
                bool won = outcome.WinnerSide == 0;
                Require(points == pendingPoints && (won ? points is >= 15 and <= 19 : points is >= -5 and <= -1) &&
                    pointsText.verticalOverflow == VerticalWrapMode.Overflow &&
                    host.GetComponentsInChildren<Text>().Single(label => label.name == "Player Career Ladder Result Score").verticalOverflow == VerticalWrapMode.Overflow,
                    "The original score roll must survive a write retry and remain visible in the original receipt.");
                string beforeConfirm = File.ReadAllText(file);
                Require(Value<int>("Stamina") == initialStamina - 10 && Mathf.Approximately(Value<float>("Stress"), initialStress + 10)
                    && Value<int>("LadderScore") == 2000 && ValueWithArg<float>("AccumulatedExperience", 0) == initialExperience,
                    "The terminal board must charge resources once and keep payout pending confirmation.");
                yield return null;
                Click("Return From Saved Ladder");
                Require(Visible("Continue Player Career"), "An unclaimed receipt must be able to leave for the menu.");
                Click("Continue Player Career");
                Require(Visible("Original Player Career Ladder Result") && File.ReadAllText(file) == beforeConfirm,
                    "The pending receipt must reload without simulating a second match.");
                using (File.Open(file + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None))
                {
                    Click("Confirm Player Career Ladder Result");
                    InvokeRegionalCup(view, "ExitPracticeMatch");
                    Require(Visible("Original Player Career Ladder Result") && File.ReadAllText(file) == beforeConfirm &&
                        Value<int>("LadderScore") == 2000 && Value<int>("Stamina") == initialStamina - 10,
                        "Escape must restore the unclaimed receipt after a failed payout.");
                    Click("Confirm Player Career Ladder Result");
                }
                yield return null;
                Click("Retry Player Career Ladder Save");
                Require(Value<int>("LadderScore") == 2000 + points && Value<int>("Money") == initialMoney &&
                    ValueWithArg<float>("AccumulatedExperience", 0) == initialExperience + (won ? 1 : 0) &&
                    ValueWithArg<int>("HeroUnderstanding", 1) == initialUnderstanding + (won ? 1 : 0),
                    "Confirming must commit the actual rank, experience and selected hero understanding once.");
                Require(!(bool)InvokeRegionalCup(Career(), "TryConfirmLadderResult"),
                    "The same receipt must not be claimable twice.");
                string confirmed = File.ReadAllText(file);
                const string costNext = "Advance Player Career Ladder Intro";
                foreach (string expectedCost in new[] { "行动值减少 10。", "压力增加 10。", "继续天梯练习吗？" })
                {
                    yield return null;
                    var subtitle = host.GetComponentsInChildren<Button>().Single(b => b.name == costNext)
                        .transform.parent.Find("SubtitlesGroup");
                    if (!subtitle.Find("WaitInput").gameObject.activeInHierarchy)
                    {
                        Click(costNext);
                        yield return null;
                    }
                    Require(subtitle.Find("Speech").GetComponent<Text>().text == expectedCost &&
                        !Visible("Finish Player Career Ladder Training") && !Visible("Continue Player Career Ladder Training"),
                        "Present the paid cost and ask before enabling either choice.");
                    Click(costNext);
                }
                Require(Visible("Finish Player Career Ladder Training") && !Visible("Return From Saved Ladder") &&
                    !Visible("Player Career Ladder Control Automatic") && File.ReadAllText(file) == confirmed,
                    "A committed receipt must show the actual cost and replace encounter controls.");
                yield return null;
                Click("Continue Player Career Ladder Training");
                Require(Visible("Original Player Career Evening Ladder") && File.ReadAllText(file) == confirmed,
                    "Playing again must first show goals without charging or selecting another hero.");
                Open();
                Require(Value<int>("LadderScore") == 2000 + points && File.ReadAllText(file) == confirmed,
                    "The settled balance must survive loading without any rewrite.");

                OpenLadder();
                Click("Start Player Career Ladder");
                Click("Select Player Career Ladder Hero 1");
                Click("Confirm Player Career Ladder Hero");
                string beforeIntro = File.ReadAllText(file);
                for (int step = 0; step < 4 && Visible("Advance Player Career Ladder Intro"); step++)
                {
                    yield return null;
                    Click("Advance Player Career Ladder Intro");
                }
                Require(Visible("Player Career Ladder Control Player") && beforeIntro == File.ReadAllText(file),
                    "Completing the two ladder subtitles must not redraw the match.");
                yield return null;
                Click("Player Career Ladder Control Player");
                var manual = (LegacyCareerChessBoard)ReadRegionalCup(ReadRegionalCup(view, "eveningLadder"), "board");
                var pieces = manual.Capture().Pieces;
                Require(Visible("Original Player Career Chess") &&
                    pieces.Count(piece => piece.Participant.IsManual) == 1 &&
                    pieces.Single(piece => piece.Participant.IsManual).Participant.MemberId == 0,
                    "Focus on oneself must open the actual board with only the player under manual control.");
                Open();
                EnsureOpen();
                var restarted = (LegacyCareerChessBoard)ReadRegionalCup(ReadRegionalCup(view, "eveningLadder"), "board");
                Require(restarted.Capture().Pieces.Select(piece => (piece.Participant.HeroId, piece.Location))
                    .SequenceEqual(pieces.Select(piece => (piece.Participant.HeroId, piece.Location))) &&
                    Value<int>("Stamina") == initialStamina - 10,
                    "Reloading a live board must reconstruct the same offer, starting positions and uncharged cost.");
                Require(Visible("Original Chess Tutorial") && Visible("Confirm Chess Tutorial"),
                    "The first manual ladder match needs its guide even if closed before confirming.");
                for (int page = 1; page <= 3; page++)
                {
                    yield return null;
                    Require(Visible("Original Chess Tutorial") &&
                        restarted.Capture().Pieces.Select(piece => piece.Location).SequenceEqual(pieces.Select(piece => piece.Location)),
                        "Teaching must freeze the original board.");
                    Click("Confirm Chess Tutorial");
                }
                Require(!Visible("Original Chess Tutorial"), "Third confirmation must resume the board.");
                // Save an actual action phase rather than a freshly created encounter.
                for (int step = 0; step < 1000 && (restarted.Capture().ActivePiece?.Participant.IsManual != true ||
                    restarted.GetLegalMoves().Count == 0); step++)
                    Followup(restarted);
                Require(restarted.Capture().ActivePiece?.Participant.IsManual == true && restarted.GetLegalMoves().Count > 0,
                    "The resumption fixture must reach a manual turn with legal moves.");
                yield return null;
                var originalView = MoveAfterRotation(restarted);
                var storedFrame = restarted.Capture();
                var targets = restarted.GetLegalAttackTargets().ToArray();
                var talents = restarted.GetLegalTalentTargets().ToArray();
                string beforeMoveSave = File.ReadAllText(file);
                using (File.Open(file + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None))
                {
                    Click("Save Player Career Chess Progress");
                    yield return null;
                    Click("Cancel Player Career Ladder Save");
                    Require(Visible("Original Player Career Chess") && restarted.CanUndoMove &&
                        ReferenceEquals(restarted, ReadRegionalCup(ReadRegionalCup(view, "eveningLadder"), "board")) &&
                        File.ReadAllText(file) == beforeMoveSave, "Cancel must resume the same board with undo intact.");
                    Click("Save Player Career Chess Progress");
                }
                yield return null;
                Click("Retry Player Career Ladder Save");
                string duringBattle = File.ReadAllText(file);
                Require(duringBattle.Contains("\"seenChessTutorial\":true"),
                    "The manual save should remember all three tutorial pages.");
                Require(duringBattle.Contains("\"replayVersion\":1") && !Visible("Original Player Career Chess") &&
                    Visible("Continue Player Career") && !Visible("Open Player Career Evening Coach"),
                    "The board save action must write the in-progress journal and return to the career.");
                PlayerPrefs.SetInt(languageKey, 0);
                Open();
                EnsureOpen();
                Require(!Visible("Original Chess Tutorial"), "A resumed match must not repeat completed lessons.");
                var resumed = (LegacyCareerChessBoard)ReadRegionalCup(ReadRegionalCup(view, "eveningLadder"), "board");
                var resumedFrame = resumed.Capture();
                var rotate = host.GetComponentsInChildren<Button>().Single(item => item.name == "Player Career Chess Rotate");
                var focusRotate = new PointerEventData(EventSystem.current);
                ExecuteEvents.Execute(rotate.gameObject, focusRotate, ExecuteEvents.pointerEnterHandler);
                var rotationHint = host.GetComponentsInChildren<RectTransform>().Single(item => item.name == "Original Chess Skill");
                Require(Quaternion.Angle(originalView, BoardCamera().transform.rotation) < .1f &&
                    rotate.transform.Find("icon").GetComponent<Image>().sprite != null &&
                    rotate.transform.Find("Text").GetComponent<Text>().text == "转动 90°" &&
                    rotationHint.Find("ContentName/Name").GetComponent<Text>().text == "战棋视角" &&
                    rotationHint.Find("ContentDesc/Desc").GetComponent<Text>().text.Contains("右键拖动旋转 · 滚轮缩放") &&
                    rotationHint.Find("ContentEffectDesc/Desc").GetComponent<Text>().text.Contains("会重置缩放") &&
                    host.GetComponentsInChildren<Text>().Any(item => item.text == "查看全盘"),
                    "Reload must restore the default view, Chinese rotation tip and board button without replaying a gesture.");
                ExecuteEvents.Execute(rotate.gameObject, focusRotate, ExecuteEvents.pointerExitHandler);
                Require(resumedFrame.Map == storedFrame.Map && resumedFrame.Formation == storedFrame.Formation &&
                    resumedFrame.Turn == storedFrame.Turn && resumedFrame.ActiveIndex == storedFrame.ActiveIndex &&
                    resumedFrame.Tiles.SequenceEqual(storedFrame.Tiles) &&
                    PieceState(resumedFrame).SequenceEqual(PieceState(storedFrame)) && resumed.CanUndoMove &&
                    resumed.GetLegalAttackTargets().SequenceEqual(targets) && resumed.GetLegalTalentTargets().SequenceEqual(talents) &&
                    Value<int>("Stamina") == initialStamina - 10,
                    "A loaded move must preserve terrain, turn, range, health, action and undo without charging another encounter.");

                const string targetHint = "Player Career Chess Target Hint";
                string postMove = host.GetComponentsInChildren<Text>().Single(item => item.name == targetHint).text;
                var attackCommand = host.GetComponentsInChildren<Button>()
                    .Single(item => item.name == "Player Career Chess Attack").transform;
                string savedAttack = attackCommand.Find("Text_NAME").GetComponent<Text>().text;
                var savedIcon = attackCommand.Find("icon").GetComponent<Image>().sprite;
                Require(!string.IsNullOrWhiteSpace(savedAttack) && savedIcon != null &&
                    savedIcon == Resources.Load<Sprite>("PlayerCareer/Research/AttackIcons/" +
                        resumedFrame.ActivePiece.Participant.Combat.AttackSkillId) &&
                    postMove.StartsWith(savedAttack + " · 射程 ") &&
                    postMove.EndsWith(targets.Length == 0 ? "无可选目标" : "选择目标"),
                    "Reloading an already moved piece must restore attack mode, even without a target.");
                Click("Player Career Chess Current Hero");
                yield return null;
                Require(Visible("Show Career Combatant Base") && !Visible("Player Career Chess Full Profile") &&
                    !host.GetComponentsInChildren<Button>().Single(item => item.name == "Save Player Career Chess Progress").IsInteractable(),
                    "The current hero must open its battle details directly and block saving behind the overlay.");
                Click("Back from Career Hero Catalog");
                yield return null;
                Require(host.GetComponentsInChildren<Button>().Single(item => item.name == "Save Player Career Chess Progress").IsInteractable(),
                    "Leaving the hero must return control to the restored turn.");
                Click("Player Career Chess Overview");
                Require(host.GetComponentsInChildren<Text>().Any(item => item.text == "遭遇战已暂停") &&
                    !host.GetComponentsInChildren<Button>().Single(item => item.name == "Save Player Career Chess Progress").IsInteractable(),
                    "Inspecting a resumed battle must block saving behind the overlay.");
                yield return null;
                Click("Player Career Chess Full Profile");
                yield return null;
                Click("Switch Career Combatant Team");
                Require(Visible("Champion Effects Summary") &&
                    host.GetComponentsInChildren<Text>().Any(item => item.name == "Career Combatant Identity" &&
                        item.text.StartsWith("敌方 · ")), "The restored board must expose the opponent's live effects.");
                yield return null;
                Click("Inspect Career Combatant");
                var profile = host.GetComponentsInChildren<RectTransform>().Single(item => item.name == "Chess Player Profile");
                string ProfileText(string path) => profile.Find(path).GetComponent<Text>().text;
                var opponent = resumedFrame.Pieces.First(item => item.Side == 1);
                Require(ProfileText("RolePanel/Player Career Coach Scout Nickname") == "???" &&
                    ProfileText("RolePanel/Name") == "?" && ProfileText("RolePanel/Player Career Coach Scout Club") == "?" &&
                    ProfileText("RolePanel/Exp") == "?" && ProfileText("RolePanel/Level") == opponent.Participant.Combat.RoleLevel.ToString() &&
                    ProfileText("AbilityPanel/Ability/txt_abilityName5").StartsWith("判断("),
                    "A ladder opponent must show role level and abilities without revealing identity, team or XP.");
                yield return null;
                Click("Switch Chess Player Team");
                Require(ProfileText("RolePanel/Player Career Coach Scout Nickname") == Value<string>("PlayerNickname") &&
                    ProfileText("RolePanel/Exp").EndsWith(" EXP"), "Switching teams must restore the player's own profile.");
                var firstHero = profile.Find("HeroPanel/Scroll/Viewport/HeroPool").Cast<Transform>()
                    .First(row => row.gameObject.activeInHierarchy);
                yield return null;
                Click(firstHero.name);
                Require(ProfileText("Chess Player Skill Hint/ContentName/Name") == firstHero.Find("HeroIcon/Name").GetComponent<Text>().text &&
                    ProfileText("Chess Player Skill Hint/ContentDesc/Desc").Contains("★"), "A ladder hero must expose learned skills.");
                string PoolHeroName() => host.GetComponentsInChildren<RectTransform>().Single(item => item.name == "Career Hero Frame")
                    .Find("hero_details/Name").GetComponent<Text>().text;
                var learnedRows = firstHero.parent.Cast<Transform>().Where(row => row.gameObject.activeInHierarchy).ToArray();
                string learnedHint = ProfileText("Chess Player Skill Hint/ContentDesc/Desc");
                void OpenFullPool(Transform row)
                {
                    var icon = row.Find("HeroIcon/Icon").GetComponent<Button>();
                    Require(icon.isActiveAndEnabled && icon.targetGraphic.raycastTarget, "The hero portrait must be clickable.");
                    icon.onClick.Invoke();
                    var panel = host.GetComponentsInChildren<RectTransform>().Single(item => item.name == "Career Member Hero Pool");
                    Require(panel.Find("Detail/Hero/Icon").GetComponent<Image>().sprite == icon.GetComponent<Image>().sprite &&
                        panel.GetComponentsInChildren<RectTransform>().Any(t => t.name.StartsWith("Career Member Skill ")) &&
                        !Visible("Manage Career Member Skills"), "Open the chosen hero's learned skills without enabling management.");
                }
                yield return null;
                OpenFullPool(firstHero);
                yield return null;
                Click("Inspect Career Member Hero");
                Require(PoolHeroName() == firstHero.Find("HeroIcon/Name").GetComponent<Text>().text,
                    "The player profile's portrait must link to the correct catalog entry.");
                InvokeRegionalCup(view, "ExitPracticeMatch");
                Require(Visible("Career Member Hero Pool") && !Visible("Career Hero Catalog"),
                    "Escape must return from hero details to the complete pool.");
                InvokeRegionalCup(view, "ExitPracticeMatch");
                Require(!Visible("Career Member Hero Pool") && Visible("Chess Player Profile") &&
                    ProfileText("Chess Player Skill Hint/ContentDesc/Desc") == learnedHint, "Keep the player and skill preview on return.");
                yield return null;
                Click(firstHero.name);
                Require(PoolHeroName() == firstHero.Find("HeroIcon/Name").GetComponent<Text>().text &&
                    !Visible("Champion Effects Summary"), "The second click must inspect the selected hero's base profile.");
                if (learnedRows.Length > 1)
                {
                    yield return null;
                    Click("Next Career Catalog Hero");
                    Require(PoolHeroName() == learnedRows[1].Find("HeroIcon/Name").GetComponent<Text>().text,
                        "Hero details must page through this player's learned pool in list order.");
                }
                InvokeRegionalCup(view, "ExitPracticeMatch");
                Require(!Visible("Career Hero Catalog") && Visible("Chess Player Profile") &&
                    ProfileText("Chess Player Skill Hint/ContentDesc/Desc") == learnedHint,
                    "Escape must return to the same skill preview, not the match or another player.");
                yield return null;
                Click("Show Chess Player Talents");
                Require(ProfileText("Chess Player Skill Hint/ContentDesc/Desc") == "本局无法使用" &&
                    Visible("Chess Player Talent 5004") && !Visible("Aim Chess Player Talent"),
                    "Legacy talents must not be remapped to a released cast by the player sheet.");
                yield return null;
                Click("Show Chess Player Hero");
                yield return null;
                Click("Back from Career Hero Catalog");
                Require(Visible("Toggle Chess Hero Pool") && resumed.CanUndoMove &&
                    File.ReadAllText(file) == duringBattle && PieceState(resumed.Capture()).SequenceEqual(PieceState(resumedFrame)),
                    "Browsing a resumed battle must leave the saved move and its undo intact.");
                yield return null;
                Click("Toggle Chess Hero Pool");
                string PoolPage() => host.GetComponentsInChildren<Text>().Single(item => item.name == "Chess Pool Page").text;
                string PoolSkill() => host.GetComponentsInChildren<Button>().Single(item => item.name == "Chess Pool Row 0")
                    .transform.Find("Skill/Name").GetComponent<Text>().text;
                const string poolHint = "头像看英雄池 · 右键看资料";
                Require(PoolPage().StartsWith(poolHint) && PoolSkill().Contains("★"),
                    "The resumed fighter must have a localized hero pool with stars.");
                yield return null;
                if (host.GetComponentsInChildren<Button>().Single(item => item.name == "Next Chess Pool").IsInteractable())
                    Click("Next Chess Pool");
                string listPage = PoolPage(), bestSkill = PoolSkill();
                var poolRow = host.GetComponentsInChildren<Button>().Single(item => item.name == "Chess Pool Row 0");
                OpenFullPool(poolRow.transform);
                yield return null;
                Click("Close Career Member Heroes");
                Require(!Visible("Career Member Hero Pool") && PoolPage() == listPage && PoolSkill() == bestSkill,
                    "Returning from the full pool must retain the same combatant, page and skill.");
                ExecuteEvents.Execute(poolRow.gameObject, new PointerEventData(EventSystem.current)
                    { button = PointerEventData.InputButton.Right }, ExecuteEvents.pointerClickHandler);
                Require(bestSkill.StartsWith(PoolHeroName() + "   ", StringComparison.Ordinal),
                    "Right-click must inspect the hero on the visible page directly.");
                InvokeRegionalCup(view, "ExitPracticeMatch");
                Require(!Visible("Career Hero Catalog") && PoolPage() == listPage && PoolSkill() == bestSkill &&
                    resumed.CanUndoMove && File.ReadAllText(file) == duringBattle,
                    "Escape after right-click must return directly to the same list with undo intact.");
                yield return null;
                Click("Chess Pool Row 0");
                var poolEntries = RegionalCupItems(InvokeRegionalCup(Career(), "ChessHeroPool", resumedFrame.ActivePiece.Participant.MemberId, true));
                int poolOffset = listPage.StartsWith(poolHint + "  1/") ? 0 : 4;
                var expectedSkills = RegionalCupItems(ReadRegionalCup(poolEntries[poolOffset], "Item2"))
                    .OrderBy(skill => (int)ReadRegionalCup(skill, "hero") == 0).ToArray();
                Require(PoolPage().StartsWith("已学技巧"), "Left-click must still open learned skills.");
                for (int slot = 0; slot < Math.Min(4, expectedSkills.Length); slot++)
                {
                    var expectedSkill = expectedSkills[slot];
                    string kind = (int)ReadRegionalCup(expectedSkill, "hero") == 0 ? "通用" : "专属";
                    var visibleSkill = host.GetComponentsInChildren<Button>().Single(item => item.name == "Chess Pool Row " + slot)
                        .transform.Find("Skill/Name").GetComponent<Text>().text;
                    Require(visibleSkill.Contains($"   {ReadRegionalCup(expectedSkill, "level")} ★ · {kind}\n{ReadRegionalCup(expectedSkill, "DisplayName")}"),
                        "Hero-specific skills must precede general skills, retaining star order within each group.");
                }
                string skillPage = PoolPage(), selectedSkill = PoolSkill();
                yield return null;
                Click("Chess Pool Row 0");
                Require(selectedSkill.StartsWith(PoolHeroName() + "   ", StringComparison.Ordinal),
                    "A skill row must open its own hero, even on a later pool page.");
                yield return null;
                Click("Back from Career Hero Catalog");
                Require(!Visible("Career Hero Catalog") && PoolPage() == skillPage && PoolSkill() == selectedSkill &&
                    resumed.CanUndoMove && File.ReadAllText(file) == duringBattle &&
                    PieceState(resumed.Capture()).SequenceEqual(PieceState(resumedFrame)),
                    "Returning to skills must preserve the board, checkpoint and move undo.");
                yield return null;
                Click("Toggle Chess Hero Pool");
                Require(PoolPage() == listPage && PoolSkill() == bestSkill, "Back must restore the same pool page.");
                yield return null;
                Click("Toggle Chess Talents");
                var fighter = resumedFrame.ActivePiece.Participant;
                var held = RegionalCupItems(InvokeRegionalCup(Career(), "ChessOwnedTalents", fighter.MemberId, true));
                Require(held.Length == 1 && (int)ReadRegionalCup(held[0], "id") == 5004 &&
                    PoolPage().StartsWith("持有的比赛天赋  1/"),
                    "The old support checkpoint must keep its original talent instead of receiving 50004.");
                var talentRow = host.GetComponentsInChildren<RectTransform>().Single(item => item.name == "Chess Talent Row 0");
                Require(talentRow.Find("Name").GetComponent<Text>().text ==
                    (string)ReadRegionalCup(held[0], "DisplayName") + (fighter.TalentId == 5004 ? " · 已装备" : "") &&
                    talentRow.Find("Desc").gameObject.activeInHierarchy &&
                    talentRow.Find("Desc").GetComponent<Text>().text.StartsWith("本局无法使用") &&
                    !talentRow.GetComponent<Button>().interactable,
                    "The legacy talent must retain its equipment state without promising a usable cast.");
                Click("Switch Player Career Chess Team");
                Require(PoolPage().StartsWith("持有的比赛天赋  1/") &&
                    !host.GetComponentsInChildren<Button>().Any(button => button.name == "Chess Pool Row 0"),
                    "Anonymous ladder opponents must open their own talent list without stale hero rows.");
                yield return null;
                Click("Toggle Chess Hero Pool");
                Require(PoolPage().StartsWith(poolHint + "  1/") && PoolSkill().Contains("★"),
                    "Switching teams must load the anonymous opponent's own skill list.");
                Click("Switch Player Career Chess Team");
                yield return null;
                Click("Toggle Chess Hero Pool");
                Require(File.ReadAllText(file) == duringBattle && resumed.CanUndoMove &&
                    PieceState(resumed.Capture()).SequenceEqual(PieceState(resumedFrame)),
                    "Pool navigation must preserve the journal, the board and the pending undo.");
                Require((bool)ReadRegionalCup(resumed, "HeroLinksEnabled") && (bool)ReadRegionalCup(resumed, "GoldBonusesEnabled") &&
                    (bool)ReadRegionalCup(resumed, "SkillMatchupsEnabled") &&
                    host.GetComponentsInChildren<Text>().Any(item => item.name == "Player Career Chess Milestones" &&
                        item.text.StartsWith("关键等级")) &&
                    host.GetComponentsInChildren<Text>().Any(item => item.name == "Player Career Chess Economy" &&
                        item.text.StartsWith("局内金币")) && resumed.CanUndoMove,
                    "New ladder saves must restore hero links, gold and skill matchups after moving.");
                object oldAttempt = ReadRegionalCup(Career(), "ActiveLadderAttempt");
                bool WithTalentTechniques(LegacyCareerChessBoard candidate) =>
                    (bool)ReadRegionalCup(ReadRegionalCup(candidate, "input"), "TalentTechniques");
                bool WithRoleAttributes(LegacyCareerChessBoard candidate) =>
                    (bool)ReadRegionalCup(ReadRegionalCup(candidate, "input"), "RoleAttributes");
                bool WithFinishing(LegacyCareerChessBoard candidate) =>
                    (bool)ReadRegionalCup(ReadRegionalCup(candidate, "input"), "PredictShields");
                bool WithGuardPriorities(LegacyCareerChessBoard candidate) =>
                    (bool)ReadRegionalCup(ReadRegionalCup(candidate, "input"), "GuardPriorities");
                bool WithOriginalAutoTargets(LegacyCareerChessBoard candidate) =>
                    (bool)ReadRegionalCup(ReadRegionalCup(candidate, "input"), "OriginalAutoTargets");
                bool WithWaitJudgement(LegacyCareerChessBoard candidate) =>
                    (bool)ReadRegionalCup(ReadRegionalCup(candidate, "input"), "OriginalWaitJudgement");
                bool WithDamageAttributes(LegacyCareerChessBoard candidate) =>
                    (bool)ReadRegionalCup(ReadRegionalCup(candidate, "input"), "OriginalDamageAttributes");
                bool WithReleasedEffects(LegacyCareerChessBoard candidate) =>
                    (bool)ReadRegionalCup(candidate.Capture().Pieces.First(piece => piece.Participant.Combat != null)
                        .Participant.Combat, "ReleasedEffects");
                Require((int)ReadRegionalCup(oldAttempt, "relationRules") == 14 && WithReleasedEffects(resumed) && (bool)ReadRegionalCup(resumed, "originalDuties") &&
                    WithTalentTechniques(resumed) && WithRoleAttributes(resumed) && WithFinishing(resumed) &&
                    WithGuardPriorities(resumed) && WithOriginalAutoTargets(resumed) && WithWaitJudgement(resumed) &&
                    WithDamageAttributes(resumed), "Resume the current targeting, wait and damage rules after a manual move.");
                var beforeReleasedEffects = CheckPreviousBattle(13);
                Require(WithDamageAttributes(beforeReleasedEffects) && !WithReleasedEffects(beforeReleasedEffects),
                    "Version 13 must retain the previous technique recipients and ability calculation.");
                var beforeDamageAttributes = CheckPreviousBattle(12);
                Require(WithWaitJudgement(beforeDamageAttributes) && !WithDamageAttributes(beforeDamageAttributes),
                    "Version 12 must retain integer wait resets and fractional damage multipliers.");
                var beforeWaitJudgement = CheckPreviousBattle(11);
                Require(WithOriginalAutoTargets(beforeWaitJudgement) && !WithWaitJudgement(beforeWaitJudgement) &&
                    !WithDamageAttributes(beforeWaitJudgement),
                    "Version 11 must retain fractional wait resets and original automatic talent targets.");
                var beforeAutoTargets = CheckPreviousBattle(10);
                Require(WithGuardPriorities(beforeAutoTargets) && !WithOriginalAutoTargets(beforeAutoTargets),
                    "Version 10 must keep its previous automatic talent targets and guard priorities.");
                var beforeGuards = CheckPreviousBattle(9);
                Require(WithFinishing(beforeGuards) && !WithGuardPriorities(beforeGuards),
                    "Version 9 must keep the previous guard targets and its finishing decisions.");
                var beforeFinishing = CheckPreviousBattle(8);
                Require(WithRoleAttributes(beforeFinishing) && !WithFinishing(beforeFinishing),
                    "Version 8 must keep role attributes and its previous finishing decisions.");
                var beforeAttributes = CheckPreviousBattle(7);
                Require(WithTalentTechniques(beforeAttributes) && !WithRoleAttributes(beforeAttributes),
                    "Version 7 must keep its skill triggers without changing previous mitigation.");
                Require(!WithTalentTechniques(CheckPreviousBattle(6)),
                    "Version 6 must replay without additional rolls on talent casts.");
                var beforeBalanceUpdate = CheckPreviousBattle(5);
                Require((bool)ReadRegionalCup(beforeBalanceUpdate, "originalDuties"),
                    "Version 5 must retain the previous champion data with duty targeting.");
                var previous = CheckPreviousBattle(4);
                Require((bool)ReadRegionalCup(previous, "SkillMatchupsEnabled") &&
                    !(bool)ReadRegionalCup(previous, "originalDuties"),
                    "Version 4 must retain skill matchups and its previous targeting and deployment.");
                var prior = CheckPreviousBattle(3);
                LegacyCareerChessBoard CheckPreviousBattle(int version)
                {
                    oldAttempt.GetType().GetField("relationRules").SetValue(oldAttempt, version);
                    var earlier = (LegacyCareerChessBoard)InvokeRegionalCup(Career(), "BuildLadderBoard", oldAttempt, null, null);
                    // Record with the old rules from the start. A new journal must never be relabelled as an old one.
                    for (int step = 0; step < 1000 && !earlier.IsComplete && earlier.LastAttack == null; step++)
                    {
                        if (earlier.Capture().ActivePiece == null)
                            earlier.Advance(.25f);
                        else
                            earlier.TryAutoTurn();
                    }
                    if (!earlier.IsComplete && earlier.LastAttack != null)
                    {
                        var priorCommands = InvokeRegionalCup(earlier, "CaptureCommands");
                        var restored = (LegacyCareerChessBoard)InvokeRegionalCup(Career(), "BuildLadderBoard", oldAttempt, priorCommands, null);
                        Require(restored != null && restored.LastAttack?.Damage == earlier.LastAttack.Damage &&
                            PieceState(earlier.Capture()).SequenceEqual(PieceState(restored.Capture())),
                            "Reload the previous rules' first hit without changing deaths, positions or health.");
                    }
                    Require(earlier.LastAttack != null, $"The version {version} fixture must reach an actual hit.");
                    return earlier;
                }
                var supportAttack = LegacyCareerChessCombatStats.LoadOriginal(4, 1, 401, 0, 0);
                var magicBurst = LegacyCareerChessCombatStats.LoadOriginal(1, 1, 102, 0, 0);
                Require(!(bool)ReadRegionalCup(prior, "SkillMatchupsEnabled") && (bool)ReadRegionalCup(prior, "GoldBonusesEnabled") &&
                    (float)InvokeRegionalCup(prior, "MatchupMultiplier", supportAttack, magicBurst) == .9f &&
                    (float)InvokeRegionalCup(resumed, "MatchupMultiplier", supportAttack, magicBurst) == 1f,
                    "Version 3 must retain gold and its original tag-based attacks.");
                oldAttempt.GetType().GetField("relationRules").SetValue(oldAttempt, 2);
                var linksOnly = (LegacyCareerChessBoard)InvokeRegionalCup(Career(), "BuildLadderBoard", oldAttempt, null, null);
                Require((bool)ReadRegionalCup(linksOnly, "HeroLinksEnabled") && !(bool)ReadRegionalCup(linksOnly, "GoldBonusesEnabled"),
                    "Version 2 must retain links without acquiring new gold effects.");
                oldAttempt.GetType().GetField("relationRules").SetValue(oldAttempt, 1);
                var oldBoard = (LegacyCareerChessBoard)InvokeRegionalCup(Career(), "BuildLadderBoard", oldAttempt, null, null);
                Require(!(bool)ReadRegionalCup(oldBoard, "HeroLinksEnabled"),
                    "Older ladder seeds must not acquire new damage rules when rebuilt.");
                InvokeRegionalCup(view, "ExitPracticeMatch");
                Require(host.GetComponentsInChildren<Text>().Single(item => item.name == targetHint).text == postMove &&
                    File.ReadAllText(file) == duringBattle, "Inspect and resume must not append a command or rewrite the save.");
                Click("Player Career Chess Undo");
                Require(restarted.TryUndoMove() && !resumed.CanUndoMove && resumed.GetLegalMoves().Count > 0 &&
                    !host.GetComponentsInChildren<Text>().Any(item => item.name == targetHint) &&
                    PieceState(restarted.Capture()).SequenceEqual(PieceState(resumed.Capture())),
                    "Undo on the reloaded board must restore movement and the original turn.");
                for (int step = 0; step < 5000 && !restarted.IsComplete && !resumed.IsComplete; step++)
                {
                    Followup(restarted);
                    Followup(resumed);
                }
                Require(restarted.Outcome != null && resumed.Outcome != null &&
                    restarted.Outcome.WinnerSide == resumed.Outcome.WinnerSide &&
                    PieceState(restarted.Capture()).SequenceEqual(PieceState(resumed.Capture())),
                    "Equal commands after the save must produce the same terminal result and state.");
                string migrationBackup = file + ".pre-release.bak";
                Require(File.ReadAllText(migrationBackup) == day,
                    "The first player career change must retain the exact old data through further writes.");
                File.WriteAllText(file, "{");
                InvokeRegionalCup(view, "Show");
                Require(Visible("Continue Player Career") == false || !host.GetComponentsInChildren<Button>()
                    .Single(item => item.name == "Continue Player Career").IsInteractable(),
                    "A damaged active archive must be rejected.");
                File.Copy(migrationBackup, file, true);
                InvokeRegionalCup(view, "Show");
                Open();
                Require(Value<int>("LadderScore") == 2000 && Value<int>("Stamina") == initialStamina,
                    "Restoring the retained old checkpoint must recover the original rank and action points.");
                // Choose a seed through the normal matchmaking rule, then resume the actual saved offer.
                int gankSeed = Enumerable.Range(1, 256).First(StartsWithSafeGank);
                Require((bool)InvokeRegionalCup(Career(), "TrySelectLadderHero", 1, gankSeed),
                    "The evening fixture must accept a fresh ladder offer.");
                PlayerPrefs.SetInt(languageKey, 0);
                Open();
                EnsureOpen();
                yield return null;
                Click("Player Career Ladder Control Team");
                Require(Visible("Original Chess Tutorial"),
                    "A restored checkpoint from before the lessons must offer the guide when controlling the team.");
                for (int page = 1; page <= 3; page++)
                {
                    yield return null;
                    Click("Confirm Chess Tutorial");
                }
                Require(!Visible("Original Chess Tutorial"), "Team play should start after the third page.");
                const string retreat = "Player Career Chess Retreat";
                deadline = Time.realtimeSinceStartupAsDouble + 15;
                while (!Visible(retreat) && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                Require(Visible(retreat) && host.GetComponentsInChildren<Text>().Any(text =>
                    text.name == retreat + " Hint" && text.text.Contains("判负")), "A manual gank must warn of the ladder loss.");
                const string zoneHint = "Player Career Chess Danger Hint";
                Require(host.GetComponentsInChildren<Text>().Any(text => text.name == zoneHint &&
                    text.text.Contains("红框为塔射程")), "The gank must distinguish the tower from the enemy safe zone.");
                Click("Save Player Career Chess Progress");
                PlayerPrefs.SetInt(languageKey, 1);
                Open();
                EnsureOpen();
                var loaded = (LegacyCareerChessBoard)ReadRegionalCup(ReadRegionalCup(view, "eveningLadder"), "board");
                Require(loaded.GetRetreatBlocker(0) == LegacyCareerChessRetreatBlocker.None &&
                    host.GetComponentsInChildren<Text>().Any(text => text.name == zoneHint && text.text.Contains("Red: tower range.")) &&
                    host.GetComponentsInChildren<Text>().Any(text => text.name == retreat + " Hint" &&
                        text.text.Contains("costs ladder points")), "The saved turn must retain the retreat choice in English.");
                yield return null;
                Click(retreat);
                Require(!Visible("Player Career Chess Results") && Value<bool>("PendingLadderRetreat"),
                    "Record the retreat immediately and wait for the departing team before showing the sheet.");
                deadline = Time.realtimeSinceStartupAsDouble + 5;
                while (!Visible("Player Career Chess Results") && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                Require(Visible("Player Career Chess Results") && Value<bool>("PendingLadderRetreat") &&
                    host.GetComponentsInChildren<Button>().Single(item => item.name == "Finish Player Career Chess Encounter")
                        .GetComponentInChildren<Text>().text == "View points" &&
                    host.GetComponentsInChildren<Text>().Any(text => text.name == "Summary" && text.text.Contains("Retreated")),
                    "A retreat must be saved and visible on the English battle sheet before the receipt.");
                InvokeRegionalCup(view, "ExitPracticeMatch");
                Require(loaded.Outcome is { AttackerEscaped: true, WinnerSide: 1 } && Value<bool>("PendingLadderRetreat") &&
                    host.GetComponentsInChildren<Text>().Any(text => text.text == "Ladder · Defeat (retreat)"),
                    "A ladder retreat must record a real defeat with its cause.");
                string loss = File.ReadAllText(file);
                int penalty = int.Parse(host.GetComponentsInChildren<Text>().Single(text =>
                    text.name == "Player Career Ladder Result Points").text);
                PlayerPrefs.SetInt(languageKey, 0);
                Open();
                EnsureOpen();
                Require(penalty is >= -5 and <= -1 && File.ReadAllText(file) == loss && Value<int>("LadderScore") == 2000 &&
                    host.GetComponentsInChildren<Text>().Any(text => text.text == "天梯结算　撤退判负"),
                    "Reloading the retreat receipt must preserve the cause and pending penalty without replay.");
                Click("Confirm Player Career Ladder Result");
                string afterRetreat = File.ReadAllText(file);
                Open();
                Require(File.ReadAllText(file) == afterRetreat && !Value<bool>("PendingLadderRetreat") && Value<int>("LadderScore") == 2000 + penalty &&
                    Value<int>("Stamina") == initialStamina - 10 && Mathf.Approximately(Value<float>("Stress"), initialStress + 10) &&
                    ValueWithArg<float>("AccumulatedExperience", 0) == initialExperience &&
                    ValueWithArg<int>("HeroUnderstanding", 1) == initialUnderstanding &&
                    !(bool)InvokeRegionalCup(Career(), "TryConfirmLadderResult"),
                    "Confirming a retreat must charge one match, no victory rewards and no extra map stress.");

                // Take the same legal gank retreat to the limit without editing stamina, stress or results.
                int maxMatches = Math.Min(initialStamina / 10, Mathf.FloorToInt((Value<float>("StressLimit") - initialStress) / 10));
                var teamControl = Enum.Parse(Career().GetType().GetNestedType("LadderControl",
                    System.Reflection.BindingFlags.NonPublic), "Team");
                for (int played = 1; played < maxMatches; played++)
                {
                    Require(Value<string>("LadderStartBlock") == null &&
                        (bool)InvokeRegionalCup(Career(), "TrySelectLadderHero", 1, gankSeed), "Allow every affordable rematch.");
                    var rematch = (LegacyCareerChessBoard)InvokeRegionalCup(Career(), "TryStartLadderBoard", teamControl);
                    for (int tick = 0; tick < 100 && !rematch.IsComplete; tick++)
                    {
                        if (rematch.Capture().ActivePiece?.Participant.IsManual == true)
                            break;
                        Followup(rematch);
                    }
                    Require(rematch.Capture().ActivePiece?.Participant.IsManual == true && rematch.TryRetreat(0) &&
                        (bool)InvokeRegionalCup(Career(), "TryRecordLadderResult", rematch), "Record the next actual gank loss.");
                    if (played + 1 < maxMatches)
                        Require((bool)InvokeRegionalCup(Career(), "TryConfirmLadderResult"), "Settle each rematch once.");
                }
                Open();
                EnsureOpen();
                Click("Confirm Player Career Ladder Result");
                Require(Visible(costNext) && !Visible("Continue Player Career Ladder Training") &&
                    !Visible("Finish Player Career Ladder Training") && Value<string>("LadderStartBlock") != null &&
                    !(bool)InvokeRegionalCup(Career(), "TrySelectLadderHero", 1, gankSeed), "No further game is affordable.");
                yield return null;
                var tired = host.GetComponentsInChildren<Button>().Single(b => b.name == costNext).transform.parent.Find("SubtitlesGroup");
                if (!tired.Find("WaitInput").gameObject.activeInHierarchy)
                {
                    Click(costNext);
                    yield return null;
                }
                Require(tired.Find("Speech").GetComponent<Text>().text.StartsWith("感觉到非常疲倦") &&
                    !Visible("Original Player Career Ladder Cost") && Value<int>("Stamina") == initialStamina - maxMatches * 10 &&
                    Mathf.Approximately(Value<float>("Stress"), initialStress + maxMatches * 10),
                    "Exhaustion replaces the cost sequence and cannot deduct another match.");
                var finalEvening = Value<DateTime>("Date");
                int finalRank = Value<int>("LadderScore");
                InvokeRegionalCup(view, "ExitPracticeMatch");
                Require(Visible("Original Player Career Next Day") && !Visible(costNext), "Escape from the exhaustion line must end the day.");
                Open();
                Require(Value<DateTime>("Date") == finalEvening.AddDays(1) && Value<int>("Stamina") == 90 &&
                    Value<int>("LadderScore") == finalRank && !Value<bool>("HasPendingLadder") &&
                    !(bool)InvokeRegionalCup(Career(), "TryConfirmLadderResult"), "Restore the next morning without a second award.");
                Debug.Log($"Original career ladder Play Mode passed. Board winner side {outcome.WinnerSide}, score change {points}, saved manual move, deterministic outcome and old checkpoint recovery.");

                static IEnumerable<(int Hero, Vector2Int Cell, int Moves, int Turns, float Action, float Hp, float Spirit, float Stress)>
                    PieceState(LegacyCareerChessFrame frame) => frame.Pieces.Select(piece =>
                        (piece.Participant.HeroId, piece.Location, piece.MovesRemaining, piece.TurnsTaken, piece.ActionValue,
                            piece.Health, piece.Spirit, piece.Stress));

                static void Followup(LegacyCareerChessBoard chess)
                {
                    var frame = chess.Capture();
                    var active = frame.ActivePiece;
                    if (active == null)
                    {
                        chess.Advance(.25f);
                        return;
                    }
                    if (!active.Participant.IsManual)
                    {
                        chess.TryAutoTurn();
                        return;
                    }
                    if (chess.ClearingDanger)
                    {
                        if (chess.GetExitMove() is Vector2Int stepOut)
                            chess.TryMove(stepOut);
                        if (!chess.IsComplete)
                            chess.EndTurn();
                        return;
                    }
                    var attacks = chess.GetLegalAttackTargets();
                    if (attacks.Count > 0)
                    {
                        chess.TryAttack(attacks[0]);
                        return;
                    }
                    var enemy = frame.Pieces.Where(piece => piece.Side != active.Side && piece.IsAlive)
                        .OrderBy(piece => (piece.Location - active.Location).sqrMagnitude).FirstOrDefault();
                    var moves = chess.GetLegalMoves();
                    if (enemy != null && moves.Count > 0)
                        chess.TryMove(moves.OrderBy(cell => (cell - enemy.Location).sqrMagnitude).First());
                    chess.EndTurn();
                }

                object Career() => ReadRegionalCup(view, "career");
                object ChessView() => ReadRegionalCup(ReadRegionalCup(view, "eveningLadder"), "chess");
                Camera BoardCamera() => (Camera)ReadRegionalCup(ReadRegionalCup(ChessView(), "stage"), "camera");
                Quaternion MoveAfterRotation(LegacyCareerChessBoard battle)
                {
                    // Followup advances the model directly. Refresh the live HUD before dispatching input.
                    var hud = ChessView();
                    var names = (string[])ReadRegionalCup(hud, "teamNames");
                    InvokeRegionalCup(hud, "Show", battle, names[0], names[1], ReadRegionalCup(hud, "memberName"),
                        ReadRegionalCup(hud, "onChanged"), null);
                    var initial = BoardCamera().transform.rotation;
                    int CountCommands() => ((Array)InvokeRegionalCup(battle, "CaptureCommands")).Length;
                    int before = CountCommands();
                    Click("Player Career Chess Rotate");
                    Require(Quaternion.Angle(initial, BoardCamera().transform.rotation) > 89f && CountCommands() == before,
                        "The camera must rotate without advancing the ladder journal.");
                    var destination = battle.GetLegalMoves().First();
                    var surface = (RectTransform)ReadRegionalCup(hud, "viewport");
                    var point = (Vector2)InvokeRegionalCup(hud, "CellViewport", destination);
                    var input = new PointerEventData(EventSystem.current)
                    {
                        button = PointerEventData.InputButton.Left,
                        position = RectTransformUtility.WorldToScreenPoint(surface.GetComponentInParent<Canvas>().worldCamera,
                            surface.TransformPoint(Rect.NormalizedToPoint(surface.rect, point)))
                    };
                    var hits = new List<RaycastResult>();
                    EventSystem.current.RaycastAll(input, hits);
                    Require(hits.Count > 0 && hits[0].gameObject == surface.gameObject,
                        "The legal destination must be reachable after a quarter turn.");
                    input.pointerPressRaycast = hits[0];
                    ExecuteEvents.Execute(surface.gameObject, input, ExecuteEvents.pointerClickHandler);
                    Require(battle.CanUndoMove && battle.Capture().ActivePiece.Location == destination &&
                        CountCommands() == before + 1, "Only the move should be recorded before saving.");
                    return initial;
                }

                bool StartsWithSafeGank(int seed)
                {
                    if (new LegacyMobaRandom(seed).Next() % 4 != 1)
                        return false;
                    // A tower can hit before the first action. Probe the real deployment without
                    // committing an offer, and require a manual first turn without any damage.
                    object attempt = ReadRegionalCup(Career(), "ActiveLadderAttempt");
                    var type = attempt.GetType();
                    type.GetField("hero").SetValue(attempt, 1);
                    type.GetField("seed").SetValue(attempt, seed);
                    type.GetField("relationRules").SetValue(attempt, 4);
                    foreach (var (field, option) in new[] { ("kind", "StartGank"), ("control", "Team") })
                    {
                        var member = type.GetField(field);
                        member.SetValue(attempt, Enum.Parse(member.FieldType, option));
                    }
                    var probe = (LegacyCareerChessBoard)InvokeRegionalCup(Career(), "BuildLadderBoard", attempt, null, null);
                    for (int step = 0; step < 12 && !probe.IsComplete; step++)
                        if (probe.Advance(.25f))
                            return probe.Capture().ActivePiece.Participant.IsManual &&
                                probe.GetRetreatBlocker(0) == LegacyCareerChessRetreatBlocker.None;
                    return false;
                }
                T Value<T>(string property) => (T)ReadRegionalCup(Career(), property);
                T ValueWithArg<T>(string method, int argument) => (T)InvokeRegionalCup(Career(), method, argument);
                bool Visible(string name) => host.GetComponentsInChildren<RectTransform>().Any(item => item.name == name);
                void Click(string name)
                {
                    var button = host.GetComponentsInChildren<Button>().Single(item => item.name == name);
                    Require(button.IsInteractable(), name + " must be enabled.");
                    if (name is "Inspect Player Career Ladder Hero" or "Next Career Catalog Hero" ||
                        name.StartsWith("Player Career Ladder Control ", StringComparison.Ordinal) ||
                        name is "Continue Player Career Ladder Training" or "Advance Player Career Ladder Intro" ||
                        name is "Return From Saved Ladder" or "Retry Player Career Ladder Save" or "Cancel Player Career Ladder Save" ||
                        name is "Player Career Chess Result 0" or "Finish Player Career Chess Encounter" ||
                        name is "Player Career Chess Full Profile" or "Show Career Combatant Base" or
                            "Switch Career Combatant Team" or "Back from Career Hero Catalog" ||
                        name is "Inspect Career Combatant" or "Switch Chess Player Team" or "Show Chess Player Hero" or
                            "Show Chess Player Talents" || name.StartsWith("Player Career Coach Scout Hero ", StringComparison.Ordinal) ||
                        name == "Player Career Chess Retreat" || name == "Player Career Chess Rotate" ||
                        name is "Toggle Chess Hero Pool" or "Toggle Chess Talents" or "Chess Pool Row 0" or "Next Chess Pool")
                    {
                        Canvas.ForceUpdateCanvases();
                        var graphic = button.targetGraphic.rectTransform;
                        var camera = button.GetComponentInParent<Canvas>().worldCamera;
                        var pointer = new PointerEventData(EventSystem.current)
                        {
                            button = PointerEventData.InputButton.Left,
                            position = RectTransformUtility.WorldToScreenPoint(camera, graphic.TransformPoint(graphic.rect.center))
                        };
                        var hits = new List<RaycastResult>();
                        EventSystem.current.RaycastAll(pointer, hits);
                        Require(hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Button>() == button,
                            "A real raycast must reach " + name + ", got " + (hits.Count > 0 ? hits[0].gameObject.name : "none"));
                        ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
                    }
                    else
                        button.onClick.Invoke();
                }
                void Open()
                {
                    if (!Visible("Continue Player Career"))
                        InvokeRegionalCup(view, "Show");
                    Click("Continue Player Career");
                }
                void EnsureOpen()
                {
                    if (!Visible("Original Player Career Evening Ladder") && Visible("Open Player Career Evening Coach"))
                        OpenLadder();
                }
                void OpenLadder()
                {
                    if (Visible("Open Player Career Evening Coach"))
                        Click("Open Player Career Evening Coach");
                    Click("Player Career Coach Choice 2");
                    Click("Advance Player Career Coach Dialogue");
                }
            }
            finally
            {
                UnityEngine.Random.state = random;
                if (hadLanguage)
                    PlayerPrefs.SetInt(languageKey, originalLanguage);
                else
                    PlayerPrefs.DeleteKey(languageKey);
                foreach (string item in Directory.GetFiles(directory))
                    File.Delete(item);
                Directory.Delete(directory);
            }
        }
    }
}
