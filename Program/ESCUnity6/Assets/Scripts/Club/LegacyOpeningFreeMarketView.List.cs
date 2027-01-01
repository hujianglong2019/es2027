using System;
using System.Collections.Generic;
using System.Linq;
using static ESportsClub.Club.LegacyTitleGameSettings;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Candidate = ESportsClub.Club.LegacyOpeningRecruitment.Candidate;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningFreeMarketView
    {
        private bool showFreeList;
        private RectTransform originalList, agentRows, freeOfferHint;
        private Button seekButton, rivalClubs, reportOptions;
        private LegacyOpeningStaffCenterView analystProfile;

        internal Action RivalClubsRequested { get; set; }
        internal Action StaffCenterRequested { get; set; }
        internal bool CanUsePageHistory => originalList != null && originalList.gameObject.activeInHierarchy &&
            marketControls.interactable && root.GetComponent<CanvasGroup>()?.interactable != false &&
            comparison == null && history?.IsOpen != true && analystProfile?.IsOpen != true;

        internal void SetHomePage(bool homePage)
        {
            var backdrop = root.GetComponent<Image>();
            if (homePage)
                LegacyOpeningHomeView.FitPageBackdrop(backdrop);
            else
                backdrop.raycastPadding = Vector4.zero;
            if (rivalClubs != null)
                rivalClubs.gameObject.SetActive(homePage);
        }

        private Text resultCount;
        private readonly List<(Button Button, Vector2 Min, Vector2 Max)> shortcuts = new();
        private readonly List<(Text Label, string Column, string Chinese, string English)> freeHeaders = new();
        private string freeSort;
        private bool freeDescending;

        private bool CanBrowseAgents => requester == null &&
            coverFor == null && !league.NeedsStartingPlayers;

        private void ShowAgentList()
        {
            if (CanBrowseAgents) showFreeList = true;
            ShowTasks(false);
            Refresh();
        }

        private void ShowAgentTerms(Candidate candidate)
        {
            showFreeList = false;
            if (selected == candidate)
                Refresh();
            else
                Select(candidate);
        }

        private void BuildAgentList()
        {
            originalList = (RectTransform)LegacyOpeningCareerMenu.Instantiate(
                "UI/Club/free_market", shell, "Original Transfer Free Market", font).transform;
            freeOfferHint = LegacyOpeningTrainingHint.Create(originalList, font, "Market Negotiation Hint");
            var team = originalList.Find("TeamMember");
            var view = team.Find("Scroll View").GetComponent<ScrollRect>();
            agentRows = view.content;
            agentRows.pivot = new Vector2(.5f, 1);
            agentRows.anchoredPosition = Vector2.zero;
            view.horizontal = false;
            view.vertical = true;
            view.movementType = ScrollRect.MovementType.Clamped;
            seekButton = originalList.Find("Observer/SeekBtn").GetComponent<Button>();
            seekButton.name = "Market Scout Search";
            seekButton.onClick.AddListener(OpenSearch);
            var seats = originalList.Find("Observer/Staffer");
            for (int i = 0; i < seats.childCount; i++)
                LegacyOpeningCareerMenu.Bind(seats.GetChild(i), "Empty/Add", $"Market Observer Vacancy {i}",
                    () => StaffCenterRequested?.Invoke());
            rivalClubs = Button("Browse Rival Clubs", originalList, "", () =>
            {
                if (!CanUsePageHistory || report != null) return;
                view.StopMovement();
                RivalClubsRequested?.Invoke();
            }, .627f, .69f, .787f, .733f);
            rivalClubs.gameObject.SetActive(false);
            reportOptions = Button("Scout Report Options", originalList, "", () =>
            {
                if (report != null && showFreeList && marketControls.interactable)
                    ShowAgentTerms(selected);
            }, .341f, .94f, .591f, .983f);
            resultCount = team.Find("FilterResult/FindResult").GetComponent<Text>();
            resultCount.rectTransform.sizeDelta = new Vector2(405, 36);
            resultCount.rectTransform.anchoredPosition = new Vector2(-320, 1);
            void Column(string id, string zh, string en)
            {
                var target = team.Find("title/" + id);
                var label = target.GetComponent<Text>();
                label.raycastTarget = true;
                label.resizeTextForBestFit = true;
                label.resizeTextMaxSize = label.fontSize;
                label.resizeTextMinSize = 11;
                freeHeaders.Add((label, id, zh, en));
                var key = target.GetComponent<Button>();
                key.name = id == "follow" ? "Sort Free Agent Follows" : "Sort Free Agent " + id;
                key.onClick.AddListener(() =>
                {
                    if (id == "follow")
                    {
                        freeSort = null;
                        sortFollows.onClick.Invoke();
                        return;
                    }
                    bool descending = id == freeSort && !freeDescending;
                    freeSort = id;
                    freeDescending = descending;
                    followOrder = FollowOrder.Default;
                    IComparable Value(Candidate c) => id switch
                    {
                        "potential" => RatingKnown(c) ? c.Player.GetOverallRating(league.RatingMagnification) : 0,
                        "id" => c.Player.PlayerIdentity.Nickname,
                        "age" => date.Year - c.Player.PlayerIdentity.BirthDate.Year,
                        "position" => RoleIndex(c.Player),
                        "nation" => c.Player.PlayerIdentity.Nation,
                        "value" => KnownValue(c) ?? 0L,
                        _ => 0
                    };
                    var offers = MatchingOffers();
                    comparisonRanks = (descending ? offers.OrderByDescending(Value) : offers.OrderBy(Value))
                        .Select((candidate, rank) => (candidate, rank))
                        .ToDictionary(pair => pair.candidate, pair => pair.rank);
                    Refresh();
                });
            }
            Column("follow", "关注", "Follow");
            Column("potential", "评分", "Rating");
            Column("id", "ID", "ID");
            Column("age", "年龄", "Age");
            Column("position", "位置", "Role");
            var club = team.Find("title/club");
            club.GetComponent<Text>().raycastTarget = false;
            club.GetComponent<Button>().enabled = false;
            club.Find("Image").gameObject.SetActive(false);
            Column("nation", "国家/地区", "Nation");
            Column("value", "身价", "Value");
            foreach (var control in new[] { compare, renewals, editFilters, toggleFilters, budgetButton, back, scoutFilter })
            {
                var item = (RectTransform)control.transform;
                shortcuts.Add((control, item.anchorMin, item.anchorMax));
            }
        }

        private void ArrangeFreeMarket(bool list)
        {
            if (!list) CloseAgentCard();
            if (list && originalList == null)
                BuildAgentList();
            if (originalList == null) return;
            originalList.gameObject.SetActive(list);
            marketBody.gameObject.SetActive(!list && !taskBody.gameObject.activeSelf);
            LegacyOpeningTransferWindow.Resize(root, shell, list);
            for (int i = 0; i < shortcuts.Count; i++)
            {
                var (button, min, max) = shortcuts[i];
                var rect = (RectTransform)button.transform;
                rect.SetParent(list ? originalList : marketBody, false);
                if (list)
                {
                    float left = i < 6 ? .213f + .128f * i : .804f;
                    min = new Vector2(left, i < 6 ? .94f : .69f);
                    max = min + new Vector2(i < 6 ? .122f : .16f, .043f);
                }
                rect.anchorMin = min;
                rect.anchorMax = max;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
            }
        }

        // UIStaffHead.ShowStaffDetail opens the employed analyst. The desk's SeekBtn starts a search.
        private void OpenMarketAnalyst(int id)
        {
            if (!CanUsePageHistory || league.ObserverOn(id, date) == null)
                return;
            CloseAgentCard();
            analystProfile ??= new LegacyOpeningStaffCenterView(root, font, () =>
            {
                RefreshMarketSearch();
                RefreshAnalystDesk();
                changed();
            }, null)
            {
                InvestigationRequested = (analyst, target) =>
                {
                    analystProfile.Close();
                    ShowTasks(true);
                    OpenTaskPlayer(analyst, target, league.Scouting.Prospect(target), league.Scouting.TaskRival(target, date));
                }
            };
            analystProfile.OpenProfile(league, date, id);
        }

        private void RefreshAnalystDesk()
        {
            var observers = league.ObserversOn(date).ToArray();
            var desk = originalList.Find("Observer");
            desk.Find("Title").GetComponent<Text>().text = Localize("分析师", "Analysts");
            var seats = desk.Find("Staffer");
            int rosterIndex = 0;
            for (int i = 0; i < seats.childCount; i++)
            {
                var seat = seats.GetChild(i);
                var person = seat.Find("ObserverHead");
                // UITransferObserverItem counts only unlocked positions when placing the staff roster.
                bool unlocked = league.IsStaffSlotUnlocked(LegacyOpeningStaff.Role.Observer, i, date);
                bool occupied = unlocked && rosterIndex < observers.Length;
                person.gameObject.SetActive(occupied);
                var locked = seat.Find("Locked");
                locked.gameObject.SetActive(!unlocked);
                if (!unlocked)
                {
                    var claim = locked.Find("Text").GetComponent<Text>();
                    claim.text = LegacyOpeningStaffCenterView.AnalystSlotRequirement(i);
                    claim.horizontalOverflow = HorizontalWrapMode.Wrap;
                    claim.resizeTextMaxSize = 16;
                    claim.resizeTextMinSize = 12;
                    claim.resizeTextForBestFit = true;
                }
                var vacancy = seat.Find("Empty");
                vacancy.gameObject.SetActive(unlocked && !occupied);
                if (!occupied)
                {
                    if (unlocked)
                        vacancy.GetComponentInChildren<Button>(true).interactable = StaffCenterRequested != null;
                    continue;
                }
                var analyst = observers[rosterIndex++].Staff;
                var head = person.Find("Head").GetComponent<Image>();
                head.sprite = LegacyRosterPortraits.ResolveStaff(analyst.Portrait);
                head.preserveAspect = true;
                var name = person.Find("Name").GetComponent<Text>();
                name.text = analyst.Name;
                name.supportRichText = false;
                name.color = new Color32(110, 235, 255, 255);
                name.raycastPadding = new Vector4(0, -5, 0, -5);
                name.resizeTextMaxSize = name.fontSize;
                name.resizeTextMinSize = 11;
                name.resizeTextForBestFit = true;
                var button = name.GetComponent<Button>();
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => OpenMarketAnalyst(analyst.Id));
                name.raycastTarget = true;
                LegacyOpeningScoutSearchView.Stars(person.Find("Overall"), analyst.Abilities.Average());
            }
            SyncMarketSearch(observers.Any(o => league.Scouting.CurrentSeek(o.Staff.Id) != null));
            var hiring = league.StaffRecruitment;
            var campaign = hiring.ActiveFor(LegacyOpeningStaff.Role.Observer);
            var recruiting = desk.Find("Recruiting");
            recruiting.gameObject.SetActive(campaign != null);
            if (campaign != null)
            {
                int remaining = (hiring.EndsOn(campaign) - date).Days;
                recruiting.Find("Text").GetComponent<Text>().text = Localize("招聘中", "Recruiting");
                recruiting.Find("Time").GetComponent<Text>().text = Localize($"剩余 {remaining} 天",
                    remaining == 1 ? "1 day left" : $"{remaining} days left");
                recruiting.Find("Bg/Bg (1)").localScale = new Vector3(1 - remaining / (float)hiring.MethodFor(campaign).Days, 1, 1);
            }
        }

        private void RefreshAgentList(Candidate[] offers)
        {
            rivalClubs.GetComponentInChildren<Text>(true).text = Localize("查看对手", "Rival clubs");
            reportOptions.gameObject.SetActive(report != null);
            reportOptions.GetComponentInChildren<Text>(true).text = Localize("合同与阵容安排", "Contract and lineup options");
            RefreshAnalystDesk();
            var team = originalList.Find("TeamMember");
            team.Find("title/club").GetComponent<Text>().text = Localize("俱乐部", "Club");
            foreach (var (label, column, chinese, english) in freeHeaders)
            {
                label.text = Localize(chinese, english);
                var arrow = label.transform.Find("Image");
                bool follow = column == "follow" && followOrder != FollowOrder.Default;
                arrow.gameObject.SetActive(follow || column == freeSort);
                arrow.localEulerAngles = new Vector3(0, 0, (follow ? followOrder == FollowOrder.First : freeDescending) ? 270 : 90);
            }
            resultCount.text = report == null
                ? Localize($"共找到{offers.Length}名选手", offers.Length == 1 ? "1 player found" : $"{offers.Length} players found")
                : reportHeading.text + Localize($" · {offers.Length} 名可选", $" · {offers.Length} available");
            resultCount.resizeTextForBestFit = true;
            resultCount.resizeTextMinSize = 12;
            resultCount.resizeTextMaxSize = resultCount.fontSize;
            var empty = team.Find("Text").GetComponent<Text>();
            var rows = WithReportHistory(offers);
            empty.gameObject.SetActive(rows.Length == 0);
            empty.text = emptyList.text;
            float scroll = agentRows.anchoredPosition.y;
            Clear(agentRows);
            agentRows.sizeDelta = new Vector2(0, rows.Length * 60);
            agentRows.anchoredPosition = new Vector2(0, Mathf.Clamp(scroll, 0, Mathf.Max(0, rows.Length * 60 - 524)));
            var source = (RectTransform)team.Find("Item");
            for (int i = 0; i < rows.Length; i++)
                AddFreeOffer(source, rows[i], i, past: i >= offers.Length);
        }

        private void SyncMarketSearch(bool active)
        {
            var seek = seekButton.GetComponentInChildren<Text>(true);
            var search = (RectTransform)seekButton.transform;
            search.sizeDelta = active ? new Vector2(212, 54) : new Vector2(160, 30);
            search.anchoredPosition = new Vector2(search.anchoredPosition.x, active ? 12 : 6.2f);
            seek.text = active ? marketSearch.GetComponentInChildren<Text>(true).text : Localize("搜寻选手", "Search players");
            seek.resizeTextForBestFit = true;
            seek.resizeTextMinSize = 12;
            seek.resizeTextMaxSize = 16;
        }

        private void ScoutFreeAgent(Candidate candidate, bool fromList)
        {
            if (!IsOpen || !showFreeList || !CanBrowseAgents || !marketControls.interactable ||
                !Available().Contains(candidate) || KnownValue(candidate).HasValue ||
                fromList && league.Scouting.Investigator(candidate, date).HasValue)
                return;
            CloseAgentCard();
            searchPicker?.Close();
            searchPicker = new LegacyOpeningScoutSearchView(root, marketControls, font, league, date, 0, _ =>
            {
                RefreshAgentList(Available());
                changed();
            }, prospect: candidate, replaceList: true);
        }

        // UITransferMarketResultItem.Show keeps a full squad's grey action clickable for contract review.
        internal static void BindMarketOfferHint(Button button, RectTransform hint, LegacyOpeningLeague league,
            DateTime day, bool free, bool own = false)
        {
            string reason;
            bool closed = !free && !league.ContractMarket.WindowOpen(day);
            if (closed)
            {
                var windows = league.ContractMarket.WindowsInYear(day.Year)
                    .Select(window => FormatShortDate(window.Start) + "–" + FormatShortDate(window.End));
                reason = Localize("转会窗口已关闭。本年转会期", "Window closed. This year's transfer periods") +
                    "\n" + string.Join(" · ", windows);
            }
            else if (own)
                reason = Localize("选手已经在你的队伍里", "This player is already on your team.");
            else if (league.Recruitment.IsFullOn(day))
                reason = Localize("队伍已满员", "Your squad is full.");
            else
                return;

            if (closed || own)
            {
                button.interactable = false;
                button.onClick.RemoveAllListeners();
            }
            button.transform.Find("gray").gameObject.SetActive(true);
            button.transform.Find("green").gameObject.SetActive(false);
            button.transform.Find("yellow").gameObject.SetActive(false);
            button.gameObject.AddComponent<LegacyOpeningTrainingHint>().BindText(hint, reason, null, preferAbove: true);
        }

        // UITeamMemberItemBaseinfo fills every position on the result row, including its role hint.
        private void BindFreeAgentRoles(Transform group, IReadOnlyList<string> positions, Button inspect)
        {
            LegacyOpeningRoleTags.Bind(group, positions, LegacyOpeningCoachView.TrainingPositionName);
            bool fps = league.GameType == LegacyOpeningConfig.Game.FPS;
            for (int i = 0; i < positions.Count && i < group.childCount; i++)
            {
                var tag = group.Find("Position" + (i + 1));
                var label = tag.Find("Text").GetComponent<Text>();
                label.rectTransform.sizeDelta = ((RectTransform)tag).rect.size;
                if (i > 0)
                {
                    tag.GetComponent<Image>().color = group.Find("Position1").GetComponent<Image>().color *
                        new Color(.88f, .88f, .88f);
                    label.color = Color.black;
                }
                tag.gameObject.AddComponent<LegacyOpeningTrainingHint>().BindText(freeOfferHint,
                    LegacyOpeningRoleTags.Description(positions[i], fps), inspect, preferAbove: true);
            }
        }

        private void AddFreeOffer(RectTransform source, Candidate candidate, int index, bool past)
        {
            var row = Object.Instantiate(source, agentRows, false);
            row.name = past ? "Past Scout Candidate" : "Free Agent";
            row.anchoredPosition = new Vector2(0, -60 * index);
            var player = candidate.Player;
            var identity = player.PlayerIdentity;
            var button = row.GetComponent<Button>();
            button.image.color = CandidateRowColor(candidate, index);
            if (!past) button.onClick.AddListener(() => InspectAgent(candidate));
            row.Find("follow/Image").gameObject.SetActive(IsFollowed(candidate));
            var follow = row.Find("follow").GetComponent<Button>();
            follow.name = "Follow Free Agent";
            follow.interactable = !past;
            if (!past) follow.onClick.AddListener(() => ToggleFreeFollow(candidate));
            Text Cell(string path)
            {
                var label = row.Find(path).GetComponent<Text>();
                label.resizeTextMaxSize = Math.Max(12, label.fontSize);
                label.resizeTextMinSize = 11;
                label.resizeTextForBestFit = true;
                return label;
            }
            Cell("nickName").text = identity.Nickname;
            Cell("Age").text = (date.Year - identity.BirthDate.Year).ToString();
            var rating = (RectTransform)row.Find("potential/potential");
            if (RatingKnown(candidate))
                LegacyRosterStars.Bind(rating).Show(player.GetPotentialRating(league.RatingMagnification),
                    player.GetOverallRating(league.RatingMagnification));
            else
            {
                rating.gameObject.SetActive(false);
                var unknown = Label("Unknown Agent Rating", rating.parent, Localize("未知", "Unknown"),
                    16, 0, 0, 1, 1, TextAnchor.MiddleCenter);
                unknown.rectTransform.anchorMin = rating.anchorMin;
                unknown.rectTransform.anchorMax = rating.anchorMax;
                unknown.rectTransform.offsetMin = rating.offsetMin;
                unknown.rectTransform.offsetMax = rating.offsetMax;
            }
            BindFreeAgentRoles(row.Find("Position"), player.Positions, button);
            row.Find("clubicon").gameObject.SetActive(false);
            if (candidate.ScoutKnowledge.HasValue)
            {
                var deadline = Cell("state");
                deadline.rectTransform.anchoredPosition = new Vector2(565, -30);
                deadline.rectTransform.sizeDelta = new Vector2(170, 50);
                deadline.text = Localize("签约截止 ", "Sign by ") + FormatDate(candidate.Expires.AddDays(-1));
                deadline.gameObject.SetActive(true);
            }
            LegacyRosterPortraits.ShowNationFlag(row.Find("Nation").GetComponent<Image>(), identity.Nation);
            if (past)
            {
                bool signed = league.Recruitment.WasSigned(candidate);
                var member = signed ? league.AllPlayerMembers.FirstOrDefault(m =>
                    m.Id == league.RecruitedMemberId(candidate.Sequence)) : null;
                var state = Cell("state");
                state.horizontalOverflow = HorizontalWrapMode.Wrap;
                state.text = member != null ? Localize("已签约", "Signed") :
                    signed ? Localize("签约后已离队", "Signed, then left") :
                    Localize("已过期 · 最后签约日 ", "Expired · Last day to sign ") + FormatDate(candidate.Expires.AddDays(-1));
                row.Find("value").gameObject.SetActive(false);
                var review = row.Find("signbtn").GetComponent<Button>();
                Cell("signbtn/Text").text = member != null ? Localize("查看合同", "Contract") :
                    signed ? Localize("已离队", "Left club") : Localize("已过期", "Expired");
                review.name = "Review Past Signing";
                button.interactable = review.interactable = member != null && ReviewSigningRequested != null;
                if (button.interactable)
                {
                    button.onClick.AddListener(() => ReviewSigningRequested(member));
                    review.onClick.AddListener(() => ReviewSigningRequested(member));
                }
                row.gameObject.SetActive(true);
                return;
            }
            var value = KnownValue(candidate);
            var investigate = row.Find("value/BtnInvestigate").GetComponent<Button>();
            investigate.gameObject.SetActive(!value.HasValue);
            Cell("value").text = value.HasValue ? Dollars(value.Value) : "";
            if (!value.HasValue)
            {
                bool active = league.Scouting.Investigator(candidate, date).HasValue;
                Cell("value/BtnInvestigate/Text").text = active ? Localize("考察中", "Scouting") : Localize("考察", "Scout");
                investigate.name = "Investigate Free Agent";
                investigate.interactable = !active;
                investigate.onClick.AddListener(() => ScoutFreeAgent(candidate, fromList: true));
            }
            Cell("signbtn/Text").text = CanOffer(candidate) ? Localize("协商合同", "Negotiate") : Localize("机会用完", "No offers");
            var offer = row.Find("signbtn").GetComponent<Button>();
            offer.interactable = CanOffer(candidate);
            offer.onClick.AddListener(() => OpenPlayerContract(candidate));
            offer.name = "Negotiate Free Agent";
            BindMarketOfferHint(offer, freeOfferHint, league, date, free: true);
            row.gameObject.SetActive(true);
        }
    }
}
