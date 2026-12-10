using System;
using UnityEngine;
using Step = ESportsClub.Club.LegacyManagerTutorialOverlay.Step;
using Sequence = ESportsClub.Club.LegacyManagerTutorial.Sequence;

namespace ESportsClub.Club
{
    public sealed partial class LegacyTeamInitView
    {
        private LegacyManagerTutorialOverlay tutorial;
        private Action tutorialChanged;
        private Font tutorialFont;

        internal void ShowManagerTutorial(Font font, Action onChanged)
        {
            tutorialChanged = onChanged;
            tutorialFont = font;
            if (tutorial != null || !league.ManagerTutorial.ShouldShow(Sequence.Roster))
                return;

            var firstPlayer = members[0].SelectionButton;
            tutorial = LegacyManagerTutorialOverlay.Show(transform, tutorialFont,
                league, "Manager Roster Tutorial", null, () => FinishTutorial(Sequence.Roster),
                new Step("这里显示了战队和选手的基本信息，方便您管理和查看。", (RectTransform)memberTemplate.transform.parent),
                new Step("通过点击选手名字或者头像，可以查看选手有关的具体信息.", (RectTransform)firstPlayer.transform, firstPlayer.onClick.Invoke));
        }

        private void ShowManagerPlayerTutorial()
        {
            if (tutorialChanged == null || tutorial != null || !league.ManagerTutorial.ShouldShow(Sequence.Player))
                return;
            var ability = playerDetail.TutorialAbilityTab;
            playerDetail.TutorialOverviewTab.onClick.Invoke();
            tutorial = LegacyManagerTutorialOverlay.Show(transform, tutorialFont,
                league, "Manager Player Tutorial", null, () => FinishTutorial(Sequence.Player),
                new Step("选手的基本信息、合同状态、潜力及状态都在这里哦.", playerDetail.TutorialProfile),
                new Step("点击选手能力标签按钮，可以看到选手的具体属性能力.", (RectTransform)ability.transform, ability.onClick.Invoke),
                new Step("这是选手的5条基本属性.", playerDetail.TutorialAbilitySummary),
                new Step("星级评分是对基本属性高低的综合评价", playerDetail.TutorialAbilitySummary));
        }

        internal void ShowManagerStaffTutorial()
        {
            if (tutorialChanged == null || tutorial != null || !league.ManagerTutorial.ShouldShow(Sequence.Staff))
                return;
            tutorial = LegacyManagerTutorialOverlay.Show(transform, tutorialFont, league, "Manager Staff Tutorial", null,
                () => FinishTutorial(Sequence.Staff),
                new Step("为了让俱乐部健康成长，专业的职员队伍是必不可少的。"),
                new Step("教练能够给选手提供各种不同的特训计划和团建活动。随着俱乐部的成长，我们能够招聘的教练也会增多。",
                    (RectTransform)coach.transform),
                new Step("分析师能够在世界范围内搜寻潜在的选手，是我们俱乐部未来主力选手的重要来源。",
                    (RectTransform)observer.transform));
        }

        private void FinishTutorial(Sequence sequence)
        {
            tutorial = null;
            league.ManagerTutorial.Finish(sequence);
            tutorialChanged?.Invoke();
        }

        private void OnDisable()
        {
            CancelManagerTutorial();
            tutorialChanged = null;
        }

        internal void CancelManagerTutorial()
        {
            if (tutorial != null)
                tutorial.Cancel();
            tutorial = null;
        }
    }
}
