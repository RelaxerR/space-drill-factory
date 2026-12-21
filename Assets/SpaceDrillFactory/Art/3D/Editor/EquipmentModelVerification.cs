using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceDrillFactory.Art3D
{
    public static class EquipmentModelVerification
    {
        private const string Art = "Assets/SpaceDrillFactory/Art/3D/";
        private const string Graybox = "Assets/SpaceDrillFactory/Prefabs/Graybox/";
        private const float Step = 2f;

        public static void BuildAndVerify()
        {
            AutoDrillBuilder.Build();
            RelaySlotBuilder.Build();
            AssetDatabase.SaveAssets();
            Verify();
        }

        public static void Verify()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var drill = Spawn(Art + "AutoDrill/AutoDrill.prefab");
            var slot = Spawn(Art + "RelaySlot/RelaySlot.prefab");
            CheckModel(drill, new Vector3(1.52f, 1.85f, 1.06f));
            Require(Mathf.Abs(BoundsOf(drill).size.y - 1.73f) < 0.15f, "AutoDrill height must match the current Graybox scale.");
            CheckModel(slot, new Vector3(1.4f, 0.18f, 1.4f));

            Transform auger = Child(drill, "Auger");
            Transform motor = Child(drill, "Motor");
            Transform output = Child(drill, "Output");
            Require(auger.GetComponentsInChildren<MeshRenderer>().Length > 0 &&
                motor.GetComponentsInChildren<MeshRenderer>().Length > 0, "Auger and Motor require independent renderable geometry.");
            Require(Mathf.Abs(auger.localPosition.x) < 0.001f && Mathf.Abs(auger.localPosition.z) < 0.001f &&
                Vector3.Dot(auger.up, Vector3.up) > 0.999f, "Auger must rotate on the centered vertical axis.");
            CheckRotation(auger, motor, output);

            var bore = Spawn(Graybox + "BorePoint.prefab");
            Transform drillSocket = Child(bore, "DrillSocket");
            Mount(drill, drillSocket);
            Require(Vector3.Distance(output.position, Child(bore, "Output").position) < 0.001f,
                "AutoDrill output must coincide with the existing BorePoint output after mounting.");

            var adjacentBore = Spawn(Graybox + "BorePoint.prefab");
            var adjacentDrill = Spawn(Art + "AutoDrill/AutoDrill.prefab");
            Mount(adjacentDrill, Child(adjacentBore, "DrillSocket"));
            // Two exact neighbors on the 100-point ring, relative to the first bore.
            float angle = 360f / 100;
            float radius = Step / (2 * Mathf.Sin(Mathf.PI / 100));
            bore.transform.rotation = Quaternion.Euler(0, 180, 0);
            adjacentBore.transform.SetPositionAndRotation(
                new Vector3(radius * Mathf.Sin(angle * Mathf.Deg2Rad), 0,
                    radius * (Mathf.Cos(angle * Mathf.Deg2Rad) - 1)),
                Quaternion.Euler(0, 180 + angle, 0));
            Vector3 chord = adjacentBore.transform.position.normalized;
            float nearMax = Vertices(drill).Max(point => Vector3.Dot(point, chord));
            float farMin = Vertices(adjacentDrill).Min(point => Vector3.Dot(point, chord));
            float gap = farMin - nearMax;
            Require(Mathf.Abs(adjacentBore.transform.position.magnitude - Step) < 0.002f && gap >= 0.45f,
                $"Adjacent equipment must leave a clear gap, measured {gap:F3} m.");
            Debug.Log($"Adjacent AutoDrill mesh clearance at 2 m chord: {gap:F3} m.");

            Transform socket = Child(slot, "RobotSocket");
            Transform axis = Child(slot, "Axis");
            Require(Vector3.Distance(socket.localPosition, new Vector3(0, 0.07f, 0)) < 0.001f,
                "RobotSocket must match the current Graybox relay slot.");
            Require(axis.GetComponentsInChildren<MeshRenderer>().Any() && Vector3.Dot(axis.forward, slot.transform.forward) > 0.999f,
                "Relay slot must expose a visible forward axis.");
            var robot = Spawn(Art + "Robots/RobotPenguin.prefab");
            var filter = Spawn(Art + "Robots/FilterPenguin.prefab");
            Mount(robot, socket);
            CheckRobotPlacement(robot, socket);
            Mount(filter, socket);
            CheckRobotPlacement(filter, socket);
            CheckSlotAxis(axis, socket, robot, filter);
            filter.SetActive(false);
            Debug.Log("MAC01/MAC04: equipment model, mount, output, rotation, ring clearance and robot placement verified.");

            string outputDirectory = Environment.GetEnvironmentVariable("SDF_EQUIPMENT_PREVIEW_DIR");
            if (!string.IsNullOrEmpty(outputDirectory))
            {
                Directory.CreateDirectory(outputDirectory);
                Capture(outputDirectory, bore, adjacentBore, slot, robot, filter);
            }
        }

        private static void CheckSlotAxis(Transform axis, Transform socket, params GameObject[] robots)
        {
            static float Radius(Vector3 point) => new Vector2(point.x, point.z).magnitude;
            float arrowInner = float.PositiveInfinity;
            foreach (MeshFilter mesh in axis.GetComponentsInChildren<MeshFilter>())
            {
                Vector2[] points = mesh.sharedMesh.vertices.Select(point => socket.InverseTransformPoint(mesh.transform.TransformPoint(point)))
                    .Select(point => new Vector2(point.x, point.z)).ToArray();
                int[] indices = mesh.sharedMesh.triangles;
                for (int index = 0; index < indices.Length; index += 3)
                {
                    Vector2 a = points[indices[index]], b = points[indices[index + 1]], c = points[indices[index + 2]];
                    arrowInner = Mathf.Min(arrowInner, DistanceToTriangle(a, b, c));
                }
            }
            float feetOuter = robots.SelectMany(robot => new[] { "FootL", "FootR" }
                .SelectMany(name => Vertices(Child(robot, name).gameObject)))
                .Select(socket.InverseTransformPoint).Max(Radius);
            float clearance = arrowInner - feetOuter;
            Require(clearance > 0.01f, $"Axis rotation must clear the feet at any heading ({clearance:F3} m).");
            Quaternion original = axis.localRotation;
            Vector3 socketPosition = socket.position;
            axis.Rotate(Vector3.up, 90, Space.Self);
            Require(Quaternion.Angle(axis.localRotation, original) > 89 && socket.position == socketPosition,
                "Axis must rotate independently of RobotSocket.");
            axis.localRotation = original;
            Debug.Log($"RelaySlot axis-to-feet radial clearance: {clearance:F3} m for every heading.");
        }

        private static float DistanceToTriangle(Vector2 a, Vector2 b, Vector2 c)
        {
            static float Cross(Vector2 p, Vector2 q) => p.x * q.y - p.y * q.x;
            static float DistanceToEdge(Vector2 p, Vector2 q)
            {
                Vector2 edge = q - p;
                if (edge.sqrMagnitude < 0.00000001f)
                    return p.magnitude;
                return (p + edge * Mathf.Clamp01(-Vector2.Dot(p, edge) / edge.sqrMagnitude)).magnitude;
            }
            float ab = Cross(a, b), bc = Cross(b, c), ca = Cross(c, a);
            if (Mathf.Abs(ab + bc + ca) > 0.00000001f &&
                ((ab >= 0 && bc >= 0 && ca >= 0) || (ab <= 0 && bc <= 0 && ca <= 0)))
                return 0;
            return Mathf.Min(DistanceToEdge(a, b), DistanceToEdge(b, c), DistanceToEdge(c, a));
        }

        private static void CheckRotation(Transform auger, Transform motor, Transform output)
        {
            Quaternion initial = auger.localRotation;
            Quaternion motorRotation = motor.rotation;
            Vector3 outputPosition = output.position;
            auger.Rotate(Vector3.up, 90, Space.Self);
            Require(Quaternion.Angle(initial, auger.localRotation) > 89 &&
                Quaternion.Angle(motorRotation, motor.rotation) < 0.001f &&
                Vector3.Distance(outputPosition, output.position) < 0.001f,
                "Auger rotation must preserve the motor orientation and output position.");
            auger.localRotation = initial;
        }

        private static void CheckRobotPlacement(GameObject robot, Transform socket)
        {
            Bounds bounds = BoundsOf(robot);
            Require(Mathf.Abs(bounds.min.y - socket.position.y) < 0.015f,
                $"{robot.name} must stand at RobotSocket height.");
            foreach (string foot in new[] { "FootL", "FootR" })
            {
                Vector3[] points = Vertices(Child(robot, foot).gameObject).Select(socket.InverseTransformPoint).ToArray();
                Require(points.All(point => new Vector2(point.x, point.z).magnitude <= 0.7f),
                    $"{robot.name}/{foot} must fit on the relay placement footprint.");
            }
        }

        private static GameObject Spawn(string assetPath)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            Require(prefab != null, "Missing " + assetPath);
            return (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        }

        private static Transform Child(GameObject parent, string name)
        {
            Transform child = parent.transform.Find(name);
            Require(child != null, $"Missing direct child {parent.name}/{name}.");
            Require(child.localScale == Vector3.one, $"Non-unit scale: {parent.name}/{name}.");
            return child;
        }

        private static void Mount(GameObject model, Transform socket)
        {
            model.transform.SetParent(socket, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
        }

        private static Vector3[] Vertices(GameObject model) => model.GetComponentsInChildren<MeshFilter>()
            .SelectMany(filter => filter.sharedMesh.vertices.Select(filter.transform.TransformPoint)).ToArray();

        private static Bounds BoundsOf(GameObject model)
        {
            Vector3[] points = Vertices(model);
            Require(points.Length > 0, $"No visible mesh points on {model.name}.");
            var bounds = new Bounds(points[0], Vector3.zero);
            foreach (Vector3 point in points)
                bounds.Encapsulate(point);
            return bounds;
        }

        private static void CheckModel(GameObject model, Vector3 maxSize)
        {
            Require(model.transform.position == Vector3.zero && model.transform.rotation == Quaternion.identity &&
                model.transform.localScale == Vector3.one, "Model root must be normalized: " + model.name);
            long triangles = 0;
            foreach (MeshRenderer renderer in model.GetComponentsInChildren<MeshRenderer>())
            {
                Mesh mesh = renderer.GetComponent<MeshFilter>()?.sharedMesh;
                Require(mesh != null && AssetDatabase.Contains(mesh) && mesh.vertexCount > 0 &&
                    mesh.uv.Length == mesh.vertexCount && mesh.normals.Length == mesh.vertexCount,
                    "Missing persistent mesh, UV or normals: " + renderer.name);
                Require(renderer.sharedMaterials.Length == mesh.subMeshCount && renderer.sharedMaterials.All(material =>
                    material != null && AssetDatabase.Contains(material) && material.shader != null && material.shader.isSupported),
                    "Missing persistent material: " + renderer.name);
                for (int part = 0; part < mesh.subMeshCount; part++)
                    triangles += mesh.GetIndexCount(part) / 3;
            }
            Bounds bounds = BoundsOf(model);
            Require(Mathf.Abs(bounds.min.y) < 0.01f && bounds.size.y > 0.03f &&
                bounds.size.x <= maxSize.x + 0.003f && bounds.size.y <= maxSize.y && bounds.size.z <= maxSize.z + 0.003f,
                $"{model.name} is outside its footprint: {bounds.size.ToString("F3")}.");
            Debug.Log($"{model.name}: bounds {bounds.size.ToString("F3")} m, {triangles} triangles.");
        }

        private static void Capture(string directory, GameObject bore, GameObject adjacentBore, GameObject slot,
            GameObject robot, GameObject filter)
        {
            // Preview scene only; the project scenes and gameplay actor prefabs retain their existing links.
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = Vector3.one * 8;
            ground.transform.position = Vector3.down * 0.014f;
            var floor = new Material(Shader.Find("Standard")) { color = new Color(0.31f, 0.46f, 0.58f) };
            floor.SetFloat("_Glossiness", 0.12f);
            ground.GetComponent<Renderer>().sharedMaterial = floor;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.26f, 0.30f, 0.36f);
            AddLight(new Vector3(4, 7, 5), new Color(1, .96f, .90f), .76f, true);
            AddLight(new Vector3(-5, 4, 3), new Color(.83f, .92f, 1), .28f, false);
            AddLight(new Vector3(2, 5, -5), Color.white, .34f, false);
            var camera = new GameObject("Equipment preview camera").AddComponent<Camera>();
            camera.orthographic = true;
            camera.allowHDR = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = floor.color;

            adjacentBore.SetActive(false);
            Vector3 centeredChord = Quaternion.Euler(0, 180, 0) * adjacentBore.transform.position;
            bore.transform.position = new Vector3(1.25f, 0, 0);
            bore.transform.rotation = Quaternion.identity;
            slot.transform.position = new Vector3(-1.15f, 0, 0);
            robot.SetActive(false);
            Frame(camera, new Vector3(0, .72f, 0), new Vector3(2, 4, 7), 1.6f);
            Render(camera, Path.Combine(directory, "equipment.png"));

            adjacentBore.SetActive(true);
            bore.transform.position = -centeredChord * .5f;
            adjacentBore.transform.position = centeredChord * .5f;
            adjacentBore.transform.rotation = Quaternion.Euler(0, 3.6f, 0);
            slot.transform.position = new Vector3(1, 0, 1.95f);
            robot.SetActive(true);
            var filterSlot = Spawn(Art + "RelaySlot/RelaySlot.prefab");
            filterSlot.transform.position = new Vector3(-1, 0, 1.95f);
            Mount(filter, Child(filterSlot, "RobotSocket"));
            filter.SetActive(true);
            Mount(Spawn(Graybox + "IceCube.prefab"), Child(bore, "Output"));
            Mount(Spawn(Graybox + "IceCube.prefab"), Child(filter, "CargoSocket"));
            Frame(camera, new Vector3(0, .45f, .95f), new Vector3(0, 9, 8), 2.5f);
            Render(camera, Path.Combine(directory, "equipment-gameplay.png"));
            UnityEngine.Object.DestroyImmediate(floor);
        }

        private static void AddLight(Vector3 direction, Color color, float intensity, bool shadows)
        {
            var light = new GameObject("Preview light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            light.transform.rotation = Quaternion.LookRotation(-direction);
        }

        private static void Frame(Camera camera, Vector3 target, Vector3 offset, float size)
        {
            camera.transform.position = target + offset;
            camera.transform.LookAt(target);
            camera.orthographicSize = size;
        }

        private static void Render(Camera camera, string path)
        {
            var target = new RenderTexture(1600, 1050, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var pixels = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            RenderTexture prior = RenderTexture.active;
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(path, pixels.EncodeToPNG());
                Debug.Log("Saved Unity preview " + path);
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = prior;
                UnityEngine.Object.DestroyImmediate(pixels);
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
