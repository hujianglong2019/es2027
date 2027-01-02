#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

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
            // Boundary cases live only in the QA player's copy of the May 19 noon samples.
            if (phase is "Noon10" or "Noon11" or "Noon14")
            {
                var input = JsonUtility.FromJson<LegacyPlayerCareer.Checkpoint>(File.ReadAllText(save));
                var imported = input.imported;
                require(imported.startAtNoon && imported.day == input.calendar.dayOffset, "Expected the first imported lunch.");
                if (phase == "Noon10")
                {
                    imported.money = 50;
                    int player = Array.FindIndex(imported.members, member => member.id == 0);
                    imported.members[player].stress = 45;
                }
                else if (phase == "Noon11")
                    imported.stamina = LegacyPlayerCareer.Original.startingStamina - 10;
                else
                {
                    imported.money = 49;
                    if (imported.traits is not { Length: 5 })
                        imported.traits = new int[5];
                    imported.traits[1] = 45; // 15 points above the first Intelligence threshold.
                }
                require(LegacyPlayerCareer.CanResume(input), "Invalid lunch fixture for " + phase);
                File.WriteAllText(save, JsonUtility.ToJson(input));
            }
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
                while (playerCareer.EnteringScene) yield return null;
                Canvas.ForceUpdateCanvases();
                string file = snapshot(phase + page);
                foreach (var step in WaitForScreen(file)) yield return step;
            }
            bool noon = phase.StartsWith("Noon", StringComparison.Ordinal);
            int scene = int.Parse(phase.Substring(noon ? 4 : 5));
            require(career.IsNoonFreeTime == noon, "The restored free-time period must match the original save.");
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
            yield return new WaitForSecondsRealtime(1.05f);
            foreach (var step in Capture("Map")) yield return step;
            press("Career Map Site " + scene);
            foreach (var step in Capture("Return")) yield return step;
            require(OnSite() && File.ReadAllText(save) == original,
                "Browsing the map should restore the site without rewriting the slot.");
            if (phase == "Noon14")
                foreach (var step in InspectReadingList(career, save, original, press, button, Capture, require))
                    yield return step;
            if (noon && scene is 10 or 11 or 12)
            {
                int money = career.Money;
                int stamina = career.Stamina;
                float stress = career.Stress;
                var artwork = GetComponentsInChildren<RawImage>().Single(item => item.name == "Scene Artwork");
                void Value(string title, string value)
                {
                    var panel = GetComponentsInChildren<Transform>().Single(t => t.name == "Career City Reward").Find("Value");
                    require(panel.gameObject.activeInHierarchy && panel.Find("Title").GetComponent<Text>().text == title &&
                        panel.Find("Value").GetComponent<Text>().text == value, "Incorrect restaurant feedback: " + title);
                }
                var store = LegacyPlayerCareerStore.Discover(Application.persistentDataPath)
                    .Single(item => item.Store.FileName == Path.GetFileName(save)).Store;
                LegacyPlayerCareer Reopen() => new LegacyPlayerCareer(store, store.Load());
                press("Enter Free Time Activity");
                yield return null;
                var meal = LegacyPlayerCareer.FreeTime.meals.Single(item => item.scene == scene);
                for (int i = 0; i < meal.greeting.Length; i++)
                {
                    press("Advance Free Time Dialogue");
                    yield return null;
                }
                foreach (var step in Capture("Order")) yield return step;
                press("Order Career Lunch");
                Value(LegacyTitleGameSettings.Localize("现金", "Cash"), "-50G");
                foreach (var step in Capture("Paid")) yield return step;
                var receipt = Reopen();
                int recovered = Math.Min(LegacyPlayerCareer.Original.startingStamina, stamina + LegacyPlayerCareer.MealRecovery);
                float after = scene == 10 ? 15 : stress;
                require(receipt.Money == money - LegacyPlayerCareer.MealPrice && receipt.Stamina == recovered &&
                    recovered > stamina && receipt.ActiveMeal?.scene == scene && receipt.Node.action == "MealPayment" &&
                    receipt.Stress == after && !receipt.TryDine(meal.kind), "Reload the purchase and its single charge.");
                for (int i = 0; i < meal.story.Length + 3; i++)
                {
                    press("Advance Free Time Dialogue");
                    yield return null;
                    var restored = Reopen();
                    require(restored.Node.id == career.Node.id && restored.Money == receipt.Money &&
                        restored.Stamina == recovered && restored.Stress == after, "Changed meal or replayed a reward.");
                    if (career.ActiveMeal == null)
                        break;
                    require(artwork.color == (i < meal.story.Length - 2 ? Color.black : Color.white),
                        "Only the meal narration should be blacked out.");
                    if (i == 0)
                        foreach (var step in Capture("Dining")) yield return step;
                    if (i == meal.story.Length - 2)
                    {
                        Value(LegacyTitleGameSettings.Localize("行动力", "Stamina"), "+" + (recovered - stamina));
                        foreach (var step in Capture("Recovery")) yield return step;
                    }
                    if (i == meal.story.Length - 1)
                    {
                        if (scene == 10)
                            Value(LegacyTitleGameSettings.Localize("压力减少", "Stress relief"), "-30");
                        else
                        {
                            string benefit = scene == 11 ? LegacyTitleGameSettings.Localize("英雄理解", "hero knowledge") :
                                LegacyTitleGameSettings.Localize("个人经验", "player XP");
                            require(GetComponentsInChildren<Text>().Any(t => t.name == "Free Time Dialogue" &&
                                t.text.Contains(benefit)), "Missing localized match bonus.");
                        }
                        foreach (var step in Capture("Receipt")) yield return step;
                    }
                }
                var evening = Reopen();
                require(evening.Money == receipt.Money && evening.Stamina == recovered &&
                    evening.Stress == after && evening.ActiveMeal == null && !evening.IsNoonFreeTime && evening.SavedFreeTimeLocation == null,
                    "The evening transition cannot pay for lunch twice or keep the old location.");
                foreach (var step in Capture("Evening")) yield return step;
            }
            if (scene == 5 && !noon && career.Date == new DateTime(2017, 4, 10))
            {
                require(button("Enter Free Time Activity") == null && button(CoachAdvance) == null,
                    "The training-room visit cannot start in the dorm.");
                press("Back to Free Time Map");
                yield return new WaitForSecondsRealtime(1.05f);
                press("Career Map Site 2");
                foreach (var step in Capture("TrainingRoom")) yield return step;
                foreach (var step in InspectTrainingCoach(career, save, original, press, button, Capture, require))
                    yield return step;
                var store = LegacyPlayerCareerStore.Discover(Application.persistentDataPath)
                    .Single(item => item.Store.FileName == Path.GetFileName(save)).Store;
                var restored = new LegacyPlayerCareer(store, store.Load());
                require(restored.Date == career.Date && restored.SavedFreeTimeLocation?.id == 5 && !restored.InNpcDialogue,
                    "Reload the original dorm after leaving the greeting.");
            }
            if (scene == 2 && !noon)
            {
                var coach = button("Enter Free Time Activity");
                require(coach.transform.parent.name.StartsWith("Career Scene Visitor ", StringComparison.Ordinal) &&
                    coach.transform.parent.Find("Image").GetComponent<Image>().sprite != null &&
                    coach.GetComponentInChildren<Text>().text == career.NpcName(16),
                    "The original training room should show a clickable portrait for Zhao Feng.");
                press("Enter Free Time Activity");
                AdvanceCoachLine(press);
                foreach (var step in Capture("Coach")) yield return step;
                require(button("Player Career Coach Choice 4") != null, "The coach should offer research.");
            }
            Debug.Log("Standalone career site restored: " + phase);
        }

        private IEnumerable InspectReadingList(LegacyPlayerCareer career, string path, string original, Action<string> press,
            Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            const string map = "Back to Free Time Map", enter = "Enter Free Time Activity", next = "Advance Free Time Dialogue",
                yes = "Career Outing Choice 0", encounter = "Enter Free Time Encounter";
            var store = LegacyPlayerCareerStore.Discover(Application.persistentDataPath)
                .Single(item => item.Store.FileName == Path.GetFileName(path)).Store;
            LegacyPlayerCareer Reload() => new(store, store.Load());
            string Speech() => GetComponentsInChildren<Text>().Single(t => t.name == "Free Time Dialogue").text;
            IEnumerable Click(params string[] items)
            {
                foreach (var item in items)
                {
                    press(item);
                    yield return null;
                }
            }

            // The May 19 bookstore sample can visit both districts before spending lunch.
            foreach (var step in Click(map, map, "Career Map Site 9", "Career Map Site 10")) yield return step;
            while (playerCareer.EnteringScene) yield return null;
            foreach (var step in Click(enter, next, next, next, next, next)) yield return step;
            require(button("Order Career Lunch").IsInteractable(), "Let the player ask for lunch with 49G.");
            press("Order Career Lunch");
            foreach (var step in capture("ShortCash")) yield return step;
            require(Speech().Contains("49G") && Speech().Contains("50G") && File.ReadAllText(path) == original,
                "An unaffordable order must explain both amounts without committing.");
            foreach (var step in Click(next, map, map, "Career Map Site 8", "Career Map Site 14")) yield return step;
            while (playerCareer.EnteringScene) yield return null;
            foreach (var step in Click(enter, next, next, next, next, next, yes)) yield return step;
            foreach (var step in capture("ShortEntry")) yield return step;
            require(Reload().Node is LegacyPlayerCareer.OutingNode { requirement: LegacyPlayerCareer.OutingRequirement.Money } &&
                Speech() == LegacyTitleGameSettings.Localize("现金不足", "Not enough money"), "Resume the declined book club fee.");
            foreach (var step in Click(next, next, next)) yield return step;
            while (playerCareer.EnteringScene) yield return null;
            require(career.IsNoonFreeTime && career.Money == 49 && button(encounter) != null,
                "Failed orders must leave the Friday encounter available.");

            // Select the normal roll for DT_bookstore_RANDOMEVENT_02 only in the isolated QA player.
            var previous = Random.state;
            try
            {
                for (int seed = 1; seed <= 256; seed++)
                {
                    Random.InitState(seed);
                    if (Random.Range(0, 5) != 1)
                        continue;
                    Random.InitState(seed);
                    press(encounter);
                    break;
                }
            }
            finally { Random.state = previous; }
            foreach (var step in capture("ReadingList")) yield return step;
            require(career.Node.id == "calendar:outing:14:2:2" && career.StatusTrait(1).Available == 15,
                "Enter the reading list swap at exactly 15 available Intelligence points.");
            foreach (var step in Click(next, next, next, next, next)) yield return step;
            foreach (var step in capture("ListChoices")) yield return step;
            var prompt = Reload();
            require(prompt.Node is LegacyPlayerCareer.OutingNode { choices: { Length: 2 } } choice &&
                prompt.OutingCopy(choice) == Speech() && button(yes).GetComponentInChildren<Text>().text ==
                LegacyTitleGameSettings.Localize("试着参加吧。", "Give it a try"), "Restore the localized list swap choices.");
            int fans = career.CareerFans;
            foreach (var step in Click(yes, next, next, next)) yield return step;
            yield return new WaitForSecondsRealtime(1.1f);
            foreach (var step in capture("ListPost")) yield return step;
            var post = Reload();
            require(post.OutingPhone && post.OutingPost?.Contains("随机书单") == true && post.CareerFans - fans is >= 182 and <= 218 &&
                post.OutingTrait(1) == 45, "Save the post and randomized fan gain before the Intelligence cost.");
            foreach (var step in Click(next, next, next, next)) yield return step;
            var result = Reload();
            require(!result.OutingPhone && result.OutingTrait(1) == 30 && result.CareerFans == post.CareerFans &&
                Speech().Contains(LegacyTitleGameSettings.Localize("下降 15", "decreased by 15")) &&
                GetComponentsInChildren<Transform>().Any(t => t.name == "Career City Reward" &&
                    t.Find("Ability").gameObject.activeInHierarchy), "Show the actual loss, once, on the original trait panel.");
            foreach (var step in capture("ListCost")) yield return step;
            foreach (var step in Click(next, next, next)) yield return step;
            var end = Reload();
            require(!end.IsNoonFreeTime && !end.InOuting && end.Money == 49 && end.OutingTrait(1) == 30 &&
                end.CareerFans == post.CareerFans && end.Date == post.Date, "Finish the swap with one post and no entry fee.");
            foreach (var step in capture("ListEnd")) yield return step;
        }
    }
}
#endif
