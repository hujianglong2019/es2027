using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyTeamInitView : MonoBehaviour, ICanvasRaycastFilter
    {
        private const int MembersPerRow = 5;
        private enum Detail { Player, Coach, Observer }

        [SerializeField] private LegacyRosterCard memberTemplate, coach, observer;
        [SerializeField] private LegacyOpeningPlayerDetail playerDetail;
        [SerializeField] private LegacyOpeningStaffDetail staffDetail;
        [SerializeField] private Button rerollMembers, rerollCoach, rerollObserver, back, start;
        [SerializeField] private Vector2 cardSpacing;
        [SerializeField] private string[] positionKeys, positionLabels;

        private LegacyOpeningLeague league;
        private DateTime viewDate;
        private LegacyRosterCard[] members;
        private CanvasGroup input;
        private int selectedMember;
        private int? editablePlayer;
        private LegacyOpeningRosterEditor rosterEditor;
        private Detail selectedDetail;
        private Action refreshCaptions;
        private LegacyOpeningLeague.LeagueMember heroPoolOwner;
        private LegacyOpeningMobaPickSelector heroPool;
        private Button moreHeroes;

        public event Action Back;
        internal event Action Confirmed;
        internal event Action<int> EditPlayer;
        internal event Action<LegacyOpeningStaff.Role> EditStaff;
        internal void BindContracts(Action<LegacyOpeningLeague.LeagueMember> listing,
            Action<LegacyOpeningLeague.LeagueMember> renewal, Action<LegacyOpeningLeague.LeagueMember> terminate)
        {
            playerDetail.BindListing(listing);
            playerDetail.BindRenewal(renewal);
            playerDetail.BindTermination(terminate);
        }

        internal void BindPlayerEmotion(Action<int> open) => playerDetail.BindEmotion(open);
        internal void RefreshPlayerEmotion() => playerDetail.RefreshEmotion(league, viewDate);

        private void Awake() => EnsureBindings();

        private void EnsureBindings()
        {
            if (input != null)
                return;
            input = gameObject.AddComponent<CanvasGroup>();
            moreHeroes = playerDetail.GetComponentInChildren<LegacyOpeningHeroPool>(true)
                .transform.Find("DetailBtn").GetComponent<Button>();
            moreHeroes.onClick.AddListener(OpenMemberHeroes);
            start.interactable = true;
            start.onClick.AddListener(() => Confirmed?.Invoke());
            playerDetail.BindEdit(() =>
            {
                if (league.Stage == LegacyOpeningLeague.OpeningStage.TeamSetup)
                    EditPlayer?.Invoke(selectedMember);
                else if (editablePlayer.HasValue)
                    rosterEditor?.Open(league, editablePlayer.Value);
            });
            staffDetail.BindEdit(role => EditStaff?.Invoke(role));
            coach.BindSelection(() => ShowStaff(Detail.Coach));
            observer.BindSelection(() => ShowStaff(Detail.Observer));
            rerollMembers.onClick.AddListener(() =>
            {
                league.Reroll();
                ShowMembers();
            });
            rerollCoach.onClick.AddListener(() =>
            {
                league.RerollCoach();
                coach.Show(league.Coach.Value.Staff, league.OpeningDate);
                if (selectedDetail == Detail.Coach)
                    ShowStaff(Detail.Coach);
            });
            rerollObserver.onClick.AddListener(() =>
            {
                league.RerollObserver();
                observer.Show(league.Observer.Value.Staff, league.OpeningDate);
                if (selectedDetail == Detail.Observer)
                    ShowStaff(Detail.Observer);
            });
            back.onClick.AddListener(() => Back?.Invoke());
        }

        internal void Show(LegacyOpeningLeague state, string competition, Color[] badgePalette)
        {
            if (state == null || state.Stage != LegacyOpeningLeague.OpeningStage.TeamSetup)
                throw new InvalidOperationException("The original team setup view needs an opening lineup.");

            ShowLineup(state, competition, badgePalette, state.OpeningDate, false);
        }

        internal void ShowConfirmedRoster(LegacyOpeningLeague state, string competition, DateTime day)
        {
            if (state.Stage != LegacyOpeningLeague.OpeningStage.Confirmed)
                throw new InvalidOperationException("Confirm the lineup before viewing club personnel.");
            ShowLineup(state, competition, state.IdentityEditConfig.Colors, day, true);
            ShowStaff(Detail.Coach);
        }

        private void ShowLineup(LegacyOpeningLeague state, string competition, Color[] badgePalette,
            DateTime day, bool readOnly)
        {
            // Inactive roster prefabs may receive their first lineup before Awake.
            EnsureBindings();
            // Capture the authored labels before a club name or player identity is assigned.
            refreshCaptions ??= LegacyTitleGameSettings.BindCaptions(gameObject);
            refreshCaptions();
            league = state;
            viewDate = day;
            selectedMember = 0;
            selectedDetail = Detail.Player;
            gameObject.SetActive(true);
            rerollMembers.gameObject.SetActive(!readOnly);
            rerollCoach.gameObject.SetActive(!readOnly);
            rerollObserver.gameObject.SetActive(!readOnly);
            start.gameObject.SetActive(!readOnly);
            playerDetail.SetEditVisible(!readOnly);
            staffDetail.SetEditVisible(!readOnly);
            if (league.GameType == LegacyOpeningConfig.Game.FPS)
                competition = league.LeagueOptions.Single(option => option.Id == league.GetEnrolledLeagueId(day)).Abbreviation;
            playerDetail.SetClubAndLeague(league.PlayerClub, competition, badgePalette);
            staffDetail.SetClub(league.PlayerClub, badgePalette);
            ShowMembers();
            RefreshStaffEdits();
        }

        internal void SetInputEnabled(bool enabled)
        {
            input.interactable = enabled;
            input.blocksRaycasts = enabled;
        }

        internal void BindRosterEditor(Action changed)
        {
            EnsureBindings();
            rosterEditor = new LegacyOpeningRosterEditor(transform.parent, input, id =>
            {
                ReturnToContract(id);
                changed();
            });
        }

        private void OnDestroy() => rosterEditor?.Destroy();

        internal void RefreshPlayerEdits() => ShowMembers();

        internal void ReturnToContract(int memberId)
        {
            // The profile may have opened on a reserve, or the manager may have changed the lineup.
            var player = league.AllPlayerMembers.FirstOrDefault(item => item.Id == memberId);
            if (player == null)
            {
                ShowMembers();
                return;
            }
            RefreshCards();
            ShowMailMemberDetail(player);
        }

        internal void RefreshStaffEdits()
        {
            StaffCard(coach, Detail.Coach);
            StaffCard(observer, Detail.Observer);
            if (selectedDetail != Detail.Player)
                ShowStaff(selectedDetail);
        }

        private LegacyOpeningStaff.Appointment? StaffFor(Detail role)
        {
            if (league.Stage == LegacyOpeningLeague.OpeningStage.TeamSetup)
                return role == Detail.Coach ? league.Coach : league.Observer;
            var candidates = role == Detail.Coach ? league.CoachesOn(viewDate) : league.ObserversOn(viewDate);
            return candidates.Select(item => (LegacyOpeningStaff.Appointment?)item).FirstOrDefault();
        }

        private void StaffCard(LegacyRosterCard card, Detail role)
        {
            var appointment = StaffFor(role);
            card.gameObject.SetActive(appointment.HasValue);
            if (appointment is { } current)
                card.Show(current.Staff, viewDate, league.StaffRecruitment.BirthDateOn(current.Staff, viewDate));
        }

        private void RefreshCards()
        {
            var lineup = league.PlayerTeam.Members;
            members ??= CreateMemberCards(MembersPerRow);
            for (int i = 0; i < members.Length; i++)
            {
                bool active = i < lineup.Count;
                members[i].gameObject.SetActive(active);
                if (active)
                    members[i].Show(lineup[i].Draft, viewDate, league.RatingMagnification, PositionLabel);
            }
        }

        private void ShowMembers()
        {
            RefreshCards();
            var lineup = league.PlayerTeam.Members;
            if (lineup.Count == 0)
                playerDetail.SetVisible(false);
            else if (selectedDetail == Detail.Player)
                ShowMemberDetail(Math.Min(selectedMember, lineup.Count - 1));
        }

        private void ShowMemberDetail(int index)
        {
            selectedMember = index;
            selectedDetail = Detail.Player;
            staffDetail.gameObject.SetActive(false);
            playerDetail.SetVisible(true);
            playerDetail.SetPlayerClub(league.PlayerTeam, league.IdentityEditConfig.Colors);
            playerDetail.Show(league.PlayerTeam.Members[index], league, PositionLabel, viewDate);
            BindMemberHeroes(league.PlayerTeam.Members[index]);
        }

        private void BindMemberHeroes(LegacyOpeningLeague.LeagueMember member)
        {
            bool own = member != null && league.AllPlayerMembers.Contains(member);
            if (league.Stage == LegacyOpeningLeague.OpeningStage.Confirmed)
            {
                editablePlayer = own && rosterEditor != null ? member.Id : null;
                playerDetail.SetEditVisible(editablePlayer.HasValue);
                RefreshTeamLeague();
            }
            heroPoolOwner = league.GameType == LegacyOpeningConfig.Game.MOBA && own ? member : null;
            moreHeroes.interactable = heroPoolOwner != null;
        }

        private void OpenMemberHeroes()
        {
            if (!moreHeroes.isActiveAndEnabled || !moreHeroes.IsInteractable() || heroPoolOwner == null ||
                !league.AllPlayerMembers.Contains(heroPoolOwner))
                return;
            if (heroPool == null)
            {
                heroPool = Instantiate(Resources.Load<LegacyOpeningMobaPickSelector>("UI/Club/moba_pick_preferences"),
                    transform, false);
                heroPool.name = "Team Member Hero Pool";
                heroPool.GetComponent<Image>().raycastTarget = true;
                heroPool.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups = true;
                heroPool.Closed += () => SetInputEnabled(true);
            }
            heroPool.transform.SetAsLastSibling();
            heroPool.InspectPool(league, heroPoolOwner);
            SetInputEnabled(false);
        }

        internal void ShowRetiredMemberDetail(LegacyOpeningLeague.RetirementNotice notice)
        {
            selectedDetail = Detail.Player;
            staffDetail.gameObject.SetActive(false);
            playerDetail.SetVisible(true);
            playerDetail.SetPlayerClub(league.GetMatchTeam(notice.Member.TeamId), league.IdentityEditConfig.Colors);
            playerDetail.Show(notice.Member, league, PositionLabel, notice.Day, retired: true);
            BindMemberHeroes(null);
            if (ProfileOnly)
                profileHeading.text = notice.Member.Draft.PlayerIdentity.Nickname;
        }

        private Text profileHeading;
        internal bool ProfileOnly => profileHeading != null;
        private RectTransform teamList;
        internal int? ProfileMemberId => editablePlayer;

        internal void AllowTeamSelection(RectTransform viewport)
        {
            teamList = viewport;
            transform.Find("Bg").GetComponent<Image>().color = Color.clear;
            RefreshTeamLeague();
        }

        private void RefreshTeamLeague()
        {
            if (teamList == null || !ProfileOnly) return;
            if (editablePlayer is not int memberId)
            {
                playerDetail.BindTeamLeague(null, null);
                return;
            }
            var fixtures = league.GetActiveRegularFixtures(viewDate);
            int division = league.GetEnrolledLeagueId(viewDate);
            if (fixtures.Count == 0 || fixtures[0].SeasonId % 1000 != division)
            {
                playerDetail.BindTeamLeague(null, null);
                return;
            }
            int season = fixtures[0].SeasonId;
            playerDetail.BindTeamLeague(league.GetDomesticLeagueName(division), () => OpenTeamLeague(memberId, season));
        }

        private void OpenTeamLeague(int memberId, int season)
        {
            if (!input.interactable || editablePlayer != memberId || !teamList.gameObject.activeInHierarchy ||
                !league.AllPlayerMembers.Any(member => member.Id == memberId)) return;
            var table = league.GetStandings(viewDate);
            if (table.SeasonId != season || league.GetEnrolledLeagueId(viewDate) != season % 1000) return;

            // Keep this profile and its scroll position. While the modal is visible the team
            // list must no longer be reachable through the profile's raycast filter.
            var shade = LegacyOpeningScheduleView.Rect("Player League Details", transform, Vector2.zero, Vector2.one);
            shade.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .68f);
            shade.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups = true;
            var center = Vector2.one * .5f;
            var frame = LegacyOpeningScheduleView.Rect("Player Competition", shade, center, center);
            frame.sizeDelta = new Vector2(1095, 875);
            var size = shade.rect.size;
            LegacyOpeningSocialPanel.PlacePanel(frame, Vector2.zero, size, Mathf.Min(1, size.x / 1120, size.y / 900));
            LegacyOpeningSocialPanel.Shell(frame, profileHeading.font, league.GetDomesticLeagueName(season % 1000),
                "Player League Title", "Close Team Member League", () =>
                {
                    shade.gameObject.SetActive(false);
                    Destroy(shade.gameObject);
                    SetInputEnabled(true);
                });
            var title = LegacyOpeningSocialPanel.Copy(frame, "UICenter/Title/Player League Title");
            var details = new LegacyOpeningStandingsView(frame, profileHeading.font, table.Rows.Count, title, null, null);
            var regular = league.GetActiveRegularFixtures(viewDate);
            var result = league.GetRegularSeasonResult(table);
            bool complete = !result.HasValue && viewDate.Date > regular[^1].Date.Date && table.SettledMatches == regular.Count;
            details.Show(league, table, null, "", result, null, complete);
            SetInputEnabled(false);
        }

        // Keep the underlying roster usable, but leave all other home controls behind the sheet.
        public bool IsRaycastLocationValid(Vector2 point, Camera camera) =>
            teamList == null || !input.interactable || !teamList.gameObject.activeInHierarchy ||
            !RectTransformUtility.RectangleContainsScreenPoint(teamList, point, camera);

        internal void UseProfileSidebar()
        {
            if (ProfileOnly)
                return;
            // UITeamMember is a side sheet. The setup cards, reroll controls and opaque backdrop stay in team setup.
            foreach (string path in new[] { "Title", "Player", "Coach", "Observer", "Image", "Bg (1)", "Buttons" })
                transform.Find(path).gameObject.SetActive(false);
            var shade = transform.Find("Bg").GetComponent<Image>();
            shade.sprite = null;
            shade.color = new Color(0f, 0f, 0f, .5f);
            shade.raycastTarget = true;

            var panel = (RectTransform)Instantiate(Resources.Load<GameObject>("UI/Club/fps_lineup_profile_frame"),
                transform, false).transform;
            panel.name = "Team Member Profile";
            panel.anchorMin = panel.anchorMax = new Vector2(1f, .5f);
            panel.anchoredPosition = new Vector2(-246, -7);
            back = panel.Find("Btn_Close").GetComponent<Button>();
            back.name = "Close Team Member";
            back.onClick.AddListener(() => Back?.Invoke());
            profileHeading = panel.Find("Title/Text").GetComponent<Text>();
            profileHeading.supportRichText = false;
            profileHeading.resizeTextForBestFit = true;
            profileHeading.resizeTextMinSize = 12;
            profileHeading.resizeTextMaxSize = profileHeading.fontSize;

            var body = (RectTransform)transform.Find("Detail");
            body.SetParent(panel, false);
            body.anchorMin = body.anchorMax = new Vector2(.5f, .5f);
            body.anchoredPosition = Vector2.zero;
            body.sizeDelta = panel.sizeDelta;
            var player = (RectTransform)body.Find("Member");
            foreach (Transform section in body)
                section.gameObject.SetActive(section == player);
            player.anchorMin = player.anchorMax = Vector2.one * .5f;
            player.anchoredPosition = Vector2.zero;
            var view = (RectTransform)player.Find("Scroll View");
            view.anchoredPosition = new Vector2(232.5f, -461.5f);
            view.sizeDelta = new Vector2(435, 807);
        }

        internal void ShowMailMemberDetail(LegacyOpeningLeague.LeagueMember member)
        {
            selectedDetail = Detail.Player;
            staffDetail.gameObject.SetActive(false);
            playerDetail.SetVisible(true);
            var club = member.TeamId == 0 ? null : league.GetMatchTeam(member.TeamId);
            playerDetail.SetPlayerClub(club, league.IdentityEditConfig.Colors);
            playerDetail.Show(member, league, PositionLabel, viewDate);
            BindMemberHeroes(member);
            if (ProfileOnly)
                profileHeading.text = member.Draft.PlayerIdentity.Nickname;
        }

        internal void ShowEndorser(LegacyOpeningLeague.LeagueMember member) => ShowProfileOverview(member);

        internal void ShowProfileOverview(LegacyOpeningLeague.LeagueMember member)
        {
            ShowMailMemberDetail(member);
            playerDetail.ShowOverview();
        }

        private void ShowStaff(Detail role)
        {
            selectedDetail = role;
            bool isCoach = role == Detail.Coach;
            if (StaffFor(role) is not { } appointment)
            {
                staffDetail.gameObject.SetActive(false);
                selectedDetail = Detail.Player;
                ShowMembers();
                return;
            }
            playerDetail.SetVisible(false);
            staffDetail.Show(appointment, viewDate, isCoach, league.GameType == LegacyOpeningConfig.Game.FPS,
                league.StaffRecruitment.BirthDateOn(appointment.Staff, viewDate), league.IdentityEditConfig);
        }

        private LegacyRosterCard[] CreateMemberCards(int count)
        {
            var template = (RectTransform)memberTemplate.transform;
            var cards = new LegacyRosterCard[count];
            for (int i = 0; i < count; i++)
            {
                var card = i == 0 ? memberTemplate : Instantiate(memberTemplate, template.parent, false);
                var rect = (RectTransform)card.transform;
                var step = template.sizeDelta + cardSpacing;
                rect.anchoredPosition = template.anchoredPosition +
                    new Vector2(i % MembersPerRow * step.x, -(i / MembersPerRow) * step.y);
                card.name = i.ToString(System.Globalization.CultureInfo.InvariantCulture);
                int index = i;
                card.BindSelection(() =>
                {
                    ShowMemberDetail(index);
                    ShowManagerPlayerTutorial();
                });
                cards[i] = card;
            }
            return cards;
        }

        private string PositionLabel(string position)
        {
            if (league.GameType == LegacyOpeningConfig.Game.FPS)
                return LegacyOpeningFpsPresentation.RoleLabel(position);
            int index = Array.IndexOf(positionKeys, position);
            if (index < 0)
                throw new InvalidOperationException($"Missing original opening label for MOBA position '{position}'.");
            return LegacyTitleGameSettings.Position(position, positionLabels[index]);
        }
    }
}
