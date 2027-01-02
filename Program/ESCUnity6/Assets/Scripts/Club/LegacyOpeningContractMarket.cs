using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using XLua;
using static ESportsClub.Club.LegacyOpeningConfig;
using static ESportsClub.Club.LegacyOpeningRecruitment;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Team = ESportsClub.Club.LegacyOpeningLeague.LeagueTeam;
using Terms = ESportsClub.Club.LegacyOpeningContracts.Terms;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningContractMarket
    {
        internal const int WindowDays = 30;
        private const int RenewalImpressionMinimum = -5;
        private const int MinimumMatchStarters = LegacyOpeningMobaTactics.StarterCount;

        // Stored as integers in the contract journal. Keep the old operation values stable.
        internal enum Operation { Transfer, Renew, Refusal, DirectTransfer, CancelRenewal, CancelFreeSigning }
        internal const int CancelledNegotiationDays = 15;
        internal enum FilterKind { Position, Age, Nation, Value, Ability, League, Contract }
        internal enum Comparison { Equal, Unequal, AtLeast, AtMost, Between, Outside }

        [Serializable]
        internal sealed class MarketCondition
        {
            public FilterKind Kind;
            public Comparison Compare;
            public string Option, Label, Region;
            public long First, Last;
            public LegacyCurrency Currency;
            public bool Or, Disabled;

            internal MarketCondition Copy() => (MarketCondition)MemberwiseClone();

            internal bool MatchesContract(string status) => (Option == status) == (Compare == Comparison.Equal);

            internal bool Valid => Enum.IsDefined(typeof(FilterKind), Kind) && Enum.IsDefined(typeof(Comparison), Compare) &&
                Enum.IsDefined(typeof(LegacyCurrency), Currency) &&
                (Kind != FilterKind.Ability || (int.TryParse(Option, out int ability) && ability is >= 0 and < 5)) &&
                (Kind is FilterKind.Age or FilterKind.Value || !string.IsNullOrEmpty(Option));
        }

        [Serializable]
        internal struct Record
        {
            public Operation operation;
            public int memberId, wage, length, penalty, signingFee, matchBonus, seasonBonus;
            public bool starter;
            public bool useDailyTransferCost;
            // The player's current identity is restored after the financial journals. Keep the
            // name used on the actual receipt even if the manager edits the player again.
            public string receiptName;
            public bool hasReceiptName;
            // Rosters continue to develop after signing. Replay the quote with the signing-day ratings.
            public float[] renewalAbilities;
            public long dayTicks;
        }

        internal readonly struct TransferFee
        {
            internal readonly long Cash, BaseCash;
            private readonly float exact;

            internal TransferFee(float baseCash, float multiplier)
            {
                // UIContractTransfer checks the float before debiting whole currency units.
                exact = baseCash + baseCash * (multiplier - 1f);
                BaseCash = (long)baseCash;
                Cash = (long)exact;
            }

            internal bool HasCash(long balance) => exact <= 0 || balance >= exact;
            internal long MinimumBalance => (long)Math.Ceiling(exact);
        }

        internal sealed class Listing
        {
            internal readonly Team Seller;
            internal readonly Member Player;
            internal readonly Terms Contract;
            internal readonly long Cash;
            internal readonly int CupPoints, SellerLevel;
            internal readonly LegacyOpeningConfig Division;
            internal readonly float BaseCost;
            internal readonly TransferFee WindowFee;
            internal readonly bool Direct;

            internal Listing(Team seller, LegacyOpeningConfig division, Member member, Terms contract, float baseCost,
                float clubMultiplier, int points, bool direct = false)
            {
                Direct = direct;
                Seller = seller;
                Division = division;
                SellerLevel = division.Level;
                Player = member;
                Contract = contract;
                BaseCost = baseCost;
                WindowFee = new TransferFee(baseCost, clubMultiplier);
                Cash = WindowFee.Cash;
                CupPoints = points;
            }
        }

        internal sealed class Rules
        {
            private readonly (float Minimum, float Maximum) listingPrice, listingAmount;
            private readonly (float Star, float A, int B)[] points;
            private readonly Dictionary<int, (string Type, string[] Parameters)> claims = new();
            internal readonly float[] SalePrices, SaleChances;
            internal readonly int SaleUnlockDays;

            internal Rules(LuaTable transfer, LuaTable claimRows)
            {
                using var settings = Table(transfer, "CfgTransferSetting", "CfgTransferSetting.lua");
                listingPrice = ReadRange(settings, "aiListingPrice");
                listingAmount = ReadRange(settings, "ailListingAmount");
                SalePrices = ReadValues(settings, "factorLisingPrice");
                SaleChances = ReadValues(settings, "factorLisingPricePercent");
                SaleUnlockDays = checked((int)ReadValues(settings, "transferUnlockTime").Single());
                if (SalePrices.Length != 4 || SalePrices.Length != SaleChances.Length || SaleUnlockDays < 0 ||
                    SalePrices.Concat(SaleChances).Any(value => value <= 0 || value > 1 || float.IsNaN(value)))
                    throw new InvalidDataException("Invalid player listing rules.");
                using var rows = Table(transfer, "CfgTransferCupPoints", "CfgTransferSetting.lua");
                var brackets = new List<(float Star, float A, int B)>();
                rows.ForEach<double, LuaTable>((_, row) =>
                {
                    using (row)
                        brackets.Add(((float)Number(row, "star", "CfgTransferCupPoints"),
                            (float)Number(row, "paramA", "CfgTransferCupPoints"),
                            Integer(row, "paramB", "CfgTransferCupPoints")));
                });
                points = brackets.OrderByDescending(bracket => bracket.Star).ToArray();
                if (points.Length == 0)
                    throw new InvalidDataException("Missing CfgTransferCupPoints ratings.");

                claimRows.ForEach<int, LuaTable>((id, row) =>
                {
                    using (row)
                    using (var parameters = Table(row, "param", $"CfgTeamMemberClaim[{id}]"))
                        claims.Add(id, (row.Get<string>("IDType"), Enumerable.Range(1, parameters.Length)
                            .Select(index => Convert.ToString(parameters.Get<object>(index), CultureInfo.InvariantCulture)).ToArray()));
                });
            }

            internal int ListingCount(Random random, int rosterSize) =>
                Math.Min(rosterSize - MinimumMatchStarters, (int)(rosterSize * Roll(random, listingAmount)));

            internal Listing Quote(Team seller, LegacyOpeningConfig division, Member member, Terms contract, long value,
                float rating, float clubMultiplier, bool direct = false)
            {
                // UIContractTransfer applies the seeded multiplier only to ContractStatus.Listing.
                float coefficient = direct ? 1f : PriceCoefficient(member.Id);
                float baseCash = value * 0.2f * coefficient;
                return new Listing(seller, division, member, contract, baseCash, clubMultiplier, ComputeCupCost(rating, coefficient), direct);
            }

            internal int CupCost(int memberId, float rating) => ComputeCupCost(rating, PriceCoefficient(memberId));

            private float PriceCoefficient(int memberId) => Roll(new Random(memberId), listingPrice);

            private int ComputeCupCost(float rating, float coefficient)
            {
                float star = rating / 20f;
                var bracket = points.FirstOrDefault(row => star >= row.Star);
                int basePoints = Math.Max(2, (int)((star - bracket.Star) * bracket.A * 10f + bracket.B));
                return (int)(basePoints * coefficient);
            }

            internal (string Type, string[] Parameters) Claim(int id) => claims[id];

            private static float Roll(Random random, (float Minimum, float Maximum) range) =>
                range.Minimum + (float)random.NextDouble() * (range.Maximum - range.Minimum);

            private static float[] ReadValues(LuaTable settings, string key)
            {
                using var row = Table(settings, key, "CfgTransferSetting");
                using var values = Table(row, "value", $"CfgTransferSetting.{key}");
                return Enumerable.Range(1, values.Length).Select(index => (float)Number(values, index, key)).ToArray();
            }

            private static (float, float) ReadRange(LuaTable settings, string key)
            {
                using var row = Table(settings, key, "CfgTransferSetting");
                using var range = Table(row, "value", $"CfgTransferSetting.{key}");
                float lower = (float)Number(range, 1, key);
                float upper = (float)Number(range, 2, key);
                if (range.Length != 2 || lower < 0 || lower > upper)
                    throw new InvalidDataException($"Invalid transfer range {key}.");
                return (lower, upper);
            }
        }

        private readonly LegacyOpeningLeague league;
        private readonly LegacyOpeningConfig config;
        private readonly int gameSeed, unitySeed;
        private readonly Dictionary<DateTime, List<Listing>> listings = new();
        private readonly Dictionary<Member, Listing> directQuotes = new();
        private DateTime directQuoteDay;
        private readonly Dictionary<int, List<Terms>> renewals = new();
        private readonly List<Record> records = new();
        private readonly List<LegacyOpeningTransferHistory.Entry> completedTransfers = new();
        private readonly List<MarketCondition> listingFilters = new();

        private readonly List<(DateTime Day, int ClubId, int PlayerId)> reserveReplacements = new();
        private DateTime? firstSharedListingWindow;

        internal IReadOnlyList<LegacyOpeningTransferHistory.Entry> CompletedTransfers => completedTransfers;
        internal MarketCondition[] CaptureFilters() => listingFilters.Select(condition => condition.Copy()).ToArray();

        internal void RestoreFilters(IEnumerable<MarketCondition> saved)
        {
            listingFilters.Clear();
            if (saved != null)
                listingFilters.AddRange(saved.Where(condition => condition != null && condition.Valid).Select(condition => condition.Copy()));
        }

        // Free agents keep this same member ID on signing. Availability still comes from the live market.
        private readonly HashSet<int> followedPlayers = new();
        internal bool IsFollowed(int id) => followedPlayers.Contains(id);
        internal int[] CaptureFollows() => followedPlayers.OrderBy(id => id).ToArray();

        internal void RestoreFollows(int[] ids)
        {
            followedPlayers.Clear();
            foreach (int id in ids ?? Array.Empty<int>())
                if (id <= 0 || !followedPlayers.Add(id))
                    throw new InvalidDataException("Invalid followed player in checkpoint.");
        }

        internal bool ToggleFollow(int id)
        {
            if (followedPlayers.Add(id))
                return true;
            followedPlayers.Remove(id);
            return false;
        }

        private int transferCount;

        internal LegacyOpeningContractMarket(LegacyOpeningLeague league, LegacyOpeningConfig config, int gameSeed, int unitySeed)
        {
            this.league = league;
            this.config = config;
            this.gameSeed = gameSeed;
            this.unitySeed = unitySeed;
        }

        internal bool WindowOpen(DateTime day) => WindowStart(day.Date) != null;

        internal DateTime? WindowCloses(DateTime day) => WindowStart(day.Date)?.AddDays(WindowDays - 1);

        internal IEnumerable<(DateTime Start, DateTime End)> WindowsInYear(int year)
        {
            var january = new DateTime(year, 1, 1);
            foreach (int ordinal in config.SeasonStartDays)
            {
                var start = january.AddDays(ordinal - 1);
                yield return (start, start.AddDays(WindowDays - 1));
            }
        }

        internal DateTime? WindowStart(DateTime day)
        {
            foreach (int start in config.SeasonStartDays)
                if (day.DayOfYear >= start && day.DayOfYear - start < WindowDays)
                    return new DateTime(day.Year, 1, 1).AddDays(start - 1);
            return null;
        }

        internal long SharedListingWindowTicks => (firstSharedListingWindow ?? WindowStart(league.OpeningDate) ?? league.OpeningDate).Ticks;

        internal void RestoreSharedListingWindow(long ticks, DateTime checkpoint)
        {
            // Keep the original pool throughout the saved window because old purchases only store the member ID.
            DateTime year = new(checkpoint.Year, 1, 1);
            var nextWindow = config.SeasonStartDays.Select(start => year.AddDays(start - 1))
                .Where(start => start > checkpoint.Date).DefaultIfEmpty(year.AddYears(1).AddDays(config.SeasonStartDays.Min() - 1)).Min();
            if (ticks == 0)
            {
                firstSharedListingWindow = nextWindow;
                return;
            }
            if (ticks < (WindowStart(league.OpeningDate) ?? league.OpeningDate).Ticks || ticks > nextWindow.Ticks)
                throw new InvalidDataException("Invalid shared transfer pool start in checkpoint.");
            var startDay = new DateTime(ticks);
            if (WindowStart(startDay) != startDay)
                throw new InvalidDataException("The shared transfer pool must start at the beginning of a window.");
            firstSharedListingWindow = startDay;
        }

        internal bool UsesSharedListings(DateTime window) => !firstSharedListingWindow.HasValue || window >= firstSharedListingWindow.Value;

        internal HashSet<int> ListedAiReserves(DateTime day)
        {
            if (WindowStart(day) is not { } window)
                return new HashSet<int>();
            if (UsesSharedListings(window))
                return league.GetAiReserveListings(window).Where(item => IsAvailableReserve(item.Team, item.Player.Id, day))
                    .Select(item => item.Player.Id).ToHashSet();
            return league.GameType == Game.FPS ? new HashSet<int>() : Listings(day).Select(item => item.Player.Id).ToHashSet();
        }

        internal IReadOnlyList<Listing> Listings(DateTime day) => ListedOffers(day, allTiers: false);

        // UITransferMarket restricts only the transfer-centre tab to the enrolled level.
        // The all-player and favourites tabs retain the actual auction, including its original fee.
        internal IReadOnlyList<Listing> AllListings(DateTime day) => ListedOffers(day, allTiers: true);

        private IReadOnlyList<Listing> ListedOffers(DateTime day, bool allTiers)
        {
            if (WindowStart(day.Date) is not { } window)
                return Array.Empty<Listing>();
            bool shared = UsesSharedListings(window);
            if (listings.TryGetValue(window, out var existing))
                return AvailableListings(existing, day, shared, allTiers);

            var pool = shared ? league.GetAiReserveListings(window).Select(entry =>
                QuoteListing(entry.Team, entry.Division, entry.Player, window, league.GetTransferSellerConfig(entry.Team.Id))).ToList()
                : CreateLegacyListings(window);
            listings.Add(window, pool);
            return AvailableListings(pool, day, shared, allTiers);
        }

        // Keep the day's quote identity for selection and confirmation. Re-read the rosters
        // every time, including after another purchase on the same day.
        internal IReadOnlyList<Listing> DirectOffers(DateTime day) => EnumerateDirectOffers(day).ToArray();

        // A report, checkout or journal entry needs only one quote, not the entire market.
        private IEnumerable<Listing> EnumerateDirectOffers(DateTime day, int? playerId = null, int? sellerId = null)
        {
            day = day.Date;
            if (WindowStart(day) is not { } window)
                yield break;
            if (directQuoteDay != day)
            {
                directQuoteDay = day;
                directQuotes.Clear();
            }
            // Listings(day) exposes only the manager's tier in shared windows. A reserve in
            // another auction must never be sold as unlisted without its price multiplier.
            var listed = UsesSharedListings(window) ? ListedAiReserves(day) :
                Listings(day).Select(row => row.Player.Id).ToHashSet();
            foreach (var (team, division) in league.DirectTransferSellers(day))
            {
                if (sellerId.HasValue && team.Id != sellerId.Value)
                    continue;
                LegacyOpeningContracts contracts = null;
                foreach (var player in team.Members)
                {
                    if (playerId.HasValue && player.Id != playerId.Value)
                        continue;
                    if (listed.Contains(player.Id) || league.IsAiPendingRetirement(player.Id, day))
                        continue;
                    if (!directQuotes.TryGetValue(player, out var row))
                    {
                        contracts ??= league.GetTransferSellerConfig(team.Id).Contracts;
                        var current = PlayerAfterAgingOn(player, day);
                        row = config.ContractMarketRules.Quote(team, division, player, ResolveAiContract(player, day, contracts),
                            contracts.PlayerValue(current.Draft), current.Draft.GetOverallRating(contracts.RatingMagnification),
                            league.Publicity.TransferCost(day), direct: true);
                        directQuotes.Add(player, row);
                    }
                    yield return row;
                }
            }
        }

        internal Listing FindOffer(int teamId, int playerId, DateTime day)
        {
            bool Matches(Listing row) => row.Seller.Id == teamId && row.Player.Id == playerId;
            return AllListings(day).FirstOrDefault(Matches) ?? EnumerateDirectOffers(day, playerId, teamId).FirstOrDefault();
        }

        internal bool CurrentOffer(Listing row, DateTime day) => row != null && (row.Direct
            ? EnumerateDirectOffers(day, row.Player.Id, row.Seller.Id).FirstOrDefault() == row
            : AllListings(day).Contains(row) && IsAvailableReserve(row.Seller, row.Player.Id, day));

        internal string UnavailableReason(int playerId, DateTime day)
        {
            if (league.IsAiPendingRetirement(playerId, day))
                return LegacyTitleGameSettings.Localize("选手即将退役，无法转会。", "This player is retiring and cannot transfer.");
            if (!WindowOpen(day))
                return LegacyTitleGameSettings.Localize("转会窗口已关闭。", "The transfer window is closed.");
            if (ListedAiReserves(day).Contains(playerId))
                return LegacyTitleGameSettings.Localize("这名选手已挂牌，请在所有选手中查看最新报价。",
                    "This player is listed. Check All players for the current offer.");
            return LegacyTitleGameSettings.Localize("当前没有这名选手的转会报价。", "No transfer offer is available for this player.");
        }

        private List<Listing> CreateLegacyListings(DateTime window)
        {
            var pool = new List<Listing>();
            var random = new Random(unchecked(gameSeed ^ (window.Year * 397 + window.DayOfYear)));
            foreach (var (team, division) in league.GetTransferSellers(window))
            {
                int count = config.ContractMarketRules.ListingCount(random, team.Members.Count);
                var reserves = team.Members.Skip(MinimumMatchStarters)
                    .Where(member => !league.IsAiPendingRetirement(member.Id, window)).ToList();
                for (int selected = 0; selected < count && reserves.Count > 0; selected++)
                {
                    int index = LegacyStarterRoster.Next(random, 0, reserves.Count);
                    var player = reserves[index];
                    reserves.RemoveAt(index);
                    pool.Add(QuoteListing(team, division, player, window, config));
                }
            }
            return pool;
        }

        private Listing QuoteListing(Team team, LegacyOpeningConfig division, Member player, DateTime window, LegacyOpeningConfig sellerConfig)
        {
            var listed = league.GetAiAgedMember(player, window);
            long value = listed == player ? player.Contract.PlayerValue : sellerConfig.Contracts.PlayerValue(listed.Draft);
            return config.ContractMarketRules.Quote(team, division, player, ResolveAiContract(player, window, sellerConfig.Contracts),
                value, listed.Draft.GetOverallRating(sellerConfig.Contracts.RatingMagnification), league.Publicity.TransferCost(window));
        }

        private IReadOnlyList<Listing> AvailableListings(List<Listing> pool, DateTime day, bool shared, bool allTiers)
        {
            if (!shared)
                return league.HasAiReserveDeals ? pool.Where(item => !league.HasAiTradeSold(item.Seller.Id, item.Player.Id, day)).ToArray() : pool;

            int enrolled = league.GetEnrolledLeagueId(day);
            int level = league.LeagueOptions.Single(option => option.Id == enrolled).Level;
            return pool.Where(item => (allTiers || item.SellerLevel == level) && IsAvailableReserve(item.Seller, item.Player.Id, day)).ToArray();
        }

        private bool IsAvailableReserve(Team seller, int memberId, DateTime day) =>
            !league.IsAiPendingRetirement(memberId, day) &&
            league.GetAiRosterOn(seller, day).Members.Skip(MinimumMatchStarters).Any(member => member.Id == memberId);

        internal Terms ResolveAiContract(Member member, DateTime window, LegacyOpeningContracts contracts = null)
        {
            contracts ??= config.Contracts;
            var contract = member.Contract;
            // AI players sign a new original-duration contract on their old contract's expiry day.
            while (contract.EndDate < window)
            {
                var expires = contract.EndDate;
                var random = new Random(unchecked(unitySeed ^ member.Id ^ (int)expires.Ticks));
                int seasons = LegacyStarterRoster.Next(random, 1, 5);
                var renewed = PlayerAfterAgingOn(member, expires);
                contract = contracts.RenewAi(renewed.Draft, expires, seasons);
            }
            return contract;
        }

        // The listing fixes the base price. Publicity can settle while the window is open.
        internal TransferFee FeeFor(Listing listing, DateTime day) => new(listing.BaseCost, league.Publicity.TransferCost(day));

        internal bool MeetsTransferRequirement(Listing listing, DateTime day) =>
            ClaimAchieved(listing.Player, Math.Clamp(listing.SellerLevel + 9999, 10001, 10003), day);

        internal static string RequiredLeague(Listing listing) => listing.SellerLevel switch
        {
            <= 2 => LegacyTitleGameSettings.Localize("乙级联赛或以上", "Challenger League or higher"),
            3 => LegacyTitleGameSettings.Localize("甲级联赛或以上", "Major League or higher"),
            _ => LegacyTitleGameSettings.Localize("超级联赛", "Super League")
        };

        internal string TransferBlock(Listing listing, DateTime date) =>
            CheckTransfer(listing, date, listing == null ? default : FeeFor(listing, date));

        private string CheckTransfer(Listing listing, DateTime date, TransferFee fee) =>
            !CurrentOffer(listing, date)
                ? LegacyTitleGameSettings.Localize("当前转会窗口无法签入这名选手。", "Player unavailable this window.") :
            league.RecentlyTerminated(listing.Player.Id, date)
                ? LegacyTitleGameSettings.Localize("解约未满 30 天，选手拒绝回队。", "The player refuses to return within 30 days of termination.") :
            league.Recruitment.IsFullOn(date) ? LegacyTitleGameSettings.Localize("队伍已达 10 人。", "The squad is full.") :
            (league.RunningMobaDraft != null || listing.Direct && league.PreparedMobaDraft != null)
                ? LegacyTitleGameSettings.Localize("备赛或比赛期间阵容已锁定。", "Roster locked for the match.") :
            !MeetsTransferRequirement(listing, date)
                ? LegacyTitleGameSettings.Localize($"未达到转会要求，须在{RequiredLeague(listing)}。未扣费。",
                    $"Your club must be in the {RequiredLeague(listing)}. No charge.") :
            !league.IsReplayingFinance && !fee.HasCash(league.Balance) ? LegacyTitleGameSettings.Localize("可用资金不足。", "Insufficient funds.") :
            league.CupPoints < CupPointsFor(listing, date) ? LegacyTitleGameSettings.Localize("杯赛积分不足。", "Not enough cup points.") : "";

        internal int CupPointsFor(Listing listing, DateTime day)
        {
            if (listing.Direct)
                return listing.CupPoints;
            var current = PlayerAfterAgingOn(listing.Player, day);
            return current == listing.Player ? listing.CupPoints : config.ContractMarketRules.CupCost(current.Id,
                current.Draft.GetOverallRating(config.Contracts.RatingMagnification));
        }

        // Transfer and contract processing follow ContinueAbility on the same original day.
        internal Member PlayerAfterAgingOn(Member member, DateTime day) => league.GetAiAgedMember(member, day.Date.AddDays(1));

        internal bool ListedTeammateQualifies(Listing listing, DateTime day, int claim) =>
            MatchesTeammateClaim(PlayerAfterAgingOn(listing.Player, day).Draft, claim);

        internal long ListedPlayerValue(Listing listing, DateTime day) => RivalValue(listing.Player, day);

        internal long RivalValue(Member player, DateTime day) =>
            league.Scouting.GetSpectatorReport(player.Id, day).FullKnowledge
                ? league.GetTransferSellerConfig(player.TeamId).Contracts.PlayerValue(PlayerAfterAgingOn(player, day).Draft)
                : 0;

        internal bool HasActiveFilters => listingFilters.Any(condition => !condition.Disabled);

        // Route only searches that exclude both kinds of contracted player, including two IsNot rules.
        // Allow other criteria to match here. The live player still has to pass the complete filter below.
        internal bool FreeAgentsOnly => CanMatchContract("FreeAgent") &&
            !CanMatchContract("Listing") && !CanMatchContract("NoFreeAgent");

        private bool CanMatchContract(string status)
        {
            bool first = true, possible = true;
            foreach (var condition in listingFilters)
            {
                if (condition.Disabled)
                    continue;
                bool match = condition.Kind != FilterKind.Contract || condition.MatchesContract(status);
                possible = first ? match : condition.Or ? possible || match : possible && match;
                first = false;
            }
            return possible;
        }

        internal long? KnownFreeAgentValue(Candidate candidate, DateTime date) =>
            league.Scouting.ProspectReport(candidate, date).FullKnowledge
                ? config.Contracts.PlayerValue(candidate.Player) : (long?)null;

        internal bool MatchesFilters(Listing listing, DateTime date) => MatchesMarketFilters(listing, null, date);

        internal bool MatchesFreeAgentFilters(Candidate candidate, DateTime date) => MatchesMarketFilters(null, candidate, date);

        internal bool MatchesSquadFilters(Member member, DateTime date) => MatchesMarketFilters(null, null, date, member);

        internal long SquadPlayerValue(Member member) => config.Contracts.PlayerValue(member.Draft);

        internal bool MatchesRivalFilters(Member player, LegacyOpeningConfig division, DateTime date) =>
            MatchesMarketFilters(null, null, date, player, division);

        private bool MatchesMarketFilters(Listing listing, Candidate candidate, DateTime date,
            Member unquoted = null, LegacyOpeningConfig rivalDivision = null)
        {
            bool first = true, matches = true;
            foreach (var condition in listingFilters)
            {
                if (condition.Disabled)
                    continue;
                bool match = MatchesCondition(listing, candidate, unquoted, rivalDivision, date, condition);
                matches = first ? match : condition.Or ? matches || match : matches && match;
                first = false;
            }
            return matches;
        }

        private bool MatchesCondition(Listing listing, Candidate candidate, Member unquoted,
            LegacyOpeningConfig rivalDivision, DateTime date, MarketCondition condition)
        {
            var own = rivalDivision == null ? unquoted : null;
            var player = candidate?.Player ?? unquoted?.Draft ?? listing.Player.Draft;
            var identity = player.PlayerIdentity;
            bool equal = condition.Compare == Comparison.Equal;
            switch (condition.Kind)
            {
                case FilterKind.Position:
                    return player.Positions.Contains(condition.Option) == equal;
                case FilterKind.Nation:
                    bool sameNation = identity.Nation == condition.Option;
                    if (string.IsNullOrEmpty(condition.Region))
                        return sameNation == equal;
                    bool sameRegion = identity.Region?.Trim() == condition.Region;
                    // UITransferMarket.GetNationalityFilter excludes only foreign namesakes for IsNot.
                    return equal ? sameNation && sameRegion : sameNation || !sameRegion;
                case FilterKind.League:
                    // UITransferMarket.GetLeagueFilter requires a team for both Is and IsNot.
                    int? division = own != null ? league.GetEnrolledLeagueId(date) : (listing?.Division ?? rivalDivision)?.LeagueId;
                    return division.HasValue && (division.Value.ToString(CultureInfo.InvariantCulture) == condition.Option) == equal;
                case FilterKind.Contract:
                    if (candidate != null)
                        return condition.MatchesContract("FreeAgent");
                    bool listed = own != null ? league.ActiveListing(own.Id) != null : listing?.Direct == false;
                    return condition.MatchesContract(listed ? "Listing" : "NoFreeAgent");
                case FilterKind.Value:
                    long value = own != null ? SquadPlayerValue(own) :
                        candidate == null ? RivalValue(listing?.Player ?? unquoted, date) : KnownFreeAgentValue(candidate, date) ?? 0;
                    return Compare(value, condition.Compare,
                        LegacyTitleGameSettings.DollarsFor(condition.First, condition.Currency),
                        LegacyTitleGameSettings.DollarsFor(condition.Last, condition.Currency));
                case FilterKind.Ability:
                    var draft = listing == null && rivalDivision == null ? player :
                        PlayerAfterAgingOn(listing?.Player ?? unquoted, date).Draft;
                    int index = int.Parse(condition.Option, CultureInfo.InvariantCulture);
                    return Compare((decimal)draft.Abilities[index], condition.Compare, condition.First, condition.Last);
                default:
                    return Compare(date.Year - identity.BirthDate.Year, condition.Compare, condition.First, condition.Last);
            }
        }

        private static bool Compare(decimal value, Comparison comparison, decimal first, decimal last) => comparison switch
        {
            Comparison.Equal => value == first,
            Comparison.Unequal => value != first,
            Comparison.AtLeast => value >= first,
            Comparison.AtMost => value <= first,
            Comparison.Between => value >= first && value <= last,
            Comparison.Outside => value < first || value > last,
            _ => false
        };

        internal bool TryBuy(Listing listing, DateTime day) => ApplyPurchase(listing, day, true);

        private bool ApplyPurchase(Listing listing, DateTime day, bool useDailyTransferCost) =>
            PurchaseAtQuote(listing, day, useDailyTransferCost, null);

        private bool PurchaseAtQuote(Listing listing, DateTime day, bool useDailyTransferCost, string receiptName)
        {
            if (listing == null || listing.Direct && !useDailyTransferCost)
                return false;
            // Old checkpoints charged the opening quote even after a publicity campaign.
            var fee = useDailyTransferCost ? FeeFor(listing, day) : listing.WindowFee;
            if (CheckTransfer(listing, day, fee).Length != 0)
                return false;
            var sellerConfig = league.GetTransferSellerConfig(listing.Seller.Id);
            var generator = new LegacyStarterRoster(sellerConfig, gameSeed ^ listing.Player.Id, unitySeed ^ listing.Player.Id);
            var (player, contract) = sellerConfig.StarterRules.HasTemplate(listing.Player.Draft.TemplateId)
                ? generator.CreateTransferReplacement(listing.Player.Draft, listing.Seller.Nation, day.Date)
                : generator.CreateAuctionReplacement(listing.Seller.OriginalSlotClubId, listing.Seller.Nation, day.Date);
            var replacement = new Member(league.TransferReplacementId(transferCount), listing.Seller.Id, player, contract,
                0, player.Growth.Personality, player.Growth.TeamClaims, new Dictionary<int, float>());
            var incoming = PlayerAfterAgingOn(listing.Player, day);
            bool replacesStarter = listing.Direct && league.GetAiRosterOn(listing.Seller, day).Members
                .Take(MinimumMatchStarters).Any(member => member.Id == incoming.Id);
            receiptName ??= listing.Player.Draft.PlayerIdentity.Nickname;
            if (fee.Cash > 0 && !league.TrySpend(fee.Cash, day, LegacyOpeningFinanceLedger.Kind.Transfer,
                    "购买选手 · " + receiptName))
                return false;
            var signedMember = league.MoveTransfer(incoming, listing.Contract, replacement, CupPointsFor(listing, day), day, replacesStarter);
            if (!listing.Direct)
                listings[WindowStart(day.Date).Value].Remove(listing);
            records.Add(new Record { operation = listing.Direct ? Operation.DirectTransfer : Operation.Transfer,
                memberId = listing.Player.Id, dayTicks = day.Date.Ticks,
                useDailyTransferCost = useDailyTransferCost, hasReceiptName = true, receiptName = receiptName });
            completedTransfers.Add(new LegacyOpeningTransferHistory.Entry(signedMember, day.Date, listing.Seller, fee.Cash));
            league.SendMemberJoined(signedMember, day);
            if (!replacesStarter)
                reserveReplacements.Add((day.Date, listing.Seller.Id, replacement.Id));
            transferCount++;
            return true;
        }

        internal Terms ContractAt(Member member, DateTime day)
        {
            var current = member.Contract;
            if (renewals.TryGetValue(member.Id, out var renewalsForMember))
                foreach (var next in renewalsForMember)
                {
                    if (next.StartDate < member.Contract.StartDate)
                        continue;
                    if (day.Date <= current.EndDate || day.Date < next.StartDate)
                        break;
                    current = next;
                }
            return current;
        }

        // The player may have left since this payroll was issued. Check the signed journals.
        internal bool HasTitleBonus(int memberId, DateTime earned, DateTime due, long amount)
        {
            bool Covers(Terms terms) => terms.StartDate <= earned && due <= terms.EndDate && terms.SeasonBonus == amount;
            return renewals.TryGetValue(memberId, out var contracts) && contracts.Any(Covers) ||
                league.Recruitment.CompletedSignings.Any(signing => signing.Member.Id == memberId &&
                    signing.Date < earned && Covers(signing.Member.Contract));
        }

        internal Terms? PendingContract(Member member, DateTime day)
        {
            if (renewals.TryGetValue(member.Id, out var list) && list[^1].EndDate > ContractAt(member, day).EndDate)
                return list[^1];
            return null;
        }

        internal void CancelPendingContract(Member member, DateTime day)
        {
            // Keep the signed offer journal for the non-refundable fee and earlier payroll.
            if (PendingContract(member, day) != null)
            {
                var chain = renewals[member.Id];
                chain.RemoveAt(chain.Count - 1);
                if (chain.Count == 0)
                    renewals.Remove(member.Id);
            }
        }

        internal Terms? PreviousSignedContract(Member member)
        {
            if (!renewals.TryGetValue(member.Id, out var chain))
                return null;
            var currentTenure = chain.Where(contract => contract.StartDate >= member.Contract.StartDate).TakeLast(2).ToArray();
            return currentTenure.Length switch { 0 => null, 1 => member.Contract, _ => currentTenure[0] };
        }

        private IEnumerable<Record> RenewalRefusals(Member member, DateTime day)
        {
            var reset = league.GetCareerSeasonStart(day);
            return records.Where(entry => entry.operation == Operation.Refusal && entry.memberId == member.Id &&
                entry.dayTicks >= reset.Ticks && entry.dayTicks <= day.Date.Ticks);
        }

        private static Choice RecordedOffer(Record row) => new(row.wage, row.length, row.penalty, row.signingFee,
            row.matchBonus, row.starter, row.seasonBonus);

        private IEnumerable<Choice> RefusedTerms(Member member, DateTime day) =>
            RenewalRefusals(member, day).Select(RecordedOffer);

        internal Choice? LastRefusal(Member member, DateTime day) =>
            RefusedTerms(member, day).Select(terms => (Choice?)terms).LastOrDefault();

        internal int?[] KnownReactions(Member member, DateTime day, Choice choice, Action<int, int, int> onTriedOption = null) =>
            config.Contracts.FreeAgentOffers.KnownReactions(member.Draft, choice, RefusedTerms(member, day), onTriedOption);

        internal int PatienceRemaining(Member member, DateTime day) =>
            Math.Max(0, InitialPatience(member, day) - RenewalRefusals(member, day).Count());

        internal int InitialPatience(Member member, DateTime day)
        {
            // The original lifts a player-owned member's initial patience of one to two or three.
            int initial = member.Draft.Growth.Patience;
            if (initial == 1 && day.Date > league.OpeningDate)
                initial = LegacyStarterRoster.Next(new Random(unchecked(gameSeed ^ member.Id)), 2, 4);
            return initial;
        }

        internal string RenewalBlock(Member member, DateTime day) => RenewalBlock(member, day, restoring: false);

        internal DateTime? RenewalPausedUntil(Member member, DateTime day) => PausedRenewal(member, day)?.Resume;

        internal (Choice Offer, DateTime OfferedOn, DateTime Resume)? PausedRenewal(Member member, DateTime day) =>
            PausedOffer(Operation.CancelRenewal, member.Id, day);

        internal (Choice Offer, DateTime OfferedOn, DateTime Resume)? PausedSigning(Candidate candidate, DateTime day) =>
            PausedOffer(Operation.CancelFreeSigning, league.RecruitedMemberId(candidate.Sequence), day);

        private (Choice Offer, DateTime OfferedOn, DateTime Resume)? PausedOffer(Operation operation, int id, DateTime day)
        {
            // EMTeamMemberContract.ContinueContract decrements CanceledNegotiation once per
            // calendar day, independently of the transfer window and refusal patience.
            var last = records.LastOrDefault(entry => entry.operation == operation &&
                entry.memberId == id && entry.dayTicks <= day.Date.Ticks);
            if (last.operation != operation) return null;
            var offeredOn = new DateTime(last.dayTicks);
            var resume = offeredOn.AddDays(CancelledNegotiationDays);
            return day.Date < resume ? (RecordedOffer(last), offeredOn, resume) : null;
        }

        private string RenewalBlock(Member member, DateTime day, bool restoring)
        {
            if (!league.AllPlayerMembers.Contains(member) || league.RunningMobaDraft != null)
                return LegacyTitleGameSettings.Localize("当前不能协商该合同。", "Negotiations unavailable.");
            var current = ContractAt(member, day);
            if (day.Date > current.EndDate)
                return LegacyTitleGameSettings.Localize("本合同已到期。", "Contract expired.");
            if (PendingContract(member, day) != null)
                return LegacyTitleGameSettings.Localize("新合同已签，等待生效。", "Renewal already signed.");
            if (RenewalPausedUntil(member, day) is { } resume)
            {
                string next = LegacyTitleGameSettings.FormatDate(resume);
                return LegacyTitleGameSettings.Localize($"已取消付款，未扣费。选手在 {next} 前拒绝续约。",
                    $"Payment cancelled. No charge. The player will not negotiate until {next}.");
            }
            if (day.Date < current.RenewalWindowStart)
                return LegacyTitleGameSettings.Localize($"距到期 90 天内才可协商。{LegacyTitleGameSettings.FormatDate(current.RenewalWindowStart)} 开始。", $"Renewals open 90 days before expiry on {LegacyTitleGameSettings.FormatDate(current.RenewalWindowStart)}.");
            // The checkpoint stores current concerns, not their state on each past offer date.
            if (!restoring && league.TeamRelations.HasDiscontent(member.Id))
                return LegacyTitleGameSettings.Localize("选手暂不续约，未扣费，未消耗协商机会。", "Renewal on hold. No charge. Offers left unchanged.") +
                    "\n" + league.TeamRelations.RenewalConcernSummary(member.Id);
            if (!restoring && league.Balance < 0)
                return LegacyTitleGameSettings.Localize("财务赤字，选手暂不续约。", "The player will not renew while the club is in debt.");
            if (league.Publicity.Impression(LegacyOpeningPublicity.Audience.Player, day) < RenewalImpressionMinimum)
                return LegacyTitleGameSettings.Localize("选手舆论好感度过低，暂不续约。", "Player approval is too low to renew.");
            if (PatienceRemaining(member, day) <= 0)
                return LegacyTitleGameSettings.Localize("本转会期的协商机会已用完。", "No offers left this window.");
            foreach (int id in member.TeamClaims)
                if (!RenewalClaimSatisfied(member, id, day, restoring))
                    return RenewalRequirement(member, id);
            return "";
        }

        internal Offer QuoteRenewal(Member member, DateTime day, Choice choice, bool starter) =>
            QuoteAtSigning(member, day, choice, starter, member.Draft);

        private Offer QuoteAtSigning(Member member, DateTime day, Choice choice, bool starter,
            LegacyStarterRoster.Starter draft)
        {
            DateTime start = config.Contracts.RenewalStart(day.Date, ContractAt(member, day));
            return config.Contracts.FreeAgentOffers.Quote(config.Contracts, draft, start, choice,
                league.Publicity.PlayerSalary(day), starter);
        }

        internal bool TryOfferRenewal(Member member, DateTime day, Choice choice, bool starter)
        {
            if (RenewalBlock(member, day).Length != 0 || !config.Contracts.FreeAgentOffers.Contains(choice))
                return false;
            var offer = QuoteRenewal(member, day, choice, starter);
            if (!league.Recruitment.CanAfford(offer))
                return false;
            if (offer.Accepted)
                return true;
            RecordOffer(Operation.Refusal, member.Id, day, choice, starter);
            return false;
        }

        internal bool TryRenew(Member member, DateTime day, Choice choice, bool starter) =>
            TryRenew(member, day, choice, starter, restoring: false, null);

        internal bool TryCancelRenewal(Member member, DateTime day, Choice choice, bool restoring = false)
        {
            if (RenewalBlock(member, day, restoring).Length != 0 || !config.Contracts.FreeAgentOffers.Contains(choice) ||
                !QuoteRenewal(member, day, choice, choice.Starter).Accepted)
                return false;
            RecordOffer(Operation.CancelRenewal, member.Id, day, choice, choice.Starter);
            return true;
        }

        private bool TryRenew(Member member, DateTime day, Choice choice, bool starter, bool restoring,
            float[] renewalAbilities, string receiptName = null)
        {
            if (RenewalBlock(member, day, restoring).Length != 0 || !config.Contracts.FreeAgentOffers.Contains(choice))
                return false;
            var draft = member.Draft;
            if (renewalAbilities is { Length: > 0 })
            {
                if (renewalAbilities.Length != draft.Abilities.Count ||
                    renewalAbilities.Any(value => !float.IsFinite(value) || value is < 0f or > 100f))
                    return false;
                draft = draft.WithTraining(renewalAbilities, draft.Endurance);
            }
            var offer = QuoteAtSigning(member, day, choice, starter, draft);
            receiptName ??= member.Draft.PlayerIdentity.Nickname;
            if (!offer.Accepted || (offer.SigningFee > 0 && !league.TrySpend(offer.SigningFee, day,
                    LegacyOpeningFinanceLedger.Kind.Transfer, "续约 · " + receiptName)))
                return false;
            if (!renewals.TryGetValue(member.Id, out var list))
                renewals.Add(member.Id, list = new List<Terms>());
            list.Add(offer.Terms);
            RecordOffer(Operation.Renew, member.Id, day, choice, starter, draft.Abilities.ToArray(), receiptName);
            return true;
        }

        internal bool TryCancelFreeSigning(Candidate candidate, DateTime day, Choice choice)
        {
            var market = league.Recruitment;
            if (!market.CanNegotiate(candidate, day, choice))
                return false;
            var offer = market.Quote(candidate, day, choice);
            if (!offer.Accepted || !market.CanAfford(offer))
                return false;
            RecordOffer(Operation.CancelFreeSigning, league.RecruitedMemberId(candidate.Sequence), day, choice, choice.Starter);
            return true;
        }

        private void RecordOffer(Operation type, int id, DateTime day, Choice choice, bool starter,
            float[] abilities = null, string receiptName = null) =>
            records.Add(new Record
            {
                operation = type, memberId = id, dayTicks = day.Date.Ticks, renewalAbilities = abilities,
                hasReceiptName = receiptName != null, receiptName = receiptName,
                wage = choice.Wage, length = choice.Length, penalty = choice.Penalty, signingFee = choice.Fee,
                starter = starter, matchBonus = choice.MatchBonus, seasonBonus = choice.SeasonBonus
            });

        // The FPS checkpoint restores contracts before that season's fixtures. Coaching appointments
        // are restored later in both modes. Recheck these claims once all their inputs are present.
        private readonly List<(Member Player, int Claim, DateTime Signed)> restoredClaims = new();

        private bool RenewalClaimSatisfied(Member member, int id, DateTime day, bool restoring)
        {
            if (restoring && config.ContractMarketRules.Claim(id).Type is "CoachAbility" or
                "CupRank" or "CupRankInMonths" or "LeagueRank" or "LeagueRankInSeaons")
            {
                restoredClaims.Add((member, id, day));
                return true;
            }
            return ClaimAchieved(member, id, day);
        }

        internal void ValidateRestoredClaims()
        {
            foreach (var item in restoredClaims)
                if (!ClaimAchieved(item.Player, item.Claim, item.Signed))
                    throw new InvalidDataException("A saved renewal does not satisfy the squad requirements on its signing date.");
            restoredClaims.Clear();
        }

        private bool LeagueRankMet(DateTime day, int level, int threshold, int pastSeasons = 0)
        {
            int LeagueLevel(DateTime date) =>
                league.LeagueOptions.Single(option => option.Id == league.GetEnrolledLeagueId(date)).Level;
            DateTime Before(DateTime date) => new DateTime(date.Year, date.Month < 7 ? 1 : 7, 1).AddDays(-1);
            LegacyOpeningStandings.Entry Player(LegacyOpeningStandings table) => table.Rows.Single(row => row.IsPlayer);
            // The source rank in EMSeason is zero-based. The standings shown here use one-based ranks.
            bool Meets(LegacyOpeningStandings.Entry row) => row.Rank - 1 <= threshold;
            if (pastSeasons > 0)
            {
                DateTime end = Before(day);
                for (int i = 0; i < Math.Min(3, pastSeasons) && end >= league.OpeningDate; ++i, end = Before(end))
                {
                    int previousLevel = LeagueLevel(end);
                    if (previousLevel > level || previousLevel == level && Meets(Player(league.GetStandings(end))))
                        return true;
                }
                return false;
            }
            int currentLevel = LeagueLevel(day);
            if (currentLevel != level)
                return currentLevel > level;
            var standings = league.GetStandings(day);
            var row = Player(standings);
            if (row.Wins == 0 && threshold != standings.Rows.Count)
            {
                // EMTeam.GetLastRank only supplies a result after two seasons in the same league.
                // Without one, a provisional place (often first on opening day) cannot meet a rank claim.
                DateTime previous = Before(day);
                if (Before(previous) < league.OpeningDate ||
                    league.GetEnrolledLeagueId(previous) != league.GetEnrolledLeagueId(day))
                    return false;
                if (Meets(Player(league.GetStandings(previous))))
                    return true;
            }
            return Meets(row);
        }

        internal string RenewalRequirement(Member member, int id) => PlayerRequirement(member.Draft, id);

        internal string PlayerRequirement(LegacyStarterRoster.Starter draft, int id)
        {
            var (type, fields) = config.ContractMarketRules.Claim(id);
            int N(int field) => int.Parse(fields[field], CultureInfo.InvariantCulture);
            string L(string zh, string en) => LegacyTitleGameSettings.Localize(zh, en);
            string Division() => N(0) switch
            {
                2 => L("乙级联赛", "Challenger League"),
                3 => L("甲级联赛", "Major League"),
                _ => L("超级联赛", "Super League")
            };
            switch (type)
            {
                case "CupRank":
                case "CupRankInMonths":
                    string cup = N(1) != 0 && config.CupRewards.TryFind(N(1), 1, out var named)
                        ? LegacyOpeningCupDefinition.DisplayName(named.Name) : N(0) switch
                        {
                            1 => L("城市杯", "a city cup"),
                            2 => L("地区杯", "a regional cup"),
                            3 => L("洲际杯", "an intercontinental cup"),
                            _ => L("世界赛", "a world championship")
                        };
                    string period = type == "CupRank" ? "" : L($"最近 {N(3)} 个月内", $" in the last {N(3)} months");
                    return N(2) == 1 ? L($"{period}需赢得{cup}冠军。", $"Win {cup}{period}.")
                        : L($"{period}需取得{cup}前 {N(2)} 名。", $"Finish in the top {N(2)} of {cup}{period}.");
                case "LeagueIn":
                    return L($"需进入{Division()}或更高联赛。", $"Reach the {Division()} or higher.");
                case "LeagueRank":
                    return L($"需进入{Division()}前 {N(1) + 1} 名或更高联赛。",
                        $"Reach the top {N(1) + 1} in the {Division()} or play in a higher league.");
                case "CoachAbility":
                    return L($"需有 {N(0)} 名至少 {fields[1]} 星的教练。",
                        $"Hire {N(0)} {(N(0) == 1 ? "coach" : "coaches")} rated {fields[1]} stars or higher.");
                case "MemberAbility":
                    return DescribeTeammateClaim(id);
                case "MemberNation":
                    string code = fields[0] == "SELF" ? draft.PlayerIdentity.Nation : fields[0];
                    return L($"需有 {N(1)} 名来自{LegacyOpeningPlayerEditView.ChineseNation(code, code)}的选手。",
                        $"Have {N(1)} {(N(1) == 1 ? "player" : "players")} from {code}.");
                case "MemberFans":
                    return L($"选手需有 {N(0):N0} 名粉丝。", $"Reach {N(0):N0} fans.");
                case "TeamNation":
                    string nation = fields[0] == "SELF" ? draft.PlayerIdentity.Nation : fields[0];
                    string place = league.IdentityEditConfig.DisplayNation(nation, nation);
                    return L($"俱乐部需位于{place}。", $"The club must be based in {place}.");
                case "DonotLeave":
                    return L("留在当前俱乐部。", "Stay with the current club.");
                default:
                    return L("俱乐部未满足选手的战队要求。", "Squad requirements not met.");
            }
        }

        internal bool ClaimAchieved(Member member, int id, DateTime day) =>
            PlayerClaimMet(member.Draft, id, day, member.TeamId == league.PlayerTeam.Id);

        internal bool PlayerClaimMet(LegacyStarterRoster.Starter draft, int id, DateTime day, bool onTeam = false)
        {
            var (type, fields) = config.ContractMarketRules.Claim(id);
            int Count(int field) => int.Parse(fields[field], CultureInfo.InvariantCulture);
            float Stars(int field) => float.Parse(fields[field], CultureInfo.InvariantCulture);
            string Nation() => fields[0] == "SELF" ? draft.PlayerIdentity.Nation : fields[0];
            return type switch
            {
                "LeagueIn" => league.LeagueOptions.Single(option => option.Id == league.GetEnrolledLeagueId(day)).Level >= Count(0),
                "LeagueRank" => LeagueRankMet(day, Count(0), Count(1)),
                "LeagueRankInSeaons" => LeagueRankMet(day, Count(0), Count(1), Count(2)),
                "CupRank" => league.HasCupPlacement(league.OpeningDate, day, Count(0), Count(1), Count(2)),
                "CupRankInMonths" => league.HasCupPlacement(day.AddMonths(-Count(3)), day, Count(0), Count(1), Count(2)),
                "TeamNation" => league.PlayerClub.Nation == Nation(),
                "MemberNation" => league.AllPlayerMembers.Count(other => other.Draft.PlayerIdentity.Nation == Nation()) >= Count(1),
                "ClubLevel" => league.Construction.GetLevel(fields[0]) >= Count(1),
                "MemberFans" => draft.Fans >= Count(0),
                "CoachAbility" => league.CoachesOn(day).Count(item => item.Staff.Abilities.Average() >= Stars(1) * 20f) >= Count(0),
                "MemberAbility" => CountQualifyingTeammates(Count(2), Stars(1)) >= Count(0),
                "DonotLeave" => onTeam,
                _ => false
            };
        }

        internal int MissingTeammateClaim(Member member, DateTime day) => member.TeamClaims.FirstOrDefault(id =>
            config.ContractMarketRules.Claim(id).Type == "MemberAbility" && !ClaimAchieved(member, id, day));

        internal (string Role, string Stars, int Have, string Required) TeammateProgress(int claim)
        {
            var (_, fields) = config.ContractMarketRules.Claim(claim);
            int position = int.Parse(fields[2], CultureInfo.InvariantCulture);
            int have = CountQualifyingTeammates(position, float.Parse(fields[1], CultureInfo.InvariantCulture));
            return (PrimaryPosition(position), fields[1], have, fields[0]);
        }

        internal bool HasTeammateClaim(Member member, int id) =>
            member.TeamClaims.Contains(id) && config.ContractMarketRules.Claim(id).Type == "MemberAbility";

        internal bool SatisfiesTeammateClaim(Member member, int id, DateTime day) => ClaimAchieved(member, id, day);

        internal string DescribeTeammateClaim(int id)
        {
            var (_, values) = config.ContractMarketRules.Claim(id);
            string position = PrimaryPosition(int.Parse(values[2], CultureInfo.InvariantCulture));
            return LegacyTitleGameSettings.TeammateRequirement(values[0], values[1], position);
        }

        internal string LastSoldTeammate(int id, DateTime day)
        {
            var (_, values) = config.ContractMarketRules.Claim(id);
            float stars = float.Parse(values[1], CultureInfo.InvariantCulture);
            string position = PrimaryPosition(int.Parse(values[2], CultureInfo.InvariantCulture));
            return league.OutgoingSaleReceipts.Where(batch => batch.Key <= day.Date.Ticks).OrderByDescending(batch => batch.Key)
                .SelectMany(batch => batch).Select(league.SoldPlayerProfile)
                .FirstOrDefault(player => player.Draft.Positions[0] == position &&
                    player.Draft.GetOverallRating(config.Contracts.RatingMagnification) >= stars * 20f)
                ?.Draft.PlayerIdentity.Nickname ?? "";
        }

        private enum FpsPrimaryPosition { EntryFragger, Support, Lurker, IGL, Sniper }

        private string PrimaryPosition(int index) => config.GameType == Game.FPS
            ? ((FpsPrimaryPosition)index).ToString() : ((LegacyOpeningMobaMatchInput.Position)index).ToString();

        private bool Qualifies(LegacyStarterRoster.Starter draft, int position, float minimumStars) =>
            draft.Positions[0] == PrimaryPosition(position) &&
            draft.GetOverallRating(config.Contracts.RatingMagnification) >= minimumStars * 20f;

        private int CountQualifyingTeammates(int position, float minimumStars, Member excluding = null) =>
            league.AllPlayerMembers.Count(member => member != excluding && Qualifies(member.Draft, position, minimumStars));

        internal bool MatchesTeammateClaim(LegacyStarterRoster.Starter draft, int claim)
        {
            var (type, fields) = config.ContractMarketRules.Claim(claim);
            return type == "MemberAbility" && Qualifies(draft, int.Parse(fields[2], CultureInfo.InvariantCulture),
                float.Parse(fields[1], CultureInfo.InvariantCulture));
        }

        internal IEnumerable<(Member Teammate, int Count, float Stars, string Position)> ListingWarnings(Member leaving)
        {
            foreach (var teammate in league.AllPlayerMembers.Where(player => player != leaving))
            foreach (int claim in teammate.TeamClaims)
            {
                var (type, values) = config.ContractMarketRules.Claim(claim);
                if (type != "MemberAbility")
                    continue;
                int count = int.Parse(values[0], CultureInfo.InvariantCulture);
                float stars = float.Parse(values[1], CultureInfo.InvariantCulture);
                int position = int.Parse(values[2], CultureInfo.InvariantCulture);
                if (CountQualifyingTeammates(position, stars) >= count && CountQualifyingTeammates(position, stars, leaving) < count)
                    yield return (teammate, count, stars, PrimaryPosition(position));
            }
        }

        internal bool JoinedAfterAgingOn(int memberId, DateTime day) => records.Any(entry =>
            (entry.operation is Operation.Transfer or Operation.DirectTransfer) &&
            entry.memberId == memberId && entry.dayTicks >= day.Date.Ticks);

        internal IEnumerable<(DateTime Day, int ClubId, int PlayerId)> ReplacementReserves(DateTime start, DateTime close) =>
            reserveReplacements.Where(item => item.Day >= start && item.Day < close);

        internal Record[] Capture() => records.Select(entry =>
        {
            entry.renewalAbilities = entry.renewalAbilities?.ToArray();
            return entry;
        }).ToArray();

        internal void Restore(Record[] saved, DateTime day)
        {
            var previous = league.OpeningDate;
            foreach (Record entry in saved ?? Array.Empty<Record>())
            {
                DateTime changed = new(entry.dayTicks);
                if (changed < previous || changed > day.Date || changed != changed.Date ||
                    (entry.operation != Operation.Renew && entry.renewalAbilities is { Length: > 0 }))
                    throw new InvalidDataException("Invalid transfer or renewal date in checkpoint.");
                previous = changed;
                league.ApplyAiRosterReplayThrough(changed);
                string receiptName = entry.hasReceiptName ? entry.receiptName : null;
                bool applied;
                if (entry.operation is Operation.Transfer or Operation.DirectTransfer)
                {
                    bool direct = entry.operation == Operation.DirectTransfer;
                    var listing = direct ? EnumerateDirectOffers(changed, entry.memberId).FirstOrDefault() :
                        AllListings(changed).FirstOrDefault(row => row.Player.Id == entry.memberId);
                    applied = entry.seasonBonus == 0 && PurchaseAtQuote(listing, changed, entry.useDailyTransferCost, receiptName);
                }
                else if (entry.operation == Operation.CancelFreeSigning)
                {
                    applied = !entry.useDailyTransferCost && !entry.hasReceiptName && string.IsNullOrEmpty(entry.receiptName) &&
                        !PausedOffer(entry.operation, entry.memberId, changed).HasValue &&
                        league.Recruitment.CanRestoreCancelledSigning(entry.memberId, changed, RecordedOffer(entry));
                    if (applied)
                        records.Add(entry);
                }
                else
                {
                    var player = league.AllPlayerMembers.FirstOrDefault(member => member.Id == entry.memberId);
                    var choice = RecordedOffer(entry);
                    applied = !entry.useDailyTransferCost && player != null && (entry.operation switch
                    {
                        Operation.Renew => TryRenew(player, changed, choice, entry.starter, restoring: true, entry.renewalAbilities, receiptName),
                        Operation.Refusal => RestoreRefusal(player, changed, choice, entry.starter),
                        Operation.CancelRenewal => !entry.hasReceiptName && string.IsNullOrEmpty(entry.receiptName) &&
                            TryCancelRenewal(player, changed, choice, restoring: true),
                        _ => false
                    });
                }
                if (!applied)
                    throw new InvalidDataException("A saved transfer or renewal does not match its contract.");
            }
        }

        private bool RestoreRefusal(Member member, DateTime day, Choice choice, bool starter)
        {
            if (RenewalBlock(member, day, restoring: true).Length != 0 || !config.Contracts.FreeAgentOffers.Contains(choice) ||
                QuoteRenewal(member, day, choice, starter).Accepted)
                return false;
            RecordOffer(Operation.Refusal, member.Id, day, choice, starter);
            return true;
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        private LegacyOpeningContractMarket contractMarket;
        private int earnedCupPoints;
        public int CupPoints { get; private set; } = InitialCupPoints;

        internal LegacyOpeningContractMarket ContractMarket =>
            contractMarket ??= new LegacyOpeningContractMarket(this, config, gameSeed, unitySeed);

        internal IEnumerable<(LeagueTeam Team, LegacyOpeningConfig Division)> GetTransferSellers(DateTime window)
        {
            if (window.Date < (GameType == LegacyOpeningConfig.Game.FPS ? WinterSeasonStartDate : Spring2019StartDate))
            {
                foreach (var team in Teams.Where(team => team.Id != PlayerTeam.Id))
                    yield return (GetAiRosterOn(team, window), openingConfig);
                yield break;
            }

            var schedules = GetDomesticRegularSchedules(GetDomesticFixturesOn, window);
            foreach (var schedule in schedules)
            {
                int leagueId = schedule[0].SeasonId % 1000;
                var division = leagueId == config.LeagueId ? config :
                    leagueId == config.HigherLeagueId ? GetMiddleRoster().Config : GetTopRoster().Config;
                foreach (var team in GetSignedClubIds(schedule).Select(ResolveFixtureClub).Where(team => team.Id != PlayerTeam.Id))
                    yield return (GetAiRosterOn(team, window), division);
            }
        }

        internal IEnumerable<(LeagueTeam Team, LegacyOpeningConfig Division)> DirectTransferSellers(DateTime day)
        {
            // UITransferMarket.Show includes players outside the transfer centre's tier.
            // Keep the familiar domestic rivals first, then follow current registrations
            // (including promoted clubs), never the original slot's league level.
            int id = GetEnrolledLeagueId(day);
            var local = DomesticRetirementLeagues().Single(item => item.LeagueId == id);
            foreach (var team in RegisteredRivals(id, day))
                yield return (team, local);
            foreach (var (division, world) in AiRetirementLeagues())
            {
                if (division.LeagueId == id)
                    continue;
                foreach (int slot in GetSignedClubIds(GetAiRetirementFixtures(division, world, day)))
                {
                    var team = ResolveAiRetirementClub(world, slot);
                    if (team.Id != PlayerTeam.Id)
                        yield return (GetAiRosterOn(team, day), division);
                }
            }
        }

        internal IEnumerable<LegacyOpeningConfig> TransferDivisions() =>
            AiRetirementLeagues().Select(entry => entry.Definition);

        // A seller's original roster slot can be in another division after promotion.
        // Read the registered field used by DirectTransferSellers, without simulating missing results.
        internal sealed class TransferDivision
        {
            internal readonly LegacyOpeningConfig Definition;
            internal readonly LeagueTeam[] Teams;
            internal readonly LegacyOpeningStandings Table;
            internal readonly IReadOnlyList<LegacyRegularSchedule.Fixture> Fixtures;
            internal readonly IReadOnlyDictionary<int, LegacyOpeningAiMatchResult> DivisionResults;

            internal bool Incomplete => DivisionResults != null && Table.SettledMatches < Table.DueMatches;

            // The signed club slot is local to this competition.
            internal LeagueTeam RegisteredClub(int slot) => Teams.First(team => team.OriginalSlotClubId == slot);

            internal string RecordedScore(LegacyRegularSchedule.Fixture match)
            {
                if (!DivisionResults.TryGetValue(match.MatchId, out var game)) return null;
                int wins = match.MatchType / 2 + 1;
                return game.WinnerSide == 0 ? $"{wins}-{game.LosingWins}" : $"{game.LosingWins}-{wins}";
            }

            internal TransferDivision(LegacyOpeningConfig definition, LeagueTeam[] teams, LegacyOpeningStandings table,
                IReadOnlyList<LegacyRegularSchedule.Fixture> fixtures, IReadOnlyDictionary<int, LegacyOpeningAiMatchResult> results)
            {
                (Definition, Teams, Table, Fixtures, DivisionResults) = (definition, teams, table, fixtures, results);
            }
        }

        internal TransferDivision GetTransferDivision(int leagueId, DateTime day)
        {
            var (division, world) = AiRetirementLeagues().FirstOrDefault(pair => pair.Definition.LeagueId == leagueId);
            if (division == null)
                return null;
            var fixtures = GetAiRetirementFixtures(division, world, day);
            if (fixtures.Count == 0)
                return null;
            var field = GetSignedClubIds(fixtures).Select(slot => ResolveAiRetirementClub(world, slot))
                .Select(team => team.Id == PlayerTeam.Id ? PlayerTeam : GetAiRosterOn(team, day)).ToArray();
            IEnumerable<LegacyOpeningAiMatchResult> recorded = world?.Results.Values;
            if (world == null && day.Date < NextSeasonStartDate && !StartsInHigherLeague && leagueId != config.LeagueId)
            {
                // The two higher divisions of a bottom-tier start are saved with the promotion data.
                // Do not run CompleteCompanionLeague just because a manager opened a player profile.
                var middle = GetMiddleRoster();
                var companion = middle.Config.LeagueId == leagueId ? middle : GetTopRoster();
                recorded = companion.Results ?? Array.Empty<LegacyOpeningAiMatchResult>();
            }
            var results = recorded?.Where(result => result.Fixture.SeasonId == fixtures[0].SeasonId &&
                result.Fixture.Date.Date <= day.Date).ToDictionary(result => result.Fixture.MatchId);
            var standings = results == null ? CalculateStandings(fixtures, day.Date) :
                WorldAiTable(fixtures, day.Date, field, results.Values);
            return new TransferDivision(division, field, standings, fixtures, results);
        }

        // Scouting stays open between windows. Resolve the same registered clubs as direct offers
        // without generating any quotes or loading unrelated markets.
        internal IEnumerable<LeagueTeam> RegisteredRivals(int leagueId, DateTime day)
        {
            foreach (int slot in GetSignedClubIds(GetDomesticFixturesOn(leagueId, day)))
            {
                var team = ResolveFixtureClub(slot);
                if (team.Id != PlayerTeam.Id)
                    yield return GetAiRosterOn(team, day);
            }
        }

        internal int TransferReplacementId(int index) => checked(firstPlayerMemberId + 10000 + index);

        private (LeagueTeam[] Teams, LegacyOpeningConfig Definition) GetTransferRoster(int teamId)
        {
            if (slots.Any(team => team.Id == teamId))
                return (slots, config);
            if (promotionLeague?.Teams.Any(team => team.Id == teamId) == true)
                return (promotionLeague.Teams, promotionLeague.Config);
            if (topLeague?.Teams.Any(team => team.Id == teamId) == true)
                return (topLeague.Teams, topLeague.Config);
            if (FindWorldRoster(teamId) is { } world)
                return (world.Teams, world.Config);
            throw new InvalidOperationException($"AI club {teamId} could not be found in the configured rosters.");
        }

        internal LegacyOpeningConfig GetTransferSellerConfig(int teamId) => GetTransferRoster(teamId).Definition;

        internal Member MoveTransfer(Member outgoing, Terms contract, Member replacement, int points, DateTime day, bool replacesStarter)
        {
            RecordAiRosterChange(outgoing.TeamId, day, outgoing.Id, replacement, replaceStarter: replacesStarter);
            var incoming = new Member(outgoing.Id, PlayerTeam.Id, outgoing.Draft, contract,
                outgoing.Experience, outgoing.Personality, outgoing.TeamClaims, outgoing.Relations);
            RegisterPlayerRecruit(incoming);
            CupPoints -= points;
            return incoming;
        }

        internal void EarnCupPoints(int amount)
        {
            if (amount < 0)
                throw new ArgumentOutOfRangeException(nameof(amount));
            earnedCupPoints = checked(earnedCupPoints + amount);
            CupPoints = checked(CupPoints + amount);
        }

        internal int EarnedCupPoints => earnedCupPoints;
        internal LegacyOpeningContractMarket.Record[] CaptureContractMarket() => contractMarket?.Capture();

        internal bool JoinedThroughTransferAfterAgingOn(int memberId, DateTime day) =>
            contractMarket?.JoinedAfterAgingOn(memberId, day) == true;

        internal Terms ContractAt(Member member, DateTime day)
        {
            var terms = contractMarket?.ContractAt(member, day) ?? member.Contract;
            return teamRelations?.ApplySalary(member.Id, day, terms) ?? terms;
        }
        internal long SalaryOn(Member member, DateTime day)
        {
            var contract = ContractAt(member, day);
            return day.Date <= contract.EndDate ? contract.MonthlySalary : 0;
        }

        internal long MonthlyPayrollOn(DateTime day) =>
            AllPlayerMembers.Sum(member => SalaryOn(member, day)) +
            CoachesOn(day).Concat(ObserversOn(day)).Sum(staff => staff.MonthlySalary);
    }
}
