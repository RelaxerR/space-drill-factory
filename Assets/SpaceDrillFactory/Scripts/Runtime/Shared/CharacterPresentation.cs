using System;
using UnityEngine;

namespace SpaceDrill.Runtime
{
    // Keep the Graybox actors as the owners of physics and gameplay sockets.
    public sealed class CharacterPresentation : MonoBehaviour
    {
        public GameObject Scientist, HandDrill, Relay, Filter;

        public void Initialize(Transform scientist)
        {
            var suit = Dress(scientist, Scientist);
            var tool = Require(scientist, "ToolSocket");
            var oldDrill = Require(tool, "HandDrill");
            oldDrill.gameObject.SetActive(false);
            oldDrill.name = "GrayboxHandDrill";

            // Bind the existing view's ToolSocket/HandDrill/Auger path to the real auger.
            // The model's tool origin aligns both hands with the stationary crank.
            Align(tool, Require(suit, "ToolSocket"));
            var drill = Instantiate(HandDrill, tool, false);
            drill.name = "HandDrill";
            Require(drill.transform, "Auger");
            Align(Require(scientist, "BackpackSocket"), Require(suit, "Hips/Spine/Backpack/BackpackSocket"));

            // The manual session keeps the demonstration slots inactive. Preserve their
            // transforms and collision state without spawning workers, items or transfers.
            foreach (Transform slot in transform)
            {
                var mount = slot.Find("RobotSocket");
                if (!mount) continue;
                var relay = mount.Find("RobotPenguin");
                var filter = mount.Find("FilterPenguin");
                if (relay) Dress(relay, Relay);
                if (filter) Dress(filter, Filter);
            }
        }

        static Transform Dress(Transform actor, GameObject prefab)
        {
            // Only the direct primitive meshes are placeholders. Do not hide cargo children.
            foreach (Transform part in actor)
                if (part.TryGetComponent<MeshRenderer>(out var mesh))
                    mesh.enabled = false;

            var model = Instantiate(prefab, actor, false);
            model.name = "Model";
            return model.transform;
        }

        static void Align(Transform socket, Transform anchor) =>
            socket.SetPositionAndRotation(anchor.position, anchor.rotation);

        static Transform Require(Transform parent, string path)
        {
            var node = parent.Find(path);
            if (!node) throw new InvalidOperationException($"Missing character socket: {parent.name}/{path}");
            return node;
        }
    }
}
