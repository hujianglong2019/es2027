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
            // This July reload has a promoted team and a complete earlier season in the lower division.
            ClickStandalone(home.transform.Find("Team/Button").GetComponent<Button>());
            foreach (var step in Capture("PromotedTeam")) yield return step;
            var page = home.transform.Find("Club Team Home/UITeam/Home");
            var history = page.Find("fighthistory/Scroll View/Viewport/Content");
            var spring = league.LeagueOptions.Single(option => option.Id == config.LeagueId);
            var summer = league.LeagueOptions.Single(option => option.Id == league.GetEnrolledLeagueId(date));
            bool Displays(Transform icon, LegacyOpeningConfig.LeagueOption option) =>
                icon.Find("name").GetComponent<Text>().text == option.DisplayName &&
                icon.GetComponent<Image>() is { enabled: true, sprite: { } logo } && logo.name == option.Icon;
            require(summer.Id == config.HigherLeagueId && summer.Id != spring.Id &&
                Displays(page.Find("Profile/league/leagueIcon"), summer), "Show the promoted team's July league.");
            require(history.childCount == rounds.Length && Visible(history.Find("Item 0/leagueIcon/name").GetComponent<Text>()) &&
                history.Cast<Transform>().All(row => Displays(row.Find("leagueIcon"), spring)),
                "Keep the original league name and emblem on all spring results after promotion.");
            press("Close Team Home");
            yield return null;
            require(league.Balance == balance && home.CurrentDate == date, "Inspecting past results must not settle a match.");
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
            bool Visible(Text label) => label.isActiveAndEnabled && label.text.Length > 0 &&
                label.cachedTextGenerator.characterCountVisible >= label.text.Length;
            IEnumerable Visit(Transform row, int teamId, string stage)
            {
                var team = league.GetMatchTeam(teamId);
                var link = row.Find("clubicon/club").GetComponent<Text>();
                var list = row.GetComponentInParent<ScrollRect>();
                ScrollTo((RectTransform)row);
                foreach (var step in Capture(stage)) yield return step;
                var offset = list.content.anchoredPosition;
                int season = picker.value;
                var heading = home.GetComponentsInChildren<Text>().Single(t => t.name == "Transfer History Heading");
                require(heading.text == LegacyTitleGameSettings.Localize("转会历史", "Transfer history") && Visible(heading) &&
                    Visible(row.Find("date").GetComponent<Text>()) && Visible(row.Find("cost").GetComponent<Text>()),
                    "Display the original history tab, complete date and transfer fee.");
                require(link.text == team.Name && Visible(link),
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
            var sold = Rows("Outgoing").First();
            foreach (var step in Visit(sold, sale.buyerId, "Outgoing")) yield return step;
            var active = league.FindScoutingRival(sale.memberId, date);
            require(active != null && active.TeamId == sale.buyerId, "Reload the sold player on the summer buyer's roster.");
            var list = sold.GetComponentInParent<ScrollRect>();
            var offset = list.content.anchoredPosition;
            ClickStandalone(sold.Find("player").GetComponent<Button>());
            foreach (var step in Capture("SoldProfile")) yield return step;
            var side = home.GetComponentsInChildren<RectTransform>().Single(t => t.name == "Transfer History Rival");
            var sheet = side.Find("Free Agent Information/Scroll View").GetComponent<ScrollRect>().content;
            var contract = sheet.Find("contract/contract");
            require(side.Find("Title/Listed Name").GetComponent<Text>().text == active.Draft.PlayerIdentity.Nickname &&
                contract.Find("clubicon/Name").GetComponent<Text>().text == league.GetMatchTeam(active.TeamId).Name &&
                !contract.Find("btnNegotiateTransfer").gameObject.activeSelf && picker.isActiveAndEnabled,
                "A sold player opens a read-only profile for their current club alongside the summer history.");
            ClickStandalone(sheet.Find("buttonType/Contract Profile Ability").GetComponent<Button>());
            foreach (var step in Capture("SoldAbility")) yield return step;
            require(sheet.Find("abilitiesandstates").gameObject.activeInHierarchy && !contract.gameObject.activeInHierarchy,
                "Switch the sold player's profile to abilities.");
            press("Close Transfer History Player");
            yield return null;
            require(picker.value == 1 && Vector2.Distance(offset, list.content.anchoredPosition) < 1f &&
                !side && league.Balance == balance && home.CurrentDate == date,
                "Closing the sold player's profile must preserve history, date and funds.");
            press("History To Open Listed Transfers");
            yield return null;
            require(!picker.isActiveAndEnabled && button("Open Listed Transfer History")?.IsInteractable() == true,
                "Open the listed market directly from the original history tabs.");
            press("Open Listed Transfer History");
            yield return null;
            press("History To Free Market Tab");
            yield return null;
            require(button("Open Transfer History")?.IsInteractable() == true, "Switch back to free agents from listed history.");
            press("Open Transfer History");
            yield return null;
            press("Close Transfer History");
            yield return null;
            require(button("Open Transfer History")?.IsInteractable() == true, "Return to the transfer centre.");
            press("Dismiss Free Market");
            yield return null;

            // The Jan 2019 notice is a separate club. Open its real home and required letter
            // rather than layering a detached mailbox over the 2017 transfer history.
            Destroy(home.gameObject);
            yield return null;
            var winter = new LegacyOpeningLeague(config, identity, gameSeed: 17729, unitySeed: 38467);
            winter.SelectLeague(config.LeagueId);
            winter.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            winter.ConfirmTeam();
            var january = new DateTime(2019, 1, 1);
            winter.ProcessWinterTransferWindow(january);
            var pending = winter.CaptureWinterTransfer();
            winter.ManagerTutorial.SetEnabled(false);
            league = winter;
            home = Instantiate(homePrefab, transform, false);
            home.Show(winter, january);
            RefreshFacilityRooms();
            yield return null;
            var mail = home.GetComponentInChildren<LegacyOpeningMailbox>();
            require(mail != null && home.CurrentDate == january && button("Acknowledge Winter Transfer") != null,
                "Stop on the required winter letter on the first morning of the transfer window.");
            int changes = 0, requests = 0;
            mail.WinterTransferChanged += () => changes++;
            mail.WinterMarketRequested += () => requests++;
            LegacyOpeningMailGroup letter = null;
            IEnumerable OpenWindow(DateTime day)
            {
                mail.Show(winter, day);
                yield return null;
                letter = mail.GetComponentsInChildren<LegacyOpeningMailGroup>(true).Single(g => g.name == "Winter Transfer Mail");
                ScrollTo(letter.Row);
                yield return null;
                ClickStandalone(letter.Row.GetComponent<Button>());
                yield return null;
            }
            letter = mail.GetComponentsInChildren<LegacyOpeningMailGroup>(true).Single(g => g.name == "Winter Transfer Mail");
            foreach (var step in Capture("WinterWindow")) yield return step;
            var paper = mail.GetComponentsInChildren<ScrollRect>().Single(s => s.name == "Winter Transfer Notice");
            var body = paper.content.Find("Text").GetComponent<Text>();
            var dates = paper.content.Find("Winter Window Dates").GetComponent<Text>();
            var confirm = button("Acknowledge Winter Transfer");
            var market = button("Open Winter Transfer Market");
            require(winter.HasPendingWinterTransfer && !letter.Read && letter.SenderPortrait != null &&
                paper.content.name == "Content_OnlyText" && Visible(body) && Visible(dates) &&
                body.text.Contains(LegacyTitleGameSettings.Localize("转会期", "transfer window")) &&
                dates.text.Contains(LegacyTitleGameSettings.FormatDate(january.AddDays(29))) &&
                confirm.transform.Find("ShineBG").gameObject.activeInHierarchy && Visible(market.GetComponentInChildren<Text>()),
                "Opening the secretary's original winter notice must show the dates and wait for a reply.");
            ClickStandalone(confirm);
            confirm.onClick.Invoke();
            winter.RestoreWinterTransfer(winter.CaptureWinterTransfer(), january);
            foreach (var step in OpenWindow(january)) yield return step;
            require(changes == 1 && letter.Read && !confirm.gameObject.activeSelf && market.IsInteractable(),
                "Remember the reply once and keep the transfer centre available on reread.");
            ClickStandalone(market);
            foreach (var step in Capture("WinterMarket")) yield return step;
            require(changes == 1 && requests == 1 && !mail.gameObject.activeInHierarchy &&
                home.GetComponentsInChildren<Button>().Any(b => b.name == "Contract Candidate" && b.IsInteractable()),
                "Opening the centre must show live listings without acknowledging the same notice twice.");
            var later = winter.ContractMarket.WindowsInYear(january.Year).First(w => w.Start > january).Start;
            winter.RestoreWinterTransfer(pending, later);
            home.Show(winter, later);
            yield return null;
            foreach (var step in OpenWindow(later)) yield return step;
            foreach (var step in Capture("WinterExpired")) yield return step;
            require(market.GetComponentInChildren<Text>().text == LegacyTitleGameSettings.Localize("本期已结束", "Window closed"),
                "Distinguish the old January notice from the next open transfer window.");
            market.onClick.Invoke();
            require(winter.HasPendingWinterTransfer && market.isActiveAndEnabled && !market.IsInteractable() &&
                requests == 1 && changes == 1,
                "An overdue January notice must not open another transfer window or silently confirm.");
        }
    }
}
#endif
