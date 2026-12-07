using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningHomeNav : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private Button button;
        [SerializeField] private Image background, icon, frame;
        [SerializeField] private Text unread;
        [SerializeField] private Color backgroundColor, iconColor, frameColor;
        [SerializeField] private Color selectedBackground, selectedIcon, selectedFrame;
        private bool selected;

        internal void Bind(Sprite sprite, Action open)
        {
            icon.sprite = sprite;
            button.interactable = open != null;
            if (open != null)
                button.onClick.AddListener(() => open());
            SetSelected(false);
            SetUnreadCount(0);
        }

        internal void SetSelected(bool value)
        {
            selected = value;
            background.color = value ? selectedBackground : backgroundColor;
            icon.color = value ? selectedIcon : iconColor;
            frame.color = value ? selectedFrame : frameColor;
        }

        internal void SetUnreadCount(int count)
        {
            unread.transform.parent.gameObject.SetActive(count > 0);
            unread.text = count.ToString(CultureInfo.InvariantCulture);
        }

        public void OnPointerEnter(PointerEventData _)
        {
            if (!selected && button.IsInteractable())
                icon.color = selectedIcon;
        }

        public void OnPointerExit(PointerEventData _)
        {
            if (!selected)
                icon.color = iconColor;
        }
    }
}
