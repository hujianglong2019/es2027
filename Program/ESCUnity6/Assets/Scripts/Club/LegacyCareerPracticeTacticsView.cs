using System;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Tactic = ESportsClub.Club.LegacyPlayerCareer.PracticeTactic;

namespace ESportsClub.Club
{
    internal sealed class LegacyCareerPracticeTacticsView
    {
        private readonly LegacyCareerPracticeMatch match;
        private readonly Action closed;
        private readonly GameObject root, discard;
        private readonly Button apply, cancel, advance, yes, no;
        private readonly Text speech;
        private readonly AudioSource cue;
        private readonly GameObject arrow;
        private readonly CanvasGroup choices;
        private string question;
        private float elapsed;
        private readonly CanvasGroup settings;
        private readonly LegacyPlayerCareerPreparationView.TacticEditor editor;
        private int[] plan, lanes;

        internal LegacyCareerPracticeTacticsView(Transform parent, Font font, LegacyCareerPracticeMatch match, Action closed)
        {
            this.match = match;
            this.closed = closed;
            root = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Practice/live_tactics", parent,
                "Career Live Tactics", font);
            var content = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Practice/tactics", root.transform,
                "Career Live Settings", font);
            content.SetActive(true);
            settings = content.GetComponent<CanvasGroup>() ?? content.AddComponent<CanvasGroup>();
            editor = new LegacyPlayerCareerPreparationView.TacticEditor(content.transform, Change, Assign);
            apply = Bind("Button_OK", "Apply Career Live Tactics", Localize("确定", "Confirm"), () => Finish(true));
            cancel = Bind("Button_Cancel", "Cancel Career Live Tactics", Localize("取消", "Cancel"), () => Ask(true));

