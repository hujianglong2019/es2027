using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed class LegacyCareerChessStage : IDisposable
    {
        private const string AssetsPath = "PlayerCareer/Chess/";
        private const int SceneLayer = 31;
        private static readonly Vector3 StageOrigin = new Vector3(-3000, -1500, 3000);
        private static readonly Color MoveColor = new Color(0, .904f, .985f, .373f);
        private static readonly Color AttackColor = new Color(1f, .2f, .26f, .48f);
        private static readonly Color RangeColor = new Color(1f, .27f, .24f, .16f);
        private static readonly Color AreaColor = new Color(1f, .85f, .18f, .34f);
        private static readonly Color FocusColor = new Color(1f, .95f, .48f, .96f);
        private static readonly Color PathColor = new Color(.94f, .78f, .33f, .72f);

        private readonly GameObject stage;
        private readonly Camera camera;
        private readonly Mesh grass, dirt;
        private readonly Mesh[] obstacles;
        private readonly Material grassMaterial, dirtMaterial, obstacleMaterial;
        private readonly Sprite tileOutline, shadow, targetZone, redTower, blueTower;
        private readonly Sprite bluePin, redPin, rim;
        private readonly Mesh turnMesh;
        private readonly Material turnMaterial;
        private const float PortraitWidth = .87f;
        private SpriteRenderer[] pins, borders;
        private GameObject[] turnPointers;
        private readonly Dictionary<int, Sprite> heroSprites = new Dictionary<int, Sprite>();
        private readonly Dictionary<Vector2Int, SpriteRenderer> marks = new Dictionary<Vector2Int, SpriteRenderer>();
        private GameObject dangerZones;
        private SpriteRenderer[] heroes;
        private SpriteRenderer[] rings;
        private SpriteRenderer towerPortrait;
        private Mesh background;
        // CameraControl looks from (9.5, 10, 0) and rotates another -45 degrees about the board.
        private const float DefaultYaw = -135f, NearDistance = 15f, FarDistance = 20f;
        private static readonly float DefaultPitch = Mathf.Atan2(10f, 9.5f) * Mathf.Rad2Deg;
        private bool frameAction;
        private readonly List<Vector3> visiblePoints = new List<Vector3>();
        private float yaw, distance, overviewDistance;
        private Vector3 center, focus;
        private Vector3 gridOrigin;
        private int width, height;
        private GameObject content;
        private readonly Material portraitMaterial;

        internal RenderTexture Texture { get; }
        private readonly LegacyCareerChessFeedback feedback;

        internal LegacyCareerChessStage()
        {
            var terrain = Resources.LoadAll<Mesh>(AssetsPath + "Terrain/Terrain_Cubes");
            var props = Resources.LoadAll<Mesh>(AssetsPath + "Terrain/Cube_Props");
            grass = MeshByName(terrain, "Grass_01");
            dirt = MeshByName(terrain, "Dirt");
            obstacles = new[] { MeshByName(props, "Tree_01"), MeshByName(props, "Props_Rock"), MeshByName(props, "Bush") };
            portraitMaterial = new Material(Resources.Load<Shader>(AssetsPath + "chess_portrait"));
            grassMaterial = Resources.Load<Material>(AssetsPath + "Terrain/Grass");
            dirtMaterial = Resources.Load<Material>(AssetsPath + "Terrain/Dirt");
            obstacleMaterial = Resources.Load<Material>(AssetsPath + "Terrain/Props");
            var atlas = Resources.LoadAll<Sprite>("PlayerCareer/CareerUI");
            tileOutline = atlas.Single(sprite => sprite.name == "bg_gezi");
            bluePin = atlas.Single(sprite => sprite.name == "bg_heroblue");
            redPin = atlas.Single(sprite => sprite.name == "bg_herored");
            rim = Resources.LoadAll<Sprite>("PlayerCareer/CareerUI2").Single(sprite => sprite.name == "kuang_yuan3");
            turnMesh = Resources.Load<GameObject>(AssetsPath + "turn_tip").GetComponentInChildren<MeshFilter>(true).sharedMesh;
            turnMaterial = new Material(portraitMaterial) { color = new Color(1f, .683f, 0f) };
            targetZone = Resources.LoadAll<Sprite>("PlayerCareer/CareerUI2").Single(sprite => sprite.name == "bg_16");
            shadow = Resources.Load<Sprite>(AssetsPath + "Terrain/shadow_1");
            blueTower = Resources.Load<Sprite>(AssetsPath + "Terrain/tower_blue");
            redTower = Resources.Load<Sprite>(AssetsPath + "Terrain/tower_red");

            stage = NewObject("Original Career Chess Terrain and Pieces", null, StageOrigin);
            camera = NewObject("Original Career Chess Camera", stage.transform, Vector3.zero).AddComponent<Camera>();
            camera.enabled = SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.16f, .24f, .27f);
            camera.cullingMask = 1 << SceneLayer;
            camera.fieldOfView = 30f;
            camera.nearClipPlane = .1f;
            camera.farClipPlane = 90f;
            Texture = new RenderTexture(1600, 900, 24)
            {
                name = "Career Chess Terrain",
                antiAliasing = camera.enabled ? 2 : 1
            };
            camera.targetTexture = Texture;
            Light("WarChess key light", new Vector3(50f, -165f, 0f), .9f);
            Light("WarChess fill light", new Vector3(23.416f, -230.025f, -336.566f), .58f);
            feedback = new LegacyCareerChessFeedback(stage.transform, Point);
            stage.SetActive(false);
        }

        internal void SetVisible(bool visible)
        {
            if (!visible)
                feedback.Clear();
            stage.SetActive(visible);
        }

        internal void Observe(LegacyCareerChessBoard battle, LegacyCareerChessFrame frame, bool skip) =>
            feedback.Observe(battle, frame, heroes, rings, skip);

        internal bool Charging => feedback.Charging;
        internal bool Striking => feedback.Striking;
        internal void BeginCharge(LegacyCareerChessBoard battle, LegacyCareerChessFrame frame, int index) =>
            feedback.BeginCharge(battle, frame, index, heroes[index], rings[index]);

        internal void PlayRetreat() => feedback.Retreat();

        internal void FadeRetreat(int index, float alpha)
        {
            rings[index].gameObject.SetActive(false);
            turnPointers[index].SetActive(false);
            TintHero(index, new Color(1, 1, 1, alpha));
        }

        internal bool Animate(float seconds) => feedback.Animate(seconds);

        internal Vector2 PortraitViewport(int index, float offset = 0f) =>
            camera.WorldToViewportPoint(heroes[index].transform.position + Vector3.up * offset);

        internal int TerrainCellCount { get; private set; }

        internal void Build(LegacyCareerChessFrame frame, LegacyCareerChessBoard battle)
        {
            feedback.Clear();
            if (content != null)
            {
                content.SetActive(false);
                Object.Destroy(content);
            }
            content = NewObject("Career Chess Battlefield", stage.transform, StageOrigin);
            marks.Clear();
            (width, height) = (frame.Width, frame.Height);
            float originX = -(width / 2) + .5f, originZ = -(height / 2) + .5f;
            gridOrigin = StageOrigin + new Vector3(originX, 0, originZ);

            overviewDistance = Mathf.Clamp(Mathf.Max(width * 1.52f, height * 1.95f), 15.3f, FarDistance);
            focus = center = Point(new Vector2((width - 1) * .5f, (height - 1) * .5f), .36f);
            towerPortrait = null;

            var board = NewObject("Original Grass, Dirt and Obstacle Meshes", content.transform, StageOrigin).transform;
            dangerZones = NewObject("Career Chess Danger Zones", board, StageOrigin);
            dangerZones.SetActive(false);
            TerrainCellCount = 0;
            Vector2Int? tower = null;
            for (int y = -3; y < height + 3; y++)
                for (int x = -3; x < width + 3; x++)
                {
                    var cell = new Vector2Int(x, y);
                    bool onMap = InBounds(cell);
                    var tile = onMap ? frame.Tiles[y * width + x] : LegacyCareerChessTile.Border;
                    bool border = (tile & LegacyCareerChessTile.Border) != 0;
                    bool isTower = (tile & LegacyCareerChessTile.Tower) != 0;
                    bool obstacle = (tile & LegacyCareerChessTile.Obstacle) != 0;
                    int variant = (x + 3) * 19 + (y + 3) * 23;

                    bool isDirt = isTower || variant % 11 == 0;
                    MeshObject(onMap ? $"Career Chess Terrain {x} {y}" : "Original Background Terrain",
                        board, isDirt ? dirt : grass, isDirt ? dirtMaterial : grassMaterial, Point(cell, -.5f));
                    if (onMap)
                        TerrainCellCount++;
                    if (!border)
                        Surface("Original Board Cell Outline", board, tileOutline, Point(cell, .012f), .84f,
                            new Color(.319f, .904f, .173f, .55f));
                    if (tile == LegacyCareerChessTile.Ground && battle.InDanger(cell))
                    {
                        bool towerRange = battle.InTowerRange(cell);
                        Surface(towerRange ? "Tower Range" : "Defender Zone", dangerZones.transform,
                            tileOutline, Point(cell, .052f), .98f, towerRange
                                ? new Color(1f, .1f, .12f, .98f) : new Color(1f, .53f, .05f, .98f));
                    }
                    if (isTower && !tower.HasValue)
                        tower = cell;
                    if (obstacle || border && variant % 13 == 0)
                    {
                        int index = variant % obstacles.Length;
                        var prop = MeshObject("Original Chess Obstacle", board, obstacles[index], obstacleMaterial, Point(cell, -.24f));
                        prop.transform.localScale = Vector3.one * (index == 0 ? 1f : 1.5f);
                    }
                }

            ExtendTerrain(board);
            if (tower.HasValue)
            {
                var coordinate = new Vector2(tower.Value.x + .5f, tower.Value.y + .5f);
                Surface("Original Tower Shadow", board, shadow, Point(coordinate, .016f), 1.5f, Color.white);
                towerPortrait = Billboard("Original Defense Tower", board, frame.AttackingSide == 0 ? redTower : blueTower,
                    Point(coordinate, .81f), 1.46f, Color.white);
            }

            heroes = new SpriteRenderer[frame.Pieces.Count];
            rings = new SpriteRenderer[heroes.Length];
            pins = new SpriteRenderer[heroes.Length];
            borders = new SpriteRenderer[heroes.Length];
            turnPointers = new GameObject[heroes.Length];
            var pieces = NewObject("Original Chess Hero Portraits", content.transform, StageOrigin).transform;
            for (int index = 0; index < frame.Pieces.Count; index++)
            {
                var piece = frame.Pieces[index];
                heroes[index] = Billboard($"Career Chess Hero {piece.Side} {piece.Participant.Position}", pieces,
                    Hero(piece.Participant.HeroId), Point(piece.Location, LegacyCareerChessFeedback.Height), PortraitWidth, Color.white);
                heroes[index].sharedMaterial = portraitMaterial;
                heroes[index].sortingOrder = 1;
                AttachMarker(index, piece.Side);
                rings[index] = Surface($"Career Chess Side Marker {piece.Side} {piece.Participant.Position}", pieces, shadow,
                    Point(piece.Location, .029f), 1.03f, Color.white);
            }
            ResetView();
            frameAction = true;
            distance = NearDistance;
        }

        private void AttachMarker(int index, int side)
        {
            // The face, side pin, frame and turn pointer move as one during a walk or lunge.
            var parent = heroes[index].transform;
            parent.gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>().sortingOrder = 1;
            float scale = 1f / parent.localScale.x;
            SpriteRenderer Layer(string name, Sprite sprite, float width, float offset, int order)
            {
                var layer = MakeSprite(name, parent, sprite, parent.position, width * scale, Color.white);
                layer.transform.localPosition = Vector3.up * (offset * scale);
                layer.sharedMaterial = portraitMaterial;
                layer.sortingOrder = order;
                return layer;
            }
            pins[index] = Layer("Original Chess Side Pin", side == 0 ? bluePin : redPin, .98f, -.126f, -1);
            borders[index] = Layer("Original Chess Rim", rim, .92f, 0, 0);
            var tip = MeshObject("Original Chess Turn Pointer", parent, turnMesh, turnMaterial, parent.position);
            tip.transform.localPosition = new Vector3(0, .96f, 0) * scale;
            tip.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            tip.transform.localScale = new Vector3(.56f, .56f, .2f) * scale;
            tip.GetComponent<MeshRenderer>().sortingOrder = 2;
            turnPointers[index] = tip;
            tip.SetActive(false);
        }

        private void TintHero(int index, Color color)
        {
            heroes[index].color = borders[index].color = pins[index].color = color;
        }

        // Diagonal views see past the decorative border. Batch the distant, non-playable
        // tiles into one mesh and keep them outside picking and movement calculations.
        private void ExtendTerrain(Transform board)
        {
            if (background != null)
                Object.Destroy(background);
            const int margin = 13;
            var tiles = new List<CombineInstance>();
            for (int y = -margin; y < height + margin; y++)
                for (int x = -margin; x < width + margin; x++)
                {
                    if (x >= -3 && x < width + 3 && y >= -3 && y < height + 3)
                        continue;
                    tiles.Add(new CombineInstance
                    {
                        mesh = grass,
                        transform = Matrix4x4.Translate(Point(new Vector2(x, y), -.5f) - StageOrigin)
                    });
                }
            background = new Mesh { name = "Distant Chess Terrain" };
            if ((long)grass.vertexCount * tiles.Count > 65535)
                background.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            background.CombineMeshes(tiles.ToArray());
            MeshObject(background.name, board, background, grassMaterial, StageOrigin);
        }

        internal void FitAction(LegacyCareerChessFrame frame, IReadOnlyList<Vector2Int> targets)
        {
            if (!frameAction)
                return;
            visiblePoints.Clear();
            foreach (var piece in frame.Pieces)
                if (piece.IsAlive)
                {
                    visiblePoints.Add(Point(piece.Location, -.25f));
                    visiblePoints.Add(Point(piece.Location, 2.45f));
                }
            foreach (var tile in targets)
                visiblePoints.Add(Point(tile, .02f));
            PositionCamera();
        }

        internal void ResetView()
        {
            frameAction = false;
            visiblePoints.Clear();
            yaw = DefaultYaw;
            distance = overviewDistance;
            PositionCamera();
        }

        internal void AdjustView(float degrees, float scroll)
        {
            yaw = (yaw + degrees) % 360f;
            if (scroll != 0)
            {
                if (frameAction)
                {
                    distance = Mathf.Lerp(NearDistance, overviewDistance, .4f);
                    frameAction = false;
                    visiblePoints.Clear();
                }
                distance = Mathf.Clamp(distance - scroll * .5f, NearDistance, FarDistance);
            }
            PositionCamera();
        }

        private void PositionCamera()
        {
            var rotation = Quaternion.Euler(DefaultPitch, yaw, 0);
            float follow = frameAction ? 1 : Mathf.InverseLerp(overviewDistance, NearDistance, distance);
            var target = Vector3.Lerp(center, focus, follow);

            // A quarter turn puts the long side along the sight line. Fit the near
            // edge and far HP bars between the action row and the danger banner.
            float tangent = Mathf.Tan(15f * Mathf.Deg2Rad);
            var inverse = Quaternion.Inverse(rotation);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    var corner = new Vector3(x * width * .5f, 0, z * height * .5f);
                    var floor = inverse * (corner - Vector3.up * .36f);
                    var bar = inverse * (corner + Vector3.up * .83f);
                    tangent = Mathf.Max(tangent, -floor.y / (.56f * (overviewDistance + floor.z)));
                    tangent = Mathf.Max(tangent, bar.y / (.52f * (overviewDistance + bar.z)));
                }
            tangent = Mathf.Lerp(tangent, Mathf.Tan(15f * Mathf.Deg2Rad), follow);
            if (frameAction && visiblePoints.Count > 0)
            {
                // Keep both the targets and the combatants visible when an action has a long reach.
                var bounds = new Bounds(inverse * (visiblePoints[0] - focus), Vector3.zero);
                foreach (var point in visiblePoints)
                    bounds.Encapsulate(inverse * (point - focus));
                target += rotation * new Vector3(bounds.center.x, bounds.center.y, 0);
                foreach (var point in visiblePoints)
                {
                    var local = inverse * (point - target);
                    float depth = Mathf.Max(1f, distance + local.z);
                    tangent = Mathf.Max(tangent, Mathf.Abs(local.y) / (.52f * depth));
                    tangent = Mathf.Max(tangent, Mathf.Abs(local.x) / (.8f * camera.aspect * depth));
                }
            }
            camera.transform.SetPositionAndRotation(target - rotation * Vector3.forward * distance, rotation);
            camera.fieldOfView = 2f * Mathf.Atan(tangent) * Mathf.Rad2Deg;
            foreach (var hero in heroes)
                hero.transform.rotation = rotation;
            if (towerPortrait != null)
                towerPortrait.transform.rotation = rotation;
        }

        internal void RenderPieces(LegacyCareerChessFrame frame, Func<LegacyCareerChessPiece, bool> alive)
        {
            if (frame.ActivePiece != null)
            {
                focus = Point(frame.ActivePiece.Location, .36f);
                if (!frameAction && distance < overviewDistance)
                    PositionCamera();
            }
            for (int index = 0; index < frame.Pieces.Count; index++)
            {
                var piece = frame.Pieces[index];
                bool visible = alive(piece);
                heroes[index].gameObject.SetActive(visible);
                rings[index].gameObject.SetActive(visible);
                if (!visible)
                    continue;
                turnPointers[index].SetActive(index == frame.ActiveIndex);
                heroes[index].transform.position = Point(piece.Location, LegacyCareerChessFeedback.Height);
                var ring = rings[index];
                ring.transform.position = Point(piece.Location, .029f);
                ring.color = new Color(1, 1, 1, index == frame.ActiveIndex ? .95f : .7f);
            }
        }

        internal void HighlightMoves(IReadOnlyList<Vector2Int> cells, IReadOnlyList<Vector2Int> path, bool showDanger)
        {
            dangerZones.SetActive(showDanger);
            for (int i = 0; i < heroes.Length; i++)
                TintHero(i, Color.white);
            foreach (var mark in marks.Values)
                mark.gameObject.SetActive(false);
            foreach (var cell in cells)
                ShowMark(cell, MoveColor);
            if (path != null)
                foreach (var step in path)
                    ShowMark(step, PathColor);
        }

        internal void HighlightSkill(LegacyCareerChessFrame frame, float? range, IReadOnlyList<Vector2Int> targets,
            Vector2Int? focus, float area, IReadOnlyList<Vector2Int> recipients)
        {
            dangerZones.SetActive(false);
            foreach (var mark in marks.Values)
                mark.gameObject.SetActive(false);
            if (range.HasValue)
                Shade(frame.ActivePiece.Location, range.Value, RangeColor);
            if (focus.HasValue && area > 0)
                Shade(focus.Value, area, AreaColor);
            for (int i = 0; i < heroes.Length; i++)
            {
                var piece = frame.Pieces[i];
                if (!piece.IsAlive)
                    continue;
                bool selectable = targets.Contains(piece.Location);
                TintHero(i, selectable ? Color.white : new Color(.4f, .4f, .4f));
                if (selectable)
                    ShowMark(piece.Location, piece.Side == frame.ActivePiece.Side ? MoveColor : AttackColor);
            }
            foreach (var cell in recipients)
                ShowMark(cell, PathColor);
            if (focus.HasValue)
                ShowMark(focus.Value, FocusColor);
        }

        private void Shade(Vector2Int center, float radius, Color color)
        {
            for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                {
                    var cell = new Vector2Int(x, y);
                    if ((cell - center).sqrMagnitude <= radius * radius)
                        ShowMark(cell, color);
                }
        }

        internal bool TryPick(Vector2 viewport, out Vector2Int cell)
        {
            var ray = camera.ViewportPointToRay(viewport);
            var plane = new Plane(Vector3.up, StageOrigin + Vector3.up * .02f);
            if (!plane.Raycast(ray, out float distance))
            {
                cell = default;
                return false;
            }
            Vector3 local = ray.GetPoint(distance) - gridOrigin;
            cell = new Vector2Int(Mathf.RoundToInt(local.x), Mathf.RoundToInt(local.z));
            return InBounds(cell);
        }

        internal Vector2 Viewport(Vector2Int cell, float elevation) => camera.WorldToViewportPoint(Point(cell, elevation));

        internal bool ContainsPortrait(int index, Vector2 point)
        {
            // The portrait faces the camera, so its projected bounds stay axis aligned.
            // A fixed viewport tolerance would pick empty space at the far end of the board.
            var hero = heroes[index];
            if (hero.sprite == null)
                return false;
            var bounds = hero.sprite.bounds;
            Vector2 min = camera.WorldToViewportPoint(hero.transform.TransformPoint(bounds.min));
            Vector2 max = camera.WorldToViewportPoint(hero.transform.TransformPoint(bounds.max));
            return point.x >= min.x && point.x <= max.x && point.y >= min.y && point.y <= max.y;
        }

        internal Sprite Hero(int id)
        {
            if (!heroSprites.TryGetValue(id, out var sprite))
                heroSprites[id] = sprite = Resources.Load<Sprite>(AssetsPath + $"Heroes/hero_{id}");
            return sprite;
        }

        public void Dispose()
        {
            if (camera != null)
                camera.targetTexture = null;
            if (Texture != null)
            {
                Texture.Release();
                Object.Destroy(Texture);
            }
            if (portraitMaterial != null)
                Object.Destroy(portraitMaterial);
            Object.Destroy(turnMaterial);
            if (background != null)
                Object.Destroy(background);
            if (stage != null)
                Object.Destroy(stage);
        }

        private void ShowMark(Vector2Int cell, Color color)
        {
            if (!marks.TryGetValue(cell, out var marker))
                marks[cell] = marker = Surface($"Career Chess Target {cell.x} {cell.y}", content.transform,
                    targetZone, Point(cell, .044f), .92f, color);
            marker.color = color;
            marker.gameObject.SetActive(true);
        }

        private void Light(string name, Vector3 angles, float intensity)
        {
            var light = NewObject(name, stage.transform, StageOrigin).AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = intensity;
            light.cullingMask = 1 << SceneLayer;
            light.transform.rotation = Quaternion.Euler(angles);
        }

        private Vector3 Point(Vector2 cell, float elevation) => gridOrigin + new Vector3(cell.x, elevation, cell.y);
        private bool InBounds(Vector2Int cell) => (uint)cell.x < width && (uint)cell.y < height;
        private static Mesh MeshByName(Mesh[] meshes, string name) => meshes.Single(mesh => mesh.name == name);

        private static GameObject MeshObject(string name, Transform parent, Mesh mesh, Material material, Vector3 position)
        {
            var model = NewObject(name, parent, position);
            model.AddComponent<MeshFilter>().sharedMesh = mesh;
            model.AddComponent<MeshRenderer>().sharedMaterial = material;
            return model;
        }

        private SpriteRenderer Billboard(string name, Transform parent, Sprite sprite, Vector3 position, float width, Color color)
        {
            var renderer = MakeSprite(name, parent, sprite, position, width, color);
            renderer.transform.rotation = camera.transform.rotation;
            return renderer;
        }

        private static SpriteRenderer Surface(string name, Transform parent, Sprite sprite, Vector3 position, float width, Color color)
        {
            var renderer = MakeSprite(name, parent, sprite, position, width, color);
            renderer.transform.rotation = Quaternion.Euler(90f, 0, 0);
            return renderer;
        }

        private static SpriteRenderer MakeSprite(string name, Transform parent, Sprite sprite, Vector3 position, float width, Color color)
        {
            var renderer = NewObject(name, parent, position).AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            if (sprite != null)
                renderer.transform.localScale = Vector3.one * (width / sprite.bounds.size.x);
            return renderer;
        }

        private static GameObject NewObject(string name, Transform parent, Vector3 position)
        {
            var item = new GameObject(name) { layer = SceneLayer };
            item.transform.SetParent(parent, false);
            item.transform.position = position;
            return item;
        }
    }
}
