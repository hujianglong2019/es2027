using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningSocialPanel;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyOpeningTrainingView;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningResearchForm
    {
        private readonly ScrollRect scroll;
        private readonly RectTransform[] rows;
        private readonly bool[] folded;
        private readonly Text[] titles;
        private readonly int[] heights;
        private readonly RectTransform[] arrows;
        internal readonly RectTransform View;
        internal readonly Button Confirm, Cancel;
        internal readonly Text Note;
        internal readonly List<RectTransform> Players = new();

        internal static void Dismiss(GameObject target)
        {
            if (target == null)
                return;
            target.SetActive(false);
            target.name = "Closed research overlay";
            UnityEngine.Object.Destroy(target);
        }

        internal static GameObject ConfirmAction(RectTransform root, Font font, string game,
            string memberName, string projectName, string action, string warning, Action submit)
        {
            var dialog = LegacyOpeningCareerMenu.Instantiate("Title/dialog", root,
                game + " Research Confirmation", font);
            var shade = dialog.GetComponent<Image>();
            shade.enabled = true;
            shade.raycastTarget = true;
            shade.color = new Color(0, 0, 0, .24f);
            LegacyOpeningModalBackdrop.Show(dialog.transform, .56f);
            var box = (RectTransform)dialog.transform.Find("Animation");
            var size = root.rect.size;
            if (size.x > 0 && size.y > 0)
                box.localScale = Vector3.one * Mathf.Min(1f, size.x / box.rect.width, size.y / box.rect.height);
            void Set(string path, string value)
            {
                var label = box.Find(path).GetComponent<Text>();
                label.supportRichText = false;
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 13;
                label.resizeTextMaxSize = label.fontSize;
                label.text = value;
            }
            Set("title", memberName);
            Set("content", projectName + "\n" + warning);
            Set("btn/btnCancel/Text", Localize("取消", "Cancel"));
            Set("btn/btnConfirm/Text", action);
            LegacyOpeningCareerMenu.Bind(box, "btn/btnCancel", "Cancel " + game + " Research Action", () => Dismiss(dialog));
            LegacyOpeningCareerMenu.Bind(box, "btn/btnConfirm", "Confirm " + game + " Research Action", () =>
            {
                if (!dialog.activeInHierarchy)
                    return;
                Dismiss(dialog);
                submit();
            });
            return dialog;
        }

        // A project opened from the timeline should retain the same player, target, coach and progress.
        internal static RectTransform ProjectCard(Transform template, Transform parent, string name)
        {
            var card = (RectTransform)UnityEngine.Object.Instantiate(template.Find("Doing"), parent, false);
            card.name = name;
            card.anchorMin = card.anchorMax = card.pivot = Vector2.up;
            card.sizeDelta = new Vector2(300, 165);
            foreach (var button in card.GetComponentsInChildren<Button>(true))
                button.enabled = false;
            foreach (var graphic in card.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            card.gameObject.SetActive(false);
            return card;
        }

        internal static void ActionStyle(Button button, bool primary)
        {
            var template = Resources.Load<GameObject>("UI/Club/moba_skill_forget").transform
                .Find(primary ? "Btn/btnConfirm" : "Btn/btnCancel");
            button.image.color = template.GetComponent<Image>().color;
            var label = button.GetComponentInChildren<Text>(true);
            label.color = template.GetComponentInChildren<Text>(true).color;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 13;
            label.resizeTextMaxSize = 21;
        }

        internal LegacyOpeningResearchForm(RectTransform parent, Font font, string asset, string prefix, string[] names,
            Action submit, Action cancel)
        {
            View = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/" + asset, parent, prefix, font).transform;
            scroll = View.Find("Scroll View").GetComponent<ScrollRect>();
            Confirm = Wire(View.Find("Btn/btnConfirm"), prefix + " Accept", submit);
            Cancel = Wire(View.Find("Btn/btnCancel"), prefix + " Cancel", cancel);
            Note = Label(prefix + " Note", View, font, "", 19,
                new Vector2(.02f, .006f), new Vector2(.53f, .062f), TextAnchor.MiddleLeft);
            rows = names.Select(name => (RectTransform)scroll.content.Find(name)).ToArray();
            folded = new bool[rows.Length];
            heights = rows.Select(row => Mathf.RoundToInt(row.sizeDelta.y)).ToArray();
            arrows = new RectTransform[rows.Length];
            titles = new Text[rows.Length];
            for (int i = 0; i < rows.Length; i++)
            {
                int row = i;
                var title = rows[i].Find("Title") ?? rows[i].Find("TitleBG") ?? rows[i].Find("TitleBg");
                titles[i] = title.GetComponent<Text>() ?? title.Find("Title").GetComponent<Text>();
                var button = title.Find("Button");
                arrows[i] = (RectTransform)button.GetChild(0);
                Wire(button, prefix + " Fold " + names[i], () =>
                {
                    folded[row] = !folded[row];
                    Arrange();
                });
            }
            View.gameObject.SetActive(false);
        }

        internal RectTransform this[int index] => rows[index];

        internal void Begin(string title, params string[] labels)
        {
            View.gameObject.SetActive(true);
            View.SetAsLastSibling();
            CopyText(View, "UICenter/Title/Text", title, false);
            CopyText(Cancel.transform, "Text", Localize("取消", "Cancel"));
            CopyText(Confirm.transform, "Text", Localize("确定", "Confirm"));
            for (int i = 0; i < rows.Length; i++)
                SetValue(titles[i], labels[i]);
            Array.Clear(folded, 0, folded.Length);
            Note.color = Color.white;
            SetValue(Note, "");
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1;
        }

        internal void ShowPlayers(Member[] entries, int picked, Action<int> choose, Func<Member, bool> busy)
        {
            var list = rows[0].Find("Row1");
            while (Players.Count < entries.Length)
            {
                int index = Players.Count;
                var card = index == 0 ? (RectTransform)list.Find("Member1") :
                    Clone(Players[0], list, View.name + " Player " + index);
                if (list.GetComponent<GridLayoutGroup>() == null)
                    card.anchoredPosition = new Vector2(33 + 100 * (index % 10), -62 - 131 * (index / 10));
                Players.Add(card);
            }
            for (int i = 0; i < Players.Count; i++)
            {
                var card = Players[i];
                card.gameObject.SetActive(i < entries.Length);
                if (i >= entries.Length)
                    continue;
                int index = i;
                var member = entries[i];
                Wire(card, View.name + " Player " + i, () => choose(index));
                LegacyOpeningFpsTacticManagerView.BindPortrait(card, member);
                CopyText(card, "head/nickname", LegacyOpeningCommunicationView.MemberName(member));
                card.Find("select").gameObject.SetActive(i == picked);
                bool running = busy != null && busy(member);
                card.Find("busy")?.gameObject.SetActive(running);
                if (running)
                    CopyText(card, "busy/Text", Localize("研发中", "Busy"));
                card.Find("waring")?.gameObject.SetActive(false);
                card.Find("other")?.gameObject.SetActive(false);
            }
            rows[0].Find("Warning1")?.gameObject.SetActive(false);
            var grid = list.GetComponent<GridLayoutGroup>();
            heights[0] = grid == null ? 182 + Math.Max(0, (entries.Length - 1) / 10) * 131 :
                Math.Max(176, GridHeight(list, entries.Length));
            Arrange();
        }

        internal static int GridHeight(Transform row, int count)
        {
            var grid = row.GetComponent<GridLayoutGroup>();
            int columns = grid.constraint == GridLayoutGroup.Constraint.FixedColumnCount ? grid.constraintCount :
                Mathf.Max(1, Mathf.FloorToInt((((RectTransform)row).sizeDelta.x - grid.padding.horizontal + grid.spacing.x + .001f)
                    / (grid.cellSize.x + grid.spacing.x)));
            int n = (count + columns - 1) / columns;
            return 38 + grid.padding.vertical + Mathf.CeilToInt(n * grid.cellSize.y + Mathf.Max(0, n - 1) * grid.spacing.y);
        }

        internal void SetRowHeight(int row, int size)
        {
            heights[row] = size;
            Arrange();
        }

        internal void SetRows(params int[] sizes)
        {
            for (int i = 0; i < sizes.Length; i++)
                heights[i + 1] = sizes[i];
            Arrange();
        }

        private void Arrange()
        {
            int top = 0;
            for (int i = 0; i < rows.Length; i++)
            {
                var rect = rows[i];
                rect.gameObject.SetActive(heights[i] > 0);
                if (heights[i] == 0)
                    continue;
                int height = folded[i] ? 39 : heights[i];
                rect.anchoredPosition = new Vector2(0, -top);
                SetHeight(rect, height);
                arrows[i].localEulerAngles = new Vector3(0, 0, folded[i] ? 0 : -90);
                top += height;
            }
            SetHeight(scroll.content, top);
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition);
        }
    }
}
