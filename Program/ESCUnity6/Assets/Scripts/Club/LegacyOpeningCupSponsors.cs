using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ESportsClub.Configuration;
using UnityEngine;
using XLua;
using static ESportsClub.Club.LegacyOpeningConfig;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Fixture = ESportsClub.Club.LegacyOpeningLeague.PlayerFixture;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningCupSponsors
    {
        internal const int SlotCount = 2;
        private static readonly string[] Tiers = { "MINI", "AREA", "IC", "WORLD" };
        private static readonly Lazy<Catalog> Rules = new(() => new Catalog());

        internal sealed class Offer
        {
            internal readonly int Id, SponsorId, Level, Uses;
            internal readonly string Name, Icon;
            internal readonly int[] Ranks, Prizes;

            internal Offer(LuaTable row, LuaTable sponsor)
            {
                Id = Integer(row, "id", "CfgCupSponser");
                Level = Integer(row, "level", "CfgCupSponser");
                Uses = Integer(row, "time", "CfgCupSponser");
                SponsorId = Integer(row, "sponsorId", "CfgCupSponser");
                Name = sponsor.Get<string>("nameCN");
                Icon = row.Get<string>("icon");
                Ranks = Values(row, "requirment");
                Prizes = Values(row, "prize");
                if (Uses < 1 || Ranks.Length != Tiers.Length || Prizes.Length != Tiers.Length ||
                    Ranks.Any(rank => rank < 0) || Prizes.Any(prize => prize < 0))
                    throw new InvalidDataException($"Invalid cup sponsor {Id}.");
            }

            internal int Prize(int tier, int rank) => rank <= Ranks[tier] ? Prizes[tier] : 0;
        }

        private sealed class Catalog
        {
            internal readonly Dictionary<int, Offer> Offers = new();
            internal readonly List<(int Level, int Minimum, int Maximum, int[] Counts)> Bands = new();
            internal readonly int[][] Scores;

            internal Catalog()
            {
                var file = Resources.Load<TextAsset>("Configuration/LegacyOpening/CfgSponsor.lua") ??
                    throw new FileNotFoundException("Missing original cup sponsor configuration.");
                using var lua = new LuaEnv();
                using var names = LuaConfigLoader.LoadTable(lua, file, "CfgSponsor");
                using var offers = LuaConfigLoader.LoadTable(lua, file, "CfgCupSponser");
                foreach (int id in offers.GetKeys<int>())
                {
                    using var row = Table(offers, id, "CfgCupSponser");
                    using var name = Table(names, Integer(row, "sponsorId", "CfgCupSponser"), "CfgSponsor");
                    Offers.Add(id, new Offer(row, name));
                }
                using var bands = LuaConfigLoader.LoadTable(lua, file, "CfgCupIntergral");
                foreach (int id in bands.GetKeys<int>().OrderBy(id => id))
                {
                    using var row = Table(bands, id, "CfgCupIntergral");
                    var bounds = Values(row, "inter");
                    Bands.Add((id, bounds[0], bounds[1],
                        new[] { Integer(row, "num1", "CfgCupIntergral"), Integer(row, "num2", "CfgCupIntergral") }));
                }
                using var scores = LuaConfigLoader.LoadTable(lua, file, "CfgCupSponsorScore");
                Scores = Tiers.Select(tier =>
                {
                    using var row = Table(scores, tier, "CfgCupSponsorScore");
                    return new[] { 1, 2, 4, 8, 16 }
                        .Select(rank => Integer(row, "score" + rank, "CfgCupSponsorScore")).ToArray();
                }).ToArray();
            }
        }

        [Serializable]
        internal struct Contract
        {
            public int id, remaining;
        }

        [Serializable]
        internal struct Assignment
        {
            public int edition, slot, id;
            public bool locked;
        }

        [Serializable]
        internal struct Outcome
        {
            public int edition, sponsor, rank;
            public long dayTicks;
        }

        [Serializable]
        internal sealed class Reminder
        {
            public long dayTicks;
            public int[] sponsorIds;
            public bool read, acknowledged;
        }

        [Serializable]
        internal sealed class Saved
        {
            public long monthTicks;
            public int[] firstOffers, secondOffers;
            public Contract[] contracts;
            public Assignment[] assignments;
            public Outcome[] outcomes;
            public Reminder[] reminderMails;
        }

        private readonly LegacyOpeningLeague league;
        private readonly LegacyOpeningCupRewards.Catalog cups;
        private readonly int seed;
        private readonly Dictionary<int, Assignment> assignments = new();
        private readonly Dictionary<int, Outcome> outcomes = new();
        private readonly Contract[] contracts = new Contract[SlotCount];
        private readonly int[][] offers = { Array.Empty<int>(), Array.Empty<int>() };
        private readonly List<Reminder> reminders = new();
        private DateTime offerMonth;

        private bool MailEnabled => league.Settings.IsEmailEnabled(Email.CupSponsorRemind);
        internal bool HasPendingMail => MailEnabled && reminders.Any(letter => !letter.acknowledged);
        internal int UnreadMailCount => MailEnabled ? reminders.Count(letter => !letter.read) : 0;
        internal IEnumerable<Reminder> Reminders(DateTime day) =>
            MailEnabled ? reminders.Where(letter => letter.dayTicks <= day.Date.Ticks) : Enumerable.Empty<Reminder>();

        internal IReadOnlyList<Offer> MailOffers(Reminder reminder) =>
            reminder.sponsorIds.Select(id => Rules.Value.Offers[id]).ToArray();

        internal bool MarkMailRead(Reminder reminder)
        {
            if (reminder.read || !reminders.Contains(reminder))
                return false;
            reminder.read = true;
            return true;
        }

        internal bool TryAcknowledge(Reminder reminder)
        {
            if (reminder.acknowledged || !reminders.Contains(reminder))
                return false;
            reminder.read = reminder.acknowledged = true;
            return true;
        }

        internal void ProcessCalendarDay(DateTime date)
        {
            var day = date.Date;
            if (day.Day != 1 && (day.Month != 1 || offerMonth.Year == day.Year &&
                (reminders.Any(letter => new DateTime(letter.dayTicks).Year == day.Year) || contracts.All(contract => contract.id != 0))))
                return;

            ProcessDay(day);
            if (!MailEnabled || reminders.Any(letter => new DateTime(letter.dayTicks).Year == day.Year &&
                new DateTime(letter.dayTicks).Month == day.Month))
                return;
            var sponsorIds = offers.SelectMany(slot => slot).ToArray();
            if (sponsorIds.Length != 0)
                reminders.Add(new Reminder { dayTicks = day.Ticks, sponsorIds = sponsorIds });
        }

        internal LegacyOpeningCupSponsors(LegacyOpeningLeague league, LegacyOpeningCupRewards.Catalog cups, int seed) =>
            (this.league, this.cups, this.seed) = (league, cups, seed);

        private static int[] Values(LuaTable row, string key)
        {
            using var values = Table(row, key, "cup sponsors");
            return Enumerable.Range(1, values.Length).Select(index => Integer(values, index, key)).ToArray();
        }

        private static int Tier(string type) => Array.IndexOf(Tiers, type);
        private static int Edition(int cup, DateTime date) => checked(date.Year * 1000000 + cup);

        internal int Score(DateTime day)
        {
            var earliest = new DateTime(day.Year, day.Month, 1).AddMonths(-3);
            return outcomes.Values.Where(item => item.dayTicks >= earliest.Ticks && item.dayTicks <= day.Date.Ticks)
                .Sum(item =>
                {
                    if (!cups.TryFind(item.edition % 1000000, item.rank, out var cup))
                        return 0;
                    int rankBand = item.rank switch { 1 => 0, 2 => 1, <= 4 => 2, <= 8 => 3, <= 16 => 4, _ => -1 };
                    return rankBand < 0 ? 0 : Rules.Value.Scores[Tier(cup.Type)][rankBand];
                });
        }

        internal void ProcessDay(DateTime day)
        {
            var month = new DateTime(day.Year, day.Month, 1);
            if (month <= offerMonth)
                return;
            var rules = Rules.Value;
            int score = Math.Min(Score(day), rules.Bands[^1].Maximum);
            var band = rules.Bands.Single(item => score >= item.Minimum && score <= item.Maximum);
            var available = rules.Offers.Values.Where(offer => offer.Level <= band.Level &&
                contracts.All(contract => contract.id != offer.Id)).OrderBy(offer => offer.Id).ToList();
            var random = new System.Random(unchecked(seed ^ (month.Year * 397 + month.Month) ^ 0x2b3471));
            for (int slot = 0; slot < SlotCount; slot++)
            {
                var selected = new List<int>();
                if (contracts[slot].id == 0)
                    for (int i = 0; i < band.Counts[slot] && available.Count > 0; i++)
                    {
                        int index = random.Next(available.Count);
                        selected.Add(available[index].Id);
                        available.RemoveAt(index);
                    }
                offers[slot] = selected.ToArray();
            }
            offerMonth = month;
        }

        internal IReadOnlyList<Offer> Offers(int slot) => offers[slot].Select(id => Rules.Value.Offers[id]).ToArray();

        internal (Offer Offer, int Remaining) Active(int slot)
        {
            var value = contracts[slot];
            return value.id == 0 ? (null, 0) : (Rules.Value.Offers[value.id], value.remaining);
        }

        internal bool TrySign(int slot, int id, DateTime day)
        {
            ProcessDay(day);
            if (slot < 0 || slot >= SlotCount || contracts[slot].id != 0 || !offers[slot].Contains(id))
                return false;
            contracts[slot] = new Contract { id = id, remaining = Rules.Value.Offers[id].Uses };
            offers[slot] = Array.Empty<int>();
            return true;
        }

        internal int Selected(Fixture fixture) => assignments.TryGetValue(fixture.SeasonId, out var assignment)
            ? assignment.slot : contracts[0].id == 0 ? -1 : 0;

        internal bool CanSelect(Fixture fixture) => fixture is { IsCup: true } &&
            !outcomes.ContainsKey(fixture.SeasonId) &&
            (!assignments.TryGetValue(fixture.SeasonId, out var assignment) || !assignment.locked) &&
            !league.HasStartedCupEdition(fixture.SeasonId);

        internal bool TrySelect(Fixture fixture, int slot)
        {
            if (!CanSelect(fixture) || slot < -1 || slot >= SlotCount || (slot >= 0 && contracts[slot].id == 0))
                return false;
            assignments[fixture.SeasonId] = new Assignment
                { edition = fixture.SeasonId, slot = slot, id = slot < 0 ? 0 : contracts[slot].id };
            return true;
        }

        internal void Lock(Fixture fixture)
        {
            if (!CanSelect(fixture))
                return;
            if (!assignments.TryGetValue(fixture.SeasonId, out var assignment))
            {
                int slot = Selected(fixture);
                assignment = new Assignment { edition = fixture.SeasonId, slot = slot, id = slot < 0 ? 0 : contracts[slot].id };
            }
            assignment.locked = true;
            assignments[fixture.SeasonId] = assignment;
        }

        internal (int Rank, int Cash) Terms(Offer offer, Fixture fixture)
        {
            if (!cups.TryFind(fixture.CompetitionId, 1, out var cup))
                return (0, 0);
            int tier = Tier(cup.Type);
            return (offer.Ranks[tier], offer.Prizes[tier]);
        }

        internal long Settle(int cupId, int rank, DateTime day)
        {
            int edition = Edition(cupId, day);
            if (outcomes.TryGetValue(edition, out var existing))
                return Prize(existing);
            int sponsor = 0;
            if (assignments.Remove(edition, out var assignment) && assignment.locked && assignment.slot >= 0 &&
                assignment.id == contracts[assignment.slot].id)
            {
                sponsor = assignment.id;
                ref var contract = ref contracts[assignment.slot];
                if (--contract.remaining == 0)
                    contract = default;
            }
            var outcome = new Outcome { edition = edition, rank = rank, dayTicks = day.Date.Ticks, sponsor = sponsor };
            outcomes.Add(edition, outcome);
            return Prize(outcome);
        }

        private long Prize(Outcome outcome) =>
            outcome.sponsor != 0 && cups.TryFind(outcome.edition % 1000000, outcome.rank, out var cup)
                ? Rules.Value.Offers[outcome.sponsor].Prize(Tier(cup.Type), outcome.rank) : 0;

        internal long SavedPrize(int cupId, int rank, DateTime day) =>
            outcomes.TryGetValue(Edition(cupId, day), out var outcome) && outcome.rank == rank && outcome.dayTicks == day.Ticks
                ? Prize(outcome) : 0;

        internal int? RecordedRank(int cupId, DateTime day) =>
            outcomes.TryGetValue(Edition(cupId, day), out var outcome) && outcome.dayTicks == day.Date.Ticks ? outcome.rank : null;

        internal Saved Capture() => new()
        {
            monthTicks = offerMonth.Ticks, firstOffers = offers[0], secondOffers = offers[1],
            contracts = contracts.ToArray(), assignments = assignments.Values.ToArray(), outcomes = outcomes.Values.ToArray(),
            reminderMails = reminders.ToArray()
        };

        internal void Restore(Saved saved, DateTime day)
        {
            var month = new DateTime(saved.monthTicks);
            if (month.Day != 1 || month != month.Date || month > day.Date || saved.contracts?.Length != SlotCount)
                throw new InvalidDataException("Invalid cup sponsor checkpoint.");
            offerMonth = month;
            var definitions = Rules.Value.Offers;
            var used = new HashSet<int>();
            for (int slot = 0; slot < SlotCount; slot++)
            {
                var contract = saved.contracts[slot];
                if (contract.id == 0 ? contract.remaining != 0 :
                    !definitions.TryGetValue(contract.id, out var offer) || contract.remaining < 1 ||
                    contract.remaining > offer.Uses || !used.Add(contract.id))
                    throw new InvalidDataException("Invalid saved cup sponsor contract.");
                contracts[slot] = contract;
            }
            offers[0] = saved.firstOffers ?? Array.Empty<int>();
            offers[1] = saved.secondOffers ?? Array.Empty<int>();
            foreach (int id in offers.SelectMany(list => list))
                if (!definitions.ContainsKey(id) || !used.Add(id))
                    throw new InvalidDataException("Invalid saved cup sponsor offers.");
            foreach (var outcome in saved.outcomes ?? Array.Empty<Outcome>())
            {
                var delivered = new DateTime(outcome.dayTicks);
                int id = outcome.edition % 1000000;
                if (delivered != delivered.Date || delivered < league.OpeningDate || delivered > day ||
                    outcome.edition != Edition(id, delivered) || !cups.TryFind(id, outcome.rank, out _) ||
                    (outcome.sponsor != 0 && !definitions.ContainsKey(outcome.sponsor)) ||
                    !outcomes.TryAdd(outcome.edition, outcome))
                    throw new InvalidDataException("Invalid saved cup sponsor settlement.");
            }
            foreach (var assignment in saved.assignments ?? Array.Empty<Assignment>())
            {
                int year = assignment.edition / 1000000;
                if (year < league.OpeningDate.Year || year > day.Year ||
                    !cups.TryFind(assignment.edition % 1000000, 1, out _) ||
                    assignment.slot < -1 || assignment.slot >= SlotCount ||
                    (assignment.slot == -1 ? assignment.id != 0 : !definitions.ContainsKey(assignment.id)) ||
                    outcomes.ContainsKey(assignment.edition) || !assignments.TryAdd(assignment.edition, assignment))
                    throw new InvalidDataException("Invalid saved cup sponsor assignment.");
            }
            var months = new HashSet<(int Year, int Month)>();
            foreach (var reminder in saved.reminderMails ?? Array.Empty<Reminder>())
            {
                var delivery = new DateTime(reminder.dayTicks);
                if (delivery != delivery.Date || delivery < league.OpeningDate || delivery > day.Date ||
                    (delivery.Month != 1 && delivery.Day != 1) || delivery > offerMonth.AddMonths(1).AddDays(-1) ||
                    reminder.sponsorIds is not { Length: > 0 } ||
                    reminder.sponsorIds.Distinct().Count() != reminder.sponsorIds.Length ||
                    reminder.sponsorIds.Any(id => !definitions.ContainsKey(id)) ||
                    (reminder.acknowledged && !reminder.read) || !months.Add((delivery.Year, delivery.Month)))
                    throw new InvalidDataException("Invalid saved cup sponsor letter.");
                reminders.Add(reminder);
            }
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        private LegacyOpeningCupSponsors cupSponsors;
        internal LegacyOpeningCupSponsors CupSponsors => cupSponsors ??= new LegacyOpeningCupSponsors(this, config.CupRewards, gameSeed);
        internal LegacyOpeningCupSponsors.Saved CaptureCupSponsors() => cupSponsors?.Capture();
        internal bool HasStartedCupEdition(int edition) =>
            matchResults.Keys.Concat(seriesGames.Keys).Any(fixture => fixture.IsCup && fixture.SeasonId == edition);

        internal void RestoreCupSponsors(LegacyOpeningCupSponsors.Saved saved, DateTime day)
        {
            if (saved == null || (saved.monthTicks == 0 && !(saved.contracts?.Length > 0) &&
                !(saved.firstOffers?.Length > 0) && !(saved.secondOffers?.Length > 0) &&
                !(saved.assignments?.Length > 0) && !(saved.outcomes?.Length > 0) && !(saved.reminderMails?.Length > 0)))
                return;
            CupSponsors.Restore(saved, day);
        }
    }
}
