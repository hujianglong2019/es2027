#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerator InspectStorySlots(Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            // All write and deletion actions are confined to this run's private story library.
            string folder = Path.Combine(Application.persistentDataPath, "StorySlots-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            playerCareer = new LegacyPlayerCareerView(transform, status.font, folder, () => true, () => ShowCareerMenu());
            playerCareer.BindTitle(null, null, careerMenu.RefreshStorySaves);

            string Add(string nickname, int minutes)
            {
                var file = LegacyPlayerCareerStore.New(folder);
                file.Write(new LegacyPlayerCareer.Checkpoint
                {
                    version = 1, chapter = 1, position = 4, node = "invite:40", name = "Lin", nickname = nickname
                });
                string path = Path.Combine(folder, file.FileName);
                File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(-minutes));
                return path;
            }
            var snow = Add("Snow", 1);
            var river = Add("River", 2);
            string active = File.ReadAllText(snow);
            string other = File.ReadAllText(river);
            string backup = river + ".bak";
            File.WriteAllText(backup, other);
            IEnumerable Capture(string stage)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot("StorySlots" + stage))) yield return step;
            }
            LegacyPlayerCareerSaveDialog Dialog() => GetComponentsInChildren<LegacyPlayerCareerSaveDialog>().Single();
            const string row = "Player Career Title Save Slot ", computer = "Player Career Computer Slot ";
            const string delete = "Delete Player Career Save", confirm = "Confirm Player Career Save Deletion";
            const string cancel = "Cancel Player Career Save Confirmation", enter = "Open Player Career Slots";
            const string close = "Cancel Player Career Title Load";
            press("Enter Career Game");
            yield return null;
            press("Open Career Story Mode");
            yield return null;
            press(enter);
            foreach (var step in Capture("First")) yield return step;
            require(button(close).transform.position.x > button(delete).transform.position.x &&
                button(delete).transform.position.x > button("Confirm Player Career Title Load").transform.position.x,
                "Keep the original confirm, delete and back order.");
            require(button(row + "0").transform.Find("Panel/Text (3)").GetComponent<Text>().text == "Snow" &&
                button(row + "1").transform.Find("Panel/Text (3)").GetComponent<Text>().text == "River" &&
                !button(row + "2").IsInteractable(), "Title cards must match this run's private library.");
            press(row + "1");
            foreach (var step in Capture("Selected")) yield return step;
            Dialog().RequestDeletion();
            foreach (var step in Capture("Shortcut")) yield return step;
            require(button(confirm).IsInteractable() && !button(row + "1").IsInteractable() &&
                Dialog().GetComponentsInChildren<Text>().Any(label => label.text.Contains("River") && label.text.Contains("2017/04/08")),
                "The shortcut must only ask for confirmation and name the selected player.");
            Dialog().RequestDeletion();
            playerCareer.ExitPracticeMatch();
            yield return null;
            require(!Dialog().Open && File.ReadAllText(river) == other, "Back cancels the pending deletion.");
            press(delete);
            yield return null;
            var changed = File.GetLastWriteTimeUtc(river);
            File.WriteAllText(river, other + " ");
            File.SetLastWriteTimeUtc(river, changed);
            press(confirm);
            foreach (var step in Capture("Changed")) yield return step;
            require(Dialog().Open && button(confirm) == null && File.ReadAllText(river) == other + " ",
                "A newer save must survive even with an unchanged timestamp.");
            press(cancel);
            yield return null;
            press(enter);
            yield return null;
            press(row + "1");
            yield return null;
            press(delete);
            foreach (var step in Capture("DeletePrompt")) yield return step;
            press(confirm);
            foreach (var step in Capture("Removed")) yield return step;
            require(!File.Exists(river) && File.ReadAllText(backup) == other && File.ReadAllText(snow) == active &&
                button(row + "0").transform.Find("select").gameObject.activeSelf && !button(row + "1").IsInteractable(),
                "Remove only the selected slot and select the remaining card.");
            press("Confirm Player Career Title Load");
            foreach (var step in Capture("Load")) yield return step;
            press(cancel);
            yield return null;
            press(close);
            yield return null;
            var spare = Add("Lake", 2);
            var saves = LegacyPlayerCareerStore.Discover(folder);
            var story = new LegacyPlayerCareer(saves[0].Store, saves[0].Checkpoint);
            bool wrote = false, closed = false;
            var dorm = new LegacyPlayerCareerTitleSaves(transform, status.font, saving: true);
            dorm.ShowDestinations(saves, story, _ => wrote = true, () => closed = true);
            foreach (var step in Capture("Dorm")) yield return step;
            require(!button(computer + "1").IsInteractable() && button(delete) == null, "Protect the active and new slots.");
            Dialog().RequestDeletion();
            require(!Dialog().Open, "The delete shortcut must ignore an empty slot.");
            press("Confirm Player Career Computer Save");
            foreach (var step in Capture("New")) yield return step;
            press(cancel);
            yield return null;
            press(computer + "2");
            foreach (var step in Capture("DormSelected")) yield return step;
            press("Confirm Player Career Computer Save");
            foreach (var step in Capture("Overwrite")) yield return step;
            press(cancel);
            yield return null;
            press(delete);
            foreach (var step in Capture("DormDelete")) yield return step;
            press(confirm);
            yield return null;
            require(!File.Exists(spare) && File.ReadAllText(snow) == active && !wrote && button(delete) == null &&
                !button(computer + "1").IsInteractable(), "Deleting a different save must never write the current story.");
            press("Close Player Career Computer Saves");
            yield return null;
            require(closed, "Return to the computer.");
            press(enter);
            yield return null;
            press(delete);
            yield return null;
            press(confirm);
            foreach (var step in Capture("Empty")) yield return step;
            require(!File.Exists(snow) && button(delete) == null && button("Confirm Player Career Title Load") == null,
                "A completely empty library offers neither load nor delete.");
            press(close);
            foreach (var step in Capture("Back")) yield return step;
            require(!button(enter).IsInteractable() && !button("Continue Latest Player Career").IsInteractable(),
                "The title must stop offering a deleted story.");
        }
    }
}
#endif
