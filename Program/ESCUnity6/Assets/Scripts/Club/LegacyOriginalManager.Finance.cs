using System;
using System.Collections.Generic;
using System.Linq;
using static ESportsClub.Club.LegacyOriginalRecords;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOriginalManager
    {
        // The original journal is a snapshot. Its transactions have already contributed
        // to funds and are never fed into the Unity 6 cash replay.
        [Serializable]
        internal sealed class Transaction
        {
            public long date, amount;
            public int category, season;
            public bool income;
            public string title;
        }

        public Transaction[] transactions;

        private void ReadFinance(Row finance)
        {
            var history = new List<Transaction>();
            void ReadItems(string section, string kind, bool income)
            {
                if (!finance.Has(section) || finance.Value(section) == null)
                    return;
                foreach (var bucket in finance.Pairs(section, 7))
                {
                    int category = bucket.Integer("key");
                    if (category is < 0 or > 6)
                        throw Invalid("finance category");
                    foreach (var item in Rows(bucket, "value", 32768))
                    {
                        long date = Date(item, "date").Date.Ticks, amount = Money(item, "cost");
                        if (date < start || date > day || history.Count >= 65536 ||
                            item.Integer(kind) != category || !income && amount > 0 ||
                            income && category != 3 && amount < 0 || amount == long.MinValue)
                            throw Invalid("finance entry");
                        history.Add(new Transaction
                        {
                            date = date, amount = amount, category = category, income = income,
                            title = Optional(item, "title"), season = item.Integer("seasonId")
                        });
                    }
                }
            }
            ReadItems("_allTransactionIncome", "incomeTpye", true);
            ReadItems("_allTransactionExpense", "expensesType", false);
            // Each bucket in EMFinance has its most recent entry first.
            history.Reverse();
            transactions = history.OrderBy(item => item.date).ToArray();
            _ = checked(funds - transactions.Sum(item => item.amount));
        }
    }
}
