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
        [SerializeField] private GameObject menu;
        [SerializeField] private Button reopen;
        [SerializeField] private Text status;

        private LegacyLeagueSelectionView leagueSelection;

        private void Awake()
        {
            leagueSelection = Instantiate(leagueSelectionPrefab, transform);
            leagueSelection.name = leagueSelectionPrefab.name;
            leagueSelection.gameObject.SetActive(false);
            form.Confirmed += OpenLeagueSelection;
            form.Cancelled += CloseForm;
            leagueSelection.Back += ReturnToForm;
            reopen.onClick.AddListener(ReopenForm);
        }

        private void OnDestroy()
        {
            form.Confirmed -= OpenLeagueSelection;
            form.Cancelled -= CloseForm;
            if (leagueSelection != null)
                leagueSelection.Back -= ReturnToForm;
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
            var league = new LegacyOpeningLeague(config, club, Guid.NewGuid().GetHashCode(), Guid.NewGuid().GetHashCode());
            form.gameObject.SetActive(false);
            leagueSelection.gameObject.SetActive(true);
            leagueSelection.Show(league, form.BadgePalette);
            ShowStatus("\u9884\u89C8\uFF1A\u7532\u7EA7\u548C\u8D85\u7EA7\u4EC5\u5C55\u793A\u8D44\u6599\uFF1B\u5C1A\u672A\u63A5\u5165\u9635\u5BB9\u786E\u8BA4\u6216\u5B58\u6863\u3002");
        }

        private void ReturnToForm()
        {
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
