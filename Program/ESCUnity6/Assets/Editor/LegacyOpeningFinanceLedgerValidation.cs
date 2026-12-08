using System;
using System.IO;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningFinanceLedgerValidation
    {
        [MenuItem("Tools/ESports Club/Validate Season Finances")]
        public static void Run() => LegacyOpeningRegularSeasonValidation.ValidateFinanceLedger();
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static void ValidateFinanceLedger()
        {
            var league = CreateLeague();
            DateTime start = league.OpeningDate;
            object construction = ReadRegionalCup(league, "Construction");
            long constructionCost = OrderFinanceFacility(construction, "BedRoom", start);

            object sponsors = ReadRegionalCup(league, "LeagueSponsors");
            object offered = RegionalCupItems(InvokeRegionalCup(sponsors, "OffersOn", start)).First();
            long signed = (long)InvokeRegionalCup(sponsors, "SigningAmount", offered);
            Require(signed > 0 && (bool)InvokeRegionalCup(sponsors, "TrySign", (int)ReadRegionalCup(offered, "Key"), start),
                "Accept an original league sponsor and post its actual signing funds.");

            long signingFee = SignFinanceFreeAgent(league, start);
            var januaryEnd = new DateTime(start.Year, 1, 31);
            object payroll = ReadRegionalCup(league, "Payroll");
            InvokeRegionalCup(payroll, "ProcessDay", januaryEnd);
            var statement = RegionalCupItems(InvokeRegionalCup(payroll, "VisibleStatements", januaryEnd)).Single();
            long wages = (long)ReadRegionalCup(statement, "Amount");
            Require((bool)InvokeRegionalCup(payroll, "TryPay", statement) && !(bool)InvokeRegionalCup(payroll, "TryPay", statement),
                "Settled original month-end wages must post once.");

            RegisterRegionalCups(league, new DateTime(start.Year, 2, 1), 501);
            PlayYouthCup(league, start.Year);
            ClaimYouthCup(league, start.Year);
            var (tradeDay, cashOut, cashIn) = AcceptFinanceTrade(league);
            var review = new DateTime(start.Year, 2, 28);
            Require(tradeDay <= review, "The opening diplomacy offer must be covered by the first report.");
            long expectedIncome = signed + 30000 + cashIn;
            long expectedExpense = constructionCost + signingFee + wages + cashOut;
            long closing = league.InitialFunds + expectedIncome - expectedExpense;
            var report = FinanceReport(league, start, review);
            Require(league.Balance == closing && Amount(report, "Opening") == league.InitialFunds &&
                Amount(report, "Income") == expectedIncome && Amount(report, "Expense") == expectedExpense &&
                Amount(report, "Closing") == closing,
                "The report must reconcile the actual balance and confirmed income and expenditure.");
            var rows = FinanceRows(report);
            Require(rows.Count(row => FinanceKind(row) == "Payroll") == 1 &&
                rows.Count(row => FinanceKind(row) == "Construction") == 1 &&
                rows.Count(row => FinanceKind(row) == "Transfer") == 1 &&
                rows.Count(row => FinanceKind(row) == "Sponsorship") == 1 &&
                rows.Count(row => FinanceKind(row) == "TournamentPrize") == 1 &&
                rows.Any(row => FinanceKind(row) == "DiplomacyExpense" &&
                    (DateTime)ReadRegionalCup(row, "Day") == tradeDay),
                "Each original operation must produce a categorized line with its real accounting date.");

            (var current, _) = Reload(league, review);
            var replay = FinanceReport(current, start, review);
            Require(current.Balance == closing && FinanceRows(replay).SequenceEqual(rows),
                "Reopening the complete career restores the original cash balance and exact dated journal order.");
            VerifyUndatedFinanceTrade(league, review, start, cashIn - cashOut, closing);

            SettleControlledSeason(league, league.RegularFixtures, 12);
            var next = league.NextSeasonStartDate;
            InvokeRegionalCup(construction, "AdvanceThrough", next);
            long summerConstruction = OrderFinanceFacility(construction, "TrainingRoom", next);
            var first = FinanceReport(league, start, next);
            var second = FinanceReport(league, next, next);
            Require(Amount(first, "Closing") == closing && Amount(second, "Opening") == closing &&
                Amount(second, "Closing") == closing - summerConstruction && FinanceRows(second).Length == 1,
                "The original summer opening funds must carry the previous report through the season boundary.");
            (var nextReload, _) = Reload(league, next);
            Require(nextReload.Balance == closing - summerConstruction &&
                FinanceRows(FinanceReport(nextReload, next, next)).SequenceEqual(FinanceRows(second)),
                "Reading a cross-season career must retain the distinct opening and purchase date.");
            var leapSummer = new DateTime(2020, 6, 30);
            Require(((DateTime[])InvokeRegionalCup(ReadRegionalCup(nextReload, "FinanceLedger"), "SeasonStarts", leapSummer))
                    .Contains(leapSummer), "The original schedule starts the summer split on June 30 in a leap year.");
            VerifyFinanceView(nextReload, next, closing, summerConstruction);
            Debug.Log("Season finances validated: authentic expenses and receipts, cash-for-experience, cross-season reconciliation, v1 cutover and clickable reports.");
        }

        private static long OrderFinanceFacility(object construction, string room, DateTime day)
        {
            var quote = InvokeRegionalCup(construction, "GetQuote", room);
            var price = (long)ReadRegionalCup(ReadRegionalCup(quote, "Terms"), "Price");
            Require(price > 0 && (bool)InvokeRegionalCup(construction, "TryOrder", room, day),
                "The bookkeeping fixture must use an actual available construction quote.");
            return price;
        }

        private static long SignFinanceFreeAgent(LegacyOpeningLeague league, DateTime day)
        {
            object market = ReadRegionalCup(league, "Recruitment");
            var choices = market.GetType().GetNestedType("Choice", BindingFlags.NonPublic);
            object choice = Activator.CreateInstance(choices, BindingFlags.Instance | BindingFlags.NonPublic,
                null, new object[] { 0, 0, 0, 1 }, null);
            var candidates = RegionalCupItems(InvokeRegionalCup(market, "Market", day));
            var candidate = candidates.First(entry =>
                (bool)ReadRegionalCup(InvokeRegionalCup(market, "Quote", entry, day, choice), "Accepted"));
            var quote = InvokeRegionalCup(market, "Quote", candidate, day, choice);
            long fee = (long)ReadRegionalCup(quote, "SigningFee");
            Require(fee > 0 && (bool)InvokeRegionalCup(market, "TrySign", candidate, day, choice),
                "Pay the fee quoted by the real free-agent market.");
            return fee;
        }

        private static (DateTime Day, long CashOut, long CashIn) AcceptFinanceTrade(LegacyOpeningLeague league)
        {
            object model = ReadRegionalCup(league, "Communication");
            var day = league.OpeningDate;
            long Cash(object offer, string side) => RegionalCupItems(ReadRegionalCup(offer, side))
                .Where(item => ReadRegionalCup(item, "Kind").ToString() == "Money")
                .Sum(item => (long)(float)ReadRegionalCup(item, "Amount"));
            for (int offset = 1; offset < 35; offset++)
            {
                day = day.AddDays(1);
                var incoming = RegionalCupItems(InvokeRegionalCup(model, "AdvanceThrough", day));
                foreach (var offer in incoming.Where(item => ReadRegionalCup(item, "Kind").ToString() == "Trade"))
                {
                    int id = (int)ReadRegionalCup(offer, "Id");
                    long debit = Cash(offer, "Requested"), credit = Cash(offer, "Offered");
                    if (debit > 0 && debit != credit && (string)InvokeRegionalCup(model, "TradeBlocker", id, day) == "")
                    {
                        Require((bool)InvokeRegionalCup(model, "TryAcceptTrade", id, day, null) &&
                            !(bool)InvokeRegionalCup(model, "TryAcceptTrade", id, day, null),
                            "An authentic scheduled cash trade must settle only once.");
                        return (day, debit, credit);
                    }
                }
            }
            throw new InvalidOperationException("The original opening trade pool did not supply a qualifying cash deal.");
        }

        private static void VerifyUndatedFinanceTrade(LegacyOpeningLeague league, DateTime day, DateTime seasonStart,
            long adjustment, long actualBalance)
        {
            var checkpoint = InvokeRegionalCup(league, "CaptureCheckpoint", day);
            var fields = checkpoint.GetType();
            fields.GetField("financeLedger").SetValue(checkpoint, null);
            var savedCommunication = fields.GetField("communication").GetValue(checkpoint);
            var offers = (Array)savedCommunication.GetType().GetField("offers").GetValue(savedCommunication);
            foreach (var offer in offers)
                offer.GetType().GetField("acceptedOn").SetValue(offer, 0L);
            var decoded = JsonUtility.FromJson(JsonUtility.ToJson(checkpoint), fields);
            var (legacy, _) = ((LegacyOpeningLeague, DateTime))InvokeRegionalCup(decoded, "Restore");
            var report = FinanceReport(legacy, seasonStart, day);
            Require(legacy.Balance == actualBalance && Amount(report, "Closing") == actualBalance &&
                Amount(report, "LegacyAdjustment") == adjustment &&
                FinanceRows(report).All(row => !FinanceKind(row).StartsWith("Diplomacy", StringComparison.Ordinal)),
                "Known undated legacy money is recovered without assigning a guessed date or changing historical totals.");
            (var restored, _) = Reload(legacy, day.AddDays(1));
            object ledger = ReadRegionalCup(restored, "FinanceLedger");
            var saved = InvokeRegionalCup(ledger, "Capture");
            Require((long)ReadRegionalCup(saved, "legacyDayTicks") == day.Ticks && restored.Balance == actualBalance,
                "Further checkpoints must retain the original migration date and avoid paying the adjustment twice.");
        }

        private static void VerifyFinanceView(LegacyOpeningLeague league, DateTime day, long summerOpening, long expense)
        {
            var canvas = new GameObject("Finance Test", typeof(RectTransform), typeof(Canvas));
            try
            {
                var type = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningFinanceView", true);
                var view = Activator.CreateInstance(type, BindingFlags.Instance | BindingFlags.NonPublic, null,
                    new object[] { canvas.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") }, null);
                InvokeRegionalCup(view, "Show", league, Color.white, day);
                Text Label(string name) => canvas.GetComponentsInChildren<Text>().Single(text => text.name == name);
                void Click(string name)
                {
                    var button = canvas.GetComponentsInChildren<Button>().Single(item => item.name == name);
                    Require(button.IsInteractable(), $"Finance button {name} must be available.");
                    button.onClick.Invoke();
                }

                Click("Open Season Finance");
                Require(Label("Finance Season Period").text.Contains("夏季") &&
                    Label("Finance Opening").text == FormattableString.Invariant($"${summerOpening:N0}") &&
                    Label("Finance Expense").text.Contains(FormattableString.Invariant($"{expense:N0}")) &&
                    Label("Finance Transaction 0 1").text == "设施建设",
                    "The real finance controls must present the summer opening capital and itemized purchase.");
                Click("Previous Finance Season");
                Require(Label("Finance Season Period").text.Contains("春季") &&
                    Label("Finance Closing").text == FormattableString.Invariant($"${summerOpening:N0}"),
                    "The previous-period control must show the earlier archived closing balance.");
                Click("Finance Category 0");
                Require(Label("Finance Transaction 0 1").text == "赞助收入",
                    "Clicking a category filters the actual displayed transactions.");
                Click("Open Current Finance");
                Click("Close Finance");
                Require(!(bool)ReadRegionalCup(view, "IsOpen"), "Current finances and the close action remain available.");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }

        private static object FinanceReport(LegacyOpeningLeague league, DateTime start, DateTime day) =>
            InvokeRegionalCup(ReadRegionalCup(league, "FinanceLedger"), "Report", start, day);

        private static long Amount(object report, string property) => (long)ReadRegionalCup(report, property);
        private static object[] FinanceRows(object report) => RegionalCupItems(ReadRegionalCup(report, "Entries")).ToArray();
        private static string FinanceKind(object row) => ReadRegionalCup(row, "kind").ToString();
    }
}
