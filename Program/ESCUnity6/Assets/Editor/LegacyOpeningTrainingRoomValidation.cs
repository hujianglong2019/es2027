using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Club;
using UnityEditor;
using UnityEngine;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningTrainingRoomValidation
    {
        [MenuItem("Tools/ESports Club/Validate Training Room Completion Bonus")]
        public static void Run() => LegacyOpeningRegularSeasonValidation.ValidateTrainingRoomBonus();
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static void ValidateTrainingRoomBonus()
        {
            var probe = CreateLeague();
            var day = probe.OpeningDate;
            var member = TrainingMembers(probe)[0];
            const int plan = 10101;
            DateTime end = day.AddDays(7);
            object construction = ReadRegionalCup(probe, "Construction");
            float[] chances = { 0.10f, 0.15f, 0.15f, 0.20f, 0.20f };
            float[] gains = { 0.20f, 0.20f, 0.30f, 0.30f, 0.40f };
            for (int index = 0; index < chances.Length; index++)
            {
                var effect = InvokeRegionalCup(construction, "GetTrainingEffect", index + 1);
                Require((float)ReadRegionalCup(effect, "Chance") == chances[index] &&
                    (float)ReadRegionalCup(effect, "Growth") == gains[index],
                    $"Training room tier {index + 1} must match CfgTrainingRoom.");
            }

            int upgradeSeed = TrainingRoomSeed(probe, member.Id, plan, day, end, 0.10f, 0.15f);
            var unchanged = CreateTrainingRoomLeague(upgradeSeed);
            var upgraded = CreateTrainingRoomLeague(upgradeSeed);
            int id = TrainingMembers(upgraded)[0].Id;
            Require(id == member.Id, "Training room source comparison must exercise the same stable player ID.");
            object work = ReadRegionalCup(upgraded, "Construction");
            long balance = upgraded.Balance;
            Require((int)InvokeRegionalCup(work, "GetLevel", "TrainingRoom") == 1 &&
                (bool)InvokeRegionalCup(work, "TryOrder", "TrainingRoom", day) &&
                upgraded.Balance == balance - 8192,
                "The opening training room is tier one and a real seven-day tier-two upgrade costs 8,192.");
            Require((int)InvokeRegionalCup(work, "ExpectedTrainingRoomLevel", end.AddDays(-1)) == 1 &&
                (int)InvokeRegionalCup(work, "ExpectedTrainingRoomLevel", end) == 2,
                "Only a room due by graduation can affect the forecast.");
            foreach (var league in new[] { upgraded, unchanged })
            {
                SetTrainingRoomAbilities(league, id, 10f);
                StartTrainingCourse(league, id, plan, day);
            }

            var beforeCompletion = end.AddDays(-1);
            AdvanceTrainingRoomDay(upgraded, beforeCompletion);
            AdvanceTrainingRoomDay(unchanged, beforeCompletion);
            float[] trained = TrainingMember(upgraded, id).Draft.Abilities.ToArray();
            Require((int)InvokeRegionalCup(work, "GetLevel", "TrainingRoom") == 1 &&
                EffectChance(work, beforeCompletion) == 0.10f && trained.SequenceEqual(TrainingMember(unchanged, id).Draft.Abilities),
                "A pending upgrade must leave the current tier and all regular daily practice unchanged.");
            (var resumed, _) = Reload(upgraded, beforeCompletion);
            Require(resumed.Balance == upgraded.Balance,
                "Replaying the unfinished upgrade in a complete career checkpoint must debit it only once.");
            AdvanceTrainingRoomDay(upgraded, end);
            AdvanceTrainingRoomDay(unchanged, end);
            AdvanceTrainingRoomDay(resumed, end);
            Require((int)InvokeRegionalCup(work, "GetLevel", "TrainingRoom") == 2 &&
                EffectChance(work, beforeCompletion) == 0.10f && EffectChance(work, end) == 0.15f,
                "The completed tier comes into force on its real build date.");

            object completion = TrainingRoomCompletion(upgraded, end);
            float[] before = TrainingRoomValues(completion, "Before");
            float[] bonus = TrainingRoomValues(completion, "FacilityBonus");
            float[] after = TrainingRoomValues(completion, "After");
            Require(bonus.Any(value => value > 0f) &&
                bonus.Zip(trained.Zip(before, (current, original) => (current - original) * 0.20f),
                    (actual, expected) => Math.Abs(actual - expected) < 0.00001f).All(match => match) &&
                TrainingRoomValues(TrainingRoomCompletion(unchanged, end), "FacilityBonus").All(value => value == 0f) &&
                trained.SequenceEqual(TrainingMember(unchanged, id).Draft.Abilities),
                "The same roll must miss at tier one and earn twenty percent of actual growth after installing tier two.");
            Require(bonus.SequenceEqual(TrainingRoomValues(TrainingRoomCompletion(resumed, end), "FacilityBonus")) &&
                after.SequenceEqual(TrainingMember(resumed, id).Draft.Abilities),
                "Reload before completion must award the identical bonus.");

            (var completed, _) = Reload(resumed, end);
            AdvanceTrainingRoomDay(completed, end);
            Require(after.SequenceEqual(TrainingMember(completed, id).Draft.Abilities) &&
                bonus.SequenceEqual(TrainingRoomValues(TrainingRoomCompletion(completed, end), "FacilityBonus")),
                "Reload after completion must retain the separate bonus and give it only once.");
            VerifyLegacyTrainingRoomReport(completed, end, after, id);
            VerifyTrainingHistory(upgradeSeed, id, plan, day, end, bonus, after);
            VerifyTrainingRoomPotential(probe, member.Id, plan, day, end);
            Debug.Log("Training room validated: all original tiers, actual upgrade, bonus rolls, potential cap and before/after career checkpoints.");
        }

        private static void VerifyTrainingHistory(int seed, int id, int plan, DateTime day, DateTime end,
            float[] bonus, float[] after)
        {
            var league = CreateTrainingRoomLeague(seed);
            const LegacyOpeningSettings.EmailType mail = LegacyOpeningSettings.EmailType.PlayerTrainingResult;
            league.Settings.SetEmailEnabled(mail, false);
            Require((bool)InvokeRegionalCup(ReadRegionalCup(league, "Construction"), "TryOrder", "TrainingRoom", day),
                "Order the same room with training mail disabled.");
            SetTrainingRoomAbilities(league, id, 10f);
            StartTrainingCourse(league, id, plan, day);
            AdvanceTrainingRoomDay(league, end.AddDays(-1));
            (league, _) = Reload(league, end.AddDays(-1));
            AdvanceTrainingRoomDay(league, end);
            (league, _) = Reload(league, end);
            AdvanceTrainingRoomDay(league, end);
            object training = ReadRegionalCup(league, "Training");
            object[] History(DateTime date) => RegionalCupItems(InvokeRegionalCup(training, "RecentResults", id, date));
            var report = History(end).Single();
            var result = RegionalCupItems(ReadRegionalCup(report, "Completions")).Single();
            Require(!league.Settings.IsEmailEnabled(mail) && !(bool)ReadRegionalCup(training, "HasPending") &&
                (int)ReadRegionalCup(training, "UnreadCount") == 0 &&
                RegionalCupItems(InvokeRegionalCup(training, "Visible", end)).Length == 0 &&
                !(bool)InvokeRegionalCup(training, "TryAcknowledge", report) &&
                TrainingRoomValues(result, "FacilityBonus").SequenceEqual(bonus) &&
                TrainingRoomValues(result, "After").SequenceEqual(after) &&
                TrainingMember(league, id).Draft.Abilities.SequenceEqual(after) &&
                History(end.AddDays(-1)).Length == 0 && History(end.AddDays(30)).Length == 1 &&
                History(end.AddDays(31)).Length == 0,
                "A muted result survives reload without a mail, second award or future/expired entry.");
            league.Settings.SetEmailEnabled(mail, true);
            var paid = TrainingMember(league, id);
            StartTrainingCourse(league, id, plan, end);
            Require(!(bool)InvokeRegionalCup(training, "TryStart", id, plan, false, end),
                "Double submission cannot charge the repeat course twice.");
            (league, _) = Reload(league, end);
            training = ReadRegionalCup(league, "Training");
            var current = TrainingMember(league, id);
            Require(current.Experience == paid.Experience - 2 && current.Draft.Endurance == paid.Draft.Endurance - 4 &&
                current.Draft.Abilities.SequenceEqual(after) && History(end).Length == 1 &&
                RegionalCupItems(InvokeRegionalCup(training, "Visible", end)).Length == 0,
                "Re-enabling mail must not deliver old results or debit the reopened course again.");
            DateTime second = end.AddDays(7);
            AdvanceTrainingRoomDay(league, second);
            AdvanceTrainingRoomDay(league, second);
            Require(History(second).Select(item => (DateTime)ReadRegionalCup(item, "Day")).SequenceEqual(new[] { second, end }) &&
                RegionalCupItems(InvokeRegionalCup(training, "Visible", second)).Single() == History(second)[0] &&
                (int)ReadRegionalCup(training, "UnreadCount") == 1 && (bool)ReadRegionalCup(training, "HasPending"),
                "Both results must be browsable newest first with only the second course requiring acknowledgement.");
        }

        private static void VerifyTrainingRoomPotential(LegacyOpeningLeague probe, int id, int plan, DateTime day, DateTime end)
        {
            int seed = TrainingRoomSeed(probe, id, plan, day, end, 0f, 0.10f);
            var almostFull = CreateTrainingRoomLeague(seed);
            var alreadyFull = CreateTrainingRoomLeague(seed);
            foreach (var league in new[] { almostFull, alreadyFull })
            {
                SetTrainingRoomAbilities(league, id, 10f);
                StartTrainingCourse(league, id, plan, day);
                AdvanceTrainingRoomDay(league, end.AddDays(-1));
                int potential = TrainingMember(league, id).Draft.Potential;
                SetTrainingRoomAbilities(league, id, (potential + (league == almostFull ? -1f : 1f)) / 5f);
                AdvanceTrainingRoomDay(league, end);
            }
            var bonus = TrainingRoomValues(TrainingRoomCompletion(almostFull, end), "FacilityBonus");
            var capped = TrainingRoomValues(TrainingRoomCompletion(alreadyFull, end), "FacilityBonus");
            Require(bonus[0] > 1f && bonus.Skip(1).All(value => value == 0f) && capped.All(value => value == 0f),
                "A winning roll checks live potential before each original ability; the first addition can cross it.");
        }

        private static void VerifyLegacyTrainingRoomReport(LegacyOpeningLeague league, DateTime day, float[] after, int id)
        {
            object checkpoint = InvokeRegionalCup(league, "CaptureCheckpoint", day);
            object training = checkpoint.GetType().GetField("training").GetValue(checkpoint);
            var reports = (Array)training.GetType().GetField("reports").GetValue(training);
            object mail = reports.GetValue(0);
            var completions = (Array)mail.GetType().GetField("completions").GetValue(mail);
            object completion = completions.GetValue(0);
            completion.GetType().GetField("facilityBonus").SetValue(completion, null);
            completions.SetValue(completion, 0);
            var decoded = JsonUtility.FromJson(JsonUtility.ToJson(checkpoint), checkpoint.GetType());
            var (old, _) = ((LegacyOpeningLeague, DateTime))InvokeRegionalCup(decoded, "Restore");
            Require(after.SequenceEqual(TrainingMember(old, id).Draft.Abilities) &&
                TrainingRoomValues(TrainingRoomCompletion(old, day), "FacilityBonus").All(value => value == 0f),
                "Older training reports retain their settled attributes without fabricating an itemized bonus.");
        }

        private static LegacyOpeningLeague CreateTrainingRoomLeague(int seed)
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("Training Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, identity, gameSeed: seed, unitySeed: 38467);
            league.SelectLeague(config.LeagueId);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            league.ConfirmTeam();
            return league;
        }

        private static int TrainingRoomSeed(LegacyOpeningLeague probe, int memberId, int plan, DateTime start, DateTime end,
            float minimum, float maximum)
        {
            var type = ReadRegionalCup(probe, "Training").GetType();
            var roll = type.GetMethod("FacilityRoll", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            return Enumerable.Range(1, 1000).First(seed =>
            {
                float result = (float)roll.Invoke(null, new object[] { seed, memberId, plan, start, end });
                return result > minimum && result <= maximum &&
                    start.Year - TrainingMember(CreateTrainingRoomLeague(seed), memberId).Draft.PlayerIdentity.BirthDate.Year <= 25;
            });
        }

        private static void StartTrainingCourse(LegacyOpeningLeague league, int member, int plan, DateTime day) =>
            Require((bool)InvokeRegionalCup(ReadRegionalCup(league, "Training"), "TryStart", member, plan, false, day),
                "The opening training course must start normally.");

        private static void AdvanceTrainingRoomDay(LegacyOpeningLeague league, DateTime day)
        {
            InvokeRegionalCup(ReadRegionalCup(league, "Construction"), "AdvanceThrough", day);
            InvokeRegionalCup(ReadRegionalCup(league, "Training"), "AdvanceThrough", day);
        }

        private static object TrainingRoomCompletion(LegacyOpeningLeague league, DateTime day) =>
            RegionalCupItems(ReadRegionalCup(
                RegionalCupItems(InvokeRegionalCup(ReadRegionalCup(league, "Training"), "Visible", day)).Single(),
                "Completions")).Single();

        private static float[] TrainingRoomValues(object completion, string field) =>
            ((IReadOnlyList<float>)ReadRegionalCup(completion, field)).ToArray();

        private static float EffectChance(object construction, DateTime day) =>
            (float)ReadRegionalCup(InvokeRegionalCup(construction, "GetTrainingEffectOn", day), "Chance");

        private static void SetTrainingRoomAbilities(LegacyOpeningLeague league, int id, float value)
        {
            Member current = TrainingMember(league, id);
            InvokeRegionalCup(league, "ReplaceTrainingMember", current, current.Experience,
                Array.AsReadOnly(Enumerable.Repeat(value, 5).ToArray()), current.Draft.Endurance);
        }
    }
}
