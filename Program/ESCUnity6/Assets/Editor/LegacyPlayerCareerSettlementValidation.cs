using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine.EventSystems;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static IEnumerator ValidatePracticeSettlement()
        {
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            string directory = Path.Combine(Path.GetTempPath(), "es2027-practice-receipt-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            const string language = "ESC2027.Language";
            bool hadLanguage = PlayerPrefs.HasKey(language);
            int originalLanguage = PlayerPrefs.GetInt(language);
            try
            {
                PlayerPrefs.SetInt(language, 0);
                Button Button(string name) => host.GetComponentsInChildren<Button>().Single(button => button.name == name);
                bool Visible(string name) => host.GetComponentsInChildren<RectTransform>().Any(item => item.name == name);
                string path = Path.Combine(directory, "legacy-player-career." + Guid.NewGuid().ToString("N") + ".json");
                File.WriteAllText(path, LegacyCareerPracticeMatchValidation.PracticeFixture(1, false, releasedOpening: true));
                InvokeRegionalCup(host, "EnableCareerMenu", directory);
                InvokeRegionalCup(host, "OpenPlayerCareer");
                object view = ReadRegionalCup(host, "playerCareer");
                Button("Continue Player Career").onClick.Invoke();
                InvokeRegionalCup(view, "AdvancePracticeMatch", 4f);
                var releasedMatch = ReadRegionalCup(view, "practiceMatch");
                Require(releasedMatch != null, "Resume the released Gaint match without prior training.");
                LegacyCareerPracticeMatchValidation.ResolveMatch(releasedMatch);
                InvokeRegionalCup(view, "AdvancePracticeMatch", 2f);
                Button("Confirm Player Career Match Result").onClick.Invoke();
                object Active() => ReadRegionalCup(view, "career");
                string Stage() => (string)ReadRegionalCup(ReadRegionalCup(Active(), "Node"), "id");
                int Cash() => (int)ReadRegionalCup(Active(), "Money");
                int Xp() => (int)InvokeRegionalCup(Active(), "GameExperience", 0);
                int paid = Cash(), gained = Xp();
                Require(Stage() == "morning3:review:2" && (DateTime)ReadRegionalCup(Active(), "Date") == new DateTime(2017, 4, 9),
                    "The released coach summary must precede the next day.");
                Click("Advance Player Career Story");
                InvokeRegionalCup(view, "Show");
                Button("Continue Player Career").onClick.Invoke();
                Require(Stage() == "morning3:review:4" && Cash() == paid && Xp() == gained,
                    "Resuming the coach's dismissal cannot repeat match rewards.");
                Click("Advance Player Career Story");
                InvokeRegionalCup(view, "AdvancePracticeMatch", 10f);
                Require(Stage() == "morning3:coach:2" && (DateTime)ReadRegionalCup(Active(), "Date") == new DateTime(2017, 4, 10),
                    "The first morning briefing must follow the calendar.");
                for (int i = 0; i < 5; i++) Click("Advance Player Career Story");
                Require(Stage() == "morning3:plan" && Cash() == paid && Xp() == gained &&
                    (int)ReadRegionalCup(Active(), "Stamina") == 90, "Reach the first real training plan with full stamina.");
                // Keep the original noon fixture separate from the first training session.
                string samples = Environment.GetEnvironmentVariable("ES2027_EXPLORATION_SAMPLES");
                void ExportApril(string name)
                {
                    if (string.IsNullOrWhiteSpace(samples)) return;
                    Directory.CreateDirectory(samples);
                    File.Copy(path, Path.Combine(samples, name + ".json"), overwrite: false);
                }
                ExportApril("AprilMorning");
                int beforeFirstTraining = (int)InvokeRegionalCup(Active(), "HeroUnderstanding", 28);
                Click("Confirm Player Career Training Plan");
                Click("Select Player Career Training Hero 28");
                Click("Confirm Player Career Training Hero");
                Click("Advance Player Career Story");
                InvokeRegionalCup(view, "AdvancePracticeMatch", .6f);
                CanvasGroup Shade() => host.GetComponentsInChildren<CanvasGroup>().Single(group =>
                    group.name == "Original Career Interview Black Screen");
                Require(Stage() == "morning3:start03" && Shade().alpha == 1 && !Shade().blocksRaycasts,
                    "Darken the first drill without blocking the next subtitle.");
                for (int i = 0; i < 3; i++) Click("Advance Player Career Story");
                Click("Confirm Player Career Training Result");
                Require(Stage() == "morning3:stamina" && Shade().alpha == 1 && !Visible("Original Career Interview Stress Result"),
                    "Claiming the result must stop on the first stamina subtitle.");
                InvokeRegionalCup(view, "Show");
                Button("Continue Player Career").onClick.Invoke();
                Require(Stage() == "morning3:stamina" && Shade().alpha == 1 &&
                    host.GetComponentInChildren<LegacyPlayerCareerDialogueReveal>().GetComponent<Text>().text == "行动值减少40",
                    "Resume the paid session on its dark stamina subtitle.");
                Click("Advance Player Career Story");
                var spent = host.GetComponentsInChildren<RectTransform>().Single(item => item.name == "Original Career Interview Stress Result");
                Require(Stage() == "morning3:end03" && spent.Find("Value/Value").GetComponent<Text>().text == "-40" &&
                    spent.Find("Value/Title").GetComponent<Text>().text == "行动值减少" && Xp() == gained + 4 &&
                    (int)InvokeRegionalCup(Active(), "HeroUnderstanding", 28) == beforeFirstTraining + 5 &&
                    (int)ReadRegionalCup(Active(), "Stamina") == 50, "Show the first training cost once without paying or awarding again.");
                InvokeRegionalCup(view, "AdvancePracticeMatch", .6f);
                Require(Shade().alpha == 0 && spent.gameObject.activeInHierarchy, "Restore the training room under the stamina effect.");
                Click("Advance Player Career Story");
                InvokeRegionalCup(view, "AdvancePracticeMatch", 2f);
                Require(Stage() == "noon3:start" && Visible("Original Career Qualifier Subtitles") &&
                    !Visible("Career Story Summary") && !spent.gameObject.activeInHierarchy && (int)ReadRegionalCup(Active(), "Stamina") == 50,
                    "The released route must enter the April 10 coach dialogue in the training room.");
                ExportApril("AprilCoach");
                Debug.Log("Released April 9 friendly and April 10 briefing passed.");
                File.WriteAllText(path, LegacyCareerPracticeMatchValidation.PracticeFixture(1, playerBenched: false));
                InvokeRegionalCup(view, "Show");
                Button("Continue Player Career").onClick.Invoke();
                InvokeRegionalCup(view, "AdvancePracticeMatch", 4f);
                var match = ReadRegionalCup(view, "practiceMatch");
                Require(match != null, "An older practice start must resume the actual simulation before settlement.");
                var (events, moves, _) = LegacyCareerPracticeMatchValidation.ResolveMatch(match);
                Require(events.Count > 1 && moves > 0 && ReadRegionalCup(match, "Result") is LegacyMobaMatchClock.Finish,
                    "The real Gaint practice with a starting player must reach a terminal result.");
                var finish = (LegacyMobaMatchClock.Finish)ReadRegionalCup(match, "Result");
                InvokeRegionalCup(view, "AdvancePracticeMatch", 2f);
                Require(Visible("Original Player Career Match Result") && !Visible("Original Player Career Match Spectator"),
                    "The map must open the original MatchResult prefab after the real terminal frame.");
                string ReceiptText(string field) => host.GetComponentsInChildren<RectTransform>()
                    .Single(item => item.name == "Original Player Career Match Result").Find(field).GetComponent<Text>().text;
                var recorded = ReadRegionalCup(ReadRegionalCup(view, "career"), "CurrentPracticeResult");
                int seconds = (int)ReadRegionalCup(recorded, "GameSeconds");
                string figures = $"{ReadRegionalCup(recorded, "blueKills")}–{ReadRegionalCup(recorded, "redKills")} · " +
                    $"{seconds / 60:00}:{seconds % 60:00}";
                Require(ReceiptText("Bg/Title") == (finish.WinnerSide == 0 ? "胜利" : "失败") + " · 击杀 " + figures,
                    "The result heading must use the actual outcome, kills and elapsed time.");
                string receipt = File.ReadAllText(path);
                Require(receipt.Contains("practice:result") && receipt.Contains("\"blueKills\"") &&
                    host.GetComponentsInChildren<RectTransform>().Count(row =>
                        row.name.StartsWith("Player Career Match Reward ", StringComparison.Ordinal)) == 5,
                    "The recoverable terminal checkpoint must contain the result and show only actual starters.");

                PlayerPrefs.SetInt(language, 1);
                InvokeRegionalCup(view, "Show");
                Button("Continue Player Career").onClick.Invoke();
                string reopened = File.ReadAllText(path);
                Require(ReceiptText("Bg/Title") == (finish.WinnerSide == 0 ? "Victory" : "Defeat") + " · Kills " + figures &&
                    Button("Confirm Player Career Match Result").GetComponentInChildren<Text>(true).text == "Back" &&
                    host.GetComponentsInChildren<Text>().Any(label => label.text.EndsWith("    Evening")),
                    "The original practice receipt must reopen in English.");
                Require(Visible("Original Player Career Match Result") && receipt == reopened,
                    "Reopening the receipt must avoid replay and any reward or checkpoint rewrite.");
                Button("Confirm Player Career Match Result").onClick.Invoke();
                Require(Visible("Original Player Career Next Day") && File.ReadAllText(path).Contains("morning3:transition"),
                    "Confirmation must save the following date and play the authored two-part animation.");
                var transition = host.GetComponentsInChildren<RectTransform>().Single(item => item.name == "Original Player Career Next Day");
                Require(transition.Find("Time/Content/Text").GetComponent<Text>().text == "Daytime" &&
                    transition.Find("Time/Content/Date").GetComponent<Text>().text == "April 10" &&
                    transition.Find("Day/Month").GetComponent<Text>().text == "Apr",
                    "The April fixture must show English time and month captions.");
                PlayerPrefs.SetInt(language, 0);

                double deadline = Time.realtimeSinceStartupAsDouble + 12;
                while (Visible("Original Player Career Next Day") && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                var career = ReadRegionalCup(view, "career");
                var date = (DateTime)ReadRegionalCup(career, "Date");
                int expectedMoney = finish.WinnerSide == 0 ? 2100 : 2000;
                int reward = (int)ReadRegionalCup(career, "PracticeUnderstandingReward");
                int hero = (int)ReadRegionalCup(career, "PracticeRewardHero");
                int understanding = (int)InvokeRegionalCup(career, "HeroUnderstanding", hero);
                int exp = (int)InvokeRegionalCup(career, "GameExperience", 0);
                string morning = File.ReadAllText(path);
                Require(date == new DateTime(2017, 4, 10) && morning.Contains("morning3:start00") &&
                    (int)ReadRegionalCup(career, "Money") == expectedMoney && (int)ReadRegionalCup(career, "Stamina") == 90 &&
                    exp > 4 && reward == (finish.WinnerSide == 0 ? 1 : 0) &&
                    understanding == reward + (hero == 28 ? 5 : 0),
                    "The next morning must carry the source prize, XP and champion understanding and refresh daily stamina.");
                InvokeRegionalCup(view, "Show");
                Button("Continue Player Career").onClick.Invoke();
                career = ReadRegionalCup(view, "career");
                Require(File.ReadAllText(path) == morning && (int)ReadRegionalCup(career, "Money") == expectedMoney &&
                    (int)InvokeRegionalCup(career, "GameExperience", 0) == exp &&
                    (int)InvokeRegionalCup(career, "HeroUnderstanding", hero) == understanding,
                    "Reloading the next morning must retain the awarded values exactly once.");
                File.WriteAllText(path, morning.Replace("morning3:start00", "morning3:base"));
                Reopen();
                Click("Advance Player Career Story");
                Click("Advance Player Career Story");
                Click("Advance Player Career Story");
                Click("Confirm Player Career Training Plan");
                Require(Visible("Original Player Career Training Heroes") &&
                    host.GetComponentsInChildren<Button>().Count(button =>
                        button.name.StartsWith("Select Player Career Training Hero ", StringComparison.Ordinal)) == 30,
                    "The older morning checkpoint must reach the original hero selector and its 30 heroes.");
                Click("Return to Player Career Training Plan");
                Click("Confirm Player Career Training Plan");
                Reopen();
                int before = (int)InvokeRegionalCup(career, "HeroUnderstanding", 28);
                Click("Select Player Career Training Hero 28");
                Click("Confirm Player Career Training Hero");
                for (int line = 0; line < 4; line++)
                    Click("Advance Player Career Story");
                Require((int)ReadRegionalCup(career, "Stamina") == 50 && (int)InvokeRegionalCup(career, "GameExperience", 0) == exp &&
                    host.GetComponentsInChildren<RectTransform>().Count(item =>
                        item.name.StartsWith("Player Career Training Receipt ", StringComparison.Ordinal)) == 6,
                    "The April 10 receipt must consume stamina once, preserve the previous rewards and present six payouts.");
                string pendingTraining = File.ReadAllText(path);
                Reopen();
                Require(pendingTraining == File.ReadAllText(path) && (int)ReadRegionalCup(career, "Stamina") == 50,
                    "Reloading a pending training receipt must not deduct action points again.");
                Click("Confirm Player Career Training Result");
                Reopen();
                Require((int)InvokeRegionalCup(career, "GameExperience", 0) == exp + 4 &&
                    (int)InvokeRegionalCup(career, "HeroUnderstanding", 28) == before + 5 &&
                    !Visible("Confirm Player Career Training Result"),
                    "Reloading the completed training must retain exactly four experience and five additional understanding.");
                Click("Advance Player Career Story");
                Click("Advance Player Career Story");
                Require(Visible("Original Player Career Next Time") && !Visible("Original Player Career Next Day") &&
                    File.ReadAllText(path).Contains("noon3:transition"), "The same day must show only the original time-of-day transition.");
                Reopen();
                InvokeRegionalCup(view, "AdvancePracticeMatch", 2f);
                Require((DateTime)ReadRegionalCup(career, "Date") == date && (int)ReadRegionalCup(career, "Stamina") == 50 &&
                    host.GetComponentsInChildren<Text>().Any(item => item.text == "现在是自由时间，可以去做你想做的事情了。"),
                    "Noon must resume the real coach dialogue on the same date without resetting the morning action points.");
                Click("Advance Player Career Story");
                Reopen();
                Require(Stage() == "noon3:4" && Visible("Original Career Qualifier Subtitles") &&
                    host.GetComponentInChildren<LegacyPlayerCareerDialogueReveal>().GetComponent<Text>().text ==
                        "哦，对了，<color=#238BFF>卢明</color>想你了，你过去看看他吧，他应该有东西想给你！",
                    "The next original coach line must resolve the authored netbar owner's name.");
                for (int line = 0; line < 3; line++)
                    Click("Advance Player Career Story");
                Reopen();
                Require(File.ReadAllText(path).Contains("noon3:free") && (int)InvokeRegionalCup(career, "GameExperience", 0) == exp + 4,
                    "The authored noon dialogue must end in free time and reload without reissuing morning rewards.");

                Click("Advance Player Career Story");
                yield return null;
                Require(Visible("Original Player Career Bedroom") && Visible("Use Original Player Career Bed"),
                    "An old noon free-time save must open the authored room and its actual bed hotspot.");
                // Later fixtures have their own playerStress fields. Editing them
                // would invalidate unopened qualifiers in this early save.
                var stress = new Regex("(\"practiceResult\":\\{[^{}]*?\"playerStress\":)[0-9eE.+-]+");
                string room = stress.Replace(File.ReadAllText(path), "${1}35", 1);
                Require(stress.IsMatch(room), "The opening practice receipt must include player stress.");
                File.WriteAllText(path, room);
                Reopen();
                yield return null;
                Require(Mathf.Approximately((float)ReadRegionalCup(career, "Stress"), 35f),
                    "The bedroom must carry the match's saved mental state into the same time slot.");

                string initialSlot = path;
                string initialRoom = File.ReadAllText(initialSlot);
                string[] RoomSlots() => Directory.GetFiles(directory, "legacy-player-career.*.json");
                // Let newly enabled graphics join the canvas before the next pointer event.
                PointerClick("Use Original Player Career Computer");
                yield return null;
                Require(!Visible("Use Original Player Career Bed") &&
                    Button("Relax at Player Career Computer").GetComponentInChildren<Text>().text == "简单放松一下（到晚上）" &&
                    Button("Player Career Computer Choice 0").GetComponentInChildren<Text>().text == "保存游戏",
                    "The computer must block bed input and identify the save action.");
                PointerClick("Player Career Computer Choice 0");
                yield return null;
                Require(!Button("Player Career Computer Slot 0").interactable &&
                    Button("Player Career Computer Slot 1").transform.Find("select").gameObject.activeSelf,
                    "New save must be selected and the active autosave protected.");
                PointerClick("Confirm Player Career Computer Save");
                yield return null;
                PointerClick("Cancel Player Career Save Confirmation");
                yield return null;
                PointerClick("Close Player Career Computer Saves");
                yield return null;
                PointerClick("Player Career Computer Choice 1");
                yield return null;
                Require(Visible("Use Original Player Career Bed") && RoomSlots().Length == 1 &&
                    File.ReadAllText(path) == initialRoom, "Cancelling must leave the original room untouched.");
                PlayerPrefs.SetInt(language, 1);
                PointerClick("Use Original Player Career Computer");
                yield return null;
                Require(Button("Relax at Player Career Computer").GetComponentInChildren<Text>().text == "Unwind until evening" &&
                    Button("Player Career Computer Choice 0").GetComponentInChildren<Text>().text == "Save game",
                    "The computer must refresh its English choices.");
                PointerClick("Player Career Computer Choice 0");
                yield return null;
                PointerClick("Confirm Player Career Computer Save");
                yield return null;
                PointerClick("Write Player Career Computer Save");
                yield return null;
                Require(host.GetComponentsInChildren<Text>().Any(label => label.text.StartsWith("Saved.")) &&
                    RoomSlots().Length == 2 && File.ReadAllText(path) == initialRoom,
                    "Saving a copy must return to the computer without advancing the story.");
                PointerClick("Player Career Computer Choice 1");
                yield return null;
                PlayerPrefs.SetInt(language, 0);
                path = RoomSlots().Single(file => file != initialSlot);
                File.SetLastWriteTimeUtc(initialSlot, File.GetLastWriteTimeUtc(path).AddMinutes(-1));
                PointerClick("Use Original Player Career Computer");
                yield return null;
                PointerClick("Player Career Computer Choice 0");
                yield return null;
                PointerClick("Player Career Computer Slot 1");
                yield return null;
                PointerClick("Confirm Player Career Computer Save");
                yield return null;
                string changedCopy = File.ReadAllText(path) + "\n";
                File.WriteAllText(path, changedCopy);
                PointerClick("Write Player Career Computer Save");
                yield return null;
                Require(File.ReadAllText(path) == changedCopy &&
                    host.GetComponentsInChildren<Text>().Any(label => label.text.StartsWith("保存失败")),
                    "A concurrent edit must not be overwritten by a stale confirmation.");
                PointerClick("Player Career Computer Choice 0");
                yield return null;
                PointerClick("Player Career Computer Slot 1");
                yield return null;
                PointerClick("Confirm Player Career Computer Save");
                yield return null;
                PointerClick("Write Player Career Computer Save");
                yield return null;
                Require(RoomSlots().Length == 2 && File.ReadAllText(path) != changedCopy &&
                    File.ReadAllText(initialSlot) == initialRoom, "Retry must use the refreshed destination only.");
                PointerClick("Player Career Computer Choice 1");
                yield return null;
                InvokeRegionalCup(view, "Show");
                Click("Open Player Career Saves");
                Require(Button("Player Career Title Save Slot 1").transform.Find("Panel/Mod").GetComponent<Text>().text.StartsWith("宿舍 · "),
                    "Room snapshots must be distinguishable in the career list.");
                Click("Confirm Player Career Title Load");
                Click("Load Selected Player Career");
                career = ReadRegionalCup(view, "career");
                yield return null;
                Require((string)ReadRegionalCup(career, "SaveFileName") == Path.GetFileName(path) &&
                    Visible("Use Original Player Career Computer") && !Visible("Player Career Computer Saves") &&
                    Mathf.Approximately((float)ReadRegionalCup(career, "Stress"), 35f),
                    "The new slot must reopen at the bedroom, outside the transient save dialog.");

                PointerClick("Use Original Player Career Bed");
                Require(!Visible("Relax at Player Career Computer") &&
                    host.GetComponentsInChildren<Text>().Any(label => label.text == "打算休息一段时间吗？"),
                    "The real bed click must show the original question.");
                yield return null;
                PointerClick("Player Career Rest Choice 1");
                Require(Visible("Use Original Player Career Bed") && File.ReadAllText(path).Contains("noon3:room") &&
                    Mathf.Approximately((float)ReadRegionalCup(career, "Stress"), 35f) &&
                    (DateTime)ReadRegionalCup(career, "Date") == date && (int)ReadRegionalCup(career, "Stamina") == 50,
                    "Cancel must return to the room without changing pressure, date or stamina.");
                yield return null;
                PointerClick("Use Original Player Career Bed");
                yield return null;
                PointerClick("Player Career Rest Choice 0");
                Click("Advance Player Career Rest");
                Require(host.GetComponentsInChildren<Text>().Any(label => label.text == "-20") &&
                    Mathf.Approximately((float)ReadRegionalCup(career, "Stress"), 15f),
                    "The original rest reward must show -20 and deduct exactly 20 pressure.");
                string effect = File.ReadAllText(path);
                Require(File.ReadAllText(initialSlot) == initialRoom && effect != initialRoom,
                    "Resting after loading the copy must only advance that copy.");
                Reopen();
                Require(effect == File.ReadAllText(path) && Mathf.Approximately((float)ReadRegionalCup(career, "Stress"), 15f),
                    "Reopening the rest receipt cannot deduct pressure again.");
                InvokeRegionalCup(view, "AdvancePracticeMatch", 2f);
                Require(host.GetComponentsInChildren<Text>().Any(label => label.text == "时间很快过去了。"),
                    "The original result overlay must return control to the final bed dialogue.");
                Click("Advance Player Career Rest");
                Require(Visible("Original Player Career Next Time") && !Visible("Original Player Career Next Day"),
                    "Rest should enter the evening by the original same-day transition.");
                Reopen();
                InvokeRegionalCup(view, "AdvancePracticeMatch", 2f);
                Require((DateTime)ReadRegionalCup(career, "Date") == date &&
                    host.GetComponentsInChildren<Text>().Any(label => label.text.Contains("新的天梯目标")),
                    "The evening animation must lead to the original coach dialogue on April 10.");
                Click("Advance Player Career Story");
                Reopen();
                Require(Stage() == "evening3:4" && Visible("Original Career Qualifier Subtitles") &&
                    host.GetComponentInChildren<LegacyPlayerCareerDialogueReveal>().GetComponent<Text>().text == "希望大家能够努力训练早日达成。",
                    "Reload the final evening line before unlocking ladder goals and practice teams.");
                Click("Advance Player Career Story");
                string evening = File.ReadAllText(path);
                Reopen();
                Require(evening == File.ReadAllText(path) && evening.Contains("evening3:free") &&
                    (int)ReadRegionalCup(career, "Stamina") == 50 && Mathf.Approximately((float)ReadRegionalCup(career, "Stress"), 15f) &&
                    (int)ReadRegionalCup(career, "Money") == expectedMoney,
                    "Evening reopens with unchanged stamina, the once-applied rest and no unearned cash.");
                Click("Open Player Career Evening Coach");
                yield return null;
                ChooseCoachActivity(1, 3);
                Require(host.GetComponentsInChildren<Text>().Any(label =>
                    label.name == "Player Career Coach Scout Club" && label.text == "CrazyPink"),
                    "The original early scout must show Team B002 in the roster prefab.");
                InvokeRegionalCup(view, "ExitPracticeMatch");
                Require(host.GetComponentsInChildren<Text>().Any(label => label.name == "Player Career Coach Dialogue Line" &&
                    label.text.StartsWith("了解了吧", StringComparison.Ordinal)),
                    "Closing the roster must return to the remaining authored scout dialogue.");
                Click("Advance Player Career Coach Dialogue");
                Click("Open Player Career Evening Coach");
                yield return null;
                ChooseCoachActivity(2, 1);
                Require(host.GetComponentsInChildren<Text>().Any(label => label.name == "LadderScore" && label.text == "2000") &&
                    host.GetComponentsInChildren<Text>().Any(label => label.text.Contains("2250")) &&
                    host.GetComponentsInChildren<Text>().Any(label => label.text.Contains("奥术覆体")),
                    "The original ladder page must show its first real target and its authored reward.");
                yield return null;
                Require(!Visible("Player Career Ladder Effect Hint") && !Visible("Player Career Ladder Item Hint"),
                    "A newly opened goal page must not cover the portrait with an unrequested reward.");
                var effectButton = host.GetComponentsInChildren<Button>().Single(item => item.name == "Player Career Ladder Reward 2250 0");
                var eventData = new PointerEventData(EventSystem.current);
                ExecuteEvents.Execute(effectButton.gameObject, eventData, ExecuteEvents.pointerEnterHandler);
                Require(!Visible("Previous Player Career Ladder Goal") && Visible("Player Career Ladder Effect Hint") &&
                    host.GetComponentsInChildren<Text>().Any(label => label.text.Contains("物防和魔防 +10%")),
                    "The 2250 effect must be a preview only. An unranked slot has no claim history.");
                ExecuteEvents.Execute(effectButton.gameObject, eventData, ExecuteEvents.pointerExitHandler);
                Require(!Visible("Player Career Ladder Effect Hint"), "The reward hint must close on pointer exit.");
                yield return null;
                PointerClick("Player Career Ladder Reward 2250 1");
                Require(Visible("Player Career Ladder Item Hint") && !Visible("Player Career Ladder Effect Hint") &&
                    host.GetComponentsInChildren<Text>().Any(label => label.text.Contains("40 行动力") &&
                        label.text.Contains("基础经验 +10") && label.text.Contains("理解 +6")),
                    "Ranked training 1 must show the original stamina, base XP and hero knowledge.");
                yield return null;
                PointerClick("Player Career Ladder Reward 2250 0");
                Require(Visible("Player Career Ladder Effect Hint") && !Visible("Original Player Career Research") &&
                    File.ReadAllText(path) == evening, "An unclaimed reward must not unlock research or save a match.");
                InvokeRegionalCup(view, "ExitPracticeMatch");
                Require(!Visible("Original Player Career Evening Ladder"), "Escape must return from the ladder goals.");
                yield return null;
                ChooseCoachActivity(3, 3);
                Require((int)ReadRegionalCup(career, "DailyPracticeRemaining") == 0 && new[] { "Lttle M", "R.O.S.E", "Bank Gaming" }.All(team =>
                    host.GetComponentsInChildren<Text>().Any(label => label.text.Contains(team))),
                    "The original opponent selection prefab must list all three unlocked teams.");
                yield return null;
                PointerClick("Confirm Player Career Evening Opponent", "Image");
                Click("Return from Player Career Practice Overview");
                Require(File.ReadAllText(path).Contains("calendar:friendly:opponents") && Visible("Confirm Player Career Evening Opponent") &&
                    (int)ReadRegionalCup(career, "Money") == expectedMoney,
                    "Returning before kickoff must restore the reserved team selection without a settlement.");
                Reopen();
                Require((int)ReadRegionalCup(career, "DailyPracticeRemaining") == 0 &&
                    host.GetComponentsInChildren<Text>().Any(label => label.name == "Player Career Daily Practice Remaining" &&
                        label.text.EndsWith("1/3", StringComparison.Ordinal)),
                    "The reserved original selection must retain its displayed attempt and zero unreserved uses through reload.");
                string reserved = File.ReadAllText(path);
                foreach (int locale in new[] { 1, 0 })
                {
                    PlayerPrefs.SetInt(language, locale);
                    Reopen();
                    var rewardLabel = Button("Select Player Career Evening Opponent 102").transform
                        .Find("Reward/Text").GetComponent<Text>();
                    Require(rewardLabel.text == (locale == 1 ? "First win" : "首胜") &&
                        !rewardLabel.transform.Find("Get").gameObject.activeSelf && reserved == File.ReadAllText(path),
                        "Reopening the reserved friendly must translate the reward without granting it.");
                }
                yield return null;
                PointerClick("Select Player Career Evening Opponent 102", "Name");
                yield return null;
                PointerClick("Confirm Player Career Evening Opponent", "Image");
                Require(host.GetComponentsInChildren<Text>().Any(item => item.text == "Red Rose") &&
                    File.ReadAllText(path).Contains("evening3:lineup"),
                    "A live confirmation must save R.O.S.E as the opponent and expose its first starter in the original overview.");
                Reopen();
                Click("Confirm Player Career Practice Lineup");
                Click("Proceed to Player Career Draft Tutorial");
                if (!(bool)ReadRegionalCup(career, "PracticeDraftStarted"))
                    Click("Skip Player Career Draft Tutorial");
                // Automatic evening drafts now play each ban and pick on a three-second clock.
                deadline = Time.realtimeSinceStartupAsDouble + 75;
                while (!Visible("Confirm Player Career Draft") && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                Require(Visible("Confirm Player Career Draft"), "Evening BP must stop before the duties screen.");
                Click("Confirm Player Career Draft");
                yield return null;
                Require(Visible("Original Player Career Match Preparation"),
                    "The evening BO1 must finish a real draft and reach the original preparation.");
                Click("Continue Player Career Preparation");
                yield return null;
                Click("Continue Player Career Preparation");
                yield return null;
                Click("Start Player Career Practice Match");
                Require(Visible("Original Player Career Match Loading"), "The chosen original opponent must enter the native loading screen.");
                Require((int)ReadRegionalCup(career, "DailyPracticeRemaining") == 0,
                    "Kickoff cannot release or charge another daily allowance.");
                Reopen();
                InvokeRegionalCup(view, "AdvancePracticeMatch", 4f);
                match = ReadRegionalCup(view, "practiceMatch");
                var input = ReadRegionalCup(match, "Input");
                var opponent = ReadRegionalCup(input, "Opponent");
                var rose = RegionalCupItems(ReadRegionalCup(opponent, "Starters"))
                    .Select((starter, index) => (starter, index))
                    .Single(pair => (string)ReadRegionalCup(pair.starter, "Nickname") == "Red Rose");
                var hudRoot = host.GetComponentsInChildren<RectTransform>()
                    .Single(rect => rect.name == "Original Player Career Match Spectator");
                var roseRow = hudRoot.Find("PlayerInfo2/" + (rose.index == 0 ? "Player2Info" : $"Player2Info ({rose.index})"));
                roseRow.GetComponent<Button>().onClick.Invoke();
                Require((int)ReadRegionalCup(opponent, "TeamId") == 102 &&
                    !roseRow.Find("txt_name").gameObject.activeSelf &&
                    roseRow.Find("Statuts").gameObject.activeInHierarchy &&
                    hudRoot.Find("Career Match Log/Simple/SimpleText").GetComponent<Text>().text.StartsWith("Red Rose    K/D/A "),
                    "A ready-to-play checkpoint must restore the chosen team and show the selected starter in the HUD.");
                var (eveningEvents, _, _) = LegacyCareerPracticeMatchValidation.ResolveMatch(match);
                Require(eveningEvents.Count > 0 && ReadRegionalCup(match, "Result") is LegacyMobaMatchClock.Finish,
                    "The real R.O.S.E match must reach a terminal result through native encounters.");
                bool eveningWon = ((LegacyMobaMatchClock.Finish)ReadRegionalCup(match, "Result")).WinnerSide == 0;
                InvokeRegionalCup(view, "AdvancePracticeMatch", 2f);
                string eveningReceipt = File.ReadAllText(path);
                Require(Visible("Original Player Career Match Result") && eveningReceipt.Contains("evening3:result") &&
                    Visible("Rewards") == eveningWon &&
                    (!eveningWon || ReceiptText("Content/Viewport/Content/Rewards/Content/Desc") == "首胜奖励"),
                    "The original receipt must expose the authored team reward only on the first victory.");
                Reopen();
                Require(eveningReceipt == File.ReadAllText(path), "The evening terminal receipt must resume without replay or duplicate payment.");
                Click("Confirm Player Career Match Result");
                string eveningSettled = File.ReadAllText(path);
                Reopen();
                Require(eveningSettled == File.ReadAllText(path) && eveningSettled.Contains("calendar:friendly:close") &&
                    (int)ReadRegionalCup(career, "DailyPracticeRemaining") == 0 &&
                    (int)ReadRegionalCup(career, "Money") == expectedMoney + (eveningWon ? 100 : 0) &&
                    (bool)InvokeRegionalCup(career, "HasDefeatedEveningTeam", 102) == eveningWon,
                    "The match must settle its real cash and permanent first-win flag exactly once.");
                // Experience depends on the actual friendly result. A level-up must be acknowledged before the fatigue line.
                if ((bool)ReadRegionalCup(career, "HasPendingSettlementAllocation"))
                {
                    int unspent = (int)ReadRegionalCup(career, "AvailableAbilityPoints");
                    Require(unspent > 0, "The post-match level-up must grant at least one ability point.");
                    Click("Advance Player Career Settlement Level Up");
                    Require(Visible("Original Player Career Qualifier Ability Points"), "Open the earned point allocation.");
                    Click("Return Player Career Qualifier Ability Points");
                    Reopen();
                    Require(!(bool)ReadRegionalCup(career, "HasPendingSettlementAllocation") &&
                        (int)ReadRegionalCup(career, "AvailableAbilityPoints") == unspent &&
                        (int)ReadRegionalCup(career, "Money") == expectedMoney + (eveningWon ? 100 : 0),
                        "Deferring the new ability points must retain them without a second first-win reward.");
                    Debug.Log("Post-friendly level-up deferred through reload.");
                }
                string settledNight = File.ReadAllText(path);
                foreach (int locale in new[] { 1, 0 })
                {
                    PlayerPrefs.SetInt(language, locale);
                    Reopen();
                    yield return null;
                    var line = host.GetComponentInChildren<LegacyPlayerCareerDialogueReveal>();
                    Require(line != null && !Visible("Career Story Summary") &&
                        !line.transform.parent.Find("Portrait").gameObject.activeInHierarchy &&
                        !line.transform.parent.Find("NameBG").gameObject.activeInHierarchy &&
                        line.GetComponent<Text>().text == (locale == 1 ?
                            "You trained late. Exhausted, you washed up and went straight to bed." :
                            "一直训练到很晚，精疲力尽。简单洗漱就上床睡觉了。"),
                        "The exhausted player must hear the narrator without a coach portrait or name.");
                    PointerClick("Advance Player Career Story");
                    Require(!line.Printing && Stage() == "calendar:friendly:close" && File.ReadAllText(path) == settledNight,
                        "Completing the restored fatigue line must not advance the date or pay the match twice.");
                }
                PointerClick("Advance Player Career Story");
                Require(Visible("Original Player Career Next Day"), "The original fatigue line must lead to the next date.");
                Reopen();
                Require((DateTime)ReadRegionalCup(career, "Date") == date.AddDays(1) &&
                    (int)ReadRegionalCup(career, "Stamina") == 90 &&
                    (int)ReadRegionalCup(career, "DailyPracticeRemaining") == 1,
                    "The new date must restore the original daily allowance and stamina through reload.");
                InvokeRegionalCup(view, "AdvancePracticeMatch", 6f);
                Require(File.ReadAllText(path).Contains("calendar:digA:2"),
                    "The day transition must reach the authored April 11 training event.");
                Debug.Log($"Original evening R.O.S.E BO1 settled. Won {eveningWon}, {eveningEvents.Count} native encounters. April 11 loaded.");

                File.WriteAllText(path, evening);
                Reopen();
                int ladderUnderstanding = (int)InvokeRegionalCup(career, "HeroUnderstanding", 28);
                Click("Open Player Career Evening Coach");
                yield return null;
                ChooseCoachActivity(2, 1);
                InvokeRegionalCup(view, "ConfirmPreparationFromKeyboard");
                Click("Select Player Career Ladder Hero 28");
                Click("Confirm Player Career Ladder Hero");
                string offer = File.ReadAllText(path);
                yield return null;
                PointerClick("Return From Saved Ladder");
                PlayerPrefs.SetInt(language, 1);
                Click("Continue Player Career");
                career = ReadRegionalCup(view, "career");
                Require(Visible("Original Player Career Ladder Encounter Offer") && offer == File.ReadAllText(path) &&
                    Button("Player Career Ladder Control Automatic").GetComponentInChildren<Text>(true).text == "Play automatically" &&
                    host.GetComponentsInChildren<Text>().Any(label => label.text.EndsWith("\nChoose how to play.")) &&
                    (int)ReadRegionalCup(career, "Stamina") == 50,
                    "A saved match offer must restore the same control choice without charging early.");
                PlayerPrefs.SetInt(language, 0);
                yield return null;
                PointerClick("Player Career Ladder Control Automatic");
                deadline = Time.realtimeSinceStartupAsDouble + 20;
                while (!Visible("Player Career Chess Results") && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                Require(Visible("Player Career Chess Result 0") && !Visible("Original Player Career Ladder Result") &&
                    Button("Finish Player Career Chess Encounter").GetComponentInChildren<Text>().text == "查看积分",
                    "The automatic ladder must show participants before opening the points receipt.");
                yield return null;
                PointerClick("Finish Player Career Chess Encounter");
                Require(Visible("Original Player Career Ladder Result") && (int)ReadRegionalCup(career, "Stamina") == 40 &&
                    Mathf.Approximately((float)ReadRegionalCup(career, "Stress"), 25f) &&
                    (int)ReadRegionalCup(career, "Money") == expectedMoney,
                    "The actual automatic board must spend exactly ten stamina and add ten stress, with no cash.");
                var pointsLabel = host.GetComponentsInChildren<Text>().Single(label => label.name == "Player Career Ladder Result Points");
                int points = int.Parse(pointsLabel.text, System.Globalization.CultureInfo.InvariantCulture);
                string ladderReceipt = File.ReadAllText(path);
                yield return null;
                PointerClick("Return From Saved Ladder");
                Require(Button("Continue Player Career").GetComponentInChildren<Text>().text == "继续 · 天梯待结算",
                    "Returning before confirmation must identify the pending ladder receipt.");
                PlayerPrefs.SetInt(language, 1);
                Click("Continue Player Career");
                career = ReadRegionalCup(view, "career");
                Require(host.GetComponentsInChildren<Text>().Any(label => label.text.StartsWith("Ladder · ")),
                    "A restored ladder receipt must refresh its title.");
                var ladderBack = Button("Confirm Player Career Ladder Result");
                Require(ladderBack.IsInteractable() && ladderBack.GetComponentInChildren<Text>().text == "Back",
                    "The restored ladder receipt must localize its active footer action.");
                Require(Visible("Original Player Career Ladder Result") && ladderReceipt == File.ReadAllText(path),
                    "The result checkpoint must resume the receipt with no replay or second charge.");
                yield return null;
                PointerClick("Confirm Player Career Ladder Result");
                Require((int)ReadRegionalCup(career, "LadderScore") == 2000 + points &&
                    (int)InvokeRegionalCup(career, "HeroUnderstanding", 28) == ladderUnderstanding + (points > 0 ? 1 : 0),
                    "Confirming the receipt must apply exactly the actual point change and hero understanding.");
                string confirmedLadder = File.ReadAllText(path);
                const string advanceCost = "Advance Player Career Ladder Intro";
                foreach (string text in new[] { "Stamina decreased by 10.", "Stress increased by 10.", "Play another ladder match?" })
                {
                    yield return null;
                    var subtitles = Button(advanceCost).transform.parent.Find("SubtitlesGroup");
                    if (!subtitles.Find("WaitInput").gameObject.activeInHierarchy)
                    {
                        PointerClick(advanceCost);
                        yield return null;
                    }
                    Require(subtitles.Find("Speech").GetComponent<Text>().text == text && !Visible("Finish Player Career Ladder Training"),
                        "Display each English ladder cost and wait before opening the rematch options.");
                    PointerClick(advanceCost);
                }
                yield return null;
                Require(Button("Continue Player Career Ladder Training").GetComponentInChildren<Text>(true).text == "Play again" &&
                    Button("Finish Player Career Ladder Training").GetComponentInChildren<Text>(true).text == "End the day" &&
                    File.ReadAllText(path) == confirmedLadder, "Ask whether to continue before advancing the date.");
                PointerClick("Continue Player Career Ladder Training");
                Require(Visible("Start Player Career Ladder") && File.ReadAllText(path) == confirmedLadder,
                    "Another match must first return to the original ladder goals without a charge.");
                // This checkpoint was settled but the player never chose to end the day.
                PlayerPrefs.SetInt(language, 0);
                Reopen();
                yield return null;
                Click("Open Player Career Evening Coach");
                yield return null;
                ChooseCoachActivity(3, 3);
                Click("Confirm Player Career Evening Opponent");
                Reopen();
                Require(Visible("Confirm Player Career Practice Lineup") && (int)ReadRegionalCup(career, "LadderScore") == 2000 + points &&
                    Mathf.Approximately((float)ReadRegionalCup(career, "Stress"), 25f),
                    "A friendly lineup must resume after completed ladder training with the recorded score and pressure.");
                Click("Return from Player Career Practice Overview");
                Debug.Log($"Original career ladder via evening menu settled {points:+0;-0} and then restored a friendly lineup.");

                void ChooseCoachActivity(int choice, int lines)
                {
                    PointerClick($"Player Career Coach Choice {choice}");
                    for (int i = 0; i < lines; i++)
                        Click("Advance Player Career Coach Dialogue");
                }

                void PointerClick(string name, string part = null)
                {
                    var control = Button(name);
                    var rect = (RectTransform)(part == null ? control.transform : control.transform.Find(part));
                    Canvas.ForceUpdateCanvases();
                    var canvas = control.GetComponentInParent<Canvas>();
                    var pointer = new PointerEventData(EventSystem.current)
                    {
                        button = PointerEventData.InputButton.Left,
                        position = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, rect.TransformPoint(rect.rect.center))
                    };
                    var hits = new List<RaycastResult>();
                    EventSystem.current.RaycastAll(pointer, hits);
                    string hit = hits.Count > 0 ? hits[0].gameObject.name : "none";
                    Require(control.IsInteractable() && hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Button>() == control,
                        $"The original {name} must be reachable by the actual pointer at {pointer.position}, " +
                        $"hit {hit}, size {rect.rect.size}, active {control.IsInteractable()}, screen {Screen.width}x{Screen.height}.");
                    ExecuteEvents.Execute(control.gameObject, pointer, ExecuteEvents.pointerClickHandler);
                }

                void Click(string name)
                {
                    var target = Button(name);
                    if (name == "Advance Player Career Story" && host.GetComponentInChildren<LegacyPlayerCareerDialogueReveal>()?.Printing == true)
                        target.onClick.Invoke();
                    target.onClick.Invoke();
                }
                void Reopen()
                {
                    InvokeRegionalCup(view, "Show");
                    Require(Button("Continue Player Career").IsInteractable(), "The practice slot must be valid before resuming.");
                    Click("Continue Player Career");
                    career = ReadRegionalCup(view, "career");
                }

                Debug.Log($"Original career receipt, April 10 training, room rest and evening unlocks passed. Winner {finish.WinnerSide}, {finish.Reason}, {events.Count} encounters, money {expectedMoney}, XP {exp}.");
            }
            finally
            {
                if (hadLanguage) PlayerPrefs.SetInt(language, originalLanguage);
                else PlayerPrefs.DeleteKey(language);
                Object.DestroyImmediate(host.gameObject);
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}
