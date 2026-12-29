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
        // Calendar and original-import fixtures are only reachable through CheckStandalone.
        private IEnumerator InspectExploration(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            bool incoming = phase == "PhoneVisit";
            bool noon = incoming || phase == "FreeNoon";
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
            require(career != null && career.CanVisitFreeTime && career.IsNoonFreeTime == noon &&
                career.Date == (incoming ? new DateTime(2017, 5, 20) : new DateTime(2017, 4, 14)), "Incorrect free-time slot.");
            string Location() => GetComponentsInChildren<Text>().Single(t => t.name == "Free Time Location").text;
            IEnumerable Capture(string page)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                string file = snapshot(phase + page);
                foreach (var step in WaitForScreen(file)) yield return step;
            }

            if (incoming)
            {
                require(career.InNpcDialogue && !career.NpcDialoguePhone,
                    "The missed appointment should appear before the lunch menu.");
                foreach (var step in Capture("Notice")) yield return step;
                press("Advance Free Time Dialogue");
                foreach (var step in Capture("Message")) yield return step;
                string text = GetComponentsInChildren<Text>().Single(t => t.name == "Free Time Dialogue").text;
                var messages = GetComponentsInChildren<Image>()
                    .Where(i => i.name == "Icon" && i.transform.parent.name.StartsWith("Career Contact Message "))
                    .Select(i => i.transform.parent).ToArray();
                require(career.NpcDialoguePhone && text.Contains("IceSword") && !text.Contains("{") &&
                    messages.Length == 2 && messages.All(m => m.Find("Icon").GetComponent<Image>().sprite != null) &&
                    messages.Any(m => m.Find("Text").GetComponent<Text>().text.Contains(career.PlayerNickname)) &&
                    messages.Select(m => m.Find("Text").GetComponent<Text>()).All(label =>
                        !label.text.Contains("{") && label.cachedTextGenerator.characterCountVisible >= label.text.Length),
                    "The original chat must show two messages, the portrait and the player's nickname.");
                press("Advance Free Time Dialogue");
                foreach (var step in Capture("Reply")) yield return step;
                require(button("Career Outing Choice 1") != null, "The player should also be able to decline.");
                press("Career Outing Choice 0");
                foreach (var step in Capture("Arrival")) yield return step;
                require(!career.InNpcDialogue && career.NpcArrival == 6 &&
                    Location() == LegacyPlayerCareer.FreeTimeCopy("网吧") && File.ReadAllText(save) != original,
                    "Accepting should open the internet café and record delivery.");
                var visitor = GetComponentsInChildren<Button>().Single(b => b.name.StartsWith("Talk to Career NPC ") &&
                    b.GetComponentInChildren<Text>().text == career.NpcName(18));
                press(visitor.name);
                foreach (var step in Capture("Meeting")) yield return step;
                require(career.InNpcDialogue && career.NpcDialogueScene == 6 && !career.NpcDialoguePhone,
                    "The appointment must lead to a real conversation.");
                Debug.Log("Standalone invitation passed: new message, reply, arrival and conversation.");
                yield break;
            }

            press("Open Player Career Free Time");
            foreach (var step in Capture("Training")) yield return step;
            var card = button("Open Career Next Match").transform;
            var suffix = card.Find("Date/Text").GetComponent<Text>();
            var date = card.Find("Date/Date").GetComponent<Text>();
            var end = suffix.rectTransform.TransformPoint(suffix.rectTransform.rect.xMax, 0, 0);
            var begin = date.rectTransform.TransformPoint(date.rectTransform.rect.xMin, 0, 0);
            require(end.x < begin.x && suffix.cachedTextGenerator.characterCountVisible > 0 &&
                date.cachedTextGenerator.characterCountVisible > 0, "The date and countdown must both be visible and separated.");
            string start = Location();
            require(start == LegacyTitleGameSettings.Localize("训练室", "Training room"), "Training room caption.");
            press("Back to Free Time Map");
            foreach (var step in Capture("Base")) yield return step;
            require(button("Career Map Site 2") != null, "Training room pin.");
            press("Back to Free Time Map");
            foreach (var step in Capture("City")) yield return step;
            require((button("Career Map Site 9") != null) == noon && (button("Career Map Site 1") == null) == noon,
                "The map did not honor opening hours.");
            press("Career Map Site " + (noon ? 6 : 1));
            foreach (var step in Capture("Visit")) yield return step;
            string place = Location();
            require(place == (noon ? LegacyTitleGameSettings.Localize("网吧", "Internet café") :
                LegacyTitleGameSettings.Localize("深夜酒吧", "Late-night bar")), "Wrong place after map travel: " + place);
            press("Open Free Time Social");
            foreach (var step in Capture("Social")) yield return step;
            press("Close Player Career Social");
            yield return null;
            press("Open Career Menu");
            foreach (var step in Capture("Status")) yield return step;
            var status = GetComponentsInChildren<Transform>().Single(t => t.name == "Career Player Status");
            var level = status.Find("StatusPanel/Level").GetComponent<Text>();
            require(level.cachedTextGenerator.characterCountVisible > 0, "Career level is not visible.");
            press("Open Career Status Details");
            foreach (var step in Capture("Member")) yield return step;
            var slot = GetComponentsInChildren<Transform>().First(t =>
                t.name.StartsWith("Player Career Coach Scout Hero ", StringComparison.Ordinal));
            foreach (string field in new[] { "HeroIcon/Name", "Skill/Name", "Skill/Level" })
            {
                var text = slot.Find(field).GetComponent<Text>();
                require(text.gameObject.activeInHierarchy && text.cachedTextGenerator.characterCountVisible > 0,
                    "Missing hero or skill label " + field);
            }
            press("Close Player Career Coach Scout");
            yield return null;
            yield return null;
            press("Open Career Home Team");
            foreach (var step in Capture("Team")) yield return step;
            press("Open Career Settings");
            for (int i = 0; i < 15; i++) yield return null;
            foreach (var step in Capture("Settings")) yield return step;
            press("Button_Cancel");
            yield return null;
            press("Open Career Hero Catalog");
            foreach (var step in Capture("Heroes")) yield return step;
            press("BtnRelation");
            foreach (var step in Capture("Contacts")) yield return step;
            press("Back from Career Hero Catalog");
            yield return null;
            press("Open Career Menu");
            yield return null;
            press("Open Career Food Bag");
            foreach (var step in Capture("Bag")) yield return step;
            press("Close Career Goods");
            yield return null;
            require(Location() == place, "The navigation did not preserve the visited location.");
            press("Back to Free Time Map");
            yield return null;
            press("Career Map Site 13");
            yield return null;
            press("Career Map Site 2");
            yield return null;
            require(Location() == start, "Could not return to the training room.");
            press("Exit Career Free Time");
            yield return null;
            require(button("Open Player Career Free Time") != null && File.ReadAllText(save) == original,
                "Browsing changed the save or did not return to the schedule.");
            Debug.Log("Standalone career exploration passed: " + phase);
        }
    }
}
#endif
