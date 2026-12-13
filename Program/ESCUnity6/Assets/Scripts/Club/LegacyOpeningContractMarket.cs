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

        internal enum Operation { Transfer, Renew, Refusal }

        [Serializable]
        internal struct Record
        {
            public Operation operation;
            public int memberId, wage, length, penalty, signingFee, matchBonus;
            public bool starter;
            public long dayTicks;
        }

        internal sealed class Listing
        {
            internal readonly Team Seller;
            internal readonly Member Player;
            internal readonly Terms Contract;
            internal readonly long Cash;
            internal readonly int CupPoints, SellerLevel;
            private readonly float exactCashCost;

            internal Listing(Team seller, int sellerLevel, Member member, Terms contract, float cash, int points)
            {
                Seller = seller;
                SellerLevel = sellerLevel;
                Player = member;
                Contract = contract;
                exactCashCost = cash;
                Cash = (long)cash;
                CupPoints = points;
            }

            internal bool HasCash(long balance) => exactCashCost <= 0 || balance >= exactCashCost;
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

            internal Listing Quote(Team seller, int sellerLevel, Member member, Terms contract, long value, float rating, float clubMultiplier)
            {
                float coefficient = PriceCoefficient(member.Id);
                float baseCash = value * 0.2f * coefficient;
                float cash = baseCash + baseCash * (clubMultiplier - 1f);
                return new Listing(seller, sellerLevel, member, contract, cash, ComputeCupCost(rating, coefficient));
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
        private readonly Dictionary<int, List<Terms>> renewals = new();
        private readonly List<Record> records = new();
        private readonly List<LegacyOpeningTransferHistory.Entry> completedTransfers = new();

        private readonly List<(DateTime Day, int ClubId, int PlayerId)> reserveReplacements = new();

        internal IReadOnlyList<LegacyOpeningTransferHistory.Entry> CompletedTransfers => completedTransfers;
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

        internal DateTime? WindowStart(DateTime day)
        {
            foreach (int start in config.SeasonStartDays)
                if (day.DayOfYear >= start && day.DayOfYear - start < WindowDays)
                    return new DateTime(day.Year, 1, 1).AddDays(start - 1);
            return null;
        }

        internal IReadOnlyList<Listing> Listings(DateTime day)
        {
            if (WindowStart(day.Date) is not { } window)
                return Array.Empty<Listing>();
            if (listings.TryGetValue(window, out var existing))
                return AvailableListings(existing, day);

            var pool = new List<Listing>();
            var random = new Random(unchecked(gameSeed ^ (window.Year * 397 + window.DayOfYear)));
            foreach (var (team, level) in league.GetTransferSellers(window))
            {
                int count = config.ContractMarketRules.ListingCount(random, team.Members.Count);
                var reserves = team.Members.Skip(MinimumMatchStarters)
                    .Where(member => !league.IsAiPendingRetirement(member.Id, window)).ToList();
                for (int selected = 0; selected < count && reserves.Count > 0; selected++)
                {
                    int index = LegacyStarterRoster.Next(random, 0, reserves.Count);
                    var player = reserves[index];
                    reserves.RemoveAt(index);
                    var listed = league.GetAiAgedMember(player, window);
                    long value = listed == player ? player.Contract.PlayerValue : config.Contracts.PlayerValue(listed.Draft);
                    pool.Add(config.ContractMarketRules.Quote(team, level, player, ResolveAiContract(player, window),
                        value, listed.Draft.GetOverallRating(config.Contracts.RatingMagnification), league.Publicity.TransferCost(window)));
                }
            }
            listings.Add(window, pool);
            return AvailableListings(pool, day);
        }

        private IReadOnlyList<Listing> AvailableListings(List<Listing> pool, DateTime day) =>
            league.HasAiReserveDeals ? pool.Where(item => !league.HasAiTradeSold(item.Seller.Id, item.Player.Id, day)).ToArray() : pool;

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

        internal string TransferBlock(Listing listing, DateTime date) =>
            !WindowOpen(date) || !Listings(date).Contains(listing) || league.IsAiPendingRetirement(listing.Player.Id, date) ||
                !league.GetAiRosterOn(listing.Seller, date).Members.Skip(MinimumMatchStarters).Any(member => member.Id == listing.Player.Id)
                ? "选手未在当前窗口挂牌。" :
            league.Recruitment.IsFullOn(date) ? "队伍已达 10 人。" :
            league.RunningMobaDraft != null ? "比赛期间阵容已锁定。" :
            !ClaimAchieved(listing.Player, Math.Clamp(listing.SellerLevel + 9999, 10001, 10003), date)
                ? "俱乐部未达到对方联赛要求。" :
            !league.IsReplayingFinance && !listing.HasCash(league.Balance) ? "可用资金不足。" :
            league.CupPoints < CupPointsFor(listing, date) ? "杯赛积分不足。" : "";

        internal int CupPointsFor(Listing listing, DateTime day)
        {
            var current = PlayerAfterAgingOn(listing.Player, day);
            return current == listing.Player ? listing.CupPoints : config.ContractMarketRules.CupCost(current.Id,
                current.Draft.GetOverallRating(config.Contracts.RatingMagnification));
        }

        // Transfer and contract processing follow ContinueAbility on the same original day.
        private Member PlayerAfterAgingOn(Member member, DateTime day) => league.GetAiAgedMember(member, day.Date.AddDays(1));

        internal bool TryBuy(Listing listing, DateTime day)
        {
            if (listing == null || TransferBlock(listing, day).Length != 0)
                return false;
            var sellerConfig = league.GetTransferSellerConfig(listing.Seller.Id);
            var generator = new LegacyStarterRoster(sellerConfig, gameSeed ^ listing.Player.Id, unitySeed ^ listing.Player.Id);
            var (player, contract) = sellerConfig.StarterRules.HasTemplate(listing.Player.Draft.TemplateId)
                ? generator.CreateTransferReplacement(listing.Player.Draft, listing.Seller.Nation, day.Date)
                : generator.CreateAuctionReplacement(listing.Seller.OriginalSlotClubId, listing.Seller.Nation, day.Date);
            var replacement = new Member(league.TransferReplacementId(transferCount), listing.Seller.Id, player, contract,
                0, player.Growth.Personality, player.Growth.TeamClaims, new Dictionary<int, float>());
            if (listing.Cash > 0 && !league.TrySpend(listing.Cash, day, LegacyOpeningFinanceLedger.Kind.Transfer,
                    "购买选手 · " + listing.Player.Draft.PlayerIdentity.Nickname))
                return false;
            var incoming = PlayerAfterAgingOn(listing.Player, day);
            var signedMember = league.MoveTransfer(incoming, listing.Contract, replacement, CupPointsFor(listing, day), day);
            listings[WindowStart(day.Date).Value].Remove(listing);
            records.Add(new Record { operation = Operation.Transfer, memberId = listing.Player.Id, dayTicks = day.Date.Ticks });
            completedTransfers.Add(new LegacyOpeningTransferHistory.Entry(signedMember, day.Date, listing.Seller, listing.Cash));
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

        internal Terms? PendingContract(Member member, DateTime day)
        {
            if (renewals.TryGetValue(member.Id, out var list) && list[^1].EndDate > ContractAt(member, day).EndDate)
                return list[^1];
            return null;
        }

        internal Terms? PreviousSignedContract(Member member)
        {
            if (!renewals.TryGetValue(member.Id, out var chain))
                return null;
            var currentTenure = chain.Where(contract => contract.StartDate >= member.Contract.StartDate).TakeLast(2).ToArray();
            return currentTenure.Length switch { 0 => null, 1 => member.Contract, _ => currentTenure[0] };
        }

        internal int PatienceRemaining(Member member, DateTime day)
        {
            var reset = new DateTime(day.Year, 1, 1).AddDays(config.SeasonStartDays.Last(start => start <= day.DayOfYear) - 1);
            int refused = records.Count(entry => entry.operation == Operation.Refusal && entry.memberId == member.Id &&
                entry.dayTicks >= reset.Ticks && entry.dayTicks <= day.Date.Ticks);
            // The original lifts a player-owned member's initial patience of one to two or three.
            int initial = member.Draft.Growth.Patience;
            if (initial == 1 && day.Date > league.OpeningDate)
                initial = LegacyStarterRoster.Next(new Random(unchecked(gameSeed ^ member.Id)), 2, 4);
            return Math.Max(0, initial - refused);
        }

        internal string RenewalBlock(Member member, DateTime day) => RenewalBlock(member, day, restoring: false);

        private string RenewalBlock(Member member, DateTime day, bool restoring)
        {
            if (!league.AllPlayerMembers.Contains(member) || league.RunningMobaDraft != null)
                return "当前不能协商该合同。";
            var current = ContractAt(member, day);
            if (day.Date > current.EndDate)
                return "本合同已到期。";
            if (PendingContract(member, day) != null)
                return "新合同已签，等待生效。";
            if (day.Date < current.RenewalWindowStart)
                return $"距到期 90 天内才可协商。{current.RenewalWindowStart:yyyy-MM-dd} 开始。";
            if (!restoring && league.Balance < 0)
                return "财务赤字，选手暂不续约。";
            if (league.Publicity.Impression(LegacyOpeningPublicity.Audience.Player, day) < RenewalImpressionMinimum)
                return "选手舆论好感度过低，暂不续约。";
            if (PatienceRemaining(member, day) <= 0)
                return "本转会期的协商机会已用完。";
            if (member.TeamClaims.Any(id => !ClaimAchieved(member, id, day)))
                return "俱乐部未满足选手的战队要求。";
            return "";
        }

        internal Offer QuoteRenewal(Member member, DateTime day, Choice choice, bool starter)
        {
            DateTime start = config.Contracts.RenewalStart(day.Date, ContractAt(member, day));
            return config.Contracts.FreeAgentOffers.Quote(config.Contracts, member.Draft, start, choice,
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
            RecordOffer(Operation.Refusal, member, day, choice, starter);
            return false;
        }

        internal bool TryRenew(Member member, DateTime day, Choice choice, bool starter) =>
            TryRenew(member, day, choice, starter, restoring: false);

        private bool TryRenew(Member member, DateTime day, Choice choice, bool starter, bool restoring)
        {
            if (RenewalBlock(member, day, restoring).Length != 0 || !config.Contracts.FreeAgentOffers.Contains(choice))
                return false;
            var offer = QuoteRenewal(member, day, choice, starter);
            if (!offer.Accepted || (offer.SigningFee > 0 && !league.TrySpend(offer.SigningFee, day,
                    LegacyOpeningFinanceLedger.Kind.Transfer, "续约 · " + member.Draft.PlayerIdentity.Nickname)))
                return false;
            if (!renewals.TryGetValue(member.Id, out var list))
                renewals.Add(member.Id, list = new List<Terms>());
            list.Add(offer.Terms);
            RecordOffer(Operation.Renew, member, day, choice, starter);
            return true;
        }

        private void RecordOffer(Operation type, Member member, DateTime day, Choice choice, bool starter) =>
            records.Add(new Record
            {
                operation = type, memberId = member.Id, dayTicks = day.Date.Ticks,
                wage = choice.Wage, length = choice.Length, penalty = choice.Penalty, signingFee = choice.Fee,
                starter = starter, matchBonus = choice.MatchBonus
            });

        private bool ClaimAchieved(Member member, int id, DateTime day)
        {
            var (type, fields) = config.ContractMarketRules.Claim(id);
            int Count(int field) => int.Parse(fields[field], CultureInfo.InvariantCulture);
            float Stars(int field) => float.Parse(fields[field], CultureInfo.InvariantCulture);
            string Nation() => fields[0] == "SELF" ? member.Draft.PlayerIdentity.Nation : fields[0];
            return type switch
            {
                "LeagueIn" => league.LeagueOptions.Single(option => option.Id == league.GetEnrolledLeagueId(day)).Level >= Count(0),
                "TeamNation" => league.PlayerClub.Nation == Nation(),
                "MemberNation" => league.AllPlayerMembers.Count(other => other.Draft.PlayerIdentity.Nation == Nation()) >= Count(1),
                "ClubLevel" => league.Construction.GetLevel(fields[0]) >= Count(1),
                "MemberFans" => member.Draft.Fans >= Count(0),
                "CoachAbility" => league.CoachesOn(day).Count(item => item.Staff.Abilities.Average() >= Stars(1) * 20f) >= Count(0),
                "MemberAbility" => CountQualifyingTeammates(Count(2), Stars(1)) >= Count(0),
                "DonotLeave" => member.TeamId == league.PlayerTeam.Id,
                _ => false
            };
        }

        internal int MissingTeammateClaim(Member member, DateTime day) => member.TeamClaims.FirstOrDefault(id =>
            config.ContractMarketRules.Claim(id).Type == "MemberAbility" && !ClaimAchieved(member, id, day));

        internal bool HasTeammateClaim(Member member, int id) =>
            member.TeamClaims.Contains(id) && config.ContractMarketRules.Claim(id).Type == "MemberAbility";

        internal bool SatisfiesTeammateClaim(Member member, int id, DateTime day) => ClaimAchieved(member, id, day);

        internal string DescribeTeammateClaim(int id)
        {
            var (_, values) = config.ContractMarketRules.Claim(id);
            string position = PrimaryPosition(int.Parse(values[2], CultureInfo.InvariantCulture));
            return $"队内拥有{values[0]}名{values[1]}星{LegacyOpeningCoachView.TrainingPositionName(position)}选手";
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

        private int CountQualifyingTeammates(int position, float minimumStars, Member excluding = null) =>
            league.AllPlayerMembers.Count(member => member != excluding && member.Draft.Positions[0] == PrimaryPosition(position) &&
                member.Draft.GetOverallRating(config.Contracts.RatingMagnification) >= minimumStars * 20f);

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
            entry.operation == Operation.Transfer && entry.memberId == memberId && entry.dayTicks >= day.Date.Ticks);

        internal IEnumerable<(DateTime Day, int ClubId, int PlayerId)> ReplacementReserves(DateTime start, DateTime close) =>
            reserveReplacements.Where(item => item.Day >= start && item.Day < close);

        internal Record[] Capture() => records.ToArray();

        internal void Restore(Record[] saved, DateTime day)
        {
            var previous = league.OpeningDate;
            foreach (Record entry in saved ?? Array.Empty<Record>())
            {
                DateTime changed = new(entry.dayTicks);
                if (changed < previous || changed > day.Date || changed != changed.Date)
                    throw new InvalidDataException("Invalid transfer or renewal date in checkpoint.");
                previous = changed;
                league.ApplyAiRosterReplayThrough(changed);
                bool applied;
                if (entry.operation == Operation.Transfer)
                {
                    var listing = Listings(changed).FirstOrDefault(row => row.Player.Id == entry.memberId);
                    applied = TryBuy(listing, changed);
                }
                else
                {
                    var player = league.AllPlayerMembers.FirstOrDefault(member => member.Id == entry.memberId);
                    var choice = new Choice(entry.wage, entry.length, entry.penalty, entry.signingFee, entry.matchBonus);
                    applied = player != null && (entry.operation switch
                    {
                        Operation.Renew => TryRenew(player, changed, choice, entry.starter, restoring: true),
                        Operation.Refusal => RestoreRefusal(player, changed, choice, entry.starter),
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
            RecordOffer(Operation.Refusal, member, day, choice, starter);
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

        internal IEnumerable<(LeagueTeam Team, int Level)> GetTransferSellers(DateTime window)
        {
            if (window.Date < (GameType == LegacyOpeningConfig.Game.FPS ? WinterSeasonStartDate : Spring2019StartDate))
            {
                foreach (var team in Teams.Where(team => team.Id != PlayerTeam.Id))
                    yield return (GetAiRosterOn(team, window), config.Level);
                yield break;
            }

            var schedules = GetDomesticRegularSchedules(GetDomesticFixturesOn, window);
            foreach (var schedule in schedules)
            {
                int leagueId = schedule[0].SeasonId % 1000;
                int level = LeagueOptions.Single(option => option.Id == leagueId).Level;
                foreach (var team in GetSignedClubIds(schedule).Select(ResolveFixtureClub).Where(team => team.Id != PlayerTeam.Id))
                    yield return (GetAiRosterOn(team, window), level);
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

        internal Member MoveTransfer(Member outgoing, Terms contract, Member replacement, int points, DateTime day)
        {
            RecordAiRosterChange(outgoing.TeamId, day, outgoing.Id, replacement);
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
