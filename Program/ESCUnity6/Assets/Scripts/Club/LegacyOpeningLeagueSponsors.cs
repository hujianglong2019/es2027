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
    internal sealed class LegacyOpeningLeagueSponsors
    {
        internal enum Funding { Signing, NextSeason, Promotion }

        // The released UI resolves sponsor.name, not the unused nameCN column.
        // Cup sponsorId controls the badge; the localized key and logo can refer to a different brand.
        private static readonly Lazy<Dictionary<int, (string Chinese, string English)>> Brands = new(() =>
        {
            var file = Resources.Load<TextAsset>("UI/Club/SponsorMail/SponsorNames") ??
                throw new FileNotFoundException("Missing original sponsor names.");
            return file.text.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Select(line => line.TrimEnd('\r').Split('\t'))
                .ToDictionary(fields => int.Parse(fields[0], System.Globalization.CultureInfo.InvariantCulture),
                    fields => (fields[1], fields[2]));
        });

        internal static int ReadBrand(LuaTable row, string icon)
        {
            const string prefix = "STRINGS.CONFIG.ENDORSEMENT.SPONSORNAME";
            string key = row.Get<string>("name");
            if (key == null || !key.StartsWith(prefix, StringComparison.Ordinal) ||
                !int.TryParse(key.Substring(prefix.Length), out int id) ||
                icon != $"sponsorname{id}" || !Brands.Value.ContainsKey(id))
                throw new InvalidDataException($"Unknown or inconsistent sponsor name {key} and icon {icon}.");
            return id;
        }

        internal static string SponsorLabel(int id)
        {
            var brand = Brands.Value[id];
            return LegacyTitleGameSettings.English ? brand.English : brand.Chinese;
        }

        internal sealed class Offer
        {
            internal readonly int Key, SponsorId, Months, Money, PromotionBonus;
            internal readonly float Attraction;
            internal readonly string Icon;
            internal string DisplayName => SponsorLabel(SponsorId);
            internal string TermLabel => LegacyTitleGameSettings.Localize(
                $"{Months / 6} 个赛季", Months == 6 ? "1 season" : $"{Months / 6} seasons");
            internal string BonusTerms => PromotionBonus == 0
                ? LegacyTitleGameSettings.Localize("本合同无赛季成绩奖金。", "This contract has no season bonus.")
                : LegacyTitleGameSettings.Localize("升入上级联赛或夺得超级联赛冠军后，可另领赛季成绩奖金。",
                    "Earn a separate season bonus for promotion or a top-flight title.");

            internal Offer(int key, LuaTable row, LuaTable sponsors)
            {
                Key = key;
                Attraction = (float)Number(row, "attractive", "league sponsor");
                SponsorId = Integer(row, "sponsorId", "league sponsor");
                using var sponsor = Table(sponsors, SponsorId, "CfgSponsor");
                Icon = sponsor.Get<string>("icon");
                Months = checked(Integer(row, "seasonCount", "league sponsor") * 6);
                Money = Integer(row, "money", "league sponsor");
                PromotionBonus = Integer(row, "promotionBonus", "league sponsor");
                if (ReadBrand(sponsor, Icon) != SponsorId || Months <= 0 || Money < 0 || PromotionBonus < 0)
                    throw new InvalidDataException($"Invalid league sponsor contract {key}.");
            }
        }

        private sealed class Rules
        {
            internal readonly Dictionary<(int Division, int RankBand), float> Attraction = new();
            internal readonly Dictionary<int, Offer> Contracts = new();
            internal readonly Dictionary<(int Division, int RankBand), (int Level, float Weight)[]> Weights = new();
            internal readonly List<(int Low, int High, int Offers, float WeightAdd, float BonusAdd)> Impressions = new();
            internal readonly float[] Difficulty;

            internal Rules()
            {
                using var lua = new LuaEnv();
                var sponsor = Resources.Load<TextAsset>("Configuration/LegacyOpening/CfgSponsor.lua");
                var publicity = Resources.Load<TextAsset>("Configuration/LegacyOpening/CfgMediaPublicity.lua");
                using var scope = LuaConfigLoader.LoadScope(lua, sponsor);
                using var identities = Table(scope, "CfgSponsor", sponsor.name);
                using var contracts = Table(scope, "CfgSponsorContract", sponsor.name);
                foreach (int level in contracts.GetKeys<int>())
                {
                    using var group = Table(contracts, level, "CfgSponsorContract");
                    foreach (int id in group.GetKeys<int>())
                    {
                        using var row = Table(group, id, "CfgSponsorContract");
                        int key = checked(level * 1000 + id);
                        Contracts.Add(key, new Offer(key, row, identities));
                    }
                }

                using var weights = Table(scope, "CfgSponsorContractWeight", sponsor.name);
                foreach (int division in weights.GetKeys<int>())
                {
                    using var group = Table(weights, division, "CfgSponsorContractWeight");
                    foreach (int rank in group.GetKeys<int>())
                    {
                        using var row = Table(group, rank, "CfgSponsorContractWeight");
                        using var levels = Table(row, "contractLevel", "CfgSponsorContractWeight");
                        using var values = Table(row, "contractWeight", "CfgSponsorContractWeight");
                        Attraction.Add((division, rank), (float)Number(row, "attractive", "CfgSponsorContractWeight"));
                        Weights.Add((division, rank), Enumerable.Range(1, levels.Length)
                            .Select(i => (Integer(levels, i, "contractLevel"), (float)Number(values, i, "contractWeight")))
                            .ToArray());
                    }
                }

                using var difficulty = Table(scope, "CfgSponsorWeight", sponsor.name);
                Difficulty = difficulty.GetKeys<int>().OrderBy(id => id).Select(id =>
                {
                    using var row = Table(difficulty, id, "CfgSponsorWeight");
                    return (float)Number(row, "weight", "CfgSponsorWeight");
                }).ToArray();

                using var impressions = LuaConfigLoader.LoadTable(lua, publicity, "CfgImpressionLevel");
                foreach (int id in impressions.GetKeys<int>())
                {
                    using var row = Table(impressions, id, "CfgImpressionLevel");
                    using var range = Table(row, "value", "CfgImpressionLevel");
                    Impressions.Add((Integer(range, 1, "value"), Integer(range, 2, "value"),
                        Integer(row, "sponsorConut", "CfgImpressionLevel"),
                        (float)Number(row, "lowContractWeight", "CfgImpressionLevel"),
                        (float)Number(row, "bonusAdd", "CfgImpressionLevel")));
                }
            }
        }

        [Serializable]
        internal struct Entry
        {
            public Funding kind;
            public long dayTicks;
            // 905 posts on collection. Older saves and season prizes retain the notice date.
            public long renewalPaidTicks;
            internal DateTime LedgerDay => new(renewalPaidTicks == 0 ? dayTicks : renewalPaidTicks);

            internal bool SamePayment(Entry other) => kind == other.kind && seasonId == other.seasonId &&
                contract == other.contract && dayTicks == other.dayTicks;

            internal DateTime PostingDay(DateTime day) => !paid && kind == Funding.NextSeason ? day.Date : LedgerDay;

            internal void Collect(DateTime day)
            {
                if (kind == Funding.NextSeason)
                    renewalPaidTicks = PostingDay(day).Ticks;
                paid = mailRead = true;
            }
            public int contract, seasonId;
            public bool paid, mailRead;
            public float impressionBonus;
        }

        [Serializable]
        internal sealed class SignedOfferMail
        {
            public long issuedTicks, signedTicks;
            public int selected;
            public int[] options;
        }

        [Serializable]
        internal sealed class Saved
        {
            public long issuedTicks;
            public bool offerMailRead;
            public int[] offers;
            public Entry[] entries;
            public SignedOfferMail[] signedOfferMails;
        }

        private static readonly Lazy<Rules> Original = new(() => new Rules());
        private readonly LegacyOpeningLeague league;
        private readonly LegacyOpeningConfig config;
        private readonly int seed;
        private readonly List<Entry> entries = new();
        private readonly List<SignedOfferMail> signedMail = new();
        private DateTime issued;
        private bool offerMailRead;
        private int[] offers = Array.Empty<int>();

        internal LegacyOpeningLeagueSponsors(LegacyOpeningLeague league, LegacyOpeningConfig config, int seed)
        {
            (this.league, this.config, this.seed) = (league, config, seed);
        }

        private static (int Low, int High, int Offers, float WeightAdd, float BonusAdd) ImpressionRule(int value) =>
            Original.Value.Impressions.Single(row => row.Low <= value && value <= row.High);

        private (int Low, int High, int Offers, float WeightAdd, float BonusAdd) Impression(DateTime day) =>
            ImpressionRule(league.Publicity.Impression(LegacyOpeningPublicity.Audience.Sponsor, day));

        // A campaign report must never generate or replace an issued batch.
        internal static int OfferLimit(int sponsorImpression) => ImpressionRule(sponsorImpression).Offers;

        private float FinanceWeight => Original.Value.Difficulty[(int)config.FinanceLevel];

        private Entry? SigningOn(DateTime day)
        {
            if (entries.LastOrDefault(item => item.kind == Funding.Signing && item.dayTicks <= day.Date.Ticks)
                is { contract: > 0 } entry)
                return entry;
            // The original signing fee is already included in the imported opening balance.
            if (league.OriginalManager is { sponsor: > 0 } source && source.signedOn <= day.Date.Ticks)
                return new Entry { kind = Funding.Signing, contract = source.sponsor, dayTicks = source.signedOn,
                    paid = true, mailRead = true };
            return null;
        }

        private static DateTime Expires(Entry entry) =>
            new DateTime(entry.dayTicks).AddMonths(Original.Value.Contracts[entry.contract].Months);

        internal (Offer Offer, DateTime Starts, DateTime Ends) ContractOn(DateTime day)
        {
            if (SigningOn(day) is not { } active)
                return (null, default, default);
            return (Original.Value.Contracts[active.contract], new DateTime(active.dayTicks), Expires(active));
        }

        internal float AttractionOn(DateTime day) => Original.Value.Attraction[league.LeagueSponsorRank(day)];

        internal IReadOnlyList<Offer> OffersOn(DateTime day)
        {
            if (SigningOn(day) is { } current && Expires(current) >= day.Date)
                return Array.Empty<Offer>();

            if (offers.Length == 0)
            {
                var (division, rank) = league.LeagueSponsorRank(day);
                var rules = Original.Value;
                var rows = rules.Weights[(division, rank)];
                var impressionRow = Impression(day);
                var random = new System.Random(unchecked(seed ^ day.Date.DayOfYear ^ (day.Year * 397) ^ 0x75312));
                var options = new List<int>();
                for (int i = 0; i < impressionRow.Offers; i++)
                {
                    var available = rows.Where(row => rules.Contracts.Values.Any(contract =>
                        contract.Key / 1000 == row.Level && !options.Contains(contract.Key))).ToArray();
                    if (available.Length == 0)
                        break;
                    double roll = random.NextDouble() * available.Sum(row => row.Weight + impressionRow.WeightAdd);
                    int level = available[^1].Level;
                    foreach (var row in available)
                    {
                        roll -= row.Weight + impressionRow.WeightAdd;
                        if (roll < 0)
                        {
                            level = row.Level;
                            break;
                        }
                    }

                    var sameTier = rules.Contracts.Keys.Where(key => key / 1000 == level && !options.Contains(key))
                        .OrderBy(key => key).ToArray();
                    options.Add(sameTier[random.Next(sameTier.Length)]);
                }
                issued = day.Date;
                offerMailRead = false;
                offers = options.ToArray();
            }
            return offers.Select(key => Original.Value.Contracts[key]).ToArray();
        }

        internal long SigningAmount(Offer offer) => SigningAmountOn(offer, issued);

        internal long SigningAmountOn(Offer offer, DateTime date) =>
            SigningWithBonus(offer, Impression(date).BonusAdd);

        private long SigningWithBonus(Offer offer, float bonus) =>
            Convert.ToInt64((FinanceWeight + bonus) * offer.Money);

        // Every option in a signed batch shared the same impression rate, including rejected offers.
        internal long QuoteSigningAmount(Offer offer, DateTime? signedDay)
        {
            if (!signedDay.HasValue)
                return SigningAmount(offer);
            var receipt = entries.Single(entry => entry.kind == Funding.Signing && entry.dayTicks == signedDay.Value.Date.Ticks);
            return SigningWithBonus(offer, receipt.impressionBonus);
        }

        internal long RenewalAmount(Offer offer) => Convert.ToInt64(FinanceWeight * offer.Money);

        private bool RenewalDue(DateTime date, DateTime expires) =>
            date >= league.NextSeasonStartDate && (expires - date).Days > 30 &&
            league.ContractMarket.WindowStart(date) == date;

        internal DateTime[] RenewalDates(Offer offer, DateTime start, DateTime through)
        {
            var expires = start.Date.AddMonths(offer.Months);
            var dates = new List<DateTime>();
            for (int year = through.Year; year <= expires.Year; year++)
                foreach (int ordinal in config.SeasonStartDays)
                {
                    var date = new DateTime(year, 1, 1).AddDays(ordinal - 1);
                    if (date > through.Date && date > start.Date && RenewalDue(date, expires))
                        dates.Add(date);
                }
            return dates.OrderBy(date => date).ToArray();
        }

        internal Offer[] SignedOffers(DateTime start)
        {
            // Older saves can have a signing entry without the original set of offers.
            var mail = signedMail.SingleOrDefault(item => item.signedTicks == start.Date.Ticks);
            if (mail != null)
                return mail.options.Select(key => Original.Value.Contracts[key]).ToArray();
            return SigningOn(start) is { } entry && entry.dayTicks == start.Date.Ticks
                ? new[] { PaymentContract(entry) } : Array.Empty<Offer>();
        }

        // A signed receipt uses the recorded impression, even if publicity changed after the offer.
        internal long SignedAmount(Offer offer, DateTime signedDay) => Amount(entries.Single(entry =>
            entry.kind == Funding.Signing && entry.dayTicks == signedDay.Date.Ticks && entry.contract == offer.Key));

        internal bool TrySign(int key, DateTime day)
        {
            if (!OffersOn(day).Any(offer => offer.Key == key))
                return false;
            var entry = new Entry
            {
                kind = Funding.Signing, dayTicks = day.Date.Ticks, contract = key, paid = true,
                impressionBonus = Impression(issued).BonusAdd
            };
            Add(entry);
            signedMail.Add(new SignedOfferMail
            {
                issuedTicks = issued.Ticks, signedTicks = day.Date.Ticks, selected = key, options = offers
            });
            offers = Array.Empty<int>();
            issued = default;
            offerMailRead = false;
            return true;
        }

        internal void Advance(DateTime day)
        {
            if (SigningOn(day) is not { } active || active.dayTicks >= day.Date.Ticks || day.Date > Expires(active))
                return;

            if (RenewalDue(day.Date, Expires(active)))
                Queue(Funding.NextSeason, active.contract, league.GetActiveRegularFixtures(day)[0].SeasonId, day);

            QueueSeasonBonus(active, day);
        }

        // Only the live win establishes that a same-day signing preceded the playoff.
        // Reopening the sponsor page later that day must never pay a post-match signing.
        internal void RecordPlayoffWin(DateTime day)
        {
            if (SigningOn(day) is { } active && day.Date <= Expires(active))
                QueueSeasonBonus(active, day);
        }

        private void QueueSeasonBonus(Entry active, DateTime day)
        {
            if (Original.Value.Contracts[active.contract].PromotionBonus > 0 &&
                league.LeagueSponsorPromotion(day) is int seasonId)
                Queue(Funding.Promotion, active.contract, seasonId, day);
        }

        private void Queue(Funding kind, int key, int season, DateTime day)
        {
            if (!entries.Any(entry => entry.kind == kind && entry.seasonId == season))
                Add(new Entry { kind = kind, contract = key, seasonId = season, dayTicks = day.Date.Ticks });
        }

        private void Add(Entry entry)
        {
            if (entry.paid)
                PostPayment(entry);
            entries.Add(entry);
        }

        private static string PaymentTitle(Funding kind) => kind switch
        {
            Funding.Signing => "联赛赞助签约款",
            Funding.NextSeason => "联赛赞助续季款",
            _ => "联赛赞助晋级奖金"
        };

        internal static string PaymentLabel(Funding kind) => kind switch
        {
            Funding.Signing => LegacyTitleGameSettings.Localize("签约款", "Signing payment"),
            Funding.NextSeason => LegacyTitleGameSettings.Localize("续季赞助款", "New season payment"),
            _ => LegacyTitleGameSettings.Localize("赛季成绩奖金", "Season bonus")
        };

        internal string PaymentDescription(Entry entry)
        {
            string label = PaymentLabel(entry.kind);
            if (entry.kind != Funding.Promotion)
                return label;
            var division = league.LeagueOptions.FirstOrDefault(option => option.Id == entry.seasonId % 1000);
            if (division == null)
                return label;
            return label + (division.Level == 4
                ? LegacyTitleGameSettings.Localize(" · 超级联赛冠军", " · Top-flight title")
                : LegacyTitleGameSettings.Localize(" · 晋级", " · Promotion"));
        }

        private void PostPayment(Entry entry) => league.PostCash(entry.LedgerDay,
            LegacyOpeningFinanceLedger.Kind.Sponsorship, Amount(entry), PaymentTitle(entry.kind));

        internal Entry? RecordedPayment(LegacyOpeningFinanceLedger.Entry cash) => RecordedPaymentAt(cash, 0);

        // Multiple seasons can be collected together when mail is disabled. Identical ledger
        // lines have no contract ID, so assign each a distinct receipt in notice order.
        internal Entry? RecordedPaymentAt(LegacyOpeningFinanceLedger.Entry cash, int occurrence)
        {
            if (cash.kind != LegacyOpeningFinanceLedger.Kind.Sponsorship)
                return null;
            foreach (var entry in entries)
                if (entry.paid && entry.LedgerDay.Ticks == cash.dateTicks && PaymentTitle(entry.kind) == cash.title &&
                    Amount(entry) == cash.amount && occurrence-- == 0)
                    return entry;
            return null;
        }

        internal Entry[] ContractPayments(DateTime signed, DateTime through)
        {
            // A later contract can reuse the same offer key. Group by signing, not by brand.
            int first = entries.FindIndex(entry => entry.kind == Funding.Signing && entry.dayTicks == signed.Date.Ticks);
            if (first < 0)
                return Array.Empty<Entry>();
            return entries.Skip(first).TakeWhile((entry, index) => entry.dayTicks <= through.Date.Ticks &&
                (index == 0 || entry.kind != Funding.Signing)).ToArray();
        }

        internal long Amount(Entry entry)
        {
            var offer = Original.Value.Contracts[entry.contract];
            return entry.kind switch
            {
                Funding.Signing => SigningWithBonus(offer, entry.impressionBonus),
                Funding.NextSeason => RenewalAmount(offer),
                _ => offer.PromotionBonus
            };
        }

        internal IEnumerable<Entry> Pending(DateTime day) =>
            entries.Where(entry => !entry.paid && entry.dayTicks <= day.Date.Ticks);

        internal Entry[] PaymentsOn(DateTime day) =>
            entries.Where(entry => entry.dayTicks <= day.Date.Ticks).ToArray();

        internal Entry? SeasonBonus(int seasonId, DateTime through)
        {
            foreach (var entry in entries)
                if (entry.kind == Funding.Promotion && entry.seasonId == seasonId && entry.dayTicks <= through.Date.Ticks)
                    return entry;
            return null;
        }

        internal bool TryClaim(Entry payment, DateTime day) => TryCollectPayment(payment, day, out _);

        internal bool TryCollectPayment(Entry payment, DateTime day, out Entry posted)
        {
            posted = default;
            int index = entries.FindIndex(entry => !entry.paid && entry.SamePayment(payment) &&
                entry.dayTicks <= day.Date.Ticks);
            if (index < 0)
                return false;
            posted = entries[index];
            posted.Collect(day);
            PostPayment(posted);
            entries[index] = posted;
            return true;
        }

        internal readonly struct Notice
        {
            internal readonly DateTime Day;
            internal readonly Entry? Payment;
            internal readonly SignedOfferMail Signed;
            internal readonly LegacyOpeningCupSponsors.Reminder Cup;
            internal readonly bool IsRead;

            internal bool Pending => Cup != null ? !Cup.acknowledged :
                Payment is { } payment ? !payment.paid : Signed == null;
            internal Email MailType => Cup != null ? Email.CupSponsorRemind : PaymentMailType(Payment?.kind ?? Funding.Signing);
            internal (long Day, Funding Kind, int Season) Key =>
                (Day.Ticks, Payment?.kind ?? Funding.Signing, Cup != null ? -1 : Payment?.seasonId ?? 0);

            internal Notice(DateTime day, Entry? payment, bool read, SignedOfferMail signed = null) =>
                (Day, Payment, IsRead, Signed, Cup) = (day, payment, read, signed, null);

            internal Notice(LegacyOpeningCupSponsors.Reminder cup) =>
                (Day, Payment, IsRead, Signed, Cup) = (new DateTime(cup.dayTicks), null, cup.read, null, cup);

            internal string Subject => Cup != null ? LegacyTitleGameSettings.Localize("获得了新的杯赛赞助", "New cup sponsor offers") :
                (Signed != null ? Funding.Signing : Payment?.kind) switch
            {
                Funding.Signing => LegacyTitleGameSettings.Localize("联赛赞助签约回执", "League sponsorship receipt"),
                Funding.Promotion => LegacyTitleGameSettings.Localize("联赛赞助成绩奖金", "League performance bonus"),
                Funding.NextSeason => LegacyTitleGameSettings.Localize("联赛续季赞助款", "New season sponsorship payment"),
                _ => LegacyTitleGameSettings.Localize("收到了新的联赛赞助", "New league sponsor offers")
            };
        }

        // Like the offer, 904 and 905 require a response even after the letter has been read.
        internal bool HasPendingPayment => entries.Any(entry => !entry.paid && MailEnabled(entry.kind));
        internal bool HasPendingMail => (offers.Length != 0 && MailEnabled(Funding.Signing)) || HasPendingPayment;

        internal IReadOnlyList<Offer> MailOffers(Notice notice) =>
            (notice.Signed?.options ?? offers).Select(key => Original.Value.Contracts[key]).ToArray();

        internal bool HasOffersOn(DateTime day) => offers.Length > 0 && issued <= day.Date;

        internal void IssueOffer(DateTime day)
        {
            if (day.Date > league.OpeningDate && offers.Length == 0 && (SigningOn(day) is not { } previous || Expires(previous) < day.Date))
                OffersOn(day);
        }

        private bool MailEnabled(Funding kind) => league.Settings.IsEmailEnabled(PaymentMailType(kind));

        internal static Email PaymentMailType(Funding kind) => kind switch
        {
            Funding.Promotion => Email.LeagueSponsorPromotion,
            Funding.NextSeason => Email.LeagueSponsorNextSeason,
            _ => Email.LeagueSponsorGet
        };

        internal int UnreadMailCount => (offers.Length > 0 && !offerMailRead && MailEnabled(Funding.Signing) ? 1 : 0) +
            entries.Count(payment => !payment.paid && !payment.mailRead && MailEnabled(payment.kind));

        internal IEnumerable<Notice> Notices(DateTime day)
        {
            if (offers.Length > 0 && issued <= day.Date && MailEnabled(Funding.Signing))
                yield return new Notice(issued, null, offerMailRead);
            if (MailEnabled(Funding.Signing))
                foreach (var mail in signedMail)
                    if (mail.issuedTicks <= day.Date.Ticks)
                        yield return new Notice(new DateTime(mail.issuedTicks), null, true, mail);
            foreach (var payment in entries)
            {
                if (payment.kind == Funding.Signing && signedMail.Any(mail => mail.signedTicks == payment.dayTicks))
                    continue;
                var date = new DateTime(payment.dayTicks);
                if (date <= day.Date && (!payment.paid || date >= day.Date.AddDays(-30)) && MailEnabled(payment.kind))
                    yield return new Notice(date, payment, payment.paid || payment.mailRead);
            }
        }

        internal bool MarkMailRead(Notice notice)
        {
            if (notice.Payment == null)
            {
                if (notice.Signed != null || notice.Day != issued || offerMailRead || offers.Length == 0)
                    return false;
                offerMailRead = true;
                return true;
            }

            var key = notice.Payment.Value;
            int index = entries.FindIndex(item => item.dayTicks == key.dayTicks &&
                item.kind == key.kind && item.seasonId == key.seasonId);
            if (index < 0 || entries[index].mailRead || entries[index].paid)
                return false;
            var entry = entries[index];
            entry.mailRead = true;
            entries[index] = entry;
            return true;
        }

        internal Offer PaymentContract(Entry payment) => Original.Value.Contracts[payment.contract];

        internal Saved Capture() => new()
            {
                issuedTicks = issued.Ticks, offerMailRead = offerMailRead, offers = offers,
                entries = entries.ToArray(), signedOfferMails = signedMail.ToArray()
            };

        internal void Restore(Saved saved, DateTime day)
        {
            issued = new DateTime(saved.issuedTicks);
            offerMailRead = saved.offerMailRead;
            offers = saved.offers ?? Array.Empty<int>();
            if (issued > day.Date || (offers.Length != 0 && (issued < league.OpeningDate || issued != issued.Date)) ||
                offers.Distinct().Count() != offers.Length || offers.Any(key => !Original.Value.Contracts.ContainsKey(key)))
                throw new InvalidDataException("Invalid saved league sponsor offers.");

            long lastDate = 0;
            foreach (var entry in saved.entries ?? Array.Empty<Entry>())
            {
                var date = new DateTime(entry.dayTicks);
                if (date < league.OpeningDate || date > day.Date || date != date.Date || entry.dayTicks < lastDate ||
                    (entry.renewalPaidTicks != 0 && (entry.kind != Funding.NextSeason || !entry.paid ||
                        entry.renewalPaidTicks < entry.dayTicks || entry.renewalPaidTicks > day.Date.Ticks ||
                        entry.renewalPaidTicks % TimeSpan.TicksPerDay != 0)) ||
                    !Original.Value.Contracts.ContainsKey(entry.contract) || !Enum.IsDefined(typeof(Funding), entry.kind) ||
                    !Original.Value.Impressions.Any(row => row.BonusAdd == entry.impressionBonus) ||
                    (entry.kind != Funding.Signing && entry.impressionBonus != 0f) ||
                    (entry.kind == Funding.Signing ? !entry.paid || entry.seasonId != 0 ||
                        (SigningOn(date) is { } previous && Expires(previous) >= date) :
                        entry.seasonId <= 0 || SigningOn(date)?.contract != entry.contract ||
                        entries.Any(item => item.kind == entry.kind && item.seasonId == entry.seasonId)))
                    throw new InvalidDataException("Invalid saved league sponsor transaction.");
                Add(entry);
                lastDate = entry.dayTicks;
            }
            foreach (var mail in saved.signedOfferMails ?? Array.Empty<SignedOfferMail>())
            {
                var date = new DateTime(mail.issuedTicks);
                if (date != date.Date || date < league.OpeningDate || mail.signedTicks < mail.issuedTicks ||
                    mail.options is not { Length: > 0 } || !mail.options.Contains(mail.selected) ||
                    mail.options.Distinct().Count() != mail.options.Length ||
                    mail.options.Any(key => !Original.Value.Contracts.ContainsKey(key)) ||
                    !entries.Any(entry => entry.kind == Funding.Signing && entry.dayTicks == mail.signedTicks && entry.contract == mail.selected) ||
                    signedMail.Any(previous => previous.issuedTicks == mail.issuedTicks || previous.signedTicks == mail.signedTicks))
                    throw new InvalidDataException("Invalid saved sponsorship contract letter.");
                signedMail.Add(mail);
            }
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        private LegacyOpeningLeagueSponsors leagueSponsors;
        internal LegacyOpeningLeagueSponsors LeagueSponsors => leagueSponsors ??= new LegacyOpeningLeagueSponsors(this, config, gameSeed);
        internal LegacyOpeningLeagueSponsors.Saved CaptureLeagueSponsors() => leagueSponsors?.Capture();
        internal void AdvanceLeagueSponsors(DateTime day) => leagueSponsors?.Advance(day);
        internal void IssueLeagueSponsorOffer(DateTime day)
        {
            if (Settings.IsEmailEnabled(Email.LeagueSponsorGet))
                LeagueSponsors.IssueOffer(day);
        }
        internal bool HasPendingSponsorMail => leagueSponsors?.HasPendingMail == true || cupSponsors?.HasPendingMail == true;
        internal bool HasPendingSponsorPayment => leagueSponsors?.HasPendingPayment == true;
        internal int LeagueSponsorUnread => (leagueSponsors?.UnreadMailCount ?? 0) + (cupSponsors?.UnreadMailCount ?? 0);
        internal IEnumerable<LegacyOpeningLeagueSponsors.Notice> LeagueSponsorNotices(DateTime day) =>
            (leagueSponsors?.Notices(day) ?? Enumerable.Empty<LegacyOpeningLeagueSponsors.Notice>())
            .Concat(cupSponsors?.Reminders(day).Select(reminder => new LegacyOpeningLeagueSponsors.Notice(reminder)) ??
                Enumerable.Empty<LegacyOpeningLeagueSponsors.Notice>());

        internal void RestoreLeagueSponsors(LegacyOpeningLeagueSponsors.Saved saved, DateTime day)
        {
            if (saved != null && (saved.issuedTicks != 0 || saved.offers is { Length: > 0 } || saved.entries is { Length: > 0 } ||
                saved.signedOfferMails is { Length: > 0 }))
                LeagueSponsors.Restore(saved, day);
        }

        internal (int Division, int RankBand) LeagueSponsorRank(DateTime day)
        {
            int leagueId = GetEnrolledLeagueId(day);
            if (day.Date < WinterSeasonStartDate)
                return (LeagueOptions.Single(option => option.Id == leagueId).Level, 3);

            var start = config.SeasonStartDays.Last(number => number <= day.DayOfYear);
            var previous = new DateTime(day.Year, 1, 1).AddDays(start - 2);
            var standings = GetStandings(previous);
            int rank = standings.Rows.Single(row => row.IsPlayer).Rank - 1;
            int band = rank < standings.Rows.Count / 3 ? 1 : rank < standings.Rows.Count * 2 / 3 ? 2 : 3;
            return (LeagueOptions.Single(option => option.Id == standings.SeasonId % 1000).Level, band);
        }

        internal int? LeagueSponsorPromotion(DateTime day)
        {
            var schedule = GetActiveRegularFixtures(day);
            var close = schedule[^1].Date.Date.AddDays(1);
            if (day.Date < close)
                return null;
            // Only the completed series decides promotion. Individual maps never qualify.
            bool Promoted(PlayerFixture fixture, int winner) => fixture.Date.Date == day.Date &&
                fixture.IsPromotionPlayoff && !fixture.IsRelegationPlayoff && winner == PlayerTeam.Id;
            bool wonPlayoff = GameType == LegacyOpeningConfig.Game.FPS
                ? fpsPlayerResults.Values.Any(result => Promoted(result.Fixture, result.WinnerTeamId))
                : matchResults.Values.Any(result => Promoted(result.Fixture, result.WinnerTeamId));
            if (day.Date != close && !wonPlayoff)
                return null;
            var table = GetStandings(close);
            int rank = table.Rows.Single(row => row.IsPlayer).Rank;
            if (table.SettledMatches != schedule.Count || (rank != 1 && (rank != 2 || !wonPlayoff)))
                return null;
            return table.SeasonId;
        }
    }
}
