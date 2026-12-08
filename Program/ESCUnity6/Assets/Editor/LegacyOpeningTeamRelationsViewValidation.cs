using System;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Activity = ESportsClub.Club.LegacyOpeningCoachOptions.TeamActivity;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningTeamRelationsViewValidation
    {
        [MenuItem("Tools/ESports Club/Validate Team Relations View")]
        public static void Run() => LegacyOpeningRegularSeasonValidation.ValidateTeamRelationsView();
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static void ValidateTeamRelationsView()
        {
            var league = CreateLeague();
            var model = ReadRegionalCup(league, "TeamRelations");
            var roster = RegionalCupItems(ReadRegionalCup(league, "AllPlayerMembers")).Cast<Member>().ToArray();
            var activities = RegionalCupItems(ReadRegionalCup(model, "Activities")).Cast<Activity>().ToArray();
            var canvas = new GameObject("Team Relations Test", typeof(RectTransform), typeof(Canvas));
            try
            {
                int changed = 0;
                object view = null;
                var type = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningTeamRelationsView", true);
                view = Activator.CreateInstance(type, BindingFlags.Instance | BindingFlags.NonPublic, null,
                    new object[] { canvas.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),
                        (Action)(() => changed++), (Action)(() => InvokeRegionalCup(view, "Close")) }, null);

                Button ButtonNamed(string name) => canvas.GetComponentsInChildren<Button>()
                    .Single(button => button.name == name);
                Text LabelNamed(string name) => canvas.GetComponentsInChildren<Text>().Single(label => label.name == name);
                void Click(string name)
                {
                    var button = ButtonNamed(name);
                    Require(button.IsInteractable(), $"Team relations button {name} must be available.");
                    button.onClick.Invoke();
                }

                DateTime day = league.OpeningDate;
                InvokeRegionalCup(view, "Show", league, day);
                Require((bool)ReadRegionalCup(view, "IsOpen") &&
                    canvas.GetComponentsInChildren<Text>().Count(text => text.name.StartsWith("Team Relation Pair ", StringComparison.Ordinal)) == roster.Length - 1,
                    "The relation screen must present the current roster's real teammate pairs.");
                Click("Team Relation Member 1");
                string selected = LabelNamed("Selected Relation Member").text;
                Require(selected == roster[1].Draft.PlayerIdentity.Nickname &&
                    LabelNamed("Selected Relation Status").text.Contains("士气") &&
                    LabelNamed("Selected Relation Status").text.Contains("情绪"),
                    "Clicking a different player must refresh the actual morale and emotion display.");
                Click("Show Team Activities");
                int activityIndex = Array.FindIndex(activities, activity => activity.Id == 6);
                Require(activityIndex >= 0, "Original unrestricted activity 6 must be offered.");
                for (int page = 0; page < activityIndex / 6; page++)
                    Click("Next Team Activities");
                Click($"Team Activity {activityIndex % 6}");
                string title = LabelNamed("Selected Team Activity").text;
                string terms = LabelNamed("Team Activity Terms").text;
                Require(title.Length > 0 && !title.StartsWith("STRINGS.", StringComparison.Ordinal) &&
                    terms.Contains("$3,000") && terms.Contains("$0") && terms.Contains("7 天") &&
                    !ButtonNamed("Start Team Activity").IsInteractable(),
                    "Show the original label, configured cost and duration, with confirmation blocked before selecting members.");

                Click("Team Activity Member 0");
                Click("Team Activity Member 1");
                Click("Team Activity Member 0");
                Require(!ButtonNamed("Start Team Activity").IsInteractable(),
                    "Reselecting the organizer must clear their previously chosen participants.");
                Click("Team Activity Member 0");
                Click("Team Activity Member 1");
                long balance = league.Balance;
                Click("Start Team Activity");
                string active = LabelNamed("Active Team Activity 0").text;
                Require(changed == 1 && league.Balance == balance && active.Contains(title) &&
                    active.Contains(roster[0].Draft.PlayerIdentity.Nickname) &&
                    active.Contains(roster[1].Draft.PlayerIdentity.Nickname) && active.Contains("剩余 7 天"),
                    "The confirmed activity must be created through the model, with its real order and dates shown.");

                Click("Show Team Relations");
                Require(LabelNamed("Selected Relation Status").text.Contains("团建中"),
                    "The selected participating player must also be marked busy in the relation view.");
                Click("Show Team Activities");
                var busy = ButtonNamed("Team Activity Member 0");
                Require(!busy.IsInteractable() && !ButtonNamed("Team Activity Member 1").IsInteractable() &&
                    busy.GetComponentInChildren<Text>().text.Contains("正在参加另一项团建"),
                    "Players already in an active plan cannot be picked for another activity.");

                var finish = day.AddDays(activities[activityIndex].Days);
                InvokeRegionalCup(model, "AdvanceThrough", finish);
                InvokeRegionalCup(view, "Show", league, finish);
                Click("Show Active Team Activities");
                Require(LabelNamed("Active Team Activity Summary").text == "暂无进行中的团建",
                    "The activity screen must stop displaying a project after the real model settles it.");
                Click("Show Team Activities");
                int mediation = Array.FindIndex(activities, activity => activity.Id == 101);
                Require(mediation >= 0, "The original mediation activity must be available to inspect.");
                for (int page = 0; page < mediation / 6; page++)
                    Click("Next Team Activities");
                Click($"Team Activity {mediation % 6}");
                Click("Team Activity Member 0");
                Require(Enumerable.Range(1, roster.Length - 1).All(index =>
                    !ButtonNamed($"Team Activity Member {index}").IsInteractable()) &&
                    !ButtonNamed("Start Team Activity").IsInteractable(),
                    "Mediation cannot invent an eligible teammate when none have a waiting concern.");
                Click("Close Team Relations");
                Require(!(bool)ReadRegionalCup(view, "IsOpen"), "Return must close the relationship overlay.");
                Debug.Log("Team relations view validated: live roster, original activity, selection and restrictions, active project and completion.");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }
    }
}
