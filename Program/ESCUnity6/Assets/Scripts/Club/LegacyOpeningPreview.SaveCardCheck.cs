#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using static ESportsClub.Club.LegacyTitleGameSettings;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerable InspectSaving(Func<string, string> snapshot, string page, Action<bool, string> require)
        {
            var strip = transform.Find("Manager Save Progress/process");
            require(savingProfile && strip != null && strip.gameObject.activeInHierarchy, "Missing the original manual save progress.");
            var line = (RectTransform)strip.Find("ProcessSaveGame");
            var caption = strip.Find("SaveGameTip").GetComponent<Text>();
            require(line.sizeDelta.x == 0 && line.GetComponent<Image>().sprite != null &&
                caption.text == Localize("正在保存游戏…", "Saving game…"), "Show the original empty bar and localized caption.");
            HandleEscape();
            while (savingProfile && line.sizeDelta.x < 1) yield return null;
            require(savingProfile && Mathf.Abs(line.sizeDelta.x - 1920f) < .1f &&
                Mathf.Abs(strip.GetComponent<RectTransform>().anchoredPosition.y + 539) < .1f,
                "Only the completed file operation fills the full width.");
            foreach (var step in WaitForScreen(snapshot(page))) yield return step;
            while (savingProfile) yield return null;
        }

        private IEnumerable InspectProfileLoad(bool story, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            string layer = story ? "Player Career Profile Loading" : "Manager Profile Loading Layer/UILoginLoading";
            yield return null;
            var panel = transform.Find(layer);
            require(loadingProfile && panel != null && panel.gameObject.activeInHierarchy,
                "The profile did not open its own loading panel.");
            var percent = panel.Find("title").GetComponent<Text>();
            var bar = (RectTransform)panel.Find("process");
            var tip = panel.Find("tip").GetComponent<Text>();
            float deadline = Time.realtimeSinceStartup + 20f;
            while (loadingProfile && percent.text == "0%" && Time.realtimeSinceStartup < deadline)
                yield return null;
            require(loadingProfile && bar.rect.width > 0 && percent.text.EndsWith("%") &&
                !string.IsNullOrEmpty(tip.text) && tip.text.StartsWith(English ? "Tip: " : "技巧与提示："),
                "Expected progress and a localized tip during loading.");
            var events = UnityEngine.EventSystems.EventSystem.current;
            var hits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
            foreach (var point in new[] { new Vector2(.5f, .5f), new Vector2(.1f, .1f), new Vector2(.9f, .8f) })
            {
                var input = new UnityEngine.EventSystems.PointerEventData(events)
                {
                    position = new Vector2(point.x * Screen.width, point.y * Screen.height)
                };
                events.RaycastAll(input, hits);
                require(hits.Count != 0 && hits[0].gameObject.transform.IsChildOf(panel),
                    "The loading panel must block clicks on the underlying screen.");
            }
            require(events.currentSelectedGameObject == null || events.currentSelectedGameObject.transform.IsChildOf(panel),
                "The previous screen must release keyboard focus.");
            // The final frame can be displayed while WaitForScreen is still writing
            // the earlier progress image. Observe the rendered canvas throughout.
            bool full = false;
            void ObserveProgress()
            {
                if (percent != null && percent.isActiveAndEnabled && percent.text == "100%")
                    full = true;
            }
            Canvas.willRenderCanvases += ObserveProgress;
            try
            {
                foreach (var frame in capture("Loading")) yield return frame;
                while (loadingProfile && Time.realtimeSinceStartup < deadline)
                    yield return null;
            }
            finally
            {
                Canvas.willRenderCanvases -= ObserveProgress;
            }
            require(!loadingProfile && full && (panel == null || !panel.gameObject.activeInHierarchy),
                "Loading must reach 100% before handing control back.");
        }

        private IEnumerator InspectSaveCards(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            bool fps = phase == "FpsSlots";
            var game = fps ? LegacyOpeningConfig.Game.FPS : LegacyOpeningConfig.Game.MOBA;
            var config = LegacyOpeningConfig.Load("CHN", game, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var source = new LegacyOpeningLeague(config, club, 17729, 38467);
            source.SelectLeague(config.LeagueId);
            source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            source.ConfirmTeam();
            source.ManagerTutorial.SetEnabled(false);
            var day = source.OpeningDate;
            var state = source.CaptureCheckpoint(day);
            string WriteFile(string name)
            {
                var file = Path.Combine(Application.persistentDataPath, $"legacy-opening.{Guid.NewGuid():N}.json");
                state.saveName = name;
                File.WriteAllText(file, JsonUtility.ToJson(state));
                return file;
            }
            var suffix = Guid.NewGuid().ToString("N").Substring(0, 5);
            string current = "First week " + suffix, earlier = "Earlier season " + suffix;
            var path = WriteFile(current);
            var data = new FileInfo(path);
            require(state.previewBalance == source.Balance && state.previewLeagueId == source.GetEnrolledLeagueId(day),
                "The card must describe the current club, not the initial funds or division.");
            state.previewLeagueId = 0;
            state.previewBalance = 0;
            state.clubName = "Earlier club";
            string oldPath = WriteFile(earlier);
            string original = File.ReadAllText(oldPath);
            void CheckConflict(string action)
            {
                var text = GetComponentsInChildren<Text>().Single(t => t.name == "Career Save Preview");
                require(text.text.Contains(English ? "Select a save again" : "请重新选择") &&
                    text.cachedTextGenerator.characterCountVisible > 0 && !loadingProfile &&
                    !button("Delete Manager Save").IsInteractable() &&
                    (action == null || !button(action).IsInteractable()) &&
                    File.ReadAllText(oldPath) == original, "A stale selection must not load, overwrite or delete another save.");
            }
            // Back-to-back fixture writes can share a timestamp. Verify the stable tie-break separately.
            var library = new LegacyOpeningCareerLibrary(Application.persistentDataPath);
            var stamp = DateTime.UtcNow;
            File.SetLastWriteTimeUtc(path, stamp);
            File.SetLastWriteTimeUtc(oldPath, stamp);
            var first = string.CompareOrdinal(path, oldPath) < 0 ? path : oldPath;
            require(library.LatestRecoveryOrSave()?.FileName == Path.GetFileName(first),
                "Tied manual files must use ordinal file order.");
            File.SetLastWriteTimeUtc(oldPath, stamp.AddSeconds(-1));
            require(library.LatestRecoveryOrSave()?.FileName == Path.GetFileName(path),
                "The newer fixture must be listed first before entering the title.");

            IEnumerable Capture(string stage)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot(phase + stage))) yield return step;
            }
            void Choose(string prefix, string name)
            {
                var row = GetComponentsInChildren<Button>().First(b => b.name.StartsWith(prefix + " ", StringComparison.Ordinal) &&
                    b.transform.Find("Text").GetComponent<Text>().text.StartsWith(name + " ", StringComparison.Ordinal));
                ClickStandalone(row);
            }
            Transform Panel(string key) => GetComponentsInChildren<Transform>().Single(t => t.name == key)
                .Find("Animation/Info");
            void CheckCard(Transform panel, bool legacy)
            {
                var info = panel.Find("info");
                string Value(string key) => info.Find(key).GetComponent<Text>().text;
                var badge = info.Find("clubicon").GetComponent<Image>();
                var logo = info.Find("leagueIcon").GetComponent<Image>();
                require(info.gameObject.activeInHierarchy &&
                    panel.Find("title").GetComponent<Text>().text == (legacy ? earlier : current) &&
                    Value("clubicon/name") == (legacy ? "Earlier club" : club.Name) &&
                    badge.gameObject.activeInHierarchy && badge.sprite != null &&
                    !info.Find("fans").gameObject.activeSelf && !info.Find("lv").gameObject.activeSelf &&
                    Value("local") == LegacyRegionLabels.OriginalSave(club.Nation, club.Region) &&
                    Value("date") == FormatDate(day), "Match the selected club, badge, location and game date.");
                if (legacy)
                {
                    require(!logo.enabled && Value("leagueIcon/name") == "—" && Value("money/money") == "—",
                        "Do not leak a different slot's money or league into a pre-card save.");
                    return;
                }
                var option = source.LeagueOptions.Single(row => row.Id == source.GetEnrolledLeagueId(day));
                var label = logo.transform.Find("name").GetComponent<Text>();
                require(Mathf.Abs(label.rectTransform.position.y - logo.rectTransform.position.y) < 1f &&
                    label.cachedTextGenerator.lineCount == 1, "Center the full league name on the icon.");
                require(logo.enabled && logo.sprite.name == option.Icon && Value("leagueIcon/name") == option.DisplayName &&
                    Value("money/money") == FormatMoney(source.Balance) &&
                    Value("filesize/value") == FormattableString.Invariant($"{data.Length / 1048576d:F2}MB") &&
                    info.Cast<Transform>().Single(t => t.name == "date" && t.Find("value") != null)
                        .Find("value").GetComponent<Text>().text == FormatDate(data.CreationTime, true) &&
                    Value("modify/value") == FormatDate(data.LastWriteTime, true), "Use slot league, balance, size and file dates.");
            }
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            press("Enter Career Game");
            yield return null;
            press("Open Career Manager Mode");
            yield return null;
            press("Open Career Slots");
            yield return null;
            HandleEscape();
            yield return null;
            require(button("Open Career Slots") != null && button("Confirm Career Load") == null,
                "Escape from the title save list must return to manager mode.");
            press("Open Career Slots");
            foreach (var step in Capture("LoadEmpty")) yield return step;
            const string list = "Career Save Slots", pause = "Manager Local Save Panel";
            require(!Panel(list).gameObject.activeSelf && !button("Confirm Career Load").IsInteractable(),
                "The load menu starts without a selection.");
            Choose("Career Save Slot", current);
            foreach (var step in Capture("LoadSelected")) yield return step;
            CheckCard(Panel(list), false);
            Choose("Career Save Slot", earlier);
            foreach (var step in Capture("Earlier")) yield return step;
            CheckCard(Panel(list), true);
            File.SetLastWriteTimeUtc(oldPath, stamp.AddSeconds(-8));
            press("Confirm Career Load");
            foreach (var step in Capture("StaleLoad")) yield return step;
            CheckConflict("Confirm Career Load");
            Choose("Career Save Slot", earlier);
            yield return null;
            press("Delete Manager Save");
            yield return null;
            File.SetLastWriteTimeUtc(oldPath, stamp.AddSeconds(-12));
            press("Confirm Manager Save Operation");
            foreach (var step in Capture("StaleDelete")) yield return step;
            CheckConflict("Confirm Career Load");
            Choose("Career Save Slot", current);
            yield return null;
            CheckCard(Panel(list), false);
            if (Screen.width >= 1920)
            {
                press("Cancel Career Load");
                foreach (var frame in Capture("Continue")) yield return frame;
                require(button("Continue Latest Career").GetComponentsInChildren<Text>()
                    .Any(label => label.text.Contains(current)), "Continue must show the file it will open.");
                press("Continue Latest Career");
            }
            else
                press("Confirm Career Load");
            foreach (var frame in InspectProfileLoad(false, Capture, require)) yield return frame;
            foreach (var frame in Capture("Opened")) yield return frame;
            require(home != null && league?.GameType == game && home.CurrentDate == day &&
                league.PlayerClub.Name == club.Name && league.Balance == source.Balance, "Open the selected file.");
            if (button("Close Mailbox") != null) press("Close Mailbox");
            yield return null;
            press("Open Club Pause Menu");
            yield return null;
            press("Save Game  As");
            foreach (var step in Capture("SaveEmpty")) yield return step;
            Choose("Manager Save Slot", current);
            foreach (var step in Capture("SaveSelected")) yield return step;
            CheckCard(Panel(pause), false);
            press("Save Manager Career As");
            foreach (var step in Capture("Overwrite")) yield return step;
            HandleEscape();
            yield return null;
            require(button("Confirm Manager Save Operation") == null && button("Save Manager Career As") != null,
                "Escape must cancel only the overwrite confirmation.");
            CheckCard(Panel(pause), false);
            Choose("Manager Save Slot", earlier);
            yield return null;
            press("Save Manager Career As");
            yield return null;
            File.SetLastWriteTimeUtc(oldPath, stamp.AddSeconds(-16));
            press("Confirm Manager Save Operation");
            foreach (var step in Capture("StaleOverwrite")) yield return step;
            CheckConflict(null);
            require(GetComponentsInChildren<InputField>().Single(x => x.name == "Manager Save Name").text == "",
                "Never auto-select a replacement by name.");
            HandleEscape();
            yield return null;
            require(home.PauseOpen && button("Save Manager Career As") == null,
                "Closing save-as must not dismiss the pause menu.");
            press("Load Game");
            yield return null;
            Choose("Manager Save Slot", earlier);
            yield return null;
            press("Load Manager Career");
            yield return null;
            File.SetLastWriteTimeUtc(oldPath, stamp.AddSeconds(-20));
            press("Confirm Manager Save Operation");
            foreach (var step in Capture("StaleConfirm")) yield return step;
            CheckConflict("Load Manager Career");
            Choose("Manager Save Slot", current);
            foreach (var step in Capture("Reload")) yield return step;
            CheckCard(Panel(pause), false);
            press("Load Manager Career");
            foreach (var step in Capture("Confirm")) yield return step;
            press("Cancel Manager Save Confirmation");
            yield return null;
            press("Close Manager Save Panel");
            foreach (var step in Capture("Return")) yield return step;

            HandleEscape();
            yield return null;
            RawImage PauseBackground() => home.GetComponentsInChildren<RawImage>()
                .SingleOrDefault(image => image.name == "Modal Background");
            require(!home.PauseOpen && PauseBackground() == null,
                "Escape should resume from pause without a sheet still blocking the club.");
            foreach (var step in Capture("KeyboardResume")) yield return step;
            HandleEscape();
            foreach (var step in Capture("KeyboardPause")) yield return step;
            var backdrop = PauseBackground();
            var pauseMenu = home.transform.Find("Original Club Pause");
            require(home.PauseOpen && backdrop != null && backdrop.texture != null && backdrop.raycastTarget &&
                backdrop.transform.GetSiblingIndex() + 1 == pauseMenu.GetSiblingIndex(),
                "Reopening pause must blur and block the HUD behind the buttons.");
            press("GameSetting");
            yield return null;
            var welcome = settings.GetComponentsInChildren<Toggle>()
                .Single(toggle => toggle.transform.parent.name == LegacyOpeningSettings.EmailType.Welcome.ToString());
            bool wasBlocked = welcome.isOn;
            ClickStandalone(welcome);
            require(welcome.isOn != wasBlocked, "Change a draft mail preference before dismissing.");
            HandleEscape();
            yield return null;
            require(!settings.isActiveAndEnabled && home.PauseOpen, "Escape from mail settings must return to pause.");
            press("GameSetting");
            foreach (var step in Capture("KeyboardMail")) yield return step;
            require(welcome.isOn == wasBlocked, "An unconfirmed mail draft must not be applied.");
            HandleEscape();
            yield return null;
            press("Setting");
            yield return null;
            var lang = titleSettings.GetComponentsInChildren<Dropdown>(true)
                .Single(control => control.options.Any(option => option.text == "English"));
            var previousLanguage = English;
            lang.value = previousLanguage ? 0 : 1;
            HandleEscape();
            foreach (var step in Capture("KeyboardDiscard")) yield return step;
            require(button("Keep Editing Settings") != null && English == previousLanguage,
                "An unconfirmed language change must ask before discard.");
            HandleEscape();
            yield return null;
            require(titleSettings != null && button("Keep Editing Settings") == null,
                "Escape at discard must keep the unconfirmed draft open.");
            HandleEscape();
            yield return null;
            press("Confirm Discard Settings");
            yield return null;
            require(titleSettings == null && home.PauseOpen && English == previousLanguage,
                "Discard must leave the active language unchanged and restore pause.");
            var originalTime = data.LastWriteTimeUtc;
            data.Refresh();
            require(data.LastWriteTimeUtc == originalTime && File.Exists(oldPath) &&
                button("Load Game") != null && home.CurrentDate == day &&
                league.Balance == source.Balance, "Return to the same game without overwriting or loading.");

            string originalFile = save.FileName;
            press("Save Game");
            require(!home.PauseOpen, "Hide the pause panel before the quick save strip enters.");
            foreach (var step in InspectSaving(snapshot, phase + "QuickSave", require)) yield return step;
            require(!home.PauseOpen && save.FileName == originalFile, "Quick save closes pause and retains its current slot.");
            press("Open Club Pause Menu");
            yield return null;
            press("Save Game  As");
            yield return null;
            var saveInput = GetComponentsInChildren<InputField>().Single(x => x.name == "Manager Save Name");
            string fresh = "Manual " + suffix;
            saveInput.text = fresh;
            yield return null;
            press("Save Manager Career As");
            foreach (var step in InspectSaving(snapshot, phase + "SaveAs", require)) yield return step;
            string savedAs = save.FileName;
            require(savedAs != originalFile && home.PauseOpen && save.Load().saveName == fresh, "A separate slot stays active.");
            Choose("Manager Save Slot", current);
            yield return null;
            press("Save Manager Career As");
            yield return null;
            press("Confirm Manager Save Operation");
            foreach (var step in InspectSaving(snapshot, phase + "OverwriteSaved", require)) yield return step;
            require(save.FileName == originalFile && save.Load().saveName == current &&
                careerLibrary.Entries().Any(row => row.FileName == savedAs && row.DisplayName == fresh),
                "Overwrite only the selected slot, preserving the new slot.");
            press("Close Manager Save Panel");
            yield return null;
            require(home.PauseOpen, "Save As returns to the same pause panel.");
        }
    }
}
#endif
