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
            if (phase == "SponsorBrands")
            {
                source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.LeagueSponsorGet, false);
                source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.CupSponsorRemind, true);
            }
            var day = source.OpeningDate.AddDays(1);
            source.AdvanceManagementDay(day);
            require(source.CupSponsors.AvailableOfferCount == 6 &&
                source.LeagueSponsors.HasOffersOn(day) == (phase != "SponsorBrands"),
                "Expected six cup offers and league terms only when league notifications are enabled.");
            string path = Path.Combine(Application.persistentDataPath, $"legacy-opening.{Guid.NewGuid():N}.json");
            var checkpoint = source.CaptureCheckpoint(day);
            if (phase == "SponsorBrands")
            {
                // The second set deliberately repeats JIATONG with two different original contracts.
                var data = checkpoint.cupSponsors;
                data.firstOffers = new[] { 11, 18, 1 };
                data.secondOffers = new[] { 22, 17, 8 };
                data.reminderMails.Single().sponsorIds = data.firstOffers.Concat(data.secondOffers).ToArray();
            }
            File.WriteAllText(path, JsonUtility.ToJson(checkpoint));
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
            if (phase != "SponsorBrands" && button("Close Mailbox") != null) press("Close Mailbox");
            yield return null;
            IEnumerable Capture(string stage)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot(phase + stage))) yield return step;
            }
            if (phase == "SponsorBrands")
            {
                foreach (var step in InspectSponsorBrands(press, button, Capture, require)) yield return step;
                yield break;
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

        private IEnumerable InspectSponsorBrands(Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            string[] names = { "Online 8", LegacyTitleGameSettings.Localize("海越", "hai yue"),
                "basketball fire", "JIATONG", "YUNTI", "JIATONG" };
            int[] logos = { 11, 18, 1, 8, 17, 8 };
            long balance = league.Balance;
            Button Logo(int i) => home.GetComponentsInChildren<RectTransform>()
                .Single(row => row.name == $"Cup Sponsor Mail Brand Row {i / 3}").GetChild(i % 3).GetComponent<Button>();
            void Brand(int i, Image icon, Text label)
            {
                require(icon.sprite?.name == "sponsorname" + logos[i] && label.text == names[i] &&
                    label.cachedTextGenerator.vertexCount > 0, "Unexpected sponsor name or icon at " + i);
            }
            void CheckRow(int i, bool selected)
            {
                Transform row = button("Compare Cup Sponsor " + i % 3).transform;
                Brand(i, row.Find("product/icon").GetComponent<Image>(), row.Find("product/name").GetComponent<Text>());
                require(row.Find("select").gameObject.activeInHierarchy == selected,
                    "Comparison must highlight the clicked offer only.");
            }

            if (button("Close Mailbox") == null)
            {
                var mail = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "email");
                ClickStandalone(mail.GetComponentInChildren<Button>());
            }
            foreach (var step in capture("Mail")) yield return step;
            for (int i = 0; i < names.Length; i++)
                Brand(i, Logo(i).GetComponent<Image>(), Logo(i).transform.GetChild(0).GetComponent<Text>());
            ClickStandalone(Logo(5));
            foreach (var step in capture("Repeat")) yield return step;
            for (int i = 3; i < 6; i++) CheckRow(i, i == 5);
            press("Switch Cup Sponsor Contract");
            foreach (var step in capture("First")) yield return step;
            for (int i = 0; i < 3; i++) CheckRow(i, i == 0);
            press("Switch Cup Sponsor Contract");
            yield return null;
            CheckRow(5, true);
            press("Back To Cup Sponsors");
            foreach (var step in capture("Business")) yield return step;
            press("Close Business");
            foreach (var step in capture("Acknowledged")) yield return step;
            require(Logo(3).IsInteractable() && Logo(5).IsInteractable() && league.CupSponsors.AvailableOfferCount == 6,
                "Looking at both sets of offers should only acknowledge the letter.");
            ClickStandalone(Logo(3));
            foreach (var step in capture("Second")) yield return step;
            CheckRow(3, true);
            CheckRow(5, false);
            press("Confirm Cup Sponsor Contract");
            foreach (var step in capture("Signed")) yield return step;
            var contract = league.CupSponsors.Active(1);
            require(contract.Offer is { Id: 22, BrandId: 8, SponsorId: 1 } && contract.Remaining == 1 &&
                league.Balance == balance && league.CupSponsors.Active(0).Offer == null,
                "Signing must preserve the sponsor and contract even with duplicate logos.");
            press("Close Business");
            foreach (var step in capture("SignedMail")) yield return step;
            Text Status(int index) => Logo(index).transform.Find("Offer Status").GetComponent<Text>();
            require(Logo(3).IsInteractable() && !Logo(5).IsInteractable() && !Status(0).gameObject.activeSelf &&
                Status(3).text == LegacyTitleGameSettings.Localize("已签约", "Signed") &&
                Status(5).text == LegacyTitleGameSettings.Localize("不可选", "Unavailable") &&
                Status(3).cachedTextGenerator.vertexCount > 0 && Status(5).cachedTextGenerator.vertexCount > 0 &&
                Logo(5).image.color.a < Logo(3).image.color.a, "Distinguish active, signed and unavailable offers.");
            ClickStandalone(Logo(3));
            foreach (var step in capture("Terms")) yield return step;
            require(!button("Compare Cup Sponsor 0").IsInteractable() && button("Confirm Cup Sponsor Contract") == null,
                "Do not sign a second time from the same letter.");
            Debug.Log("Standalone cup brands passed: six names and logos, two JIATONG offers, re-opened contract 22.");
        }
    }
}
#endif
