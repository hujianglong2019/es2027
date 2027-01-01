#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerable InspectInterview(LegacyPlayerCareer career, Func<string, string> snapshot,
            Action<string> press, Action<bool, string> require)
        {
            IEnumerable Capture(string page)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot("Interview" + page))) yield return step;
            }

            int questions = 0, cash = career.Money, fans = career.CareerFans;
            float initial = career.Stress;
            bool sawStress = false;
            for (int index = 0; career.Node.id != "calendar:noon:transition"; index++)
            {
                yield return null;
                var node = career.Node;
                require(index < 40 && node.id.StartsWith("interview:3:"), "The interview must advance to noon.");
                var line = GameObject.Find("Player Career Qualifier Line")?.GetComponent<Text>();
                if (node.choices is { Length: > 0 })
                {
                    var expected = questions switch
                    {
                        0 => LegacyTitleGameSettings.Localize("下一个对手", "next opponent"),
                        1 => LegacyTitleGameSettings.Localize("优势在哪里", "have an edge"),
                        _ => LegacyTitleGameSettings.Localize("认为什么样的战队", "the strongest")
                    };
                    require(line != null && line.text.Contains(expected) && !line.text.Contains("{") &&
                        GameObject.Find("Original Career Interview Black Screen").GetComponent<CanvasGroup>().alpha == 1 &&
                        GameObject.Find("Advance Player Career Interview") == null,
                        "Keep the interview question under the answers, with only the options accepting input.");
                    foreach (var step in Capture("Choice" + questions)) yield return step;
                    if (questions == 0)
                    {
                        var first = GameObject.Find("Player Career Interview Answer 0");
                        var rule = first.transform.Find("select/Image").GetComponent<Image>();
                        var label = first.GetComponentInChildren<Text>();
                        bool Idle() => (Color32)rule.color is { r: 178, g: 178, b: 178 } && ((Color32)label.color).a == 166;
                        require(Idle(), "An untouched answer must be dimmed.");
                        var pointer = new PointerEventData(EventSystem.current);
                        ExecuteEvents.Execute(first, pointer, ExecuteEvents.pointerEnterHandler);
                        require((Color32)rule.color is { r: 43, g: 184, b: 170 } && label.color == Color.white,
                            "Hover must light the rule and the option.");
                        foreach (var step in Capture("Hover")) yield return step;
                        ExecuteEvents.Execute(first, pointer, ExecuteEvents.pointerExitHandler);
                        require(Idle(), "Moving away must restore the unselected answer.");
                    }
                    questions++;
                    press("Player Career Interview Answer 0");
                    continue;
                }
                if (node.id is "interview:3:start" or "interview:3:8" or "interview:3:14" or
                    "interview:3:72" or "interview:3:108")
                {
                    if (node.id == "interview:3:108")
                        require(line != null && line.supportRichText && line.text.Contains("<color=#238BFF>") &&
                            line.text.Contains(LegacyTitleGameSettings.English ? "Many readers" : "很多用户"),
                            "Highlight the team and use the corrected audience response.");
                    foreach (var step in Capture("Line" + index)) yield return step;
                }
                if (node.id == "interview:3:110")
                {
                    const string card = "Original Career Interview Stress Result";
                    var receipt = GameObject.Find(card);
                    require(!sawStress && receipt != null &&
                        receipt.transform.Find("Value/Value").GetComponent<Text>().text == "+70" &&
                        line != null && line.text.Contains("70") && line.text.Contains("90"),
                        "Show the pressure card and the caption together, including the cap.");
                    sawStress = true;
                    foreach (var step in Capture("Stress")) yield return step;
                    float deadline = Time.realtimeSinceStartup + 4;
                    while (receipt.activeInHierarchy && Time.realtimeSinceStartup < deadline) yield return null;
                    require(!receipt.activeInHierarchy && line.gameObject.activeInHierarchy && career.Node.id == node.id,
                        "Keep the pressure dialogue until the player advances it.");
                    foreach (var step in Capture("After")) yield return step;
                }
                press("Advance Player Career Interview");
            }
            require(questions == 3 && sawStress && initial + 70 > career.StressLimit &&
                Mathf.Approximately(career.Stress, career.StressLimit) && career.CareerFans == fans && career.Money == cash,
                "Answer all three questions and cap the stress award without a cash or fan bonus.");
            yield return new WaitForSecondsRealtime(1f);
            var strip = GameObject.Find("Original Player Career Next Time").transform.Find("Time/Content");
            require(strip.Find("Text").GetComponent<Text>().text == LegacyTitleGameSettings.Localize("自由时间", "Free time") &&
                strip.Find("Date").GetComponent<Text>().text ==
                    LegacyTitleGameSettings.Localize("4月17日", "April 17"),
                "Show the original free-time caption and the interview date.");
            foreach (var step in Capture("Calendar")) yield return step;
            float limit = Time.realtimeSinceStartup + 12;
            while (career.Node.id == "calendar:noon:transition" && Time.realtimeSinceStartup < limit)
                yield return null;
            foreach (var step in Capture("Free")) yield return step;
            var slot = LegacyPlayerCareerStore.Discover(Application.persistentDataPath).First();
            var resumed = new LegacyPlayerCareer(slot.Store, slot.Store.Load());
            require(career.Node.id == "calendar:noon:free" && resumed.Node.id == career.Node.id &&
                Mathf.Approximately(resumed.Stress, career.Stress) && resumed.Date == new DateTime(2017, 4, 17),
                "Reopen at noon with the capped interview pressure.");
        }

        private IEnumerable InspectFinalFrame(LegacyPlayerCareer career, bool champion, Func<string, string> snapshot,
            Action<bool, string> require)
        {
            string id = career.Node.id;
            bool ending = career.Node.action == "QualifierEndingOptions";
            // The XP and point allocation views temporarily reuse the next story ID.
            if (!ending && !career.IsAprilNarrative) yield break;
            string page = id switch
            {
                "may:lg:morning:6" => "Intro",
                "may:lg:morning:10" => "Coach",
                "may:lg:win:2" or "may:lg:loss:2" => "After0",
                "may:lg:win:8" or "may:lg:loss:12" => "After3",
                "may:lg:win:16" or "may:lg:loss:20" => "After7",
                "may:lg:win:22" or "may:lg:loss:26" => "After10",
                "may:lg:win:34" or "may:lg:loss:38" => "After16",
                "may:lg:win:47" or "may:lg:loss:46" => "After20",
                "may:lg:loss:62" => "After28",
                "may:lg:loss:69" => "After29",
                "may:lg:loss:71" => "After30",
                _ => ending ? "Ending" : null
            };
            if (page == null) yield break;
            yield return null;
            Canvas.ForceUpdateCanvases();
            var root = GameObject.Find("Original Player Career Qualifier Dialogue").transform;
            var shade = root.Find("Original Career Interview Black Screen").GetComponent<CanvasGroup>();
            var speech = root.Find("Original Career Qualifier Subtitles/SubtitlesGroup/Player Career Qualifier Line").GetComponent<Text>();
            bool black = ending || id is "may:lg:loss:69" or "may:lg:loss:71" or "may:lg:win:47";
            require((shade.alpha > .99f) == black && speech.gameObject.activeInHierarchy != ending, "Final scene at " + id);
            if (!ending)
                require(!string.IsNullOrEmpty(speech.text) && !speech.text.Contains("{npc:") &&
                    !speech.text.Contains("{player") && speech.cachedTextGenerator.characterCountVisible > 0,
                    "The final speech must be visible at " + id);
            if (id == "may:lg:win:47")
                require(speech.supportRichText && speech.text.Contains("<color=#238BFF>"),
                    "Highlight the team name in the final narration.");
            string name = (champion ? "FinalWin" : "FinalLoss") + page;
            foreach (var frame in WaitForScreen(snapshot(name))) yield return frame;
        }

        private IEnumerable InspectFinalRetry(LegacyPlayerCareer career, bool champion, int cash, int fans,
            Func<string, string> snapshot, Action<string> press, Action<bool, string> require)
        {
            var entries = LegacyPlayerCareerStore.Discover(Application.persistentDataPath);
            var ending = entries.First();
            require(ending.Store.FileName == career.SaveFileName && ending.Checkpoint.Value.node == career.Node.id &&
                career.Node.id == (champion ? "may:lg:win:options" : "may:lg:loss:options") &&
                career.Money == cash + (champion ? 500 : 0) && (career.QualifierTitle == "城市冠军") == champion &&
                career.CareerFans == fans,
                $"Final result {career.Node.id}, balance {career.Money}, fans {career.CareerFans}.");

            string prefix = champion ? "FinalWin" : "FinalLoss";
            void CheckButton(int index, string expected)
            {
                var text = GameObject.Find($"Player Career Qualifier Ending Choice {index}")?.GetComponentInChildren<Text>();
                require(text != null && text.text == expected && text.cachedTextGenerator.characterCountVisible > 0,
                    $"Show the destination of ending choice {index} as {expected}.");
            }
            CheckButton(0, LegacyTitleGameSettings.Localize("回到比赛日早晨", "Restart Match Day"));
            CheckButton(2, LegacyTitleGameSettings.Localize("返回标题画面", "Return to Title"));

            void CheckEnding()
            {
                var previous = career;
                career = playerCareer.StandaloneCareer;
                require(career != null && career != previous && career.SaveFileName == ending.Store.FileName &&
                    career.Node.id == ending.Checkpoint.Value.node && career.Money == cash + (champion ? 500 : 0) &&
                    (career.QualifierTitle == "城市冠军") == champion && career.CareerFans == fans &&
                    GameObject.Find("Player Career Qualifier Ending Choice 0") != null,
                    "Continue the completed chapter without awarding a second prize.");
            }

            press("Player Career Qualifier Ending Choice 2");
            yield return new WaitForSecondsRealtime(.56f);
            require(GameObject.Find("Enter Career Game") != null && GameObject.Find("Open Player Career") == null &&
                GameObject.Find("Player Career Qualifier Ending Choice 0") == null, "Quit the ending to the title.");
            foreach (var frame in WaitForScreen(snapshot(prefix + "Title"))) yield return frame;
            press("Enter Career Game");
            yield return new WaitForSecondsRealtime(.56f);
            press("Open Career Story Mode");
            yield return new WaitForSecondsRealtime(.56f);
            press("Continue Latest Player Career");
            while (loadingProfile) yield return null;
            yield return new WaitForSecondsRealtime(.56f);
            CheckEnding();

            press("Player Career Qualifier Ending Choice 1");
            while (loadingProfile) yield return null;
            yield return new WaitForSecondsRealtime(.9f);
            var restarted = playerCareer.StandaloneCareer;
            require(restarted != null && !restarted.HasPlayer && restarted.Node.id == "invite:2" &&
                restarted.Date == new DateTime(2017, 4, 8) && restarted.SaveFileName != ending.Store.FileName &&
                LegacyPlayerCareerStore.Discover(Application.persistentDataPath).Count == entries.Count,
                "Restart at the invitation without creating a save before registration.");
            foreach (var frame in WaitForScreen(snapshot(prefix + "Restart"))) yield return frame;
            HandleEscape();
            yield return null;
            press("Continue Player Career");
            while (loadingProfile) yield return null;
            yield return new WaitForSecondsRealtime(.56f);
            CheckEnding();

            press("Player Career Qualifier Ending Choice 0");
            while (loadingProfile) yield return null;
            yield return null;
            var reloaded = new LegacyPlayerCareer(ending.Store, ending.Store.Load());
            require(career.Node.id == "may:lg:morning:6" && reloaded.Node.id == career.Node.id &&
                career.Money == cash && reloaded.Money == cash && career.QualifierTitle != "城市冠军" &&
                reloaded.QualifierTitle == career.QualifierTitle && reloaded.CareerFans == fans && career.CareerFans == fans,
                "Retry must restore the morning on disk without a championship or duplicate prize.");
            for (int i = 0; i <= 2; i++)
            {
                foreach (var frame in InspectFinalFrame(career, champion, snapshot, require)) yield return frame;
                if (i == 2) break;
                press("Advance Player Career April Story");
                yield return null;
            }
            require(career.Node.id == "may:lg:morning:10", "Talk to the coach on returning to the final.");
        }
    }
}
#endif
