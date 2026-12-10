using System;
using System.Collections;
using System.IO;
using System.Linq;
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
                Require(date == new DateTime(2017, 4, 10) && morning.Contains("morning3:base") &&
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
                Debug.Log($"Original career receipt passed. Winner {finish.WinnerSide}, {finish.Reason}, {events.Count} encounters, money {expectedMoney}, XP {exp}.");
            }
            finally
            {
                Object.DestroyImmediate(host.gameObject);
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}
