using System;
using System.Collections.Generic;

namespace ESportsClub.Simulation
{
    public enum LegacyFpsBuyMode
    {
        Auto = 0,
        Eco = 1,
        HalfForceBuy = 2,
        ForceBuy = 3,
        FullBuy = 4
    }

    public sealed class LegacyFpsTacticOption
    {
        public int Id { get; }
        public string Name { get; }
        public bool IsDefense { get; }

        internal LegacyFpsTacticOption(int id, string name, bool isDefense)
        {
            Id = id;
            Name = name;
            IsDefense = isDefense;
        }
    }

    public sealed class LegacyFpsTacticCommand
    {
        public int Tick { get; }
        public int Round { get; }
        public int Side { get; }
        public bool IsDefense { get; }
        public int? TacticId { get; }
        public LegacyFpsBuyMode BuyMode { get; }

        public LegacyFpsTacticCommand(int tick, int round, int side, bool isDefense, int? tacticId, LegacyFpsBuyMode buyMode)
        {
            Tick = tick;
            Round = round;
            Side = side;
            IsDefense = isDefense;
            TacticId = tacticId;
            BuyMode = buyMode;
        }
    }

    public sealed partial class LegacyFpsMatchSimulation
    {
        public const int ReplayRulesVersion = 1;
        private readonly List<LegacyFpsTacticCommand> tacticCommands = new List<LegacyFpsTacticCommand>();
        private readonly LegacyFpsTacticCommand[] nextPlans = new LegacyFpsTacticCommand[2];

        // A command's tick counts completed simulation steps. Pausing the UI does not move this clock.
        public int ElapsedTicks { get; private set; }
        public IReadOnlyList<LegacyFpsTacticCommand> TacticCommands { get; }
        public bool CanSetNextRoundPlan => !winner.HasValue;
        public bool NextRoundResetsEconomy => CanSetNextRoundPlan && (stageRound == StageLength || stageRound == StageLength / 2);
        public int NextRound => CanSetNextRoundPlan ? rounds.Count + (roundEnded ? 1 : 2) : 0;

        public bool IsNextRoundDefense(int side)
        {
            ValidateSide(side);
            // Extra periods keep the last side in the previous period until their own half-time.
            int nextDefenseSide = stageRound == StageLength / 2 ? OffenseSide : defenseSide;
            return side == nextDefenseSide;
        }

        public IReadOnlyList<LegacyFpsTacticOption> GetNextRoundTactics(int side)
        {
            ValidateSide(side);
            return CanSetNextRoundPlan ? Battlefield.GetTacticOptions(IsNextRoundDefense(side))
                : Array.Empty<LegacyFpsTacticOption>();
        }

        public LegacyFpsTacticOption GetNextRoundTactic(int side)
        {
            ValidateSide(side);
            if (!CanSetNextRoundPlan)
                return null;
            bool defense = IsNextRoundDefense(side);
            int tacticId = ResolveTactic(side, defense, nextPlans[side]?.TacticId).id;
            foreach (LegacyFpsTacticOption option in Battlefield.GetTacticOptions(defense))
                if (option.Id == tacticId)
                    return option;
            throw new InvalidOperationException("The selected FPS tactic is not in the map catalog.");
        }

        public LegacyFpsTacticCommand GetPendingNextRoundPlan(int side)
        {
            ValidateSide(side);
            return CanSetNextRoundPlan ? nextPlans[side] : null;
        }

        public bool TrySetNextRoundPlan(int side, int? tacticId, LegacyFpsBuyMode buyMode = LegacyFpsBuyMode.Auto)
        {
            if (!CanSetNextRoundPlan || side < 0 || side >= teams.Length
                || buyMode < LegacyFpsBuyMode.Auto || buyMode > LegacyFpsBuyMode.FullBuy)
                return false;

            bool defense = IsNextRoundDefense(side);
            if (tacticId.HasValue && Battlefield.FindTactic(defense, tacticId.Value) == null)
                return false;

            var command = new LegacyFpsTacticCommand(ElapsedTicks, NextRound, side, defense, tacticId, buyMode);
            nextPlans[side] = command;
            tacticCommands.Add(command);
            return true;
        }

        private LegacyFpsBattlefield.Tactic ResolveTactic(int side, bool defense, int? selectedTacticId) =>
            selectedTacticId.HasValue ? Battlefield.GetTactic(defense, selectedTacticId) : tactics[side, defense ? 0 : 1];

        private LegacyFpsTacticCommand ApplyRoundPlan(int side)
        {
            LegacyFpsTacticCommand command = nextPlans[side];
            if (command == null)
                return null;

            nextPlans[side] = null;
            events.Add(new LegacyFpsMatchEvent(LegacyFpsMatchEventKind.TacticApplied, side, -1, -1, -1, plan: command));
            return command;
        }

        private void ValidateSide(int side)
        {
            if (side < 0 || side >= teams.Length)
                throw new ArgumentOutOfRangeException(nameof(side), side, "Unknown FPS team side.");
        }
    }
}
