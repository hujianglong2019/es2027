using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Fixture = ESportsClub.Club.LegacyOpeningLeague.PlayerFixture;
using Notice = ESportsClub.Club.LegacyOpeningMatchMail.Notice;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private readonly Dictionary<(Email Type, long Ticks, int Season, int Match), LegacyOpeningMailGroup> matchMailGroups = new();
        private readonly List<Transform> matchMailRecentRows = new();
        private readonly List<Transform> matchMailGameRows = new();
        private RectTransform matchMailPanel, matchMailAnalysis, matchMailResult, matchMailCash, matchMailFans;
        private ScrollRect matchMailScroll;
        private Button matchMailConfirm;
        private Notice shownMatchMail;
        private bool matchMailResultExpanded;

        internal event Action MatchMailChanged;
        internal event Action<LegacyOpeningMobaResult> MatchMailStatisticsRequested, MatchMailReplayRequested;
        internal event Action<LegacyOpeningFpsMatchResult> MatchMailFpsResultRequested, MatchMailFpsReplayRequested;

        private void RefreshMatchMailGroups()
        {
            foreach (var group in matchMailGroups.Values)
                group.gameObject.SetActive(false);
            if (category.value is not (0 or CupCompetitionCategory))
                return;

            foreach (var notice in league.MatchMail.Visible(currentDate))
            {
                if (!matchMailGroups.TryGetValue(notice.Key, out var group))
                {
                    var key = notice.Key;
                    group = Instantiate(groupTemplate, list.content, false);
                    group.name = notice.type == Email.MatchPreAnalyze ? "Match Analysis Mail Row" : "Match Result Mail Row";
                    group.Initialize("赛事", () => OpenMatchMail(league.MatchMail.Visible(currentDate)
                        .FirstOrDefault(item => item.Key == key)));
                    matchMailGroups.Add(key, group);
                }
                group.gameObject.SetActive(true);
                string date = notice.Day == currentDate.Date ? todayLabel :
                    string.Format(CultureInfo.InvariantCulture, daysAgoFormat, (currentDate.Date - notice.Day).Days);
                group.Show(true, date, league.MatchMail.Title(notice), SecretaryName, SecretaryPortrait);
                group.SetReadState(notice.read, selected: false);
            }
        }

        private void HideMatchMail()
        {
            if (shownMatchMail != null)
                matchMailGroups[shownMatchMail.Key].SetReadState(shownMatchMail.read, selected: false);
            shownMatchMail = null;
            if (matchMailPanel != null)
                matchMailPanel.gameObject.SetActive(false);
        }

        private void OpenMatchMail(Notice notice)
        {
            if (notice == null)
                return;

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
            if (facilityGroup != null && league.FacilityMail is { } report)
                facilityGroup.SetReadState(report.ReportRead, selected: false);
            if (welcomeGroup >= 0)
                groups[welcomeGroup].SetReadState(league.WelcomeMail.IsRead, selected: false);

            if (matchMailPanel == null)
                CreateMatchMailPanel();
            shownMatchMail = notice;
            bool changed = league.MatchMail.MarkRead(notice);
            matchMailGroups[notice.Key].SetReadState(read: true, selected: true);
            matchMailPanel.gameObject.SetActive(true);
            bool analyze = notice.type == Email.MatchPreAnalyze;
            matchMailAnalysis.gameObject.SetActive(analyze);
            matchMailResult.gameObject.SetActive(!analyze);
            matchMailConfirm.name = analyze ? "Confirm Match Analysis Mail" : "Confirm Match Result Mail";
            var fixture = league.MatchMail.FindFixture(notice);
            if (analyze)
                ShowMatchMailAnalysis(fixture, notice.Day);
            else
                ShowMatchMailResult(fixture);
            SetMatchMailConfirmState();
            matchMailScroll.StopMovement();
            matchMailScroll.verticalNormalizedPosition = 1;
            RefreshUnreadCount();
            if (changed)
                MatchMailChanged?.Invoke();
            if (notice.Pending && league.Settings.IsEmailAutoConfirmed(notice.type))
                StartCoroutine(AutoConfirmMatchMail(notice));
        }

        private System.Collections.IEnumerator AutoConfirmMatchMail(Notice notice)
        {
            yield return null;
            if (shownMatchMail == notice)
                ConfirmMatchMail();
        }

        private void ConfirmMatchMail()
        {
            if (!league.MatchMail.TryAcknowledgeOn(shownMatchMail, currentDate))
                return;
            if (shownMatchMail.type == Email.MatchResult)
                ShowMatchFollowers();
            matchMailGroups[shownMatchMail.Key].SetReadState(read: true, selected: true);
            SetMatchMailConfirmState();
            RefreshUnreadCount();
            MatchMailChanged?.Invoke();
        }

        private void SetMatchMailConfirmState()
        {
            matchMailConfirm.interactable = shownMatchMail.Pending;
            matchMailConfirm.GetComponentInChildren<Text>().text = shownMatchMail.Pending ? "确定" : "已确定";
            matchMailConfirm.transform.GetChild(1).gameObject.SetActive(shownMatchMail.Pending);
        }

        private void ShowMatchMailAnalysis(Fixture fixture, DateTime delivery)
        {
            bool fps = league.GameType == LegacyOpeningConfig.Game.FPS;
            var opponent = league.GetMatchTeam(fixture.Team2Id);
            var title = fixture.IsRelegationPlayoff ? "下一场比赛（保级赛）" :
                fixture.IsPromotionPlayoff ? "下一场比赛（晋级赛）" : "下一场比赛";
            MatchMailText(matchMailAnalysis, "NextTeam/value", $"{title} {opponent.Name}");
            MatchMailClub(matchMailAnalysis.Find("NextTeam/clubicon"), opponent, showName: false);
            MatchMailText(matchMailAnalysis, "KeyPlayer/keyplayer", "关键选手");
            MatchMailText(matchMailAnalysis, "DetailMember/guess", "预测首发阵容");
            MatchMailText(matchMailAnalysis, "DetailMember/zhanshu/plan", "擅长战术");
            MatchMailText(matchMailAnalysis, "Recent/rencentPerformence", "最近表现");

            var key = league.MatchMailKeyPlayer(fixture, delivery);
            var info = matchMailAnalysis.Find("KeyPlayer/bg/person");
            var keyHead = info.Find("Head");
            MatchMailFace(keyHead, key);
            MatchMailMemberName(keyHead, key);
            info.Find("nation").gameObject.SetActive(false);
            var positions = info.Find("Position/Position");
            string[] named = key.Draft.Positions.Select(position => fps ? FpsMailPosition(position) :
                LegacyOpeningCoachView.TrainingPositionName(position)).ToArray();
            for (int index = 0; index < 3; index++)
            {
                var position = positions.Find($"Position{index + 1}");
                position.gameObject.SetActive(index < named.Length);
                if (index < named.Length)
                    MatchMailLabel(position.Find("Text") ?? position, named[index], 16);
            }
            MatchMailText(info, "start/Text", opponent.Members.Take(5).Any(member => member.Id == key.Id) ? "首发" : "替补");

            (int Kills, int Deaths, int Assists)? kda = fps ? league.GetFpsMailSeasonKda(fixture, key.Id, delivery) :
                league.MatchMailSeasonKda(fixture, key.Id, delivery);
            var statistic = matchMailAnalysis.Find("KeyPlayer/bg/UICompetitionKDA");
            MatchMailKda(statistic, "Kill", "击杀", kda?.Kills);
            MatchMailKda(statistic, "Death", "死亡", kda?.Deaths);
            MatchMailKda(statistic, "Assist", "助攻", kda?.Assists);
            MatchMailKda(statistic, "Rating", "评分", fps ? null : 0);
            var lineup = matchMailAnalysis.Find("DetailMember/bg");
            for (int index = 0; index < lineup.childCount && index < opponent.Members.Count; index++)
            {
                var slot = lineup.GetChild(index);
                MatchMailFace(slot, opponent.Members[index]);
                MatchMailMemberName(slot, opponent.Members[index]);
            }

            var history = league.MatchMailHistory(delivery).ToArray();
            var recent = matchMailAnalysis.Find("Recent/Items");
            EnsureMatchMailRows(matchMailRecentRows, recent, history.Length);
            for (int index = 0; index < history.Length; index++)
            {
                var match = history[index];
                var row = matchMailRecentRows[index];
                var score = league.MatchMail.SeriesScore(match);
                MatchMailText(row, "Text", league.GetMatchTeam(match.Team1Id).Name);
                MatchMailText(row, "vs", $"{score.Blue} - {score.Red}");
                MatchMailText(row, "Text (2)", league.GetMatchTeam(match.Team2Id).Name);
                MatchMailText(row, "leagueIcon/phase", FormattableString.Invariant($"{LegacyTitleGameSettings.FormatShortDate(match.Date)}  联赛"));
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(matchMailAnalysis);
            ResizeMatchMailScroll(matchMailAnalysis.rect.height);
        }

        private void ShowMatchMailResult(Fixture fixture)
        {
            var section = matchMailResult.Find("GameResult");
            MatchMailText(section, "title0/Text", "比赛结果");
            var settlement = shownMatchMail.finance;
            matchMailCash.gameObject.SetActive(settlement != null);
            if (settlement != null)
            {
                string Money(long amount) => LegacyTitleGameSettings.FormatMoney(amount);
                matchMailCash.GetComponent<Text>().text = $"比赛收入 {Money(settlement.revenue)}    " +
                    $"胜场奖金 {Money(settlement.bonus)}    净额 {Money(settlement.Net)}    信用币 +{settlement.credit}";
            }
            ShowMatchFollowers();
            var body = section.Find("Mask0");
            var items = body.Find("Items");
            var games = league.GetMobaGames(fixture);
            var fps = league.GetFpsMatchResult(fixture);
            int gameCount = fps != null ? 1 : games.Count;
            EnsureMatchMailRows(matchMailGameRows, items, gameCount);
            var first = league.GetMatchTeam(fixture.Team1Id);
            var second = league.GetMatchTeam(fixture.Team2Id);
            for (int index = 0; index < gameCount; index++)
            {
                var game = fps == null ? games[index] : null;
                var row = matchMailGameRows[index];
                var score = row.Find("GameObject");
                MatchMailClub(score.Find("clubicon1"), fps?.Statistics?.FirstTeam.Name ?? fps?.Replay?.FirstTeam.Name ?? first.Name,
                    fps?.Statistics?.FirstTeam.BadgeFigure ?? fps?.Replay?.FirstTeam.BadgeFigure ?? first.BadgeFigure);
                MatchMailClub(score.Find("clubicon2"), fps?.Statistics?.SecondTeam.Name ?? fps?.Replay?.SecondTeam.Name ?? second.Name,
                    fps?.Statistics?.SecondTeam.BadgeFigure ?? fps?.Replay?.SecondTeam.BadgeFigure ?? second.BadgeFigure);
                MatchMailText(score, "Text", fps != null
                    ? FormattableString.Invariant($"{fps.PlayerRounds} - {fps.OpponentRounds}")
                    : game.WinnerSide == 0 ? "1 - 0" : "0 - 1");
                var data = row.Find("GameStat").GetComponent<Button>();
                data.name = "GameStat";
                bool showData = fps != null || game?.Statistics != null;
                data.gameObject.SetActive(showData);
                bool canReplay = fps?.Replay != null || game?.Replay?.CanPlay(game.FinishedTick) == true;
                score.localPosition = new Vector3(!showData && !canReplay ? 150 : 0, 0, 0);
                var video = row.Find("GameVideo").GetComponent<Button>();
                video.gameObject.SetActive(canReplay);
                if (fps != null)
                    MatchMailText(video.transform, "Text", "比赛录像");
                video.onClick.RemoveAllListeners();
                if (fps != null)
                    video.onClick.AddListener(() => MatchMailFpsReplayRequested?.Invoke(fps));
                else
                    video.onClick.AddListener(() => MatchMailReplayRequested?.Invoke(game));
                MatchMailText(data.transform, "Text", "比赛数据");
                data.onClick.RemoveAllListeners();
                if (fps != null)
                    data.onClick.AddListener(() => MatchMailFpsResultRequested?.Invoke(fps));
                else
                    data.onClick.AddListener(() => MatchMailStatisticsRequested?.Invoke(game));
            }

            matchMailResultExpanded = true;
            var toggle = section.Find("title0/Button").GetComponent<Button>();
            toggle.onClick.RemoveAllListeners();
            toggle.onClick.AddListener(() =>
            {
                matchMailResultExpanded = !matchMailResultExpanded;
                ResizeMatchMailResult(body, toggle.transform, gameCount);
            });
            ResizeMatchMailResult(body, toggle.transform, gameCount);
        }

        private void ResizeMatchMailResult(Transform body, Transform arrow, int games)
        {
            body.gameObject.SetActive(matchMailResultExpanded);
            arrow.localEulerAngles = new Vector3(0, 0, matchMailResultExpanded ? 0 : 180);
            float height = 42 * games + 5 * Math.Max(0, games - 1);
            ((RectTransform)body).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            float contentHeight = 36 + (matchMailResultExpanded ? height : 0);
            matchMailCash.anchoredPosition = new Vector2(0, -contentHeight - 8);
            if (matchMailCash.gameObject.activeSelf)
                contentHeight += 40;
            matchMailFans.anchoredPosition = new Vector2(0, -contentHeight - 8);
            if (matchMailFans.gameObject.activeSelf)
                contentHeight += matchMailFans.rect.height + 12;
            ResizeMatchMailScroll(contentHeight);
        }

        private void ShowMatchFollowers()
        {
            var changes = shownMatchMail.followers;
            matchMailFans.gameObject.SetActive(changes is { Length: > 0 });
            if (changes is not { Length: > 0 })
                return;

            static string Signed(int amount) => amount.ToString("+#,0;-#,0;0", CultureInfo.InvariantCulture);
            string total = league.ClubFollowers(currentDate).ToString("N0", CultureInfo.InvariantCulture);
            var lines = changes.Select(row =>
            {
                int amount = shownMatchMail.acknowledged ? row.applied : row.Quoted;
                string audience = row.audienceAmount == 0 ? "" : $"    观众好感 {Signed(row.audienceAmount)}";
                return $"{row.name}    {Signed(amount)}{audience}";
            });
            matchMailFans.GetComponent<Text>().text = $"战队粉丝 {total}   选手粉丝变化\n" + string.Join("\n", lines);
            matchMailFans.sizeDelta = new Vector2(0, 23 * (changes.Length + 1));
        }

        private void EnsureMatchMailRows(List<Transform> rows, Transform collection, int count)
        {
            Transform template = collection.GetChild(0);
            for (int index = rows.Count; index < count; index++)
                rows.Add(Instantiate(template, collection, false));
            for (int index = 0; index < rows.Count; index++)
                rows[index].gameObject.SetActive(index < count);
        }

        private static string FpsMailPosition(string position) => position switch
        {
            "EntryFragger" => "突破手",
            "Support" => "辅助",
            "Lurker" => "自由人",
            "IGL" => "指挥",
            "Sniper" => "狙击手",
            _ => position
        };

        private void MatchMailKda(Transform root, string path, string title, int? value)
        {
            var label = root.Find(path);
            label.GetComponent<Text>().text = title;
            MatchMailText(label, "Value", value?.ToString("0.0", CultureInfo.InvariantCulture) ?? "—");
        }

        private static void MatchMailText(Transform root, string path, string value) =>
            root.Find(path).GetComponent<Text>().text = value;

        private void MatchMailLabel(Transform slot, string text, int size)
        {
            var label = slot.GetComponent<Text>() ?? slot.gameObject.AddComponent<Text>();
            label.font = sender.font;
            label.fontSize = size;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.raycastTarget = false;
            label.text = text;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        private void MatchMailMemberName(Transform slot, LegacyOpeningLeague.LeagueMember member)
        {
            var name = slot.Cast<Transform>().First(child => child.name == "name" && child.gameObject.activeSelf);
            MatchMailLabel(name, member.Draft.PlayerIdentity.Nickname, 18);
        }

        private static void MatchMailFace(Transform root, LegacyOpeningLeague.LeagueMember member)
        {
            var identity = member.Draft.PlayerIdentity;
            var face = LegacyRosterPortraits.ResolveFace(identity.Figure);
            void Layer(string name, Sprite sprite)
            {
                var image = root.Find(name).GetComponent<Image>();
                image.sprite = sprite;
                image.enabled = sprite != null;
            }

            bool custom = !string.IsNullOrEmpty(identity.CustomFigure);
            if (root.Find("eyebrows") == null)
            {
                foreach (var name in new[] { "eyes", "eyebrows" })
                {
                    var image = Instantiate(root.Find("glass"), root, false);
                    image.name = name;
                    image.SetSiblingIndex(root.Find("glass").GetSiblingIndex());
                }
            }
            Layer("head", custom ? LegacyRosterPortraits.ResolvePlayer(identity.CustomFigure) : face.Head);
            Layer("hair", custom ? null : face.Hair);
            Layer("bread", custom ? null : face.Beard);
            Layer("eyebrows", custom ? null : face.Brows);
            Layer("eyes", custom ? null : face.Eyes);
            Layer("glass", custom ? null : face.Glasses);
        }

        private void MatchMailClub(Transform root, LegacyOpeningLeague.LeagueTeam team, bool showName = true) =>
            MatchMailClub(root, team.Name, team.BadgeFigure, showName);

        private void MatchMailClub(Transform root, string teamName, string badgeFigure, bool showName = true)
        {
            var parts = badgeFigure.Split('_').Select(value => int.Parse(value, CultureInfo.InvariantCulture)).ToArray();
            var colors = league.IdentityEditConfig.Colors;
            void Layer(Image image, string sprite, Color color)
            {
                image.sprite = Resources.Load<Sprite>("UI/ClubIcons/" + sprite);
                image.color = color;
            }
            Layer(root.GetComponent<Image>(), $"club_icon_frame_{parts[0]}_base", colors[parts[2]]);
            Layer(root.Find("di2").GetComponent<Image>(), $"club_icon_frame_{parts[0]}_layer_{parts[1]}", colors[parts[3]]);
            Layer(root.Find("logo").GetComponent<Image>(), $"club_icon_logo_{parts[4]}", colors[parts[5]]);
            Layer(root.Find("kuang").GetComponent<Image>(), $"club_icon_frame_{parts[0]}", Color.white);
            var name = root.Find("name");
            name.gameObject.SetActive(showName);
            if (showName)
                MatchMailLabel(name, teamName, 18);
        }

        private RectTransform InstantiateMatchMailPart(string path, Transform parent)
        {
            var part = Instantiate(Resources.Load<GameObject>(path), parent, false);
            part.name = path.Substring(path.LastIndexOf('/') + 1);
            foreach (var label in part.GetComponentsInChildren<Text>(true))
                label.font = sender.font;
            return (RectTransform)part.transform;
        }

        private void ResizeMatchMailScroll(float height) =>
            matchMailScroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);

        private RectTransform CreateResultSummary(string name)
        {
            var summary = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            summary.SetParent(matchMailResult, false);
            summary.anchorMin = new Vector2(0.07f, 1);
            summary.anchorMax = new Vector2(0.93f, 1);
            summary.pivot = new Vector2(0.5f, 1);
            summary.sizeDelta = new Vector2(0, 32);
            MatchMailLabel(summary, "", 17);
            var text = summary.GetComponent<Text>();
            text.color = sender.color;
            text.alignment = TextAnchor.UpperLeft;
            return summary;
        }

        private void CreateMatchMailPanel()
        {
            matchMailPanel = CreateMailPaper("Original Match Mail");
            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            viewport.SetParent(matchMailPanel, false);
            FitBody(viewport);
            var content = new GameObject("Match Mail Body", typeof(RectTransform)).GetComponent<RectTransform>();
            content.SetParent(viewport, false);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(0.5f, 1);
            content.offsetMin = content.offsetMax = Vector2.zero;
            matchMailScroll = matchMailPanel.gameObject.AddComponent<ScrollRect>();
            matchMailScroll.horizontal = false;
            matchMailScroll.movementType = ScrollRect.MovementType.Clamped;
            matchMailScroll.viewport = viewport;
            matchMailScroll.content = content;
            matchMailAnalysis = InstantiateMatchMailPart("UI/Club/MatchMail/Content_PreGameAnelyze", content);
            matchMailResult = InstantiateMatchMailPart("UI/Club/MatchMail/Content_GameEndResult", content);
            matchMailResult.anchoredPosition = Vector2.zero;
            matchMailCash = CreateResultSummary("Match Finance Summary");
            matchMailFans = CreateResultSummary("Match Followers Summary");

            var footer = InstantiateMatchMailPart("UI/Club/SponsorMail/SponsorMailControls", matchMailPanel);
            footer.anchorMin = Vector2.zero;
            footer.anchorMax = Vector2.right;
            footer.sizeDelta = new Vector2(0, 50);
            footer.anchoredPosition = new Vector2(0, -50.5f);
            matchMailConfirm = footer.GetComponentInChildren<Button>();
            matchMailConfirm.onClick.AddListener(ConfirmMatchMail);
        }
    }
}
