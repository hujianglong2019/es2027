using System;
using System.Collections;
using System.Linq;
using ESportsClub.Club;
using UnityEngine;
using UnityEngine.UI;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static IEnumerator ValidateClubSocial()
        {
            var league = CreateLeague();
            league.Settings.SetEmailAutoConfirmed(Email.Communication_Train, false);
            league.Settings.SetEmailEnabled(Email.Communication_Trade, false);
            var probe = CreateLeague();
            var inviteDay = probe.OpeningDate;
            do
            {
                inviteDay = inviteDay.AddDays(1);
                InvokeRegionalCup(ReadRegionalCup(probe, "Communication"), "AdvanceThrough", inviteDay);
            } while (!TrainingInvites(probe).Any() && inviteDay < probe.OpeningDate.AddDays(14));
            Require(TrainingInvites(probe).Any(), "The test must find the first real weekly training invitation.");

            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), host.transform, false);
            try
            {
                void Show(DateTime date) => InvokeRegionalCup(home, "Show", league, date);
                DateTime Today() => (DateTime)ReadRegionalCup(home, "CurrentDate");
                void Click(string name)
                {
                    var button = CareerButton(home, name);
                    Require(button != null && button.IsInteractable(), $"The club must expose {name}.");
                    button.onClick.Invoke();
                }
                void Navigate(string name)
                {
                    var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(item => item.name == name);
                    var button = (Button)ReadRegionalCup(nav, "button");
                    Require(button.IsInteractable(), $"The original {name} homepage entry must work.");
                    button.onClick.Invoke();
                }

                Show(league.OpeningDate);
                Navigate("teamrelationmanager");
                Click("Show Team Activities");
                Click("Close Team Relations");
                Navigate("communication");
                Click("Close Club Communication");

                var advance = (Button)ReadRegionalCup(home, "continueButton");
                double deadline = Time.realtimeSinceStartupAsDouble + 20;
                while ((Today() < inviteDay || !advance.IsInteractable()) && Time.realtimeSinceStartupAsDouble < deadline)
                {
                    if (advance.IsInteractable())
                    {
                        if (league.GetDuePlayerFixture(Today(), _ => false) != null)
                        {
                            PlayRegionalGame(league, Today(), native: false, win: true);
                            Show(Today());
                        }
                        else
                            advance.onClick.Invoke();
                    }
                    yield return null;
                }
                Require(Today() == inviteDay && (bool)ReadRegionalCup(league, "MandatoryClubMailPending"),
                    "The real Home calendar must deliver the weekly training invitation and wait for a response.");
                var offer = TrainingInvites(league).Single();
                int id = (int)ReadRegionalCup(offer, "Id");
                Click("View Communication Offer From Mail");
                Click("Close Club Communication");
                advance.onClick.Invoke();
                Require(Today() == inviteDay && (bool)ReadRegionalCup(league, "MandatoryClubMailPending"),
                    "Opening the invitation details must preserve the original response requirement.");
                Click("Acknowledge Social Mail");
                (league, _) = Reload(league, inviteDay);
                Show(inviteDay);
                offer = TrainingInvites(league).Single();
                Require((bool)ReadRegionalCup(offer, "IsDeferred") &&
                    ReadRegionalCup(offer, "Status").ToString() == "Waiting" &&
                    !(bool)ReadRegionalCup(league, "MandatoryClubMailPending"),
                    "Later must release the calendar and preserve the outstanding invitation across reload.");

                Navigate("communication");
                Click("Communication Training");
                Click("Communication Offer 0");
                Click("Communication Member 0");
                Click("Communication Member Heroes 0");
                Click("Communication Hero 6");
                Click("Close Communication Heroes");
                Click("Accept Communication Offer");
                Require(ReadRegionalCup(offer, "Status").ToString() == "Active" &&
                    RegionalCupItems(ReadRegionalCup(offer, "Selections")).Count() == 1,
                    "The diplomacy screen must enroll a real player with a hero target on the original plan.");
                DateTime completed = (DateTime)ReadRegionalCup(offer, "CompletesOn");
                Click("Close Club Communication");

                InvokeRegionalCup(ReadRegionalCup(league, "Communication"), "AdvanceThrough", completed);
                foreach (var other in TrainingInvites(league).Where(item => (int)ReadRegionalCup(item, "Id") != id))
                    InvokeRegionalCup(ReadRegionalCup(league, "Communication"), "TryDefer", (int)ReadRegionalCup(other, "Id"));
                (league, _) = Reload(league, completed);
                Show(completed);
                offer = TrainingInvites(league).Single(item => (int)ReadRegionalCup(item, "Id") == id);
                Require(ReadRegionalCup(offer, "Status").ToString() == "Completed" &&
                    RegionalCupItems(ReadRegionalCup(offer, "Rewards")).Any() &&
                    (bool)ReadRegionalCup(league, "MandatoryClubMailPending"),
                    "The saved completed plan must retain its rewards and the original completion mail.");
                Click("Acknowledge Social Mail");
                (league, _) = Reload(league, completed);
                Require(!(bool)ReadRegionalCup(league, "MandatoryClubMailPending"),
                    "Responding to the completion mail must clear the calendar lock across reload.");
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
        }

        private static object[] TrainingInvites(LegacyOpeningLeague league) =>
            RegionalCupItems(ReadRegionalCup(ReadRegionalCup(league, "Communication"), "Offers"))
                .Where(offer => ReadRegionalCup(offer, "Kind").ToString() == "Training").ToArray();
    }
}
