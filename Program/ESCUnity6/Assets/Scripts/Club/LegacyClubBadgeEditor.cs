using System;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace ESportsClub.Club
{
    public sealed class LegacyClubBadgeEditor : MonoBehaviour
    {
        [SerializeField] private Button _btnRandom;
        [SerializeField] private LegacyClubBadgeView _clubIcon;
        [SerializeField] private Toggle _shape;
        [SerializeField] private Toggle _texture;
        [SerializeField] private Toggle _icon;
        [SerializeField] private Button _btnLastIcons;
        [SerializeField] private Button _btnNextIcons;
        [SerializeField] private RectTransform _color1Group;
        [SerializeField] private RectTransform _color2Group;
        [SerializeField] private RectTransform _color3Group;

        private const int PageSize = 10;
        private const int Columns = 17;
        private const int Rows = 4;
        private LegacyCreateClubConfig config;
        private Toggle[] shapes, patterns, logos;
        private readonly Toggle[][] palettes = new Toggle[3][];
        private readonly int[] colors = new int[3];
        private int frame, pattern, logo, page;

        public string Figure => FormattableString.Invariant($"{frame}_{pattern}_{colors[0]}_{colors[1]}_{logo}_{colors[2]}");

        internal void Initialize(LegacyCreateClubConfig data)
        {
            config = data;
            if (config.Colors.Length != Rows * Columns)
                throw new InvalidOperationException("The legacy badge palette must be 17 columns by 4 rows.");

            shapes = BuildChoices(_shape, config.ShapeCount, 5, (toggle, i) =>
            {
                Badge(toggle).ShowFrame(i + 1);
                toggle.onValueChanged.AddListener(on =>
                {
                    if (!on) return;
                    frame = i + 1;
                    RefreshPatterns();
                    Render();
                });
            });
            patterns = BuildChoices(_texture, config.PatternCount, 0, (toggle, i) =>
                toggle.onValueChanged.AddListener(on =>
                {
                    if (!on) return;
                    pattern = i + 1;
                    Render();
                }));
            logos = BuildChoices(_icon, PageSize, 0, (toggle, i) =>
                toggle.onValueChanged.AddListener(on =>
                {
                    if (!on) return;
                    logo = page * PageSize + i + 1;
                    Render();
                }));

            BuildPalette(_color1Group, 0);
            BuildPalette(_color2Group, 1);
            BuildPalette(_color3Group, 2);
            _btnRandom.onClick.AddListener(Randomize);
            _btnLastIcons.onClick.AddListener(() => ChangePage(page - 1));
            _btnNextIcons.onClick.AddListener(() => ChangePage(page + 1));
            ResetBadge();
        }

        internal void ResetBadge()
        {
            page = 0;
            Randomize();
        }

        private void Randomize()
        {
            frame = Random.Range(1, shapes.Length + 1);
            pattern = Random.Range(1, patterns.Length + 1);
            int first = page * PageSize;
            logo = Random.Range(first + 1, Math.Min(first + PageSize, config.LogoCount) + 1);
            for (int i = 0; i < colors.Length; i++)
            {
                colors[i] = Random.Range(0, config.Colors.Length);
                palettes[i][colors[i]].SetIsOnWithoutNotify(true);
            }
            shapes[frame - 1].SetIsOnWithoutNotify(true);
            patterns[pattern - 1].SetIsOnWithoutNotify(true);
            RefreshPatterns();
            RefreshLogos();
            Render();
        }

        private void ChangePage(int next)
        {
            if (next < 0 || next * PageSize >= config.LogoCount)
                return;
            page = next;
            logo = page * PageSize + 1;
            RefreshLogos();
            Render();
        }

        private void RefreshLogos()
        {
            for (int i = 0; i < logos.Length; i++)
            {
                int index = page * PageSize + i + 1;
                bool visible = index <= config.LogoCount;
                logos[i].gameObject.SetActive(visible);
                if (visible)
                    Badge(logos[i]).ShowLogo(index, Color.white);
            }
            logos[(logo - 1) % PageSize].SetIsOnWithoutNotify(true);
            _btnLastIcons.interactable = page > 0;
            _btnNextIcons.interactable = (page + 1) * PageSize < config.LogoCount;
        }

        private void RefreshPatterns()
        {
            for (int i = 0; i < patterns.Length; i++)
                Badge(patterns[i]).ShowPattern(frame, i + 1, Color.white);
        }

        private void Render() =>
            _clubIcon.ShowBadge(frame, pattern, config.Colors[colors[0]], config.Colors[colors[1]], logo, config.Colors[colors[2]]);

        private void BuildPalette(RectTransform group, int layer)
        {
            var first = (RectTransform)group.GetChild(0);
            if (first.childCount != Rows)
                throw new InvalidOperationException($"Unexpected row count in {group.name}.");
            var swatches = new Toggle[config.Colors.Length];
            palettes[layer] = swatches;
            for (int column = 0; column < Columns; column++)
            {
                RectTransform panel = column == 0 ? first : Instantiate(first, group, false);
                panel.anchoredPosition = first.anchoredPosition + Vector2.right * ((first.sizeDelta.x + 4) * column);
                for (int row = 0; row < Rows; row++)
                {
                    // The original figure stores row-major indices; the prefab templates are columns.
                    int index = row * Columns + column;
                    Transform swatch = panel.GetChild(row);
                    swatch.GetChild(0).GetComponent<Image>().color = config.Colors[index];
                    Toggle toggle = swatch.GetComponent<Toggle>();
                    swatch.gameObject.SetActive(true);
                    toggle.SetIsOnWithoutNotify(false);
                    swatches[index] = toggle;
                    toggle.onValueChanged.AddListener(on =>
                    {
                        if (!on) return;
                        colors[layer] = index;
                        Render();
                    });
                }
            }
        }

        private static Toggle[] BuildChoices(Toggle template, int count, float gap, Action<Toggle, int> bind)
        {
            var source = (RectTransform)template.transform;
            var choices = new Toggle[count];
            template.gameObject.SetActive(false);
            for (int i = 0; i < count; i++)
            {
                Toggle toggle = Instantiate(template, source.parent, false);
                ((RectTransform)toggle.transform).anchoredPosition =
                    source.anchoredPosition + Vector2.right * ((source.sizeDelta.x + gap) * i);
                toggle.gameObject.SetActive(true);
                toggle.SetIsOnWithoutNotify(false);
                bind(toggle, i);
                choices[i] = toggle;
            }
            return choices;
        }

        private static LegacyClubBadgeView Badge(Toggle toggle) =>
            toggle.GetComponentInChildren<LegacyClubBadgeView>(true);
    }
}
