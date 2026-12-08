using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;
using Totals = ESportsClub.Club.LegacyOpeningMobaResult.TeamTotals;

namespace ESportsClub.Editor
{
    internal static class LegacyMobaReferenceSettlement
    {
        private const string TraceVariable = "ES2027_ORIGINAL_LEAGUE_TRACE";

        [Serializable]
        private sealed class Fixture
        {
            public string date;
            public int seed, bestOf;
            public bool isFriendly;
            public Side[] sides;
        }

        [Serializable]
        private sealed class Side
        {
            public int side, teamId;
            public int[] teamInstructions;
            public Player[] starters;
        }

        [Serializable]
        private sealed class Player
        {
            public int memberId, position, heroId, selectedSkillIndex, selectedSkillEffectId, activeSkillEffectId, heroMastery;
            public float[] matchAbilities;
            public float recallHealthFraction;
        }

        private readonly struct Frame
        {
            internal readonly int Tick, Side, Score;
            internal readonly Totals Totals;
            internal readonly float NexusHealth;

            internal Frame(string row)
            {
                string[] cells = row.Split(',');
                if (cells.Length != 7)
                    throw new InvalidDataException("Unexpected original league trace row.");
                CultureInfo culture = CultureInfo.InvariantCulture;
                Tick = int.Parse(cells[0], culture);
                Side = int.Parse(cells[1], culture);
                Totals = new Totals(int.Parse(cells[2], culture), int.Parse(cells[3], culture), int.Parse(cells[4], culture));
                Score = int.Parse(cells[5], culture);
                NexusHealth = float.Parse(cells[6], culture);
            }
        }

        internal static (LegacyMobaMatchClock Clock, Totals Blue, Totals Red)? Read(LegacyOpeningMobaMatchInput input)
        {
            string trace = Environment.GetEnvironmentVariable(TraceVariable);
            if (string.IsNullOrWhiteSpace(trace))
                return null;

            string baseline = Path.Combine(Application.dataPath, "../Migration/OriginalBo1/Baseline/League-2017-02-03");
            using (var hash = SHA256.Create())
            using (var file = File.OpenRead(trace))
            {
                string actual = BitConverter.ToString(hash.ComputeHash(file)).Replace("-", "");
                string expected = File.ReadAllText(Path.Combine(baseline, "trace.sha256")).Trim();
                if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("The original league trace differs from the recorded baseline.");
            }

            Fixture snapshot = JsonUtility.FromJson<Fixture>(File.ReadAllText(Path.Combine(baseline, "match-input.json")));
            ValidateDraft(input, snapshot);
            var clock = new LegacyMobaMatchClock(false);
            string[] rows = File.ReadAllLines(trace);
            if (rows.Length < 3 || rows.Length % 2 != 1 || rows[0] != "tick,side,kills,towers,dragons,score,nexusHp")
                throw new InvalidDataException("Unexpected original league trace format.");

            bool blueNexusDestroyed = false, redNexusDestroyed = false;
            Frame blue = default, red = default;
            for (int line = 1; line < rows.Length; line += 2)
            {
                bool stepped = clock.BeginTick(blueNexusDestroyed, redNexusDestroyed, blue.Totals.Kills, red.Totals.Kills);
                blue = new Frame(rows[line]);
                red = new Frame(rows[line + 1]);
                if (blue.Tick != clock.TickCount || red.Tick != clock.TickCount || blue.Side != 0 || red.Side != 1 ||
                    stepped != (line + 2 < rows.Length))
                    throw new InvalidDataException($"The original result does not follow the terminal clock at tick {clock.TickCount}.");

                blueNexusDestroyed = blue.NexusHealth <= 0;
                redNexusDestroyed = red.NexusHealth <= 0;
            }
            if (clock.Result is not { } finish || blue.Score != (finish.WinnerSide == 0 ? 1 : 0) ||
                red.Score != (finish.WinnerSide == 1 ? 1 : 0))
                throw new InvalidDataException("The original score differs from the terminal clock.");
            return (clock, blue.Totals, red.Totals);
        }

        private static void ValidateDraft(LegacyOpeningMobaMatchInput input, Fixture snapshot)
        {
            if (input.Fixture.Date.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture) != snapshot.date ||
                input.Fixture.BestOf != snapshot.bestOf || input.Fixture.IsFriendly != snapshot.isFriendly ||
                input.Seed != snapshot.seed || snapshot.sides?.Length != 2)
                throw new InvalidDataException("The original league trace belongs to a different match.");

            foreach (var team in new[] { input.Player, input.Opponent })
            {
                Side expected = snapshot.sides[team.Index];
                if (team.Index != expected.side || team.TeamId != expected.teamId ||
                    !team.TeamInstructions.SequenceEqual(expected.teamInstructions) ||
                    team.Starters.Count != expected.starters.Length)
                    throw new InvalidDataException("The original league trace has a different team lineup.");

                for (int position = 0; position < team.Starters.Count; position++)
                {
                    var actual = team.Starters[position];
                    var player = expected.starters[position];
                    if (actual.MemberId != player.memberId || (int)actual.Lane != player.position ||
                        actual.HeroId != player.heroId || actual.SkillIndex != player.selectedSkillIndex ||
                        actual.SelectedSkillEffectId != player.selectedSkillEffectId ||
                        actual.ActiveSkillEffectId != player.activeSkillEffectId || actual.HeroSkillLevel != player.heroMastery ||
                        actual.RecallHealthFraction != player.recallHealthFraction ||
                        !actual.Abilities.SequenceEqual(player.matchAbilities))
                        throw new InvalidDataException($"The original league trace has a different starter at side {team.Index}, position {position}.");
                }
            }
        }
    }
}
