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
            private readonly Button cupButton;
            private readonly Image cupBacking;
            private readonly Vector2 iconSize, iconPosition, nameSize, namePosition, crestSize;

            internal CalendarArt(RectTransform cell, Action<Cup> openCup)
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
                cupBacking = Rect("Cup Backing", CupStrip.transform, Vector2.one * .5f, Vector2.one * .5f)
                    .gameObject.AddComponent<Image>();
                cupBacking.transform.SetAsFirstSibling();
                cupBacking.raycastTarget = false;
                iconSize = CupIcon.rectTransform.sizeDelta;
                iconPosition = CupIcon.rectTransform.anchoredPosition;
                nameSize = CupName.rectTransform.sizeDelta;
                namePosition = CupName.rectTransform.anchoredPosition;
                cupButton = CupStrip.GetComponent<Button>();
                cupButton.targetGraphic = CupStrip.GetComponent<Image>();
                cupButton.transition = Selectable.Transition.ColorTint;
                cupButton.onClick.AddListener(() =>
                {
                    if (Edition != null)
                        openCup(Edition);
                });
                Transfer = cell.Find("Day/TransferTextBG").gameObject;
                TransferTitle = Transfer.transform.Find("Tip").GetComponent<Text>();
                TransferTitle.resizeTextForBestFit = false;
                TransferTitle.fontSize = 14;
                Score = cell.Find("Text_Score").GetComponent<Text>();
                Place(Score.transform, cell, 132, -83, 43, 23);
                Score.alignment = TextAnchor.MiddleCenter;
                Score.transform.SetAsLastSibling();
                Score.resizeTextForBestFit = true;
                Score.resizeTextMinSize = 11;
                Score.resizeTextMaxSize = 18;
                Crest = cell.Find("clubicon (1)").gameObject;
                crestSize = ((RectTransform)Crest.transform).sizeDelta;
                Badge = LegacyClubBadgeView.BindOriginal(Crest.transform);
                League = MoveLabel(Crest.transform.Find("leagueIcon/name"), cell, "Competition", 40, -32, 77, 20, 15);
                League.alignment = TextAnchor.MiddleCenter;
                League.resizeTextForBestFit = true;
                League.resizeTextMinSize = 10;
            }

            internal void LayoutLabels(Text kickoff, bool hasAi, bool twoLines)
            {
                League.rectTransform.anchoredPosition = new Vector2(hasAi ? 40 : 77, twoLines ? -34.5f : -32);
                League.rectTransform.sizeDelta = new Vector2(hasAi ? 76 : 150, twoLines ? 29 : 20);
                League.lineSpacing = twoLines ? .9f : 1f;
                League.resizeTextMaxSize = twoLines ? 13 : 15;
                kickoff.rectTransform.anchoredPosition = new Vector2(77, twoLines ? -56 : -52);
                kickoff.rectTransform.sizeDelta = new Vector2(152, twoLines ? 17 : 21);
                kickoff.resizeTextForBestFit = true;
                kickoff.resizeTextMaxSize = twoLines ? 14 : 16;
                ((RectTransform)Crest.transform).sizeDelta = twoLines ? Vector2.one * 39 : crestSize;
            }

            internal void SetDate(DateTime day, DateTime today, bool inMonth, bool transfer, Cup edition,
                bool hasMatch, bool canOpenCup)
            {
                Today.enabled = day == today;
                Dim.gameObject.SetActive(!inMonth || day < today);
                Dim.color = new Color(0, 0, 0, inMonth ? .25f : .55f);
                Transfer.SetActive(transfer);
                TransferTitle.text = Localize("转会期", "Transfers");
                Edition = edition;
                CupBackground.SetActive(edition != null);
                CupStrip.SetActive(edition != null && (!hasMatch || canOpenCup));
                if (!CupStrip.activeSelf)
                    return;

                // Use the original cup button in the space left of the club crest on
                // match days. The rest of the cell still opens preparation or the report.
                var link = (RectTransform)CupStrip.transform;
                link.anchorMin = hasMatch ? Vector2.up : Vector2.zero;
                link.anchorMax = hasMatch ? Vector2.up : Vector2.one;
                link.sizeDelta = hasMatch ? new Vector2(46, 42) : Vector2.zero;
                link.anchoredPosition = hasMatch ? new Vector2(25, -84) : Vector2.zero;
                cupButton.interactable = hasMatch;
                cupButton.image.raycastTarget = hasMatch;
                cupButton.image.color = hasMatch ? new Color(.10f, .15f, .22f, .9f) : Color.clear;
                string icon = edition.Rewards?.Icon;
                CupIcon.sprite = string.IsNullOrEmpty(icon) ? null : Resources.Load<Sprite>("UI/cuplogo/" + icon);
                CupIcon.enabled = CupIcon.sprite != null;
                CupIcon.rectTransform.sizeDelta = hasMatch ? Vector2.one * 38 : iconSize * .78f;
                CupIcon.rectTransform.anchoredPosition = hasMatch ? Vector2.zero : iconPosition;
                LegacyOpeningCupView.BindCupBackground(cupBacking, CupIcon.enabled ? icon : null);
                cupBacking.rectTransform.sizeDelta = hasMatch ? new Vector2(44, 40) : new Vector2(134, 60);
                cupBacking.rectTransform.anchoredPosition = CupIcon.rectTransform.anchoredPosition;
                CupName.enabled = !hasMatch || !CupIcon.enabled;
                CupName.rectTransform.sizeDelta = hasMatch ? link.sizeDelta : nameSize;
                CupName.rectTransform.anchoredPosition = hasMatch ? Vector2.zero : namePosition;
                CupName.text = hasMatch && !CupIcon.enabled ? Localize("杯赛", "Cup") :
                    LegacyOpeningCupDefinition.DisplayName(edition.Name);
            }
        }

        private void DrawMatch(CalendarArt art, Text kickoff, Fixture match, int count, bool hasAi)
        {
            art.Match.SetActive(match != null && !match.IsCup);
            art.CupMatch.SetActive(match != null && match.IsCup);
            art.Crest.SetActive(count == 1);
            art.Score.gameObject.SetActive(count == 1 && Winner(league, match).HasValue);
            art.League.text = "";
            if (match == null)
                return;
            // Use the full competition strip unless the AI button needs its right half.
            art.League.text = match.IsCup ? (hasAi ? Localize("杯赛", "Cup") + $" BO{match.BestOf}" :
                league.GetCupMatchLabels(match).Name) : match.IsFriendly ? $"BO{match.BestOf}" :
                league.LeagueOptions.FirstOrDefault(option => option.Id == match.CompetitionId)?.Abbreviation ??
                    Localize("联赛", "League");
            art.LayoutLabels(kickoff, hasAi, count == 1 && !hasAi && art.League.preferredWidth > 150);
            if (count != 1)
                return;
            var opponent = league.GetMatchTeam(match.Team2Id);
            art.Badge.ShowFigure(opponent.BadgeFigure, league.IdentityEditConfig.Colors);
            art.Score.text = FixtureScoreOrTime(league, match);
            art.Score.color = OutcomeColor(league, match);
        }
    }
}
