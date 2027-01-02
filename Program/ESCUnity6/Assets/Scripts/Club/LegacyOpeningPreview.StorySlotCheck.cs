#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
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

            string Add(string nickname, int minutes, int manualSlot = 0)
            {
                var file = LegacyPlayerCareerStore.New(folder);
                file.Write(new LegacyPlayerCareer.Checkpoint
                {
                    version = 1, chapter = 1, position = 4, node = "invite:40", name = "Lin", nickname = nickname,
                    manualSlot = manualSlot
                });
                string path = Path.Combine(folder, file.FileName);
                File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(-minutes));
                return path;
            }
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
            bool Focused(string name) => button(name) is { } control && control.IsInteractable() &&
                EventSystem.current.currentSelectedGameObject == control.gameObject;
            void SubmitFocused(string name)
            {
                var events = EventSystem.current;
                require(Focused(name) && ExecuteEvents.Execute(events.currentSelectedGameObject,
                    new BaseEventData(events), ExecuteEvents.submitHandler), "Expected Submit on " + name);
            }
            press("Enter Career Game");
            yield return null;
            var originalDirectory = Directory.CreateDirectory(Path.Combine(folder, "OriginalCopies"));
            careerMenu.BindOriginalCopies(() => LegacyOriginalSavePreview.Copies(folder));
            File.WriteAllText(Path.Combine(originalDirectory.FullName, "Other.sav"), "manager");
            press("Open Career Story Mode");
            yield return null;
            const string resume = "Continue Latest Player Career";
            require(!button(enter).IsInteractable() && !button(resume).IsInteractable(),
                "Manager copies alone cannot enable story mode load or continue.");
            string bad = Path.Combine(originalDirectory.FullName, "Broken.SAVCAREER");
            File.WriteAllText(bad, "incomplete");
            careerMenu.RefreshStorySaves();
            require(button(enter).IsInteractable() && !button(resume).IsInteractable(),
                "A copy on a fresh profile enables story load, never continue.");
            press(enter);
            yield return null;
            press(row + "0");
            foreach (var step in Capture("CopyInvalid")) yield return step;
            require(button(delete) == null, "Original story files cannot be deleted.");
            press("Confirm Player Career Title Load");
            foreach (var step in Capture("CopyError")) yield return step;
            require(button("Import Selected Player Career") == null && button(cancel) != null,
                "An unreadable copy must only offer a return action.");
            press(cancel);
            yield return null;
            press(close);
            yield return null;
            require(File.ReadAllText(bad) == "incomplete" && LegacyPlayerCareerStore.Discover(folder).Count == 0,
                "Inspecting a copy must not modify it or create a save.");
            string sample = Path.Combine(Application.dataPath, "..", "Samples", "April10Room.savCareer");
            if (File.Exists(sample))
            {
                string path = Path.Combine(originalDirectory.FullName, "April10Room.savCareer");
                File.Copy(sample, path);
                careerMenu.RefreshStorySaves();
                press(enter);
                foreach (var step in Capture("Copy")) yield return step;
                require(button(row + "0").transform.Find("Panel/Text (3)").GetComponent<Text>().text == "Lake" &&
                    button(delete) == null && !button(row + "2").IsInteractable(),
                    "Expected one importable original, one unreadable copy and no manager cards.");
                press("Confirm Player Career Title Load");
                foreach (var step in Capture("CopyPrompt")) yield return step;
                require(button("Import Selected Player Career") != null, "Missing import confirmation.");
                press(cancel);
                yield return null;
                press(close);
                yield return null;
                require(File.ReadAllBytes(path).SequenceEqual(File.ReadAllBytes(sample)) &&
                    LegacyPlayerCareerStore.Discover(folder).Count == 0, "Cancel wrote a story save or changed the source.");
            }
            careerMenu.BindOriginalCopies(() => Array.Empty<string>());
            var snow = Add("Snow", 1);
            var river = Add("River", 2);
            string active = File.ReadAllText(snow);
            string other = File.ReadAllText(river);
            string backup = river + ".bak";
            File.WriteAllText(backup, other);
            careerMenu.RefreshStorySaves();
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
            dorm.ShowDestinations(saves, story, (_, _) => wrote = true, () => closed = true);
            foreach (var step in Capture("Dorm")) yield return step;
            require(!button(computer + "0").IsInteractable() && button(computer + "19").IsInteractable() &&
                button(computer + "2").transform.Find("select").gameObject.activeSelf && button(delete) == null,
                "Protect the active slot and select the first free numbered destination.");
            Dialog().RequestDeletion();
            require(!Dialog().Open, "The delete shortcut must ignore an empty slot.");
            require(Focused(computer + "2"), "The first free slot must accept Submit immediately.");
            EventSystem.current.SetSelectedGameObject(null);
            require(dorm.KeepCareerSlotFocus() && Focused(computer + "2"),
                "Clicking the scroll background must not strand the highlighted slot.");
            SubmitFocused(computer + "2");
            foreach (var step in Capture("New")) yield return step;
            require(dorm.KeepCareerSlotFocus() && Dialog().Open && Focused(cancel) && !wrote,
                "One Submit must open the prompt without accepting a write or stealing focus from Cancel.");
            SubmitFocused(cancel);
            yield return null;
            require(!Dialog().Open && Focused(computer + "2") && !wrote,
                "Cancelling a new save returns to the highlighted empty slot.");
            press(computer + "1");
            foreach (var step in Capture("DormSelected")) yield return step;
            SubmitFocused(computer + "1");
            foreach (var step in Capture("Overwrite")) yield return step;
            press(cancel);
            yield return null;
            require(Focused(computer + "1") && !wrote, "Return to the selected occupied slot after cancellation.");
            press(delete);
            foreach (var step in Capture("DormDelete")) yield return step;
            require(Focused(cancel) && dorm.TryBack() && Focused(computer + "1") && File.Exists(spare),
                "Backing out of deletion restores the same slot without deleting its file.");
            press(delete);
            yield return null;
            press(confirm);
            yield return null;
            require(!File.Exists(spare) && File.ReadAllText(snow) == active && !wrote && button(delete) == null &&
                !button(computer + "0").IsInteractable() && Focused(computer + "1"),
                "Deletion must focus the new free destination and leave the current story untouched.");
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

            // Two copied files claim the same manual position. Neither can hide an older save.
            for (int n = 1; n <= 19; n++) Add("Story" + n, n + 2);
            Add("Duplicate", 2, 20);
            string latest = Add("Newest", 1, 20);
            var library = LegacyPlayerCareerStore.Discover(folder);
            var review = new LegacyPlayerCareerTitleSaves(transform, status.font);
            LegacyPlayerCareerStore.Entry loaded = null;
            review.Show(library, entry => loaded = entry);
            foreach (var step in Capture("Overflow")) yield return step;
            string NameOnCard(int index) => button(row + index).transform.Find("Panel/Text (3)").GetComponent<Text>().text;
            require(library.Count == 21 && Enumerable.Range(0, 21).Select(NameOnCard).Distinct().Count() == 21 &&
                NameOnCard(19) == "Newest" && NameOnCard(0) == "Duplicate" &&
                button(row + "19").transform.Find("select").gameObject.activeSelf,
                "Retain every entry, pin the newer duplicate to 20 and select the latest file.");
            press(row + "19");
            foreach (var step in Capture("NumberedLoad")) yield return step;
            press("Load Selected Player Career");
            yield return null;
            require(loaded != null && loaded.Store.FileName == Path.GetFileName(latest) &&
                loaded.Store.Load().manualSlot == 20, "Load the actual file shown in slot 20.");
            // In-career settings supplies the active file and may reload it, but cannot delete it.
            bool reloaded = false;
            review.Show(library, _ => reloaded = true, currentFile: loaded.Store.FileName);
            yield return null;
            SubmitFocused(row + "19");
            yield return null;
            require(Focused(cancel) && !reloaded && button(delete) == null && !button(row + "19").IsInteractable(),
                "The current file may prompt for reload without confirming it or exposing deletion.");
            SubmitFocused(cancel);
            yield return null;
            require(!reloaded && Focused(row + "19") && review.TryBack(),
                "Cancel must restore the displayed load slot, including on a scrolled list.");
            dorm.ShowDestinations(library, new LegacyPlayerCareer(loaded.Store, loaded.Checkpoint),
                (_, _) => wrote = true, () => closed = true);
            foreach (var step in Capture("ExtraSlot")) yield return step;
            require(!button(computer + "19").IsInteractable() && Focused(computer + "21") &&
                button(computer + "21").transform.Find("select").gameObject.activeSelf,
                "A full library still offers a separate save and protects the active file.");
            press("Close Player Career Computer Saves");
            yield return null;
            require(!wrote && LegacyPlayerCareerStore.Discover(folder).Count == 21,
                "Inspecting the full library must leave every file intact.");
        }
    }
}
#endif
