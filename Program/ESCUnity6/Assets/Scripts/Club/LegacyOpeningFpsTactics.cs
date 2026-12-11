using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ESportsClub.Simulation;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningFpsTactics
    {
        internal const int StartingExperience = 1000;
        private static readonly Lazy<Dictionary<int, LegacyFpsTacticOption[]>> Catalog = new(() =>
            LegacyFpsBattlefield.AvailableMaps.ToDictionary(map => map.MapId, map =>
            {
                var battlefield = new LegacyFpsBattlefield(map.MapId);
                return battlefield.GetTacticOptions(true).Take(5).Concat(battlefield.GetTacticOptions(false).Take(5)).ToArray();
            }));

        [Serializable]
        internal struct Improvement
        {
            public int mapId, tacticId;
            public float power;
        }

        [Serializable]
        internal sealed class Saved
        {
            public int[] mapExperience;
            public Improvement[] improvements;
        }

        private readonly int seed;
        private readonly int[] mapExperience = Enumerable.Repeat(StartingExperience, LegacyFpsBattlefield.AvailableMaps.Count).ToArray();
        private readonly Dictionary<(int MapId, int TacticId), float> improvements = new();

        internal LegacyOpeningFpsTactics(int seed) => this.seed = seed;

        internal static IReadOnlyList<LegacyFpsTacticOption> ForMap(int mapId) => Catalog.Value[mapId];

        internal int Experience(int mapId) => mapExperience[LegacyFpsBattlefield.GetMapDefinition(mapId).MapId - 1];

        internal float Power(int teamId, float overall, int mapId, int tacticId, bool isPlayer)
        {
            if (isPlayer && improvements.TryGetValue((mapId, tacticId), out float improved))
                return improved;
            var random = new Random(unchecked(seed * 397 ^ teamId * 7919 ^ mapId * 15401 ^ tacticId));
            return Math.Min(100f, overall * (0.5f + (float)random.NextDouble())) / 100f;
        }

        internal static int NextPointCost(float power) => ((int)(power * 100f) + 1) * 12;

        internal bool TryImprove(int teamId, float overall, int mapId, int tacticId)
        {
            if (!ForMap(mapId).Any(tactic => tactic.Id == tacticId))
                return false;
            float power = Power(teamId, overall, mapId, tacticId, isPlayer: true);
            int cost = NextPointCost(power);
            if (Experience(mapId) <= cost)
                return false;
            mapExperience[mapId - 1] -= cost;
            improvements[(mapId, tacticId)] = power + 0.01f;
            return true;
        }

        internal void AwardMapExperience(LegacyOpeningLeague.PlayerFixture fixture, int matchSeed, int mapId)
        {
            var random = new Random(unchecked(matchSeed * 397 ^ fixture.MatchId * 7919 ^ (int)fixture.Date.Ticks ^ mapId * 15401));
            mapExperience[mapId - 1] += random.Next(200, 2000);
        }

        internal Saved Capture() => new()
        {
            mapExperience = (int[])mapExperience.Clone(),
            improvements = improvements.OrderBy(entry => entry.Key).Select(entry => new Improvement
            {
                mapId = entry.Key.MapId, tacticId = entry.Key.TacticId, power = entry.Value
            }).ToArray()
        };

        internal void Restore(Saved saved)
        {
            if (saved.mapExperience?.Length != mapExperience.Length || saved.mapExperience.Any(value => value < 0))
                throw new InvalidDataException("Invalid saved FPS map experience.");
            saved.mapExperience.CopyTo(mapExperience, 0);
            foreach (var entry in saved.improvements ?? Array.Empty<Improvement>())
            {
                if (entry.mapId < 1 || entry.mapId > mapExperience.Length || !float.IsFinite(entry.power) ||
                    entry.power <= 0 || entry.power > 10000f || !ForMap(entry.mapId).Any(tactic => tactic.Id == entry.tacticId) ||
                    !improvements.TryAdd((entry.mapId, entry.tacticId), entry.power))
                    throw new InvalidDataException("Invalid saved FPS tactic rating.");
            }
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        private LegacyOpeningFpsTactics fpsTactics;
        internal LegacyOpeningFpsTactics FpsTactics => fpsTactics ??= new LegacyOpeningFpsTactics(gameSeed);
        internal LegacyOpeningFpsTactics.Saved CaptureFpsTactics() => fpsTactics?.Capture();

        internal void RestoreFpsTactics(LegacyOpeningFpsTactics.Saved saved)
        {
            if (saved == null || ((saved.mapExperience?.Length ?? 0) == 0 && (saved.improvements?.Length ?? 0) == 0))
                return;
            FpsTactics.Restore(saved);
        }

        internal float FpsTacticPower(LeagueTeam team, int mapId, int tacticId) =>
            FpsTactics.Power(team.Id, FpsOpeningRating(team), mapId, tacticId, team.Id == PlayerTeam.Id);

        internal bool ImproveFpsTactic(int mapId, int tacticId) =>
            FpsTactics.TryImprove(PlayerTeam.Id, FpsOpeningRating(PlayerTeam), mapId, tacticId);

        internal LegacyFpsTacticRating[] FpsMatchTacticRatings(PlayerFixture fixture, int mapId)
        {
            var sides = new[] { GetMatchTeam(fixture.Team1Id), GetMatchTeam(fixture.Team2Id) };
            return sides.SelectMany((team, side) => LegacyOpeningFpsTactics.ForMap(mapId)
                .Select(tactic => new LegacyFpsTacticRating(side, tactic.Id, FpsTacticPower(team, mapId, tactic.Id)))).ToArray();
        }

        private float FpsOpeningRating(LeagueTeam team)
        {
            var roster = team.Id == PlayerTeam.Id ? playerDraft : team.Members.Select(member => member.Draft);
            return roster.Average(draft => draft.GetOverallRating(RatingMagnification));
        }
    }
}
