using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace ESportsClub.Simulation
{
    // Original ModChampionObstacleManager and ModChampionDistributionManager asset orders.
    [Serializable]
    internal sealed class LegacyCareerChessCatalog
    {
        public Map[] maps = Array.Empty<Map>();
        public Formation[] formations = Array.Empty<Formation>();

        internal static LegacyCareerChessCatalog Load()
        {
            const string path = "Configuration/LegacyCareerChess";
            TextAsset asset = Resources.Load<TextAsset>(path);
            if (asset == null)
                throw new InvalidOperationException($"Missing original career chess configuration at {path}.");
            return JsonUtility.FromJson<LegacyCareerChessCatalog>(asset.text);
        }

        [Serializable]
        internal sealed class Map
        {
            public string name = "";
            public int width = 0;
            public int height = 0;
            public bool canFlip = false;
            public Shape[] shapes = Array.Empty<Shape>();
        }

        [Serializable]
        internal sealed class Shape
        {
            public bool random = false;
            public bool border = false;
            public int minimum = 0;
            public int maximum = 0;
            public Vector2Int[] positions = Array.Empty<Vector2Int>();
        }

        [Serializable]
        internal sealed class Formation
        {
            public string name = "";
            public int state = 0;
            public Slot[] first = Array.Empty<Slot>();
            public Slot[] second = Array.Empty<Slot>();
        }

        [Serializable]
        internal sealed class Slot
        {
            public int x = 0;
            public int y = 0;
            public int duty = 0;
            public float minimum = 0;
            public float maximum = 0;
            public float[] bonuses = Array.Empty<float>();

            internal Slot At(Vector2Int position) => new Slot
            {
                x = position.x, y = position.y, duty = duty, minimum = minimum, maximum = maximum, bonuses = bonuses
            };

            internal Vector2Int Location => new Vector2Int(x, y);
        }
    }

    internal sealed class LegacyCareerChessTerrain
    {
        private readonly LegacyCareerChessTile[] tiles;
        internal string Name { get; }
        internal int Width { get; }
        internal int Height { get; }
        internal IReadOnlyList<LegacyCareerChessTile> Tiles { get; }
        internal Vector2Int? TowerOrigin { get; private set; }

        internal LegacyCareerChessTerrain(LegacyCareerChessCatalog.Map map, Random random, LegacyCareerChessEventInput input)
        {
            Name = map.name;
            Width = map.width;
            Height = map.height;
            tiles = new LegacyCareerChessTile[Width * Height];

            foreach (var shape in map.shapes)
            {
                foreach (Vector2Int cell in shape.positions)
                {
                    if (!shape.random)
                        tiles[Index(cell)] |= LegacyCareerChessTile.Obstacle;
                    if (shape.border)
                        tiles[Index(cell)] |= LegacyCareerChessTile.Border;
                }
            }

            foreach (var shape in map.shapes)
                if (shape.random)
                    PlaceRandomCopies(shape, random);

            if (map.canFlip && Roll(random, 0, 2) == 1)
                FlipObstacles();

            if (input.DefenderHasTower)
                PlaceTower(input.AttackingSide, input.Lane);

            Tiles = Array.AsReadOnly(tiles);
        }

        internal bool CanEnter(Vector2Int cell) => (uint)cell.x < Width && (uint)cell.y < Height
            && tiles[Index(cell)] == LegacyCareerChessTile.Ground;
        internal int Index(Vector2Int cell) => cell.y * Width + cell.x;

        private void PlaceRandomCopies(LegacyCareerChessCatalog.Shape shape, Random random)
        {
            int count = Roll(random, shape.minimum, shape.maximum + 1);
            Vector2Int min = shape.positions[0];
            Vector2Int max = min;
            foreach (Vector2Int cell in shape.positions)
            {
                min = Vector2Int.Min(min, cell);
                max = Vector2Int.Max(max, cell);
            }
            Vector2Int bounds = max - min + 2 * Vector2Int.one;
            for (int index = 0; index < count; index++)
            {
                var origins = new List<Vector2Int>();
                for (int x = 0; x <= Width - bounds.x; x++)
                    for (int y = 0; y <= Height - bounds.y; y++)
                        if (IsAreaEmpty(x, y, bounds))
                            origins.Add(new Vector2Int(x, y));

                if (origins.Count == 0)
                    return;
                Vector2Int origin = origins[Roll(random, 0, origins.Count)] - min + Vector2Int.one;
                foreach (Vector2Int cell in shape.positions)
                    tiles[Index(origin + cell)] |= LegacyCareerChessTile.Obstacle;
            }
        }

        private bool IsAreaEmpty(int x, int y, Vector2Int bounds)
        {
            for (int column = x; column < x + bounds.x; column++)
                for (int row = y; row < y + bounds.y; row++)
                    if (!CanEnter(new Vector2Int(column, row)))
                        return false;
            return true;
        }

        // The original flips occupied cells in x-major order with their original asymmetric overwrite behavior.
        private void FlipObstacles()
        {
            var occupied = new List<Vector2Int>();
            for (int x = 0; x < Width; x++)
                for (int y = 0; y < Height; y++)
                {
                    var cell = new Vector2Int(x, y);
                    if (!CanEnter(cell))
                        occupied.Add(cell);
                }

            foreach (Vector2Int cell in occupied)
            {
                tiles[Index(cell)] &= ~LegacyCareerChessTile.Obstacle;
                tiles[Index(new Vector2Int(Width - 1 - cell.x, cell.y))] |= LegacyCareerChessTile.Obstacle;
            }
        }

        private void PlaceTower(int attackerSide, LegacyCareerChessLane lane)
        {
            int x = attackerSide == 0 ? Width - 3 : 2;
            int y = lane == LegacyCareerChessLane.Top ? Height - 3 : lane == LegacyCareerChessLane.Bottom ? 1 : Height / 2;
            TowerOrigin = new Vector2Int(x, y);
            for (int column = x; column < x + 2; column++)
                for (int row = y; row < y + 2; row++)
                {
                    int index = Index(new Vector2Int(column, row));
                    tiles[index] = (tiles[index] & ~LegacyCareerChessTile.Obstacle) | LegacyCareerChessTile.Tower;
                }
        }

        internal static int Roll(Random random, int lower, int upper) =>
            lower == upper ? lower : lower + random.Next() % (upper - lower);

        internal static float Roll(Random random, float lower, float upper) =>
            lower == upper ? lower : lower + (float)random.NextDouble() * (upper - lower);
    }
}
