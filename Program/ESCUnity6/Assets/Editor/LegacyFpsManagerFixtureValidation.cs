using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;

namespace ESportsClub.Editor
{
    public static class LegacyFpsManagerFixtureValidation
    {
        public static void Run()
        {
            string root = Environment.GetEnvironmentVariable("ES2027_UNITY6_FPS_TRACE");
            if (!Directory.Exists(root) || Directory.EnumerateFileSystemEntries(root).Any())
                throw new InvalidOperationException("Use an empty manager fixture directory.");
            foreach (var (map, seed) in new[] { (1, 1), (2, 2), (3, 3), (4, 3), (5, 1729) })
                LegacyOpeningRegularSeasonValidation.ExportManagerFps(root, map, seed);
            Debug.Log("Manager FPS fixtures exported for all five maps.");
        }
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static void ExportManagerFps(string root, int map, int seed)
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Roster Check", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, 1729, 1729);
            league.SelectLeague(config.LeagueId);
            league.ConfirmTeam();
            var fixture = league.GetDuePlayerFixture(league.FriendlyFixtures[0].Date, _ => false);
            if (map == 4)
            {
                var market = ReadRegionalCup(league, "Recruitment");
                var choice = Activator.CreateInstance(market.GetType().GetNestedType("Choice", BindingFlags.NonPublic),
                    Internal, null, new object[] { 3, 0, 0, 0 }, null);
                Require(RegionalCupItems(InvokeRegionalCup(market, "Market", league.OpeningDate))
                    .Any(candidate => (bool)InvokeRegionalCup(market, "TrySign", candidate, league.OpeningDate, choice)),
                    "The Train comparison needs a signed reserve.");
                var reserve = (LegacyOpeningLeague.LeagueMember)RegionalCupItems(ReadRegionalCup(league, "Reserves")).Single();
                string[] roles = { "EntryFragger", "Support", "Lurker", "IGL", "Sniper" };
                int slot = Array.FindIndex(roles, role => !reserve.Draft.Positions.Contains(role));
                Require(slot >= 0 && (bool)InvokeRegionalCup(league, "TryChangeFpsLineupOn", fixture.Date, slot,
                    league.GetFpsLineups(fixture).Player[slot], reserve), "Failed to put a reserve in a secondary role.");
            }
            var (first, second) = league.GetFpsLineups(fixture);
            if (map == 5)
            {
                var skills = (IList)ReadRegionalCup(ReadRegionalCup(league, "FpsResearch"), "learnedSkills");
                var type = skills.GetType().GetGenericArguments()[0];
                for (int slot = 0; slot < first.Count; slot++)
                {
                    var skill = Activator.CreateInstance(type);
                    type.GetField("memberId").SetValue(skill, first[slot].Id);
                    type.GetField("skillId").SetValue(skill, 1 + 6 * slot);
                    type.GetField("mapId").SetValue(skill, map);
                    skills.Add(skill);
                }
            }

            var folder = Directory.CreateDirectory(Path.Combine(root, "Map" + map)).FullName;
            var knifeType = typeof(LegacyFpsMatchSimulation).Assembly.GetType("ESportsClub.Simulation.LegacyFpsKnifeRound");
            var knife = Activator.CreateInstance(knifeType, BindingFlags.Instance | BindingFlags.NonPublic, null,
                new object[] { seed }, null);
            bool requestCt = map % 2 != 0;
            bool ct = (int)ReadRegionalCup(knife, "WinnerSide") == 0 ? requestCt : (bool)ReadRegionalCup(knife, "FirstOnDefense");
            var input = (LegacyFpsMatchInput)InvokeRegionalCup(league, "CreateFpsMatchInput", fixture, first, second, seed, map, ct);
            using (var writer = new StreamWriter(Path.Combine(folder, "knife.csv")))
            {
                foreach (var kill in RegionalCupItems(ReadRegionalCup(knife, "Kills")))
                    writer.WriteLine($"{ReadRegionalCup(kill, "Side")},{ReadRegionalCup(kill, "KillerSlot")},{ReadRegionalCup(kill, "DeadSlot")}");
                writer.WriteLine(ct ? "CT" : "T");
            }

            // No player names, save data or generated identities are exported. Preserve float bits exactly.
            using (var setup = new StreamWriter(Path.Combine(folder, "roster.csv")))
            using (var applied = new StreamWriter(Path.Combine(folder, "applied.csv")))
            {
                static int Bits(float value) => BitConverter.SingleToInt32Bits(value);
                setup.WriteLine($"{seed},{map},{(requestCt ? 1 : 0)},{input.FirstForceBuyTendency},{input.SecondForceBuyTendency}");
                for (int side = 0; side < 2; side++)
                for (int slot = 0; slot < 5; slot++)
                {
                    var member = (side == 0 ? first : second)[slot];
                    var starter = (side == 0 ? input.First : input.Second)[slot];
                    var draft = member.Draft;
                    float adjustment = (float)InvokeRegionalCup(league, "TeamMoraleAdjustment", member.Id);
                    setup.WriteLine($"{side},{slot},{draft.Endurance},{Bits(adjustment)},{string.Join("|", draft.Positions)}," +
                        $"{string.Join(",", draft.Abilities.Select(Bits))},{string.Join("|", starter.SkillIds)}");
                    applied.WriteLine($"{side},{slot},{string.Join(",", starter.Abilities.Select(Bits))},{Bits(starter.OverallRating)}");
                }
                foreach (LegacyFpsTacticRating rating in (IEnumerable)ReadRegionalCup(input, "TacticRatings"))
                    setup.WriteLine($"{rating.side},{rating.tacticId},{Bits(rating.power)}");
            }
            LegacyFpsOriginalTraceValidation.Trace(input, folder);
            Debug.Log($"Exported manager FPS map={map} seed={seed} CT={ct}.");
        }
    }
}
