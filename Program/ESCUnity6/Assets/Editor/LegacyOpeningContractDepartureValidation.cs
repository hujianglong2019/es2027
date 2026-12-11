using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEngine;

namespace ESportsClub.Editor
{
    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        public static void ValidateContractDeparture()
        {
            var league = CreateLeague();
            SettleControlledRegularSeason(league, runnerUp: false);
            SettleControlledSeason(league, league.GetNextSeasonFixtures(league.NextSeasonStartDate), 1);
            var starters = RetirementLineup(league);
            var expiration = starters[0].Contract.EndDate.Date;
            Require(starters.All(member => member.Contract.EndDate.Date == expiration),
                "The controlled opening starters must share the configured default expiry.");
            league.AdvanceAiMatchesThrough(expiration);
            InvokeRetirement(league, "ProcessContractDepartures", expiration.AddDays(-1));
            Require(RetirementLineup(league).Length == 5 && !RetirementNotices(league).Any(),
                "The active contracts must survive the day before expiry.");

            InvokeRetirement(league, "ProcessContractDepartures", expiration);
            InvokeRetirement(league, "ProcessContractDepartures", expiration);
            Require(RetirementLineup(league).Length == 0 && RetirementNotices(league).Length == 5 &&
                (bool)RetireProperty(league, "HasPendingContractDeparture") && (long)RetireProperty(league, "MonthlyPayroll") <
                    starters.Sum(member => member.Contract.MonthlySalary),
                "Five simultaneous expirations must clear the lineup and wages once, with mandatory departure mail.");
            var (restored, day) = Reload(league, expiration);
            Require(day == expiration && RetirementLineup(restored).Length == 0 && RetirementNotices(restored).Length == 5 &&
                (bool)RetireProperty(restored, "NeedsStartingPlayers"),
                "An empty lineup and its five departure notices must restore on the expiry day.");

            var market = RetireProperty(restored, "Recruitment");
            var choiceType = market.GetType().GetNestedType("Choice", BindingFlags.NonPublic);
            var choice = Activator.CreateInstance(choiceType, Internal, null, new object[] { 3, 3, 0, 0 }, null);
            var offers = ((IEnumerable)InvokeRetirement(market, "Market", expiration)).Cast<object>().ToArray();
            foreach (var offer in offers)
            {
                Require((bool)InvokeRetirement(market, "TrySign", offer, expiration, choice),
                    "The original free-agent market must refill the vacant starting registration.");
            }
            foreach (var notice in RetirementNotices(restored))
                notice.GetType().GetField("Read", Internal).SetValue(notice, true);
            var expected = RetirementLineup(restored).Select(member => member.Id).ToArray();
            var (replenished, _) = Reload(restored, expiration);
            Require(expected.Length == 5 && RetirementLineup(replenished).Select(member => member.Id).SequenceEqual(expected) &&
                !(bool)RetireProperty(replenished, "HasPendingContractDeparture") &&
                RetirementNotices(replenished).Length == 5,
                "Departure confirmations and the replacement lineup must persist when the five new members sign the same day.");
            ValidateRenewalSurvivesExpiration(replenished);
            Debug.Log($"Player contract departure validation passed for five expirations on {expiration:yyyy-MM-dd}.");
        }

        private static object[] RetirementNotices(LegacyOpeningLeague league) =>
            ((IEnumerable)RetireProperty(league, "ContractDepartures")).Cast<object>().ToArray();

        private static void ValidateRenewalSurvivesExpiration(LegacyOpeningLeague league)
        {
            var market = RetireProperty(league, "ContractMarket");
            foreach (var member in RetirementLineup(league))
            {
                var end = member.Contract.EndDate.Date;
                var methods = market.GetType();
                var block = methods.GetMethod("RenewalBlock", Internal, null,
                    new[] { typeof(LegacyOpeningLeague.LeagueMember), typeof(DateTime) }, null);
                if (((string)block.Invoke(market, new object[] { member, end })).Length != 0)
                    continue;
                var type = RetireProperty(league, "Recruitment").GetType().GetNestedType("Choice", BindingFlags.NonPublic);
                var choice = Activator.CreateInstance(type, Internal, null, new object[] { 3, 3, 0, 0 }, null);
                var renew = methods.GetMethod("TryRenew", Internal, null,
                    new[] { typeof(LegacyOpeningLeague.LeagueMember), typeof(DateTime), type, typeof(bool) }, null);
                if (!(bool)renew.Invoke(market, new object[] { member, end, choice, true }))
                    continue;
                InvokeRetirement(league, "ProcessContractDepartures", end);
                Require(RetirementLineup(league).Any(active => active.Id == member.Id),
                    "A signed renewal must keep the player registered on the old contract's last day.");
                return;
            }
            throw new InvalidOperationException("The controlled roster must include one player eligible for renewal.");
        }
    }
}
