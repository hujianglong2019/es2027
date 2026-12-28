using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyTitleGameSettings;
using CupLetter = ESportsClub.Club.LegacyOpeningLeague.CupNotice;
using Random = System.Random;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        [Serializable]
        private sealed class CupMailCopy
        {
#pragma warning disable CS0649 // Imported from CfgCompetition, CfgSponsor and the original translation catalogue.
            [Serializable]
            internal sealed class Line
            {
                public string kind, condition, zh, en;
                public int index;
                internal string Format(object[] fields) =>
                    string.Format(CultureInfo.InvariantCulture, English ? en : zh, fields);
            }

            [Serializable]
            internal sealed class Tier
            {
                public string level;
                public int count, minLike, maxLike, minDislike, maxDislike;
            }

            public Line[] lines;
            public Tier[] levels;
            public string[] icons;
#pragma warning restore CS0649
        }

        private static CupMailCopy cupCopy;
        private readonly Dictionary<CupLetter, LegacyOpeningMailGroup> cupNoticeGroups = new();
        private readonly Dictionary<string, RectTransform> cupPapers = new();
        private CupLetter shownCupNotice;
        private RectTransform cupNoticePanel;
        private ScrollRect cupNewsScroll;
        private Button confirmCupNotice;
        private LegacyOpeningWorldCupView newsWorldCup;
        private RectTransform worldMailCover, worldMailShell;
        internal event Action<LegacyOpeningLeague.OpeningCup> CupNoticeDetailsRequested;

        private void RefreshCupNoticeGroups()
        {
            foreach (var group in cupNoticeGroups.Values)
                group.gameObject.SetActive(false);
            if (category.value != 0 && category.value != CupCompetitionCategory)
                return;
            foreach (var letter in league.VisibleCupNotices(currentDate))
            {
                if (!cupNoticeGroups.TryGetValue(letter, out var group))
                {
                    group = Instantiate(groupTemplate, list.content, false);
                    group.name = "Cup " + letter.type + " " + letter.cupId.ToString(CultureInfo.InvariantCulture);
                    var rect = (RectTransform)group.transform;
                    rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
                    group.Initialize("比赛", () => OpenCupNotice(letter));
                    cupNoticeGroups.Add(letter, group);
                }
                group.gameObject.SetActive(true);
                string date = letter.Day == currentDate.Date ? todayLabel :
                    string.Format(CultureInfo.InvariantCulture, daysAgoFormat, (currentDate - letter.Day).Days);
                var cup = league.CupNoticeDefinition(letter.cupId);
                string title = LegacyOpeningCupDefinition.DisplayName(cup.Name);
                string subject = letter.Personal ? Localize(title + "通知", title + " reminder") :
                    letter.Ended ? Localize(title + "赛果公告", title + " final standings") :
                    Localize(title + "即将开始", title + " is about to begin");
                group.SetCategoryLabel(Localize("比赛", "Match"));
                group.Show(true, date, subject, letter.Personal ? SecretaryName : Localize(title + "官方", title + " organizers"),
                    letter.Personal ? SecretaryPortrait : Resources.Load<Sprite>("UI/cuplogo/" + cup.Icon));
                group.SetReadState(letter.read, selected: false);
            }
        }

        private void HideCupNotice()
        {
            CloseWorldMail();
            if (shownCupNotice != null)
                cupNoticeGroups[shownCupNotice].SetReadState(shownCupNotice.read, selected: false);
            shownCupNotice = null;
            if (cupNoticePanel != null)
                cupNoticePanel.gameObject.SetActive(false);
        }

        private void OpenCupNotice(CupLetter letter)
        {
            HidePlayerReports();
            HideSponsor();
            HideWinterTransfer();
            HideRegistration();
            HideCupReward();
            HidePayroll();
            HideMemberEvent();
            message.SetActive(false);
            showingFacility = false;
            if (facilityReceipt != null)
                facilityReceipt.transform.parent.gameObject.SetActive(false);
            if (facilityGroup != null && league.FacilityMail is { } facility)
                facilityGroup.SetReadState(facility.ReportRead, selected: false);
            if (welcomeGroup >= 0)
                groups[welcomeGroup].SetReadState(league.WelcomeMail.IsRead, selected: false);
            if (cupNoticePanel == null)
                CreateCupNoticePanel();
            shownCupNotice = letter;
            bool changed = league.ReadCupNotice(letter, currentDate, false);
            cupNoticePanel.gameObject.SetActive(true);
            cupNoticeGroups[letter].SetReadState(letter.read, selected: true);
            BindCupNotice(letter);
            RefreshCupAcknowledgement();
            if (changed)
                CupRegistrationChanged?.Invoke();
        }

        private void ConfirmCupNotice()
        {
            if (shownCupNotice?.Pending != true || !league.ReadCupNotice(shownCupNotice, currentDate, true))
                return;
            RefreshCupAcknowledgement();
            CupRegistrationChanged?.Invoke();
        }

        private void RefreshCupAcknowledgement()
        {
            var letter = shownCupNotice;
            confirmCupNotice.gameObject.SetActive(!letter.Personal);
            confirmCupNotice.interactable = letter.Pending;
            confirmCupNotice.GetComponentInChildren<Text>(true).text =
                letter.Pending ? Localize("确定", "OK") : Localize("已确认", "Confirmed");
            if (confirmCupNotice.transform.childCount > 1)
                confirmCupNotice.transform.GetChild(1).gameObject.SetActive(letter.Pending);
            RefreshUnreadCount();
            LayoutGroups(true);
        }

        private void CreateCupNoticePanel()
        {
            cupNoticePanel = CreateMailPaper("Cup Announcement");
            var viewport = Rect("Cup Notice Viewport", cupNoticePanel, Vector2.zero, Vector2.one);
            viewport.offsetMin = viewport.offsetMax = Vector2.zero;
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            cupNewsScroll = cupNoticePanel.gameObject.AddComponent<ScrollRect>();
            cupNewsScroll.viewport = viewport;
            cupNewsScroll.horizontal = false;
            cupNewsScroll.movementType = ScrollRect.MovementType.Clamped;
            cupNewsScroll.scrollSensitivity = 32;
            var footer = LoadSponsorPart("SponsorMailControls", cupNoticePanel);
            footer.anchorMin = Vector2.zero;
            footer.anchorMax = Vector2.right;
            footer.sizeDelta = new Vector2(0, 50);
            footer.anchoredPosition = new Vector2(0, -50.5f);
            confirmCupNotice = footer.GetComponentInChildren<Button>();
            confirmCupNotice.name = "Confirm Cup Notice";
            confirmCupNotice.onClick.AddListener(ConfirmCupNotice);
        }

        private void ShowWorldMailEdition(DateTime viewed, int competition)
        {
            if (worldMailCover == null)
            {
                // The calendar usually lives inside the schedule window. Mail detail needs
                // its own backdrop and return control so clicks cannot reach the letter.
                worldMailCover = Rect("World Cup Mail", transform, Vector2.zero, Vector2.one);
                worldMailCover.gameObject.AddComponent<Image>().color = new Color(0.035f, 0.05f, 0.08f, 0.81f);
                worldMailShell = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/business_publicity_shell",
                    worldMailCover, "UICenter", sender.font).transform;
                worldMailShell.anchoredPosition = Vector2.zero;
                worldMailShell.Find("Time").gameObject.SetActive(false);
                worldMailShell.Find("TabsBg").gameObject.SetActive(false);
                LegacyOpeningCareerMenu.Bind(worldMailShell, "Btn_Close", "Return To Cup Letter", CloseWorldMail);
                newsWorldCup = new LegacyOpeningWorldCupView(worldMailShell, sender.font);
            }
            worldMailCover.gameObject.SetActive(true);
            worldMailCover.SetAsLastSibling();
            var size = worldMailCover.rect.size;
            float scale = size.x > 0 && size.y > 0 ? Mathf.Min(1, size.x / 1120f, size.y / 900f) : 1;
            worldMailShell.localScale = new Vector3(scale, scale, 1);
            worldMailShell.Find("Title/Text").GetComponent<Text>().text = Localize("世界赛", "World tournaments");
            newsWorldCup.ShowEdition(league, viewed, competition);
        }

        private void CloseWorldMail()
        {
            newsWorldCup?.Close();
            if (worldMailCover != null)
                worldMailCover.gameObject.SetActive(false);
        }

        private void ReadNoticeDetails()
        {
            var letter = shownCupNotice;
            if (letter == null)
                return;
            if (LegacyOpeningWorldCup.Supports(league.GameType, letter.cupId))
            {
                ShowWorldMailEdition(currentDate, letter.cupId);
            }
            else
                CupNoticeDetailsRequested?.Invoke(league.GetOpeningCupEdition(letter.cupId, letter.Year));
        }

        private void BindCupNotice(CupLetter notice)
        {
            cupCopy ??= JsonUtility.FromJson<CupMailCopy>(
                Resources.Load<TextAsset>("Configuration/LegacyOpening/CupMail").text);
            var cup = league.CupNoticeDefinition(notice.cupId);
            string name = LegacyOpeningCupDefinition.DisplayName(cup.Name);
            var (first, last, cycle) = league.CupNoticeDates(notice);
            var random = new Random(notice.Seed);
            string prefab = "Content_Cup" + (notice.Ended ? "OfiicialEnd" :
                notice.Personal ? "SecretaryStart" : "OfiicialStart");
            foreach (var part in cupPapers.Values)
                part.gameObject.SetActive(false);
            if (!cupPapers.TryGetValue(prefab, out var page))
            {
                page = LoadSponsorPart(prefab, cupNewsScroll.viewport);
                page.pivot = new Vector2(0.5f, 1);
                page.anchorMin = new Vector2(0, 1);
                page.anchorMax = Vector2.one;
                page.sizeDelta = Vector2.zero;
                page.GetComponent<VerticalLayoutGroup>().childForceExpandWidth = true;
                cupPapers.Add(prefab, page);
            }
            page.gameObject.SetActive(true);
            cupNewsScroll.content = page;
            string kind = notice.type.ToString();
            string frequency = cycle == 1 ? Localize("每年", "every year") :
                Localize($"每{cycle}年", $"every {cycle} years");
            var fields = notice.Personal ? new object[] { name } : new object[]
            {
                notice.Year, name, FormatShortDate(first), FormatShortDate(last), cup.Entrants, frequency,
                notice.names[0], notice.names[1]
            };
            string Line(int index, string condition = "None")
            {
                var options = cupCopy.lines.Where(line => line.kind == kind && line.index == index &&
                    line.condition == condition).ToArray();
                return options[random.Next(options.Length)].Format(fields);
            }

            string tier = cup.Type switch
            {
                "IC" => "IsICCup", "WORLD" => "IsWorldCup", "AREA" => "IsAERACup", _ => "IsMINICup"
            };
            var text = page.Find("CupInformation").GetComponent<Text>();
            if (!notice.Ended)
            {
                var detail = page.Find(notice.Personal ? "CupInfo/Detail" : "CupInformation/Detail").GetComponent<Button>();
                detail.onClick.RemoveAllListeners();
                detail.onClick.AddListener(ReadNoticeDetails);
                RegistrationText(detail.GetComponentInChildren<Text>(true), Localize("查看详情", "Details"), 18, TextAnchor.MiddleCenter);
                detail.GetComponent<Image>().color = new Color32(145, 167, 189, 255);
                var hit = (RectTransform)detail.transform;
                hit.anchorMin = hit.anchorMax = hit.pivot = notice.Personal ? Vector2.one : Vector2.right;
                hit.anchoredPosition = new Vector2(-10, notice.Personal ? -10 : 0);
                hit.sizeDelta = new Vector2(132, 34);
            }
            if (notice.Personal)
            {
                string history = cup.Type == "WORLD" ? tier : notice.returning ? "IsNotFristInCup" : "IsFristInCup";
                string strength = notice.higherDivision ? "HasHighLeagueLevelEnemyTeam" : "IsAllLowLeagueLevelEnemyTeam";
                text.text = Line(1, history) + (English ? " " : "") + Line(2, strength);
                var background = page.Find("CupInfo").GetComponent<Image>();
                int suffix = cup.Icon.IndexOf("bg_", StringComparison.Ordinal);
                background.sprite = suffix < 0 ? null : Resources.LoadAll<Sprite>("UI/cuplogoBg")
                    .FirstOrDefault(sprite => sprite.name == "cup_" + cup.Icon.Substring(suffix));
                background.enabled = background.sprite != null;
                var icon = page.Find("CupInfo/Icon").GetComponent<Image>();
                icon.sprite = Resources.Load<Sprite>("UI/cuplogo/" + cup.Icon);
                icon.enabled = icon.sprite != null;
                icon.preserveAspect = true;
            }
            else
            {
                string date = FormatShortDate(first);
                text.text = first == last
                    ? notice.Ended
                        ? Localize($"{name}于{date}落幕，{notice.names[0]}战队夺得冠军。",
                            $"{notice.names[0]} won the {name} on {date}.")
                        : Localize($"{name}将于{date}举行，共有{cup.Entrants}支战队参赛。",
                            $"{cup.Entrants} teams will compete in the {name} on {date}.")
                    : Line(1, tier);
                if (notice.Ended)
                {
                    var summaries = page.Cast<Transform>().Where(child => child.name == "CupInformation").ToArray();
                    summaries[1].GetComponent<Text>().text = Line(2);
                    page.Find("CupInformation (1)").GetComponent<Text>().text = Line(3);
                    ShowPodium(page, notice);
                }
                else
                {
                    text.text += "\n";
                    page.Find("title").GetComponent<Text>().text = Line(2);
                }
                ShowCupCoverage(page.Find("Medias"), notice, cup.Type, name, random);
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(page);
            cupNewsScroll.StopMovement();
            cupNewsScroll.verticalNormalizedPosition = 1;
            page.anchoredPosition = Vector2.zero;
        }

        private void ShowPodium(Transform page, CupLetter letter)
        {
            page.Find("RankText").GetComponent<Text>().text = Localize("本次杯赛名次", "Final standings");
            string[] ranks = English ? new[] { "1st", "2nd", "3rd" } : new[] { "冠军", "亚军", "季军" };
            var podium = page.Find("CupItems");
            for (int i = 0; i < 3; i++)
            {
                var item = podium.GetChild(i);
                var card = (RectTransform)item;
                card.anchorMin = card.anchorMax = new Vector2(.5f, 1);
                card.anchoredPosition = new Vector2((i - 1) * 250, -152);
                var rank = item.Find("Rank/text").GetComponent<Text>();
                rank.rectTransform.sizeDelta = new Vector2(-12, 6);
                RegistrationText(rank, ranks[i], 18, TextAnchor.MiddleCenter);
                LegacyClubBadgeView.BindOriginal(item.Find("clubicon"))
                    .ShowNamedBadge(letter.names[i], letter.badges[i], league.IdentityEditConfig.Colors);
            }
            page.Find("bestof5").GetComponent<Text>().text = Localize("本次杯赛最佳五人", "Team of the tournament");
            var players = page.Find("players");
            for (int i = 0; i < 5; i++)
            {
                var slot = players.GetChild(i);
                var player = letter.stars[i];
                slot.gameObject.SetActive(!string.IsNullOrEmpty(player.nickname));
                if (!slot.gameObject.activeSelf)
                    continue;
                foreach (var label in slot.GetComponentsInChildren<Text>(true))
                    RegistrationText(label, player.nickname, 20, TextAnchor.MiddleCenter);
                LegacyOpeningContractPortrait.Show(slot, new LegacyStarterRoster.Identity(
                    "", "", player.nickname, "", player.figure, player.custom, "", "", default));
            }
        }

        private static void ShowCupCoverage(Transform panel, CupLetter letter, string tier, string cup, Random random)
        {
            var level = cupCopy.levels.Single(row => row.level == tier);
            var media = cupCopy.icons.OrderBy(_ => random.Next()).ToArray();
            var comments = cupCopy.lines.Where(line => line.kind == letter.type.ToString() && line.index == 0)
                .OrderBy(_ => random.Next()).ToArray();
            var logos = Resources.LoadAll<Sprite>("UI/UIMediaLogo/UIMediaLogo");
            var template = panel.GetChild(0);
            var list = panel.GetComponent<VerticalLayoutGroup>();
            list.childForceExpandWidth = true;
            list.padding.bottom = 16;
            for (int i = 0; i < level.count; i++)
            {
                var item = i < panel.childCount ? panel.GetChild(i) : Instantiate(template, panel, false);
                item.gameObject.SetActive(true);
                var icon = item.Find("icon").GetComponent<Image>();
                icon.sprite = logos.FirstOrDefault(sprite => sprite.name == media[i]);
                icon.enabled = icon.sprite != null;
                icon.preserveAspect = true;
                var fields = new object[10];
                fields[0] = cup;
                fields[1] = tier;
                fields[2] = letter.names[0];
                fields[3] = letter.names[letter.Ended ? 1 : random.Next(1, letter.names.Length)];
                if (letter.Ended)
                {
                    fields[4] = letter.names[2];
                    for (int n = 0; n < letter.stars.Length; n++)
                        fields[5 + n] = letter.stars[n].nickname;
                }
                RegistrationText(item.Find("dialog").GetComponent<Text>(), comments[i].Format(fields), 20, TextAnchor.MiddleLeft);
                void Count(string path, int count)
                {
                    var label = item.Find(path).GetComponent<Text>();
                    label.rectTransform.sizeDelta = new Vector2(69, 32);
                    RegistrationText(label, count.ToString(CultureInfo.InvariantCulture), 16, TextAnchor.MiddleLeft);
                }
                Count("zan/bestof5", random.Next(level.minLike, level.maxLike));
                Count("cai/bestof5", random.Next(level.minDislike, level.maxDislike));
            }
            for (int i = level.count; i < panel.childCount; i++)
                panel.GetChild(i).gameObject.SetActive(false);
        }
    }
}
