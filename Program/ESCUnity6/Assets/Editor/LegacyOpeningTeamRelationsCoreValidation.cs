using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Club;
using UnityEditor;
using UnityEngine;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningTeamRelationsCoreValidation
    {
        [MenuItem("Tools/ESports Club/Validate Team Building Rules")]
        public static void Run() => LegacyOpeningRegularSeasonValidation.ValidateTeamBuildingRules();
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static void ValidateTeamBuildingRules()
        {
            var league = CreateLeague();
            league.Settings.SetEmailAutoConfirmed(Email.TeamBuildResult_Character, false);
            var relations = ReadRegionalCup(league, "TeamRelations");
            var members = TrainingMembers(league);
            DateTime day = league.OpeningDate;
            var activities = ((IEnumerable<LegacyOpeningCoachOptions.TeamActivity>)ReadRegionalCup(relations, "Activities")).ToArray();
            Require(activities.Take(4).Select(activity => activity.Id).SequenceEqual(new[] { 1, 6, 101, 201 }) &&
                activities.First(activity => activity.Id == 6) is { Days: 7, Effect: 1, Risk: 1, Cost: 3000 } &&
                activities.First(activity => activity.Id == 201) is { Days: 3, Cost: 0 },
                "Team building must use the original default order, time, risk, effect and coach unlocks.");
            var morale = EligiblePair(relations, members, 201);
            var normal = members.Where(member => !morale.Contains(member.Id)).Take(2).Select(member => member.Id).ToArray();
            int[] repeated = { normal[0], normal[0] };
            Require((string)InvokeRegionalCup(relations, "StartBlock", 6, repeated, day) != "" &&
                (string)InvokeRegionalCup(relations, "StartBlock", 101, morale, day) != "",
                "The original controls require distinct club players and an actual wait-and-see emotion.");
            float distance = (float)InvokeRegionalCup(relations, "RelationValue", normal[0], normal[1]);
            Require(distance == members.Single(member => member.Id == normal[0]).Relations[normal[1]] &&
                morale.All(id => (float)InvokeRegionalCup(relations, "GetMoraleAdjustment", id) == 0f),
                "The default team starts with original pair distances and zero extra morale.");
            long cash = league.Balance;
            Require((bool)InvokeRegionalCup(relations, "TryStart", 6, normal, day) &&
                (bool)InvokeRegionalCup(relations, "TryStart", 201, morale, day) &&
                !(bool)InvokeRegionalCup(relations, "TryStart", 201, morale, day) &&
                league.Balance == cash &&
                RegionalCupItems(ReadRegionalCup(relations, "ActivePlans")).Count() == 2,
                "The original confirmation adds parallel plans for disjoint players and does not debit the configured display cost.");

            DateTime beforeReports = day.AddDays(2);
            InvokeRegionalCup(relations, "AdvanceThrough", beforeReports);
            Require(!RegionalCupItems(InvokeRegionalCup(relations, "Visible", beforeReports)).Any(),
                "The calendar must not settle either plan before its original duration.");
            var (loadedLeague, checkpoint) = Reload(league, beforeReports);
            Require(checkpoint == beforeReports, "The active plans must save on the exact club calendar day.");
            var loaded = ReadRegionalCup(loadedLeague, "TeamRelations");
            Require(RegionalCupItems(ReadRegionalCup(loaded, "ActivePlans")).Count() == 2 &&
                (bool)InvokeRegionalCup(loaded, "IsBusy", normal[1]),
                "A normal club checkpoint must preserve scheduled activities, participants and their busy status.");
            loadedLeague.Settings.SetEmailAutoConfirmed(Email.TeamBuildResult_Character, false);

            DateTime moraleDate = day.AddDays(3);
            foreach (var state in new[] { relations, loaded })
            {
                InvokeRegionalCup(state, "AdvanceThrough", moraleDate);
                var report = TeamReport(state, moraleDate, 201);
                bool success = (bool)ReadRegionalCup(report, "Success");
                Require((bool)ReadRegionalCup(report, "IsAcknowledged") &&
                    !(bool)ReadRegionalCup(state, "HasPending") &&
                    morale.All(id => (float)InvokeRegionalCup(state, "GetMoraleAdjustment", id) == (success ? 2f : -2f)),
                    "Morale activities must follow the original base changes and default auto-confirmed secretary mail.");
            }

            DateTime normalDate = day.AddDays(7);
            foreach (var state in new[] { relations, loaded })
            {
                InvokeRegionalCup(state, "AdvanceThrough", normalDate);
                InvokeRegionalCup(state, "AdvanceThrough", normalDate);
                var report = TeamReport(state, normalDate, 6);
                bool success = (bool)ReadRegionalCup(report, "Success");
                float expected = Math.Clamp(distance + (success ? -12f : 12f), 0f, 75f);
                Require((float)InvokeRegionalCup(state, "RelationValue", normal[0], normal[1]) == expected &&
                    (float)InvokeRegionalCup(state, "RelationValue", normal[1], normal[0]) == expected &&
                    !RegionalCupItems(ReadRegionalCup(state, "ActivePlans")).Any() && (bool)ReadRegionalCup(state, "HasPending") &&
                    (int)ReadRegionalCup(state, "UnreadCount") == 1,
                    "Each affected pair must receive the exact double adjustment while a manual-confirmation report holds the calendar.");
                InvokeRegionalCup(state, "MarkRead", report);
                Require((int)ReadRegionalCup(state, "UnreadCount") == 0 &&
                    (bool)ReadRegionalCup(state, "HasPending") &&
                    (bool)InvokeRegionalCup(state, "TryAcknowledge", report) &&
                    !(bool)InvokeRegionalCup(state, "TryAcknowledge", report),
                    "Reading and responding to the secretary are separate and idempotent.");
            }
            var (archived, _) = Reload(loadedLeague, normalDate);
            var archive = ReadRegionalCup(archived, "TeamRelations");
            Require((bool)ReadRegionalCup(TeamReport(archive, normalDate, 6), "IsAcknowledged") &&
                !(bool)ReadRegionalCup(archive, "HasPending") &&
                (float)InvokeRegionalCup(archive, "RelationValue", normal[0], normal[1]) ==
                (float)InvokeRegionalCup(relations, "RelationValue", normal[0], normal[1]),
                "The completed relation and secretary acknowledgement must both survive reload.");

            VerifyTeamMediationFromWaitingConcern();
            Debug.Log("Team building rules validated: default/coach activities, concurrent plans, original pair and morale changes, reports, no configured-cost debit and career checkpoints.");
        }

        private static void VerifyTeamMediationFromWaitingConcern()
        {
            var league = CreateLeague();
            var relations = ReadRegionalCup(league, "TeamRelations");
            DateTime day = league.OpeningDate;
            var members = TrainingMembers(league);
            var organizer = members[0];
            var target = members.Skip(1).First(member => (int)InvokeRegionalCup(relations, "GetRelation", organizer.Id, member.Id) >= 0);
            object saved = InvokeRegionalCup(relations, "Capture");
            string json = "{\"throughTicks\":" + day.Ticks + ",\"nextId\":1,\"players\":[{\"memberId\":" + target.Id +
                ",\"emotion\":1,\"concern\":1,\"waitingUntilTicks\":" + day.AddDays(60).Ticks + ",\"salaryDemand\":10000}]}";
            InvokeRegionalCup(relations, "Restore", JsonUtility.FromJson(json, saved.GetType()), day);
            int[] group = { organizer.Id, target.Id };
            Require((bool)InvokeRegionalCup(relations, "HasWaitingEmotion", target.Id) &&
                (bool)InvokeRegionalCup(relations, "TryStart", 101, group, day),
                "An archived salary grievance in observation must be a valid target for the original mediation activity.");
            InvokeRegionalCup(relations, "AdvanceThrough", day.AddDays(1));
            var report = TeamReport(relations, day.AddDays(1), 101);
            bool success = (bool)ReadRegionalCup(report, "Success");
            object change = ReadRegionalCup(report, "Mediation");
            bool great = (bool)ReadRegionalCup(change, "GreatSuccess");
            Require(great ? !(bool)InvokeRegionalCup(relations, "HasDiscontent", target.Id) :
                (bool)InvokeRegionalCup(relations, "HasDiscontent", target.Id) &&
                (success ? (int)ReadRegionalCup(change, "SalaryReduced") == 1000 : (bool)ReadRegionalCup(change, "MadeAngry")),
                "A real stored observation must follow the configured mediation result: relief, lower demand, or anger.");
        }

        private static int[] EligiblePair(object relations, Member[] members, int activity)
        {
            foreach (var first in members)
                foreach (var second in members.Where(member => member.Id != first.Id))
                    if ((string)InvokeRegionalCup(relations, "ParticipantBlock", activity, second.Id, false, first.Id) == "")
                        return new[] { first.Id, second.Id };
            throw new InvalidOperationException("The original club has no eligible team building pair.");
        }

        private static object TeamReport(object relations, DateTime day, int activityId) =>
            RegionalCupItems(InvokeRegionalCup(relations, "Visible", day)).Single(report =>
                (int)ReadRegionalCup(ReadRegionalCup(report, "Activity"), "Id") == activityId);
    }
}
