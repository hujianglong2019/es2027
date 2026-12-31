using System;
using System.Collections;
using System.Linq;
using ESportsClub.Club;
using UnityEngine;

namespace ESportsClub.Editor
{
    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        public static void ValidateAiRetirement()
        {
            var league = CreateLeague();
            var market = RetireProperty(league, "ContractMarket");
            DateTime opening = league.OpeningDate;
            InvokeRetirement(league, "EarnCupPoints", 1000);
            var listing = ((IEnumerable)InvokeRetirement(market, "Listings", opening)).Cast<object>()
                .First(item => ((string)InvokeRetirement(market, "TransferBlock", item, opening)).Length == 0);
            var seller = (LegacyOpeningLeague.LeagueTeam)listing.GetType().GetField("Seller", Internal).GetValue(listing);
            var player = (LegacyOpeningLeague.LeagueMember)listing.GetType().GetField("Player", Internal).GetValue(listing);
            Require((bool)InvokeRetirement(market, "TryBuy", listing, opening) &&
                GetDatedAiTeam(league, seller.Id, opening.AddDays(-1)).Members.Any(member => member.Id == player.Id) &&
                GetDatedAiTeam(league, seller.Id, opening).Members.All(member => member.Id != player.Id),
                "A roster transfer must be visible from its effective date.");

            SettleControlledRegularSeason(league, runnerUp: false);
            SettleControlledSeason(league, league.GetNextSeasonFixtures(league.NextSeasonStartDate), 1);
            DateTime springStart = league.WinterSeasonStartDate;
            var observer = league.Observer.Value;
            if (observer.EndDate < springStart.AddMonths(6))
            {
                var staff = RetireProperty(league, "StaffRecruitment");
                var offer = StaffRenewalChoice(staff, observer.Staff);
                DateTime renewal = observer.EndDate.Date.AddDays(-1);
                Require((bool)InvokeRetirement(staff, "TryRenew", observer.Staff.Id, offer.Salary, offer.Seasons,
                    offer.Penalty, renewal), "Keep the original scout in service for the 2018 retirement window: " +
                    InvokeRetirement(staff, "RenewalBlock", observer.Staff.Id, renewal));
                Debug.Log($"Scout renewed before expiry {observer.EndDate:yyyy-MM-dd} for the 2018 report.");
            }
            var springFixtures = league.GetSpring2018Fixtures(league.GetEnrolledLeagueId(springStart), springStart);
            var regularEnd = springFixtures[^1].Date.Date.AddDays(1);
            SettleControlledSeason(league, springFixtures, 1);
            for (DateTime day = springStart; day <= regularEnd; day = day.AddDays(1))
            {
                InvokeRetirement(league, "AdvanceRetirements", day);
                InvokeRetirement(league, "CheckAiRetirementRequests", day);
            }
            var foreignBefore = league.GetWorldTopDivisionStandings(212, regularEnd);
            var marked = AiRetirementJournal(league);
            Require(marked.Length > 0 && marked.All(item => RetirementField<long>(item, "retiredTicks") == 0),
                "At least one AI reserve must request retirement before the 2018 spring season's retirement window.");
            var (replayed, _) = Reload(league, regularEnd);
            Require(RetirementRowsMatch(marked, AiRetirementJournal(replayed)),
                "A pending AI retirement must survive save and load.");
            foreach (var item in marked)
            {
                int clubId = RetirementField<int>(item, "teamId");
                int memberId = RetirementField<int>(item, "memberId");
                var markedOn = new DateTime(RetirementField<long>(item, "markedTicks"));
                Require((bool)InvokeRetirement(replayed, "IsAiPendingRetirement", memberId, markedOn) &&
                    !(bool)InvokeRetirement(replayed, "IsAiPendingRetirement", memberId, markedOn.AddDays(-1)) &&
                    GetDatedAiTeam(replayed, clubId, regularEnd).Members.Skip(5).Any(member => member.Id == memberId),
                    "The original request excludes a reserve from transfers while keeping the registration until season close.");
            }

            var (scouting, _) = Reload(replayed, regularEnd);
            DateTime stop = regularEnd.AddDays(15);
            AdvanceAiRetirementCalendar(league, regularEnd, stop);
            AdvanceAiRetirementCalendar(replayed, regularEnd, stop);
            var final = AiRetirementJournal(league);
            var settled = final.Where(item => RetirementField<long>(item, "retiredTicks") > 0).ToArray();
            Require(settled.Length > 0 && RetirementRowsMatch(final, AiRetirementJournal(replayed)),
                "The pending registrations must settle identically with or without an intervening reload.");
            VerifyRetiringScoutTarget(scouting, regularEnd, settled);
            int overseas = settled.Count(item =>
                ((LegacyOpeningConfig)InvokeRetirement(league, "GetTransferSellerConfig", RetirementField<int>(item, "teamId"))).Division != "CN");
            Require(overseas > 0, "The season exercise must settle a real overseas AI retirement.");

            var (reloaded, _) = Reload(league, stop);
            Require(RetirementRowsMatch(final, AiRetirementJournal(reloaded)),
                "The committed AI retirement journal must round-trip.");
            foreach (var item in settled)
            {
                int clubId = RetirementField<int>(item, "teamId");
                int outgoingId = RetirementField<int>(item, "memberId");
                int replacementId = RetirementField<int>(item, "replacementId");
                DateTime effective = new(RetirementField<long>(item, "retiredTicks"));
                var before = GetDatedAiTeam(reloaded, clubId, effective.AddDays(-1)).Members;
                var after = GetDatedAiTeam(reloaded, clubId, effective).Members;
                var outgoing = before.Single(member => member.Id == outgoingId);
                var replacement = after.Single(member => member.Id == replacementId);
                Require(after.Count == before.Count && !after.Any(member => member.Id == outgoingId) &&
                    before.Take(5).SequenceEqual(after.Take(5)) && replacement.Draft.TemplateId == outgoing.Draft.TemplateId &&
                    replacement.Contract.StartDate == effective && replacement.Contract.MonthlySalary > 0,
                    "A dated AI retirement keeps the original starting five and adds a contracted recruit from the same template.");
                var actual = GetDatedAiTeam(league, clubId, effective).Members.Single(member => member.Id == replacementId);
                Require(actual.Draft.PlayerIdentity.Nickname == replacement.Draft.PlayerIdentity.Nickname &&
                    actual.Draft.PlayerIdentity.BirthDate == replacement.Draft.PlayerIdentity.BirthDate &&
                    actual.Draft.Abilities.SequenceEqual(replacement.Draft.Abilities),
                    "Replaying a retirement must generate the same recruit.");
            }
            var previousResults = ((IEnumerable)InvokeRetirement(league, "CaptureAiResults", regularEnd)).Cast<object>();
            var readResults = ((IEnumerable)InvokeRetirement(reloaded, "CaptureAiResults", regularEnd)).Cast<object>();
            Require(RetirementRowsMatch(previousResults.ToArray(), readResults.ToArray()),
                "Completed AI substitutions must leave historical schedules and scores intact.");
            var foreignReloaded = reloaded.GetWorldTopDivisionStandings(212, regularEnd);
            Require(foreignBefore.SettledMatches == foreignReloaded.SettledMatches &&
                foreignBefore.Rows.Select(row => (row.TeamId, row.Wins)).SequenceEqual(
                    foreignReloaded.Rows.Select(row => (row.TeamId, row.Wins))),
                "Overseas roster replacement must preserve the previous season's standings.");
            Debug.Log($"AI retirement validation passed with {marked.Length} requests and {settled.Length} replacements, including {overseas} overseas.");
        }

