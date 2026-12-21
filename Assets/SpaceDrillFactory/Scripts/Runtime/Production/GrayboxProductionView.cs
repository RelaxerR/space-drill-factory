using System.Collections.Generic;
using SpaceDrill.Core;
using UnityEngine;

namespace SpaceDrill.Runtime
{
    /// <summary>Projects the session onto the existing Graybox sockets. No gameplay triggers.</summary>
    public sealed class GrayboxProductionView : MonoBehaviour
    {
        const int Segments = 72;
        enum Status { Free, Drilling, Paused, Complete }

        sealed class BoreView
        {
            public Transform Root;
            public MeshFilter Progress;
            public MeshRenderer Ring, Core;
            public Material OriginalCore;
            public Transform Left, Right;
            public Status Status;
            public int Filled;
            public IceStack Output;
        }

        sealed class IceStack
        {
            readonly List<GameObject> cubes = new();
            readonly Transform socket;
            readonly float scale;
            readonly float offset;
            int visible;

            public IceStack(Transform socket, float scale, float offset)
            {
                this.socket = socket;
                this.scale = scale;
                this.offset = offset;
            }

            public void Show(GameObject template, int count)
            {
                while (visible > count)
                    cubes[--visible].SetActive(false);
                while (visible < count)
                {
                    if (visible == cubes.Count)
                    {
                        var cube = Instantiate(template, socket, false);
                        cube.GetComponent<BoxCollider>().enabled = false;
                        cube.transform.localScale = Vector3.one * scale;
                        cube.transform.localPosition = new Vector3(
                            visible % 2 == 0 ? -.19f : .19f, .36f * (visible / 2), offset) * scale;
                        cubes.Add(cube);
                    }
                    cubes[visible++].SetActive(true);
                }
            }
        }

        readonly Mesh[] arcs = new Mesh[Segments + 1];
        BoreView[] points;
        Transform auger, focus, coin, stroke;
        MeshRenderer pad;
        Material navy, orange, gold, mint, aqua;
        GameObject ice;
        IceStack backpack;
        int depthLimit;
        float elapsed;
        bool selling;
        readonly Transform[] path = new Transform[3];

        public void Initialize(Transform scientist, Transform[] bores, Transform receiver,
            GameObject iceTemplate, int maxDepth)
        {
            depthLimit = maxDepth;
            ice = iceTemplate;
            auger = scientist.Find("ToolSocket/HandDrill/Auger");
            backpack = new IceStack(scientist.Find("BackpackSocket"), .82f, -.09f);
            points = new BoreView[bores.Length];
            for (int i = 0; i < bores.Length; i++)
                points[i] = new BoreView { Root = bores[i], Output = new IceStack(bores[i].Find("Output"), 1f, .17f) };

            // Reuse the scene's serialized Standard materials, including in stripped mobile players.
            var sellPad = receiver.parent.Find("SellPad");
            pad = sellPad.Find("Surface").GetComponent<MeshRenderer>();
            gold = pad.sharedMaterial;
            navy = receiver.Find("Bin").GetComponent<MeshRenderer>().sharedMaterial;
            stroke = receiver.Find("Ready");
            mint = stroke.GetComponent<MeshRenderer>().sharedMaterial;
            aqua = ice.transform.Find("Cube").GetComponent<MeshRenderer>().sharedMaterial;
            orange = sellPad.Find("Symbol/Coin").GetComponent<MeshRenderer>().sharedMaterial;
            coin = Instantiate(sellPad.Find("Symbol"), receiver, false);
            coin.rotation = Quaternion.Euler(-28, 0, 0);
            focus = CreateRing(transform, "Selected bore").transform;
            focus.GetComponent<MeshFilter>().sharedMesh = Arc(Segments);
            focus.GetComponent<MeshRenderer>().sharedMaterial = orange;
            focus.gameObject.SetActive(false);
            for (int i = 0; i < path.Length; i++)
            {
                var arrow = new GameObject("Route").transform;
                arrow.SetParent(transform, false);
                Line(Instantiate(stroke, arrow, false), navy, -.22f, -.1f, 0, .1f);
                Line(Instantiate(stroke, arrow, false), navy, 0, .1f, .22f, -.1f);
                path[i] = arrow;
            }
        }

        public void Guide(Vector3 start, Vector3 direction)
        {
            float length = direction.magnitude;
            for (int i = 0; i < path.Length; i++)
            {
                float offset = 1.25f + i * .62f;
                var arrow = path[i];
                bool show = offset < length - .75f;
                arrow.gameObject.SetActive(show);
                if (!show) continue;
                arrow.SetPositionAndRotation(start + direction * (offset / length) + Vector3.up * .08f,
                    Quaternion.LookRotation(direction));
                arrow.localScale = Vector3.one * (.82f + .15f * Mathf.Sin(elapsed * 5 - i));
            }
        }

