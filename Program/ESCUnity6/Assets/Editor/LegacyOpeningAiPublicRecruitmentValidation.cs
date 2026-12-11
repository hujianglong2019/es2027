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
            ValidateAiPublicClosingSigning(legacyClosing: false);
            ValidateAiPublicClosingSigning(legacyClosing: true);
            ValidatePublicPoolGradesAndExpiry();
        }

        private static void ValidateAiPublicClosingSigning(bool legacyClosing)
        {
            var league = CreateLeague();
            SettleControlledSeason(league, league.RegularFixtures, 12);
            DateTime open = league.NextSeasonStartDate;
            DateTime close = open.AddDays(30);
            var club = BuyAiReserveForBackfill(league, open, close);
            if (legacyClosing)
                InvokeRetirement(league, "RestoreAiPublicMarketPhases", 0L, close);
            var market = RetireProperty(league, "Recruitment");
            var choiceType = market.GetType().GetNestedType("Choice", Internal);
            var choice = Activator.CreateInstance(choiceType, Internal, null, new object[] { 3, 0, 0, 0 }, null);
            int grade = (int)InvokeRetirement(league, "PublicMarketGrade", close);
            object[] existing = AiMorningMarket(market, close, grade);
            Require(existing.Length > 0, "The closing-day pool must have actual available special free agents.");
            int lastSequence = existing.Max(Sequence);

            InvokeRetirement(league, "BackfillAiTransferReserves", close);
            InvokeRetirement(league, "BackfillAiTransferReserves", close);
            var signing = Signings(league).Single(entry => (int)SaleField(entry, "clubId") == club.Id &&
                SaleField(entry, "source").ToString() == "PublicClosing");
            int signedId = (int)SaleField(signing, "memberId");
            Require((int)SaleField(signing, "poolGrade") == (legacyClosing ? 0 : grade) &&
                (legacyClosing || (long)SaleField(signing, "freeSinceTicks") < close.Ticks),
                "The closing AI must consume a candidate that was already available before the same-day refill.");
            int sequence = signedId - (int)InvokeRetirement(league, "RecruitedMemberId", 0);
            var picked = existing.Single(candidate => Sequence(candidate) == sequence);
            Require(Market(market, close).All(candidate => Sequence(candidate) != sequence) &&
                !(bool)InvokeRetirement(market, "TrySign", picked, close, choice),
                "The actual public signing must disappear immediately and reject the player's stale offer.");
            var hired = ((LegacyOpeningLeague.LeagueTeam)InvokeRetirement(league, "GetMatchTeam", club.Id)).Members.Single(item => item.Id == signedId);
            Require(hired.Contract.StartDate == close && (long)SaleField(signing, "price") > 0,
                "The same public player must join with an original dated contract and the recorded transfer value.");

            DateTime signingDay = legacyClosing ? close.AddDays(1) : close;
            if (legacyClosing)
            {
                Require(Market(market, close).All(candidate => Sequence(candidate) <= lastSequence),
                    "The old market must keep its previous delayed refill until the recorded phase cutover.");
                // Read an old-schema save before its first new day, omitting the phase marker.
                league = ReloadWithoutMarketPhases(league, close);
                market = RetireProperty(league, "Recruitment");
                Require((long)InvokeRetirement(league, "CaptureAiPublicMarketPhases") == signingDay.Ticks &&
                    Market(market, close).All(candidate => Sequence(candidate) <= lastSequence),
                    "A checkpoint without the marker must resume the old same-day pool and schedule the next day for the new order.");
                InvokeRetirement(league, "BackfillAiTransferReserves", signingDay);
            }
            var replacement = Market(market, signingDay).FirstOrDefault(candidate => Sequence(candidate) > lastSequence);
            Require(replacement != null && (bool)InvokeRetirement(market, "TrySign", replacement, signingDay, choice),
                "The actual post-AI refill must make the next generated candidate available to the player that day.");
            int userId = (int)InvokeRetirement(league, "RecruitedMemberId", Sequence(replacement));
            var (restored, savedDay) = Reload(league, signingDay);
            var restoredMarket = RetireProperty(restored, "Recruitment");
            var restoredClub = (LegacyOpeningLeague.LeagueTeam)InvokeRetirement(restored, "GetMatchTeam", club.Id);
            var userMembers = ((IEnumerable)RetireProperty(restored, "AllPlayerMembers")).Cast<LegacyOpeningLeague.LeagueMember>().ToArray();
            Require(savedDay == signingDay && restoredClub.Members.Count(member => member.Id == signedId) == 1 &&
                restoredClub.Members.Single(member => member.Id == signedId).Draft.PlayerIdentity.Nickname == hired.Draft.PlayerIdentity.Nickname &&
                userMembers.Any(member => member.Id == userId) && userMembers.All(member => member.Id != signedId) &&
                Market(restoredMarket, signingDay).All(candidate => Sequence(candidate) != sequence && Sequence(candidate) != Sequence(replacement)),
                "Replay must reconstruct both identities, ownership and the consumed shared sequence across the next-day refill.");
            Require(Signings(restored).Length == Signings(league).Length,
                "The checkpoint must preserve each public signing exactly once.");
            Debug.Log($"Public AI closing and player refill passed: AI member {signedId}, player member {userId}, " +
                $"{signingDay:yyyy-MM-dd}, legacy closing {legacyClosing}.");
        }

        private static LegacyOpeningLeague ReloadWithoutMarketPhases(LegacyOpeningLeague league, DateTime day)
        {
            var saved = InvokeRetirement(league, "CaptureCheckpoint", day);
            var type = saved.GetType();
            type.GetField("publicFreeMarketPhaseTicks").SetValue(saved, 0L);
            var serialized = JsonUtility.FromJson(JsonUtility.ToJson(saved), type);
            return ((ValueTuple<LegacyOpeningLeague, DateTime>)InvokeRetirement(serialized, "Restore")).Item1;
        }

        private static void ValidatePublicPoolGradesAndExpiry()
        {
            var league = CreateLeague();
            var market = RetireProperty(league, "Recruitment");
            DateTime first = league.OpeningDate.AddDays(1);
            int grade = (int)InvokeRetirement(league, "PublicMarketGrade", first);
            for (int level = 1; level <= 4; level++)
                Require(AiMorningMarket(market, first, level).Length == (level == grade ? 5 : 0),
                    "Only the original career's grade starts with opening candidates before the first transfer phase.");
            InvokeRetirement(league, "BackfillAiTransferReserves", first);
            DateTime second = first.AddDays(1);
            var stocks = Enumerable.Range(1, 4).Select(level => AiMorningMarket(market, second, level)).ToArray();
            Require(stocks.All(stock => stock.Length == 5) && stocks.SelectMany(stock => stock).Select(Sequence).Distinct().Count() == 20,
                "The original four exclusive grade pools must each replenish five distinct candidates.");
            InvokeRetirement(league, "BackfillAiTransferReserves", second);

            var expiring = stocks[grade - 1].OrderBy(CandidateExpiry).First();
            DateTime expiry = CandidateExpiry(expiring);
            Require(AiMorningMarket(market, expiry, grade).Any(candidate => Sequence(candidate) == Sequence(expiring)),
                "An expiring candidate must remain available to the AI on the morning it recycles.");
            InvokeRetirement(league, "BackfillAiTransferReserves", expiry);
            var remaining = Market(market, expiry);
            Require(remaining.All(candidate => Sequence(candidate) != Sequence(expiring)) && remaining.Length < 5,
                "The original refill must count expiring survivors before removing them from that day's visible market.");
            InvokeRetirement(league, "BackfillAiTransferReserves", expiry.AddDays(1));
            Require(Market(market, expiry.AddDays(1)).Length >= remaining.Length,
                "The next post-AI phase replenishes the vacancy left by recycling.");
            Debug.Log("Original four public grades and the AI-before-expiry refill boundary passed.");
        }

        public static void ValidateAiDailyPublicRecruitment()
        {
            var league = CreateLeague();
            DateTime start = new DateTime(league.OpeningDate.Year, 5, 16);
            for (DateTime day = start; day < league.NextSeasonStartDate; day = day.AddDays(1))
            {
                int playerGrade = (int)InvokeRetirement(league, "PublicMarketGrade", day);
                var (team, baseline, grade) = ((IEnumerable)InvokeRetirement(league, "DailyAiPublicClubs", day))
                    .Cast<(LegacyOpeningLeague.LeagueTeam Team, DateTime Baseline, int Grade)>()
                    .FirstOrDefault(item => item.Grade == playerGrade);
                if (team == null || ((System.Random)InvokeRetirement(league, "AuctionRandom", day, team.Id ^ 0x563)).NextDouble() > .1)
                    continue;

                var market = RetireProperty(league, "Recruitment");
                var roster = team.Members.ToArray();
                int starterCount = 5;
                var available = AiMorningMarket(market, day, grade);
                var offered = available.Select(candidate => (Candidate: candidate, Draft: PublicDraft(candidate)))
                    .FirstOrDefault(item => roster.Take(starterCount).Any(member => member.Draft.Positions[0] == item.Draft.Positions[0]));
                if (offered.Candidate == null)
                {
                    InvokeRetirement(market, "FinishAiMarketDay", day);
                    continue;
                }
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
                var expected = available.Where(candidate => PublicDraft(candidate).Positions[0] == current.Positions[0])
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

        private static object[] AiMorningMarket(object market, DateTime day, int grade) =>
            ((IEnumerable)InvokeRetirement(market, "MarketForAi", day, grade)).Cast<object>().ToArray();

        private static object[] Signings(LegacyOpeningLeague league) =>
            ((IEnumerable)InvokeRetirement(league, "CaptureAiFreeAgentSignings")).Cast<object>().ToArray();

        private static int Sequence(object candidate) => (int)candidate.GetType().GetField("Sequence", Internal).GetValue(candidate);

        private static DateTime CandidateExpiry(object candidate) =>
            (DateTime)candidate.GetType().GetField("Expires", Internal).GetValue(candidate);

        private static LegacyStarterRoster.Starter PublicDraft(object candidate) =>
            (LegacyStarterRoster.Starter)candidate.GetType().GetField("Player", Internal).GetValue(candidate);
    }
}
