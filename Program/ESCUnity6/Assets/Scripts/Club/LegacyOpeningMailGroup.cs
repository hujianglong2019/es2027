using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningMailGroup : MonoBehaviour
    {
        [SerializeField] private Button header;
        [SerializeField] private RectTransform arrow;
        [SerializeField] private Text groupTitle;
        [SerializeField] private Button row;
        [SerializeField] private Text title, sender, date, categoryLabel;
        [SerializeField] private Image rowBackground, categoryBar;
        [SerializeField] private Color normalColor, selectedColor, unreadTextColor, readTextColor;
        private static readonly Color PendingColor = new(0.3897059f, 0.24643168f, 0.26235098f, 1f);

        private readonly List<LegacyOpeningMailGroup> rows = new();
        private Action open;
        private Action<LegacyOpeningMailGroup> selectedRow;
        private LegacyOpeningMailGroup dateGroup;
        private bool expanded = true, hasMail, isDateHeader, read, selected, pending;
        private float firstRowY;

        private void Awake()
        {
            header.onClick.AddListener(() => SetExpanded(!expanded));
            FitLabel(title, 14);
            FitLabel(sender, 12);
        }

        internal static void FitLabel(Text label, int minimum)
        {
            label.resizeTextMaxSize = label.fontSize;
            label.resizeTextMinSize = Math.Min(label.fontSize, minimum);
            label.resizeTextForBestFit = true;
        }

        internal string Subject => title.text;
        internal string From { get; private set; }
        internal Sprite SenderPortrait { get; private set; }
        internal string SenderFigure { get; private set; }
        internal bool Read => read;
        internal bool HasMail => hasMail && gameObject.activeSelf;
        internal RectTransform Row => (RectTransform)row.transform;

        internal void Initialize(string label, Action openMail)
        {
            groupTitle.text = label;
            open = openMail;
            row.onClick.AddListener(Open);
        }

        internal void SetCategoryLabel(string label) => groupTitle.text = label;

        internal void Open() => open?.Invoke();

        internal void Show(bool visible, string dateLabel, string subject = null, string from = null, Sprite portrait = null,
            LegacyOpeningLeague.LeagueMember player = null)
        {
            hasMail = visible;
            if (!visible)
                row.gameObject.SetActive(false);
            date.text = dateLabel;
            From = from ?? LegacyOpeningLeague.WelcomeLetter.Sender;
            sender.text = From == LegacyOpeningMailbox.DefaultSecretaryEnglish ? "Huanyue" : From;
            SenderFigure = null;
            if (player != null)
            {
                var identity = player.Draft.PlayerIdentity;
                if (string.IsNullOrEmpty(identity.CustomFigure))
                {
                    SenderFigure = identity.Figure;
                    portrait = LegacyRosterPortraits.ResolveFace(SenderFigure).Head;
                }
                else
                    portrait = LegacyRosterPortraits.ResolvePlayer(identity.CustomFigure);
            }
            SenderPortrait = portrait;
            if (subject != null)
                title.text = subject;
        }

        internal void SetReadState(bool read, bool selected)
        {
            this.read = read;
            this.selected = selected;
            ApplyColors();
            if (!selected)
                return;
            dateGroup?.SetExpanded(true);
            selectedRow?.Invoke(this);
        }

        internal void UseAsDateHeader()
        {
            isDateHeader = true;
            firstRowY = Row.anchoredPosition.y;
            SetExpanded(true);
        }

        internal void ClearRows()
        {
            foreach (var entry in rows)
                entry.row.gameObject.SetActive(false);
            rows.Clear();
        }

        internal void AttachRow(LegacyOpeningMailGroup owner, Color categoryColor, string categoryName, bool requiresReply,
            Action<LegacyOpeningMailGroup> onSelected)
        {
            rows.Add(owner);
            owner.dateGroup = this;
            owner.selectedRow = onSelected;
            owner.pending = requiresReply;
            if (owner.categoryBar != null)
                owner.categoryBar.color = categoryColor;
            if (owner.categoryLabel != null)
            {
                owner.categoryLabel.text = categoryName;
                owner.categoryLabel.gameObject.SetActive(categoryName.Length != 0);
            }
            owner.Row.SetParent(transform, false);
            owner.Row.SetAsLastSibling();
            owner.row.gameObject.SetActive(true);
            owner.ApplyColors();
        }

        internal void SetPending(bool value)
        {
            pending = value;
            ApplyColors();
        }

        private void ApplyColors()
        {
            title.color = sender.color = date.color = read ? readTextColor : unreadTextColor;
            if (categoryLabel != null)
                categoryLabel.color = title.color;
            // The original highlights the open letter after applying reply-required colors.
            rowBackground.color = selected ? selectedColor : pending ? PendingColor : normalColor;
        }

        internal void SetExpanded(bool value)
        {
            if (!isDateHeader && dateGroup != null)
            {
                dateGroup.SetExpanded(value);
                return;
            }
            expanded = value;
            arrow.localEulerAngles = new Vector3(0, 0, expanded ? 0 : 90);
        }

        internal float StepLayout(bool immediate)
        {
            var rect = (RectTransform)transform;
            float height = ((RectTransform)header.transform).rect.height;
            float rowY = firstRowY;
            foreach (var entry in rows)
            {
                var frame = entry.Row;
                frame.anchoredPosition = new Vector2(frame.anchoredPosition.x, rowY);
                float rowSpace = frame.rect.height + 5f;
                rowY -= rowSpace;
                if (expanded)
                    height += rowSpace;
            }
            float next = immediate ? height : Mathf.MoveTowards(rect.sizeDelta.y, height, 100);
            if (rect.sizeDelta.y != next)
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, next);
            return next;
        }
    }
}
