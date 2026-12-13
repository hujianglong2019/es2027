using System;
using System.Collections;
using System.Linq;
using ESportsClub.Club;
using UnityEngine;
using UnityEditor;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningAiDismissalValidation
    {
        [MenuItem("Tools/ESports Club/Validate AI Dismissed Free Agents")]
        public static void Run()
        {
            LegacyOpeningRegularSeasonValidation.ValidateAiPublicRecruitment();
            LegacyOpeningRegularSeasonValidation.ValidateAiHiddenDailyAndClosingRegeneration();
            LegacyOpeningRegularSeasonValidation.ValidateAiDismissedFreeAgents();
        }
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        public static void ValidateAiPublicRecruitment()
        {
            ValidateAiPublicClosingSigning(legacyClosing: false);
            ValidateAiPublicClosingSigning(legacyClosing: true);
            ValidatePublicPoolGradesAndExpiry();
        }

        public static void ValidateAiHiddenDailyAndClosingRegeneration()
        {
            ValidateAiDailyHiddenRecruitment();
            ValidateAiClosingRegeneration();
        }

        internal static void ValidateAiDismissedFreeAgents()
        {
            var league = CreateLeague();
            var market = RetireProperty(league, "Recruitment");
            DateTime day = league.OpeningDate.AddDays(1);
            int grade = (int)InvokeRetirement(league, "PublicMarketGrade", day);
            var player = (LegacyOpeningLeague.LeagueTeam)RetireProperty(league, "PlayerTeam");
            var club = league.Teams.Where(team => team.Id != player.Id)
                .OrderByDescending(team => team.Members.Count).First();
            var sourceType = typeof(LegacyOpeningLeague).GetNestedType("AiFreeAgentSource",
                System.Reflection.BindingFlags.NonPublic);
            var publicDaily = Enum.Parse(sourceType, "PublicDaily");
            object[] Dismissals(LegacyOpeningLeague current, DateTime date) =>
                RegionalCupItems(InvokeRetirement(current, "DismissedFreeAgents", date));
            LegacyOpeningLeague.LeagueMember ReleasedMember(object departure) =>
                (LegacyOpeningLeague.LeagueMember)DialogueField(departure, "Member");

            for (int purchase = 0; purchase < 7 && Dismissals(league, day).Length == 0; purchase++)
            {
                var candidate = AiMorningMarket(market, day, grade).First();
                InvokeRetirement(league, "SignPublicAiCandidate", club.Id, 0, candidate, day, grade, publicDaily);
                InvokeRetirement(market, "FinishAiMarketDay", day);
                day = day.AddDays(1);
            }
            var release = Dismissals(league, day).Single();
            var released = ReleasedMember(release);
            Require(released.TeamId == 0 && !MembersOf(league, club.Id).Any(member => member.Id == released.Id) &&
                Dismissals(league, day.AddDays(-1)).Length == 0 &&
                !(bool)RetireProperty(league, "HasPendingContractDeparture"),
                "The overflow reserve must leave the club, become available the next day and send no player-club mail.");

            var (restored, _) = Reload(league, day);
            var reopened = ReleasedMember(Dismissals(restored, day).Single());
            var recycleDay = (DateTime)DialogueField(release, "RecyclesOn");
            Require(reopened.Id == released.Id && reopened.Draft.Abilities.SequenceEqual(released.Draft.Abilities) &&
                reopened.Draft.PlayerIdentity.Nickname == released.Draft.PlayerIdentity.Nickname &&
                Dismissals(restored, recycleDay.AddDays(1)).Length == 0,
                "Save replay must preserve identity, development and the original expiry window.");

            var buyer = restored.Teams.Where(team => team.Id != player.Id && team.Id != club.Id)
                .OrderBy(team => team.Members.Count).First();
            long value = (long)InvokeRetirement(ReadRegionalCup(InvokeRetirement(restored, "GetTransferSellerConfig", buyer.Id),
                "Contracts"), "PlayerValue", reopened.Draft);
            var signingType = typeof(LegacyOpeningLeague).GetNestedType("SavedAiFreeAgentSigning", System.Reflection.BindingFlags.NonPublic);
            var signing = Activator.CreateInstance(signingType);
            foreach (var (field, fieldValue) in new (string, object)[]
            {
                ("clubId", buyer.Id), ("memberId", reopened.Id), ("poolGrade", grade),
                ("dayTicks", day.Ticks), ("freeSinceTicks", day.AddDays(-1).Ticks),
                ("price", value / 2), ("source", Enum.Parse(sourceType, "HiddenDaily"))
            })
                signingType.GetField(field).SetValue(signing, fieldValue);
            InvokeRetirement(restored, "RegisterAiFreeAgentSigning", signing);
            (restored, _) = Reload(restored, day);
            // A full second roster may dismiss the same reserve again during its post-signing lineup update.
            var rehired = MembersOf(restored, buyer.Id).SingleOrDefault(member => member.Id == reopened.Id) ??
                ReleasedMember(Dismissals(restored, day.AddDays(1)).Single(item =>
                    ReleasedMember(item).Id == reopened.Id && (DateTime)DialogueField(item, "Day") == day));
            Require(rehired.Contract.StartDate == day &&
                RegionalCupItems(InvokeRetirement(restored, "ReleasedFreeAgents", day)).All(item => ReleasedMember(item).Id != reopened.Id),
                "A later AI signing must retain the dismissed identity and remove it from the available pool after replay.");

            var saved = InvokeRetirement(league, "CaptureCheckpoint", day);
            var type = saved.GetType();
            type.GetField("aiDismissalPoolTicks").SetValue(saved, 0L);
            var legacy = JsonUtility.FromJson(JsonUtility.ToJson(saved), type);
            var (upgraded, _) = ((LegacyOpeningLeague, DateTime))InvokeRetirement(legacy, "Restore");
            Require(Dismissals(upgraded, day).Length == 0 &&
                MembersOf(upgraded, club.Id).Select(member => member.Id).SequenceEqual(MembersOf(league, club.Id).Select(member => member.Id)),
                "An old archive must reconstruct its roster without retroactively changing the free pool.");
            Debug.Log("AI dismissed free agents validated: roster overflow, available next day, expiry, save replay and old pool compatibility.");
        }

        private static void ValidateAiDailyHiddenRecruitment()
        {
            var league = CreateLeague(gameSeed: 18194);
            var market = RetireProperty(league, "Recruitment");
            var choice = Activator.CreateInstance(market.GetType().GetNestedType("Choice", Internal), Internal,
                null, new object[] { 3, 0, 0, 0 }, null);
            var open = league.OpeningDate;
            var original = Market(market, open);
            foreach (var candidate in original)
                InvokeRetirement(market, "TrySign", candidate, open, choice);
            SettleControlledSeason(league, league.RegularFixtures, 12);
            DateTime summer = league.NextSeasonStartDate;
            var reserves = ((IEnumerable)RetireProperty(league, "Reserves")).Cast<LegacyOpeningLeague.LeagueMember>().ToArray();
            Require(reserves.Length > 0, "The original special-market contracts must create players who can become hidden.");
            for (int index = 0; index < reserves.Length; index++)
            {
                var reserve = reserves[index];
                // Make the released player strictly better than the alternative stock for this regression.
                InvokeRetirement(league, "ReplaceTrainingMember", reserve, reserve.Experience,
                    Enumerable.Repeat(82f + index, reserve.Draft.Abilities.Count).ToArray(), reserve.Draft.Endurance);
            }
            InvokeRetirement(league, "ProcessContractDepartures", summer.AddDays(-1));
            Require(((IEnumerable)InvokeRetirement(league, "ReleasedFreeAgents", summer)).Cast<object>().Any(),
                "The actual expiry must register available hidden players before any AI prospecting.");

            int rotations = 0, eligibleRoles = 0;
            for (DateTime day = summer.AddDays(14); day < summer.AddDays(45); day = day.AddDays(1))
            {
                int playerGrade = (int)InvokeRetirement(league, "PublicMarketGrade", day);
                var clubsToday = ((IEnumerable)InvokeRetirement(league, "DailyAiPublicClubs", day))
                    .Cast<(LegacyOpeningLeague.LeagueTeam Team, DateTime Baseline, int Grade)>()
                    .Where(item => item.Grade == playerGrade).Select(item => (item.Team, item.Baseline, item.Grade,
                        Roll: ((System.Random)InvokeRetirement(league, "AuctionRandom", day, item.Team.Id ^ 0x563)).NextDouble()))
                    .Where(item => item.Roll <= .15).ToArray();
                if (clubsToday.Length == 0)
                    continue;
                rotations += clubsToday.Length;
                var visible = AiMorningMarket(market, day, playerGrade);
                var released = ((IEnumerable)InvokeRetirement(league, "ReleasedFreeAgents", day)).Cast<object>()
                    .Select(item => (LegacyOpeningLeague.LeagueMember)item.GetType().GetField("Member", Internal).GetValue(item))
                    .ToArray();
                foreach (var (team, baseline, grade, roll) in clubsToday)
                for (int seat = 0; seat < 5; seat++)
                {
                    var roster = team.Members.ToArray();
                    var target = released.Where(member => member.Draft.Positions[0] == roster[seat].Draft.Positions[0])
                        .OrderByDescending(member => member.Draft.Abilities.Sum()).FirstOrDefault();
                    if (target == null)
                        continue;
                    eligibleRoles++;
                    for (int index = 0; index < 5; index++)
                    {
                        var draft = index == seat ? target.Draft : roster[index].Draft;
                        if (index == seat)
                            draft = (LegacyStarterRoster.Starter)InvokeRetirement(draft, "WithTraining",
                                draft.Abilities.Select(value => value + 2f).ToArray(), draft.Endurance);
                        roster[index] = (LegacyOpeningLeague.LeagueMember)InvokeRetirement(roster[index], "WithDraft",
                            WithAnnualDecline(draft, index == seat ? 14f : 0f));
                    }
                    var adjusted = ((LegacyOpeningLeague.LeagueMember)InvokeRetirement(league, "GetAiAgedMember", roster[seat], day.AddDays(1))).Draft;
                    var initial = ((LegacyOpeningLeague.LeagueMember)InvokeRetirement(league, "GetAiAgedMember", roster[seat], baseline)).Draft;
                    float loss = (initial.Abilities.Sum() - adjusted.Abilities.Sum()) / adjusted.Abilities.Count;
                    if (loss <= .95f || loss > 2.95f || (loss <= 1.95f && roll > .1) || Difference(target.Draft, adjusted) < -5f ||
                        visible.Where(candidate => PublicDraft(candidate).Positions[0] == adjusted.Positions[0])
                            .Any(candidate => Difference(PublicDraft(candidate), adjusted) >= Difference(target.Draft, adjusted)) ||
                        released.Any(member => member.Id != target.Id && member.Draft.Positions[0] == adjusted.Positions[0] &&
                            Difference(member.Draft, adjusted) >= Difference(target.Draft, adjusted)))
                        continue;
                    var clubs = ((ValueTuple<LegacyOpeningLeague.LeagueTeam[], LegacyOpeningConfig>)
                        InvokeRetirement(league, "GetTransferRoster", team.Id)).Item1;
                    clubs[Array.FindIndex(clubs, club => club.Id == team.Id)] = (LegacyOpeningLeague.LeagueTeam)
                        InvokeRetirement(team, "WithMembers", (object)roster);
                    Require(visible.All(item => (int)InvokeRetirement(league, "RecruitedMemberId", Sequence(item)) != target.Id),
                        "The actual released member must be hidden from the player-facing special offers.");
                    InvokeRetirement(league, "BackfillAiTransferReserves", day);
                    InvokeRetirement(league, "BackfillAiTransferReserves", day);
                    var entry = Signings(league).Single(item => (int)SaleField(item, "memberId") == target.Id);
                    Require(SaleField(entry, "source").ToString() == "HiddenDaily" &&
                        (int)SaleField(entry, "clubId") == team.Id && (int)SaleField(entry, "replacementId") == 0 &&
                        (int)SaleField(entry, "poolGrade") == grade && (long)SaleField(entry, "price") > 0,
                        "The strongest eligible undiscovered candidate must sign once in daily strengthening.");
                    var (restored, _) = Reload(league, day);
                    Require(MembersOf(restored, team.Id).Single(member => member.Id == target.Id).Contract.StartDate == day &&
                        !((IEnumerable)InvokeRetirement(restored, "ReleasedFreeAgents", day)).Cast<object>().Any(item =>
                            ((LegacyOpeningLeague.LeagueMember)item.GetType().GetField("Member", Internal).GetValue(item)).Id == target.Id),
                        "Reload must remove the hidden candidate from the pool and preserve the original dated ownership.");
                    Debug.Log($"Hidden AI daily strengthening passed on {day:yyyy-MM-dd}: club {team.Id}, member {target.Id}.");
                    return;
                }
                InvokeRetirement(market, "FinishAiMarketDay", day);
            }
            throw new InvalidOperationException($"No deterministic original aging date selected a released hidden free agent. " +
                $"Rotations {rotations}, eligible roles {eligibleRoles}, original contracts {reserves.Length}.");
        }

        private static float Difference(LegacyStarterRoster.Starter candidate, LegacyStarterRoster.Starter current) =>
            candidate.Abilities.Zip(current.Abilities, (next, previous) => (next - previous) * previous).Sum();

        private static void ValidateAiClosingRegeneration()
        {
            var league = CreateLeague();
            SettleControlledSeason(league, league.RegularFixtures, 12);
            DateTime window = league.NextSeasonStartDate;
            DateTime close = window.AddDays(30);
            var club = BuyAiReserveForBackfill(league, window, close);
            var market = RetireProperty(league, "Recruitment");
            int grade = (int)InvokeRetirement(league, "PublicMarketGrade", close);
            // Exercise exhaustion with a real purchased roster seat and the original morning market.
            // Remove the finite morning stock to isolate the rare zero-inventory branch.
            var stock = AiMorningMarket(market, close, grade);
            Require(stock.Length > 0, "The closing regeneration fixture must begin with a real grade pool.");
            foreach (var player in stock)
                InvokeRetirement(market, "RemoveAiMarketCandidate", player);
            Require(AiMorningMarket(market, close, grade).Length == 0 &&
                !((IEnumerable)InvokeRetirement(league, "HiddenFreeAgentsForAi", close)).Cast<object>().Any(),
                "The closing AI must have no generated public or undiscovered alternatives left.");
            InvokeRetirement(league, "BackfillAiTransferReserves", close);
            InvokeRetirement(league, "BackfillAiTransferReserves", close);
            var receipt = Signings(league).Single(item => (int)SaleField(item, "clubId") == club.Id);
            int memberId = (int)SaleField(receipt, "memberId");
            int seat = (int)SaleField(receipt, "replacementId");
            var signed = MembersOf(league, club.Id).Single(player => player.Id == memberId);
            var definition = (LegacyOpeningConfig)InvokeRetirement(league, "GetTransferSellerConfig", club.Id);
            var slot = definition.ClubSlots.Single(item => item.ClubId == club.OriginalSlotClubId);
            Require(SaleField(receipt, "source").ToString() == "ClosingRegen" && (int)SaleField(receipt, "poolGrade") == grade &&
                (long)SaleField(receipt, "price") == 0 && MembersOf(league, club.Id).All(player => player.Id != seat) &&
                slot.RandomMembers.Any(template => template.Id == signed.Draft.TemplateId) && signed.Contract.StartDate == close &&
                Market(market, close).Length == 5,
                "The exhausted club must use its own original template and replace the seat before today's public refill.");
            var (restored, _) = Reload(league, close);
            var replayed = MembersOf(restored, club.Id).Single(player => player.Id == memberId);
            Require(replayed.Draft.PlayerIdentity.Nickname == signed.Draft.PlayerIdentity.Nickname &&
                replayed.Draft.Abilities.SequenceEqual(signed.Draft.Abilities) && replayed.Contract.EndDate == signed.Contract.EndDate &&
                Signings(restored).Select(item => JsonUtility.ToJson(item)).SequenceEqual(Signings(league).Select(item => JsonUtility.ToJson(item))),
                "The regenerated player's identity, abilities, contract and distinct journal source must survive reload.");
            Debug.Log($"AI closing regeneration passed on {close:yyyy-MM-dd}: club {club.Id}, template {signed.Draft.TemplateId}, member {memberId}.");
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
