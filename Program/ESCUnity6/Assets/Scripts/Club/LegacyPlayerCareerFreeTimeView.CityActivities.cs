using System;
using UnityEngine;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Career = ESportsClub.Club.LegacyPlayerCareer;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareerFreeTimeView
    {
        private void VisitBallot()
        {
            int month = career.Date.Month, target = Career.VoteThreshold(month);
            string title = Localize("本市最受欢迎电竞选手票选", "City player of the month");
            var ballot = career.CurrentBallot;
            if (ballot.resolved > 0)
            {
                ShowVoteResult();
                return;
            }
            if (career.Date.Day >= 28)
            {
                if (!career.RegisteredForVote)
                {
                    Ask(title + "\n" + Localize("本月报名已经截止了。", "Registration is closed for this month."), LeaveConversation);
                    return;
                }
                Ask(title + "\n" + Localize("本月的票选结果公布了。", "This month's results are in."), _ =>
                {
                    if (SaveSceneChoice(career.TryCheckVoteResult))
                        ShowVoteResult();
                });
                return;
            }

            if (career.RegisteredForVote)
            {
                Ask(title + "\n" + Localize("你已报名。本月 28 日至月底，记得回来查看结果。",
                    "You're registered. Come back between the 28th and the end of the month."), LeaveConversation);
                return;
            }
            string description = Localize($"本月 28 日起公布结果，获奖者将获得 {Career.VotePrize}G。报名会用掉本次午间自由时间。",
                $"Results from the 28th. The winner gets {Career.VotePrize}G. Registering takes your lunch break.");
            Ask(title + "\n" + description + "\n" +
                Localize($"获奖所需粉丝 {career.CareerFans}/{target}", $"Fans needed to win   {career.CareerFans}/{target}"),
                answer =>
                {
                    if (answer != 0)
                        LeaveConversation();
                    else if (SaveSceneChoice(career.TryRegisterForVote))
                        Ask(Localize("已在工作人员处登记。记得在 28 日至月底回来查看结果！",
                            "You're registered! Come back on or after the 28th, before the month ends."), LeaveConversation);
                }, Localize("报名参加", "Register"), Localize("不参加", "Pass"));
        }

        private void ShowVoteResult()
        {
            var result = career.CurrentBallot;
            string text;
            if (result.Won)
                text = Localize($"恭喜 {career.TeamName} 的 {career.PlayerNickname} 当选本月最受欢迎选手！",
                    $"{career.PlayerNickname} of {career.TeamName} is the city's player of the month!") +
                    "\n" + Localize($"奖金 {Career.VotePrize}G 已到账。", $"Your {Career.VotePrize}G prize has been paid.");
            else
            {
                string rival = "";
                if (career.TryNextFreeTimeMatch(out _, out var opponent) && opponent.opponents.Length > 2)
                    rival = Localize($"本次当选的是 {opponent.name} 的 {opponent.opponents[2].nickname}。\n",
                        $"{opponent.opponents[2].nickname} of {opponent.name} won this month.\n");
                text = rival + Localize("很遗憾，这次没有当选。", "You didn't win this time.");
            }
            Ask(text, LeaveConversation);
        }

        private void VisitBar()
        {
            int price = Career.BarPrice;
            int stress = Mathf.CeilToInt(career.Stress);
            string priceTag = Localize($"每杯 {price}G，现有 {career.Money}G。", $"{price}G per drink. You have {career.Money}G.");
            Ask(Localize("要试试我最近在研究的新酒品吗？能帮你减去大量烦恼。\n",
                "Want to try my new special? It'll help you unwind.\n") + priceTag + "\n" +
                Localize("喝完就该回俱乐部休息了。", "Afterwards, you'll head back to the club for the night."), answer =>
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
                if (!SaveSceneChoice(career.TryOrderBarSpecial))
                    return;
                var visit = career.LastBarVisit;
                var trait = career.StatusTrait(visit.attribute);
                string change = Localize($"现金 -{price}G　压力 -{Math.Min(stress, Career.BarStressRelief)}",
                    $"Cash -{price}G   Stress -{Math.Min(stress, Career.BarStressRelief)}");
                Ask(Localize("这酒的味道很特别。该回俱乐部了。", "That was quite a drink. Time to head back.") +
                    "\n" + change + $"   {trait.Name} +{visit.gain}", LeaveConversation);
            }, Localize("喝一杯", "Try it"), Localize("算了", "No thanks"));
        }
    }
}
