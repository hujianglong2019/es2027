using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ESportsClub.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using MapPlayer = ESportsClub.Club.LegacyOpeningFpsScorecard.Player;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal static class LegacyOpeningFpsPresentation
    {
        internal static string LineupCondition(LegacyOpeningLeague league, Member member)
        {
            string stamina = $"{member.Draft.Endurance}/{member.Draft.Growth.Endurance}";
            string morale = LegacyOpeningTeamRelations.MoraleName(league.TeamRelations.GetMoraleState(member.Id));
            return Localize($"体力 {stamina}  ·  士气 {morale}", $"Stamina {stamina}  ·  Morale {morale}");
        }

        [Serializable]
        private sealed class MediaCopy
        {
            public MediaLine[] lines;
        }

        [Serializable]
        private sealed class MediaLine
        {
            public string key, text;
        }

        private static Dictionary<string, string> mediaCopy;
        internal static string SideName(bool defense) =>
            defense ? Localize("反恐精英", "CT") : Localize("恐怖分子", "T");
        internal static GameObject Load(string resource, Transform parent)
        {
            var page = UnityEngine.Object.Instantiate(Resources.Load<GameObject>($"UI/Club/{resource}"), parent, false);
            // Only translate authored captions before binding any team or player names.
            if (English && resource.StartsWith("fps_", StringComparison.Ordinal))
                foreach (var label in page.GetComponentsInChildren<Text>(true))
                    label.text = label.text switch
                    {
                        "比赛地图" => "Match map",
                        "查看地图战术详细对比" => "Compare map tactics",
                        "对方实力" => "Opponent strength",
                        "开始比赛" => "Start match",
                        "我方实力" => "Team strength",
                        "战术实力对比" => "Tactics comparison",
                        "线上赛" => "Online match",
                        "最近没有比赛" => "No recent matches",
                        "爆头率" => "Headshots %",
                        "击杀" => "Kills",
                        "结束" => "Finish",
                        "狙击枪命中率" => "Sniper accuracy",
                        "命中率" => "Accuracy",
                        "评分" => "Rating",
                        "伤害总计" => "Total damage",
                        "首发" => "Starters",
                        "数据统计" => "Statistics",
                        "死亡" => "Deaths",
                        "助攻" => "Assists",
                        "最佳选手" => "MVP",
                        "本局采用战术" => "Round tactics",
                        "本局经济" => "Round economy",
                        "本局总评" => "Round review",
                        "点击任意位置可以暂定自动倒计时" or "点击任意位置可以暂停自动倒计时" => "Click anywhere to pause the countdown",
                        "历史比分" => "Score history",
                        "选手实力" => "Player strength",
                    "选手名" => "Player",
                        "战术设置" => "Tactics",
                        "战术威力" => "Tactic strength",
                        "下一局经济" => "Next round funds",
                        "选择下一局起枪倾向" => "Next round buy plan",
                        "选择下一局战术" => "Next round tactics",
                        "跳过比赛" => "Skip match",
                        "反恐精英 VS 恐怖分子" => "CT vs T",
                        _ => label.text
                    };
            return page;
        }

        internal static Text Label(Transform parent, string path) => parent.Find(path).GetComponent<Text>();

        internal static string RoleLabel(string role) => LegacyTitleGameSettings.Position(role, role switch
        {
            "EntryFragger" => "突破手",
            "Support" => "辅助",
            "Lurker" => "自由人",
            "IGL" => "指挥",
            "Sniper" => "狙击手",
            _ => role
        });

        internal static string ViewSlotCaption(int slot)
        {
            string role = RoleLabel(LegacyStarterRoster.FpsSlots[slot]);
            return Localize($"改看{role}", $"View {role}");
        }

        internal static void Badge(Transform parent, string path, LegacyOpeningLeague.LeagueTeam team,
            LegacyOpeningLeague league, bool named = true)
        {
            Badge(parent, path, team.Name, team.BadgeFigure, league, named);
        }

        private static void Badge(Transform parent, string path, string name, string figure,
            LegacyOpeningLeague league, bool named)
        {
            var badge = parent.Find(path).GetComponent<LegacyClubBadgeView>();
            if (named)
                badge.ShowNamedBadge(name, figure, league.IdentityEditConfig.Colors);
            else
                badge.ShowFigure(figure, league.IdentityEditConfig.Colors);
        }

        // Both UIPerGame overviews use UICompetitionScheduleItem's two UIClubIcon.ai_club links.
        internal static Action BindPregameClubs(Transform overview, Font font, LegacyOpeningLeague league,
            LegacyOpeningLeague.PlayerFixture fixture, DateTime day, Action changed) =>
            BindPregameClubs(overview.parent, overview.Find("overview/clubicon1/club").GetComponent<TMP_Text>(),
                overview.Find("overview/clubicon2/club").GetComponent<TMP_Text>(), font, league, fixture, day, changed);

        internal static Action BindPregameClubs(Transform content, Graphic firstName, Graphic secondName, Font font,
            LegacyOpeningLeague league, LegacyOpeningLeague.PlayerFixture fixture, DateTime day, Action changed)
        {
            var page = content.parent;
            Action closeTeam = null;
            var unbindFirst = Bind(firstName, fixture.Team1Id);
            var unbindSecond = Bind(secondName, fixture.Team2Id);
            return () =>
            {
                closeTeam?.Invoke();
                unbindFirst();
                unbindSecond();
            };

            Action Bind(Graphic name, int teamId)
            {
                name.raycastTarget = true;
                if (name is TMP_Text title)
                    title.fontStyle |= FontStyles.Underline;
                else
                {
                    // UIPerGameCupRecordItem uses centred Text in the converted template. Keep the
                    // rest of its wide name columns available for the containing map/game report.
                    name.color = new Color32(110, 235, 255, 255);
                    float inset = Mathf.Max(0f, (name.rectTransform.rect.width - ((Text)name).preferredWidth - 12f) * .5f);
                    name.raycastPadding = new Vector4(inset, 0, inset, 0);
                }
                var link = name.GetComponent<Button>() ?? name.gameObject.AddComponent<Button>();
                link.targetGraphic = name;
                link.onClick.AddListener(Open);
                return () => link.onClick.RemoveListener(Open);

                void Open()
                {
                    if (closeTeam != null || !link.isActiveAndEnabled || !link.IsInteractable()) return;
                    // Keep UIPerGame itself active for navigation and CapturePreparation, including
                    // checkpoints made by watching or scouting a rival during an unfinished series.
                    var controls = page.Cast<Transform>().Where(item => item != content && item.gameObject.activeSelf).ToArray();
                    var home = (RectTransform)page.parent;
                    var host = LegacyOpeningScheduleView.Rect("Pregame Club Browser", page, Vector2.one * .5f, Vector2.one * .5f);
                    host.sizeDelta = home.rect.size;
                    host.position = home.TransformPoint(home.rect.center);
                    closeTeam = LegacyOpeningCupView.OpenClubLink(link, content, "Pregame Team", league, day,
                        teamId, changed, Return, font, host);
                    if (closeTeam == null)
                    {
                        Return();
                        return;
                    }
                    foreach (var item in controls)
                        item.gameObject.SetActive(false);

                    void Return()
                    {
                        closeTeam = null;
                        host.gameObject.SetActive(false);
                        UnityEngine.Object.Destroy(host.gameObject);
                        content.gameObject.SetActive(true);
                        foreach (var item in controls)
                            if (item != null) item.gameObject.SetActive(true);
                        if (link.isActiveAndEnabled) link.Select();
                    }
                }
            }
        }

        internal static GameObject ShowPregame(Transform parent, LegacyOpeningLeague league,
            LegacyOpeningLeague.PlayerFixture fixture, Action start, Action changed, DateTime viewDay, LegacyOpeningFpsCupView cup,
            Action<LegacyOpeningFpsMatchResult> reviewMap, Action playerReleased)
        {
            var page = Load("fps_pregame", parent);
            page.name = "FPS Match Preparation";
            // UIPerGame shares the 1095 x 875 UICenter. The exported content and tabs
            // are separate children, so only bring back the frame behind them.
            var source = Resources.Load<GameObject>("UI/Club/staff_center").transform.Find("UICenter");
            var frame = UnityEngine.Object.Instantiate(source, page.transform, false);
            frame.name = "UICenter";
            frame.SetAsFirstSibling();
            // Match the wider original tab lead-in, including the slanted seam under TabsBg.
            ((RectTransform)frame.Find("Title")).SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 250);
            var pageTitle = Label(frame, "Title/Text");
            pageTitle.text = Localize("赛前准备", "Pre-match");
            pageTitle.horizontalOverflow = HorizontalWrapMode.Overflow;
            pageTitle.raycastTarget = false;
            frame.Find("Btn_Close").GetComponent<Button>().interactable = false;
            var overview = Load("fps_overview", page.transform.Find("content")).transform;
            overview.name = "FPS Overview";
            overview.localPosition = Vector3.zero;
            int? nextMap = fixture == null ? null : league.NextFpsSeriesMap(fixture);
            cup?.Bind(overview.parent, changed, reviewMap);
            GameObject profile = null;
            LegacyOpeningPlayerDetail detail = null;
            Button swap = null;
            Text swapCaption = null;
            Action<int> editStarter = null;
            Action<Member> startReserve = null;
            Action<int> refreshMap = null;
            LegacyOpeningContractMarketView contracts = null;
            RectTransform contractHost = null;
            Action returnToProfile = null;
            var selectMap = BindTacticTabs(page.transform, overview, league, changed, viewDay, fixture, nextMap,
                fixture == null ? null : RefreshStarters, OpenContract, cup, map => refreshMap?.Invoke(map),
                out editStarter, out startReserve, out var advanceStage);

            void OpenContract(Member player, PlayerContractAction action, Action returned)
            {
                if (contracts?.IsOpen == true || player == null || !league.AllPlayerMembers.Contains(player) ||
                    (action == PlayerContractAction.Listing && league.OutgoingListingBlock(player, viewDay).Length != 0))
                    return;
                if (contracts == null)
                {
                    // Keep the contract and payment dialogs with this pregame page, covering the whole home canvas.
                    contractHost = new GameObject("FPS Pregame Contracts", typeof(RectTransform)).GetComponent<RectTransform>();
                    contractHost.SetParent(page.transform, false);
                    contracts = new LegacyOpeningContractMarketView(contractHost, pageTitle.font, () => changed?.Invoke(),
                        () => returnToProfile());
                }
                var home = (RectTransform)parent;
                contractHost.sizeDelta = home.rect.size;
                contractHost.position = home.TransformPoint(home.rect.center);
                contractHost.SetAsLastSibling();
                returnToProfile = () =>
                {
                    if (action == PlayerContractAction.Termination &&
                        !league.AllPlayerMembers.Any(item => item.Id == player.Id))
                    {
                        playerReleased();
                        return;
                    }
                    if (fixture != null) RefreshStarters();
                    returned();
                };
                contracts.Show(league, viewDay, true);
                contracts.OpenFromProfile(player, action);
            }

            void OpenOverviewContract(Member player, PlayerContractAction action) => OpenContract(player, action, () =>
            {
                // Contract management can also move a starter to the bench or release a reserve.
                var roster = league.AllPlayerMembers.ToArray();
                int slot = Array.FindIndex(roster, candidate => candidate.Id == player.Id);
                if (slot < 0) profile.SetActive(false);
                else Inspect(roster[slot], true, slot);
            });

            void Inspect(Member member, bool own, int index)
            {
                if (profile == null)
                {
                    detail = LegacyOpeningFpsTacticManagerView.CreateProfile(overview, out profile);
                    profile.name = "FPS Overview Profile";
                    var frame = (RectTransform)profile.transform;
                    frame.anchoredPosition = Vector2.zero;
                    swap = LegacyOpeningFpsTacticManagerView.CreateLineupButton(frame, out swapCaption);
                }
                profile.SetActive(true);
                FitCaption(Label(profile.transform, "Title/Text"), member.Draft.PlayerIdentity.Nickname, 20);
                detail.SetVisible(true);
                detail.BindPregameContracts(own ? OpenOverviewContract : null);
                detail.Show(member, league, RoleLabel, viewDay);
                bool starter = index < LegacyStarterRoster.FpsSlots.Length && (!own || index < league.PlayerTeam.Members.Count);
                detail.SetMatchTeam(own ? league.PlayerTeam : league.GetMatchTeam(fixture.Team2Id),
                    league.IdentityEditConfig.Colors, CompetitionName(league, fixture), starter);
                swap.onClick.RemoveAllListeners();
                swap.gameObject.SetActive(own);
                swap.interactable = starter || !own || league.HasFpsReserveContract(member, viewDay);
                FitCaption(swapCaption, !swap.interactable ? Localize("合同已到期", "Contract expired") : starter
                    ? Localize("调整首发", "Edit lineup") : Localize("选择首发位", "Choose slot"), 19);
                if (own && starter)
                    swap.onClick.AddListener(() => editStarter(index));
                else if (own && swap.interactable)
                    swap.onClick.AddListener(() => startReserve(member));
            }

            void BindOwn() => BindLineup(overview.Find("TeamMembers"), league.PlayerTeam.Id, viewDay,
                league.AllPlayerMembers.ToArray(), (member, slot) => Inspect(member, true, slot));

            void RefreshStarters()
            {
                BindOwn();
                BindMedia(overview.Find("MediaPrediction/MediaPrediction"), league.GetFpsMediaPrediction(fixture),
                    league.GetMatchTeam(fixture.Team1Id).Name, league.GetMatchTeam(fixture.Team2Id).Name);
            }

            var button = page.transform.Find("Btn_StartMatch").GetComponent<Button>();
            button.gameObject.SetActive(start != null);
            var starter = button.GetComponentInChildren<Text>(true);
            starter.horizontalOverflow = HorizontalWrapMode.Wrap;
            starter.verticalOverflow = VerticalWrapMode.Truncate;
            if (cup != null)
            {
                var sponsor = UnityEngine.Object.Instantiate(button, button.transform.parent, false);
                sponsor.name = "Open Match Cup Sponsors";
                var bounds = (RectTransform)sponsor.transform;
                bounds.anchoredPosition -= Vector2.right * (bounds.rect.width + 12);
                // The original start button only gives the caption 30 units of height.
                // Size its clone independently before the first pregame layout.
                FitCaption(sponsor.GetComponentInChildren<Text>(true), Localize("杯赛赞助", "Cup sponsors"), 21);
                sponsor.onClick.AddListener(() => cup.OpenSponsors());
            }
            if (start != null)
                button.onClick.AddListener(() =>
                {
                    if (!advanceStage())
                        start();
                });
            foreach (Transform section in overview)
                section.gameObject.SetActive(fixture == null ? section.name == "NoMatch" : section.name != "NoMatch");
            if (fixture == null)
                return page;

            var title = overview.Find("overview");
            var first = league.GetMatchTeam(fixture.Team1Id);
            var second = league.GetMatchTeam(fixture.Team2Id);
            Badge(title, "clubicon1", first, league);
            Badge(title, "clubicon2", second, league);
            BindPregameClubs(overview, pageTitle.font, league, fixture, viewDay, changed);
            Label(title, "competitionName").text = CompetitionName(league, fixture);
            var phase = Label(title, "competitionPhase");
            if (fixture.IsPromotionPlayoff)
                FitCaption(phase, fixture.PlayoffName, phase.fontSize);
            else
                phase.text = fixture.IsCup ? league.GetCupMatchLabels(fixture).Round :
                    fixture.RegularFixture.HasValue ? Localize("常规赛", "Regular Season") : "";
            Label(title, "competitionRound").text = fixture.RegularFixture is { } regular
                ? Localize($"第 {regular.RoundIndex + 1} 轮", $"Round {regular.RoundIndex + 1}") :
                fixture.IsPromotionPlayoff ? Localize("第 1 轮", "Round 1") : "";
            var matchDate = Label(title, "timeDay");
            FitCaption(matchDate, FormatDate(fixture.Date), matchDate.fontSize);
            Label(title, "timeHour").text = fixture.Date.ToString("HH:mm", CultureInfo.InvariantCulture);
            // EMMatch.holdTypeText displays the game system, not the prefab's sample venue.
            Label(title, "matchHolder").text = $"BO{fixture.BestOf}";
            var (blue, red) = league.GetFpsSeriesScore(fixture);
            string gameNumber = $"{blue + red + 1}/{fixture.BestOf}";
            FitCaption(Label(title, "MatchCount"), Localize($"第{gameNumber}场", $"Game {gameNumber}"), 19);
            Label(title, "score").text = $"{blue} : {red}";
            BindOverviewCup(title, cup, blue, red);
            if (fixture.IsPromotionPlayoff)
            {
                var ranks = league.GetFpsPlayoffRanks(fixture);
                FitCaption(Label(title, "team1Rank"), PlayoffRank(ranks.Player), 20);
                FitCaption(Label(title, "team2Rank"), PlayoffRank(ranks.Opponent), 20);
            }
            else
            {
                var standings = fixture.RegularFixture.HasValue ? league.GetStandings(fixture.Date).Rows : null;
                Label(title, "team1Rank").text = Rank(standings, first.Id);
                Label(title, "team2Rank").text = Rank(standings, second.Id);
            }
            BindOwn();
            BindLineup(overview.Find("TeamMembers2"), second.Id, viewDay,
                league.GetAiRosterOn(second, fixture.Date).Members, (member, slot) => Inspect(member, false, slot));
            Label(overview, "Map/title").text = Localize("地图", "Maps");
            Label(overview, "MediaPrediction/title").text = Localize("媒体预测", "Media prediction");
            Label(overview, "PastRecords/pastRecords").text = Localize("交手记录", "Head-to-head");
            BindMedia(overview.Find("MediaPrediction/MediaPrediction"), league.GetFpsMediaPrediction(fixture), first.Name, second.Name);
            BindHistory(overview.Find("PastRecords/PastRecord"), league, fixture, reviewMap);
            var content = overview.Find("Map/maps/Scroll View/Viewport/Content");
            if (nextMap is int mapId)
            {
                var maps = league.GetFpsSeriesMaps(fixture);
                var games = league.GetFpsGames(fixture);
                Label(overview, "Map/title").text = maps.Count == 1
                    ? Localize("已锁定地图", "Locked map") : Localize("系列赛地图", "Series maps");
                overview.Find("Map/description").gameObject.SetActive(false);
                BindSeriesMaps(content, maps, games, Label(overview, "Map/title"), selectMap, reviewMap);
                string name = LegacyOpeningFpsResearch.MapName(mapId);
                FitCaption(button.GetComponentInChildren<Text>(true),
                    maps.Count == 1 ? Localize($"进入刀局 · {name}", $"Knife round · {name}") :
                    Localize($"第 {games.Count + 1} 图 · {name} 刀局", $"Map {games.Count + 1} · {name} knife round"), 21);
            }
            else if (league.PendingFpsVeto(fixture) is { } veto)
            {
                var titleLabel = Label(overview, "Map/title");
                titleLabel.text = Localize("选图进度", "Map veto");
                overview.Find("Map/description").gameObject.SetActive(false);
                var pool = LegacyFpsBattlefield.AvailableMaps.Select(map => map.MapId)
                    .OrderBy(map => veto.AssignedTurn(map) < 0 ? veto.Turns : veto.AssignedTurn(map)).ToArray();
                BindSeriesMaps(content, pool, Array.Empty<LegacyOpeningFpsMatchResult>(), titleLabel, selectMap, null, veto);
                FitCaption(button.GetComponentInChildren<Text>(true), veto.Finished
                    ? Localize("返回确认选图", "Review veto")
                    : Localize($"继续选图 · {veto.Turn}/{veto.Turns}", $"Resume veto · {veto.Turn}/{veto.Turns}"), 21);
            }
            else
            {
                FitCaption(starter, Localize("开始比赛", "Start match"), 21);
                refreshMap = BindMaps(content, Label(overview, "Map/title"), league, selectMap);
            }
            return page;
        }

        internal static Action BindPlayoffSponsors(Transform page, LegacyOpeningLeague league,
            LegacyOpeningLeague.PlayerFixture fixture, DateTime day, Action open)
        {
            var start = page.Find("Btn_StartMatch").GetComponent<Button>();
            var sponsor = UnityEngine.Object.Instantiate(start, page, false);
            sponsor.name = "FPS Playoff Sponsors";
            var bounds = (RectTransform)sponsor.transform;
            bounds.anchoredPosition -= Vector2.right * (bounds.rect.width + 12);
            sponsor.onClick.RemoveAllListeners();
            sponsor.onClick.AddListener(() =>
            {
                if (sponsor.isActiveAndEnabled && sponsor.IsInteractable())
                    open();
            });
            sponsor.gameObject.SetActive(true);
            var caption = Label(bounds, "Text");
            Refresh();
            return Refresh;

            void Refresh()
            {
                var contract = league.LeagueSponsors.ContractOn(day);
                string text = contract.Offer == null || contract.Ends < day.Date
                    ? Localize("查看联赛赞助报价", "View league offers")
                    : contract.Ends < fixture.Date.Date
                        ? Localize("赞助合同赛前到期", "Sponsor expires before match")
                        : contract.Offer.PromotionBonus == 0
                            ? Localize("联赛赞助 · 无晋级奖金", "Sponsor · No promotion bonus")
                            : Localize("赞助晋级奖 ", "Promotion bonus ") + FormatMoney(contract.Offer.PromotionBonus);
                FitCaption(caption, text + " >", 21);
            }
        }

        internal static string BlockedResultMessage => Localize("比赛结果邮件已屏蔽，不结算比赛收入和胜场奖金。",
            "Result emails are off. No match revenue or win bonuses will be paid.");

        private static RectTransform ShowBonusPreview(Transform parent, Font font, Image selection, LegacyOpeningLeague league,
            LegacyOpeningLeague.PlayerFixture fixture, DateTime viewDay, Action<int> edit, Member reserve, Action<string> refresh,
            Action saved, string feedback)
        {
            var root = LegacyOpeningScheduleView.Rect("FPS Bonus Preview", parent, new Vector2(.025f, .025f), new Vector2(.975f, .975f));
            root.gameObject.AddComponent<Image>().color = new Color32(10, 19, 32, 130);
            var portrait = (RectTransform)parent.Find("FPS Overview/TeamMembers/Scroll View/Item/person/Head");
            var gold = new Color32(255, 210, 104, 255);
            Text Line(string key, string text, float bottom, float top, int size) =>
                LegacyOpeningScheduleView.Label(key, root, font, text, size, new Vector2(.025f, bottom), new Vector2(.975f, top));

            bool enabled = league.Settings.IsEmailEnabled(LegacyOpeningSettings.EmailType.MatchResult);
            var players = league.ProjectFpsBonuses(fixture).ToArray();
            long total = players.Where(row => row.Starts || row.FirstMap > 0).Sum(row => row.Bonus);
            long win = league.MatchRevenue(fixture, true);
            long loss = league.MatchRevenue(fixture, false);
            Line("Estimated Net", enabled
                ? Localize($"预计整场净额    胜 {FormatMoney(win - total, true)}    负 {FormatMoney(loss, true)}",
                    $"Estimated match net    Win {FormatMoney(win - total, true)}    Loss {FormatMoney(loss, true)}")
                : BlockedResultMessage, .913f, .985f, 29).color = gold;
            Line("Estimated Bonuses", enabled
                ? Localize($"获胜收入 {FormatMoney(win)}    预计奖金支出 {FormatMoney(total)}    确认比赛结果邮件后入账",
                    $"Win revenue {FormatMoney(win)}    Estimated bonuses {FormatMoney(total)}    Posted on result email confirmation")
                : Localize("下表金额为合同约定的胜场奖金。", "Amounts shown are contractual win bonuses."), .856f, .914f, 21);

            var rows = new RectTransform[players.Length];
            var replacementCosts = new long[LegacyStarterRoster.FpsSlots.Length];
            int target = -1;
            void Cells(Transform row, string name, string role, string first, string amount, string action)
            {
                void Cell(string key, string value, float left, float right) =>
                    LegacyOpeningScheduleView.Label(key, row, font, value, 20, new Vector2(left, .04f), new Vector2(right, .96f));
                Cell("Player", name, .06f, .25f);
                Label(row, "Player").alignment = TextAnchor.MiddleLeft;
                Cell("Role", role, .26f, .43f);
                Cell("First Map", first, .44f, .6f);
                Cell("Bonus", amount, .61f, .8f);
                Cell("Action", action, .81f, .99f);
            }
            var header = LegacyOpeningScheduleView.Rect("Columns", root, new Vector2(.025f, .79f), new Vector2(.975f, .85f));
            Cells(header, Localize("选手", "Player"), Localize("下一图", "Next map"), Localize("首次出场", "First map"),
                Localize("合同胜场奖金", "Win bonus"), Localize("阵容", "Lineup"));
            string hint = league.Reserves.Any(member => league.HasFpsReserveContract(member, viewDay))
                ? Localize("选择替补可预览换人。", "Select a reserve to preview a change.")
                : Localize("选择首发可调整位置。", "Select a starter to change positions.");
            if (enabled)
                hint = Localize("已出场和下一图首发每人只计一次。", "Past participants and next-map starters count once each. ") + hint;
            var rule = Line("Estimate Rule", feedback ?? hint, .024f, .128f, 20);
            var summary = LegacyOpeningScheduleView.Label("Change Summary", root, font, "", 19,
                new Vector2(.025f, .01f), new Vector2(.68f, .128f));
            summary.color = gold;
            var cancel = Control("Cancel Reserve", Localize("取消", "Cancel"), .69f, () => refresh(null));
            var confirm = Control("Start Reserve", Localize("确认换人", "Confirm change"), .84f, Confirm);
            for (int i = 0; i < players.Length; i++)
            {
                var player = players[i];
                int slot = i; // AllPlayerMembers lists the five starting slots before the bench.
                float y = .784f - i * .065f;
                var row = rows[i] = LegacyOpeningScheduleView.Rect($"Bonus Player {player.Member.Id}", root,
                    new Vector2(.025f, y - .059f), new Vector2(.975f, y));
                var image = row.gameObject.AddComponent<Image>();
                image.color = player.Starts ? new Color32(35, 85, 118, 255) : new Color32(32, 45, 60, 255);
                var highlight = LegacyOpeningScheduleView.Rect("Selected", row, Vector2.zero, Vector2.one).gameObject.AddComponent<Image>();
                highlight.sprite = selection.sprite;
                highlight.type = selection.type;
                highlight.color = selection.color;
                highlight.raycastTarget = false;
                highlight.enabled = false;
                var button = row.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                button.interactable = player.Starts || league.HasFpsReserveContract(player.Member, viewDay);
                button.onClick.AddListener(() =>
                {
                    if (!button.interactable || !root.gameObject.activeInHierarchy)
                        return;
                    if (!player.Starts)
                    {
                        reserve = player.Member;
                        target = -1;
                    }
                    else if (reserve == null)
                    {
                        edit(slot);
                        return;
                    }
                    else
                        target = slot;
                    Preview();
                });
                var identity = player.Member.Draft.PlayerIdentity;
                var face = UnityEngine.Object.Instantiate(portrait, row, false);
                face.name = "Head";
                face.anchorMin = face.anchorMax = new Vector2(.03f, .5f);
                face.anchoredPosition = Vector2.zero;
                face.localScale = Vector3.one * .84f;
                face.gameObject.SetActive(true);
                face.GetComponent<LegacyRosterFaceView>().Show(identity.Figure, identity.CustomFigure);
                foreach (var graphic in face.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;

                Cells(row, identity.Nickname,
                    player.Starts ? RoleLabel(LegacyStarterRoster.FpsSlots[slot]) : Localize("替补", "Bench"),
                    player.FirstMap > 0 ? Localize($"第 {player.FirstMap} 图", $"Map {player.FirstMap}") : "—",
                    FormatMoney(player.Bonus), !button.interactable ? Localize("合同已到期", "Contract expired") : player.Starts ? Localize("调整首发", "Edit starter") :
                    player.FirstMap > 0 && enabled ? Localize("已计入 · 选位", "Included · Choose slot") : Localize("选择首发位", "Choose slot"));
            }
            cancel.gameObject.SetActive(reserve != null);
            confirm.gameObject.SetActive(reserve != null);
            if (reserve != null)
                Preview();
            return root;

            Button Control(string key, string caption, float left, UnityEngine.Events.UnityAction click)
            {
                var template = parent.parent.Find("Btn_StartMatch").GetComponent<Button>();
                var button = UnityEngine.Object.Instantiate(template, root, false);
                button.name = key;
                button.onClick = new Button.ButtonClickedEvent();
                button.onClick.AddListener(click);
                button.interactable = true;
                var box = (RectTransform)button.transform;
                box.anchorMin = new Vector2(left, .07f);
                box.anchorMax = new Vector2(left + .135f, .07f);
                box.anchoredPosition = Vector2.zero;
                box.sizeDelta = new Vector2(0, box.sizeDelta.y);
                var fill = box.Find("bg").GetComponent<Image>();
                if (key == "Cancel Reserve")
                    fill.color = new Color32(64, 88, 115, 215);
                button.targetGraphic = fill;
                var label = Label(box, "Text");
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.offsetMin = new Vector2(5, 2);
                label.rectTransform.offsetMax = new Vector2(-5, -2);
                FitCaption(label, caption, 19);
                button.gameObject.SetActive(true);
                return button;
            }

            void Preview()
            {
                rule.gameObject.SetActive(false);
                cancel.gameObject.SetActive(true);
                confirm.gameObject.SetActive(true);
                confirm.interactable = target >= 0;
                if (enabled)
                    Label(header, "Action").text = Localize("奖金差额 / 操作", "Bonus change / Action");
                for (int i = 0; i < players.Length; i++)
                {
                    var player = players[i];
                    bool selected = player.Member == reserve || i == target;
                    rows[i].Find("Selected").GetComponent<Image>().enabled = selected;
                    if (!rows[i].GetComponent<Button>().interactable)
                        continue;
                    var action = Label(rows[i], "Action");
                    if (!player.Starts)
                    {
                        action.text = selected ? Localize("将上场", "Coming on") : Localize("改选", "Select");
                        continue;
                    }

                    var position = Label(rows[i], "Role");
                    bool fits = LegacyOpeningLeague.MatchesFpsRole(reserve, i);
                    position.text = RoleLabel(LegacyStarterRoster.FpsSlots[i]) + (fits ? "" : "  −10%");
                    position.color = fits ? Label(rows[i], "Player").color : gold;
                    action.text = selected ? Localize("将被换下", "Coming off") : Localize("换下此人", "Replace");
                    if (!enabled)
                        continue;

                    // A benched player who already played still earns one bonus for the series.
                    long projected = replacementCosts[i] = league.ProjectFpsBonuses(fixture, player.Member, reserve)
                        .Where(p => p.Starts || p.FirstMap > 0).Sum(p => p.Bonus);
                    long change = projected - total;
                    action.text = change == 0 ? Localize("不变", "No change") : FormatMoney(change, true);
                    action.color = change > 0 ? new Color32(255, 158, 133, 255) :
                        change < 0 ? new Color32(124, 230, 182, 255) : Label(rows[i], "Player").color;
                }
                string name = reserve.Draft.PlayerIdentity.Nickname;
                if (target < 0)
                {
                    summary.text = Localize($"为 {name} 选择要换下的首发", $"Choose a starter for {name} to replace");
                    return;
                }
                var outgoing = players[target].Member;
                string role = RoleLabel(LegacyStarterRoster.FpsSlots[target]);
                summary.text = $"{role}   {outgoing.Draft.PlayerIdentity.Nickname} → {name}";
                if (!LegacyOpeningLeague.MatchesFpsRole(reserve, target))
                    summary.text += Localize("（五项能力 −10%）", " (all five abilities −10%)");
                if (enabled)
                {
                    long after = replacementCosts[target];
                    summary.text += "\n" + Localize("预计胜场奖金支出", "Estimated win bonuses") +
                        $"  {FormatMoney(total)} → {FormatMoney(after)}" +
                        Localize("    胜后净额 ", "    Net if won ") + FormatMoney(win - after, true);
                }
            }

            void Confirm()
            {
                if (target < 0 || !root.gameObject.activeInHierarchy)
                    return;
                if (!league.Reserves.Contains(reserve) || !league.TryChangeFpsLineupOn(viewDay, target, players[target].Member, reserve))
                {
                    refresh(Localize("阵容未变，请重新选择。", "Lineup unchanged. Select again."));
                    return;
                }
                refresh(Localize("首发已更新", "Lineup updated") + "   ·   " + reserve.Draft.PlayerIdentity.Nickname);
                saved();
            }
        }

        private static Action<int> BindTacticTabs(Transform page, Transform overview, LegacyOpeningLeague league, Action changed,
            DateTime viewDay, LegacyOpeningLeague.PlayerFixture fixture, int? nextMap, Action lineupChanged,
            Action<Member, PlayerContractAction, Action> openContract, LegacyOpeningFpsCupView cup, Action<int> refreshMap, out Action<int> editStarter, out Action<Member> startReserve,
            out Func<bool> advanceStage)
        {
            var tabs = (RectTransform)Load("fps_pregame_tabs", page).transform;
            var selected = (RectTransform)tabs.Find("Btn_Select");
            tabs.Find("1 (4)").gameObject.SetActive(false);
            var cupTab = tabs.Find("1 (3)").GetComponent<Button>();
            cupTab.gameObject.SetActive(cup != null);
            var overviewButton = tabs.Find("1 (0)").GetComponent<Button>();
            var tacticsButton = tabs.Find("1 (1)").GetComponent<Button>();
            var bonuses = tabs.Find("1 (2)").GetComponent<Button>();
            if (cup != null)
            {
                cupTab.name = "FPS Cup Tab";
                cupTab.transform.SetSiblingIndex(overviewButton.transform.GetSiblingIndex());
                FitCaption(Label(cupTab.transform, "Text"), Localize("杯赛", "Cup"), 21);
            }
            bonuses.gameObject.SetActive(fixture != null);
            bonuses.name = "FPS Bonus Tab";
            FitCaption(Label(bonuses.transform, "Text"), Localize("胜场奖金", "Win bonuses"), 21);
            overviewButton.name = "FPS Overview Tab";
            tacticsButton.name = "FPS Tactic Tab";
            Label(overviewButton.transform, "Text").text = Localize("概况", "Overview");
            Label(tacticsButton.transform, "Text").text = Localize("战术", "Tactics");
            if (selected.GetComponent<LayoutElement>() is not { } layout)
                layout = selected.gameObject.AddComponent<LayoutElement>();
            layout.ignoreLayout = true;
            LayoutRebuilder.ForceRebuildLayoutImmediate(tabs);
            LegacyOpeningFpsTacticManagerView manager = null;
            RectTransform budget = null;
            if (cup != null)
                cupTab.onClick.AddListener(() => ShowTab(cupTab));
            overviewButton.onClick.AddListener(() => ShowTab(overviewButton));
            tacticsButton.onClick.AddListener(() => ShowTab(tacticsButton, nextMap));
            bonuses.onClick.AddListener(() => ShowTab(bonuses));
            // UIPerGame.StartMatch advances the new-match tabs before loading the veto.
            // A resumed veto or a confirmed map already passed those steps.
            bool fresh = fixture != null && !nextMap.HasValue && league.PendingFpsVeto(fixture) == null;
            ShowTab(fresh && cup != null ? cupTab : overviewButton);
            advanceStage = () =>
            {
                if (!fresh || manager?.Root.activeSelf == true)
                    return false;
                ShowTab(cup?.Root.activeSelf == true ? overviewButton : tacticsButton);
                return true;
            };
            editStarter = EditStarter;
            startReserve = member => ShowTab(bonuses, reserve: member);
            void EditStarter(int slot)
            {
                ShowTab(tacticsButton, nextMap);
                manager.EditStarter(slot);
            }
            return map => ShowTab(tacticsButton, map);

            void ShowTab(Button tab, int? map = null, Member reserve = null, string feedback = null)
            {
                bool show = tab == tacticsButton;
                if (show)
                    manager ??= new LegacyOpeningFpsTacticManagerView(overview.parent, league, changed, lineupChanged,
                        viewDay, fixture, openContract);
                overview.Find("FPS Overview Profile")?.gameObject.SetActive(false);
                overview.gameObject.SetActive(tab == overviewButton);
                cup?.Root.SetActive(tab == cupTab);
                if (budget != null)
                {
                    budget.gameObject.SetActive(false);
                    UnityEngine.Object.Destroy(budget.gameObject);
                    budget = null;
                }
                if (manager != null)
                {
                    if (tab == overviewButton)
                        refreshMap(manager.SelectedMap);
                    manager.Root.SetActive(show);
                    if (show && map is int selectedMap)
                        manager.SelectMap(selectedMap);
                    else if (show)
                        manager.Refresh();
                    else
                        manager.HideOverlays();
                }
                if (tab == bonuses && fixture != null)
                    budget = ShowBonusPreview(overview.parent, Label(bonuses.transform, "Text").font, selected.GetComponent<Image>(),
                        league, fixture, viewDay, EditStarter,
                        reserve, message => ShowTab(bonuses, feedback: message), () =>
                        {
                            lineupChanged?.Invoke();
                            changed?.Invoke();
                        }, feedback);
                var active = (RectTransform)tab.transform;
                selected.anchoredPosition = active.anchoredPosition;
                selected.sizeDelta = active.sizeDelta;
            }
        }

        private static void BindMedia(Transform root, (string MediaKey, string DescriptionKey, bool PrefersPlayer) prediction,
            string player, string opponent)
        {
            mediaCopy ??= JsonUtility.FromJson<MediaCopy>(Resources.Load<TextAsset>("UI/Club/fps_media_copy").text)
                .lines.ToDictionary(line => line.key, line => line.text);
            var scroll = root.GetComponent<ScrollRect>();
            var item = (RectTransform)(scroll.content.Find("Item") ?? root.Find("Item"));
            if (item.parent != scroll.content)
                item.SetParent(scroll.content, false);
            PlaceScrollRow(item, 0);
            Label(item, "media").text = LegacyMobaEnglish.Resolve(prediction.MediaKey, mediaCopy[prediction.MediaKey]);
            string favorite = prediction.PrefersPlayer ? player : opponent;
            string other = prediction.PrefersPlayer ? opponent : player;
            Label(item, "mediaContent").text = string.Format(CultureInfo.InvariantCulture, LegacyMobaEnglish.Resolve(prediction.DescriptionKey, mediaCopy[prediction.DescriptionKey]), favorite, other);
            item.gameObject.SetActive(true);
            scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, item.rect.height);
        }

        private static void BindHistory(Transform root, LegacyOpeningLeague league, LegacyOpeningLeague.PlayerFixture fixture,
            Action<LegacyOpeningFpsMatchResult> reviewMap)
        {
            var scroll = root.GetComponent<ScrollRect>();
            var template = (RectTransform)root.Find("Item");
            var meetings = league.GetFpsPastMeetings(fixture);
            float rowHeight = template.rect.height;
            scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, rowHeight * meetings.Length);
            for (int index = 0; index < meetings.Length; index++)
            {
                var result = meetings[index];
                var meeting = result.Fixture;
                var item = UnityEngine.Object.Instantiate(template, scroll.content, false);
                PlaceScrollRow(item, index * rowHeight);
                // The stored result is the deciding map. Do not simulate archived replays to populate this list.
                var date = Label(item, "date");
                var competition = Label(item, "cp");
                Header(date, 2, 100, FormatDate(meeting.Date));
                Header(competition, 104, reviewMap == null ? 244 : 164, CompetitionName(league, meeting));
                FitCaption(Label(item, "t1"), result.Statistics?.FirstTeam?.Name ?? result.Replay?.FirstTeam?.Name ??
                    league.GetMatchTeam(meeting.Team1Id).Name, 18);
                FitCaption(Label(item, "t2"), result.Statistics?.SecondTeam?.Name ?? result.Replay?.SecondTeam?.Name ??
                    league.GetMatchTeam(meeting.Team2Id).Name, 18);
                var (blue, red) = league.GetFpsSeriesScore(meeting);
                Label(item, "vs").text = $"{blue} : {red}";
                if (reviewMap != null)
                {
                    var link = UnityEngine.Object.Instantiate(competition, item, false);
                    link.name = "View Report";
                    Header(link, 270, 78, Localize("查看战报", "Report"));
                    link.color = new Color32(255, 210, 104, 255);
                    var hit = item.gameObject.AddComponent<Image>();
                    hit.color = Color.clear;
                    var button = item.gameObject.AddComponent<Button>();
                    button.targetGraphic = link;
                    button.onClick.AddListener(() => reviewMap(result));
                }
                item.gameObject.SetActive(true);
            }

            static void Header(Text label, float left, float width, string caption)
            {
                var rect = label.rectTransform;
                rect.SetInsetAndSizeFromParentEdge(RectTransform.Edge.Left, left, width);
                FitCaption(label, caption, 18);
            }
        }

        private static void PlaceScrollRow(RectTransform row, float offset)
        {
            row.anchorMin = row.anchorMax = row.pivot = Vector2.up;
            row.anchoredPosition = new Vector2(0, -offset);
        }

        // Original labels share their row with another control. Keep the existing
        // bounds, including the click targets, and never hide the end of an edited ID.
        internal static void FitRosterName(Text label, string nickname, int maximum)
        {
            label.supportRichText = false;
            label.resizeTextForBestFit = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.fontSize = maximum;
            label.text = nickname;
            var rect = label.rectTransform;
            float width = rect.rect.width - 2;
            float preferred = label.preferredWidth;
            if (width <= 0 || preferred <= width)
            {
                rect.localScale = Vector3.one;
                return;
            }
            label.fontSize = Mathf.Max(13, Mathf.FloorToInt(maximum * width / preferred));
            // Long single words have no break point. Compress only the remaining
            // overflow at the minimum size instead of covering an adjacent control.
            rect.localScale = new Vector3(Mathf.Min(1, width / Mathf.Max(1, label.preferredWidth)), 1, 1);
        }

        private static void FitRosterName(TMP_Text label, string nickname, float maximum)
        {
            label.richText = false;
            label.text = nickname;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.enableAutoSizing = true;
            label.fontSizeMin = 12;
            label.fontSizeMax = maximum;
            label.characterWidthAdjustment = 18;
        }

        internal static void FitCaption(Text label, string caption, int maximum)
        {
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 14;
            label.resizeTextMaxSize = maximum;
            label.alignment = TextAnchor.MiddleCenter;
            label.text = caption;
        }

        private static void BindSeriesMaps(Transform content, IReadOnlyList<int> maps,
            IReadOnlyList<LegacyOpeningFpsMatchResult> games, Text template, Action<int> selectMap,
            Action<LegacyOpeningFpsMatchResult> reviewMap, LegacyOpeningLeague.FpsVeto veto = null)
        {
            var grid = content.GetComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 1;
            grid.cellSize = new Vector2(278, 94);
            grid.spacing = new Vector2(0, 8);
            grid.padding = new RectOffset(0, 0, 8, 8);
            ((RectTransform)content).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, maps.Count * 102 + 8);
            var card = content.Find("MapItem");
            card.gameObject.SetActive(false);
            for (int index = 0; index < maps.Count; index++)
            {
                int map = maps[index];
                var game = index < games.Count ? games[index] : null;
                var row = UnityEngine.Object.Instantiate(card, content, false);
                row.name = $"Series Map {index + 1}";
                row.Find("Text").gameObject.SetActive(false);
                var icon = row.Find("Map").GetComponent<Image>();
                icon.sprite = Resources.Load<Sprite>(LegacyFpsBattlefield.GetMapDefinition(map).TextureResourcePath);
                icon.rectTransform.anchoredPosition = new Vector2(-96, 0);
                var background = row.GetComponent<Image>();
                background.raycastTarget = true;
                background.color = veto == null && index == games.Count ? new Color32(24, 111, 126, 255) : new Color32(38, 52, 69, 255);
                var caption = UnityEngine.Object.Instantiate(template, row, false);
                caption.name = "Map Summary";
                caption.rectTransform.anchorMin = caption.rectTransform.anchorMax = caption.rectTransform.pivot = Vector2.one * 0.5f;
                caption.rectTransform.sizeDelta = new Vector2(192, 88);
                caption.rectTransform.anchoredPosition = new Vector2(39, 0);
                caption.color = Color.white;
                caption.raycastTarget = false;
                string name = LegacyOpeningFpsResearch.MapName(map);
                if (veto != null)
                {
                    int step = veto.AssignedTurn(map);
                    bool banned = step >= 0 && step < veto.Bans;
                    int number = step - veto.Bans + 1;
                    string status = banned
                        ? veto.Side(step) == 0 ? Localize("我方禁用", "Banned by us") : Localize("对方禁用", "Banned by opponent")
                        : step >= 0 ? Localize($"第 {number} 图 · 战术", $"Map {number} · Tactics")
                        : veto.Finished ? Localize("未选用", "Unused") : Localize("待定 · 战术", "Undecided · Tactics");
                    FitCaption(caption, name + "\n" + status, 20);
                    var plan = row.gameObject.AddComponent<Button>();
                    plan.targetGraphic = background;
                    plan.interactable = !banned && (step >= 0 || !veto.Finished);
                    if (plan.interactable)
                        plan.onClick.AddListener(() => selectMap(map));
                    row.gameObject.SetActive(true);
                    continue;
                }
                string title = maps.Count == 1 ? name : Localize($"第 {index + 1} 图 · {name}", $"Map {index + 1} · {name}");
                string action = game != null
                    ? Localize($"战报 {game.PlayerRounds}–{game.OpponentRounds}", $"Report {game.PlayerRounds}–{game.OpponentRounds}")
                    : maps.Count == 1 ? Localize("调整本图战术", "Edit map tactics")
                    : index == games.Count ? Localize("下一图战术", "Next up · Tactics")
                    : index == maps.Count - 1 ? Localize("决胜图战术（如需）", "Decider · Tactics")
                    : Localize("预先调整战术", "Plan tactics");
                FitCaption(caption, title + "\n" + action, 20);
                var button = row.gameObject.AddComponent<Button>();
                button.targetGraphic = background;
                if (game == null)
                    button.onClick.AddListener(() => selectMap(map));
                else
                {
                    button.interactable = reviewMap != null;
                    button.onClick.AddListener(() => reviewMap?.Invoke(game));
                }
                row.gameObject.SetActive(true);
            }
        }

        private static Action<int> BindMaps(Transform mapContent, Text title, LegacyOpeningLeague league, Action<int> selectMap)
        {
            FitCaption(title, Localize("点击地图调整战术", "Select a map to edit tactics"), 21);
            var mapCard = (RectTransform)mapContent.Find("MapItem");
            mapCard.gameObject.SetActive(false);
            var backgrounds = new Dictionary<int, Image>();
            foreach (var map in LegacyFpsBattlefield.AvailableMaps)
            {
                var card = UnityEngine.Object.Instantiate(mapCard, mapContent, false);
                card.name = $"Map {map.MapId}";
                card.Find("Map").GetComponent<Image>().sprite = Resources.Load<Sprite>(map.TextureResourcePath);
                string name = LegacyOpeningFpsResearch.MapName(map.MapId);
                var mapLabel = (RectTransform)card.Find("Text");
                mapLabel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 87);
                if (mapLabel.TryGetComponent<Text>(out var mapText))
                    FitCaption(mapText, name, 19);
                else
                    mapLabel.GetComponent<TMP_Text>().text = name;
                var background = card.GetComponent<Image>();
                background.raycastTarget = true;
                backgrounds.Add(map.MapId, background);
                var button = card.gameObject.AddComponent<Button>();
                button.targetGraphic = background;
                button.onClick.AddListener(() => selectMap(map.MapId));
                card.gameObject.SetActive(true);
            }

            var grid = mapContent.GetComponent<GridLayoutGroup>();
            int columns = Mathf.Max(1, Mathf.FloorToInt((((RectTransform)mapContent).rect.width - grid.padding.horizontal +
                grid.spacing.x) / (grid.cellSize.x + grid.spacing.x)));
            int rows = Mathf.CeilToInt(LegacyFpsBattlefield.AvailableMaps.Count / (float)columns);
            ((RectTransform)mapContent).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                grid.padding.vertical + rows * grid.cellSize.y + (rows - 1) * grid.spacing.y);

            // UIPerGameOverviewFps MapItem colours. The last map edited is independent of the veto.
            return selected =>
            {
                foreach (var entry in backgrounds)
                    entry.Value.color = entry.Key == selected ? new Color32(36, 45, 92, 212) : new Color32(31, 33, 46, 139);
                string name = LegacyOpeningFpsResearch.MapName(selected);
                int xp = league.FpsTactics.Experience(selected);
                FitCaption(title, Localize($"{name} · 战术经验 {xp}", $"{name} · {xp} tactic XP"), 21);
            };
        }

        private static void BindOverviewCup(Transform title, LegacyOpeningFpsCupView cup, int first, int second)
        {
            // UICompetitionScheduleItem.ShowCup uses the two scores beside VS and
            // UIPerGameOverviewFps links its cup badge to UICupIcon.OpenUICup.
            var link = title.Find("cup").GetComponent<Button>();
            link.gameObject.SetActive(cup != null);
            title.Find("competitionName").gameObject.SetActive(cup == null);
            title.Find("score").gameObject.SetActive(cup == null);
            title.Find("cupScore1").gameObject.SetActive(cup != null);
            title.Find("cupScore2").gameObject.SetActive(cup != null);
            if (cup == null) return;
            Label(title, "cupScore1").text = first.ToString();
            Label(title, "cupScore2").text = second.ToString();

            // Share the edition already bound to the Cup tab, including its localized name.
            var info = cup.Root.transform.Find("CupInfo");
            var icon = link.transform.Find("Icon").GetComponent<Image>();
            icon.sprite = info.GetComponent<Image>().sprite;
            icon.enabled = icon.sprite != null;
            var name = Label(link.transform, "Name");
            name.text = Label(info, "CupName").text;
            name.raycastTarget = false;
            // Keep the badge and its caption clear of the first club link starting at x=217.
            var area = (RectTransform)link.transform;
            area.anchoredPosition = new Vector2(105, -52);
            area.sizeDelta = new Vector2(208, 102);
            icon.rectTransform.anchoredPosition = new Vector2(-50, 0);
            name.rectTransform.anchoredPosition = new Vector2(416, 71);
            var phase = Label(title, "competitionPhase");
            var action = Label(title, "competitionRound");
            foreach (var caption in new[] { phase, action })
            {
                caption.rectTransform.sizeDelta = new Vector2(112, 28);
                caption.rectTransform.anchoredPosition = new Vector2(152, caption == phase ? -37 : -67);
                caption.raycastTarget = false;
                FitCaption(caption, caption == phase ? phase.text : Localize("赛事详情", "Cup details"), 18);
            }
            action.color = new Color32(255, 210, 104, 255);
            link.targetGraphic = icon;
            link.onClick.AddListener(() =>
            {
                if (link.isActiveAndEnabled && link.IsInteractable()) cup.OpenDetails();
            });
        }

        private static string PlayoffRank(int rank) => Localize($"第{rank}名", $"#{rank}");

        internal static string CompetitionName(LegacyOpeningLeague league, LegacyOpeningLeague.PlayerFixture fixture) =>
            fixture.IsCup ? league.GetCupMatchLabels(fixture).Name :
            fixture.IsFriendly ? Localize("友谊赛", "Friendly Match") : league.GetDomesticLeagueName(fixture.CompetitionId);

        private static string Rank(IReadOnlyList<LegacyOpeningStandings.Entry> rows, int team) =>
            rows?.Where(row => row.TeamId == team).Select(row => row.Rank.ToString()).FirstOrDefault() ?? "";

        private static void BindLineup(Transform side, int teamId, DateTime day, IReadOnlyList<Member> members,
            Action<Member, int> inspect)
        {
            var list = side.Find("Scroll View").GetComponent<ScrollRect>();
            var template = (RectTransform)list.transform.Find("Item");
            list.scrollSensitivity = 40;
            float step = template.rect.height + 4;
            list.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, step * members.Count);
            for (int slot = 0; slot < members.Count; slot++)
            {
                string rowName = $"FPS Overview Starter {slot}";
                var row = list.content.Find(rowName) as RectTransform;
                if (row == null)
                {
                    row = UnityEngine.Object.Instantiate(template, list.content, false);
                    row.name = rowName;
                }
                row.anchorMin = row.anchorMax = new Vector2(.5f, 1);
                row.anchoredPosition = new Vector2(0, -row.rect.height * .5f - slot * step);
                row.gameObject.SetActive(true);
                var person = members[slot].Draft.PlayerIdentity;
                var nickname = Label(row, "person/Name");
                nickname.gameObject.SetActive(true);
                FitRosterName(nickname, person.Nickname, 18);
                BindProfileLink(nickname, slot);
                row.Find("person/Head").GetComponent<LegacyRosterFaceView>().Show(person.Figure, person.CustomFigure);
            }

            for (int slot = members.Count; slot < list.content.childCount; slot++)
                list.content.GetChild(slot).gameObject.SetActive(false);
            list.StopMovement();
            list.verticalNormalizedPosition = 1;
            var keyPlayer = side.Find("KeyPlayer");
            keyPlayer.gameObject.SetActive(members.Count > 0);
            if (members.Count == 0)
                return;
            var (keyMember, byValue) = LegacyOpeningLeague.SelectKeyPlayer(teamId, day, members);
            var identity = keyMember.Draft.PlayerIdentity;
            Label(keyPlayer, "Title").text = Localize("关键选手", "Key player");
            var name = keyPlayer.Find("Name").GetComponent<TMP_Text>();
            FitRosterName(name, identity.Nickname, 22);
            name.fontStyle |= FontStyles.Underline;
            BindProfileLink(name, Enumerable.Range(0, members.Count).First(index => members[index] == keyMember));
            keyPlayer.Find("Head").GetComponent<LegacyRosterFaceView>().Show(identity.Figure, identity.CustomFigure);
            FitCaption(Label(keyPlayer, "KeyPlayerDescription"), byValue
                ? Localize("队内身价最高", "Highest value on the team")
                : Localize("队内综合能力最强", "Best overall ability on the team"), 18);

            void BindProfileLink(Graphic label, int slot)
            {
                label.raycastTarget = true;
                var link = label.GetComponent<Button>() ?? label.gameObject.AddComponent<Button>();
                link.targetGraphic = label;
                link.onClick.RemoveAllListeners();
                link.onClick.AddListener(() => inspect(members[slot], slot));
            }
        }

        private static void ShowCompetition(Transform common, LegacyOpeningLeague league,
            LegacyOpeningLeague.PlayerFixture fixture)
        {
            // The three GameEndResult panels share their frame, heading and team-count row.
            var panel = common.Find("CupDetail");
            var icon = panel.Find("dk2/leagueIcon").GetComponent<Image>();
            var title = Label(icon.transform, "Text");
            // The playoff fixture belongs to the upper division. The original report shows our own league.
            int leagueId = fixture.IsPromotionPlayoff ? league.GetEnrolledLeagueId(fixture.Date) : fixture.CompetitionId;
            var division = league.LeagueOptions.FirstOrDefault(option => option.Id == leagueId);
            int? entrants = null;
            long? pool = null;
            if (fixture.IsCup)
            {
                var (_, _, cup) = league.GetCupPreview(fixture);
                entrants = cup?.Entrants;
                pool = cup?.TotalPrize;
                icon.sprite = cup?.Icon is { Length: > 0 } key ? Resources.Load<Sprite>("UI/cuplogo/" + key) : null;
                Row("Region", Localize("杯赛级别", "Cup tier"),
                    LegacyOpeningBusinessView.CupTierName(league.CupSponsors.CupTier(fixture)));
            }
            else
            {
                panel.Find("Region").gameObject.SetActive(false);
                if (fixture.IsFriendly)
                {
                    panel.name = "FriendlyDetail";
                    entrants = 2;
                    title.rectTransform.SetParent(panel.Find("dk2"), false);
                    title.rectTransform.anchoredPosition = new Vector2(-16.6f, -.85f);
                    title.alignment = TextAnchor.MiddleCenter;
                }
                else
                {
                    panel.name = "LeagueDetail";
                    entrants = division?.ClubCount;
                    pool = division?.TotalPrize;
                    icon.sprite = Resources.LoadAll<Sprite>("UI/league_logos").FirstOrDefault(item => item.name == division?.Icon);
                    ((RectTransform)panel.Find("Pool")).anchoredPosition = new Vector2(-108, -3.9f);
                }
            }
            icon.enabled = icon.sprite != null;
            icon.preserveAspect = true;
            title.text = fixture.IsFriendly || fixture.IsCup ? CompetitionName(league, fixture) :
                division?.DisplayName ?? Localize("联赛", "League");
            Row("Team", Localize("参赛队伍", "Teams"), entrants?.ToString(CultureInfo.InvariantCulture) ?? "—");
            panel.Find("Pool").gameObject.SetActive(pool.HasValue);
            if (pool.HasValue)
                Row("Pool", Localize("总奖池", "Prize pool"), FormatMoney(pool.Value));
            foreach (var label in panel.GetComponentsInChildren<Text>(true))
            {
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 13;
                label.resizeTextMaxSize = label.fontSize;
            }
            panel.gameObject.SetActive(true);

            void Row(string name, string caption, string value)
            {
                Label(panel, name).text = caption;
                Label(panel, name + "/Value").text = value;
            }
        }

        internal static GameObject ShowResult(Transform parent, LegacyOpeningLeague league,
            LegacyOpeningFpsMatchResult result, DateTime viewDay, Action finish, Action<MapPlayer, LegacyFpsHistoryPage> replay)
        {
            var fixture = result.Fixture;
            var page = Load("fps_result", parent);
            page.name = "FPS Match Result";
            // The native result can also open above another report, roster or cup table.
            page.transform.Find("Bg").GetComponent<Image>().color = new Color32(16, 24, 37, 255);
            page.AddComponent<CanvasGroup>().ignoreParentGroups = true;
            var root = page.transform;
            var teams = root.Find("Team");
            var statistics = root.Find("Common/Statistics");
            var scorecard = result.DisplayStatistics();
            ShowCompetition(statistics.parent, league, fixture);
            Label(root, "Score1").text = result.PlayerRounds.ToString();
            Label(root, "Score2").text = result.OpponentRounds.ToString();
            teams.Find("ResultWin").gameObject.SetActive(result.WinnerTeamId == fixture.Team1Id);
            teams.Find("ResultLose").gameObject.SetActive(result.WinnerTeamId == fixture.Team2Id);
            for (int side = 0; side < 2; side++)
            {
                int number = side + 1;
                var club = result.Club(league, side);
                string name = club.name;
                string figure = club.badge;
                Label(teams, $"txt_team{number}").text = name;
                Badge(teams, $"clubicon{number}", name, figure, league, named: false);
                Badge(statistics, $"clubicon{number}", name, figure, league, named: true);
                var column = statistics.Find($"team{number}");
                column.gameObject.SetActive(scorecard != null);
                // The original Chinese K/D/A captions are spaced only 60 units apart.
                // Keep the English headers inside their own column, aligned with the actual counts.
                foreach (string key in new[] { "Kill", "Death", "A" })
                {
                    var header = Label(column, "title/" + key);
                    header.rectTransform.sizeDelta = new Vector2(52, 24);
                    header.horizontalOverflow = HorizontalWrapMode.Wrap;
                    header.verticalOverflow = VerticalWrapMode.Truncate;
                    FitCaption(header, header.text, 18);
                }
                FitCaption(Label(column, "title/AvgDamage"), Localize("累计花费 ($)", "Spent ($)"), 18);
            }
            var players = scorecard?.Players ?? Array.Empty<LegacyOpeningFpsScorecard.Player>();
            Action<MapPlayer, Button> inspect = null;
            void Link(Graphic target, MapPlayer player)
            {
                if (target is TMP_Text name)
                {
                    FitRosterName(name, player.Nickname, Mathf.Max(14, name.fontSize));
                    name.fontStyle |= FontStyles.Underline;
                }
                target.raycastTarget = true;
                var button = target.GetComponent<Button>() ?? target.gameObject.AddComponent<Button>();
                button.targetGraphic = target;
                button.onClick.AddListener(() =>
                {
                    if (!button.IsInteractable() || !button.isActiveAndEnabled)
                        return;
                    inspect ??= CreateReportProfile(root, league, result, scorecard, viewDay, replay);
                    inspect(player, button);
                });
            }
            ShowMvp(statistics.parent, scorecard, Link, league, result, viewDay);
            var damageLeader = StatLeader(players, player => player.Damage);
            var spendingLeader = StatLeader(players, player => player.TotalSpend);
            var headshotLeader = StatLeader(players, player => Fraction(player.HeadshotKills, player.Kills));
            if (scorecard != null)
                BindAccuracy(statistics, players);
            var ratingLeader = StatLeader(players, player => player.Rating);
            int mostKills = players.Count == 0 ? 0 : players.Max(player => player.Kills);
            int fewestDeaths = players.Count == 0 ? 0 : players.Min(player => player.Deaths);
            int mostAssists = players.Count == 0 ? 0 : players.Max(player => player.Assists);
            foreach (var player in players)
            {
                var row = statistics.Find($"team{player.Side + 1}/player{player.Slot + 1}");
                Link(row.Find("name").GetComponent<TMP_Text>(), player);
                ResultStat(row, "k", player.Kills.ToString(), player.Kills == mostKills);
                ResultStat(row, "d", player.Deaths.ToString(), player.Deaths == fewestDeaths);
                ResultStat(row, "a", player.Assists.ToString(), player.Assists == mostAssists);
                ResultStat(row, "AllDamage", ((int)player.Damage).ToString("N0", CultureInfo.InvariantCulture), player == damageLeader);
                ResultStat(row, "AvgDamage", player.TotalSpend.ToString("N0", CultureInfo.InvariantCulture), player == spendingLeader);
                if (replay != null && result.Replay != null &&
                    (player.Side == 0 ? result.Replay.Input.First : result.Replay.Input.Second)[player.Slot].MemberId == player.MemberId)
                {
                    var amount = Label(row, "AvgDamage");
                    FitCaption(amount, $"[{amount.text}]", 18);
                    amount.raycastTarget = true;
                    var button = amount.gameObject.AddComponent<Button>();
                    button.targetGraphic = amount;
                    button.transition = Selectable.Transition.None;
                    button.onClick.AddListener(() =>
                    {
                        if (button.isActiveAndEnabled && button.IsInteractable())
                            replay(player, LegacyFpsHistoryPage.Purchases);
                    });
                }
                ResultStat(row, "HeadShot", Percent(player.HeadshotKills, player.Kills), player == headshotLeader);
                ResultStat(row, "Rating", player.Rating.ToString("0.00", CultureInfo.InvariantCulture), player == ratingLeader);
            }
            var finishButton = root.Find("Btn_Finish").GetComponent<Button>();
            if (scorecard == null)
            {
                var notice = UnityEngine.Object.Instantiate(Label(root, "Btn_Finish/txt_timer"), statistics, false);
                notice.name = "FPS Statistics Unavailable";
                notice.rectTransform.anchoredPosition = Vector2.zero;
                notice.rectTransform.sizeDelta = new Vector2(700, 60);
                notice.raycastTarget = false;
                FitCaption(notice, Localize("本图无选手统计", "No player stats available for this map"), 24);
            }
            if (replay != null)
            {
                var video = UnityEngine.Object.Instantiate(finishButton, root, false);
                video.name = "Watch FPS Replay";
                FitCaption(Label(video.transform, "txt_timer"), Localize("观看回放", "Watch replay"), 24);
                video.onClick.AddListener(() => replay(null, LegacyFpsHistoryPage.Rounds));
            }
            finishButton.onClick.AddListener(() => finish());
            return page;
        }

        internal static Action BindReportClubs(Transform root, LegacyOpeningLeague league,
            LegacyOpeningLeague.PlayerFixture fixture, DateTime day, Action changed)
        {
            // GameEndResult uses UIClubIcon.ai_club on the statistics names. Keep the
            // recorded names on this map, but resolve the club's roster as of today.
            Action closeTeam = null;
            var font = Label(root, "Btn_Finish/txt_timer").font;
            Bind(1, fixture.Team1Id);
            Bind(2, fixture.Team2Id);
            return () => closeTeam?.Invoke();

            void Bind(int number, int teamId)
            {
                var name = root.Find($"Common/Statistics/clubicon{number}/name").GetComponent<TMP_Text>();
                FitRosterName(name, name.text, 20);
                name.overflowMode = TextOverflowModes.Ellipsis;
                name.fontStyle |= FontStyles.Underline;
                name.raycastTarget = true;
                var link = name.gameObject.AddComponent<Button>();
                link.targetGraphic = name;
                link.onClick.AddListener(() =>
                {
                    if (closeTeam != null || !link.isActiveAndEnabled || !link.IsInteractable()) return;
                    // The report may cover another full page (mail, schedule or cup preparation).
                    var host = LegacyOpeningScheduleView.Rect("FPS Report Team", root.parent, Vector2.zero, Vector2.one);
                    host.gameObject.AddComponent<Image>().color = root.Find("Bg").GetComponent<Image>().color;
                    closeTeam = LegacyOpeningCupView.OpenClubLink(link, root, "Team", league, day,
                        teamId, changed, Return, font, host);
                    if (closeTeam != null) return;
                    Return();
                    link.interactable = false;
                    name.fontStyle &= ~FontStyles.Underline;
                    name.text += Localize("（暂无阵容）", " (Roster unavailable)");

                    void Return()
                    {
                        closeTeam = null;
                        host.gameObject.SetActive(false);
                        UnityEngine.Object.Destroy(host.gameObject);
                        root.gameObject.SetActive(true);
                        if (link.isActiveAndEnabled) link.Select();
                    }
                });
            }
        }

        internal static void BindSeriesResult(Transform root, LegacyOpeningLeague league,
            LegacyOpeningFpsMatchResult selected, Action<LegacyOpeningFpsMatchResult> select, Action prepare)
        {
            var finish = root.Find("Btn_Finish").GetComponent<Button>();
            var fixture = selected.Fixture;
            // Use the footer beside the existing replay and finish controls, leaving the scorecard untouched.
            foreach (var game in league.GetFpsGames(fixture))
            {
                var tab = UnityEngine.Object.Instantiate(finish, root, false);
                tab.name = $"FPS Report Map {game.GameNumber}";
                tab.onClick.RemoveAllListeners();
                string map = LegacyOpeningFpsResearch.MapName(game.MapId);
                var (ours, theirs) = new LegacyOpeningLeague.ArchivedGame(game).ScoreAfterGame(league);
                string title = Localize($"第 {game.GameNumber} 图 · {map}", $"Map {game.GameNumber} · {map}");
                string score = Localize($"大比分 {ours}–{theirs}", $"Series {ours}–{theirs}");
                var text = Label(tab.transform, "txt_timer");
                FitCaption(text, $"{title}\n{game.PlayerRounds}–{game.OpponentRounds} · {score}", 19);
                tab.interactable = game != selected;
                if (game == selected)
                    text.color = new Color32(255, 210, 104, 255);
                else
                    tab.onClick.AddListener(() => select(game));
            }
            if (prepare == null || league.NextFpsSeriesMap(fixture) is not int next)
                return;
            var plan = UnityEngine.Object.Instantiate(finish, root, false);
            plan.name = "Prepare Next FPS Map";
            plan.onClick.RemoveAllListeners();
            FitCaption(Label(plan.transform, "txt_timer"), Localize("下一图备战", "Prepare next map"), 22);
            plan.onClick.AddListener(() => prepare());
            string name = LegacyOpeningFpsResearch.MapName(next);
            FitCaption(Label(finish.transform, "txt_timer"), Localize($"进入刀局 · {name}", $"Knife round · {name}"), 22);
        }

        internal static void BindPlayoffBonus(Transform root, LegacyOpeningLeague league, LegacyOpeningFpsMatchResult game,
            DateTime day, Action<LegacyOpeningLeagueSponsors.Entry> claim)
        {
            if (league.GetFpsPlayoffBonus(game, day) is not { } payment)
                return;
            var sponsors = league.LeagueSponsors;
            var button = UnityEngine.Object.Instantiate(root.Find("Btn_Finish").GetComponent<Button>(), root, false);
            button.name = "FPS Playoff Bonus";
            button.onClick.RemoveAllListeners();
            Refresh(payment);
            button.onClick.AddListener(() =>
            {
                if (!button.isActiveAndEnabled || !button.IsInteractable() || claim == null)
                    return;
                claim(payment);
                if (sponsors.SeasonBonus(payment.seasonId, day) is { } current)
                    Refresh(current);
            });

            void Refresh(LegacyOpeningLeagueSponsors.Entry entry)
            {
                button.interactable = !entry.paid && claim != null;
                string action = entry.paid ? Localize("赞助奖金已到账", "Sponsor bonus paid") :
                    claim == null ? Localize("赞助奖金待领", "Bonus unclaimed") : Localize("领取赞助奖金", "Claim sponsor bonus");
                FitCaption(Label(button.transform, "txt_timer"), action + "\n" + FormatMoney(sponsors.Amount(entry)), 20);
            }
        }

        internal static void BindDevelopment(Transform root, LegacyOpeningLeague league,
            LegacyOpeningFpsMatchResult game, int? nextMap, Func<int, Member, Member, bool> apply)
        {
            var finish = root.Find("Btn_Finish").GetComponent<Button>();
            var open = UnityEngine.Object.Instantiate(finish, root, false);
            open.name = "FPS Map Development";
            open.onClick.RemoveAllListeners();
            FitCaption(Label(open.transform, "txt_timer"), nextMap.HasValue
                ? Localize("成长与换人", "Growth & lineup") : Localize("本图成长", "Player growth"), 22);

            // Keep the map tabs on the left and the match actions on the right at any canvas width.
            var tabs = league.GetFpsGames(game.Fixture).Select(item => root.Find($"FPS Report Map {item.GameNumber}"))
                .Where(item => item != null).ToArray();
            var actions = new[] { root.Find("FPS Playoff Bonus"), open.transform, root.Find("Prepare Next FPS Map"),
                root.Find("Watch FPS Replay"), finish.transform }
                .Where(item => item != null).ToArray();
            int count = Math.Max(6, tabs.Length + actions.Length);
            var footer = tabs.Concat(actions).ToArray();
            for (int i = 0; i < footer.Length; i++)
            {
                int index = i < tabs.Length ? i : count - footer.Length + i;
                var rect = (RectTransform)footer[i];
                rect.anchorMin = new Vector2(index / (float)count, 0);
                rect.anchorMax = new Vector2((index + 1f) / count, 0);
                rect.offsetMin = new Vector2(8, 16);
                rect.offsetMax = new Vector2(-8, 73);
                var caption = Label(rect, "txt_timer");
                caption.rectTransform.anchorMin = Vector2.zero;
                caption.rectTransform.anchorMax = Vector2.one;
                caption.rectTransform.offsetMin = new Vector2(6, 1);
                caption.rectTransform.offsetMax = new Vector2(-6, -1);
                FitCaption(caption, caption.text, i < tabs.Length ? 19 : 22);
            }

            // The map score and team banner stay visible. The historical view also
            // keeps the original MVP and competition cards beside the growth report.
            var replaced = root.Find(nextMap.HasValue ? "Common" : "Common/Statistics");
            RectTransform panel = null;
            void Toggle(bool visible)
            {
                root.GetComponent<CanvasGroup>().interactable = !visible;
                replaced.gameObject.SetActive(!visible);
                foreach (var control in footer)
                    control.gameObject.SetActive(!visible);
                panel.gameObject.SetActive(visible);
            }
            open.onClick.AddListener(() =>
            {
                if (panel == null)
                    panel = BuildDevelopment(root, Label(finish.transform, "txt_timer").font, league, game, nextMap,
                        apply, () => Toggle(false));
                Toggle(true);
            });
        }

        private static LegacyRosterExperienceBar DevelopmentBar(Transform receipt, Transform parent, bool experience,
            float x, float y, Font font)
        {
            var item = receipt.Find((experience ? "Exp" : "Endurance") + "/Mask0/Item");
            var bar = (RectTransform)UnityEngine.Object.Instantiate(item.Find("UISizeBar"), parent, false);
            bar.name = experience ? "XP" : "Stamina";
            bar.anchorMin = bar.anchorMax = new Vector2(x, y);
            bar.anchoredPosition = Vector2.zero;
            if (experience)
            {
                var label = Label(bar, "expBar");
                label.font = font;
                label.rectTransform.sizeDelta = new Vector2(42, 25);
                FitCaption(label, Localize("经验", "XP"), 18);
            }
            else
            {
                var icon = (RectTransform)UnityEngine.Object.Instantiate(item.Find("Icon"), bar, false);
                icon.name = "Icon";
                icon.anchoredPosition = new Vector2(-3, 0);
            }
            foreach (var graphic in bar.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            return LegacyRosterExperienceBar.BindOriginal(bar);
        }

        private static void ShowDevelopmentBar(LegacyRosterExperienceBar bar, float before, float after, int limit, bool experience)
        {
            // Old scorecards have the changes but no capacities. Never borrow those
            // limits from today's roster or fabricate a full gauge.
            bar.gameObject.SetActive(limit > 0);
            if (limit <= 0)
                return;
            int cells = Math.Min(30, limit);
            float scale = cells / (float)limit;
            var rect = (RectTransform)bar.transform;
            // The mail gauge starts 18 units to the right of its icon. Leave room
            // for that offset and the end padding even in the two-column layout.
            float width = ((RectTransform)rect.parent).rect.width * (1 - rect.anchorMin.x) - 28;
            foreach (var grid in bar.GetComponentsInChildren<GridLayoutGroup>())
            {
                grid.cellSize = new Vector2(Mathf.Clamp(width / cells - grid.spacing.x, 2, 12), grid.cellSize.y);
                grid.constraint = GridLayoutGroup.Constraint.FixedRowCount;
                grid.constraintCount = 1;
            }
            if (experience)
            {
                bar.ShowGain(after * scale, cells, (after - before) * scale);
                return;
            }
            bar.Show(before * scale, cells);
            int index = 0;
            foreach (Transform cell in bar.transform.Find("UIbarFront"))
                cell.GetComponent<Image>().color = index++ < after * scale
                    ? new Color32(167, 236, 104, 255) : new Color32(229, 86, 87, 255);
        }

        private static RectTransform BuildDevelopment(Transform root, Font font, LegacyOpeningLeague league,
            LegacyOpeningFpsMatchResult game, int? nextMap, Func<int, Member, Member, bool> apply, Action back)
        {
            var panel = LegacyOpeningScheduleView.Rect("FPS Growth Panel", root, Vector2.zero, Vector2.one);
            panel.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups = true;
            panel.gameObject.AddComponent<Image>().color = Color.clear;
            var template = root.Find("Btn_Finish").GetComponent<Button>();
            var gold = new Color32(255, 210, 104, 255);
            var table = root.Find("Common/Statistics");
            var rowStyle = table.Find("team1/player1").GetComponent<Image>();
            var portrait = Resources.Load<GameObject>("UI/Club/fps_overview").transform.Find("TeamMembers/KeyPlayer/Head");
            var receipt = Resources.Load<GameObject>("UI/Club/MatchMail/Content_GameEndResult").transform;
            float tableBottom = nextMap.HasValue ? .30f : .108f;
            float rowStep = (.69f - tableBottom - .012f) / 5;
            Text Line(string name, string text, float left, float bottom, float right, float top, int size = 23) =>
                LegacyOpeningScheduleView.Label(name, panel, font, text, size, new Vector2(left, bottom), new Vector2(right, top));

            RectTransform Frame(string name, float left, float bottom, float right, float top, string title = null)
            {
                var frame = LegacyOpeningScheduleView.Rect(name, panel, new Vector2(left, bottom), new Vector2(right, top));
                var background = frame.gameObject.AddComponent<Image>();
                background.color = table.GetComponent<Image>().color;
                background.raycastTarget = false;
                if (title != null)
                {
                    var heading = UnityEngine.Object.Instantiate(table.Find("dk"), frame, false);
                    heading.name = "dk";
                    var label = Label(heading, "MVP");
                    label.rectTransform.anchorMin = Vector2.zero;
                    label.rectTransform.anchorMax = Vector2.one;
                    label.rectTransform.offsetMin = new Vector2(26, 0);
                    label.rectTransform.offsetMax = new Vector2(-16, 0);
                    FitCaption(label, title, 30);
                    label.alignment = TextAnchor.MiddleLeft;
                }
                return frame;
            }

            LegacyRosterFaceView PrepareRow(RectTransform row, int slot)
            {
                var image = row.GetComponent<Image>() ?? row.gameObject.AddComponent<Image>();
                image.sprite = rowStyle.sprite;
                image.type = rowStyle.type;
                image.color = rowStyle.color;
                var face = (RectTransform)UnityEngine.Object.Instantiate(portrait, row, false);
                face.name = "Head";
                face.anchorMin = face.anchorMax = new Vector2(.052f, .5f);
                face.anchoredPosition = Vector2.zero;
                face.localScale = Vector3.one * (row.rect.height * .88f / face.rect.height);
                var role = (RectTransform)UnityEngine.Object.Instantiate(root.Find("Common/MVP/start"), row, false);
                role.name = "Role";
                role.anchorMin = new Vector2(.112f, .105f);
                role.anchorMax = new Vector2(.29f, .445f);
                role.offsetMin = role.offsetMax = Vector2.zero;
                FitCaption(Label(role, "Text"), RoleLabel(LegacyStarterRoster.FpsSlots[slot]), 19);
                role.gameObject.SetActive(true);
                return face.GetComponent<LegacyRosterFaceView>();
            }
            Button Control(string name, string caption, float left, float bottom, float right, float top, Action click = null)
            {
                var button = UnityEngine.Object.Instantiate(template, panel, false);
                button.name = name;
                button.onClick.RemoveAllListeners();
                button.interactable = true;
                var area = (RectTransform)button.transform;
                area.anchorMin = new Vector2(left, bottom);
                area.anchorMax = new Vector2(right, top);
                area.offsetMin = area.offsetMax = Vector2.zero;
                if (click != null)
                    button.onClick.AddListener(() => click());
                var label = Label(area, "txt_timer");
                label.name = "Label";
                label.supportRichText = false;
                label.rectTransform.anchorMin = new Vector2(.02f, .04f);
                label.rectTransform.anchorMax = new Vector2(.98f, .96f);
                label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
                FitCaption(label, caption, 22);
                button.gameObject.SetActive(true);
                return button;
            }

            string map = LegacyOpeningFpsResearch.MapName(game.MapId);
            float left = nextMap.HasValue ? .028f : .262f;
            float right = nextMap.HasValue ? .492f : .9665f;
            Frame("Map", left, tableBottom, right, .785f,
                Localize($"第 {game.GameNumber} 图 · {map} · 我方成长", $"Map {game.GameNumber} · {map} · Player growth"));
            left += .009f;
            right -= .009f;
            float Column(float fraction) => Mathf.Lerp(left, right, fraction);
            Line("Growth Players", Localize("出场选手", "Player"), Column(.112f), .69f, Column(.39f), .74f, 20)
                .alignment = TextAnchor.MiddleLeft;
            Line("Growth Columns", Localize("体力与经验（赛前 → 赛后）", "Stamina and XP (before → after)"),
                Column(.4f), .69f, right, .74f, 20).alignment = TextAnchor.MiddleLeft;
            Action dismiss = back;
            Control("Close FPS Growth", Localize("返回战报", "Back to report"), .817f, .015f, .9665f, .068f, () => dismiss());
            if (game.Development.Count == 0)
                Line("Missing Growth", Localize("本图未记录成长数据", "No growth data recorded for this map"),
                    left, tableBottom, right, .69f);
            else
            {
                // Names and slots belong to the played map, even after a substitution or transfer.
                foreach (var player in game.Statistics.Players.Where(line => line.Side == 0))
                {
                    float y = .69f - player.Slot * rowStep;
                    float bottom = y - rowStep + .005f;
                    var row = LegacyOpeningScheduleView.Rect($"Played {player.MemberId}", panel,
                        new Vector2(left, bottom), new Vector2(right, y));
                    PrepareRow(row, player.Slot).Show(player.Figure, player.CustomFigure ?? "");
                    Line($"Player {player.MemberId}", player.Nickname, Column(.112f), (bottom + y) / 2,
                        Column(.394f), y, 22).alignment = TextAnchor.MiddleLeft;
                    string changes = "—";
                    foreach (var entry in game.Development)
                        if (entry.MemberId == player.MemberId)
                        {
                            changes = FormattableString.Invariant($"{entry.EnduranceBefore} → {entry.EnduranceAfter}\n{entry.ExperienceBefore:0.00} → {entry.ExperienceAfter:0.00}");
                            ShowDevelopmentBar(DevelopmentBar(receipt, row, false, .68f, .73f, font),
                                entry.EnduranceBefore, entry.EnduranceAfter, entry.EnduranceLimit, false);
                            ShowDevelopmentBar(DevelopmentBar(receipt, row, true, .68f, .27f, font),
                                entry.ExperienceBefore, entry.ExperienceAfter, entry.ExperienceLimit, true);
                            break;
                        }
                    var numbers = Line($"Growth {player.MemberId}", changes, Column(.4f), bottom, Column(.635f), y, 21);
                    numbers.lineSpacing = nextMap.HasValue ? 1.25f : 1.9f;
                    numbers.alignment = TextAnchor.MiddleRight;
                }
            }
            if (nextMap is not int next)
                return panel;

            string nextName = LegacyOpeningFpsResearch.MapName(next);
            Frame("Next Map", .509f, tableBottom, .9665f, .785f,
                Localize($"下一图 · {nextName} · 当前首发", $"Next map · {nextName} · Starting lineup"));
            Line("Lineup Columns", Localize("选择要调整的位置", "Select a slot to change"), .567f, .69f, .757f, .74f, 20)
                .alignment = TextAnchor.MiddleLeft;
            Line("Lineup Stamina", Localize("当前体力", "Current stamina"), .765f, .69f, .955f, .74f, 20)
                .alignment = TextAnchor.MiddleLeft;
            var slots = new Button[LegacyStarterRoster.FpsSlots.Length];
            var faces = new LegacyRosterFaceView[slots.Length];
            var staminaBars = new LegacyRosterExperienceBar[slots.Length];
            int selected = -1, candidate = 0;
            Member outgoing = null;
            Member[] choices = Array.Empty<Member>();
            Frame("Lineup Summary", .028f, .108f, .9665f, .283f);
            var cost = Line("Series Win Bonus", "", .035f, .222f, .96f, .28f, 21);
            cost.color = gold;
            var status = Line("Lineup Status", "", .035f, .17f, .96f, .222f);
            var abilities = Line("Slot Abilities", "", .035f, .112f, .96f, .17f, 21);
            var otherSlot = Control("Switch FPS Slot", "", .81f, .116f, .958f, .166f);
            var preview = Line("Lineup Preview", "", .136f, .004f, .482f, .096f, 21);
            var previous = Control("Previous Candidate", Localize("上一位", "Previous"), .028f, .015f, .126f, .068f);
            var forward = Control("Next Candidate", Localize("下一位", "Next"), .49f, .015f, .59f, .068f);
            var confirm = Control("Apply FPS Lineup", Localize("确认换人", "Confirm change"), .617f, .015f, .793f, .068f);
            otherSlot.onClick.AddListener(() =>
            {
                if (selected < 0 || !otherSlot.gameObject.activeInHierarchy)
                    return;
                int destination = Array.IndexOf(league.PlayerTeam.Members.ToArray(), choices[candidate]);
                if (destination >= 0)
                    Select(destination, outgoing);
            });
            previous.onClick.AddListener(() => Browse(-1));
            forward.onClick.AddListener(() => Browse(1));
            confirm.onClick.AddListener(Confirm);
            for (int i = 0; i < slots.Length; i++)
            {
                int slot = i;
                float y = .69f - slot * rowStep;
                slots[i] = Control($"Change FPS Slot {i}", "", .518f, y - rowStep + .005f, .9575f, y, () => Select(slot));
                var row = (RectTransform)slots[i].transform;
                faces[i] = PrepareRow(row, i);
                var name = Label(row, "Label");
                name.rectTransform.anchorMin = new Vector2(.112f, .5f);
                name.rectTransform.anchorMax = new Vector2(.53f, 1);
                name.alignment = TextAnchor.MiddleLeft;
                LegacyOpeningScheduleView.Label("Off Role", row, font, Localize("非擅长 −10%", "Off-role −10%"), 19,
                    new Vector2(.306f, .08f), new Vector2(.53f, .46f), TextAnchor.MiddleLeft).color = gold;
                LegacyOpeningScheduleView.Label("Current", row, font, "", 21,
                    new Vector2(.54f, .12f), new Vector2(.64f, .88f), TextAnchor.MiddleRight);
                staminaBars[i] = DevelopmentBar(receipt, row, false, .68f, .5f, font);
            }
            string hint = Localize("确认后沿用新首发，已赛地图不变。", "Confirmed changes carry over to future maps. Completed maps stay unchanged.");
            dismiss = () => { Refresh(hint); back(); };
            Refresh(hint);
            return panel;

            string Role(int slot) => RoleLabel(LegacyStarterRoster.FpsSlots[slot]);
            string Name(Member member) => member.Draft.PlayerIdentity.Nickname;
            string Stamina(Member member) => $"{member.Draft.Endurance}/{member.Draft.Growth.Endurance}";
            string Assignment(Member member, int slot) => $"{Name(member)} → {Role(slot)}" +
                (LegacyOpeningLeague.MatchesFpsRole(member, slot) ? "" : Localize("（五项能力 −10%）", " (all five abilities −10%)"));

            void PreviewBonus(Member substitute = null)
            {
                if (!league.Settings.IsEmailEnabled(LegacyOpeningSettings.EmailType.MatchResult))
                {
                    cost.text = BlockedResultMessage;
                    return;
                }
                // Swapping two starters never changes participation. A benched player still
                // qualifies if they played an earlier map, even if that map was lost.
                long Estimate(Member replacement) => league.ProjectFpsBonuses(game.Fixture, outgoing, replacement)
                    .Where(row => row.FirstMap > 0 || row.Starts).Sum(row => row.Bonus);
                string amount = FormatMoney(Estimate(null));
                if (selected >= 0)
                    amount += " → " + FormatMoney(Estimate(substitute));
                cost.text = Localize($"若系列赛获胜，预计奖金支出 {amount}（每位出场选手只计一次）",
                    $"Estimated cost if you win the series  {amount}  ·  One bonus per participant");
            }

            void Refresh(string message)
            {
                selected = -1;
                PreviewBonus();
                status.text = message;
                abilities.text = "";
                otherSlot.gameObject.SetActive(false);
                preview.text = "";
                previous.interactable = forward.interactable = confirm.interactable = false;
                for (int i = 0; i < slots.Length; i++)
                {
                    var member = league.PlayerTeam.Members[i];
                    var label = Label(slots[i].transform, "Label");
                    var identity = member.Draft.PlayerIdentity;
                    faces[i].Show(identity.Figure, identity.CustomFigure ?? "");
                    label.text = Name(member);
                    label.color = Color.white;
                    slots[i].image.color = rowStyle.color;
                    slots[i].transform.Find("Off Role").gameObject.SetActive(!LegacyOpeningLeague.MatchesFpsRole(member, i));
                    Label(slots[i].transform, "Current").text = Stamina(member);
                    ShowDevelopmentBar(staminaBars[i], member.Draft.Endurance, member.Draft.Endurance,
                        member.Draft.Growth.Endurance, false);
                }
            }

            void Select(int slot, Member partner = null)
            {
                var starter = league.PlayerTeam.Members[slot];
                var alternatives = league.AllPlayerMembers.Where(member => member != starter).ToArray();
                int choice = partner == null ? 0 : Array.IndexOf(alternatives, partner);
                if (choice < 0)
                    return;
                if (selected >= 0)
                {
                    Label(slots[selected].transform, "Label").color = Color.white;
                    slots[selected].image.color = rowStyle.color;
                }
                selected = slot;
                Label(slots[selected].transform, "Label").color = gold;
                slots[selected].image.color = new Color32(74, 103, 145, 255);
                outgoing = starter;
                choices = alternatives;
                candidate = choice;
                previous.interactable = forward.interactable = choices.Length > 1;
                confirm.interactable = choices.Length > 0;
                Browse(0);
            }

            void Browse(int delta)
            {
                if (selected < 0 || choices.Length == 0)
                    return;
                candidate = (candidate + delta + choices.Length) % choices.Length;
                var incoming = choices[candidate];
                int other = Array.IndexOf(league.PlayerTeam.Members.ToArray(), incoming);
                otherSlot.gameObject.SetActive(other >= 0);
                abilities.rectTransform.anchorMax = new Vector2(other >= 0 ? .795f : .96f, .17f);
                if (other >= 0)
                    Label(otherSlot.transform, "Label").text = ViewSlotCaption(other);
                confirm.interactable = other >= 0 || league.HasFpsReserveContract(incoming, game.Fixture.Date);
                if (!confirm.interactable)
                {
                    preview.text = Name(incoming);
                    status.text = Localize("合同已到期，请选择其他选手。", "Contract expired. Choose another player.");
                    abilities.text = cost.text = "";
                    return;
                }
                PreviewBonus(other < 0 ? incoming : null);
                string bench = Localize("替补", "Bench");
                string source = other < 0 ? bench : Role(other);
                preview.text = $"{candidate + 1}/{choices.Length}   ·   {source}   ·   {Name(incoming)}\n" +
                    LineupCondition(league, incoming);
                status.text = Assignment(incoming, selected) + "     /     " +
                    (other < 0 ? $"{Name(outgoing)} → {bench}" : Assignment(outgoing, other));
                var before = league.CreateFpsStarter(outgoing, selected).Abilities;
                var after = league.CreateFpsStarter(incoming, selected).Abilities;
                abilities.text = Role(selected) + Localize("（原首发 → 候选）   ", " (starter → candidate)   ") +
                    string.Join("    ", LegacyOpeningPlayerAbility.FpsLabels.Select((label, i) =>
                        FormattableString.Invariant($"{label} {before[i]:0.##} → {after[i]:0.##}")));
            }

            void Confirm()
            {
                if (selected < 0 || !confirm.interactable || !panel.gameObject.activeInHierarchy)
                    return;
                var incoming = choices[candidate];
                string change = status.text;
                if (apply(selected, outgoing, incoming))
                    Refresh(Localize("首发已更新", "Lineup updated") + "   ·   " + change);
                else
                    Refresh(Localize("阵容未变，请重新选择。", "Lineup unchanged. Select a slot again."));
            }
        }

        private static Action<MapPlayer, Button> CreateReportProfile(Transform root, LegacyOpeningLeague league,
            LegacyOpeningFpsMatchResult game, LegacyOpeningFpsScorecard card, DateTime day, Action<MapPlayer, LegacyFpsHistoryPage> replay)
        {
            var overlay = LegacyOpeningScheduleView.Rect("FPS Report Profile", root, Vector2.zero, Vector2.one);
            overlay.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .8f);
            overlay.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups = true;
            var reportInput = root.GetComponent<CanvasGroup>();
            var snapshot = (RectTransform)Load("fps_lineup_profile_frame", overlay).transform;
            snapshot.name = "Map Player";
            snapshot.Find("Btn_Close").gameObject.SetActive(false);
            var detail = LegacyOpeningFpsTacticManagerView.CreateProfile(overlay, out var window);
            window.name = "Current Player";
            var current = (RectTransform)window.transform;
            BindCaptions(window)();
            var close = current.Find("Btn_Close").GetComponent<Button>();
            close.transform.SetAsLastSibling();
            Button source = null;
            MapPlayer selected = null;
            close.onClick.AddListener(() =>
            {
                overlay.gameObject.SetActive(false);
                reportInput.interactable = true;
                source.Select();
            });
            var template = root.Find("Btn_Finish").GetComponent<Button>();
            var font = Label(template.transform, "txt_timer").font;
            var missing = LegacyOpeningScheduleView.Label("Unavailable", current, font,
                Localize("当前名单中没有这名选手", "Player unavailable on the current roster"), 22,
                new Vector2(.05f, .42f), new Vector2(.95f, .58f));
            var head = Resources.Load<GameObject>("UI/Club/fps_overview").transform.Find("TeamMembers/KeyPlayer/Head");
            var portrait = (RectTransform)UnityEngine.Object.Instantiate(head, snapshot, false);
            portrait.anchorMin = portrait.anchorMax = new Vector2(.5f, 1);
            portrait.pivot = new Vector2(.5f, .5f);
            portrait.anchoredPosition = new Vector2(0, -142);
            portrait.localScale = Vector3.one * (130 / Mathf.Max(1, portrait.rect.height));
            Text Line(string name, float y, float height = .052f, int size = 23) =>
                LegacyOpeningScheduleView.Label(name, snapshot, font, "", size,
                    new Vector2(.055f, y), new Vector2(.945f, y + height));
            var nickname = Line("Nickname", .704f, .054f, 29);
            nickname.color = new Color32(255, 210, 104, 255);
            var team = Line("Club", .656f);
            var map = Line("Map", .599f);
            var kda = Line("KDA", .534f);
            var rating = Line("Performance", .478f);
            var accuracy = Line("Accuracy", .421f);
            var awp = Line("AWP", .365f);
            var abilities = Line("Starting Abilities", .204f, .15f, 21);
            Button Control(string name, string caption, float x, float y, float width, Action action)
            {
                var button = UnityEngine.Object.Instantiate(template, snapshot, false);
                button.name = name;
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => action());
                var rect = (RectTransform)button.transform;
                rect.anchorMin = new Vector2(x, y);
                rect.anchorMax = new Vector2(x + width, y + .068f);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                var label = Label(rect, "txt_timer");
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.offsetMin = new Vector2(7, 1);
                label.rectTransform.offsetMax = new Vector2(-7, -1);
                FitCaption(label, caption, 21);
                return button;
            }
            var fights = Control("Player Fights", "", .055f, .033f, .435f,
                () => replay?.Invoke(selected, LegacyFpsHistoryPage.Fights));
            var utility = Control("Player Utility", "", .51f, .033f, .435f,
                () => replay?.Invoke(selected, LegacyFpsHistoryPage.Utility));
            Control("Previous Player", Localize("上一位", "Previous player"), .055f, .12f, .435f, () => Browse(-1));
            Control("Next Player", Localize("下一位", "Next player"), .51f, .12f, .435f, () => Browse(1));
            return (player, button) =>
            {
                source = button;
                overlay.gameObject.SetActive(true);
                window.SetActive(true);
                overlay.SetAsLastSibling();
                reportInput.interactable = false;
                float scale = Mathf.Min(1, overlay.rect.width / 1000, overlay.rect.height / 920);
                snapshot.localScale = current.localScale = Vector3.one * scale;
                snapshot.anchoredPosition = Vector2.left * (244 * scale);
                current.anchoredPosition = Vector2.right * (244 * scale);
                Show(player);
                close.Select();
            };

            void Browse(int delta)
            {
                int index = selected.Side * 5 + selected.Slot;
                Show(card.Players[(index + delta + card.Players.Count) % card.Players.Count]);
            }

            void Show(MapPlayer player)
            {
                selected = player;
                FitCaption(Label(snapshot, "Title/Text"), Localize("本图表现", "Map performance"), 20);
                FitCaption(Label(current, "Title/Text"), Localize("当前资料", "Current profile"), 20);
                portrait.GetComponent<LegacyRosterFaceView>().Show(player.Figure, player.CustomFigure ?? "");
                nickname.text = player.Nickname;
                team.text = (player.Side == 0 ? card.FirstTeam : card.SecondTeam).Name + "  ·  " +
                    RoleLabel(LegacyStarterRoster.FpsSlots[player.Slot]);
                string name = LegacyOpeningFpsResearch.MapName(game.MapId);
                map.text = FormatDate(game.Fixture.Date) + "  ·  " +
                    Localize($"第 {game.GameNumber} 图 · {name}", $"Map {game.GameNumber} · {name}");
                kda.text = Localize($"击杀 {player.Kills}   阵亡 {player.Deaths}   助攻 {player.Assists}",
                    $"Kills {player.Kills}   Deaths {player.Deaths}   Assists {player.Assists}");
                string score = player.Rating.ToString("0.00", CultureInfo.InvariantCulture);
                string damage = ((int)player.Damage).ToString("N0", CultureInfo.InvariantCulture);
                rating.text = Localize($"评分 {score}   总伤害 {damage}", $"Rating {score}   Total damage {damage}");
                accuracy.text = Localize("命中率", "Accuracy") + $"   {player.Hits}/{player.Shots}   {Percent(player.Hits, player.Shots)}";
                awp.text = Localize("AWP 命中率", "AWP accuracy") + "   " + (player.HasAwpStats
                    ? $"{player.AwpHits}/{player.AwpShots}   {Percent(player.AwpHits, player.AwpShots)}"
                    : Localize("未记录", "No data"));
                var input = game.Replay?.Input;
                var starter = input == null ? null : (player.Side == 0 ? input.First : input.Second)[player.Slot];
                bool recorded = starter?.MemberId == player.MemberId;
                abilities.text = recorded ? Localize("本图开局能力", "Starting abilities on this map") + "\n" +
                    string.Join("    ", LegacyOpeningPlayerAbility.FpsLabels.Select((label, index) =>
                        FormattableString.Invariant($"{label} {starter.Abilities[index]:0.##}"))) : "";
                fights.interactable = recorded && replay != null;
                utility.interactable = fights.interactable && input.Rules >= LegacyFpsRulesVersion.V3;
                FitCaption(Label(utility.transform, "txt_timer"), utility.interactable
                    ? Localize("查看本图投掷", "View utility on this map")
                    : Localize("无投掷数据", "No utility data"), 21);
                FitCaption(Label(fights.transform, "txt_timer"), fights.interactable
                    ? Localize("查看本图交火", "View fights on this map")
                    : Localize("本图无可用录像", "No replay available for this map"), 21);

                // A later substitute at the same slot must never stand in for an archived player.
                var (club, member) = league.CurrentMatchParticipant(game.Fixture, player.MemberId, day);
                missing.gameObject.SetActive(member == null);
                detail.SetVisible(member != null);
                if (member == null)
                    return;
                detail.Show(member, league, RoleLabel, day);
                detail.SetMatchTeam(club, league.IdentityEditConfig.Colors, FormatDate(day),
                    club.Members.Take(5).Any(item => item.Id == member.Id));
            }
        }

        private static void ShowMvp(Transform common, LegacyOpeningFpsScorecard scorecard, Action<Graphic, MapPlayer> link,
            LegacyOpeningLeague league, LegacyOpeningFpsMatchResult result, DateTime day)
        {
            var person = common.Find("MVP");
            var kda = common.Find("MvpKDA");
            person.gameObject.SetActive(scorecard != null);
            kda.gameObject.SetActive(scorecard != null);
            if (scorecard == null)
                return;

            // UICompetitionKDA keeps the first tied starter. CSGame leaves eco at zero,
            // so the reverse economy fallback for a win with no ratings or kills takes the last slot.
            var team = scorecard.Players.Where(player => player.Side == scorecard.WinnerSide);
            var winner = team.OrderByDescending(player => player.Rating).ThenByDescending(player => player.Kills).First();
            if (winner.Rating == 0 && winner.Kills == 0)
                winner = team.Last();
            person.GetComponentInChildren<LegacyRosterFaceView>(true)?.Show(winner.Figure, winner.CustomFigure ?? "");
            var name = person.Find("Head/name").GetComponent<TMP_Text>();
            link(name, winner);
            person.Find("id").gameObject.SetActive(false); // The prefab displays the ID through Head/name.
            var head = person.Find("Head");
            var hit = head.GetComponent<Image>();
            if (hit == null)
            {
                hit = head.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
            }
            link(hit, winner);

            // Prefer map-time identity. A player occupying the same slot today may have joined much later.
            var original = string.IsNullOrEmpty(winner.Nation) || winner.Positions.Count == 0
                ? league.CurrentMatchParticipant(result.Fixture, winner.MemberId, day).Member : null;
            var fallback = original?.Draft.PlayerIdentity;
            bool hasNation = !string.IsNullOrEmpty(winner.Nation);
            string nation = hasNation ? winner.Nation : fallback?.Nation;
            string region = hasNation ? winner.Region : fallback?.Region;
            Label(person, "nation").text = "";
            var flag = person.Find("nation/img_nation").GetComponent<Image>();
            flag.gameObject.SetActive(!string.IsNullOrEmpty(nation));
            if (flag.gameObject.activeSelf)
            {
                LegacyRosterPortraits.ShowNationFlag(flag, nation);
                var origin = Label(flag.transform, "nationName");
                origin.supportRichText = false;
                FitCaption(origin, LegacyRegionLabels.Origin(
                    league.IdentityEditConfig.DisplayNation(nation, nation), nation, region), 20);
                origin.alignment = TextAnchor.MiddleLeft;
            }

            Label(person, "Position").text = "";
            IReadOnlyList<string> roles = winner.Positions;
            if (roles.Count == 0)
                roles = original?.Draft.Positions ?? new[] { LegacyStarterRoster.FpsSlots[winner.Slot] };
            LegacyOpeningRoleTags.Bind(person.Find("Position/Position"), roles, RoleLabel, profile: roles.Count > 2);
            FitCaption(Label(person, "start/Text"), Localize("首发", "Starter"), 20);
            Label(kda, "Kill/Value").text = winner.Kills.ToString("0.0", CultureInfo.InvariantCulture);
            Label(kda, "Death/Value").text = winner.Deaths.ToString("0.0", CultureInfo.InvariantCulture);
            Label(kda, "Assist/Value").text = winner.Assists.ToString("0.0", CultureInfo.InvariantCulture);
            Label(kda, "Rating/Value").text = winner.Rating.ToString("0.00", CultureInfo.InvariantCulture);
        }

        private static void BindAccuracy(Transform statistics, IReadOnlyList<LegacyOpeningFpsScorecard.Player> players)
        {
            // GameEndResult numbers the second Accuracy child differently on every row.
            Text AwpCell(Transform row) => row.GetComponentsInChildren<Text>(true).Single(item =>
                item.transform.parent == row && item.name.StartsWith("Accuracy (", StringComparison.Ordinal));

            var leader = StatLeader(players, player => Fraction(player.Hits, player.Shots));
            var sniper = players.Where(player => player.HasAwpStats && player.AwpHits > 0)
                .OrderByDescending(player => Fraction(player.AwpHits, player.AwpShots)).FirstOrDefault();
            var headers = new List<(Text all, Text awp)>();
            bool counts = false;
            for (int team = 1; team <= 2; team++)
            {
                var title = statistics.Find($"team{team}/title");
                var all = Label(title, "Accuracy");
                var awp = AwpCell(title);
                headers.Add((all, awp));
                foreach (var label in new[] { all, awp })
                {
                    label.raycastTarget = true;
                    var button = label.gameObject.AddComponent<Button>();
                    button.targetGraphic = label;
                    button.onClick.AddListener(() =>
                    {
                        counts = !counts;
                        Refresh();
                    });
                }
            }
            Refresh();

            void Refresh()
            {
                foreach (var header in headers)
                {
                    FitCaption(header.all, counts ? Localize("[命中/开火]", "[Hits/shots]") : Localize("[命中率]", "[Accuracy]"), 18);
                    FitCaption(header.awp, counts ? Localize("[AWP 命中/开火]", "[AWP hits/shots]") : Localize("[AWP 命中率]", "[AWP accuracy]"), 18);
                }
                foreach (var player in players)
                {
                    var row = statistics.Find($"team{player.Side + 1}/player{player.Slot + 1}");
                    Show(Label(row, "Accuracy"), player.Hits, player.Shots, player == leader, true);
                    Show(AwpCell(row), player.AwpHits, player.AwpShots, player == sniper, player.HasAwpStats);
                }
            }

            void Show(Text cell, int hits, int shots, bool highlight, bool available)
            {
                string value = !available ? Localize("未记录", "No data") :
                    counts ? $"{hits}/{shots}" : Percent(hits, shots);
                FitCaption(cell, value, 18);
                cell.color = highlight ? Color.yellow : Color.white;
            }
        }

        private static LegacyOpeningFpsScorecard.Player StatLeader(IReadOnlyList<LegacyOpeningFpsScorecard.Player> players,
            Func<LegacyOpeningFpsScorecard.Player, float> select) => players.OrderByDescending(select).FirstOrDefault();

        private static void ResultStat(Transform row, string name, string value, bool highlighted)
        {
            var label = Label(row, name);
            label.text = value;
            label.color = highlighted ? Color.yellow : Color.white;
        }

        private static float Fraction(int count, int total) => total == 0 ? 0f : count / (float)total;

        private static string Percent(int count, int total) =>
            (Fraction(count, total) * 100).ToString("0.00", CultureInfo.InvariantCulture) + "%";
    }
}
