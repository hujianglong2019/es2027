using System;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyTeamInitView : MonoBehaviour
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
        private LegacyRosterCard[] members;
        private CanvasGroup input;
        private int selectedMember;
        private Detail selectedDetail;

        public event Action Back;
        internal event Action Confirmed;
        internal event Action<int> EditPlayer;
        internal event Action<LegacyOpeningStaff.Role> EditStaff;

        private void Awake()
        {
            input = gameObject.AddComponent<CanvasGroup>();
            start.interactable = true;
            start.onClick.AddListener(() => Confirmed?.Invoke());
            playerDetail.BindEdit(() => EditPlayer?.Invoke(selectedMember));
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

            league = state;
            selectedMember = 0;
            selectedDetail = Detail.Player;
            gameObject.SetActive(true);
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
            coach.Show(league.Coach.Value.Staff, league.OpeningDate);
            observer.Show(league.Observer.Value.Staff, league.OpeningDate);
            if (selectedDetail != Detail.Player)
                ShowStaff(selectedDetail);
        }

        private void ShowMembers()
        {
            var lineup = league.PlayerTeam.Members;
            members ??= CreateMemberCards(lineup.Count);
            if (lineup.Count != members.Length)
                throw new InvalidOperationException("Opening lineup size changed during team setup.");
            for (int i = 0; i < members.Length; i++)
                members[i].Show(lineup[i].Draft, league.OpeningDate, league.RatingMagnification, PositionLabel);
            if (selectedDetail == Detail.Player)
                ShowMemberDetail(selectedMember);
        }

        private void ShowMemberDetail(int index)
        {
            selectedMember = index;
            selectedDetail = Detail.Player;
            staffDetail.gameObject.SetActive(false);
            playerDetail.SetVisible(true);
            playerDetail.Show(league.PlayerTeam.Members[index], league, PositionLabel);
        }

        private void ShowStaff(Detail role)
        {
            selectedDetail = role;
            bool isCoach = role == Detail.Coach;
            var appointment = isCoach ? league.Coach.Value : league.Observer.Value;
            playerDetail.SetVisible(false);
            staffDetail.Show(appointment, league.OpeningDate, isCoach);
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
                card.BindSelection(() => ShowMemberDetail(index));
                cards[i] = card;
            }
            return cards;
        }

        private string PositionLabel(string position)
        {
            int index = Array.IndexOf(positionKeys, position);
            if (index < 0)
                throw new InvalidOperationException($"Missing original opening label for MOBA position '{position}'.");
            return positionLabels[index];
        }
    }
}
