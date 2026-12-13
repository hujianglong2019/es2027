using System;
using System.Collections;
using System.Linq;
using ESportsClub.Club;
using UnityEngine;
using UnityEngine.UI;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static IEnumerator ValidatePlayerTraining()
        {
            var league = CreateLeague();
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), host.transform, false);
            try
            {
                void Show(LegacyOpeningLeague state, DateTime date) => InvokeRegionalCup(home, "Show", state, date);
                void Click(string name)
                {
                    var button = CareerButton(home, name);
                    Require(button != null && button.IsInteractable(), $"The training button {name} must be available.");
                    button.onClick.Invoke();
                }
                var opening = league.OpeningDate;
                Show(league, opening);
                var training = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(nav => nav.name == "training");
                var trainingNav = (Button)ReadRegionalCup(training, "button");
                Require(trainingNav.IsInteractable(), "The original homepage training entry must be enabled.");
                trainingNav.onClick.Invoke();

                var initial = PlayerMembers(league).Take(2).ToArray();
                var planOptions = RegionalCupItems(ReadRegionalCup(ReadRegionalCup(league, "Training"), "Plans"))
                    .Cast<LegacyOpeningCoachOptions.TrainingPlan>().ToArray();
                int planIndex = Array.FindIndex(planOptions, plan => plan.Id == 10101);
                Require(planIndex >= 0 && planOptions[planIndex] is { Days: 7, EnduranceCost: 4, ExperienceCost: 2 },
                    "The original initial seven-day plan must be available with its actual costs.");
                var plan = planOptions[planIndex];
                for (int page = 0; page < planIndex / 7; page++)
                    Click("Next Training Plans");
                Click($"Training Plan {planIndex % 7}");
                Click("Toggle Training Coach");
                Click("Start Player Training");
                Require(CareerButton(home, "Stop Player Training") != null,
                    "The active player must expose the stop action and finish date.");
                Click("Training Member 1");
                Click("Start Player Training");
                Require(initial.All(member => Current(league, member.Id).Experience == member.Experience - plan.ExperienceCost &&
                    Current(league, member.Id).Draft.Endurance == member.Draft.Endurance - plan.EnduranceCost &&
                    Active(league, member.Id) != null), "Each trainee must pay the original costs exactly once.");
                Click("Close Club Training");

                var firstMatch = league.FriendlyFixtures[0].Date.Date;
                var completion = opening.AddDays(plan.Days);
                var advance = (Button)ReadRegionalCup(home, "continueButton");
                var calendar = ContinueSummer2019Calendar(home, advance, firstMatch);
                while (calendar.MoveNext())
                    yield return calendar.Current;
                Require(initial.Any(member => Current(league, member.Id).Draft.Abilities
                    .Zip(member.Draft.Abilities, (now, before) => now > before).Any(grew => grew)),
                    "Advancing normal calendar days must apply signed training to the actual players.");

                float beforeMatch = PlayerMembers(league).Sum(member => member.Experience);
                var fixture = league.GetDuePlayerFixture(firstMatch, _ => false);
                PlayRegionalGame(league, firstMatch, native: true, win: true);
                Require(league.GetMobaResult(fixture)?.Statistics != null &&
                    PlayerMembers(league).Sum(member => member.Experience) > beforeMatch,
                    "A real completed game must award experience through the career result path.");

                var development = league.GetMobaResult(fixture).Development;
                Require(development.Count == 5 && development.All(entry =>
                    Current(league, entry.MemberId).Experience == entry.ExperienceAfter &&
                    Current(league, entry.MemberId).Draft.Endurance == entry.EnduranceAfter),
                    "A MOBA match must record the actual experience and endurance applied to each starter.");
                var middle = initial.Select(member => Current(league, member.Id)).ToArray();
                (league, _) = Reload(league, firstMatch);
                Require(middle.All(member => Active(league, member.Id) != null &&
                    Current(league, member.Id).Experience == member.Experience &&
                    Current(league, member.Id).Draft.Endurance == member.Draft.Endurance &&
                    Current(league, member.Id).Draft.Abilities.SequenceEqual(member.Draft.Abilities)),
                    "Reload must preserve each active plan, paid resource cost, native match experience, and earned ability.");
                var restoredFixture = (LegacyOpeningLeague.PlayerFixture)InvokeRegionalCup(league, "GetScheduledPlayerFixture", firstMatch);
                Require(league.GetMobaResult(restoredFixture).Development.SequenceEqual(development),
                    "MOBA must restore the per-game settlement without reapplying it.");
                Show(league, firstMatch);
                calendar = ContinueSummer2019Calendar(home, advance, completion);
                while (calendar.MoveNext())
                    yield return calendar.Current;
                Require(initial.All(member => Active(league, member.Id) == null) &&
                    CareerButton(home, "Acknowledge Training Report") is { } confirmation && confirmation.IsInteractable(),
                    "Normal date advancement must finish both plans and open the original mandatory team report.");
                var mailbox = home.GetComponentInChildren<LegacyOpeningMailbox>();
                ((Dropdown)ReadRegionalCup(mailbox, "category")).value = 2;
                void OpenTrainingLetter()
                {
                    var row = mailbox.GetComponentsInChildren<Button>().First(button =>
                        button.name == "emailItem" && button.transform.Find("title").GetComponent<Text>().text == "选手训练报告");
                    row.onClick.Invoke();
                }
                OpenTrainingLetter();
                Click("Next Training Report Member");
                Click("Previous Training Report Member");
                advance.onClick.Invoke();
                Require((DateTime)ReadRegionalCup(home, "CurrentDate") == completion &&
                    (bool)ReadRegionalCup(league, "MandatoryClubMailPending"),
                    "Continue must keep the date at a pending training report.");
                OpenTrainingLetter();
                Require(CareerButton(home, "Acknowledge Training Report") != null,
                    "The report still needs a response when reopened after Continue.");

                var completed = initial.Select(member => Current(league, member.Id)).ToArray();
                (league, _) = Reload(league, completion);
                Show(league, completion);
                Click("Acknowledge Training Report");
                Require(CareerButton(home, "Acknowledge Training Report") == null,
                    "Acknowledging the training report must clear its action.");
                (league, _) = Reload(league, completion);
                Show(league, completion);
                Require(CareerButton(home, "Acknowledge Training Report") == null &&
                    !(bool)ReadRegionalCup(league, "MandatoryClubMailPending") &&
                    completed.All(member => Current(league, member.Id).Draft.Abilities.SequenceEqual(member.Draft.Abilities)),
                    "The acknowledged report and exact final growth must survive reload without a second settlement.");

                var oldCheckpoint = InvokeRegionalCup(league, "CaptureCheckpoint", completion);
                oldCheckpoint.GetType().GetField("training").SetValue(oldCheckpoint, null);
                var decoded = JsonUtility.FromJson(JsonUtility.ToJson(oldCheckpoint), oldCheckpoint.GetType());
                var (legacy, legacyDay) = ((LegacyOpeningLeague, DateTime))InvokeRegionalCup(decoded, "Restore");
                Require(legacyDay == completion && initial.All(member => Active(legacy, member.Id) == null &&
                    Current(legacy, member.Id).Experience == member.Experience &&
                    Current(legacy, member.Id).Draft.Abilities.SequenceEqual(member.Draft.Abilities)),
                    "A checkpoint written before training must retain its original players without replaying their old match experience.");
                Debug.Log("Player training Play Mode passed: original entry, guided plans, actual match experience, continued growth, and mandatory report acknowledgement.");

                var (injuredLeague, injuryDay, _) = LegacyOpeningInjuryValidation.CreateHealthMailFixture();
                (injuredLeague, _) = Reload(injuredLeague, injuryDay);
                Show(injuredLeague, injuryDay);
                mailbox = home.GetComponentInChildren<LegacyOpeningMailbox>();
                var category = (Dropdown)ReadRegionalCup(mailbox, "category");
                category.value = 3;
                Require(CareerButton(home, "Acknowledge Player Health Mail") is { } injuryConfirmation &&
                    injuryConfirmation.IsInteractable(),
                    "A player's match injury must open an actionable notice in the Player category after reload.");
                Click("View Health From Mail");
                Require(CareerButton(home, "Close Club Health") != null &&
                    home.GetComponentsInChildren<Text>().Any(label => label.name == "Health Recovery Days" && label.text.EndsWith("天", StringComparison.Ordinal)) &&
                    CareerButton(home, "Acknowledge Player Health Mail") == null,
                    "The injury notice must open the health table and show the player's estimated rest days.");
                Click("Close Club Health");
                advance.onClick.Invoke();
                Require((DateTime)ReadRegionalCup(home, "CurrentDate") == injuryDay &&
                    (bool)ReadRegionalCup(injuredLeague, "MandatoryClubMailPending"),
                    "Viewing a diagnosis must keep its required reply and hold the date.");
                category.value = 3;
                Require(CareerButton(home, "Acknowledge Player Health Mail") != null,
                    "The health notice must still be available after viewing the diagnosis.");
                for (int notice = 0; notice < 3 && (bool)ReadRegionalCup(injuredLeague, "MandatoryClubMailPending"); notice++)
                {
                    Click("Acknowledge Player Health Mail");
                    if ((bool)ReadRegionalCup(injuredLeague, "MandatoryClubMailPending"))
                    {
                        advance.onClick.Invoke();
                        category.value = 3;
                    }
                }
                (injuredLeague, _) = Reload(injuredLeague, injuryDay);
                Show(injuredLeague, injuryDay);
                Require(!(bool)ReadRegionalCup(injuredLeague, "MandatoryClubMailPending") &&
                    CareerButton(home, "Acknowledge Player Health Mail") == null,
                    "Acknowledged health mail must remain settled after reload.");
                Debug.Log("Player health Play Mode passed: Player category, injury status and recovery estimate, calendar hold, acknowledgement and reload.");
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
        }

        private static Member[] PlayerMembers(LegacyOpeningLeague league) =>
            league.Teams.Single(team => team.ClubId == int.MaxValue).Members.ToArray();

        private static Member Current(LegacyOpeningLeague league, int id) =>
            PlayerMembers(league).Single(member => member.Id == id);

        private static object Active(LegacyOpeningLeague league, int id) =>
            InvokeRegionalCup(ReadRegionalCup(league, "Training"), "GetActive", id);
    }
}
