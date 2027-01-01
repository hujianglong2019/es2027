using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using TMPro;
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
        [SerializeField] private TMP_Text _textMeshName;
        [SerializeField] private Text _name;

        internal Graphic ClubNameLabel => _textMeshName != null ? _textMeshName : _name;

        internal const int TeamBadgeCount = 13;
        private static readonly Dictionary<string, Sprite> Sprites = new();

        // UITeamEdit stores the original ClubData PNG basename, not a generated shape code.
        internal static bool IsTeamBadge(string value) =>
            value != null && value.EndsWith(".png", StringComparison.Ordinal) &&
            int.TryParse(value[..^4], NumberStyles.None, CultureInfo.InvariantCulture, out int id) &&
            id is >= 1 and <= TeamBadgeCount && value == id.ToString(CultureInfo.InvariantCulture) + ".png";

        internal static bool IsCustomBadge(string name) =>
            !IsTeamBadge(name) && LegacyImportedArtwork.IsPngName(name);

        internal static bool IsBadgeFigure(string value)
        {
            if (IsTeamBadge(value) || IsCustomBadge(value))
                return true;
            var parts = value?.Split('_');
            return parts?.Length == 6 && Array.TrueForAll(parts, part =>
                int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out _));
        }

        internal static Sprite TeamBadge(string value)
        {
            if (!IsTeamBadge(value))
                throw new InvalidDataException("Unknown club badge.");
            if (!Sprites.TryGetValue(value, out var sprite))
            {
                sprite = Resources.Load<Sprite>("UI/Club/TeamBadges/" + value[..^4]);
                if (sprite == null)
                    throw new InvalidOperationException($"Missing original club badge {value}.");
                Sprites.Add(value, sprite);
            }
            return sprite;
        }

        internal static LegacyClubBadgeView BindOriginal(Transform root)
        {
            if (!root.TryGetComponent(out LegacyClubBadgeView badge))
                badge = root.gameObject.AddComponent<LegacyClubBadgeView>();
            badge._di = root.GetComponent<Image>();
            badge._kuang = root.Find("kuang").GetComponent<Image>();
            badge._di2 = root.Find("di2").GetComponent<Image>();
            badge._logo = root.Find("logo").GetComponent<Image>();
            var label = root.Find("name") ?? root.Find("Name");
            badge._name = label == null ? null : label.GetComponent<Text>();
            return badge;
        }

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

        internal void ShowNamedBadge(string clubName, string figure, Color[] palette)
        {
            ShowName(clubName);
            ShowFigure(figure, palette);
        }

        internal void ShowFlatBadge(string clubName, Sprite sprite)
        {
            SetFlatBadge(sprite);
            if (_textMeshName != null || _name != null)
                ShowName(clubName);
        }

        private void SetFlatBadge(Sprite sprite)
        {
            _kuang.gameObject.SetActive(false);
            _di2.gameObject.SetActive(false);
            _logo.gameObject.SetActive(false);
            _di.gameObject.SetActive(true);
            _di.color = Color.white;
            _di.sprite = sprite;
        }

        // UIClubIcon.ShowCompetitionLogo uses a black backing behind the unresolved team.
        internal void ShowUnknownClub(Sprite question)
        {
            _kuang.gameObject.SetActive(false);
            _di2.gameObject.SetActive(false);
            _di.gameObject.SetActive(true);
            _di.sprite = null;
            _di.color = Color.black;
            _logo.gameObject.SetActive(true);
            _logo.color = Color.white;
            _logo.sprite = question;
        }

        internal void ShowFigure(string figure, Color[] palette)
        {
            if (IsTeamBadge(figure))
            {
                SetFlatBadge(TeamBadge(figure));
                return;
            }
            if (IsCustomBadge(figure))
            {
                if (LegacyImportedArtwork.Badge(figure) is { } custom)
                {
                    SetFlatBadge(custom);
                    return;
                }
                // Keep the original basename in the slot. The owner can restore the image
                // later without recreating the club or importing the copy a second time.
                figure = "1_1_1_1_1_1";
            }
            _kuang.gameObject.SetActive(true);
            _di2.gameObject.SetActive(true);
            _logo.gameObject.SetActive(true);
            string[] parts = figure.Split('_');
            var values = new int[6];
            if (parts.Length != values.Length)
                throw new InvalidDataException($"Invalid legacy club badge '{figure}'.");
            for (int i = 0; i < values.Length; i++)
                if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out values[i]))
                    throw new InvalidDataException($"Invalid legacy club badge '{figure}'.");
            if (values[2] >= palette.Length || values[3] >= palette.Length || values[5] >= palette.Length)
                throw new ArgumentOutOfRangeException(nameof(figure), figure, "Legacy club badge colors are outside the palette.");
            ShowBadge(values[0], values[1], palette[values[2]], palette[values[3]], values[4], palette[values[5]]);
        }

        private void ShowName(string clubName)
        {
            if (_textMeshName == null && _name == null)
                throw new InvalidOperationException("The legacy club badge has no club name label.");
            if (_textMeshName != null)
            {
                _textMeshName.richText = false;
                _textMeshName.text = clubName;
            }
            if (_name != null)
            {
                _name.supportRichText = false;
                _name.text = clubName;
            }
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
