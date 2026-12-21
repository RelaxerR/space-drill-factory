using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpaceDrillFactory.Art3D
{
    // MAC04. The stand and its separately rotatable arrow share one opaque material.
    public static class RelaySlotBuilder
    {
        const string Folder = "Assets/SpaceDrillFactory/Art/3D/RelaySlot/";
        const float Deck = .07f;
        const float PlateRadius = .525f;
        const int Sides = 32;
        enum Paint { Rubber, Shell, Bevel, Orange, Steel, Aqua, Teal, Ink }
        static readonly Color32[] Colors =
        {
            new(31, 38, 58, 255), new(59, 69, 98, 255), new(102, 122, 154, 255),
            new(255, 136, 24, 255), new(189, 199, 224, 255), new(34, 240, 255, 255),
            new(6, 140, 183, 255), new(10, 19, 39, 255)
        };

        [MenuItem("Tools/Space Drill Factory/Art/Build relay slot")]
        public static void Build()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(Folder + "RelayEnamel.mat");
            if (!material)
            {
                material = new Material(Shader.Find("Standard")) { name = "RelayEnamel" };
                AssetDatabase.CreateAsset(material, Folder + "RelayEnamel.mat");
            }
            material.mainTexture = Atlas();
            material.SetFloat("_Glossiness", .32f);
            EditorUtility.SetDirty(material);

            var root = new GameObject("RelaySlot");
            try
            {
                void Part(string name, Geometry surface)
                {
                    var child = new GameObject(name);
                    child.transform.SetParent(root.transform, false);
                    child.AddComponent<MeshFilter>().sharedMesh = surface.Save("Relay" + name);
                    child.AddComponent<MeshRenderer>().sharedMaterial = material;
                }

                Part("Base", Stand());
                Part("Axis", Arrow());
                var socket = new GameObject("RobotSocket").transform;
                socket.SetParent(root.transform, false);
                socket.localPosition = Vector3.up * Deck;
                PrefabUtility.SaveAsPrefabAsset(root, Folder + "RelaySlot.prefab", out bool saved);
                if (!saved) throw new InvalidOperationException("Could not save RelaySlot.");
                AssetDatabase.SaveAssets();
            }
            finally { Object.DestroyImmediate(root); }
        }

        // The deck occupies the lower 112 rows. A painted pair of tracks is covered by
        // RobotPenguin's feet at the socket, leaving its contact plane perfectly level.
        static Texture2D Atlas()
        {
            const string path = Folder + "RelayPaint.asset";
            var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (!atlas)
            {
                atlas = new Texture2D(128, 128, TextureFormat.RGBA32, false)
                {
                    name = "RelayPaint", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
                };
                AssetDatabase.CreateAsset(atlas, path);
            }
            var pixels = new Color32[128 * 128];
            for (int row = 0; row < 128; row++)
            for (int col = 0; col < 128; col++)
            {
                pixels[row * 128 + col] = row < 112 ? DeckPixel(col, row) : Colors[col / 16];
            }
            atlas.SetPixels32(pixels);
            atlas.Apply();
            EditorUtility.SetDirty(atlas);
            return atlas;
        }

        // Bake fractional track coverage once in the editor, keeping the mobile atlas at 64 KiB.
        static Color32 DeckPixel(int col, int row)
        {
            const int samples = 8;
            int covered = 0;
            for (int j = 0; j < samples; j++)
            for (int i = 0; i < samples; i++)
            {
                float x = Mathf.Abs((col + (i + .5f) / samples - 64) * PlateRadius / 52) - .179f;
                float z = (row + (j + .5f) / samples - 56) * PlateRadius / 52;
                bool Oval(float cx, float cz, float rx, float rz)
                {
                    float u = (x - cx) / rx, v = (z - cz) / rz;
                    return u * u + v * v <= 1;
                }
                if (Oval(0, .047f, .121f, .147f)
                    || Oval(-.069f, .162f, .046f, .095f)
                    || Oval(.022f, .197f, .048f, .111f)
                    || Oval(.107f, .16f, .042f, .095f))
                    covered++;
            }
            return Color32.Lerp(Colors[(int)Paint.Shell], Colors[(int)Paint.Steel],
                (float)covered / (samples * samples));
        }

        static Geometry Stand()
        {
            var g = new Geometry();
            for (int i = 0; i < Sides; ++i)
            {
                Vector3 Rim(int index, float radius, float y)
                {
                    float angle = index % Sides * (2 * Mathf.PI / Sides);
                    return new Vector3(radius * Mathf.Sin(angle), y, radius * Mathf.Cos(angle));
                }
                void Band(Paint paint, float r0, float y0, float r1, float y1)
                {
                    g.Quad(paint, Rim(i, r0, y0), Rim(i + 1, r0, y0), Rim(i + 1, r1, y1), Rim(i, r1, y1));
                }

                g.Triangle(Paint.Rubber, Vector3.zero, Rim(i + 1, .665f, 0), Rim(i, .665f, 0));
                Band(Paint.Rubber, .665f, 0, .70f, .021f);
                Band(Paint.Shell, .70f, .021f, .70f, .045f);
                Band(Paint.Bevel, .70f, .045f, .67f, Deck);
                Band(Paint.Rubber, .67f, Deck, .64f, Deck);
                // Four enamel grips with cyan side lights and a clear field at the arrow.
                int segment = Mathf.Min(i, Sides - 1 - i);
                bool grip = segment >= 3 && segment <= 6 || segment >= 9 && segment <= 12;
                bool light = segment == 7 || segment == 8;
                Band(grip ? Paint.Orange : Paint.Rubber, .64f, Deck, .622f, Deck);
                Band(grip ? Paint.Orange : light ? Paint.Aqua : Paint.Rubber, .622f, Deck, .572f, Deck);
                Band(grip ? Paint.Orange : Paint.Rubber, .572f, Deck, .554f, Deck);
                Band(Paint.Ink, .554f, Deck, PlateRadius, Deck);
                g.Triangle(null, Vector3.up * Deck, Rim(i, PlateRadius, Deck), Rim(i + 1, PlateRadius, Deck));
            }
            return g;
        }

        static Geometry Arrow()
        {
            var g = new Geometry();
            // Outlined chevron along +Z. All vertices rotate about the stand's origin.
            void Chevron(Paint side, Paint face, float low, float high, float width,
                float back, float shoulder, float tip, float notch)
            {
                Vector3[] p =
                {
                    new(-width, high, back), new(-width, high, shoulder), new(0, high, tip),
                    new(width, high, shoulder), new(width, high, back), new(0, high, notch)
                };
                var rise = Vector3.up * (high - low);
                for (int i = 0; i < p.Length; i++)
                {
                    Vector3 a = p[i], b = p[(i + 1) % p.Length];
                    g.Quad(side, a - rise, b - rise, b, a);
                }
                g.Quad(face, p[0], p[1], p[2], p[5]);
                g.Quad(face, p[5], p[2], p[3], p[4]);
            }
            Chevron(Paint.Rubber, Paint.Ink, Deck, .084f, .30f, .356f, .51f, .683f, .518f);
            Chevron(Paint.Teal, Paint.Aqua, .084f, .095f, .266f, .416f, .489f, .642f, .56f);
            return g;
        }

        sealed class Geometry
        {
            readonly List<Vector3> vertices = new();
            readonly List<Vector2> uv = new();
            readonly List<int> indices = new();

            // Planar mapping per facet, with padding around each flat colour in the atlas.
            void Face(Paint? paint, Vector3 a, Vector3 b, Vector3 c, Vector3? d)
            {
                int first = vertices.Count;
                Vector3 u = (b - a).normalized;
                Vector3 v = Vector3.Cross(Vector3.Cross(u, c - a), u).normalized;
                void Vertex(Vector3 p)
                {
                    vertices.Add(p);
                    uv.Add(paint.HasValue
                        ? new Vector2((int)paint.Value * 16 + 8 + 6 * Vector3.Dot(p - a, u),
                            120 + 6 * Vector3.Dot(p - a, v)) / 128
                        : (new Vector2(64, 56) + new Vector2(p.x, p.z) * (52 / PlateRadius)) / 128);
                }
                Vertex(a);
                Vertex(b);
                Vertex(c);
                indices.Add(first);
                indices.Add(first + 1);
                indices.Add(first + 2);
                if (!d.HasValue) return;
                Vertex(d.Value);
                indices.Add(first);
                indices.Add(first + 2);
                indices.Add(first + 3);
            }

            public void Triangle(Paint? paint, Vector3 a, Vector3 b, Vector3 c) => Face(paint, a, b, c, null);
            public void Quad(Paint paint, Vector3 a, Vector3 b, Vector3 c, Vector3 d) => Face(paint, a, b, c, d);

            public Mesh Save(string name)
            {
                string path = Folder + name + ".asset";
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (!mesh)
                {
                    mesh = new Mesh { name = name };
                    AssetDatabase.CreateAsset(mesh, path);
                }
                mesh.Clear();
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(indices, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                EditorUtility.SetDirty(mesh);
                return mesh;
            }
        }
    }
}
