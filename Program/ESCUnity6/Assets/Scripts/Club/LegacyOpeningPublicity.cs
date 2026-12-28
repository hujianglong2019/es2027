using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ESportsClub.Configuration;
using UnityEngine;
using XLua;
using static ESportsClub.Club.LegacyOpeningConfig;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningPublicity
    {
        internal enum Audience { Sponsor, Player, Club, Audience }

        internal sealed class Platform
        {
            internal readonly int Id, RequiredLevel, Cost;
            internal readonly string Icon;
            internal readonly int[] Profit;
            internal readonly float[] Factors;

            internal Platform(int id, LuaTable row)
            {
                Id = id;
                RequiredLevel = Integer(row, "lockLevel", "CfgMediaPublicity");
                Cost = Integer(row, "cost", "CfgMediaPublicity");
                Icon = row.Get<string>("icon");
                Profit = Integers(row, "profit", "CfgMediaPublicity");
                using var factors = Table(row, "userFactor", "CfgMediaPublicity");
                Factors = Enumerable.Range(1, 4).Select(i => (float)Number(factors, i, "userFactor")).ToArray();
            }

            internal int Gain(int index, int roll, float strength, float factor, int weeks) =>
                (int)(roll * Factors[index] * strength * factor * weeks);
        }

        private sealed class Rules
        {
            internal readonly Platform[] Platforms;
            internal readonly (int Min, int Max, float Salary, float Transfer, float Followers)[] Levels;
            internal readonly float[] RepeatFactors;
            internal readonly int StrongGain;

            internal Rules()
            {
                using var lua = new LuaEnv();
                using var scope = LuaConfigLoader.LoadScope(lua,
                    Resources.Load<TextAsset>("Configuration/LegacyOpening/CfgMediaPublicity.lua"));
                using var platforms = Table(scope, "CfgMediaPublicity", "media");
                Platforms = Enumerable.Range(1, platforms.Length).Select(id =>
                {
                    using var row = Table(platforms, id, "CfgMediaPublicity");
                    return new Platform(id, row);
                }).ToArray();
                using var levels = Table(scope, "CfgImpressionLevel", "media");
                Levels = Enumerable.Range(1, levels.Length).Select(id =>
                {
                    using var row = Table(levels, id, "CfgImpressionLevel");
                    var range = Integers(row, "value", "CfgImpressionLevel");
                    return (range[0], range[1], (float)Number(row, "salaryAdd", "CfgImpressionLevel"),
                        (float)Number(row, "transferAdd", "CfgImpressionLevel"),
                        (float)Number(row, "followAdd", "CfgImpressionLevel"));
                }).ToArray();
                using var repeat = Table(scope, "CfgProfitDebuf", "media");
                RepeatFactors = Enumerable.Range(1, repeat.Length).Select(id =>
                {
                    using var row = Table(repeat, id, "CfgProfitDebuf");
                    return (float)Number(row, "value", "CfgProfitDebuf");
                }).ToArray();
                using var gains = Table(scope, "CfgProfit", "media");
                using var strongGain = Table(gains, gains.Length, "CfgProfit");
                StrongGain = Integer(strongGain, "profitMin", "CfgProfit");
            }
        }

        [Serializable]
        internal struct Entry
        {
            public int platform, weeks;
            public float strength;
            public long startTicks, settledTicks;
            public bool delivered, read, confirmed;
        }

        internal sealed class Campaign
        {
            internal Entry Data;
            internal readonly Platform Platform;
            internal DateTime Start => new(Data.startTicks);
            internal DateTime End => SettlementDay(Start, Data.weeks);
            internal int Change(int index) => After[index] - Before[index];
            internal DateTime MailDay => new(Data.settledTicks);
            internal long Expense => Quote(Platform, Data.weeks, Data.strength);
            internal int[] Before { get; }
            internal int Repeats { get; }
            internal float Multiplier => Factor(Repeats);
            internal int[] Gains { get; private set; }
            internal int[] After { get; private set; }

            internal Campaign(Entry entry, Platform platform, int[] before, int repeats) =>
                (Data, Platform, Before, Repeats) = (entry, platform, before, repeats);

            internal (int Min, int Max) Forecast(int index) =>
                Project(Platform, Data.weeks, Data.strength, index, Before[index], Multiplier);

            internal void Calculate(System.Random random)
            {
                Gains = new int[Before.Length];
                After = new int[Before.Length];
                for (int i = 0; i < Before.Length; i++)
                {
                    int roll = LegacyStarterRoster.Next(random, Platform.Profit[0], Platform.Profit[1]);
                    Gains[i] = Platform.Gain(i, roll, Data.strength, Multiplier, Data.weeks);
                    After[i] = ClampImpression(Before[i] + Gains[i]);
                }
            }
        }

        private static readonly Lazy<Rules> Original = new(() => new Rules());
        private readonly LegacyOpeningLeague league;
        private readonly int seed;
        private readonly int[] opening;
        private readonly List<Campaign> campaigns = new();

        internal LegacyOpeningPublicity(LegacyOpeningLeague league, LegacyOpeningConfig config, int seed)
        {
            (this.league, this.seed) = (league, seed);
            var offers = config.Contracts.FreeAgentOffers;
            var transfer = new System.Random(seed ^ 0x213997);
            offers.OpeningImpression(transfer);
            opening = new[]
            {
                offers.OpeningImpression(new System.Random(seed ^ 0x19b553)),
                offers.OpeningImpression(new System.Random(seed ^ 0x213997)),
                offers.OpeningImpression(transfer),
                offers.OpeningImpression(new System.Random(seed ^ 0x4f26bd))
            };
        }

        internal static IReadOnlyList<Platform> Platforms => Original.Value.Platforms;
        internal static int StrongGain => Original.Value.StrongGain;
        internal static int Level(int value) => Array.FindIndex(Original.Value.Levels,
            range => range.Min <= value && value <= range.Max);
        internal static long Quote(Platform platform, int weeks, float strength) =>
            Convert.ToInt64(platform.Cost * weeks * strength);
        internal static DateTime SettlementDay(DateTime start, int weeks) => start.Date.AddDays(weeks * 7 - 1);

        internal IReadOnlyList<Campaign> History => campaigns;

        // Each campaign occupies at least seven calendar dates. Restore rejects overlapping bookings.
        internal Campaign RecordedCampaign(LegacyOpeningFinanceLedger.Entry entry) =>
            entry.kind == LegacyOpeningFinanceLedger.Kind.MediaExpense && entry.title == "宣传"
                ? campaigns.FirstOrDefault(item => item.Start == entry.Day && -item.Expense == entry.amount)
                : null;

        // Derive the streak from the preceding booking, including on reload. Inspecting a
        // live campaign must use its own factor, not the factor for a future repeat.
        private int NextRepeats(Platform platform) =>
            campaigns.LastOrDefault() is { } last && last.Platform == platform ? last.Repeats + 1 : 0;

        internal float NextFactor(Platform platform) => Factor(NextRepeats(platform));

        private Campaign Book(Entry entry, Platform platform) =>
            new(entry, platform, campaigns.LastOrDefault()?.After ?? opening, NextRepeats(platform));

        private static float Factor(int repeats) => repeats == 0 ? 1f :
            Original.Value.RepeatFactors[Math.Min(repeats, Original.Value.RepeatFactors.Length) - 1];

        private static int ClampImpression(int value) =>
            Mathf.Clamp(value, Original.Value.Levels[0].Min, Original.Value.Levels[^1].Max);

        internal (int Min, int Max) GainRange(Platform platform, int weeks, float strength, DateTime day, int index) =>
            Project(platform, weeks, strength, index, Impression((Audience)index, day), NextFactor(platform));

        private static (int Min, int Max) Project(Platform platform, int weeks, float strength, int index, int current, float factor)
        {
            int Change(int roll) => ClampImpression(current + platform.Gain(index, roll, strength, factor, weeks)) - current;
            // LegacyStarterRoster.Next excludes the upper bound unless both bounds are equal.
            int low = platform.Profit[0];
            return (Change(low), Change(Math.Max(low, platform.Profit[1] - 1)));
        }

        internal Campaign Active => campaigns.LastOrDefault() is { } active && active.Data.settledTicks == 0 ? active : null;
        internal bool HasPending => campaigns.Any(item => item.Data.delivered && !item.Data.confirmed);
        internal int UnreadCount => campaigns.Count(item => item.Data.delivered && !item.Data.read);
        internal IEnumerable<Campaign> Visible(DateTime day) =>
            campaigns.Where(item => item.Data.delivered && item.MailDay <= day.Date);

        internal int Impression(Audience audience, DateTime day) =>
            (campaigns.LastOrDefault(item => item.Data.settledTicks != 0 && item.MailDay <= day.Date)?.After ?? opening)[(int)audience];

        internal float PlayerSalary(DateTime day) => Original.Value.Levels[Level(Impression(Audience.Player, day))].Salary;
        internal float TransferCost(DateTime day) => Original.Value.Levels[Level(Impression(Audience.Club, day))].Transfer;
        internal float AudienceFollowers(DateTime day) => Original.Value.Levels[Level(Impression(Audience.Audience, day))].Followers;

        internal bool CanStart(Platform platform, int weeks, float strength, DateTime day) =>
            league.Stage == LegacyOpeningLeague.OpeningStage.Confirmed && Active == null && platform != null &&
            ValidTerms(weeks, strength) && day.Date >= league.OpeningDate &&
            (campaigns.Count == 0 || day.Date >= campaigns[^1].MailDay) &&
            league.Construction.LevelOn("Media", day) >= platform.RequiredLevel && league.Balance > Quote(platform, weeks, strength);

        internal bool TryStart(Platform platform, int weeks, float strength, DateTime day)
        {
            if (!CanStart(platform, weeks, strength, day))
                return false;
            var campaign = Book(new Entry
            {
                platform = platform.Id, weeks = weeks, strength = strength, startTicks = day.Date.Ticks
            }, platform);
            Charge(campaign);
            campaigns.Add(campaign);
            return true;
        }

        internal void Advance(DateTime day)
        {
            var active = Active;
            if (active == null || day.Date < active.End)
                return;
            active.Data.settledTicks = day.Date.Ticks;
            active.Data.delivered = league.Settings.IsEmailEnabled(Email.ClubPublicityResult);
            Calculate(active);
        }

        internal Entry[] Capture() => campaigns.Select(item => item.Data).ToArray();

        internal void Restore(Entry[] saved, DateTime day)
        {
            foreach (var entry in saved ?? Array.Empty<Entry>())
            {
                if (entry.platform < 1 || entry.platform > Platforms.Count || !ValidTerms(entry.weeks, entry.strength) ||
                    entry.startTicks < league.OpeningDate.Ticks || entry.startTicks > day.Date.Ticks ||
                    entry.startTicks % TimeSpan.TicksPerDay != 0 || entry.settledTicks % TimeSpan.TicksPerDay != 0 ||
                    (campaigns.Count > 0 && (Active != null || entry.startTicks < campaigns[^1].Data.settledTicks)) ||
                    (entry.delivered && entry.settledTicks == 0) || (entry.read && !entry.delivered) ||
                    (entry.confirmed && !entry.read))
                    throw new InvalidDataException("Invalid publicity campaign state.");

                var campaign = Book(entry, Platforms[entry.platform - 1]);
                if (entry.settledTicks != 0 && (entry.settledTicks < campaign.End.Ticks || entry.settledTicks > day.Date.Ticks))
                    throw new InvalidDataException("Invalid publicity settlement date.");
                if (entry.settledTicks != 0)
                    Calculate(campaign);
                Charge(campaign);
                campaigns.Add(campaign);
            }
        }

        internal void CheckFacilityHistory()
        {
            if (campaigns.Any(item => league.Construction.LevelOn("Media", item.Start) < item.Platform.RequiredLevel))
                throw new InvalidDataException("A campaign uses a platform that was locked when it was booked.");
        }

        private static bool ValidTerms(int weeks, float strength) => weeks is >= 1 and <= 3 && strength is >= 0.1f and <= 2f;

        private void Charge(Campaign campaign) =>
            league.PostCash(campaign.Start, LegacyOpeningFinanceLedger.Kind.MediaExpense, -campaign.Expense, "宣传");

        private void Calculate(Campaign campaign)
        {
            var random = new System.Random(unchecked(seed ^ (int)(campaign.Start.Ticks / TimeSpan.TicksPerDay) ^ 0x29a017));
            campaign.Calculate(random);
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        private LegacyOpeningPublicity publicity;
        internal LegacyOpeningPublicity Publicity => publicity ??= new LegacyOpeningPublicity(this, config, gameSeed);
    }
}
