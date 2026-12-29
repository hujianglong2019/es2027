using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        // Missing in pre-version saves. Keep the original XP pool for the lifetime of that save.
        private const int ReleaseRoster = 3483620;

        [Serializable]
        private sealed class RosterData
        {
            public int build;
            public float spirit, stressLimit;
            public Team[] teams;

            [Serializable]
            internal sealed class Team
            {
                public int id, level;
                public Member[] members;

                internal Member Seat(int index, int role)
                {
                    if (level <= 0 || members is not { Length: 5 } || members[index].id != role ||
                        members[index].baseAbility is not { Length: 5 } || members[index].addAbilityPerLevel is not { Length: 5 })
                        throw new InvalidDataException($"Invalid career roster {id}, seat {index}, role {role}.");
                    return members[index];
                }
            }

            [Serializable]
            internal sealed class Member
            {
                public int id;
                public float[] baseAbility, addAbilityPerLevel;
            }
        }

        private sealed class CareerRosters
        {
            internal readonly Dictionary<int, PracticeDefinition> opponents;
            private readonly ThirdEveningPracticeTeam[] friendlies;
            internal readonly float defaultSpirit, defaultStressLimit;

            internal CareerRosters(int build)
            {
                opponents = Fixtures.Value.ToDictionary(f => f.Team.id, f => f.Team);
                friendlies = AllEveningPracticeTeams.ToArray();
                if (build == ReleaseRoster)
                {
                    var data = JsonUtility.FromJson<RosterData>(
                        Resources.Load<TextAsset>("PlayerCareer/Training/rosters_3483620").text);
                    if (data.build != build || data.teams.Length != 12 || data.spirit <= 0 || data.stressLimit <= 0)
                        throw new InvalidDataException($"Invalid career roster resource for build {build}.");
                    (defaultSpirit, defaultStressLimit) = (data.spirit, data.stressLimit);
                    var teams = data.teams.ToDictionary(t => t.id);
                    // Only the new catalog owns these mutable copies. Legacy careers may be open at the same time.
                    for (int i = 0; i < friendlies.Length; i++)
                    {
                        var team = Copy(friendlies[i]);
                        var source = teams[team.id];
                        for (int slot = 0; slot < team.members.Length; slot++)
                        {
                            var member = team.members[slot];
                            var stats = source.Seat(slot, member.id);
                            member.level = source.level;
                            member.baseAbility = stats.baseAbility;
                            member.addAbilityPerLevel = stats.addAbilityPerLevel;
                            member.spiritBase = data.spirit;
                            member.stressBase = data.stressLimit;
                            member.spiritPerLevel = member.stressPerLevel = 0;
                        }
                        friendlies[i] = team;
                    }
                    foreach (int id in new[] { MayKnockoutOpponentId, MayAcGameOpponentId, JuneIBoxOpponentId })
                    {
                        var source = teams[id];
                        var team = Copy(opponents[id]);
                        for (int slot = 0; slot < team.opponents.Length; slot++)
                        {
                            var member = team.opponents[slot];
                            var stats = source.Seat(slot, member.role);
                            member.level = source.level;
                            member.ability = stats.baseAbility.Select((value, i) =>
                                value + stats.addAbilityPerLevel[i] * (source.level - 1)).ToArray();
                            member.spirit = data.spirit;
                            member.stressLimit = data.stressLimit;
                        }
                        opponents[id] = team;
                    }
                }
                foreach (var team in friendlies)
                    opponents.Add(team.id, FriendlyDefinition(team));
            }

            private static T Copy<T>(T source) => JsonUtility.FromJson<T>(JsonUtility.ToJson(source));

            internal IReadOnlyList<ThirdEveningPracticeTeam> Available(ThirdEveningProgress phase) =>
                new ArraySegment<ThirdEveningPracticeTeam>(friendlies, 0, ThirdEveningPracticeTeams(phase).Count);
        }

        private static readonly Lazy<CareerRosters> LegacyTeams = new(() => new CareerRosters(0));
        private static readonly Lazy<CareerRosters> ReleaseTeams = new(() => new CareerRosters(ReleaseRoster));
        private static CareerRosters Rosters(int build) => build switch
        {
            0 => LegacyTeams.Value,
            ReleaseRoster => ReleaseTeams.Value,
            _ => throw new InvalidDataException($"Unknown career roster version {build}.")
        };

        private static PracticeDefinition PracticeOpponentFor(int id, int build) =>
            id == 0 || id == Practice.id ? Practice :
            id == QualifierOpponentId ? QualifierOpponent : Rosters(build).opponents[id];
    }
}
