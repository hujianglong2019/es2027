#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private static IEnumerable InspectTeamMeal(LegacyPlayerCareer career, string path, Action<string> press,
            Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            // Imported lunchtime sample. Only member 20 starts with 75 stress and 50 spirit.
            const int target = 20, meal = 1;
            int money = career.Money;
            var mine = career.FoodRecipientStats(0);
            var others = career.TeamMembers().Where(member => member != target)
                .ToDictionary(member => member, career.FoodRecipientStats);
            var before = career.FoodRecipientStats(target);
            require(before == (75f, 50f) && career.FoodCount(meal) == 2, "Expected the pressured teammate and two packed noodles.");
            string unchanged = File.ReadAllText(path);
            require(button("Finish Career Free Time") != null, "Open the original scene directly from the schedule.");
            yield return null;
            press("Open Career Menu");
            yield return null;
            press("Open Career Food Bag");
            foreach (var step in capture("Bag")) yield return step;
            press("Career Bag Tools Tab");
            foreach (var step in capture("Tools")) yield return step;
            require(button("Use Career Food") == null || !button("Use Career Food").IsInteractable(),
                "The tools tab cannot consume a serving.");
            press("Career Bag Food Tab");
            yield return null;
            press("Use Career Food");
            foreach (var step in capture("Pick")) yield return step;
            var self = button("Career Food Recipient " + career.TeamMembers().ToList().IndexOf(0));
            var name = self.transform.Find("Name").GetComponent<Text>();
            require(name.text.StartsWith(career.PlayerNickname, StringComparison.Ordinal) &&
                name.cachedTextGenerator.characterCountVisible >= name.text.Length &&
                name.cachedTextGenerator.lineCount <= 2, "Fit the full long name and self marker above the role.");
            int index = career.TeamMembers().ToList().IndexOf(target);
            press("Career Food Recipient " + index);
            foreach (var step in capture("Preview")) yield return step;
            require(career.PreviewFoodUse(meal, target) == (15f, 30f) &&
                File.ReadAllText(path) == unchanged, "Opening the preview must not consume a serving.");
            press("Confirm Career Goods");
            foreach (var step in capture("Applied")) yield return step;
            var file = LegacyPlayerCareerStore.Discover(Application.persistentDataPath)
                .Single(item => item.Store.FileName == Path.GetFileName(path));
            var loaded = new LegacyPlayerCareer(file.Store, file.Store.Load());
            require(loaded.FoodCount(meal) == 1 && loaded.Money == money && loaded.FoodRecipientStats(target) == (15f, 30f) &&
                loaded.FoodRecipientStats(0) == mine && others.Count > 0 &&
                others.All(pair => loaded.FoodRecipientStats(pair.Key) == pair.Value) && loaded.IsNoonFreeTime && loaded.Date == career.Date,
                "Apply both effects once to the selected teammate only.");
            press("Continue Career Food Result");
            yield return null;
            press("Close Career Goods");
            yield return null;
            Debug.Log("Standalone teammate meal passed: stress 75 to 15, spirit 50 to 30, one serving left.");
        }

        private static IEnumerable InspectFood(LegacyPlayerCareer career, string path,
            Func<LegacyPlayerCareer> reopen, Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            const string pay = "Confirm Career Goods", cancel = "Cancel Career Goods Confirmation";
            const string use = "Use Career Food", close = "Close Career Goods";
            const int food = 2;
            int start = career.Money;
            var root = button(close).transform.parent;
            Text Copy(string name) => root.GetComponentsInChildren<Text>().Single(t => t.name == name);
            void Wallet()
            {
                var cash = Copy("Career Goods Funds");
                var date = Copy("Career Goods Date");
                require(cash.text == career.Money.ToString("N0", CultureInfo.InvariantCulture) &&
                    date.text.Contains(LegacyTitleGameSettings.FormatDate(career.Date)) &&
                    date.cachedTextGenerator.lineCount == 1 && cash.cachedTextGenerator.lineCount == 1,
                    "The shop and bag must show current funds and the calendar on the native footer.");
            }
            void Receipt(int money, int count, int stock)
            {
                var loaded = reopen();
                require(loaded.Money == money && loaded.FoodStock(food) == stock && loaded.FoodCount(food) == count &&
                    career.Money == money && career.FoodStock(food) == stock && career.FoodCount(food) == count &&
                    loaded.IsNoonFreeTime && loaded.Date == career.Date,
                    $"Unexpected shop receipt: {loaded.Money}, {loaded.FoodCount(food)}, {loaded.FoodStock(food)}.");
            }
            // Reproduce a second writer on this standalone sample only, then retry the same order.
            IEnumerable RejectWrite(string stage)
            {
                string data = File.ReadAllText(path);
                int money = career.Money, stock = career.FoodStock(food), count = career.FoodCount(food);
                using (File.Open(path + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None))
                    press(pay);
                foreach (var step in capture(stage + "Retry")) yield return step;
                var error = Copy("Career Store Question");
                require(error.text.Contains(LegacyTitleGameSettings.Localize("保存失败", "Save failed")) &&
                    error.cachedTextGenerator.characterCountVisible >= error.text.Replace("\n", "").Length &&
                    button(pay).GetComponentInChildren<Text>().text == LegacyTitleGameSettings.Localize("重试", "Retry") &&
                    File.ReadAllText(path) == data && career.Money == money &&
                    career.FoodCount(food) == count && career.FoodStock(food) == stock,
                    "A rejected " + stage + " must preserve the order, wallet, stock and saved inventory.");
            }
            string before = File.ReadAllText(path);
            Wallet();
            require(Copy("Career Goods Title").text == LegacyTitleGameSettings.Localize("菜多多快餐店", "Plenty Diner"),
                "Use the restaurant's own name.");
            press("Increase Career Goods Quantity");
            press("Increase Career Goods Quantity");
            yield return null;
            const string firstFood = "Career Food Row 0";
            press(firstFood);
            yield return null;
            require(Copy("Career Goods Quantity").text == "3/3", "Reselecting a row must keep the purchase count.");
            press("Career Goods Bag Tab");
            yield return null;
            press(close);
            foreach (var step in capture("ReturnToOrder")) yield return step;
            require(Copy("Career Goods Quantity").text == "3/3" && File.ReadAllText(path) == before,
                "Visiting the bag must not reset or apply the purchase.");
            press(pay);
            foreach (var step in capture("Buy")) yield return step;
            require(Copy("Career Store Question").text.Contains("300G"), "Show the full price.");
            press(cancel);
            yield return null;
            require(File.ReadAllText(path) == before && Copy("Career Goods Quantity").text == "3/3",
                "Cancelling must preserve the order and save.");
            press(pay);
            yield return null;
            foreach (var step in RejectWrite("Buy")) yield return step;
            press(pay);
            foreach (var step in capture("SoldOut")) yield return step;
            Wallet();
            Receipt(start - 300, 3, 0);
            press("Career Goods Sell Tab");
            yield return null;
            require(Copy("Career Goods Quantity").text == "1/3", "Start a new sale, not the previous purchase.");
            press(pay);
            foreach (var step in capture("Sell")) yield return step;
            foreach (var step in RejectWrite("Sell")) yield return step;
            press(pay);
            yield return null;
            Receipt(start - 250, 2, 0);
            press("Increase Career Goods Quantity");
            yield return null;
            press(firstFood);
            yield return null;
            require(Copy("Career Goods Quantity").text == "2/2", "Reselecting the sale must keep its own count.");
            press("Career Goods Bag Tab");
            foreach (var step in capture("Bag")) yield return step;
            Wallet();
            before = File.ReadAllText(path);
            press(use);
            foreach (var step in capture("Choose")) yield return step;
            var team = career.TeamMembers();
            int target = Enumerable.Range(0, team.Count).Where(i => team[i] != 0)
                .OrderByDescending(i => career.FoodRecipientStats(team[i]).Stress).First();
            int member = team[target];
            var expected = career.PreviewFoodUse(food, member).Value;
            string row = "Career Food Recipient " + target;
            press(row);
            foreach (var step in capture("Offer")) yield return step;
            require(Copy("Career Store Question").text.Contains(career.PracticeMember(member).nickname),
                "Name the selected teammate before consuming the food.");
            press(cancel);
            yield return null;
            require(File.ReadAllText(path) == before, "Cancelling a gift must not consume a serving.");
            press(use);
            yield return null;
            press(row);
            yield return null;
            var previousStats = career.FoodRecipientStats(member);
            foreach (var step in RejectWrite("Gift")) yield return step;
            require(career.FoodRecipientStats(member) == previousStats, "A failed gift cannot change the recipient.");
            press(pay);
            foreach (var step in capture("Receipt")) yield return step;
            Receipt(start - 250, 1, 0);
            require(career.FoodRecipientStats(member) == expected && reopen().FoodRecipientStats(member) == expected,
                "The teammate's saved stress and spirit must match the preview.");
            press("Continue Career Food Result");
            yield return null;
            press(close);
            foreach (var step in capture("Restore")) yield return step;
            require(button("Career Goods Buy Tab") != null && Copy("Career Goods Quantity").text == "1/1",
                "After gifting, reset the sale to the remaining stock.");
            press(close);
            yield return null;
            press("Cancel Career Lunch");
            yield return null;
            Receipt(start - 250, 1, 0);
            Debug.Log($"Standalone restaurant receipt verified: {start} to {career.Money}, one lunch remains.");
        }
    }
}
#endif