        private static void VerifyRetiringScoutTarget(LegacyOpeningLeague league, DateTime from, object[] settled)
        {
            DateTime today = from;
            foreach (var leaving in settled.OrderBy(item => RetirementField<long>(item, "retiredTicks")))
            {
                DateTime retired = new(RetirementField<long>(leaving, "retiredTicks"));
                DateTime dispatched = retired.AddDays(-1);
                if (dispatched < from) continue;
                if (today < dispatched) AdvanceAiRetirementCalendar(league, today, dispatched);
                today = dispatched;
                int observer = (int)InvokeRetirement(league, "DefaultObserverId", today);
                Require(InvokeRetirement(league, "ObserverOn", observer, today) != null,
                    $"A scout must still be on duty on {today:yyyy-MM-dd}.");
                int id = RetirementField<int>(leaving, "memberId");
                int replacement = RetirementField<int>(leaving, "replacementId");
                var scouting = RetireProperty(league, "Scouting");
                if (!(bool)InvokeRetirement(scouting, "InvestigateRival", id, today, observer))
                    continue;
                var (reading, savedOn) = Reload(league, today);
                Require(savedOn == today && (int)InvokeRetirement(RetireProperty(reading, "Scouting"), "ActiveCountFor",
                    today, observer) == 1, "A pending retirement must not silently discard today's assignment.");
                AdvanceAiRetirementCalendar(reading, today, retired);
                VerifyReleased(reading);
                VerifyReleased(Reload(reading, retired).Item1);
                Debug.Log($"Scouting slot released on AI retirement {retired:yyyy-MM-dd} after a pending report reload.");
                return;

                void VerifyReleased(LegacyOpeningLeague state)
                {
                    var desk = RetireProperty(state, "Scouting");
                    var tasks = ((IEnumerable)InvokeRetirement(desk, "Capture")).Cast<object>();
                    Require((int)InvokeRetirement(desk, "ActiveCountFor", retired, observer) == 0 &&
                        !tasks.Any(item => RetirementField<int>(item, "memberId") == id ||
                            RetirementField<int>(item, "memberId") == replacement) &&
                        InvokeRetirement(desk, "TaskRival", id, retired) == null &&
                        !(bool)InvokeRetirement(desk, "InvestigateRival", id, retired, observer),
                        "Release the scout, keep the replacement unknown and do not accept the former player's ID.");
                }
            }
            throw new InvalidOperationException($"No retiring member could be investigated among {settled.Length} replacements.");
        }

        private static void AdvanceAiRetirementCalendar(LegacyOpeningLeague league, DateTime from, DateTime to)
        {
            league.AdvanceAiMatchesThrough(to);
            for (DateTime day = from.AddDays(1); day <= to; day = day.AddDays(1))
            {
                InvokeRetirement(league, "AdvanceRetirements", day);
                InvokeRetirement(league, "CheckAiRetirementRequests", day);
            }
        }

        private static object[] AiRetirementJournal(LegacyOpeningLeague league) =>
            ((IEnumerable)InvokeRetirement(league, "CaptureAiRetirements")).Cast<object>().ToArray();

        private static bool RetirementRowsMatch(object[] first, object[] second) =>
            first.Select(JsonUtility.ToJson).SequenceEqual(second.Select(JsonUtility.ToJson));

        private static T RetirementField<T>(object value, string key) => (T)value.GetType().GetField(key).GetValue(value);

        private static LegacyOpeningLeague.LeagueTeam GetDatedAiTeam(LegacyOpeningLeague league, int clubId, DateTime day)
        {
            var current = (LegacyOpeningLeague.LeagueTeam)InvokeRetirement(league, "GetMatchTeam", clubId);
            return (LegacyOpeningLeague.LeagueTeam)InvokeRetirement(league, "GetAiRosterOn", current, day);
        }
    }
}
