using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEditor;
using UnityEngine;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningAgingValidation
    {
        [MenuItem("Tools/ESports Club/Validate Player Aging")]
        public static void Run() => LegacyOpeningRegularSeasonValidation.ValidatePlayerAging();
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static void ValidatePlayerAging()
        {
            var league = CreateLeague();
            var reserve = SignAgingReserve(league);
            var trainees = TrainingMembers(league).Where(member => member.Id != reserve.Id)
                .OrderBy(member => member.Draft.PlayerIdentity.BirthDate).Take(2).ToArray();
            int year = trainees.Append(reserve).Max(member => member.Draft.PlayerIdentity.BirthDate.Year) + 26;
            var training = ReadRegionalCup(league, "Training");
            var aging = ReadRegionalCup(league, "Aging");
            var january = new DateTime(year, 1, 1);
            var ambient = UnityEngine.Random.state;
            InvokeRegionalCup(training, "AdvanceThrough", january);
            Require(UnityEngine.Random.state.Equals(ambient), "Annual aging rolls must leave Unity's other random streams intact.");
            foreach (var athlete in trainees.Append(reserve))
            {
                var annualRates = AgingValues(aging, athlete.Id, "annualRates");
                int age = year - athlete.Draft.PlayerIdentity.BirthDate.Year;
                var band = age switch { 26 => (1f, 4f), 27 => (3f, 5f), 28 => (4f, 10f), _ => (5f, 14f) };
                Require(annualRates.Length == athlete.Draft.Abilities.Count &&
                    annualRates.All(rate => rate >= band.Item1 && rate <= band.Item2),
                    "January must draw one original age band rate per ability, including the terminal band.");
            }

            foreach (var trainee in trainees.Select(member => TrainingMember(league, member.Id)))
            {
                int attributes = trainee.Draft.Abilities.Count;
                float eligible = (trainee.Draft.Potential / attributes) * 0.6f + 3f;
                InvokeRegionalCup(league, "ReplaceTrainingMember", trainee, trainee.Experience,
                    Array.AsReadOnly(Enumerable.Repeat(eligible, attributes).ToArray()), trainee.Draft.Endurance);
            }

            DateTime fifteenth = new(year, 2, 15);
            Require((bool)InvokeRegionalCup(training, "TryStart", trainees[0].Id, 10101, false, fifteenth.AddDays(-7)) &&
                (bool)InvokeRegionalCup(training, "TryStart", trainees[1].Id, 10101, false, fifteenth.AddDays(-6)),
                "The original seven-day courses must finish on either side of the February reporting boundary.");
            InvokeRegionalCup(training, "AdvanceThrough", fifteenth.AddDays(-1));
            reserve = TrainingMember(league, reserve.Id);
            float threshold = (reserve.Draft.Potential / reserve.Draft.Abilities.Count) * 0.6f;
            float[] before = { threshold - 0.01f, threshold, threshold + 0.0001f, threshold + 5f, threshold + 10f };
            InvokeRegionalCup(league, "ReplaceTrainingMember", reserve, reserve.Experience, Array.AsReadOnly(before), reserve.Draft.Endurance);
            var rates = AgingValues(aging, reserve.Id, "annualRates");
            float[] expected = before.Select((ability, index) => index < 2 ? ability : ability - rates[index] / 12f).ToArray();
            Require(TrainingMember(league, reserve.Id).Draft.Abilities.SequenceEqual(before),
                "No ability is reduced on the fourteenth.");
            InvokeRegionalCup(training, "AdvanceThrough", fifteenth);
            InvokeRegionalCup(training, "AdvanceThrough", fifteenth);
            var after = TrainingMember(league, reserve.Id);
            Require(after.Draft.Abilities.SequenceEqual(expected) && after.Draft.Abilities[2] < threshold,
                "On the fifteenth, one annual-rate twelfth applies strictly above the integer potential threshold and may cross it.");
            var sameDay = CompletionOn(training, fifteenth);
            var reportAfter = (IReadOnlyList<float>)ReadRegionalCup(sameDay, "After");
            float[] liveReduction = AgingValues(aging, trainees[0].Id, "lastReduction");
            Require(((IReadOnlyList<float>)ReadRegionalCup(sameDay, "AgingReduction")).Count == 0 &&
                liveReduction.Any(amount => amount > 0f) &&
                reportAfter.Select((ability, index) => ability - liveReduction[index])
                    .SequenceEqual(TrainingMember(league, trainees[0].Id).Draft.Abilities),
                "A course ending on the fifteenth must report its pre-aging values while the live roster receives that day's loss.");

            var restored = CreateLeague();
            Require(SignAgingReserve(restored).Id == reserve.Id, "The real signing must restore the same reserve key.");
            object copiedTraining = ReadRegionalCup(restored, "Training");
            object copiedAging = ReadRegionalCup(restored, "Aging");
            RestoreAgingSnapshot(copiedTraining, InvokeRegionalCup(training, "Capture", fifteenth), fifteenth);
            RestoreAgingSnapshot(copiedAging, InvokeRegionalCup(aging, "Capture"), fifteenth);
            InvokeRegionalCup(copiedTraining, "AdvanceThrough", fifteenth);
            Require(TrainingMember(restored, reserve.Id).Draft.Abilities.SequenceEqual(expected) &&
                AgingValues(copiedAging, reserve.Id, "annualRates").SequenceEqual(rates),
                "Reloading on the fifteenth must preserve current abilities and the annual rates without double-decay.");

            DateTime sixteenth = fifteenth.AddDays(1);
            InvokeRegionalCup(training, "AdvanceThrough", sixteenth);
            InvokeRegionalCup(copiedTraining, "AdvanceThrough", sixteenth);
            foreach (var state in new[] { training, copiedTraining })
            {
                var reduction = (IReadOnlyList<float>)ReadRegionalCup(CompletionOn(state, sixteenth), "AgingReduction");
                Require(reduction.Any(amount => amount > 0f) &&
                    reduction.SequenceEqual(AgingValues(aging, trainees[1].Id, "lastReduction")),
                    "A course ending on the sixteenth must show the previous day's original reduction, including after reload.");
            }
            DateTime nextMonth = fifteenth.AddMonths(1);
            InvokeRegionalCup(training, "AdvanceThrough", nextMonth);
            InvokeRegionalCup(copiedTraining, "AdvanceThrough", nextMonth);
            Require(TrainingMember(league, reserve.Id).Draft.Abilities.SequenceEqual(TrainingMember(restored, reserve.Id).Draft.Abilities) &&
                TrainingMember(restored, reserve.Id).Draft.Abilities[2] == expected[2],
                "The same annual rates must reproduce the next month after reload and stop reducing at the threshold.");

            var oldLeague = CreateLeague();
            var oldAging = ReadRegionalCup(oldLeague, "Aging");
            InvokeRegionalCup(oldAging, "Restore", null, sixteenth);
            var oldMember = TrainingMember(oldLeague, trainees[0].Id);
            InvokeRegionalCup(oldAging, "AdvanceOn", fifteenth);
            Require(TrainingMember(oldLeague, oldMember.Id).Draft.Abilities.SequenceEqual(oldMember.Draft.Abilities),
                "An older checkpoint with no aging payload must not apply a fifteenth before the checkpoint.");
            InvokeRegionalCup(oldAging, "AdvanceOn", nextMonth);
            Require(AgingValues(oldAging, oldMember.Id, "lastReduction").Length == oldMember.Draft.Abilities.Count,
                "The first future fifteenth must activate aging for a legacy checkpoint.");

            var opening = CreateLeague();
            DateTime early = new(opening.OpeningDate.Year, 2, 15);
            InvokeRegionalCup(ReadRegionalCup(opening, "Training"), "AdvanceThrough", early);
            var (opened, openedDate) = Reload(opening, early);
            var savedAging = InvokeRegionalCup(ReadRegionalCup(opened, "Aging"), "Capture");
            Require(openedDate == early && (long)ReadRegionalCup(savedAging, "throughTicks") == early.Ticks,
                "The normal club checkpoint must carry the separate aging cursor.");
            Debug.Log($"Player aging validated: January rates, monthly boundary, paid reserve, unchanged random stream, 15th/16th reports and old/new checkpoints ({year}).");
        }

        internal static Member SignAgingReserve(LegacyOpeningLeague league)
        {
            var market = ReadRegionalCup(league, "Recruitment");
            var choiceType = market.GetType().GetNestedType("Choice", BindingFlags.NonPublic);
            var choice = Activator.CreateInstance(choiceType, BindingFlags.Instance | BindingFlags.NonPublic, null,
                new object[] { 0, 0, 0, 0 }, null);
            var candidate = RegionalCupItems(InvokeRegionalCup(market, "Market", league.OpeningDate)).First();
            Require((bool)InvokeRegionalCup(market, "TrySign", candidate, league.OpeningDate, choice),
                "The opening free-agent deal must add a real reserve for the aging test.");
            return RegionalCupItems(ReadRegionalCup(league, "Reserves")).Cast<Member>().Single();
        }

        private static float[] AgingValues(object aging, int memberId, string name)
        {
            var saved = InvokeRegionalCup(aging, "Capture");
            var entry = RegionalCupItems(ReadRegionalCup(saved, "entries")).Single(row => (int)ReadRegionalCup(row, "memberId") == memberId);
            return (float[])ReadRegionalCup(entry, name);
        }

        private static void RestoreAgingSnapshot(object target, object saved, DateTime day) =>
            InvokeRegionalCup(target, "Restore", JsonUtility.FromJson(JsonUtility.ToJson(saved), saved.GetType()), day);

        private static object CompletionOn(object training, DateTime day)
        {
            var report = RegionalCupItems(InvokeRegionalCup(training, "Visible", day))
                .Single(entry => (DateTime)ReadRegionalCup(entry, "Day") == day);
            return RegionalCupItems(ReadRegionalCup(report, "Completions")).Single();
        }
    }
}
