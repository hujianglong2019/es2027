using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningFinanceLedger
    {
        [Serializable]
        internal sealed class RiskNotice
        {
            public long dayTicks, limit, opening, profit, capital;
            public bool ended, read, confirmed;

            internal DateTime Day => new(dayTicks);
            internal bool Pending => ended || !confirmed;
        }

        private readonly List<RiskNotice> riskNotices = new();

        internal bool HasPendingRisk => riskNotices.Any(notice => notice.Pending);
        internal int UnreadRiskCount => riskNotices.Count(notice => !notice.read);
        internal IEnumerable<RiskNotice> RiskNotices(DateTime day) =>
            riskNotices.Where(notice => notice.Day <= day.Date).Reverse();

        internal void CheckForFinanceWarning(DateTime day)
        {
            if (league.Balance >= 0 || riskNotices.Count != 0)
                return;
            long limit = league.FinanceBreakUpLimit(day);
            if (league.Balance > limit)
                AddRiskNotice(day, limit, ended: false);
        }

        internal void CheckForBankruptcy(DateTime day)
        {
            if (league.Balance >= 0 || riskNotices.Any(notice => notice.ended))
                return;
            long limit = league.FinanceBreakUpLimit(day);
            if (league.Balance <= limit)
                AddRiskNotice(day, limit, ended: true);
        }

        internal bool ReadRiskNotice(RiskNotice notice)
        {
            if (!riskNotices.Contains(notice) || notice.read)
                return false;
            notice.read = true;
            return true;
        }

        internal bool ConfirmRiskWarning(RiskNotice notice)
        {
            if (!riskNotices.Contains(notice) || notice.ended || notice.confirmed)
                return false;
            notice.read = notice.confirmed = true;
            return true;
        }

        private void AddRiskNotice(DateTime day, long limit, bool ended)
        {
            var report = Report(SeasonStarts(day)[^1], day);
            riskNotices.Add(new RiskNotice
            {
                dayTicks = day.Date.Ticks, limit = limit, opening = report.Opening,
                profit = report.Net + report.LegacyAdjustment, capital = league.Balance, ended = ended
            });
        }

        private void RestoreRiskNotices(RiskNotice[] archived, DateTime day)
        {
            if (archived == null)
                return;
            if (archived.Length > 2)
                throw new InvalidDataException("The saved finance risk journal contains duplicate notices.");
            foreach (var notice in archived)
            {
                if (notice == null || notice.dayTicks < league.OpeningDate.Ticks || notice.dayTicks > day.Date.Ticks ||
                    notice.dayTicks % TimeSpan.TicksPerDay != 0 || notice.limit != league.FinanceBreakUpLimit(notice.Day) ||
                    (notice.ended ? notice.capital > notice.limit || notice.confirmed :
                        notice.capital <= notice.limit || notice.capital >= 0 || notice.confirmed && !notice.read) ||
                    riskNotices.Count != 0 && (riskNotices[0].ended || !notice.ended || riskNotices[0].Day > notice.Day))
                    throw new InvalidDataException("The saved finance risk notice is invalid.");
                riskNotices.Add(notice);
            }
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        internal long FinanceBreakUpLimit(DateTime day)
        {
            int competition = GetEnrolledLeagueId(day);
            int level = LeagueOptions.Single(option => option.Id == competition).Level;
            return config.FinanceBreakUpLimits[level - 1];
        }
    }
}
