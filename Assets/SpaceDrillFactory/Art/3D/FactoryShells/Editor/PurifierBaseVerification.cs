using System;
using UnityEngine;

namespace SpaceDrillFactory.Art3D
{
    public static class PurifierBaseVerification
    {
        private const float Tolerance = .001f;

        // Compare both instances at the origin, without changing the source station.
        public static void Verify(GameObject shell, GameObject grayboxPurifier)
        {
            RequireNeutral(shell.transform);
            RequireNeutral(grayboxPurifier.transform);
            Require(shell.GetComponentInChildren<Collider>(true) == null, "The shell must not add collision.");

            MeshRenderer[] renderers = shell.GetComponentsInChildren<MeshRenderer>(true);
            Require(renderers.Length == 1 && renderers[0].enabled && renderers[0].gameObject.activeInHierarchy &&
                renderers[0].GetComponent<MeshFilter>()?.sharedMesh != null, "Expected one visible imported mesh.");
            Mesh mesh = renderers[0].GetComponent<MeshFilter>().sharedMesh;
            var vertices = Array.ConvertAll(mesh.vertices, renderers[0].transform.TransformPoint);
            var indices = mesh.triangles;
            Bounds body = new Bounds(vertices[0], Vector3.zero);
            foreach (var vertex in vertices)
                body.Encapsulate(vertex);
            Bounds original = Part("Base");
            Require(Vector3.Distance(body.center, new Vector3(0, .25f, 0)) < Tolerance &&
                Vector3.Distance(body.size, new Vector3(1.46f, .5f, 1.6f)) < Tolerance &&
                Vector3.Distance(body.min, original.min) < Tolerance &&
                Vector3.Distance(body.max, original.max) < Tolerance,
                $"Expected a bottom-centered Base replacement, got {body.ToString("F4")}.");

            Bounds chamber = Part("Chamber");
            Bounds cap = Part("Cap");
            Bounds gauge = Part("Gauge");
            const float deckHeight = .475f;
            Require(chamber.min.y <= deckHeight &&
                ReceiverShellVerification.HasFloor(vertices, indices, new Vector3(chamber.center.x, deckHeight, chamber.center.z)) &&
                chamber.extents.x + Mathf.Abs(chamber.center.x) <= body.extents.x &&
                chamber.extents.z + Mathf.Abs(chamber.center.z) <= body.extents.z,
                "The chamber must sit on the base and fit inside its footprint.");
            CheckTray("Input", "Intake", -.76f);
            CheckTray("Output", "Discharge", .76f);

            Bounds Part(string name)
            {
                MeshRenderer renderer = grayboxPurifier.transform.Find(name)?.GetComponent<MeshRenderer>();
                Require(renderer != null && renderer.GetComponent<MeshFilter>()?.sharedMesh != null &&
                    renderer.sharedMaterial != null && (name == "Base" || renderer.enabled),
                    $"Preserve Purifier/{name} and its material. Only the original Base renderer may be hidden.");
                return renderer.bounds;
            }

            void CheckTray(string socketName, string trayName, float z)
            {
                Transform socket = grayboxPurifier.transform.Find(socketName);
                Require(socket != null && socket.localPosition == new Vector3(0, .64f, z) &&
                    socket.localRotation == Quaternion.identity && socket.localScale == Vector3.one,
                    $"Unexpected Purifier/{socketName} transform.");

                Bounds tray = Part(trayName);
                // Mount IceCube at socket orientation with its bottom face on the tray.
                const float edge = .34f;
                Bounds cube = new Bounds(socket.position + Vector3.up * (edge / 2), Vector3.one * edge);
                Require(Array.Exists(vertices, v => Mathf.Abs(v.y - tray.min.y) < Tolerance &&
                    v.x > tray.min.x && v.x < tray.max.x && v.z > tray.min.z && v.z < tray.max.z) &&
                    Mathf.Abs(tray.min.y - body.max.y) < Tolerance &&
                    Mathf.Abs(tray.max.y - cube.min.y) < Tolerance &&
                    cube.min.x >= tray.min.x && cube.max.x <= tray.max.x &&
                    cube.min.z >= tray.min.z && cube.max.z <= tray.max.z,
                    $"{trayName} must sit on the base and support the full ice footprint.");
                float gap = cube.min.y - body.max.y;
                Require(gap >= .14f - Tolerance && !cube.Intersects(chamber) &&
                    !cube.Intersects(cap) && !cube.Intersects(gauge), $"Blocked cargo at Purifier/{socketName}.");
                Debug.Log($"Purifier/{socketName} supports a {edge:F2} m cube with {gap:F3} m base clearance.");
            }
        }

        private static void RequireNeutral(Transform root)
        {
            Require(root.position == Vector3.zero && root.rotation == Quaternion.identity &&
                root.localScale == Vector3.one, $"Expected a neutral transform on {root.name}.");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException("PurifierBase: " + message);
        }
    }
}
