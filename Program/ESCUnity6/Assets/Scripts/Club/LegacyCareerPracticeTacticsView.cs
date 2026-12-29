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
        private readonly Button apply, cancel;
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
            foreach (string item in new[] { "NameBG", "Portrait", "WaitInput" })
                subtitles.Find(item).gameObject.SetActive(false);
            subtitles.Find("Speech").GetComponent<Text>().text = Localize("确定要放弃本次战术调整吗？",
                "Discard these tactical changes?");
            var options = discard.transform.Find("DialogueOptionsGroup/Options");
            options.parent.gameObject.SetActive(true);
            var first = options.Find("Option");
            var second = UnityEngine.Object.Instantiate(first, options, false);
            var yes = LegacyPlayerCareerTrainingShopView.Choice(first, "Discard Career Live Tactics", () => Finish(false));
            var no = LegacyPlayerCareerTrainingShopView.Choice(second, "Keep Editing Career Tactics", () => Ask(false));
            yes.GetComponentInChildren<Text>(true).text = Localize("确定", "Discard");
            no.GetComponentInChildren<Text>(true).text = Localize("取消", "Keep editing");
            LegacyPlayerCareerTrainingShopView.Highlight(yes, true);
            LegacyPlayerCareerTrainingShopView.Highlight(no, false);
            foreach (var graphic in discard.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = graphic == yes.targetGraphic || graphic == no.targetGraphic;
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
            if (!editor.DropdownOpen && !discard.activeSelf)
                Finish(true);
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
