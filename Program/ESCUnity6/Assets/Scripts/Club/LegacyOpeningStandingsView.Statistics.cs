using System;
using System.Globalization;
using System.Linq;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Player = ESportsClub.Club.LegacyOpeningLeague.SeasonPlayer;
using Panel = ESportsClub.Club.LegacyOpeningSocialPanel;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningStandingsView
    {
        private readonly Toggle[] metrics = new Toggle[4];
        private readonly Transform[] highlights = new Transform[4];
        private readonly Transform[][] summary = new Transform[4][];
        private readonly Transform[] leaders = new Transform[15];
        private readonly Text[] summaryTitles = new Text[4];
        private Player[][] ranked;
        private int metric;
        private Transform personal;
        private Text incomplete;
        private static string MetricName(int column) => column switch
        {
            0 => Localize("评分", "Rating"),
            1 => Localize("击杀", "Kills"),
            2 => Localize("助攻", "Assists"),
            _ => Localize("死亡", "Deaths")
        };

        private void BindStatistics()
        {
            personal = root.Find("Stat/personalStat");
            var template = root.Find("Home/StatItem");
            string[] fields = { "StatsMvp", "StatsKill", "StatsAssist", "StatsDead" };
            for (int i = 0; i < metrics.Length; i++)
            {
                int column = i;
                var card = root.Find("Home/" + fields[i]);
                summaryTitles[i] = Panel.Copy(card, "Title");
                var list = card.Find("Stats").GetComponent<ScrollRect>();
                list.horizontal = list.vertical = false;
                Panel.SetHeight(list.content, 210);
                summary[i] = new Transform[5];
                for (int j = 0; j < 5; j++)
                {
                    var line = Panel.Clone(template, list.content, "Top " + (j + 1));
                    Panel.Place(line, 0, j * 42, 278, 42);
                    summary[i][j] = line;
                }
                // Clicking a summary carries the category to the full standings.
                var link = Panel.Wire(card, fields[i], () => { metric = column; SelectTab(2); });
                link.transition = Selectable.Transition.None;
                foreach (var field in card.GetComponentsInChildren<Graphic>(true))
                    field.raycastTarget = field.transform == card;
                var tab = personal.Find(i == 0 ? "Toggle" : $"Toggle ({i})");
                var toggle = metrics[i] = tab.GetComponent<Toggle>();
                toggle.name = "League Metric " + i;
                highlights[i] = tab.Find("StatItem");
                toggle.onValueChanged.RemoveAllListeners();
                toggle.onValueChanged.AddListener(on =>
                {
                    if (on && metric != column)
                    {
                        LegacyTitleSettingsView.PlayClick();
                        ShowStatistics(column);
                    }
                });
            }
            var details = personal.Find("stat/bg/Scroll View").GetComponent<ScrollRect>();
            details.horizontal = false;
            details.vertical = true;
            details.scrollSensitivity = 42;
            for (int j = 0; j < leaders.Length; j++)
            {
                var row = Panel.Clone(details.transform.Find("StatItem"), details.content, "League Leader " + (j + 1));
                Panel.Place(row, 0, 42 * j, 313, 42);
                leaders[j] = row;
            }
            incomplete = LegacyOpeningScheduleView.Label("League Statistics Coverage", personal, font, "", 17,
                Vector2.zero, Vector2.one);
            Panel.Place(incomplete.transform, 30, 355, 295, 114);
        }

        private void ShowLeaders()
        {
            metric = 0;
            ranked = league.GetSeasonLeaders(standings, out int missing);
            // Live standings include the current roster before it has played. A past split only
            // lists the players whose original matches supplied a performance for that split.
            if (archive)
                ranked = ranked.Select(column => column.Where(row => row.LastMatch != default).ToArray()).ToArray();
            incomplete.text = missing > 0 ? Localize($"有 {missing} 场记录缺少个人数据，榜单只统计已有明细。",
                missing == 1 ? "One game has no player data. Only recorded performances count." :
                    $"{missing} games have no player data. Only recorded performances count.") : "";
            if (archive && ranked[0].Length == 0)
                incomplete.text = Localize("本赛季没有个人统计记录。", "No individual statistics were recorded for this season.");
            Panel.Copy(personal, "title").text = Localize("个人数据", "Player statistics");
            for (int column = 0; column < metrics.Length; column++)
            {
                string caption = MetricName(column);
                summaryTitles[column].text = caption;
                Panel.Copy(metrics[column].transform, "Label").text = caption;
                BindLine(highlights[column], 0, column, true);
                for (int i = 0; i < summary[column].Length; i++)
                    BindLine(summary[column][i], i, column, false);
            }
        }

        private void ShowStatistics(int column)
        {
            metric = column;
            for (int i = 0; i < metrics.Length; i++)
                metrics[i].SetIsOnWithoutNotify(i == metric);
            Panel.Copy(personal, "stat/title").text = MetricName(column);
            for (int i = 0; i < leaders.Length; i++)
                BindLine(leaders[i], i, column, false);
            var scroll = personal.Find("stat/bg/Scroll View");
            Panel.SetHeight(scroll.GetComponent<ScrollRect>().content, 42 * Mathf.Min(leaders.Length, ranked[column].Length));
            Panel.ResetScroll(scroll);
        }

        private void BindLine(Transform row, int index, int column, bool highlight)
        {
            row.gameObject.SetActive(index < ranked[column].Length);
            if (!row.gameObject.activeSelf)
                return;
            var player = ranked[column][index];
            var head = row.Find("Head");
            if (player.Member != null)
                LegacyOpeningFpsTacticManagerView.BindPortrait(head, player.Member);
            head.GetComponent<Image>().enabled = player.Member != null;
            foreach (Transform layer in head)
                if (layer.name != "name")
                    layer.gameObject.SetActive(player.Member != null);
            var nickname = Panel.Copy(row, highlight ? "name" : "Head/name");
            nickname.text = string.IsNullOrWhiteSpace(player.Nickname) ? $"#{player.MemberId}" : player.Nickname;
            var value = Panel.Copy(row, "value");
            value.text = column switch
            {
                0 => player.Rating.ToString("0.00", CultureInfo.InvariantCulture),
                1 => player.Kills.ToString(CultureInfo.InvariantCulture),
                2 => player.Assists.ToString(CultureInfo.InvariantCulture),
                _ => player.Deaths.ToString(CultureInfo.InvariantCulture)
            };
            if (highlight)
                return;
            var colors = new[] { new Color32(248, 101, 71, 255), new Color32(248, 194, 64, 255), new Color32(158, 230, 73, 255) };
            value.color = index < 3 ? colors[index] : Color.white;
            Panel.Copy(row, "rank").text = RankName(index + 1);
            var team = league.GetMatchTeam(player.TeamId);
            LegacyClubBadgeView.BindOriginal(row.Find("clubicon")).ShowFigure(team.BadgeFigure, league.IdentityEditConfig.Colors);
        }

        private static string RankName(int rank) => !English ? rank.ToString(CultureInfo.InvariantCulture)
            : rank + (rank switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });
    }
}
