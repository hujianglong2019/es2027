using System;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningMobaOverview : MonoBehaviour
    {
        [Serializable]
        private sealed class Side
        {
            public LegacyClubBadgeView badge;
            public Text title, rank;
            public Text[] mapNames;
            public ScrollRect lineup;
            public LegacyOpeningMobaLineupRow template;
            public float rowGap;

            private LegacyOpeningMobaLineupRow[] rows;

            public void Show(LegacyOpeningLeague.LeagueTeam team, LegacyOpeningLeague state,
                string[] lanes, string rankText, Color rankColor, bool showEndurance)
            {
                badge.ShowNamedBadge(team.Name, team.BadgeFigure, state.IdentityEditConfig.Colors);
                title.text = team.Name;
                rank.text = rankText;
                rank.color = rankColor;
                rows ??= new LegacyOpeningMobaLineupRow[lanes.Length];
                int count = Math.Min(lanes.Length, team.Members.Count);
                float height = ((RectTransform)template.transform).rect.height;
                for (int i = 0; i < lanes.Length; i++)
                {
                    if (i < count && rows[i] == null)
                    {
                        rows[i] = Instantiate(template, lineup.content, false);
                        PlaceRow((RectTransform)rows[i].transform, i * (height + rowGap));
                    }
                    if (rows[i] != null)
                        rows[i].gameObject.SetActive(i < count);
                    if (i < count)
                    {
                        var member = team.Members[i];
                        bool injured = showEndurance && state.Injuries.GetHealth(member.Id).InjuryId != 0;
                        float morale = showEndurance ? state.TeamMoraleAdjustment(member.Id) : 0f;
                        rows[i].Show(member.Draft, lanes[i], state.RatingMagnification, showEndurance, injured, morale);
                    }
                    mapNames[i].text = i < count ? team.Members[i].Draft.PlayerIdentity.Nickname : string.Empty;
                }
                lineup.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                    count == 0 ? 0f : count * (height + rowGap) - rowGap);
                ResetScroll(lineup);
            }
        }

        [Serializable]
        private struct LocalizedCopy
        {
            public string key, text;
        }

        [SerializeField] private Button close, startMatch, overviewTab, tacticsTab, bpTab, adjust;
        [SerializeField] private RectTransform body, mediaItem, selectedTab;
        [SerializeField] private LegacyOpeningMobaTacticsPanel tacticsPrefab;
        [SerializeField] private LegacyOpeningMobaBpPanel bpPrefab;
        [SerializeField] private Text noMatch, competition, phase, round, format, gameCount, date, kickoff, score;
        [SerializeField] private Text mediaName, mediaContent;
        [SerializeField] private ScrollRect mediaList, pastRecords;
        [SerializeField] private Side player, opponent;
        [SerializeField] private string[] lanes;
        [SerializeField] private Color[] topRankColors;
        [SerializeField] private string gameCountFormat, friendlyName, regularPhase;
        [SerializeField] private LocalizedCopy[] copy;

        private LegacyOpeningLeague league;
        private LegacyOpeningLeague.PlayerFixture currentFixture;
        private LegacyOpeningMobaTacticsPanel tactics;
        private LegacyOpeningMobaBpPanel bp;
        private CanvasGroup interactionGroup;
        private Action requestDraft;
        private Button sponsorButton;
        private int matchDayStep;

        internal event Action Closed;
        internal event Action<LegacyOpeningLeague.PlayerFixture> CupSponsorsRequested;

        private void Awake()
        {
            interactionGroup = gameObject.AddComponent<CanvasGroup>();
            close.onClick.AddListener(Close);
            startMatch.onClick.AddListener(AdvanceMatchPreparation);
            overviewTab.onClick.AddListener(OpenOverview);
            tacticsTab.onClick.AddListener(OpenTactics);
            bpTab.onClick.AddListener(OpenBpSettings);
            adjust.onClick.AddListener(OpenTactics);
            mediaItem.SetParent(mediaList.content, false);
            PlaceRow(mediaItem, 0);
            mediaList.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, mediaItem.rect.height);
            pastRecords.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 0f);
            sponsorButton = LegacyOpeningBusinessView.AddButton("Open Match Cup Sponsors", body, competition.font, "杯赛赞助",
                new Vector2(0.73f, 0.015f), new Vector2(0.95f, 0.08f), () => CupSponsorsRequested?.Invoke(currentFixture));
            sponsorButton.gameObject.SetActive(false);
        }

        public void Show(LegacyOpeningLeague state, LegacyOpeningLeague.PlayerFixture fixture) =>
            Show(state, fixture, null);

        internal bool TryShowMatchDay(LegacyOpeningLeague state, DateTime currentDate,
            Predicate<LegacyOpeningLeague.PlayerFixture> isFinished, Action<LegacyOpeningMobaDraft> openDraft)
        {
            if (state == null)
                throw new ArgumentNullException(nameof(state));
            if (openDraft == null)
                throw new ArgumentNullException(nameof(openDraft));
            var fixture = state.GetDuePlayerFixture(currentDate, isFinished);
            if (fixture == null)
                return false;
            state.AdvanceAiMatchesThrough(currentDate);
            Show(state, fixture, () => openDraft(state.CreateDueMobaDraft(currentDate, isFinished)));
            return true;
        }

        private void Show(LegacyOpeningLeague state, LegacyOpeningLeague.PlayerFixture fixture, Action startDraft)
        {
            if (state == null)
                throw new ArgumentNullException(nameof(state));
            if (state.Stage != LegacyOpeningLeague.OpeningStage.Confirmed)
                throw new InvalidOperationException("Confirm the lineup before displaying the original pregame overview.");

            league = state;
            currentFixture = fixture;
            requestDraft = startDraft;
            matchDayStep = 0;
            startMatch.gameObject.SetActive(startDraft != null);
            OpenOverview();
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
        }

        private void AdvanceMatchPreparation()
        {
            if (requestDraft == null)
                return;
            switch (matchDayStep)
            {
                case 0:
                    matchDayStep++;
                    OpenTactics();
                    break;
                case 1:
                    matchDayStep++;
                    OpenBpSettings();
                    break;
                default:
                    var open = requestDraft;
                    requestDraft = null;
                    startMatch.gameObject.SetActive(false);
                    open();
                    break;
            }
        }

        private void OpenOverview()
        {
            if (tactics != null)
                tactics.gameObject.SetActive(false);
            if (bp != null)
                bp.gameObject.SetActive(false);
            body.gameObject.SetActive(true);
            if (currentFixture != null)
                ShowFixture(league, currentFixture);
            foreach (Transform child in body)
                child.gameObject.SetActive(currentFixture != null && child != noMatch.transform);
            noMatch.gameObject.SetActive(currentFixture == null);
            sponsorButton.gameObject.SetActive(currentFixture is { IsCup: true });
            SelectTab(overviewTab);
        }

        private void OpenTactics()
        {
            if (tactics == null)
            {
                tactics = Instantiate(tacticsPrefab, body.parent, false);
                tactics.transform.localPosition = Vector3.zero;
            }
            body.gameObject.SetActive(false);
            if (bp != null)
                bp.gameObject.SetActive(false);
            tactics.Show(league);
            SelectTab(tacticsTab);
        }

        private void OpenBpSettings()
        {
            if (bp == null)
            {
                bp = Instantiate(bpPrefab, body.parent, false);
                bp.transform.localPosition = Vector3.zero;
            }
            body.gameObject.SetActive(false);
            if (tactics != null)
                tactics.gameObject.SetActive(false);
            bp.Show(league, interactionGroup);
            SelectTab(bpTab);
        }

        private void SelectTab(Button tab)
        {
            var rect = (RectTransform)tab.transform;
            selectedTab.anchoredPosition = rect.anchoredPosition;
            selectedTab.sizeDelta = rect.sizeDelta;
        }

        internal void Close()
        {
            if (!gameObject.activeSelf)
                return;
            requestDraft = null;
            startMatch.gameObject.SetActive(false);
            gameObject.SetActive(false);
            Closed?.Invoke();
        }

        private void ShowFixture(LegacyOpeningLeague state, LegacyOpeningLeague.PlayerFixture fixture)
        {
            var prediction = state.GetMobaMediaPrediction(fixture);
            var first = state.GetMatchTeam(fixture.Team1Id);
            var second = state.GetMatchTeam(fixture.Team2Id);
            int playerRank = -1, opponentRank = -1;
            if (fixture.IsCup)
            {
                var (name, roundName) = state.GetCupMatchLabels(fixture);
                competition.text = name;
                phase.text = roundName;
                round.text = string.Empty;
            }
            else if (fixture.RegularFixture is { } regular)
            {
                var ranks = state.GetStandings(fixture.Date).Rows;
                playerRank = ranks.Single(row => row.TeamId == first.Id).Rank - 1;
                opponentRank = ranks.Single(row => row.TeamId == second.Id).Rank - 1;
                competition.text = state.GetDomesticLeagueName(fixture.CompetitionId);
                phase.text = regularPhase;
                round.text = ApplyFormat(gameCountFormat, (regular.RoundIndex + 1).ToString(CultureInfo.InvariantCulture));
            }
            else if (fixture.IsPromotionPlayoff)
            {
                competition.text = state.GetDomesticLeagueName(fixture.CompetitionId);
                phase.text = fixture.PlayoffName;
                round.text = ApplyFormat(gameCountFormat, "1");
            }
            else
            {
                competition.text = friendlyName;
                phase.text = round.text = string.Empty;
            }
            string RankLabel(int rank) => rank switch
            {
                -1 => string.Empty, 0 => "1st", 1 => "2nd", 2 => "3rd",
                _ => FormattableString.Invariant($"{rank + 1}th")
            };
            Color RankColor(int rank) => rank >= 0 && rank < topRankColors.Length ? topRankColors[rank] : Color.white;

            player.Show(first, state, lanes, RankLabel(playerRank), RankColor(playerRank), showEndurance: true);
            opponent.Show(second, state, lanes, RankLabel(opponentRank), RankColor(opponentRank), showEndurance: false);
            format.text = FormattableString.Invariant($"BO{fixture.BestOf}");
            int nextGame = state.GetNextMobaGameNumber(fixture);
            gameCount.text = ApplyFormat(gameCountFormat, FormattableString.Invariant($"{nextGame}/{fixture.BestOf}"));
            date.text = fixture.Date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            int hour = fixture.Date.Hour;
            kickoff.text = hour < 12 ? FormattableString.Invariant($"AM {hour}:00") :
                FormattableString.Invariant($"PM {hour - 12}:00");
            var (blue, red) = state.GetMobaSeriesScore(fixture);
            score.text = FormattableString.Invariant($"{blue} : {red}");

            mediaName.text = Localize(prediction.MediaKey);
            mediaContent.text = ApplyFormat(Localize(prediction.DescriptionKey),
                prediction.PrefersPlayer ? first.Name : second.Name,
                prediction.PrefersPlayer ? second.Name : first.Name);
            mediaItem.gameObject.SetActive(true);
            ResetScroll(mediaList);
            ResetScroll(pastRecords);
        }

        private string Localize(string key) => copy.Single(entry => entry.key == key).text;

        private static string ApplyFormat(string text, params string[] arguments) =>
            string.Format(CultureInfo.InvariantCulture, text, arguments);

        private static void PlaceRow(RectTransform rect, float offset)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(0, -offset);
        }

        private static void ResetScroll(ScrollRect list)
        {
            list.StopMovement();
            list.verticalNormalizedPosition = 1f;
        }
    }
}
