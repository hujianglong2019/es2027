#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerator InspectSponsorTabs(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            var game = LegacyOpeningConfig.Game.MOBA;
            var config = LegacyOpeningConfig.Load("CHN", game, 2, LegacyOpeningConfig.Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var source = new LegacyOpeningLeague(config, identity, 17729, 38467);
            source.SelectLeague(config.LeagueId);
            source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            source.ConfirmTeam();
            var day = source.OpeningDate.AddDays(1);
            source.AdvanceManagementDay(day);
            require(source.CupSponsors.AvailableOfferCount == 6 && source.LeagueSponsors.HasOffersOn(day),
                "Expected six cup offers and league terms.");
            string path = Path.Combine(Application.persistentDataPath, $"legacy-opening.{Guid.NewGuid():N}.json");
            File.WriteAllText(path, JsonUtility.ToJson(source.CaptureCheckpoint(day)));
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            press("Enter Career Game");
            yield return null;
            press("Open Career Manager Mode");
            yield return null;
            press("Continue Latest Career");
            yield return null;
            while (loadingProfile) yield return null;
            require(home != null && league?.GameType == game && home.CurrentDate == day, "Load the test roster.");
            if (button("Close Mailbox") != null) press("Close Mailbox");
            yield return null;
            IEnumerable Capture(string stage)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot(phase + stage))) yield return step;
            }
            var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "business");
            ClickStandalone(nav.GetComponentInChildren<Button>());
            foreach (var step in Capture("Offers")) yield return step;
            long before = league.Balance;
            string[] route = { "Open Business Endorsements", "Endorsement Publicity Tab",
                "Open Endorsements from Publicity", "Endorsement Sponsors Tab", "Open Business Publicity",
                "Return to Business Sponsors", "Open League Sponsors", "Open Cup Sponsors", "Open League Sponsors",
                "Open Business Endorsements", "Endorsement Sponsors Tab", "Open Business Publicity",
                "Return to Business Sponsors", "Open Cup Sponsors" };
            for (int i = 0; i < route.Length; i++)
            {
                if (i is 11 or 13)
                    require(button("Open Cup Sponsors")?.IsInteractable() == true,
                        "A league-origin tab must return to the league sponsor page.");
                press(route[i]);
                foreach (var step in Capture("Visit" + i)) yield return step;
            }
            require(league.Balance == before && league.CupSponsors.AvailableOfferCount == 6 &&
                button("Sign Cup Sponsor 0 0")?.IsInteractable() == true,
                "Switching business tabs cannot sign or charge.");
            press("Close Business");
            yield return null;
            Debug.Log("Standalone sponsor navigation complete: both directions, fourteen steps.");
        }
    }
}
#endif
