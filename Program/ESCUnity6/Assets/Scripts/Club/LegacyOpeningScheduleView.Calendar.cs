using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Cup = ESportsClub.Club.LegacyOpeningLeague.OpeningCup;
using Fixture = ESportsClub.Club.LegacyOpeningLeague.PlayerFixture;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningScheduleView
    {
        private readonly GameObject clock, lines;
        private readonly CalendarArt[] artwork = new CalendarArt[Columns * Rows];
        internal Action<Cup> OnCupDay { get; set; }

        private static void Place(Transform child, RectTransform parent, float x, float y, float width, float height)
        {
            var rect = (RectTransform)child;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = Vector2.up;
            rect.pivot = Vector2.one * .5f;
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, y);
        }

        private static Text MoveLabel(Transform child, RectTransform parent, string name, float x, float y,
            float width, float height, int size)
        {
            Place(child, parent, x, y, width, height);
            var label = child.GetComponent<Text>();
            label.name = name;
            label.fontSize = label.resizeTextMaxSize = size;
            label.resizeTextMinSize = 11;
            label.raycastTarget = false;
            return label;
        }

        private sealed class CalendarArt
        {
            internal readonly Image Today, Dim, CupIcon;
            internal readonly GameObject Match, CupMatch, CupStrip, CupBackground, Transfer, Crest;
            internal readonly Text TransferTitle, Score, CupName, League;
            internal readonly LegacyClubBadgeView Badge;
            internal Cup Edition;
            internal CalendarArt(RectTransform cell)
            {
                Dim = cell.Find("Disable").GetComponent<Image>();
                Today = cell.Find("Day").GetComponent<Image>();
                Match = cell.Find("Panel_Match").gameObject;
                CupMatch = cell.Find("Panel_Cup").gameObject;
                CupStrip = cell.Find("cup").gameObject;
                CupBackground = cell.Find("cupBg").gameObject;
                CupName = cell.Find("cup/Name").GetComponent<Text>();
                CupIcon = cell.Find("cup/Icon").GetComponent<Image>();
                CupIcon.preserveAspect = true;
                Transfer = cell.Find("Day/TransferTextBG").gameObject;
                TransferTitle = Transfer.transform.Find("Tip").GetComponent<Text>();
                TransferTitle.resizeTextForBestFit = false;
                TransferTitle.fontSize = 14;
                Score = cell.Find("Text_Score").GetComponent<Text>();
                Place(Score.transform, cell, 132, -83, 43, 23);
                Score.alignment = TextAnchor.MiddleCenter;
                Crest = cell.Find("clubicon (1)").gameObject;
                Badge = LegacyClubBadgeView.BindOriginal(Crest.transform);
                League = MoveLabel(Crest.transform.Find("leagueIcon/name"), cell, "Competition", 40, -32, 77, 20, 15);
                League.alignment = TextAnchor.MiddleCenter;
            }

            internal void SetDate(DateTime day, DateTime today, bool inMonth, bool transfer, Cup edition, bool hasMatch)
            {
                Today.enabled = day == today;
                Dim.gameObject.SetActive(!inMonth || day < today);
                Dim.color = new Color(0, 0, 0, inMonth ? .25f : .55f);
                Transfer.SetActive(transfer);
                TransferTitle.text = Localize("转会期", "Transfers");
                Edition = hasMatch ? null : edition;
                CupBackground.SetActive(edition != null);
                CupStrip.SetActive(Edition != null);
                if (Edition == null)
                    return;
                CupName.text = LegacyOpeningCupDefinition.DisplayName(Edition.Name);
                string icon = Edition.Rewards?.Icon;
                CupIcon.sprite = string.IsNullOrEmpty(icon) ? null : Resources.Load<Sprite>("UI/cuplogo/" + icon);
                CupIcon.enabled = CupIcon.sprite != null;
            }
        }

        private void DrawMatch(CalendarArt art, Fixture match, int count)
        {
            art.Match.SetActive(match != null && !match.IsCup);
            art.CupMatch.SetActive(match != null && match.IsCup);
            art.Crest.SetActive(count == 1);
            art.Score.gameObject.SetActive(count == 1 && Winner(match).HasValue);
            art.League.text = "";
            if (match == null)
                return;
            art.League.text = match.IsCup ? league.GetCupMatchLabels(match).Name :
                match.IsFriendly ? $"BO{match.BestOf}" :
                league.LeagueOptions.FirstOrDefault(option => option.Id == match.CompetitionId)?.Abbreviation ??
                    Localize("联赛", "League");
            if (count != 1)
                return;
            var opponent = league.GetMatchTeam(match.Team2Id);
            art.Badge.ShowFigure(opponent.BadgeFigure, league.IdentityEditConfig.Colors);
            art.Score.text = FixtureScoreOrTime(league, match);
            art.Score.color = OutcomeColor(match);
        }
    }
}
