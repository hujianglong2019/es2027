using System;
using System.Collections.Generic;
using System.Linq;

namespace ESportsClub.Simulation
{
    public enum LegacyFpsBuyMode
    {
        Auto = 0,
        Eco = 1,
        HalfForceBuy = 2,
        ForceBuy = 3,
        FullBuy = 4,
        Custom = 5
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
        public IReadOnlyList<LegacyFpsEquipmentOrder> Equipment { get; }

        public LegacyFpsTacticCommand(int tick, int round, int side, bool isDefense, int? tacticId, LegacyFpsBuyMode buyMode,
            IReadOnlyList<LegacyFpsEquipmentOrder> equipment = null)
        {
            Tick = tick;
            Round = round;
            Side = side;
            IsDefense = isDefense;
            TacticId = tacticId;
            BuyMode = buyMode;
            Equipment = equipment == null ? null : Array.AsReadOnly(equipment.ToArray());
        }
    }

    public sealed partial class LegacyFpsMatchSimulation
    {
        private readonly List<LegacyFpsTacticCommand> tacticCommands = new List<LegacyFpsTacticCommand>();
        private readonly LegacyFpsTacticCommand[] nextPlans = new LegacyFpsTacticCommand[2];
        private readonly LegacyFpsTacticCommand[] openingPlans = new LegacyFpsTacticCommand[2];
        private readonly int[] openingTactics = new int[2];

        // A command's tick counts completed simulation steps. Pausing the UI does not move this clock.
        public int ElapsedTicks { get; private set; }
        internal int CurrentFirstTeamTacticId { get; private set; }
        public IReadOnlyList<LegacyFpsTacticCommand> TacticCommands { get; }
        public bool CanSetNextRoundPlan => !winner.HasValue;
        public bool CanSetOpeningRoundPlan => ElapsedTicks == 0;
        public bool NextRoundResetsEconomy => CanSetNextRoundPlan && (stageRound == StageLength || stageRound == StageLength / 2);
        public int NextRound => CanSetNextRoundPlan ? rounds.Count + (roundEnded ? 1 : 2) : 0;

        public bool IsNextRoundDefense(int side)
        {
            ValidateSide(side);
            // Extra periods keep the last side in the previous period until their own half-time.
            int nextDefenseSide = stageRound == StageLength / 2 ? OffenseSide : defenseSide;
            return side == nextDefenseSide;
        }

        internal bool IsRoundDefense(int side, bool openingRound)
        {
            ValidateSide(side);
            return openingRound ? side == defenseSide : IsNextRoundDefense(side);
        }

        public IReadOnlyList<LegacyFpsTacticOption> GetNextRoundTactics(int side) => GetRoundTactics(side, false);

        internal bool CanReuseFirstTeamTactic(LegacyFpsRoundResult round, int tacticId) =>
            roundEnded && CanSetNextRoundPlan && round.FirstOnDefense == IsNextRoundDefense(0) &&
            GetNextRoundTactics(0).Any(option => option.Id == tacticId);

        internal IReadOnlyList<LegacyFpsTacticOption> GetRoundTactics(int side, bool openingRound)
        {
            ValidateSide(side);
            if (!(openingRound ? CanSetOpeningRoundPlan : CanSetNextRoundPlan))
                return Array.Empty<LegacyFpsTacticOption>();
            var options = Battlefield.GetTacticOptions(IsRoundDefense(side, openingRound));
            if (currentTacticPowers[side].Count == 0)
                return options;
            var trained = new List<LegacyFpsTacticOption>();
            foreach (var option in options)
                if (currentTacticPowers[side].ContainsKey(option.Id))
                    trained.Add(option);
            return trained.Count > 0 ? trained.AsReadOnly() : options;
        }

        public LegacyFpsTacticOption GetNextRoundTactic(int side) => GetRoundTactic(side, false);

        internal LegacyFpsTacticOption GetRoundTactic(int side, bool openingRound) =>
            PreviewRoundTactic(side, openingRound, automatic: false);

        internal LegacyFpsTacticOption PreviewRoundTactic(int side, bool openingRound, bool automatic)
        {
            ValidateSide(side);
            if (!(openingRound ? CanSetOpeningRoundPlan : CanSetNextRoundPlan))
                return null;
            bool defense = IsRoundDefense(side, openingRound);
            int? selected = automatic ? null : GetPendingRoundPlan(side, openingRound)?.TacticId;
            int tacticId = openingRound ? selected ?? openingTactics[side] : ResolveTactic(side, defense, selected).id;
            foreach (LegacyFpsTacticOption option in Battlefield.GetTacticOptions(defense))
                if (option.Id == tacticId)
                    return option;
            throw new InvalidOperationException("The selected FPS tactic is not in the map catalog.");
        }

        internal float? PlanningPower(int side, int tacticId, bool openingRound)
        {
            var current = GetCurrentTacticPower(side, tacticId);
            // RoundInit has already spent the default opening route. Show its pre-use power
            // until the opening choice is applied, just as ApplyOpeningRoundPlans does.
            return openingRound && CanSetOpeningRoundPlan && current.HasValue && openingTactics[side] == tacticId
                ? roundTacticPower[side] : current;
        }

