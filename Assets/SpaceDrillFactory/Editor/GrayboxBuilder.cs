using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace SpaceDrillFactory.Editor
{
    // Editor-only kit. Build fills in missing assets but never replaces someone's changes.
    public sealed partial class GrayboxBuilder
    {
        const string Root = "Assets/SpaceDrillFactory";
        const string ScenePath = Root + "/Scenes/Graybox.unity";
        const int Count = 100;
        const float Pitch = 2f;
        static readonly float Radius = Pitch / (2 * Mathf.Sin(Mathf.PI / Count));
        readonly Dictionary<string, GameObject> prefabs = new();
        readonly Dictionary<string, Material> colors = new();

        [MenuItem("Tools/Space Drill Factory/Build and validate graybox")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Leave Play Mode before building the graybox.");

            foreach (var folder in new[] { "Scenes", "Meshes/Graybox", "Prefabs/Graybox", "Materials/Graybox" })
                Directory.CreateDirectory(Root + "/" + folder);
            AssetDatabase.Refresh();

            var kit = new GrayboxBuilder();
            var previous = SceneManager.GetActiveScene();
            // Unity cannot add a second scene beside a fresh untitled startup scene.
            bool startup = SceneManager.sceneCount == 1 && string.IsNullOrEmpty(previous.path);
            if (startup && !Application.isBatchMode && previous.isDirty)
                throw new InvalidOperationException("Save the untitled scene before building the graybox.");
            var scratch = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                startup ? NewSceneMode.Single : NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scratch);
                kit.Palette();
                kit.Models();
                if (!Exists(ScenePath))
                {
                    kit.Layout();
                    if (!EditorSceneManager.SaveScene(scratch, ScenePath))
                        throw new IOException("Cannot save " + ScenePath);
                }
            }
            finally
            {
                if (!startup)
                {
                    SceneManager.SetActiveScene(previous);
                    EditorSceneManager.CloseScene(scratch, true);
                }
            }

            // Check the saved prefab links and transforms, including the wrap from 99 to 0.
            var scene = startup ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single)
                : SceneManager.GetSceneByPath(ScenePath);
            bool alreadyOpen = scene.isLoaded;
            if (!alreadyOpen)
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                kit.Validate(scene);
            }
            finally
            {
                if (!alreadyOpen)
                    EditorSceneManager.CloseScene(scene, true);
            }

            if (EditorBuildSettings.scenes.Length == 0)
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Debug.Log($"Graybox OK: {kit.prefabs.Count} prefabs, {Count} bores, R={Radius:F5}, pitch={Pitch}.");
        }

        static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

        static T Load<T>(string path) where T : UnityEngine.Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new IOException("Invalid asset: " + path);

        void Palette()
        {
            var shader = Shader.Find("Standard");
            if (!shader)
                throw new InvalidOperationException("Graybox requires the Built-in Standard shader.");

            void Paint(string key, string hex)
            {
                string path = $"{Root}/Materials/Graybox/{key}.mat";
                if (!Exists(path))
                {
                    if (!ColorUtility.TryParseHtmlString("#" + hex, out var tint))
                        throw new ArgumentException(hex);
                    var material = new Material(shader) { name = key, color = tint };
                    material.SetFloat("_Glossiness", key == "Visor" ? .7f : .18f);
                    AssetDatabase.CreateAsset(material, path);
                }
                colors.Add(key, Load<Material>(path));
            }

            Paint("Snow", "FDFFFF");
            Paint("Frost", "A8D8E8");
            Paint("Rim", "7CB7D1");
            Paint("Steel", "42617E");
            Paint("Navy", "20334D");
            Paint("Visor", "0C1D34");
            Paint("Orange", "FF7827");
            Paint("Gold", "FFC632");
            Paint("Aqua", "13E5FF");
            Paint("Sea", "217DA6");
            Paint("Mint", "38E899");
            Paint("Purple", "AC53EE");
        }

        void Prefab(string key, Action<Transform> draw)
        {
            string path = $"{Root}/Prefabs/Graybox/{key}.prefab";
            if (!Exists(path))
            {
                var model = new GameObject(key);
                try
                {
                    draw(model.transform);
                    PrefabUtility.SaveAsPrefabAsset(model, path, out bool ok);
                    if (!ok) throw new IOException("Cannot save " + path);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(model);
                }
            }
            prefabs.Add(key, Load<GameObject>(path));
        }

        static Transform Attach(Transform t, Transform parent, Vector3 position, float yaw = 0)
        {
            t.SetParent(parent, false);
            t.localPosition = position;
            t.localRotation = Quaternion.Euler(0, yaw, 0);
            return t;
        }

        static Transform Node(Transform p, string name, float x = 0, float y = 0, float z = 0) =>
            Attach(new GameObject(name).transform, p, new Vector3(x, y, z));

        Transform Part(Transform p, string name, PrimitiveType shape, string color, Vector3 point, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(shape);
            go.name = name;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<MeshRenderer>().sharedMaterial = colors[color];
            var t = Attach(go.transform, p, point);
            t.localScale = size;
            return t;
        }

        Transform Box(Transform p, string name, string color, float x, float y, float z, float w, float h, float d) =>
            Part(p, name, PrimitiveType.Cube, color, new(x, y, z), new(w, h, d));

        Transform Ball(Transform p, string name, string color, float x, float y, float z, float w, float h, float d) =>
            Part(p, name, PrimitiveType.Sphere, color, new(x, y, z), new(w, h, d));

        Transform Drum(Transform p, string name, string color, float y, float width, float height) =>
            Part(p, name, PrimitiveType.Cylinder, color, new(0, y, 0), new(width, height / 2, width));

        static void BoundsBox(Transform p, float w, float h, float d, bool trigger = false)
        {
            var box = p.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0, h / 2, 0);
            box.size = new Vector3(w, h, d);
            box.isTrigger = trigger;
        }

        // Both lips share every vertex on the seam. Increase resolution beyond Unity's cylinder mesh.
        void Surface(Transform p, float inner, float outer, string color, bool solid)
        {
            string path = $"{Root}/Meshes/Graybox/{p.name}.asset";
            if (!Exists(path))
            {
                var vertices = new List<Vector3>();
                var triangles = new List<int>();

                void Face(Vector3 a, Vector3 b, Vector3 c, Vector3? d = null)
                {
                    int i = vertices.Count;
                    vertices.AddRange(new[] { a, b, c });
                    triangles.AddRange(new[] { i, i + 1, i + 2 });
                    if (d.HasValue)
                    {
                        vertices.Add(d.Value);
                        triangles.AddRange(new[] { i, i + 2, i + 3 });
                    }
                }

                const int segments = Count * 2;
                for (int i = 0; i < segments; i++)
                {
                    var a = Direction(i, segments);
                    var b = Direction((i + 1) % segments, segments);
                    var down = Vector3.down * 3;
                    if (inner == 0)
                        Face(Vector3.zero, outer * a, outer * b);
                    else
                    {
                        Face(inner * a, outer * a, outer * b, inner * b);
                        Face(inner * a, inner * a + down, inner * b + down, inner * b);
                    }
                    Face(outer * a, outer * b, outer * b + down, outer * a + down);
                }
                var surface = new Mesh { name = p.name };
                surface.SetVertices(vertices);
                surface.SetTriangles(triangles, 0);
                surface.RecalculateNormals();
                AssetDatabase.CreateAsset(surface, path);
            }
            var mesh = Load<Mesh>(path);
            p.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            p.gameObject.AddComponent<MeshRenderer>().sharedMaterial = colors[color];
            if (solid) p.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        static Vector3 Direction(int index, int count)
        {
            float a = index * 2 * Mathf.PI / count;
            return new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
        }

        Transform Spawn(string key, Transform p, float x = 0, float y = 0, float z = 0, float yaw = 0)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[key]);
            return Attach(instance.transform, p, new Vector3(x, y, z), yaw);
        }

        void Layout()
        {
            var ring = Node(null, "Ring");
            var ice = Node(null, "IceLayer");
            Spawn("IceCylinder", ice);
            Spawn("Shore", null);
            for (int i = 0; i < Count; i++)
            {
                var point = Spawn("BorePoint", ring, yaw: 180 + 360f * i / Count);
                point.name = $"Bore_{i:000}";
                point.localPosition = Direction(i, Count) * Radius;
            }

            var camp = Node(null, "Camp");
            Spawn("AutoDrill", ring.GetChild(99).Find("DrillSocket"));
            Spawn("IceCube", ring.GetChild(99).Find("Output"));
            var hero = Spawn("Scientist", camp, 2.32f, 0, Radius + .49f, 210);
            Spawn("HandDrill", hero.Find("ToolSocket"));
            Spawn("IceCube", hero.Find("BackpackSocket"));

            Transform Relay(string key, float z)
            {
                var slot = Spawn("RelaySlot", camp, -2, 0, z, 180);
                return Spawn(key, slot.Find("RobotSocket"));
            }

            Spawn("IceCube", Relay("RobotPenguin", 29.6f).Find("CargoSocket"));
            Relay("RobotPenguin", 27.6f);
            Spawn("Purifier", camp, -2, 0, 25.45f, 180);
            Spawn("Mineral", Relay("FilterPenguin", 23.35f).Find("CargoSocket"));
            Spawn("Receiver", camp, -2, 0, 21.3f, 180);
            Spawn("SellPad", camp, 0, 0, 21.3f);
            Spawn("RelaySlot", camp, 0, 0, 23.35f, 90);
            Spawn("BuyPad", camp, 2, 0, 29.6f);
            Spawn("UpgradePad", camp, 2, 0, 27.6f);
            Spawn("BioSample", Spawn("Warehouse", camp, 2, 0, 25.45f, 180).Find("CargoSocket"));

            var ocean = Node(null, "OceanStage");
            Spawn("Ocean", ocean, 0, -.2f);
            Spawn("Rocket", ocean, 0, 0, 35.5f, 180);
            Spawn("Penguin", ocean, .25f, 0, 32.4f, 160);
            Spawn("Penguin", ocean, -.25f, -.045f, 31, 210).Rotate(80, 0, 0);
            Spawn("Deposit", ocean, -3, 0, 33);
            ocean.gameObject.SetActive(false);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.78f, .86f, 1);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(49, -34, 0);
            sun.intensity = 1.1f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = .65f;
            CameraAt("Main Camera", 27.25f, 55, 7.1f, true);
            CameraAt("Overview", 0, 78, 82, false);
        }

        static void CameraAt(string name, float z, float elevation, float halfHeight, bool main)
        {
            var camera = new GameObject(name).AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = halfHeight;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.035f, .08f, .16f);
            camera.transform.rotation = Quaternion.Euler(elevation, 0, 0);
            camera.transform.position = new Vector3(0, 0, z) - camera.transform.forward * (main ? 24 : 100);
            camera.enabled = main;
            if (main)
            {
                camera.tag = "MainCamera";
                camera.gameObject.AddComponent<AudioListener>();
            }
        }

        void Validate(Scene scene)
        {
            var ring = Array.Find(scene.GetRootGameObjects(), go => go.name == "Ring");
            if (!ring || ring.transform.childCount != Count)
                throw new InvalidOperationException("Expected Ring with exactly 100 bores.");
            for (int i = 0; i < Count; i++)
            {
                var bore = ring.transform.GetChild(i);
                var next = ring.transform.GetChild((i + 1) % Count);
                if (bore.name != $"Bore_{i:000}" ||
                    PrefabUtility.GetCorrespondingObjectFromSource(bore.gameObject) != prefabs["BorePoint"] ||
                    Vector3.Distance(bore.position, Radius * Direction(i, Count)) > .0001f ||
                    Mathf.Abs(Vector3.Distance(bore.position, next.position) - Pitch) > .0001f)
                    throw new InvalidOperationException($"Check bore {i} in {scene.path}.");
            }
            foreach (var model in prefabs.Values)
            {
                foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
                    if (!renderer.sharedMaterial || !renderer.GetComponent<MeshFilter>().sharedMesh)
                        throw new InvalidOperationException($"Broken geometry or material in {model.name}.");
            }
        }
    }
}
