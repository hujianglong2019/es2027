#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerator InspectTransferHistory(Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            while (button("Enter Career Game") == null) yield return null;
            careerMenu.Hide();
            // Reuse the seasonal history validation's market seed and real spring purchase / summer sales.
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var source = new LegacyOpeningLeague(config, identity, gameSeed: 17729, unitySeed: 38467);
            source.SelectLeague(config.LeagueId);
            source.ManagerTutorial.SetEnabled(false);
            source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            source.ConfirmTeam();
            var start = source.OpeningDate;
            var agent = source.Recruitment.Market(start).First();
            require(source.Recruitment.TrySign(agent, start, new LegacyOpeningRecruitment.Choice(0, 0, 0, 1)), "Sign a free agent.");
            var expiry = source.Reserves.Single().Contract.EndDate;
            var quote = source.ContractMarket.Listings(start).First();
            source.EarnCupPoints(source.ContractMarket.CupPointsFor(quote, start));
            require(source.ContractMarket.TryBuy(quote, start), "Complete a purchase from a registered club.");
            var rounds = source.RegularFixtures.Select(f => f.Date.Date).Distinct().OrderBy(day => day).ToArray();
            source.AdvanceAiMatchesThrough(rounds[^1].AddDays(1));
            foreach (var day in rounds)
            {
                RecordTableGame(source, source.GetScheduledPlayerFixtures(day).First(), true, require);
                yield return null;
            }
            var window = source.NextSeasonStartDate;
            source.AdvanceAiMatchesThrough(window);
            source.ProcessContractDepartures(expiry);
            foreach (var starter in source.PlayerTeam.Members.Take(4))
                require(source.TryPostListing(starter, window, 0), "List an eligible starter in the summer window.");
            var date = window.AddDays(30);
            for (var day = window.AddDays(1); day <= date; day = day.AddDays(1))
                source.AdvanceOutgoingSales(day);
            league = ReloadTeam(source, date);
            var sale = league.OutgoingSaleReceipts.OrderBy(batch => batch.Key).First().First();
            home = Instantiate(homePrefab, transform, false);
            home.Show(league, date);
            RefreshFacilityRooms();
            yield return null;
            if (button("Close Mailbox") != null) press("Close Mailbox");
            yield return null;
            long balance = league.Balance;
            ClickStandalone(home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "scouting")
                .GetComponentInChildren<Button>());
            yield return null;
            // OpenTransferCenter routes a short-handed squad through the scouting desk after summer sales.
            if (league.NeedsStartingPlayers)
            {
                press("Open Free Market");
                yield return null;
            }
            press("Open Transfer History");
            yield return null;
            var picker = home.GetComponentsInChildren<Dropdown>().Single(d => d.name == "Transfer History Season");
            Transform[] Rows(string side) => home.GetComponentsInChildren<RectTransform>()
                .Where(row => row.name == side + " Transfer History Row").ToArray();
            IEnumerable Capture(string stage)
            {
                yield return null;
                foreach (var step in WaitForScreen(snapshot("TransferHistory" + stage))) yield return step;
            }
            IEnumerable Visit(Transform row, int teamId, string stage)
            {
                var team = league.GetMatchTeam(teamId);
                var link = row.Find("clubicon/club").GetComponent<Text>();
                var list = row.GetComponentInParent<ScrollRect>();
                ScrollTo((RectTransform)row);
                foreach (var step in Capture(stage)) yield return step;
                var offset = list.content.anchoredPosition;
                int season = picker.value;
                require(link.text == team.Name && link.cachedTextGenerator.characterCountVisible >= link.text.Length,
                    "Show the full name of the recorded counterparty.");
                ClickStandalone(link.GetComponent<Button>());
                foreach (var step in Capture(stage + "Club")) yield return step;
                var first = league.GetAiRosterOn(team, date).Members[0].Draft.PlayerIdentity.Nickname;
                require(!picker.gameObject.activeInHierarchy &&
                    button("Team Member 0").transform.Find("person/nickname").GetComponent<Text>().text == first,
                    "A transfer must open the counterparty's current squad.");
                press("Team Member 0");
                foreach (var step in Capture(stage + "Player")) yield return step;
                var club = home.GetComponentsInChildren<RectTransform>().Single(t => t.name == "Transfer History Club");
                require(club.GetComponentsInChildren<Text>().Single(text => text.name == "Listed Name").text == first,
                    "Open the selected member of the linked club.");
                press("Close Rival Member");
                yield return null;
                press("Close Team Home");
                yield return null;
                require(link.isActiveAndEnabled && picker.value == season && Vector2.Distance(offset, list.content.anchoredPosition) < 1f &&
                    league.Balance == balance && home.CurrentDate == date, "Preserve the selected season, row, date and funds.");
            }
            var incoming = Rows("Incoming");
            require(picker.options.Count == 2 && picker.value == 0 && incoming.Length == 2 &&
                incoming.Single(row => row.Find("freeAgent").gameObject.activeSelf).Find("clubicon/club").GetComponent<Button>() == null,
                "Free signings must not link to a club.");
            var purchase = incoming.Single(row => row.Find("clubicon").gameObject.activeSelf);
            foreach (var step in Visit(purchase, quote.Seller.Id, "Incoming")) yield return step;
            ClickStandalone(purchase.Find("player").GetComponent<Button>());
            yield return null;
            var profile = home.GetComponentsInChildren<LegacyTeamInitView>().Single(view => view.name == "Transfer History Player Profile");
            ClickStandalone(profile.GetComponentsInChildren<Button>().Single(b => b.name == "ButtonBack"));
            yield return null;
            require(!profile.gameObject.activeInHierarchy && picker.isActiveAndEnabled && picker.value == 0,
                "The player profile must return to the same spring transfers.");
            ClickStandalone(picker);
            yield return new WaitForSecondsRealtime(.25f);
            ClickStandalone(picker.GetComponentsInChildren<Toggle>().Where(t => t.name.StartsWith("Item ")).ElementAt(1));
            yield return new WaitForSecondsRealtime(.25f);
            require(picker.value == 1 && Rows("Incoming").Length == 0, "Replace the spring records with the summer sales.");
            foreach (var step in Visit(Rows("Outgoing").First(), sale.buyerId, "Outgoing")) yield return step;
            press("Close Transfer History");
            yield return null;
            require(button("Open Transfer History")?.IsInteractable() == true, "Return to the transfer centre.");
        }
    }
}
#endif
