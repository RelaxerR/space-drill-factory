using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpaceDrillFactory.Art3D
{
    /// <summary>CHR01–02. The bind pose holds the CHR03 crank at zero rotation.</summary>
    public sealed class ScientistBuilder
    {
        const string Folder = "Assets/SpaceDrillFactory/Art/3D/Scientist/";
        const int Suit = 0, Seam = 1, Pearl = 2, Rubber = 3, Webbing = 4, Alloy = 5,
            Screen = 6, Lamp = 7, Flame = 8, Ink = 9, Glove = 10, Glass = -1;
        static readonly Quaternion Face = Quaternion.Euler(90, 0, 0);
        readonly List<Transform> bones = new();
        readonly List<Vector3> positions = new();
        readonly List<Vector3> normals = new();
        readonly List<Vector2> uv = new();
        readonly List<BoneWeight> weights = new();
        readonly List<int> shell = new();
        readonly List<int> visor = new();

        [MenuItem("Tools/Space Drill Factory/Art/Build Scientist")]
        public static void Build()
        {
            var root = new GameObject("Scientist");
            try
            {
                new ScientistBuilder().Create(root);
                if (!PrefabUtility.SaveAsPrefabAsset(root, Folder + "Scientist.prefab"))
                    throw new InvalidOperationException("Failed to save Scientist.");
                AssetDatabase.SaveAssets();
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        void Create(GameObject root)
        {
            var hips = Joint(root.transform, "Hips", 0, .61f, 0);
            var spine = Joint(hips, "Spine", 0, .75f, 0);
            var head = Joint(spine, "Head", 0, 1.17f, 0);
            Node(root.transform, "ToolSocket", 0, 0, .52f);
            Torso(hips, spine);
            Helmet(head);
            Pack(spine);
            foreach (int s in new[] { -1, 1 })
            {
                Leg(hips, s);
                Arm(spine, s);
            }

            // Refill native vertex buffers in place so repeated builds retain the prefab's mesh GUID.
            const string meshPath = Folder + "Scientist.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
                mesh = new Mesh { name = "Scientist" };
            else
                mesh.Clear(false);
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(shell, 0);
            mesh.SetTriangles(visor, 1);
            mesh.boneWeights = weights.ToArray();
            mesh.bindposes = bones.ConvertAll(b => b.worldToLocalMatrix).ToArray();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            if (!AssetDatabase.Contains(mesh))
                AssetDatabase.CreateAsset(mesh, meshPath);
            else
            {
                EditorUtility.SetDirty(mesh);
                AssetDatabase.SaveAssetIfDirty(mesh);
            }

            var skin = root.AddComponent<SkinnedMeshRenderer>();
            skin.bones = bones.ToArray();
            skin.rootBone = hips;
            skin.sharedMesh = mesh;
            skin.sharedMaterials = new[] { Finish(Palette(), .26f), Finish(GlassMap(), .68f) };
            // Bounds in hips space include elbow travel, gait and helmet tilt.
            skin.localBounds = new Bounds(new Vector3(0, .31f, 0), new Vector3(2.1f, 2.25f, 2.1f));
            Debug.Log($"Scientist CHR01-02: {positions.Count} vertices, {(shell.Count + visor.Count) / 3} triangles, {bones.Count} joints.");
        }

        static T Save<T>(T source, string extension) where T : Object
        {
            string path = Folder + source.name + extension;
            T saved = AssetDatabase.LoadAssetAtPath<T>(path);
            if (saved == null)
            {
                AssetDatabase.CreateAsset(source, path);
                return source;
            }
            EditorUtility.CopySerialized(source, saved);
            EditorUtility.SetDirty(saved);
            Object.DestroyImmediate(source);
            return saved;
        }

        static Material Finish(Texture2D map, float gloss)
        {
            var material = new Material(Shader.Find("Standard")) { name = map.name, mainTexture = map };
            material.SetFloat("_Glossiness", gloss);
            return Save(material, ".mat");
        }

        static Texture2D Palette()
        {
            var atlas = new Texture2D(64, 64, TextureFormat.RGBA32, false) { name = "ExpeditionSuit" };
            string[] swatches = { "FF7A18", "CB4B14", "FFF9F0", "24283A", "454C68", "A2ADCA",
                "146587", "52F6FF", "FFAA35", "101730", "333C57" };
            for (int i = 0; i < swatches.Length; i++)
            {
                if (!ColorUtility.TryParseHtmlString("#" + swatches[i], out var color))
                    throw new FormatException(swatches[i]);
                for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                    atlas.SetPixel(16 * (i % 4) + x, 16 * (i / 4) + y, color);
            }
            atlas.Apply();
            return Save(atlas, ".asset");
        }

        // Painted sky, reflected ice rim and a softbox glint stay legible at gameplay distance.
        static Texture2D GlassMap()
        {
            var map = new Texture2D(128, 128, TextureFormat.RGBA32, false)
                { name = "PolarGlass", wrapMode = TextureWrapMode.Clamp };
            for (int i = 0; i < 128; i++)
            for (int j = 0; j < 128; j++)
            {
                float x = i / 63.5f - 1, y = j / 63.5f - 1;
                Color sky = Color.Lerp(new Color(.045f, .075f, .20f), new Color(.12f, .31f, .69f),
                    Mathf.SmoothStep(0, 1, .38f + y * .63f));
                float edge = Mathf.Pow(Mathf.Clamp01(x * x + y * y), 4);
                sky += new Color(.13f, .31f, .45f, 0) * edge * Mathf.Clamp01(.42f - x);
                var offset = new Vector2(x - .34f, y - .55f);
                float u = Mathf.Abs(.85f * offset.x - .53f * offset.y);
                float v = Mathf.Abs(.53f * offset.x + .85f * offset.y);
                float d = new Vector2(Mathf.Max(0, u - .13f), Mathf.Max(0, v - .042f)).magnitude;
                float shine = .21f * Mathf.Exp(-14 * d) + .74f * Mathf.Clamp01((.05f - d) * 50);
                map.SetPixel(i, j, Color.Lerp(sky, new Color(.94f, .98f, 1), shine));
            }
            map.Apply();
            return Save(map, ".asset");
        }

        static Transform Node(Transform parent, string name, float x, float y, float z)
        {
            var node = new GameObject(name).transform;
            node.SetParent(parent, false);
            node.position = new Vector3(x, y, z);
            return node;
        }

        Transform Joint(Transform parent, string name, float x, float y, float z)
        {
            var joint = Node(parent, name, x, y, z);
            bones.Add(joint);
            return joint;
        }

        void Helmet(Transform head)
        {
            var center = new Vector3(0, 1.51f, .02f);
            Loft(head, Pearl, center, Face, 32, .97f, true,
                (-.346f,.069f,.065f), (-.325f,.143f,.13f), (-.271f,.236f,.212f),
                (-.193f,.308f,.277f), (-.095f,.352f,.317f), (0,.366f,.33f),
                (.075f,.363f,.323f), (.136f,.352f,.303f), (.177f,.339f,.278f),
                (.189f,.331f,.266f));
            Loft(head, Rubber, center, Face, 32, .93f, false,
                (.178f,.335f,.268f), (.199f,.328f,.259f), (.208f,.319f,.248f));
            Loft(head, Glass, center, Face, 32, .93f, true,
                (.196f,.324f,.252f), (.233f,.31f,.242f), (.273f,.286f,.22f),
                (.311f,.249f,.192f), (.342f,.204f,.155f), (.365f,.148f,.112f),
                (.38f,.083f,.063f), (.386f,.036f,.027f));
            foreach (int s in new[] { -1, 1 })
            {
                var ear = new Vector3(s * .355f, 1.493f, .045f);
                var side = Quaternion.Euler(0, 0, -s * 90);
                Pad(head, Pearl, ear, .145f, .052f, .142f, side, 1, 20);
                Pad(head, Suit, ear + Vector3.right * (s * .054f), .096f, .023f, .096f, side, 1, 20);
                Pad(head, Pearl, ear + Vector3.right * (s * .079f), .058f, .008f, .058f, side, 1, 16);
            }
        }

        void Torso(Transform hips, Transform spine)
        {
            Pad(hips, Suit, new(0,.658f,0), .31f,.147f,.239f, Quaternion.identity, .81f, 20);
            Loft(spine, Suit, new(0,0,0), Quaternion.identity, 24, .81f, false,
                (.69f,.28f,.219f), (.8f,.31f,.243f), (.911f,.347f,.27f),
                (1.013f,.345f,.264f), (1.107f,.306f,.211f), (1.167f,.219f,.162f));
            Pad(spine, Suit, new(0,1.171f,0), .295f,.033f,.272f, Quaternion.identity, 1, 24);
            Pad(spine, Rubber, new(0,1.203f,0), .261f,.017f,.236f, Quaternion.identity, 1, 24);
            Pad(hips, Webbing, new(0,.745f,0), .324f,.044f,.255f, Quaternion.identity, .81f, 24);
            Pad(hips, Alloy, new(0,.745f,.258f), .082f,.022f,.056f, Face);
            Pad(hips, Rubber, new(0,.745f,.279f), .059f,.009f,.035f, Face);
            foreach (int s in new[] { -1, 1 })
            {
                var upper = new Vector3(s*.22f,1.118f,-.17f);
                var top = new Vector3(s*.218f,1.134f,.113f);
                var buckle = new Vector3(s*.229f,.993f,.214f);
                var lower = new Vector3(s*.194f,.788f,.203f);
                Strap(spine, upper, top);
                Strap(spine, top, buckle);
                Strap(spine, buckle, lower);
                Pad(spine, Alloy, buckle + new Vector3(0,0,.014f), .049f,.025f,.046f, Face);
                Pad(spine, Rubber, buckle + new Vector3(0,0,.039f), .033f,.008f,.021f, Face);
            }
            Pad(spine, Pearl, new(0,.969f,.269f), .135f,.049f,.098f, Face);
            Pad(spine, Screen, new(0,.969f,.317f), .084f,.009f,.043f, Face);
            Pad(spine, Lamp, new(0,.969f,.327f), .067f,.006f,.024f, Face);
        }

        void Strap(Transform spine, Vector3 a, Vector3 b)
        {
            var z = Vector3.Cross(Vector3.right, b - a);
            Pad(spine, Webbing, (a+b)/2, .037f, (b-a).magnitude/2 + .019f, .023f,
                Quaternion.LookRotation(z, b-a), .4f, 8);
        }

        void Pack(Transform spine)
        {
            var pack = Joint(spine, "Backpack", 0, .95f, -.352f);
            Pad(pack, Rubber, new(0,.934f,-.227f), .291f,.259f,.068f, Quaternion.identity);
            Pad(pack, Suit, pack.position, .302f,.262f,.157f, Quaternion.identity);
            Pad(pack, Seam, new(0,.935f,-.5f), .245f,.032f,.199f, Face);
            Pad(pack, Flame, new(0,.935f,-.527f), .228f,.04f,.177f, Face);
            Pad(pack, Rubber, new(0,.969f,-.565f), .126f,.01f,.043f, Face);
            Pad(pack, Lamp, new(0,.969f,-.577f), .091f,.005f,.014f, Face);
            foreach (int s in new[] { -1, 1 })
                Pad(pack, Pearl, new(s*.295f,.95f,-.368f), .025f,.11f,.062f, Quaternion.identity);
            Pad(pack, Suit, new(0,1.201f,-.505f), .365f,.037f,.203f, Quaternion.identity);
            Pad(pack, Webbing, new(0,1.234f,-.505f), .356f,.016f,.19f, Quaternion.identity);

            // Bottom pivots match Graybox IceCube. Two columns keep the draft01 load below 2.62 m.
            var socket = Node(pack, "BackpackSocket", 0, 1.25f, -.505f);
            for (int i = 0; i < 8; i++)
                Node(socket, $"CargoSlot_{i:00}", (i % 2 == 0 ? -.17f : .17f), 1.25f + .34f * (i / 2), -.505f);
        }

        void Leg(Transform hips, int s)
        {
            string side = s < 0 ? "_L" : "_R";
            var thigh = Joint(hips, "Thigh" + side, s*.153f,.596f,0);
            var shin = Joint(thigh, "Shin" + side, s*.185f,.406f,.021f);
            var foot = Joint(shin, "Foot" + side, s*.207f,.175f,0);
            var yaw = Quaternion.Euler(0, s * 9, 0);
            var basePoint = new Vector3(s*.207f,0,0);
            Pad(thigh, Suit, new(s*.169f,.51f,0), .16f,.167f,.168f,
                Quaternion.Euler(0,0,s*8), .76f, 16);
            Pad(shin, Seam, shin.position, .141f,.056f,.143f, Quaternion.identity, .83f);
            Pad(shin, Suit, new(s*.195f,.313f,.006f), .154f,.094f,.159f,
                Quaternion.Euler(0,0,s*6), .78f, 16);
            Pad(shin, Pearl, shin.position + yaw * new Vector3(0,0,.138f),
                .093f,.041f,.071f, yaw * Face, .56f);
            Pad(foot, Webbing, basePoint + new Vector3(0,.222f,0),
                .141f,.042f,.149f, yaw, .82f, 16);
            Pad(foot, Rubber, basePoint + yaw * new Vector3(0,.024f,.057f),
                .157f,.024f,.231f, yaw, .63f, 16);
            Pad(foot, Glove, basePoint + yaw * new Vector3(0,.111f,.009f),
                .139f,.105f,.155f, yaw, .74f, 16);
            Loft(foot, Glove, basePoint + yaw * new Vector3(0,0,.124f), yaw, 16, .76f, false,
                (.04f,.15f,.152f), (.082f,.148f,.15f), (.126f,.135f,.138f),
                (.154f,.112f,.12f), (.17f,.077f,.084f));
            Pad(foot, Suit, basePoint + yaw * new Vector3(0,.075f,.257f),
                .094f,.028f,.032f, yaw * Face, .61f);
        }

        void Arm(Transform spine, int s)
        {
            string side = s < 0 ? "_L" : "_R";
            var shoulder = Joint(spine, "UpperArm" + side, s*.31f,1.046f,.035f);
            var elbow = Joint(shoulder, "Forearm" + side, s*.439f, s < 0 ? .846f : .966f, .236f);
            var grip = new Vector3(s*.16f, s < 0 ? .89f : 1.12f, .52f);
            var wrist = Vector3.MoveTowards(grip, elbow.position, .09f);
            var hand = Joint(elbow, "Hand" + side, wrist.x,wrist.y,wrist.z);
            Node(hand, "Grip" + side, grip.x,grip.y,grip.z);
            Vector3 upper = elbow.position - shoulder.position;
            var upperRot = Quaternion.FromToRotation(Vector3.up, upper);
            var cap = shoulder.position - upper.normalized * .051f;
            Pad(shoulder, Suit, shoulder.position + upper*.41f,
                .136f,upper.magnitude*.75f,.136f, upperRot, .89f, 16);
            Pad(shoulder, Pearl, cap, .13f,.056f,.132f, upperRot, .91f, 16);
            var lower = wrist - elbow.position;
            var rot = Quaternion.FromToRotation(Vector3.up, lower);
            Pad(elbow, Suit, elbow.position, .132f,.125f,.132f, rot, .95f, 16);
            Pad(elbow, Suit, elbow.position + lower*.48f,
                .128f,lower.magnitude*.57f,.128f, rot, .92f, 16);
            Pad(elbow, Rubber, wrist, .112f,.031f,.112f, rot, 1, 16);
            Pad(elbow, Pearl, wrist - lower.normalized*.038f, .124f,.031f,.124f, rot, 1, 16);

            // Thumb closes on the inside of the vertical handle. Fingers wrap around its front.
            Pad(hand, Glove, grip + new Vector3(s*.043f,0,-.016f), .073f,.078f,.082f,
                Quaternion.identity, .69f);
            for (int i = -1; i <= 1; i++)
                Pad(hand, Glove, grip + new Vector3(s*.009f,i*.045f,.047f), .069f,.024f,.033f,
                    Quaternion.identity, .78f, 8);
            Pad(hand, Glove, grip + new Vector3(-s*.038f,.015f,-.026f), .038f,.059f,.043f,
                Quaternion.Euler(-28,0,s*18), .9f);
        }

        // All dimensions here are half extents. Two bevels soften the seams between rigid parts.
        void Pad(Transform bone, int color, Vector3 center, float x, float y, float z,
            Quaternion axis, float power = .45f, int sides = 12)
        {
            float bevel = Mathf.Min(x, y, z) * .57f;
            Loft(bone, color, center, axis, sides, power, false,
                (-y, x-bevel, z-bevel), (-y+bevel*.3f, x-bevel*.3f, z-bevel*.3f),
                (-y+bevel, x, z), (y-bevel, x, z),
                (y-bevel*.3f, x-bevel*.3f, z-bevel*.3f), (y, x-bevel, z-bevel));
        }

        // Sweep a superellipse along local Y. Split UVs at the seam, keep the normals continuous.
        void Loft(Transform bone, int color, Vector3 center, Quaternion axis, int sides,
            float power, bool smoothCaps, params (float y, float x, float z)[] rings)
        {
            int first = positions.Count;
            int stride = sides + 1;
            int last = rings.Length - 1;
            var weight = new BoneWeight { boneIndex0 = bones.IndexOf(bone), weight0 = 1 };
            var indices = color == Glass ? visor : shell;

            float SignedPower(float x) => Mathf.Abs(x) < .00001f ? 0 : Mathf.Sign(x)*Mathf.Pow(Mathf.Abs(x), power);
            Vector3 Point(int row, int col)
            {
                var ring = rings[row];
                float theta = (col % sides) * (2 * Mathf.PI / sides);
                return new Vector3(SignedPower(Mathf.Sin(theta))*ring.x, ring.y,
                    SignedPower(Mathf.Cos(theta))*ring.z);
            }

            void Vertex(Vector3 p, Vector3 normal, float u, float v)
            {
                positions.Add(center + axis * p);
                normals.Add(axis * normal);
                weights.Add(weight);
                uv.Add(color == Glass
                    ? new Vector2(.5f + p.x / .648f, .5f - p.z / .504f)
                    : new Vector2((color%4 + .1f + u*.8f)/4, (color/4 + .1f + v*.8f)/4));
            }

            for (int j = 0; j <= last; j++)
            for (int i = 0; i <= sides; i++)
            {
                Vector3 p = Point(j,i);
                Vector3 circum = Point(j,i+1) - Point(j,i-1);
                Vector3 along = Point(Math.Min(j+1,last),i) - Point(Math.Max(j-1,0),i);
                Vertex(p, Vector3.Cross(circum.normalized, along.normalized).normalized, (float)i / sides, (float)j / last);
                if (j == 0 || i == 0) continue;
                int n = first + j * stride + i;
                indices.Add(n-stride-1);
                indices.Add(n-stride);
                indices.Add(n);
                indices.Add(n-stride-1);
                indices.Add(n);
                indices.Add(n-1);
            }

            foreach (int row in new[] { 0, last })
            {
                var ring = rings[row];
                int origin = positions.Count;
                Vector3 normal = row == 0 ? Vector3.down : Vector3.up;
                Vertex(new Vector3(0,ring.y,0), normal, .5f,.5f);
                for (int i = 0; i < sides; i++)
                {
                    Vector3 p = Point(row,i);
                    // The rounded lens and back of the helmet need a continuous specular highlight.
                    Vector3 capNormal = smoothCaps ? Quaternion.Inverse(axis) * normals[first + row * stride + i] : normal;
                    Vertex(p, capNormal, .5f + .5f * p.x / ring.x, .5f + .5f * p.z / ring.z);
                    int a = origin + 1 + i, b = origin + 1 + (i+1)%sides;
                    indices.Add(origin);
                    indices.Add(row == 0 ? b : a);
                    indices.Add(row == 0 ? a : b);
                }
            }
        }
    }
}
