using System;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyLeagueCard : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private Image logo, background;
        [SerializeField] private Text title, date, level, tip;
        [SerializeField] private Color normalColor, selectedColor;

        internal void Bind(string leagueName, Sprite icon, string season, string difficulty, string description, Action select)
        {
            title.text = leagueName;
            logo.sprite = icon;
            date.text = season;
            level.text = difficulty;
            tip.text = description;
            button.onClick.AddListener(() => select());
        }

        internal void SetSelected(bool selected) => background.color = selected ? selectedColor : normalColor;
        internal void Focus() => button.Select();
    }
}
