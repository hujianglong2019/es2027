using System;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Career = ESportsClub.Club.LegacyPlayerCareer;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareerFreeTimeView
    {
        // Only the explicit choice commits. Advancing a receipt, skipping it or reopening a
        // published result must never charge the player or roll a second time.
        private void CityLines(Action next, params string[] messages)
        {
            int index = 0;
            Advance(0);

            void Advance(int _)
            {
                if (index == messages.Length)
                    next();
                else
                    Ask(messages[index++], Advance);
            }
        }

        private void VisitBallot()
        {
            CityLines(VoteDesk,
                Localize("“本市最受欢迎电竞选手票选活动！”", "“Vote for the city's most popular esports player!”"),
                Localize("“每月28日至月底揭晓结果，当选的人可以获得奖金！”",
                    "“Results are posted from the 28th until the end of the month. The winner gets a cash prize!”"));
        }

        private void VoteDesk()
        {
            if (career.Date.Day >= 28)
            {
                if (career.CurrentBallot.resolved != 0 || career.RegisteredForVote)
                    CityLines(AnnounceVote,
                        Localize("本月最受欢迎电竞选手的票选结果已经公布了……", "This month's results are in…"),
                        Localize("这次最受欢迎的选手是……", "And the winner is…"));
                else
                    Ask(Localize("本月已经错过报名时间了，等下个月再来参加吧。",
                        "Registration has closed. Try again next month."), LeaveConversation);
                return;
            }
            Ask(Localize("“对自己的人气有信心的话尽管来参加吧！”",
                "“Think you have enough fans? Sign up!”"), _ => OfferRegistration());
        }

        private void OfferRegistration()
        {
            if (career.RegisteredForVote)
            {
                Ask(Localize("本月已经报名了，等到28日再来查看结果吧。",
                    "You're already registered. Come back on the 28th for the results."), LeaveConversation);
                return;
            }
            int month = career.Date.Month, target = Career.VoteThreshold(month);
            string details = Localize($"要报名参加吗？报名会用掉午间自由时间。\n粉丝 {career.CareerFans}/{target}　奖金 {Career.VotePrize}G",
                $"Register now? This takes your lunch break.\nFans {career.CareerFans}/{target}    Prize {Career.VotePrize}G");
            Ask(details, answer =>
            {
                if (answer != 0)
                {
                    LeaveConversation();
                    return;
                }
                if (!SaveSceneChoice(career.TryRegisterForVote))
                    return;
                background.color = Color.black;
                CityLines(() =>
                {
                    Ask(Localize("“每月28日起揭晓结果，记得来查看啊。”",
                        "“Remember to check the results from the 28th!”"), LeaveConversation);
                }, Localize("去工作人员处登记并报名。", "You sign up at the registration desk."),
                    Localize($"获得{month}月参赛登记凭证。", $"You receive your {BallotMonth(month)} registration slip."));
            }, Localize("报名参加", "Register"), Localize("不参加", "Pass"));
        }

        private static string BallotMonth(int month) =>
            System.Globalization.CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(month);

        private void AnnounceVote()
        {
            bool replay = career.CurrentBallot.resolved != 0;
            if (!replay && !SaveSceneChoice(career.TryCheckVoteResult))
                return;
            var result = career.CurrentBallot;
            string winner;
            if (result.Won)
            {
                string team = Highlight(career.TeamName);
                string player = Highlight(career.PlayerNickname);
                winner = Localize($"{team}战队的{player}选手！", $"{player} of {team}!");
            }
            else if (career.TryNextFreeTimeMatch(out _, out var opponent) && opponent.opponents.Length > 2)
            {
                string team = Highlight(opponent.name);
                string player = Highlight(opponent.opponents[2].nickname);
                winner = Localize($"{team}战队的{player}选手！", $"{player} of {team}!");
            }
            else
                winner = Localize("另一支战队的选手！", "A player from another team!");

            string summary = result.Won
                ? Localize($"成功当选本月最受欢迎选手！奖金 {Career.VotePrize}G 已到账。",
                    $"You're the player of the month! Your {Career.VotePrize}G prize has been paid.")
                : Localize("很遗憾，这次没有当选，期待下次吧。", "You didn't win this time. Better luck next month.");
            CityLines(() =>
            {
                if (replay)
                {
                    LeaveConversation();
                    return;
                }
                Ask(Localize($"{result.month}月票选已结算，登记凭证已使用。",
                    $"Results confirmed. Your {BallotMonth(result.month)} registration slip has been used."), LeaveConversation);
            }, winner, summary);

            static string Highlight(string text) => "<color=#238BFF>" +
                (text ?? "").Replace('<', '＜').Replace('>', '＞') + "</color>";
        }

        private void VisitBar()
        {
            CityLines(OfferDrink,
                Localize("要试试我最近在研究的新酒品吗？", "Want to try a new drink I've been working on?"),
                Localize("因为是前所未见的原料组合，所以含有奇特的魔力哦！",
                    "No one's tried this blend before. There's a little magic in it!"),
                Localize($"只要{Career.BarPrice}G一杯，能帮你减去大量烦恼。",
                    $"Only {Career.BarPrice}G a glass. It'll take a load off your mind."));
        }

        private void OfferDrink()
        {
            int price = Career.BarPrice;
            string priceTag = Localize($"每杯 {price}G，现有 {career.Money}G。", $"{price}G per drink. You have {career.Money}G.");
            Ask(Localize("要喝一杯吗？喝完就该回俱乐部休息了。\n",
                "Try a glass? Afterwards, you'll head back to the club for the night.\n") + priceTag, answer =>
            {
                if (answer != 0)
                {
                    LeaveConversation();
                    return;
                }
                if (career.Money < price)
                {
                    Ask(Localize("现金不足。", "Not enough money. ") + priceTag, LeaveConversation);
                    return;
                }
                float relief = Mathf.Min(career.Stress, Career.BarStressRelief);
                if (!SaveSceneChoice(career.TryOrderBarSpecial))
                    return;
                Ask(Localize($"支付了{price}G。", $"You paid {price}G."), _ => MixDrink(relief));
                CityValue(Localize("现金", "Cash"), "-" + price + "G");
            }, Localize("喝一杯", "Try it"), Localize("算了", "No thanks"));
        }

        private void MixDrink(float relief)
        {
            CityLines(() =>
            {
                background.color = Color.black;
                CityLines(() => TasteDrink(relief),
                    Localize("这酒的外形很是独特，你犹豫了一会，还是一饮而尽。",
                        "It looks like nothing you've ever tasted. You hesitate, then down it in one gulp."),
                    Localize("……", "…"),
                    Localize("酒的味道很特别，你感受到一丝奇妙的变化……",
                        "There's something unusual about the taste. You feel a subtle change…"));
            }, Localize("好的。现场制作开始……", "All right. I'll mix it right here…"),
               Localize("加点这个……", "A dash of this…"),
               Localize("再来点那个……", "A splash of that…"),
               Localize("……好了，我充满自信的新作，请品尝。", "…There. My latest creation. Enjoy!"));
        }

        private void TasteDrink(float relief)
        {
            background.color = Color.white;
            var visit = career.LastBarVisit;
            PrepareCityReward();
            string change = cityTrait.Show(career, visit.attribute, visit.gain);
            Conversation.Ask(change, _ =>
            {
                string amount = relief.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
                bool relaxed = relief <= 0f;
                string effect = relaxed ? Localize("目前没有压力。", "You're already stress-free.")
                    : Localize($"压力减少{amount}。", $"Stress reduced by {amount}.");
                Ask(effect, _ =>
                    CityLines(() => LeaveConversation(), Localize("天色已经很晚了……", "It's getting late…"),
                        Localize("决定返回俱乐部了。", "You head back to the club.")));
                if (relaxed)
                    CityValue(Localize("当前压力", "Current stress"), "0");
                else
                    CityValue(Localize("压力减少", "Stress relief"), "-" + amount);
            }, Array.Empty<string>());
            cityReward.SetAsLastSibling();
        }

        // Use the original rest effect without intercepting clicks on the speech balloon.
        private Transform cityReward;
        private LegacyPlayerCareerTraitResult cityTrait;
        private CanvasGroup cityAmount;
        private float cityElapsed;

        private void PrepareCityReward()
        {
            if (cityReward == null)
            {
                cityReward = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Room/rest_effect", root,
                    "Career City Reward", phoneFont).transform;
                foreach (Transform section in cityReward)
                    section.gameObject.SetActive(false);
                var panel = cityReward.Find("Value");
                FitLabels(panel);
                if (!panel.TryGetComponent(out cityAmount))
                    cityAmount = panel.gameObject.AddComponent<CanvasGroup>();
                cityTrait = new LegacyPlayerCareerTraitResult(cityReward.Find("Ability"));
                foreach (var graphic in cityReward.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
            }
            cityReward.SetAsLastSibling();
            cityReward.gameObject.SetActive(true);
            cityElapsed = 0f;
        }

        private void CityValue(string title, string value)
        {
            PrepareCityReward();
            cityAmount.transform.Find("Title").GetComponent<Text>().text = title;
            cityAmount.transform.Find("Value").GetComponent<Text>().text = value;
            cityAmount.alpha = 1f;
            cityAmount.gameObject.SetActive(true);
        }

        private void HideCityReward()
        {
            if (cityReward == null || !cityReward.gameObject.activeSelf)
                return;
            cityTrait.Hide();
            cityAmount.gameObject.SetActive(false);
            cityReward.gameObject.SetActive(false);
        }

        private void TickCityReward()
        {
            if (cityReward == null || !cityReward.gameObject.activeSelf)
                return;
            cityElapsed += Time.unscaledDeltaTime;
            if (cityTrait.Visible)
            {
                if (cityTrait.Tick(Time.unscaledDeltaTime))
                    HideCityReward();
            }
            else
            {
                cityAmount.alpha = 1f - Mathf.Clamp01((cityElapsed - 1f) / .5f);
                if (cityElapsed >= 1.5f)
                    HideCityReward();
            }
        }
    }
}
