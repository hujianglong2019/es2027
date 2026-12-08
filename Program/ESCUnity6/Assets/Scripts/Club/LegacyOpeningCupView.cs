using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningScheduleView;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningCupView
    {
        private static readonly Color Surface = new(0.10f, 0.15f, 0.23f, 1f);
        private static readonly Color Line = new(0.16f, 0.23f, 0.34f, 1f);
        private readonly GameObject root;
        private readonly Action onRegistered;
        private readonly Text title, dates, registrationStatus;
        private readonly Text[] rows = new Text[7];
        private readonly Button register, previous, next;
        private LegacyOpeningLeague league;
        private LegacyOpeningLeague.OpeningCup[] cups;
        private int selection;
        private DateTime today;

        internal LegacyOpeningCupView(Transform parent, Font font, Action onRegistered)
        {
            this.onRegistered = onRegistered;
            var overlay = Rect("Club Cup", parent, Vector2.zero, Vector2.one);
            root = overlay.gameObject;
            root.AddComponent<Image>().color = new Color(0.035f, 0.05f, 0.08f, 0.81f);
            var panel = Rect("Cup Panel", overlay, new Vector2(0.15f, 0.11f), new Vector2(0.85f, 0.89f));
            panel.gameObject.AddComponent<Image>().color = Surface;
            title = Label("Cup Title", panel, font, "", 29, new Vector2(0.15f, 0.90f), new Vector2(0.85f, 0.98f));
            dates = AddText("Cup Dates", panel, font, "", 18, 0.83f, 0.90f);
            registrationStatus = AddText("Cup Status", panel, font, "", 19, 0.73f, 0.81f);
            previous = AddButton("Previous Cup", panel, font, "上一项", 0.035f, 0.145f, () => Move(-1), 0.90f, 0.975f);
            next = AddButton("Next Cup", panel, font, "下一项", 0.855f, 0.965f, () => Move(1), 0.90f, 0.975f);
            for (int index = 0; index < rows.Length; index++)
            {
                float top = 0.72f - index * 0.078f;
                var row = Rect($"Match {index + 1}", panel, new Vector2(0.04f, top - 0.07f), new Vector2(0.96f, top));
                row.gameObject.AddComponent<Image>().color = Line;
                rows[index] = AddText("Match Details", row, font, "", 18, 0, 1);
            }
            register = AddButton("Register Cup", panel, font, "确认报名", 0.65f, 0.8f, Register);
            AddButton("Close Club Cup", panel, font, "返回", 0.82f, 0.96f, Close);
            Close();
        }

        internal bool IsOpen => root.activeSelf;
        private void Close() => root.SetActive(false);

        internal void Show(LegacyOpeningLeague state, DateTime day)
        {
            league = state;
            today = day.Date;
            cups = league.OpeningCups.ToArray();
            selection = Array.FindIndex(cups, cup => today <= cup.LastDay);
            if (selection < 0)
                selection = cups.Length - 1;
            Refresh();
            root.transform.SetAsLastSibling();
            root.SetActive(true);
        }

        private void Register()
        {
            if (!cups[selection].Register(today))
                return;
            onRegistered();
            Refresh();
        }

        private void Refresh()
        {
            var cup = cups[selection];
            previous.interactable = selection > 0;
            next.interactable = selection + 1 < cups.Length;
            title.text = cup.Name;
            dates.text = FormattableString.Invariant($"报名 {cup.RegistrationOpen:MM/dd}–{cup.FirstDay.AddDays(-1):MM/dd}   比赛 {cup.FirstDay:MM/dd}–{cup.LastDay:MM/dd}");
            register.gameObject.SetActive(cup.CanRegister(today));
            registrationStatus.text = cup.FinalRank() is int rank ? $"最终名次  第 {rank} 名" :
                cup.Entered ? "已报名" : today < cup.RegistrationOpen ? "报名尚未开始" :
                today >= cup.FirstDay ? "报名已结束" : "报名开放";
            var matches = cup.Matches.ToArray();
            int count = matches.Length;
            for (int index = 0; index < rows.Length; index++)
            {
                var row = rows[index];
                row.transform.parent.gameObject.SetActive(index < count || (count == 0 && index < 3));
                if (index < count)
                {
                    var match = matches[index];
                    string score = "待赛";
                    if (match.AiResult is { } ai)
                    {
                        int wins = match.Fixture.MatchType / 2 + 1;
                        score = ai.WinnerSide == 0 ? $"{wins} - {ai.LosingWins}" : $"{ai.LosingWins} - {wins}";
                    }
                    if (match.Player is { } player && league.GetMobaGames(player).Count > 0)
                    {
                        var (blue, red) = league.GetMobaSeriesScore(player);
                        score = match.First.Id == player.Team1Id ? $"{blue} - {red}" : $"{red} - {blue}";
                    }
                    row.text = FormattableString.Invariant(
                        $"{match.Fixture.Date:MM/dd HH:mm}    {cup.RoundName(match.Fixture.RoundIndex)}  BO{match.Fixture.MatchType}    {match.First.Name}   {score}   {match.Second.Name}");
                }
                else if (count == 0 && index < 3)
                {
                    row.text = FormattableString.Invariant(
                        $"{cup.RoundDate(index):MM/dd HH:mm}    {cup.RoundName(index)}  BO{cup.SeriesFormat(index)}");
                }
            }
        }

        private void Move(int direction)
        {
            int index = selection + direction;
            if ((uint)index >= cups.Length)
                return;
            selection = index;
            Refresh();
        }

        private static Text AddText(string name, Transform parent, Font font, string text, int size, float bottom, float top) =>
            Label(name, parent, font, text, size, new Vector2(0.04f, bottom), new Vector2(0.96f, top), TextAnchor.MiddleLeft);

        private static Button AddButton(string name, Transform parent, Font font, string text, float left, float right, Action click,
            float bottom = 0.045f, float top = 0.14f)
        {
            var rect = Rect(name, parent, new Vector2(left, bottom), new Vector2(right, top));
            rect.gameObject.AddComponent<Image>().color = Line;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = rect.GetComponent<Image>();
            button.onClick.AddListener(() => click());
            Label("Label", rect, font, text, 19, Vector2.zero, Vector2.one);
            return button;
        }
    }
}
