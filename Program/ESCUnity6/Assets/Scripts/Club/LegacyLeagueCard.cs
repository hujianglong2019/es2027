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

        internal void Bind(Sprite icon, Action select)
        {
            logo.sprite = icon;
            button.onClick.AddListener(() => select());
        }

        internal void ShowLabels(string leagueName, string season, string difficulty, string description)
        {
            title.text = leagueName;
            date.text = season;
            level.text = difficulty;
            tip.text = description;
        }

        internal void SetSelected(bool selected) => background.color = selected ? selectedColor : normalColor;
        internal void Focus() => button.Select();
    }
}
