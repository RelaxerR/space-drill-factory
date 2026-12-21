using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using static UnityEngine.Mathf;

namespace SpaceDrillFactory.Art3D
{
    // CHR04 / CHR05. Rigid parts share a bind pose, meshes and one palette material.
    public static class RobotBuilder
    {
        const string Folder = "Assets/SpaceDrillFactory/Art/3D/Robots/";
        enum Paint { Shell, Trim, Visor, Porcelain, Steel, Orange, Mouth, Violet, Lilac, Cyan, Mint, Gold, Laser }
        static readonly Color32[] Swatches =
        {
            new(59, 69, 98, 255), new(31, 38, 58, 255), new(10, 19, 39, 255),
            new(255, 248, 243, 255), new(189, 199, 224, 255), new(255, 136, 24, 255),
            new(111, 40, 25, 255), new(110, 63, 203, 255),
            new(175, 125, 254, 255), new(34, 240, 255, 255), new(37, 255, 166, 255),
            new(255, 177, 21, 255), new(245, 154, 255, 255)
        };

        [MenuItem("Tools/Space Drill Factory/Art/Build robot penguins")]
        public static void Build()
        {
            var mat = new Material(Shader.Find("Standard")) { name = "RobotEnamel" };
            mat.mainTexture = Palette(false);
            mat.SetFloat("_Glossiness", .42f);
            mat.EnableKeyword("_EMISSION");
            mat.SetTexture("_EmissionMap", Palette(true));
            mat.SetColor("_EmissionColor", Color.white);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            mat = Save(mat, ".mat");

            var robot = new GameObject("RobotPenguin");
            try
            {
                var root = robot.transform;
                void Part(Transform joint, Surface shell)
                {
                    joint.gameObject.AddComponent<MeshFilter>().sharedMesh =
                        shell.SaveMesh(joint.name, joint.position);
                    joint.gameObject.AddComponent<MeshRenderer>().sharedMaterial = mat;
                }

                Part(Joint(root, "Body", 0, .51f, 0), Body());
                var neck = Joint(root, "Neck", 0, .77f, 0);
                Part(neck, Head());
                foreach (int side in new[] { -1, 1 })
                {
                    string suffix = side == -1 ? "L" : "R";
                    Part(Joint(root, "Flipper" + suffix, side * .338f, .667f, .071f), Flipper(side));
                    Part(Joint(root, "Foot" + suffix, side * .179f, .106f, 0), Foot(side));
                }

                // IceCube has its origin on the bottom face. Preserve Graybox arrow origins too.
                Joint(root, "CargoSocket", 0, .5f, .57f);
                var output = Joint(root, "Output", 0, .5f, .8f);
                WritePrefab(robot);

                robot.name = "FilterPenguin";
                output.name = "OutputB";
                Joint(root, "OutputA", -.58f, .5f, 0);
                var scanner = Joint(neck, "Scanner", 0, .56f, .04f);
                Part(scanner, Scanner());
                Joint(scanner, "BeamSocket", 0, .082f, .181f);
                Part(Joint(scanner, "IndicatorA", -.32f, .124f, 0), Indicator(-1, Paint.Mint));
                Part(Joint(scanner, "IndicatorB", .32f, .124f, 0), Indicator(1, Paint.Gold));
                WritePrefab(robot);
                AssetDatabase.SaveAssets();
            }
            finally { Object.DestroyImmediate(robot); }
        }

        static Transform Joint(Transform parent, string name, float x, float y, float z)
        {
            var joint = new GameObject(name).transform;
            joint.SetParent(parent, false);
            joint.localPosition = new(x, y, z);
            return joint;
        }

        static void WritePrefab(GameObject root)
        {
            PrefabUtility.SaveAsPrefabAsset(root, Folder + root.name + ".prefab", out bool ok);
            if (!ok) throw new InvalidOperationException("Could not save " + root.name);
        }

        static T Save<T>(T value, string extension) where T : Object
        {
            string path = Folder + value.name + extension;
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!asset)
            {
                AssetDatabase.CreateAsset(value, path);
                return value;
            }
            EditorUtility.CopySerialized(value, asset);
            EditorUtility.SetDirty(asset);
            Object.DestroyImmediate(value);
            return asset;
        }

