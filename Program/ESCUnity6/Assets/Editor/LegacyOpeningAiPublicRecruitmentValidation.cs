using System;
using System.Collections;
using System.Linq;
using ESportsClub.Club;
using UnityEngine;

namespace ESportsClub.Editor
{
    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        public static void ValidateAiPublicRecruitment()
        {
            var league = CreateLeague();
            SettleControlledSeason(league, league.RegularFixtures, 12);
            DateTime open = league.NextSeasonStartDate;
            DateTime close = open.AddDays(30);
            var club = BuyAiReserveForBackfill(league, open, close);
            var market = RetireProperty(league, "Recruitment");
            var choiceType = market.GetType().GetNestedType("Choice", Internal);
            var choice = Activator.CreateInstance(choiceType, Internal, null, new object[] { 3, 0, 0, 0 }, null);
            object[] existing = Market(market, close);
            Require(existing.Length > 0, "The closing-day pool must have actual available special free agents.");
            int lastSequence = existing.Max(Sequence);

            InvokeRetirement(league, "BackfillAiTransferReserves", close);
            InvokeRetirement(league, "BackfillAiTransferReserves", close);
            var signing = Signings(league).Single(entry => (int)SaleField(entry, "clubId") == club.Id &&
                SaleField(entry, "source").ToString() == "PublicClosing");
            int signedId = (int)SaleField(signing, "memberId");
            int sequence = signedId - (int)InvokeRetirement(league, "RecruitedMemberId", 0);
            var picked = existing.Single(candidate => Sequence(candidate) == sequence);
            Require(Market(market, close).All(candidate => Sequence(candidate) != sequence) &&
                !(bool)InvokeRetirement(market, "TrySign", picked, close, choice),
                "The actual public signing must disappear immediately and reject the player's stale offer.");
            var hired = ((LegacyOpeningLeague.LeagueTeam)InvokeRetirement(league, "GetMatchTeam", club.Id)).Members.Single(item => item.Id == signedId);
            Require(hired.Contract.StartDate == close && (long)SaleField(signing, "price") > 0,
                "The same public player must join with an original dated contract and the recorded transfer value.");

            DateTime next = close.AddDays(1);
            var replacement = Market(market, next).FirstOrDefault(candidate => Sequence(candidate) > lastSequence);
            Require(replacement != null && (bool)InvokeRetirement(market, "TrySign", replacement, next, choice),
                "The next day's actual replenishment must produce another player the user can sign.");
            int userId = (int)InvokeRetirement(league, "RecruitedMemberId", Sequence(replacement));
            var (restored, savedDay) = Reload(league, next);
            var restoredMarket = RetireProperty(restored, "Recruitment");
            var restoredClub = (LegacyOpeningLeague.LeagueTeam)InvokeRetirement(restored, "GetMatchTeam", club.Id);
            var userMembers = ((IEnumerable)RetireProperty(restored, "AllPlayerMembers")).Cast<LegacyOpeningLeague.LeagueMember>().ToArray();
            Require(savedDay == next && restoredClub.Members.Count(member => member.Id == signedId) == 1 &&
                restoredClub.Members.Single(member => member.Id == signedId).Draft.PlayerIdentity.Nickname == hired.Draft.PlayerIdentity.Nickname &&
                userMembers.Any(member => member.Id == userId) && userMembers.All(member => member.Id != signedId) &&
                Market(restoredMarket, next).All(candidate => Sequence(candidate) != sequence && Sequence(candidate) != Sequence(replacement)),
                "Replay must reconstruct both identities, ownership and the consumed shared sequence across the next-day refill.");
            Require(Signings(restored).Length == Signings(league).Length,
                "The checkpoint must preserve each public signing exactly once.");
            Debug.Log($"Public AI closing signing and next-day player refill passed: AI member {signedId}, player member {userId}, {next:yyyy-MM-dd}.");
        }

