using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;
using Slot = ESportsClub.Simulation.LegacyCareerChessCatalog.Slot;

namespace ESportsClub.Simulation
{
    // The original formation table uses 1 for advantage, 2 for big and 3 for small.
    // The sign records which side received the first set of slots.
    internal enum LegacyCareerChessOpening
    {
        Balance = 0, Advantage = 1, BigAdvantage = 2, SmallAdvantage = 3,
        Disadvantage = -1, BigDisadvantage = -2, SmallDisadvantage = -3
    }

    internal sealed class LegacyCareerChessDeployment
    {
        private readonly LegacyCareerChessTerrain map;
        private readonly Random random;
        internal string Formation { get; }
        internal LegacyCareerChessOpening Opening { get; }
        internal Slot[] Slots { get; }

        internal LegacyCareerChessDeployment(LegacyCareerChessCatalog catalog, LegacyCareerChessTerrain map,
            Random random, LegacyCareerChessEventInput input)
        {
            this.map = map;
            this.random = random;
            Slot[] blue;
            Slot[] red;
            if (input.Kind == LegacyCareerChessEventKind.Teamfight)
            {
                float bluePower = BattlePower(input.Blue, input.Red.Count);
                float redPower = BattlePower(input.Red, input.Blue.Count);
                if (input.IsLateTeamfight)
                {
                    float blueSpread = 2 * (1 + input.BlueDefenseAttitude);
                    float redSpread = 2 * (1 + input.RedDefenseAttitude);
                    bluePower += LegacyCareerChessTerrain.Roll(random, -blueSpread, blueSpread);
                    redPower += LegacyCareerChessTerrain.Roll(random, -redSpread, redSpread);
                }

                float difference = bluePower - redPower;
                float margin = Mathf.Abs(difference);
                int state = margin > 15 ? 2 : margin > 10 ? 1 : margin > 5 ? 3 : 0;
                bool blueInferior = difference < -5;
                Opening = (LegacyCareerChessOpening)(blueInferior ? -state : state);
                var choices = new List<LegacyCareerChessCatalog.Formation>();
                foreach (var formation in catalog.formations)
                    if (formation.state == state)
                        choices.Add(formation);
                LegacyCareerChessCatalog.Formation chosen = choices[LegacyCareerChessTerrain.Roll(random, 0, choices.Count)];
                Formation = chosen.name;
                blue = AssignFormation(input.Blue, blueInferior ? chosen.second : chosen.first);
                red = AssignFormation(input.Red, blueInferior ? chosen.first : chosen.second);
                if (blueInferior)
                {
                    FlipFormation(blue);
                    FlipFormation(red);
                }
            }
            else
            {
                // Ladder's defending attitude is drawn after selecting the obstacle map.
                int attitude = input.DefenderAttitude == LegacyCareerChessEventInput.RandomDefenderAttitude
                    ? LegacyCareerChessTerrain.Roll(random, 0, 3) : input.DefenderAttitude;
                if (input.AttackingSide == 0)
                    DeployAmbush(input.Blue, input.Red, input.AttackingSide, attitude, out blue, out red);
                else
                    DeployAmbush(input.Red, input.Blue, input.AttackingSide, attitude, out red, out blue);
            }

            Slots = new Slot[blue.Length + red.Length];
            blue.CopyTo(Slots, 0);
            red.CopyTo(Slots, blue.Length);
            RelocateBlockedSlots();
        }

        // EMMobaWarChessManager.GetTeamBattlePower. Original random intervals are max-exclusive.
        private float BattlePower(IReadOnlyList<LegacyCareerChessParticipant> team, int opponentCount)
        {
            int stars = 0;
            int kills = 0;
            foreach (LegacyCareerChessParticipant participant in team)
            {
                stars += participant.SkillStars;
                kills += participant.Kills;
            }
            return (team.Count - opponentCount) * 3 + stars * 3 + kills * 1.7f + LegacyCareerChessTerrain.Roll(random, 0, 3);
        }

        private Slot[] AssignFormation(IReadOnlyList<LegacyCareerChessParticipant> team, Slot[] formation)
        {
            var positions = new Slot[team.Count];
            var unplaced = Indices(team.Count);
            foreach (Slot slot in formation)
            {
                if (unplaced.Count == 0)
                    break;

                int selected = unplaced[0];
                if (slot.duty == 0)
                    selected = unplaced[LegacyCareerChessTerrain.Roll(random, 0, unplaced.Count)];
                else
                    foreach (int index in unplaced)
                        if (team[index].DutyValues[slot.duty] > team[selected].DutyValues[slot.duty])
                            selected = index;
                positions[selected] = slot;
                unplaced.Remove(selected);
            }
            return positions;
        }

        private void FlipFormation(Slot[] slots)
        {
            for (int index = 0; index < slots.Length; index++)
                slots[index] = slots[index].At(new Vector2Int(map.Width - 1 - slots[index].x, slots[index].y));
        }

