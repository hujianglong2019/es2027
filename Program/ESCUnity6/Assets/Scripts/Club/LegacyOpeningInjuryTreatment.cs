using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CashKind = ESportsClub.Club.LegacyOpeningFinanceLedger.Kind;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningInjuries
    {
        [Serializable]
        internal struct Treatment
        {
            public int memberId, injuryId;
            public long dayTicks, cost;
            public InjuryChannel channel;
            public string title;

            internal DateTime Day => new(dayTicks);

            internal Treatment(int memberId, DateTime day, InjuryChannel channel, int injuryId, long cost, string title) =>
                (this.memberId, dayTicks, this.channel, this.injuryId, this.cost, this.title) =
                (memberId, day.Ticks, channel, injuryId, cost, title);
        }

        private readonly List<Treatment> treatments = new();

        internal IReadOnlyList<Treatment> TreatmentHistory => treatments;

        internal bool HasTreatmentRoom => league.Construction.GetLevel("HealthCenter") > 0;

        internal Treatment? QuoteTreatment(int memberId, DateTime day)
        {
            var member = league.AllPlayerMembers.FirstOrDefault(candidate => candidate.Id == memberId);
            if (league.Stage != LegacyOpeningLeague.OpeningStage.Confirmed || member == null || day.Date != openDay ||
                !players.TryGetValue(memberId, out var state) || state.injuryId == 0 || state.treatedTicks != 0)
                return null;

            string nickname = member.Draft.PlayerIdentity.Nickname;
            string name = string.IsNullOrWhiteSpace(nickname) ? member.Draft.PlayerIdentity.Name : nickname;
            if (string.IsNullOrWhiteSpace(name))
                name = $"选手 {memberId}";
            return new Treatment(memberId, day.Date, state.channel, state.injuryId,
                league.PlayerTreatmentFee(member, day), "治疗 " + name);
        }

        internal bool TryTreat(Treatment approved)
        {
            if (!HasTreatmentRoom || QuoteTreatment(approved.memberId, approved.Day) is not { } current ||
                current.channel != approved.channel || current.injuryId != approved.injuryId || current.cost != approved.cost ||
                !league.TrySpend(current.cost, current.Day, CashKind.Treatment, current.title))
                return false;

            var member = league.AllPlayerMembers.First(candidate => candidate.Id == current.memberId);
            var state = players[current.memberId];
            state.treatedTicks = current.dayTicks;
            treatments.Add(current);
            // The original treatment calls the same recovery check as rest. Its fitness bonus is disabled.
            RecoverIfReady(member, ref state, current.Day);
            players[current.memberId] = state;
            return true;
        }

        private void RestoreTreatments(Treatment[] archive)
        {
            var byCase = new Dictionary<(int MemberId, long Day), Treatment>();
            var source = league.OriginalManager;
            DateTime previous = source == null ? league.OpeningDate : new DateTime(source.day);
            foreach (var entry in archive ?? Array.Empty<Treatment>())
            {
                DateTime day = SavedDay(entry.dayTicks, openDay);
                if (day < previous || entry.memberId <= 0 || entry.cost < 0 || string.IsNullOrWhiteSpace(entry.title) ||
                    !ValidInjury(entry.channel, entry.injuryId, allowZero: false) ||
                    (entry.dayTicks == source?.day && league.OriginalTreatment(entry.memberId).HasValue) ||
                    !byCase.TryAdd((entry.memberId, entry.dayTicks), entry))
                    throw new InvalidDataException("Invalid saved course of injury treatment.");
                previous = day;
                treatments.Add(entry);
            }

            foreach (var state in players.Values)
            {
                if (state.treatedTicks == 0)
                    continue;
                if (state.treatedTicks == source?.day && league.OriginalTreatment(state.memberId) is { } inherited)
                {
                    if (state.channel != inherited.channel || state.injuryId != inherited.injuryId ||
                        (state.channel == InjuryChannel.Mental ? state.mental : state.physical) >= 100f)
                        throw new InvalidDataException("A treated injury does not match the original manager's case.");
                    continue;
                }
                if (!byCase.TryGetValue((state.memberId, state.treatedTicks), out var treatment) ||
                    treatment.injuryId != state.injuryId || treatment.channel != state.channel)
                    throw new InvalidDataException("A treated injury does not match the saved treatment.");
            }

            foreach (var entry in treatments)
                league.PostCash(entry.Day, CashKind.Treatment, -entry.cost, entry.title);
        }

        private void CheckOriginalTreatmentLocks()
        {
            if (league.OriginalManager is not { } source || openDay.Ticks > source.day)
                return;
            if (openDay.Ticks < source.day)
                throw new InvalidDataException("Player conditions predate the original manager's handover.");
            foreach (var member in league.AllPlayerMembers)
                if (league.OriginalTreatment(member.Id) is { } inherited &&
                    (!players.TryGetValue(member.Id, out var state) || state.treatedTicks != inherited.treatedTicks))
                    throw new InvalidDataException("Missing original treatment on the handover day.");
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        internal long PlayerTreatmentFee(Member player, DateTime day) =>
            config.Contracts.PlayerValueForFans(player.Draft, Endorsements.Fans(player, day)) / 24;
    }
}
