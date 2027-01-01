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
        private static readonly Color MoveColor = new Color32(3, 168, 247, 95);
        private static readonly Color BlockedColor = new Color32(232, 22, 13, 95);
        private static readonly Color AttackColor = new Color(1f, .2f, .26f, .48f);
        private static readonly Color RangeColor = new Color(1f, .091f, 0);
        private static readonly Color AreaColor = new Color(1f, .8482758f, 0);
        private static readonly Color PathColor = new Color(.94f, .78f, .33f, .72f);

        private readonly GameObject stage;
        private readonly Camera camera;
        private readonly Mesh grass, dirt;
        private readonly Mesh[] obstacles;
        private readonly Material grassMaterial, dirtMaterial, obstacleMaterial;
        private readonly Sprite tileOutline, shadow, targetZone, redTower, blueTower;
        private readonly Sprite bluePin, redPin, rim;
        private readonly Mesh turnMesh;
        private readonly Material turnMaterial, circleMaterial;
        private readonly MaterialPropertyBlock circleProperties = new MaterialPropertyBlock();
        private readonly SpriteRenderer castRange, effectArea;
        private const float PortraitWidth = .87f;
        private SpriteRenderer[] pins, borders;
        private GameObject[] turnPointers;
        private readonly Dictionary<int, Sprite> heroSprites = new Dictionary<int, Sprite>();
        private readonly Dictionary<Vector2Int, SpriteRenderer> marks = new Dictionary<Vector2Int, SpriteRenderer>();
        private GameObject dangerZones;
        private SpriteRenderer[] heroes;
        private TargetArrows[] selections;
        private readonly GameObject selectionPrefab = Resources.Load<GameObject>(AssetsPath + "Feedback/Select");

        // EMMobaWarChessRoleRender tweens the four ground arrows, separately from the HUD.
        // Attack on that prefab is a disabled renderer with a hit box. The board handles picking.
        private sealed class TargetArrows
        {
            private readonly Transform mark;
            private readonly Vector3 size;
            private bool shown;
            private float scale, start, time;

            internal TargetArrows(GameObject prefab, Transform parent, int index)
            {
                mark = Object.Instantiate(prefab, parent, false).transform;
                mark.name = "Original Chess Target Arrows " + index;
                size = mark.localScale;
                Hide();
            }

            internal void Hide()
            {
                mark.gameObject.SetActive(false);
                mark.localScale = Vector3.zero;
                scale = 0;
                shown = false;
            }

            internal void Aim(bool visible, Vector3 position)
            {
                if (visible) mark.position = position;
                if (visible == shown) return;
                shown = visible;
                start = scale;
                time = 0;
                if (visible) mark.gameObject.SetActive(true);
            }

            internal void Tick(float seconds)
            {
                if (!mark.gameObject.activeSelf || time >= 1) return;
                time = Mathf.Min(1, time + seconds / .1f);
                scale = Mathf.Lerp(start, shown ? 1 : 0, 1 - (1 - time) * (1 - time));
                mark.localScale = size * scale;
                if (!shown && time >= 1) Hide();
            }
        }
        private SpriteRenderer[] rings;
        private SpriteRenderer towerPortrait, towerShadow;
        private Vector3 towerCenter, towerShadowScale;
        private float towerPhase;
        private readonly List<Mesh> background = new List<Mesh>();
        private readonly Sprite white, walkFrame, hoverFrame;
        private readonly Sprite[] pathTiles;
        private readonly List<SpriteRenderer> route = new List<SpriteRenderer>();
        // CameraControl looks from (9.5, 10, 0) and rotates another -45 degrees about the board.
        private const float DefaultYaw = -135f, NearDistance = 15f, FarDistance = 20f;
        private static readonly float DefaultPitch = Mathf.Atan2(10f, 9.5f) * Mathf.Rad2Deg;
        private bool frameAction, manualZoom;
        private int viewIndex;
        private readonly List<Vector3> visiblePoints = new List<Vector3>();
        private readonly List<(Vector3 Point, float Radius)> pickPoints = new();
        private Vector2 cardExtent;
        private float yaw, distance, overviewDistance;
        private Vector3 center, focus;
        private Vector3 gridOrigin;
        private int width, height;
        private GameObject content;
        private readonly Material portraitMaterial;

        internal RenderTexture Texture { get; }
        internal Texture2D EdgeFade { get; }
        private readonly LegacyCareerChessFeedback feedback;

        internal LegacyCareerChessStage(Sprite targetTile)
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
            targetZone = targetTile;
            walkFrame = atlas.Single(sprite => sprite.name == "kuang_12");
            hoverFrame = atlas.Single(sprite => sprite.name == "kuang_13");
            pathTiles = Enumerable.Range(0, 4).Select(i => atlas.Single(sprite => sprite.name == $"path_{i}")).ToArray();
            var pixel = Texture2D.whiteTexture;
            white = Sprite.Create(pixel, new Rect(0, 0, pixel.width, pixel.height), Vector2.one * .5f, 1);
            shadow = Resources.Load<Sprite>(AssetsPath + "Terrain/shadow_1");
            blueTower = Resources.Load<Sprite>(AssetsPath + "Terrain/tower_blue");
            redTower = Resources.Load<Sprite>(AssetsPath + "Terrain/tower_red");

            stage = NewObject("Original Career Chess Terrain and Pieces", null, StageOrigin);
            circleMaterial = new Material(Resources.Load<Shader>(AssetsPath + "MapCircle"));
            castRange = MakeCircle("Original Chess Cast Range", RangeColor, -1);
            effectArea = MakeCircle("Original Chess Effect Area", AreaColor, 0);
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
            EdgeFade = MakeEdgeFade();
            Light("WarChess key light", new Vector3(50f, -165f, 0f), 1f);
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
        internal bool Striking => feedback.Striking || feedback.FiringTower;
        internal bool FiringTower => feedback.FiringTower;
        internal void BeginTowerShot(LegacyCareerChessAttack hit) =>
            feedback.BeginTowerShot(hit, towerPortrait.transform.position + Vector3.up * (2.37f - .3f));
        internal void BeginCharge(LegacyCareerChessBoard battle, LegacyCareerChessFrame frame, int index) =>
            feedback.BeginCharge(battle, frame, index, heroes[index], rings[index]);

        internal void PlayRetreat() => feedback.Retreat();

        internal void FadeRetreat(int index, float alpha)
        {
            rings[index].gameObject.SetActive(false);
            turnPointers[index].SetActive(false);
            TintHero(index, new Color(1, 1, 1, alpha));
        }

        internal bool Animate(float seconds)
        {
            if (towerPortrait != null)
            {
                towerPhase = Mathf.Repeat(towerPhase + seconds, 4f);
                float t = Mathf.PingPong(towerPhase * .5f, 1f);
                float lift = t * (2 - t);
                towerPortrait.transform.position = towerCenter + Vector3.up * (.19f * lift);
                towerShadow.transform.localScale = towerShadowScale * Mathf.Lerp(1f, .7f / .75f, lift);
            }
            if (selections != null)
                foreach (var arrows in selections) arrows?.Tick(seconds);
            return feedback.Animate(seconds);
        }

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
            route.Clear();
            castRange.gameObject.SetActive(false);
            effectArea.gameObject.SetActive(false);
            (width, height) = (frame.Width, frame.Height);
            float originX = -(width / 2) + .5f, originZ = -(height / 2) + .5f;
            gridOrigin = StageOrigin + new Vector3(originX, 0, originZ);

            overviewDistance = Mathf.Clamp(Mathf.Max(width * 1.52f, height * 1.95f), 15.3f, FarDistance);
            focus = center = Point(new Vector2((width - 1) * .5f, (height - 1) * .5f), .36f);
            towerPortrait = towerShadow = null;

            var board = NewObject("Original Grass, Dirt and Obstacle Meshes", content.transform, StageOrigin).transform;
            dangerZones = NewObject("Career Chess Danger Zones", board, StageOrigin);
            dangerZones.SetActive(false);
            TerrainCellCount = 0;
            Vector2Int? tower = null;
            var scenery = new System.Random(137 * width + height);
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    var cell = new Vector2Int(x, y);
                    var tile = frame.Tiles[y * width + x];
                    bool border = (tile & LegacyCareerChessTile.Border) != 0;
                    bool isTower = (tile & LegacyCareerChessTile.Tower) != 0;
                    bool obstacle = (tile & LegacyCareerChessTile.Obstacle) != 0;
                    bool isDirt = isTower || scenery.Next(6) == 0;
                    MeshObject($"Career Chess Terrain {x} {y}",
                        board, isDirt ? dirt : grass, isDirt ? dirtMaterial : grassMaterial, Point(cell, -.5f));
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
                    if (obstacle || border && scenery.NextDouble() < .2)
                    {
                        int index = obstacle ? scenery.Next(obstacles.Length) : 0;
                        float scale = index == 0 ? 1f : 1.5f * (.8f + .4f * (float)scenery.NextDouble());
                        var prop = MeshObject("Original Chess Obstacle", board, obstacles[index], obstacleMaterial,
                            Point(cell, index == 0 ? -.5f : -.75f));
                        prop.transform.localScale = Vector3.one * scale;
                    }
                }

            BuildBoundary(board);
            ExtendTerrain(board, scenery);
            if (tower.HasValue)
            {
                var coordinate = new Vector2(tower.Value.x + .5f, tower.Value.y + .5f);
                towerShadow = Surface("Original Tower Shadow", board, shadow, Point(coordinate, .016f), 1.5f, Color.white);
                towerShadowScale = towerShadow.transform.localScale;
                // The billboard centre sits .3 above the original tower root (.51 to .70 over two seconds).
                towerPhase = 0f;
                towerCenter = Point(coordinate, .81f);
                towerPortrait = Billboard("Original Defense Tower", board, frame.AttackingSide == 0 ? redTower : blueTower,
                    towerCenter, 1.46f, Color.white);
            }

            heroes = new SpriteRenderer[frame.Pieces.Count];
            rings = new SpriteRenderer[heroes.Length];
            pins = new SpriteRenderer[heroes.Length];
            borders = new SpriteRenderer[heroes.Length];
            turnPointers = new GameObject[heroes.Length];
            selections = new TargetArrows[heroes.Length];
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

        // The original camera darkens the top and bottom with size .8 and softness .4.
        // A one-column alpha ramp leaves UI and combat text out of the camera effect.
        private static Texture2D MakeEdgeFade()
        {
            const int height = 256;
            var strip = new Texture2D(1, height, TextureFormat.RGBA32, false)
            {
                name = "Career Chess Edge Fade", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            for (int y = 0; y < height; y++)
            {
                float edge = Mathf.Abs((y + .5f) / height - .5f) * Mathf.Sqrt(2);
                float alpha = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.4f, .8f, edge));
                strip.SetPixel(0, y, new Color(0, 0, 0, alpha));
            }
            strip.Apply(false, true);
            return strip;
        }

        // EMMobaWarChessBorder stretches a white strip and the line_1 glow around the map.
        // Both lie just above the ground, below the target marks and portraits.
        private void BuildBoundary(Transform board)
        {
            var glow = Resources.LoadAll<Sprite>("PlayerCareer/CareerUI").Single(sprite => sprite.name == "line_1");
            void Edge(Vector2 cell, float length, float angle)
            {
                var line = Surface("Original Chess Boundary", board, white, Point(cell, .01f), length,
                    new Color(.35121104f, .85294116f, .7042804f));
                line.transform.rotation = Quaternion.Euler(90f, angle, 0);
                line.transform.localScale = new Vector3(length / white.bounds.size.x, .05f / white.bounds.size.y, 1);
                line.sortingOrder = -1;
                var halo = Surface("Original Chess Boundary Glow", board, glow, Point(cell, .011f), 1,
                    new Color(.35121104f, .85294116f, .7042804f, .39215687f));
                halo.transform.rotation = Quaternion.Euler(90f, angle + 90, 0);
                halo.transform.localScale = new Vector3(1f / glow.bounds.size.x, length / glow.bounds.size.y, 1);
                halo.sortingOrder = -1;
            }
            float midX = (width - 1) * .5f, midY = (height - 1) * .5f;
            Edge(new Vector2(-.5f, midY), height, 90);
            Edge(new Vector2(width - .5f, midY), height, -90);
            Edge(new Vector2(midX, -.5f), width, 0);
            Edge(new Vector2(midX, height - .5f), width, 180);
        }

        private void ClearBackground()
        {
            foreach (var mesh in background)
                Object.Destroy(mesh);
            background.Clear();
        }

        // Batch the non-playable scenery. A private random stream keeps decoration stable
        // after loading a move without consuming the next simulation roll.
        private void ExtendTerrain(Transform board, System.Random scenery)
        {
            ClearBackground();
            // The top corners extend past the original 40x40 field in full-board view.
            const int margin = 25;
            var greens = new List<CombineInstance>();
            var paths = new List<CombineInstance>();
            var forest = new List<CombineInstance>();
            for (int y = -margin; y < height + margin; y++)
                for (int x = -margin; x < width + margin; x++)
                {
                    if (x >= 0 && x < width && y >= 0 && y < height)
                        continue;
                    var position = Point(new Vector2(x, y), -.5f) - StageOrigin;
                    bool path = scenery.Next(6) == 0;
                    (path ? paths : greens).Add(new CombineInstance
                    {
                        mesh = path ? dirt : grass,
                        transform = Matrix4x4.Translate(position)
                    });
                    if (scenery.NextDouble() < .2)
                        forest.Add(new CombineInstance
                        {
                            mesh = obstacles[0],
                            transform = Matrix4x4.TRS(position, Quaternion.identity,
                                Vector3.one * (.8f + (float)scenery.NextDouble() * .7f))
                        });
                }
            void Batch(string name, List<CombineInstance> instances, Material material)
            {
                if (instances.Count == 0)
                    return;
                var mesh = new Mesh { name = name };
                background.Add(mesh);
                if ((long)instances[0].mesh.vertexCount * instances.Count > 65535)
                    mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.CombineMeshes(instances.ToArray());
                MeshObject(name, board, mesh, material, StageOrigin);
            }
            Batch("Distant Chess Terrain", greens, grassMaterial);
            Batch("Distant Chess Paths", paths, dirtMaterial);
            Batch("Distant Chess Forest", forest, obstacleMaterial);
        }

        internal void FitAction(LegacyCareerChessFrame frame, IReadOnlyList<Vector2Int> targets, Vector2 viewportSize)
        {
            if (!frameAction)
                return;
            // Both corner cards are 518 canvas units wide. BtnDetail is 305 high and the
            // lane badge rises above it. Reserve the final position even while sliding in.
            cardExtent = new Vector2(Mathf.Min(.4f, 530f / Mathf.Max(1, viewportSize.x)),
                Mathf.Min(.4f, 330f / Mathf.Max(1, viewportSize.y)));
            visiblePoints.Clear();
            pickPoints.Clear();
            foreach (var piece in frame.Pieces)
                if (piece.IsAlive)
                {
                    visiblePoints.Add(Point(piece.Location, 0));
                    visiblePoints.Add(Point(piece.Location, LegacyCareerChessFeedback.Height + .72f));
                    pickPoints.Add((Point(piece.Location, LegacyCareerChessFeedback.Height), PortraitWidth * .5f));
                }
            foreach (var tile in targets)
            {
                var floor = Point(tile, .02f);
                visiblePoints.Add(floor);
                if (!frame.Pieces.Any(piece => piece.IsAlive && piece.Location == tile))
                    pickPoints.Add((floor, 0f));
            }
            PositionCamera();
        }

        internal void ResetView()
        {
            frameAction = manualZoom = false;
            viewIndex = 0;
            visiblePoints.Clear();
            yaw = DefaultYaw;
            distance = overviewDistance;
            PositionCamera();
        }

        internal void ChangeView()
        {
            // EMMobaWarChessCameraControl.ChangeView cycles authored bearings independently
            // of mouse orbit. Its (9.5, 10, 0) offset clamps to the 15-unit near limit.
            viewIndex = (viewIndex + 1) % 4;
            yaw = DefaultYaw - 90f * viewIndex;
            // Keep the full-board and auto-fit modes until the player uses the wheel.
            if (manualZoom)
                distance = NearDistance;
            PositionCamera();
        }

        internal void AdjustView(float degrees, float scroll)
        {
            yaw = (yaw + degrees) % 360f;
            if (scroll != 0)
            {
                manualZoom = true;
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

            // Use the released 30 degree lens. Pull back only as far as the projected
            // floor and health bar need, instead of widening the lens at the corners.
            var inverse = Quaternion.Inverse(rotation);
            float tangent = Mathf.Tan(15f * Mathf.Deg2Rad);
            float RequiredDistance(Vector3 local)
            {
                float vertical = Mathf.Abs(local.y) / (.76f * tangent);
                float horizontal = Mathf.Abs(local.x) / (.85f * camera.aspect * tangent);
                return Mathf.Max(vertical, horizontal) - local.z;
            }

            float cameraDistance = distance;
            if (frameAction && visiblePoints.Count > 0)
            {
                var bounds = new Bounds(inverse * (visiblePoints[0] - focus), Vector3.zero);
                foreach (var point in visiblePoints)
                    bounds.Encapsulate(inverse * (point - focus));
                target += rotation * bounds.center;
                foreach (var point in visiblePoints)
                    cameraDistance = Mathf.Max(cameraDistance, RequiredDistance(inverse * (point - target)));

                // Translate the framing up into unused space first. Only pull back if the
                // lowest exposed target and the highest health bar cannot both fit.
                float side = (1 - 2 * cardExtent.x) * camera.aspect * tangent;
                float bottom = (1 - 2 * cardExtent.y) * tangent;
                float lift = 0;
                foreach (var point in pickPoints)
                {
                    var local = inverse * (point.Point - target);
                    float depth = cameraDistance + local.z;
                    // Ease the offset out inside the clear centre instead of jumping mid-orbit.
                    float inset = Mathf.Max(0, side * depth - Mathf.Abs(local.x) - point.Radius);
                    lift = Mathf.Max(lift, point.Radius - local.y - bottom * depth - 2 * inset);
                }
                if (lift > 0)
                {
                    float top = .76f * tangent;
                    float headroom = float.PositiveInfinity;
                    foreach (var point in visiblePoints)
                    {
                        var local = inverse * (point - target);
                        headroom = Mathf.Min(headroom, top * (cameraDistance + local.z) - local.y);
                    }
                    float extra = Mathf.Max(0, (lift - headroom) / (top + bottom));
                    cameraDistance += extra;
                    target -= rotation * Vector3.up * (lift - extra * bottom);
                }
            }
            else if (!frameAction)
            {
                float overview = overviewDistance;
                for (int x = -1; x <= 1; x += 2)
                    for (int z = -1; z <= 1; z += 2)
                    {
                        var corner = new Vector3(x * width * .5f, 0, z * height * .5f);
                        overview = Mathf.Max(overview, RequiredDistance(inverse * (corner - Vector3.up * .36f)));
                        overview = Mathf.Max(overview, RequiredDistance(inverse * (corner + Vector3.up * 1.41f)));
                    }
                cameraDistance += (overview - overviewDistance) * (1 - follow);
            }
            camera.transform.SetPositionAndRotation(target - rotation * Vector3.forward * cameraDistance, rotation);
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
                {
                    selections[index]?.Hide();
                    continue;
                }
                turnPointers[index].SetActive(index == frame.ActiveIndex);
                heroes[index].transform.position = Point(piece.Location, LegacyCareerChessFeedback.Height);
                var ring = rings[index];
                ring.transform.position = Point(piece.Location, .029f);
                ring.color = new Color(1, 1, 1, index == frame.ActiveIndex ? .95f : .7f);
            }
        }

        internal void HighlightMoves(Vector2Int? origin, IReadOnlyList<Vector2Int> cells,
            IReadOnlyList<Vector2Int> warnings, IReadOnlyList<Vector2Int> path, bool showDanger)
        {
            foreach (var arrows in selections) arrows?.Hide();
            dangerZones.SetActive(showDanger);
            castRange.gameObject.SetActive(false);
            effectArea.gameObject.SetActive(false);
            for (int i = 0; i < heroes.Length; i++)
                TintHero(i, Color.white);
            foreach (var mark in marks.Values)
                mark.gameObject.SetActive(false);
            foreach (var step in route)
                step.gameObject.SetActive(false);
            foreach (var cell in cells)
                ShowMark(cell, MoveColor, walkFrame);
            foreach (var cell in warnings)
                ShowMark(cell, BlockedColor, walkFrame);
            if (origin.HasValue)
                ShowMark(origin.Value, MoveColor, hoverFrame);
            if (path != null && path.Count >= 2)
                ShowPath(path);
        }

        // EMMobaWarChessTileRender uses four atlas pieces, including a distinct corner.
        private void ShowPath(IReadOnlyList<Vector2Int> path)
        {
            for (int i = 0; i < path.Count; i++)
            {
                Vector2Int back = i > 0 ? path[i - 1] - path[i] : Vector2Int.zero;
                Vector2Int next = i + 1 < path.Count ? path[i + 1] - path[i] : Vector2Int.zero;
                int part = i == 0 ? 0 : i == path.Count - 1 ? 3 : next == -back ? 1 : 2;
                Vector2 direction = part == 2 ? next + back : part == 3 ? -back : next;
                var angle = Vector2.SignedAngle(part == 2 ? -Vector2.one : Vector2.right, direction);
                if (route.Count <= i)
                    route.Add(Surface("Original Chess Walk Path", content.transform, pathTiles[part],
                        Point(path[i], .064f), 1, new Color(1, 1, 1, .78431374f)));
                var segment = route[i];
                segment.sprite = pathTiles[part];
                segment.sortingOrder = -1;
                segment.transform.SetPositionAndRotation(Point(path[i], .064f),
                    Quaternion.Euler(90f, 0, 0) * Quaternion.Euler(0, 0, angle));
                segment.gameObject.SetActive(true);
            }
            ShowMark(path[path.Count - 1], MoveColor, hoverFrame);
        }

        internal void HighlightSkill(LegacyCareerChessFrame frame, float? range, IReadOnlyList<Vector2Int> targets,
            Vector2Int? focus, float area, IReadOnlyList<Vector2Int> recipients)
        {
            dangerZones.SetActive(false);
            foreach (var step in route)
                step.gameObject.SetActive(false);
            foreach (var mark in marks.Values)
                mark.gameObject.SetActive(false);
            SetCircle(castRange, frame.ActivePiece.Location, range);
            SetCircle(effectArea, focus, area);
            for (int i = 0; i < heroes.Length; i++)
            {
                var piece = frame.Pieces[i];
                if (!piece.IsAlive)
                    continue;
                bool selectable = targets.Contains(piece.Location);
                bool aim = selectable && focus == piece.Location;
                if (aim && selections[i] == null)
                    selections[i] = new TargetArrows(selectionPrefab, content.transform, i);
                // The original tile pivot is half a unit under the playing surface.
                // RoleRender.Spwan adds .01 above that pivot before applying Select's local offset.
                selections[i]?.Aim(aim, Point(piece.Location, -.5f + .01f + selectionPrefab.transform.localPosition.y));
                TintHero(i, selectable ? Color.white : new Color(.4f, .4f, .4f));
                if (selectable && !aim)
                    ShowMark(piece.Location, piece.Side == frame.ActivePiece.Side ? MoveColor : AttackColor);
            }
            foreach (var cell in recipients)
                if (cell != focus)
                    ShowMark(cell, PathColor);
        }

        private SpriteRenderer MakeCircle(string name, Color tint, int order)
        {
            var circle = Surface(name, stage.transform, white, StageOrigin, 1, tint);
            circle.sharedMaterial = circleMaterial;
            circle.sortingOrder = order;
            circle.gameObject.SetActive(false);
            return circle;
        }

        // Each overlay has its own property block. Hovering an area skill must not
        // change the still-visible casting range, even on a second open board.
        private void SetCircle(SpriteRenderer circle, Vector2Int? cell, float? radius)
        {
            if (!cell.HasValue || !radius.HasValue || radius.Value <= 0)
            {
                circle.gameObject.SetActive(false);
                return;
            }
            var position = Point(cell.Value, .015f);
            circle.transform.position = position;
            circle.transform.localScale = Vector3.one * ((radius.Value * 2 + .2f) / white.bounds.size.x);
            circleProperties.SetVector("_Center", position);
            circleProperties.SetFloat("_Radius", radius.Value);
            circle.SetPropertyBlock(circleProperties);
            circle.gameObject.SetActive(true);
        }

        // The stage lives outside the HUD hierarchy. Scene shutdown can destroy it before the viewport.
        internal bool CanPick => content != null && content.activeInHierarchy && camera != null && camera.targetTexture != null;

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

        private bool ProjectPortrait(int index, out Vector3 world, out Vector2 center, out Vector2 radius)
        {
            var hero = heroes[index];
            world = default;
            center = radius = default;
            if (hero == null || hero.sprite == null || !hero.gameObject.activeInHierarchy)
                return false;
            var bounds = hero.sprite.bounds;
            world = hero.transform.TransformPoint(bounds.center);
            center = camera.WorldToViewportPoint(world);
            Vector2 corner = camera.WorldToViewportPoint(hero.transform.TransformPoint(bounds.max));
            radius = corner - center;
            return radius.x > 0 && radius.y > 0;
        }

        internal Rect PortraitBounds(int index, Vector2 size) =>
            ProjectPortrait(index, out _, out var center, out var radius)
                ? new Rect(Vector2.Scale(center - radius, size), Vector2.Scale(radius * 2, size)) : default;

        internal bool HitPortrait(int index, Vector2 point, out float distance)
        {
            // Billboard faces are round. The transparent corners must not intercept a
            // neighbouring face or tile, even after a camera rotation or zoom.
            distance = float.PositiveInfinity;
            if (!ProjectPortrait(index, out var world, out var center, out var radius))
                return false;
            Vector2 offset = point - center;
            if (new Vector2(offset.x / radius.x, offset.y / radius.y).sqrMagnitude > 1)
                return false;
            // The portrait SortingGroups share one order and use perspective distance.
            distance = (world - camera.transform.position).sqrMagnitude;
            return true;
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
            Object.Destroy(circleMaterial);
            Object.Destroy(white);
            Object.Destroy(EdgeFade);
            ClearBackground();
            if (stage != null)
                Object.Destroy(stage);
        }

        private void ShowMark(Vector2Int cell, Color color, Sprite outline = null)
        {
            if (!marks.TryGetValue(cell, out var marker))
            {
                marks[cell] = marker = Surface($"Career Chess Target {cell.x} {cell.y}", content.transform,
                    targetZone, Point(cell, .044f), 1, color);
                marker.sortingOrder = -5;
                var frame = Surface("Original Chess Walk Frame", content.transform, walkFrame,
                    Point(cell, .057f), 1, new Color(0, .904f, .985f));
                frame.sortingOrder = -2;
                frame.transform.SetParent(marker.transform, true);
            }
            var rim = marker.transform.GetChild(0).GetComponent<SpriteRenderer>();
            rim.gameObject.SetActive(outline != null);
            if (outline != null)
            {
                rim.sprite = outline;
                float width = outline == hoverFrame ? .95f : 1;
                rim.transform.localScale = Vector3.one * (width * targetZone.bounds.size.x / outline.bounds.size.x);
            }
            marker.color = color;
            marker.gameObject.SetActive(true);
        }

        private void Light(string name, Vector3 angles, float intensity)
        {
            var light = NewObject(name, stage.transform, StageOrigin).AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = intensity;
            light.shadows = LightShadows.Soft;
            light.shadowNormalBias = .2f;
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
