using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningScheduleView;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningAiResultsView
    {
        private readonly RectTransform root;
        private readonly Text date;
        private readonly Text[] header;
        private readonly Font font;
        private readonly List<Text[]> rows = new();

        internal LegacyOpeningAiResultsView(Transform parent, Font font)
        {
            this.font = font;
            root = Rect("AI Match Results", parent, new Vector2(0.03f, 0.08f), new Vector2(0.97f, 0.865f));
            date = Label("AI Match Date", root, font, string.Empty, 20, new Vector2(0, 0.895f), Vector2.one);
            header = BuildRow("AI Match Header", 0.77f, 0.88f);
            Close();
        }

        internal void Show(LegacyOpeningLeague league, DateTime day)
        {
            header[0].text = header[2].text = LegacyTitleGameSettings.Localize("队伍", "Team");
            header[1].text = LegacyTitleGameSettings.Localize("赛果", "Result");
            date.text = LegacyTitleGameSettings.FormatDate(day);
            var fixtures = league.GetAiFixturesOn(day).ToArray();
            for (int i = 0; i < fixtures.Length; i++)
            {
                if (i == rows.Count)
                    rows.Add(BuildRow("AI Game " + (i + 1), 0.64f - i * 0.13f, 0.76f - i * 0.13f));
                var row = rows[i];
                var fixture = fixtures[i];
                row[0].text = league.ResolveFixtureClub(fixture.ScheduledClub1Id).Name;
                row[1].text = Score(league, fixture) ?? LegacyTitleGameSettings.Localize("待赛", "Upcoming");
                row[2].text = league.ResolveFixtureClub(fixture.ScheduledClub2Id).Name;
                row[0].transform.parent.gameObject.SetActive(true);
            }
            for (int i = fixtures.Length; i < rows.Count; i++)
                rows[i][0].transform.parent.gameObject.SetActive(false);
            root.gameObject.SetActive(true);
        }

        internal void Close() => root.gameObject.SetActive(false);

        internal static string Score(LegacyOpeningLeague league, LegacyRegularSchedule.Fixture fixture)
        {
            if (league.GameType == LegacyOpeningConfig.Game.FPS)
            {
                if (league.GetFpsAiWinnerSide(fixture) is not int side)
                    return null;
                // FPS background matches only retain the winner.
                if (fixture.MatchType == 1)
                    return side == 0 ? "1-0" : "0-1";
                return side == 0 ? LegacyTitleGameSettings.Localize("胜 - 负", "W - L") :
                    LegacyTitleGameSettings.Localize("负 - 胜", "L - W");
            }
            var result = league.GetAiResult(fixture);
            if (result == null)
                return null;
            int wins = fixture.MatchType / 2 + 1;
            return result.WinnerSide == 0 ? $"{wins}-{result.LosingWins}" : $"{result.LosingWins}-{wins}";
        }

        private Text[] BuildRow(string name, float bottom, float top)
        {
            var row = Rect(name, root, new Vector2(0.1f, bottom), new Vector2(0.9f, top));
            var background = row.gameObject.AddComponent<Image>();
            background.color = new Color(0.14f, 0.20f, 0.29f, 1f);
            background.raycastTarget = false;
            return new[]
            {
                Label("Team 1", row, font, string.Empty, 20, new Vector2(0.03f, 0), new Vector2(0.42f, 1)),
                Label("Score", row, font, string.Empty, 20, new Vector2(0.42f, 0), new Vector2(0.58f, 1)),
                Label("Team 2", row, font, string.Empty, 20, new Vector2(0.58f, 0), new Vector2(0.97f, 1))
            };
        }
    }
}
