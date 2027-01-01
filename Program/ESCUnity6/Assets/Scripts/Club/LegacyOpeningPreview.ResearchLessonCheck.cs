#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerator InspectResearchLesson(bool resume, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            string path = Application.persistentDataPath;
            if (!resume)
            {
                // Current chapters go to the friendly. This receipt belongs to the earlier opening.
                var sample = new LegacyPlayerCareer.Checkpoint
                {
                    version = 1, chapter = LegacyPlayerCareer.Original.id, node = "midday:16",
                    name = "River", nickname = "Sunny", team = "Lake", logo = LegacyPlayerCareer.Original.logoNames[0],
                    training = new LegacyPlayerCareer.TrainingProgress
                    {
                        plan = LegacyPlayerCareer.Training.plan.id, hero = 28, charged = true, settled = true
                    }
                };
                require(LegacyPlayerCareer.CanResume(sample), "Invalid old training receipt.");
                LegacyPlayerCareerStore.New(path).Write(sample);
            }

            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            press("Enter Career Game");
            yield return null;
            press("Open Career Story Mode");
            yield return null;
            press("Continue Latest Player Career");
            while (loadingProfile) yield return null;
            yield return null;
            const string advance = "Advance Player Career Research Tutorial";
            var career = playerCareer.StandaloneCareer;
            var original = LegacyPlayerCareerStore.Discover(path).First();
            var originalSave = original.Checkpoint.Value;
            int first = resume ? 7 : 0;
            int end = resume ? 20 : 7;
            require(career.ResearchStep == first && originalSave.researchStep == first &&
                originalSave.node == "midday:16", "Did not restore the current lesson line.");
            Text Label(string id) => GetComponentsInChildren<Text>().Single(label => label.name == id);
            bool Unchanged() => career.HeroUnderstanding(1) == 0 && career.HeroUnderstanding(28) == 5 &&
                career.Stamina == 50 && !career.PendingResearch.HasValue;
            for (int line = first; line < end; line++)
            {
                require(career.ResearchStep == line && Unchanged() && button(advance) != null, $"Wrong lesson state {line}.");
                var count = Label("Player Career Research Step").rectTransform;
                require(count.anchorMin.y > .9f, "Progress overlaps the research footer.");
                if (line < 4)
                {
                    var clock = GameObject.Find("Lesson Clock").transform;
                    var level = clock.Find("SNS/Level").GetComponent<Text>();
                    var coach = GameObject.Find("Lesson Contacts").transform.Find("Item/Text").GetComponent<Text>();
                    var mapExit = GameObject.Find("Lesson Map Exit").GetComponent<Button>();
                    var next = GameObject.Find("Lesson Next Match").transform;
                    bool Drawn(Text text) => text.cachedTextGenerator.vertexCount > 0 &&
                        text.cachedTextGenerator.characterCountVisible > 0;
                    require(clock.Find("icon").GetComponent<Image>().sprite?.name == "icon_training" &&
                        Drawn(level) && Drawn(coach) && coach.text == LegacyTitleGameSettings.Localize("教练", "Coach"),
                        "Missing lesson clock, social level or coach name.");
                    var destination = mapExit.GetComponentInChildren<Text>();
                    require(!mapExit.enabled && !next.GetComponent<Button>().enabled && Drawn(destination) &&
                        destination.text == LegacyTitleGameSettings.Localize("战队基地", "Team base") &&
                        next.Find("Date/Days").GetComponent<Text>().text == "6" &&
                        next.Find("Date/Date").GetComponent<Text>().text ==
                            LegacyTitleGameSettings.Localize("4月15日", "Apr 15") &&
                        Drawn(next.Find("Team/Name").GetComponent<Text>()) && count.anchorMax.x < .72f,
                        "Missing or interactive fixture or return label behind the lesson.");
                }
                var speech = Label("Player Career Research Line");
                bool selecting = line is 4 or 8 or 13 or 16;
                bool pointing = selecting || line is 2 or 3;
                if (pointing)
                    while (speech.GetComponent<LegacyPlayerCareerDialogueReveal>().Printing) yield return null;
                else
                    press(advance);
                yield return null;
                Canvas.ForceUpdateCanvases();
                require(Label("Player Career Research Step").text == $"{line + 1} / 20" &&
                    speech.cachedTextGenerator.characterCountVisible >= speech.text.Length - 1 &&
                    speech.text.Any(letter => letter >= 0x4e00 && letter <= 0x9fff) != LegacyTitleGameSettings.English,
                    $"Incomplete or untranslated lesson line {line + 1}.");
                if (line is 5 or 7) require(Label("UnderstandAmount").text == "500", "Demo balance was lost.");
                if (line >= 17) require(!button("Start Player Career Research").IsInteractable(),
                    "Demonstration cannot create a paid skill.");
                foreach (var item in WaitForScreen(snapshot($"Lesson{line + 1:00}"))) yield return item;
                press(advance);
                yield return null;
                if (selecting)
                {
                    require(button("Next Player Career Research Step").IsInteractable() && career.ResearchStep == line &&
                        Unchanged(), "Previewing a lesson choice spent knowledge or blocked Next.");
                    var reveal = Label("Player Career Research Line").GetComponent<LegacyPlayerCareerDialogueReveal>();
                    while (reveal.Printing) yield return null;
                    foreach (var item in WaitForScreen(snapshot($"Lesson{line + 1:00}Next"))) yield return item;
                    press(advance);
                    yield return null;
                }
            }
            var latest = LegacyPlayerCareerStore.Discover(path).First();
            var saved = latest.Checkpoint.Value;
            require(latest.Store.FileName == original.Store.FileName && saved.researchStep == end &&
                saved.node == (resume ? "midday:20" : "midday:16") && Unchanged() &&
                saved.training.Equals(originalSave.training) && (button(advance) == null) == resume,
                "The original training receipt or checkpoint changed unexpectedly.");
            Debug.Log($"Research lesson {first + 1}-{end} with training rewards intact, step {saved.researchStep}.");
        }
    }
}
#endif
