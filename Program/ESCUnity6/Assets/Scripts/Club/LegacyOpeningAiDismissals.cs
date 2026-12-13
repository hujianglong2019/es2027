using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        private readonly List<ContractDeparture> aiDismissals = new();
        private DateTime? aiDismissalPoolFrom;

        internal long CaptureAiDismissalPool() => (aiDismissalPoolFrom ?? OpeningDate).Ticks;

        internal void RestoreAiDismissalPool(long ticks, DateTime checkpoint)
        {
            if (ticks == 0)
                ticks = checkpoint.Date.AddDays(1).Ticks;
            if (ticks < OpeningDate.Ticks || ticks > checkpoint.Date.AddDays(1).Ticks || ticks % TimeSpan.TicksPerDay != 0)
                throw new InvalidDataException("Invalid AI dismissal market date.");
            aiDismissalPoolFrom = new DateTime(ticks);
        }

        internal IEnumerable<ContractDeparture> DismissedFreeAgents(DateTime day) =>
            aiDismissals.Where(item => item.Day < day.Date && item.RecyclesOn >= day.Date);

        private void ReleaseAiReserves(int teamId, DateTime day, IReadOnlyList<LeagueMember> dismissed)
        {
            if (day < (aiDismissalPoolFrom ?? OpeningDate))
                return;
            int division = RegisteredTransferLeague(teamId, day);
            if (division == 0)
                return;
            foreach (var member in dismissed)
            {
                int lifetime = FreeAgentLifetime(member.Id);
                var draft = member.Draft.WithTraining(member.Draft.Abilities, member.Draft.Growth.Endurance);
                var agent = new LeagueMember(member.Id, 0, draft, member.Contract, member.Experience, member.Personality,
                    member.TeamClaims, NoRelations);
                aiDismissals.Add(new ContractDeparture(agent, new SavedContractDeparture
                {
                    memberId = member.Id, dayTicks = day.Ticks, poolLeague = division,
                    recycleDays = lifetime, read = true, special = draft.TemplateId is 1999999 or 2999999,
                    experience = member.Experience, abilities = draft.Abilities.ToArray()
                }, lifetime));
            }
        }
    }
}