        public static void ValidateAiDailyPublicRecruitment()
        {
            var league = CreateLeague();
            DateTime start = new DateTime(league.OpeningDate.Year, 5, 16);
            for (DateTime day = start; day < league.NextSeasonStartDate; day = day.AddDays(1))
            {
                var (team, baseline) = ((IEnumerable)InvokeRetirement(league, "DailyAiPublicClubs", day))
                    .Cast<(LegacyOpeningLeague.LeagueTeam, DateTime)>().FirstOrDefault();
                if (team == null || ((System.Random)InvokeRetirement(league, "AuctionRandom", day, team.Id ^ 0x563)).NextDouble() > .1)
                    continue;

                var market = RetireProperty(league, "Recruitment");
                var roster = team.Members.ToArray();
                int starterCount = 5;
                var offered = Market(market, day).Select(candidate => (Candidate: candidate, Draft: PublicDraft(candidate)))
                    .FirstOrDefault(item => roster.Take(starterCount).Any(member => member.Draft.Positions[0] == item.Draft.Positions[0]));
                if (offered.Candidate == null)
                    continue;
                int seat = Array.FindIndex(roster, 0, starterCount, member => member.Draft.Positions[0] == offered.Draft.Positions[0]);

                // Arrange one veteran at the bottom of the actual grade's starter pool. The monthly
                // decline and all candidate selection, registration and ownership still run normally.
                for (int index = 0; index < starterCount; index++)
                {
                    var draft = index == seat ? offered.Draft : roster[index].Draft;
                    if (index == seat)
                        draft = (LegacyStarterRoster.Starter)InvokeRetirement(draft, "WithTraining",
                            draft.Abilities.Select(ability => ability + 2f).ToArray(), draft.Endurance);
                    roster[index] = (LegacyOpeningLeague.LeagueMember)InvokeRetirement(roster[index], "WithDraft",
                        WithAnnualDecline(draft, index == seat ? 14f : 0f));
                }
                var current = ((LegacyOpeningLeague.LeagueMember)InvokeRetirement(league, "GetAiAgedMember", roster[seat], day.AddDays(1))).Draft;
                var initial = ((LegacyOpeningLeague.LeagueMember)InvokeRetirement(league, "GetAiAgedMember", roster[seat], baseline)).Draft;
                Require(initial.Abilities.Sum() - current.Abilities.Sum() > 0.95f * current.Abilities.Count,
                    "The daily fixture must trigger the original decline threshold through the real aging engine.");
                var expected = Market(market, day).Where(candidate => PublicDraft(candidate).Positions[0] == current.Positions[0])
                    .Select(candidate => (Candidate: candidate, Difference: PublicDraft(candidate).Abilities.Zip(current.Abilities,
                        (next, previous) => (next - previous) * previous).Sum()))
                    .OrderByDescending(item => item.Difference).First();
                int expectedId = (int)InvokeRetirement(league, "RecruitedMemberId", Sequence(expected.Candidate));
                var clubs = ((ValueTuple<LegacyOpeningLeague.LeagueTeam[], LegacyOpeningConfig>)
                    InvokeRetirement(league, "GetTransferRoster", team.Id)).Item1;
                clubs[Array.FindIndex(clubs, club => club.Id == team.Id)] = (LegacyOpeningLeague.LeagueTeam)
                    InvokeRetirement(team, "WithMembers", (object)roster);

                InvokeRetirement(league, "BackfillAiTransferReserves", day);
                InvokeRetirement(league, "BackfillAiTransferReserves", day);
                var hired = Signings(league).Single(entry => (int)SaleField(entry, "clubId") == team.Id &&
                    SaleField(entry, "source").ToString() == "PublicDaily");
                int signedId = (int)SaleField(hired, "memberId");
                bool removedFromPool = Market(market, day).All(candidate => Sequence(candidate) != Sequence(expected.Candidate));
                Require(signedId == expectedId && (int)SaleField(hired, "replacementId") == 0 &&
                    expected.Difference >= -5f && removedFromPool,
                    "The rotated AI team must hire its best same-position candidate once and remove it from the public market.");
                var (restored, restoredDay) = Reload(league, day);
                var archived = Signings(restored).Single(entry => (int)SaleField(entry, "memberId") == expectedId);
                Require(restoredDay == day && (int)SaleField(archived, "clubId") == team.Id &&
                    (long)SaleField(archived, "dayTicks") == day.Ticks &&
                    Market(RetireProperty(restored, "Recruitment"), day).All(candidate => Sequence(candidate) != Sequence(expected.Candidate)),
                    "The daily public signing must retain its original club, player and date and hide the candidate after reload.");
                Debug.Log($"Public AI daily strengthening passed on {day:yyyy-MM-dd}: team {team.Id}, player {expectedId}, actual aging, best eligible candidate and save.");
                return;
            }
            throw new InvalidOperationException("The daily public signing fixture did not reach a deterministic date and candidate.");
        }

        private static LegacyStarterRoster.Starter WithAnnualDecline(LegacyStarterRoster.Starter draft, float decline)
        {
            var development = draft.Development;
            var configured = Activator.CreateInstance(typeof(LegacyStarterRoster.Specialization), Internal, null, new object[]
            {
                development.Skills.ToArray(), development.Capacity, development.SkillCost, development.Styles.ToArray(),
                Enumerable.Repeat(decline, draft.Abilities.Count).ToArray()
            }, null);
            return (LegacyStarterRoster.Starter)InvokeRetirement(draft, "WithSpecialization", configured);
        }

        private static object[] Market(object market, DateTime day) =>
            ((IEnumerable)InvokeRetirement(market, "Market", day)).Cast<object>().ToArray();

        private static object[] Signings(LegacyOpeningLeague league) =>
            ((IEnumerable)InvokeRetirement(league, "CaptureAiFreeAgentSignings")).Cast<object>().ToArray();

        private static int Sequence(object candidate) => (int)candidate.GetType().GetField("Sequence", Internal).GetValue(candidate);

        private static LegacyStarterRoster.Starter PublicDraft(object candidate) =>
            (LegacyStarterRoster.Starter)candidate.GetType().GetField("Player", Internal).GetValue(candidate);
    }
}
