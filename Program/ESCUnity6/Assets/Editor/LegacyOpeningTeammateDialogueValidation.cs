using System;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEditor;
using UnityEngine;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningTeammateDialogueValidation
    {
        [MenuItem("Tools/ESports Club/Validate Teammate Requests")]
        public static void Run() => LegacyOpeningRegularSeasonValidation.ValidateTeammateRequests();
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static void ValidateTeammateRequests()
        {
            var league = CreateLeague();
            var roster = RetirementLineup(league);
            var requester = roster[^1];
            var market = ReadRegionalCup(league, "ContractMarket");
            var claimList = typeof(LegacyOpeningLeague.LeagueMember).GetField(nameof(requester.TeamClaims));
            var departing = roster.Take(roster.Length - 1).First(member =>
            {
                int claim = 100005 + (int)Enum.Parse<LegacyOpeningMobaMatchInput.Position>(member.Draft.Positions[0]);
                // Keep the genuine roster and original Lua requirements, with a controlled signed clause.
                claimList.SetValue(requester, new[] { claim });
                return RegionalCupItems(InvokeRegionalCup(market, "ListingWarnings", member)).Length == 1;
            });

            var state = ReadRegionalCup(league, "TeamRelations");
            DateTime intact = league.OpeningDate.AddDays(1);
            InvokeRegionalCup(state, "AdvanceThrough", intact);
            Require(TeammateRequests(state, requester.Id).Length == 0, "A fulfilled clause must not produce a complaint.");
            DateTime delivery = intact.AddDays(1);
            Require((bool)InvokeRegionalCup(league, "RemoveRegisteredPlayer", departing, delivery),
                "The fixture must remove the qualifying teammate from the real lineup.");
            InvokeRegionalCup(state, "AdvanceThrough", delivery);
            InvokeRegionalCup(state, "AdvanceThrough", delivery);
            var request = TeammateRequests(state, requester.Id).Single();
            Require((DateTime)DialogueField(request, "Day") == delivery, "Exactly one complaint is due on the day the requirement fails.");

            object Restore(object source, DateTime date)
            {
                var model = Activator.CreateInstance(source.GetType(), Internal, null,
                    new object[] { league, (int)DialogueField(source, "seed") }, null);
                var saved = InvokeRegionalCup(source, "Capture");
                InvokeRegionalCup(model, "Restore", saved, date);
                return model;
            }

            var observing = Restore(state, delivery);
            var restored = TeammateRequests(observing, requester.Id).Single();
            Require((bool)InvokeRegionalCup(observing, "TryAnswerTeammate", restored, 0) &&
                !(bool)InvokeRegionalCup(observing, "TryAnswerTeammate", restored, 0) &&
                (bool)InvokeRegionalCup(observing, "HasWaitingEmotion", requester.Id),
                "A replacement promise must enter observation once and enable mediation.");

            var unresolved = Restore(observing, delivery);
            InvokeRegionalCup(unresolved, "AdvanceThrough", delivery.AddDays(59));
            Require(MoodNotices(unresolved, requester.Id).Length == 0, "The replacement promise must last all sixty days.");
            InvokeRegionalCup(unresolved, "AdvanceThrough", delivery.AddDays(60));
            Require(DialogueField(MoodNotices(unresolved, requester.Id).Single(), "change").ToString() == "BrokenPromise",
                "The unresolved replacement promise must expire into a distinct anger notice.");

            DateTime recruitment = delivery.AddDays(1);
            InvokeRegionalCup(league, "RegisterPlayerRecruit", departing);
            InvokeRegionalCup(observing, "AdvanceThrough", recruitment);
            observing = Restore(observing, recruitment);
            Require(!(bool)InvokeRegionalCup(observing, "HasDiscontent", requester.Id) &&
                DialogueField(MoodNotices(observing, requester.Id).Single(), "change").ToString() == "Relieved",
                "Restoring a qualifying teammate must clear the promise and preserve the relief dialogue.");
            InvokeRegionalCup(league, "RemoveRegisteredPlayer", departing, recruitment.AddDays(1));
            InvokeRegionalCup(observing, "AdvanceThrough", recruitment.AddDays(1));
            Require(TeammateRequests(observing, requester.Id).Length == 0, "The original relief cooldown must prevent repeated requests.");
            Debug.Log("Teammate requests validated: unmet clause, one notice, replacement promise, expiry, relief and save replay.");
        }

        private static object[] TeammateRequests(object model, int memberId) =>
            RegionalCupItems(ReadRegionalCup(model, "PlayerDialogues")).Where(item =>
                DialogueField(item, "Kind").ToString() == "Teammate" &&
                ((LegacyOpeningLeague.LeagueMember)DialogueField(item, "Member")).Id == memberId).ToArray();
    }
}
