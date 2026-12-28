using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    // The source tree contains the 3D scene and the individual room levels, but not the
    // generated Build/Facility/Icon folder. Rebuild previews from those meshes off-line.
    public static class LegacyFacilityIcons
    {
        private const string Root = "Assets/Resources/Build/Facility/";
        private const int Size = 416;
        private static readonly Quaternion View = Quaternion.Euler(35.26439f, 135, 0);

        // Extents of the outside faces of the walls shared by the room and its neighbours.
        private static readonly Dictionary<string, Rect> Floors = new()
        {
            ["1TrainingRoom"] = Floor(-11.21f, -6.68f, .19f, .54f),
            ["1BedRoom"] = Floor(0, -7.02f, 8.49f, -1.53f),
            ["1EntertainmentRoom"] = Floor(-9.4f, .36f, .19f, 6.11f),
            ["2TrainingRoom"] = Floor(-6.41f, -4.16f, 4.84f, 3.76f),
            ["2BedRoom"] = Floor(4.61f, -6.86f, 9.92f, 2.76f),
            ["2EntertainmentRoom"] = Floor(-12.26f, .44f, -6.17f, 8.43f),
            ["2DiningRoom"] = Floor(-2.16f, -9.15f, 4.84f, -3.93f),
            ["2PeripheralProductsRoom"] = Floor(-13.64f, -9.11f, -6.17f, -1.5f),
            ["3TrainingRoom"] = Floor(-5.75f, -9.31f, 4.34f, 1.99f),
            ["3BedRoom"] = Floor(6.62f, -2.3f, 16.25f, 4.52f),
            ["3EntertainmentRoom"] = Floor(-15.61f, -.96f, -8.22f, 5.86f),
            ["3DiningRoom"] = Floor(-1.57f, -18.15f, 4.34f, -11.78f),
            ["3PeripheralProductsRoom"] = Floor(4.12f, -18.15f, 11.27f, -11.78f),
            ["3GYMRoom"] = Floor(-17.8f, -11.27f, -8.22f, -.73f),
            ["3HealthCenterRoom"] = Floor(6.15f, -11.27f, 14.03f, -4.67f),
            ["3MediaRoom"] = Floor(-11.42f, -16.7f, -2.67f, -11.25f)
        };

        private static Rect Floor(float x1, float z1, float x2, float z2) =>
            Rect.MinMaxRect(x1 - .006f, z1 - .006f, x2 + .006f, z2 + .006f);

        public static void Run()
        {
            string folder = Environment.GetEnvironmentVariable("ES2027_FACILITY_ICON_OUTPUT");
            if (!Application.isBatchMode || string.IsNullOrEmpty(folder))
                throw new InvalidOperationException("Run this in an isolated editor with a preview output directory.");
            Directory.CreateDirectory(folder);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.32f, .31f, .35f);
            RenderSettings.ambientIntensity = .2f;
            var camera = new GameObject("Room preview").AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.allowHDR = false;
            camera.allowMSAA = true;
            var buffer = RenderTexture.GetTemporary(Size, Size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
            var image = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            int count = 0;
            try
            {
                camera.targetTexture = buffer;
                for (int level = 1; level <= 3; level++)
                {
                    string path = level == 1 ? "Assets/Content/Facility/BuildLevel1.prefab" :
                        Root + $"Levels/BuildLevel{level}.prefab";
                    Render(level, path, "Home", null);
                    foreach (var key in Floors.Keys.Where(key => key.StartsWith(level.ToString(), StringComparison.Ordinal)))
                    {
                        string room = key.Substring(1);
                        foreach (string file in Directory.GetFiles(Root + $"SceneUnit/{room}/Level{level}", "*.prefab").OrderBy(s => s))
                            Render(level, path, room, file);
                    }
                }
                Debug.Log($"RENDER Complete, {count} icons");
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(buffer);
                Object.DestroyImmediate(image);
                Object.DestroyImmediate(camera.gameObject);
            }

            void Render(int level, string file, string room, string furniture)
            {
                var building = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(file));
                building.SetActive(true);
                foreach (var light in building.GetComponentsInChildren<Light>(true))
                    light.intensity *= .84f;
                var meshes = new List<Mesh>();
                var materials = new List<Material>();
                try
                {
                    var bounds = new Bounds();
                    bool found = false;
                    foreach (var renderer in building.GetComponentsInChildren<Renderer>(true))
                    {
                        if (renderer.name != $"model{level}_roomwall" &&
                            renderer.name != (level == 1 ? "model1_Ground" : $"model{level}_roomground"))
                        {
                            renderer.enabled = false;
                            continue;
                        }
                        var filter = renderer.GetComponent<MeshFilter>();
                        renderer.enabled = true;
                        for (var parent = filter.transform; parent; parent = parent.parent)
                            parent.gameObject.SetActive(true);
                        var mesh = Editable(filter.sharedMesh);
                        meshes.Add(mesh);
                        if (furniture != null)
                            Isolate(mesh, filter.transform, Floors[level + room]);
                        filter.sharedMesh = mesh;
                        foreach (var pt in mesh.vertices)
                        {
                            Vector3 projected = Quaternion.Inverse(View) * filter.transform.TransformPoint(pt);
                            if (!found)
                                bounds = new Bounds(projected, Vector3.zero);
                            bounds.Encapsulate(projected);
                            found = true;
                        }
                    }
                    if (!found || bounds.size.x < 2)
                        throw new InvalidDataException($"No shell for {level} {room}.");
                    if (furniture != null)
                        Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(furniture), building.transform, false).SetActive(true);
                    if (level == 3 && room is ("MediaRoom" or "DiningRoom" or "PeripheralProductsRoom" or "HealthCenterRoom"))
                    {
                        // Neighbouring walls in the full building are one-sided. Close their cut faces.
                        var area = Floors[level + room];
                        bool side = room == "HealthCenterRoom";
                        float x = side ? area.xMin : area.center.x;
                        float z = side ? area.center.y : area.yMax;
                        Vector3 row = side ? new Vector3(.19f, 0, area.height) : new Vector3(area.width, 0, .19f);
                        Panel(.97f, 1.99f, side ? new Color32(82, 110, 151, 255) :
                            room == "PeripheralProductsRoom" ? new Color32(105, 113, 162, 255) : new Color32(82, 83, 134, 255));
                        Panel(1.99f, .06f, new Color32(238, 239, 250, 255));
                        if (room is "HealthCenterRoom" or "MediaRoom")
                            Panel(-.84f, 1.67f, new Color32(45, 46, 64, 255));

                        void Panel(float y, float height, Color color)
                        {
                            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                            wall.transform.SetParent(building.transform);
                            wall.transform.position = new Vector3(x, y, z);
                            wall.transform.localScale = row + Vector3.up * height;
                            var mat = new Material(Shader.Find("Unlit/Color")) { color = color };
                            wall.GetComponent<MeshRenderer>().sharedMaterial = mat;
                            materials.Add(mat);
                        }
                    }
                    camera.transform.SetPositionAndRotation(View * (bounds.center - Vector3.forward * 65), View);
                    camera.orthographicSize = .508f * Mathf.Max(bounds.size.x, bounds.size.y);
                    camera.Render();
                    var active = RenderTexture.active;
                    var reader = RenderTexture.GetTemporary(Size, Size, 0, RenderTextureFormat.ARGB32);
                    try
                    {
                        Graphics.Blit(buffer, reader);
                        RenderTexture.active = reader;
                        image.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                        image.Apply();
                    }
                    finally
                    {
                        RenderTexture.active = active;
                        RenderTexture.ReleaseTemporary(reader);
                    }
                    var name = level + (furniture != null ? Path.GetFileNameWithoutExtension(furniture) : "Home");
                    File.WriteAllBytes(Path.Combine(folder, name + ".png"), image.EncodeToPNG());
                    count++;
                }
                finally
                {
                    foreach (var mesh in meshes)
                        Object.DestroyImmediate(mesh);
                    Object.DestroyImmediate(building);
                    foreach (var mat in materials)
                        Object.DestroyImmediate(mat);
                }
            }
        }

        private static Mesh Editable(Mesh source)
        {
            using var data = MeshUtility.AcquireReadOnlyMeshData(source);
            var info = data[0];
            if (info.subMeshCount != 1)
                throw new InvalidDataException(source.name);
            using var pos = new NativeArray<Vector3>(info.vertexCount, Allocator.Temp);
            using var normals = new NativeArray<Vector3>(info.vertexCount, Allocator.Temp);
            using var uv = new NativeArray<Vector2>(info.vertexCount, Allocator.Temp);
            using var ix = new NativeArray<int>(info.GetSubMesh(0).indexCount, Allocator.Temp);
            info.GetVertices(pos);
            info.GetNormals(normals);
            info.GetUVs(0, uv);
            info.GetIndices(ix, 0);
            var mesh = new Mesh { vertices = pos.ToArray(), normals = normals.ToArray(), uv = uv.ToArray(), triangles = ix.ToArray() };
            mesh.RecalculateBounds();
            return mesh;
        }

        private readonly struct Point
        {
            internal readonly Vector3 Position, Normal;
            internal readonly Vector2 UV;
            internal Point(Vector3 position, Vector3 normal, Vector2 uv) =>
                (Position, Normal, UV) = (position, normal, uv);
            internal Point Interpolate(Point b, float t) => new(Vector3.Lerp(Position, b.Position, t),
                Vector3.Lerp(Normal, b.Normal, t).normalized, Vector2.Lerp(UV, b.UV, t));
        }

        // Clip each triangle of the common floor and wall meshes in world space.
        private static void Isolate(Mesh mesh, Transform origin, Rect area)
        {
            var input = mesh.vertices;
            var normals = mesh.normals;
            var uv = mesh.uv;
            var source = input.Select((p, i) => new Point(origin.TransformPoint(p), normals[i], uv[i])).ToArray();
            var vertices = new List<Point>();
            var triangles = mesh.triangles;
            var polygon = new List<Point>(8);
            var temp = new List<Point>(8);
            for (int i = 0; i < triangles.Length; i += 3)
            {
                polygon.Clear();
                for (int index = 0; index < 3; index++)
                    polygon.Add(source[triangles[i + index]]);
                Clip(0, area.xMin, 1);
                Clip(0, area.xMax, -1);
                Clip(2, area.yMin, 1);
                Clip(2, area.yMax, -1);
                for (int j = 2; j < polygon.Count; j++)
                {
                    vertices.Add(polygon[0]);
                    vertices.Add(polygon[j - 1]);
                    vertices.Add(polygon[j]);
                }
            }
            mesh.Clear();
            mesh.vertices = vertices.Select(v => origin.InverseTransformPoint(v.Position)).ToArray();
            mesh.normals = vertices.Select(v => v.Normal).ToArray();
            mesh.uv = vertices.Select(v => v.UV).ToArray();
            mesh.triangles = Enumerable.Range(0, vertices.Count).ToArray();
            mesh.RecalculateBounds();

            void Clip(int axis, float boundary, int direction)
            {
                if (polygon.Count < 3)
                    return;
                temp.Clear();
                Point left = polygon[^1];
                float previous = direction * (left.Position[axis] - boundary);
                foreach (Point right in polygon)
                {
                    float next = direction * (right.Position[axis] - boundary);
                    if ((previous < 0) != (next < 0))
                        temp.Add(left.Interpolate(right, previous / (previous - next)));
                    if (next >= 0)
                        temp.Add(right);
                    left = right;
                    previous = next;
                }
                (temp, polygon) = (polygon, temp);
            }
        }
    }
}
