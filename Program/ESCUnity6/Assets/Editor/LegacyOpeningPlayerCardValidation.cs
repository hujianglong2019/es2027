using System;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningPlayerCardValidation
    {
        [MenuItem("Tools/ESports Club/Validate Player Card Status")]
        public static void Run() => LegacyOpeningRegularSeasonValidation.ValidatePlayerCardStates();
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static void ValidatePlayerCardStates()
        {
            var canvas = new GameObject("Player Card Status QA", typeof(Canvas), typeof(GraphicRaycaster));
            try
            {
                ValidateNativePlayerHealthAndTraining(canvas.transform);
                var roster = OpenPlayerCardFixture(canvas.transform);
                var detail = roster.GetComponentInChildren<LegacyOpeningPlayerDetail>(true);
                var league = CreateLeague();
                SettleControlledRegularSeason(league, runnerUp: false);
                DateTime window = league.NextSeasonStartDate;
                var starters = RetirementLineup(league);
                Member starter = starters[0];
                league.AdvanceAiMatchesThrough(window);
                ShowPlayerCardFixture(roster, league, window, starter.Id);
                var listing = (Text)PlayerCardField(detail, "contractListingTip");
                Require(listing != null && !listing.gameObject.activeSelf,
                    "The original listing tip must exist and begin hidden.");
                var status = detail.GetComponentInChildren<LegacyOpeningPlayerStatus>().transform;
                var emotion = status.Find("content/emotion").GetComponent<Image>();
                Require(emotion.sprite.name == "face_7", "The dossiers must bind the original calm atlas sprite.");
                var relations = RetireProperty(league, "TeamRelations");
                var archive = InvokeRetirement(relations, "Capture");
                string data = "{\"throughTicks\":" + window.Ticks + ",\"nextId\":1,\"players\":[{\"memberId\":" + starter.Id +
                    ",\"emotion\":1,\"concern\":1,\"angry\":true,\"waitingUntilTicks\":" + window.AddDays(5).Ticks +
                    ",\"salaryDemand\":10000}," +
                    $"{{\"memberId\":{starters[1].Id},\"emotion\":0,\"moodUntilTicks\":{window.AddDays(3).Ticks}}}," +
                    $"{{\"memberId\":{starters[2].Id},\"emotion\":2,\"moodUntilTicks\":{window.AddDays(3).Ticks}}}," +
                    $"{{\"memberId\":{starters[3].Id},\"emotion\":1,\"concern\":1,\"salaryDemand\":10000}}]}}";
                InvokeRetirement(relations, "Restore", JsonUtility.FromJson(data, archive.GetType()), window);
                foreach (var (index, sprite) in new[] { (1, "face_6"), (2, "face_8"), (3, "face_9") })
                {
                    ShowPlayerCardFixture(roster, league, window, starters[index].Id);
                    Require(emotion.sprite.name == sprite, "Switching profiles must refresh the original atlas icon for the selected player's state.");
                }
                ShowPlayerCardFixture(roster, league, window, starter.Id);
                Require(emotion.sprite.name == "face_10",
                    "The original angry icon must override a saved observation period.");
                Require(PostSale(league, starter, window, 0), "The actual transfer window must let the club list the eligible starter.");
                ShowPlayerCardFixture(roster, league, window, starter.Id);
                Require(listing.gameObject.activeInHierarchy,
                    "The original contract tip must indicate the active listing.");
                Require((bool)InvokeRetirement(league, "TryWithdrawListing", starter, window), "The posting can be withdrawn.");
                ShowPlayerCardFixture(roster, league, window, starter.Id);
                Require(!listing.gameObject.activeInHierarchy, "Withdrawing the listing must hide the indicator.");

                var renewal = starter.Contract.RenewalWindowStart;
                var expiry = (GameObject)PlayerCardField(detail, "expiringSoon");
                ShowPlayerCardFixture(roster, league, renewal.AddDays(-1), starter.Id);
                Require(!expiry.activeInHierarchy, "The original contract highlight is hidden before the 90-day threshold.");
                ShowPlayerCardFixture(roster, league, renewal, starter.Id);
                Require(expiry.activeInHierarchy, "The original contract highlight appears on the 90th day.");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }

            ValidateRetirement();
            Debug.Log("Player card validation passed for native training and injury art, posting, 90-day contract warning and original retirement archives.");
        }

        private static void ValidateNativePlayerHealthAndTraining(Transform parent)
        {
            var (league, day, memberId) = LegacyOpeningInjuryValidation.CreateHealthMailFixture();
            var injuries = RetireProperty(league, "Injuries");
            var health = InvokeRetirement(injuries, "GetHealth", memberId);
            string injuryName = (string)RetireProperty(health, "InjuryName");
            int recoveryDays = (int)RetireProperty(health, "RecoveryDays");
            var training = RetireProperty(league, "Training");
            Require((bool)InvokeRetirement(training, "TryStart", memberId, 10101, false, day),
                "The real injured player must start an original plan.");
            (league, _) = Reload(league, day);
            training = RetireProperty(league, "Training");
            injuries = RetireProperty(league, "Injuries");
            var course = InvokeRetirement(training, "GetActive", memberId);
            var plan = (LegacyOpeningCoachOptions.TrainingPlan)RetireProperty(course, "Definition");
            var font = parent.GetComponentInChildren<Text>()?.font ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var healthView = ConstructPlayerStatusPanel("LegacyOpeningHealthView", parent, font,
                (Action)(() => { }), (Action)(() => { }));
            InvokeRetirement(healthView, "Show", league, day);
            var diagnosis = parent.GetComponentsInChildren<Text>().Single(label => label.name == "Health Injury Name");
            var recovery = parent.GetComponentsInChildren<Text>().Single(label => label.name == "Health Recovery Days");
            Require(diagnosis.text == injuryName && recovery.text == recoveryDays + "天",
                "The original health readout must reveal the true saved diagnosis and recovery estimate.");
            int memberIndex = Array.FindIndex(RetirementLineup(league), player => player.Id == memberId);
            var trainingView = ConstructPlayerStatusPanel("LegacyOpeningTrainingView", parent, font,
                (Action)(() => { }), (Action)(() => { }), null);
            InvokeRetirement(trainingView, "Show", league, day);
            parent.GetComponentsInChildren<Button>().Single(button => button.name == $"Training Member {memberIndex}").onClick.Invoke();
            var icon = parent.GetComponentsInChildren<Image>(true).Single(image => image.name == "Active Training Plan Icon");
            Require(icon.gameObject.activeInHierarchy && icon.sprite != null && icon.sprite.name == plan.Icon,
                "The active plan must display its exact source atlas sprite after reload.");
            Require((bool)InvokeRetirement(training, "TryStop", memberId, day), "The active course can be stopped.");
            InvokeRetirement(injuries, "AdvanceTo", day.AddDays(recoveryDays));
            InvokeRetirement(healthView, "Show", league, day.AddDays(recoveryDays));
            InvokeRetirement(trainingView, "Show", league, day.AddDays(recoveryDays));
            parent.GetComponentsInChildren<Button>().Single(button => button.name == $"Training Member {memberIndex}").onClick.Invoke();
            Require(!diagnosis.gameObject.activeInHierarchy && !recovery.gameObject.activeInHierarchy && !icon.gameObject.activeInHierarchy,
                "Recovered and stopped states must clear in the original modules.");
            InvokeRetirement(healthView, "Close");
            InvokeRetirement(trainingView, "Close");
        }

        private static object ConstructPlayerStatusPanel(string type, params object[] arguments) =>
            Activator.CreateInstance(typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club." + type),
                BindingFlags.NonPublic | BindingFlags.Instance, null, arguments, null);

        private static void ValidateRetiredPlayerCard(LegacyOpeningLeague league, DateTime day, object notice)
        {
            var canvas = new GameObject("Retired Player Card QA", typeof(Canvas));
            try
            {
                var roster = OpenPlayerCardFixture(canvas.transform);
                var detail = roster.GetComponentInChildren<LegacyOpeningPlayerDetail>(true);
                InvokeRetirement(roster, "ShowConfirmedRoster", league, "LTPL", day);
                InvokeRetirement(roster, "ShowRetiredMemberDetail", notice);
                Require(((Text)PlayerCardField(detail, "lineup")).text == "已退役" &&
                    !((GameObject)PlayerCardField(detail, "expiringSoon")).activeInHierarchy,
                    "A real retired member remains viewable through the archive without the active contract warning.");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }

        private static LegacyTeamInitView OpenPlayerCardFixture(Transform parent)
        {
            var roster = Object.Instantiate(Resources.Load<LegacyTeamInitView>("UI/Club/team_init"), parent, false);
            roster.gameObject.SetActive(true);
            if (!Application.isPlaying)
            {
                InvokeRetirement(roster, "Awake");
                InvokeRetirement(roster.GetComponentInChildren<LegacyOpeningPlayerDetail>(true), "Awake");
            }
            return roster;
        }

        private static void ShowPlayerCardFixture(LegacyTeamInitView roster, LegacyOpeningLeague league, DateTime day, int id)
        {
            InvokeRetirement(roster, "ShowConfirmedRoster", league, "LTPL", day);
            int index = Array.FindIndex(RetirementLineup(league), player => player.Id == id);
            Require(index >= 0, "The tested player must be part of the actual starting lineup.");
            var card = ((LegacyRosterCard[])PlayerCardField(roster, "members"))[index];
            ((Button)RetireProperty(card, "SelectionButton")).onClick.Invoke();
        }

        private static object PlayerCardField(object owner, string name) =>
            owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(owner);
    }
}
