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
            public int candidate, wage, length, penalty, fee, matchBonus, seasonBonus;
            public long signedTicks;
            // Older journals only offered bench contracts, even when the player started immediately.
            public bool starter;
            // Existing entries are signings. A refusal uses the same date and seven terms, without a debit.
            public bool refused;
            // As with purchases and renewals, a later rename must not rewrite the receipt.
            public bool hasReceiptName;
            public string receiptName;
            internal Choice Terms => new(wage, length, penalty, fee, matchBonus, starter, seasonBonus);
        }

        internal sealed class Candidate
        {
            internal readonly int Sequence;
            internal LegacyStarterRoster.Starter Player { get; private set; }

            // Keep the offer object referenced by the shortlist, scout report and open profile.
            internal void SetAppearance(LegacyStarterRoster.Identity identity) => Player = Player.WithIdentity(identity);
            internal readonly DateTime AvailableSince;
            internal readonly DateTime Expires;
            internal readonly (float Current, float Potential)? ScoutKnowledge;

            internal bool AvailableOn(DateTime day) => AvailableSince <= day.Date && Expires > day.Date;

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
            internal readonly int Wage, Length, Penalty, Fee, MatchBonus, SeasonBonus;
            internal readonly bool Starter;

            internal Choice(int wage, int length, int penalty, int fee) : this(wage, length, penalty, fee, 0) { }

            internal Choice(int wage, int length, int penalty, int fee, int matchBonus)
                : this(wage, length, penalty, fee, matchBonus, false) { }

            internal Choice(int wage, int length, int penalty, int fee, int matchBonus, bool starter)
                : this(wage, length, penalty, fee, matchBonus, starter, 0) { }

            internal Choice(int wage, int length, int penalty, int fee, int matchBonus, bool starter, int seasonBonus) =>
                (Wage, Length, Penalty, Fee, MatchBonus, Starter, SeasonBonus) =
                    (wage, length, penalty, fee, matchBonus, starter, seasonBonus);

            // UIContractPlayerNew and CfgTeamMemberContractAttitude put the promised role first.
            internal int Option(int clause) => clause switch
            {
                0 => Starter ? 0 : 1, 1 => Wage, 2 => Length, 3 => Penalty,
                4 => Fee, 5 => MatchBonus, 6 => SeasonBonus,
                _ => throw new ArgumentOutOfRangeException(nameof(clause))
            };
        }

        internal readonly struct Offer
        {
            internal readonly LegacyOpeningContracts.Terms Terms;
            internal readonly long SigningFee, BaseSalary;
            internal readonly bool Accepted;

            internal Offer(LegacyOpeningContracts.Terms terms, long signingFee, bool accepted, long baseSalary)
            {
                Terms = terms;
                SigningFee = signingFee;
                BaseSalary = baseSalary;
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
                InRange(choice.Wage, 0) && InRange(choice.Length, 1) && InRange(choice.Penalty, 2) &&
                InRange(choice.Fee, 3) && InRange(choice.MatchBonus, 4) && InRange(choice.SeasonBonus, 5);

            private bool InRange(int index, int clause) => index >= 0 && index < Choices[clause].Length;

            internal int?[] KnownReactions(LegacyStarterRoster.Starter player, Choice choice, IEnumerable<Choice> refused,
                Action<int, int, int> onTriedOption = null)
            {
                var reactions = new int?[7];
                foreach (var tried in refused)
                    for (int clause = 0; clause < reactions.Length; clause++)
                    {
                        int option = tried.Option(clause);
                        int reaction = Math.Sign(satisfaction[player.Growth.ContractAttitudeId][clause][option]);
                        onTriedOption?.Invoke(clause, option, reaction);
                        if (choice.Option(clause) == option)
                            reactions[clause] = reaction;
                    }
                return reactions;
            }

            internal int OpeningImpression(Random random) =>
                LegacyStarterRoster.Next(random, impressionRange[0], impressionRange[1]);

            internal Offer Quote(LegacyOpeningContracts contracts, Candidate candidate, DateTime day, Choice choice,
                float salaryMultiplier) => Quote(contracts, candidate.Player, day, choice, salaryMultiplier, choice.Starter);

            internal Offer Quote(LegacyOpeningContracts contracts, LegacyStarterRoster.Starter player, DateTime day,
                Choice choice, float salaryMultiplier, bool starting)
            {
                int[][] scores = satisfaction[player.Growth.ContractAttitudeId];
                int points = scores[0][starting ? 0 : 1] + scores[1][choice.Wage] + scores[2][choice.Length] +
                    scores[3][choice.Penalty] + scores[4][choice.Fee] + scores[5][choice.MatchBonus] + scores[6][choice.SeasonBonus];

                var initial = contracts.CreatePlayer(player, day);
                long baseSalary = initial.MonthlySalary;
                int seasons = (int)Choices[1][choice.Length];
                long quotedSalary = Convert.ToInt64(Choices[0][choice.Wage] * baseSalary);
                long salary = Convert.ToInt64(quotedSalary * salaryMultiplier);
                long penalty = Convert.ToInt64(Choices[2][choice.Penalty] * baseSalary);
                bool special = player.TemplateId is 1999999 or 2999999;
                long fee = choice.Fee == 0 && special ? 0 : Convert.ToInt64(Choices[3][choice.Fee] * baseSalary);
                long matchBonus = Convert.ToInt64(Choices[4][choice.MatchBonus] * baseSalary);
                return new Offer(contracts.CreateSignedFreeAgent(day, initial, seasons, salary, penalty, starting, matchBonus,
                    SeasonBonus(baseSalary, choice.SeasonBonus)), fee, points > 0, baseSalary);
            }

            internal long SeasonBonus(long baseSalary, int index) => Convert.ToInt64(Choices[5][index] * baseSalary);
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
        private readonly List<Entry> journal = new();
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

        internal bool WasSigned(Candidate candidate) => HasSigning(candidate.Sequence);

        private bool HasSigning(int sequence) => journal.Any(entry => !entry.refused && entry.candidate == sequence);

        internal bool CanListScoutCandidate(Candidate candidate, DateTime day) =>
            candidate.AvailableOn(day) && !WasSigned(candidate);

        internal IReadOnlyList<Candidate> Market(DateTime day)
        {
            AdvanceThrough(day.Date);
            var offers = PoolForDay(day.Date, league.PublicMarketGrade(day)).Available;
            var found = league.Scouting.SeekCandidates(day).Where(candidate => !WasSigned(candidate)).ToArray();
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
                HasSigning(sequence))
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

        private IEnumerable<Entry> Refusals(Candidate candidate, DateTime day)
        {
            // EMTeamMember.ContinueContract resets both patience and known terms on TransferDay() == 0.
            long start = league.GetCareerSeasonStart(day).Ticks;
            return journal.Where(entry => entry.refused && entry.candidate == candidate.Sequence &&
                entry.signedTicks >= start && entry.signedTicks <= day.Date.Ticks);
        }

        internal int OffersLeft(Candidate candidate, DateTime day) =>
            Math.Max(0, candidate.Player.Growth.Patience - Refusals(candidate, day).Count());

        internal Choice? LastRefusal(Candidate candidate, DateTime day) =>
            Refusals(candidate, day).Select(entry => (Choice?)entry.Terms).LastOrDefault();

        internal int?[] KnownReactions(Candidate candidate, DateTime day, Choice choice, Action<int, int, int> onTriedOption = null) =>
            Rules.KnownReactions(candidate.Player, choice, Refusals(candidate, day).Select(entry => entry.Terms), onTriedOption);

        internal bool CanNegotiate(Candidate candidate, DateTime day, Choice choice) =>
            league.Stage == LegacyOpeningLeague.OpeningStage.Confirmed && league.RunningMobaDraft == null &&
            !IsFullOn(day) && candidate != null && Rules.Contains(choice) && day.Date >= marketDay &&
            OffersLeft(candidate, day) > 0 && !league.ContractMarket.PausedSigning(candidate, day).HasValue &&
            Market(day).Contains(candidate);

        internal bool CanRestoreCancelledSigning(int memberId, DateTime day, Choice choice)
        {
            // Recruitment replays before the contract journal. A later signing may already have
            // removed this candidate, and the market clock cannot be moved backwards.
            if (!Rules.Contains(choice) || memberId < league.RecruitedMemberId(0))
                return false;
            int sequence = memberId - league.RecruitedMemberId(0);
            if (marketDay < day)
                AdvanceThrough(day);
            var candidate = issuedMarket.TryGetValue(sequence, out var issued) ? issued.Candidate :
                league.Scouting.SeekCandidates(day).FirstOrDefault(c => c.Sequence == sequence);
            if (candidate == null || !candidate.AvailableOn(day) || OffersLeft(candidate, day) == 0 ||
                league.WasPublicFreeAgentSigned(memberId, day) || !Quote(candidate, day, choice).Accepted)
                return false;
            long resume = day.AddDays(LegacyOpeningContractMarket.CancelledNegotiationDays).Ticks;
            return !journal.Any(entry => entry.candidate == sequence && entry.signedTicks < resume &&
                (!entry.refused || entry.signedTicks > day.Ticks));
        }

        internal bool TrySubmitOffer(Candidate candidate, DateTime day, Choice choice)
        {
            if (!CanNegotiate(candidate, day, choice))
                return false;
            var offer = Quote(candidate, day, choice);
            if (!CanAfford(offer))
                return false;
            if (!offer.Accepted)
                Record(candidate, day.Date, choice, refused: true);
            return true;
        }

        internal bool TrySign(Candidate candidate, DateTime day, Choice choice) =>
            SignAtQuote(candidate, day, choice, null);

        private const string SigningTitle = "签约自由选手 · ";

        private bool SignAtQuote(Candidate candidate, DateTime day, Choice choice, string receiptName)
        {
            if (!CanNegotiate(candidate, day, choice))
                return false;
            var offer = Quote(candidate, day, choice);
            receiptName ??= candidate.Player.PlayerIdentity.Nickname;
            if (!offer.Accepted || !CanAfford(offer) ||
                (offer.SigningFee > 0 && !league.TrySpend(offer.SigningFee, day, LegacyOpeningFinanceLedger.Kind.Transfer,
                    SigningTitle + receiptName)))
                return false;

            AddSigned(candidate, day.Date, choice, offer, receiptName);
            return true;
        }

        private readonly List<LegacyOpeningTransferHistory.Entry> completedSignings = new();

        internal IReadOnlyList<LegacyOpeningTransferHistory.Entry> CompletedSignings => completedSignings;

        private void AddSigned(Candidate candidate, DateTime day, Choice choice, Offer offer, string receiptName)
        {
            var player = candidate.Player;
            var member = new LegacyOpeningLeague.LeagueMember(league.RecruitedMemberId(candidate.Sequence),
                league.PlayerTeam.Id, player, offer.Terms, 0, player.Growth.Personality, player.Growth.TeamClaims,
                new Dictionary<int, float>());
            league.RegisterPlayerRecruit(member);
            if (candidate.ScoutKnowledge.HasValue)
                league.Scouting.ForgetProspect(member.Id);
            if (issuedMarket.ContainsKey(candidate.Sequence))
                RemoveAiMarketCandidate(candidate);
            completedSignings.Add(new LegacyOpeningTransferHistory.Entry(member, day, null, offer.SigningFee));
            Record(candidate, day, choice, refused: false, receiptName);
            league.SendMemberJoined(member, day);
        }

        private void Record(Candidate candidate, DateTime day, Choice choice, bool refused, string receiptName = null)
        {
            journal.Add(new Entry
            {
                candidate = candidate.Sequence, signedTicks = day.Ticks, starter = choice.Starter, refused = refused,
                wage = choice.Wage, length = choice.Length, penalty = choice.Penalty, fee = choice.Fee,
                matchBonus = choice.MatchBonus, seasonBonus = choice.SeasonBonus,
                hasReceiptName = receiptName != null, receiptName = receiptName
            });
        }

        internal void ExchangeReserve(LegacyOpeningLeague.LeagueMember incoming, LegacyOpeningLeague.LeagueMember outgoing) =>
            reserves[reserves.IndexOf(incoming)] = outgoing;

        internal void StartReserve(LegacyOpeningLeague.LeagueMember incoming, int slot)
        {
            int index = reserves.IndexOf(incoming);
            league.PlayerTeam.MobaTactics?.ExchangeReservePreference(slot, index);
            reserves[index] = league.PlayerTeam.Members[slot];
        }

        internal void AddTransferredReserve(LegacyOpeningLeague.LeagueMember member)
        {
            league.PlayerTeam.MobaTactics?.AddReservePreference();
            reserves.Add(member);
        }

        internal void RemoveReserve(int memberId)
        {
            int index = reserves.FindIndex(member => member.Id == memberId);
            if (index < 0)
                return;
            league.PlayerTeam.MobaTactics?.RemoveReservePreference(index);
            reserves.RemoveAt(index);
        }

        internal void RestoreReserveOrder(int[] ids)
        {
            // A departure promotes the first reserve. The final starters alone cannot reconstruct successive swaps.
            if (ids == null || ids.Length != reserves.Count || ids.Distinct().Count() != ids.Length ||
                !ids.OrderBy(id => id).SequenceEqual(reserves.Select(member => member.Id).OrderBy(id => id)))
                throw new InvalidDataException("The saved bench order does not match the registered reserves.");
            reserves.Sort((left, right) => Array.IndexOf(ids, left.Id).CompareTo(Array.IndexOf(ids, right.Id)));
        }

        internal Entry[] Capture() => journal.ToArray();

        // Older saves applied roster edits after rebuilding the journal. Use the edited
        // name only when this exact fee was posted under it instead of the original name.
        private string EarlierReceiptName(Candidate candidate, DateTime day, Choice choice,
            LegacyOpeningLeague.RosterIdentity[] identities, LegacyOpeningFinanceLedger.Saved ledger)
        {
            if (candidate == null || identities == null || ledger?.entries == null) return null;
            int id = league.RecruitedMemberId(candidate.Sequence);
            var edited = identities.FirstOrDefault(row => row != null && row.memberId == id && !row.freeAgent && !row.rival);
            if (edited == null) return null;
            string original = candidate.Player.PlayerIdentity.Nickname;
            string name = edited.player.nickname;
            if (string.IsNullOrEmpty(name) || name == original) return null;
            long cost = Quote(candidate, day, choice).SigningFee;
            bool Posted(string nick) => ledger.entries.Any(line => line.dateTicks == day.Ticks &&
                line.kind == LegacyOpeningFinanceLedger.Kind.Transfer && line.amount == -cost && line.title == SigningTitle + nick);
            return cost > 0 && !Posted(original) && Posted(name) ? name : null;
        }

        internal void Restore(Entry[] entries, DateTime day, LegacyOpeningLeague.RosterIdentity[] identities = null,
            LegacyOpeningFinanceLedger.Saved ledger = null)
        {
            if (entries == null || entries.Length == 0)
                return;
            if (completedSignings.Count + entries.Count(entry => !entry.refused) >
                RosterLimit - LegacyOpeningMobaTactics.StarterCount + league.ReplayedDepartureCapacity(day))
                throw new InvalidDataException("The saved opening roster exceeds the original team limit.");
            foreach (Entry entry in entries)
            {
                var signedDay = new DateTime(entry.signedTicks);
                var choice = entry.Terms;
                if (signedDay < marketDay || signedDay > day || signedDay != signedDay.Date || !Rules.Contains(choice))
                    throw new InvalidDataException("The free-agent signing journal has an invalid date or contract.");
                var candidate = Market(signedDay).FirstOrDefault(player => player.Sequence == entry.candidate);
                if (entry.refused)
                {
                    if (candidate == null || Quote(candidate, signedDay, choice).Accepted ||
                        !TrySubmitOffer(candidate, signedDay, choice))
                        throw new InvalidDataException("The saved free-agent refusal could not be restored.");
                }
                else if (!SignAtQuote(candidate, signedDay, choice, entry.hasReceiptName ? entry.receiptName :
                    EarlierReceiptName(candidate, signedDay, choice, identities, ledger)))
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
                PlayerSlot = PlayerTeam.WithMembers(PlayerTeam.Members.Append(member).ToArray());
            else
                Recruitment.AddTransferredReserve(member);
        }

        internal int RecruitedMemberId(int sequence) => checked(firstPlayerMemberId + LegacyOpeningMobaTactics.StarterCount + sequence);
        internal LegacyOpeningRecruitment.Entry[] CaptureRecruitment() => recruitment?.Capture();

        internal bool TryStartReserve(LeagueMember incoming, int slot)
        {
            if (Stage != OpeningStage.Confirmed || MobaLineupLocked || !Reserves.Contains(incoming) ||
                slot < 0 || slot >= PlayerTeam.Members.Count)
                return false;

            var team = PlayerTeam;
            var lineup = team.Members.ToArray();
            Recruitment.StartReserve(incoming, slot);
            lineup[slot] = incoming;
            PlayerSlot = team.WithMembers(lineup);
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
