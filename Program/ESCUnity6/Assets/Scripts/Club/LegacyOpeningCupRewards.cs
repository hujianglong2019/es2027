using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using XLua;
using static ESportsClub.Club.LegacyOpeningConfig;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningCupRewards
    {
        internal sealed class Catalog
        {
            internal sealed class Cup
            {
                internal readonly int Id, Entrants;
                internal readonly string Name, Type, Icon;
                private readonly float[] cashRates;
                private readonly long prizePool;
                internal long TotalPrize => prizePool;
                private readonly bool finalKnockout;
                private readonly int[] tierPoints;

                internal Cup(int id, string name, string type, int entrants, long prizePool, float[] cashRates,
                    bool finalKnockout, int[] tierPoints, string icon)
                {
                    Id = id;
                    Icon = icon;
                    Name = name;
                    Type = type;
                    Entrants = entrants;
                    this.prizePool = prizePool;
                    this.cashRates = cashRates;
                    this.finalKnockout = finalKnockout;
                    this.tierPoints = tierPoints;
                }

                internal long Prize(int rank)
                {
                    float rate = rank switch
                    {
                        1 => cashRates[0],
                        2 => cashRates[1],
                        3 when finalKnockout => cashRates[2] / 2,
                        3 => cashRates[2],
                        4 when finalKnockout => cashRates[2] / 2,
                        _ => 0
                    };
                    return Convert.ToInt64(prizePool * rate);
                }

                internal int Points(int rank) => rank switch
                {
                    1 => tierPoints[0],
                    <= 2 => tierPoints[1],
                    <= 4 => tierPoints[2],
                    <= 8 => tierPoints[3],
                    <= 16 => tierPoints[4],
                    _ => 0
                };
            }

            private readonly Dictionary<int, Cup> definitions = new();

            internal Catalog(LuaTable scope, Game game)
            {
                using var scores = Table(scope, "CfgCupScore", "CfgCompetition.lua");
                using var phases = Table(scope, "CfgCupPhase", "CfgCompetition.lua");
                using var cups = Table(scope, "CfgCup", "CfgCompetition.lua");
                int[] rankBands = { 1, 2, 4, 8, 16 };
                cups.ForEach<int, LuaTable>((cupId, row) =>
                {
                    using (row)
                    {
                        if (row.Get<string>("game") != game.ToString())
                            return;
                        string context = $"CfgCup[{cupId}]";
                        string name = row.Get<string>("nameCN");
                        string tier = row.Get<string>("type");
                        using var tierScores = Table(scores, tier, "CfgCupScore");
                        var points = rankBands.Select(rank => Integer(tierScores, "score" + rank, $"CfgCupScore[{tier}]")).ToArray();

                        using var stages = Table(row, "phase", context);
                        using var firstGroups = Table(stages, 1, context + ".phase");
                        using var finalGroups = Table(stages, stages.Length, context + ".phase");
                        using var finalGroup = Table(phases, Integer(finalGroups, 1, context + ".phase"), "CfgCupPhase");
                        bool knockout = finalGroup.Get<string>("type") == "KnockOut";
                        int entrants = 0;
                        for (int i = 1; i <= firstGroups.Length; i++)
                        {
                            using var group = Table(phases, Integer(firstGroups, i, context + ".phase"), "CfgCupPhase");
                            entrants += Integer(group, "teamCount", "CfgCupPhase");
                        }

                        int pool = Integer(row, "bonus", context);
                        using var bonusRates = Table(row, "bonusRate", context);
                        if (string.IsNullOrWhiteSpace(name) || entrants < 2 || pool < 0 || bonusRates.Length < 2 ||
                            points.Any(score => score < 0))
                            throw new InvalidDataException($"{context} has an invalid cup prize or points table.");
                        var rates = new float[3];
                        for (int i = 0; i < Math.Min(bonusRates.Length, rates.Length); i++)
                            rates[i] = (float)Number(bonusRates, i + 1, context + ".bonusRate");
                        if (rates.Any(rate => !(rate >= 0 && rate <= 1)))
                            throw new InvalidDataException($"{context} has an invalid cup prize rate.");
                        definitions.Add(cupId, new Cup(cupId, name, tier, entrants, pool, rates, knockout, points,
                            row.Get<string>("icon")));
                    }
                });
            }

            internal bool TryFind(int cupId, int rank, out Cup cup) =>
                definitions.TryGetValue(cupId, out cup) && rank >= 1 && rank <= cup.Entrants;
        }

        [Serializable]
        internal struct Saved
        {
            public int cupId, rank;
            public long dayTicks, claimedTicks;
            public bool read, claimed;
        }

        internal sealed class Award
        {
            internal readonly int CupId, Rank, Points;
            internal readonly string CupName, Icon;
            internal readonly long PrizePool;
            internal readonly long Cash, SponsorCash;
            internal readonly DateTime Day;
            internal bool IsRead { get; set; }
            internal DateTime? ClaimedOn { get; set; }
            internal bool IsClaimed => ClaimedOn.HasValue;
            internal bool CombinedPayment { get; }

            internal Award(Catalog.Cup cup, int rank, DateTime day, long sponsorCash, bool read, DateTime? claimedOn,
                bool combinedPayment = false)
            {
                (CupId, CupName, Rank, Day, IsRead, ClaimedOn) = (cup.Id, cup.Name, rank, day, read, claimedOn);
                (Cash, SponsorCash, Points) = (checked(cup.Prize(rank) + sponsorCash), sponsorCash, cup.Points(rank));
                (Icon, PrizePool) = (cup.Icon, cup.TotalPrize);
                CombinedPayment = combinedPayment;
            }

            internal Saved Capture() =>
                new() { cupId = CupId, rank = Rank, dayTicks = Day.Ticks, read = IsRead, claimed = IsClaimed,
                    claimedTicks = ClaimedOn?.Ticks ?? 0 };
        }

        private readonly LegacyOpeningLeague league;
        private readonly Catalog catalog;
        private readonly Dictionary<(int CupId, int Year), Award> awards = new();
        private readonly Dictionary<(int CupId, int Year), Award> history = new();
        private IEnumerable<Award> Results => awards.Values.Concat(history.Values);

        internal LegacyOpeningCupRewards(LegacyOpeningLeague league, Catalog catalog)
        {
            this.league = league;
            this.catalog = catalog;
            if (league.OriginalManager is { cupRecords: { Length: > 0 }, transactions: { } journal } source)
                ReadOriginalHistory(source, journal);
        }

        private void ReadOriginalHistory(LegacyOriginalManager source, LegacyOriginalManager.Transaction[] journal)
        {
            // Expired letters are not pending mail. Restore their receipts only where the
            // original rank and the single combined cash row on the delivery date agree.
            var payments = journal.Where(item => item.income && item.category == 0 &&
                item.title == "STRINGS.UI.SPONSOR.SPONSOR").ToLookup(item => item.date);
            foreach (var group in source.cupRecords.GroupBy(item => item.finalDay))
            {
                var delivery = new DateTime(group.Key).AddDays(1);
                if (group.Count() != 1 || payments[delivery.Ticks].Count() != 1)
                    continue;
                var result = group.Single();
                if (league.OriginalPrize(result.cup, delivery) != null ||
                    !catalog.TryFind(result.cup, result.rank, out var definition))
                    continue;
                long bonus = payments[delivery.Ticks].Single().amount - definition.Prize(result.rank);
                if (bonus < 0)
                    continue;
                var award = new Award(definition, result.rank, delivery, bonus, read: true, claimedOn: delivery,
                    combinedPayment: true);
                if (!history.TryAdd((result.cup, delivery.Year), award))
                    throw new InvalidDataException("Duplicate original cup receipt.");
            }
        }

        internal bool HasPending => awards.Values.Any(award => !award.IsClaimed);
        internal int UnreadCount => awards.Values.Count(award => !award.IsRead);

        internal Award ForEdition(int cupId, DateTime delivery) =>
            FindResult(cupId, delivery.Year) is { } award && award.Day == delivery.Date ? award : null;

        private Award FindResult(int cupId, int year) =>
            awards.TryGetValue((cupId, year), out var live) ? live :
            history.TryGetValue((cupId, year), out var previous) ? previous : null;

        internal int? RecordedRank(int cupId, int year) =>
            FindResult(cupId, year)?.Rank;

        internal Award PreviousResult(Award current) => Results
            .Where(other => other.CupId == current.CupId && other.Day < current.Day)
            .OrderByDescending(other => other.Day).FirstOrDefault();

        internal static bool InMailbox(Award award, DateTime day) =>
            award.Day <= day.Date && (!award.IsClaimed || award.Day >= day.Date.AddDays(-30));

        internal IEnumerable<Award> Visible(DateTime day) => awards.Values.Where(award => InMailbox(award, day))
            .OrderByDescending(award => award.Day).ThenBy(award => award.CupId);

        // Retain the whole settlement even if no contract was selected or the letter has expired.
        internal Award[] ResultsThrough(DateTime day) => Results.Where(award => award.Day <= day.Date)
            .OrderByDescending(award => award.Day).ThenBy(award => award.CupId).ToArray();

        internal Award RecordedAward(LegacyOpeningFinanceLedger.Entry cash)
        {
            bool bonus = cash.kind == LegacyOpeningFinanceLedger.Kind.Sponsorship;
            if (cash.amount <= 0 || (!bonus && cash.kind != LegacyOpeningFinanceLedger.Kind.TournamentPrize))
                return null;
            // Legacy rows have no edition key. Never guess between indistinguishable payments.
            Award match = null;
            foreach (var award in Results)
            {
                if (award.ClaimedOn != cash.Day || award.CombinedPayment != cash.Imported)
                    continue;
                // The original game deposited both parts together under Sponsoring.
                if (cash.Imported ? !bonus || cash.amount != award.Cash || cash.title != "STRINGS.UI.SPONSOR.SPONSOR" :
                    cash.title != (bonus ? award.CupName + "赞助" : award.CupName) ||
                    cash.amount != (bonus ? award.SponsorCash : award.Cash - award.SponsorCash))
                    continue;
                if (match != null)
                    return null;
                match = award;
            }
            return match;
        }

        internal bool TryQueue(int cupId, int rank, DateTime day, long sponsorCash)
        {
            if (day.Date < league.OpeningDate || !league.Settings.IsEmailEnabled(Email.CupSecretaryEnd) ||
                !catalog.TryFind(cupId, rank, out var definition))
                return false;
            return awards.TryAdd((cupId, day.Year), new Award(definition, rank, day.Date, sponsorCash, read: false, claimedOn: null));
        }

        internal bool TryClaim(Award award) => award != null && TryClaimOn(award, award.Day);

        internal bool TryClaimOn(Award award, DateTime date)
        {
            if (award == null || award.IsClaimed || date.Date < award.Day ||
                !awards.TryGetValue((award.CupId, award.Day.Year), out var current) || current != award)
                return false;
            league.CreditCupRewards(award, date.Date);
            award.IsRead = true;
            award.ClaimedOn = date.Date;
            return true;
        }

        internal Saved[] Capture() => awards.Values.Select(award => award.Capture()).ToArray();

        internal void Restore(Saved[] entries, DateTime checkpointDay)
        {
            foreach (var saved in entries)
            {
                DateTime day = new(saved.dayTicks);
                if (day < league.OpeningDate || day > checkpointDay || day != day.Date || (saved.claimed && !saved.read) ||
                    !catalog.TryFind(saved.cupId, saved.rank, out var definition) || FindResult(saved.cupId, day.Year) != null)
                    throw new InvalidDataException("Invalid cup rewards in opening checkpoint.");

                var original = league.OriginalPrize(saved.cupId, day);
                if (original != null && (original.prize != definition.Prize(saved.rank) ||
                    original.bonuses == null || original.sponsorIds == null ||
                    original.sponsorIds.Length != original.bonuses.Length || original.bonuses.Any(value => value < 0) ||
                    original.answered && (!saved.claimed || saved.claimedTicks != original.date)))
                    throw new InvalidDataException("Original cup payout changed.");
                long sponsorCash = original?.bonuses.Sum() ?? league.CupSponsors.SavedPrize(saved.cupId, saved.rank, day);
                // Before claim dates were saved, the journal always used the delivery date.
                if (saved.claimedTicks != 0 && (!saved.claimed || saved.claimedTicks < day.Ticks ||
                    saved.claimedTicks > checkpointDay.Date.Ticks || saved.claimedTicks % TimeSpan.TicksPerDay != 0))
                    throw new InvalidDataException("Invalid cup reward payment date.");
                DateTime? paid = saved.claimed ? new DateTime(saved.claimedTicks == 0 ? day.Ticks : saved.claimedTicks) : null;
                var award = new Award(definition, saved.rank, day, sponsorCash, saved.read, paid,
                    combinedPayment: original?.answered == true);
                awards.Add((award.CupId, day.Year), award);
                if (paid.HasValue && original?.answered != true)
                    league.CreditCupRewards(award, paid.Value);
            }
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        private LegacyOpeningCupRewards cupRewards;
        internal LegacyOpeningCupRewards CupRewards => cupRewards ??= new LegacyOpeningCupRewards(this, config.CupRewards);
        internal LegacyOpeningCupRewards.Saved[] CaptureCupRewards() => cupRewards?.Capture();
        internal bool HasPendingCupRewards => cupRewards?.HasPending == true;
        internal int CupRewardsUnread => cupRewards?.UnreadCount ?? 0;

        internal bool QueueCupRewards(int cupId, int rank, DateTime deliveryDay)
        {
            // Converted wallets and sponsor balances already include earlier tournament awards.
            if (Stage != OpeningStage.Confirmed || OriginalManager != null && deliveryDay.Date.Ticks <= OriginalManager.day ||
                !config.CupRewards.TryFind(cupId, rank, out var cup))
                return false;
            if (rank == 1 && CupRewards.ForEdition(cupId, deliveryDay) == null &&
                config.ChampionRules.TryGetValue(cup.Type, out var rule))
                ChampionAwards.Queue(cup, rule, deliveryDay);
            long sponsorCash = CupSponsors.Settle(cupId, rank, deliveryDay);
            return CupRewards.TryQueue(cupId, rank, deliveryDay, sponsorCash);
        }

        internal void AdvanceWorldCupRewardsThrough(DateTime day)
        {
            foreach (var (cupId, rank, delivery) in GetWorldCupAwardsDue(day))
                QueueCupRewards(cupId, rank, delivery);
        }

        internal void CreditCupRewards(LegacyOpeningCupRewards.Award award, DateTime paid)
        {
            _ = checked(Balance + award.Cash);
            int cupPoints = checked(CupPoints + award.Points);
            PostCash(paid, LegacyOpeningFinanceLedger.Kind.TournamentPrize, award.Cash - award.SponsorCash, award.CupName);
            PostCash(paid, LegacyOpeningFinanceLedger.Kind.Sponsorship, award.SponsorCash, award.CupName + "赞助");
            CupPoints = cupPoints;
        }
    }
}
