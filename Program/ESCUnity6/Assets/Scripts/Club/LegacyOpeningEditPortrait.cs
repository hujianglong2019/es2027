using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    [RequireComponent(typeof(Button))]
    public sealed class LegacyOpeningEditPortrait : MonoBehaviour
    {
        [SerializeField] private Image portrait;
        [SerializeField] private GameObject selected;

        internal RectTransform Rect => (RectTransform)transform;

        internal void Bind(UnityAction click) => GetComponent<Button>().onClick.AddListener(click);

        internal void Show(Sprite sprite)
        {
            portrait.sprite = sprite;
            SetSelected(false);
        }

        internal void SetSelected(bool value) => selected.SetActive(value);
    }

    internal sealed class LegacyOpeningPortraitGrid
    {
        private readonly LegacyOpeningEditPortrait[] choices;
        private readonly RectTransform[] rows;
        private readonly ScrollRect scroll;
        private readonly int columns;
        private readonly float rowStep;
        private string[] filenames;
        private int selected = -1;

        internal LegacyOpeningPortraitGrid(ScrollRect scroll, RectTransform rowTemplate, int columns, float columnStep,
            float rowGap, int capacity, Action<string> onSelect)
        {
            this.scroll = scroll;
            this.columns = columns;
            rowStep = rowTemplate.rect.height + rowGap;
            choices = new LegacyOpeningEditPortrait[capacity];
            rows = new RectTransform[(choices.Length + columns - 1) / columns];
            for (int row = 0; row < rows.Length; row++)
            {
                var rowRect = rows[row] = UnityEngine.Object.Instantiate(rowTemplate, scroll.content, false);
                rowRect.anchorMin = rowRect.anchorMax = rowRect.pivot = new Vector2(0, 1);
                rowRect.anchoredPosition = new Vector2(0, -row * rowStep);
                var template = rowRect.GetComponentInChildren<LegacyOpeningEditPortrait>(true);
                Vector2 start = template.Rect.anchoredPosition;
                for (int column = 0; column < columns && row * columns + column < choices.Length; column++)
                {
                    int index = row * columns + column;
                    var choice = column == 0 ? template : UnityEngine.Object.Instantiate(template, rowRect, false);
                    choice.Rect.anchoredPosition = start + Vector2.right * (column * columnStep);
                    choices[index] = choice;
                    choice.Bind(() =>
                    {
                        if (selected >= 0)
                            choices[selected].SetSelected(false);
                        selected = index;
                        choice.SetSelected(true);
                        onSelect(filenames[index]);
                    });
                }
            }
        }

        internal void Highlight(string filename)
        {
            if (selected >= 0)
                choices[selected].SetSelected(false);
            selected = Array.IndexOf(filenames, filename);
            if (selected >= 0)
                choices[selected].SetSelected(true);
        }

        internal void Show(string[] filenames, Func<string, Sprite> resolve)
        {
            this.filenames = filenames;
            selected = -1;
            int rowCount = (filenames.Length + columns - 1) / columns;
            for (int i = 0; i < rows.Length; i++)
                rows[i].gameObject.SetActive(i < rowCount);
            for (int i = 0; i < choices.Length; i++)
            {
                bool show = i < filenames.Length;
                choices[i].gameObject.SetActive(show);
                if (show)
                    choices[i].Show(resolve(filenames[i]));
            }
            scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, rowCount * rowStep);
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1;
        }
    }
}
