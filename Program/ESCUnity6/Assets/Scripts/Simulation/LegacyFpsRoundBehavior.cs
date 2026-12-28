using System.Collections.Generic;
using UnityEngine;

namespace ESportsClub.Simulation
{
    public sealed partial class LegacyFpsMatchSimulation
    {
        private enum Stimulation { Combat, TacticCombat, BombAction }

        private readonly Dictionary<Vector2Int, List<Weapon>> droppedPrimaryWeapons = new();
        private bool roundHadKill;

        private void DropPrimaryWeapon(Player player)
        {
            if (player.Weapon.Price == 0)
                return;
            if (!droppedPrimaryWeapons.TryGetValue(player.Position, out var weapons))
            {
                weapons = new List<Weapon>();
                droppedPrimaryWeapons.Add(player.Position, weapons);
            }
            weapons.Add(player.Weapon);
            player.Weapon = default;
        }

        private void SearchGroundWeapons(Player player)
        {
            if (droppedPrimaryWeapons.Count == 0 || (roundTick > 3 && !roundHadKill) || player.Weapon.Name == Awp.Name)
                return;

            Vector2Int foundAt = default;
            List<Weapon> foundWeapons = null;
            int foundIndex = -1;
            int bestPrice = player.Weapon.Price;
            // The original scans the 3-by-3 area in x/y order and only upgrades to a strictly higher price.
            for (int x = player.Position.x - 1; x <= player.Position.x + 1; x++)
            {
                for (int y = player.Position.y - 1; y <= player.Position.y + 1; y++)
                {
                    var tile = new Vector2Int(x, y);
                    if (!droppedPrimaryWeapons.TryGetValue(tile, out var weapons))
                        continue;
                    for (int i = 0; i < weapons.Count; i++)
                    {
                        if (weapons[i].Price <= bestPrice)
                            continue;
                        bestPrice = weapons[i].Price;
                        foundAt = tile;
                        foundWeapons = weapons;
                        foundIndex = i;
                    }
                }
            }
            if (foundWeapons == null)
                return;

            Weapon pickedUp = foundWeapons[foundIndex];
            foundWeapons.RemoveAt(foundIndex);
            if (player.Weapon.Price > 0)
                foundWeapons.Add(player.Weapon);
            if (foundWeapons.Count == 0)
                droppedPrimaryWeapons.Remove(foundAt);
            player.Weapon = pickedUp;
            Log(LegacyFpsMatchEventKind.WeaponPickedUp, player, foundAt, weaponName: pickedUp.Name);
        }

        private void FaceHotPoint(Player player)
        {
            if (rules < LegacyFpsRulesVersion.V7)
                return;
            var visible = Battlefield.GetVisibleHotPoints(player.Position);
#if UNITY_EDITOR
            OpeningHold?.Invoke(roundTick, player.Side, player.Slot, visible.Count);
#endif
            if (visible.Count != 0)
                player.Facing = visible[Roll(0, visible.Count, "CSPlayer.ChooseHotPoint", player)] - player.Position;
        }

        private static bool TacticComplete(Player player) =>
            player.OrderIndex >= player.Orders.Length && player.WaitTicks == 0;

        // CSPlayer.Killed orders a rotation before the plant if a surviving attacker
        // can beat every defender to any site tile. Equal distances favor defense.
        private bool AttackersReachSiteFirst(bool siteA)
        {
            foreach (Vector2Int tile in Battlefield.GetBombSites(siteA))
            {
                int closest = int.MaxValue;
                foreach (Player defender in teams[defenseSide])
                    if (defender.IsAlive)
                        closest = Mathf.Min(closest, Battlefield.PathDistance(defender.Position, tile));
                foreach (Player attacker in teams[OffenseSide])
                    if (attacker.IsAlive && Battlefield.PathDistance(attacker.Position, tile) < closest)
                        return true;
            }
            return false;
        }

        private void StimulateOpponents(Player source, Stimulation signal)
        {
            if (roundTick == 0)
                return;
            Player nearest = null;
            float nearestDistance = float.PositiveInfinity;
            foreach (Player opponent in teams[1 - source.Side])
            {
                if (!opponent.IsAlive)
                    continue;
                float distance = Vector2Int.Distance(opponent.Position, source.Position);
                if (signal == Stimulation.BombAction)
                    ReceiveStimulation(opponent, source.Position, signal, 1f);
                else if (distance <= 20f)
                {
                    if (signal == Stimulation.TacticCombat)
                        ReceiveStimulation(opponent, source.Position, signal, 1f - distance * 0.05f);
                    else if (distance < nearestDistance)
                    {
                        nearest = opponent;
                        nearestDistance = distance;
                    }
                }
            }
            if (nearest != null)
                ReceiveStimulation(nearest, source.Position, signal, 1f - nearestDistance * 0.05f);
        }

#if UNITY_EDITOR
        public System.Action<string> OpeningSignal;
#endif

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        private void ObserveSignal(Player player, Vector2Int origin, string decision, float? chance = null)
        {
#if UNITY_EDITOR
            OpeningSignal?.Invoke(System.FormattableString.Invariant($"{roundTick},{player.Side},{player.Slot},{decision},{player.Position.x},{player.Position.y},{origin.x},{origin.y},{player.OrderIndex},{player.Orders.Length},{player.StimulationCooldown},{player.PathIndex},{chance:R}"));
#endif
        }

        private void ReceiveStimulation(Player player, Vector2Int origin, Stimulation signal, float chance)
        {
            ObserveSignal(player, origin, signal.ToString());
            if (!TacticComplete(player) || (bombPlanted && (player.Side != defenseSide || !defenseRetaking)))
            {
                ObserveSignal(player, origin, "busy");
                return;
            }
            if (signal != Stimulation.BombAction)
            {
                if (player.GlobalStimulation)
                {
                    ObserveSignal(player, origin, "global");
                    return;
                }
                // CSPlayer.StimulatePlayer checks the local cooldown before CanSee.
                // Both checks reject the attempt, but the first reason matters for the trace.
                if (signal == Stimulation.Combat && player.StimulationCooldown > 0)
                {
                    ObserveSignal(player, origin, "cooldown");
                    return;
                }
                if (Battlefield.IsVisible(player.Position, origin))
                {
                    ObserveSignal(player, origin, "visible");
                    return;
                }
            }
            if ((float)Fraction("CSPlayer.StimulatePlayer", player) > chance)
            {
                ObserveSignal(player, origin, "miss", chance);
                return;
            }
            player.StimulationTarget = origin;
            player.GlobalStimulation = signal == Stimulation.BombAction;
            if (!player.GlobalStimulation)
                player.StimulationCooldown = 10;
            ObserveSignal(player, origin, "accepted", chance);
        }

        private bool RespondToStimulation(Player player)
        {
            if (player.StimulationTarget is not { } destination)
                return false;
            var from = player.Position;
            if (player.Position != destination && MoveTo(player, destination))
            {
                ObserveSignal(player, destination, from == player.Position ? "queued" : "moved");
                return true;
            }
            ObserveSignal(player, destination, player.Position == destination ? "arrived" : "unreachable");
            player.StimulationTarget = null;
            player.GlobalStimulation = false;
            // ResponseToStimulation clears the signal but remains Running on
            // arrival. Hold can choose a new hot point on the following tick.
            return rules >= LegacyFpsRulesVersion.V18 && player.Position == destination;
        }

        private static void ClearStimulation(Player[] team)
        {
            foreach (Player player in team)
            {
                player.StimulationTarget = null;
                player.GlobalStimulation = false;
            }
        }
    }
}