        public void Render(WorldState state, int targetIndex, bool atReceiver, float deltaTime)
        {
            elapsed += deltaTime;
            float pulse = Mathf.Sin(4f * elapsed);
            coin.localPosition = Vector3.up * (1.35f + .08f * pulse);
            if (selling != atReceiver)
            {
                selling = atReceiver;
                pad.sharedMaterial = selling ? mint : gold;
            }
            backpack.Show(ice, state.BackpackCount);
            focus.gameObject.SetActive(targetIndex >= 0);
            if (targetIndex >= 0)
            {
                focus.position = points[targetIndex].Root.position + Vector3.up * .04f;
                focus.localScale = Vector3.one * (1.62f + .045f * pulse);
            }

            for (int i = 0; i < points.Length; i++)
            {
                var bore = state.Bores[i];
                var view = points[i];
                view.Output.Show(ice, bore.OutputCount);
                bool installed = state.Shop.Get(PurchaseKind.Drill, i).Owned;
                Status status = bore.Complete ? Status.Complete
                    : bore.Blocked ? Status.Paused
                    : installed || i == targetIndex ? Status.Drilling
                    : bore.Depth > 0 ? Status.Paused : Status.Free;
                if (status == Status.Drilling && !installed)
                    auger.Rotate(0, 540f * deltaTime, 0);
                if (view.Status != status)
                    SetStatus(view, status);

                int filled = bore.Complete ? Segments : bore.Depth == 0 ? 0
                    : Mathf.Clamp((int)((long)bore.Depth * Segments / depthLimit), 1, Segments - 1);
                if (view.Filled != filled)
                {
                    view.Filled = filled;
                    view.Progress.sharedMesh = filled > 0 ? Arc(filled) : null;
                }
            }
        }

        void SetStatus(BoreView view, Status status)
        {
            // Untouched points keep their original open circle. Keep symbols upright in camera space.
            if (!view.Progress)
            {
                view.Progress = CreateRing(view.Root, "Depth");
                view.Ring = view.Progress.GetComponent<MeshRenderer>();
                view.Core = view.Root.Find("Core").GetComponent<MeshRenderer>();
                view.OriginalCore = view.Core.sharedMaterial;
                view.Left = Instantiate(stroke, view.Progress.transform, false);
                view.Right = Instantiate(stroke, view.Progress.transform, false);
            }
            view.Status = status;
            view.Progress.gameObject.SetActive(status != Status.Free);
            view.Core.sharedMaterial = status == Status.Free ? view.OriginalCore : navy;
            if (status == Status.Free)
                return;

            Material tint = status == Status.Complete ? mint : status == Status.Paused ? gold : aqua;
            view.Ring.sharedMaterial = tint;
            if (status == Status.Paused)
            {
                Line(view.Left, tint, -.11f, -.21f, -.11f, .21f);
                Line(view.Right, tint, .11f, -.21f, .11f, .21f);
            }
            else if (status == Status.Complete)
            {
                Line(view.Left, tint, -.25f, .01f, -.08f, -.16f);
                Line(view.Right, tint, -.08f, -.16f, .24f, .19f);
            }
            else
            {
                Line(view.Left, tint, -.24f, .12f, 0, -.13f);
                Line(view.Right, tint, 0, -.13f, .24f, .12f);
            }
        }

        static void Line(Transform bar, Material tint, float x1, float z1, float x2, float z2)
        {
            var from = new Vector3(x1, .012f, z1);
            var to = new Vector3(x2, .012f, z2);
            bar.localPosition = (from + to) * .5f;
            bar.localRotation = Quaternion.LookRotation(to - from);
            bar.localScale = new Vector3(.115f, .02f, (to - from).magnitude + .05f);
            bar.GetComponent<MeshRenderer>().sharedMaterial = tint;
        }

        static MeshFilter CreateRing(Transform parent, string label)
        {
            var ring = new GameObject(label);
            ring.transform.SetParent(parent, false);
            ring.transform.rotation = Quaternion.identity;
            ring.transform.localPosition = Vector3.up * .065f;
            ring.AddComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ring.AddComponent<MeshFilter>();
        }

        // Cache each clockwise sweep once across all 100 bores. Reserve a closed ring for d == D.
        Mesh Arc(int filled)
        {
            if (arcs[filled])
                return arcs[filled];
            var vertices = new Vector3[(filled + 1) * 2];
            var triangles = new int[filled * 6];
            for (int i = 0; i <= filled; i++)
            {
                float angle = 2 * Mathf.PI * i / Segments;
                var radial = new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle));
                int v = i * 2;
                vertices[v] = radial * .425f;
                vertices[v + 1] = radial * .55f;
                if (i == filled) break;
                int t = i * 6;
                triangles[t] = v;
                triangles[t + 1] = v + 1;
                triangles[t + 2] = v + 2;
                triangles[t + 3] = v + 2;
                triangles[t + 4] = v + 1;
                triangles[t + 5] = v + 3;
            }
            var mesh = new Mesh { vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            arcs[filled] = mesh;
            return mesh;
        }

        void OnDestroy()
        {
            foreach (var mesh in arcs)
                if (mesh) Destroy(mesh);
        }
    }
}
