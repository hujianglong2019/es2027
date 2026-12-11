using System;
using System.Collections.Generic;
using System.Linq;

namespace ESportsClub.Simulation
{
    [Serializable]
    public struct LegacyFpsTacticRating
    {
        public int side, tacticId;
        public float power;

        public LegacyFpsTacticRating(int side, int tacticId, float power) =>
            (this.side, this.tacticId, this.power) = (side, tacticId, power);

        internal static IReadOnlyList<LegacyFpsTacticRating> Copy(IReadOnlyList<LegacyFpsTacticRating> ratings)
        {
            if (ratings == null || ratings.Count == 0)
                return Array.Empty<LegacyFpsTacticRating>();
            if (ratings.Count > 20 || ratings.Any(entry => entry.side is not (0 or 1) || entry.tacticId < 0 ||
                !float.IsFinite(entry.power) || entry.power < 0 || entry.power > 10000f) ||
                ratings.Select(entry => (entry.side, entry.tacticId)).Distinct().Count() != ratings.Count)
                throw new ArgumentException("Invalid starting FPS tactic ratings.", nameof(ratings));
            return Array.AsReadOnly(ratings.ToArray());
        }
    }

    public sealed partial class LegacyFpsMatchSimulation
    {
        private readonly Dictionary<int, float>[] currentTacticPowers = { new(), new() };
        private readonly float?[] roundTacticPower = new float?[2];

        private void InitializeTacticPower(LegacyFpsMatchInput input)
        {
            foreach (var entry in input.TacticRatings)
            {
                if (Battlefield.FindTactic(entry.tacticId >= 10000, entry.tacticId) == null)
                    throw new ArgumentException("The FPS tactic rating is for a different map.", nameof(input));
                currentTacticPowers[entry.side].Add(entry.tacticId, entry.power);
            }
        }

        public float? GetCurrentTacticPower(int side, int tacticId)
        {
            ValidateSide(side);
            return currentTacticPowers[side].TryGetValue(tacticId, out float value) ? value : null;
        }

        private LegacyFpsBattlefield.Tactic PreferredTactic(int side, bool defense)
        {
            LegacyFpsBattlefield.Tactic best = null;
            float bestPower = -1f;
            foreach (var option in Battlefield.GetTacticOptions(defense))
            {
                if (currentTacticPowers[side].TryGetValue(option.Id, out float value) && value > bestPower)
                {
                    bestPower = value;
                    best = Battlefield.GetTactic(defense, option.Id);
                }
            }
            return best;
        }

        private void UseTacticPower(int side, int tacticId)
        {
            if (currentTacticPowers[side].TryGetValue(tacticId, out float value))
            {
                roundTacticPower[side] = value;
                currentTacticPowers[side][tacticId] -= value * 0.2f;
                return;
            }
            roundTacticPower[side] = currentTacticPowers[side].Count == 0 ? null : 0f;
        }
    }
}
