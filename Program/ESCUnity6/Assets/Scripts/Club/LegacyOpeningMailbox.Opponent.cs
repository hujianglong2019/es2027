using System.Linq;
using UnityEngine;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Fixture = ESportsClub.Club.LegacyOpeningLeague.PlayerFixture;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private RectTransform analysisPlayer;
        private LegacyOpeningScoutSearchView analysisSearch;
        private LegacyOpeningRosterEditor analysisEditor;

        private void CloseAnalysisPlayer()
        {
            if (analysisPlayer == null) return;
            analysisSearch?.Close();
            analysisSearch = null;
            analysisEditor?.Destroy();
            analysisEditor = null;
            analysisPlayer.gameObject.SetActive(false);
            Destroy(analysisPlayer.gameObject);
            analysisPlayer = null;
        }

        private void InspectPredictedStarter(Fixture fixture, int id)
        {
            if (shownMatchMail == null || !matchMailAnalysis.gameObject.activeInHierarchy) return;
            CloseLetterMember();
            // The forecast is dated. After a transfer or retirement, keep the recorded ID.
            var (team, player) = league.CurrentMatchParticipant(fixture, id, currentDate);
            if (player == null || team == league.PlayerTeam)
            {
                MatchParticipantLink(id)?.Invoke();
                return;
            }
            // RivalProfile applies the current aging projection to the registered player itself.
            var registered = team.Members.First(item => item.Id == id);
            var root = (RectTransform)transform;
            var host = (RectTransform)root.parent;
            var overlay = analysisPlayer = LegacyOpeningScheduleView.Rect("Pre-match Player", root,
                Vector2.zero, Vector2.one);
            var controls = LegacyOpeningFreeMarketView.ProfileControls(root);
            var report = league.Scouting.GetSpectatorReport(id, currentDate);
            var quote = league.ContractMarket.FindOffer(team.Id, id, currentDate);
            string division = league.GetTransferSellerConfig(team.Id).LeagueDisplayName;
            bool Active() => overlay != null && overlay == analysisPlayer && overlay.gameObject.activeInHierarchy;
            void Refresh(bool edited)
            {
                if (!Active()) return;
                MatchMailChanged?.Invoke();
                if (edited) ShowMatchMailAnalysis(fixture, shownMatchMail.Day);
                InspectPredictedStarter(fixture, id);
            }
            void Investigate()
            {
                if (!Active()) return;
                analysisSearch = new LegacyOpeningScoutSearchView(host, controls, sender.font, league, currentDate,
                    league.DefaultObserverId(currentDate), _ => Refresh(false), rival: registered);
            }
            var side = LegacyOpeningContractMarketView.RivalProfile(overlay, sender.font, league, currentDate, team,
                registered, report, quote, division, false, Investigate, out _, -root.anchoredPosition);
            side.name = "Pre-match Rival";
            LegacyOpeningCareerMenu.Bind(side, "Btn_Close", "Close Pre-match Player", CloseAnalysisPlayer);
            var edit = side.Find("Free Agent Information/Scroll View/Viewport/Content/person/editBtn");
            edit.gameObject.SetActive(true);
            edit.Find("Text").GetComponent<UnityEngine.UI.Text>().text = Localize("编辑", "Edit");
            LegacyOpeningSocialPanel.Wire(edit, "Edit Pre-match Player", () =>
            {
                if (!Active()) return;
                analysisEditor ??= new LegacyOpeningRosterEditor(host, controls, _ => Refresh(true));
                analysisEditor.Open(league, id, team.Id);
            });
        }
    }
}