            discard = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/FreeTime/store_dialogue", root.transform,
                "Discard Career Tactics Dialogue", font);
            var subtitles = discard.transform.Find("SubtitlesGroup");
            subtitles.gameObject.SetActive(true);
            subtitles.Find("NameBG").gameObject.SetActive(false);
            subtitles.Find("Portrait").gameObject.SetActive(false);
            speech = subtitles.Find("Speech").GetComponent<Text>();
            arrow = subtitles.Find("WaitInput").gameObject;
            var options = discard.transform.Find("DialogueOptionsGroup/Options");
            choices = options.parent.GetComponent<CanvasGroup>() ?? options.parent.gameObject.AddComponent<CanvasGroup>();
            var first = options.Find("Option");
            var second = UnityEngine.Object.Instantiate(first, options, false);
            yes = LegacyPlayerCareerTrainingShopView.Choice(first, "Discard Career Live Tactics", () => Finish(false));
            no = LegacyPlayerCareerTrainingShopView.Choice(second, "Keep Editing Career Tactics", () => Ask(false));
            yes.GetComponentInChildren<Text>(true).text = Localize("放弃调整", "Discard changes");
            no.GetComponentInChildren<Text>(true).text = Localize("继续编辑", "Keep editing");
            foreach (var graphic in discard.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = graphic == yes.targetGraphic || graphic == no.targetGraphic;
            var input = LegacyOpeningScheduleView.Rect("Advance Career Tactic Question", discard.transform,
                Vector2.zero, Vector2.one);
            var area = input.gameObject.AddComponent<Image>();
            area.color = Color.clear;
            area.canvasRenderer.cullTransparentMesh = false;
            advance = input.gameObject.AddComponent<Button>();
            advance.targetGraphic = area;
            advance.navigation = new Navigation { mode = Navigation.Mode.None };
            advance.onClick.AddListener(NextQuestion);
            cue = discard.AddComponent<AudioSource>();
            cue.playOnAwake = false;
            cue.clip = Resources.Load<AudioClip>("PlayerCareer/FreeTime/UI_字幕出现");
            root.SetActive(false);

            Button Bind(string path, string name, string label, Action action)
            {
                var button = root.transform.Find(path).GetComponent<Button>();
                button.name = name;
                button.transform.SetAsLastSibling();
                var caption = button.transform.Find("Text").GetComponent<Text>();
                caption.text = label;
                caption.resizeTextForBestFit = true;
                caption.resizeTextMinSize = 14;
                caption.resizeTextMaxSize = 25;
                button.onClick.AddListener(() => action());
                return button;
            }
        }

        internal void Show()
        {
            if (!match.TryOpenTactics())
                return;
            plan = match.Instructions.ToArray();
            lanes = match.LaneAssignments.ToArray();
            editor.Render(plan, lanes);
            root.transform.SetAsLastSibling();
            root.SetActive(true);
            Ask(false);
            LegacyOpeningModalBackdrop.Show(root.transform, .94f);
        }

        private bool Change(Tactic field, int value)
        {
            if (plan[(int)field] == value)
                return false;
            plan[(int)field] = value;
            editor.Render(plan, lanes);
            return true;
        }

        private bool Assign(int slot, int lane)
        {
            if (lanes[slot] == lane)
                return false;
            lanes[slot] = lane;
            editor.Render(plan, lanes);
            return true;
        }

        private void Ask(bool visible)
        {
            apply.gameObject.SetActive(!visible);
            cancel.gameObject.SetActive(!visible);
            settings.interactable = !visible;
            discard.SetActive(visible);
            if (!visible)
                return;

            question = Localize("要放弃本次战术调整吗？放弃后，比赛将沿用原战术。",
                "Discard your changes and resume the match with the previous tactics?");
            elapsed = 0;
            speech.text = "";
            arrow.SetActive(false);
            choices.gameObject.SetActive(false);
            advance.gameObject.SetActive(true);
            cue.volume = LegacyTitleSettingsView.EffectVolume;
            cue.Play();
        }

        // UICareerDialogueCustomItem separates the subtitle, the input prompt and the choice list.
        internal void Advance(float delta)
        {
            if (!match.TacticsOpen || !discard.activeSelf)
                return;
            if (choices.gameObject.activeSelf)
            {
                choices.alpha = Mathf.Min(1, choices.alpha + delta * 2f);
                return;
            }
            if (Input.GetKeyDown(KeyCode.Space))
            {
                NextQuestion();
                return;
            }
            if (arrow.activeSelf)
                return;
            elapsed += delta;
            int count = Mathf.Min(question.Length, Mathf.FloorToInt(elapsed / .05f));
            if (count != speech.text.Length)
                speech.text = question.Substring(0, count);
            if (count == question.Length)
                arrow.SetActive(true);
        }

        private void NextQuestion()
        {
            if (!arrow.activeSelf)
            {
                speech.text = question;
                arrow.SetActive(true);
                return;
            }
            arrow.SetActive(false);
            advance.gameObject.SetActive(false);
            LegacyPlayerCareerTrainingShopView.Highlight(yes, false);
            LegacyPlayerCareerTrainingShopView.Highlight(no, false);
            choices.alpha = 0;
            choices.gameObject.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)choices.transform);
        }

        internal bool TryBack()
        {
            if (!match.TacticsOpen)
                return false;
            if (!editor.DropdownOpen)
                Ask(!discard.activeSelf);
            return true;
        }

        internal bool TryConfirm()
        {
            if (!match.TacticsOpen)
                return false;
            if (editor.DropdownOpen)
                return true;
            if (!discard.activeSelf)
                Finish(true);
            else if (advance.gameObject.activeSelf)
                NextQuestion();
            return true;
        }

        private void Finish(bool confirm)
        {
            bool changed = confirm && (!plan.SequenceEqual(match.Instructions) || !lanes.SequenceEqual(match.LaneAssignments));
            if (changed)
                plan[(int)Tactic.LaneMask] = LegacyPlayerCareer.LaneMask(lanes);
            if (!match.CloseTactics(changed ? plan : null, changed ? lanes : null))
                return;
            root.SetActive(false);
            closed();
        }
    }
}
