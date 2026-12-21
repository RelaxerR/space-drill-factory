using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpaceDrillFactory.Art3D
{
    // CHR03. The tool mounts by its tip. Both meshes turn about local +Y through that tip.
    public static class HandDrillBuilder
    {
        const string Root = "Assets/SpaceDrillFactory/Art/3D/HandDrill/";
        static readonly Vector3 Left = new(-.16f, .89f, 0);
        static readonly Vector3 Right = new(.16f, 1.12f, 0);

        [MenuItem("Tools/Space Drill Factory/Art/Build Hand Drill")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Build the drill in Edit Mode.");

            Material steel = Finish("BrushedSteel", new Color(.82f, .88f, .96f), .42f, .49f);
            Material orange = Finish("OrangeEnamel", new Color(1, .45f, .07f), .12f, .38f);
            Material rubber = Finish("GripRubber", new Color(.16f, .19f, .26f), 0, .22f);

            var root = new GameObject("HandDrill");
            try
            {
                Child(root.transform, "Tip", Vector3.zero);
                var handle = Rotor(root.transform, "Handle", Crank(), steel, rubber);
                Child(handle, "Grip_L", Left);
                Child(handle, "Grip_R", Right);
                Rotor(root.transform, "Auger", Bit(), steel, orange);

                PrefabUtility.SaveAsPrefabAsset(root, Root + "HandDrill.prefab", out bool saved);
                if (!saved)
                    throw new IOException("Cannot save HandDrill.prefab");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        static Transform Child(Transform parent, string name, Vector3 position)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.localPosition = position;
            return child;
        }

        static Transform Rotor(Transform parent, string name, Surface shape, params Material[] finishes)
        {
            Transform pivot = Child(parent, name, Vector3.zero);
            pivot.gameObject.AddComponent<MeshFilter>().sharedMesh = shape.Bake("Drill" + name);
            pivot.gameObject.AddComponent<MeshRenderer>().sharedMaterials = finishes;
            return pivot;
        }

        static Material Finish(string name, Color color, float metallic, float smoothness)
        {
            var finish = new Material(Shader.Find("Standard")) { name = name, color = color };
            finish.SetFloat("_Metallic", metallic);
            finish.SetFloat("_Glossiness", smoothness);
            string path = Root + name + ".mat";
            if (!File.Exists(path))
            {
                AssetDatabase.CreateAsset(finish, path);
                return finish;
            }
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!existing)
                throw new IOException("Unexpected asset at " + path);
            EditorUtility.CopySerialized(finish, existing);
            Object.DestroyImmediate(finish);
            EditorUtility.SetDirty(existing);
            AssetDatabase.SaveAssetIfDirty(existing);
            return existing;
        }

        static Surface Crank()
        {
            var shape = new Surface();
            // Sweep a steel tube through quarter bends. Its ends sit inside the ferrule and grip.
            var tube = new List<Ring>();
            void Bend(float x, float y, float radius, float start, float end)
            {
                for (int i = 0; i <= 4; i++)
                {
                    float a = Mathf.Lerp(start, end, i / 4f) * Mathf.Deg2Rad;
                    var axis = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                    tube.Add(new Ring(new Vector3(x, y, 0) + axis * radius, axis, .016f));
                }
            }

            tube.Add(new Ring(0, .70f, .016f));
            Bend(-.032f, .724f, .032f, 0, 90);
            Bend(Left.x + .032f, .788f, -.032f, 90, 0);
            Bend(Left.x + .026f, .979f, -.026f, 0, -90);
            Bend(Right.x - .026f, 1.031f, .026f, -90, 0);
            tube.Add(new Ring(Right.x, 1.06f, .016f));
            shape.Sweep(0, tube, 10, 0, .47f);

            void Grip(Vector3 center, float v)
            {
                var rings = new List<Ring>();
                void Row(float offset, float radius) =>
                    rings.Add(new Ring(center.x, center.y + offset, radius));
                Row(-.090f, .026f);
                Row(-.087f, .032f);
                Row(-.081f, .034f);
                foreach (float groove in new[] { -.045f, 0, .045f })
                {
                    Row(groove - .005f, .034f);
                    Row(groove, .030f);
                    Row(groove + .005f, .034f);
                }
                Row(.081f, .034f);
                Row(.087f, .032f);
                Row(.090f, .026f);
                shape.Sweep(1, rings, 12, v, v + .24f);
            }

            Grip(Left, .49f);
            Grip(Right, .75f);
            return shape;
        }

        static Surface Bit()
        {
            var shape = new Surface();
            shape.Sweep(1, new Ring[]
            {
                new(0, .045f, .023f), new(0, .060f, .028f), new(0, .655f, .028f),
                new(0, .660f, .041f), new(0, .667f, .047f), new(0, .705f, .047f),
                new(0, .716f, .038f), new(0, .718f, .030f)
            }, 12, 0, .24f);
            shape.Sweep(0, new Ring[]
            {
                new(0, .635f, .029f), new(0, .641f, .034f), new(0, .660f, .034f)
            }, 12, .25f, .30f);
            shape.Sweep(0, new Ring[]
            {
                new(0, .032f, .033f), new(0, .055f, .033f), new(0, .063f, .029f)
            }, 6, .31f, .38f, true);

            // Thick helical flight with a separate narrow cutting bevel. Each face has its
            // own vertices along the crease, so highlights stay sharp along the full helix.
            const int steps = 64;
            Vector3 Flight(int i, int edge)
            {
                float t = i / (float)steps;
                float angle = t * 2.625f * 2 * Mathf.PI;
                float width = .099f - .047f * Mathf.Clamp01(1 - i / 5f)
                                     - .023f * Mathf.Clamp01(1 - (steps - i) / 4f);
                float r = edge switch { 0 or 4 => .024f, 1 => width - .006f, _ => width };
                float h = edge switch { 0 => .010f, 1 => .008f, 2 => .002f, 3 => -.005f, _ => -.010f };
                return new Vector3(Mathf.Cos(angle) * r, .065f + .446f * t + h, Mathf.Sin(angle) * r);
            }

            float[] bands = { .40f, .63f, .68f, .73f, .96f };
            for (int edge = 0; edge < 4; edge++)
                shape.Strip(steps, 1, (i, j) => Flight(i, edge + j), 0, bands[edge], bands[edge + 1]);
            foreach (int i in new[] { 0, steps })
            {
                var rim = new Vector3[5];
                for (int j = 0; j < rim.Length; j++)
                    rim[j] = Flight(i, j);
                shape.Cap(0, rim, (rim[0] + rim[3]) * .5f, i == steps, .97f, 1f);
            }
            return shape;
        }

        readonly struct Ring
        {
            public readonly Vector3 Center;
            readonly Vector3 right;
            readonly float radius;

            public Ring(float x, float y, float radius) : this(new Vector3(x, y, 0), Vector3.right, radius) { }
            public Ring(Vector3 center, Vector3 right, float radius)
            {
                Center = center;
                this.right = right;
                this.radius = radius;
            }

            public Vector3 At(float a) => Center + radius * (right * Mathf.Cos(a) + Vector3.forward * Mathf.Sin(a));
        }

        sealed class Surface
        {
            readonly List<Vector3> vertices = new();
            readonly List<Vector2> uv = new();
            readonly List<int>[] triangles = { new(), new() };
            readonly List<(int a, int b)> seams = new();

            public void Sweep(int slot, IList<Ring> rings, int sides, float v0, float v1, bool pointed = false)
            {
                Vector3 Point(int i, int j) => rings[i].At((j % sides) * 2 * Mathf.PI / sides);
                int start = vertices.Count;
                Strip(rings.Count - 1, sides, Point, slot, v0, v1 - .02f);
                for (int i = 0; i < rings.Count; i++)
                {
                    int a = start + i * (sides + 1);
                    seams.Add((a, a + sides));
                }
                foreach (int i in new[] { 0, rings.Count - 1 })
                {
                    var rim = new Vector3[sides];
                    for (int j = 0; j < sides; j++)
                        rim[j] = Point(i, j);
                    Vector3 center = pointed && i == 0 ? Vector3.zero : rings[i].Center;
                    Cap(slot, rim, center, i > 0, v1 - .02f, v1);
                }
            }

            public void Strip(int rows, int cols, Func<int, int, Vector3> point, int slot, float v0, float v1)
            {
                for (int i = 0; i <= rows; i++)
                for (int j = 0; j <= cols; j++)
                {
                    int a = vertices.Count;
                    vertices.Add(point(i, j));
                    uv.Add(new Vector2(j / (float)cols, Mathf.Lerp(v0, v1, i / (float)rows)));
                    if (i == rows || j == cols)
                        continue;
                    int b = a + cols + 1;
                    triangles[slot].AddRange(new[] { a, b, b + 1, a, b + 1, a + 1 });
                }
            }

            public void Cap(int slot, Vector3[] rim, Vector3 center, bool flip, float v0, float v1)
            {
                int start = vertices.Count;
                vertices.Add(center);
                var middle = new Vector2(flip ? .75f : .25f, (v0 + v1) * .5f);
                uv.Add(middle);
                for (int i = 0; i < rim.Length; i++)
                {
                    float a = i * 2 * Mathf.PI / rim.Length;
                    vertices.Add(rim[i]);
                    uv.Add(middle + new Vector2(.24f * Mathf.Cos(a), .48f * (v1 - v0) * Mathf.Sin(a)));
                    int b = start + 1 + i;
                    int c = start + 1 + (i + 1) % rim.Length;
                    triangles[slot].AddRange(new[] { start, flip ? c : b, flip ? b : c });
                }
            }

            public Mesh Bake(string name)
            {
                // Rewrite the persistent buffers even if the vertex count hasn't changed.
                string path = Root + name + ".asset";
                bool exists = File.Exists(path);
                var mesh = exists ? AssetDatabase.LoadAssetAtPath<Mesh>(path) : new Mesh { name = name };
                if (!mesh)
                    throw new IOException("Unexpected asset at " + path);
                mesh.Clear(false);
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uv);
                mesh.subMeshCount = triangles.Length;
                for (int i = 0; i < triangles.Length; i++)
                    mesh.SetTriangles(triangles[i], i);
                mesh.RecalculateNormals();
                Vector3[] normals = mesh.normals;
                foreach (var (a, b) in seams)
                    normals[a] = normals[b] = (normals[a] + normals[b]).normalized;
                mesh.normals = normals;
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                if (exists)
                {
                    EditorUtility.SetDirty(mesh);
                    AssetDatabase.SaveAssetIfDirty(mesh);
                }
                else
                    AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
        }
    }
}
