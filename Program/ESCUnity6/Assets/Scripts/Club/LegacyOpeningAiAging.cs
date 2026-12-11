using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        private sealed class AiAgingTimeline
        {
            internal readonly DateTime FirstReduction;
            internal readonly List<LeagueMember> MonthlyMembers = new();
            internal int RatesYear;
            internal IReadOnlyList<float> AnnualRates;

            internal AiAgingTimeline(DateTime firstReduction) => FirstReduction = firstReduction;
        }

        private DateTime? aiAgingStartsOn;
        private readonly Dictionary<LeagueMember, AiAgingTimeline> aiAgingTimelines = new();

        internal long CaptureAiAgingStart() => (aiAgingStartsOn ?? OpeningDate).Ticks;

        internal void RestoreAiAging(long ticks, DateTime checkpoint)
        {
            var nextDay = checkpoint.Date.AddDays(1);
            if (ticks != 0 && (ticks < OpeningDate.Ticks || ticks > nextDay.Ticks || ticks % TimeSpan.TicksPerDay != 0))
                throw new InvalidDataException("Invalid AI aging activation date.");

            // A prior checkpoint has already settled its own day, including overseas fixtures rebuilt on demand.
            aiAgingStartsOn = ticks == 0 ? nextDay : new DateTime(ticks);
            aiAgingTimelines.Clear();
        }

        internal LeagueMember GetAiAgedMember(LeagueMember member, DateTime kickoff)
        {
            DateTime activeFrom = aiAgingStartsOn ?? OpeningDate;
            DateTime day = kickoff.Date;
            if (day <= activeFrom || member.TeamId == PlayerTeam.Id)
                return member;

            if (!aiAgingTimelines.TryGetValue(member, out var timeline))
            {
                DateTime first = member.Contract.StartDate.Date > activeFrom ? member.Contract.StartDate.Date : activeFrom;
                var firstReduction = new DateTime(first.Year, first.Month, 15);
                if (firstReduction < first)
                    firstReduction = firstReduction.AddMonths(1);
                timeline = new AiAgingTimeline(firstReduction);
                aiAgingTimelines.Add(member, timeline);
            }

            // Original competition simulation runs before the month's reduction on the fifteenth.
            int months = (day.Year - timeline.FirstReduction.Year) * 12 + day.Month - timeline.FirstReduction.Month +
                (day.Day > 15 ? 1 : 0);
            if (months <= 0)
                return member;

            while (timeline.MonthlyMembers.Count < months)
            {
                int year = timeline.FirstReduction.AddMonths(timeline.MonthlyMembers.Count).Year;
                if (timeline.RatesYear != year)
                {
                    timeline.RatesYear = year;
                    timeline.AnnualRates = Aging.RollAnnualRates(member, year);
                }
                var previous = timeline.MonthlyMembers.Count == 0 ? member : timeline.MonthlyMembers[^1];
                timeline.MonthlyMembers.Add(ProjectAiAgingMonth(previous, timeline.AnnualRates));
            }
            return timeline.MonthlyMembers[months - 1];
        }

        internal LeagueTeam GetAiAgedTeam(LeagueTeam team, DateTime kickoff)
        {
            // Competition fixtures start before that day's retirement and transfer events.
            team = GetAiRosterOn(team, kickoff.Date.AddDays(-1));
            LeagueMember[] projected = null;
            for (int index = 0; index < team.Members.Count; index++)
            {
                var original = team.Members[index];
                var member = GetAiAgedMember(original, kickoff);
                if (member != original)
                {
                    projected ??= team.Members.ToArray();
                    projected[index] = member;
                }
            }
            return projected == null ? team : team.WithMembers(projected);
        }

        private static LeagueMember ProjectAiAgingMonth(LeagueMember member, IReadOnlyList<float> annualRates)
        {
            if (annualRates.Count == 0)
                return member;

            var draft = member.Draft;
            float threshold = LegacyOpeningAging.AbilityThreshold(draft);
            float[] abilities = null;
            for (int index = 0; index < draft.Abilities.Count; index++)
            {
                float reduction = LegacyOpeningAging.MonthlyReduction(draft.Abilities[index], annualRates[index], threshold);
                if (reduction == 0f)
                    continue;
                abilities ??= draft.Abilities.ToArray();
                abilities[index] -= reduction;
            }
            return abilities == null ? member : member.WithDraft(draft.WithTraining(Array.AsReadOnly(abilities), draft.Endurance));
        }
    }
}
