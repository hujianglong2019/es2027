using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        // DT_MMP_Root and DT_Barkeeper. Saved results are independent of later
        // changes to popularity, stress and the order in which saves are loaded.
        internal const int VotePrize = 3000, BarPrice = 250, BarStressRelief = 90;
        internal static int VoteThreshold(int month) => month switch
        {
            4 => 2000, 5 => 5000, 6 => 10000, _ => int.MaxValue
        };

        [Serializable]
        internal struct CityBallot
        {
            public int month, registered, resolved, fans, roll;
            public bool Won => resolved > 0 && fans >= VoteThreshold(month) && roll is >= 1 and <= 35;
        }

        [Serializable]
        internal struct BarVisit
        {
            public int day, attribute, gain, ladderBefore;
        }

        private static CityBallot[] Ballots(Checkpoint save) => save.calendar.ballots ?? Array.Empty<CityBallot>();
        private static BarVisit[] BarVisits(Checkpoint save) => save.calendar.barVisits ?? Array.Empty<BarVisit>();
        private static int CityCash(Checkpoint save) =>
            VotePrize * Ballots(save).Count(ballot => ballot.Won) - BarPrice * BarVisits(save).Length;
        private static int BarTrait(Checkpoint save, int trait, int lastDay) =>
            BarVisits(save).Where(item => item.day <= lastDay && item.attribute == trait).Sum(item => item.gain);
        private static bool ImportedBallot(Checkpoint save, int month) => HasImportedBaseline(save) &&
            month is >= 4 and <= 6 && (save.imported.ballotMask & (1 << (month - 4))) != 0;
        internal CityBallot CurrentBallot => Ballots(current).FirstOrDefault(entry => entry.month == Date.Month);
        internal bool RegisteredForVote => CurrentBallot.registered > 0 || ImportedBallot(current, Date.Month);
        // Goods_MMP_P_01..03 are non-usable bag items. Keep unredeemed slips from earlier
        // months. Resolved draws remain in the ledger for replay, even after consuming the item.
        internal const int BallotMonthCount = 3;
        internal int[] BallotSlipMonths => Enumerable.Range(4, BallotMonthCount).Where(month =>
        {
            var entry = Ballots(current).FirstOrDefault(item => item.month == month);
            return entry.resolved == 0 && (entry.registered > 0 || ImportedBallot(current, month));
        }).ToArray();

        private bool AtArena => IsNoonFreeTime && !InNpcDialogue && Date.Month is >= 4 and <= 6;
        internal bool TryRegisterForVote()
        {
            if (!AtArena || RegisteredForVote || Date.Day >= 28)
                return false;
            var next = current;
            next.calendar.ballots = Ballots(current).Append(new CityBallot
            {
                month = Date.Month, registered = CareerDayOffset
            }).ToArray();
            Commit(next, "calendar:evening:transition");
            return true;
        }

        internal bool TryCheckVoteResult()
        {
            if (!AtArena || !RegisteredForVote || Date.Day < 28 || CurrentBallot.resolved != 0)
                return false;
            var before = Random.state;
            try
            {
                var entry = CurrentBallot;
                entry.month = Date.Month;
                entry.resolved = CareerDayOffset;
                entry.fans = CareerFans;
                if (entry.fans >= VoteThreshold(entry.month))
                    entry.roll = Random.Range(1, 101);
                var next = current;
                next.calendar.ballots = Ballots(current).Where(item => item.month != entry.month).Append(entry).ToArray();
                Commit(next, Node.id);
                return true;
            }
            catch
            {
                Random.state = before;
                throw;
            }
        }

        internal BarVisit LastBarVisit => BarVisits(current).LastOrDefault();
        internal bool TryOrderBarSpecial()
        {
            // The shipped question tests 100, but the quoted and deducted price is 250.
            if (!CanVisitEveningOutings || InNpcDialogue || Money < BarPrice ||
                BarVisits(current).Length != 0 && LastBarVisit.day >= CareerDayOffset)
                return false;
            var before = Random.state;
            try
            {
                int trait = Random.Range(0, 100) / 20;
                var entry = new BarVisit
                {
                    day = CareerDayOffset, attribute = trait, ladderBefore = LadderHistory.Count,
                    // The dialogue reads addValueA (3) from its local blackboard.
                    gain = Mathf.Clamp(TraitLimit - TraitValue(current, trait), 0, 3)
                };
                var next = current;
                next.calendar.barVisits = BarVisits(current).Append(entry).ToArray();
                return AdvanceCalendarDay(next);
            }
            catch
            {
                Random.state = before;
                throw;
            }
        }

        // A noon import can use that lunch. An evening import cannot backdate a visit.
        private static int FirstPlayableNoon(Checkpoint save)
        {
            int day = ImportDay(save);
            return day > 0 && save.imported.startAtNoon ? day : day + 1;
        }

        private static bool ValidCityActivity(Checkpoint save)
        {
            int imported = ImportDay(save);
            int mask = save.imported?.ballotMask ?? 0;
            if (mask != 0 && (!HasImportedBaseline(save) || mask < 0 || mask >= 1 << (Original.Starts.AddDays(imported + 2).Month - 3)))
                return false;
            int firstNoon = FirstPlayableNoon(save);
            var months = new HashSet<int>();
            foreach (var entry in Ballots(save))
            {
                if (entry.month is < 4 or > 6 || !months.Add(entry.month) ||
                    entry.registered < 0 || entry.registered > save.calendar.dayOffset ||
                    (entry.registered == 0) != ImportedBallot(save, entry.month))
                    return false;
                if (entry.registered > 0)
                {
                    var date = Original.Starts.AddDays(entry.registered + 2);
                    if (entry.registered < firstNoon || date.Month != entry.month || date.Day >= 28)
                        return false;
                }
                if (entry.resolved == 0)
                {
                    if (entry.registered == 0 || entry.roll != 0 || entry.fans != 0)
                        return false;
                    continue;
                }
                if (entry.resolved < firstNoon || entry.resolved <= entry.registered ||
                    entry.resolved > save.calendar.dayOffset ||
                    entry.fans < 0 || (entry.fans < VoteThreshold(entry.month) ? entry.roll != 0 : entry.roll is < 1 or > 100))
                    return false;
                var result = Original.Starts.AddDays(entry.resolved + 2);
                if (result.Month != entry.month || result.Day < 28)
                    return false;
            }
            int last = imported - 1;
            foreach (var drink in BarVisits(save))
            {
                if (drink.day <= last || drink.day < FirstPlayableEvening(save) || drink.day >= save.calendar.dayOffset ||
                    drink.attribute is < 0 or >= 5 || drink.gain is < 0 or > 3 ||
                    drink.ladderBefore < 0 || drink.ladderBefore > (save.ladder.history?.Length ?? 0))
                    return false;
                last = drink.day;
            }
            return true;
        }
    }
}
