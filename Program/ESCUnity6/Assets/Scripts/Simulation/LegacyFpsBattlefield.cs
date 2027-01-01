using System;
using System.Collections.Generic;
using UnityEngine;

namespace ESportsClub.Simulation
{
    public sealed class LegacyFpsMapDefinition
    {
        public int MapId { get; }
        public string Name { get; }
        public string TextureResourcePath => "UI/fps_" + Name;
        internal string GridResourcePath => "Configuration/LegacyFps/" + Name;

        internal LegacyFpsMapDefinition(int mapId, string name)
        {
            MapId = mapId;
            Name = name;
        }
    }

    public sealed class LegacyFpsBattlefield
    {
        public const int DefaultMapId = 4;
        // Original CfgFpsMap order and IDs used by map selection.
        public static IReadOnlyList<LegacyFpsMapDefinition> AvailableMaps { get; } = Array.AsReadOnly(new[]
        {
            new LegacyFpsMapDefinition(1, "dust2"),
            new LegacyFpsMapDefinition(2, "cache"),
            new LegacyFpsMapDefinition(3, "mirage"),
            new LegacyFpsMapDefinition(DefaultMapId, "train"),
            new LegacyFpsMapDefinition(5, "inferno")
        });

        private readonly LegacyFpsMapDefinition definition;
        private readonly AStarUtils navigation;
        private readonly IReadOnlyList<LegacyFpsTacticOption> defenseOptions;
        private readonly IReadOnlyList<LegacyFpsTacticOption> offenseOptions;
        private readonly MapData data;
        private readonly List<Vector2Int>[] zones = new List<Vector2Int>[5];
        private readonly List<Vector2Int> coverTiles = new();
        private readonly List<Vector2Int> hotPoints = new();
        private readonly Dictionary<Vector2Int, List<Vector2Int>> visibleHotPoints = new();
        private readonly Dictionary<(Vector2Int, Vector2Int), Vector2Int[]> nextSteps = new();

        public int MapId => definition.MapId;
        public string Name => definition.Name;
        public string TextureResourcePath => definition.TextureResourcePath;
        public int Width => data.width;
        public int Height => data.height;
        public int WalkableTileCount { get; }

        public static LegacyFpsMapDefinition GetMapDefinition(int mapId)
        {
            foreach (LegacyFpsMapDefinition map in AvailableMaps)
                if (map.MapId == mapId)
                    return map;
            throw new ArgumentOutOfRangeException(nameof(mapId), mapId, "Unknown original FPS map.");
        }

        // Converted structurally from Assets/StreamingAssets/FpsMapDataFile/*.data.
        // The omitted cells in CSMap are blocked. Zones and tactic slot indices are original.
        internal LegacyFpsBattlefield(int mapId)
        {
            definition = GetMapDefinition(mapId);
            TextAsset asset = Resources.Load<TextAsset>(definition.GridResourcePath);
            if (asset == null)
                throw new InvalidOperationException($"Missing original FPS grid at {definition.GridResourcePath}.");
            data = JsonUtility.FromJson<MapData>(asset.text);
            if (data.name != definition.Name)
                throw new InvalidOperationException($"FPS map ID {mapId} does not match grid {data.name}.");
            navigation = new AStarUtils(Width, Height);
            defenseOptions = BuildTacticOptions(data.defense, true);
            offenseOptions = BuildTacticOptions(data.offense, false);

            var passable = new bool[Width, Height];
            for (int index = 0; index < zones.Length; index++)
                zones[index] = new List<Vector2Int>();

            foreach (Tile tile in data.tiles)
            {
                if (tile.path == 0)
                    continue;
                passable[tile.x, tile.y] = true;
                var position = new Vector2Int(tile.x, tile.y);
                zones[tile.zone].Add(position);
                if (tile.cover)
                    coverTiles.Add(position);
                if (tile.hotPoint)
                    hotPoints.Add(position);
                WalkableTileCount++;
            }

            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                    navigation.GetNode(x, y).AddUnit(new AStarUnit { isPassable = passable[x, y] });
        }

        public bool IsWalkable(int x, int y) =>
            x >= 0 && x < Width && y >= 0 && y < Height && navigation.GetNode(x, y).walkable;

        public IReadOnlyList<Vector2Int> GetSpawns(bool defense) =>
            zones[defense ? 3 : 4].AsReadOnly();

