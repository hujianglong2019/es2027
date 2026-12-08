using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ESportsClub.Simulation
{
    public sealed class LegacyMobaMap
    {
        public enum Lane { TopLane, MidLane, BotLane, Base, None }
        public enum Region { Lane, Jungle }

        public readonly struct Tile
        {
            public readonly Vector2Int Position;
            public readonly Region Region;
            public readonly int Side;

            internal Tile(Vector2Int position, Region region, int side) =>
                (Position, Region, Side) = (position, region, side);
        }

        [Serializable]
        private sealed class MapData
        {
            public string name;
            public int columns, rows;
            public TileData[] tiles;
        }

        [Serializable]
        private sealed class TileData
        {
            public int x, y, position, side;
        }

        public const string Name = "map_v2";
        private const string Resource = "Configuration/LegacyOpening/" + Name;
        private const int Size = 18;
        private const int WalkableCount = 178;
        private readonly Tile?[,] tiles = new Tile?[Size, Size];
        private readonly IReadOnlyList<Vector2Int>[] routes;

        private LegacyMobaMap(MapData data)
        {
            if (data?.name != Name || data.columns != Size || data.rows != Size || data.tiles?.Length != WalkableCount)
                throw new InvalidDataException("The original MOBA map has unexpected dimensions or tile count.");

            var walkable = new List<Tile>(data.tiles.Length);
            foreach (TileData row in data.tiles)
            {
                var position = new Vector2Int(row.x, row.y);
                if (!IsOnBoard(position) || tiles[row.x, row.y].HasValue || row.position is < 0 or > 1 ||
                    row.side is < 0 or > 1)
                    throw new InvalidDataException($"Invalid original MOBA tile at {position}.");

                var tile = new Tile(position, (Region)row.position, row.side);
                tiles[row.x, row.y] = tile;
                walkable.Add(tile);
            }

            WalkableTiles = walkable.AsReadOnly();
            routes = CreateRoutes();
        }

        public int Columns => Size;
        public int Rows => Size;
        public IReadOnlyList<Tile> WalkableTiles { get; }

        public static LegacyMobaMap LoadOriginal()
        {
            TextAsset source = Resources.Load<TextAsset>(Resource);
            if (source == null)
                throw new FileNotFoundException("The original MOBA map resource is missing.", Resource);
            return new LegacyMobaMap(JsonUtility.FromJson<MapData>(source.text));
        }

        public Tile? GetTile(Vector2Int position) =>
            IsOnBoard(position) ? tiles[position.x, position.y] : null;

        public IReadOnlyList<Vector2Int> GetLanePath(Lane lane)
        {
            if ((uint)lane >= routes.Length)
                throw new ArgumentOutOfRangeException(nameof(lane));
            return routes[(int)lane];
        }

        public Lane GetLane(Vector2Int position)
        {
            if (position == new Vector2Int(1, 1) || position == new Vector2Int(16, 16))
                return Lane.Base;
            for (int lane = 0; lane < routes.Length; lane++)
            {
                foreach (Vector2Int step in routes[lane])
                    if (step == position)
                        return (Lane)lane;
            }

            return Lane.None;
        }

        private static bool IsOnBoard(Vector2Int position) =>
            (uint)position.x < Size && (uint)position.y < Size;

        private static IReadOnlyList<Vector2Int>[] CreateRoutes()
        {
            // MobaCoreMap.InitLine lists each lane from team 0's base to team 1's base.
            var top = new List<Vector2Int>(27);
            for (int y = 1; y <= 12; y++)
                top.Add(new Vector2Int(1, y));
            for (int x = 2; x <= 4; x++)
                top.Add(new Vector2Int(x, x + 11));
            for (int x = 5; x <= 16; x++)
                top.Add(new Vector2Int(x, 16));

            var mid = new List<Vector2Int>(16);
            for (int coordinate = 1; coordinate <= 16; coordinate++)
                mid.Add(new Vector2Int(coordinate, coordinate));

            var bot = new List<Vector2Int>(top.Count);
            foreach (Vector2Int step in top)
                bot.Add(new Vector2Int(step.y, step.x));

            return new[] { top.AsReadOnly(), mid.AsReadOnly(), bot.AsReadOnly() };
        }
    }
}
