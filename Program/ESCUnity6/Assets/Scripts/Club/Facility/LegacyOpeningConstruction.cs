using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningConstruction
    {
        [Serializable]
        internal struct Order
        {
            public string roomId;
            public int day;
        }

        internal readonly struct Quote
        {
            internal readonly string RoomId, Requirement;
            internal readonly int Level;
            internal readonly LegacyOpeningFacilityCatalog.Level Terms;

            internal Quote(string roomId, int level, LegacyOpeningFacilityCatalog.Level terms, string requirement)
            {
                RoomId = roomId;
                Level = level;
                Terms = terms;
                Requirement = requirement;
            }

            internal bool IsAvailable => Requirement.Length == 0;
        }

        internal sealed class Project
        {
            internal readonly Quote Quote;
            internal readonly DateTime CompletionDay;
            internal bool ReportRead { get; set; }

            internal Project(Quote quote, DateTime completionDay)
            {
                Quote = quote;
                CompletionDay = completionDay;
            }
        }

        private readonly LegacyOpeningFacilityCatalog catalog = new();
        private readonly Dictionary<string, int> levels = new(StringComparer.Ordinal);
        private readonly List<Order> orders = new();
        private readonly List<Project> completedProjects = new();
        private readonly LegacyOpeningLeague league;

        internal event Action LevelsChanged;
        internal Project Active { get; private set; }
        internal Project LastCompleted { get; private set; }

        internal LegacyOpeningConstruction(LegacyOpeningLeague league)
        {
            this.league = league;
            foreach (var (id, _) in LegacyOpeningFacilityCatalog.Rooms)
                levels.Add(id, catalog.InitialLevel(id));
        }

        internal int GetLevel(string roomId) => levels.TryGetValue(roomId, out int level) ? level : 0;
        internal LegacyOpeningFacilityCatalog.TrainingEffect GetTrainingEffect(int level) => catalog.GetTrainingEffect(level);

        internal LegacyOpeningFacilityCatalog.TrainingEffect GetTrainingEffectOn(DateTime date) =>
            catalog.GetTrainingEffect(LevelOn(LegacyOpeningFacilityCatalog.TrainingRoom, date));

        internal (float Chance, float Gain) GetGymFollowersOn(DateTime day) =>
            catalog.GetGymFollowers(LevelOn("Gym", day));

        internal (float Chance, float Gain) RoomEffect(string roomId, int level) =>
            roomId == "Gym" ? catalog.GetGymFollowers(level) : catalog.GetBonus(roomId, level);

        internal (float Chance, float Gain) RoomBonusOn(string roomId, DateTime date) =>
            RoomEffect(roomId, LevelOn(roomId, date));

        internal int LevelOn(string roomId, DateTime date) =>
            completedProjects.LastOrDefault(project => project.Quote.RoomId == roomId && project.CompletionDay <= date.Date)
                ?.Quote.Level ?? catalog.InitialLevel(roomId);

        internal long MonthlyFee(string roomId) => MonthlyFee(roomId, GetLevel(roomId));

        internal long MonthlyFee(string roomId, int level) =>
            level > 0 ? catalog.GetLevel(roomId, level).MonthlyFee : 0;

        internal Quote GetQuote(string roomId)
        {
            int level = levels[roomId];
            if (level >= catalog.MaxLevel(roomId))
                return new Quote(roomId, 0, default, "已达最高等级");

            int target = level + 1;
            var terms = catalog.GetLevel(roomId, target);
            int baseLevel = levels[LegacyOpeningFacilityCatalog.Home];
            int unlock = catalog.UnlockLevel(roomId);
            string requirement = unlock > baseLevel ? $"基地 {unlock} 级解锁" : string.Empty;
            if (roomId == LegacyOpeningFacilityCatalog.Home)
            {
                var unmet = catalog.AvailableRooms(baseLevel).Where(room => levels[room] == 0);
                string names = string.Join("、", unmet.Select(LegacyOpeningFacilityCatalog.Name));
                if (names.Length > 0)
                    requirement = "需先建造" + names;
            }
            if (requirement.Length == 0 && Active != null)
                requirement = "已有工程在施工";
            if (requirement.Length == 0 && !league.CanAffordCash(terms.Price))
                requirement = "资金不足";
            return new Quote(roomId, target, terms, requirement);
        }

        internal bool TryOrder(string roomId, DateTime date)
        {
            int day = (date.Date - league.OpeningDate.Date).Days;
            if (day < 0 || (orders.Count > 0 && day <= orders[^1].day) ||
                roomId == null || !levels.ContainsKey(roomId))
                return false;
            var quote = GetQuote(roomId);
            if (!quote.IsAvailable)
                return false;
            var completionDay = date.Date.AddDays(quote.Terms.Days);
            string title = $"{LegacyOpeningFacilityCatalog.Name(roomId)} · {quote.Level} 级";
            if (!league.TrySpend(quote.Terms.Price, date, LegacyOpeningFinanceLedger.Kind.Construction, title))
                return false;
            Active = new Project(quote, completionDay);
            orders.Add(new Order { roomId = roomId, day = day });
            return true;
        }

        internal void AdvanceThrough(DateTime date)
        {
            if (Active == null || date.Date < Active.CompletionDay)
                return;
            LastCompleted = Active;
            levels[Active.Quote.RoomId] = Active.Quote.Level;
            completedProjects.Add(Active);
            Active = null;
            LevelsChanged?.Invoke();
        }

        internal Order[] Capture() => orders.ToArray();

        internal void Restore(Order[] saved, DateTime date)
        {
            if (saved == null)
                return;
            int checkpointDay = (date.Date - league.OpeningDate.Date).Days;
            foreach (var order in saved)
            {
                if (order.day < 0 || order.day > checkpointDay || (orders.Count > 0 && orders[^1].day >= order.day))
                    throw new InvalidDataException("Construction orders have invalid dates.");
                var orderDate = league.OpeningDate.AddDays(order.day);
                AdvanceThrough(orderDate);
                if (!TryOrder(order.roomId, orderDate))
                    throw new InvalidDataException($"Invalid construction order for {order.roomId}.");
            }
            AdvanceThrough(date);
        }
    }
}
