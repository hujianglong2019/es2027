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
        private IEnumerator InspectSceneResume(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            string source = Path.Combine(Application.dataPath, "..", "Samples", phase + ".json");
            string save = Path.Combine(Application.persistentDataPath, "legacy-player-career." + Guid.NewGuid().ToString("N") + ".json");
            File.Copy(source, save);
            File.SetLastWriteTimeUtc(save, DateTime.UtcNow);
            string original = File.ReadAllText(save);
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            press("Enter Career Game");
            yield return null;
            press("Open Career Story Mode");
            yield return null;
            press("Continue Latest Player Career");
            while (loadingProfile) yield return null;
            yield return null;

            var career = playerCareer.StandaloneCareer;
            IEnumerable Capture(string page)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                string file = snapshot(phase + page);
                foreach (var step in WaitForScreen(file)) yield return step;
            }
            int scene = int.Parse(phase.Substring(5));
            bool OnSite()
            {
                var current = career.SavedFreeTimeLocation;
                return current != null && current.id == scene && GetComponentsInChildren<Text>()
                    .Any(t => t.name == "Free Time Location" && t.text == current.DisplayName);
            }
            require(OnSite(), "The imported story should reopen the visited scene.");
            foreach (var step in Capture("Entry")) yield return step;
            press("Exit Career Free Time");
            yield return null;
            press("Open Player Career Free Time");
            yield return null;
            require(OnSite(), "Reopening free time lost the visited scene.");
            press("Back to Free Time Map");
            foreach (var step in Capture("Map")) yield return step;
            press("Career Map Site " + scene);
            foreach (var step in Capture("Return")) yield return step;
            require(OnSite() && File.ReadAllText(save) == original,
                "Browsing the map should restore the site without rewriting the slot.");
            if (scene == 2)
            {
                var coach = button("Enter Free Time Activity");
                require(coach.transform.parent.name.StartsWith("Career Scene Visitor ", StringComparison.Ordinal) &&
                    coach.transform.parent.Find("Image").GetComponent<Image>().sprite != null &&
                    coach.GetComponentInChildren<Text>().text == career.NpcName(16),
                    "The original training room should show a clickable portrait for Zhao Feng.");
                press("Enter Free Time Activity");
                foreach (var step in Capture("Coach")) yield return step;
                require(button("Player Career Coach Choice 4") != null, "The coach should offer research.");
            }
            Debug.Log("Standalone career site restored: " + phase);
        }
    }
}
#endif
