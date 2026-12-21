using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpaceDrillFactory.Art3D
{
    // S-07 MAC01. Dimensions in metres relative to BorePoint/DrillSocket.
    public static class AutoDrillBuilder
    {
        const string Folder = "Assets/SpaceDrillFactory/Art/3D/AutoDrill/";
        enum Paint { Orange, Amber, Copper, Rubber, Trim, Steel, Edge, Cyan }
        static readonly Color32[] Palette =
        {
            new(255, 119, 16, 255), new(255, 156, 30, 255), new(206, 78, 12, 255),
            new(31, 38, 58, 255), new(59, 69, 95, 255), new(189, 199, 224, 255),
            new(255, 194, 63, 255), new(34, 240, 255, 255)
        };

        [MenuItem("Tools/Space Drill Factory/Art/Build Auto Drill")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Build the drill in Edit Mode.");

            var enamel = Asset("AutoDrillEnamel.mat", () => new Material(Shader.Find("Standard")));
            enamel.mainTexture = Atlas(false);
            enamel.SetFloat("_Glossiness", .42f);
            enamel.EnableKeyword("_EMISSION");
            enamel.SetTexture("_EmissionMap", Atlas(true));
            enamel.SetColor("_EmissionColor", Color.white);
            enamel.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            Save(enamel);

            var drill = new GameObject("AutoDrill");
            try
            {
                void Node(string name, Vector3 pivot, Surface surface = null)
                {
                    var child = new GameObject(name);
                    child.transform.SetParent(drill.transform, false);
                    child.transform.localPosition = pivot;
                    if (surface == null) return;
                    child.AddComponent<MeshFilter>().sharedMesh = surface.Bake(name, pivot);
                    child.AddComponent<MeshRenderer>().sharedMaterial = enamel;
                }

                Node("Tripod", Vector3.zero, Tripod());
                Node("Auger", Vector3.zero, Auger());
                Node("Motor", new Vector3(0, 1.34f, 0), Motor());
                Node("Output", new Vector3(0, .01f, .78f));
                PrefabUtility.SaveAsPrefabAsset(drill, Folder + "AutoDrill.prefab", out bool saved);
                if (!saved) throw new IOException("Could not save AutoDrill.prefab");
            }
            finally { Object.DestroyImmediate(drill); }
        }

        static T Asset<T>(string file, Func<T> create) where T : Object
        {
            string path = Folder + file;
            if (File.Exists(path))
            {
                var existing = AssetDatabase.LoadAssetAtPath<T>(path);
                if (!existing) throw new IOException("Unexpected asset at " + path);
                return existing;
            }

            var asset = create();
            asset.name = Path.GetFileNameWithoutExtension(file);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        static void Save(Object asset)
        {
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
        }

        static Texture2D Atlas(bool glow)
        {
            var texture = Asset(glow ? "AutoDrillGlow.asset" : "AutoDrillPaint.asset",
                () => new Texture2D(16, 8, TextureFormat.RGBA32, false));
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < 8; ++y)
            for (int x = 0; x < 16; ++x)
            {
                int swatch = y / 4 * 4 + x / 4;
                texture.SetPixel(x, y, glow && swatch != (int)Paint.Cyan ? Color.black : (Color)Palette[swatch]);
            }
            texture.Apply();
            Save(texture);
            return texture;
        }

        static Surface Tripod()
        {
            var s = new Surface();
            void Leg(Vector3 foot)
            {
                // Rubber sole stays horizontal. The piston and sockets follow the inclined strut.
                s.Lathe(foot, Vector3.up, Paint.Rubber, 12,
                    (0, .097f), (.015f, .116f), (.058f, .116f), (.074f, .106f));
                s.Lathe(foot, Vector3.up, Paint.Trim, 12,
                    (.058f, .113f), (.092f, .090f), (.098f, .078f));
                Vector3 anchor = foot.normalized * .305f + Vector3.up * 1.295f;
                Vector3 start = foot + Vector3.up * .084f;
                Vector3 axis = (anchor - start).normalized;
                float length = Vector3.Distance(anchor, start);
                s.Lathe(start, axis, Paint.Rubber, 10, (0, .051f), (.046f, .051f), (.054f, .043f));
                s.Lathe(start, axis, Paint.Steel, 10, (.039f, .037f), (length - .086f, .037f));
                s.Lathe(anchor, axis, Paint.Orange, 12,
                    (-.144f, .048f), (-.134f, .061f), (-.049f, .061f),
                    (-.041f, .071f), (.018f, .071f), (.046f, .049f));
            }

            Leg(new Vector3(-.635f, 0, .335f));
            Leg(new Vector3(.635f, 0, .335f));
            Leg(new Vector3(.35f, 0, -.41f));
            return s;
        }

        static Surface Motor()
        {
            var s = new Surface();
            void Drum(Paint color, int sides, params (float h, float r)[] profile) =>
                s.Lathe(Vector3.zero, Vector3.up, color, sides, profile);

            Drum(Paint.Copper, 16, (1.087f, .096f), (1.103f, .112f), (1.203f, .112f));
            Drum(Paint.Orange, 24, (1.177f, .277f), (1.192f, .305f), (1.212f, .319f),
                (1.666f, .319f), (1.686f, .310f));
            Drum(Paint.Rubber, 24, (1.353f, .317f), (1.362f, .329f),
                (1.443f, .329f), (1.452f, .317f));
            // Inset lid with a shadow groove just inside the rolled lip.
            Drum(Paint.Amber, 24, (1.665f, .318f), (1.697f, .302f),
                (1.717f, .269f), (1.717f, .257f), (1.704f, .252f));
            Drum(Paint.Orange, 24, (1.701f, .249f), (1.722f, .244f), (1.730f, .224f));

            foreach (float height in new[] { 1.285f, 1.553f })
            {
                var center = Vector3.up * height;
                s.Lathe(center, Vector3.forward, Paint.Copper, 12,
                    (.300f, .062f), (.318f, .062f), (.324f, .055f));
                s.Lathe(center, Vector3.forward, Paint.Cyan, 12,
                    (.318f, .054f), (.332f, .052f), (.342f, .039f), (.347f, .022f));
            }
            return s;
        }

        static Surface Auger()
        {
            var s = new Surface();
            s.Lathe(Vector3.zero, Vector3.up, Paint.Orange, 12,
                (0, .053f), (.036f, .072f), (1.055f, .072f));
            s.Lathe(Vector3.zero, Vector3.up, Paint.Orange, 12,
                (1.026f, .075f), (1.041f, .091f), (1.109f, .091f));

            // Three helical turns. The outer blade tapers into the shaft at both ends.
            const int steps = 60;
            Vector3 Blade(int i, int edge)
            {
                float t = i / (float)steps;
                float angle = t * 6 * Mathf.PI;
                float radius = .188f - .103f * Mathf.Clamp01(1 - i / 5f)
                                     - .079f * Mathf.Clamp01(1 - (steps - i) / 5f);
                float r = edge switch { 0 or 4 => .068f, 1 => radius - .011f, _ => radius };
                float dy = edge switch { 0 => .029f, 1 => .013f, 2 => .005f, 3 => -.014f, _ => -.038f };
                return new Vector3(r * Mathf.Cos(angle), .052f + .911f * t + dy, r * Mathf.Sin(angle));
            }

            Paint[] faces = { Paint.Amber, Paint.Edge, Paint.Orange, Paint.Copper };
            for (int edge = 0; edge < faces.Length; edge++)
                s.Strip(faces[edge], steps, 1, (i, j) => Blade(i, edge + j));
            foreach (int end in new[] { 0, steps })
                s.Cap(Paint.Orange, 5, j => Blade(end, j), end == steps);
            return s;
        }

        sealed class Surface
        {
            readonly List<Vector3> vertices = new();
            readonly List<Vector2> uv = new();
            readonly List<int> indices = new();
            readonly List<(int a, int b)> seams = new();

            void Vertex(Vector3 point, Paint paint, float u, float v)
            {
                // Each swatch spans 4 x 4 texels. UVs stay a half texel clear of its edges.
                int tile = (int)paint;
                vertices.Add(point);
                uv.Add(new Vector2(((tile % 4) * 4 + .5f + 3 * u) / 16,
                    ((tile / 4) * 4 + .5f + 3 * v) / 8));
            }

            public void Lathe(Vector3 origin, Vector3 axis, Paint paint, int sides,
                params (float h, float r)[] profile)
            {
                Quaternion rotation = Quaternion.FromToRotation(Vector3.up, axis);
                Vector3 Point(int i, int j)
                {
                    float a = (j % sides) * 2 * Mathf.PI / sides;
                    var (h, r) = profile[i];
                    return origin + rotation * new Vector3(r * Mathf.Cos(a), h, r * Mathf.Sin(a));
                }

                int first = vertices.Count;
                Strip(paint, profile.Length - 1, sides, Point);
                for (int i = 0; i < profile.Length; i++)
                {
                    int a = first + i * (sides + 1);
                    seams.Add((a, a + sides));
                }
                Cap(paint, sides, j => Point(0, j), false);
                Cap(paint, sides, j => Point(profile.Length - 1, j), true);
            }

            public void Strip(Paint paint, int rows, int columns, Func<int, int, Vector3> point)
            {
                for (int i = 0; i <= rows; ++i)
                for (int j = 0; j <= columns; ++j)
                {
                    int a = vertices.Count;
                    Vertex(point(i, j), paint, j / (float)columns, i / (float)rows);
                    if (i == rows || j == columns) continue;
                    int b = a + columns + 1;
                    indices.AddRange(new[] { a, b, b + 1, a, b + 1, a + 1 });
                }
            }

            public void Cap(Paint paint, int count, Func<int, Vector3> point, bool reverse)
            {
                int first = vertices.Count;
                Vector3 center = Vector3.zero;
                for (int j = 0; j < count; ++j)
                {
                    float a = j * 2 * Mathf.PI / count;
                    Vector3 p = point(j);
                    center += p;
                    Vertex(p, paint, .5f + .5f * Mathf.Cos(a), .5f + .5f * Mathf.Sin(a));
                    int b = first + j;
                    int c = first + (j + 1) % count;
                    indices.AddRange(new[] { first + count, reverse ? c : b, reverse ? b : c });
                }
                Vertex(center / count, paint, .5f, .5f);
            }

            public Mesh Bake(string name, Vector3 pivot)
            {
                var mesh = Asset("AutoDrill" + name + ".asset", () => new Mesh());
                for (int i = 0; i < vertices.Count; i++) vertices[i] -= pivot;
                mesh.Clear(false);
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(indices, 0);
                mesh.RecalculateNormals();
                var normals = mesh.normals;
                foreach (var (a, b) in seams)
                    normals[a] = normals[b] = (normals[a] + normals[b]).normalized;
                mesh.normals = normals;
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                Save(mesh);
                return mesh;
            }
        }
    }
}
