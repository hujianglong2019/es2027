#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private static void CheckPracticeReturn(Transform back, Transform forward, Action<bool, string> require,
            GameObject clickTarget = null)
        {
            Canvas.ForceUpdateCanvases();
            var key = back.GetComponent<Button>();
            clickTarget ??= key.gameObject;
            var label = back.Find("Text").GetComponent<Text>();
            var arrow = back.Find("Image").GetComponent<Image>();
            Vector2 Center(Transform target) => RectTransformUtility.WorldToScreenPoint(
                target.GetComponentInParent<Canvas>().worldCamera, target.TransformPoint(((RectTransform)target).rect.center));
            var point = Center(back);
            var right = Center(forward);
            require(key.IsInteractable() && key.image.sprite?.name == "buttom_12" && arrow.sprite?.name == "icon_back" &&
                label.text == LegacyTitleGameSettings.Localize("主菜单", "Main Menu") &&
                label.cachedTextGenerator.characterCountVisible >= label.text.Length && point.x < right.x &&
                Mathf.Abs(point.y - right.y) < 2f, "Keep the original return plate and its caption in the match footer.");
            foreach (var target in new[] { arrow.transform, label.transform })
            {
                var pointer = new PointerEventData(EventSystem.current) { position = Center(target) };
                var hits = new System.Collections.Generic.List<RaycastResult>();
                EventSystem.current.RaycastAll(pointer, hits);
                var hit = hits.Count > 0 ? hits[0].gameObject : null;
                require(hit != null && ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit) == clickTarget,
                    $"{key.name}/{target.name} at {pointer.position} hit {hit?.transform.parent?.name}/{hit?.name} instead of {clickTarget.name}.");
            }
        }

        private void PressStoryLine(Action<string> press, string id)
        {
            if (id == "Advance Player Career Story" && GetComponentInChildren<LegacyPlayerCareerDialogueReveal>()?.Printing == true)
                press(id);
            press(id);
        }

        private IEnumerator InspectChapter(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            IEnumerable Capture(string page)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var frame in WaitForScreen(snapshot(phase + page))) yield return frame;
            }

            IEnumerable ObserveScene(string name, bool fromNight)
            {
                var transition = GetComponentInChildren<LegacyPlayerCareerSceneTransition>();
                var reveal = GetComponentInChildren<LegacyPlayerCareerDialogueReveal>();
                require(transition != null && transition.Playing && transition.Closing == fromNight &&
                    reveal != null && reveal.Printing && reveal.VisibleCharacters == 0,
                    "Wait for the scene change before printing the next dialogue.");
                if (fromNight)
                {
                    yield return new WaitForSecondsRealtime(.22f);
                    foreach (var step in Capture(name + "Closing")) yield return step;
                    while (transition.Closing) yield return null;
                }
                yield return new WaitForSecondsRealtime(.14f);
                foreach (var step in Capture(name + "Fade")) yield return step;
                while (transition.Playing) yield return null;
                require(!transition.gameObject.activeSelf && reveal.Printing,
                    "A transition must leave the first line for the player to read.");
                if (name == "Bedroom")
                    yield break;
                string node = playerCareer.StandaloneCareer.Node.id;
                press("Advance Player Career Story");
                require(!reveal.Printing && playerCareer.StandaloneCareer.Node.id == node,
                    "The first click after the transition must complete the line without leaving the scene.");
            }

            while (button("Enter Career Game") == null) yield return null;
            string root = Application.persistentDataPath;
            bool locked = phase == "ChapterLocked", slots = phase == "ChapterSlots";
            require(Application.productName.StartsWith("ESCUnity6-Test-", StringComparison.Ordinal) &&
                careerLibrary.Entries().Count == 0, "Use an isolated profile with no manager slots.");
            string copy = null;
            bool refusal = phase == "ChapterRefuse";
            if (phase == "ChapterGrant" || slots || refusal)
            {
                bool story = phase != "ChapterGrant";
                string prefix = story ? "legacy-player-career." : "legacy-opening.";
                copy = Path.Combine(root, prefix + Guid.NewGuid().ToString("N") + ".json");
                File.Copy(Path.Combine(Application.dataPath, "..", "Samples", story ? "Story.json" : "FPS.json"), copy);
                File.SetLastWriteTimeUtc(copy, DateTime.UtcNow);
            }
            yield return null;
            press("Enter Career Game");
            yield return null;
            press("Open Career Story Mode");
            foreach (var step in Capture("Title")) yield return step;
            press("Open Player Career");
            foreach (var step in Capture("Chapter")) yield return step;
            var chapter = button("Select Player Career Chapter 1");
            for (int i = 2; i <= 3; i++)
            {
                var later = chapter.transform.parent.parent.Find("Chapter" + i);
                var description = later.Find("Desc").GetComponent<Text>();
                require(later.Find("Lock").gameObject.activeInHierarchy && later.Find("TBC").gameObject.activeInHierarchy &&
                    !later.Find("BtnSelect").gameObject.activeInHierarchy && !later.Find("BtnBuyAndInstall").gameObject.activeInHierarchy &&
                    description.gameObject.activeInHierarchy && description.cachedTextGenerator.characterCountVisible > 0 &&
                    description.preferredHeight <= description.rectTransform.rect.height + 1 &&
                    description.text.Contains(LegacyTitleGameSettings.English ? i == 2 ? "regional" : "final" :
                        i == 2 ? "地区级" : "全国赛决赛"), "Locked chapters must still show their own localized summaries.");
            }
            var warning = chapter.transform.Find("Warning").GetComponent<Text>();
            require(chapter.IsInteractable() != locked && warning.gameObject.activeInHierarchy == locked,
                "Wrong first-chapter unlock state.");
            if (locked)
            {
                require(warning.text.Contains(LegacyTitleGameSettings.English ? "Save a game" : "存档") &&
                    warning.cachedTextGenerator.characterCountVisible > 0 && button("Continue Player Career") == null &&
                    button("Open Player Career Saves") == null, "Explain the gate without advertising empty slots.");
                if (Screen.width == 1920) playerCareer.ExitPracticeMatch();
                else press("Return from Player Career");
                yield return null;
                require(button("Open Player Career") != null, "Return to Story Mode from the locked chapter.");
            }
            else if (phase == "ChapterGrant")
            {
                var entry = careerLibrary.Entries().Single();
                require(entry.Available && entry.FileName == Path.GetFileName(copy) && DeleteCareerSlot(entry) &&
                    !File.Exists(copy), "Remove only the temporary FPS slot after unlocking.");
                press("Return from Player Career");
            }
            else if (slots)
            {
                string original = File.ReadAllText(copy);
                press("Open Player Career Saves");
                foreach (var step in Capture("Cards")) yield return step;
                require(button("Select Player Career Chapter 1") == null && button("Continue Player Career") == null,
                    "Keep the chapter controls out of the load panel.");
                var first = button("Player Career Title Save Slot 0");
                var panel = first.transform.Find("Panel");
                require(first.IsInteractable() && first.transform.Find("select").gameObject.activeInHierarchy &&
                    panel.Find("Text").GetComponent<Text>().text == "06/11" &&
                    panel.Find("Text (4)").GetComponent<Text>().text == "LV 17", "Select the original June slot.");
                press("Confirm Player Career Title Load");
                foreach (var step in Capture("Confirm")) yield return step;
                press("Cancel Player Career Save Confirmation");
                yield return null;
                press("Cancel Player Career Title Load");
                yield return null;
                require(File.ReadAllText(copy) == original && button("Select Player Career Chapter 1") != null,
                    "Cancel must leave the save and chapter selection untouched.");
                if (Screen.width >= 1920)
                {
                    press("Return from Player Career");
                    foreach (var frame in Capture("Continue")) yield return frame;
                    press("Continue Latest Player Career");
                }
                else
                {
                    press("Open Player Career Saves");
                    yield return null;
                    press("Confirm Player Career Title Load");
                    yield return null;
                    press("Load Selected Player Career");
                }
                foreach (var frame in InspectProfileLoad(true, Capture, require)) yield return frame;
                foreach (var step in Capture("Reopened")) yield return step;
                require(playerCareer.StandaloneCareer?.Date == new DateTime(2017, 6, 11) &&
                    button("Finish Career Free Time") != null && File.ReadAllText(copy) == original, "Resume at the saved evening.");
            }
            else
            {
                press("Select Player Career Chapter 1");
                require(loadingProfile, "Start the original chapter loading transition.");
                foreach (var step in Capture("Loading")) yield return step;
                while (loadingProfile) yield return null;
                if (refusal)
                {
                    // Wait for the newly activated input canvas to participate in raycasts.
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    require(GetComponentInChildren<LegacyPlayerCareerSceneTransition>() != null, "Start behind the bedroom fade.");
                    press("Advance Player Career Story");
                    require(GetComponentInChildren<LegacyPlayerCareerSceneTransition>() == null &&
                        playerCareer.StandaloneCareer.Node.id == "invite:2" &&
                        !GetComponentInChildren<LegacyPlayerCareerDialogueReveal>().Printing,
                        "The first click during the fade must only complete the current line.");
                }
                else
                    foreach (var step in ObserveScene("Bedroom", false)) yield return step;
                foreach (var step in Capture("Opening")) yield return step;
                require(playerCareer.StandaloneCareer?.Date == new DateTime(2017, 4, 8) &&
                    button("Advance Player Career Story") != null, "Enter the first story after deleting the manager slot.");
                string original = refusal ? File.ReadAllText(copy) : null;
                int count = Directory.GetFiles(root, "legacy-player-career.*.json").Length;
                var initialLine = GetComponentInChildren<LegacyPlayerCareerDialogueReveal>();
                require(initialLine != null && initialLine.GetComponent<AudioSource>()?.clip?.name == "UI_字幕出现",
                    "The opening subtitle must have its original cue.");
                float deadline = Time.realtimeSinceStartup + 6f;
                while (initialLine.Printing && Time.realtimeSinceStartup < deadline) yield return null;
                require(!initialLine.Printing && playerCareer.StandaloneCareer.Node.id == "invite:2",
                    "Completing a subtitle must wait for explicit input.");
                foreach (var step in Capture("Message")) yield return step;
                press("Advance Player Career Story");
                if (refusal || phase == "ChapterAccept")
                {
                    bool english = LegacyTitleGameSettings.English;
                    var state = playerCareer.StandaloneCareer;
                    const string advance = "Advance Player Career Story", choose = "Player Career Dialogue Choice ";
                    yield return null;
                    require(state.Node.id == "invite:8" && GetComponentsInChildren<Text>().Any(t =>
                        t.text == (english ? "Got a minute to talk?" : "可以聊聊吗?")), "Open the phone with both messages.");
                    require(initialLine.Printing, "The phone subtitle starts a new reveal.");
                    press(advance);
                    require(!initialLine.Printing && state.Node.id == "invite:8" && button(choose + 0) == null,
                        "First click finishes this line without picking up or skipping a choice.");
                    foreach (var step in Capture("PhoneLine")) yield return step;
                    press(advance);
                    yield return new WaitForSecondsRealtime(.56f);
                    foreach (var step in Capture("Phone")) yield return step;
                    var answer = button(choose + 0);
                    var sound = answer.GetComponentInParent<LegacyPlayerCareerInterfaceAudio>();
                    int played = sound.Played;
                    const string settingsKey = "ESC2027.TitleSettings";
                    bool hadSettings = PlayerPrefs.HasKey(settingsKey);
                    string previous = PlayerPrefs.GetString(settingsKey);
                    var pointer = new PointerEventData(EventSystem.current);
                    try
                    {
                        PlayerPrefs.SetString(settingsKey, "{\"Sound\":0}");
                        ExecuteEvents.Execute(answer.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                        ExecuteEvents.Execute(answer.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                        require(sound.Played == played, "Muted dialogue hover must stay silent.");
                    }
                    finally
                    {
                        if (hadSettings)
                            PlayerPrefs.SetString(settingsKey, previous);
                        else
                            PlayerPrefs.DeleteKey(settingsKey);
                    }
                    int delta = LegacyTitleSettingsView.EffectVolume > 0 ? 1 : 0;
                    ExecuteEvents.Execute(answer.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                    require(sound.Played == played + delta, "Play the cursor cue once on pointer entry.");
                    press(choose + 0);
                    require(sound.Played == played + delta * 2, "Play one confirmation before hiding the choice.");
                    yield return null;
                    if (initialLine.Printing) press(advance);
                    foreach (var step in Capture("Coach")) yield return step;
                    for (int i = 0; i < 5; i++)
                    {
                        PressStoryLine(press, advance);
                        yield return null;
                    }
                    yield return new WaitForSecondsRealtime(.56f);
                    foreach (var step in Capture("Offer")) yield return step;
                    require(state.Node.id == "invite:28" && GetComponentsInChildren<Text>().Any(t =>
                        t.text == (english ? "Are you in?" : "愿意加入我们吗？")), "Keep the last question visible.");
                    press(choose + (refusal ? 1 : 0));
                    yield return null;
                    if (refusal)
                    {
                        for (int i = 1; i <= 12; i++)
                        {
                            require(state.Node.id == "invite:end:" + i && !state.HasPlayer, "Wrong refusal line " + i);
                            if (i == 2 || i == 4 || i == 12)
                            {
                                if (initialLine.Printing) press(advance);
                                foreach (var step in Capture("Ending" + i)) yield return step;
                            }
                            PressStoryLine(press, advance);
                            yield return null;
                        }
                        yield return new WaitForSecondsRealtime(.56f);
                        foreach (var step in Capture("Choices")) yield return step;
                        require(state.Node.action == "InvitationEndingOptions" && button(choose + 0).IsInteractable() &&
                            !GetComponentsInChildren<InputField>().Any(t => t.name == "Player Career Name"),
                            "Decline must never open registration.");
                        int choice = Screen.width == 1920 ? 0 : english ? 1 : 2;
                        press(choose + choice);
                        yield return null;
                        while (loadingProfile) yield return null;
                        if (choice == 1)
                            foreach (var step in ObserveScene("Restart", false)) yield return step;
                        if (choice == 2) yield return new WaitForSecondsRealtime(.55f);
                        foreach (var step in Capture("Return")) yield return step;
                        require(choice == 0 ? playerCareer.StandaloneCareer?.Date == new DateTime(2017, 6, 11) &&
                                button("Finish Career Free Time") != null : choice == 1 ?
                                playerCareer.StandaloneCareer?.Node.id == "invite:2" : button("Enter Career Game") != null,
                            "Reload, restart or quit to the title.");
                        if (choice == 2)
                        {
                            var workshop = button("Open Career Workshop");
                            require(workshop != null && !workshop.IsInteractable() && workshop.transform.Find("Newgame1")
                                .GetComponent<Text>().text == "游戏模组" && workshop.transform.Find("Newgame1 (1)")
                                .GetComponent<Text>().cachedTextGenerator.vertexCount > 0, "Visible offline notice in Chinese.");
                            press("Enter Career Game");
                            yield return new WaitForSecondsRealtime(.55f);
                            foreach (var step in Capture("Reopen")) yield return step;
                            require(button("Open Career Story Mode") != null, "Reopen the mode list from the title.");
                        }
                        require(File.ReadAllText(copy) == original, "Declining must not replace an old story.");
                    }
                    else
                    {
                        require(state.Node.id == "invite:34", "Continue with the registration email.");
                        PressStoryLine(press, advance);
                        foreach (var step in Capture("Registration")) yield return step;
                        require(state.Node.action == "OpenUICreatePlayer" && GetComponentsInChildren<InputField>().Any(
                            t => t.name == "Player Career Name"), "Open the player form after acceptance.");
                    }
                    require(Directory.GetFiles(root, "legacy-player-career.*.json").Length == count,
                        "No new save before submitting a player.");
                    if (!refusal)
                    {
                        var fields = GetComponentsInChildren<InputField>();
                        fields.Single(t => t.name == "Player Career Name").text = "林舟";
                        fields.Single(t => t.name == "Player Career ID").text = "Pilot";
                        yield return null;
                        press("Create Player Career Player");
                        foreach (var step in Capture("Joined")) yield return step;
                        require(state.Node.id == "invite:40", "Start the accepted branch.");
                        for (int i = 0; i < 4; i++)
                        {
                            PressStoryLine(press, advance);
                            yield return null;
                        }
                        foreach (var step in Capture("Room")) yield return step;
                        string active = Path.Combine(root, state.SaveFileName);
                        string contents = File.ReadAllText(active);
                        require(state.Node.id == "rest" && button("Leave Original Player Career Bedroom") == null,
                            "The first bedroom has no free-time exit.");
                        const string computer = "Use Original Player Career Computer", bed = "Use Original Player Career Bed";
                        const string next = "Advance Player Career Rest";
                        foreach (string action in new[] { bed, computer })
                        {
                            var icon = button(action).transform.Find("Image").GetComponent<Image>();
                            require(icon.isActiveAndEnabled && icon.sprite != null && icon.sprite.texture != null,
                                "A bedroom action lost its original icon.");
                        }
                        press(computer);
                        yield return null;
                        press(next);
                        foreach (var step in Capture("Computer")) yield return step;
                        require(button("Relax at Player Career Computer") == null && button("Player Career Computer Choice 1") == null,
                            "The first evening offers only the save action.");
                        press("Player Career Computer Choice 0");
                        foreach (var step in Capture("Save")) yield return step;
                        var cards = GetComponentsInChildren<Button>().Where(row =>
                            row.name.StartsWith("Player Career Computer Slot ", StringComparison.Ordinal)).ToArray();
                        var currentSlot = cards.Single(row => row.transform.Find("Panel/Mod").gameObject.activeInHierarchy &&
                            row.transform.Find("Panel/Mod").GetComponent<Text>().text == (english ? "Current save" : "当前存档"));
                        var destination = cards.Single(row => row.transform.Find("select").gameObject.activeInHierarchy);
                        int requestedSlot = int.Parse(destination.transform.Find("Number/Text").GetComponent<Text>().text);
                        require(!currentSlot.IsInteractable() && currentSlot != destination && destination.IsInteractable() &&
                            destination.transform.Find("No").gameObject.activeInHierarchy && File.ReadAllText(active) == contents,
                            "Protect the marked current save and select an empty destination.");
                        press("Confirm Player Career Computer Save");
                        yield return null;
                        press("Cancel Player Career Save Confirmation");
                        yield return null;
                        press("Confirm Player Career Computer Save");
                        foreach (var step in Capture("Confirm")) yield return step;
                        press("Write Player Career Computer Save");
                        foreach (var step in Capture("Saved")) yield return step;
                        var files = Directory.GetFiles(root, "legacy-player-career.*.json");
                        var expectedCopy = JsonUtility.FromJson<LegacyPlayerCareer.Checkpoint>(contents);
                        require(requestedSlot > 0 && expectedCopy.manualSlot != requestedSlot, "Select a new manual slot.");
                        expectedCopy.manualSlot = requestedSlot;
                        string copyContents = JsonUtility.ToJson(expectedCopy);
                        require(files.Length == count + 2 && File.ReadAllText(active) == contents &&
                            files.Any(path => path != active && File.ReadAllText(path) == copyContents),
                            "Only the selected slot number may differ from the unchanged first-night autosave.");
                        press(next);
                        yield return null;
                        press(bed);
                        yield return null;
                        press(next);
                        foreach (var step in Capture("Bed")) yield return step;
                        press("Player Career Rest Choice 1");
                        yield return null;
                        require(state.Node.id == "rest" && File.ReadAllText(active) == contents,
                            "Declining to rest must not spend the night.");
                        press(bed);
                        yield return null;
                        press(next);
                        yield return null;
                        press("Player Career Rest Choice 0");
                        yield return null;
                        press(next);
                        foreach (var step in Capture("Relief")) yield return step;
                        press(next);
                        foreach (var step in ObserveScene("Morning", true)) yield return step;
                        foreach (var step in Capture("Morning")) yield return step;
                        require(state.Node.id == "base:2" && state.Date == new DateTime(2017, 4, 9) && state.Stress == 0 &&
                            File.ReadAllText(active) != contents && files.Any(path => path != active && File.ReadAllText(path) == copyContents),
                            "Rest once, stay above the stress floor and autosave only the active slot.");
                        PressStoryLine(press, advance);
                        foreach (var step in Capture("Map")) yield return step;
                        require(state.Node.id == "base:4" && button(advance) == null, "Only show the training room on the first map.");
                        press("Visit Original Career Training Room");
                        foreach (var step in ObserveScene("TrainingRoom", false)) yield return step;
                        foreach (var step in Capture("Owner")) yield return step;
                        require(state.Node.id == "base:12" && GetComponentsInChildren<Text>().Any(t =>
                            t.name == "Player Career Line" && t.text.Contains("Pilot")), "Meet the owner in the training room.");
                        for (int i = 0; i < 10; i++)
                        {
                            PressStoryLine(press, advance);
                            yield return null;
                            if (state.Node.id is "base:20" or "base:28")
                                foreach (var step in Capture("Member" + state.Node.actor)) yield return step;
                        }
                        require(state.Node.action == "OpenUICreateTeam", "Reach the original team form.");
                        GetComponentsInChildren<InputField>().Single(t => t.name == "Player Career Team Name").text = "New Five";
                        yield return null;
                        press("Select Player Career Team Logo 3");
                        foreach (var step in Capture("Team")) yield return step;
                        press("Create Player Career Team");
                        yield return null;
                        if (initialLine.Printing) press(advance);
                        foreach (var step in Capture("Founded")) yield return step;
                        require(state.Node.id == "base:36" && state.TeamName == "New Five" &&
                            state.Logo == "teamlogo_8" && GetComponentsInChildren<Text>().Any(t =>
                            t.name == "Player Career Line" && t.text.Contains("New Five")), "Use the chosen team name and original logo.");
                        for (int i = 0; i < 5; i++)
                        {
                            PressStoryLine(press, advance);
                            yield return null;
                        }
                        require(state.FirstScrimTransition && state.Date == new DateTime(2017, 4, 9),
                            "Enter free time directly after founding the team.");
                        yield return new WaitForSecondsRealtime(.7f);
                        foreach (var step in Capture("FreeTime")) yield return step;
                        while (state.FirstScrimTransition) yield return null;
                        foreach (var step in Capture("Scrim")) yield return step;
                        require(state.Node.id == "evening:2" && state.Stamina == 90 && state.GameExperience(0) == 0 &&
                            state.HeroUnderstanding(28) == 0 && state.LastTrainedHero == null,
                            "A new career must reach practice without paying for an extra training session.");
                        for (int i = 0; i < 4; i++)
                        {
                            if (i == 3)
                                foreach (var step in Capture("ChooseOpponent")) yield return step;
                            PressStoryLine(press, advance);
                            yield return null;
                        }
                        foreach (var step in Capture("Opponent")) yield return step;
                        require(state.Node.action == "PracticeOpponent" &&
                            GetComponentsInChildren<Text>().Any(t => t.text == "Gaint"), "Show the first opponent.");
                        const string closeScout = "Close Player Career Coach Scout";
                        const string switchRival = "Switch Player Career Lineup Team";
                        string ScoutName() => GetComponentsInChildren<Text>()
                            .Single(text => text.name == "Player Career Coach Scout Nickname").text;
                        press("Career Practice Opponent BigEye");
                        yield return new WaitForSecondsRealtime(.55f);
                        require(ScoutName() == "BigEye" && button(switchRival) == null,
                            "Only the five members of Gaint should be available before confirmation.");
                        void CheckGaintLimits()
                        {
                            var panel = GameObject.Find("Original Player Career Coach Roster").transform.Find("AbilityPanel");
                            string Label(string path) => panel.Find(path).GetComponent<Text>().text;
                            require(Label("SpiritLimit/SpiritLimit") == "50/" && Label("SpiritLimit/SpiritLimit/SpiritCurrent") == "50" &&
                                Label("StressLimit/StressLimit") == "0/" && Label("StressLimit/StressLimit/StressCurrent") == "90",
                                "The opening roster omits explicit caps. Use the match limits from the release roster.");
                        }
                        CheckGaintLimits();
                        foreach (var step in Capture("FirstOpponentDetail")) yield return step;
                        press("Next Player Career Coach Scout Member");
                        yield return null;
                        require(ScoutName() == "Grrr", "Wrap around the first opponent roster.");
                        press(closeScout);
                        yield return null;
                        require(state.Node.action == "PracticeOpponent", "Inspecting Gaint confirmed the friendly.");
                        press("Confirm Player Career Practice Opponent");
                        foreach (var step in Capture("Lineup")) yield return step;
                        require(state.Node.action == "PracticeLineup", "Open lineup from the first friendly.");
                        const string lineupReturn = "Return from Player Career Practice Overview";
                        const string settingsReturn = "Return from Player Career Draft Preferences";
                        CheckPracticeReturn(button(lineupReturn).transform, button("Confirm Player Career Practice Lineup").transform, require);
                        require(button(settingsReturn) == null, "Only the current pre-match tab may offer a return.");
                        int first = state.TeamMembers()[0], reserve = state.TeamMembers()[5];
                        press("Career Practice Rival 4");
                        yield return new WaitForSecondsRealtime(.55f);
                        require(ScoutName() == "BigEye", "Open the same player from the new lineup.");
                        CheckGaintLimits();
                        press(switchRival);
                        yield return null;
                        require(ScoutName() == (first == 0 ? state.PlayerNickname : state.PracticeMember(first).nickname),
                            "Switch from Gaint to the first home starter.");
                        foreach (var step in Capture("FirstLineupDetail")) yield return step;
                        press(closeScout);
                        yield return null;
                        press("Swap Player Career Starter 0");
                        foreach (var step in Capture("Swap")) yield return step;
                        require(button("Choose Player Career Lineup Slot 0") == null &&
                            Enumerable.Range(1, 5).All(slot => button("Choose Player Career Lineup Slot " + slot) != null),
                            "Omit the selected player from the original five-row popup.");
                        press(lineupReturn);
                        yield return null;
                        require(button("Choose Player Career Lineup Slot 5") == null && state.Node.action == "PracticeLineup" &&
                            state.TeamMembers()[0] == first && state.TeamMembers()[5] == reserve,
                            "Return must dismiss an open substitute list before leaving the lineup.");
                        press("Swap Player Career Starter 0");
                        yield return null;
                        press("Choose Player Career Lineup Slot 5");
                        yield return null;
                        require(state.TeamMembers()[0] == reserve && state.TeamMembers()[5] == first, "Swap with the bench.");
                        press("Confirm Player Career Practice Lineup");
                        foreach (var step in Capture("Settings")) yield return step;
                        CheckPracticeReturn(button(settingsReturn).transform, button("Proceed to Player Career Draft Tutorial").transform, require);
                        require(button(lineupReturn) == null, "Hide the lineup return while reviewing draft settings.");
                        press("Set Player Career Draft CustomAuto");
                        yield return null;
                        press("Reopen Player Career Lineup");
                        yield return null;
                        require(state.Node.action == "PracticeLineup" && state.TeamMembers()[0] == reserve,
                            "The preparation tab must reopen the same lineup.");
                        press("Open Player Career BP Settings");
                        foreach (var step in Capture("Custom")) yield return step;
                        require(state.Node.action == "PracticePreferences" && state.PreferredDraftMode.ToString() == "CustomAuto",
                            "Switch tabs without dropping the chosen draft mode.");
                        press("Edit Player Career Ban Priorities");
                        foreach (var step in Capture("BanPool")) yield return step;
                        string beforeBans = File.ReadAllText(active);
                        var candidate = button("Select Player Career Draft Hero 1");
                        var hover = CheckPickerHint(candidate, 1, require);
                        var rightClick = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Right };
                        ExecuteEvents.Execute(candidate.gameObject, rightClick, ExecuteEvents.pointerClickHandler);
                        yield return null;
                        require(!hover.gameObject.activeSelf && button("Back from Career Hero Catalog") != null,
                            "Right-click must replace the ban preview with the full hero page.");
                        press("Back from Career Hero Catalog");
                        yield return null;
                        press("Select Player Career Draft Hero 1");
                        press("Select Player Career Draft Hero 2");
                        press("Select Player Career Draft Hero 3");
                        var middle = button("Remove Player Career Draft Priority 1");
                        var last = button("Remove Player Career Draft Priority 2");
                        require(CheckPickerHint(middle, 2, require) == hover, "Reuse the pool hint on a ban slot.");
                        press("Remove Player Career Draft Priority 1");
                        ExecuteEvents.Execute(last.gameObject, rightClick, ExecuteEvents.pointerEnterHandler);
                        require(!hover.gameObject.activeSelf && !last.IsInteractable() && File.ReadAllText(active) == beforeBans,
                            "Discard the old hint when bans shift and do not preview empty slots or save pending edits.");
                        CheckPickerHint(middle, 3, require);
                        foreach (var step in Capture("BanHint")) yield return step;
                        ExecuteEvents.Execute(middle.gameObject, rightClick, ExecuteEvents.pointerExitHandler);
                        foreach (var step in Capture("Bans")) yield return step;
                        press("Confirm Player Career Hero Priorities");
                        yield return null;
                        press("Edit Player Career Ban Priorities");
                        yield return null;
                        foreach (int id in new[] { 2, 4, 5, 6, 7 })
                            press("Select Player Career Draft Hero " + id);
                        require(button("Remove Player Career Draft Priority 5").IsInteractable() &&
                            button("Remove Player Career Draft Priority 6") == null, "Use six priority slots.");
                        press("Cancel Player Career Hero Priorities");
                        yield return null;
                        require(state.PracticeBans.SequenceEqual(new[] { 1, 3 }), "Cancel must discard edits.");
                        press("Edit Player Career Pick Priorities 0");
                        yield return null;
                        press("Select Player Career Draft Hero 4");
                        press("Select Player Career Draft Hero 5");
                        CheckPickerHint(button("Remove Player Career Draft Priority 0"), 4, require);
                        ExecuteEvents.Execute(button("Remove Player Career Draft Priority 0").gameObject, rightClick,
                            ExecuteEvents.pointerExitHandler);
                        foreach (var step in Capture("Picks")) yield return step;
                        press("Confirm Player Career Hero Priorities");
                        yield return null;
                        press("Reopen Player Career Lineup");
                        yield return null;
                        press("Open Player Career BP Settings");
                        foreach (var step in Capture("SavedDraft")) yield return step;
                        var savedDraft = LegacyPlayerCareerStore.Discover(root).Single(entry =>
                            entry.Store.FileName == state.SaveFileName);
                        var restored = new LegacyPlayerCareer(savedDraft.Store, savedDraft.Store.Load());
                        require(restored.Node.action == "PracticePreferences" && restored.TeamMembers()[0] == reserve &&
                            restored.PracticeBans.SequenceEqual(new[] { 1, 3 }) &&
                            restored.PracticePicks(reserve).SequenceEqual(new[] { 4, 5 }),
                            "Load the swapped lineup and both ordered lists after returning from preparation.");
                    }
                }
            }
            yield return null;
            Debug.Log("Standalone chapter passed: " + phase);
        }
    }
}
#endif
