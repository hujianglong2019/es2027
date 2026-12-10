using System;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningScheduleView;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningStandingsView
    {
        private static readonly float[] ColumnEdges = { 0.02f, 0.13f, 0.48f, 0.61f, 0.74f, 0.87f, 0.98f };
        private static readonly Color HeaderText = new(0.68f, 0.76f, 0.83f, 1f);
        private static readonly Color PlayerText = new(0.59f, 1f, 0.92f, 1f);

        private readonly RectTransform root;
        private readonly Text coverage, seasonResult;
        private readonly Text[][] rows;

        internal LegacyOpeningStandingsView(Transform parent, Font font, int teamCount)
        {
            root = Rect("League Standings", parent, new Vector2(0.022f, 0.035f), new Vector2(0.978f, 0.88f));
            coverage = Label("Standings Coverage", root, font, string.Empty, 17,
                new Vector2(0.02f, 0.93f), new Vector2(0.98f, 1f), TextAnchor.MiddleLeft);
            coverage.color = HeaderText;

            seasonResult = Label("Regular Season Result", root, font, string.Empty, 19,
                new Vector2(0.02f, 0.85f), new Vector2(0.98f, 0.93f), TextAnchor.MiddleLeft);
            seasonResult.color = PlayerText;
            var header = Row("Standings Header", font, 0.78f, 0.85f, new Color(0.10f, 0.15f, 0.23f, 1f));
            var captions = new[] { "排名", "俱乐部", "胜", "平", "负", "积分" };
            for (int i = 0; i < captions.Length; i++)
            {
                header[i].text = captions[i];
                header[i].color = HeaderText;
            }

            rows = new Text[teamCount][];
            for (int i = 0; i < rows.Length; i++)
            {
                float edge = 0.78f / rows.Length;
                var color = i % 2 == 0 ? new Color(0.14f, 0.20f, 0.29f, 1f) : new Color(0.12f, 0.18f, 0.26f, 1f);
                rows[i] = Row("Standing " + (i + 1), font, 0.78f - (i + 1) * edge, 0.78f - i * edge, color);
            }
            Close();
        }

        internal void Show(LegacyOpeningStandings standings, LegacyOpeningLeague.RegularSeasonResult? result, string nextSeason, bool summerComplete)
        {
            coverage.text = FormattableString.Invariant(
                $"截至 {LegacyTitleGameSettings.FormatShortDate(standings.ThroughDate)}   联赛已结算 {standings.SettledMatches}/{standings.DueMatches} 场   AI 已结算 {standings.SettledAiMatches}/{standings.DueAiMatches} 场");
            seasonResult.gameObject.SetActive(result.HasValue || summerComplete);
            if (summerComplete)
                seasonResult.text = FormattableString.Invariant($"常规赛结束   本队第 {standings.Rows.Single(row => row.IsPlayer).Rank} 名");
            if (result is { } final)
            {
                string qualification = final.Qualification switch
                {
                    LegacyOpeningLeague.PromotionQualification.Direct => "获得直接晋级资格",
                    LegacyOpeningLeague.PromotionQualification.Playoff => "获得晋级附加赛资格",
                    _ => "未获得晋级资格"
                };
                seasonResult.text = FormattableString.Invariant($"常规赛结束   本队第 {final.PlayerRank} 名   {qualification}");
            }
            if (!string.IsNullOrEmpty(nextSeason))
                seasonResult.text += "   " + nextSeason;
            for (int i = 0; i < rows.Length; i++)
            {
                var entry = standings.Rows[i];
                var fields = rows[i];
                var tint = entry.IsPlayer ? PlayerText : Color.white;
                foreach (var field in fields)
                    field.color = tint;
                fields[0].text = entry.Rank.ToString(CultureInfo.InvariantCulture);
                fields[1].text = entry.TeamName;
                fields[2].text = entry.Wins.ToString(CultureInfo.InvariantCulture);
                fields[3].text = entry.Draws.ToString(CultureInfo.InvariantCulture);
                fields[4].text = entry.Losses.ToString(CultureInfo.InvariantCulture);
                fields[5].text = entry.Points.ToString(CultureInfo.InvariantCulture);
            }
            root.gameObject.SetActive(true);
        }

        internal void Close() => root.gameObject.SetActive(false);

        private Text[] Row(string name, Font font, float bottom, float top, Color color)
        {
            var row = Rect(name, root, new Vector2(0, bottom), new Vector2(1, top));
            var background = row.gameObject.AddComponent<Image>();
            background.color = color;
            background.raycastTarget = false;
            var names = new[] { "Rank", "Team", "Wins", "Draws", "Losses", "Points" };
            var fields = new Text[names.Length];
            for (int i = 0; i < fields.Length; i++)
            {
                fields[i] = Label(names[i], row, font, string.Empty, 17,
                    new Vector2(ColumnEdges[i], 0.06f), new Vector2(ColumnEdges[i + 1], 0.94f),
                    i == 1 ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter);
            }
            return fields;
        }
    }
}
