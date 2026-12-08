using System;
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
        [SerializeField] private Text title, sender, date;
        [SerializeField] private Image rowBackground;
        [SerializeField] private Color normalColor, selectedColor, unreadTextColor, readTextColor;

        private bool expanded, hasMail;

        private void Awake() => header.onClick.AddListener(() => SetExpanded(!expanded));

        internal void Initialize(string label, Action openMail)
        {
            groupTitle.text = label;
            row.onClick.AddListener(() => openMail());
        }

        internal void Show(bool visible, string dateLabel, string subject = null, string from = null)
        {
            hasMail = visible;
            row.gameObject.SetActive(visible);
            date.text = dateLabel;
            sender.text = from ?? LegacyOpeningLeague.WelcomeLetter.Sender;
            if (subject != null)
                title.text = subject;
            SetExpanded(true);
            StepLayout(true);
        }

        internal void SetReadState(bool read, bool selected)
        {
            title.color = sender.color = date.color = read ? readTextColor : unreadTextColor;
            rowBackground.color = selected ? selectedColor : normalColor;
        }

        internal void SetExpanded(bool value)
        {
            expanded = value;
            arrow.localEulerAngles = new Vector3(0, 0, expanded ? 0 : 90);
        }

        internal float StepLayout(bool immediate)
        {
            var rect = (RectTransform)transform;
            float height = ((RectTransform)header.transform).rect.height;
            if (expanded && hasMail)
                height += ((RectTransform)row.transform).rect.height + 5;
            float next = immediate ? height : Mathf.MoveTowards(rect.sizeDelta.y, height, 100);
            if (rect.sizeDelta.y != next)
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, next);
            return next;
        }
    }
}