        private void DeployAmbush(IReadOnlyList<LegacyCareerChessParticipant> attackers,
            IReadOnlyList<LegacyCareerChessParticipant> defenders, int attackerSide, int attitude,
            out Slot[] attacking, out Slot[] defending)
        {
            attacking = new Slot[attackers.Count];
            defending = new Slot[defenders.Count];
            int front = attackerSide == 0 ? 1 : -1;
            int defenseColumn = attackerSide == 0 ? 5 - attitude * 2 : Mathf.CeilToInt(map.Width / 2f) + attitude * 2;
            var rows = new List<int> { 1, 2, 3, 4, 5 };
            for (int i = 0; i < defending.Length; i++)
                defending[i] = new Slot { x = defenseColumn, y = RemoveRandom(rows) };

            int power = Mathf.FloorToInt((AverageAwareness(attackers) - AverageAwareness(defenders)) / 5);
            if (power < -1)
            {
                rows = new List<int> { 0, 1, 2, 3, 4, 5 };
                int column = Mathf.Clamp(defenseColumn - (power < -2 ? 2 : 1) * front, 0, map.Width - 1);
                for (int i = 0; i < attacking.Length; i++)
                    attacking[i] = new Slot { x = column, y = RemoveRandom(rows) };
                return;
            }

            for (int index = 0; index < attacking.Length; index++)
                attacking[index] = new Slot();

            var remaining = Indices(attackers.Count);
            int frontCount = power > 2 ? 2 : power > 1 ? 1 : 0;
            int sameCount = power > 1 ? 1 : 2;
            for (int i = 0; i < frontCount && remaining.Count > 0; i++)
            {
                int index = RemovePriorityAttacker(attackers, remaining);
                Slot anchor = defending[LegacyCareerChessTerrain.Roll(random, 0, defending.Length)];
                attacking[index] = new Slot { x = anchor.x + front, y = anchor.y };
            }

            for (int i = 0; i < sameCount && remaining.Count > 0; i++)
            {
                int index = RemovePriorityAttacker(attackers, remaining);
                rows = new List<int>();
                for (int y = 0; y < map.Height; y++)
                {
                    var candidate = new Vector2Int(defenseColumn, y);
                    if (!Contains(defending, candidate) && !Contains(attacking, candidate))
                        rows.Add(y);
                }
                attacking[index] = new Slot { x = defenseColumn, y = rows.Count == 0 ? 0 : RemoveRandom(rows) };
            }

            foreach (int index in remaining)
            {
                Slot anchor = defending[LegacyCareerChessTerrain.Roll(random, 0, defending.Length)];
                attacking[index] = new Slot { x = anchor.x - front, y = anchor.y };
            }
        }

        private int RemovePriorityAttacker(IReadOnlyList<LegacyCareerChessParticipant> attackers, List<int> remaining)
        {
            foreach (int index in remaining)
            {
                int position = attackers[index].Position;
                if (position == 1 || position == 2)
                {
                    remaining.Remove(index);
                    return index;
                }
            }
            return RemoveRandom(remaining);
        }

        private void RelocateBlockedSlots()
        {
            for (int i = Slots.Length - 1; i >= 0; i--)
            {
                Vector2Int current = Slots[i].Location;
                if (map.CanEnter(current) && !Contains(Slots, current, i))
                    continue;
                foreach (Vector2Int candidate in OriginalNeighbors(current, 3))
                {
                    if (!map.CanEnter(candidate) || Contains(Slots, candidate, i))
                        continue;
                    Slots[i] = Slots[i].At(candidate);
                    break;
                }

                if (!map.CanEnter(Slots[i].Location) || Contains(Slots, Slots[i].Location, i))
                    throw new InvalidOperationException("The original formation had no valid nearby square.");
            }
        }

        internal static float AverageAwareness(IReadOnlyList<LegacyCareerChessParticipant> players)
        {
            float sum = 0;
            foreach (LegacyCareerChessParticipant player in players)
                sum += player.Consciousness;
            return sum / players.Count;
        }

        private static bool Contains(Slot[] positions, Vector2Int cell, int except = -1)
        {
            for (int i = 0; i < positions.Length; i++)
                if (i != except && positions[i].Location == cell)
                    return true;
            return false;
        }

        private int RemoveRandom(List<int> indices)
        {
            int index = LegacyCareerChessTerrain.Roll(random, 0, indices.Count);
            int result = indices[index];
            indices.RemoveAt(index);
            return result;
        }

        private static List<int> Indices(int count)
        {
            var result = new List<int>(count);
            for (int index = 0; index < count; index++)
                result.Add(index);
            return result;
        }

        // Utility.GetAroundPositionInSquare visits top, bottom and left. Its right-edge loop never iterates.
        private static IEnumerable<Vector2Int> OriginalNeighbors(Vector2Int center, int radius)
        {
            for (int distance = 1; distance <= radius; distance++)
            {
                for (int x = center.x - distance; x <= center.x + distance; x++)
                    yield return new Vector2Int(x, center.y + distance);
                for (int x = center.x + distance; x >= center.x - distance; x--)
                    yield return new Vector2Int(x, center.y - distance);
                for (int y = center.y - distance + 1; y < center.y + distance; y++)
                    yield return new Vector2Int(center.x - distance, y);
            }
        }
    }
}