        public LegacyFpsTacticCommand GetPendingNextRoundPlan(int side) => GetPendingRoundPlan(side, false);

        internal LegacyFpsTacticCommand GetPendingRoundPlan(int side, bool openingRound)
        {
            ValidateSide(side);
            return openingRound ? CanSetOpeningRoundPlan ? openingPlans[side] : null :
                CanSetNextRoundPlan ? nextPlans[side] : null;
        }

        public bool TrySetNextRoundPlan(int side, int? tacticId, LegacyFpsBuyMode buyMode = LegacyFpsBuyMode.Auto,
            IReadOnlyList<LegacyFpsEquipmentOrder> equipment = null) => TrySetRoundPlan(side, tacticId, buyMode, equipment, false);

        public bool TrySetOpeningRoundPlan(int side, int? tacticId, LegacyFpsBuyMode buyMode = LegacyFpsBuyMode.Auto,
            IReadOnlyList<LegacyFpsEquipmentOrder> equipment = null) => TrySetRoundPlan(side, tacticId, buyMode, equipment, true);

        private bool TrySetRoundPlan(int side, int? tacticId, LegacyFpsBuyMode buyMode,
            IReadOnlyList<LegacyFpsEquipmentOrder> equipment, bool openingRound)
        {
            if (!(openingRound ? CanSetOpeningRoundPlan : CanSetNextRoundPlan) || side < 0 || side >= teams.Length
                || buyMode < LegacyFpsBuyMode.Auto || buyMode > LegacyFpsBuyMode.Custom)
                return false;

            bool defense = IsRoundDefense(side, openingRound);
            if (tacticId.HasValue && Battlefield.FindTactic(defense, tacticId.Value) == null)
                return false;
            if (buyMode == LegacyFpsBuyMode.Custom
                ? (openingRound ? CreateOpeningEquipmentDraft(side) : CreateNextRoundEquipmentDraft(side))?.TryReplace(equipment) != true
                : equipment != null)
                return false;

            var command = new LegacyFpsTacticCommand(ElapsedTicks, openingRound ? 1 : NextRound, side, defense, tacticId, buyMode, equipment);
            (openingRound ? openingPlans : nextPlans)[side] = command;
            tacticCommands.Add(command);
            return true;
        }

        private LegacyFpsBattlefield.Tactic ResolveTactic(int side, bool defense, int? selectedTacticId) =>
            selectedTacticId.HasValue ? Battlefield.GetTactic(defense, selectedTacticId) :
                PreferredTactic(side, defense) ?? tactics[side, defense ? 0 : 1];

        private void ApplyOpeningRoundPlans()
        {
            for (int side = 0; side < teams.Length; side++)
            {
                var plan = openingPlans[side];
                if (plan == null && rules < LegacyFpsRulesVersion.V13)
                    continue;
                openingPlans[side] = null;
                int originalTactic = openingTactics[side];
                bool defense = side == defenseSide;
                if (plan?.TacticId is int chosen && chosen != originalTactic)
                {
                    // Constructor initialization has already debited the default opening tactic.
                    // Replace that use so only the selected route spends proficiency.
                    if (currentTacticPowers[side].ContainsKey(originalTactic) && roundTacticPower[side] is float before)
                        currentTacticPowers[side][originalTactic] = before;
                    var tactic = Battlefield.GetTactic(defense, chosen);
                    UseTacticPower(side, tactic.id);
                    tacticNames[side] = tactic.name;
                    if (side == 0)
                        CurrentFirstTeamTacticId = tactic.id;
                    foreach (var player in teams[side])
                        player.Orders = tactic.players[player.Slot].orders;
                }
                if (plan?.Equipment != null)
                {
                    var custom = CaptureEquipmentDraft(side, defense, reset: false);
                    if (!custom.TryReplace(plan.Equipment))
                        throw new InvalidOperationException("The opening FPS loadout no longer matches the frozen pistol round.");
                    ApplyCustomEquipment(side, defense, custom);
                }
                else if (rules != LegacyFpsRulesVersion.V12 || plan.BuyMode != LegacyFpsBuyMode.Auto)
                {
                    LegacyFpsBuyMode purchase = ResolvePurchaseMode(side, plan?.BuyMode ?? LegacyFpsBuyMode.Auto);
                    if (rules >= LegacyFpsRulesVersion.V14)
                        BuyTeamRoundEquipment(side, defense, purchase);
                    else
                        foreach (var player in teams[side])
                        {
                            int cash = player.Money;
                            BuyRoundEquipment(player, defense, true, purchase);
                            player.RoundSpend = cash - player.Money;
                            player.TotalSpend += player.RoundSpend;
                        }
                }
                startingEquipment[side] = teams[side].Sum(EquipmentValue);
                if (plan != null)
                    events.Add(new LegacyFpsMatchEvent(LegacyFpsMatchEventKind.TacticApplied, side, -1, -1, -1, plan: plan));
            }
        }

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
