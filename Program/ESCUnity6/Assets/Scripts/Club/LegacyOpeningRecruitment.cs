using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using XLua;
using static ESportsClub.Club.LegacyOpeningConfig;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningRecruitment
    {
        internal const int RosterLimit = 10;
        private const int SpecialMarketTarget = 5;
        internal const int FirstRetirementProspectSequence = 2000000;
        // Separate from legacy opening, youth, retirement and reserve auction identities.
        private const int AdditionalPoolSequence = 40000000;
        private const int MarketGradeSequenceCapacity = 1000000;
        private const int MarketGradeCount = 4;

        [Serializable]
        internal struct Entry
        {
            public int candidate, wage, length, penalty, fee, matchBonus;
            public long signedTicks;
        }

        internal sealed class Candidate
        {
            internal readonly int Sequence;
            internal readonly LegacyStarterRoster.Starter Player;
            internal readonly DateTime AvailableSince;
            internal readonly DateTime Expires;
            internal readonly (float Current, float Potential)? ScoutKnowledge;

            internal Candidate(int sequence, LegacyStarterRoster.Starter player, DateTime availableSince, DateTime expires,
                (float Current, float Potential)? scoutKnowledge = null)
            {
                ScoutKnowledge = scoutKnowledge;
                Sequence = sequence;
                Player = player;
                AvailableSince = availableSince;
                Expires = expires;
            }
        }

        internal readonly struct Choice
        {
            internal readonly int Wage, Length, Penalty, Fee, MatchBonus;

            internal Choice(int wage, int length, int penalty, int fee) : this(wage, length, penalty, fee, 0) { }

            internal Choice(int wage, int length, int penalty, int fee, int matchBonus) =>
                (Wage, Length, Penalty, Fee, MatchBonus) = (wage, length, penalty, fee, matchBonus);
        }

        internal readonly struct Offer
        {
            internal readonly LegacyOpeningContracts.Terms Terms;
            internal readonly long SigningFee;
            internal readonly bool Accepted;

            internal Offer(LegacyOpeningContracts.Terms terms, long signingFee, bool accepted)
            {
                Terms = terms;
                SigningFee = signingFee;
                Accepted = accepted;
            }
        }

        internal sealed class OfferRules
        {
            internal readonly float[][] Choices;
            private readonly Dictionary<int, int[][]> satisfaction = new();
            private readonly int[] impressionRange;

            internal OfferRules(LuaTable parameters, LuaTable attitudes, int[] impressionRange)
            {
                if (impressionRange.Length != 2 || impressionRange[0] > impressionRange[1])
                    throw new InvalidDataException("CfgCommon.initImpression has an invalid opening range.");
                this.impressionRange = impressionRange;
                Choices = Enumerable.Range(1, 6).Select(i =>
                {
                    using var row = Table(parameters, i, "CfgContractParam");
                    using var selection = Table(row, "selection", "CfgContractParam");
                    return Enumerable.Range(1, selection.Length)
                        .Select(index => (float)Number(selection, index, "CfgContractParam.selection")).ToArray();
                }).ToArray();

                attitudes.ForEach<int, LuaTable>((id, row) =>
                {
                    using (row)
                        satisfaction[id] = Enumerable.Range(1, 7)
                            .Select(clause => Integers(row, $"clause{clause}Satisfaction",
                                $"CfgTeamMemberContractAttitude[{id}]")).ToArray();
                });
            }

            internal bool Contains(Choice choice) =>
                InRange(choice.Wage, 0) && InRange(choice.Length, 1) && InRange(choice.Penalty, 2) && InRange(choice.Fee, 3) && InRange(choice.MatchBonus, 4);

            private bool InRange(int index, int clause) => index >= 0 && index < Choices[clause].Length;

            internal int OpeningImpression(Random random) =>
                LegacyStarterRoster.Next(random, impressionRange[0], impressionRange[1]);

            internal Offer Quote(LegacyOpeningContracts contracts, Candidate candidate, DateTime day, Choice choice,
                float salaryMultiplier) => Quote(contracts, candidate.Player, day, choice, salaryMultiplier, false);

            internal Offer Quote(LegacyOpeningContracts contracts, LegacyStarterRoster.Starter player, DateTime day,
                Choice choice, float salaryMultiplier, bool starting)
            {
                int[][] scores = satisfaction[player.Growth.ContractAttitudeId];
                int points = scores[0][starting ? 0 : 1] + scores[1][choice.Wage] + scores[2][choice.Length] +
                    scores[3][choice.Penalty] + scores[4][choice.Fee] + scores[5][choice.MatchBonus] + scores[6][0];

                var initial = contracts.CreatePlayer(player, day);
                long baseSalary = initial.MonthlySalary;
                int seasons = (int)Choices[1][choice.Length];
                long quotedSalary = Convert.ToInt64(Choices[0][choice.Wage] * baseSalary);
                long salary = Convert.ToInt64(quotedSalary * salaryMultiplier);
                long penalty = Convert.ToInt64(Choices[2][choice.Penalty] * baseSalary);
                bool special = player.TemplateId is 1999999 or 2999999;
                long fee = choice.Fee == 0 && special ? 0 : Convert.ToInt64(Choices[3][choice.Fee] * baseSalary);
                long matchBonus = Convert.ToInt64(Choices[4][choice.MatchBonus] * baseSalary);
                return new Offer(contracts.CreateSignedFreeAgent(day, initial, seasons, salary, penalty, starting, matchBonus), fee, points > 0);
            }
        }

        private readonly LegacyOpeningLeague league;
        private readonly LegacyOpeningConfig config;
        private readonly LegacyOpeningContracts contracts;
        private readonly int gameSeed, unitySeed;
        private readonly Pool primary;
        private Pool[] gradePools;
        internal int PlayerImpression => league.Publicity.Impression(LegacyOpeningPublicity.Audience.Player, league.OpeningDate);
        private readonly Dictionary<int, (Candidate Candidate, Pool Pool)> issuedMarket = new();
        private readonly List<Candidate> undiscoveredYouth = new();
        private readonly HashSet<int> generatedRetirementYouth = new();
        private readonly List<LegacyOpeningLeague.LeagueMember> reserves = new();
        private readonly List<Entry> signed = new();
        private DateTime marketDay;
        private DateTime openAiDay;

        private sealed class Pool
        {
            internal readonly LegacyStarterRoster Generator;
            internal readonly List<Candidate> Available = new();
            internal int Grade;
            internal int NextSequence;

            internal Pool(LegacyStarterRoster generator, int grade, int nextSequence) =>
                (Generator, Grade, NextSequence) = (generator, grade, nextSequence);
        }

        internal IReadOnlyList<LegacyOpeningLeague.LeagueMember> Reserves => reserves;
        internal OfferRules Rules => contracts.FreeAgentOffers;
        internal bool IsFull => IsFullOn(DateTime.MinValue);
        internal bool IsFullOn(DateTime day) =>
            league.PlayerTeam.Members.Count + reserves.Count - league.ReplayedDepartureCount(day) >= RosterLimit;

        internal LegacyOpeningRecruitment(LegacyOpeningLeague league, LegacyOpeningConfig config, int gameSeed, int unitySeed)
        {
            this.league = league;
            this.config = config;
            this.gameSeed = gameSeed;
            this.unitySeed = unitySeed;
            contracts = config.Contracts;
            // Keep market visits and replenishment independent of the persisted opening lineup and match seeds.
            primary = new Pool(new LegacyStarterRoster(config, gameSeed ^ 0x2999999, unitySeed ^ 0x19999), 0, 0);
            marketDay = league.OpeningDate;
            Refill(primary, marketDay);
        }

        internal IReadOnlyList<Candidate> Market(DateTime day)
        {
            AdvanceThrough(day.Date);
            var offers = PoolForDay(day.Date, league.PublicMarketGrade(day)).Available;
            var found = league.Scouting.SeekCandidates(day).Where(candidate => !signed.Any(entry => entry.candidate == candidate.Sequence)).ToArray();
            return found.Length == 0 ? offers : offers.Concat(found).ToArray();
        }

        internal void BeginAiMarketDay(DateTime day)
        {
            if (!league.UsesAiPublicMarketPhases(day))
                return;
            if (openAiDay == day)
                return;
            if (openAiDay != default || marketDay >= day)
                throw new InvalidOperationException("The daily AI market phase must run before the public market is refreshed.");
            AdvanceThrough(day.AddDays(-1));
            EnsureGradePools();
            openAiDay = day;
        }

        internal IReadOnlyList<Candidate> MarketForAi(DateTime day, int grade)
        {
            if (!league.UsesAiPublicMarketPhases(day))
            {
                if (grade != league.PublicMarketGrade(day))
                    return Array.Empty<Candidate>();
                AdvanceThrough(day.Date);
                return primary.Available;
            }
            BeginAiMarketDay(day);
            return PoolForDay(day, grade).Available;
        }

        internal void FinishAiMarketDay(DateTime day)
        {
            if (openAiDay != day)
                return;
            openAiDay = default;
            AdvanceThrough(day);
        }

        internal Candidate ResolveAiMarketCandidate(int sequence, DateTime since, DateTime day, int grade)
        {
            bool phased = league.UsesAiPublicMarketPhases(day);
            if (openAiDay != day && day >= marketDay)
                AdvanceThrough(day);
            if (!issuedMarket.TryGetValue(sequence, out var issued) || issued.Candidate.AvailableSince != since ||
                signed.Any(entry => entry.candidate == sequence))
                return null;
            return phased
                ? since < day && issued.Pool.Grade == grade && issued.Candidate.Expires >= day ? issued.Candidate : null
                : issued.Candidate.Expires > day ? issued.Candidate : null;
        }

        internal void RemoveAiMarketCandidate(Candidate candidate) => issuedMarket[candidate.Sequence].Pool.Available.Remove(candidate);

        internal IReadOnlyList<Candidate> UndiscoveredYouth(DateTime day)
        {
            AdvanceThrough(day.Date);
            undiscoveredYouth.RemoveAll(candidate => league.WasHiddenFreeAgentSigned(league.RecruitedMemberId(candidate.Sequence), day));
            return undiscoveredYouth;
        }

        private void AdvanceThrough(DateTime day)
        {
            if (day < marketDay)
                throw new InvalidOperationException("The free market date cannot move backwards.");
            if (openAiDay != default && day >= openAiDay)
                throw new InvalidOperationException("The public market can be refreshed after the daily AI phase finishes.");
            while (marketDay < day)
            {
                DateTime next = marketDay.AddDays(1);
                bool phased = league.UsesAiPublicMarketPhases(next);
                if (phased)
                    EnsureGradePools();
                marketDay = next;
                AddRetirementYouth();
                if (phased)
                    foreach (var pool in gradePools)
                    {
                        // The preloaded AI journal consumes these before the original post-AI refill.
                        RemoveAiClaims(pool, marketDay);
                        Refill(pool, marketDay);
                        Expire(pool, marketDay);
                    }
                else
                {
                    // Preserve previously recorded candidate sequences by replaying the old order.
                    Refill(primary, marketDay);
                    Expire(primary, marketDay);
                    RemoveAiClaims(primary, marketDay);
                }
                undiscoveredYouth.RemoveAll(candidate => candidate.Expires <= marketDay ||
                    league.WasHiddenFreeAgentSigned(league.RecruitedMemberId(candidate.Sequence), marketDay));
            }
            AddRetirementYouth();
            if (gradePools == null)
                RemoveAiClaims(primary, marketDay);
        }

        private void RemoveAiClaims(Pool pool, DateTime day) => pool.Available.RemoveAll(candidate =>
            league.WasPublicFreeAgentSigned(league.RecruitedMemberId(candidate.Sequence), day));

        private static void Expire(Pool pool, DateTime day) => pool.Available.RemoveAll(candidate => candidate.Expires <= day);

        private Pool PoolForDay(DateTime day, int grade) =>
            !league.UsesAiPublicMarketPhases(day) ? primary :
            grade >= 1 && grade <= MarketGradeCount ? gradePools[grade - 1] :
            throw new ArgumentOutOfRangeException(nameof(grade));

        private void EnsureGradePools()
        {
            if (gradePools != null)
                return;
            // A pre-cutover save has one continuous pool. Preserve it for its last visible grade.
            primary.Grade = league.PublicMarketGrade(marketDay);
            gradePools = new Pool[MarketGradeCount];
            for (int grade = 1; grade <= gradePools.Length; grade++)
            {
                int seed = grade * 397;
                gradePools[grade - 1] = grade == primary.Grade ? primary :
                    new Pool(new LegacyStarterRoster(config, gameSeed ^ 0x2999999 ^ seed, unitySeed ^ 0x19999 ^ seed),
                        grade, AdditionalPoolSequence + grade * MarketGradeSequenceCapacity);
            }
        }

        private void AddRetirementYouth()
        {
            foreach (var (memberId, templateId) in league.RetirementYouthOn(marketDay))
            {
                if (!generatedRetirementYouth.Add(memberId))
                    continue;
                var (youth, lifetime) = league.GeneratePlayerRetirementYouth(memberId, templateId, marketDay);
                // Retirement happens before transfer processing, so that day uses one day of the free-agent lifetime.
                int sequence = checked(FirstRetirementProspectSequence + generatedRetirementYouth.Count - 1);
                undiscoveredYouth.Add(new Candidate(sequence, youth, marketDay, marketDay.AddDays(lifetime - 1)));
            }
        }

        private void Refill(Pool pool, DateTime day)
        {
            int special = pool.Available.Count + undiscoveredYouth.Count(candidate => candidate.Player.TemplateId is 1999999 or 2999999 &&
                (pool.Grade == 0 || league.PublicMarketGrade(candidate.AvailableSince) == pool.Grade) &&
                !league.WasHiddenFreeAgentSigned(league.RecruitedMemberId(candidate.Sequence), day)) +
                league.SpecialReleasedFreeAgentsAtRefill(day, pool.Grade);
            while (special < SpecialMarketTarget)
            {
                var (player, lifetime) = pool.Generator.CreateFreeAgent();
                var candidate = new Candidate(pool.NextSequence++, player, day, day.AddDays(lifetime));
                issuedMarket.Add(candidate.Sequence, (candidate, pool));
                pool.Available.Add(candidate);
                special++;
            }
        }

        internal Offer Quote(Candidate candidate, DateTime day, Choice choice) =>
            Rules.Quote(contracts, candidate, day.Date, choice, league.Publicity.PlayerSalary(day));

        internal bool CanAfford(Offer offer) => league.CanAffordCash(offer.SigningFee);

        internal bool TrySign(Candidate candidate, DateTime day, Choice choice)
        {
            if (league.Stage != LegacyOpeningLeague.OpeningStage.Confirmed || league.RunningMobaDraft != null ||
                IsFullOn(day) || candidate == null || !Rules.Contains(choice) || day.Date < marketDay ||
                !Market(day).Contains(candidate))
                return false;
            var offer = Quote(candidate, day, choice);
            if (!offer.Accepted || !CanAfford(offer) ||
                (offer.SigningFee > 0 && !league.TrySpend(offer.SigningFee, day, LegacyOpeningFinanceLedger.Kind.Transfer,
                    "签约自由选手 · " + candidate.Player.PlayerIdentity.Nickname)))
                return false;

            AddSigned(candidate, day.Date, choice, offer);
            return true;
        }

        private readonly List<LegacyOpeningTransferHistory.Entry> completedSignings = new();

        internal IReadOnlyList<LegacyOpeningTransferHistory.Entry> CompletedSignings => completedSignings;

        private void AddSigned(Candidate candidate, DateTime day, Choice choice, Offer offer)
        {
            var player = candidate.Player;
            var member = new LegacyOpeningLeague.LeagueMember(league.RecruitedMemberId(candidate.Sequence),
                league.PlayerTeam.Id, player, offer.Terms, 0, player.Growth.Personality, player.Growth.TeamClaims,
                new Dictionary<int, float>());
            league.RegisterPlayerRecruit(member);
            if (issuedMarket.ContainsKey(candidate.Sequence))
                RemoveAiMarketCandidate(candidate);
            completedSignings.Add(new LegacyOpeningTransferHistory.Entry(member, day, null, offer.SigningFee));
            signed.Add(new Entry
            {
                candidate = candidate.Sequence, signedTicks = day.Ticks,
                wage = choice.Wage, length = choice.Length, penalty = choice.Penalty, fee = choice.Fee, matchBonus = choice.MatchBonus
            });
        }

        internal void ExchangeReserve(LegacyOpeningLeague.LeagueMember incoming, LegacyOpeningLeague.LeagueMember outgoing) =>
            reserves[reserves.IndexOf(incoming)] = outgoing;

        internal void AddTransferredReserve(LegacyOpeningLeague.LeagueMember member) => reserves.Add(member);
        internal void RemoveReserve(int memberId) => reserves.RemoveAll(member => member.Id == memberId);
        internal Entry[] Capture() => signed.ToArray();

        internal void Restore(Entry[] entries, DateTime day)
        {
            if (entries == null || entries.Length == 0)
                return;
            if (signed.Count + entries.Length > RosterLimit - LegacyOpeningMobaTactics.StarterCount + league.ReplayedDepartureCapacity(day))
                throw new InvalidDataException("The saved opening roster exceeds the original team limit.");
            foreach (Entry entry in entries)
            {
                var signedDay = new DateTime(entry.signedTicks);
                var choice = new Choice(entry.wage, entry.length, entry.penalty, entry.fee, entry.matchBonus);
                if (signedDay < marketDay || signedDay > day || signedDay != signedDay.Date || !Rules.Contains(choice))
                    throw new InvalidDataException("The free-agent signing journal has an invalid date or contract.");
                var candidate = Market(signedDay).FirstOrDefault(player => player.Sequence == entry.candidate);
                if (!TrySign(candidate, signedDay, choice))
                    throw new InvalidDataException("The saved free-agent signing could not be restored.");
            }
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        private LegacyOpeningRecruitment recruitment;

        internal LegacyOpeningRecruitment Recruitment =>
            recruitment ??= new LegacyOpeningRecruitment(this, config, gameSeed, unitySeed);
        internal IReadOnlyList<LeagueMember> Reserves => recruitment?.Reserves ?? Array.Empty<LeagueMember>();
        internal IEnumerable<LeagueMember> AllPlayerMembers => PlayerTeam.Members.Concat(Reserves);
        internal bool NeedsStartingPlayers => PlayerTeam.Members.Count < LegacyOpeningMobaTactics.StarterCount;

        internal void RegisterPlayerRecruit(LeagueMember member)
        {
            if (NeedsStartingPlayers)
                slots[config.PlayerSlotIndex] = PlayerTeam.WithMembers(PlayerTeam.Members.Append(member).ToArray());
            else
                Recruitment.AddTransferredReserve(member);
        }

        internal int RecruitedMemberId(int sequence) => checked(firstPlayerMemberId + LegacyOpeningMobaTactics.StarterCount + sequence);
        internal LegacyOpeningRecruitment.Entry[] CaptureRecruitment() => recruitment?.Capture();

        internal bool TryStartReserve(LeagueMember incoming, int slot)
        {
            if (Stage != OpeningStage.Confirmed || RunningMobaDraft != null || !Reserves.Contains(incoming) ||
                slot < 0 || slot >= PlayerTeam.Members.Count)
                return false;

            var team = PlayerTeam;
            var lineup = team.Members.ToArray();
            Recruitment.ExchangeReserve(incoming, lineup[slot]);
            lineup[slot] = incoming;
            slots[config.PlayerSlotIndex] = team.WithMembers(lineup);
            return true;
        }

        internal void RestoreStartingLineup(int[] lineup)
        {
            if (lineup.Distinct().Count() != lineup.Length)
                throw new InvalidDataException("The saved starting lineup repeats a player.");
            for (int slot = 0; slot < lineup.Length; slot++)
            {
                int previous = Array.FindIndex(PlayerTeam.Members.ToArray(), member => member.Id == lineup[slot]);
                if (previous >= 0)
                    ExchangeMobaStarters(slot, previous);
                else
                {
                    var reserve = Reserves.FirstOrDefault(member => member.Id == lineup[slot]);
                    if (reserve == null)
                        throw new InvalidDataException("The saved starters do not match the signed roster.");
                    if (slot < PlayerTeam.Members.Count)
                    {
                        if (!TryStartReserve(reserve, slot))
                            throw new InvalidDataException("The saved starter could not be moved from the reserve roster.");
                    }
                    else
                    {
                        // Replaying recruitments before departures can put a future starter in the reserves.
                        Recruitment.RemoveReserve(reserve.Id);
                        RegisterPlayerRecruit(reserve);
                    }
                }
            }
        }
    }
}
