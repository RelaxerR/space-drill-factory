using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceDrillFactory.Art3D
{
    public static class CharacterModelVerification
    {
        private const string Art = "Assets/SpaceDrillFactory/Art/3D/";
        private const string Graybox = "Assets/SpaceDrillFactory/Prefabs/Graybox/";

        public static void BuildAndVerify()
        {
            ScientistBuilder.Build();
            HandDrillBuilder.Build();
            RobotBuilder.Build();
            AssetDatabase.SaveAssets();
            Verify();
        }

        public static void Verify()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject scientist = Spawn(Art + "Scientist/Scientist.prefab");
            GameObject drill = Spawn(Art + "HandDrill/HandDrill.prefab");
            GameObject robot = Spawn(Art + "Robots/RobotPenguin.prefab");
            GameObject filter = Spawn(Art + "Robots/FilterPenguin.prefab");

            CheckModel(scientist, 1.84f);
            CheckModel(drill, 1.21f);
            CheckModel(robot, 1.35f);
            CheckModel(filter, 1.55f);

            Require(scientist.GetComponentsInChildren<SkinnedMeshRenderer>().Any(renderer =>
                renderer.bones.Length >= 8 && renderer.sharedMesh.bindposes.Length == renderer.bones.Length),
                "Scientist must contain a rigged mesh with matching bind poses.");
            Transform tool = Node(scientist, "ToolSocket");
            Transform backpack = Node(scientist, "BackpackSocket");
            Transform[] slots = backpack.GetComponentsInChildren<Transform>()
                .Where(child => child.name.StartsWith("CargoSlot_", StringComparison.Ordinal))
                .OrderBy(child => child.name).ToArray();
            Require(slots.Length >= 8, "Backpack must expose eight cargo anchors.");
            foreach (Transform slot in slots)
            {
                float nearest = slots.Where(other => other != slot).Min(other => Vector3.Distance(slot.position, other.position));
                Require(Mathf.Abs(nearest - 0.34f) < 0.01f, "Backpack cargo anchors must fit the 0.34m grid.");
            }
            CheckBackpackMotion(scientist, backpack, slots);

            Require(Node(drill, "Tip").position.magnitude < 0.005f, "Drill tip must sit at the origin.");
            Transform handle = Node(drill, "Handle");
            Transform auger = Node(drill, "Auger");
            Require(!handle.IsChildOf(auger) && !auger.IsChildOf(handle), "Auger and handle require independent pivots.");
            Require(Vector3.Dot(handle.up, auger.up) > 0.999f, "Handle and auger must share the vertical axis.");
            foreach (string grip in new[] { "Grip_L", "Grip_R" })
            {
                Vector3 mountedGrip = tool.TransformPoint(Node(drill, grip).position);
                Require(Vector3.Distance(mountedGrip, Node(scientist, grip).position) < 0.025f,
                    "Scientist and drill grip anchors must align: " + grip);
            }
            CheckDrillMotion(drill, handle, auger);
            Node(robot, "CargoSocket");
            Node(robot, "Output");
            Node(filter, "CargoSocket");
            Node(filter, "OutputA");
            Node(filter, "OutputB");
            Node(filter, "IndicatorA");
            Node(filter, "IndicatorB");
            foreach (string joint in new[] { "Neck", "FlipperL", "FlipperR", "FootL", "FootR" })
            {
                Node(robot, joint);
                Node(filter, joint);
            }
            foreach (GameObject penguin in new[] { robot, filter })
                CheckCargoGrip(penguin);

            Debug.Log("Issue #38: model, rig, cargo and drill socket validation passed.");
            string output = Environment.GetEnvironmentVariable("SDF_CHARACTER_PREVIEW_DIR");
            if (!string.IsNullOrEmpty(output))
            {
                Directory.CreateDirectory(output);
                Capture(output, scientist, drill, robot, filter, tool, slots[0]);
            }
        }

        private static void CheckBackpackMotion(GameObject scientist, Transform backpack, Transform[] slots)
        {
            Transform spine = Node(scientist, "Spine");
            Vector3 initial = slots[0].position;
            Vector3[] localOffsets = slots.Select(slot => backpack.InverseTransformPoint(slot.position)).ToArray();
            Quaternion rotation = spine.localRotation;
            spine.localRotation = rotation * Quaternion.Euler(18, 11, 0);
            Require(Vector3.Distance(slots[0].position, initial) > 0.03f, "Cargo must move with the spine.");
            for (int index = 0; index < slots.Length; index++)
                Require(Vector3.Distance(backpack.InverseTransformPoint(slots[index].position), localOffsets[index]) < 0.001f,
                    "Cargo moves relative to the backpack during a spine rotation.");
            spine.localRotation = rotation;
        }

        private static void CheckDrillMotion(GameObject drill, Transform handle, Transform auger)
        {
            Transform tip = Node(drill, "Tip");
            Transform grip = Node(drill, "Grip_L");
            Vector3 tipPosition = tip.position;
            Vector3 gripPosition = grip.position;
            Quaternion handleRotation = handle.localRotation;
            Quaternion augerRotation = auger.localRotation;
            auger.Rotate(Vector3.up, 90f, Space.Self);
            Require(Vector3.Distance(grip.position, gripPosition) < 0.001f && tip.position == tipPosition,
                "Auger rotation must keep the grips and tip stationary.");
            handle.Rotate(Vector3.up, 90f, Space.Self);
            Require(Vector3.Distance(grip.position, gripPosition) > 0.1f && tip.position == tipPosition,
                "Handle rotation must move grips around the stationary tip axis.");
            auger.localRotation = augerRotation;
            handle.localRotation = handleRotation;
        }

        private static void CheckCargoGrip(GameObject robot)
        {
            Transform cargo = Node(robot, "CargoSocket");
            foreach (string joint in new[] { "FlipperL", "FlipperR" })
            {
                Transform flipper = Node(robot, joint);
                Vector3[] contactHeight = flipper.GetComponent<MeshFilter>().sharedMesh.vertices
                    .Select(point => cargo.InverseTransformPoint(flipper.TransformPoint(point)))
                    .Where(point => point.y >= 0 && point.y <= 0.34f && Mathf.Abs(point.z) <= 0.17f).ToArray();
                Require(contactHeight.Length > 0, $"{robot.name}/{joint} must reach the cargo cube.");
                float edge = contactHeight.Min(point => Mathf.Abs(point.x));
                Require(Mathf.Abs(edge - 0.17f) < 0.025f,
                    $"{robot.name}/{joint} inner edge is {edge:F3}m from the cargo center; expected .170m.");
                Debug.Log($"{robot.name}/{joint}: cargo-face clearance {edge - 0.17f:F3}m");
            }
        }

        private static GameObject Spawn(string assetPath)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            Require(prefab != null, "Missing prefab " + assetPath);
            return (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        }

        private static Transform Node(GameObject model, string name)
        {
            Transform[] matches = model.GetComponentsInChildren<Transform>(true)
                .Where(child => child.name == name).ToArray();
            Require(matches.Length == 1, $"{model.name} must contain exactly one {name} (found {matches.Length}).");
            return matches[0];
        }

        private static void CheckModel(GameObject model, float targetHeight)
        {
            Require(model.transform.position == Vector3.zero && model.transform.rotation == Quaternion.identity &&
                model.transform.localScale == Vector3.one, model.name + " root transform is not normalized.");
            Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
            Require(renderers.Length > 0, model.name + " has no renderers.");
            Bounds? modelBounds = null;
            long triangles = 0;
            long vertices = 0;
            foreach (Renderer renderer in renderers)
            {
                Mesh mesh = renderer is SkinnedMeshRenderer skin ? skin.sharedMesh : renderer.GetComponent<MeshFilter>()?.sharedMesh;
                Require(mesh != null && mesh.vertexCount > 0, renderer.name + " has no mesh.");
                Require(AssetDatabase.Contains(mesh), renderer.name + " mesh is not a persistent asset.");
                Require(mesh.uv.Length == mesh.vertexCount, renderer.name + " is missing UV coordinates.");
                Require(mesh.normals.Length == mesh.vertexCount, renderer.name + " is missing normals.");
                Require(renderer.sharedMaterials.Length == mesh.subMeshCount && renderer.sharedMaterials.All(
                    material => material != null && AssetDatabase.Contains(material) && material.shader != null && material.shader.isSupported),
                    renderer.name + " has invalid, missing, or unsupported material slots.");
                Bounds visible = MeshBounds(renderer, mesh);
                if (modelBounds.HasValue)
                {
                    Bounds combined = modelBounds.Value;
                    combined.Encapsulate(visible);
                    modelBounds = combined;
                }
                else
                    modelBounds = visible;
                vertices += mesh.vertexCount;
                for (int part = 0; part < mesh.subMeshCount; part++)
                    triangles += mesh.GetIndexCount(part) / 3;
            }

            Bounds bounds = modelBounds.Value;
            Require(Mathf.Abs(bounds.min.y) < 0.08f, $"{model.name} root must be near the lowest mesh point ({bounds.min.y:F3}).");
            Require(Mathf.Abs(bounds.size.y - targetHeight) < 0.12f, $"{model.name} height {bounds.size.y:F3} differs from {targetHeight:F2} m.");
            Debug.Log($"{model.name}: bounds {bounds.size.ToString("F3")} m, bottom {bounds.min.y:F3} m, {vertices} vertices, {triangles} triangles, {renderers.Length} renderers.");
        }

        private static Bounds MeshBounds(Renderer renderer, Mesh mesh)
        {
            Mesh baked = null;
            try
            {
                if (renderer is SkinnedMeshRenderer skin)
                {
                    baked = new Mesh();
                    skin.BakeMesh(baked);
                    mesh = baked;
                }
                Vector3[] points = mesh.vertices;
                Require(points.Length > 0, renderer.name + " has no visible mesh vertices.");
                var bounds = new Bounds(renderer.transform.TransformPoint(points[0]), Vector3.zero);
                foreach (Vector3 point in points)
                    bounds.Encapsulate(renderer.transform.TransformPoint(point));
                return bounds;
            }
            finally
            {
                if (baked != null)
                    UnityEngine.Object.DestroyImmediate(baked);
            }
        }

        private static void Capture(string directory, GameObject scientist, GameObject drill, GameObject robot,
            GameObject filter, Transform tool, Transform firstCargoSlot)
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Preview floor";
            ground.transform.localScale = Vector3.one * 8;
            ground.transform.position = Vector3.down * 0.015f;
            var floorMaterial = new Material(Shader.Find("Standard")) { color = new Color(0.31f, 0.46f, 0.58f) };
            floorMaterial.SetFloat("_Glossiness", 0.12f);
            ground.GetComponent<Renderer>().sharedMaterial = floorMaterial;

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.26f, 0.30f, 0.36f);
            DirectionalLight("Key", new Vector3(4, 7, 5), new Color(1f, 0.96f, 0.90f), 0.76f, true);
            DirectionalLight("Fill", new Vector3(-5, 4, 3), new Color(0.83f, 0.92f, 1f), 0.28f, false);
            DirectionalLight("Rim", new Vector3(2, 5, -5), Color.white, 0.34f, false);
            var camera = new GameObject("Model preview camera").AddComponent<Camera>();
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.31f, 0.46f, 0.58f);
            camera.allowHDR = false;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 50;

            scientist.transform.position = new Vector3(2.17f, 0, 0);
            drill.transform.position = new Vector3(0.72f, 0, 0);
            robot.transform.position = new Vector3(-0.72f, 0, 0);
            filter.transform.position = new Vector3(-2.14f, 0, 0);
            foreach (GameObject model in new[] { scientist, drill, robot, filter })
                model.transform.rotation = Quaternion.Euler(0, -20, 0);
            Frame(camera, new Vector3(0, 0.85f, 0), new Vector3(0, 2.8f, 9), 1.8f);
            Render(camera, Path.Combine(directory, "characters.png"));

            scientist.transform.position = Vector3.right * 1.7f;
            scientist.transform.rotation = Quaternion.identity;
            drill.transform.SetParent(tool, false);
            drill.transform.localPosition = Vector3.zero;
            drill.transform.localRotation = Quaternion.identity;
            robot.transform.position = Vector3.zero;
            robot.transform.rotation = Quaternion.identity;
            filter.transform.position = Vector3.left * 1.75f;
            filter.transform.rotation = Quaternion.identity;
            PlaceCargo(firstCargoSlot);
            PlaceCargo(Node(robot, "CargoSocket"));
            PlaceCargo(Node(filter, "CargoSocket"));

            Frame(camera, new Vector3(0, 0.7f, 0.2f), new Vector3(0, 9, 8), 1.85f);
            Render(camera, Path.Combine(directory, "gameplay-angle.png"));
            Frame(camera, new Vector3(0, 0.8f, 0), new Vector3(3, 4, -8), 1.85f);
            Render(camera, Path.Combine(directory, "back-view.png"));
            UnityEngine.Object.DestroyImmediate(floorMaterial);
        }

        private static void PlaceCargo(Transform socket)
        {
            GameObject cube = Spawn(Graybox + "IceCube.prefab");
            cube.transform.SetParent(socket, false);
            cube.transform.localPosition = Vector3.zero;
            cube.transform.localRotation = Quaternion.identity;
        }

        private static void DirectionalLight(string name, Vector3 direction, Color color, float intensity, bool shadows)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.transform.rotation = Quaternion.LookRotation(-direction);
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        }

        private static void Frame(Camera camera, Vector3 target, Vector3 offset, float size)
        {
            camera.transform.position = target + offset;
            camera.transform.LookAt(target);
            camera.orthographicSize = size;
        }

        private static void Render(Camera camera, string path)
        {
            var target = new RenderTexture(1800, 1100, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            RenderTexture prior = RenderTexture.active;
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                File.WriteAllBytes(path, image.EncodeToPNG());
                Debug.Log("Saved Unity preview " + path);
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = prior;
                UnityEngine.Object.DestroyImmediate(image);
                UnityEngine.Object.DestroyImmediate(target);
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
