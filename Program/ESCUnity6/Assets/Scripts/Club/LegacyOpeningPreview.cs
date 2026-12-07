using System;
using UnityEngine;
using UnityEngine.UI;
using Game = ESportsClub.Club.LegacyOpeningConfig.Game;
using Finance = ESportsClub.Club.LegacyOpeningConfig.Finance;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningPreview : MonoBehaviour
    {
        [SerializeField] private LegacyCreateClubForm form;
        [SerializeField] private LegacyLeagueSelectionView leagueSelectionPrefab;
        [SerializeField] private LegacyTeamInitView teamInitPrefab;
        [SerializeField] private LegacyOpeningSettingsView settingsPrefab;
        [SerializeField] private LegacyOpeningPlayerEditView playerEditPrefab;
        [SerializeField] private LegacyOpeningStaffEditView staffEditPrefab;
        [SerializeField] private LegacyOpeningHomeView homePrefab;
        [SerializeField] private LegacyOpeningFacility facilityPrefab;
        [SerializeField] private Camera facilityCamera;
        [SerializeField] private GameObject menu;
        [SerializeField] private Button reopen;
        [SerializeField] private Text status;

        private LegacyLeagueSelectionView leagueSelection;
        private LegacyTeamInitView teamInit;
        private LegacyOpeningSettingsView settings;
        private LegacyOpeningPlayerEditView playerEdit;
        private LegacyOpeningStaffEditView staffEdit;
        private LegacyOpeningLeague league;

        private void Awake()
        {
            leagueSelection = Instantiate(leagueSelectionPrefab, transform);
            leagueSelection.name = leagueSelectionPrefab.name;
            leagueSelection.gameObject.SetActive(false);
            teamInit = Instantiate(teamInitPrefab, transform);
            teamInit.name = teamInitPrefab.name;
            teamInit.gameObject.SetActive(false);
            settings = Instantiate(settingsPrefab, transform);
            settings.name = settingsPrefab.name;
            settings.gameObject.SetActive(false);
            playerEdit = Instantiate(playerEditPrefab, transform);
            playerEdit.name = playerEditPrefab.name;
            playerEdit.gameObject.SetActive(false);
            staffEdit = Instantiate(staffEditPrefab, transform);
            staffEdit.name = staffEditPrefab.name;
            staffEdit.gameObject.SetActive(false);
            form.Confirmed += OpenLeagueSelection;
            form.Cancelled += CloseForm;
            leagueSelection.Back += ReturnToForm;
            leagueSelection.Confirmed += OpenTeamInit;
            teamInit.Back += ReturnToLeagueSelection;
            teamInit.Confirmed += EnterClubHome;
            teamInit.EditPlayer += OpenPlayerEditor;
            teamInit.EditStaff += OpenStaffEditor;
            settings.Confirmed += EnableTeamInput;
            playerEdit.Closed += ClosePlayerEditor;
            staffEdit.Closed += CloseStaffEditor;
            reopen.onClick.AddListener(ReopenForm);
        }

        private void OnDestroy()
        {
            form.Confirmed -= OpenLeagueSelection;
            form.Cancelled -= CloseForm;
            if (leagueSelection != null)
            {
                leagueSelection.Back -= ReturnToForm;
                leagueSelection.Confirmed -= OpenTeamInit;
            }
            if (teamInit != null)
            {
                teamInit.Back -= ReturnToLeagueSelection;
                teamInit.Confirmed -= EnterClubHome;
                teamInit.EditPlayer -= OpenPlayerEditor;
                teamInit.EditStaff -= OpenStaffEditor;
            }
            if (settings != null)
                settings.Confirmed -= EnableTeamInput;
            if (playerEdit != null)
                playerEdit.Closed -= ClosePlayerEditor;
            if (staffEdit != null)
                staffEdit.Closed -= CloseStaffEditor;
            reopen.onClick.RemoveListener(ReopenForm);
        }

        private void OpenLeagueSelection(LegacyCreateClubForm.Request request)
        {
            if (request.Nation != "CHN" || request.GameType != (int)Game.MOBA || request.FinanceLevel != (int)Finance.Normal)
            {
                ShowStatus("\u6B64\u9884\u89C8\u4EC5\u652F\u6301\u4E2D\u56FD\u3001MOBA\u3001\u666E\u901A\u8D22\u653F\u3002");
                return;
            }

            var config = LegacyOpeningConfig.Load(request.Nation, Game.MOBA, 2, Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity(request.Name, request.Nickname,
                request.BadgeFigure, request.Nation, request.Region);
            league = new LegacyOpeningLeague(config, club, Guid.NewGuid().GetHashCode(), Guid.NewGuid().GetHashCode());
            form.gameObject.SetActive(false);
            ShowLeagueSelection();
        }

        private void ShowLeagueSelection()
        {
            leagueSelection.gameObject.SetActive(true);
            leagueSelection.Show(league, form.BadgePalette);
            ShowStatus("\u9884\u89C8\uFF1A\u7532\u7EA7\u548C\u8D85\u7EA7\u4EC5\u5C55\u793A\u8D44\u6599\u3002");
        }

        private void OpenTeamInit(int leagueId)
        {
            league.SelectLeague(leagueId);
            teamInit.Show(league, leagueSelection.SelectedLeagueName, form.BadgePalette);
            teamInit.SetInputEnabled(false);
            settings.Show(league.Settings);
            leagueSelection.gameObject.SetActive(false);
            status.transform.parent.gameObject.SetActive(false);
        }

        private void ReturnToLeagueSelection()
        {
            league.BackToLeagueSelection();
            teamInit.gameObject.SetActive(false);
            ShowLeagueSelection();
        }

        private void EnableTeamInput() => teamInit.SetInputEnabled(true);

        private void EnterClubHome()
        {
            if (league.Stage != LegacyOpeningLeague.OpeningStage.TeamSetup)
                return;

            league.ConfirmTeam();
            teamInit.gameObject.SetActive(false);
            var home = Instantiate(homePrefab, transform, false);
            var facility = Instantiate(facilityPrefab);
            facility.Show(facilityCamera, () => home.HasOpenPanel);
            home.Show(league);
        }

        private void OpenPlayerEditor(int index)
        {
            playerEdit.Show(league, index);
            teamInit.SetInputEnabled(false);
        }

        private void ClosePlayerEditor()
        {
            teamInit.RefreshPlayerEdits();
            EnableTeamInput();
        }

        private void OpenStaffEditor(LegacyOpeningStaff.Role role)
        {
            staffEdit.Show(league, role);
            teamInit.SetInputEnabled(false);
        }

        private void CloseStaffEditor()
        {
            teamInit.RefreshStaffEdits();
            EnableTeamInput();
        }

        private void ReturnToForm()
        {
            league = null;
            leagueSelection.gameObject.SetActive(false);
            status.transform.parent.gameObject.SetActive(false);
            form.gameObject.SetActive(true);
        }

        private void CloseForm()
        {
            form.gameObject.SetActive(false);
            status.transform.parent.gameObject.SetActive(false);
            menu.SetActive(true);
            reopen.Select();
        }

        private void ReopenForm()
        {
            menu.SetActive(false);
            form.gameObject.SetActive(true);
            form.Reopen();
        }

        private void ShowStatus(string message)
        {
            status.text = message;
            status.transform.parent.SetAsLastSibling();
            status.transform.parent.gameObject.SetActive(true);
        }
    }
}
