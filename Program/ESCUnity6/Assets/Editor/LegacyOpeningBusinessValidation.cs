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
