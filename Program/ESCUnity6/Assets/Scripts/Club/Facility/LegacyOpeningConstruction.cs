using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningConstruction
    {
        [Serializable]
        internal struct Order
        {
            public string roomId;
            public int day;
            public ReportState report;
        }

        // Zero is reserved for active work and orders saved before individual completion letters.
        internal enum ReportState { Unknown, Suppressed, Unread, Read, Confirmed, ArchivedUnread }

        internal readonly struct Quote
        {
            internal readonly string RoomId, Requirement;
            internal readonly int Level;
            internal readonly LegacyOpeningFacilityCatalog.Level Terms;
            internal readonly bool CanReview;

            internal Quote(string roomId, int level, LegacyOpeningFacilityCatalog.Level terms, string requirement,
                bool insufficientFunds = false)
            {
                RoomId = roomId;
                Level = level;
                Terms = terms;
                // UIFacilityInfoBase opens the invoice on an eligible site. UIFinanceExpense checks its funding.
                CanReview = requirement.Length == 0;
                Requirement = insufficientFunds ? Localize("资金不足", "Insufficient funds") : requirement;
            }

            internal bool IsAvailable => Requirement.Length == 0;
        }

        internal sealed class Project
        {
            internal readonly Quote Quote;
            internal readonly DateTime CompletionDay;
            internal ReportState Report;
            internal bool ReportRead => Report is ReportState.Read or ReportState.Confirmed;
            internal bool ReportPending => Report is ReportState.Unread or ReportState.Read;

            internal bool ConfirmReport()
            {
                if (!ReportPending) return false;
                Report = ReportState.Confirmed;
                return true;
            }

            internal void ReadReport(bool autoConfirm)
            {
                if (Report == ReportState.ArchivedUnread) Report = ReportState.Confirmed;
                if (!ReportPending) return;
                Report = autoConfirm ? ReportState.Confirmed : ReportState.Read;
            }

            internal Project(Quote quote, DateTime completionDay)
            {
                Quote = quote;
                CompletionDay = completionDay;
            }
        }

        private readonly LegacyOpeningFacilityCatalog catalog = new();
        internal LegacyOpeningFacilityCatalog Catalog => catalog;
        private readonly Dictionary<string, int> levels = new(StringComparer.Ordinal);
        private readonly List<Order> orders = new();
        private readonly List<Project> completedProjects = new();
        private readonly LegacyOpeningLeague league;
        private Dictionary<string, int> initialRooms;
        private int importDay;
        private bool prepaidProject;

        internal event Action LevelsChanged;
        internal Project Active { get; private set; }
        internal Project LastCompleted { get; private set; }
        internal bool HasPendingReport => completedProjects.Any(p => p.ReportPending);
        internal int UnreadReports => completedProjects.Count(p => p.Report is ReportState.Unread or ReportState.ArchivedUnread);
        internal IEnumerable<Project> ReportsOn(DateTime day) => completedProjects.Where(p =>
            p.CompletionDay <= day.Date && (p.ReportPending || p.Report is ReportState.ArchivedUnread ||
                p.Report == ReportState.Confirmed && (day.Date - p.CompletionDay).Days <= 30));

        internal LegacyOpeningConstruction(LegacyOpeningLeague league)
        {
            this.league = league;
            foreach (var (id, _) in LegacyOpeningFacilityCatalog.Rooms)
                levels.Add(id, catalog.InitialLevel(id));
        }

        internal void BindOriginal(LegacyOriginalManager source)
        {
            // EMRoomType 1..9 follows the original catalog order. The old balance already
            // includes every completed room and the one project accepted by EMGame.BuildRoom.
            var rooms = LegacyOpeningFacilityCatalog.Rooms;
            if (initialRooms != null || orders.Count != 0 || source.rooms?.Length != rooms.Length + 1 ||
                source.rooms[0] != 0 || source.buildingRoom < 0 || source.buildingRoom > rooms.Length ||
                source.buildingDays < 0 || (source.buildingRoom == 0) != (source.buildingDays == 0))
                throw new InvalidDataException("Invalid original facility snapshot.");
            for (int i = 0; i < rooms.Length; i++)
            {
                string id = rooms[i].Id;
                int level = source.rooms[i + 1];
                if (level < catalog.InitialLevel(id) || level > catalog.MaxLevel(id) ||
                    level > 0 && catalog.UnlockLevel(id) > source.rooms[1])
                    throw new InvalidDataException("Invalid original room level.");
                levels[id] = level;
            }
            var day = new DateTime(source.day);
            importDay = (day - league.OpeningDate).Days;
            initialRooms = new Dictionary<string, int>(levels, StringComparer.Ordinal);
            if (source.buildingRoom == 0)
                return;

            string room = rooms[source.buildingRoom - 1].Id;
            var quote = GetQuote(room);
            if (!quote.CanReview || source.buildingDays > quote.Terms.Days)
                throw new InvalidDataException("Invalid original room under construction.");
            // This marker retains the completion letter in the ordinary journal. It is
            // never replayed as a purchase, even if the club cannot afford another one.
            prepaidProject = true;
            orders.Add(new Order { roomId = room, day = importDay });
            Active = new Project(quote, day.AddDays(source.buildingDays));
        }

        internal int GetLevel(string roomId) => levels.TryGetValue(roomId, out int level) ? level : 0;
        internal LegacyOpeningFacilityCatalog.TrainingEffect GetTrainingEffect(int level) => catalog.GetTrainingEffect(level);

        internal int ExpectedTrainingRoomLevel(DateTime completion) =>
            Active is { } project && project.Quote.RoomId == LegacyOpeningFacilityCatalog.TrainingRoom &&
            project.CompletionDay <= completion.Date ? project.Quote.Level :
                LevelOn(LegacyOpeningFacilityCatalog.TrainingRoom, completion);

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
                ?.Quote.Level ?? (initialRooms != null && date.Date >= league.OpeningDate.AddDays(importDay)
                    ? initialRooms[roomId] : catalog.InitialLevel(roomId));

        internal long MonthlyFee(string roomId) => MonthlyFee(roomId, GetLevel(roomId));

        internal long MonthlyFee(string roomId, int level) =>
            level > 0 ? catalog.GetLevel(roomId, level).MonthlyFee : 0;

        // Project the earliest opening with consecutive orders. Active work is already paid.
        internal (string Next, long Remaining, DateTime Earliest) RehabPlan(DateTime day)
        {
            const string home = LegacyOpeningFacilityCatalog.Home;
            const string center = "HealthCenter";
            if (GetLevel(center) > 0)
                return (null, 0, day.Date);

            var projected = new Dictionary<string, int>(levels, StringComparer.Ordinal);
            DateTime finish = day.Date;
            if (Active is { } active)
            {
                projected[active.Quote.RoomId] = active.Quote.Level;
                finish = active.CompletionDay;
            }

            string next = null;
            long remaining = 0;
            void Include(string room)
            {
                var terms = catalog.GetLevel(room, ++projected[room]);
                next ??= room;
                remaining += terms.Price;
                finish = finish.AddDays(terms.Days);
            }

            while (projected[home] < catalog.UnlockLevel(center))
            {
                foreach (string room in catalog.AvailableRooms(projected[home])
                    .Where(id => projected[id] == 0).OrderBy(id => catalog.GetLevel(id, 1).Price))
                    Include(room);
                Include(home);
            }
            if (projected[center] == 0)
                Include(center);
            return (next, remaining, finish);
        }

        internal bool CanBuildNow => Active == null && levels.Keys.Any(room => GetQuote(room).IsAvailable);

        internal Quote GetQuote(string roomId)
        {
            int level = levels[roomId];
            if (level >= catalog.MaxLevel(roomId))
                return new Quote(roomId, 0, default, Localize("已达最高等级", "Max level"));

            int target = level + 1;
            var terms = catalog.GetLevel(roomId, target);
            int baseLevel = levels[LegacyOpeningFacilityCatalog.Home];
            int unlock = catalog.UnlockLevel(roomId);
            string requirement = unlock > baseLevel ? Localize($"基地 {unlock} 级解锁", $"Requires base Lv. {unlock}") : string.Empty;
            if (roomId == LegacyOpeningFacilityCatalog.Home)
            {
                var unmet = catalog.AvailableRooms(baseLevel).Where(room => levels[room] == 0);
                string names = string.Join(Localize("、", ", "), unmet.Select(LegacyOpeningFacilityCatalog.DisplayName));
                if (names.Length > 0)
                    requirement = Localize("需先建造", "Build first: ") + names;
            }
            if (requirement.Length == 0 && Active != null)
                requirement = Localize("已有工程在施工", "Another project is underway");
            return new Quote(roomId, target, terms, requirement,
                insufficientFunds: requirement.Length == 0 && !league.CanAffordCash(terms.Price));
        }

        internal bool TryOrder(string roomId, DateTime date)
        {
            int day = (date.Date - league.OpeningDate.Date).Days;
            if (day < importDay || (orders.Count > 0 && day <= orders[^1].day) ||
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
            Active.Report = league.Settings.IsEmailEnabled(LegacyOpeningSettings.EmailType.ClubFacilityRomeLevelUp)
                ? ReportState.Unread : ReportState.Suppressed;
            LastCompleted = Active;
            levels[Active.Quote.RoomId] = Active.Quote.Level;
            completedProjects.Add(Active);
            Active = null;
            LevelsChanged?.Invoke();
        }

        internal Order[] Capture()
        {
            var saved = orders.ToArray();
            for (int i = 0; i < completedProjects.Count; i++)
                saved[i].report = completedProjects[i].Report;
            return saved;
        }

        internal void Restore(Order[] saved, DateTime date, long lastRead = 0)
        {
            if (prepaidProject && (saved == null || saved.Length == 0 ||
                saved[0].roomId != orders[0].roomId || saved[0].day != importDay))
                throw new InvalidDataException("Missing or changed original construction order.");
            if (saved == null)
                return;
            int checkpointDay = (date.Date - league.OpeningDate.Date).Days;
            for (int i = prepaidProject ? 1 : 0; i < saved.Length; i++)
            {
                var order = saved[i];
                if (order.day < importDay || order.day > checkpointDay || (orders.Count > 0 && orders[^1].day >= order.day))
                    throw new InvalidDataException("Construction orders have invalid dates.");
                var orderDate = league.OpeningDate.AddDays(order.day);
                AdvanceThrough(orderDate);
                if (!TryOrder(order.roomId, orderDate))
                    throw new InvalidDataException($"Invalid construction order for {order.roomId}.");
            }
            AdvanceThrough(date);
            for (int i = 0; i < saved.Length; i++)
            {
                var status = saved[i].report;
                if (!Enum.IsDefined(typeof(ReportState), status) ||
                    i >= completedProjects.Count && status != ReportState.Unknown)
                    throw new InvalidDataException("Invalid construction letter state.");
                if (i >= completedProjects.Count) continue;
                var project = completedProjects[i];
                // Older saves only recorded the most recent read date. Never create new mandatory replies on import.
                if (status == ReportState.Unknown)
                {
                    if (project.Report == ReportState.Suppressed) continue;
                    status = project == LastCompleted && project.CompletionDay.Ticks != lastRead
                        ? ReportState.ArchivedUnread : ReportState.Confirmed;
                }
                project.Report = status;
            }
        }
    }
}
