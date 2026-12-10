using System;
using System.Collections.Generic;
using ESportsClub.Simulation;
using UnityEngine;

namespace ESportsClub.Editor
{
    public static class LegacyFpsTacticsValidation
    {
        public static void Run()
        {
            LegacyFpsMatchInput input = CreateInput();
            CheckInvalidChoices(input);
            CheckRouteAndPurchases(input);
            CheckTimestampReplay(input);
        }

        private static void CheckInvalidChoices(LegacyFpsMatchInput input)
        {
            var sim = new LegacyFpsMatchSimulation(input);
            Require(sim.ElapsedTicks == 0 && sim.NextRound == 2 && sim.IsNextRoundDefense(0)
                && !sim.IsNextRoundDefense(1) && !sim.NextRoundResetsEconomy, "Incorrect opening plan state.");
            Require(sim.GetNextRoundTactic(0).Id == 10001 && sim.GetNextRoundTactic(1).Id == 1,
                "Opening preview must show the actual default tactics.");
            Require(!sim.TrySetNextRoundPlan(-1, 10002) && !sim.TrySetNextRoundPlan(1, 10002)
                && !sim.TrySetNextRoundPlan(0, 10099) && !sim.TrySetNextRoundPlan(0, null, (LegacyFpsBuyMode)99),
                "Invalid teams, modes or map-side tactics were accepted.");
            Require(sim.TacticCommands.Count == 0 && sim.ElapsedTicks == 0, "Invalid input altered the original timeline.");
        }

        private static void CheckRouteAndPurchases(LegacyFpsMatchInput input)
        {
            var unchanged = new LegacyFpsMatchSimulation(input);
            var changedRoute = new LegacyFpsMatchSimulation(input);
            Require(changedRoute.TrySetNextRoundPlan(0, 10005), "Could not select a real CT route.");
            Require(changedRoute.Capture().FirstTactic != changedRoute.GetNextRoundTactic(0).Name
                && changedRoute.GetPendingNextRoundPlan(0).Tick == 0, "A queued route changed the active round.");

            FinishOpening(unchanged);
            FinishOpening(changedRoute);
            CompareFrame(unchanged.Capture(), changedRoute.Capture());
            for (int tick = 0; tick < 8; tick++)
            {
                unchanged.AdvanceTick();
                changedRoute.AdvanceTick();
            }
            LegacyFpsMatchFrame normal = unchanged.Capture();
            LegacyFpsMatchFrame alternate = changedRoute.Capture();
            bool changedPosition = false;
            for (int index = 0; index < 5; index++)
                changedPosition |= normal.Players[index].X != alternate.Players[index].X
                    || normal.Players[index].Y != alternate.Players[index].Y;
            Require(alternate.Round == 2 && alternate.FirstTactic == "A2B3 PUSH" && changedPosition,
                "The selected tactic did not control the next round's movement.");

            var save = new LegacyFpsMatchSimulation(input);
            var buy = new LegacyFpsMatchSimulation(input);
            FinishOpening(save);
            FinishOpening(buy);
            int winningSide = save.Rounds[0].WinnerSide;
            Require(save.TrySetNextRoundPlan(winningSide, null, LegacyFpsBuyMode.Eco)
                && buy.TrySetNextRoundPlan(winningSide, null, LegacyFpsBuyMode.FullBuy),
                "Could not request original buy policies at the round boundary.");
            save.AdvanceTick();
            buy.AdvanceTick();
            int ecoSpend = 0;
            int fullSpend = 0;
            bool boughtPrimary = false;
            for (int slot = 0; slot < 5; slot++)
            {
                LegacyFpsPlayerFrame eco = save.Capture().Players[5 * winningSide + slot];
                LegacyFpsPlayerFrame full = buy.Capture().Players[5 * winningSide + slot];
                ecoSpend += eco.RoundSpend;
                fullSpend += full.RoundSpend;
                boughtPrimary |= full.PrimaryWeapon.Length != 0;
                Require(eco.PrimaryWeapon.Length == 0, "An economy round spent its reserve on a primary weapon.");
            }
            Require(boughtPrimary && fullSpend > ecoSpend, "Explicit buy modes did not change actual purchases.");
            Debug.Log($"FPS TACTICS PURCHASES VERIFIED Eco {ecoSpend}, FullBuy {fullSpend}.");
        }

