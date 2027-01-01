using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyOpeningSocialPanel;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Step = ESportsClub.Club.LegacyManagerTutorialOverlay.Step;
using Sequence = ESportsClub.Club.LegacyManagerTutorial.Sequence;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Team = ESportsClub.Club.LegacyOpeningLeague.LeagueTeam;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    // UIGameMain/Team opens UITeam.Home. The staff and setup screens have separate routes.
    internal sealed partial class LegacyOpeningTeamHomeView
    {
        private readonly Font font;
        private readonly RectTransform root, frame;
        private readonly Action<Member> inspect;
        private readonly Action<int> coach;
        internal Action<int> OpenMood { get; set; }
        private readonly Action recruit, calendar, clubChanged;
        private readonly Text heading;
        private readonly Sprite[] leagueIcons;
        private LegacyOpeningLeague league;
        private DateTime day;
        private RectTransform page;
        private LegacyOpeningStandings table;
        private LegacyOpeningLeague.TransferDivision sellerDivision;
        private bool fromCup;
        private Action closeNextTeam;
        private Team[] teams;
        private int index;
        private Team Club => teams[index];
        private bool Own => Club.Id == league.PlayerTeam.Id;
        internal bool IsOpen => root.gameObject.activeSelf;
        internal int TeamId => Club.Id;

        internal LegacyOpeningTeamHomeView(Transform parent, Font font, Action<Member> inspect, Action<int> coach,
            Action recruit, Action calendar, Action close, Action clubChanged)
        {
            this.font = font;
            this.inspect = inspect;
            this.coach = coach;
            this.recruit = recruit;
            this.calendar = calendar;
            this.clubChanged = clubChanged;
            leagueIcons = Resources.LoadAll<Sprite>("UI/league_logos");
            root = Rect("Club Team Home", parent, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = Color.clear;
            LegacyOpeningHomeView.FitPageBackdrop(root.GetComponent<Image>());
            frame = Rect("UITeam", root, Vector2.one * .5f, Vector2.one * .5f);
            frame.sizeDelta = new Vector2(1095, 875);
            Shell(frame, font, "", "Team Home Title", "Close Team Home", close).gameObject.SetActive(false);
            heading = Copy(frame, "UICenter/Title/Team Home Title");
            root.gameObject.SetActive(false);
        }

        internal void Show(LegacyOpeningLeague state, DateTime now, int selected)
        {
            fromCup = false;
            sellerDivision = null;
            league = state;
            day = now.Date;
            table = league.GetStandings(day);
            // Membership comes from the current season, including promotions and replacements.
            var ids = table.Rows.Select(row => row.TeamId).ToHashSet();
            teams = league.Teams.Where(team => ids.Contains(team.Id)).Select(team => team.Id)
                .Concat(table.Rows.Select(row => row.TeamId)).Distinct().Select(league.GetMatchTeam).ToArray();
            index = Array.FindIndex(teams, item => item.Id == selected);
            if (index < 0)
                index = Array.FindIndex(teams, item => item.Id == league.PlayerTeam.Id);
            OpenPage();
        }

        internal bool ShowSeller(LegacyOpeningLeague state, DateTime now, int leagueId, int teamId) =>
            ShowRegisteredTeam(state, now, leagueId, teamId, false);

        internal bool ShowCupEntrant(LegacyOpeningLeague state, DateTime now, int teamId)
        {
            // UIClubIcon links to UITeam by club, which resolves today's league even from an old cup.
            int leagueId = teamId == state.PlayerTeam.Id ? state.GetEnrolledLeagueId(now) :
                state.DirectTransferSellers(now).FirstOrDefault(entry => entry.Team.Id == teamId).Division?.LeagueId ?? 0;
            return leagueId > 0 && ShowRegisteredTeam(state, now, leagueId, teamId, true);
        }

        private bool ShowRegisteredTeam(LegacyOpeningLeague state, DateTime now, int leagueId, int teamId, bool cup)
        {
            var division = state.GetTransferDivision(leagueId, now);
            if (division == null || !cup && teamId == state.PlayerTeam.Id)
                return false;
            int selected = Array.FindIndex(division.Teams, item => item.Id == teamId);
            if (selected < 0)
                return false;
            league = state;
            day = now.Date;
            fromCup = cup;
            sellerDivision = division;
            (teams, table, index) = (division.Teams, division.Table, selected);
            OpenPage();
            return true;
        }

        private (string Name, string Icon) DisplayLeague(int? competitionId = null)
        {
            if (sellerDivision != null && (!competitionId.HasValue || competitionId == sellerDivision.Definition.LeagueId))
                return (sellerDivision.Definition.LeagueDisplayName,
                    LegacyOpeningConfig.SavedLeague(sellerDivision.Definition.LeagueId).Icon);
            int id = competitionId ?? league.GetEnrolledLeagueId(day);
            var division = league.LeagueOptions.FirstOrDefault(item => item.Id == id);
            return division != null ? (division.DisplayName, division.Icon) : LegacyOpeningConfig.SavedLeague(id);
        }

        private void OpenPage()
        {
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            Canvas.ForceUpdateCanvases();
            PositionForProfile(false);
            ShowPage();
        }

        private LegacyManagerTutorialOverlay tutorial;

        internal void ShowTutorial(Action changed)
        {
            if (tutorial != null || !Own || !league.ManagerTutorial.ShouldShow(Sequence.Roster))
                return;
            var players = page.Find("TeamMembers/Scroll View/Viewport/Content");
            var first = players.Find("Team Member 0");
            if (first == null)
                return;
            Canvas.ForceUpdateCanvases();
            tutorial = LegacyManagerTutorialOverlay.Show(root, font, league, "Manager Roster Tutorial", null, () =>
            {
                tutorial = null;
                league.ManagerTutorial.Finish(Sequence.Roster);
                changed();
            },
                new Step(Localize("这里显示了战队和选手的基本信息，方便您管理和查看。",
                    "Review your team and manage your players here."), (RectTransform)page.Find("TeamMembers")),
                new Step(Localize("点击选手的名字或头像，查看详细资料。",
                    "Click a player's name or portrait to open their profile."), (RectTransform)first,
                    first.GetComponent<Button>().onClick.Invoke));
        }

        internal void CancelTutorial()
        {
            if (tutorial != null)
                tutorial.Cancel();
            tutorial = null;
        }

        internal RectTransform MemberViewport =>
            (RectTransform)page.Find("TeamMembers/Scroll View/Viewport");

        internal float MemberScrollPosition
        {
            get => MemberViewport.parent.GetComponent<ScrollRect>().verticalNormalizedPosition;
            set => MemberViewport.parent.GetComponent<ScrollRect>().verticalNormalizedPosition = value;
        }

        internal void PositionForProfile(bool open)
        {
            if (open) CloseMemberSide();
            // Both right-hand sheets reserve 470 units, plus their margin and a gap.
            float scale = Mathf.Clamp(Mathf.Min(root.rect.width / 1120, root.rect.height / 895), .1f, 1f);
            if (open)
                scale = Mathf.Min(scale, Mathf.Max(.1f, (root.rect.width - 498f) / frame.rect.width));
            frame.localScale = Vector3.one * scale;
            float available = (root.rect.width - frame.rect.width * scale) * .5f;
            PositionFrame(scale, open ? 490f - available : 0f);
        }

        // UITeam is offset from the centre to leave room for the member sheet.
        private void PositionFrame(float scale, float minimumShift)
        {
            float available = (root.rect.width - frame.rect.width * scale) * .5f;
            float shift = Mathf.Min(Mathf.Max(76f * scale, minimumShift), Mathf.Max(0, available - 8f));
            frame.anchoredPosition = new Vector2(-shift, -8f * scale);
        }

        internal void SelectMember(int id)
        {
            int slot = Array.FindIndex(league.AllPlayerMembers.ToArray(), player => player.Id == id);
            if (slot >= 0) HighlightMember(slot);
        }

        private void HighlightMember(int slot)
        {
            var row = MemberViewport.Find("Content/Team Member " + slot);
            if (row == null) return;
            var background = row.GetComponent<Image>();
            if (selectedRow == background) return;
            ClearSelection();
            selectedRow = background;
            rowColor = background.color;
            background.color = new Color(.12f, .33f, .4f, .7f);
        }

        internal void RefreshAfterProfile()
        {
            PositionForProfile(false);
            float previous = MemberScrollPosition;
            teams[index] = league.GetMatchTeam(TeamId);
            ShowPage();
            Canvas.ForceUpdateCanvases();
            MemberScrollPosition = previous;
        }

        internal void Close()
        {
            closeNextTeam?.Invoke();
            CloseMemberSide();
            PositionForProfile(false);
            CancelTutorial();
            CloseEditor();
            HideConditionHint();
            root.gameObject.SetActive(false);
        }

        private void ShowPage()
        {
            HideConditionHint();
            ClearSelection();
            CloseMemberSide();
            if (page != null)
            {
                page.gameObject.SetActive(false);
                page.name = "Previous Team Page";
                Object.Destroy(page.gameObject);
            }
            page = LoadPanel("team_home", frame, "Home", font);
            heading.text = fromCup ? Localize("当前战队", "Current team") + " · " + FormatDate(day) : Localize("战队", "Team");
            var profile = page.Find("Profile");
            var team = Club;
            Badge(profile.Find("clubicon"), team);
            int Adjacent(int direction)
            {
                int target = index + direction;
                if (!fromCup && sellerDivision != null && target >= 0 && target < teams.Length && teams[target].Id == league.PlayerTeam.Id)
                    target += direction;
                return target;
            }
            var previous = Wire(profile.Find("LastTeam"), "Previous Club Team", () => Select(Adjacent(-1)));
            var next = Wire(profile.Find("NextTeam"), "Next Club Team", () => Select(Adjacent(1)));
            previous.interactable = Adjacent(-1) >= 0;
            next.interactable = Adjacent(1) < teams.Length;
            var country = team.Nation;
            Copy(profile, "Nation (1)").text = Localize("地区", "Region");
            LegacyRosterPortraits.ShowNationFlag(profile.Find("Nation (1)/flag").GetComponent<Image>(), country);
            Copy(profile, "Nation (1)/Text").text = league.IdentityEditConfig.NationLabel(country,
                LegacyOpeningPlayerEditView.ChineseNation(country, country));
            Copy(profile, "Founded (1)").text = Localize("成立时间", "Founded");
            Copy(profile, "Founded (1)/Text").text = Own ? FormatDate(league.OpeningDate) : league.OriginalFounded(team);
            Copy(profile, "Followers").text = Localize("粉丝", "Fans");
            long fans = Own ? league.ClubFollowers(day) : team.Members.Sum(member => (long)league.Endorsements.Fans(member, day));
            Copy(profile, "Followers/Text").text = fans.ToString("N0", CultureInfo.InvariantCulture);
            var division = DisplayLeague();
            Copy(profile, "league").text = Localize("联赛", "League");
            var logo = profile.Find("league/leagueIcon");
            var image = logo.GetComponent<Image>();
            image.sprite = leagueIcons.FirstOrDefault(sprite => sprite.name == division.Icon);
            image.enabled = image.sprite != null;
            Copy(logo, "name").text = division.Name ?? "";
            Copy(profile, "editBtn/Text").text = Localize("编辑", "Edit");
            Wire(profile.Find("editBtn"), "Edit Club Teams", EditTeams).gameObject.SetActive(sellerDivision == null);
            ShowMembers();
            ShowCoaches();
            ShowMatches();
            ShowTable();
        }

        private void Select(int target)
        {
            if (!IsOpen || target < 0 || target >= teams.Length || index == target)
                return;
            index = target;
            ShowPage();
        }

        private void Badge(Transform icon, Team team) =>
            LegacyClubBadgeView.BindOriginal(icon).ShowNamedBadge(team.Name, team.BadgeFigure, league.IdentityEditConfig.Colors);

        private void Rows(string path, int count, float height, Action<Transform, int> fill)
        {
            var scroll = page.Find(path);
            var template = (RectTransform)scroll.Find("Item");
            var content = (RectTransform)scroll.Find("Viewport/Content");
            template.gameObject.SetActive(false);
            content.pivot = new Vector2(.5f, 1);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0, height * count);
            for (int i = 0; i < count; i++)
            {
                var row = Clone(template, content, "Item " + i);
                row.anchorMin = row.anchorMax = new Vector2(.5f, 1);
                row.pivot = new Vector2(.5f, 1);
                row.anchoredPosition = new Vector2(0, -height * i);
                fill(row, i);
            }
            var view = scroll.GetComponent<ScrollRect>();
            if (view != null)
            {
                view.horizontal = false;
                view.vertical = true;
                view.StopMovement();
                view.verticalNormalizedPosition = 1;
            }
        }

        private void ShowMembers()
        {
            var title = page.Find("TeamMembers/title");
            Copy(page, "TeamMembers/title").text = Localize("选手", "Players");
            Copy(title, "number").text = Localize("人数", "Squad");
            var players = Own ? league.AllPlayerMembers.ToArray() : Club.Members.ToArray();
            Copy(title, "number/number").text = $"{players.Length}/{LegacyOpeningRecruitment.RosterLimit}";
            var hiring = Wire(title.Find("btnRecruit"), "Team Open Transfers", recruit);
            hiring.GetComponentInChildren<Text>(true).text = Localize("招募", "Recruit");
            hiring.gameObject.SetActive(Own && !fromCup);
            var scroll = (RectTransform)page.Find("TeamMembers/Scroll View");
            if (!Own || fromCup)
            {
                ((RectTransform)title).anchoredPosition += Vector2.up * 110;
                SetHeight(scroll, 562.84f);
            }
            Rows("TeamMembers/Scroll View", players.Length, 76, (row, i) =>
            {
                var member = players[i];
                var draft = Own || sellerDivision == null ? member.Draft : league.ContractMarket.PlayerAfterAgingOn(member, day).Draft;
                var person = draft.PlayerIdentity;
                var card = row.Find("person");
                LegacyOpeningTeamBuildingView.ShowPortrait(card.Find("HeadBg/Head"), member);
                Copy(card, "nickname").text = person.Nickname;
                Copy(card, "Age").text = (day.Year - person.BirthDate.Year).ToString(CultureInfo.InvariantCulture);
                LegacyRosterPortraits.ShowNationFlag(card.Find("Nation").GetComponent<Image>(), person.Nation);
                var report = Own ? default : league.Scouting.GetSpectatorReport(member.Id, day);
                bool known = Own || report.Current >= 1;
                Copy(card, "Overall/title").text = known ? Localize("评分", "Rating") : Localize("未知", "Unknown");
                var stars = card.Find("Overall/Overall");
                stars.gameObject.SetActive(known);
                if (known)
                    LegacyOpeningScoutSearchView.Stars(stars, draft.GetOverallRating(
                        sellerDivision?.Definition.Contracts.RatingMagnification ?? league.RatingMagnification));
                for (int role = 0; role < 3; role++)
                {
                    var tag = card.Find("Position/Position" + (role + 1));
                    tag.gameObject.SetActive(role < draft.Positions.Count);
                    if (role < draft.Positions.Count)
                    {
                        var pos = draft.Positions[role];
                        Copy(tag, "Text").text = league.GameType == LegacyOpeningConfig.Game.FPS
                            ? LegacyOpeningFpsPresentation.RoleLabel(pos) : LegacyOpeningCoachView.TrainingPositionName(pos);
                    }
                }
                ShowCondition(card, member, Own || report.CanViewEndurance);
                // Decorative position badges in the Unity 5 list must not steal row clicks.
                foreach (var graphic in row.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
                var source = page;
                Wire(row, "Team Member " + i, () =>
                {
                    if (source != page || !IsOpen) return;
                    if (!fromCup) inspect(member);
                    else if (Own) ShowCupMember(member, i);
                    else ShowRival(member, null, clubChanged);
                });
                LegacyOpeningPlayerStatus.BindEndurance(card.Find("Endurance"), root, font,
                    Own || report.CanViewEndurance ? member.Draft : null);
                if (Own && !fromCup) BindConditionHints(card, member);
            });
        }

        internal bool InspectEntrantMember(int memberId)
        {
            if (!fromCup || !IsOpen) return false;
            var players = Own ? league.AllPlayerMembers.ToArray() : Club.Members.ToArray();
            int slot = Array.FindIndex(players, player => player.Id == memberId);
            if (slot < 0) return false;
            if (Own) ShowCupMember(players[slot], slot);
            else ShowRival(players[slot], null, clubChanged);
            if (slot >= 7) MemberScrollPosition = 0;
            return true;
        }

        private void ShowCupMember(Member member, int slot)
        {
            CloseMemberSide();
            memberLayer = Rect("Cup Team Member", root, Vector2.zero, Vector2.one);
            var profile = LegacyOpeningPlayerContractSheet.OwnedProfile(memberLayer, league, member, day, null,
                out var side, out var scroll);
            profile.ShowOverview();
            scroll.verticalNormalizedPosition = 1;
            LegacyOpeningCareerMenu.Bind(side, "Btn_Close", "Close Cup Member", CloseMemberSide);
            FitMemberSide((RectTransform)side);
            HighlightMember(slot);
        }

        private void ShowCondition(Transform card, Member member, bool showEndurance)
        {
            var condition = card.Find("Endurance");
            condition.Find("endurance").gameObject.SetActive(showEndurance);
            condition.Find("enduranceUnknown").gameObject.SetActive(!showEndurance);
            Copy(condition, "enduranceUnknown").text = Localize("耐力未知", "Endurance unknown");
            card.Find("Morale").gameObject.SetActive(Own);
            card.Find("Emotion").gameObject.SetActive(Own);
            if (Own)
                ShowMood(card, member);
            if (!showEndurance)
                return;
            var cell = (RectTransform)condition.Find("endurance/1");
            int capacity = member.Draft.Growth.Endurance;
            float width = Mathf.Min(16, 320f / Mathf.Max(1, capacity));
            cell.sizeDelta = new Vector2(width - 2, cell.sizeDelta.y);
            cell.gameObject.SetActive(capacity > 0);
            for (int i = 0; i < capacity; i++)
            {
                var segment = i == 0 ? cell : Clone(cell, cell.parent, (i + 1).ToString(CultureInfo.InvariantCulture));
                segment.anchoredPosition = cell.anchoredPosition + Vector2.right * (width * i);
                var fill = segment.GetChild(0).GetComponent<Image>();
                fill.enabled = i < member.Draft.Endurance;
                fill.color = member.Draft.Endurance * 4 < capacity ? new Color32(245, 109, 86, 255) :
                    new Color32(102, 195, 117, 255);
            }
        }

        private void ShowMood(Transform card, Member member)
        {
            var mood = league.GetPlayerCardEmotion(member.Id);
            card.Find("Emotion").GetComponent<Image>().sprite =
                LegacyOpeningPlayerCardArt.EmotionIcon(mood.Mood, mood.Discontent, mood.Angry);
            var morale = card.Find("Morale").GetComponent<Image>();
            LegacyOpeningPlayerStatus.ApplyMorale(morale, league.TeamRelations.GetMorale(member.Id));
        }

        private void ShowCoaches()
        {
            var panel = page.Find("Coach");
            panel.gameObject.SetActive(Own && !fromCup);
            if (!Own || fromCup)
                return;
            var appointed = league.CoachesOn(day).ToArray();
            Copy(panel, "title").text = Localize("教练", "Coaches");
            Copy(panel, "number").text = Localize("人数", "On staff");
            Copy(panel, "number/number").text = $"{appointed.Length}/{league.StaffCapacity(LegacyOpeningStaff.Role.Coach, day)}";
            int coachIndex = 0;
            for (int i = 0; i < 2; i++)
            {
                var slot = panel.Find("Coach" + (i + 1));
                bool unlocked = league.IsStaffSlotUnlocked(LegacyOpeningStaff.Role.Coach, i, day);
                bool filled = unlocked && coachIndex < appointed.Length;
                slot.Find("Lock").gameObject.SetActive(!unlocked);
                if (!unlocked)
                    Copy(slot, "Lock/Text").text = Localize("获得一个城市级杯赛冠军", "Win a city cup");
                var empty = slot.Find("Empty");
                empty.gameObject.SetActive(unlocked && !filled);
                // Both original UITeam plus buttons push the staff center, even during a search.
                if (unlocked && !filled)
                    Wire(empty.Find("Add"), "Team Coach Vacancy " + i,
                        () => root.GetComponentInParent<LegacyOpeningHomeView>().OpenTeamStaffCenter());
                slot.Find("Recruiting").gameObject.SetActive(false);
                var face = slot.Find("Coach");
                face.gameObject.SetActive(filled);
                if (!filled)
                    continue;
                var person = appointed[coachIndex++].Staff;
                Copy(face, "name").text = person.Name;
                face.Find("Head").GetComponent<Image>().sprite = LegacyRosterPortraits.ResolveStaff(person.Portrait);
                LegacyRosterPortraits.ShowNationFlag(face.Find("nation").GetComponent<Image>(), person.Nation);
                LegacyOpeningScoutSearchView.Stars(face.Find("overall"), person.Abilities.Average());
                Wire(face, "Team Coach " + i, () => coach(person.Id));
            }
        }

        private void ShowTable()
        {
            bool partialResults = sellerDivision?.ForeignResults != null && table.SettledMatches < table.DueMatches;
            bool draws = table.Rows.Any(row => row.Draws > 0);
            string[] headings = English ? new[] { "Standings", "Team", "W", "L", "Pts", "Win %" } :
                new[] { "联赛排名", "战队", "胜", "负", "积分", "胜率" };
            for (int i = 0; i < headings.Length; i++)
                Copy(page, i == 0 ? "League/Title" : $"League/Title ({i})").text = headings[i];
            if (partialResults)
                Copy(page, "League/Title").text = Localize("已记录赛果", "Recorded games");
            // The original "no" cell has a zero-sized rect and no heading. Add the column only when used.
            var header = page.Find("League");
            var tieHeader = header.Find("Draws");
            if (tieHeader == null && draws)
            {
                tieHeader = UnityEngine.Object.Instantiate(header.Find("Title (2)"), header, false);
                tieHeader.name = "Draws";
            }
            if (tieHeader != null)
            {
                tieHeader.gameObject.SetActive(draws);
                tieHeader.GetComponent<Text>().text = English ? "D" : "平";
                Column(tieHeader, 240, 29);
                Column(header.Find("Title (2)"), draws ? 211 : 213, draws ? 29 : 43);
                Column(header.Find("Title (3)"), draws ? 269 : 250, draws ? 29 : 42);
                Column(header.Find("Title (4)"), draws ? 299 : 288, draws ? 31 : 42);
                Column(header.Find("Title (5)"), draws ? 337 : 331, 42);
            }
            static void Column(Transform cell, float x, float width)
            {
                var rect = (RectTransform)cell;
                rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y);
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            }
            Rows("League/Scroll View", table.Rows.Count, 39, (row, i) =>
            {
                var result = table.Rows[i];
                var team = teams.First(item => item.Id == result.TeamId);
                Badge(row.Find("clubicon"), team);
                Copy(row, "Text").text = partialResults ? "—" : result.Rank.ToString();
                Copy(row, "w").text = result.Wins.ToString();
                var tie = Copy(row, "no");
                tie.gameObject.SetActive(draws);
                if (tieHeader != null)
                {
                    var win = Copy(row, "w").rectTransform;
                    if (draws)
                    {
                        var box = tie.rectTransform;
                        box.anchorMin = win.anchorMin;
                        box.anchorMax = win.anchorMax;
                        box.pivot = win.pivot;
                        box.sizeDelta = win.sizeDelta;
                        box.anchoredPosition = win.anchoredPosition;
                        tie.alignment = TextAnchor.MiddleCenter;
                        tie.text = result.Draws.ToString();
                        Column(box, 68, 29);
                    }
                    Column(win, draws ? 39 : 41, draws ? 29 : 35);
                    Column(row.Find("l"), draws ? 97 : 80, draws ? 29 : 35);
                    Column(row.Find("p"), draws ? 127 : 116, draws ? 31 : 35);
                    Column(row.Find("rate"), draws ? 165 : 164, draws ? 45 : 52);
                }
                Copy(row, "l").text = result.Losses.ToString();
                Copy(row, "p").text = result.Points.ToString();
                Copy(row, "rate").text = result.Played == 0 ? "—" : $"{100 * result.Wins / result.Played}%";
                if (team.Id == Club.Id)
                    row.GetComponent<Image>().color = new Color32(57, 97, 135, 255);
                Wire(row, "Team Standing " + team.Id, () => Select(Array.IndexOf(teams, team))).interactable =
                    fromCup || sellerDivision == null || team.Id != league.PlayerTeam.Id;
            });
            var list = page.Find("League/Scroll View").GetComponent<ScrollRect>();
            if (list != null && table.Rows.Count > 3)
            {
                Canvas.ForceUpdateCanvases();
                int rank = table.Rows.First(row => row.TeamId == Club.Id).Rank;
                list.verticalNormalizedPosition = 1 - Mathf.Clamp01((rank - 2f) / (table.Rows.Count - 3));
            }
        }

        private void NextTeamBadge(Transform icon, Team team)
        {
            Badge(icon, team);
            var name = icon.Find("name").GetComponent<Text>();
            name.raycastTarget = team.Id != Club.Id;
            if (!name.raycastTarget) return;
            var link = name.gameObject.AddComponent<Button>();
            link.targetGraphic = name;
            link.onClick.AddListener(() =>
            {
                if (closeNextTeam != null || !link.isActiveAndEnabled || !link.IsInteractable()) return;
                LegacyTitleSettingsView.PlayClick();
                HideConditionHint();
                CloseMemberSide();
                // Within a club preview reuse its page when following subsequent fixtures.
                // One Back still returns to the original draw, calendar or team screen.
                if (fromCup)
                {
                    ShowCupEntrant(league, day, team.Id);
                    return;
                }
                closeNextTeam = LegacyOpeningCupView.OpenClubLink(link, frame, "Next Team", league, day,
                    team.Id, clubChanged, () => closeNextTeam = null);
            });
        }

        private void ShowMatches()
        {
            var next = page.Find("NextMatch");
            Copy(next, "title").text = Localize("下一场比赛", "Next match");
            Copy(page, "bg (1)/title").text = Localize("历史战绩", "Match history");
            var schedule = Wire(next.Find("BtnSchdule"), "Team Open Calendar", calendar);
            schedule.GetComponentInChildren<Text>(true).text = Localize("赛程", "Schedule");
            schedule.gameObject.SetActive(Own && !fromCup);
            var record = new List<(DateTime Date, Team First, Team Second, string Score,
                (string Name, string Icon) Competition, string Stage, bool IsCup)>();
            if (Own)
            {
                foreach (var match in league.GetMatchArchive(day).Select(game => game.Match).Distinct())
                {
                    if (league.GetMobaResult(match) == null && league.GetFpsMatchResult(match) == null)
                        continue;
                    // UICompetitionIcon.Show(match) uses the competition of that fixture, including
                    // playoffs hosted by a different division from the team's regular season.
                    var competition = match.IsFriendly ? (Localize("友谊赛", "Friendly"), null) :
                        match.IsCup ? (league.GetCupMatchLabels(match).Name, league.GetCupPreview(match).Rewards?.Icon) :
                        DisplayLeague(match.CompetitionId);
                    record.Add((match.Date, league.GetMatchTeam(match.Team1Id), league.GetMatchTeam(match.Team2Id),
                        FixtureScoreOrTime(league, match), competition, FixturePhase(league, match), match.IsCup));
                }
            }
            DateTime? kickoff = null;
            Team first = null, second = null;
            if (Own)
            {
                DateTime end = league.GetCalendarEndDate(day);
                for (DateTime date = day; date <= end && !kickoff.HasValue; date = date.AddDays(1))
                {
                    var match = league.GetScheduledPlayerFixtures(date).FirstOrDefault(item =>
                        league.GetMobaResult(item) == null && league.GetFpsMatchResult(item) == null);
                    if (match == null)
                        continue;
                    kickoff = match.Date;
                    first = league.GetMatchTeam(match.Team1Id);
                    second = league.GetMatchTeam(match.Team2Id);
                }
            }
            else
            {
                var fixtures = sellerDivision?.Fixtures ?? league.GetActiveRegularFixtures(day);
                var foreign = sellerDivision?.ForeignResults;
                var clubs = foreign == null ? null : teams.ToDictionary(team => team.OriginalSlotClubId);
                foreach (var fixture in fixtures.OrderBy(item => item.Date))
                {
                    var sides = fixture.GetClubModeSides(league.PlayerTeam.OriginalSlotClubId);
                    var left = clubs == null ? league.ResolveFixtureClub(sides.Club1Id) : clubs[fixture.ScheduledClub1Id];
                    var right = clubs == null ? league.ResolveFixtureClub(sides.Club2Id) : clubs[fixture.ScheduledClub2Id];
                    if (left.Id != Club.Id && right.Id != Club.Id)
                        continue;
                    string score = null;
                    if (fixture.Date.Date <= day)
                    {
                        if (foreign != null)
                        {
                            if (foreign.TryGetValue(fixture.MatchId, out var result))
                            {
                                int wins = fixture.MatchType / 2 + 1;
                                score = result.WinnerSide == 0 ? $"{wins}-{result.LosingWins}" : $"{result.LosingWins}-{wins}";
                            }
                        }
                        else if (left.Id == league.PlayerTeam.Id)
                        {
                            var match = league.FindScheduledPlayerFixture(fixture.Date, fixture.SeasonId, fixture.MatchId);
                            if (match != null && (league.GetMobaResult(match) != null || league.GetFpsMatchResult(match) != null))
                                score = FixtureScoreOrTime(league, match);
                        }
                        else
                            score = LegacyOpeningAiResultsView.Score(league, fixture);
                    }
                    if (score != null)
                        record.Add((fixture.Date, left, right, score, DisplayLeague(fixture.SeasonId % 1000),
                            Localize($"第 {fixture.RoundIndex + 1} 轮", $"Round {fixture.RoundIndex + 1}"), false));
                    else if (!kickoff.HasValue && fixture.Date.Date >= day)
                        (kickoff, first, second) = (fixture.Date, left, right);
                }
            }
            var item = next.Find("Item");
            item.gameObject.SetActive(kickoff.HasValue);
            next.Find("Empty").gameObject.SetActive(!kickoff.HasValue);
            Copy(next, "Empty").text = Localize("暂无比赛", "No match scheduled");
            if (kickoff is DateTime time)
            {
                NextTeamBadge(item.Find("t1/clubicon"), first);
                NextTeamBadge(item.Find("t2/clubicon"), second);
                Copy(item, "date").text = FormatDate(time);
                Copy(item, "hour").text = time.ToString("HH:mm", CultureInfo.InvariantCulture);
                Copy(item, "score").text = "VS";
            }
            var games = record.OrderByDescending(entry => entry.Date).ToArray();
            Rows("fighthistory/Scroll View", games.Length, 91, (row, i) =>
            {
                var result = games[i];
                Copy(row, "Text").text = result.First.Name;
                Copy(row, "Text (2)").text = result.Second.Name;
                Copy(row, "vs").text = result.Score;
                Copy(row, "leagueIcon/name").text = result.Competition.Name;
                Copy(row, "leagueIcon/phase").text = FormatShortDate(result.Date) + " · " + result.Stage;
                var icon = row.Find("leagueIcon").GetComponent<Image>();
                string key = result.Competition.Icon;
                icon.sprite = string.IsNullOrEmpty(key) ? null : result.IsCup ? Resources.Load<Sprite>("UI/cuplogo/" + key) :
                    leagueIcons.FirstOrDefault(sprite => sprite.name == key);
                icon.enabled = icon.sprite != null;
                icon.preserveAspect = true;
                if (result.IsCup && icon.enabled)
                {
                    var logo = icon.rectTransform;
                    var plate = Rect("Cup Backing", row, logo.anchorMin, logo.anchorMax);
                    plate.SetSiblingIndex(logo.GetSiblingIndex());
                    plate.pivot = logo.pivot;
                    plate.anchoredPosition = logo.anchoredPosition;
                    plate.sizeDelta = logo.sizeDelta + Vector2.one * 2;
                    var background = plate.gameObject.AddComponent<Image>();
                    background.raycastTarget = false;
                    LegacyOpeningCupView.BindCupBackground(background, key);
                }
            });
        }
    }
}
