using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Fixture = ESportsClub.Club.LegacyOpeningLeague.PlayerFixture;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningMatchDayView
    {
        private sealed class Row
        {
            internal RectTransform Rect, Competition;
            internal Button Button;
            internal Text Time, Score;
            internal Fixture Fixture;
        }

        private const float RowHeight = 144f, Spacing = 12f;
        private readonly RectTransform root, content;
        private readonly ScrollRect scroll;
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
            root = Rect("Match Day Fixtures", parent, new Vector2(.023f, .025f), new Vector2(.977f, .912f));
            date = Label("Match Day Date", root, font, string.Empty, 25, new Vector2(0, .89f), Vector2.one);
            var viewport = Rect("Fixture List", root, Vector2.zero, new Vector2(1, .876f));
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            content = Rect("Content", viewport, Vector2.up, Vector2.one);
            content.pivot = new Vector2(.5f, 1);
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 50;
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
            for (int i = 0; i < fixtures.Count; i++)
            {
                var fixture = fixtures[i];
                if (i == rows.Count)
                    rows.Add(BuildRow(i + 1));
                var row = rows[i];
                row.Rect.gameObject.SetActive(true);
                row.Fixture = fixture;
                row.Time.text = fixture.Date.ToString("HH:mm", CultureInfo.InvariantCulture);
                BindFixtureCard(league, row.Rect, fixture);
                // Friendlies have no league logo. Keep both labels centred in the free space.
                var icon = row.Competition;
                bool logo = icon.GetComponent<Image>().enabled;
                icon.parent.Find("Image").gameObject.SetActive(logo);
                icon.parent.Find("Badge Backing").gameObject.SetActive(logo);
                foreach (var key in new[] { "name", "phase" })
                {
                    var text = icon.Find(key).GetComponent<Text>();
                    text.alignment = TextAnchor.MiddleCenter;
                    Center(text.rectTransform, logo ? 163 : 110, key == "name" ? 18 : -18, logo ? 220 : 295, 34);
                }
                bool hasReport = league.GameType == LegacyOpeningConfig.Game.FPS
                    ? league.GetFpsMatchResult(fixture) != null : league.GetLatestMobaGame(fixture) != null;
                row.Button.interactable = hasReport || fixture == dueFixture;
                row.Score.text = hasReport ? Localize("查看战报", "Match report") :
                    fixture == dueFixture ? entryCaption : Localize("待赛", "Upcoming");
                row.Button.image.color = !row.Button.interactable ? new Color32(63, 67, 83, 255) :
                    hasReport ? new Color32(47, 78, 113, 255) : new Color32(25, 120, 126, 255);
            }
            for (int i = fixtures.Count; i < rows.Count; i++)
                rows[i].Rect.gameObject.SetActive(false);
            content.sizeDelta = new Vector2(0, fixtures.Count * (RowHeight + Spacing) - Spacing);
            scroll.StopMovement();
            content.anchoredPosition = Vector2.zero;
            root.gameObject.SetActive(true);
        }

        internal void Close() => root.gameObject.SetActive(false);

        private static void Center(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private Row BuildRow(int number)
        {
            // Reuse UICalendar's single-match detail, arranged horizontally so all four
            // Shanghai fixtures (including identical kickoffs) fit in one list.
            var rect = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/calendar_detail",
                content, "Match Day Row " + number, font).transform;
            rect.anchorMin = Vector2.up;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(.5f, 1);
            rect.sizeDelta = new Vector2(0, RowHeight);
            rect.anchoredPosition = new Vector2(0, -(number - 1) * (RowHeight + Spacing));
            var bg = rect.Find("bg");
            bg.Find("fighthistory").gameObject.SetActive(false);
            Center((RectTransform)bg.Find("bg"), -460, 0, 100, 126);
            Center((RectTransform)bg.Find("competition"), -237, 0, 332, 126);
            Center((RectTransform)bg.Find("competition/Image"), -60, 0, 2, 80);
            var icon = (RectTransform)bg.Find("competition/leagueIcon");
            Center(icon, -112, 0, 76, 76);
            var plate = Rect("Badge Backing", icon.parent, Vector2.zero, Vector2.one);
            plate.SetAsFirstSibling();
            Center(plate, -112, 0, 82, 82);
            plate.gameObject.AddComponent<Image>().color = new Color32(197, 211, 224, 255);
            Center((RectTransform)bg.Find("team"), 137, 0, 402, 126);
            Center((RectTransform)bg.Find("team/clubicon"), -116, 12, 64, 64);
            Center((RectTransform)bg.Find("team/clubicon (1)"), 116, 12, 64, 64);
            Center((RectTransform)bg.Find("team/vs"), 0, 8, 125, 54);
            Center((RectTransform)bg.Find("history"), 428, 0, 165, 68);
            foreach (var label in rect.GetComponentsInChildren<Text>(true))
            {
                label.supportRichText = false;
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 12;
                label.resizeTextMaxSize = label.fontSize;
            }
            foreach (var graphic in bg.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            rect.GetComponent<Image>().raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = bg.Find("history").GetComponent<Image>();
            Text Caption(string path, string name, float x, float width)
            {
                var text = bg.Find(path).GetComponent<Text>();
                text.transform.SetParent(rect, false);
                text.name = name;
                text.fontSize = text.resizeTextMaxSize = 21;
                text.alignment = TextAnchor.MiddleCenter;
                Center(text.rectTransform, x, 0, width, 56);
                return text;
            }
            var row = new Row
            {
                Rect = rect,
                Button = button,
                Competition = icon,
                Time = Caption("bg/title", "Kickoff", -460, 96),
                Score = Caption("history/title", "Score", 428, 158)
            };
            button.onClick.AddListener(() => openResult(row.Fixture));
            return row;
        }
    }
}