        static Texture2D Palette(bool emission)
        {
            var texture = new Texture2D(16, 16, TextureFormat.RGBA32, false)
            {
                name = emission ? "RobotGlow" : "RobotPaint",
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            for (int y = 0; y < 16; ++y)
            for (int x = 0; x < 16; ++x)
            {
                int index = y / 4 * 4 + x / 4;
                bool dark = index >= Swatches.Length || (emission && index < (int)Paint.Cyan);
                texture.SetPixel(x, y, dark ? Color.black : (Color)Swatches[index]);
            }
            texture.Apply();
            return Save(texture, ".asset");
        }

        static Surface Body()
        {
            var s = new Surface();
            s.Loft(Paint.Shell, 16,
                Up(.094f, .176f, .144f), Up(.13f, .282f, .226f), Up(.26f, .354f, .297f),
                Up(.465f, .39f, .332f), Up(.622f, .368f, .311f), Up(.769f, .296f, .24f),
                Up(.827f, .23f, .19f));
            s.Loft(Paint.Porcelain, 12,
                Up(.113f, .121f, .107f, 0, .093f), Up(.174f, .224f, .169f, 0, .112f),
                Up(.345f, .291f, .218f, 0, .147f), Up(.514f, .303f, .231f, 0, .147f),
                Up(.681f, .251f, .218f, 0, .114f), Up(.784f, .173f, .152f, 0, .105f));
            // Short mechanical tail.
            s.Loft(Paint.Trim, 10, Front(-.415f, .04f, .023f, 0, .226f),
                Front(-.337f, .12f, .07f, 0, .243f), Front(-.215f, .156f, .08f, 0, .27f));
            return s;
        }

        static Surface Foot(int side)
        {
            var s = new Surface();
            float x = side * .179f;
            s.Loft(Paint.Orange, 10, Up(0, .116f, .125f, x, .03f),
                Up(.045f, .14f, .17f, x, .048f), Up(.105f, .116f, .13f, x, .035f),
                Up(.158f, .083f, .083f, x));
            for (int i = -1; i <= 1; ++i)
            {
                float toe = x + i * .091f + side * .028f;
                float tip = .33f - Abs(i) * .044f;
                s.Loft(Paint.Orange, 8, Front(.069f, .061f, .047f, x + i * .063f, .065f),
                    Front(.176f, .067f, .061f, toe - side * .011f, .061f),
                    Front(tip - .043f, .058f, .044f, toe, .044f),
                    Front(tip, .028f, .022f, toe, .038f),
                    Front(tip + .006f, .008f, .007f, toe, .038f));
            }
            return s;
        }

        static Surface Flipper(int side)
        {
            var s = new Surface();
            Ring Hub(float x, float r) => Across(side * x, r, .667f, .071f, side);
            s.Loft(Paint.Trim, 12, Hub(.276f, .098f), Hub(.338f, .117f), Hub(.394f, .091f));
            s.Loft(Paint.Steel, 12, Hub(.384f, .074f), Hub(.404f, .071f), Hub(.419f, .056f));
            Ring Wing(float z, float x, float y, float rx, float ry) => Front(z, rx, ry, x * side, y);
            // Inner grip is tangent to the side of a 34 cm cube, z = .40 to .74.
            s.Loft(Paint.Shell, 12, Wing(.031f, .331f, .661f, .061f, .073f),
                Wing(.15f, .346f, .648f, .089f, .104f), Wing(.298f, .343f, .602f, .099f, .121f),
                Wing(.4f, .304f, .578f, .099f, .118f), Wing(.491f, .259f, .578f, .089f, .105f),
                Wing(.613f, .241f, .605f, .071f, .08f), Wing(.679f, .22f, .627f, .05f, .049f),
                Wing(.703f, .213f, .636f, .024f, .022f), Wing(.709f, .212f, .638f, .006f, .006f));
            return s;
        }

        static Surface Head()
        {
            var s = new Surface();
            Ring Hood(float z, float w, float h) => Front(z, w, h, 0, 1.02f);
            s.Loft(Paint.Shell, 20, Hood(-.334f, .012f, .011f), Hood(-.325f, .086f, .077f), Hood(-.291f, .189f, .163f),
                Hood(-.215f, .289f, .25f), Hood(-.116f, .352f, .302f), Hood(.01f, .381f, .33f),
                Hood(.126f, .36f, .309f), Hood(.218f, .317f, .257f), Hood(.246f, .294f, .224f));
            s.Loft(Paint.Trim, 20, Hood(.23f, .303f, .232f), Hood(.251f, .295f, .224f),
                Hood(.263f, .288f, .217f));
            s.Loft(Paint.Visor, 20, Hood(.256f, .286f, .215f), Hood(.302f, .25f, .187f),
                Hood(.341f, .166f, .126f), Hood(.361f, .077f, .06f), Hood(.365f, .01f, .008f));
            foreach (int side in new[] { -1, 1 })
            {
                Ring Ear(float x, float radius) => Across(side * x, radius, 1.003f, .008f, side);
                s.Loft(Paint.Steel, 16, Ear(.324f, .124f), Ear(.364f, .146f), Ear(.401f, .143f),
                    Ear(.421f, .12f));
                s.Loft(Paint.Trim, 16, Ear(.417f, .109f), Ear(.426f, .105f));
                s.Loft(Paint.Cyan, 16, Ear(.425f, .091f), Ear(.432f, .087f));
                s.Loft(Paint.Shell, 16, Ear(.431f, .06f), Ear(.438f, .057f));
                Eye(s, side);
            }

            // Open bill and contrasting lower jaw.
            s.Loft(Paint.Mouth, 10, Front(.343f, .085f, .043f, 0, .946f),
                Front(.396f, .068f, .033f, 0, .934f));
            s.Loft(Paint.Orange, 10, Front(.338f, .062f, .024f, 0, .921f),
                Front(.387f, .064f, .024f, 0, .899f), Front(.443f, .027f, .011f, 0, .913f));
            s.Loft(Paint.Orange, 12, Front(.341f, .076f, .041f, 0, .981f),
                Front(.382f, .102f, .036f, 0, .977f), Front(.454f, .052f, .023f, 0, .969f),
                Front(.478f, .018f, .009f, 0, .961f));
            return s;
        }

        static void Eye(Surface s, int side)
        {
            var rings = new Ring[11];
            for (int i = 0; i < rings.Length; i++)
            {
                float a = (i - 1) * PI / 8;
                float x = .126f * side + .062f * Cos(a);
                float y = .032f + .067f * Sin(a);
                float z = .375f - .96f * x * x - 1.64f * y * y;
                float r = i == 0 || i == 10 ? .004f : .016f;
                rings[i] = new Ring(new(x, 1.02f + y, z), new(r * Cos(a), r * Sin(a), 0),
                    Vector3.back * r);
            }
            s.Loft(Paint.Cyan, 6, rings);
        }

        static Surface Scanner()
        {
            var s = new Surface();
            s.Loft(Paint.Trim, 12, Up(1.263f, .216f, .101f), Up(1.359f, .198f, .106f));
            Ring Bar(float z, float x, float y) => Front(z, x, y, 0, 1.393f);
            s.Lozenge(Paint.Violet, Bar(-.128f, .403f, .067f), Bar(-.085f, .458f, .089f),
                Bar(.149f, .458f, .089f), Bar(.195f, .41f, .074f));
            s.Lozenge(Paint.Lilac, Bar(.19f, .218f, .068f), Bar(.206f, .205f, .059f));
            s.Lozenge(Paint.Visor, Bar(.205f, .18f, .047f), Bar(.213f, .167f, .039f));
            s.Lozenge(Paint.Laser, Bar(.212f, .139f, .019f), Bar(.219f, .132f, .014f));
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * .32f;
                s.Loft(Paint.Trim, 12, Up(1.449f, .131f, .143f, x, .04f),
                    Up(1.49f, .124f, .129f, x, .04f), Up(1.502f, .113f, .115f, x, .04f));
            }
            return s;
        }

