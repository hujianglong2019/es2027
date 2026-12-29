using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using static ESportsClub.Club.LegacyTitleGameSettings;
using ESportsClub.Configuration;
using UnityEngine;
using XLua;
using static ESportsClub.Club.LegacyOpeningConfig;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using OriginalSort = ESportsClub.Club.LegacyStarterDevelopmentRules.Catalog;
using Random = System.Random;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningCommunication
    {
        internal enum OfferKind { Training, Trade }
        internal enum OfferStatus { Waiting, Active, Accepted, Declined, Expired, Completed }
        internal enum ResourceKind { Money, Experience, HeroUnderstanding, Credit, CupPoints }

        internal readonly struct Resource
        {
            internal ResourceKind Kind { get; }
            internal float Amount { get; }
            internal int MemberId { get; }
            internal int HeroId { get; }

            internal Resource(ResourceKind kind, float amount, int memberId = 0, int heroId = 0) =>
                (Kind, Amount, MemberId, HeroId) = (kind, amount, memberId, heroId);
        }

        internal readonly struct TrainingSelection
        {
            internal int MemberId { get; }
            internal IReadOnlyList<int> HeroIds { get; }

            internal TrainingSelection(int memberId, IReadOnlyList<int> heroIds) =>
                (MemberId, HeroIds) = (memberId, heroIds == null ? Array.Empty<int>() : Array.AsReadOnly(heroIds.ToArray()));
        }

        internal sealed class Offer
        {
            internal int Id { get; }
            internal OfferKind Kind { get; }
            internal OfferStatus Status { get; set; }
            internal int ClubId { get; }
            internal string ClubName { get; }
            internal DateTime OfferedOn { get; }
            internal DateTime ExpiresOn => OfferedOn.AddDays(RequestDays);
            internal DateTime CompletesOn { get; set; }
            internal DateTime AcceptedOn { get; set; }
            internal int TargetPosition { get; }
            internal int TargetHeroRole { get; }
            internal bool IsRead { get; set; }
            internal bool IsDeferred { get; set; }
            internal bool IsCompletionRead { get; set; }
            internal bool IsCompletionAcknowledged { get; set; }
            internal IReadOnlyList<Resource> Requested { get; }
            internal IReadOnlyList<Resource> Offered { get; set; }
            internal IReadOnlyList<Resource> Rewards { get; set; } = Array.Empty<Resource>();
            internal IReadOnlyList<int> MemberIds { get; set; } = Array.Empty<int>();
            internal IReadOnlyList<TrainingSelection> Selections { get; set; } = Array.Empty<TrainingSelection>();
            internal int TrainingDays { get; set; }

            internal Offer(int id, OfferKind kind, int clubId, string clubName, DateTime date, int position, int role,
                IReadOnlyList<Resource> requested, IReadOnlyList<Resource> offered) =>
                (Id, Kind, ClubId, ClubName, OfferedOn, TargetPosition, TargetHeroRole, Requested, Offered) =
                (id, kind, clubId, clubName, date, position, role, requested, offered);
        }

        private const int RequestDays = 30;
        private const int MaxUnderstanding = 1000;
        private const int MaxTradeMoney = 300_000;
        private const int MaxTrainingHeroTargets = 3;
        private const Email TrainingFinishedMail = (Email)1301;

        private static readonly string[] PositionKeys = { "Top", "Jungle", "Mid", "Adc", "Support" };
        private static readonly string[] HeroRoles = { "", "Fighters", "Master", "Assassin", "Tank", "Shooter", "Support" };
        private static readonly Lazy<Rules> OriginalRules = new(() => new Rules());

        private readonly LegacyOpeningLeague league;
        private readonly int seed;
        private readonly List<Offer> offers = new();
        private readonly Dictionary<(int MemberId, int Target), int> understanding = new();
        // EMTrainingManager keeps the last set of targets per primary position, independent of duration.
        private readonly Dictionary<int, int[]> trainingPlans = new();
        private DateTime latestDay;
        private int week, tradeWeekday, trainingWeekday, spentCredit;

        internal LegacyOpeningCommunication(LegacyOpeningLeague league, int seed)
        {
            this.league = league;
            this.seed = seed;
            latestDay = league.OpeningDate.Date;
        }

        internal static string TrainingRole(int index) => HeroRoles[index];
        internal static IReadOnlyList<(int Days, int EnduranceCost)> TrainingOptions => OriginalRules.Value.Options;
        internal IReadOnlyList<Offer> Offers => offers.AsReadOnly();
        internal int AvailableCredit => checked(league.InitialCredit + league.MatchMail.EarnedCredit - spentCredit - league.SpentEndorsementCredit);
        internal int UnreadCount => offers.Count(offer => IsMailVisible(offer) && !offer.IsRead)
            + offers.Count(offer => IsCompletionMailVisible(offer) && !offer.IsCompletionRead);
        internal bool HasPending => offers.Any(offer =>
            offer.Status == OfferStatus.Waiting && !offer.IsDeferred && IsMailVisible(offer) && !league.Settings.IsEmailAutoConfirmed(MailType(offer))
            || IsCompletionMailVisible(offer) && !offer.IsCompletionAcknowledged && !league.Settings.IsEmailAutoConfirmed(TrainingFinishedMail));

        internal bool IsMailVisible(Offer offer) => league.Settings.IsEmailEnabled(MailType(offer));
        internal bool IsCompletionMailVisible(Offer offer) => offer.Status == OfferStatus.Completed &&
            league.Settings.IsEmailEnabled(TrainingFinishedMail);

        internal void MarkRead(int id)
        {
            if (Find(id) is { } offer)
                offer.IsRead = true;
        }

        internal bool TryDefer(int id)
        {
            if (Find(id) is not { Status: OfferStatus.Waiting, IsDeferred: false } offer)
                return false;
            offer.IsRead = true;
            offer.IsDeferred = true;
            return true;
        }

        internal void MarkCompletionRead(int id)
        {
            if (Find(id) is { Status: OfferStatus.Completed } offer)
                offer.IsCompletionRead = true;
        }

        internal bool TryAcknowledgeCompletion(int id)
        {
            if (Find(id) is not { Status: OfferStatus.Completed, IsCompletionAcknowledged: false } offer)
                return false;
            offer.IsCompletionRead = true;
            offer.IsCompletionAcknowledged = true;
            return true;
        }

        internal bool IsTraining(int memberId) => offers.Any(offer => offer.Status == OfferStatus.Active && offer.MemberIds.Contains(memberId));

        internal int HeroUnderstanding(int memberId, int target)
        {
            if (understanding.TryGetValue((memberId, target), out int value))
                return value;
            var member = FindMember(memberId);
            if (member == null || !IsTarget(target))
                return 0;

            int legacy = member.Draft.Development.Skills
                .Where(skill => target > 0 ? skill.HeroId == target : skill.HeroId == 0 && skill.Character == HeroRoles[-target])
                .Sum(skill => OriginalRules.Value.ResearchCost.ElementAtOrDefault(skill.Stars - 1));
            return Math.Min(MaxUnderstanding, legacy);
        }

        internal bool TrySpendUnderstanding(int memberId, int target, int amount)
        {
            if (amount <= 0 || FindMember(memberId) == null || !IsTarget(target) || HeroUnderstanding(memberId, target) < amount)
                return false;
            ChangeUnderstanding(memberId, target, -amount);
            return true;
        }

        internal void FixUnderstanding(int memberId, int target)
        {
            if (IsTarget(target))
                understanding.TryAdd((memberId, target), HeroUnderstanding(memberId, target));
        }

        internal void AddMatchUnderstanding(int memberId, int target, int amount)
        {
            if (amount > 0 && IsTarget(target))
                ChangeUnderstanding(memberId, target, amount);
        }

        internal IReadOnlyList<Offer> AdvanceThrough(DateTime day)
        {
            day = day.Date;
            if (league.Stage != LegacyOpeningLeague.OpeningStage.Confirmed || day <= latestDay)
                return Array.Empty<Offer>();

            var generated = new List<Offer>();
            while (latestDay < day)
            {
                latestDay = latestDay.AddDays(1);
                foreach (var offer in offers)
                {
                    if (offer.Status == OfferStatus.Waiting && offer.ExpiresOn <= latestDay)
                    {
                        offer.Status = OfferStatus.Expired;
                        offer.IsRead = true;
                    }
                    else if (offer.Status == OfferStatus.Active && offer.CompletesOn <= latestDay)
                        FinishTraining(offer);
                }

                int currentWeek = OriginalWeek(latestDay);
                if (currentWeek != week)
                {
                    week = currentWeek;
                    var random = RandomFor(latestDay, 0);
                    tradeWeekday = Next(random, 1, 8);
                    trainingWeekday = Next(random, 1, 8);
                }

                int weekday = (int)latestDay.DayOfWeek + 1;
                if (weekday == tradeWeekday)
                    Generate(OfferKind.Trade, generated);
                if (weekday == trainingWeekday)
                    Generate(OfferKind.Training, generated);
            }
            return generated.AsReadOnly();
        }

        private void RememberTargets(IReadOnlyList<TrainingSelection> selections)
        {
            foreach (var selection in selections)
            {
                var member = FindMember(selection.MemberId);
                if (member == null) continue;
                int position = Array.IndexOf(PositionKeys, member.Draft.Positions.FirstOrDefault());
                if (position >= 0)
                    trainingPlans[position] = selection.HeroIds.ToArray();
            }
        }

        internal IReadOnlyList<TrainingSelection> PreviousTrainingPlan()
        {
            var result = new List<TrainingSelection>();
            var starters = league.PlayerTeam.Members;
            for (int slot = 0; slot < Math.Min(starters.Count, PositionKeys.Length); slot++)
                if (trainingPlans.TryGetValue(slot, out var targets))
                    result.Add(new TrainingSelection(starters[slot].Id, targets));
            return result;
        }

        private void RestoreTrainingPlans(SavedPlan[] plans)
        {
            if (plans == null || plans.Length == 0)
            {
                // Older local saves only have the individual invitations. Never infer targets for a departed player.
                foreach (var offer in offers.Where(o => o.Kind == OfferKind.Training &&
                             o.Status is OfferStatus.Active or OfferStatus.Completed)
                         .OrderBy(o => o.CompletesOn.AddDays(-o.TrainingDays)).ThenBy(o => o.Id))
                    RememberTargets(offer.Selections);
                return;
            }
            foreach (var plan in plans)
            {
                if (plan == null || plan.position < 0 || plan.position >= PositionKeys.Length ||
                    !ValidTargets(plan.heroes) || !trainingPlans.TryAdd(plan.position, plan.heroes.ToArray()))
                    throw new InvalidDataException("Invalid club communication training plan.");
            }
        }

        private bool ValidTargets(IReadOnlyList<int> targets) =>
            targets != null && targets.Count <= MaxTrainingHeroTargets && targets.All(IsTarget) &&
            targets.Distinct().Count() == targets.Count;

        internal string TrainingMemberBlocker(int memberId, int durationDays)
        {
            var option = TrainingOptions.FirstOrDefault(row => row.Days == durationDays);
            if (option.Days == 0)
                return Localize("请选择集训时长。", "Select a training duration.");
            var member = FindMember(memberId);
            if (member == null)
                return Localize("仅本俱乐部选手可报名集训。", "Only club members can join training.");
            if (IsTraining(memberId))
                return Localize("该选手已有进行中的联合训练。", "Already in joint training.");
            return member.Draft.Endurance < option.EnduranceCost ? Localize("该选手耐力不足。", "Low stamina.") : string.Empty;
        }

        internal bool TryAcceptTraining(int id, DateTime day, int durationDays, IReadOnlyList<int> memberIds, out string error) =>
            TryAcceptTraining(id, day, durationDays,
                memberIds?.Select(memberId => new TrainingSelection(memberId, null)).ToArray(), out error);

        internal bool TryAcceptTraining(int id, DateTime day, int durationDays, IReadOnlyList<TrainingSelection> members, out string error)
        {
            var offer = WaitingOffer(id, day);
            if (offer?.Kind != OfferKind.Training)
                return Fail(Localize("联合训练邀请已处理或过期。", "This training invitation was answered or expired."), out error);
            if (members == null || members.Count == 0 || members.Select(member => member.MemberId).Distinct().Count() != members.Count)
                return Fail(Localize("请为联合训练选择至少一位选手。", "Select at least one player for joint training."), out error);
            foreach (var selection in members)
            {
                error = TrainingMemberBlocker(selection.MemberId, durationDays);
                if (error.Length > 0)
                    return false;
                if (!ValidTargets(selection.HeroIds))
                    return Fail(Localize("每位选手最多可选择三个不同的英雄或定位。", "Choose up to three distinct heroes or roles per player."), out error);
            }

            int cost = TrainingOptions.Single(row => row.Days == durationDays).EnduranceCost;
            foreach (var selection in members)
            {
                var member = FindMember(selection.MemberId);
                UpdateMember(member, member.Experience, member.Draft.Endurance - cost);
            }

            RememberTargets(members);
            offer.Selections = Array.AsReadOnly(members.ToArray());
            offer.MemberIds = Array.AsReadOnly(members.Select(member => member.MemberId).ToArray());
            offer.TrainingDays = durationDays;
            offer.CompletesOn = day.Date.AddDays(durationDays);
            offer.Status = OfferStatus.Active;
            offer.IsRead = true;
            error = string.Empty;
            return true;
        }

        internal bool TryChooseTradeRecipient(int id, DateTime day, int index, int memberId)
        {
            var offer = WaitingOffer(id, day);
            if (offer?.Kind != OfferKind.Trade || index < 0 || index >= offer.Offered.Count ||
                FindMember(memberId) == null)
                return false;
            var incoming = offer.Offered[index];
            if (incoming.Kind is not (ResourceKind.Experience or ResourceKind.HeroUnderstanding))
                return false;
            // A request fixes what our club gives away. Only incoming XP and knowledge can be redirected.
            var updated = offer.Offered.ToArray();
            updated[index] = new Resource(incoming.Kind, incoming.Amount, memberId, incoming.HeroId);
            offer.Offered = Array.AsReadOnly(updated);
            return true;
        }

        internal string TradeBlocker(int id, DateTime day)
        {
            var offer = WaitingOffer(id, day);
            if (offer?.Kind != OfferKind.Trade)
                return Localize("交易请求已处理或过期。", "This trade was answered or expired.");
            if (offer.Requested.Any(entry => !Afford(entry)))
                return Localize("当前资源不足，或涉及的选手已离队。", "Insufficient resources or a player has left.");
            if (offer.Offered.Any(entry => entry.MemberId != 0 && FindMember(entry.MemberId) == null))
                return Localize("接收资源的选手已离队。", "The receiving player has left.");
            return string.Empty;
        }

        internal bool TryAcceptTrade(int id, DateTime day, out string error)
        {
            error = TradeBlocker(id, day);
            if (error.Length != 0)
                return false;
            var offer = Find(id);
            var (debit, credit) = CashTerms(offer);
            if (!league.TryPostDiplomacyCash(day, TradeTitle(offer), debit, credit))
                return Fail(Localize("当前资金无法完成这笔交易。", "Insufficient funds for this trade."), out error);
            foreach (var entry in offer.Requested)
                ApplyTradeResource(entry, -1);
            foreach (var entry in offer.Offered)
                ApplyTradeResource(entry, 1);
            offer.Status = OfferStatus.Accepted;
            offer.AcceptedOn = day.Date;
            offer.IsRead = true;
            return true;
        }

        internal bool TryDecline(int id, DateTime day, out string error)
        {
            var offer = WaitingOffer(id, day);
            if (offer == null)
                return Fail(Localize("此请求已处理或过期。", "This request was answered or expired."), out error);
            offer.Status = OfferStatus.Declined;
            offer.IsRead = true;
            error = string.Empty;
            return true;
        }

        [Serializable]
        internal sealed class Saved
        {
            public long latestDay;
            public int week, tradeWeekday, trainingWeekday, spentCredit;
            public SavedOffer[] offers;
            public SavedUnderstanding[] understanding;
            public SavedPlan[] plans;
        }

        [Serializable]
        internal sealed class SavedOffer
        {
            public int id, club, position, role, duration;
            public string name;
            public OfferKind kind;
            public OfferStatus status;
            public long created, completes, acceptedOn;
            public bool read, deferred, completionRead, completionAcknowledged;
            public SavedResource[] requested, offered, rewards;
            public SavedSelection[] selections;
        }

        [Serializable]
        internal sealed class SavedResource
        {
            public ResourceKind kind;
            public float amount;
            public int member, hero;
        }

        [Serializable]
        internal sealed class SavedSelection
        {
            public int member;
            public int[] heroes;
        }

        [Serializable]
        internal sealed class SavedPlan
        {
            public int position;
            public int[] heroes;
        }
        [Serializable]
        internal sealed class SavedUnderstanding
        {
            public int member, hero, amount;
        }

        internal Saved Capture() => new()
        {
            latestDay = latestDay.Ticks,
            week = week,
            tradeWeekday = tradeWeekday,
            trainingWeekday = trainingWeekday,
            spentCredit = spentCredit,
            offers = offers.Select(offer => new SavedOffer
            {
                id = offer.Id, club = offer.ClubId, name = offer.ClubName, kind = offer.Kind, status = offer.Status,
                created = offer.OfferedOn.Ticks, completes = offer.CompletesOn.Ticks, acceptedOn = offer.AcceptedOn.Ticks,
                position = offer.TargetPosition,
                role = offer.TargetHeroRole, duration = offer.TrainingDays, read = offer.IsRead, deferred = offer.IsDeferred,
                completionRead = offer.IsCompletionRead, completionAcknowledged = offer.IsCompletionAcknowledged,
                requested = SaveResources(offer.Requested), offered = SaveResources(offer.Offered), rewards = SaveResources(offer.Rewards),
                selections = offer.Selections.Select(selection => new SavedSelection
                    { member = selection.MemberId, heroes = selection.HeroIds.ToArray() }).ToArray()
            }).ToArray(),
            plans = trainingPlans.OrderBy(entry => entry.Key)
                .Select(entry => new SavedPlan { position = entry.Key, heroes = entry.Value.ToArray() }).ToArray(),
            understanding = understanding.OrderBy(entry => entry.Key.MemberId).ThenBy(entry => entry.Key.Target)
                .Select(entry => new SavedUnderstanding { member = entry.Key.MemberId, hero = entry.Key.Target, amount = entry.Value }).ToArray()
        };

        internal void Restore(Saved saved, DateTime day)
        {
            day = day.Date;
            int previousCupCost = AcceptedTradeCupCost();
            offers.Clear();
            trainingPlans.Clear();
            understanding.Clear();
            latestDay = day;
            week = tradeWeekday = trainingWeekday = spentCredit = 0;
            if (saved == null)
            {
                league.SpendCommunicationCupPoints(-previousCupCost);
                return;
            }

            latestDay = ReadDay(saved.latestDay);
            if (latestDay < league.OpeningDate.Date || day < latestDay || saved.spentCredit < 0 ||
                saved.week is < 0 or > 54 ||
                (saved.week == 0 ? saved.tradeWeekday != 0 || saved.trainingWeekday != 0 :
                    saved.tradeWeekday is < 1 or > 7 || saved.trainingWeekday is < 1 or > 7))
                throw new InvalidDataException("Invalid club communication clock or credit.");

            week = saved.week;
            tradeWeekday = saved.tradeWeekday;
            trainingWeekday = saved.trainingWeekday;
            spentCredit = saved.spentCredit;
            foreach (var row in saved.understanding ?? Array.Empty<SavedUnderstanding>())
            {
                if (row == null || row.member <= 0 || !IsTarget(row.hero) || row.amount is < 0 or > MaxUnderstanding ||
                    !understanding.TryAdd((row.member, row.hero), row.amount))
                    throw new InvalidDataException("Invalid club communication hero understanding.");
            }
            var trainingMembers = new HashSet<int>();
            foreach (var row in saved.offers ?? Array.Empty<SavedOffer>())
            {
                if (row == null || row.id != offers.Count + 1 || row.club <= 0 || string.IsNullOrWhiteSpace(row.name) || row.deferred && !row.read ||
                    !Enum.IsDefined(typeof(OfferKind), row.kind) || !Enum.IsDefined(typeof(OfferStatus), row.status))
                    throw new InvalidDataException("Invalid club communication request.");
                var created = ReadDay(row.created);
                var completes = ReadDay(row.completes);
                var accepted = ReadDay(row.acceptedOn);
                if (created < league.OpeningDate.Date || created > latestDay ||
                    (row.status == OfferStatus.Waiting && created.AddDays(RequestDays) <= latestDay) ||
                    (row.status == OfferStatus.Expired && created.AddDays(RequestDays) > latestDay) ||
                    (accepted != default && (row.kind != OfferKind.Trade || row.status != OfferStatus.Accepted ||
                        accepted < created || accepted >= created.AddDays(RequestDays) || accepted > day)))
                    throw new InvalidDataException("Invalid club communication offer date.");

                var requested = RestoreResources(row.requested);
                var offered = RestoreResources(row.offered);
                var rewards = RestoreResources(row.rewards);
                var selections = RestoreSelections(row.selections);
                bool running = row.status is OfferStatus.Active or OfferStatus.Completed;
                if (row.kind == OfferKind.Training)
                {
                    if (row.position is < 0 or > 4 || row.role is < 1 or > 6 || requested.Count != 0 ||
                        offered.Count != 0 || row.status == OfferStatus.Accepted ||
                        (row.status != OfferStatus.Completed && (row.completionRead || row.completionAcknowledged || rewards.Count != 0)) ||
                        (row.completionAcknowledged && !row.completionRead) ||
                        (running && (!TrainingOptions.Any(option => option.Days == row.duration) || selections.Count == 0 ||
                            completes < created.AddDays(row.duration) || completes >= created.AddDays(RequestDays + row.duration) ||
                            (row.status == OfferStatus.Active ? completes <= latestDay : completes > latestDay))) ||
                        (!running && (row.duration != 0 || completes != default || selections.Count != 0)) ||
                        (row.status == OfferStatus.Active && selections.Any(selection => !trainingMembers.Add(selection.MemberId))))
                        throw new InvalidDataException("Invalid joint training state.");
                }
                else if (requested.Count == 0 || offered.Count == 0 ||
                    offered.Any(entry => entry.Kind is ResourceKind.Credit or ResourceKind.CupPoints) ||
                    running || row.position != -1 || row.role != 0 ||
                    row.duration != 0 || completes != default || selections.Count != 0 || rewards.Count != 0 ||
                    row.completionRead || row.completionAcknowledged)
                    throw new InvalidDataException("Invalid club trade state.");

                offers.Add(new Offer(row.id, row.kind, row.club, row.name, created, row.position, row.role, requested, offered)
                {
                    Status = row.status, CompletesOn = completes, AcceptedOn = accepted, TrainingDays = row.duration,
                    IsRead = row.read, IsDeferred = row.deferred,
                    IsCompletionRead = row.completionRead, IsCompletionAcknowledged = row.completionAcknowledged,
                    Rewards = rewards, Selections = selections, MemberIds = Array.AsReadOnly(selections.Select(selection => selection.MemberId).ToArray())
                });
            }
            RestoreTrainingPlans(saved.plans);

            int cupCost = AcceptedTradeCupCost() - previousCupCost;
            if (cupCost > league.CupPoints)
                throw new InvalidDataException("Club communication history spent unavailable cup points.");
            league.SpendCommunicationCupPoints(cupCost);
        }

        private int AcceptedTradeCupCost() => offers.Where(offer => offer.Status == OfferStatus.Accepted)
            .SelectMany(offer => offer.Requested).Where(entry => entry.Kind == ResourceKind.CupPoints).Sum(entry => (int)entry.Amount);

        internal long RestoreTradeCash()
        {
            long undated = 0;
            foreach (var offer in offers.Where(offer => offer.Kind == OfferKind.Trade && offer.Status == OfferStatus.Accepted))
            {
                var (debit, credit) = CashTerms(offer);
                if (offer.AcceptedOn == default)
                {
                    undated = checked(undated + credit - debit);
                    continue;
                }
                league.PostCash(offer.AcceptedOn, LegacyOpeningFinanceLedger.Kind.DiplomacyExpense, -debit, TradeTitle(offer));
                league.PostCash(offer.AcceptedOn, LegacyOpeningFinanceLedger.Kind.DiplomacyIncome, credit, TradeTitle(offer));
            }
            return undated;
        }

        private static (long Debit, long Credit) CashTerms(Offer offer) =>
            (offer.Requested.Where(entry => entry.Kind == ResourceKind.Money).Sum(entry => (long)entry.Amount),
             offer.Offered.Where(entry => entry.Kind == ResourceKind.Money).Sum(entry => (long)entry.Amount));

        private static string TradeTitle(Offer offer) => "俱乐部交易 · " + offer.ClubName;

        private static DateTime ReadDay(long ticks) => ticks >= 0 && ticks <= DateTime.MaxValue.Ticks &&
            ticks % TimeSpan.TicksPerDay == 0 ? new DateTime(ticks) :
            throw new InvalidDataException("Invalid club communication date.");

        private static SavedResource[] SaveResources(IReadOnlyList<Resource> entries) => entries.Select(entry => new SavedResource
            { kind = entry.Kind, amount = entry.Amount, member = entry.MemberId, hero = entry.HeroId }).ToArray();

        private IReadOnlyList<Resource> RestoreResources(SavedResource[] rows)
        {
            var entries = new List<Resource>();
            var keys = new HashSet<(ResourceKind, int, int)>();
            foreach (var row in rows ?? Array.Empty<SavedResource>())
            {
                if (row == null || !float.IsFinite(row.amount) || row.amount <= 0 ||
                    !keys.Add((row.kind, row.member, row.hero)))
                    throw new InvalidDataException("Invalid club communication resource.");
                bool valid = row.kind switch
                {
                    ResourceKind.Money => row.member == 0 && row.hero == 0 && Whole(row.amount, 1_000_000),
                    ResourceKind.Credit => row.member == 0 && row.hero == 0 && Whole(row.amount, 5),
                    ResourceKind.CupPoints => row.member == 0 && row.hero == 0 && Whole(row.amount, 200),
                    ResourceKind.Experience => row.member > 0 && row.hero == 0 && row.amount <= 1000,
                    ResourceKind.HeroUnderstanding => row.member > 0 && IsTarget(row.hero) && Whole(row.amount, MaxUnderstanding),
                    _ => false
                };
                if (!valid)
                    throw new InvalidDataException("Invalid club communication resource value.");
                entries.Add(new Resource(row.kind, row.amount, row.member, row.hero));
            }
            return entries.AsReadOnly();
        }

        private IReadOnlyList<TrainingSelection> RestoreSelections(SavedSelection[] rows)
        {
            var selections = new List<TrainingSelection>();
            var members = new HashSet<int>();
            foreach (var row in rows ?? Array.Empty<SavedSelection>())
            {
                if (row == null || row.member <= 0 || !members.Add(row.member) || !ValidTargets(row.heroes))
                    throw new InvalidDataException("Invalid club communication training selection.");
                selections.Add(new TrainingSelection(row.member, row.heroes));
            }
            return selections.AsReadOnly();
        }

        private static bool Whole(float amount, int maximum) => amount <= maximum && amount == (int)amount;

        private sealed class Rules
        {
            internal IReadOnlyList<(int Days, int EnduranceCost)> Options { get; }
            internal int[] ResearchCost { get; }
            internal readonly (int Money, float Experience, int Hero, int Cup, int Credit)[] Exchange = new (int, float, int, int, int)[5];
            private readonly (int Low, int High, int FocusLow, int FocusHigh)[] experience = new (int, int, int, int)[5];
            private readonly (int Low, int High, int FocusLow, int FocusHigh)[] hero = new (int, int, int, int)[5];

            internal Rules()
            {
                using var lua = new LuaEnv();
                const string config = "Configuration/LegacyOpening/CfgCommunication.lua";
                using var scope = LuaConfigLoader.LoadScope(lua, Asset(config));
                using var exchange = Table(scope, "CfgCommunicationValue", config);
                using var training = Table(scope, "CfgCommunicationTrain", config);
                using var expOutput = Table(scope, "CfgCommunicationTrainExpOutput", config);
                using var heroOutput = Table(scope, "CfgCommunicationTrainHeroOutput", config);
                using var common = LuaConfigLoader.LoadTable(lua, Asset("Configuration/Lua/global_params.lua"), "CfgCommon");
                using var research = Table(common, "heroUnderstandingResearchConsume", "CfgCommon");
                ResearchCost = Integers(research, "value", "heroUnderstandingResearchConsume");

                var options = new (int Days, int EnduranceCost)[3];
                for (int index = 0; index < options.Length; index++)
                {
                    using var row = Table(training, index + 1, "CfgCommunicationTrain");
                    options[index] = (Integer(row, "trainDay", "CfgCommunicationTrain"), Integer(row, "enduranceCost", "CfgCommunicationTrain"));
                }
                Options = Array.AsReadOnly(options);
                for (int level = 1; level < Exchange.Length; level++)
                {
                    const string context = "CfgCommunicationValue";
                    using var row = Table(exchange, level, context);
                    Exchange[level] = (Integer(row, "money", context), (float)Number(row, "exp", context),
                        Integer(row, "hero", context), Integer(row, "cupScore", context), Integer(row, "credit", context));
                    experience[level] = ReadOutput(expOutput, level);
                    hero[level] = ReadOutput(heroOutput, level);
                }
            }

            internal int Experience(Random random, int level, bool focus) => Roll(random, experience[level], focus);
            internal int Understanding(Random random, int level, bool focus) => Roll(random, hero[level], focus);

            private static (int, int, int, int) ReadOutput(LuaTable table, int level)
            {
                const string context = "CfgCommunicationTrainOutput";
                using var row = Table(table, level, context);
                return (Integer(row, "noFocusMin", context), Integer(row, "noFocusMax", context),
                    Integer(row, "focusMin", context), Integer(row, "focusMax", context));
            }

            private static TextAsset Asset(string path) => Resources.Load<TextAsset>(path) ??
                throw new FileNotFoundException($"Missing original communication table {path}.");

            private static int Roll(Random random, (int Low, int High, int FocusLow, int FocusHigh) range, bool focus) =>
                focus ? Next(random, range.FocusLow, range.FocusHigh + 1) : Next(random, range.Low, range.High + 1);
        }

        private void Generate(OfferKind kind, List<Offer> generated)
        {
            int level = league.CommunicationDivisionLevel(latestDay);
            int previous = offers.LastOrDefault(offer => offer.Kind == kind &&
                (offer.TrainingDays > 0 ? offer.CompletesOn : offer.ExpiresOn) > latestDay)?.ClubId ?? 0;
            var clubs = league.GetCupDomesticTeams(level, latestDay).Where(team => team.Id != league.PlayerTeam.Id &&
                team.ClubId != previous).GroupBy(team => team.ClubId).Select(group => group.First()).ToArray();
            if (clubs.Length == 0)
                return;
            var random = RandomFor(latestDay, (int)kind + 1);
            var club = clubs[Next(random, 0, clubs.Length)];
            var requested = new List<Resource>();
            var offered = new List<Resource>();
            int position = -1, role = 0;
            if (kind == OfferKind.Trade)
            {
                BuildTrade(random, level, requested, offered);
                if (requested.Count == 0 || offered.Count == 0)
                    return;
            }
            else
            {
                position = Next(random, 0, PositionKeys.Length);
                role = Next(random, 1, HeroRoles.Length);
            }

            var entry = new Offer(offers.Count + 1, kind, club.ClubId, club.Name, latestDay, position,
                role, requested.AsReadOnly(), offered.AsReadOnly());
            offers.Add(entry);
            generated.Add(entry);
        }

        private void BuildTrade(Random random, int level, List<Resource> requested, List<Resource> offered)
        {
            var rates = OriginalRules.Value.Exchange[level];
            long costs = league.CommunicationMonthlyCosts(latestDay);
            long months = costs > 0 ? league.Balance / costs : long.MaxValue;
            int cashWeight = months <= 1 ? 400 : months <= 2 ? 100 : 20;
            float chance = (float)random.NextDouble() * (100 + cashWeight);
            ResourceKind returnKind = chance < 50 ? ResourceKind.HeroUnderstanding :
                chance < 100 ? ResourceKind.Experience : ResourceKind.Money;

            if (returnKind == ResourceKind.Money)
                RequestExperience(random, requested);
            else
            {
                long money = Math.Min(MaxTradeMoney, league.Balance / 10 / rates.Money * rates.Money);
                if (money > 0)
                    requested.Add(new Resource(ResourceKind.Money, money));
                if (returnKind == ResourceKind.HeroUnderstanding)
                    RequestExperience(random, requested);
            }
            if (returnKind != ResourceKind.HeroUnderstanding && Chance(random, 0.6f))
                RequestUnderstanding(random, requested, returnKind == ResourceKind.Experience);
            if (returnKind != ResourceKind.Money && Chance(random, 0.3f))
            {
                int credit = Next(random, 0, 6);
                if (credit > 0)
                    requested.Add(new Resource(ResourceKind.Credit, credit));
            }
            if (Chance(random, 0.3f))
            {
                int points = Next(random, 0, Math.Min(league.CupPoints, 50 * level));
                if (points > 0)
                    requested.Add(new Resource(ResourceKind.CupPoints, points));
            }

            float value = requested.Sum(entry => entry.Kind switch
            {
                ResourceKind.Money => (long)entry.Amount / rates.Money,
                ResourceKind.Credit => entry.Amount / rates.Credit,
                ResourceKind.CupPoints => entry.Amount / rates.Cup,
                ResourceKind.Experience => entry.Amount * rates.Experience,
                ResourceKind.HeroUnderstanding => entry.Amount / rates.Hero,
                _ => 0f
            });

            switch (returnKind)
            {
                case ResourceKind.Money:
                    int money = (int)value * rates.Money;
                    if (money > 0)
                        offered.Add(new Resource(ResourceKind.Money, money));
                    break;
                case ResourceKind.Experience:
                    OfferExperience((int)(value / rates.Experience), offered);
                    break;
                case ResourceKind.HeroUnderstanding:
                    OfferUnderstanding(random, (int)(value * rates.Hero), offered);
                    break;
            }
        }

        private void RequestExperience(Random random, List<Resource> requested)
        {
            int total = Next(random, -3, 11);
            var members = league.AllPlayerMembers.ToList();
            OriginalSort.SortOriginal(members, (a, b) => b.Experience.CompareTo(a.Experience));
            foreach (var member in members)
            {
                if (total <= 0)
                    break;
                int amount = Math.Min(total, (int)(member.Experience / 2));
                if (amount == 0)
                    continue;
                requested.Add(new Resource(ResourceKind.Experience, amount, member.Id));
                total -= amount;
            }
        }

        private void OfferExperience(int total, List<Resource> offered)
        {
            var members = league.AllPlayerMembers.ToList();
            OriginalSort.SortOriginal(members, (a, b) => a.Experience.CompareTo(b.Experience));
            foreach (var member in members)
            {
                if (total <= 0)
                    break;
                int amount = Math.Min(total, (int)(member.Draft.Growth.ExperienceMax - member.Experience));
                if (amount == 0)
                    continue;
                offered.Add(new Resource(ResourceKind.Experience, amount, member.Id));
                total -= amount;
            }
        }

        private List<(int HeroId, int Level, int Understanding)> RankedHeroes(Member member)
        {
            var ranks = league.DevelopmentRules.GetHeroPool(member.Draft.Development)
                .Select(entry => (HeroId: entry.Hero.Id, entry.Level, Understanding: HeroUnderstanding(member.Id, entry.Hero.Id))).ToList();
            OriginalSort.SortOriginal(ranks, (a, b) => a.Level != b.Level ? b.Level.CompareTo(a.Level) :
                b.Understanding.CompareTo(a.Understanding));
            return ranks;
        }

        private void RequestUnderstanding(Random random, List<Resource> requested, bool forExperience)
        {
            var members = league.PlayerTeam.Members;
            if (members.Count == 0)
                return;
            var member = members[Next(random, 0, Math.Min(5, members.Count))];
            var ranks = RankedHeroes(member);
            if (forExperience)
            {
                foreach (var hero in ranks.Take(3).Where(entry => entry.Understanding >= 60))
                    requested.Add(new Resource(ResourceKind.HeroUnderstanding, 60, member.Id, hero.HeroId));
            }
            else if (ranks.Count != 0 && ranks[0].Understanding > 0)
                requested.Add(new Resource(ResourceKind.HeroUnderstanding, Math.Min(ranks[0].Understanding, 60), member.Id, ranks[0].HeroId));
        }

        private void OfferUnderstanding(Random random, int total, List<Resource> offered)
        {
            if (total <= 0)
                return;
            var starters = league.PlayerTeam.Members.Take(5).ToList();
            int targetCount = Next(random, 1, 3);
            while (starters.Count > targetCount)
                starters.RemoveAt(Next(random, 0, starters.Count));
            for (int index = 0; index < starters.Count; index++)
            {
                var member = starters[index];
                var choices = RankedHeroes(member).Where(hero => hero.Level < 5 && hero.Understanding <= 900).Take(3).ToArray();
                int amount = total / starters.Count + (index == 0 ? total % starters.Count : 0);
                if (choices.Length > 0 && amount > 0)
                    offered.Add(new Resource(ResourceKind.HeroUnderstanding, amount, member.Id,
                        choices[Next(random, 0, choices.Length)].HeroId));
            }
        }

        private void FinishTraining(Offer offer)
        {
            int level = league.CommunicationDivisionLevel(offer.CompletesOn);
            var random = RandomFor(offer.CompletesOn, offer.Id ^ 0x3C6EF372);
            var rewards = new List<Resource>();
            var rules = OriginalRules.Value;
            string role = HeroRoles[offer.TargetHeroRole];
            foreach (var selection in offer.Selections)
            {
                var member = FindMember(selection.MemberId);
                if (member == null)
                    continue;
                bool focus = member.Draft.Positions.FirstOrDefault() == PositionKeys[offer.TargetPosition];
                int experience = Math.Max(1, rules.Experience(random, level, focus) * offer.TrainingDays / 7);
                float applied = Math.Min(experience, member.Draft.Growth.ExperienceMax - member.Experience);
                if (applied > 0)
                {
                    UpdateMember(member, member.Experience + applied, member.Draft.Endurance);
                    rewards.Add(new Resource(ResourceKind.Experience, applied, member.Id));
                }

                foreach (int hero in selection.HeroIds)
                {
                    focus = hero < 0 ? hero == -offer.TargetHeroRole :
                        league.DevelopmentRules.GetChampion(hero).Roles.Contains(role);
                    int amount = rules.Understanding(random, level, focus) / selection.HeroIds.Count * offer.TrainingDays / 7;
                    int received = ChangeUnderstanding(member.Id, hero, amount);
                    if (received > 0)
                        rewards.Add(new Resource(ResourceKind.HeroUnderstanding, received, member.Id, hero));
                }
            }
            offer.Rewards = rewards.AsReadOnly();
            offer.Status = OfferStatus.Completed;
        }

        private Offer Find(int id) => id > 0 && id <= offers.Count ? offers[id - 1] : null;
        private Offer WaitingOffer(int id, DateTime day) => Find(id) is { Status: OfferStatus.Waiting } offer &&
            day.Date >= offer.OfferedOn && day.Date < offer.ExpiresOn ? offer : null;

        private Member FindMember(int id) => league.AllPlayerMembers.FirstOrDefault(member => member.Id == id);
        private bool IsTarget(int id) => id > 0 ? league.DevelopmentRules.ContainsChampion(id) : id < 0 && id >= -6;
        private static Email MailType(Offer offer) => offer.Kind == OfferKind.Trade ? Email.Communication_Trade : Email.Communication_Train;

        private void UpdateMember(Member member, float experience, int endurance) =>
            league.ReplaceTrainingMember(member, Math.Clamp(experience, 0, member.Draft.Growth.ExperienceMax),
                member.Draft.Abilities, endurance);

        internal bool Afford(Resource entry) => entry.Kind switch
        {
            ResourceKind.Money => league.Balance >= (long)entry.Amount,
            ResourceKind.Credit => AvailableCredit >= entry.Amount,
            ResourceKind.CupPoints => league.CupPoints >= entry.Amount,
            ResourceKind.Experience => FindMember(entry.MemberId)?.Experience >= entry.Amount,
            ResourceKind.HeroUnderstanding => FindMember(entry.MemberId) != null &&
                HeroUnderstanding(entry.MemberId, entry.HeroId) >= entry.Amount,
            _ => false
        };

        private void ApplyTradeResource(Resource entry, int direction)
        {
            switch (entry.Kind)
            {
                case ResourceKind.Credit:
                    spentCredit -= direction * (int)entry.Amount;
                    break;
                case ResourceKind.CupPoints:
                    league.SpendCommunicationCupPoints(-direction * (int)entry.Amount);
                    break;
                case ResourceKind.Experience:
                    var member = FindMember(entry.MemberId);
                    UpdateMember(member, member.Experience + direction * entry.Amount, member.Draft.Endurance);
                    break;
                case ResourceKind.HeroUnderstanding:
                    ChangeUnderstanding(entry.MemberId, entry.HeroId, direction * (int)entry.Amount);
                    break;
            }
        }

        private int ChangeUnderstanding(int memberId, int target, int amount)
        {
            int before = HeroUnderstanding(memberId, target);
            int after = Math.Clamp(before + amount, 0, MaxUnderstanding);
            understanding[(memberId, target)] = after;
            return after - before;
        }

        private static bool Fail(string reason, out string error)
        {
            error = reason;
            return false;
        }

        // Utility.GetWeekOrderOfDate(date, true) uses a Monday boundary and rolls the last partial week into week one.
        private static int OriginalWeek(DateTime day)
        {
            var first = new DateTime(day.Year, 1, 1);
            var last = new DateTime(day.Year, 12, 31);
            int firstWeekDays = first.DayOfWeek == DayOfWeek.Sunday ? 1 : 8 - (int)first.DayOfWeek;
            int daysAfter = day.DayOfYear - firstWeekDays;
            return daysAfter > 0 && day.DayOfYear <= last.DayOfYear - (int)last.DayOfWeek
                ? (daysAfter + 6) / 7 + 1 : 1;
        }

        // Domain-specific seeds let reloaded careers continue the weekly draws without advancing match or draft RNG.
        private Random RandomFor(DateTime date, int domain) =>
            new(unchecked(seed * 16_777_619 ^ (int)(date.Ticks / TimeSpan.TicksPerDay) * 397 ^ domain));

        private static int Next(Random random, int min, int max) =>
            min == max ? min : min + random.Next() % (max - min);
        private static bool Chance(Random random, float chance) => (float)random.NextDouble() <= chance;
    }

    public sealed partial class LegacyOpeningLeague
    {
        private LegacyOpeningCommunication communication;
        internal LegacyOpeningCommunication Communication => communication ??= new LegacyOpeningCommunication(this, gameSeed);

        internal int CommunicationDivisionLevel(DateTime day) =>
            LeagueOptions.Single(option => option.Id == GetEnrolledLeagueId(day)).Level;

        internal long CommunicationMonthlyCosts(DateTime day) =>
            MonthlyPayrollOn(day) + LegacyOpeningFacilityCatalog.Rooms.Sum(room => Construction.MonthlyFee(room.Id));

        internal void SpendCommunicationCupPoints(int amount) => CupPoints -= amount;
    }
}
