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
        private IEnumerator InspectChapter(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            IEnumerable Capture(string page)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var frame in WaitForScreen(snapshot(phase + page))) yield return frame;
            }

            while (button("Enter Career Game") == null) yield return null;
            string root = Application.persistentDataPath;
            bool locked = phase == "ChapterLocked", slots = phase == "ChapterSlots";
            require(Application.productName.StartsWith("ESCUnity6-Test-", StringComparison.Ordinal) &&
                careerLibrary.Entries().Count == 0, "Use an isolated profile with no manager slots.");
            string copy = null;
            if (phase == "ChapterGrant" || slots)
            {
                string prefix = slots ? "legacy-player-career." : "legacy-opening.";
                copy = Path.Combine(root, prefix + Guid.NewGuid().ToString("N") + ".json");
                File.Copy(Path.Combine(Application.dataPath, "..", "Samples", slots ? "Story.json" : "FPS.json"), copy);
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
                press("Open Player Career Saves");
                yield return null;
                press("Confirm Player Career Title Load");
                yield return null;
                press("Load Selected Player Career");
                while (loadingProfile) yield return null;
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
                foreach (var step in Capture("Opening")) yield return step;
                require(playerCareer.StandaloneCareer?.Date == new DateTime(2017, 4, 8) &&
                    button("Advance Player Career Story") != null, "Enter the first story after deleting the manager slot.");
                press("Advance Player Career Story");
            }
            yield return null;
            Debug.Log("Standalone chapter passed: " + phase);
        }
    }
}
#endif