        static Surface Indicator(int side, Paint color)
        {
            var s = new Surface();
            float x = side * .32f;
            s.Loft(color, side == -1 ? 12 : 4, Up(1.499f, .103f, .103f, x, .04f),
                Up(1.533f, .097f, .097f, x, .04f), Up(1.55f, .081f, .081f, x, .04f));
            return s;
        }

        readonly struct Ring
        {
            public readonly Vector3 Center, U, V;
            public Ring(Vector3 center, Vector3 u, Vector3 v) { Center = center; U = u; V = v; }
        }

        static Ring Front(float z, float rx, float ry, float x, float y) =>
            new(new(x, y, z), Vector3.right * rx, Vector3.up * ry);

        static Ring Up(float y, float rx, float rz, float x = 0, float z = 0) =>
            new(new(x, y, z), Vector3.right * rx, Vector3.back * rz);

        static Ring Across(float x, float r, float y, float z, int sign) =>
            new(new(x, y, z), Vector3.back * (r * sign), Vector3.up * r);

        sealed class Surface
        {
            readonly List<Vector3> points = new();
            readonly List<Vector2> uv = new();
            readonly List<int> triangles = new();
            readonly List<(int first, int last)> seams = new();

            public void Loft(Paint paint, int n, params Ring[] rings)
            {
                var section = new Vector2[n];
                for (int i = 0; i < n; ++i)
                    section[i] = new(Cos(i * 2 * PI / n), Sin(i * 2 * PI / n));
                Sweep(paint, section, rings);
            }

