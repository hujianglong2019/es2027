using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyLeagueSelectionView : MonoBehaviour
    {
        [Serializable]
        private struct Label
        {
            public string key, text;
        }

        [Serializable]
        private sealed class LabelTable
        {
            public Label[] entries;
        }

        [SerializeField] private LegacyLeagueCard itemTemplate;
        [SerializeField] private ScrollRect leagues;
        [SerializeField] private Text title, championPrize, description;
        [SerializeField] private LegacyClubBadgeView[] clubBadges;
        [SerializeField] private RectTransform totalWidth;
        [SerializeField] private RectTransform[] roleWidths;
        [SerializeField] private GameObject heroInfo;
        [SerializeField] private float maxWidth;
        [SerializeField] private Button back, next;

        private Action refreshCaptions;
        private Dictionary<string, string> labels;
        private Dictionary<string, Sprite> logos;
        private LegacyLeagueCard[] cards;
        private LegacyOpeningLeague league;
        private Color[] badgePalette;

        public event Action Back;
        public event Action<int> Confirmed;
        public int SelectedLeagueId { get; private set; }
        internal string SelectedLeagueName => title.text;

        private void Awake()
        {
            back.onClick.AddListener(() => Back?.Invoke());
            next.onClick.AddListener(() =>
            {
                if (next.interactable)
                    Confirmed?.Invoke(SelectedLeagueId);
            });
        }

        internal void Show(LegacyOpeningLeague state, Color[] colors)
        {
            if (state == null)
                throw new ArgumentNullException(nameof(state));
            if (cards != null && league.SupportedLeagueId != state.SupportedLeagueId)
            {
                foreach (var card in cards)
                {
                    card.gameObject.SetActive(false);
                    Destroy(card.gameObject);
                }
                cards = null;
            }
            refreshCaptions ??= LegacyTitleGameSettings.BindCaptions(gameObject);
            refreshCaptions();
            league = state;
            badgePalette = colors ?? throw new ArgumentNullException(nameof(colors));
            if (cards == null)
                CreateCards();
            for (int i = 0; i < cards.Length; i++)
            {
                var option = league.LeagueOptions[i];
                string difficulty = option.Level switch
                {
                    2 => "SIMPLE",
                    3 => "NORMAL",
                    4 => "HARD",
                    _ => throw new InvalidDataException($"Unsupported league level {option.Level}.")
                };
                const string key = "STRINGS.UI.LEAGUESELECT.";
                cards[i].ShowLabels(option.DisplayName, SeasonLabel(option),
                    Copy(key + "LEVEL_" + difficulty), Copy(key + "TIP_" + difficulty));
            }
            int index = 0;
            for (int i = 0; i < league.LeagueOptions.Count; i++)
                if (league.LeagueOptions[i].Id == SelectedLeagueId)
                {
                    index = i;
                    break;
                }
            Select(index);
            cards[index].Focus();
        }

        private string Copy(string key) => LegacyMobaEnglish.Resolve(key, labels[key]);

        internal static string LeagueRule(string key, string original)
        {
            if (key == "STRINGS.CONFIG.LEAGUE.RULE_LEAGUE1" && !LegacyTitleGameSettings.English)
                return "每年分春季赛和夏季赛。各赛季先打常规赛，再按排名决定升降级。\n" +
                    "有上级联赛时，第一名直接升级，第二名与上级联赛倒数第二名争夺席位。\n" +
                    "有下级联赛时，最后一名直接降级，倒数第二名参加保级附加赛。";
            return LegacyMobaEnglish.Resolve(key, original);
        }

        internal static Dictionary<string, string> LoadLeagueLabels()
        {
            const string labelPath = "Configuration/LegacyOpening/league_selection_labels";
            TextAsset text = Resources.Load<TextAsset>(labelPath) ??
                throw new FileNotFoundException($"Missing original league selection labels '{labelPath}'.");
            return JsonUtility.FromJson<LabelTable>(text.text).entries.ToDictionary(entry => entry.key, entry => entry.text);
        }

        private void CreateCards()
        {
            labels = LoadLeagueLabels();
            logos = Resources.LoadAll<Sprite>("UI/league_logos").ToDictionary(sprite => sprite.name);
            cards = new LegacyLeagueCard[league.LeagueOptions.Count];
            var size = ((RectTransform)itemTemplate.transform).sizeDelta;
            for (int i = 0; i < cards.Length; i++)
            {
                var option = league.LeagueOptions[i];
                var card = Instantiate(itemTemplate, leagues.content);
                var rect = (RectTransform)card.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
                rect.anchoredPosition = new Vector2(0, -size.y * i);
                int index = i;
                card.Bind(logos[option.Icon], () => Select(index));
                card.name = option.Abbreviation;
                card.gameObject.SetActive(true);
                cards[i] = card;
            }
            leagues.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, size.y * cards.Length);
            leagues.verticalNormalizedPosition = 1;
        }

        private void Select(int index)
        {
            LegacyOpeningConfig.LeagueOption option = league.LeagueOptions[index];
            SelectedLeagueId = option.Id;
            for (int i = 0; i < cards.Length; i++)
                cards[i].SetSelected(i == index);
            title.text = option.DisplayName;
            description.text = LeagueRule(option.RuleKey, labels[option.RuleKey]);
            championPrize.text = LegacyTitleGameSettings.FormatMoney(option.ChampionPrize);

            bool supported = league.CanStartInLeague(option.Id);
            next.interactable = supported && Confirmed != null;
            bool showHeroes = supported && league.GameType == LegacyOpeningConfig.Game.MOBA;
            heroInfo.SetActive(showHeroes);
            var teams = supported ? league.GetOpeningLeagueTeams(option.Id) : Array.Empty<LegacyOpeningLeague.LeagueTeam>();
            for (int i = 0; i < clubBadges.Length; i++)
            {
                bool show = i < 11 && i < teams.Count;
                clubBadges[i].gameObject.SetActive(show);
                if (show)
                {
                    var team = teams[i];
                    clubBadges[i].ShowNamedBadge(team.Name, team.BadgeFigure, badgePalette);
                }
            }
            if (showHeroes)
            {
                var chart = league.GetLeagueSkillChart(option.Id, maxWidth);
                for (int i = 0; i < roleWidths.Length; i++)
                    SetWidth(roleWidths[i], chart.RoleWidths[i]);
                SetWidth(totalWidth, chart.TotalWidth);
            }
        }

        private static string SeasonLabel(LegacyOpeningConfig.LeagueOption option) => FormattableString.Invariant(
            $"{option.SeasonStart.Year} , S1     {LegacyTitleGameSettings.FormatDate(option.SeasonStart)} - {LegacyTitleGameSettings.FormatDate(option.SeasonEnd)}");

        private static void SetWidth(RectTransform rect, float width) =>
            rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
    }
}
