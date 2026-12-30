#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningHomeView
    {
        internal void ShowPlayoffCheck(LegacyOpeningFpsMatchResult result)
        {
            CloseFpsPregame();
            ShowFpsMapResult(result, live: true);
        }
    }

    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerator InspectFpsPlayoff(Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            careerMenu.Hide();
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Poor);
            var identity = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            for (int seed = 1729; seed < 1829; seed++)
            {
                league = new LegacyOpeningLeague(config, identity, seed, 1729);
                league.SelectLeague(config.LeagueId);
                league.ConfirmTeam();
                if (league.LeagueSponsors.OffersOn(league.OpeningDate).Any(q => q.PromotionBonus > 0))
                    break;
            }
            league.ManagerTutorial.SetEnabled(false);
            league.WelcomeMail?.MarkRead();
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.LeagueSponsorGet, false);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.MatchResult, false);
            var end = league.RegularSeasonEndDate;
            league.AdvanceAiMatchesThrough(end);
            var rounds = league.RegularFixtures.Select(f => f.Date.Date).Distinct().ToArray();
            var leaders = league.GetStandings(end).Rows.Where(r => !r.IsPlayer).OrderByDescending(r => r.Wins).ToArray();
            // Give only the leading AI club enough wins to finish ahead of the player.
            var losses = new int[leaders.Length];
            for (int wins = leaders[0].Wins + 1; wins >= leaders[0].Wins; wins--)
            {
                int remaining = rounds.Length - wins;
                for (int i = 0; i < leaders.Length; i++)
                {
                    losses[i] = Math.Min(remaining, i == 0 ? 2 : Math.Min(2, wins - leaders[i].Wins));
                    remaining -= losses[i];
                }
                if (remaining == 0 && leaders[0].Wins + losses[0] > wins) break;
            }
            foreach (var round in rounds)
            {
                var match = league.GetDuePlayerFixture(round, _ => false);
                bool win = losses[Array.FindIndex(leaders, r => r.TeamId == match.Team2Id)]-- <= 0;
                require(league.TryRecordFpsMatch(match, 11, win ? 16 : 10, win ? 10 : 16), "Settle a regular fixture.");
            }
            int season = league.GetStandings(end).SeasonId;
            var fixture = league.GetNextPlayerFixture(end, _ => false);
            require(fixture is { IsPromotionPlayoff: true, IsRelegationPlayoff: false }, "Reach the FPS promotion playoff.");
            var day = fixture.Date.Date;
            var sponsors = league.LeagueSponsors;
            var offers = sponsors.OffersOn(day).ToArray();
            int index = Array.FindIndex(offers, q => q.PromotionBonus > 0);
            require(index >= 0, "Retain a sponsor offering a promotion bonus.");
            var offer = offers[index];
            long before = league.Balance;
            long signing = sponsors.SigningAmount(offer);
            IEnumerable Capture(string page)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot("FpsPlayoff" + page))) yield return step;
            }
            home = Instantiate(homePrefab, transform, false);
            home.Show(league, day);
            RefreshFacilityRooms();
            yield return null;
            if (button("Close Mailbox") != null) press("Close Mailbox");
            yield return null;
            require(home.TryShowMatchDay(day, _ => false), "Open the due playoff.");
            foreach (var step in Capture("Overview")) yield return step;
            var board = home.transform.Find("FPS Match Preparation/content/FPS Overview/overview");
            string Label(string path) => board.Find(path).GetComponent<Text>().text;
            require(Label("competitionPhase") == fixture.PlayoffName && Label("team1Rank") == Localize("第2名", "#2") &&
                Label("team2Rank") == Localize("第11名", "#11"), "Show both qualifying league ranks.");
            press("FPS Tactic Tab");
            foreach (var step in Capture("Tactic")) yield return step;
            press("FPS Bonus Tab");
            foreach (var step in Capture("Budget")) yield return step;
            require(GameObject.Find("Estimated Net").GetComponent<Text>().text == LegacyOpeningFpsPresentation.BlockedResultMessage,
                "Personal win bonuses depend on the disabled result email.");
            press("FPS Overview Tab");
            yield return null;
            press("FPS Playoff Sponsors");
            foreach (var step in Capture("Sponsors")) yield return step;
            if (index >= 3) { press("More League Offers"); yield return null; }
            press("Sign League Sponsor " + index);
            foreach (var step in Capture("Sign")) yield return step;
            press("Confirm League Sponsor");
            yield return null;
            press("Close League Sponsors");
            foreach (var step in Capture("Signed")) yield return step;
            require(league.Balance == before + signing && sponsors.SeasonBonus(season, day) == null &&
                button("FPS Playoff Sponsors").GetComponentInChildren<Text>().text.Contains(FormatMoney(offer.PromotionBonus)),
                "Pay just the signing fee and show the conditional playoff prize.");
            require(league.TryRecordFpsMatch(fixture, 14, 16, 13) && sponsors.SeasonBonus(season, day) is { paid: false },
                "A playoff win earns one unpaid sponsor bonus.");
            home.ShowPlayoffCheck(league.GetFpsMatchResult(fixture));
            foreach (var step in Capture("Unpaid")) yield return step;
            long unpaid = league.Balance;
            press("FPS Playoff Bonus");
            foreach (var step in Capture("Paid")) yield return step;
            var paid = button("FPS Playoff Bonus");
            paid.onClick.Invoke();
            var restored = ReloadTeam(league, day);
            require(!paid.IsInteractable() && unpaid == before + signing && league.Balance == unpaid + offer.PromotionBonus &&
                restored.Balance == league.Balance && restored.LeagueSponsors.SeasonBonus(season, day) is { paid: true },
                "Claim the sponsor prize once, independently of the match-result mail, and preserve the receipt after reload.");
        }
    }
}
#endif
