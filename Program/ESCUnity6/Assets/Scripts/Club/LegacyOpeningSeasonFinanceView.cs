using System;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using Kind = ESportsClub.Club.LegacyOpeningFinanceLedger.Kind;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningSeasonFinanceView
    {
        private static readonly Color PanelColor = new(0.10f, 0.15f, 0.23f);
        private static readonly Color DetailColor = new(0.072f, 0.115f, 0.18f);
        private static readonly Color ActiveColor = new(0.16f, 0.43f, 0.47f);
        private static readonly Color ButtonColor = new(0.18f, 0.27f, 0.37f);
        private static readonly Color Muted = new(0.72f, 0.81f, 0.88f);
        private static readonly Color IncomeColor = new(0.54f, 0.88f, 0.72f);
        private static readonly Color ExpenseColor = new(1f, 0.72f, 0.66f);

        private readonly RectTransform card;
        private readonly Font font;
        private readonly Text period, opening, income, expense, net, closing, cutover, empty, transactionPage;
        private readonly Button priorPeriod, nextPeriod, priorPage, nextPage, allCategories;
        private readonly Button[] categories = new Button[Enum.GetValues(typeof(Kind)).Length];
        private readonly Text[][] transactions = new Text[8][];

        private LegacyOpeningLeague league;
        private DateTime day;
        private DateTime[] periods;
        private int periodIndex, pageIndex;
        private Kind? category;

        internal LegacyOpeningSeasonFinanceView(Transform parent, Font font, Action current, Action close)
        {
            this.font = font;
            card = Panel("Season Finance", parent, PanelColor, 0.10f, 0.09f, 0.90f, 0.91f);
            Line("Season Finance Heading", card, "赛季财务", 26, 0.035f, 0.907f, 0.36f, 0.985f);
            ActionButton("Open Current Finance", card, "当前财务", 0.695f, 0.921f, 0.835f, 0.974f, current);
            ActionButton("Close Finance", card, "关闭", 0.855f, 0.921f, 0.968f, 0.974f, close);

            priorPeriod = ActionButton("Previous Finance Season", card, "上赛季", 0.035f, 0.825f, 0.17f, 0.884f, () => MovePeriod(-1));
            nextPeriod = ActionButton("Next Finance Season", card, "下赛季", 0.83f, 0.825f, 0.968f, 0.884f, () => MovePeriod(1));
            period = Line("Finance Season Period", card, "", 21, 0.18f, 0.821f, 0.82f, 0.89f, TextAnchor.MiddleCenter);

            var totals = Panel("Season Finance Summary", card, DetailColor, 0.035f, 0.676f, 0.968f, 0.8f);
            opening = Metric(totals, 0, "期初资金", "Finance Opening");
            income = Metric(totals, 1, "收入", "Finance Income");
            expense = Metric(totals, 2, "支出", "Finance Expense");
            net = Metric(totals, 3, "盈亏", "Finance Net");
            closing = Metric(totals, 4, "期末资金", "Finance Closing");
            cutover = Line("Finance Legacy Adjustment", card, "", 16, 0.038f, 0.619f, 0.965f, 0.668f);
            cutover.color = Muted;

            var summary = Panel("Finance Categories", card, DetailColor, 0.035f, 0.055f, 0.302f, 0.616f);
            Line("Finance Categories Heading", summary, "收支分类", 21, 0.06f, 0.91f, 0.95f, 0.99f);
            allCategories = ActionButton("All Finance Categories", summary, "全部收支", 0.06f, 0.818f, 0.94f, 0.897f,
                () => { category = null; pageIndex = 0; Refresh(); });
            for (int row = 0; row < categories.Length; row++)
            {
                int index = row;
                float top = 0.807f - row * 0.085f;
                categories[row] = ActionButton($"Finance Category {row}", summary, "", 0.06f, top - 0.074f, 0.94f, top, () =>
                {
                    category = CurrentCategories()[index].Key;
                    pageIndex = 0;
                    Refresh();
                });
            }

            var detail = Panel("Finance Transactions", card, DetailColor, 0.319f, 0.055f, 0.968f, 0.616f);
            Line("Finance Transactions Heading", detail, "流水明细", 21, 0.04f, 0.91f, 0.96f, 0.99f);
            string[] captions = { "日期", "科目", "事项", "金额" };
            for (int column = 0; column < captions.Length; column++)
            {
                Text header = DetailCell($"Finance Transaction Heading {column}", detail, column, 0.82f, 0.90f, captions[column]);
                header.color = Muted;
            }
            for (int row = 0; row < transactions.Length; row++)
            {
                float top = 0.813f - row * 0.083f;
                transactions[row] = new Text[captions.Length];
                for (int column = 0; column < captions.Length; column++)
                    transactions[row][column] = DetailCell($"Finance Transaction {row} {column}", detail, column, top - 0.078f, top, "");
            }
            empty = Line("Finance Transactions Empty", detail, "本赛季暂无入账记录", 18, 0.04f, 0.62f, 0.96f, 0.78f);
            priorPage = ActionButton("Previous Finance Transactions", detail, "上一页", 0.04f, 0.03f, 0.22f, 0.115f, () => MovePage(-1));
            nextPage = ActionButton("Next Finance Transactions", detail, "下一页", 0.78f, 0.03f, 0.96f, 0.115f, () => MovePage(1));
            transactionPage = Line("Finance Transaction Page", detail, "", 16, 0.26f, 0.03f, 0.74f, 0.115f, TextAnchor.MiddleCenter);
            Close();
        }

        internal void SetCareer(LegacyOpeningLeague state, DateTime currentDay) => (league, day) = (state, currentDay.Date);

        internal void Open()
        {
            periods = league.FinanceLedger.SeasonStarts(day);
            periodIndex = periods.Length - 1;
            pageIndex = 0;
            category = null;
            card.gameObject.SetActive(true);
            Refresh();
        }

        internal void Close() => card.gameObject.SetActive(false);

        private void MovePeriod(int offset)
        {
            periodIndex += offset;
            category = null;
            pageIndex = 0;
            Refresh();
        }

        private void MovePage(int offset)
        {
            pageIndex += offset;
            Refresh();
        }

        private LegacyOpeningFinanceLedger.SeasonReport Report() => league.FinanceLedger.Report(periods[periodIndex], day);

        private IGrouping<Kind, LegacyOpeningFinanceLedger.Entry>[] CurrentCategories() => Group(Report());

        private static IGrouping<Kind, LegacyOpeningFinanceLedger.Entry>[] Group(LegacyOpeningFinanceLedger.SeasonReport report) =>
            report.Entries.GroupBy(entry => entry.kind).OrderBy(group => group.Key).ToArray();

        private void Refresh()
        {
            var report = Report();
            string split = report.Start.Month == 1 ? "春季" : "夏季";
            string leagueName = league.LeagueOptions.FirstOrDefault(option => option.Id == league.GetEnrolledLeagueId(report.Start))?.Abbreviation;
            period.text = FormattableString.Invariant($"{report.Start:yyyy} {split} · {leagueName} · {report.Start:MM/dd}–{report.Through:MM/dd}");
            priorPeriod.interactable = periodIndex > 0;
            nextPeriod.interactable = periodIndex + 1 < periods.Length;
            opening.text = Cash(report.Opening);
            income.text = Cash(report.Income);
            income.color = IncomeColor;
            expense.text = Cash(-report.Expense);
            expense.color = ExpenseColor;
            net.text = Cash(report.Net, true);
            net.color = report.Net < 0 ? ExpenseColor : IncomeColor;
            closing.text = Cash(report.Closing);
            cutover.text = report.LegacyAdjustment == 0 ? "" : $"旧档余额调整 {Cash(report.LegacyAdjustment, true)}";

            allCategories.image.color = category == null ? ActiveColor : ButtonColor;
            var summary = Group(report);
            for (int index = 0; index < categories.Length; index++)
            {
                var button = categories[index];
                button.gameObject.SetActive(index < summary.Length);
                if (index >= summary.Length)
                    continue;
                var group = summary[index];
                button.image.color = group.Key == category ? ActiveColor : ButtonColor;
                button.GetComponentInChildren<Text>().text =
                    $"{LegacyOpeningFinanceLedger.Category(group.Key)}  {Cash(group.Sum(entry => entry.amount), true)}";
            }

            var entries = report.Entries.Where(entry => category == null || entry.kind == category).ToArray();
            int pages = Math.Max(1, (entries.Length + transactions.Length - 1) / transactions.Length);
            priorPage.interactable = pageIndex > 0;
            nextPage.interactable = pageIndex + 1 < pages;
            transactionPage.text = $"{pageIndex + 1}/{pages}";
            empty.gameObject.SetActive(entries.Length == 0);
            for (int index = 0; index < transactions.Length; index++)
            {
                int entry = pageIndex * transactions.Length + index;
                var row = transactions[index];
                foreach (var cell in row)
                    cell.gameObject.SetActive(entry < entries.Length);
                if (entry >= entries.Length)
                    continue;
                var cash = entries[entry];
                row[0].text = cash.Day.ToString("MM/dd", CultureInfo.InvariantCulture);
                row[1].text = LegacyOpeningFinanceLedger.Category(cash.kind);
                row[2].text = cash.title;
                row[3].text = Cash(cash.amount, true);
                row[3].color = cash.amount < 0 ? ExpenseColor : IncomeColor;
            }
        }

        private Text DetailCell(string name, RectTransform detail, int column, float bottom, float top, string value)
        {
            return column switch
            {
                0 => Line(name, detail, value, 17, 0.04f, bottom, 0.16f, top),
                1 => Line(name, detail, value, 17, 0.175f, bottom, 0.39f, top),
                2 => Line(name, detail, value, 17, 0.405f, bottom, 0.75f, top),
                _ => Line(name, detail, value, 17, 0.77f, bottom, 0.96f, top, TextAnchor.MiddleRight)
            };
        }

        private Text Metric(RectTransform panel, int index, string caption, string name)
        {
            float left = 0.2f * index;
            Line(name + " Label", panel, caption, 16, left, 0.55f, left + 0.2f, 0.94f, TextAnchor.MiddleCenter).color = Muted;
            return Line(name, panel, "", 23, left, 0.08f, left + 0.2f, 0.60f, TextAnchor.MiddleCenter);
        }

        private Text Line(string name, Transform parent, string caption, int size, float left, float bottom, float right,
            float top, TextAnchor anchor = TextAnchor.MiddleLeft) =>
            Label(name, parent, font, caption, size, new Vector2(left, bottom), new Vector2(right, top), anchor);

        private Button ActionButton(string name, Transform parent, string caption, float left, float bottom, float right,
            float top, Action click) => AddButton(name, parent, font, caption,
            new Vector2(left, bottom), new Vector2(right, top), () => click());

        private static RectTransform Panel(string name, Transform parent, Color color, float left, float bottom, float right, float top)
        {
            var panel = Rect(name, parent, new Vector2(left, bottom), new Vector2(right, top));
            panel.gameObject.AddComponent<Image>().color = color;
            return panel;
        }

        private static string Cash(long amount, bool signed = false)
        {
            string sign = amount < 0 ? "−" : amount > 0 && signed ? "+" : "";
            return sign + "$" + Math.Abs((decimal)amount).ToString("N0", CultureInfo.InvariantCulture);
        }
    }
}
