using System;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        // The dialogue is shared with the noon room. Keep the evening calendar and its ladder
        // baseline until the last line, including when the game is closed on the result screen.
        private const string RoomPrefix = "calendar:noon:rest-";
        internal bool InEveningDorm => !string.IsNullOrEmpty(current.calendar.eveningRoom);
        private bool AtEveningDorm => CanVisitEveningOutings && current.freeTimeScene == 5 &&
            !InNpcDialogue && !InOuting && !PendingResearch.HasValue;
        internal StoryNode RoomNode => InEveningDorm
            ? CalendarBedroomNodes.Value.Single(node => node.id == RoomPrefix + current.calendar.eveningRoom)
            : Node;
        internal NoonRest RoomReceipt => InEveningDorm
            ? current.calendar.eveningRests?.LastOrDefault() ?? default : LastNoonRest;

        private static bool ValidEveningDorm(Checkpoint save)
        {
            var calendar = save.calendar;
            int first = FirstPlayableEvening(save);
            string step = calendar.eveningRoom;
            if (!string.IsNullOrEmpty(step) &&
                (step is not ("asleep" or "computer-game" or "computer-news" or "computer-movies" or
                    "computer-relaxed" or "stress" or "time") ||
                 save.node is not ("evening3:free" or FriendlyCloseNode) || save.freeTimeScene != 5 ||
                 calendar.dayOffset < first || calendar.dayOffset >= FinalDay || IsOfficialDay(calendar.dayOffset) ||
                 !string.IsNullOrEmpty(calendar.npcDialogue.line) || save.ladder.attempt.hero != 0 ||
                 save.abilityAllocation.pending != AllocationSource.None || save.research.pendingReceipt > 0))
                return false;

            int day = first - 1, games = 0;
            foreach (var rest in calendar.eveningRests ?? Array.Empty<NoonRest>())
            {
                if (rest.day <= day || rest.day > calendar.dayOffset || rest.day >= FinalDay ||
                    IsOfficialDay(rest.day) || rest.priorLadderGames < games || rest.kind != MealKind.None ||
                    rest.dorm is not (DormActivity.Nap or DormActivity.Computer) ||
                    (rest.day == calendar.dayOffset
                        ? rest.priorLadderGames != (save.ladder.history?.Length ?? 0)
                        : rest.priorLadderGames > calendar.ladderBaseline) ||
                    (rest.dorm == DormActivity.Computer
                        ? rest.trait is < 0 or >= 5 || rest.gain is < 0 or > 3
                        : rest.trait != 0 || rest.gain != 0))
                    return false;
                day = rest.day;
                games = rest.priorLadderGames;
            }
            return (day >= first && day == calendar.dayOffset) == (step is "stress" or "time");
        }

        private bool AdvanceEveningDorm()
        {
            var next = current;
            if (next.calendar.eveningRoom == "time")
            {
                next.calendar.eveningRoom = null;
                return AdvanceCalendarDay(next);
            }

            string destination = RoomNode.next.Single();
            if (destination == RoomPrefix + "stress")
            {
                var history = next.calendar.eveningRests ?? Array.Empty<NoonRest>();
                var kind = next.calendar.eveningRoom == "asleep" ? DormActivity.Nap : DormActivity.Computer;
                next.calendar.eveningRests = history.Append(DormReceipt(next, kind, LadderHistory.Count)).ToArray();
            }
            next.calendar.eveningRoom = destination.Substring(RoomPrefix.Length);
            Commit(next, next.node);
            return true;
        }

        private static NoonRest DormReceipt(Checkpoint save, DormActivity dorm, int games)
        {
            var rest = new NoonRest { day = save.calendar.dayOffset, priorLadderGames = games, dorm = dorm };
            if (dorm == DormActivity.Computer)
            {
                // DT_PlayerComputer uses the local addSocialP (3) and five equal bands.
                rest.trait = UnityEngine.Random.Range(0, 100) / 20;
                rest.gain = Mathf.Clamp(TraitLimit - TraitValue(save, rest.trait), 0, 3);
            }
            return rest;
        }
    }
}
