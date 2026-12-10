using System;
using System.Globalization;
using UnityEngine;

namespace ESportsClub.Club
{
    internal enum LegacyCurrency { USD, CNY, EUR, GBP }
    internal enum LegacyDateOrder { DayMonthYear, MonthDayYear, YearMonthDay }
    internal enum LegacyAutoSaveFrequency { Daily, Weekly, Fortnightly, Monthly, Yearly, Never }

    internal static class LegacyTitleGameSettings
    {
        internal static LegacyCurrency Currency => (LegacyCurrency)Read("currency", 0, 3);
        internal static LegacyDateOrder DateOrder => (LegacyDateOrder)Read("timeformat", 0, 2);
        internal static LegacyAutoSaveFrequency AutoSaveFrequency => (LegacyAutoSaveFrequency)Read("autosave", 1, 5);
        internal static bool TutorialEnabled => PlayerPrefs.GetInt("tutorial", 1) == 1;
        internal static event Action PresentationChanged;

        internal static void Store(LegacyCurrency currency, LegacyDateOrder dateOrder,
            LegacyAutoSaveFrequency frequency, bool tutorialEnabled)
        {
            bool presentationChanged = Currency != currency || DateOrder != dateOrder;
            PlayerPrefs.SetInt("currency", (int)currency);
            PlayerPrefs.SetInt("timeformat", (int)dateOrder);
            PlayerPrefs.SetInt("autosave", (int)frequency);
            PlayerPrefs.SetInt("tutorial", tutorialEnabled ? 1 : 0);
            if (presentationChanged)
                PresentationChanged?.Invoke();
        }

        internal static string FormatDate(DateTime day, bool includeTime = false) =>
            Format(day, DateOrder switch
            {
                LegacyDateOrder.MonthDayYear => "MM/dd/yyyy",
                LegacyDateOrder.YearMonthDay => "yyyy/MM/dd",
                _ => "dd/MM/yyyy"
            }, includeTime);

        internal static string FormatShortDate(DateTime day, bool includeTime = false) =>
            Format(day, DateOrder == LegacyDateOrder.DayMonthYear ? "dd/MM" : "MM/dd", includeTime);

        internal static string FormatMoney(long dollars, bool showPositiveSign = false)
        {
            var (rate, prefix, suffix) = Currency switch
            {
                LegacyCurrency.CNY => (6.95582m, "", " CNY"),
                LegacyCurrency.EUR => (0.957034m, "\u20ac", ""),
                LegacyCurrency.GBP => (0.817157m, "\u00a3", ""),
                _ => (1m, "$", "")
            };

            decimal amount = decimal.Round(dollars * rate, 0, MidpointRounding.ToEven);
            string sign = amount < 0 ? "-" : amount > 0 && showPositiveSign ? "+" : "";
            return sign + prefix + Math.Abs(amount).ToString("N0", CultureInfo.InvariantCulture) + suffix;
        }

        private static string Format(DateTime day, string pattern, bool includeTime) =>
            day.ToString(includeTime ? pattern + " HH:mm" : pattern, CultureInfo.InvariantCulture);

        private static int Read(string key, int fallback, int max)
        {
            int value = PlayerPrefs.GetInt(key, fallback);
            return value >= 0 && value <= max ? value : fallback;
        }
    }

    // The original Next Day view stores independent day and month counters for the loaded career.
    internal sealed class LegacyAutoSaveSchedule
    {
        private int days;
        private int monthChanges;
        private LegacyAutoSaveFrequency? pending;

        internal bool ShouldSave(DateTime previousDay, DateTime currentDay)
        {
            int elapsedDays = (currentDay.Date - previousDay.Date).Days;
            if (elapsedDays <= 0)
                return false;

            days += elapsedDays;
            monthChanges += (currentDay.Year - previousDay.Year) * 12 + currentDay.Month - previousDay.Month;
            var frequency = LegacyTitleGameSettings.AutoSaveFrequency;
            bool due = frequency switch
            {
                LegacyAutoSaveFrequency.Daily => days >= 1,
                LegacyAutoSaveFrequency.Weekly => days >= 7,
                LegacyAutoSaveFrequency.Fortnightly => days >= 14,
                LegacyAutoSaveFrequency.Monthly => monthChanges >= 1,
                LegacyAutoSaveFrequency.Yearly => monthChanges >= 12,
                _ => false
            };
            pending = due ? frequency : null;
            return due;
        }

        internal void MarkSaved()
        {
            if (pending is LegacyAutoSaveFrequency.Monthly or LegacyAutoSaveFrequency.Yearly)
                monthChanges = 0;
            else if (pending.HasValue)
                days = 0;
            pending = null;
        }
    }
}
