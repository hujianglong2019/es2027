#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private static IEnumerable InspectPlanStore(LegacyPlayerCareer career, string path, Action<string> press,
            Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            bool fans = !career.IsNoonFreeTime;
            int scene = fans ? 1 : 6;
            bool april = career.Date.Month == 4, june = career.Date.Month == 6;
            int good = april ? 12101 : june ? 12003 : fans ? 12107 : 12002;
            int plan = april ? 30001 : june ? 20109 : fans ? 30101 : 20106;
            const string buy = "Buy Career Training Plan";
            const string next = "Advance Career Training Merchant";
            string unchanged = File.ReadAllText(path);
            int cash = career.Money;
            int followers = career.CareerFans;
            var shop = career.TrainingShopAt(scene);
            var item = shop.goods.Single(entry => entry.id == good);
            require(item.plan.id == plan && career.CanBuyTraining(shop, item) && cash == (june ? 6001 : 12000) &&
                !career.AvailableCareerTrainingPlans.Any(entry => entry.id == plan), "Unexpected merchant fixture.");
            void CheckQuote(Button action)
            {
                var label = action.transform.root.GetComponentsInChildren<Text>().Single(t => t.name == "Career Store Question");
                string amount = april ? LegacyTitleGameSettings.Localize("1 粉丝", "1 fan") :
                    june ? "1G" : fans ? "2500" : "6000G";
                string use = april ? LegacyTitleGameSettings.Localize("还差 49 名粉丝", "49 more fans") :
                    june ? LegacyTitleGameSettings.Localize("还差 12 点德行", "12 more Integrity") :
                    fans ? LegacyTitleGameSettings.Localize("消耗 50 名粉丝", "50 fans per session") :
                        LegacyTitleGameSettings.Localize("消耗 12 点德行", "12 Integrity per session");
                require(label.text.Contains(amount) && label.text.Contains(use) &&
                    label.cachedTextGenerator.lineCount >= 2 && label.cachedTextGenerator.characterCountVisible >=
                        System.Text.RegularExpressions.Regex.Replace(label.text, "<[^>]+>", "").Replace("\n", "").Length,
                    "Show the balance and any remaining training requirement on confirmation and receipt.");
            }
            require(button("Finish Career Free Time") != null, "Open the original scene directly from the schedule.");
            yield return null;
            press("Back to Free Time Map");
            yield return null;
            press("Back to Free Time Map");
            yield return null;
            press("Career Map Site " + scene);
            yield return new WaitForSecondsRealtime(1.05f);
            press("Open Career Training Merchant");
            foreach (var step in capture("Hello")) yield return step;
            foreach (string line in shop.greeting) { press(next); yield return null; }
            foreach (var step in capture("Choices")) yield return step;
            require(button("Back to Free Time Map") == null && button("Open Career Training Merchant") == null,
                "Scene controls must be hidden during merchant dialogue.");
            press("Decline Career Training Merchant");
            yield return null;
            press(next);
            yield return null;
            require(button("Back to Free Time Map") != null && File.ReadAllText(path) == unchanged,
                "Declining must restore the scene and preserve the original save.");
            press("Open Career Training Merchant");
            yield return null;
            foreach (string line in shop.greeting) { press(next); yield return null; }
            press("Accept Career Training Merchant");
            yield return null;
            foreach (string line in shop.approved) { press(next); yield return null; }
            var stock = button(buy).GetComponentsInParent<CanvasGroup>()
                .Single(group => group.name == "Career Restaurant Shop and Bag");
            var panel = stock.GetComponentsInChildren<RectTransform>().Single(rect => rect.name == "Career Training Plan Stock");
            var detail = panel.Find("detail").gameObject;
            var title = panel.Find("Title/Text").GetComponent<Text>();
            void CheckEmpty(string expected, string switchTab)
            {
                require(!detail.activeInHierarchy && title.isActiveAndEnabled && title.text == expected &&
                    title.cachedTextGenerator.characterCountVisible >= expected.Length &&
                    button("Increase Career Goods Quantity") == null && button("Decrease Career Goods Quantity") == null &&
                    button("Confirm Career Goods") == null && button(buy) == null &&
                    button(switchTab)?.IsInteractable() == true && button("Career Goods Bag Tab")?.IsInteractable() == true,
                    "Empty stock must replace the offer with a readable title and keep trading tabs and the bag accessible.");
            }
            float until = Time.realtimeSinceStartup + 3;
            while (stock.alpha < .999f && Time.realtimeSinceStartup < until)
                yield return null;
            require(stock.alpha >= .999f, "The store must finish fading in before reviewing or using the stock.");
            foreach (var step in capture("Stock")) yield return step;
            press("Career Goods Sell Tab");
            foreach (var step in capture("Sell")) yield return step;
            if (!career.Foods.Any(food => career.FoodCount(food.id) > 0))
                CheckEmpty(LegacyTitleGameSettings.Localize("没有可出售的食品。", "No food to sell."), "Career Goods Buy Tab");
            press("Career Goods Buy Tab");
            yield return null;
            require(detail.activeInHierarchy && button(buy)?.IsInteractable() == true &&
                button("Select Career Training Offer 0")?.IsInteractable() == true,
                "Switching back from selling must restore the plan and its purchase controls.");
            press("Career Goods Bag Tab");
            foreach (var step in capture("Bag")) yield return step;
            press("Close Career Goods");
            yield return null;
            IEnumerable ConfirmFromKeyboard(string action)
            {
                var events = EventSystem.current;
                events.SetSelectedGameObject(null);
                yield return null;
                yield return null;
                var chosen = events.currentSelectedGameObject;
                require(chosen != null && chosen == button(action).gameObject &&
                    chosen.GetComponent<Button>().IsInteractable(), $"Restore Return on {action} after a blank click.");
                require(ExecuteEvents.Execute(chosen, new BaseEventData(events), ExecuteEvents.submitHandler),
                    "The selected control must accept a single Submit.");
            }
            press("Select Career Training Offer 0");
            yield return null;
            if (april || june)
                foreach (var step in ConfirmFromKeyboard(buy)) yield return step;
            else
                press(buy);
            foreach (var step in capture("Confirm")) yield return step;
            CheckQuote(button(buy));
            const string cancel = "Cancel Career Goods Confirmation";
            if (april || june)
            {
                EventSystem.current.SetSelectedGameObject(button(cancel).gameObject);
                yield return null;
                require(EventSystem.current.currentSelectedGameObject == button(cancel).gameObject,
                    "Do not take Return away from Cancel.");
            }
            press(cancel);
            yield return null;
            require(File.ReadAllText(path) == unchanged, "Canceling must preserve the original save.");
            press(buy);
            yield return null;
            if (april || june)
                foreach (var step in ConfirmFromKeyboard(buy)) yield return step;
            else
                press(buy);
            foreach (var step in capture("Unlocked")) yield return step;
            var receipt = button("Continue Career Plan Result");
            CheckQuote(receipt);
            require(receipt != null && receipt.gameObject == UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject &&
                button(buy) == null, "The unlock receipt must take focus before another purchase.");
            var file = LegacyPlayerCareerStore.Discover(Application.persistentDataPath)
                .Single(entry => entry.Store.FileName == Path.GetFileName(path));
            var loaded = new LegacyPlayerCareer(file.Store, file.Store.Load());
            int balance = fans ? cash : cash - item.price;
            int supporters = fans ? followers - item.price : followers;
            require(loaded.Money == balance && loaded.CareerFans == supporters && loaded.IsTrainingOfferSold(good) &&
                !loaded.TryBuyTraining(scene, good) && loaded.Money == balance && loaded.CareerFans == supporters &&
                loaded.IsNoonFreeTime == !fans &&
                !loaded.AvailableCareerTrainingPlans.Any(entry => entry.id == plan),
                "One purchase must persist, without enabling the plan on the same day.");
            require((!april || supporters == 1 && !loaded.CanPayTrainingFans(item.plan)) &&
                (!june || balance == 1 && !loaded.CanPayTrainingTrait(item.plan)),
                "Unlocking must not waive or prematurely charge the cost of the first session.");
            if (april || june)
                foreach (var step in ConfirmFromKeyboard("Continue Career Plan Result")) yield return step;
            else
                press("Continue Career Plan Result");
            foreach (var step in capture(fans ? "Remaining" : "SoldOut")) yield return step;
            if (fans)
            {
                require(followers == (april ? 4001 : 6500) && supporters == (april ? 1 : 2500) && button("Select Career Training Offer 0") == null &&
                    button("Select Career Training Offer 5") != null && !button(buy).interactable,
                    "Keep five plans visible and prevent a second exchange without enough fans.");
                press("Select Career Training Offer 5");
                foreach (var step in capture("Support")) yield return step;
                press("Close Career Training Shop");
                yield return null;
                Debug.Log("Standalone evening training shop passed: six offers, paid 4000 fans once, gold unchanged.");
                yield break;
            }
            require(button("Select Career Training Offer 0") == null && button(buy) == null,
                "The sold plan must disappear.");
            string soldOut = LegacyTitleGameSettings.Localize("本月计划已全部解锁。", "All plans unlocked this month.");
            CheckEmpty(soldOut, "Career Goods Sell Tab");
            press("Career Goods Bag Tab");
            yield return null;
            press("Close Career Goods");
            yield return null;
            CheckEmpty(soldOut, "Career Goods Sell Tab");
            press("Close Career Training Shop");
            yield return null;
            press("Open Career Training Merchant");
            yield return null;
            foreach (string line in shop.greeting) { press(next); yield return null; }
            press("Accept Career Training Merchant");
            yield return null;
            foreach (string line in shop.approved) { press(next); yield return null; }
            foreach (var step in capture("Return")) yield return step;
            press(next);
            yield return null;
            require(button("Open Career Training Merchant") != null, "Finish the sold-out line and return to the scene.");
            Debug.Log("Standalone training shop passed: paid once, stock persisted, plan gated until next morning.");
        }
    }
}
#endif
