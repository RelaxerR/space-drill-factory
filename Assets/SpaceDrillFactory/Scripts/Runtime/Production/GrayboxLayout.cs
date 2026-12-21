using System;
using SpaceDrill.Core;
using UnityEngine;

namespace SpaceDrill.Runtime
{
    // Temporary adapter for the fixed-size meshes authored by GrayboxBuilder.
    public static class GrayboxLayout
    {
        const float MeshPitch = 2f;
        const float MeshOuterRadius = 37.5f;

        public static float ShoreRadius(float pitch) => MeshOuterRadius * (pitch / MeshPitch);

        public static void Apply(Transform camp, Transform[] bores, float pitch)
        {
            var roots = camp.gameObject.scene.GetRootGameObjects();
            Transform Root(string name) => Array.Find(roots, obj => obj.name == name)?.transform
                ?? throw new InvalidOperationException($"Missing Graybox root: {name}");

            float originalRadius = bores[0].position.z;
            for (int i = 0; i < bores.Length; i++)
            {
                var (x, z) = BoreRing.Position(i, pitch);
                bores[i].position = new Vector3((float)x, 0, (float)z);
            }

            // Scale only the surfaces and their attached MeshColliders. The ice
            // wall depth, north camp, ocean props and bore sockets stay life-size.
            var scale = new Vector3(pitch / MeshPitch, 1, pitch / MeshPitch);
            Root("IceLayer").Find("IceCylinder").localScale = scale;
            Root("Shore").localScale = scale;
            var shift = Vector3.forward * (bores[0].position.z - originalRadius);
            foreach (Transform prop in Root("OceanStage"))
            {
                if (prop.name == "Ocean") prop.localScale = scale;
                else prop.position += shift;
            }

            foreach (Transform prop in camp) prop.position += shift;
            // Follow the source column without stretching the manual sale route.
            // Leave a gap between the bore pickup radius and the first robot pad.
            var source = bores[RelayNetwork.SourceBore].position;
            foreach (Transform slot in camp)
            {
                if (!slot.Find("RobotSocket/RobotPenguin")) continue;
                slot.position = new Vector3(source.x, slot.position.y, slot.position.z - .75f);
            }
        }
    }
}
