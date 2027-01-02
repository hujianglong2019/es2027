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
    internal sealed partial class LegacyPlayerCareerView
    {
        internal bool EnteringScene => freeTime?.EnteringScene == true;
    }

    public sealed partial class LegacyOpeningPreview
    {
        private const string CoachAdvance = "Advance Player Career Coach Dialogue";

        private LegacyPlayerCareerDialogueReveal CoachLine() =>
            GetComponentsInChildren<LegacyPlayerCareerDialogueReveal>().Single(item => item.name == "Player Career Coach Dialogue Line");

        private void AdvanceCoachLine(Action<string> press)
        {
            if (CoachLine().Printing)
                press(CoachAdvance);
            press(CoachAdvance);
        }

        private IEnumerable InspectTrainingCoach(LegacyPlayerCareer career, string path, string original,
            Action<string> press, Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            const string visit = "Enter Free Time Activity", choice = "Player Career Coach Choice ";
            var date = career.Date;
            int remaining = career.DailyPracticeRemaining;
            press(visit);
            yield return null;
            var greeting = CoachLine();
            var panel = greeting.transform.parent;
            var events = EventSystem.current;
            require(greeting.Printing && panel.Find("Portrait").gameObject.activeInHierarchy &&
                !panel.Find("WaitInput").gameObject.activeInHierarchy && button(choice + 0) == null &&
                events.currentSelectedGameObject == button(CoachAdvance).gameObject,
                "The coach speaks before offering any choices.");
            var advance = button(CoachAdvance);
            var target = advance.targetGraphic;
            require(target.raycastTarget && !target.canvasRenderer.cull && target.depth >= 0,
                $"Inactive coach advance surface: raycast {target.raycastTarget}, cull {target.canvasRenderer.cull}, depth {target.depth}.");
            press(CoachAdvance);
            require(!greeting.Printing && panel.Find("WaitInput").gameObject.activeInHierarchy &&
                greeting.GetComponent<Text>().text == (LegacyTitleGameSettings.English ? "What's on your mind?" : "哦？有什么事吗？") &&
                button(choice + 0) == null && File.ReadAllText(path) == original,
                "One click must finish only the greeting.");
            foreach (var step in capture("Greeting")) yield return step;
            ExecuteEvents.Execute(events.currentSelectedGameObject, new BaseEventData(events), ExecuteEvents.submitHandler);
            var chat = button(choice + 0);
            require(chat != null && events.currentSelectedGameObject == chat.gameObject && button(choice + 1) == null &&
                Enumerable.Range(2, 4).All(i => button(choice + i) != null) &&
                !panel.Find("Portrait").gameObject.activeInHierarchy, "Five choices follow the greeting.");
            ExecuteEvents.Execute(chat.gameObject, new AxisEventData(events) { moveDir = MoveDirection.Down },
                ExecuteEvents.moveHandler);
            var edge = chat.transform.Find("select/Image").GetComponent<Image>();
            require(events.currentSelectedGameObject == button(choice + 2).gameObject &&
                edge.color == (Color)new Color32(178, 178, 178, 255), "Keyboard navigation skips the hidden preparation slot.");
            foreach (var step in capture("Coach")) yield return step;
            ExecuteEvents.Execute(chat.gameObject, new PointerEventData(events), ExecuteEvents.pointerEnterHandler);
            require(edge.color == (Color)new Color32(43, 184, 170, 255), "Only the selected line should light up.");
            foreach (var step in capture("HoverCoach")) yield return step;
            press(choice + 0);
            for (int i = 0; i < 2; i++)
            {
                yield return null;
                if (CoachLine().Printing)
                    press(CoachAdvance);
                foreach (var step in capture("Chat" + i)) yield return step;
                press(CoachAdvance);
                yield return null;
            }
            while (playerCareer.EnteringScene) yield return null;
            require(button(visit) != null, "Return to the coach after chatting.");
            foreach (var step in capture("ChatBack")) yield return step;
            press(visit);
            require(CoachLine().Printing, "A fresh visit starts with a new greeting.");
            playerCareer.ExitPracticeMatch();
            while (playerCareer.EnteringScene) yield return null;
            require(button(visit) != null && button(CoachAdvance) == null && career.Date == date &&
                career.SavedFreeTimeLocation?.id == 2 && career.DailyPracticeRemaining == remaining &&
                File.ReadAllText(path) == original, "Leaving mid-greeting must not reserve a friendly or write a save.");
        }

        private IEnumerable InspectCityMap(LegacyPlayerCareer career, bool evening, string path,
            Action<string> press, Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            string original = File.ReadAllText(path);
            const string back = "Back to Free Time Map", pin = "Career Map Site ";
            IEnumerable CheckSites(params int[] expected)
            {
                var sites = GetComponentsInChildren<LegacyPlayerCareerMapSite>();
                require(sites.Length == expected.Length && expected.All(id => button(pin + id) != null),
                    "Original opening hours and district contents must match.");
                bool Ready(LegacyPlayerCareerMapSite site) =>
                    site.transform.Find("rect/Name").GetComponent<CanvasGroup>().alpha == 1f &&
                    site.transform.Find("rect/Icon").localScale == Vector3.one;
                double deadline = Time.realtimeSinceStartupAsDouble + 6;
                while (!sites.All(Ready) && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                require(sites.All(Ready), "A site was left half open.");
            }

            require(career.CanVisitFreeTime && career.IsNoonFreeTime != evening, "Start in the training room.");
            foreach (var step in capture("Club")) yield return step;
            press(back);
            var training = button(pin + 2).transform;
            require(!training.Find("rect/Player").gameObject.activeSelf &&
                training.Find("rect/Name").GetComponent<CanvasGroup>().alpha == 0, "Do not show the label before its icon.");
            yield return new WaitForSecondsRealtime(.38f);
            foreach (var step in capture("Entering")) yield return step;
            foreach (var step in CheckSites(2, 5)) yield return step;
            require(button("Exit Career Free Time") == null && button("Finish Career Free Time") == null,
                "The map must not expose the room's end-of-period shortcuts.");
            require(training.Find("rect/Player").gameObject.activeSelf, "Mark the current room.");
            foreach (var step in capture("Base")) yield return step;
            press(back);
            var districts = evening ? CheckSites(13, 7, 1) : CheckSites(13, 6, 7, 9, 8, 4);
            foreach (var step in districts) yield return step;
            require(button(pin + 13).transform.Find("rect/Into").gameObject.activeSelf, "Show the district arrow.");
            foreach (var step in capture("City")) yield return step;
            if (!evening)
            {
                var food = button(pin + 9);
                var pointer = new PointerEventData(EventSystem.current);
                ExecuteEvents.Execute(food.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                yield return new WaitForSecondsRealtime(.4f);
                require(food.transform.Find("Selected").gameObject.activeInHierarchy, "Highlight the hovered district.");
                foreach (var step in capture("Hover")) yield return step;
                ExecuteEvents.Execute(food.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                press(pin + 9);
                foreach (var step in CheckSites(10, 11, 12)) yield return step;
                foreach (var step in capture("Street")) yield return step;
            }
            press(pin + (evening ? 1 : 11));
            yield return new WaitForSecondsRealtime(.12f);
            foreach (var step in capture("Arriving")) yield return step;
            yield return new WaitForSecondsRealtime(1.1f);
            require(career.SavedFreeTimeLocation?.id == (evening ? 1 : 11), "Restaurant or bar visit.");
            foreach (var step in capture("Venue")) yield return step;
            press(back);
            yield return null;
            if (!evening)
            {
                press(back);
                yield return null;
            }
            press(pin + 13);
            yield return null;
            press(pin + 2);
            yield return new WaitForSecondsRealtime(1.2f);
            require(career.SavedFreeTimeLocation?.id == 2 && button(pin + 5) == null, "Return to the training room.");
            foreach (var step in capture("Return")) yield return step;
            if (evening)
            {
                const string advance = "Advance Player Career Coach Dialogue";
                const string choice = "Player Career Coach Choice ";
                foreach (var step in InspectTrainingCoach(career, path, original, press, button, capture, require))
                    yield return step;
                press("Exit Career Free Time");
                yield return null;
                press("Open Player Career Evening Coach");
                foreach (var step in capture("ScheduleCoach")) yield return step;
                press(choice + 1);
                foreach (var step in capture("Prepare")) yield return step;
                for (int i = 0; i < 20 && button(advance) != null; i++)
                {
                    press(advance);
                    yield return null;
                }
                require(button("Close Player Career Coach Scout") != null, "Show the opposing team during preparation.");
                foreach (var step in capture("Rival")) yield return step;
                press("Close Player Career Coach Scout");
                foreach (var step in capture("Recap")) yield return step;
                press(advance);
                yield return new WaitForSecondsRealtime(1.2f);
                require(career.SavedFreeTimeLocation?.id == 2 && button("Enter Free Time Activity") != null,
                    "Return from scouting to the coach in the training room.");
                foreach (var step in capture("Back")) yield return step;
            }
            require(File.ReadAllText(path) == original, "Map browsing and scouting must not change the save.");
        }
    }
}
#endif
