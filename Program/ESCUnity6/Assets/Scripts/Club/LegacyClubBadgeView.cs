using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyClubBadgeView : MonoBehaviour
    {
        [SerializeField] private Image _kuang;
        [SerializeField] private Image _di;
        [SerializeField] private Image _di2;
        [SerializeField] private Image _logo;

        private static readonly Dictionary<string, Sprite> Sprites = new();

        internal void ShowFrame(int frame)
        {
            string key = $"club_icon_frame_{frame}";
            SetLayer(_kuang, key, Color.white);
            SetLayer(_di, key + "_base", _di.color);
        }

        internal void ShowPattern(int frame, int pattern, Color color) =>
            SetLayer(_di2, $"club_icon_frame_{frame}_layer_{pattern}", color);

        internal void ShowLogo(int logo, Color color) =>
            SetLayer(_logo, $"club_icon_logo_{logo}", color);

        internal void ShowBadge(int frame, int pattern, Color background, Color texture, int logo, Color mark)
        {
            _di.color = background;
            ShowFrame(frame);
            ShowPattern(frame, pattern, texture);
            ShowLogo(logo, mark);
        }

        private static void SetLayer(Image image, string key, Color color)
        {
            if (!Sprites.TryGetValue(key, out Sprite sprite))
            {
                sprite = Resources.Load<Sprite>("UI/ClubIcons/" + key);
                if (sprite == null)
                    throw new System.InvalidOperationException($"Missing club badge sprite '{key}'.");
                Sprites.Add(key, sprite);
            }
            image.sprite = sprite;
            image.color = color;
        }
    }
}
