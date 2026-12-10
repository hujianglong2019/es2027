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

            string[] tips = Resources.Load<TextAsset>("UI/Club/fps_finish_match_tips").text.Split('\n');
            view.tip.text = tips[new System.Random(seed).Next(tips.Length)].TrimEnd('\r');
            view.heading.text = "模拟比赛 …";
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
            view.heading.text = "模拟比赛 …";
            string[] tips = Resources.Load<TextAsset>("UI/Club/moba_finish_match_tips").text.Split('\n');
            var rotation = new System.Random(input.Seed);
            view.tip.text = tips[rotation.Next(tips.Length)].TrimEnd('\r');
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
