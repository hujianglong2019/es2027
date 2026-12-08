using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using UnityRandom = UnityEngine.Random;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningAging
    {
        [Serializable]
        internal sealed class Saved
        {
            public long throughTicks;
            public Entry[] entries;
        }

        [Serializable]
        internal struct Entry
        {
            public int memberId, year;
            public float[] annualRates, lastReduction;
        }

        private sealed class MemberAging
        {
            internal readonly int Year;
            internal readonly IReadOnlyList<float> AnnualRates, LastReduction;

            internal MemberAging(int year, IReadOnlyList<float> annualRates, IReadOnlyList<float> lastReduction) =>
                (Year, AnnualRates, LastReduction) = (year, annualRates, lastReduction);
        }

        private readonly LegacyOpeningLeague league;
        private readonly LegacyStarterDevelopmentRules.Catalog catalog;
        private readonly int seed;
        private readonly Dictionary<int, MemberAging> members = new();
        private DateTime through;

        internal LegacyOpeningAging(LegacyOpeningLeague league, LegacyStarterDevelopmentRules.Catalog catalog, int seed)
        {
            this.league = league;
            this.catalog = catalog;
            this.seed = seed;
            through = league.OpeningDate;
        }

        internal void AdvanceOn(DateTime day)
        {
            day = day.Date;
            if (league.Stage != LegacyOpeningLeague.OpeningStage.Confirmed || day <= through)
                return;

            through = day;
            if (day.Day != 15 && day.DayOfYear != 1)
                return;

            var owned = league.AllPlayerMembers.ToArray();
            foreach (int departed in members.Keys.Except(owned.Select(member => member.Id)).ToArray())
                members.Remove(departed);

            foreach (var member in owned)
            {
                if (league.JoinedThroughTransferAfterAgingOn(member.Id, day))
                    continue;
                var state = members.GetValueOrDefault(member.Id);
                if (state?.Year != day.Year)
                    state = new MemberAging(day.Year, RollAnnualRates(member, day.Year),
                        state?.LastReduction ?? Array.Empty<float>());
                if (day.Day == 15 && state.AnnualRates.Count != 0)
                    state = new MemberAging(state.Year, state.AnnualRates, ApplyMonthlyReduction(member, state.AnnualRates));
                if (state.AnnualRates.Count != 0 || state.LastReduction.Count != 0)
                    members[member.Id] = state;
            }
        }

        internal IReadOnlyList<float> GetTrainingAgingReduction(int memberId, DateTime started, DateTime completed)
        {
            bool showReduction = (started.Day < 16 && completed.Day >= 16) ||
                (started.Day >= 16 && completed.Day >= 16 && started.Month < completed.Month);
            return showReduction && members.TryGetValue(memberId, out var state) ? state.LastReduction : Array.Empty<float>();
        }

        internal IReadOnlyList<float> RollAnnualRates(Member member, int year)
        {
            var draft = member.Draft;
            if (year == league.OpeningDate.Year)
                return draft.Development.AbilityAging;
            if (!catalog.TryGetAging(year - draft.PlayerIdentity.BirthDate.Year, out var band))
                return Array.Empty<float>();

            var rates = new float[draft.Abilities.Count];
            var ambient = UnityRandom.state;
            try
            {
                UnityRandom.InitState(unchecked((seed * 397 ^ member.Id) * 397 ^ year));
                for (int index = 0; index < rates.Length; index++)
                    rates[index] = UnityRandom.Range(band.Min, band.Max);
            }
            finally
            {
                UnityRandom.state = ambient;
            }
            return Array.AsReadOnly(rates);
        }

        private IReadOnlyList<float> ApplyMonthlyReduction(Member member, IReadOnlyList<float> annualRates)
        {
            var draft = member.Draft;
            var abilities = draft.Abilities.ToArray();
            var reductions = new float[abilities.Length];
            float threshold = AbilityThreshold(draft);
            bool changed = false;
            for (int index = 0; index < abilities.Length; index++)
            {
                float reduction = MonthlyReduction(abilities[index], annualRates[index], threshold);
                if (reduction == 0f)
                    continue;
                abilities[index] -= reduction;
                reductions[index] = reduction;
                changed = true;
            }
            if (changed)
                league.ReplaceTrainingMember(member, member.Experience, Array.AsReadOnly(abilities), draft.Endurance);
            return Array.AsReadOnly(reductions);
        }

        // The original divides the integer potential before applying the 60 percent threshold.
        internal static float AbilityThreshold(LegacyStarterRoster.Starter draft) =>
            (draft.Potential / draft.Abilities.Count) * 0.6f;

        internal static float MonthlyReduction(float ability, float annualRate, float threshold) =>
            annualRate > 0f && ability > threshold ? annualRate / 12f : 0f;

        internal Saved Capture()
        {
            return new Saved
            {
                throughTicks = through.Ticks,
                entries = league.AllPlayerMembers.OrderBy(member => member.Id).Where(member => members.ContainsKey(member.Id))
                    .Select(member =>
                    {
                        var state = members[member.Id];
                        return new Entry
                        {
                            memberId = member.Id, year = state.Year, annualRates = state.AnnualRates.ToArray(),
                            lastReduction = state.LastReduction.ToArray()
                        };
                    }).ToArray()
            };
        }

        internal void Restore(Saved saved, DateTime checkpoint)
        {
            checkpoint = checkpoint.Date;
            if (saved == null || (saved.throughTicks == 0 && (saved.entries?.Length ?? 0) == 0))
            {
                through = checkpoint;
                return;
            }

            if (saved.throughTicks < league.OpeningDate.Ticks || saved.throughTicks > checkpoint.Ticks ||
                saved.throughTicks % TimeSpan.TicksPerDay != 0)
                throw new InvalidDataException("Invalid player aging checkpoint date.");

            var restoredThrough = new DateTime(saved.throughTicks);
            var owned = league.AllPlayerMembers.ToDictionary(member => member.Id);
            foreach (var entry in saved.entries ?? Array.Empty<Entry>())
            {
                if (!owned.TryGetValue(entry.memberId, out var member) ||
                    entry.year < league.OpeningDate.Year || entry.year > restoredThrough.Year)
                    throw new InvalidDataException("Invalid player aging checkpoint member.");
                int count = member.Draft.Abilities.Count;
                if (!members.TryAdd(entry.memberId, new MemberAging(entry.year,
                    ValidateValues(entry.annualRates, count), ValidateValues(entry.lastReduction, count))))
                    throw new InvalidDataException("Duplicate player aging checkpoint member.");
            }
            through = restoredThrough;
        }

        private static IReadOnlyList<float> ValidateValues(float[] values, int count)
        {
            if (values == null || values.Length == 0)
                return Array.Empty<float>();
            if (values.Length != count || values.Any(value => !float.IsFinite(value) || value < 0f))
                throw new InvalidDataException("Invalid player aging checkpoint values.");
            return Array.AsReadOnly((float[])values.Clone());
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        private LegacyOpeningAging aging;
        internal LegacyOpeningAging Aging => aging ??= new LegacyOpeningAging(this, config.StarterRules.Development, unitySeed);
    }
}
