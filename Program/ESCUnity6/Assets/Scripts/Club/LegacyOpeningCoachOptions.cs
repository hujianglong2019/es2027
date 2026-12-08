using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using XLua;
using static ESportsClub.Club.LegacyOpeningConfig;

namespace ESportsClub.Club
{
    public static class LegacyOpeningCoachOptions
    {
        public sealed class TrainingPlan
        {
            public readonly int Id, NameLevel, MinAge, MaxAge, Days, EnduranceCost, ExperienceCost;
            public readonly string NamePosition, NameType, NameBuffer, Icon;
            public readonly IReadOnlyList<string> Positions;
            public readonly IReadOnlyList<int> MainFocus;
            public readonly IReadOnlyList<float> Effects, Factors;
            public readonly float AgeEffect;

            internal TrainingPlan(int id, LuaTable row)
            {
                string context = $"CfgTraining[{id}]";
                Id = Integer(row, "id", context);
                NamePosition = RequiredText(row, "name_position", context);
                NameType = RequiredText(row, "name_type", context);
                NameBuffer = row.Get<string>("name_buffer") ??
                    throw new InvalidDataException($"{context}.name_buffer is missing.");
                NameLevel = Integer(row, "name_level", context);
                Icon = RequiredText(row, "icon", context);
                int[] age = Range(row, "age", context);
                (MinAge, MaxAge) = (age[0], age[1]);
                Days = Integer(row, "days", context);
                EnduranceCost = Integer(row, "enduranceCost", context);
                ExperienceCost = Integer(row, "expCost", context);
                AgeEffect = (float)Number(row, "ageEffect", context);
                Factors = Array.AsReadOnly(Enumerable.Range(1, 5)
                    .Select(index => (float)Number(row, $"a{index}", context)).ToArray());
                Positions = Array.AsReadOnly(Strings(row, "position", context));
                MainFocus = Array.AsReadOnly(Integers(row, "mainFocus", context));
                using var effects = Table(row, "effects", context);
                Effects = Array.AsReadOnly(Enumerable.Range(1, effects.Length)
                    .Select(i => Rating(effects, i, $"{context}.effects")).ToArray());
                if (Id != id || NameLevel < 1 || Days < 1 || EnduranceCost < 0 || ExperienceCost < 0 ||
                    Positions.Count == 0 || Positions.Any(string.IsNullOrEmpty) ||
                    MainFocus.Count == 0 || MainFocus.Count > Effects.Count ||
                    MainFocus.Any(ability => ability < 1 || ability > 5) || MainFocus.Distinct().Count() != MainFocus.Count)
                    throw new InvalidDataException($"{context} has invalid opening MOBA training data.");
            }
        }

        public enum ActivityType { None, Normal, Emotion, Morale }

        public sealed class TeamActivity
        {
            public readonly int Id, MinMembers, MaxMembers, Days, Cost;
            public readonly float Effect, Risk;
            public readonly string NameKey, DescriptionKey, Icon;
            public readonly ActivityType Type;
            public readonly IReadOnlyList<int> Scope;

            internal TeamActivity(int id, LuaTable row)
            {
                string context = $"CfgTeamBuilding[{id}]";
                Id = Integer(row, "id", context);
                NameKey = RequiredText(row, "name", context);
                DescriptionKey = RequiredText(row, "description", context);
                Icon = RequiredText(row, "icon", context);
                string type = RequiredText(row, "type", context);
                if (!Enum.IsDefined(typeof(ActivityType), type) || !Enum.TryParse(type, out Type) || Type == ActivityType.None)
                    throw new InvalidDataException($"{context} has unknown activity type '{type}'.");
                Scope = Array.AsReadOnly(Integers(row, "scope", context));
                int[] members = Range(row, "memberCount", context);
                (MinMembers, MaxMembers) = (members[0], members[1]);
                Days = Integer(row, "time", context);
                Cost = Integer(row, "cost", context);
                Effect = Rating(row, "effect", context);
                Risk = Rating(row, "risk", context);
                if (Id != id || MinMembers < 1 || Days < 1 || Cost < 0 || Scope.Count == 0 ||
                    Scope.Any(relation => relation < -2 || relation > 2) || Scope.Distinct().Count() != Scope.Count)
                    throw new InvalidDataException($"{context} has invalid opening team activity data.");
            }
        }

        internal sealed class Catalog
        {
            internal readonly IReadOnlyDictionary<int, TrainingPlan> Training;
            internal readonly IReadOnlyDictionary<int, TeamActivity> Activities;

            internal Catalog(LuaTable trainingRows, LuaTable staffScope, IEnumerable<int> planIds, IEnumerable<int> activityIds)
            {
                Training = planIds.Distinct().ToDictionary(id => id, id =>
                {
                    using var row = Table(trainingRows, id, "CfgTraining");
                    return new TrainingPlan(id, row);
                });
                using var activities = Table(staffScope, "CfgTeamBuilding", "CfgStaff.lua");
                Activities = activityIds.Distinct().ToDictionary(id => id, id =>
                {
                    using var row = Table(activities, id, "CfgTeamBuilding");
                    return new TeamActivity(id, row);
                });
            }
        }

        private static string RequiredText(LuaTable row, string key, string context)
        {
            string text = row.Get<string>(key);
            return !string.IsNullOrEmpty(text) ? text : throw new InvalidDataException($"{context}.{key} is missing.");
        }

        private static float Rating(LuaTable row, object key, string context)
        {
            double rating = Number(row, key, context);
            return rating is >= 0 and <= 5 ? (float)rating :
                throw new InvalidDataException($"{context}[{key}] has a rating outside the original five-point scale.");
        }
    }
}
