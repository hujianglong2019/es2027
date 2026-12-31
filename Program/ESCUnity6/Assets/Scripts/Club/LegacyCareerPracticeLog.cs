using System.Text;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningMobaSpectatorView;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed class LegacyCareerPracticeLog
    {
        private readonly StringBuilder events = new();
        private readonly ScrollRect scroll;
        private readonly Text history;
        private readonly Button expand, fold;
        private readonly string[] teams, players;
        internal Text Summary { get; }
        internal bool ShowingPlayer { get; set; }

        internal LegacyCareerPracticeLog(Transform parent, Font font, string[] teams, string[] players)
        {
            this.teams = teams;
            this.players = players;
            var root = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Practice/match_log", parent,
                "Career Match Log", font).transform;
            Summary = root.Find("Simple/SimpleText").GetComponent<Text>();
            Summary.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 33);
            Summary.rectTransform.anchoredPosition = new Vector2(0, -28);
            Summary.rectTransform.pivot = new Vector2(.5f, .5f);
            Summary.supportRichText = false;
            Summary.alignment = TextAnchor.MiddleCenter;
            Summary.resizeTextForBestFit = true;
            Summary.resizeTextMinSize = 14;
            Summary.resizeTextMaxSize = 21;
            scroll = root.Find("Detail").GetComponent<ScrollRect>();
            // A wheel notch can span most of this short viewport. Keep the first and last
            // rows on screen when the wheel overshoots the ends of a long history.
            scroll.movementType = ScrollRect.MovementType.Clamped;
            history = scroll.content.Find("TextMeshPro Text").GetComponent<Text>();
            history.resizeTextForBestFit = false;
            history.supportRichText = false;
            history.alignment = TextAnchor.UpperLeft;
            history.verticalOverflow = VerticalWrapMode.Overflow;
            expand = root.Find("ButtonShow").GetComponent<Button>();
            fold = root.Find("ButtonHide").GetComponent<Button>();
            expand.onClick.AddListener(() => Expand(true));
            fold.onClick.AddListener(() => Expand(false));
            Expand(false);
            Record(null, Localize("比赛开始", "Match started"));
        }

        internal bool TryFold()
        {
            if (!scroll.gameObject.activeSelf)
                return false;
            Expand(false);
            return true;
        }

        private void Expand(bool value)
        {
            scroll.gameObject.SetActive(value);
            expand.gameObject.SetActive(!value);
            fold.gameObject.SetActive(value);
            if (value)
                Refresh();
        }

        internal void Update(LegacyMobaLiveFrame previous, LegacyMobaLiveFrame frame)
        {
            if (previous == null)
                return;
            int length = events.Length;
            RecordMapEvents(previous, frame, teams, players, Record);
            if (length != events.Length && scroll.gameObject.activeSelf)
                Refresh();
        }

        private void Record(LegacyMobaLiveFrame frame, string description)
        {
            ShowingPlayer = false;
            Summary.text = $"{FormatTime(frame?.GameSeconds ?? 0)}  {description}";
            if (events.Length > 0)
                events.AppendLine();
            events.Append(Summary.text);
        }

        private void Refresh()
        {
            history.text = events.ToString();
            float height = Mathf.Max(scroll.viewport.rect.height, history.preferredHeight + 12);
            history.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 0;
        }
    }
}
