using System;
using UnityEngine;

namespace SpaceDrillFactory.Art3D
{
    public static class ReceiverShellVerification
    {
        private const float Tolerance = .001f;
        private const float CubeSize = .34f;

        // Both standalone instances are at the origin. Do not modify the gameplay prefab.
        public static void Verify(GameObject shell, GameObject grayboxReceiver)
        {
            var root = shell.transform;
            Require(root.localPosition == Vector3.zero && root.localRotation == Quaternion.identity &&
                root.localScale == Vector3.one, "Mount the shell at identity under Receiver.");
            Require(!shell.GetComponentInChildren<Collider>(true), "The shell must share the station collider.");

            var receiver = grayboxReceiver.transform;
            var input = receiver.Find("Input");
            Require(input && input.localPosition == new Vector3(0, .7f, 0) &&
                input.localRotation == Quaternion.identity && input.localScale == Vector3.one,
                "Preserve Receiver/Input at the bottom of the incoming cube.");
            var collider = receiver.GetComponent<BoxCollider>();
            Require(collider && collider.enabled && collider.center == new Vector3(0, .49f, 0) &&
                collider.size == new Vector3(1.55f, .98f, 1.22f), "Preserve the Graybox blocking volume.");

            // Both production views read Bin.sharedMaterial even when its renderer is disabled.
            var bin = Part(receiver, "Bin");
            MeshRenderer[] renderers = shell.GetComponentsInChildren<MeshRenderer>(true);
            Require(renderers.Length == 1 && renderers[0].enabled && renderers[0].gameObject == shell,
                "Expected one visible cargo mesh on the shell root.");
            Mesh mesh = shell.GetComponent<MeshFilter>()?.sharedMesh;
            Require(mesh && mesh.vertexCount > 0, "Missing imported cargo geometry.");
            var vertices = Array.ConvertAll(mesh.vertices, root.TransformPoint);
            var bounds = new Bounds(vertices[0], Vector3.zero);
            foreach (var vertex in vertices)
                bounds.Encapsulate(vertex);
            Require(Vector3.Distance(bounds.center, new Vector3(0, .35f, 0)) < Tolerance &&
                Vector3.Distance(bounds.size, new Vector3(1.55f, .7f, 1.21f)) < Tolerance &&
                Vector3.Distance(bounds.size, bin.bounds.size) < Tolerance &&
                Vector3.Distance(bounds.center, bin.bounds.center) < Tolerance &&
                bounds.max.y <= input.position.y + Tolerance, $"Shell must match Bin and leave Input open. Got {bounds}.");

            // A transfer keeps the robot's heading. The half-diagonal covers every yaw.
            float radius = CubeSize / Mathf.Sqrt(2);
            var clearance = new Bounds(input.position + Vector3.up * (CubeSize / 2),
                new Vector3(2 * radius, CubeSize, 2 * radius));
            foreach (string name in new[] { "Edge-1", "Edge1", "Lip-1", "Lip1", "Ready" })
            {
                var part = Part(receiver, name);
                Require(part.enabled && part.gameObject.activeInHierarchy && !part.bounds.Intersects(clearance),
                    $"{name} must remain visible and clear of the incoming cube.");
            }

            var indices = mesh.triangles;
            foreach (float x in new[] { -radius, 0, radius })
                foreach (float z in new[] { -radius, 0, radius })
                    Require(HasFloor(vertices, indices, input.position + new Vector3(x, 0, z)),
                        $"No landing surface at Input offset ({x}, {z}).");
            Debug.Log($"Receiver/Input supports a {CubeSize:F2} m cube at Y = {bounds.max.y:F3} m for any yaw.");
        }

        private static MeshRenderer Part(Transform receiver, string name)
        {
            var child = receiver.Find(name);
            var part = child ? child.GetComponent<MeshRenderer>() : null;
            Require(part && part.sharedMaterial && part.GetComponent<MeshFilter>()?.sharedMesh != null,
                $"Preserve Receiver/{name} and its material.");
            return part;
        }

        internal static bool HasFloor(Vector3[] vertices, int[] indices, Vector3 point)
        {
            for (int i = 0; i < indices.Length; i += 3)
            {
                Vector3 a = vertices[indices[i]], b = vertices[indices[i + 1]], c = vertices[indices[i + 2]];
                if (Mathf.Abs(a.y - point.y) > Tolerance || Mathf.Abs(b.y - point.y) > Tolerance ||
                    Mathf.Abs(c.y - point.y) > Tolerance || Vector3.Cross(b - a, c - a).y <= 0)
                    continue;

                // Include points on the diagonal shared by the two upward-facing floor triangles.
                if (Vector3.Cross(b - a, point - a).y >= -1e-6f &&
                    Vector3.Cross(c - b, point - b).y >= -1e-6f &&
                    Vector3.Cross(a - c, point - c).y >= -1e-6f)
                    return true;
            }
            return false;
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException("MAC02: " + message);
        }
    }
}
