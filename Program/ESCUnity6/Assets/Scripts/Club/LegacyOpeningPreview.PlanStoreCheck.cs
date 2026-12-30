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
        private static IEnumerable InspectPlanStore(LegacyPlayerCareer career, string path, Action<string> press,
            Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            bool fans = !career.IsNoonFreeTime;
            int scene = fans ? 1 : 6;
            int good = fans ? 12107 : 12002, plan = fans ? 30101 : 20106;
            const string buy = "Buy Career Training Plan";
            const string next = "Advance Career Training Merchant";
            string unchanged = File.ReadAllText(path);
            int cash = career.Money;
            int followers = career.CareerFans;
            var shop = career.TrainingShopAt(scene);
            var item = shop.goods.Single(entry => entry.id == good);
            require(item.plan.id == plan && career.CanBuyTraining(shop, item) && cash == 12000 &&
                !career.AvailableCareerTrainingPlans.Any(entry => entry.id == plan), "Unexpected May merchant fixture.");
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
            foreach (var step in capture("Stock")) yield return step;
            press("Career Goods Sell Tab");
            foreach (var step in capture("Sell")) yield return step;
            press("Career Goods Buy Tab");
            yield return null;
            press("Career Goods Bag Tab");
            foreach (var step in capture("Bag")) yield return step;
            press("Close Career Goods");
            yield return null;
            press("Select Career Training Offer 0");
            yield return null;
            press(buy);
            foreach (var step in capture("Confirm")) yield return step;
            press("Cancel Career Goods Confirmation");
            yield return null;
            require(File.ReadAllText(path) == unchanged, "Canceling must preserve the original save.");
            press(buy);
            yield return null;
            press(buy);
            foreach (var step in capture("Unlocked")) yield return step;
            var receipt = button("Continue Career Plan Result");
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
            press("Continue Career Plan Result");
            foreach (var step in capture(fans ? "Remaining" : "SoldOut")) yield return step;
            if (fans)
            {
                require(followers == 6500 && supporters == 2500 && button("Select Career Training Offer 0") == null &&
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
            Debug.Log("Standalone May training shop passed: paid once, stock persisted, plan gated until next morning.");
        }
    }
}
#endif
