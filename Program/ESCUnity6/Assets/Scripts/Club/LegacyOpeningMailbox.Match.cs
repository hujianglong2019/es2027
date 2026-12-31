using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using static ESportsClub.Club.LegacyTitleGameSettings;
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
        private RectTransform matchMailPanel, matchMailAnalysis, matchMailResult;
        private ScrollRect matchMailScroll;
        private Button matchMailConfirm, matchMailNext;
        private Action enterNextMatch;
        internal Func<Fixture, (string Caption, Action Enter)> NextMatchFromReceipt;
        private Notice shownMatchMail;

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
                    group.Initialize(Localize("赛事", "Matches"), () => OpenMatchMail(league.MatchMail.Visible(currentDate)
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
            enterNextMatch = null;
            if (shownMatchMail != null)
                matchMailGroups[shownMatchMail.Key].SetReadState(shownMatchMail.read, selected: false);
            CloseLetterMember();
            receiptLinks.Clear();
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
            matchMailConfirm.GetComponentInChildren<Text>().text = shownMatchMail.finance != null
                ? (shownMatchMail.Pending ? Localize("确认结算", "Settle") : Localize("已结算", "Settled"))
                : (shownMatchMail.Pending ? Localize("确定", "OK") : Localize("已确定", "Confirmed"));
            matchMailConfirm.transform.GetChild(1).gameObject.SetActive(shownMatchMail.Pending);
            enterNextMatch = null;
            if (!shownMatchMail.Pending && shownMatchMail.type == Email.MatchResult &&
                shownMatchMail.Day == currentDate.Date && NextMatchFromReceipt != null)
            {
                var next = NextMatchFromReceipt(league.MatchMail.FindFixture(shownMatchMail));
                enterNextMatch = next.Enter;
                if (enterNextMatch != null)
                    matchMailNext.GetComponentInChildren<Text>(true).text = next.Caption;
            }
            matchMailNext.gameObject.SetActive(enterNextMatch != null);
        }

        private void ShowMatchMailAnalysis(Fixture fixture, DateTime delivery)
        {
            bool fps = league.GameType == LegacyOpeningConfig.Game.FPS;
            var opponent = league.GetAiAgedTeam(league.GetMatchTeam(fixture.Team2Id), delivery);
            var title = fixture.IsRelegationPlayoff ? Localize("下一场比赛（保级赛）", "Relegation playoff vs") :
                fixture.IsPromotionPlayoff ? Localize("下一场比赛（晋级赛）", "Promotion playoff vs") : Localize("下一场比赛", "Next Match vs");
            MatchMailText(matchMailAnalysis, "NextTeam/value", $"{title} {opponent.Name}");
            MatchMailClub(matchMailAnalysis.Find("NextTeam/clubicon"), opponent, showName: false);
            MatchMailText(matchMailAnalysis, "KeyPlayer/keyplayer", Localize("关键选手", "Key Player"));
            MatchMailText(matchMailAnalysis, "DetailMember/guess", Localize("预测首发阵容", "Starters Prediction"));
            MatchMailText(matchMailAnalysis, "DetailMember/zhanshu/plan", Localize("擅长战术", "Possible Tactics"));
            MatchMailText(matchMailAnalysis, "Recent/rencentPerformence", Localize("最近表现", "Recent Performance"));

            var key = league.MatchMailKeyPlayer(fixture, delivery);
            var info = matchMailAnalysis.Find("KeyPlayer/bg/person");
            var keyHead = info.Find("Head");
            MatchMailFace(keyHead, key);
            var identity = key.Draft.PlayerIdentity;
            var name = MatchMailMemberName(keyHead, key);
            name.rectTransform.sizeDelta = new Vector2(246, 32);
            name.rectTransform.anchoredPosition = new Vector2(179, 34);
            name.alignment = TextAnchor.MiddleLeft;
            var flag = info.Find("nation/img_nation").GetComponent<Image>();
            flag.transform.parent.gameObject.SetActive(true);
            LegacyRosterPortraits.ShowNationFlag(flag, identity.Nation);
            var origin = MatchMailLabel(flag.transform.Find("nationName"), LegacyRegionLabels.Origin(
                league.IdentityEditConfig.DisplayNation(identity.Nation, identity.Nation), identity.Nation, identity.Region), 18);
            origin.alignment = TextAnchor.MiddleLeft;
            var positions = info.Find("Position/Position");
            string[] named = key.Draft.Positions.Select(position => fps ? LegacyOpeningFpsPresentation.RoleLabel(position) :
                LegacyOpeningCoachView.TrainingPositionName(position)).ToArray();
            for (int index = 0; index < 3; index++)
            {
                var position = positions.Find($"Position{index + 1}");
                position.gameObject.SetActive(index < named.Length);
                if (index < named.Length)
                    RoleLabel(position.Find("Text") ?? position, named[index]);
            }
            RoleLabel(info.Find("start/Text"), opponent.Members.Take(5).Any(member => member.Id == key.Id)
                ? Localize("首发", "Starter") : Localize("替补", "Bench"));

            void RoleLabel(Transform cell, string value)
            {
                var field = MatchMailLabel(cell, value, 16);
                field.color = Color.black;
                field.verticalOverflow = VerticalWrapMode.Overflow;
                field.horizontalOverflow = HorizontalWrapMode.Overflow;
            }

            (int Kills, int Deaths, int Assists)? kda = fps ? league.GetFpsMailSeasonKda(fixture, key.Id, delivery) :
                league.MatchMailSeasonKda(fixture, key.Id, delivery);
            var statistic = matchMailAnalysis.Find("KeyPlayer/bg/UICompetitionKDA");
            MatchMailKda(statistic, "Kill", Localize("击杀", "Kills"), kda?.Kills);
            MatchMailKda(statistic, "Death", Localize("死亡", "Deaths"), kda?.Deaths);
            MatchMailKda(statistic, "Assist", Localize("助攻", "Assists"), kda?.Assists);
            MatchMailKda(statistic, "Rating", Localize("评分", "Rating"), fps ? null : 0);
            var lineup = matchMailAnalysis.Find("DetailMember/bg");
            for (int index = 0; index < lineup.childCount && index < opponent.Members.Count; index++)
            {
                var slot = lineup.GetChild(index);
                var player = opponent.Members[index];
                MatchMailFace(slot, player);
                MatchMailMemberName(slot, player);
                LegacyOpeningSocialPanel.Wire(slot, "Inspect Predicted Starter " + index,
                    () => InspectPredictedStarter(fixture, player.Id));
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
                MatchMailText(row, "leagueIcon/phase", FormattableString.Invariant($"{LegacyTitleGameSettings.FormatShortDate(match.Date)}  {Localize("联赛", "League")}"));
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(matchMailAnalysis);
            ResizeMatchMailScroll(matchMailAnalysis.rect.height);
        }

        private void ShowMatchMailResult(Fixture fixture)
        {
            var section = matchMailResult.Find("GameResult");
            var body = section.Find("Mask0");
            var items = body.Find("Items");
            var games = league.GetMobaGames(fixture);
            var fpsGames = league.GetFpsGames(fixture);
            int gameCount = fpsGames.Count > 0 ? fpsGames.Count : games.Count;
            EnsureMatchMailRows(matchMailGameRows, items, gameCount);
            for (int index = 0; index < gameCount; index++)
            {
                var fps = fpsGames.Count > 0 ? fpsGames[index] : null;
                var game = fps == null ? games[index] : null;
                var row = matchMailGameRows[index];
                var score = row.Find("GameObject");
                var archived = fps == null ? new LegacyOpeningLeague.ArchivedGame(game) : new LegacyOpeningLeague.ArchivedGame(fps);
                var first = archived.Club(league, 0);
                var second = archived.Club(league, 1);
                MatchMailClub(score.Find("clubicon1"), first.name, first.badge);
                MatchMailClub(score.Find("clubicon2"), second.name, second.badge);
                MatchMailText(score, "Text", fps != null
                    ? FormattableString.Invariant($"{fps.PlayerRounds} - {fps.OpponentRounds}")
                    : game.WinnerSide == 0 ? "1 - 0" : "0 - 1");
                var data = row.Find("GameStat").GetComponent<Button>();
                data.name = "GameStat";
                bool showData = fps != null || game?.Statistics != null;
                data.gameObject.SetActive(showData);
                bool canReplay = fps?.Replay != null || game?.CanReplay == true;
                score.localPosition = new Vector3(!showData && !canReplay ? 150 : 0, 0, 0);
                var video = row.Find("GameVideo").GetComponent<Button>();
                video.gameObject.SetActive(canReplay);
                ClubLetterText(video.transform, "Text", Localize("比赛录像", "Replay"));
                video.onClick.RemoveAllListeners();
                if (fps != null)
                    video.onClick.AddListener(() => MatchMailFpsReplayRequested?.Invoke(fps));
                else
                    video.onClick.AddListener(() => MatchMailReplayRequested?.Invoke(game));
                ClubLetterText(data.transform, "Text", Localize("比赛数据", "Stats"));
                data.onClick.RemoveAllListeners();
                if (fps != null)
                    data.onClick.AddListener(() => MatchMailFpsResultRequested?.Invoke(fps));
                else
                    data.onClick.AddListener(() => MatchMailStatisticsRequested?.Invoke(game));
            }

            ShowReceipt(fixture, gameCount);
        }

        private void EnsureMatchMailRows(List<Transform> rows, Transform collection, int count)
        {
            Transform template = collection.GetChild(0);
            for (int index = rows.Count; index < count; index++)
                rows.Add(Instantiate(template, collection, false));
            for (int index = 0; index < rows.Count; index++)
                rows[index].gameObject.SetActive(index < count);
        }

        private void MatchMailKda(Transform root, string path, string title, int? value)
        {
            var label = root.Find(path);
            label.GetComponent<Text>().text = title;
            MatchMailText(label, "Value", value?.ToString("0.0", CultureInfo.InvariantCulture) ?? "—");
        }

        private static void MatchMailText(Transform root, string path, string value) =>
            root.Find(path).GetComponent<Text>().text = value;

        private Text MatchMailLabel(Transform slot, string text, int size)
        {
            var label = slot.GetComponent<Text>() ?? slot.gameObject.AddComponent<Text>();
            label.font = sender.font;
            label.fontSize = size;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.raycastTarget = false;
            label.enabled = true;
            label.supportRichText = false;
            label.resizeTextForBestFit = true;
            label.resizeTextMaxSize = size;
            label.resizeTextMinSize = 10;
            label.text = text;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            return label;
        }

        private Text MatchMailMemberName(Transform slot, LegacyOpeningLeague.LeagueMember member)
        {
            var name = slot.Cast<Transform>().First(child => child.name == "name" && child.gameObject.activeSelf);
            return MatchMailLabel(name, member.Draft.PlayerIdentity.Nickname, 18);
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
            LegacyClubBadgeView.BindOriginal(root).ShowFigure(badgeFigure, league.IdentityEditConfig.Colors);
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

            var footer = InstantiateMatchMailPart("UI/Club/SponsorMail/SponsorMailControls", matchMailPanel);
            footer.anchorMin = Vector2.zero;
            footer.anchorMax = Vector2.right;
            footer.sizeDelta = new Vector2(0, 50);
            footer.anchoredPosition = new Vector2(0, -50.5f);
            matchMailConfirm = footer.GetComponentInChildren<Button>();
            matchMailNext = Instantiate(matchMailConfirm, footer, false);
            matchMailNext.name = "Next Match From Receipt";
            ((RectTransform)matchMailNext.transform).anchoredPosition += Vector2.left * 165f;
            matchMailNext.transform.GetChild(1).gameObject.SetActive(false);
            var label = matchMailNext.GetComponentInChildren<Text>(true);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = label.fontSize;
            matchMailNext.onClick.AddListener(() => enterNextMatch?.Invoke());
            matchMailNext.gameObject.SetActive(false);
            matchMailConfirm.onClick.AddListener(ConfirmMatchMail);
        }
    }
}
