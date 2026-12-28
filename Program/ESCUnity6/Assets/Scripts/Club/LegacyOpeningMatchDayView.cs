using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using Fixture = ESportsClub.Club.LegacyOpeningLeague.PlayerFixture;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningMatchDayView
    {
        private sealed class Row
        {
            internal RectTransform Rect;
            internal Button Button;
            internal Text Time, Opponent, Score;
            internal Fixture Fixture;
        }

        private readonly RectTransform root;
        private readonly Font font;
        private readonly Text date;
        private readonly Action<Fixture> openResult;
        private readonly List<Row> rows = new();
        private Fixture dueFixture;
        private string entryCaption;

        internal bool IsOpen => root.gameObject.activeSelf;

        internal LegacyOpeningMatchDayView(Transform parent, Font font, Action<Fixture> openResult)
        {
            this.font = font;
            this.openResult = openResult;
            root = Rect("Match Day Fixtures", parent, new Vector2(0.03f, 0.06f), new Vector2(0.97f, 0.86f));
            date = Label("Match Day Date", root, font, string.Empty, 24, new Vector2(0, 0.86f), Vector2.one);
            Close();
        }

        internal void SetFixtureEntry(Fixture fixture, string caption)
        {
            dueFixture = fixture;
            entryCaption = caption;
        }

        internal void Show(LegacyOpeningLeague league, IReadOnlyList<Fixture> fixtures)
        {
            date.text = LegacyTitleGameSettings.FormatDate(fixtures[0].Date);
            float height = Mathf.Min(0.14f, 0.78f / fixtures.Count);
            for (int i = 0; i < fixtures.Count; i++)
            {
                var fixture = fixtures[i];
                if (i == rows.Count)
                    rows.Add(BuildRow(i + 1));
                var row = rows[i];
                float top = 0.81f - i * height;
                row.Rect.anchorMin = new Vector2(0.08f, top - height * 0.90f);
                row.Rect.anchorMax = new Vector2(0.92f, top);
                row.Fixture = fixture;
                row.Time.text = fixture.Date.ToString("HH:mm", CultureInfo.InvariantCulture);
                string name = fixture.IsCup ? league.GetCupMatchLabels(fixture).Name + " · " : string.Empty;
                row.Opponent.text = FormattableString.Invariant(
                    $"{name}{FixturePhase(league, fixture)} BO{fixture.BestOf} · {league.GetMatchTeam(fixture.Team2Id).Name}");
                bool hasReport = league.GameType == LegacyOpeningConfig.Game.FPS
                    ? league.GetFpsMatchResult(fixture) != null : league.GetLatestMobaGame(fixture) != null;
                row.Button.interactable = hasReport || fixture == dueFixture;
                row.Score.text = hasReport ? FixtureScoreOrTime(league, fixture) :
                    fixture == dueFixture ? entryCaption : LegacyTitleGameSettings.Localize("待赛", "Upcoming");
                row.Rect.gameObject.SetActive(true);
            }
            for (int i = fixtures.Count; i < rows.Count; i++)
                rows[i].Rect.gameObject.SetActive(false);
            root.gameObject.SetActive(true);
        }

        internal void Close() => root.gameObject.SetActive(false);

        private Row BuildRow(int number)
        {
            var rect = Rect("Match Day Row " + number, root, Vector2.zero, Vector2.one);
            var background = rect.gameObject.AddComponent<Image>();
            background.color = new Color(0.14f, 0.20f, 0.29f, 1f);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            var row = new Row
            {
                Rect = rect,
                Button = button,
                Time = Label("Kickoff", rect, font, string.Empty, 19, new Vector2(0.015f, 0), new Vector2(0.15f, 1)),
                Opponent = Label("Opponent", rect, font, string.Empty, 20, new Vector2(0.17f, 0), new Vector2(0.83f, 1), TextAnchor.MiddleLeft),
                Score = Label("Score", rect, font, string.Empty, 19, new Vector2(0.84f, 0), new Vector2(0.985f, 1))
            };
            button.onClick.AddListener(() => openResult(row.Fixture));
            return row;
        }
    }
}
