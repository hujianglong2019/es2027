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
                new Step(LegacyTitleGameSettings.Localize("这里显示了战队和选手的基本信息，方便您管理和查看。",
                    "Review your team and manage your players here."), (RectTransform)memberTemplate.transform.parent),
                new Step(LegacyTitleGameSettings.Localize("通过点击选手名字或者头像，可以查看选手有关的具体信息.",
                    "Click a player's name or portrait to open their profile."), (RectTransform)firstPlayer.transform, firstPlayer.onClick.Invoke));
        }

        internal void ShowProfileTutorial(Font font, Action changed)
        {
            tutorialFont = font;
            tutorialChanged = changed;
            ShowManagerPlayerTutorial();
        }

        private void ShowManagerPlayerTutorial()
        {
            if (tutorialChanged == null || tutorial != null || !league.ManagerTutorial.ShouldShow(Sequence.Player))
                return;
            var ability = playerDetail.TutorialAbilityTab;
            playerDetail.TutorialOverviewTab.onClick.Invoke();
            tutorial = LegacyManagerTutorialOverlay.Show(transform, tutorialFont,
                league, "Manager Player Tutorial", null, () => FinishTutorial(Sequence.Player),
                new Step(LegacyTitleGameSettings.Localize("选手的基本信息、合同状态、潜力及状态都在这里哦.",
                    "Here you'll find the player's details, contract, potential and current condition."), playerDetail.TutorialProfile),
                new Step(LegacyTitleGameSettings.Localize("点击选手能力标签按钮，可以看到选手的具体属性能力.",
                    "Click the abilities tab to see the player's attributes."), (RectTransform)ability.transform, ability.onClick.Invoke),
                new Step(LegacyTitleGameSettings.Localize("这是选手的5条基本属性.",
                    "These are the player's five core attributes."), playerDetail.TutorialAbilitySummary),
                new Step(LegacyTitleGameSettings.Localize("星级评分是对基本属性高低的综合评价",
                    "The star rating sums up the player's core attributes."), playerDetail.TutorialAbilitySummary));
        }

        private void FinishTutorial(Sequence sequence)
        {
            tutorial = null;
            league.ManagerTutorial.Finish(sequence);
            tutorialChanged?.Invoke();
        }

        private void OnDisable()
        {
            rosterEditor?.Close();
            if (heroPool != null)
                heroPool.Close();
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
