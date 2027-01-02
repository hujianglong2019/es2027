using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        [Serializable]
        private sealed class ThirdNoonDefinition
        {
            public StoryNode[] story;
        }

        private static ThirdNoonDefinition thirdNoon;

        internal static IReadOnlyList<StoryNode> ThirdNoonNodes => (thirdNoon ??=
            JsonUtility.FromJson<ThirdNoonDefinition>(Resources.Load<TextAsset>("PlayerCareer/Training/third_noon").text)).story;

        // Retain earlier receipts and the introductory bedroom at their recorded value.
        internal const float BedroomStressRelief = 20f;
        internal const float BedRelief = 30f, ComputerRelief = 10f;
        internal enum DormActivity { Legacy, Nap, Computer }


        [Serializable]
        internal struct NoonRest
        {
            public int day, priorLadderGames;
            public MealKind kind;
            public DormActivity dorm;
            public int trait, gain;
            public float Relief => dorm switch
            {
                DormActivity.Nap => BedRelief,
                DormActivity.Computer => ComputerRelief,
                _ => BedroomStressRelief
            };
        }

        private static bool IsCalendarBedroom(string id) => id == "calendar:noon:room" ||
            id.StartsWith("calendar:noon:rest-", StringComparison.Ordinal);

        // Keep the original room, bed prompt and result. The tutorial alone unlocks the evening.
        private static readonly Lazy<StoryNode[]> CalendarBedroomNodes = new(() => ThirdNoonNodes
            .Where(node => node.action is "Bedroom" or "BedroomDialogue" or "BedroomRestEffect")
            .Select(node => new StoryNode
            {
                id = node.id.Replace("noon3:", "calendar:noon:"), action = node.action, actor = node.actor,
                choices = node.choices, text = node.text,
                next = node.next.Select(id => id == "evening3:transition" ? "calendar:evening:transition" :
                    id.Replace("noon3:", "calendar:noon:")).ToArray()
            }).ToArray());

        private static bool ValidNoonRests(Checkpoint save)
        {
            var calendar = save.calendar;
            int previousDay = 0, games = 0;
            MealKind kind = MealKind.None;
            foreach (var rest in calendar.noonRests ?? Array.Empty<NoonRest>())
            {
                if (rest.kind is < MealKind.None or > MealKind.Noodles || rest.day <= previousDay || rest.day > calendar.dayOffset || IsOfficialDay(rest.day) ||
                    rest.priorLadderGames < games || rest.priorLadderGames > calendar.ladderBaseline ||
                    rest.dorm is < DormActivity.Legacy or > DormActivity.Computer ||
                    rest.kind != MealKind.None && rest.dorm != DormActivity.Legacy ||
                    (rest.dorm == DormActivity.Computer
                        ? rest.trait is < 0 or >= 5 || rest.gain is < 0 or > 3
                        : rest.trait != 0 || rest.gain != 0))
                    return false;
                previousDay = rest.day;
                games = rest.priorLadderGames;
                kind = rest.kind;
            }
            bool today = previousDay > 0 && previousDay == calendar.dayOffset;
            if (IsMealReceipt(save.node))
                return today && kind != MealKind.None && games == calendar.ladderBaseline &&
                    save.node.StartsWith(MealReceipt(kind), StringComparison.Ordinal);
            if (save.node is "calendar:noon:rest-stress" or "calendar:noon:rest-time")
                return today && kind == MealKind.None && games == calendar.ladderBaseline;
            if (!today)
                return true;
            return games == calendar.ladderBaseline && (save.node is "calendar:evening:transition" or "evening3:free" ||
                CalendarEveningState(save.node) || IsEveningPracticeNode(save.node) ||
                save.node.StartsWith("may:ladder:", StringComparison.Ordinal) ||
                save.node.StartsWith("may:june:ladder:", StringComparison.Ordinal));
        }

        internal bool TryBeginDormActivity(bool computer)
        {
            if (AtEveningDorm)
            {
                var next = current;
                next.calendar.eveningRoom = computer ? "computer-game" : "asleep";
                Commit(next, current.node);
                return true;
            }
            if (!IsNoonFreeTime || InNpcDialogue)
                return false;
            Commit(current, computer ? "calendar:noon:rest-computer-game" : "calendar:noon:rest-asleep");
            return true;
        }

        internal NoonRest LastNoonRest => current.calendar.noonRests?.LastOrDefault() ?? default;

        private static int ComputerTrait(Checkpoint save, int attribute, int lastDay) =>
            (save.calendar.noonRests ?? Array.Empty<NoonRest>())
                .Concat(save.calendar.eveningRests ?? Array.Empty<NoonRest>())
                .Where(rest => rest.dorm == DormActivity.Computer && rest.day <= lastDay && rest.trait == attribute)
                .Sum(rest => rest.gain);

        private static void RecordNoonRest(ref Checkpoint next, MealKind kind = MealKind.None,
            DormActivity dorm = DormActivity.Legacy)
        {
            var records = next.calendar.noonRests ?? Array.Empty<NoonRest>();
            if (records.Length != 0 && records[^1].day >= next.calendar.dayOffset)
                throw new InvalidOperationException("A noon rest was already recorded for this date.");
            var rest = DormReceipt(next, dorm, next.calendar.ladderBaseline);
            rest.kind = kind;
            next.calendar.noonRests = records.Append(rest).ToArray();
        }

        // The release role manager defines 90 + 0 per level for all five player roles.
        internal static float PlayerStressLimit => QualifierSquad.playerStressLimit;
        internal float StressLimit => StressLimitFor(current);
        internal float SpiritLimit => (HasImportedBaseline(current) ? ImportedPlayer(current, 0).spiritLimit :
            QualifierSquad.playerSpirit) + NpcRewardTotal(current, 81);
        private static float StressLimitFor(Checkpoint save, int throughDay = int.MaxValue) =>
            (HasImportedBaseline(save) ? ImportedPlayer(save, 0).stressLimit : PlayerStressLimit) +
            NpcRewardTotal(save, 71, throughDay);

        internal float Stress => !IsThirdDay(Node.id) ? 0f : EveningUnlockedAt(Node.id) || IsThirdEvening(Node.id)
            ? ThirdEveningBaseStress(current) + LadderAccumulatedStress
            : Mathf.Max(0f, OpeningPracticeResult.playerStress -
                (Node.id is "noon3:rest-stress" or "noon3:rest-time" ? BedroomStressRelief : 0f));

        internal float RestStressRelief
        {
            get
            {
                if (Node.id == "noon3:rest-stress")
                    return Mathf.Min(OpeningPracticeResult.playerStress, BedroomStressRelief);
                bool hotPot = ActiveMeal?.kind == MealKind.HotPot;
                var rests = InEveningDorm ? current.calendar.eveningRests : current.calendar.noonRests;
                if ((!hotPot && RoomNode.id != "calendar:noon:rest-stress") || rests is not { Length: > 0 })
                    return 0f;
                // Reconstruct the pre-rest value even when loading directly into the result.
                var before = current;
                var prior = rests.Take(rests.Length - 1).ToArray();
                if (InEveningDorm)
                    before.calendar.eveningRests = prior;
                else
                    before.calendar.noonRests = prior;
                float limit = hotPot ? HotPotStressRelief : rests[^1].Relief;
                return Mathf.Clamp(ThirdEveningBaseStress(before) + LadderAccumulatedStress - Stress, 0f, limit);
            }
        }

        private static float ThirdEveningBaseStress(Checkpoint save)
        {
            // The battle started with all preceding ladder stress. Its actual ending stress
            // replaces that portion; only later ladder settlements add new stress.
            if (save.may.june.lg.seed != 0)
                return save.may.june.lg.result.playerStress - save.may.june.lg.priorLadderGames * LadderStressCost;
            if (save.may.june.ibox.seed != 0 && (save.eveningPractice.receipts is not { Length: > 0 } afterIBox || afterIBox[^1].dayOffset <= JuneIBoxDay))
                return ApplyPostMatchStoryStress(save, save.may.june.ibox.result.playerStress -
                    save.may.june.ibox.priorLadderGames * LadderStressCost, JuneIBoxDay);
            if (save.may.acGame.seed != 0 && (save.eveningPractice.receipts is not { Length: > 0 } afterAcGame || afterAcGame[^1].dayOffset <= MayAcGameDay))
                return ApplyPostMatchStoryStress(save, save.may.acGame.result.playerStress - save.may.acGame.priorLadderGames * LadderStressCost, MayAcGameDay);
            if (save.may.knockout.seed != 0 &&
                (save.eveningPractice.receipts is not { Length: > 0 } later || later[^1].dayOffset <= MayKnockoutDay))
                return ApplyPostMatchStoryStress(save,
                    save.may.knockout.result.playerStress - save.may.knockout.priorLadderGames * LadderStressCost, MayKnockoutDay);
            if (save.april.preliminary.seed != 0 &&
                (save.eveningPractice.receipts is not { Length: > 0 } all || all[^1].dayOffset <= AprilPrelimDay))
                return ApplyPostMatchStoryStress(save,
                    save.april.preliminary.result.playerStress - save.april.preliminary.priorLadderGames * LadderStressCost, AprilPrelimDay);
            if (save.eveningPractice.receipts is { Length: > 0 } receipts &&
                (save.qualifier.seed == 0 || receipts[^1].dayOffset > QualifierDayOffset))
            {
                var latest = receipts[^1];
                return ApplyPostMatchStoryStress(save, latest.result.playerStress - latest.priorLadderGames * LadderStressCost,
                    latest.dayOffset);
            }
            if (save.qualifier.seed != 0)
                return ApplyPostMatchStoryStress(save, save.qualifier.result.playerStress - save.qualifier.priorLadderGames * LadderStressCost,
                    QualifierDayOffset);
            var opening = IsFollowUpMatchNode(save.node) ? save.eveningPractice.openingResult : save.practiceResult;
            if (HasImportedBaseline(save))
                return ApplyPostMatchStoryStress(save, ImportedPlayer(save, 0).stress, ImportDay(save), save.imported.startAtNoon);
            return ApplyPostMatchStoryStress(save, Mathf.Max(0f, opening.playerStress - BedroomStressRelief), 0);
        }

        private static float ApplyPostMatchStoryStress(Checkpoint save, float stress, int matchDay, bool importedAtNoon = false)
        {
            // A night's team meal follows any friendly on the same date; midday relief precedes it.
            // A noon import, unlike the result of a friendly, still precedes today's lunch.
            int firstNoon = importedAtNoon ? matchDay : matchDay + 1;
            var noon = (save.calendar.noonRests ?? Array.Empty<NoonRest>()).Where(rest => rest.day >= firstNoon)
                .Select(rest => (rest.day, Phase: 1, Ladder: rest.priorLadderGames, Relief: rest.kind switch
                {
                    MealKind.HotPot => HotPotStressRelief,
                    MealKind.None => rest.Relief,
                    _ => 0f
                }));
            var night = PlayerOutingStressChanges(save).Where(dinner => dinner.day >= matchDay)
                .Select(dinner => (dinner.day, Phase: 4, Ladder: dinner.ladderBefore, Relief: -dinner.amount));
            var gifts = FoodGiftsAfter(save, 0, matchDay).Select(gift => (gift.day,
                Phase: gift.moment switch { FoodMoment.Noon => 0, FoodMoment.EveningBeforeMatch => 2, _ => 3 },
                Ladder: gift.ladderBefore, Relief: -FoodFor(gift.id).stress)).Where(gift => gift.Relief != 0f);
            var morning = ShopUses(save).Where(use => use.day > matchDay)
                .Select(use => (use.day, Phase: -1, Ladder: 0, Relief: -(float)TrainingPlanFor(use.plan).stress))
                .Where(entry => entry.Relief != 0f);
            var drinks = BarVisits(save).Where(item => item.day >= matchDay)
                .Select(item => (item.day, Phase: 5, Ladder: item.ladderBefore, Relief: (float)BarStressRelief));
            var quizzes = Quizzes(save).Where(round => round.day > matchDay && round.Stress > 0)
                .Select(round => (round.day, Phase: 1, Ladder: round.ladderBefore, Relief: -(float)round.Stress));
            // Returning to the dorm ends the day after that evening's matches, outings and drinks.
            var bedroom = (save.calendar.eveningRests ?? Array.Empty<NoonRest>()).Where(rest => rest.day >= matchDay)
                .Select(rest => (rest.day, Phase: 6, Ladder: rest.priorLadderGames, rest.Relief));
            var changes = morning.Concat(noon).Concat(quizzes).Concat(night).Concat(gifts).Concat(drinks).Concat(bedroom);
            foreach (var rest in changes.OrderBy(rest => rest.day).ThenBy(rest => rest.Phase))
            {
                stress = StoryStressThrough(save, stress, matchDay, rest.day);
                int ladder = rest.Ladder * LadderStressCost;
                stress = Mathf.Clamp(stress + ladder - rest.Relief, 0, StressLimitFor(save, rest.day)) - ladder;
                matchDay = rest.day;
            }
            return StoryStressThrough(save, stress, matchDay, save.calendar.dayOffset);
        }

        private static float StoryStressThrough(Checkpoint save, float stress, int matchDay, int end)
        {
            if (matchDay < InterviewDayOffset && InterviewDayOffset <= end)
                stress = ApplyInterviewStress(save, InterviewDayOffset, stress);
            if (matchDay < AprilLiveDay && AprilLiveDay <= end)
                stress = ApplyStreamStress(save, stress);
            if (matchDay < MayInterviewDay && MayInterviewDay <= end)
                stress = ApplyInterviewStress(save, MayInterviewDay, stress);
            if (matchDay < MaySecondInterviewDay && MaySecondInterviewDay <= end)
                stress = ApplyInterviewStress(save, MaySecondInterviewDay, stress);
            if (matchDay < MayStreamDay && MayStreamDay <= end)
                stress = ApplyMayStreamStress(save, stress);
            if (matchDay < JuneInterviewDay && JuneInterviewDay <= end)
                stress = ApplyInterviewStress(save, JuneInterviewDay, stress);
            if (matchDay < FinalInterviewDay && FinalInterviewDay <= end)
                stress = ApplyInterviewStress(save, FinalInterviewDay, stress);
            return matchDay < JuneStreamDay && JuneStreamDay <= end
                ? ApplyStreamStress(save.may.june.stream, stress, StressLimitFor(save, JuneStreamDay)) : stress;
        }

        internal bool UseRoomExit()
        {
            if (Node.action != "Bedroom")
                return false;
            Commit(current, Node.next[1]);
            return true;
        }

        internal static bool IsThirdNoon(string node) => node.StartsWith("noon3:", StringComparison.Ordinal);
    }
}