        public IReadOnlyList<Vector2Int> GetBombSites(bool siteA) =>
            zones[siteA ? 1 : 2].AsReadOnly();

        internal int PathDistance(Vector2Int origin, Vector2Int destination)
        {
            if (origin == destination)
                return 0;
            IList<AStarNode> nodes = navigation.FindPath(navigation.GetNode(origin.x, origin.y),
                navigation.GetNode(destination.x, destination.y));
            // GetTargetTilePathDis used Count - 2 for both teams. Counting edges
            // instead keeps the ordering and represents a player on site as zero.
            return nodes == null ? int.MaxValue : nodes.Count - 1;
        }

        // The grid is fixed for this match. Cache only the first move for each start/end pair:
        // an equal-cost route from the next tile need not follow the rest of this path.
        internal Vector2Int[] NextStep(Vector2Int origin, Vector2Int destination)
        {
            if (origin == destination || !IsWalkable(origin.x, origin.y) || !IsWalkable(destination.x, destination.y))
                return Array.Empty<Vector2Int>();
            if (nextSteps.TryGetValue((origin, destination), out var step))
                return step;
            var path = navigation.FindPath(navigation.GetNode(origin.x, origin.y), navigation.GetNode(destination.x, destination.y));
            if (path == null || path.Count < 2)
                return Array.Empty<Vector2Int>();
            var tile = path[path.Count - 2];
            return nextSteps[(origin, destination)] = new[] { new Vector2Int(tile.nodeX, tile.nodeY) };
        }

        public Vector2Int[] FindPath(Vector2Int origin, Vector2Int destination)
        {
            if (!IsWalkable(origin.x, origin.y) || !IsWalkable(destination.x, destination.y))
                return Array.Empty<Vector2Int>();
            if (origin == destination)
                return Array.Empty<Vector2Int>();

            IList<AStarNode> nodes = navigation.FindPath(navigation.GetNode(origin.x, origin.y),
                navigation.GetNode(destination.x, destination.y));
            if (nodes == null)
                return Array.Empty<Vector2Int>();

            var route = new List<Vector2Int>(nodes.Count);
            for (int index = nodes.Count - 1; index >= 0; index--)
            {
                var cell = new Vector2Int(nodes[index].nodeX, nodes[index].nodeY);
                if (cell != origin)
                    route.Add(cell);
            }
            return route.ToArray();
        }

        // CSMap.supercover_line. Cross products keep axis-aligned lines and tied grid corners exact.
        public bool IsVisible(Vector2Int start, Vector2Int end)
        {
            int dx = end.x - start.x;
            int dy = end.y - start.y;
            int width = Math.Abs(dx);
            int height = Math.Abs(dy);
            int xStep = Math.Sign(dx);
            int yStep = Math.Sign(dy);

            for (int x = 0, y = 0; x < width || y < height;)
            {
                if (!IsWalkable(start.x, start.y))
                    return false;

                int horizontal = (2 * x + 1) * height;
                int vertical = (2 * y + 1) * width;
                if (horizontal <= vertical)
                {
                    start.x += xStep;
                    x++;
                }
                if (vertical <= horizontal)
                {
                    start.y += yStep;
                    y++;
                }
            }

            return IsWalkable(end.x, end.y);
        }

        internal List<Vector2Int> GetVisibleCover(Vector2Int site) =>
            coverTiles.FindAll(position => IsVisible(site, position));

        internal IReadOnlyList<Vector2Int> GetVisibleHotPoints(Vector2Int position)
        {
            if (!visibleHotPoints.TryGetValue(position, out var visible))
            {
                visible = hotPoints.FindAll(point => IsVisible(position, point));
                visibleHotPoints.Add(position, visible);
            }
            return visible;
        }

        internal Vector2Int FindBombEvacuationTile(Vector2Int position, Vector2Int bomb, int safeDistanceSquared)
        {
            Vector2Int farthest = position;
            int farthestDistance = (position - bomb).sqrMagnitude;
            Vector2Int? closestSafe = null;
            int closestDistance = int.MaxValue;
            // MoveAwaySite evaluates visible tiles in the order of the original map file.
            foreach (var tile in data.tiles)
            {
                var candidate = new Vector2Int(tile.x, tile.y);
                if (tile.path == 0 || !IsVisible(position, candidate))
                    continue;
                int distanceFromBomb = (candidate - bomb).sqrMagnitude;
                if (distanceFromBomb > farthestDistance)
                {
                    farthestDistance = distanceFromBomb;
                    farthest = candidate;
                }
                int travel = (candidate - position).sqrMagnitude;
                if (distanceFromBomb > safeDistanceSquared && travel < closestDistance)
                {
                    closestDistance = travel;
                    closestSafe = candidate;
                }
            }
            return closestSafe ?? farthest;
        }

