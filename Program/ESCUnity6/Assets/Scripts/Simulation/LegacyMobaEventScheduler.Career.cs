using System.Collections.Generic;
using Position = ESportsClub.Club.LegacyOpeningMobaMatchInput.Position;

namespace ESportsClub.Simulation
{
    public sealed partial class LegacyMobaEventScheduler
    {
        private readonly LegacyCareerPracticeMatch career;

        // MobaEventControllerCareer keeps the shared Early schedule and replaces the Middle and Late event lists.
        private void CreateCareerMiddleEvent()
        {
            var encounter = CreateEvent(LegacyMobaEventType.Combat);
            encounter.ScheduledSeconds = tick * SecondsPerTick + Range(120, 600);
            encounter.Lane = RandomLane();
            var ordinary = InferiorSide == 0 ? encounter.MutableAttackers : encounter.MutableDefenders;
            SelectPlayers(ordinary, Range(2, 3));

            var authored = InferiorSide == 0 ? encounter.MutableDefenders : encounter.MutableAttackers;
            var available = new List<Position>(AllPositions);
            if (career.PlayerSlot is { } player)
            {
                authored.Add(player);
                available.Remove(player);
            }
            int count = Range(available.Count - 3, available.Count - 2);
            while (available.Count > count)
                available.RemoveAt(Range(0, available.Count));
            authored.AddRange(available);
            pending.Add(encounter);
        }

        private void CreateCareerLateEvent()
        {
            int attacking = 1 - InferiorSide;
            var encounter = CreateEvent(LegacyMobaEventType.Combat, attacking);
            encounter.Lane = LegacyMobaLane.MidLane;
            int largest = 0;
            for (int index = 0; index < 3; index++)
            {
                var lane = (LegacyMobaLane)index;
                int count = world.GetLanePlayers(attacking, lane).Count;
                if (count > largest)
                {
                    largest = count;
                    encounter.Lane = lane;
                }
            }
            encounter.MutableAttackers.AddRange(world.GetLanePlayers(attacking, encounter.Lane));
            encounter.MutableDefenders.AddRange(world.GetLanePlayers(InferiorSide, encounter.Lane));
            pending.Add(encounter);
            ShuffleAndTime(tick * SecondsPerTick, 30, 120, 660);
        }
    }
}
