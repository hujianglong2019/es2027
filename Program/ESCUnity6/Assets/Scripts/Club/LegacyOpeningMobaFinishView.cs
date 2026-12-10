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

        internal static void Open(Transform parent, Font font, LegacyOpeningLeague league,
            LegacyOpeningMobaMatchInput input, LegacyMobaPlayback playback)
        {
            const string resource = "UI/Club/moba_finish_match";
            var prefab = Resources.Load<LegacyOpeningMobaFinishView>(resource);
            var view = Instantiate(prefab, parent, false);
            view.name = "UIFinishMatch";
            view.transform.SetAsLastSibling();
            view.playback = playback;
            foreach (var label in view.GetComponentsInChildren<Text>(true))
                label.font = font;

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
            view.background.color = new Color(0, 0, 0, 0.8f);
            view.progress.value = 0;
            view.board.anchoredPosition = new Vector2(0, view.startY);
            view.gameObject.SetActive(true);
        }

        private void Update()
        {
            if (playback == null)
                return;
            board.anchoredPosition = Vector2.MoveTowards(board.anchoredPosition, new Vector2(0, targetY), moveSpeed);
            progress.value = playback.FinishTransitionSettled ? 1f : playback.FinishTransitionElapsed switch
            {
                >= 1.5 => 0.9f,
                >= 1.4 => 0.8f,
                >= 1.2 => 0.3f,
                >= 1.1 => 0.1f,
                _ => 0f
            };
        }
    }
}
