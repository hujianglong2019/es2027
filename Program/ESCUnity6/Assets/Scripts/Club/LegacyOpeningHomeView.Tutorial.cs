using UnityEngine;
using Step = ESportsClub.Club.LegacyManagerTutorialOverlay.Step;
using Sequence = ESportsClub.Club.LegacyManagerTutorial.Sequence;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningHomeView
    {
        private LegacyManagerTutorialOverlay managerTutorial;

        internal bool CanExitManagerTutorial => league?.ManagerTutorial.Enabled == true;

        internal void ExitManagerTutorial()
        {
            if (!CanExitManagerTutorial)
                return;
            league.ManagerTutorial.SetEnabled(false);
            if (managerTutorial != null)
                managerTutorial.Cancel();
            managerTutorial = null;
            schedule?.CancelTutorial();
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
                new Step("您好，今天是您开始管理俱乐部的第一天，作为您的秘书我将全力帮助您完成各项工作。"),
                new Step("在您开始具体管理俱乐部之前，可以先了解一下当前战队的基本情况。"),
                new Step("点击俱乐部图标来查看战队基本信息。", (RectTransform)clubBadge.transform, OpenRoster,
                    () => roster != null && roster.gameObject.activeInHierarchy),
                new Step("怎么样？这就我们俱乐部当前的选手状况了，能否带领他们成为电竞王者，就全看您的发挥了！"),
                new Step("啊!!!差点忘了说了,明天是赞助商发送新赞助合同的日子，我们可要仔细挑选了。"),
                new Step("点击该按钮意味着您已经完成了当天所有工作，并准备好进入下一天了。", continueRect),
                new Step("如果您已经准备好了，即可点击按钮。当然，您也可以先去看看并了解俱乐部其它相关的信息。", continueRect));
        }

        private void FinishManagerTutorial(Sequence sequence)
        {
            if (sequence == Sequence.Home)
                managerTutorial = null;
            league.ManagerTutorial.Finish(sequence);
            CheckpointChanged?.Invoke(currentDate);
        }
    }
}