            public void Lozenge(Paint paint, params Ring[] rings) => Sweep(paint, new Vector2[]
            {
                new(1, .52f), new(.87f, 1), new(-.87f, 1), new(-1, .52f),
                new(-1, -.52f), new(-.87f, -1), new(.87f, -1), new(1, -.52f)
            }, rings);

            void Sweep(Paint paint, Vector2[] shape, Ring[] rings)
            {
                int n = shape.Length;
                void Add(Ring ring, Vector2 p, float u, float v)
                {
                    points.Add(ring.Center + p.x * ring.U + p.y * ring.V);
                    // UV0 stays inside the swatch even at its seam.
                    uv.Add(new Vector2(((int)paint % 4 + .2f + .6f * u) / 4,
                        ((int)paint / 4 + .2f + .6f * v) / 4));
                }
                for (int j = 0; j < rings.Length; ++j)
                {
                    seams.Add((points.Count, points.Count + n));
                    for (int i = 0; i <= n; ++i)
                    {
                        int a = points.Count, b = a + n + 1;
                        Add(rings[j], shape[i % n], (float)i / n, (float)j / (rings.Length - 1));
                        if (i < n && j + 1 < rings.Length)
                            triangles.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
                    }
                }
                for (int end = 0; end < 2; ++end)
                {
                    int start = points.Count;
                    Ring cap = rings[end * (rings.Length - 1)];
                    foreach (var p in shape) Add(cap, p, .5f + p.x * .5f, .5f + p.y * .5f);
                    for (int i = 1; i < n - 1; ++i)
                        triangles.AddRange(new[] { start, start + i + 1 - end, start + i + end });
                }
            }

            public Mesh SaveMesh(string name, Vector3 pivot)
            {
                string path = Folder + name + ".asset";
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (mesh == null)
                    mesh = new Mesh { name = name };
                else
                    mesh.Clear(false);
                mesh.SetVertices(points.ConvertAll(point => point - pivot));
                mesh.SetUVs(0, uv);
                mesh.subMeshCount = 1;
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                var normals = mesh.normals;
                foreach (var (a, b) in seams) normals[a] = normals[b] = (normals[a] + normals[b]).normalized;
                mesh.normals = normals;
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                if (!AssetDatabase.Contains(mesh))
                    AssetDatabase.CreateAsset(mesh, path);
                else
                {
                    EditorUtility.SetDirty(mesh);
                    AssetDatabase.SaveAssetIfDirty(mesh);
                }
                return mesh;
            }
        }
    }
}
