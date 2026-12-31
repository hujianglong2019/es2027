using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningMobaFinishView : MonoBehaviour
    {
        [SerializeField] private float startY, targetY, moveSpeed;
        [SerializeField] private RectTransform board;
        [SerializeField] private Slider progress;
        [SerializeField] private Image background;
        [SerializeField] private Text score, tip, heading;
        [SerializeField] private LegacyClubBadgeView[] clubs;
        [SerializeField] private LegacyRosterFaceView[] players;
        [SerializeField] private Text[] playerNames;

        private LegacyMobaPlayback playback;

        // Preserve the row order in the two original tip resources. Tip selection
        // uses a separate seeded stream and never consumes a match draw.
        private static readonly string[] FpsTips =
        {
            "Tip: Even against a higher-rated team, good tactics and smart spending can win the match.",
            "Tip: Equipment and individual strengths can turn a round around even when your team trails in the ratings.",
            "Tip: Stronger players give you an advantage every round. Make time for training."
        };
        internal static readonly string[] MobaTips =
        {
            "Tip: You don't need to take every fight. Sometimes backing off makes it easier to win.",
            "Tip: When several opponents roam to your lane, consider retreating.",
            "Tip: Players who excel at teamfights may do better avoiding early skirmishes and joining larger fights later.",
            "Tip: Build a gold lead. It can make a big difference in a MOBA match.",
            "Tip: A safer lane stance makes players more likely to retreat when they are at a disadvantage.",
            "Tip: Ask your jungler and mid laner to visit a struggling lane more often.",
            "Tip: Hero mastery matters. Give players time to practice their heroes.",
            "Tip: A player may struggle if the opposing team counters their hero skills.",
            "Tip: Falling far behind in hero levels makes the match much harder.",
            "Tip: Even a tough match can turn around. Keep playing to the end."
        };

        private void ShowTip(bool fps, int seed)
        {
            string[] tips = LegacyTitleGameSettings.English ? (fps ? FpsTips : MobaTips) :
                Resources.Load<TextAsset>(fps ? "UI/Club/fps_finish_match_tips" : "UI/Club/moba_finish_match_tips").text.Split('\n');
            tip.text = tips[new System.Random(seed).Next(tips.Length)].TrimEnd('\r');
            heading.text = LegacyTitleGameSettings.Localize("模拟比赛 …", "Simulating match …");
        }

        internal static LegacyOpeningMobaFinishView OpenFps(Transform parent, Font font, LegacyOpeningLeague league,
            LegacyOpeningLeague.PlayerFixture fixture,
            System.Collections.Generic.IReadOnlyList<LegacyOpeningLeague.LeagueMember> first,
            System.Collections.Generic.IReadOnlyList<LegacyOpeningLeague.LeagueMember> second, int seed)
        {
            var view = InstantiateOriginal(parent, font);
            var teams = new[] { first, second };
            int index = 0;
            for (int side = 0; side < teams.Length; side++)
            {
                var team = league.GetMatchTeam(side == 0 ? fixture.Team1Id : fixture.Team2Id);
                view.clubs[side].ShowNamedBadge(team.Name, team.BadgeFigure, league.IdentityEditConfig.Colors);
                foreach (var starter in teams[side])
                {
                    var identity = starter.Draft.PlayerIdentity;
                    view.players[index].Show(identity.Figure, identity.CustomFigure);
                    view.playerNames[index].text = identity.Nickname;
                    index++;
                }
            }

            view.ShowTip(true, seed);
            view.gameObject.SetActive(true);
            return view;
        }

        internal void ShowFpsProgress(float elapsed, LegacyFpsMatchFrame frame)
        {
            MoveBoard();
            progress.value = frame?.WinnerSide.HasValue == true && elapsed >= 1.5f ? 1f : ProgressAt(elapsed);
            if (frame != null)
                score.text = $"{frame.FirstScore}    -    {frame.SecondScore}";
        }

        internal static void Open(Transform parent, Font font, LegacyOpeningLeague league,
            LegacyOpeningMobaMatchInput input, LegacyMobaPlayback playback)
        {
            var view = InstantiateOriginal(parent, font);
            view.playback = playback;

            var sides = new[] { input.Player, input.Opponent };
            int index = 0;
            var palette = league.IdentityEditConfig.Colors;
            for (int side = 0; side < sides.Length; side++)
            {
                var team = league.GetMatchTeam(sides[side].TeamId);
                view.clubs[side].ShowNamedBadge(team.Name, team.BadgeFigure, palette);
                foreach (var starter in sides[side].Starters)
                {
                    var identity = team.Members[(int)starter.Lane].Draft.PlayerIdentity;
                    view.players[index].Show(identity.Figure, identity.CustomFigure);
                    view.playerNames[index].text = starter.Nickname;
                    index++;
                }
            }

            // The original MOBA loading screen leaves its FPS score label blank.
            view.score.text = "";
            view.ShowTip(false, input.Seed);
            view.gameObject.SetActive(true);
        }

        private static LegacyOpeningMobaFinishView InstantiateOriginal(Transform parent, Font font)
        {
            const string resource = "UI/Club/moba_finish_match";
            var view = Instantiate(Resources.Load<LegacyOpeningMobaFinishView>(resource), parent, false);
            view.name = "UIFinishMatch";
            view.transform.SetAsLastSibling();
            foreach (var label in view.GetComponentsInChildren<Text>(true))
                label.font = font;
            foreach (var player in view.playerNames)
                LegacyOpeningMatchLoading.FitMemberName(player, true);
            var versus = view.board.Find("txt_vs").GetComponent<Text>();
            versus.resizeTextMaxSize = versus.fontSize;
            versus.resizeTextMinSize = 36;
            versus.resizeTextForBestFit = true;
            view.background.color = new Color(0, 0, 0, 0.8f);
            view.progress.value = 0;
            view.board.anchoredPosition = new Vector2(0, view.startY);
            return view;
        }

        private void MoveBoard() =>
            board.anchoredPosition = Vector2.MoveTowards(board.anchoredPosition, new Vector2(0, targetY), moveSpeed);

        private void Update()
        {
            if (playback == null)
                return;
            MoveBoard();
            progress.value = playback.FinishTransitionSettled ? 1f : ProgressAt(playback.FinishTransitionElapsed);
        }

        private static float ProgressAt(double seconds) => seconds switch
        {
            >= 1.5 => 0.9f,
            >= 1.4 => 0.8f,
            >= 1.2 => 0.3f,
            >= 1.1 => 0.1f,
            _ => 0f
        };
    }
}
