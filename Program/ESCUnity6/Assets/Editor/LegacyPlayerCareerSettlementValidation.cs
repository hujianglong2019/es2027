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
            try
            {
                Button Button(string name) => host.GetComponentsInChildren<Button>().Single(button => button.name == name);
                bool Visible(string name) => host.GetComponentsInChildren<RectTransform>().Any(item => item.name == name);
                string path = Path.Combine(directory, "legacy-player-career." + Guid.NewGuid().ToString("N") + ".json");
                File.WriteAllText(path, LegacyCareerPracticeMatchValidation.PracticeFixture(1, playerBenched: false));
                InvokeRegionalCup(host, "EnableCareerMenu", directory);
                InvokeRegionalCup(host, "OpenPlayerCareer");
                object view = ReadRegionalCup(host, "playerCareer");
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
                string receipt = File.ReadAllText(path);
                Require(receipt.Contains("practice:result") && receipt.Contains("\"blueKills\"") &&
                    host.GetComponentsInChildren<RectTransform>().Count(row =>
                        row.name.StartsWith("Player Career Match Reward ", StringComparison.Ordinal)) == 5,
                    "The recoverable terminal checkpoint must contain the result and show only actual starters.");

                InvokeRegionalCup(view, "Show");
                Button("Continue Player Career").onClick.Invoke();
                string reopened = File.ReadAllText(path);
                Require(Visible("Original Player Career Match Result") && receipt == reopened,
                    "Reopening the receipt must avoid replay and any reward or checkpoint rewrite.");
                Button("Confirm Player Career Match Result").onClick.Invoke();
                Require(Visible("Original Player Career Next Day") && File.ReadAllText(path).Contains("morning3:transition"),
                    "Confirmation must save the following date and play the authored two-part animation.");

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
                Require(host.GetComponentsInChildren<Text>().Any(item => item.text.Contains("卢明想你了")),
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
                string room = Regex.Replace(File.ReadAllText(path), "\"playerStress\":[0-9eE.+-]+", "\"playerStress\":35");
                File.WriteAllText(path, room);
                Reopen();
                yield return null;
                Require(Mathf.Approximately((float)ReadRegionalCup(career, "Stress"), 35f),
                    "The bedroom must carry the match's saved mental state into the same time slot.");

                PointerClick("Use Original Player Career Bed");
                Require(host.GetComponentsInChildren<Text>().Any(label => label.text == "打算休息一段时间吗？"),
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
                Click("Advance Player Career Story");
                string evening = File.ReadAllText(path);
                Reopen();
                Require(evening == File.ReadAllText(path) && evening.Contains("evening3:free") &&
                    (int)ReadRegionalCup(career, "Stamina") == 50 && Mathf.Approximately((float)ReadRegionalCup(career, "Stress"), 15f) &&
                    (int)ReadRegionalCup(career, "Money") == expectedMoney,
                    "Evening reopens with unchanged stamina, the once-applied rest and no unearned cash.");
                OpenCoachActivity(1, 3);
                Require(host.GetComponentsInChildren<Text>().Any(label =>
                    label.name == "Player Career Coach Scout Club" && label.text == "CrazyPink"),
                    "The original early scout must show Team B002 in the roster prefab.");
                InvokeRegionalCup(view, "ExitPracticeMatch");
                Require(host.GetComponentsInChildren<Text>().Any(label => label.name == "Player Career Coach Dialogue Line" &&
                    label.text.StartsWith("了解了吧", StringComparison.Ordinal)),
                    "Closing the roster must return to the remaining authored scout dialogue.");
                Click("Advance Player Career Coach Dialogue");
                OpenCoachActivity(2, 1);
                Require(host.GetComponentsInChildren<Text>().Any(label => label.name == "LadderScore" && label.text == "2000") &&
                    host.GetComponentsInChildren<Text>().Any(label => label.text.Contains("2250")) &&
                    host.GetComponentsInChildren<Text>().Any(label => label.text.Contains("奥术覆体")),
                    "The original ladder page must show its first real target and its authored reward.");
                InvokeRegionalCup(view, "ExitPracticeMatch");
                Require(!Visible("Original Player Career Evening Ladder"), "Escape must return from the ladder goals.");
                OpenCoachActivity(3, 2, alreadyWithCoach: true);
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
                yield return null;
                PointerClick("Select Player Career Evening Opponent 102", "Name");
                PointerClick("Confirm Player Career Evening Opponent", "Image");
                Require(host.GetComponentsInChildren<Text>().Any(item => item.text == "Red Rose") &&
                    File.ReadAllText(path).Contains("evening3:lineup"),
                    "A live confirmation must save R.O.S.E as the opponent and expose its first starter in the original overview.");
                Reopen();
                Click("Confirm Player Career Practice Lineup");
                Click("Proceed to Player Career Draft Tutorial");
                if (!(bool)ReadRegionalCup(career, "PracticeDraftStarted"))
                    Click("Skip Player Career Draft Tutorial");
                deadline = Time.realtimeSinceStartupAsDouble + 12;
                while (!Visible("Original Player Career Match Preparation") && Time.realtimeSinceStartupAsDouble < deadline)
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
                Require((int)ReadRegionalCup(opponent, "TeamId") == 102 &&
                    host.GetComponentsInChildren<Text>().Any(item => item.text == "Red Rose"),
                    "A ready-to-play checkpoint must restore the chosen side and its actual live lineup.");
                var (eveningEvents, _, _) = LegacyCareerPracticeMatchValidation.ResolveMatch(match);
                Require(eveningEvents.Count > 0 && ReadRegionalCup(match, "Result") is LegacyMobaMatchClock.Finish,
                    "The real R.O.S.E match must reach a terminal result through native encounters.");
                bool eveningWon = ((LegacyMobaMatchClock.Finish)ReadRegionalCup(match, "Result")).WinnerSide == 0;
                InvokeRegionalCup(view, "AdvancePracticeMatch", 2f);
                string eveningReceipt = File.ReadAllText(path);
                Require(Visible("Original Player Career Match Result") && eveningReceipt.Contains("evening3:result") &&
                    Visible("Rewards") == eveningWon,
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
                Click("Advance Player Career Story");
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
                OpenCoachActivity(2, 1);
                InvokeRegionalCup(view, "ConfirmPreparationFromKeyboard");
                Click("Select Player Career Ladder Hero 28");
                Click("Confirm Player Career Ladder Hero");
                string offer = File.ReadAllText(path);
                Reopen();
                Require(Visible("Original Player Career Ladder Encounter Offer") && offer == File.ReadAllText(path) &&
                    (int)ReadRegionalCup(career, "Stamina") == 50,
                    "A saved match offer must restore the same control choice without charging early.");
                yield return null;
                PointerClick("Player Career Ladder Control Automatic");
                deadline = Time.realtimeSinceStartupAsDouble + 20;
                while (!Visible("Original Player Career Ladder Result") && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                Require(Visible("Original Player Career Ladder Result") && (int)ReadRegionalCup(career, "Stamina") == 40 &&
                    Mathf.Approximately((float)ReadRegionalCup(career, "Stress"), 25f) &&
                    (int)ReadRegionalCup(career, "Money") == expectedMoney,
                    "The actual automatic board must spend exactly ten stamina and add ten stress, with no cash.");
                var pointsLabel = host.GetComponentsInChildren<Text>().Single(label => label.name == "Player Career Ladder Result Points");
                int points = int.Parse(pointsLabel.text, System.Globalization.CultureInfo.InvariantCulture);
                string ladderReceipt = File.ReadAllText(path);
                Reopen();
                Require(Visible("Original Player Career Ladder Result") && ladderReceipt == File.ReadAllText(path),
                    "The result checkpoint must resume the receipt with no replay or second charge.");
                InvokeRegionalCup(view, "ExitPracticeMatch");
                Require((int)ReadRegionalCup(career, "LadderScore") == 2000 + points &&
                    (int)InvokeRegionalCup(career, "HeroUnderstanding", 28) == ladderUnderstanding + (points > 0 ? 1 : 0),
                    "Confirming the receipt must apply exactly the actual point change and hero understanding.");
                Click("Close Player Career Ladder Goals");
                OpenCoachActivity(3, 2, alreadyWithCoach: true);
                Click("Confirm Player Career Evening Opponent");
                Reopen();
                Require(Visible("Confirm Player Career Practice Lineup") && (int)ReadRegionalCup(career, "LadderScore") == 2000 + points &&
                    Mathf.Approximately((float)ReadRegionalCup(career, "Stress"), 25f),
                    "A friendly lineup must resume after completed ladder training with the recorded score and pressure.");
                Click("Return from Player Career Practice Overview");
                Debug.Log($"Original career ladder via evening menu settled {points:+0;-0} and then restored a friendly lineup.");

                void OpenCoachActivity(int choice, int lines, bool alreadyWithCoach = false)
                {
                    if (!alreadyWithCoach)
                        Click("Open Player Career Evening Coach");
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
                    Require(hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Button>() == control,
                        $"The original {name} must be reachable by the actual pointer.");
                    ExecuteEvents.Execute(control.gameObject, pointer, ExecuteEvents.pointerClickHandler);
                }

                void Click(string name) => Button(name).onClick.Invoke();
                void Reopen()
                {
                    InvokeRegionalCup(view, "Show");
                    Click("Continue Player Career");
                    career = ReadRegionalCup(view, "career");
                }

                Debug.Log($"Original career receipt, April 10 training, room rest and evening unlocks passed. Winner {finish.WinnerSide}, {finish.Reason}, {events.Count} encounters, money {expectedMoney}, XP {exp}.");
            }
            finally
            {
                Object.DestroyImmediate(host.gameObject);
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}
