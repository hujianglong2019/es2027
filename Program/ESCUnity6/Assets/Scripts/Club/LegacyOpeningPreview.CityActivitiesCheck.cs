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
        private IEnumerable InspectCityActivity(LegacyPlayerCareer career, string phase, string save, string original,
            Action<string> press, Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            LegacyPlayerCareer Reload()
            {
                var entry = LegacyPlayerCareerStore.Discover(Application.persistentDataPath)
                    .Single(item => item.Store.FileName == Path.GetFileName(save));
                return new LegacyPlayerCareer(entry.Store, entry.Store.Load());
            }

            bool bar = phase is "BarVisit" or "BarBroke" or "BarExact";
            bool results = phase is "BallotEligible" or "BallotLoss" or "AprilWin" or "AprilLoss";
            int cash = career.Money, day = career.CareerDayOffset;
            float stress = career.Stress;
            int[] traits = Enumerable.Range(0, 5).Select(career.OutingTrait).ToArray();
            var artwork = GetComponentsInChildren<RawImage>().Single(item => item.name == "Scene Artwork");
            string interact = bar ? "Career Bar Special" : "Career City Ballot";
            const string next = "Advance Free Time Dialogue", choose = "Career Outing Choice ";
            string Speech() => GetComponentsInChildren<Text>().Single(t => t.name == "Free Time Dialogue").text;
            Transform Effect() => GetComponentsInChildren<Transform>().SingleOrDefault(t => t.name == "Career City Reward");
            void CheckValue(string title, string amount)
            {
                var panel = Effect()?.Find("Value");
                require(panel != null && panel.gameObject.activeInHierarchy && panel.GetComponent<CanvasGroup>().alpha > 0 &&
                    panel.Find("Title").GetComponent<Text>().text == title && panel.Find("Value").GetComponent<Text>().text == amount &&
                    !panel.parent.Find("Ability").gameObject.activeSelf, "Incorrect city feedback for " + title);
            }
            IEnumerable Step(string label)
            {
                require(button(next) != null, "Cannot advance to " + label + " from " + Speech());
                press(next);
                if (label == "Relief" && stress <= 0f)
                {
                    CheckValue(LegacyTitleGameSettings.Localize("当前压力", "Current stress"), "0");
                    require(Speech() == LegacyTitleGameSettings.Localize("目前没有压力。", "You're already stress-free."),
                        "A drink at zero stress should not claim stress relief.");
                }
                else if (label == "Relief")
                    CheckValue(LegacyTitleGameSettings.Localize("压力减少", "Stress relief"),
                        (-Mathf.Min(stress, LegacyPlayerCareer.BarStressRelief)).ToString("0.#;-0.#;0",
                            System.Globalization.CultureInfo.InvariantCulture));
                if (label == null)
                    yield return null;
                else
                    foreach (var step in capture(label)) yield return step;
            }

            IEnumerable CheckSlips(bool registered, string label)
            {
                string before = File.ReadAllText(save);
                var months = Reload().BallotSlipMonths;
                require(months.Contains(career.Date.Month) == registered && career.BallotSlipMonths.SequenceEqual(months),
                    "The saved and active bag must agree on which registrations are still held.");
                press("Open Career Menu");
                yield return new WaitForSecondsRealtime(.6f);
                press("Open Career Food Bag");
                yield return null;
                press("Career Bag Tools Tab");
                yield return null;
                var panel = button("Career Bag Food Tab").transform.parent.parent;
                var title = panel.Find("Career Food Name").GetComponent<Text>();
                var detail = title.transform.Find("Career Food Details").GetComponent<Text>();
                var empty = panel.Find("Text_NoGood").GetComponent<Text>();
                var rows = panel.Find("Items/Viewport/Content").GetComponentsInChildren<Button>();
                require(rows.Length == months.Length && button("Use Career Food") == null &&
                    empty.gameObject.activeInHierarchy == (months.Length == 0), "Only unredeemed slips belong in Tools.");
                if (months.Length == 0)
                    require(empty.text == LegacyTitleGameSettings.Localize("没有道具。", "No tools.") &&
                        title.text.Length == 0 && detail.text.Length == 0, "An empty bag must clear the previous slip.");
                else
                    require(rows[0].transform.Find("Selected").gameObject.activeInHierarchy,
                        "Opening Tools must select the first available registration.");
                foreach (int month in months)
                {
                    string id = "Career Ballot Slip " + month;
                    press(id);
                    yield return null;
                    var row = button(id).transform;
                    string name = System.Globalization.CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(month);
                    require(row.Find("Selected").gameObject.activeInHierarchy &&
                        rows.Count(item => item.transform.Find("Selected").gameObject.activeInHierarchy) == 1 &&
                        row.Find("Image").GetComponent<Image>().sprite.name == "icon_The props" &&
                        row.Find("Text_Count").GetComponent<Text>().text == "×1" &&
                        title.text == LegacyTitleGameSettings.Localize($"{month}月参加登记", name + " registration") &&
                        row.Find("Text").GetComponent<Text>().text == title.text &&
                        detail.text.Contains(LegacyTitleGameSettings.Localize($"{month}月最受欢迎电竞选手票选", "vote in " + name)) &&
                        detail.text.Contains("28") && detail.cachedTextGenerator.characterCountVisible >= detail.text.Length,
                        "The selected slip must show its month, original icon and complete draw instructions.");
                }
                foreach (var step in capture(label)) yield return step;
                press("Close Career Goods");
                yield return null;
                require(File.ReadAllText(save) == before, "Inspecting registration slips must not change the save.");
            }

            if (!bar)
                foreach (var step in CheckSlips(results || phase == "BallotRegistered", "Tools")) yield return step;
            press("Back to Free Time Map");
            yield return null;
            press("Back to Free Time Map");
            yield return null;
            press(bar ? "Career Map Site 1" : "Career Map Site 4");
            foreach (var step in capture("Location")) yield return step;
            press(interact);
            foreach (var step in capture("Greeting")) yield return step;
            foreach (var step in Step(null)) yield return step;
            foreach (var step in Step("Info")) yield return step;
            if (phase is "BallotClosed" or "BallotRegistered")
            {
                if (phase == "BallotRegistered")
                    foreach (var step in Step("Already")) yield return step;
                require(button(choose + "0") == null && career.RegisteredForVote == (phase == "BallotRegistered"),
                    "Registration or claim offered when unavailable.");
                foreach (var step in Step("Back")) yield return step;
                require(button(interact) != null && File.ReadAllText(save) == original, "Viewing the notice spent time or money.");
                yield break;
            }

            if (results)
            {
                foreach (var step in Step("Draw")) yield return step;
                require(File.ReadAllText(save) == original, "Roll before the announcement.");
                // Exercise both branches of the normal draw with fixed inputs only in this QA player.
                var randomState = Random.state;
                if (phase == "AprilWin" || phase == "BallotEligible")
                {
                    bool win = phase == "AprilWin";
                    for (int seed = 1; seed <= 1024; seed++)
                    {
                        Random.InitState(seed);
                        if ((Random.Range(1, 101) <= 35) != win)
                            continue;
                        Random.InitState(seed);
                        break;
                    }
                }
                try { press(next); }
                finally { Random.state = randomState; }
                foreach (var step in capture("Winner")) yield return step;
                string winner = Speech();
                var saved = Reload();
                var outcome = saved.CurrentBallot;
                int after = cash + (outcome.Won ? LegacyPlayerCareer.VotePrize : 0);
                int month = phase.StartsWith("April", StringComparison.Ordinal) ? 4 : 5;
                require(outcome.month == month && outcome.resolved == day && saved.Money == after &&
                    (phase == "AprilWin" ? outcome.Won : phase == "BallotEligible" ? outcome.roll > 35 :
                        outcome.roll == 0 && !outcome.Won), "Incorrect fan threshold, month, draw or prize.");
                foreach (var step in Step("Result")) yield return step;
                require(Speech().Contains(LegacyPlayerCareer.VotePrize + "G") == outcome.Won && saved.IsNoonFreeTime,
                    "Only the winner should see the prize. Checking results must not spend lunch.");
                foreach (var step in Step("Redeem")) yield return step;
                foreach (var step in Step("Return")) yield return step;
                string committed = File.ReadAllText(save);
                press(interact);
                yield return null;
                for (int i = 0; i < 4; i++)
                    foreach (var step in Step(i == 3 ? "Repeat" : null)) yield return step;
                require(Speech() == winner, "Replaying the result changed the winner.");
                foreach (var step in Step(null)) yield return step;
                foreach (var step in Step(null)) yield return step;
                require(button(interact) != null && Reload().Money == after && Reload().CurrentBallot.roll == outcome.roll &&
                    !saved.TryCheckVoteResult() && !career.TryCheckVoteResult() && File.ReadAllText(save) == committed,
                    "Reopening a ballot may not roll or pay again.");
                foreach (var step in CheckSlips(false, "RedeemedTools")) yield return step;
                yield break;
            }

            foreach (var step in Step("Offer")) yield return step;
            press(choose + "1");
            yield return null;
            while (playerCareer.EnteringScene) yield return null;
            require(File.ReadAllText(save) == original && career.CareerDayOffset == day && career.Money == cash &&
                button(interact) != null && Effect() == null, "Declining an activity must not spend money or time.");
            press(interact);
            yield return null;
            for (int i = 0; i < 3; i++)
                foreach (var step in Step(null)) yield return step;
            press(choose + "0");
            if (bar && phase != "BarBroke")
                CheckValue(LegacyTitleGameSettings.Localize("现金", "Cash"), "-250G");
            foreach (var step in capture("Confirm")) yield return step;
            if (phase == "BarBroke")
            {
                require(cash == 249 && Reload().Money == cash && !career.TryOrderBarSpecial() && Effect() == null &&
                    Speech().Contains(LegacyTitleGameSettings.Localize("现金不足", "Not enough money")), "Insufficient funds.");
                foreach (var step in Step("Return")) yield return step;
                require(File.ReadAllText(save) == original && button(interact) != null, "Unaffordable drink consumed time.");
                yield break;
            }
            var receipt = Reload();
            if (!bar)
            {
                if (phase == "BallotNoon")
                {
                    var imported = JsonUtility.FromJson<LegacyPlayerCareer.Checkpoint>(original).imported;
                    require(imported.startAtNoon && imported.day == day, "Expected an imported lunch today.");
                }
                require(receipt.RegisteredForVote && receipt.CurrentBallot.registered == day &&
                    receipt.BallotSlipMonths.Contains(career.Date.Month) && career.BallotSlipMonths.SequenceEqual(receipt.BallotSlipMonths) &&
                    artwork.color == Color.black && receipt.CareerDayOffset == day && receipt.Money == cash &&
                    !receipt.IsNoonFreeTime && !receipt.TryRegisterForVote() &&
                    !receipt.TryCheckVoteResult(), "Registration must spend just this lunch.");
                foreach (var step in Step("Slip")) yield return step;
                foreach (var step in Step("Reminder")) yield return step;
            }
            else
            {
                var drink = receipt.LastBarVisit;
                require(receipt.CareerDayOffset == day + 1 && receipt.Money == cash - 250 &&
                    drink.day == day && receipt.OutingTrait(drink.attribute) == traits[drink.attribute] + drink.gain &&
                    drink.gain == 3 && Mathf.Approximately(receipt.Stress, Mathf.Max(0, stress - LegacyPlayerCareer.BarStressRelief)) &&
                    !receipt.TryOrderBarSpecial() &&
                    (phase != "BarExact" || receipt.Money == 0), "Incorrect bar purchase or relief.");
                foreach (var label in new[] { "Mix", null, null, "Serve", "Taste", null, "Change", "Trait", "Relief", "Late", "Home" })
                {
                    foreach (var step in Step(label)) yield return step;
                    if (label is "Taste" or "Change")
                        require(artwork.color == Color.black, "The screen must darken while tasting the drink.");
                    if (label == "Trait")
                        require(artwork.color == Color.white && Effect()?.Find("Ability").gameObject.activeInHierarchy == true &&
                            Speech().Contains(receipt.StatusTrait(drink.attribute).Name), "Missing trait reward.");
                    if (label is "Mix" or "Late")
                        require(Effect() == null, "The previous receipt obscures the next line.");
                }
            }
            foreach (var step in Step("Return")) yield return step;
            require(button(interact) == null && Reload().Money == receipt.Money, "Activity reopened or charged twice.");
        }
    }
}
#endif
