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
            const string languageKey = "ESC2027.Language";
            int priorLanguage = PlayerPrefs.GetInt(languageKey);
            bool hadLanguage = PlayerPrefs.HasKey(languageKey);
            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), host.transform, false);
            try
            {
                PlayerPrefs.SetInt(languageKey, 0);
                string Copy(string name) => home.GetComponentsInChildren<Text>().Single(label => label.name == name).text;
                void Show(DateTime date) => InvokeRegionalCup(home, "Show", league, date);
                DateTime Today() => (DateTime)ReadRegionalCup(home, "CurrentDate");
                void Click(string name)
                {
                    var button = CareerButton(home, name);
                    Require(button != null && button.IsInteractable(), $"The club must expose {name}.");
                    button.onClick.Invoke();
                }
                void SelectChoice(string name)
                {
                    var choice = home.GetComponentsInChildren<Toggle>().Single(toggle => toggle.name == name);
                    Require(choice.IsInteractable() && choice.group != null && !choice.isOn,
                        $"The club must expose an available alternative for {name}.");
                    choice.isOn = true;
                    Require(choice.isOn && choice.group.ActiveToggles().Single() == choice,
                        $"The original toggle group must select only {name}.");
                }
                void Navigate(string name)
                {
                    var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(item => item.name == name);
                    var button = (Button)ReadRegionalCup(nav, "button");
                    Require(button.IsInteractable(), $"The original {name} homepage entry must work.");
                    button.onClick.Invoke();
                }

                Show(league.OpeningDate);
                InvokeRegionalCup(home, "OpenRoster");
                var roster = (LegacyTeamInitView)ReadRegionalCup(home, "roster");
                var playerCards = (LegacyRosterCard[])ReadRegionalCup(roster, "members");
                ((Button)ReadRegionalCup(playerCards[1], "SelectionButton")).onClick.Invoke();
                var detail = roster.GetComponentInChildren<LegacyOpeningPlayerDetail>();
                var emotion = detail.GetComponentInChildren<LegacyOpeningPlayerStatus>().transform.Find("content/emotion");
                var emotionButton = emotion.GetComponent<Button>();
                Require(emotionButton != null && emotionButton.IsInteractable() && emotion.GetComponent<Image>().raycastTarget,
                    "A confirmed player's emotion icon must open the original relationship entry.");
                emotionButton.onClick.Invoke();
                var selected = home.GetComponentsInChildren<Text>().Single(label => label.name == "Selected Relation Member");
                string nickname = RetirementLineup(league)[1].Draft.PlayerIdentity.Nickname;
                Require(selected.text == nickname, "Opening the icon must focus the same player in team relations.");
                Click("Close Team Relations");
                Require(roster.gameObject.activeInHierarchy && emotionButton.IsInteractable() &&
                    ((TMPro.TMP_Text)ReadRegionalCup(detail, "heading")).text == nickname,
                    "Closing team relations must return to the same player profile.");
                ((Button)ReadRegionalCup(roster, "back")).onClick.Invoke();
                Navigate("teamrelationmanager");
                Click("Show Team Activities");
                Click("Cancel Team Building");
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
                Require(Copy("Communication Terms").Contains("经验重点") && Copy("Communication Heading") == "外交",
                    "The Chinese invitation must show its actual training focus.");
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

                PlayerPrefs.SetInt(languageKey, 1);
                Navigate("communication");
                Click("Communication Training");
                var inviteCard = CareerButton(home, "Communication Offer 0");
                Require(inviteCard != null && inviteCard.transform.parent.parent.Find("BlueTeam/logo") &&
                    inviteCard.transform.parent.parent.Find("Bg/Image (3)/Text"),
                    "The invitation must use the original club badge and training focus card.");
                Click("Communication Offer 0");
                Require(Copy("Communication Heading") == "Club relations" &&
                    Copy("Communication Terms").Contains("XP focus: ") &&
                    Copy("Communication Terms").Contains($"Expires {(DateTime)ReadRegionalCup(offer, "ExpiresOn"):yyyy-MM-dd}") &&
                    CareerButton(home, "Accept Communication Offer").GetComponentInChildren<Text>().text == "Schedule training",
                    "The deferred invitation must reopen with its original deadline and English actions.");
                Require(CareerButton(home, "Communication Member 0").transform.Find("Person/head") &&
                    CareerButton(home, "Communication Member 0").transform.Find("Heroes").childCount == 3,
                    "The original training card needs a player portrait and three target slots.");
                SelectChoice("Communication Duration 2");
                SelectChoice("Communication Duration 0");
                Click("Communication Member 0");
                Click("Communication Member Heroes 0");
                SelectChoice("Communication Role 1");
                Require(CareerButton(home, "Communication Hero 0") != null &&
                    CareerButton(home, "Communication Hero 1") == null,
                    "The original role filters must keep only the matching class target.");
                SelectChoice("Communication Role 0");
                Click("Communication Hero 0");
                Click("Cancel Communication Heroes");
                Click("Communication Member Heroes 0");
                Require(Copy("Communication Hero Selection Heading").Contains("Training targets 0/3"),
                    "Cancelling a target selection must leave the player's plan unchanged.");
                Click("Communication Hero 6");
                Require(Copy("Communication Hero Selection Heading").Contains("Training targets 1/3"),
                    "Selecting a hero must update the English target count.");
                Click("Close Communication Heroes");
                Click("Accept Communication Offer");
                Require(ReadRegionalCup(offer, "Status").ToString() == "Active" &&
                    RegionalCupItems(ReadRegionalCup(offer, "Selections")).Count() == 1,
                    "The diplomacy screen must enroll a real player with a hero target on the original plan.");
                DateTime completed = (DateTime)ReadRegionalCup(offer, "CompletesOn");
                Click("Close Club Communication");

                for (DateTime day = inviteDay.AddDays(1); day <= completed; day = day.AddDays(1))
                {
                    InvokeRegionalCup(league, "AdvanceManagementDay", day);
                    if (league.GetDuePlayerFixture(day, _ => false) != null)
                        PlayRegionalGame(league, day, native: false, win: true);
                }
                foreach (var other in TrainingInvites(league).Where(item => (int)ReadRegionalCup(item, "Id") != id))
                    InvokeRegionalCup(ReadRegionalCup(league, "Communication"), "TryDefer", (int)ReadRegionalCup(other, "Id"));
                (league, _) = Reload(league, completed);
                Show(completed);
                offer = TrainingInvites(league).Single(item => (int)ReadRegionalCup(item, "Id") == id);
                Require(ReadRegionalCup(offer, "Status").ToString() == "Completed" &&
                    RegionalCupItems(ReadRegionalCup(offer, "Rewards")).Any() &&
                    (bool)ReadRegionalCup(league, "MandatoryClubMailPending"),
                    "The saved completed plan must retain its rewards and the original completion mail.");
                var mailbox = ReadRegionalCup(home, "mailbox");
                var groups = (IDictionary)ReadRegionalCup(mailbox, "socialGroups");
                var completion = (LegacyOpeningMailGroup)groups[(Email.QuickTrainingEnd, id)];
                var completionRow = completion == null ? null : (Button)ReadRegionalCup(completion, "row");
                Require(completionRow != null && completionRow.gameObject.activeInHierarchy && completionRow.IsInteractable(),
                    "The completed training must appear in the normal mailbox.");
                completionRow.onClick.Invoke();
                Require(home.GetComponentsInChildren<Text>().Any(label =>
                    label.text.Contains("Players: 1") && label.text.Contains("hero knowledge")),
                    "The completion letter must show the headcount and total rewards after reload.");
                Click("Acknowledge Social Mail");
                (league, _) = Reload(league, completed);
                offer = TrainingInvites(league).Single(item => (int)ReadRegionalCup(item, "Id") == id);
                Require((bool)ReadRegionalCup(offer, "IsCompletionAcknowledged") &&
                    !(bool)ReadRegionalCup(ReadRegionalCup(league, "Communication"), "HasPending"),
                    "Responding to the completion mail must clear its calendar lock across reload.");
            }
            finally
            {
                if (hadLanguage) PlayerPrefs.SetInt(languageKey, priorLanguage);
                else PlayerPrefs.DeleteKey(languageKey);
                Object.DestroyImmediate(home.gameObject);
            }
        }

        private static object[] TrainingInvites(LegacyOpeningLeague league) =>
            RegionalCupItems(ReadRegionalCup(ReadRegionalCup(league, "Communication"), "Offers"))
                .Where(offer => ReadRegionalCup(offer, "Kind").ToString() == "Training").ToArray();
    }
}
