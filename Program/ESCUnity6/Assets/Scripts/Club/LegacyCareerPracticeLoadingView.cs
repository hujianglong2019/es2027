using System;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    internal sealed class LegacyCareerPracticeLoadingView : IDisposable
    {
        internal const float Duration = 3f;
        private const float FadeTime = .5f;
        private readonly GameObject root;
        private readonly CanvasGroup canvas;
        private readonly RectTransform spinner;
        private float elapsed;

        internal LegacyCareerPracticeLoadingView(Transform parent, LegacyPlayerCareer career)
        {
            root = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/Practice/match_loading"), parent, false);
            root.name = "Original Player Career Match Loading";
            root.transform.SetAsLastSibling();
            if (!root.TryGetComponent(out canvas))
                canvas = root.AddComponent<CanvasGroup>();
            canvas.alpha = 0;
            var board = root.transform.Find("GameBoard");
            BindClub(board.Find("img_team1Bg/clubicon1"), career.TeamName, "PlayerCareer/" + career.Logo);
            var opponent = career.ActivePracticeOpponent;
            BindClub(board.Find("img_team2Bg/clubicon2"), opponent.name, opponent.logo);
            foreach (var label in board.GetComponentsInChildren<Text>(true))
            {
                if (label.name == "txt_team1")
                    label.text = career.TeamName;
                else if (label.name == "txt_team2")
                    label.text = opponent.name;
            }
            var tips = LegacyPlayerCareerLoadPanel.LoadingTips(true);
            board.Find("txt_loading").GetComponent<Text>().text = LegacyTitleGameSettings.Localize("载入比赛 ...", "Loading match ...");
            board.Find("txt_hintInfo").GetComponent<Text>().text = tips[UnityEngine.Random.Range(0, tips.Length)];
            spinner = (RectTransform)board.Find("txt_loading/Image");
        }

        internal bool Advance(float delta)
        {
            elapsed += delta;
            canvas.alpha = Mathf.Clamp01(elapsed / FadeTime);
            spinner.Rotate(0, 0, -600f * delta);
            return elapsed >= Duration;
        }

        internal static void BindClub(Transform root, string clubName, string resource) =>
            root.GetComponent<LegacyClubBadgeView>().ShowFlatBadge(clubName, Resources.Load<Sprite>(resource));

        public void Dispose()
        {
            root.SetActive(false);
            UnityEngine.Object.Destroy(root);
        }
    }
}
