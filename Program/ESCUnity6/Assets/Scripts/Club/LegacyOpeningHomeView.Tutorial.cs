using System.Collections.Generic;
using UnityEngine;
using Step = ESportsClub.Club.LegacyManagerTutorialOverlay.Step;
using Sequence = ESportsClub.Club.LegacyManagerTutorial.Sequence;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningHomeView
    {
        private LegacyManagerTutorialOverlay managerTutorial;
        private Sequence? panelTutorial;

        internal bool CanExitManagerTutorial => league?.ManagerTutorial.Enabled == true;

        internal void ExitManagerTutorial()
        {
            if (!CanExitManagerTutorial)
                return;
            league.ManagerTutorial.SetEnabled(false);
            if (managerTutorial != null)
                managerTutorial.Cancel();
            managerTutorial = null;
            panelTutorial = null;
            schedule?.CancelTutorial();
            scouting?.CancelTutorial();
            staffCenter?.CancelTutorial();
            teamHome?.CancelTutorial();
            if (roster != null)
                roster.CancelManagerTutorial();
            CheckpointChanged?.Invoke(currentDate);
        }

        private void StartManagerTutorial()
        {
            if (managerTutorial != null || !league.ManagerTutorial.ShouldShow(Sequence.Home))
                return;
            var continueRect = (RectTransform)continueButton.transform;
            managerTutorial = LegacyManagerTutorialOverlay.Show(transform, funds.font, league, "Manager Home Tutorial",
                clubBadge, () => FinishManagerTutorial(Sequence.Home),
                new Step(LegacyTitleGameSettings.Localize("您好，今天是您开始管理俱乐部的第一天，作为您的秘书我将全力帮助您完成各项工作。",
                    "Welcome to your first day as club manager! I'm your secretary, and I'll help you run the club.")),
                new Step(LegacyTitleGameSettings.Localize("在您开始具体管理俱乐部之前，可以先了解一下当前战队的基本情况。",
                    "Before we get started, let's take a look at the team.")),
                new Step(LegacyTitleGameSettings.Localize("点击俱乐部图标来查看战队基本信息。",
                    "Click the club badge to see your roster."), (RectTransform)clubBadge.transform, OpenTeamHome,
                    () => teamHome?.IsOpen == true || returnToTeamHome),
                new Step(LegacyTitleGameSettings.Localize("怎么样？这就我们俱乐部当前的选手状况了，能否带领他们成为电竞王者，就全看您的发挥了！",
                    "That's our squad. Can you lead these players to the top?")),
                new Step(LegacyTitleGameSettings.Localize("啊!!!差点忘了说了,明天是赞助商发送新赞助合同的日子，我们可要仔细挑选了。",
                    "One more thing! New sponsorship offers arrive tomorrow. We'll need to choose carefully.")),
                new Step(LegacyTitleGameSettings.Localize("点击该按钮意味着您已经完成了当天所有工作，并准备好进入下一天了。",
                    "Click here to finish today's work and advance to the next day."), continueRect),
                new Step(LegacyTitleGameSettings.Localize("如果您已经准备好了，即可点击按钮。当然，您也可以先去看看并了解俱乐部其它相关的信息。",
                    "Go ahead when you're ready, or take a look around the club first."), continueRect));
        }

        private void FinishManagerTutorial(Sequence sequence)
        {
            if (sequence is Sequence.Home or Sequence.Sponsor || panelTutorial == sequence)
            {
                managerTutorial = null;
                panelTutorial = null;
            }
            league.ManagerTutorial.Finish(sequence);
            CheckpointChanged?.Invoke(currentDate);
        }

        private bool CanShowPanelTutorial(Sequence sequence) =>
            managerTutorial == null && league.ManagerTutorial.ShouldShow(sequence);

        private void ShowPanelTutorial(Sequence sequence, string name, params Step[] steps)
        {
            panelTutorial = sequence;
            managerTutorial = LegacyManagerTutorialOverlay.Show(transform, funds.font, league, name,
                null, () => FinishManagerTutorial(sequence), steps);
        }

        private void CancelPanelTutorial(Sequence sequence)
        {
            if (panelTutorial != sequence)
                return;
            if (managerTutorial != null)
                managerTutorial.Cancel();
            managerTutorial = null;
            panelTutorial = null;
        }

        private void StartBusinessTutorial()
        {
            if (!CanShowPanelTutorial(Sequence.Business) || !league.CupSponsors.HasAvailableOffers ||
                league.LeagueSponsors.ContractOn(currentDate).Offer == null)
                return;

            ShowPanelTutorial(Sequence.Business, "Manager Business Tutorial",
                new Step(LegacyTitleGameSettings.Localize("维持一个俱乐部的正常运转，需要大量的资金支持。相关的商务工作就是俱乐部的主要收入渠道。",
                    "Running a club costs money. Business deals are our main source of income.")),
                new Step(LegacyTitleGameSettings.Localize("赞助商分为联赛赞助和杯赛赞助。",
                    "There are two kinds of sponsors, for leagues and for cups."), business.TutorialSponsors),
                new Step(LegacyTitleGameSettings.Localize("联赛赞助合同到期后，第二天就能在这里比较新报价。选好后记得确认签约。",
                    "The day after a league contract expires, compare new offers here. Pick one and confirm to sign."), business.TutorialLeagueSponsorTab),
                new Step(LegacyTitleGameSettings.Localize("杯赛赞助需要在各种杯赛中获得一定的名次来获得奖励。每个赞助的可用次数有限，如果同时有多个杯赛赞助，则可以在每次杯赛开始时选择要使用的赞助。",
                    "Cup sponsors pay for tournament placements. Each contract has limited uses. If you have several, choose one before each cup."), business.TutorialCupContract),
                new Step(LegacyTitleGameSettings.Localize("代言和投资是赞助之外的另一种重要的资金来源。代言通常需要选手的参与，而投资通常需要巨大的前期资金投入和较长的回报周期。",
                    "Endorsements and investments also bring in money. Endorsements usually involve players. Investments cost more up front and take time to pay off."),
                    () => endorsementView.TutorialPlans, OpenEndorsements),
                new Step(LegacyTitleGameSettings.Localize("具体的代言和投资方案需要解锁获得，当通过比赛获得了足够的信用币时不要忘了来解锁方案。",
                    "Spend credits earned from matches to unlock new endorsement and investment opportunities."),
                    () => endorsementView.TutorialUnlock),
                new Step(LegacyTitleGameSettings.Localize("管理一个俱乐部还需要处理好和各方的关系。",
                    "Managing a club also means looking after relationships."), () => publicityView.TutorialImpressions, OpenPublicity),
                new Step(LegacyTitleGameSettings.Localize("赞助商、选手、其他俱乐部、观众对我们俱乐部都有各自的态度。他们的态度会给俱乐部带来不同的影响。",
                    "Sponsors, players, rival clubs and fans all have opinions about us. Each group's views affect the club differently."),
                    () => publicityView.TutorialImpressions),
                new Step(LegacyTitleGameSettings.Localize("需要制定不同的宣传计划来改变他们的态度。",
                    "Choose a publicity campaign to influence how each group sees us."), () => publicityView.TutorialPlan));
        }

        private void StartTrainingTutorial()
        {
            if (!CanShowPanelTutorial(Sequence.Training))
                return;

            var steps = new List<Step>
            {
                new Step(LegacyTitleGameSettings.Localize("选手的实力是俱乐部取得良好成绩的基础，通过训练来提高他们的属性，增强他们的实力是最重要的一件事情！",
                    "A strong team starts with strong players. Use training to improve their abilities.")),
                new Step(LegacyTitleGameSettings.Localize("我们可以给每个选手安排各自的训练计划，不同的训练计划将会提高选手不同的属性。",
                    "Give each player an individual training plan. Different plans improve different attributes."), training.TutorialPlans),
                new Step(LegacyTitleGameSettings.Localize("但是训练计划需要消耗选手一定的比赛经验和体力，因此既需要安排选手多参加比赛来获得经验，也需要适度休息来恢复体力。",
                    "Training costs match XP and stamina. Give players enough matches to earn XP and enough rest to recover."), training.TutorialCosts),
                new Step(LegacyTitleGameSettings.Localize("在这里可以按选手查看近期训练结果。结业报告可在队务邮箱查看。",
                    "Review each player's recent results here. Find completion reports in Team mail."), training.TutorialReports),
            };
            if (league.GameType == LegacyOpeningConfig.Game.MOBA)
                steps.AddRange(new[]
                {
                    new Step(LegacyTitleGameSettings.Localize("对于MOBA项目的选手而言，如何提高选手英雄的熟练度是一个非常重要的问题。",
                        "In MOBA, players need to build mastery with their heroes."), () => null, OpenMobaResearch),
                    new Step(LegacyTitleGameSettings.Localize("选手的一个英雄的熟练度由拥有的该英雄最高技巧等级来决定。",
                        "A player's mastery of a hero depends on the highest skill tier they have for that hero."), () => research.TutorialMasteredSkills),
                    new Step(LegacyTitleGameSettings.Localize("越高的等级意味着越高的熟练度。",
                        "Higher skill tiers mean greater mastery."), () => research.TutorialMasteredSkills),
                    new Step(LegacyTitleGameSettings.Localize("如果当选手通过比赛获得了足够的英雄理解，请点击这里来为他研发新的英雄技巧吧。",
                        "Once a player gains enough hero knowledge from matches, click here to research a new skill."), () => research.TutorialStart),
                });
            ShowPanelTutorial(Sequence.Training, "Manager Training Tutorial", steps.ToArray());
        }

        private void StartSponsorTutorial(RectTransform offers)
        {
            if (managerTutorial != null || offers == null)
                return;
            managerTutorial = LegacyManagerTutorialOverlay.Show(transform, funds.font, league, "Manager Sponsor Tutorial",
                clubBadge, () => FinishManagerTutorial(Sequence.Sponsor),
                new Step(LegacyTitleGameSettings.Localize("新的赞助合同已经发送到俱乐部邮箱了，请您处理并确认。",
                    "New sponsorship offers have arrived in your inbox. Let's review them.")),
                new Step(LegacyTitleGameSettings.Localize("点击邮件图标可以查看最近的信息和事务。",
                    "Click the mail icon to see recent messages and tasks."), (RectTransform)email.transform),
                new Step(LegacyTitleGameSettings.Localize("这几份合同的期限和金额各不相同。请您选一份合适的，再点「确认签约」领取签约款。",
                    "These offers vary in length and value. Choose one and click Sign contract to receive the signing payment."), offers),
                new Step(LegacyTitleGameSettings.Localize("每当有俱乐部相关新事务时，通常都会发送到您的邮箱来让您查看和处理。",
                    "Check your inbox for club news and decisions that need your attention.")),
                new Step(LegacyTitleGameSettings.Localize("相信您的选择一定能帮助我们战队成为越来越强！",
                    "I'm sure your choice will help the team grow stronger!")),
                new Step(LegacyTitleGameSettings.Localize("对了，最近有几场友谊赛要进行，我想正适合我们的选手小试身手。在您完成今天的事务后，即可点击按钮结束今天的工作，并开始时间流逝。",
                    "We've got some friendlies coming up. They're a good chance to try out our squad. Finish today's work, then advance time.")),
                new Step(LegacyTitleGameSettings.Localize("点击这里能够查看最近的比赛安排情况。",
                    "Click here to see upcoming matches."), (RectTransform)dateButton.transform, FollowSponsorTutorialToCalendar,
                    () => schedule?.IsOpen == true),
                new Step(LegacyTitleGameSettings.Localize("在您完成今天的事务后，即可点击按钮结束今天的工作，并开始时间流逝。",
                    "When you're done for the day, click here to advance time."), (RectTransform)continueButton.transform));
        }

        private void FollowSponsorTutorialToCalendar()
        {
            league.ManagerTutorial.RestartCalendar();
            OpenSchedule();
        }
    }
}
