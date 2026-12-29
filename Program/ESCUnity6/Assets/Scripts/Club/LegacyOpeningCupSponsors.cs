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
            internal readonly string Icon;
            internal readonly int BrandId;
            internal string DisplayName => LegacyOpeningLeagueSponsors.SponsorLabel(BrandId);
            internal readonly int[] Ranks, Prizes;

            internal Offer(LuaTable row)
            {
                Id = Integer(row, "id", "CfgCupSponser");
                Level = Integer(row, "level", "CfgCupSponser");
                Uses = Integer(row, "time", "CfgCupSponser");
                SponsorId = Integer(row, "sponsorId", "CfgCupSponser");
                Icon = row.Get<string>("icon");
                BrandId = LegacyOpeningLeagueSponsors.ReadBrand(row, Icon);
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
                using var offers = LuaConfigLoader.LoadTable(lua, file, "CfgCupSponser");
                foreach (int id in offers.GetKeys<int>())
                {
                    using var row = Table(offers, id, "CfgCupSponser");
                    Offers.Add(id, new Offer(row));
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

        // A January refill can reuse an ID. Only its latest letter can open that offer.
        internal (int Slot, int Index, bool Signed)? MailTarget(Reminder reminder, int id, DateTime day)
        {
            var month = new DateTime(day.Year, day.Month, 1);
            if (reminder == null || id == 0 || month != offerMonth ||
                reminder.dayTicks < month.Ticks || reminder.dayTicks > day.Date.Ticks ||
                !reminders.Contains(reminder) || !reminder.sponsorIds.Contains(id) ||
                reminders.Any(next => next.dayTicks > reminder.dayTicks && next.dayTicks <= day.Date.Ticks &&
                    next.sponsorIds.Contains(id)))
                return null;
            for (int slot = 0; slot < SlotCount; slot++)
            {
                if (contracts[slot].id == id)
                    return (slot, 0, true);
                if (contracts[slot].id != 0)
                    continue;
                int index = Array.IndexOf(offers[slot], id);
                if (index >= 0)
                    return (slot, index, false);
            }
            return null;
        }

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
            if (day <= league.OpeningDate || (day.Day != 1 && day.Month != 1) || day < offerMonth)
                return;

            ProcessDay(day);
            var previous = reminders.LastOrDefault(letter => letter.dayTicks >= offerMonth.Ticks);
            if (previous != null && previous.dayTicks >= day.Ticks)
                return;

            // EMSponsorManager.Continue also replenishes exhausted slots during January.
            // Keep the other slot and its letter intact, even when mail is switched off.
            int[] sponsorIds;
            if (day.Month == 1 && day.Day > 1 && HasEmptySlot &&
                HasSponsoredResult(previous?.dayTicks ?? offerMonth.Ticks, day.Ticks))
                sponsorIds = DrawOffers(day, refill: true);
            else if (previous == null)
                sponsorIds = offers.SelectMany(slot => slot).ToArray();
            else
                return;

            if (!MailEnabled)
                return;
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

        internal static DateTime ScoreStart(DateTime day) => new DateTime(day.Year, day.Month, 1).AddMonths(-3);

        internal int Score(DateTime day)
        {
            var earliest = ScoreStart(day);
            int first = earliest.Year * 100 + earliest.Month;
            int last = day.Year * 100 + day.Month;
            int imported = league.OriginalManager?.sponsorScores?.Where(item => item.month >= first && item.month <= last)
                .Sum(item => item.points) ?? 0;
            return checked(imported + outcomes.Values.Where(item => item.dayTicks >= earliest.Ticks && item.dayTicks <= day.Date.Ticks)
                .Sum(item =>
                {
                    if (!cups.TryFind(item.edition % 1000000, item.rank, out var cup))
                        return 0;
                    int rankBand = item.rank switch { 1 => 0, 2 => 1, <= 4 => 2, <= 8 => 3, <= 16 => 4, _ => -1 };
                    return rankBand < 0 ? 0 : Rules.Value.Scores[Tier(cup.Type)][rankBand];
                }));
        }

        private static (int Level, int Minimum, int Maximum, int[] Counts) Band(int points)
        {
            var bands = Rules.Value.Bands;
            int score = Math.Min(points, bands[^1].Maximum);
            return bands.Single(item => score >= item.Minimum && score <= item.Maximum);
        }

        internal static int Attraction(int points) => Band(points).Level;

        private bool HasEmptySlot => Enumerable.Range(0, SlotCount)
            .Any(slot => contracts[slot].id == 0 && offers[slot].Length == 0);

        private bool HasSponsoredResult(long after, long through) => outcomes.Values.Any(item =>
            item.sponsor != 0 && item.dayTicks > after && item.dayTicks <= through);

        internal void ProcessDay(DateTime day)
        {
            var month = new DateTime(day.Year, day.Month, 1);
            if (day.Date <= league.OpeningDate || month <= offerMonth)
                return;
            DrawOffers(day, refill: false);
            offerMonth = month;
        }

        // Only the calendar issues offers. Reading the home badge or opening Business must be side-effect free.
        internal int AvailableOfferCount => offers.Sum(slot => slot.Length);

        private int[] DrawOffers(DateTime day, bool refill)
        {
            var month = new DateTime(day.Year, day.Month, 1);
            var drawn = new List<int>();
            var rules = Rules.Value;
            var band = Band(Score(day));
            var available = rules.Offers.Values.Where(offer => offer.Level <= band.Level &&
                contracts.All(contract => contract.id != offer.Id) &&
                (!refill || offers.All(slot => !slot.Contains(offer.Id)))).OrderBy(offer => offer.Id).ToList();
            var random = new System.Random(unchecked(seed ^ (month.Year * 397 + month.Month) ^ 0x2b3471 ^ (refill ? day.Day : 0)));
            for (int slot = 0; slot < SlotCount; slot++)
            {
                if (refill && (contracts[slot].id != 0 || offers[slot].Length != 0))
                    continue;
                var selected = new List<int>();
                if (contracts[slot].id == 0)
                    for (int i = 0; i < band.Counts[slot] && available.Count > 0; i++)
                    {
                        int index = random.Next(available.Count);
                        selected.Add(available[index].Id);
                        available.RemoveAt(index);
                    }
                offers[slot] = selected.ToArray();
                drawn.AddRange(selected);
            }
            return drawn.ToArray();
        }

        internal IReadOnlyList<Offer> Offers(int slot) => offers[slot].Select(id => Rules.Value.Offers[id]).ToArray();
        internal bool HasAvailableOffers => offers.Any(slot => slot.Length > 0);

        internal (Offer Offer, int Remaining) Active(int slot)
        {
            var value = contracts[slot];
            return value.id == 0 ? (null, 0) : (Rules.Value.Offers[value.id], value.remaining);
        }

        internal bool TrySign(int slot, int id, DateTime day)
        {
            if (slot < 0 || slot >= SlotCount || contracts[slot].id != 0 ||
                offerMonth != new DateTime(day.Year, day.Month, 1) || !offers[slot].Contains(id))
                return false;
            // Older checkpoints may still reference the previous contract in this empty slot.
            ClearSelections(slot);
            contracts[slot] = new Contract { id = id, remaining = Rules.Value.Offers[id].Uses };
            offers[slot] = Array.Empty<int>();
            return true;
        }

        private void ClearSelections(int slot)
        {
            // Keep explicit "none" and the draft lock. Removing the entry would default to slot zero.
            foreach (var previous in assignments.Values.Where(value => value.slot == slot).ToArray())
                assignments[previous.edition] = new Assignment
                    { edition = previous.edition, slot = -1, locked = previous.locked };
        }

        internal int Selected(Fixture fixture)
        {
            if (assignments.TryGetValue(fixture.SeasonId, out var assignment))
                return assignment.slot >= 0 && contracts[assignment.slot].id == assignment.id ? assignment.slot : -1;
            return contracts[0].id != 0 && CanSelect(fixture) ? 0 : -1;
        }

        internal bool TrySignForCup(Fixture fixture, int slot, int id, DateTime day)
        {
            if (!CanSelect(fixture) || !TrySign(slot, id, day))
                return false;
            Assign(fixture, slot);
            return true;
        }

        internal bool TrySignKeepingSelection(Fixture fixture, int slot, int id, DateTime day)
        {
            if (!CanSelect(fixture))
                return false;
            int previous = Selected(fixture);
            if (!TrySign(slot, id, day))
                return false;
            // Signing slot zero otherwise changes an implicit "none" to the default sponsor.
            if (Selected(fixture) != previous)
                Assign(fixture, previous);
            return true;
        }

        internal bool CanSelect(Fixture fixture) => fixture is { IsCup: true } &&
            !outcomes.ContainsKey(fixture.SeasonId) &&
            (!assignments.TryGetValue(fixture.SeasonId, out var assignment) || !assignment.locked) &&
            !league.HasStartedCupEdition(fixture.SeasonId);

        internal bool TrySelect(Fixture fixture, int slot)
        {
            if (!CanSelect(fixture) || slot < -1 || slot >= SlotCount || (slot >= 0 && contracts[slot].id == 0))
                return false;
            Assign(fixture, slot);
            return true;
        }

        private void Assign(Fixture fixture, int slot) =>
            assignments[fixture.SeasonId] = new Assignment
                { edition = fixture.SeasonId, slot = slot, id = slot < 0 ? 0 : contracts[slot].id };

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

        internal int CupTier(Fixture fixture) => fixture == null ? -1 : TierForCup(fixture.CompetitionId);

        internal int TierForCup(int cupId) => cups.TryFind(cupId, 1, out var cup) ? Tier(cup.Type) : -1;

        internal (int Rank, int Cash) Terms(Offer offer, Fixture fixture)
        {
            int tier = CupTier(fixture);
            if (tier < 0)
                return (0, 0);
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
                {
                    contract = default;
                    ClearSelections(assignment.slot);
                }
            }
            var outcome = new Outcome { edition = edition, rank = rank, dayTicks = day.Date.Ticks, sponsor = sponsor };
            outcomes.Add(edition, outcome);
            // Settle is called repeatedly as the calendar advances. Count only the first edition result.
            league.Training.RecordPotentialCup(cupId, TierForCup(cupId) + 1, rank, day);
            return Prize(outcome);
        }

        private long Prize(Outcome outcome) =>
            outcome.sponsor != 0 && cups.TryFind(outcome.edition % 1000000, outcome.rank, out var cup)
                ? Rules.Value.Offers[outcome.sponsor].Prize(Tier(cup.Type), outcome.rank) : 0;

        // CupPersonalEnd.SponsorID stores the offer id, not the brand or the active contract slot.
        internal static string OriginalRewardBrand(int offerId) =>
            Rules.Value.Offers.TryGetValue(offerId, out var offer) ? offer.DisplayName : null;

        internal (Offer Sponsor, int Target, int Bonus) Receipt(int cupId, int rank, DateTime day)
        {
            if (!outcomes.TryGetValue(Edition(cupId, day), out var outcome) || outcome.rank != rank ||
                outcome.dayTicks != day.Ticks || outcome.sponsor == 0 || !cups.TryFind(cupId, rank, out var cup))
                return (null, 0, 0);
            var offer = Rules.Value.Offers[outcome.sponsor];
            int tier = Tier(cup.Type);
            return (offer, offer.Ranks[tier], offer.Prizes[tier]);
        }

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
            var months = new Dictionary<(int Year, int Month), long>();
            foreach (var reminder in saved.reminderMails ?? Array.Empty<Reminder>())
            {
                var delivery = new DateTime(reminder.dayTicks);
                var key = (delivery.Year, delivery.Month);
                bool repeat = months.TryGetValue(key, out long previous);
                if (delivery != delivery.Date || delivery < league.OpeningDate || delivery > day.Date ||
                    (delivery.Month != 1 && delivery.Day != 1) || delivery > offerMonth.AddMonths(1).AddDays(-1) ||
                    reminder.sponsorIds is not { Length: > 0 } ||
                    reminder.sponsorIds.Distinct().Count() != reminder.sponsorIds.Length ||
                    reminder.sponsorIds.Any(id => !definitions.ContainsKey(id)) ||
                    (reminder.acknowledged && !reminder.read) ||
                    (repeat && (delivery.Month != 1 || !HasSponsoredResult(previous, delivery.Ticks))))
                    throw new InvalidDataException("Invalid saved cup sponsor letter.");
                months[key] = delivery.Ticks;
                reminders.Add(reminder);
            }
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        private LegacyOpeningCupSponsors cupSponsors;
        internal LegacyOpeningCupSponsors CupSponsors => cupSponsors ??= new LegacyOpeningCupSponsors(this, config.CupRewards, gameSeed);
        internal LegacyOpeningCupSponsors.Saved CaptureCupSponsors() => cupSponsors?.Capture();
        internal bool HasStartedCupEdition(int edition) => GameType == Game.FPS
            ? AllFpsGames().Any(game => game.Fixture.IsCup && game.Fixture.SeasonId == edition)
            : matchResults.Keys.Concat(seriesGames.Keys).Any(fixture => fixture.IsCup && fixture.SeasonId == edition);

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
