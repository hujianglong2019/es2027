using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyTeamInitView : MonoBehaviour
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
        private Detail selectedDetail;

        public event Action Back;
        internal event Action Confirmed;
        internal event Action<int> EditPlayer;
        internal event Action<LegacyOpeningStaff.Role> EditStaff;
        internal event Action<LegacyOpeningLeague.LeagueMember> ListingRequested;

        private void Awake()
        {
            input = gameObject.AddComponent<CanvasGroup>();
            start.interactable = true;
            start.onClick.AddListener(() => Confirmed?.Invoke());
            playerDetail.BindEdit(() => EditPlayer?.Invoke(selectedMember));
            playerDetail.BindListing(member => ListingRequested?.Invoke(member));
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

        internal void RefreshPlayerEdits() => ShowMembers();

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

        private void ShowMembers()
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
        }

        internal void ShowRetiredMemberDetail(LegacyOpeningLeague.RetirementNotice notice)
        {
            selectedDetail = Detail.Player;
            staffDetail.gameObject.SetActive(false);
            playerDetail.SetVisible(true);
            playerDetail.SetPlayerClub(league.GetMatchTeam(notice.Member.TeamId), league.IdentityEditConfig.Colors);
            playerDetail.Show(notice.Member, league, PositionLabel, notice.Day, retired: true);
        }

        internal void ShowMailMemberDetail(LegacyOpeningLeague.LeagueMember member)
        {
            selectedDetail = Detail.Player;
            staffDetail.gameObject.SetActive(false);
            playerDetail.SetVisible(true);
            var club = member.TeamId == 0 ? league.PlayerTeam : league.GetMatchTeam(member.TeamId);
            playerDetail.SetPlayerClub(club, league.IdentityEditConfig.Colors);
            playerDetail.Show(member, league, PositionLabel, viewDate);
        }

        private void ShowStaff(Detail role)
        {
            selectedDetail = role;
            bool isCoach = role == Detail.Coach;
            if (StaffFor(role) is not { } appointment)
            {
                ShowMemberDetail(selectedMember);
                return;
            }
            playerDetail.SetVisible(false);
            staffDetail.Show(appointment, viewDate, isCoach, league.StaffRecruitment.BirthDateOn(appointment.Staff, viewDate));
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
                return position switch
                {
                    "EntryFragger" => "???",
                    "Support" => "??",
                    "Lurker" => "???",
                    "IGL" => "??",
                    "Sniper" => "???",
                    _ => position
                };
            int index = Array.IndexOf(positionKeys, position);
            if (index < 0)
                throw new InvalidOperationException($"Missing original opening label for MOBA position '{position}'.");
            return positionLabels[index];
        }
    }
}
