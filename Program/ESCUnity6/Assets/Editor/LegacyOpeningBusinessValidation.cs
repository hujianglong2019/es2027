using System;
using System.Collections;
using System.Linq;
using ESportsClub.Club;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static IEnumerator ValidateLeagueSponsorBusiness() => ValidateLeagueSponsorFlow(fromMail: false);
        internal static IEnumerator ValidateLeagueSponsorMail() => ValidateLeagueSponsorFlow(fromMail: true);

        private static IEnumerator ValidateLeagueSponsorFlow(bool fromMail)
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            LegacyOpeningLeague league = null;
            object chosen = null;
            int chosenSeed = 0;
            var identity = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            LegacyOpeningLeague OpenClub(int seed)
            {
                var state = new LegacyOpeningLeague(config, identity, seed, 38467);
                state.SelectLeague(config.LeagueId);
                state.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
                state.ConfirmTeam();
                return state;
            }
            for (int seed = 17729; seed < 17749 && chosen == null; seed++)
            {
                chosenSeed = seed;
                league = OpenClub(seed);
                var offers = InvokeRegionalCup(ReadRegionalCup(league, "LeagueSponsors"), "OffersOn",
                    league.OpeningDate.AddDays(fromMail ? 1 : 0));
                chosen = RegionalCupItems(offers).FirstOrDefault(offer =>
                    (int)ReadRegionalCup(offer, "Months") == 12 && (int)ReadRegionalCup(offer, "PromotionBonus") > 0);
            }
            Require(chosen != null, "The original sponsor pool must offer a two-season contract with a promotion bonus.");
            var signedDay = league.OpeningDate.AddDays(fromMail ? 3 : 0);
            int key = (int)ReadRegionalCup(chosen, "Key");
            int promotion = (int)ReadRegionalCup(chosen, "PromotionBonus");
            int renewal = (int)ReadRegionalCup(chosen, "Money");
            long signing = (long)InvokeRegionalCup(ReadRegionalCup(league, "LeagueSponsors"), "SigningAmount", chosen);
            var options = RegionalCupItems(InvokeRegionalCup(ReadRegionalCup(league, "LeagueSponsors"), "OffersOn", signedDay));
            int offerIndex = Array.FindIndex(options.ToArray(), offer => (int)ReadRegionalCup(offer, "Key") == key);
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), host.transform, false);
            var homeType = typeof(LegacyOpeningHomeView);
            Button ButtonNamed(string name) => home.GetComponentsInChildren<Button>().Single(button => button.name == name);

            void Open(DateTime date)
            {
                homeType.GetMethod("Show", Internal).Invoke(home, new object[] { league, date });
                var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>()
                    .Single(item => item.name == (fromMail ? "email" : "business"));
                ((Button)typeof(LegacyOpeningHomeNav).GetField("button", Internal).GetValue(nav)).onClick.Invoke();
                if (fromMail)
                {
                    var inbox = home.GetComponentInChildren<LegacyOpeningMailbox>();
                    ((Dropdown)typeof(LegacyOpeningMailbox).GetField("category", Internal).GetValue(inbox)).value = 4;
                }
                else
                    ButtonNamed("Open League Sponsors").onClick.Invoke();
            }

            try
            {
                if (fromMail)
                {
                    league = OpenClub(chosenSeed);
                    homeType.GetMethod("Show", Internal).Invoke(home, new object[] { league, league.OpeningDate });
                    var advance = (Button)homeType.GetField("continueButton", Internal).GetValue(home);
                    var calendar = ContinueSummer2019Calendar(home, advance, signedDay);
                    while (calendar.MoveNext())
                        yield return calendar.Current;
                    var notices = RegionalCupItems(InvokeRegionalCup(league, "LeagueSponsorNotices", signedDay)).ToArray();
                    Require(notices.Length == 1 && (DateTime)ReadRegionalCup(notices[0], "Day") == league.OpeningDate.AddDays(1) &&
                        !(bool)ReadRegionalCup(notices[0], "IsRead"),
                        "The first Continuing day must issue a single unread sponsor proposal before the opening friendly.");
                }
                (league, _) = Reload(league, signedDay);
                Open(signedDay);
                string signButton = fromMail ? "Sign Sponsor Mail Offer" : "Sign League Sponsor";
                string claimButton = fromMail ? "Claim Sponsor Mail" : "Claim League Sponsor Payment";
                string statusLabel = fromMail ? "Sponsor Mail Detail" : "League Sponsor Settlement";
                string subjectLabel = fromMail ? "Sponsor Mail Subject" : statusLabel;
                long cash = league.Balance;
                ButtonNamed($"{signButton} {offerIndex}").onClick.Invoke();
                Require(league.Balance == cash + signing && home.GetComponentsInChildren<Text>().Any(label =>
                    label.name == statusLabel && label.text.Contains("已到账")) && home.GetComponentsInChildren<Text>().Any(label =>
                    label.name == subjectLabel && label.text.Contains(fromMail ? "签约回执" : "签约款")),
                    "The signed offer must immediately post and display its original signing amount.");
                (league, _) = Reload(league, signedDay);
                Open(signedDay);
                Require(league.Balance == cash + signing &&
                    home.GetComponentsInChildren<Button>().All(button => !button.name.StartsWith(signButton, StringComparison.Ordinal)),
                    "Reload must preserve the contract and prevent re-signing an active deal.");

                SettleControlledSeason(league, league.RegularFixtures, 1);
                var close = league.RegularSeasonEndDate;
                InvokeRegionalCup(league, "AdvanceLeagueSponsors", close);
                InvokeRegionalCup(league, "AdvanceLeagueSponsors", close);
                (league, _) = Reload(league, close);
                Open(close);
                Require(home.GetComponentsInChildren<Text>().Any(label =>
                    label.name == subjectLabel && label.text.Contains("成绩奖金")),
                    "A real champion promoted from the original lower division must receive the configured bonus.");
                ButtonNamed(claimButton).onClick.Invoke();
                Require(league.Balance == cash + signing + promotion &&
                    CareerButton(home, claimButton) == null,
                    "A promotion bonus must settle exactly once.");

                var july = league.NextSeasonStartDate;
                (league, _) = Reload(league, july);
                InvokeRegionalCup(league, "AdvanceLeagueSponsors", july);
                (league, _) = Reload(league, july);
                Open(july);
                Require(home.GetComponentsInChildren<Text>().Any(label =>
                    label.name == subjectLabel && label.text.Contains("续季赞助款")),
                    "The opening transfer day must queue the original payment for a contract with more than 30 days remaining.");
                ButtonNamed(claimButton).onClick.Invoke();
                (league, _) = Reload(league, july);
                InvokeRegionalCup(league, "AdvanceLeagueSponsors", july);
                Require(league.Balance == cash + signing + promotion + renewal &&
                    !RegionalCupItems(InvokeRegionalCup(ReadRegionalCup(league, "LeagueSponsors"), "Pending", july)).Any(),
                    "Signing, promotion and continuation payments must reload once each.");

                SettleControlledSeason(league, league.GetNextSeasonFixtures(july), 12);
                var expires = signedDay.AddMonths(12);
                (league, _) = Reload(league, expires);
                var sponsors = ReadRegionalCup(league, "LeagueSponsors");
                Require(!RegionalCupItems(InvokeRegionalCup(sponsors, "OffersOn", expires)).Any() &&
                    RegionalCupItems(InvokeRegionalCup(sponsors, "OffersOn", expires.AddDays(1))).Any(),
                    "The original six-month season multiplier must reopen offers on the day after contract expiration.");
                Debug.Log($"League sponsors passed through {(fromMail ? "the inbox" : "Business")}: signing, promotion, transfer-window payment and expiry without duplicate income.");
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
            yield return null;
        }

        internal static IEnumerator ValidateCupSponsorBusiness()
        {
            var league = CreateLeague();
            league.Settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.CupSecretaryEnd, false);
            var registration = new DateTime(2017, 2, 1);
            RegisterRegionalCup(league, registration, 6);
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), host.transform, false);
            var homeType = typeof(LegacyOpeningHomeView);
            void Show(DateTime day) => homeType.GetMethod("Show", Internal).Invoke(home, new object[] { league, day });
            Button ButtonNamed(string name) => home.GetComponentsInChildren<Button>().Single(button => button.name == name);
            object Sponsors() => ReadRegionalCup(league, "CupSponsors");
            int Uses(int slot)
            {
                var state = InvokeRegionalCup(Sponsors(), "Capture");
                return (int)ReadRegionalCup(RegionalCupItems(ReadRegionalCup(state, "contracts")).ElementAt(slot), "remaining");
            }

            try
            {
                Show(registration);
                var navigation = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(item => item.name == "business");
                var business = (Button)typeof(LegacyOpeningHomeNav).GetField("button", Internal).GetValue(navigation);
                Require(business.IsInteractable(), "The original business navigation item must open a working panel.");
                business.onClick.Invoke();
                var firstOffers = RegionalCupItems(InvokeRegionalCup(Sponsors(), "Offers", 0)).ToArray();
                var secondOffers = RegionalCupItems(InvokeRegionalCup(Sponsors(), "Offers", 1)).ToArray();
                Require(firstOffers.Length == 3 && secondOffers.Length == 3 &&
                    firstOffers.Concat(secondOffers).Select(offer => ReadRegionalCup(offer, "Id")).Distinct().Count() == 6,
                    "The first original tier must offer three distinct contracts in each of the two slots.");
                var desired = secondOffers.Select((offer, index) => (Offer: offer, Index: index))
                    .First(item => ((int[])ReadRegionalCup(item.Offer, "Ranks"))[0] > 0);
                int bonus = ((int[])ReadRegionalCup(desired.Offer, "Prizes"))[0];
                Require(bonus > 0, "The selected original MINI contract must have a configured cash bonus.");
                ButtonNamed("Sign Cup Sponsor 0 0").onClick.Invoke();
                ButtonNamed($"Sign Cup Sponsor 1 {desired.Index}").onClick.Invoke();
                ButtonNamed("Close Business").onClick.Invoke();
                int firstUses = Uses(0), secondUses = Uses(1);
                Require(firstUses > 0 && secondUses == (int)ReadRegionalCup(desired.Offer, "Uses"),
                    "Signing through Home must preserve the configured duration for both contracts.");

                var kickoff = RegionalCupFirstMatch(league, 2017, 6).Date.Date;
                (league, _) = Reload(league, kickoff);
                Show(kickoff);
                Require(home.TryShowMatchDay(kickoff, _ => false), "The original MINI semifinal must open in pregame.");
                ButtonNamed("Open Match Cup Sponsors").onClick.Invoke();
                ButtonNamed("Select Cup Sponsor 1").onClick.Invoke();
                ButtonNamed("Close Business").onClick.Invoke();

                PlayRegionalGame(league, kickoff, native: false, win: true);
                var oldCheckpoint = InvokeRegionalCup(league, "CaptureCheckpoint", kickoff);
                oldCheckpoint.GetType().GetField("cupSponsors").SetValue(oldCheckpoint, null);
                var decoded = JsonUtility.FromJson(JsonUtility.ToJson(oldCheckpoint), oldCheckpoint.GetType());
                var (oldLeague, _) = ((LegacyOpeningLeague, DateTime))InvokeRegionalCup(decoded, "Restore");
                var oldFinal = oldLeague.GetDuePlayerFixture(kickoff, _ => false);
                Require(oldFinal != null && !(bool)InvokeRegionalCup(ReadRegionalCup(oldLeague, "CupSponsors"), "CanSelect", oldFinal),
                    "Loading an older mid-cup checkpoint must not reopen sponsor choice for an already started cup.");

                (league, _) = Reload(league, kickoff);
                var final = league.GetDuePlayerFixture(kickoff, _ => false);
                Require(final is { IsCup: true, BestOf: 1 } &&
                    (int)InvokeRegionalCup(Sponsors(), "Selected", final) == 1 &&
                    !(bool)InvokeRegionalCup(Sponsors(), "CanSelect", final) && Uses(1) == secondUses,
                    "Saving after the semifinal must lock the selected contract without consuming it before the cup finishes.");

                Show(kickoff);
                Require(home.TryShowMatchDay(kickoff, _ => false), "The same-day final must still open on the restored date.");
                ButtonNamed("Open Match Cup Sponsors").onClick.Invoke();
                Require(!ButtonNamed("Select Cup Sponsor 0").IsInteractable() &&
                    !ButtonNamed("Select Cup Sponsor 1").IsInteractable(),
                    "The pregame sponsor controls must honor the restored lock.");
                ButtonNamed("Close Business").onClick.Invoke();
                PlayRegionalGame(league, kickoff, native: false, win: true);

                var delivery = kickoff.AddDays(1);
                InvokeRegionalCup(league, "AdvanceOpeningCupThrough", delivery);
                (league, _) = Reload(league, delivery);
                Show(delivery);
                long balance = league.Balance;
                int points = league.CupPoints;
                Require(Uses(0) == firstUses && Uses(1) == secondUses - 1 &&
                    home.GetComponentsInChildren<Text>().Any(label => label.name == "Cup Reward Prize" && label.text.Contains("赞助")),
                    "The actual finish must consume only the selected contract and display its cash in the prize letter.");
                ButtonNamed("Confirm Cup Reward").onClick.Invoke();
                Require(league.Balance == balance + 14000 + bonus && league.CupPoints == points + 5,
                    "The MINI cash and original sponsor bonus must be paid together exactly once.");
                (league, _) = Reload(league, delivery);
                InvokeRegionalCup(league, "AdvanceOpeningCupThrough", delivery);
                Require(league.Balance == balance + 14000 + bonus && Uses(1) == secondUses - 1 &&
                    (int)InvokeRegionalCup(Sponsors(), "Score", delivery) == 5 &&
                    (int)InvokeRegionalCup(Sponsors(), "Score", delivery.AddMonths(4)) == 0,
                    "Reload must preserve payment and contract uses, and the original rolling score must expire.");
                Debug.Log("Cup sponsors passed: six original offers, Home signing, pregame selection and lock, same-day restore, original prize, one consumption and rolling score.");
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
            yield return null;
        }
    }
}
