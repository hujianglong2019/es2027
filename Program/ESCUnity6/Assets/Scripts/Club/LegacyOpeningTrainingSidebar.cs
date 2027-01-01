using System;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningTrainingView;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningTrainingSidebar
    {
        private readonly LegacyOpeningPlayerDetail profile;
        private readonly RectTransform playerWindow;
        private readonly CanvasGroup inputs;
        private readonly Text profileName;
        private readonly Action updateProfile;
        private LegacyOpeningLeague league;
        private Member member;
        private LegacyOpeningMobaPickSelector profileHeroes;
        private readonly LegacyOpeningRosterEditor editor;

        internal LegacyOpeningTrainingSidebar(RectTransform parent, Action<Member, bool, bool> contract,
            Action<int> emotion, Action edited, string context = "Training", Vector2 offset = default)
        {
            inputs = LegacyOpeningFreeMarketView.ProfileControls(parent);
            editor = new LegacyOpeningRosterEditor(parent.parent, inputs, _ => edited());
            profile = LegacyOpeningFpsTacticManagerView.CreateProfile(parent, out var window);
            playerWindow = (RectTransform)window.transform;
            playerWindow.name = context + " Sidebar";
            playerWindow.anchoredPosition += offset;
            var profileScroll = (RectTransform)profile.GetComponentInParent<ScrollRect>(true).transform;
            profileScroll.anchoredPosition = new Vector2(232.5f, -460);
            profileScroll.sizeDelta = new Vector2(435, 803);
            LegacyOpeningCareerMenu.Bind(playerWindow, "Btn_Close", "Close " + context + " Sidebar",
                () => playerWindow.gameObject.SetActive(false)).transform.SetAsLastSibling();
            profileName = playerWindow.Find("Title/Text").GetComponent<Text>();
            profileName.name = context + " Member Name";
            updateProfile = BindCaptions(window);
            profile.BindListing(player => contract(player, true, false));
            profile.BindRenewal(player => contract(player, false, false));
            profile.BindTermination(player => contract(player, false, true));
            profile.BindEmotion(emotion);
            profile.SetEditVisible(true);
            profile.BindEdit(EditPlayer);
            var more = profile.GetComponentInChildren<LegacyOpeningHeroPool>(true).transform.Find("DetailBtn").GetComponent<Button>();
            more.interactable = true;
            more.onClick.AddListener(InspectTraineeHeroes);
        }

        internal bool IsOpen => playerWindow.gameObject.activeInHierarchy;

        internal void Show(LegacyOpeningLeague state, DateTime day, Member player)
        {
            league = state;
            member = player;
            if (member == null)
            {
                playerWindow.gameObject.SetActive(false);
                return;
            }
            updateProfile();
            playerWindow.gameObject.SetActive(true);
            SetValue(profileName, LegacyOpeningCommunicationView.MemberName(player));
            profile.SetVisible(true);
            profile.SetClubAndLeague(league.PlayerClub, league.GetDomesticLeagueName(league.GetEnrolledLeagueId(day)),
                league.IdentityEditConfig.Colors);
            profile.Show(player, league, LegacyOpeningCoachView.TrainingPositionName, day);
            profile.BindProfileLeague(league, player, day, inputs, inputs.transform.parent, profileName.font);
            profile.ShowOverview();
        }

        private void EditPlayer()
        {
            if (member != null && playerWindow.gameObject.activeInHierarchy)
                editor.Open(league, member.Id);
        }

        internal void ClosePool()
        {
            editor.Close();
            profileHeroes?.Close();
            inputs.interactable = inputs.blocksRaycasts = true;
        }

        internal void InspectTraineeHeroes()
        {
            if (member == null || league.GameType != LegacyOpeningConfig.Game.MOBA)
                return;
            if (profileHeroes == null)
            {
                profileHeroes = Object.Instantiate(Resources.Load<LegacyOpeningMobaPickSelector>("UI/Club/moba_pick_preferences"), inputs.transform.parent, false);
                profileHeroes.name = "Training Sidebar Heroes";
                profileHeroes.GetComponent<Image>().raycastTarget = true;
                profileHeroes.Closed += () => inputs.interactable = inputs.blocksRaycasts = true;
            }
            inputs.interactable = inputs.blocksRaycasts = false;
            profileHeroes.transform.SetAsLastSibling();
            profileHeroes.InspectPool(league, member);
        }
    }
}
