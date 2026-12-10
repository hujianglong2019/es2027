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
        private readonly Text[] rows = new Text[8];
        private readonly Button register, previous, next, playerMatches, previousPage, nextPage;
        private readonly Button[] groupButtons = new Button[4];
        private LegacyOpeningLeague league;
        private LegacyOpeningLeague.OpeningCup[] cups;
        private int selection, group, page;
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
                float top = 0.72f - index * 0.068f;
                var row = Rect($"Match {index + 1}", panel, new Vector2(0.04f, top - 0.06f), new Vector2(0.96f, top));
                row.gameObject.AddComponent<Image>().color = Line;
                rows[index] = AddText("Match Details", row, font, "", 18, 0, 1);
            }
            playerMatches = AddButton("Cup Player Matches", panel, font, "赛程", 0.04f, 0.14f, () => ShowGroup(-1));
            for (int index = 0; index < groupButtons.Length; index++)
            {
                int tab = index;
                char letter = (char)('A' + index);
                float left = 0.15f + index * 0.083f;
                groupButtons[index] = AddButton($"Cup Group {letter}", panel, font, $"{letter} 组", left, left + 0.074f,
                    () => ShowGroup(tab));
            }
            previousPage = AddButton("Cup Previous Page", panel, font, "上一页", 0.482f, 0.57f, () => ChangePage(-1));
            nextPage = AddButton("Cup Next Page", panel, font, "下一页", 0.58f, 0.67f, () => ChangePage(1));
            register = AddButton("Register Cup", panel, font, "确认报名", 0.68f, 0.81f, Register);
            AddButton("Close Club Cup", panel, font, "返回", 0.82f, 0.96f, Close);
            Close();
        }

        internal bool IsOpen => root.activeSelf;
        internal void Close() => root.SetActive(false);

        internal void Show(LegacyOpeningLeague state, DateTime day)
        {
            league = state;
            today = day.Date;
            cups = league.GetOpeningCupsForBrowser(today).ToArray();
            selection = Array.FindIndex(cups, cup => today <= cup.LastDay);
            if (selection < 0)
                selection = cups.Length - 1;
            ShowGroup(-1);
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
            dates.text = FormattableString.Invariant($"{cup.Year} 年   报名 {LegacyTitleGameSettings.FormatShortDate(cup.RegistrationOpen)}–{LegacyTitleGameSettings.FormatShortDate(cup.FirstDay.AddDays(-1))}   比赛 {LegacyTitleGameSettings.FormatShortDate(cup.FirstDay)}–{LegacyTitleGameSettings.FormatShortDate(cup.LastDay)}");
            register.gameObject.SetActive(cup.CanRegister(today));
            registrationStatus.text = cup.FinalRank() is int rank ? $"最终名次  第 {rank} 名" :
                cup.Entered ? "已报名" : today < cup.RegistrationOpen ? "报名尚未开始" :
                today >= cup.FirstDay ? "报名已结束" : "报名开放";
            playerMatches.gameObject.SetActive(cup.GroupCount > 0);
            groupButtons[0].GetComponentInChildren<Text>(true).text = cup.GroupCount == 1 ? "积分榜" : "A 组";
            for (int index = 0; index < groupButtons.Length; index++)
            {
                groupButtons[index].gameObject.SetActive(index < cup.GroupCount);
                groupButtons[index].interactable = index != group;
            }
            playerMatches.interactable = group >= 0;
            if (group >= 0)
            {
                ShowStandings(cup);
                return;
            }

            var matches = cup.Matches.Where(match => cup.GroupCount == 1 || match.GroupIndex < 0 || match.Player != null).ToArray();
            int totalPages = Math.Max(1, (matches.Length + rows.Length - 1) / rows.Length);
            page = Math.Clamp(page, 0, totalPages - 1);
            previousPage.gameObject.SetActive(totalPages > 1);
            nextPage.gameObject.SetActive(totalPages > 1);
            previousPage.interactable = page > 0;
            nextPage.interactable = page < totalPages - 1;
            matches = matches.Skip(page * rows.Length).Take(rows.Length).ToArray();
            int count = matches.Length;
            int previewCount = cup.RoundCount;
            for (int index = 0; index < rows.Length; index++)
            {
                var row = rows[index];
                row.transform.parent.gameObject.SetActive(index < count || (count == 0 && index < previewCount));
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
                        $"{LegacyTitleGameSettings.FormatShortDate(match.Fixture.Date, true)}    {cup.RoundName(match.Fixture.RoundIndex)}  BO{match.Fixture.MatchType}    {match.First.Name}   {score}   {match.Second.Name}");
                }
                else if (count == 0 && index < previewCount)
                {
                    row.text = FormattableString.Invariant(
                        $"{LegacyTitleGameSettings.FormatShortDate(cup.RoundDate(index), true)}    {cup.RoundName(index)}  BO{cup.SeriesFormat(index)}");
                }
            }
        }

        private void Move(int direction)
        {
            int index = selection + direction;
            if ((uint)index >= cups.Length)
                return;
            selection = index;
            ShowGroup(-1);
        }

        private void ShowGroup(int index)
        {
            group = index;
            page = 0;
            Refresh();
        }

        private void ChangePage(int direction)
        {
            page += direction;
            Refresh();
        }

        private void ShowStandings(LegacyOpeningLeague.OpeningCup cup)
        {
            previousPage.gameObject.SetActive(false);
            nextPage.gameObject.SetActive(false);
            var standings = cup.GetGroupStandings(group);
            for (int index = 0; index < rows.Length; index++)
            {
                var row = rows[index];
                row.transform.parent.gameObject.SetActive(index < standings.Count);
                if (index >= standings.Count)
                    continue;
                var entry = standings[index];
                string ownTeam = entry.Team.Id == league.PlayerTeam.Id ? " · 本队" : "";
                row.text = FormattableString.Invariant(
                    $"{index + 1,2}    {entry.Team.Name}{ownTeam}    {entry.Wins} 胜 {entry.Losses} 负    场均评分 {entry.AverageRating:0.00}");
            }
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