        private static void CheckTimestampReplay(LegacyFpsMatchInput input)
        {
            var live = new LegacyFpsMatchSimulation(input);
            var replay = new LegacyFpsMatchSimulation(input);
            int replayed = 0;
            var appliedRounds = new HashSet<int>();
            for (int tick = 0; !live.Capture().WinnerSide.HasValue && tick < 25000; tick++)
            {
                LegacyFpsMatchFrame frame = live.Capture();
                if (tick == 7)
                {
                    Require(live.TrySetNextRoundPlan(0, 10003, LegacyFpsBuyMode.Eco), "First replacement was rejected.");
                    Require(live.TrySetNextRoundPlan(0, 10005, LegacyFpsBuyMode.HalfForceBuy)
                        && live.TrySetNextRoundPlan(1, 2, LegacyFpsBuyMode.ForceBuy), "Same-tick independent settings failed.");
                }
                if (frame.Round == 3 && frame.RoundTick == 4)
                    Require(live.TrySetNextRoundPlan(0, null, LegacyFpsBuyMode.FullBuy), "Late purchase setting failed.");
                if (frame.Round == 15 && frame.RoundTick == 4)
                {
                    Require(live.NextRound == 16 && live.NextRoundResetsEconomy && !live.IsNextRoundDefense(0)
                        && live.GetNextRoundTactics(0)[0].Id == 1, "Halftime did not preview the new side and economy.");
                    Require(!live.TrySetNextRoundPlan(0, 10005) && live.TrySetNextRoundPlan(0, 3, LegacyFpsBuyMode.Auto),
                        "Halftime accepted a tactic for the wrong side.");
                }

                while (replayed < live.TacticCommands.Count)
                {
                    LegacyFpsTacticCommand command = live.TacticCommands[replayed++];
                    Require(command.Tick == replay.ElapsedTicks && command.Round == replay.NextRound
                        && command.IsDefense == replay.IsNextRoundDefense(command.Side)
                        && replay.TrySetNextRoundPlan(command.Side, command.TacticId, command.BuyMode),
                        "A recorded command could not be reconstructed on its original tick.");
                }

                live.AdvanceTick();
                replay.AdvanceTick();
                LegacyFpsMatchFrame next = live.Capture();
                CompareFrame(next, replay.Capture());
                foreach (LegacyFpsMatchEvent item in next.Events)
                {
                    if (item.Kind != LegacyFpsMatchEventKind.TacticApplied)
                        continue;
                    LegacyFpsTacticCommand plan = item.Plan;
                    Require(next.RoundTick == 1 && plan.Round == next.Round && plan.Side == item.Side
                        && plan.IsDefense == (next.FirstOnDefense == (plan.Side == 0))
                        && live.GetPendingNextRoundPlan(item.Side) == null, "A plan applied outside its own round or team.");
                    Require(appliedRounds.Add(plan.Round * 2 + plan.Side), "A replaced or completed plan applied twice.");
                    if (plan.Round == 2 && plan.Side == 0)
                        Require(plan.TacticId == 10005 && plan.BuyMode == LegacyFpsBuyMode.HalfForceBuy,
                            "The latest same-tick plan was not the one applied.");
                }
            }

            LegacyFpsMatchFrame terminal = live.Capture();
            Require(terminal.WinnerSide.HasValue && appliedRounds.Count == 4
                && appliedRounds.Contains(32) && live.TacticCommands.Count == 5 && replayed == 5,
                "The commanded match did not finish or lost part of its history.");
            Require(!live.CanSetNextRoundPlan && live.NextRound == 0 && live.GetNextRoundTactic(0) == null
                && !live.TrySetNextRoundPlan(0, null), "The terminal frame accepted a new plan.");
            int completed = live.ElapsedTicks;
            live.AdvanceTick();
            Require(live.ElapsedTicks == completed, "The terminal frame advanced the replay clock.");
            Debug.Log($"FPS TACTICS VALIDATED {terminal.FirstScore}-{terminal.SecondScore}, "
                + $"{live.ElapsedTicks} steps, {replayed} recorded commands and {appliedRounds.Count} plan applications.");
        }

        private static void FinishOpening(LegacyFpsMatchSimulation sim)
        {
            for (int tick = 0; sim.Rounds.Count == 0 && tick < 400; tick++)
                sim.AdvanceTick();
            Require(sim.Rounds.Count == 1 && sim.NextRound == 2, "The opening round did not complete.");
        }

        private static void CompareFrame(LegacyFpsMatchFrame left, LegacyFpsMatchFrame right)
        {
            Require(left.Round == right.Round && left.RoundTick == right.RoundTick && left.FirstScore == right.FirstScore
                && left.SecondScore == right.SecondScore && left.FirstOnDefense == right.FirstOnDefense
                && left.BombPlanted == right.BombPlanted && left.TicksRemaining == right.TicksRemaining
                && left.WinnerSide == right.WinnerSide && left.Events.Count == right.Events.Count
                && left.FirstTactic == right.FirstTactic && left.SecondTactic == right.SecondTactic,
                "FPS timeline diverged after replaying the commands.");
            for (int index = 0; index < left.Players.Count; index++)
            {
                LegacyFpsPlayerFrame a = left.Players[index];
                LegacyFpsPlayerFrame b = right.Players[index];
                Require(a.X == b.X && a.Y == b.Y && a.Health == b.Health && a.Armor == b.Armor
                    && a.Money == b.Money && a.TotalSpend == b.TotalSpend && a.Kills == b.Kills
                    && a.Damage == b.Damage && a.PrimaryWeapon == b.PrimaryWeapon && a.SecondaryWeapon == b.SecondaryWeapon,
                    "Recorded FPS player state diverged.");
            }
            for (int index = 0; index < left.Events.Count; index++)
            {
                LegacyFpsMatchEvent a = left.Events[index];
                LegacyFpsMatchEvent b = right.Events[index];
                Require(a.Kind == b.Kind && a.Side == b.Side && a.Slot == b.Slot && a.X == b.X && a.Y == b.Y
                    && a.TargetSide == b.TargetSide && a.TargetSlot == b.TargetSlot
                    && a.Plan?.Tick == b.Plan?.Tick && a.Plan?.TacticId == b.Plan?.TacticId && a.Plan?.BuyMode == b.Plan?.BuyMode,
                    "Recorded FPS events diverged.");
            }
        }

        private static LegacyFpsMatchInput CreateInput()
        {
            var first = new LegacyFpsStarter[5];
            var second = new LegacyFpsStarter[5];
            for (int slot = 0; slot < first.Length; slot++)
            {
                float[] ability = { 69f + slot * 2f, 71f - slot, 65f, 70f + slot, 67f };
                first[slot] = new LegacyFpsStarter(100 + slot, "First " + slot, ability);
                second[slot] = new LegacyFpsStarter(200 + slot, "Second " + slot, ability);
            }
            return new LegacyFpsMatchInput(1729, first, second);
        }

        private static void Require(bool valid, string message)
        {
            if (!valid)
                throw new InvalidOperationException(message);
        }
    }
}
