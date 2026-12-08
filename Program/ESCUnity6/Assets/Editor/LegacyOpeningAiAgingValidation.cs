using System;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEditor;
using UnityEngine;
using Team = ESportsClub.Club.LegacyOpeningLeague.LeagueTeam;
using Fixture = ESportsClub.Club.LegacyRegularSchedule.Fixture;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningAiAgingValidation
    {
        [MenuItem("Tools/ESports Club/Validate AI Aging")]
        public static void Run() => LegacyOpeningRegularSeasonValidation.ValidateAiAging();
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static void ValidateAiAging()
        {
            var league = CreateLeague();
            var teams = league.Teams.Where(team => team.ClubId != int.MaxValue).ToArray();
            var first = teams.First(team => team.Members.Take(5).Any(member => member.Draft.Abilities
                .Any(ability => ability > (member.Draft.Potential / member.Draft.Abilities.Count) * 0.6f)));
            var second = teams.First(team => team.Id != first.Id);
            int year = first.Members.Take(5).Max(member => member.Draft.PlayerIdentity.BirthDate.Year) + 28;
            var cutoff = new DateTime(year, 2, 14);
            var fifteenth = cutoff.AddDays(1);
            var sixteenth = cutoff.AddDays(2);
            var original = first.Members.SelectMany(member => member.Draft.Abilities).ToArray();

            InvokeRegionalCup(league, "RestoreAiAging", 0L, cutoff);
            long activation = (long)InvokeRegionalCup(league, "CaptureAiAgingStart");
            Require(activation == fifteenth.Ticks && Project(first, cutoff) == first && Project(first, fifteenth) == first,
                "An old career keeps all ratings before conversion and the original ordering on its first fifteenth.");
            var ambient = UnityEngine.Random.state;
            var projected = Project(first, sixteenth);
            Require(projected != first && UnityEngine.Random.state.Equals(ambient) &&
                projected.Id == first.Id && projected.Members.Select(member => member.Id).SequenceEqual(first.Members.Select(member => member.Id)),
                "AI aging is a deterministic fixture-time projection with immutable team and player identities.");
            Require(first.Members.SelectMany(member => member.Draft.Abilities).SequenceEqual(original) &&
                Project(first, fifteenth) == first && Project(first, sixteenth).Members.SequenceEqual(projected.Members),
                "Projection must leave the shared roster, older fixtures and repeated calls unchanged.");

            var restored = CreateLeague();
            InvokeRegionalCup(restored, "RestoreAiAging", activation, sixteenth);
            var reloadedTeam = restored.Teams.Single(team => team.Id == first.Id);
            var reloadedProjection = (Team)InvokeRegionalCup(restored, "GetAiAgedTeam", reloadedTeam, sixteenth);
            Require(reloadedProjection.Members.SelectMany(member => member.Draft.Abilities)
                .SequenceEqual(projected.Members.SelectMany(member => member.Draft.Abilities)),
                "Persisting the activation date must reproduce the same projected ratings without saving derived team copies.");

            const int seed = 38467;
            const int seasonId = 2017000231;
            float firstStrength = Strength(projected);
            float secondStrength = Strength(Project(second, sixteenth));
            bool changedOdds = false;
            for (int matchId = 0; matchId < 1024; matchId++)
            {
                var expectedRandomState = UnityEngine.Random.state;
                UnityEngine.Random.InitState(unchecked((seed * 397 ^ seasonId ^ (matchId + 1)) & int.MaxValue));
                int expected = UnityEngine.Random.Range(0f, firstStrength + secondStrength) < firstStrength ? 0 : 1;
                UnityEngine.Random.state = expectedRandomState;
                var actual = Simulate(matchId, sixteenth);
                Require(actual.WinnerSide == expected && UnityEngine.Random.state.Equals(expectedRandomState),
                    "The shared AI simulator must draw the winner from the projected strength with the original fixture RNG.");
                var before = Simulate(matchId, fifteenth);
                if (before.WinnerSide != actual.WinnerSide)
                {
                    Require(before.Team1Players.SequenceEqual(actual.Team1Players) && before.Team2Players.SequenceEqual(actual.Team2Players),
                        "The strength change may affect the winner without moving the isolated player-stat stream.");
                    changedOdds = true;
                    break;
                }
            }
            Require(changedOdds, "The selected original rosters must exhibit a different result for a deterministic AI roll after aging.");

            var opening = CreateLeague();
            DateTime checkpoint = new(opening.OpeningDate.Year, 2, 3);
            opening.AdvanceAiMatchesThrough(checkpoint);
            var (newFormat, loaded) = Reload(opening, checkpoint);
            Require(loaded == checkpoint && (long)InvokeRegionalCup(newFormat, "CaptureAiAgingStart") == opening.OpeningDate.Ticks,
                "A new career checkpoint must preserve its original aging activation.");
            object oldSave = InvokeRegionalCup(opening, "CaptureCheckpoint", checkpoint);
            oldSave.GetType().GetField("aiAgingStartsOnTicks").SetValue(oldSave, 0L);
            object reopened = JsonUtility.FromJson(JsonUtility.ToJson(oldSave), oldSave.GetType());
            var (oldFormat, _) = ((LegacyOpeningLeague, DateTime))InvokeRegionalCup(reopened, "Restore");
            Require((long)InvokeRegionalCup(oldFormat, "CaptureAiAgingStart") == checkpoint.AddDays(1).Ticks &&
                opening.GetAiFixturesOn(checkpoint).All(fixture => oldFormat.GetAiResult(fixture)?.WinnerSide == opening.GetAiResult(fixture)?.WinnerSide),
                "Loading the legacy shape must protect already settled fixtures and start aging prospectively.");

            Debug.Log("AI aging validated: preserved legacy results, fifteenth ordering, deterministic ratings and fixture outcomes, immutable rosters and persisted conversion date.");

            Team Project(Team team, DateTime day) => (Team)InvokeRegionalCup(league, "GetAiAgedTeam", team, day);

            LegacyOpeningAiMatchResult Simulate(int matchId, DateTime day)
            {
                var fixture = (Fixture)Activator.CreateInstance(typeof(Fixture), BindingFlags.Instance | BindingFlags.NonPublic,
                    null, new object[] { seasonId, matchId, 0, 0, 1, first.OriginalSlotClubId, second.OriginalSlotClubId, 1, day.AddHours(11) }, null);
                return (LegacyOpeningAiMatchResult)InvokeRegionalCup(league, "SimulateAiMatch", fixture, first, second);
            }
        }

        private static float Strength(Team team)
        {
            float ability = 0f;
            foreach (var member in team.Members.Take(5))
            {
                float total = 0f;
                foreach (float attribute in member.Draft.Abilities)
                    total += attribute;
                ability += total;
            }
            float squared = ability * ability;
            return squared * squared;
        }
    }
}
