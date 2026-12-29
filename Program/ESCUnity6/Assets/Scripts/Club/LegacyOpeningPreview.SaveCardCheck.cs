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
            const string current = "First week", earlier = "Earlier season";
            var path = WriteFile(current);
            var data = new FileInfo(path);
            require(state.previewBalance == source.Balance && state.previewLeagueId == source.GetEnrolledLeagueId(day),
                "The card must describe the current club, not the initial funds or division.");
            state.previewLeagueId = 0;
            state.previewBalance = 0;
            state.clubName = "Earlier club";
            string oldPath = WriteFile(earlier);
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow);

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
            Choose("Career Save Slot", current);
            yield return null;
            CheckCard(Panel(list), false);
            press("Confirm Career Load");
            yield return null;
            while (loadingProfile) yield return null;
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
            press("Cancel Manager Save Confirmation");
            yield return null;
            CheckCard(Panel(pause), false);
            press("Close Manager Save Panel");
            yield return null;
            press("Load Game");
            yield return null;
            Choose("Manager Save Slot", current);
            foreach (var step in Capture("Reload")) yield return step;
            CheckCard(Panel(pause), false);
            press("Load Manager Career");
            foreach (var step in Capture("Confirm")) yield return step;
            press("Cancel Manager Save Confirmation");
            yield return null;
            press("Close Manager Save Panel");
            foreach (var step in Capture("Return")) yield return step;
            var originalTime = data.LastWriteTimeUtc;
            data.Refresh();
            require(data.LastWriteTimeUtc == originalTime && File.Exists(oldPath) &&
                button("Load Game") != null && home.CurrentDate == day &&
                league.Balance == source.Balance, "Return to the same game without overwriting or loading.");
        }
    }
}
#endif
