using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using static ESportsClub.Club.LegacyOriginalRecords;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOriginalManager
    {
        [Serializable]
        internal sealed class Understanding
        {
            public int target, amount;
        }

        [Serializable]
        internal sealed class Development
        {
            public float physical, mental, morale;
            public int physicalInjury, mentalInjury, course, courseDays, courseCoach;
            public long courseStarted;
            public float courseEffect;
            public float[] courseBefore;
            public int potentialLevel, potentialState, potentialCount;
            public long potentialStarted;
            public bool potentialHasProgress;
            public bool physicalWarning, mentalWarning, treated;
            public float[] week, month, year;
            public Understanding[] understanding;
        }

        private static Understanding[] ReadUnderstanding(Row member, Skill[] skills)
        {
            // Before the dictionary existed the game inferred amounts from skills. Once recorded,
            // an omitted key means zero even for a skill the player already knows.
            if (!member.Has("_understandExp") || member.Value("_understandExp") == null)
                return Array.Empty<Understanding>();
            string[] roles = { "", "Fighters", "Master", "Assassin", "Tank", "Shooter", "Support" };
            var values = new Dictionary<int, int>();
            foreach (var pair in member.Pairs("_understandExp", 2048))
            {
                string key = pair.Text("key", 64);
                int role = Array.IndexOf(roles, key);
                int target = role > 0 ? -role :
                    int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out int hero) && hero > 0
                        ? hero : throw Invalid("hero understanding target");
                int amount = pair.Integer("value");
                if (amount < 0 || !values.TryAdd(target, Math.Min(1000, amount)))
                    throw Invalid("hero understanding");
            }
            foreach (var skill in skills)
            {
                int key = skill.hero > 0 ? skill.hero : -skill.character;
                if (key != 0)
                    values.TryAdd(key, 0);
            }
            return values.OrderBy(pair => pair.Key)
                .Select(pair => new Understanding { target = pair.Key, amount = pair.Value }).ToArray();
        }

        private static void ReadPotential(Player player, Row challenge)
        {
            var state = player.development;
            int level = challenge.Integer("level"), status = challenge.Integer("state");
            if (level < 0 || level > player.targets.Length || status is < 0 or > 4 ||
                status is 1 or 2 or 4 && (level >= player.targets.Length || level >= player.potentialClaims.Length))
                throw Invalid("player potential stage");
            state.potentialLevel = level;
            state.potentialState = status;
            if (status is not (2 or 4))
                return;
            if (challenge.Integer("claimID") != player.potentialClaims[level])
                throw Invalid("player potential claim");
            state.potentialStarted = Date(challenge, "time").Date.Ticks;
            var progress = challenge.List("claimParam", 16);
            if (progress.Length != 0)
            {
                if (progress[0] is not float count || !float.IsFinite(count) || count < 0f || count > 1000000f || count != (int)count)
                    throw Invalid("player potential progress");
                state.potentialCount = (int)count;
                state.potentialHasProgress = true;
            }
        }

        private static void ReadCourse(Development state, Row plan)
        {
            if (plan?.Value("_trainingPlan") is not { } item)
                return;
            if (item is not Row course)
                throw Invalid("player training plan");
            state.course = course.Integer("id");
            // Finishing or stopping clears the id, but leaves the last course's other fields behind.
            if (state.course == 0)
                return;
            state.courseStarted = Date(course, "startTime").Date.Ticks;
            state.courseDays = course.Integer("days");
            state.courseCoach = course.Integer("coach");
            state.courseEffect = course.Has("effect") ? course.Real("effect") : 0f;
            var before = Ratings(plan, "_trainPlanData");
            if (state.course < 0 || state.courseDays <= 0 || state.courseCoach < 0 ||
                state.courseEffect is < 0f or > 2f || before.Length is not (5 or 12) || before.Any(v => v < 0f))
                throw Invalid("active player training");
            state.courseBefore = before.Take(5).ToArray();
        }

        private static bool ReadTreatment(Row member, Row manager, Row plan)
        {
            if (member.Value("beTreated") is not true)
                return false;
            // EMTeamMemberInjury and EMTrainingManager.GetTraningData use 100 and half
            // intensity on both axes. A missing plan is created with these defaults.
            if (member.Real("recoverValue") != 100f || manager.Integer("_recoverLevel") != 1 ||
                plan != null && (plan.Real("_physiologicalRecoveryIntensity") != .5f ||
                                 plan.Real("_psychologicalRecoveryIntensity") != .5f))
                throw Invalid("unsupported original injury recovery");
            return true;
        }

        private void ReadDevelopment(Row game, IReadOnlyDictionary<int, Row> members)
        {
            var manager = game.Child("_trainingManager", "EMTrainingManager");
            var plans = Entries(manager, "_trainingPlanData", 1024)
                .ToDictionary(entry => entry.Integer("_memberId"));
            foreach (var player in squad)
            {
                var member = members[player.id];
                plans.TryGetValue(player.id, out var plan);
                float[] Benchmark(string field)
                {
                    var values = plan == null || !plan.Has(field) ? Array.Empty<float>() : Ratings(plan, field);
                    if (values.Length == 0)
                        values = player.abilities;
                    if (values.Length is not (5 or 12))
                        throw Invalid("training comparison");
                    return values.Take(5).ToArray();
                }

                player.development = new Development
                {
                    mental = member.Real("mentalFitness"), physical = member.Real("bodyFitness"),
                    mentalWarning = member.Real("lastMental") > 0, physicalWarning = member.Real("lastPhysical") > 0,
                    mentalInjury = member.Integer("mentalInjuredId"), physicalInjury = member.Integer("bodyInjuredId"),
                    treated = ReadTreatment(member, manager, plan), morale = member.Real("_moraleBase"),
                    week = Benchmark("_latestWeekData"), month = Benchmark("_latestMonthData"),
                    year = Benchmark("_latestYearData"),
                    understanding = ReadUnderstanding(member, player.skills)
                };
                ReadCourse(player.development, plan);
                if (member.Has("_upgradeData") && member.Value("_upgradeData") is Row challenge)
                    ReadPotential(player, challenge);
            }
        }
    }
}
