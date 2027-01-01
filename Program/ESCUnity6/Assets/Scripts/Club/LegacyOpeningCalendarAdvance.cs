using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    // UINextDay owns presentation only. HomeView still settles and checkpoints each day exactly once.
    internal sealed class LegacyOpeningCalendarAdvance
    {
        private const int Today = 3;
        private const float Pitch = 263f;
        private const float DaySeconds = .26f;
        private readonly GameObject root;
        private readonly RectTransform strip, content;
        private readonly RectTransform[] cards = new RectTransform[9];
        private readonly LegacyOpeningLeague league;
        private readonly Dictionary<DateTime, int> newMail = new();
        private Sprite[] leagueLogos;
        private RectTransform progress, spinner;
        private bool first = true;
        private float elapsed;
        internal bool PauseRequested { get; private set; }

        private readonly LegacyOpeningHomeView home;
        private Action closeTeam;
        internal bool ViewingTeam => closeTeam != null;

        internal LegacyOpeningCalendarAdvance(LegacyOpeningHomeView owner, Font font, LegacyOpeningLeague state)
        {
            home = owner;
            league = state;
            root = LegacyOpeningCareerMenu.Instantiate("UI/Club/calendar_advance", home.transform.parent, "UINextDay", font);
            root.transform.SetAsLastSibling();
            root.transform.Find("Bg").GetComponent<Image>().raycastTarget = true;
            strip = (RectTransform)root.transform.Find("Continue");
            var pause = strip.Find("Pause").GetComponent<Button>();
            Caption(pause.transform, "Text", Localize("暂停", "Pause"));
            pause.onClick.AddListener(() => PauseRequested = true);
            var scroll = strip.Find("Scroll View");
            scroll.GetComponent<ScrollRect>().enabled = false;
            content = (RectTransform)scroll.Find("Viewport/Content");
            content.sizeDelta = new Vector2(Pitch * cards.Length, 0);
            var template = (RectTransform)strip.Find("Item");
            for (int i = 0; i < cards.Length; i++)
            {
                var card = cards[i] = Object.Instantiate(template, content, false);
                card.name = $"Day {i}";
                card.anchoredPosition = new Vector2(130 + Pitch * i, 215.5f);
                card.gameObject.SetActive(true);
            }
            LegacyOpeningModalBackdrop.Show(root.transform, 1f);
        }

        internal void BeginDay(DateTime day)
        {
            elapsed = 0;
            for (int i = 0; i < cards.Length; i++)
            {
                var date = day.AddDays(i - Today);
                var title = cards[i].Find("Title");
                string weekday = English ? CultureInfo.InvariantCulture.DateTimeFormat.GetDayName(date.DayOfWeek)
                    : "星期" + "日一二三四五六"[(int)date.DayOfWeek];
                string month = FormattableString.Invariant($"{date.Year}-{date.Month}");
                Caption(title, "Day", date.Day.ToString(CultureInfo.InvariantCulture));
                Caption(title, "WeekDay", i == Today ? Localize("今天", "Today") : weekday);
                Caption(title, "Date", i == Today ? weekday + " " + month : month);
                title.Find("Process").localScale = new Vector3(0, 1, 1);
                title.Find("Wait").gameObject.SetActive(i == Today);
                ShowEvents(cards[i].Find("Items"), date);
            }
            progress = (RectTransform)cards[Today].Find("Title/Process");
            spinner = (RectTransform)cards[Today].Find("Title/Wait");
            Animate();
        }

        private void ShowEvents(Transform items, DateTime date)
        {
            float y = 0;
            void Place(RectTransform row, bool active)
            {
                row.gameObject.SetActive(active);
                if (!active) return;
                row.anchoredPosition = new Vector2(0, -y);
                y += row.sizeDelta.y + 3;
            }

            var cup = league.CalendarCupEntries(date.Year).FirstOrDefault(c =>
                c.FirstDay.Date <= date && date <= c.LastDay.Date);
            var entry = (RectTransform)items.Find("Cup");
            Place(entry, cup != null);
            if (cup != null)
            {
                Caption(entry, "Name", LegacyOpeningCupDefinition.DisplayName(cup.Name));
                var icon = entry.Find("Icon").GetComponent<Image>();
                string key = cup.Rewards?.Icon;
                icon.sprite = string.IsNullOrEmpty(key) ? null : Resources.Load<Sprite>("UI/cuplogo/" + key);
                icon.enabled = icon.sprite != null;
            }
            var match = (RectTransform)items.Find("Match");
            var second = (RectTransform)items.Find("Second Match");
            match.gameObject.SetActive(false);
            if (second != null) second.gameObject.SetActive(false);
            if (date >= league.OpeningDate)
            {
                foreach (var fixture in league.GetScheduledPlayerFixtures(date))
                {
                    if (y + match.sizeDelta.y > 348) break;
                    if (match.gameObject.activeSelf)
                    {
                        if (second == null)
                        {
                            second = Object.Instantiate(match, items, false);
                            second.name = "Second Match";
                        }
                        match = second;
                    }
                    Place(match, true);
                    var competition = match.Find("leagueIcon");
                    var badge = competition.GetComponent<Image>();
                    var option = fixture.IsFriendly || fixture.IsCup ? null :
                        league.LeagueOptions.FirstOrDefault(o => o.Id == fixture.CompetitionId);
                    if (option != null)
                    {
                        leagueLogos ??= Resources.LoadAll<Sprite>("UI/league_logos");
                        badge.sprite = leagueLogos.FirstOrDefault(sprite => sprite.name == option.Icon);
                    }
                    else if (fixture.IsCup && cup?.Id == fixture.CompetitionId)
                        badge.sprite = entry.Find("Icon").GetComponent<Image>().sprite;
                    else
                        badge.sprite = null;
                    badge.enabled = badge.sprite != null;
                    badge.preserveAspect = true;
                    Caption(competition, "name", fixture.IsCup ? league.GetCupMatchLabels(fixture).Name :
                        fixture.IsFriendly ? Localize("友谊赛", "Friendly Match") :
                        option?.DisplayName ?? Localize("联赛", "League"));
                    var caption = competition.Find("name").GetComponent<Text>();
                    caption.resizeTextMaxSize = 16;
                    caption.rectTransform.anchoredPosition = new Vector2(badge.enabled ? 123 : 83, 0);
                    Caption(match, "vs", "VS");
                    for (int side = 1; side <= 2; side++)
                    {
                        var team = league.GetMatchTeam(side == 1 ? fixture.Team1Id : fixture.Team2Id);
                        var club = match.Find($"clubicon{side}");
                        var teamBadge = LegacyClubBadgeView.BindOriginal(club);
                        teamBadge.ShowNamedBadge(team.Name, team.BadgeFigure, league.IdentityEditConfig.Colors);
                        var name = (Text)teamBadge.ClubNameLabel;
                        name.resizeTextMaxSize = 16;
                        name.raycastTarget = true;
                        var link = name.GetComponent<Button>() ?? name.gameObject.AddComponent<Button>();
                        link.targetGraphic = name;
                        link.onClick.RemoveAllListeners();
                        link.onClick.AddListener(() => OpenTeam(link, team.Id));
                    }
                }
            }
            var mail = (RectTransform)items.Find("Email");
            int count = newMail.TryGetValue(date, out int value) ? value : 0;
            Place(mail, count > 0 && y + mail.sizeDelta.y <= 348);
            if (mail.gameObject.activeSelf)
                Caption(mail, "Text", Localize($"新邮件 {count} 封", count == 1 ? "1 new message" : $"{count} new messages"));
        }

        private static void Caption(Transform parent, string path, string value)
        {
            var text = parent.Find(path).GetComponent<Text>();
            text.supportRichText = false;
            text.resizeTextForBestFit = true;
            text.resizeTextMaxSize = text.fontSize;
            text.resizeTextMinSize = Mathf.Min(14, text.fontSize);
            text.text = value;
        }

        private void Animate()
        {
            float fraction = Mathf.Clamp01(elapsed / DaySeconds);
            float enter = Mathf.SmoothStep(1, 0, elapsed / .12f);
            strip.anchoredPosition = new Vector2(0, -286 - (first ? 514 * enter : 0));
            content.anchoredPosition = new Vector2(first ? 0 : -Pitch * enter, 0);
            progress.localScale = new Vector3(fraction, 1, 1);
            spinner.localRotation = Quaternion.Euler(0, 0, -360 * fraction);
        }

        private void OpenTeam(Button link, int teamId)
        {
            if (ViewingTeam || PauseRequested || !link.isActiveAndEnabled || !link.IsInteractable()) return;
            LegacyTitleSettingsView.PlayClick();
            closeTeam = LegacyOpeningCupView.OpenClubLink(link, root.transform, "Upcoming Team", league,
                home.CurrentDate, teamId, home.SavePlayerIdentity, () => closeTeam = null, host: home.transform);
        }

        internal bool Ready()
        {
            // Don't settle the pending date, move the cards or replace the fixture while inspecting either club.
            if (ViewingTeam) return false;
            // A paused editor or the first frame after a scene load may have a zero frame delta.
            float delta = Time.unscaledDeltaTime;
            elapsed += Mathf.Min(.05f, delta > 0 ? delta : Time.fixedUnscaledDeltaTime);
            Animate();
            if (!PauseRequested && elapsed < DaySeconds)
                return false;
            first = false;
            return true;
        }

        internal void OnNewMail(DateTime day, int count)
        {
            if (count > 0) newMail[day] = count;
        }

        internal void Close()
        {
            closeTeam?.Invoke();
            root.SetActive(false);
            Object.Destroy(root);
        }
    }
}
