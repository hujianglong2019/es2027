using System;
using System.Globalization;
using System.IO;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed class LegacyPlayerCareerEveningLadderView
    {
        private static readonly string[] Positions = { "上单", "打野", "中单", "射手", "辅助" };
        private static readonly string[] Offer = { "", "遭遇了一场Gank!", "对敌方实施了一次Gank!", "局部战斗爆发了!", "团战爆发了!" };
        private static readonly string[] Controls = { "指挥全队", "专注自身", "敷衍一下" };
        private readonly GameObject root, picker, dialogue, running, saveRetry;
        private readonly Transform content, rewardItems, template;
        private readonly RectTransform choices;
        private readonly Text goal, score, condition, speech, automatic;
        private readonly Button start, close;
        private readonly RectTransform host;
        private readonly Font font;
        private readonly Action leaveLadder;
        private readonly Button saveAutomatic;
        private readonly LegacyPlayerCareerTrainingHeroes heroes;
        private LegacyPlayerCareerLadderResultView result;
        private LegacyCareerChessView chess;
        private LegacyPlayerCareer career;
        private LegacyCareerChessBoard board;
        private Action retrySave;
        private bool autoplay;
        internal Action SettlementLevelUp { get; set; }

        internal LegacyPlayerCareerEveningLadderView(Transform parent, Font font, Action onClose)
        {
            this.font = font;
            leaveLadder = onClose;
            host = Rect("Player Career Ladder", parent, Vector2.zero, Vector2.one);
            root = Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/Training/evening_ladder"), host, false);
            root.name = "Original Player Career Evening Ladder";
            foreach (var label in root.GetComponentsInChildren<Text>(true))
                label.font = font;
            content = root.transform.Find("Content");
            goal = TextAt("GoalText/Goal");
            score = TextAt("LadderScoreText/LadderScore");
            score.verticalOverflow = VerticalWrapMode.Overflow;
            rewardItems = content.Find("Scroll View/Viewport/Content");
            template = rewardItems.Find("Item");
            template.gameObject.SetActive(false);
            content.Find("Image").GetComponent<Image>().sprite = Resources.Load<Sprite>("PlayerCareer/Practice/player_0");
            start = root.transform.Find("BtnConfirm").GetComponent<Button>();
            close = Object.Instantiate(start, start.transform.parent, false);
            var closeRect = (RectTransform)close.transform;
            closeRect.anchoredPosition += Vector2.left * Mathf.Max(270f, closeRect.rect.width + 26f);
            close.name = "Close Player Career Ladder Goals";
            close.gameObject.SetActive(true);
            close.GetComponentInChildren<Text>(true).text = "返回";
            close.onClick.AddListener(() => { Hide(); onClose(); });
            start.name = "Start Player Career Ladder";
            start.onClick.AddListener(ShowPicker);
            start.GetComponentInChildren<Text>(true).text = "开始";
            start.gameObject.SetActive(true);
            condition = TextAt("CostText");

            picker = Rect("Player Career Ladder Hero Picker", host, Vector2.zero, Vector2.one).gameObject;
            heroes = new LegacyPlayerCareerTrainingHeroes(picker.transform, font, null, SelectHero, ShowGoals);
            dialogue = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Room/dialogue", host,
                "Original Player Career Ladder Encounter Offer", font);
            var subtitles = dialogue.transform.Find("SubtitlesGroup");
            subtitles.Find("NameBG").gameObject.SetActive(false);
            subtitles.Find("Portrait").gameObject.SetActive(false);
            subtitles.Find("WaitInput").gameObject.SetActive(false);
            speech = subtitles.Find("Speech").GetComponent<Text>();
            choices = (RectTransform)dialogue.transform.Find("DialogueOptionsGroup/Options");
            var original = choices.Find("Option");
            var options = new[] { original, Object.Instantiate(original, choices, false), Object.Instantiate(original, choices, false) };
            var buttons = new Button[Controls.Length];
            for (int index = 0; index < buttons.Length; index++)
            {
                var mode = (LegacyPlayerCareer.LadderControl)(index + 1);
                var option = options[index];
                option.SetSiblingIndex(index);
                var button = option.GetComponent<Button>();
                option.name = $"Player Career Ladder Control {mode}";
                option.GetComponentInChildren<Text>(true).text = Controls[index];
                option.gameObject.SetActive(true);
                button.onClick.AddListener(() => StartBoard(mode));
                buttons[index] = button;
            }
            foreach (var graphic in dialogue.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = Array.Exists(buttons, button => button.targetGraphic == graphic);
            var modal = Rect("Running Player Career Ladder Match", host, Vector2.zero, Vector2.one);
            running = modal.gameObject;
            automatic = Label("Playing Player Career Ladder Automatically", modal, font, "天梯训练进行中……",
                32, new Vector2(.1f, .40f), new Vector2(.9f, .60f), TextAnchor.MiddleCenter);
            saveAutomatic = LegacyOpeningBusinessView.AddButton("Save Automatic Ladder Progress", modal, font, "保存并返回",
                new Vector2(.39f, .31f), new Vector2(.61f, .39f), SaveAndReturn);
            modal.gameObject.AddComponent<LegacyCareerChessViewDriver>().Bind(_ => UpdateBattle(), null, null, null);
            var retry = Rect("Player Career Ladder Save Error", host, Vector2.zero, Vector2.one);
            saveRetry = retry.gameObject;
            saveRetry.AddComponent<Image>().color = new Color(0, 0, 0, .8f);
            Label("Player Career Ladder Save Message", retry, font, "无法保存天梯结算，请重试",
                32, new Vector2(.1f, .53f), new Vector2(.9f, .65f), TextAnchor.MiddleCenter);
            LegacyOpeningBusinessView.AddButton("Retry Player Career Ladder Save", retry, font, "重试",
                new Vector2(.4f, .38f), new Vector2(.6f, .48f), () => retrySave?.Invoke());
            Hide();
        }

        internal void Show(LegacyPlayerCareer state)
        {
            career = state;
            host.gameObject.SetActive(true);
            host.SetAsLastSibling();
            if (career.PendingLadderResult is { } receipt)
                ShowResult(receipt);
            else if (career.ActiveLadderAttempt.control != LegacyPlayerCareer.LadderControl.None)
                StartBoard(career.ActiveLadderAttempt.control);
            else if (career.HasPendingLadder)
                ShowOffer();
            else
                ShowGoals();
        }

        private void ShowGoals()
        {
            ResetPanels();
            root.SetActive(true);
            root.transform.SetAsLastSibling();
            score.text = career.LadderScore.ToString(CultureInfo.InvariantCulture);
            TextAt("LadderScoreText").text = "当前天梯积分";
            TextAt("StressText").text = "当前压力 / 上限";
            TextAt("StressText/StressLimit").text = $"{career.Stress:0.#}/";
            TextAt("StressText/StressLimit/StressCurrent").text = LegacyPlayerCareer.PlayerStressLimit.ToString(CultureInfo.InvariantCulture);
            TextAt("StaminaText").text = "当前行动力 / 上限";
            TextAt("StaminaText/StressLimit").text = $"{career.Stamina}/";
            TextAt("StaminaText/StressLimit/StressCurrent").text = LegacyPlayerCareer.Original.startingStamina.ToString(CultureInfo.InvariantCulture);
            TextAt("GoalText").text = "下一个目标";
            TextAt("RewardText").text = "目标奖励";
            string block = career.LadderStartBlock;
            start.interactable = block == null;
            condition.text = "每一轮天梯练习 消耗行动力10/压力增加10" + (block == null ? "" : "\n" + block);
            var next = career.ActiveLadderGoal;
            goal.text = next == null ? "无" : $"天梯积分达到{next.score}";
            content.Find("RewardEmpty").gameObject.SetActive(next == null);
            foreach (Transform item in rewardItems)
            {
                if (item == template)
                    continue;
                item.gameObject.SetActive(false);
                Object.Destroy(item.gameObject);
            }
            if (next != null)
                foreach (var reward in next.rewards)
                {
                    var item = Object.Instantiate(template, rewardItems, false);
                    item.Find("Text").GetComponent<Text>().text = reward.amount > 1 ? $"{reward.name} +{reward.amount}" : reward.name;
                    item.gameObject.SetActive(true);
                }
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)rewardItems);
        }

        internal bool TryClose()
        {
            if (!host.gameObject.activeInHierarchy)
                return false;
            if (saveRetry.activeInHierarchy)
                return true;
            if (heroes.IsOpen)
                ShowGoals();
            else if (result?.IsOpen == true)
                ConfirmResult();
            else if (close.gameObject.activeInHierarchy)
                close.onClick.Invoke();
            return true;
        }

        internal bool TryConfirm()
        {
            if (!host.gameObject.activeInHierarchy)
                return false;
            if (start.gameObject.activeInHierarchy && start.IsInteractable())
                start.onClick.Invoke();
            else if (heroes.IsOpen)
                heroes.TryConfirm();
            return true;
        }

        internal void Hide()
        {
            ResetPanels();
            host.gameObject.SetActive(false);
        }

        private void ResetPanels()
        {
            root.SetActive(false);
            heroes.Hide();
            picker.SetActive(false);
            dialogue.SetActive(false);
            running.SetActive(false);
            saveRetry.SetActive(false);
            retrySave = null;
            result?.Hide();
            chess?.Hide();
        }

        private void ShowPicker()
        {
            if (career.LadderStartBlock != null || career.HasPendingLadder)
                return;
            ResetPanels();
            picker.SetActive(true);
            heroes.Show(career);
        }

        private void SelectHero(int hero)
        {
            if (career.TrySelectLadderHero(hero, UnityEngine.Random.Range(1, int.MaxValue)))
                ShowOffer();
        }

        private void ShowOffer()
        {
            ResetPanels();
            dialogue.SetActive(true);
            speech.text = "天梯训练进行中……\n" + Offer[(int)career.ActiveLadderAttempt.kind];
            LayoutRebuilder.ForceRebuildLayoutImmediate(choices);
        }

        private void StartBoard(LegacyPlayerCareer.LadderControl control)
        {
            board = career.TryStartLadderBoard(control);
            if (board == null)
                return;
            ResetPanels();
            autoplay = control == LegacyPlayerCareer.LadderControl.Automatic;
            running.SetActive(true);
            automatic.gameObject.SetActive(autoplay);
            saveAutomatic.gameObject.SetActive(autoplay);
            if (autoplay)
                return;
            chess ??= new LegacyCareerChessView(host, font, CompleteBoard);
            chess.SetSaveAction(SaveAndReturn);
            var pieces = board.Capture().Pieces;
            chess.Show(board, "蓝方", "红方", (side, id) => id == 0 ? career.PlayerNickname :
                Positions[pieces.First(piece => piece.Side == side && piece.Participant.MemberId == id).Participant.Position], CompleteBoard);
        }

        private void SaveAndReturn()
        {
            try
            {
                if (!career.TrySaveLadderProgress())
                    return;
                Hide();
                leaveLadder();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                running.SetActive(false);
                chess?.Hide();
                OfferSaveRetry(SaveAndReturn);
            }
        }

        private void UpdateBattle()
        {
            if (autoplay)
                for (int step = 0; step < 256 && !board.IsComplete; step++)
                    if (!board.TryAutoTurn())
                        board.Advance(1f / 60f);
            CompleteBoard();
        }

        private void CompleteBoard()
        {
            try
            {
                if (career.TryRecordLadderResult(board) && career.PendingLadderResult is { } receipt)
                    ShowResult(receipt);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                running.SetActive(false);
                chess?.Hide();
                OfferSaveRetry(CompleteBoard);
            }
        }

        private void ShowResult(LegacyPlayerCareer.LadderReceipt receipt)
        {
            ResetPanels();
            result ??= new LegacyPlayerCareerLadderResultView(host, font, ConfirmResult);
            result.Show(career, receipt);
        }

        private void ConfirmResult()
        {
            try
            {
                if (!career.TryConfirmLadderResult())
                    return;
                if (career.HasPendingSettlementAllocation && SettlementLevelUp != null)
                    SettlementLevelUp();
                else
                    ShowGoals();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                OfferSaveRetry(ConfirmResult);
            }
        }

        private void OfferSaveRetry(Action action)
        {
            retrySave = action;
            saveRetry.transform.SetAsLastSibling();
            saveRetry.SetActive(true);
        }

        private Text TextAt(string path) => content.Find(path).GetComponent<Text>();
    }
}