        internal Vector2Int NearestBombSite(Vector2Int position)
        {
            Vector2Int closest = zones[1][0];
            int distance = (closest - position).sqrMagnitude;
            for (int index = 1; index <= 2; index++)
            {
                foreach (Vector2Int site in zones[index])
                {
                    int candidate = (site - position).sqrMagnitude;
                    if (candidate >= distance)
                        continue;
                    closest = site;
                    distance = candidate;
                }
            }
            return closest;
        }

        internal IReadOnlyList<LegacyFpsTacticOption> GetTacticOptions(bool defense) =>
            defense ? defenseOptions : offenseOptions;

        internal Tactic GetTactic(bool defense, int? tacticId)
        {
            if (!tacticId.HasValue)
                return (defense ? data.defense : data.offense)[0];
            return FindTactic(defense, tacticId.Value)
                ?? throw new ArgumentException($"Unknown original {Name} tactic {tacticId.Value} for the selected side.", nameof(tacticId));
        }

        internal Tactic FindTactic(bool defense, int tacticId)
        {
            foreach (Tactic tactic in defense ? data.defense : data.offense)
                if (tactic.id == tacticId)
                    return tactic;
            return null;
        }

        private IReadOnlyList<LegacyFpsTacticOption> BuildTacticOptions(Tactic[] tactics, bool defense)
        {
            var result = new LegacyFpsTacticOption[tactics.Length];
            for (int index = 0; index < result.Length; index++)
            {
                Tactic tactic = tactics[index];
                foreach (TacticPlayer player in tactic.players)
                    foreach (Order order in player.orders)
                    {
                        if (order.kind == 1 && (order.aimTarget == null ||
                            (uint)order.aimTarget.x >= (uint)Width || (uint)order.aimTarget.y >= (uint)Height))
                            throw new InvalidOperationException($"Missing or invalid aim point in {Name} tactic {tactic.id}.");
                        if (order.IsThrow && (order.throwTarget == null ||
                            (uint)order.throwTarget.x >= (uint)Width || (uint)order.throwTarget.y >= (uint)Height))
                            throw new InvalidOperationException($"Missing or invalid throw destination in {Name} tactic {tactic.id}.");
                    }
                result[index] = new LegacyFpsTacticOption(tactic.id, tactic.name, defense);
            }
            return Array.AsReadOnly(result);
        }

        [Serializable]
        private sealed class MapData
        {
            public string name = "";
            public int width = 0;
            public int height = 0;
            public Tile[] tiles = Array.Empty<Tile>();
            public Tactic[] defense = Array.Empty<Tactic>();
            public Tactic[] offense = Array.Empty<Tactic>();
        }

        [Serializable]
        private sealed class Tile
        {
            public int x = 0;
            public int y = 0;
            public int path = 0;
            public int zone = 0;
            public bool cover = false;
            public bool hotPoint = false;
        }

        [Serializable]
        internal sealed class Tactic
        {
            public int id = 0;
            public string name = "";
            public int tempo = 0;
            public TacticPlayer[] players = Array.Empty<TacticPlayer>();
        }

        [Serializable]
        internal sealed class TacticPlayer
        {
            public int slot = 0;
            public Order[] orders = Array.Empty<Order>();
        }

        [Serializable]
        internal sealed class Order
        {
            public int kind = 0;
            public int x = 0;
            public int y = 0;
            public int wait = 0;
            // TacticsAction._params describe the target, independently of the player's waypoint.
            public OrderTarget aimTarget = null;
            public OrderTarget throwTarget = null;

            public Vector2Int Position => new Vector2Int(x, y);
            public bool IsThrow => (LegacyFpsUtility)kind is LegacyFpsUtility.Flashbang or LegacyFpsUtility.Grenade or LegacyFpsUtility.Smoke;
        }

        [Serializable]
        internal sealed class OrderTarget
        {
            public int x = 0;
            public int y = 0;
        }
    }
}
