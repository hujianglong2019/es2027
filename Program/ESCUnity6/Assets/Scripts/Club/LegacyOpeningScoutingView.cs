using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Step = ESportsClub.Club.LegacyManagerTutorialOverlay.Step;
using Sequence = ESportsClub.Club.LegacyManagerTutorial.Sequence;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningScoutingView
    {
        private Action closeClub;
        private static readonly Color Muted = new(0.69f, 0.77f, 0.86f);

        private readonly RectTransform root, clubs, players, follows, tasks;
        private readonly ScrollRect clubList, rosterList;
        private const float ScoutingRowHeight = 60f;
        private readonly Transform[] investigationRows;
        private readonly CanvasGroup scoutingControls;
        private readonly Font font;
        private readonly Action onChanged, refreshCaptions;
        internal Action<LegacyOpeningRecruitment.Candidate> ProspectRequested { get; set; }
        internal Action<int, int> RivalReportRequested { get; set; }
        internal Action<LegacyOpeningContractMarket.Listing> ListingRequested { get; set; }
        private readonly Text division, clubHeader, listingStatus, assignmentBlock;
        private readonly Button checkListing, profileButton, nextFollowed;
        private RectTransform profile;
        private readonly Text observer, noAnalyst, candidate, knowledge, status, capacity, searchState;
        private readonly Button assign, cancel, selectObserver, seek;
        private LegacyManagerTutorialOverlay tutorial;
        private LegacyOpeningScoutSearchView searchPicker;
        private GameObject stopDialog;
        private LegacyOpeningLeague league;
        private LegacyOpeningLeague.LeagueTeam[] opponents;
        private DateTime date;
        private int teamIndex, memberIndex, selectedObserver;

        internal bool IsOpen => root.gameObject.activeInHierarchy;
        internal void SetMarketOpen(bool open) => LegacyOpeningTransferWindow.Cover(root, open);

        internal LegacyOpeningScoutingView(Transform parent, Font font, Action onChanged, Action onClose, Action onMarket)
        {
            this.font = font;
            this.onChanged = onChanged;
            root = Rect("Club Scouting", parent, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = new Color(0.04f, 0.055f, 0.08f, 0.76f);
            LegacyOpeningHomeView.FitPageBackdrop(root.GetComponent<Image>());
            var panel = LegacyOpeningFreeMarketView.ComparisonShell("Scouting Panel", root, root, font);
            panel.Find("TabsBg").gameObject.SetActive(false);
            var title = panel.Find("Title/Text").GetComponent<Text>();
            title.text = "球探考察";
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 16;
            title.resizeTextMaxSize = 28;
            scoutingControls = panel.gameObject.AddComponent<CanvasGroup>();
            division = Label("Scouting League", panel, "", 20, TextAnchor.MiddleLeft, .24f, .919f, .525f, .99f);
            MakeButton("Open Free Market", panel, "自由市场", onMarket, .77f, .925f, .905f, .981f);
            LegacyOpeningCareerMenu.Bind(panel, "Btn_Close", "Close Scouting", () => onClose());

            clubHeader = Label("Club List Header", panel, "", 18, TextAnchor.MiddleLeft, .025f, .852f, .255f, .908f);
            clubHeader.color = Muted;
            nextFollowed = MakeButton("Next Followed Rival", panel, "", NextFollowed, .025f, .797f, .255f, .852f);
            Label("Player List Header", panel, "所属选手", 18, TextAnchor.MiddleLeft, 0.275f, 0.79f, 0.38f, 0.88f).color = Muted;
            profileButton = MakeButton("Open Scouting Profile", panel, "", OpenProfile, .385f, .803f, .55f, .868f);
            var transferList = Resources.Load<GameObject>("UI/Club/player_market").transform.Find("TeamMember/Scroll View");
            clubList = CreateScoutingList(transferList, "Rival Clubs", panel, new Vector2(.025f, .04f), new Vector2(.255f, .79f));
            rosterList = CreateScoutingList(transferList, "Rival Players", panel, new Vector2(.275f, .19f), new Vector2(.55f, .79f));
            clubs = clubList.content;
            // Player and watchlist controls must never move independently.
            players = Rect("Rival Names", rosterList.content, Vector2.zero, new Vector2(.635f, 1));
            follows = Rect("Rival Follows", rosterList.content, new Vector2(.65f, 0), Vector2.one);
            checkListing = MakeButton("Check Scouted Listing", panel, "", CheckListing, 0.275f, 0.108f, 0.55f, 0.18f);
            listingStatus = Label("Scouted Listing Status", panel, "", 16, TextAnchor.MiddleCenter, 0.275f, 0.025f, 0.55f, 0.105f);
            var investigate = Resources.Load<GameObject>("UI/Club/observer_search").transform.Find("Investigate");
            analystCard = DeskCard(investigate.Find("Item/Observer"), "Desk Analyst", .817f, "Select",
                "Inspect Scouting Analyst", InspectAnalyst);
            analystCard.Find("Busy").gameObject.SetActive(false);
            analystCard.Find("SelectBtn").gameObject.SetActive(false);
            observer = analystCard.Find("Icon/Name").GetComponent<Text>();
            observer.name = "Assigned Observer";
            noAnalyst = Label("Vacant Scouting Analyst", panel, "", 19, TextAnchor.MiddleLeft, .58f, .75f, .815f, .89f);
            selectObserver = MakeButton("Select Scouting Observer", panel, "切换", NextObserver, .836f, .754f, .975f, .821f);
            targetCard = DeskCard(investigate.Find("TargetPlayer"), "Desk Target", .65f, "Button",
                "Inspect Scouting Target", OpenProfile);
            candidate = targetCard.Find("Name").GetComponent<Text>();
            candidate.name = "Scouting Candidate";
            knowledge = Label("Knowledge", panel, "", 18, TextAnchor.MiddleLeft, .836f, .582f, .975f, .719f);
            status = Label("Investigation Status", panel, "", 18, TextAnchor.MiddleLeft, 0.58f, 0.46f, 0.975f, 0.55f);
            assign = MakeButton("Start Investigation", panel, "安排考察", Assign, 0.58f, 0.37f, 0.765f, 0.445f);
            cancel = MakeButton("Cancel Investigation", panel, "取消当前考察", Cancel, 0.785f, 0.37f, 0.975f, 0.445f);
            capacity = Label("Task Capacity", panel, "", 18, TextAnchor.MiddleLeft, 0.58f, 0.27f, 0.735f, 0.35f);
            assignmentBlock = Label("Investigation Block", panel, "", 16, TextAnchor.MiddleRight, 0.74f, 0.27f, 0.975f, 0.35f);
            tasks = Rect("Active Investigations", panel, new Vector2(0.58f, 0.04f), new Vector2(0.975f, 0.27f));
            investigationRows = LegacyOpeningScoutSearchView.InvestigationSlots(tasks, font);
            searchState = Label("Scouting Search Status", panel, "", 16, TextAnchor.MiddleLeft, .836f, .823f, .975f, .894f);
            seek = MakeButton("Find Free Agent Candidates", panel, "搜寻选手", Search, .605f, .925f, .755f, .981f);
            refreshCaptions = BindCaptions(root.gameObject);
            Close();
        }

        internal void Show(LegacyOpeningLeague state, DateTime currentDate)
        {
            closeClub?.Invoke();
            searchPicker?.Close();
            CloseProfile();
            analystProfile?.Close();
            refreshCaptions();
            if (league != state)
            {
                league = state;
                opponents = null;
                teamIndex = memberIndex = selectedObserver = 0;
            }
            date = currentDate.Date;
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            LegacyOpeningTransferWindow.Resize(root, (RectTransform)scoutingControls.transform, true);
            ReloadRoster();
            ShowTutorial();
        }

        internal void ReloadRoster(int? focusId = null)
        {
            closeClub?.Invoke();
            CloseStopDialog();
            CloseProfile();
            // A replacement can occupy the same slot. Follow the member ID, not the row index.
            var previousClub = opponents is { Length: > 0 } ? opponents[teamIndex] : null;
            int? previous = previousClub?.Members[memberIndex].Id;
            int leagueId = league.GetEnrolledLeagueId(date);
            division.text = league.LeagueOptions.Single(option => option.Id == leagueId).DisplayName;
            opponents = league.Scouting.OpponentsOn(date).ToArray();
            if (opponents.Length == 0)
            {
                Clear(clubs);
                Clear(players);
                Clear(follows);
                ShowRow(clubList, 0, 0);
                ShowRow(rosterList, 0, 0);
                Refresh();
                return;
            }
            if ((focusId ?? previous) is int id && FindPlayer(id, out int club, out int player))
            {
                SelectTeam(club, player);
                return;
            }
            int seller = Array.FindIndex(opponents, team => team.Id == previousClub?.Id);
            SelectTeam(Math.Max(0, seller), 0);
            if (focusId.HasValue)
                listingStatus.text = Localize("原选手已不在考察名单。", "Player no longer available to scout.");
        }

        private bool FindPlayer(int id, out int club, out int player)
        {
            club = Array.FindIndex(opponents, team => team.Members.Any(entry => entry.Id == id));
            player = club < 0 ? -1 : Array.FindIndex(opponents[club].Members.ToArray(), entry => entry.Id == id);
            return player >= 0;
        }

        private void CloseProfile()
        {
            if (profile == null)
                return;
            searchPicker?.Close();
            profile.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(profile.gameObject);
            profile = null;
            LegacyOpeningTransferWindow.Cover((RectTransform)scoutingControls.transform, false);
        }

        private void OpenProfile()
        {
            if (!IsOpen || !profileButton.IsInteractable() || profile != null)
                return;
            var member = opponents[teamIndex].Members[memberIndex];
            var report = league.Scouting.GetReport(member.Id, date);
            var draft = league.ContractMarket.PlayerAfterAgingOn(member, date).Draft;
            var shell = profile = LegacyOpeningFreeMarketView.ComparisonShell("Scouting Player Profile", root, root, font);
            var controls = LegacyOpeningFreeMarketView.ProfileControls(shell);
            LegacyOpeningTransferWindow.Cover((RectTransform)scoutingControls.transform, true);
            shell.Find("TabsBg").gameObject.SetActive(false);
            shell.Find("Title/Text").GetComponent<Text>().text = Localize("考察资料", "Scouting profile");
            LegacyOpeningCareerMenu.Bind(shell, "Btn_Close", "Close Scouting Profile", CloseProfile);
            LegacyOpeningFreeMarketView.FillInvestigationProfile(shell, font, league, date, draft, member.Id, report, member);
            string change = InvestigationMove(league, member, date);
            Label("Scouting Profile Club", shell, change ?? division.text + " · " + opponents[teamIndex].Name,
                19, TextAnchor.MiddleCenter, .04f, .85f, .96f, .92f).color = Muted;
            bool Current() => shell != null && shell == profile && shell.gameObject.activeInHierarchy &&
                controls.interactable && opponents[teamIndex].Members.ElementAtOrDefault(memberIndex)?.Id == member.Id;
            var progress = Label("Scouting Profile Progress", shell, "", 18, TextAnchor.MiddleCenter, .04f, .16f, .36f, .23f);
            var market = league.ContractMarket;
            Button follow = null;
            Color idle = default, idleText = default;
            void SetFollowed(bool followed)
            {
                follow.image.color = idle;
                LegacyOpeningHomeView.StyleMarketFollow(follow, followed);
                follow.GetComponentInChildren<Text>().color = followed ? Color.white : idleText;
            }
            follow = MakeButton("Follow Scouting Profile", shell, "", () =>
            {
                if (!Current())
                    return;
                SetFollowed(market.ToggleFollow(member.Id));
                RefreshPlayers();
                onChanged();
            }, .05f, .055f, .29f, .15f);
            idle = follow.image.color;
            idleText = follow.GetComponentInChildren<Text>().color;
            SetFollowed(market.IsFollowed(member.Id));
            Button manage = null;
            manage = MakeButton("Assign From Scouting Profile", shell, "", () =>
            {
                if (!Current() || !manage.IsInteractable())
                    return;
                searchPicker = new LegacyOpeningScoutSearchView(root, controls, font, league, date, SelectedObserverId(), id =>
                {
                    selectedObserver = Math.Max(0, Array.FindIndex(league.ObserversOn(date).ToArray(), slot => slot.Staff.Id == id));
                    UpdateTask(true);
                    if (Current())
                        UpdateProfile();
                }, rival: member);
            }, .31f, .055f, .62f, .15f);
            void UpdateProfile()
            {
                var latest = league.Scouting.GetReport(member.Id, date);
                progress.text = InvestigationStatus(latest.Remaining, latest.Completed, league.Scouting.Duration);
                manage.interactable = latest.Remaining > 0 || !latest.FullKnowledge;
                manage.GetComponentInChildren<Text>().text = latest.Remaining > 0 ? Localize("管理考察", "Manage investigation") :
                    latest.FullKnowledge ? Localize("已完全了解", "Fully scouted") : Localize("安排考察", "Investigate");
            }
            UpdateProfile();
            var price = Label("Scouting Profile Price", shell, "", 18, TextAnchor.MiddleCenter, .37f, .16f, .96f, .23f);
            Button review = null;
            void ShowPrice(LegacyOpeningContractMarket.Listing offer)
            {
                review.interactable = offer != null && ListingRequested != null;
                if (offer == null)
                {
                    price.text = market.UnavailableReason(member.Id, date);
                    return;
                }
                price.text = InvestigationPrice(market, offer, date);
            }
            review = MakeButton("Review Scouting Profile Offer", shell, Localize("查看转会报价", "Review transfer offer"), () =>
            {
                if (!Current() || !review.IsInteractable())
                    return;
                var offer = market.FindOffer(member.TeamId, member.Id, date);
                if (offer == null)
                {
                    ShowPrice(null);
                    return;
                }
                CloseProfile();
                ListingRequested?.Invoke(offer);
            }, .64f, .055f, .95f, .15f);
            ShowPrice(checkListing.interactable ? market.FindOffer(member.TeamId, member.Id, date) : null);
            LegacyOpeningFreeMarketView.FitLabels(shell);
        }

        internal static string InvestigationPrice(LegacyOpeningContractMarket market,
            LegacyOpeningContractMarket.Listing offer, DateTime day)
        {
            string fee = FormatMoney(market.FeeFor(offer, day).Cash);
            int points = market.CupPointsFor(offer, day);
            string kind = offer.Direct ? Localize("未挂牌", "Unlisted") : Localize("挂牌", "Listed");
            string unit = points == 1 ? "cup point" : "cup points";
            return Localize($"{kind} · 转会费 {fee} + {points} 杯赛积分",
                $"{kind} · Transfer fee {fee} + {points} {unit}");
        }

        private void CheckListing()
        {
            if (!IsOpen || !checkListing.IsInteractable())
                return;
            var team = opponents[teamIndex];
            int id = team.Members[memberIndex].Id;
            var listing = league.ContractMarket.FindOffer(team.Id, id, date);
            if (listing == null)
                listingStatus.text = league.ContractMarket.UnavailableReason(id, date);
            else
                ListingRequested?.Invoke(listing);
        }

        internal void Close()
        {
            closeClub?.Invoke();
            CloseStopDialog();
            searchPicker?.Close();
            analystProfile?.Close();
            CloseProfile();
            CancelTutorial();
            root.gameObject.SetActive(false);
        }

        private void ShowTutorial()
        {
            if (tutorial != null || !league.ManagerTutorial.ShouldShow(Sequence.Scouting))
                return;
            tutorial = LegacyManagerTutorialOverlay.Show(root, font, league, "Manager Scouting Tutorial", null, () =>
            {
                tutorial = null;
                league.ManagerTutorial.Finish(Sequence.Scouting);
                onChanged();
            },
                new Step(Localize("通常需要对选手进行进一步的考察来获得更多信息。", "Scout a player to learn more about their ability and potential."), (RectTransform)knowledge.transform),
                new Step(Localize("在左侧选择要考察的俱乐部和选手，再点击这里安排考察。", "Select a club and player on the left, then click here to assign a scout."), (RectTransform)assign.transform),
                new Step(Localize("这里可以查看任务的剩余天数和已完成的考察报告。", "Check the days left on each assignment and read completed reports here."), tasks));
        }

        internal void CancelTutorial()
        {
            if (tutorial != null)
                tutorial.Cancel();
            tutorial = null;
        }

        private void SelectTeam(int index, int member)
        {
            teamIndex = index;
            memberIndex = member;
            Clear(clubs);
            ShowRow(clubList, opponents.Length, teamIndex);
            for (int i = 0; i < opponents.Length; i++)
            {
                int selection = i;
                var club = MakeListButton(clubs, "Rival Club", opponents[i].Name, i, opponents.Length,
                    i == index, () => SelectTeam(selection, 0));
                DecorateClub(club, opponents[i]);
            }
            RefreshPlayers();
        }

        private IEnumerable<int> FollowedRivals() => opponents.SelectMany(team => team.Members)
            .Select(player => player.Id).Where(league.ContractMarket.IsFollowed);

        private void NextFollowed()
        {
            if (!IsOpen || !nextFollowed.IsInteractable() || opponents.Length == 0)
                return;
            var ids = FollowedRivals().ToArray();
            if (ids.Length == 0)
                return;
            int current = Array.IndexOf(ids, opponents[teamIndex].Members[memberIndex].Id);
            if (FindPlayer(ids[(current + 1) % ids.Length], out int club, out int player))
                SelectTeam(club, player);
        }

        private void RefreshPlayers(bool preservePosition = false)
        {
            Clear(players);
            Clear(follows);
            var members = opponents[teamIndex].Members;
            if (!preservePosition)
                ShowRow(rosterList, members.Count, memberIndex);
            for (int i = 0; i < members.Count; i++)
            {
                int selection = i;
                int id = members[i].Id;
                var follow = MakeListButton(follows, "Follow Rival Player", "", i, members.Count, false, () =>
                {
                    if (!IsOpen || !scoutingControls.interactable || opponents[teamIndex].Members.ElementAtOrDefault(selection)?.Id != id)
                        return;
                    league.ContractMarket.ToggleFollow(id);
                    RefreshPlayers(preservePosition: true);
                    onChanged();
                });
                LegacyOpeningHomeView.StyleMarketFollow(follow, league.ContractMarket.IsFollowed(id));
                var player = MakeListButton(players, "Rival Player", members[i].Draft.PlayerIdentity.Nickname, i, members.Count,
                    i == memberIndex, () =>
                    {
                        memberIndex = selection;
                        RefreshPlayers();
                    });
                DecoratePlayer(player, members[i]);
            }
            Refresh();
        }

        private void RefreshCandidate(int analystId, bool hasAnalyst)
        {
            int count = FollowedRivals().Count();
            nextFollowed.interactable = count > 0;
            nextFollowed.GetComponentInChildren<Text>().text = count == 0
                ? Localize("本联赛暂无关注", "No followed rivals in this league")
                : count == 1 ? Localize("定位关注选手", "Find followed rival")
                : Localize($"下一位关注选手（{count}）", $"Next followed rival ({count})");
            profileButton.GetComponentInChildren<Text>().text = Localize("查看选手资料", "Player profile");
            checkListing.GetComponentInChildren<Text>().text = Localize("查看转会报价", "Review transfer offer");
            targetCard.gameObject.SetActive(opponents.Length > 0);
            profileButton.interactable = opponents.Length > 0;
            if (opponents.Length == 0)
            {
                CloseRivalCard();
                candidate.text = knowledge.text = status.text = assignmentBlock.text = "";
                assign.interactable = cancel.interactable = checkListing.interactable = false;
                listingStatus.text = Localize("本赛季对手尚未确定。", "This season's opponents are not yet confirmed.");
                return;
            }
            var team = opponents[teamIndex];
            var member = team.Members[memberIndex];
            var closing = league.ContractMarket.WindowCloses(date);
            bool retiring = league.IsAiPendingRetirement(member.Id, date);
            checkListing.interactable = ListingRequested != null && closing.HasValue && !retiring;
            listingStatus.text = retiring ? league.ContractMarket.UnavailableReason(member.Id, date) :
                closing is DateTime end
                ? Localize($"转会截止 {FormatDate(end)}", $"Window closes {FormatDate(end)}")
                : Localize("转会窗口已关闭，仍可考察。", "Window closed. Scouting is still available.");
            var scouting = league.Scouting;
            var report = scouting.GetReport(member.Id, date);
            var draft = league.ContractMarket.PlayerAfterAgingOn(member, date).Draft;
            LegacyOpeningScoutSearchView.TargetDetails(targetCard, league, date, draft, report);
            candidate.text = draft.PlayerIdentity.Nickname + " · " + team.Name;
            knowledge.text = Localize("当前能力了解 ", "Ability known ") + Percent(report.Current) +
                Localize("\n潜力了解 ", "\nPotential known ") + Percent(report.Potential);
            status.text = InvestigationStatus(report.Remaining, report.Completed, scouting.Duration);
            assign.interactable = scouting.CanAssignTo(member.Id, date, analystId);
            cancel.interactable = report.Remaining > 0;
            assignmentBlock.text = report.Remaining > 0 || assign.interactable ? "" :
                report.FullKnowledge ? Localize("已完全了解", "Fully scouted") :
                !hasAnalyst ? Localize("请先聘用分析师", "Hire an analyst first") :
                Localize("该分析师任务已满", "Analyst at capacity");
            ShowRivalCard(team, member, report);
        }

        private void Refresh()
        {
            clubHeader.text = Localize("联赛俱乐部 · 点队徽查看", "Clubs · Click a badge");
            var scouting = league.Scouting;
            var observerSlots = league.ObserversOn(date).ToArray();
            if (selectedObserver >= observerSlots.Length)
                selectedObserver = 0;
            int analystId = SelectedObserverId();
            int active = scouting.ActiveCountFor(date, analystId);
            analystCard.gameObject.SetActive(observerSlots.Length != 0);
            noAnalyst.gameObject.SetActive(observerSlots.Length == 0);
            if (observerSlots.Length == 0)
                noAnalyst.text = Localize("没有在任分析师", "No analyst assigned");
            else
            {
                var staff = observerSlots[selectedObserver].Staff;
                LegacyOpeningScoutSearchView.ObserverDetails(analystCard.Find("Icon"), staff, date);
                observer.text = staff.Name;
            }
            selectObserver.gameObject.SetActive(observerSlots.Length > 1);
            RefreshCandidate(analystId, observerSlots.Length > 0);
            var search = scouting.CurrentSeek(analystId);
            int left = search == null ? 0 : Math.Max(0, (search.Start.AddDays(scouting.SeekDays) - date).Days);
            searchState.text = search == null ? Localize($"搜寻用时 {scouting.SeekDays} 天", $"Search time: {Days(scouting.SeekDays)}") :
                Localize($"搜寻中 · 剩余 {left} 天", $"Searching · {Days(left)} left");
            seek.GetComponentInChildren<Text>().text = search == null
                ? Localize("搜寻选手", "Find players") : Localize("管理搜寻", "Manage search");
            capacity.text = Localize("进行中 ", "Active ") + active + " / " + LegacyOpeningScouting.Capacity;

            int taskIndex = 0;
            foreach (var task in scouting.TasksFor(date, analystId))
            {
                if (scouting.Prospect(task.MemberId) is { } prospect)
                {
                    var info = scouting.ProspectReport(prospect, date);
                    var identity = prospect.Player.PlayerIdentity;
                    string report = Localize($"能力了解 {Percent(info.Current)}\n潜力了解 {Percent(info.Potential)}",
                        $"Ability known {Percent(info.Current)}\nPotential known {Percent(info.Potential)}");
                    AddTask("Free Agent Investigation", taskIndex++, task, identity.Nickname, identity.Nation, true,
                        () => ProspectRequested?.Invoke(prospect), report);
                    continue;
                }
                bool local = FindPlayer(task.MemberId, out int targetTeam, out int targetMember);
                var player = local ? opponents[targetTeam].Members[targetMember] : scouting.TaskRival(task.MemberId, date);
                if (player == null)
                    continue;
                string caption = InvestigationName(league, player, date);
                AddTask(task.Remaining > 0 ? "Active Investigation" : "Completed Investigation",
                    taskIndex++, task, player.Draft.PlayerIdentity.Nickname, player.Draft.PlayerIdentity.Nation, false, () =>
                    {
                        if (!IsOpen || !scoutingControls.interactable)
                            return;
                        if (analystId != SelectedObserverId() ||
                            !scouting.TasksFor(date, analystId).Any(entry => entry.MemberId == task.MemberId))
                        {
                            UpdateTask(false);
                            return;
                        }
                        if (FindPlayer(task.MemberId, out int club, out int member))
                        {
                            SelectTeam(club, member);
                            OpenProfile();
                        }
                        else
                            RivalReportRequested?.Invoke(analystId, task.MemberId);
                    }, caption: caption);
            }
            while (taskIndex < investigationRows.Length)
                LegacyOpeningScoutSearchView.EmptyInvestigation(investigationRows[taskIndex++]);
        }

        internal static string InvestigationName(LegacyOpeningLeague league, LegacyOpeningLeague.LeagueMember player,
            DateTime day) => player.Draft.PlayerIdentity.Nickname +
            (league.IsAiPendingRetirement(player.Id, day) ? Localize("\n即将退役", "\nRetiring") :
             league.Scouting.MoveSinceAssignment(player, day) != null ? Localize("\n已转会", "\nTransferred") : "");

        internal static string InvestigationMove(LegacyOpeningLeague league, LegacyOpeningLeague.LeagueMember player,
            DateTime day)
        {
            var move = league.Scouting.MoveSinceAssignment(player, day);
            if (move == null)
                return null;
            string from = league.GetMatchTeam(move.sellerId).Name;
            string to = league.GetMatchTeam(move.buyerId).Name;
            return FormatDate(move.Delivery) + Localize($" · 从 {from} 转至 {to}", $" · Moved from {from} to {to}");
        }

        private void AddTask(string key, int index, (int MemberId, int Remaining) task,
            string name, string nation, bool freeAgent, Action open, string report = null, string caption = null)
        {
            var row = investigationRows[index];
            LegacyOpeningScoutSearchView.ShowInvestigation(row,
                freeAgent ? name + Localize("\n自由选手", "\nFree agent") : caption ?? name,
                nation, task.Remaining, league.Scouting.Duration,
                freeAgent && task.Remaining > 0 ? "\n" + FormatDate(date.AddDays(task.Remaining)) : null,
                report ?? Localize("查看报告", "View report"));
            LegacyOpeningSocialPanel.Wire(row, key, open);
            string id = "Cancel Scouting Task " + index;
            var stop = row.Find("btncancel") ?? row.Find(id);
            stop.gameObject.SetActive(task.Remaining > 0);
            if (task.Remaining <= 0)
                return;
            int? owner = league.Scouting.ActiveInvestigator(task.MemberId, date, freeAgent);
            stop.Find("cancel").GetComponent<Text>().text = Localize("取消", "Cancel");
            LegacyOpeningSocialPanel.Wire(stop, id, () => RequestStop(task.MemberId, name, freeAgent, owner));
        }

        private int SelectedObserverId() => selectedObserver == 0 ? league.DefaultObserverId(date) :
            league.ObserversOn(date).ElementAt(selectedObserver).Staff.Id;

        private void NextObserver()
        {
            selectedObserver = (selectedObserver + 1) % league.ObserversOn(date).Count();
            Refresh();
        }

        internal void SearchWith(int observerId)
        {
            int index = Array.FindIndex(league.ObserversOn(date).ToArray(), a => a.Staff.Id == observerId);
            if (index < 0 || !IsOpen)
                return;
            selectedObserver = index;
            Refresh();
            CancelTutorial();
            Search();
        }

        private void Search()
        {
            int preferred = league.ObserverOn(SelectedObserverId(), date)?.Staff.Id ?? 0;
            searchPicker?.Close();
            searchPicker = new LegacyOpeningScoutSearchView(root, scoutingControls, font, league, date, preferred, id =>
            {
                selectedObserver = Math.Max(0, Array.FindIndex(league.ObserversOn(date).ToArray(), a => a.Staff.Id == id));
                UpdateTask(true);
            });
        }

        private void Assign()
        {
            if (IsOpen && assign.IsInteractable())
                UpdateTask(league.Scouting.TryAssignTo(opponents[teamIndex].Members[memberIndex].Id, date, SelectedObserverId()));
        }

        private void Cancel()
        {
            if (IsOpen && cancel.IsInteractable())
            {
                var player = opponents[teamIndex].Members[memberIndex];
                RequestStop(player.Id, player.Draft.PlayerIdentity.Nickname, false, league.Scouting.ActiveInvestigator(player.Id, date));
            }
        }

        private void CloseStopDialog()
        {
            if (stopDialog == null)
                return;
            stopDialog.SetActive(false);
            UnityEngine.Object.Destroy(stopDialog);
            stopDialog = null;
            scoutingControls.interactable = true;
        }

        private void RequestStop(int id, string name, bool freeAgent, int? owner)
        {
            if (!IsOpen || !scoutingControls.interactable)
                return;
            var scouting = league.Scouting;
            bool Current() => owner.HasValue && scouting.ActiveInvestigator(id, date, freeAgent) == owner;
            if (!Current() || league.ObserverOn(owner.Value, date) is not { } analyst)
            {
                UpdateTask(false);
                return;
            }
            stopDialog = LegacyOpeningScoutSearchView.ConfirmStop(root, scoutingControls,
                scoutingControls.transform.localScale, font, false, name, () =>
                {
                    stopDialog = null;
                    if (!Current() || !scouting.Cancel(id, date))
                    {
                        UpdateTask(false);
                        return;
                    }
                    // The selected rival may be assigned to a different analyst than the one on screen.
                    selectedObserver = Math.Max(0, Array.FindIndex(league.ObserversOn(date).ToArray(), a => a.Staff.Id == owner.Value));
                    UpdateTask(true);
                    searchState.text += "\n" + Localize($"已取消对 {name} 的考察，空出 1 个名额。",
                        $"Investigation of {name} cancelled. One slot freed.");
                }, analyst.Staff.Name);
        }

        private void UpdateTask(bool changed)
        {
            Refresh();
            if (changed)
                onChanged();
            else
                status.text = Localize("考察任务已变化，请重新选择。", "Scouting tasks have changed. Select again.");
        }

        internal static string Days(int count) => count == 1 ? "1 day" : $"{count} days";

        internal static string InvestigationStatus(int remaining, int completed, int duration) =>
            remaining > 0 ? Localize($"考察中 · 剩余 {remaining} 天", $"Scouting · {Days(remaining)} left") :
            completed > 0 ? Localize($"已完成 {completed} 次考察", $"Reports completed: {completed}") :
            Localize($"考察耗时 {duration} 天", $"Scouting time: {Days(duration)}");

        internal static string Percent(float value) =>
            ((int)(value * 100f)).ToString(CultureInfo.InvariantCulture) + "%";

        private static ScrollRect CreateScoutingList(Transform template, string name, RectTransform parent,
            Vector2 min, Vector2 max)
        {
            var frame = (RectTransform)UnityEngine.Object.Instantiate(template, parent, false);
            frame.name = name;
            frame.anchorMin = min;
            frame.anchorMax = max;
            frame.offsetMin = frame.offsetMax = Vector2.zero;
            var view = frame.GetComponent<ScrollRect>();
            view.horizontal = false;
            view.vertical = true;
            view.movementType = ScrollRect.MovementType.Clamped;
            view.scrollSensitivity = ScoutingRowHeight;
            view.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            view.verticalScrollbar.navigation = new Navigation { mode = Navigation.Mode.None };
            view.verticalScrollbar.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, -5);
            view.viewport.GetComponent<Image>().raycastTarget = true;
            view.content.anchoredPosition = Vector2.zero;
            return view;
        }

        private static void ShowRow(ScrollRect view, int count, int index)
        {
            // Use the transfer list's native row height for a full squad. Keep the
            // existing scroll offset unless a direct jump would hide the selection.
            float viewport = ((RectTransform)view.transform).rect.height;
            float height = Mathf.Max(viewport, count * ScoutingRowHeight);
            view.StopMovement();
            view.viewport.offsetMax = new Vector2(height > viewport ? -14f : 0f, 0f);
            view.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            float offset = view.content.anchoredPosition.y;
            if (count > 0)
            {
                float row = height / count;
                offset = Mathf.Clamp(offset, row * (index + 1) - viewport, row * index);
            }
            view.content.anchoredPosition = new Vector2(0, Mathf.Clamp(offset, 0, height - viewport));
        }

        private Button MakeListButton(RectTransform parent, string name, string title, int index, int count,
            bool selected, Action click)
        {
            float top = 1f - (float)index / count;
            var rect = Rect(name, parent, new Vector2(0, top - 1f / count), new Vector2(1, top));
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = rect.gameObject.AddComponent<Image>();
            button.onClick.AddListener(click.Invoke);
            Label("Label", rect, title, 17, TextAnchor.MiddleCenter, .025f, 0, .975f, 1);
            rect.offsetMin = new Vector2(0, 2);
            rect.offsetMax = new Vector2(0, -2);
            button.image.color = LegacyOpeningContractMarketView.ListingRowColor(index, selected);
            return button;
        }

        private Button MakeButton(string name, Transform parent, string title, Action click,
            float left, float bottom, float right, float top)
        {
            var source = name switch
            {
                "Start Investigation" or "Assign From Scouting Profile" =>
                    Resources.Load<GameObject>("UI/Club/observer_search").transform.Find("Investigate/OKButton"),
                "Cancel Investigation" =>
                    Resources.Load<GameObject>("UI/Club/observer_search").transform.Find("Investigate/CancelBtn"),
                "Find Free Agent Candidates" =>
                    Resources.Load<GameObject>("UI/Club/free_market").transform.Find("Observer/SeekBtn"),
                _ => Resources.Load<GameObject>("UI/Club/market_filter_conditions").transform.Find("btnReset")
            };
            var rect = (RectTransform)UnityEngine.Object.Instantiate(source, parent, false);
            rect.name = name;
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var label = rect.Find("Text").GetComponent<Text>();
            label.name = "Label";
            label.font = font;
            label.text = title;
            label.raycastTarget = false;
            LegacyOpeningFreeMarketView.FitLabels(rect);
            var button = rect.GetComponent<Button>();
            button.onClick.AddListener(click.Invoke);
            return button;
        }

        private Text Label(string name, Transform parent, string title, int size, TextAnchor alignment,
            float left, float bottom, float right, float top)
        {
            var text = Rect(name, parent, new Vector2(left, bottom), new Vector2(right, top)).gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.color = Color.white;
            text.alignment = alignment;
            text.supportRichText = false;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 12;
            text.resizeTextMaxSize = size;
            text.raycastTarget = false;
            text.text = title;
            return text;
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 minimum, Vector2 maximum)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = minimum;
            rect.anchorMax = maximum;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static void Clear(Transform rows)
        {
            for (int i = rows.childCount - 1; i >= 0; i--)
            {
                var row = rows.GetChild(i).gameObject;
                row.SetActive(false);
                if (Application.isPlaying)
                    UnityEngine.Object.Destroy(row);
                else
                    UnityEngine.Object.DestroyImmediate(row);
            }
        }
    }
}
