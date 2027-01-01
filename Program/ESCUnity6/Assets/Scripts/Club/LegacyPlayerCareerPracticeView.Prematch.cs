using System;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareerPracticeView
    {
        private readonly RectTransform frame;
        private RectTransform swapCover;
        private Transform guide;
        private Button lineupTab, bpTab, nextStep, startMatch;

        internal bool Preparing => frame.gameObject.activeInHierarchy;

        private void BindFrame(Action<Func<bool>> act)
        {
            Button Bind(string path, string name, string caption, Func<bool> click)
            {
                var button = frame.Find(path).GetComponent<Button>();
                button.name = name;
                var label = TextAt(button.transform, "Text");
                FitCaption(label);
                label.text = caption;
                LegacyPlayerCareerInterfaceAudio.Bind(button);
                button.onClick.AddListener(() => act(click));
                return button;
            }

            lineupTab = Bind("Top/BtnOverview", "Reopen Player Career Lineup", Localize("赛前准备", "Lineup"),
                () => career.ReopenPracticeLineup());
            bpTab = Bind("Top/BtnBP", "Open Player Career BP Settings", Localize("BP设置", "Draft settings"),
                () => career.ConfirmPracticeLineup());
            nextStep = Bind("Bottom/BtnNext", "Confirm Player Career Practice Lineup", Localize("下一步", "Next"),
                () => career.ConfirmPracticeLineup());
            startMatch = Bind("Bottom/BtnStart", "Proceed to Player Career Draft Tutorial", Localize("开始比赛", "Start match"),
                () => career.EnterPracticeTutorial());
            guide = frame.Find("Tutorial");
            foreach (var graphic in guide.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
        }

        private void ShowFrame(bool bp)
        {
            frame.gameObject.SetActive(true);
            lineupTab.interactable = bp;
            bpTab.interactable = !bp;
            nextStep.gameObject.SetActive(!bp);
            startMatch.gameObject.SetActive(bp);
            overviewBack.transform.parent.gameObject.SetActive(!bp && !career.IsQualifierMatch);
            preferencesBack.transform.parent.gameObject.SetActive(bp && !career.IsQualifierMatch);
            frame.Find("Top").SetAsLastSibling();
            frame.Find("Bottom").SetAsLastSibling();
            guide.SetAsLastSibling();
            bool opening = career.Node.id is "practice:lineup" or "practice:preferences";
            guide.gameObject.SetActive(opening && TutorialEnabled &&
                career.PreferredDraftMode == LegacyPlayerCareer.DraftMode.FullAuto);
            if (!guide.gameObject.activeSelf)
                return;
            guide.Find("Step1").gameObject.SetActive(!bp);
            guide.Find("Step2").gameObject.SetActive(bp);
            var step = guide.Find(bp ? "Step2" : "Step1");
            var speech = step.Find("Animation/bg");
            var line = TextAt(speech, "TextContent");
            var hint = TextAt(speech, "TextContent2");
            line.text = Localize("大家准备一下，我们要开始比赛了。", "Get ready, everyone. The match is about to start.");
            hint.text = Localize("请点击高亮部分", "Click the highlighted button.");
            FitCaption(line);
            FitCaption(hint);
            var cover = step.Find("Cover").GetComponent<Image>();
            cover.color = new Color(0, 0, 0, .55f);
            cover.gameObject.SetActive(true);
        }

        private Text Back(RectTransform parent, string name, Font font, Action close)
        {
            // Keep the return control off the reserve name plate and out of the
            // right-aligned Next / Start layout. A pending swap still owns the first click.
            var label = LegacyPlayerCareerPreparationView.CreateReturnButton(parent.parent.Find("Bottom"), name, font, () =>
            {
                if (swapPanel.gameObject.activeInHierarchy)
                    CloseSwap();
                else
                    close();
            }, .5f);
            label.transform.parent.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            return label;
        }

        private void BindSwapPicker(Action<Func<bool>> act)
        {
            swapCover = Rect("Cancel Player Career Lineup Swap", overview, Vector2.zero, Vector2.one);
            var cover = swapCover.gameObject.AddComponent<Image>();
            cover.color = new Color(0, 0, 0, .22f);
            var cancel = swapCover.gameObject.AddComponent<Button>();
            cancel.targetGraphic = cover;
            cancel.onClick.AddListener(CloseSwap);
            swapCover.gameObject.SetActive(false);

            // Keep the six slot ids stable while hiding the selected member in the five-row list.
            var scroll = swapPanel.GetComponent<ScrollRect>();
            scroll.viewport = (RectTransform)swapPanel.Find("Viewport");
            scroll.content = (RectTransform)scroll.viewport.Find("Content");
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 36f;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            swapPanel.sizeDelta = new Vector2(184, 366);
            var template = (RectTransform)scroll.content.Find("Item");
            for (int i = 0; i < replacementChoices.Length; i++)
            {
                int slot = i;
                var row = i == 0 ? template : Object.Instantiate(template, scroll.content, false);
                row.gameObject.SetActive(true);
                row.Find("Selected").gameObject.SetActive(false);
                replacementLabels[i] = TextAt(row, "Name");
                FitNickname(replacementLabels[i]);
                replacementLabels[i].rectTransform.sizeDelta = new Vector2(116, 31);
                var position = (RectTransform)row.Find("Position");
                position.anchoredPosition = new Vector2(115, -50);
                position.sizeDelta = new Vector2(102, 24);
                replacementChoices[i] = row.GetComponent<Button>();
                row.name = $"Choose Player Career Lineup Slot {slot}";
                LegacyPlayerCareerInterfaceAudio.Bind(replacementChoices[i], LegacyPlayerCareerInterfaceAudio.Cue.Select);
                replacementChoices[i].onClick.AddListener(() => act(() => career.SwapPracticeLineup(targetSlot, slot)));
            }
        }

        private void CloseSwap()
        {
            swapPanel.gameObject.SetActive(false);
            swapCover.gameObject.SetActive(false);
        }

        internal bool TryBack()
        {
            if (playerDetails?.TryBack() == true)
                return true;
            if (swapPanel.gameObject.activeInHierarchy)
                CloseSwap();
            else if (heroPicker?.IsOpen == true)
                heroPicker.Back();
            else if (preferences.gameObject.activeInHierarchy)
                lineupTab.onClick.Invoke();
            else
                return false;
            return true;
        }

        internal bool TryConfirm()
        {
            if (playerDetails?.IsOpen == true)
                return true;
            if (opponent.gameObject.activeInHierarchy)
                opponent.Find("Confirm Player Career Practice Opponent").GetComponent<Button>().onClick.Invoke();
            else if (!frame.gameObject.activeInHierarchy)
                return false;
            else if (heroPicker?.IsOpen == true)
                heroPicker.TryConfirm();
            else if (!swapPanel.gameObject.activeInHierarchy)
                (overview.gameObject.activeInHierarchy ? nextStep : startMatch).onClick.Invoke();
            return true;
        }
    }
}
