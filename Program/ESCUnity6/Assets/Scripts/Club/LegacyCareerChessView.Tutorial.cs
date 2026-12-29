using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyCareerChessView
    {
        private readonly Button help;
        private readonly RectTransform tutorial;
        private readonly Transform[] pages = new Transform[3];
        private int tutorialPage, confirmedFrame = -1;
        private float openedAt;

        private bool Teaching => tutorial.gameObject.activeInHierarchy;

        private RectTransform CreateTutorial(Font font)
        {
            var overlay = Rect("Original Chess Tutorial", root, Vector2.zero, Vector2.one);
            var shade = overlay.gameObject.AddComponent<Image>();
            shade.color = new Color(0f, 0f, 0f, .63f);
            shade.raycastTarget = true;
            var window = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Chess/tutorial",
                overlay, "UICareerTutorialBattle", font).transform;
            Place(window, 0, 0, 1, 1);
            foreach (var graphic in window.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            for (int i = 0; i < pages.Length; i++)
                pages[i] = window.Find("Panel" + (i + 1));
            var confirm = window.Find("Buttons/BtnConfirm").GetComponent<Button>();
            confirm.name = "Confirm Chess Tutorial";
            confirm.targetGraphic = confirm.GetComponent<Image>();
            confirm.targetGraphic.raycastTarget = true;
            confirm.onClick.AddListener(AdvanceTutorial);
            overlay.gameObject.SetActive(false);
            return overlay;
        }

        private void OpenTutorial()
        {
            if (Teaching || roster.Open || board == null || board.IsComplete || board.QuickPass)
                return;
            openedAt = Time.unscaledTime;
            tutorialPage = 0;
            pointer = null;
            skillPanel.gameObject.SetActive(false);
            tutorial.SetAsLastSibling();
            tutorial.gameObject.SetActive(true);
            LegacyOpeningModalBackdrop.Show(tutorial, .9f);
            tutorial.GetComponentInChildren<Button>(true).GetComponentInChildren<Text>(true).text =
                Localize("确认", "Confirm");
            void Page(int index, string title, string body)
            {
                pages[index].Find("Title").GetComponent<Text>().text = title;
                pages[index].Find("Content").GetComponent<Text>().text = body;
                pages[index].gameObject.SetActive(index == 0);
            }
            Page(0, Localize("何时行动", "Turn order"),
                Localize("双方选手共用顶部的行动条。头像移到最右端时，轮到该选手移动或攻击。\n判断属性越高，行动条通常推进得越快。",
                    "Both teams share the action bar. When a portrait reaches the right end, that player can move or attack.\nPlayers with higher Judgment usually act sooner."));
            Page(1, Localize("如何移动", "Moving"),
                Localize("轮到你时，点击“移动”，再点击高亮的目标格。\n如果已经处于移动状态，直接点击目标格即可。",
                    "On your turn, choose Move and click a highlighted tile.\nIf Move is already selected, just click the destination."));
            pages[1].Find("Content (1)").GetComponent<Text>().text = Localize(
                "还没攻击或结束行动时，可以点击撤销箭头回到出发格，重新选择路线。",
                "Before attacking or ending the turn, click the Undo arrow to return to the starting tile and choose another route.");
            Page(2, Localize("如何攻击", "Attacking"),
                Localize("选择普攻或天赋，范围内可选的目标会高亮显示。点击目标即可行动。\n把鼠标移到技能按钮上可查看作用范围和精神消耗。",
                    "Select Attack or a talent. Eligible targets in range light up. Click one to act.\nHover over a skill to see its range and spirit cost."));
        }

        private void AdvanceTutorial()
        {
            // A selected button and the legacy Return shortcut can fire in one frame.
            if (!Teaching || confirmedFrame == Time.frameCount)
                return;
            confirmedFrame = Time.frameCount;
            pages[tutorialPage].gameObject.SetActive(false);
            if (++tutorialPage < pages.Length)
            {
                pages[tutorialPage].gameObject.SetActive(true);
                return;
            }
            tutorial.gameObject.SetActive(false);
            nextAutoAt += Time.unscaledTime - openedAt;
            career?.MarkChessTutorialSeen();
        }
    }
}
