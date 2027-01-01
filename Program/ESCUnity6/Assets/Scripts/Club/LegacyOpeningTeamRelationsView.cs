using System;
using System.Linq;
using static ESportsClub.Club.LegacyTitleGameSettings;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningSocialPanel;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using Activity = ESportsClub.Club.LegacyOpeningCoachOptions.TeamActivity;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningTeamRelationsView
    {
        private enum Page { Relations, Arrange, Active }

        private readonly System.Action refreshCaptions;
        private readonly RectTransform root, panel, relationsPage;
        private readonly LegacyOpeningTeamBuildingView planner;
        private readonly Button relationsTab, activeTab;
        private readonly Font font;
        private readonly Button[] rosterRows = new Button[LegacyOpeningRecruitment.RosterLimit];
        private readonly RectTransform[] portraits = new RectTransform[LegacyOpeningRecruitment.RosterLimit];
        private readonly Button findTeammate;
        private readonly Action changed;
        private LegacyOpeningFreeMarketView squadSearch;
        private readonly LegacyOpeningTrainingSidebar profile;
        private LegacyOpeningContractMarketView profileContract;
        private readonly Text[] activeRows = new Text[LegacyOpeningRecruitment.RosterLimit];
        private readonly Text date, relationTitle, relationStatus, matchMood;

        private LegacyOpeningLeague league;
        private LegacyOpeningTeamRelations model;
        private Member[] roster;
        private DateTime day;
        private Page page;
        private int focusedMember;
        private int? inspectedMember;
        private bool returnToPlanner;

        internal bool IsOpen => root.gameObject.activeInHierarchy;

        private readonly LegacyOpeningSalaryEmotionView concerns;

        internal LegacyOpeningTeamRelationsView(Transform parent, Font font, Action changed, Action close)
            : this(parent, font, changed, close, null, null) { }

        internal LegacyOpeningTeamRelationsView(Transform parent, Font font, Action changed, Action close,
            Action<int> openSalary, Action<int> openLineup)
        {
            this.font = font;
            this.changed = changed;
            root = Rect("Team Relations", parent, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = Color.clear;
            LegacyOpeningHomeView.FitPageBackdrop(root.GetComponent<Image>());
            panel = LoadPanel("team_relations", root, "UITeamRelation", font);
            tabs = Shell(panel, font, "团队建设", "Team Relations Heading", "Close Team Relations", () =>
            {
                if (returnToPlanner) SwitchPage(Page.Arrange);
                else close();
            });
            relationsTab = Wire(tabs.Find("1 (0)"), "Show Team Relations", () => SwitchPage(Page.Relations));
            Wire(tabs.Find("1 (1)"), "Show Team Activities", () => SwitchPage(Page.Arrange));
            activeTab = Wire(tabs.Find("1 (2)"), "Show Active Team Activities", () => SwitchPage(Page.Active));

            relationsPage = (RectTransform)panel.Find("Relation");
            relationsPage.Find("Emotion").gameObject.SetActive(false);
            var members = relationsPage.Find("Member");
            var heading = Copy(members, "Text");
            heading.name = "Relationship Roster Heading";
            heading.text = "阵容";
            date = Label("Team Relations Date", members, font, "", 17, new Vector2(.60f, .827f),
                new Vector2(.94f, 1), TextAnchor.MiddleRight);
            members.Find("i").gameObject.SetActive(false);
            memberScroll = members.Find("ScrollView").GetComponent<ScrollRect>();
            var list = memberScroll.content;
            list.Find("Target").gameObject.SetActive(false);
            list.GetComponent<HorizontalLayoutGroup>().enabled = false;
            list.GetComponent<ContentSizeFitter>().enabled = false;
            for (int i = 0; i < rosterRows.Length; i++)
            {
                int row = i;
                var entry = list.Find(i == 0 ? "M1" : $"M1 ({i})");
                Place(entry, i * 119, 0, 119, 127);
                var frame = Rect("Relation Portrait", entry, Vector2.zero, Vector2.one);
                var highlight = entry.Find("Image");
                highlight.name = "select";
                highlight.SetParent(frame, false);
                var head = portraits[i] = (RectTransform)entry.Find("Head");
                head.SetParent(frame, false);
                head.anchoredPosition = new Vector2(58, -46);
                head.GetComponent<Button>().enabled = false;
                foreach (var graphic in frame.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
                PrepareStars(head.Find("Overall"));
                rosterRows[i] = Wire(entry, $"Team Relation Member {i}", () => Focus(roster[row].Id));
            }

            var relationshipPanel = relationsPage.Find("Relation");
            relationTitle = Copy(relationshipPanel, "Text");
            relationTitle.name = "Selected Relation Member";
            Place(relationTitle.transform, 12, 0, 178, 34);
            relationTitle.alignment = TextAnchor.MiddleLeft;
            matchMood = Label("Match Mood Effect", relationshipPanel, font, "", 17, Vector2.zero, Vector2.one,
                TextAnchor.MiddleCenter);
            relationStatus = Label("Selected Relation Status", relationshipPanel, font, "", 18, Vector2.zero, Vector2.one,
                TextAnchor.MiddleLeft);
            Place(relationStatus.transform, 12, 34, 214, 50);
            relationStatus.resizeTextForBestFit = true;
            relationStatus.resizeTextMinSize = 12;
            relationStatus.resizeTextMaxSize = 17;
            findTeammate = AddButton("Find Relation Teammate", relationshipPanel, font, "", Vector2.zero, Vector2.one, OpenSquadSearch);
            Place(findTeammate.transform, 469, 2, 249, 30);
            graph = relationshipPanel.Find("Scroll View").GetComponent<ScrollRect>();
            BuildGraph();
            concerns = new LegacyOpeningSalaryEmotionView(relationshipPanel, font, openSalary, openLineup, RefreshRelations);

            planner = new LegacyOpeningTeamBuildingView(root, font, () =>
            {
                changed();
                SwitchPage(Page.Active);
            }, () => SwitchPage(Page.Relations), InspectMember);
            BuildActivities();
            profile = new LegacyOpeningTrainingSidebar(root, OpenMemberContract, id =>
            {
                focusedMember = id;
                // The source emotion icon pushes the relationship graph over the current page.
                if (page == Page.Arrange) returnToPlanner = true;
                SwitchPage(Page.Relations);
            }, () =>
            {
                RefreshMember();
                changed();
            }, "Relation");
            refreshCaptions = BindCaptions(root.gameObject);
            Close();
        }

        private void Focus(int id)
        {
            if (!IsOpen || page != Page.Relations || profileContract?.IsOpen == true)
                return;
            focusedMember = id;
            Refresh();
            InspectMember(roster.FirstOrDefault(m => m.Id == id));
        }

        // UITeamRelationPlayer refreshes the graph only for roster-strip clicks. A graph
        // portrait opens the same profile while keeping the centre, pan and zoom intact.
        private void InspectMember(Member member)
        {
            if (!IsOpen || page == Page.Active || profileContract?.IsOpen == true)
                return;
            inspectedMember = member?.Id;
            profile.Show(league, day, member);
        }

        private void RefreshMember()
        {
            Refresh(keepDraft: true);
            if (profile.IsOpen)
                InspectMember(roster.FirstOrDefault(m => m.Id == inspectedMember));
        }

        private void HideMember()
        {
            inspectedMember = null;
            profile.ClosePool();
            profile.Show(league, day, null);
        }

        private void OpenMemberContract(Member member, bool listing, bool terminate)
        {
            if (!IsOpen || page == Page.Active || member == null || member.Id != inspectedMember ||
                !league.AllPlayerMembers.Contains(member) || profileContract?.IsOpen == true)
                return;
            // A relation page can itself be opened over the club roster or the transfer market.
            // Return to this exact selection without changing the underlying market's selection.
            profileContract ??= new LegacyOpeningContractMarketView(root, font, changed, RefreshMember);
            profileContract.Show(league, day, true);
            profileContract.ShowProfileReturn();
            profileContract.SelectRenewalMember(member);
            if (terminate)
                profileContract.OpenSelectedTermination();
            else if (listing)
                profileContract.OpenSelectedListing();
            else
                profileContract.OpenRenewalContract();
        }

        internal void Show(LegacyOpeningLeague state, DateTime currentDay) => ShowFocused(state, currentDay, 0);

        internal void ShowFocused(LegacyOpeningLeague state, DateTime currentDay, int memberId)
        {
            league = state;
            model = state.TeamRelations;
            day = currentDay.Date;
            focusedMember = memberId;
            returnToPlanner = false;
            refreshCaptions();
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            SwitchPage(Page.Relations);
        }

        internal void Close()
        {
            returnToPlanner = false;
            profileContract?.Close();
            HideMember();
            squadSearch?.Close();
            root.gameObject.SetActive(false);
        }

        private void OpenSquadSearch()
        {
            var member = league.AllPlayerMembers.FirstOrDefault(item => item.Id == focusedMember);
            if (!findTeammate.isActiveAndEnabled || member == null)
                return;
            int claim = model.SquadSearchClaim(member, day);
            if (claim == 0)
            {
                Refresh();
                return;
            }
            squadSearch ??= new LegacyOpeningFreeMarketView(root, font, changed, () =>
            {
                squadSearch.Close();
                Refresh();
                int index = Array.FindIndex(roster, player => player.Id == focusedMember);
                if (index >= 0)
                    rosterRows[index].Select();
            }, null, null);
            HideMember();
            panel.gameObject.SetActive(false);
            squadSearch.ShowTeammates(league, day, member, claim, null, returnToRelations: true);
        }

        private void SwitchPage(Page next)
        {
            HideMember();
            page = next;
            bool resume = returnToPlanner && next == Page.Arrange;
            if (resume) returnToPlanner = false;
            Refresh(keepDraft: resume);
        }

        private void Refresh(bool keepDraft = false)
        {
            roster = league.AllPlayerMembers.ToArray();
            panel.gameObject.SetActive(page != Page.Arrange);
            if (page == Page.Arrange)
            {
                if (keepDraft) planner.RefreshRoster(roster);
                else planner.Show(model, roster, day);
                return;
            }
            planner.Hide();
            date.text = FormatDate(day);
            Copy(tabs.parent, "Title/Team Relations Heading").text = Localize("团队建设", "Team building");
            Copy(tabs, "Show Team Relations/Text").text = Localize("选手关系", "Relationships");
            Copy(tabs, "Show Team Activities/Text").text = Localize("安排团建", "Plan activity");
            int count = model.ActivePlans.Count;
            Copy(tabs, "Show Active Team Activities/Text").text = count == 0 ? Localize("进行中的团建", "Active events") :
                Localize($"进行中的团建（{count}）", $"Active events ({count})");
            AlignBusinessTab(tabs, page == Page.Relations ? relationsTab.name : activeTab.name);
            RefreshActivities();
            RefreshRelations();
        }

        private void RefreshRelations()
        {
            var focused = roster.FirstOrDefault(member => member.Id == focusedMember) ?? roster.FirstOrDefault();
            Copy(relationsPage.Find("Member"), "Relationship Roster Heading").text = Localize("选手", "Players");
            memberScroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 119 * roster.Length);
            for (int i = 0; i < rosterRows.Length; i++)
            {
                var row = rosterRows[i];
                row.gameObject.SetActive(i < roster.Length);
                if (i >= roster.Length)
                    continue;
                var member = roster[i];
                bool selected = member == focused;
                row.transform.Find("Relation Portrait/select").gameObject.SetActive(selected);
                var head = portraits[i];
                LegacyOpeningTeamBuildingView.ShowPortrait(head, member);
                SetNickname(head, member).color = selected ? new Color(1, .85f, .46f) : Color.white;
                UpdateStars(head.Find("Overall"), member);
            }
            if (focused == null)
            {
                graph.content.gameObject.SetActive(false);
                findTeammate.gameObject.SetActive(false);
                relationTitle.text = Localize("暂无队员", "No players");
                matchMood.text = relationStatus.text = "";
                concerns?.Show(model, 0);
                return;
            }
            graph.content.gameObject.SetActive(true);
            focusedMember = focused.Id;
            float left = Array.IndexOf(roster, focused) * 119;
            float width = memberScroll.viewport.rect.width;
            float scroll = -memberScroll.content.anchoredPosition.x;
            memberScroll.StopMovement();
            float scrollTarget = Mathf.Clamp(scroll, left + 119 - width, left);
            memberScroll.content.anchoredPosition = new Vector2(-Mathf.Clamp(scrollTarget, 0, Mathf.Max(0, 119 * roster.Length - width)), 0);

            relationTitle.text = Name(focused);
            int claim = day <= league.ContractAt(focused, day).EndDate ? model.SquadSearchClaim(focused, day) : 0;
            findTeammate.gameObject.SetActive(claim > 0);
            if (claim > 0)
            {
                var target = league.ContractMarket.TeammateProgress(claim);
                findTeammate.GetComponentInChildren<Text>().text = Localize(
                    $"按要求补强 · 已有 {target.Have}/{target.Required} 人", $"Find teammates · {target.Have}/{target.Required}");
            }
            matchMood.text = model.MatchMoodSummary(focusedMember);
            Place(matchMood.transform, 190, 1, claim > 0 ? 270 : 524, 34);
            string morale = LegacyOpeningTeamRelations.MoraleName(model.GetMoraleState(focusedMember));
            string emotion = LegacyOpeningTeamRelations.MoodName(model.GetEmotion(focusedMember));
            string concern = model.RenewalConcernSummary(focusedMember);
            string detail = string.IsNullOrEmpty(concern) ? Localize($"情绪 {emotion}", $"Mood {emotion}")
                : concern.Replace(" / ", "\n");
            string busy = model.IsBusy(focusedMember) ? Localize("  ·  团建中", "  ·  At an event") : "";
            relationStatus.text = English
                ? FormattableString.Invariant($"Morale {morale} ({model.GetMorale(focusedMember):0.##}){busy}\n{detail}")
                : FormattableString.Invariant($"士气 {morale}（{model.GetMorale(focusedMember):0.##}）{busy}\n{detail}");
            float height = Mathf.Clamp(relationStatus.preferredHeight + 4, 50, 145);
            Place(relationStatus.transform, 12, 34, 214, height);
            float reserved = concerns?.Show(model, focusedMember) ?? 0;
            ShowGraph(Mathf.Max(reserved, (height - 50) / 620));
        }

        internal void RefreshConcerns()
        {
            if (IsOpen && page == Page.Relations)
            {
                if (profile.IsOpen)
                    RefreshMember();
                else
                    RefreshRelations();
            }
        }

        private string MemberName(int id) => Name(roster.FirstOrDefault(member => member.Id == id), id);

        private static Text SetNickname(Transform head, Member member)
        {
            var label = Copy(head, "nickname");
            label.supportRichText = false;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 10;
            label.text = Name(member);
            return label;
        }

        private static string Name(Member member, int fallback = 0)
        {
            if (member == null)
                return Localize($"选手 {fallback}", $"Player {fallback}");
            var identity = member.Draft.PlayerIdentity;
            if (!string.IsNullOrWhiteSpace(identity.Nickname))
                return identity.Nickname;
            return !string.IsNullOrWhiteSpace(identity.Name) ? identity.Name : Localize($"选手 {member.Id}", $"Player {member.Id}");
        }

        private static string RelationName(int relation) => LegacyOpeningTeamActivityCard.RelationName(relation);

        private static string ActivityName(Activity activity) => LegacyOpeningCoachView.TeamActivityLabel(activity.NameKey);
    }
}
