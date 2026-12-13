using System;
using System.Linq;
using ESportsClub.Club;
using UnityEditor;
using UnityEngine;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningFacilityEffectsValidation
    {
        [MenuItem("Tools/ESports Club/Validate Recovery and Dining Room Effects")]
        public static void Run() => LegacyOpeningRegularSeasonValidation.ValidateRecoveryAndDiningRoom();
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static void ValidateRecoveryAndDiningRoom()
        {
            var league = CreateLeague();
            DateTime built = new DateTime(2017, 3, 15);
            BuildTreatmentFacility(league, built);
            var construction = ReadRegionalCup(league, "Construction");
            var (bedChance, _) = ((float, float))InvokeRegionalCup(construction, "RoomBonusOn", "BedRoom", built);
            var (healthChance, _) = ((float, float))InvokeRegionalCup(construction, "RoomBonusOn", "HealthCenter", built);
            Require(bedChance == .08f && healthChance == .1f, "Constructed rooms must expose their original dated level effects.");

            var viewHost = new GameObject("Facility Effects View Probe", typeof(RectTransform));
            try
            {
                var viewType = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningFacilityView", true);
                var view = Activator.CreateInstance(viewType, Internal, null, new object[]
                {
                    viewHost.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),
                    (Action)(() => { }), (Action<string>)(_ => { }), (Action)(() => { })
                }, null);
                InvokeRegionalCup(view, "Show", league, built);
                var display = viewHost.GetComponentsInChildren<UnityEngine.UI.Text>().Select(label => label.text).ToArray();
                Require(display.Any(text => text.Contains("8% 概率积累")) &&
                    display.Any(text => text.Contains("10% 概率多恢复")) &&
                    display.Any(text => text.Contains("概率增加") && text.Contains("点士气")) &&
                    display.Any(text => text.Contains("允许") && text.Contains("项代言")) &&
                    display.Any(text => text.Contains("调解保护")),
                    "The facility management panel must show the applied recovery, dining, endorsement and entertainment effects.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(viewHost);
            }

            var training = ReadRegionalCup(league, "Training");
            var roll = training.GetType().GetMethod("FacilityRoll", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            int seed = (int)DialogueField(training, "gameSeed");
            var member = RetirementLineup(league)[0];
            float Roll(int salt, DateTime day) => (float)roll.Invoke(null, new object[] { seed, member.Id, salt, day, day });
            DateTime[] dates = Enumerable.Range(0, 200).Select(offset => built.AddDays(offset)).ToArray();
            var bedDays = dates.Where(day => Roll(-1, day) <= bedChance && Roll(-2, day) > healthChance).Take(2).ToArray();
            DateTime healthDay = dates.First(day => day > bedDays[^1] && Roll(-2, day) <= healthChance && Roll(-1, day) > bedChance);
            InvokeRegionalCup(league, "ReplaceTrainingMember", member, member.Experience, member.Draft.Abilities, 0);
            member = RetirementLineup(league)[0];
            Require((int)InvokeRegionalCup(training, "RecoverEndurance", member, bedDays[0]) == 1,
                "The first original bed bonus stores one point and applies only baseline recovery.");
            (league, _) = Reload(league, bedDays[0]);
            training = ReadRegionalCup(league, "Training");
            member = RetirementLineup(league)[0];
            Require(member.Draft.Endurance == 0 &&
                (int)InvokeRegionalCup(training, "RecoverEndurance", member, bedDays[^1]) == 2 &&
                (int)InvokeRegionalCup(training, "RecoverEndurance", member, healthDay) == 2,
                "The second bed bonus uses the persisted credit and the health room adds one point at low endurance.");

            var fixture = league.GetNextPlayerFixture(built, _ => false);
            Require(fixture != null, "The test requires a real upcoming fixture with a dining room.");
            var relations = ReadRegionalCup(league, "TeamRelations");
            var lineup = RetirementLineup(league);
            var ratings = lineup.Select((starter, index) => (starter.Id, Rating: (float)(5 - index))).ToArray();
            float[] baseline = lineup.Select(starter => (float)InvokeRegionalCup(relations, "GetMoraleAdjustment", starter.Id)).ToArray();
            InvokeRegionalCup(relations, "RecordMatchMorale", fixture, true, ratings);
            float[] gains = lineup.Select((starter, index) =>
                (float)InvokeRegionalCup(relations, "GetMoraleAdjustment", starter.Id) - baseline[index]).ToArray();
            Require(gains.All(gain => gain is >= 1f and <= 2.5f),
                "The winning lineup must gain original base morale plus the dining-room roll.");
            InvokeRegionalCup(relations, "RecordMatchMorale", fixture, false, ratings);
            float[] effects = lineup.Select((starter, index) =>
                (float)InvokeRegionalCup(relations, "GetMoraleAdjustment", starter.Id) - baseline[index]).ToArray();
            Require(effects.Zip(gains, (next, previous) => Math.Abs(next - previous)).Take(2).All(delta => delta < .0001f) &&
                effects.Zip(gains, (next, previous) => next - previous).Skip(2).All(delta => Math.Abs(delta + 1f) < .0001f),
                "Only the three lowest distinct ratings lose morale on defeat.");
            Debug.Log("Recovery and dining effects validated: original level chances, accumulated bed bonus, low endurance recovery and result morale.");
        }
    }
}
