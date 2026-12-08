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
                internal readonly string Name, Type;
                private readonly float[] cashRates;
                private readonly long prizePool;
                private readonly bool finalKnockout;
                private readonly int[] tierPoints;

                internal Cup(int id, string name, string type, int entrants, long prizePool, float[] cashRates,
                    bool finalKnockout, int[] tierPoints)
                {
                    Id = id;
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

            internal Catalog(LuaTable scope)
            {
                using var scores = Table(scope, "CfgCupScore", "CfgCompetition.lua");
                using var phases = Table(scope, "CfgCupPhase", "CfgCompetition.lua");
                using var cups = Table(scope, "CfgCup", "CfgCompetition.lua");
                int[] rankBands = { 1, 2, 4, 8, 16 };
                cups.ForEach<int, LuaTable>((cupId, row) =>
                {
                    using (row)
                    {
                        if (row.Get<string>("game") != "MOBA")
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
                        definitions.Add(cupId, new Cup(cupId, name, tier, entrants, pool, rates, knockout, points));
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
            public long dayTicks;
            public bool read, claimed;
        }

        internal sealed class Award
        {
            internal readonly int CupId, Rank, Points;
            internal readonly string CupName;
            internal readonly long Cash, SponsorCash;
            internal readonly DateTime Day;
            internal bool IsRead { get; set; }
            internal bool IsClaimed { get; set; }

            internal Award(Catalog.Cup cup, int rank, DateTime day, long sponsorCash, bool read, bool claimed)
            {
                (CupId, CupName, Rank, Day, IsRead, IsClaimed) = (cup.Id, cup.Name, rank, day, read, claimed);
                (Cash, SponsorCash, Points) = (checked(cup.Prize(rank) + sponsorCash), sponsorCash, cup.Points(rank));
            }

            internal Saved Capture() =>
                new() { cupId = CupId, rank = Rank, dayTicks = Day.Ticks, read = IsRead, claimed = IsClaimed };
        }

        private readonly LegacyOpeningLeague league;
        private readonly Catalog catalog;
        private readonly Dictionary<(int CupId, int Year), Award> awards = new();

        internal LegacyOpeningCupRewards(LegacyOpeningLeague league, Catalog catalog)
        {
            this.league = league;
            this.catalog = catalog;
        }

        internal bool HasPending => awards.Values.Any(award => !award.IsClaimed);
        internal int UnreadCount => awards.Values.Count(award => !award.IsRead);

        internal int? RecordedRank(int cupId, int year) =>
            awards.TryGetValue((cupId, year), out var award) ? award.Rank : null;

        internal IEnumerable<Award> Visible(DateTime day) => awards.Values.Where(award =>
            award.Day <= day.Date && (!award.IsClaimed || award.Day >= day.Date.AddDays(-30)))
            .OrderByDescending(award => award.Day).ThenBy(award => award.CupId);

        internal bool TryQueue(int cupId, int rank, DateTime day, long sponsorCash)
        {
            if (day.Date < league.OpeningDate || !league.Settings.IsEmailEnabled(Email.CupSecretaryEnd) ||
                !catalog.TryFind(cupId, rank, out var definition))
                return false;
            return awards.TryAdd((cupId, day.Year), new Award(definition, rank, day.Date, sponsorCash, read: false, claimed: false));
        }

        internal bool TryClaim(Award award)
        {
            if (award == null || award.IsClaimed ||
                !awards.TryGetValue((award.CupId, award.Day.Year), out var current) || current != award)
                return false;
            league.CreditCupRewards(award);
            award.IsRead = award.IsClaimed = true;
            return true;
        }

        internal Saved[] Capture() => awards.Values.Select(award => award.Capture()).ToArray();

        internal void Restore(Saved[] entries, DateTime checkpointDay)
        {
            foreach (var saved in entries)
            {
                DateTime day = new(saved.dayTicks);
                if (day < league.OpeningDate || day > checkpointDay || day != day.Date || (saved.claimed && !saved.read) ||
                    !catalog.TryFind(saved.cupId, saved.rank, out var definition) || awards.ContainsKey((saved.cupId, day.Year)))
                    throw new InvalidDataException("Invalid cup rewards in opening checkpoint.");

                long sponsorCash = league.CupSponsors.SavedPrize(saved.cupId, saved.rank, day);
                var award = new Award(definition, saved.rank, day, sponsorCash, saved.read, saved.claimed);
                awards.Add((award.CupId, day.Year), award);
                if (award.IsClaimed)
                    league.CreditCupRewards(award);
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
            if (Stage != OpeningStage.Confirmed || !config.CupRewards.TryFind(cupId, rank, out _))
                return false;
            long sponsorCash = CupSponsors.Settle(cupId, rank, deliveryDay);
            return CupRewards.TryQueue(cupId, rank, deliveryDay, sponsorCash);
        }

        internal void AdvanceWorldCupRewardsThrough(DateTime day)
        {
            foreach (var (cupId, rank, delivery) in GetWorldCupAwardsDue(day))
                QueueCupRewards(cupId, rank, delivery);
        }

        internal void CreditCupRewards(LegacyOpeningCupRewards.Award award)
        {
            _ = checked(Balance + award.Cash);
            int cupPoints = checked(CupPoints + award.Points);
            PostCash(award.Day, LegacyOpeningFinanceLedger.Kind.TournamentPrize, award.Cash - award.SponsorCash, award.CupName);
            PostCash(award.Day, LegacyOpeningFinanceLedger.Kind.Sponsorship, award.SponsorCash, award.CupName + "赞助");
            CupPoints = cupPoints;
        }
    }
}
