using System.Collections;
using NUnit.Framework;
using SpaceDrill.Core;
using SpaceDrill.Runtime;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SpaceDrill.Tests
{
    public sealed class StartupSceneTests
    {
        [UnityTest]
        public IEnumerator StartupSceneContainsAnActiveCamera()
        {
            Assert.That(SceneManager.sceneCountInBuildSettings, Is.GreaterThan(0));
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Single);
            yield return null;
            Assert.That(Camera.main, Is.Not.Null);

            if (SceneManager.GetActiveScene().name != "Graybox")
                yield break;

            var ring = GameObject.Find("Ring");
            Assert.That(ring, Is.Not.Null);
            Assert.That(ring.transform.childCount, Is.EqualTo(100));
            var camp = GameObject.Find("Camp");
            float pitch = Balance.Parse(camp.GetComponent<GameBootstrap>().Profile.text).Pitch;
            Assert.That(pitch, Is.EqualTo(5f));

            for (int index = 0; index < ring.transform.childCount; index++)
            {
                var first = ring.transform.GetChild(index);
                var second = ring.transform.GetChild((index + 1) % ring.transform.childCount);
                Assert.That(first.name, Is.EqualTo($"Bore_{index:000}"));
                Assert.That(Vector3.Distance(first.position, second.position), Is.EqualTo(pitch).Within(.0001f));
            }

            float radius = (float)BoreRing.Position(0, pitch).Z;
            var scientist = camp.transform.Find("Scientist");
            Assert.That(scientist.position.x, Is.Zero.Within(.0001f));
            Assert.That(scientist.position.z, Is.EqualTo(radius - 2.5f).Within(.0001f));
            Assert.That(radius - camp.transform.Find("SellPad").position.z, Is.EqualTo(10.536f).Within(.001f));
            Assert.That(camp.transform.Find("Receiver").lossyScale, Is.EqualTo(Vector3.one));
            var equipment = camp.GetComponent<EquipmentView>();
            var firstSlot = equipment.Slot(0);
            var source = ring.transform.GetChild(RelayNetwork.SourceBore);
            Assert.That(firstSlot.position.x, Is.EqualTo(source.position.x).Within(.001f));
            Assert.That(Vector3.Distance(firstSlot.position, source.position), Is.GreaterThan(1.48f + 1f));
            Assert.That(Vector3.Distance(firstSlot.position, equipment.Slot(1).position), Is.EqualTo(2).Within(.001f));

            Physics.SyncTransforms();
            var ice = GameObject.Find("IceLayer/IceCylinder").GetComponent<MeshCollider>();
            var shore = GameObject.Find("Shore").GetComponent<MeshCollider>();
            Assert.That(ice.GetComponent<Renderer>().bounds.extents.x, Is.EqualTo(radius).Within(.001f));
            Assert.That(shore.GetComponent<Renderer>().bounds.extents.x, Is.EqualTo(93.75f).Within(.001f));
            Assert.That(ice.Raycast(new Ray(new Vector3(1, 1, radius - .2f), Vector3.down), out _, 2), Is.True);
            Assert.That(shore.Raycast(new Ray(new Vector3(1, 1, radius + .2f), Vector3.down), out _, 2), Is.True);
            Assert.That(shore.Raycast(new Ray(new Vector3(1, 1, 93.7f), Vector3.down), out _, 2), Is.True);

            var local = Camera.main;
            var movement = camp.GetComponent<GrayboxMovement>();
            try
            {
                foreach (float height in new[] { 16f, 19.5f, 20f })
                {
                    local.aspect = 9f / height;
                    movement.IsOverview = false;
                    Assert.That(local.orthographicSize * local.aspect * 2, Is.EqualTo(7f).Within(.001f));
                    Assert.That(local.transform.eulerAngles.x, Is.EqualTo(55f).Within(.001f));
                    AssertFullyVisible(local, scientist);
                    AssertFullyVisible(local, ring.transform.GetChild(0));

                    var planes = GeometryUtility.CalculateFrustumPlanes(local);
                    for (int i = 1; i < ring.transform.childCount; i++)
                        AssertOutside(planes, ring.transform.GetChild(i));
                    AssertOutside(planes, firstSlot);
                    AssertOutside(planes, equipment.Slot(1));
                    foreach (Transform prop in camp.transform)
                        if (prop.name == "RelaySource" || prop.name == "RelayRoute")
                            AssertOutside(planes, prop);
                }
            }
            finally
            {
                local.ResetAspect();
                movement.IsOverview = false;
            }
        }

        static void AssertFullyVisible(Camera camera, Transform root)
        {
            // The local camera has a fixed elevation and no roll or yaw. These
            // opposite AABB corners bound both projected viewport coordinates.
            foreach (var part in root.GetComponentsInChildren<Renderer>())
            {
                if (!part.enabled) continue;
                var min = camera.WorldToViewportPoint(part.bounds.min);
                var max = camera.WorldToViewportPoint(part.bounds.max);
                Assert.That(min.x > 0 && min.y > 0 && max.x < 1 && max.y < 1, Is.True, part.name);
            }
        }

        static void AssertOutside(Plane[] planes, Transform root)
        {
            foreach (var part in root.GetComponentsInChildren<Renderer>())
                if (part.enabled)
                    Assert.That(GeometryUtility.TestPlanesAABB(planes, part.bounds), Is.False,
                        $"{root.name}/{part.name} intrudes into the first frame");
        }
    }
}
