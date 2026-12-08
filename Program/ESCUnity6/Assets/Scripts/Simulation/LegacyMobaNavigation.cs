using System;
using System.Collections.Generic;
using UnityEngine;

namespace ESportsClub.Simulation
{
    public sealed class LegacyMobaNavigation
    {
        private const int SideCount = 2;
        private static readonly Vector2Int[] RiverChokes = { new(5, 11), new(11, 7) };

        // Entries follow the original outer/inner tower order: top, mid, bot.
        private static readonly Vector2Int[][][] JungleGates =
        {
            new Vector2Int[][]
            {
                new Vector2Int[] { new(3, 10), new(4, 10) },
                new Vector2Int[] { new(5, 9), new(6, 9), new(9, 6), new(10, 6) },
                new Vector2Int[] { new(10, 4), new(10, 3), new(10, 2), new(12, 4) },
                new Vector2Int[] { new(3, 6), new(3, 10), new(4, 10) },
                new Vector2Int[] { new(4, 7), new(5, 7), new(6, 4), new(7, 4) },
                new Vector2Int[] { new(5, 3), new(6, 3), new(10, 2) }
            },
            new Vector2Int[][]
            {
                new Vector2Int[] { new(7, 13), new(6, 13), new(5, 13) },
                new Vector2Int[] { new(7, 11), new(8, 11), new(9, 11), new(11, 9), new(11, 8), new(12, 9) },
                new Vector2Int[] { new(14, 8), new(14, 7) },
                new Vector2Int[] { new(11, 15), new(11, 14), new(7, 15), new(9, 13) },
                new Vector2Int[] { new(11, 14), new(11, 13), new(11, 12), new(12, 14), new(13, 10) },
                new Vector2Int[] { new(14, 9), new(15, 9), new(15, 7), new(14, 11) }
            }
        };

        private static readonly LegacyMobaTowerType[,] LaneTowers =
        {
            { LegacyMobaTowerType.OuterTowerTop, LegacyMobaTowerType.InnerTowerTop, LegacyMobaTowerType.InhibTowerTop },
            { LegacyMobaTowerType.OuterTowerMid, LegacyMobaTowerType.InnerTowerMid, LegacyMobaTowerType.InhibTowerMid },
            { LegacyMobaTowerType.OuterTowerBot, LegacyMobaTowerType.InnerTowerBot, LegacyMobaTowerType.InhibTowerBot }
        };

        private readonly LegacyMobaMap map;
        private readonly AStarUtils[] graphs = new AStarUtils[SideCount];

        public LegacyMobaNavigation(LegacyMobaMap map)
        {
            this.map = map ?? throw new ArgumentNullException(nameof(map));
            for (int side = 0; side < SideCount; side++)
            {
                var graph = new AStarUtils(map.Columns, map.Rows, false);
                for (int y = 0; y < map.Rows; y++)
                {
                    for (int x = 0; x < map.Columns; x++)
                    {
                        var unit = new AStarUnit { isPassable = map.GetTile(new Vector2Int(x, y)).HasValue };
                        graph.GetNode(x, y).AddUnit(unit);
                    }
                }

                graphs[side] = graph;
            }

            UpdateAccess(null, (_, _) => false);
        }

        public void UpdateAccess(int? riverAdvantageSide, Func<int, LegacyMobaTowerType, bool> isTowerDestroyed)
        {
            if (riverAdvantageSide is < 0 or >= SideCount)
                throw new ArgumentOutOfRangeException(nameof(riverAdvantageSide));
            if (isTowerDestroyed == null)
                throw new ArgumentNullException(nameof(isTowerDestroyed));

            for (int side = 0; side < SideCount; side++)
            {
                foreach (Vector2Int choke in RiverChokes)
                    SetPassable(graphs[side], choke, riverAdvantageSide == side);
            }

            for (int defender = 0; defender < SideCount; defender++)
            {
                var enemyGraph = graphs[1 - defender];
                for (int lane = 0; lane < LaneTowers.GetLength(0); lane++)
                    UpdateLaneAccess(enemyGraph, defender, lane, isTowerDestroyed);

                Vector2Int[][] gates = JungleGates[defender];
                for (int tower = 0; tower < gates.Length; tower++)
                {
                    bool passable = isTowerDestroyed(defender, (LegacyMobaTowerType)tower);
                    foreach (Vector2Int gate in gates[tower])
                        SetPassable(enemyGraph, gate, passable);
                }
            }
        }

        public bool IsPassable(int side, Vector2Int position) =>
            GetGraph(side).GetNode(position.x, position.y)?.walkable == true;

        // The original player consumes a route from the end of a destination-first list.
        public IReadOnlyList<Vector2Int> FindPath(int side, Vector2Int origin, Vector2Int destination)
        {
            AStarUtils graph = GetGraph(side);
            AStarNode start = graph.GetNode(origin.x, origin.y);
            AStarNode end = graph.GetNode(destination.x, destination.y);
            if (start == null || end == null)
                return null;

            IList<AStarNode> nodes = graph.FindPath(start, end);
            if (nodes == null)
                return null;

            var route = new Vector2Int[nodes.Count];
            for (int index = 0; index < route.Length; index++)
                route[index] = new Vector2Int(nodes[index].nodeX, nodes[index].nodeY);
            return route;
        }

        private void UpdateLaneAccess(AStarUtils graph, int side, int lane, Func<int, LegacyMobaTowerType, bool> isDestroyed)
        {
            IReadOnlyList<Vector2Int> path = map.GetLanePath((LegacyMobaLane)lane);
            int laneSectionLength = lane == (int)LegacyMobaLane.MidLane ? 6 : 11;
            int startIndex = side == 0 ? 1 : path.Count - 1 - laneSectionLength;
            bool useY = side == 0 ? lane == (int)LegacyMobaLane.TopLane : lane == (int)LegacyMobaLane.BotLane;
            int? barrier = null;
            for (int tier = 0; tier < LaneTowers.GetLength(1); tier++)
            {
                LegacyMobaTowerType type = LaneTowers[lane, tier];
                if (isDestroyed(side, type))
                    continue;
                var (x, y) = LegacyMobaBalance.GetTower(type).PositionForSide(side);
                barrier = useY ? y : x;
                break;
            }

            for (int i = startIndex; i < startIndex + laneSectionLength; i++)
            {
                Vector2Int tile = path[i];
                int progress = useY ? tile.y : tile.x;
                bool passable = !barrier.HasValue || (side == 0 ? progress >= barrier.Value : progress <= barrier.Value);
                SetPassable(graph, tile, passable);
            }
        }

        private AStarUtils GetGraph(int side)
        {
            if ((uint)side >= graphs.Length)
                throw new ArgumentOutOfRangeException(nameof(side));
            return graphs[side];
        }

        private static void SetPassable(AStarUtils graph, Vector2Int position, bool passable) =>
            graph.GetNode(position.x, position.y).ChangeUnitPassable(passable);
    }
}
