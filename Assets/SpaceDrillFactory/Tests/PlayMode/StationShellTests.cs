using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SpaceDrill.Tests
{
    public sealed class StationShellTests
    {
        [UnityTest]
        public IEnumerator StationShellsShareMaterialAndKeepGrayboxSocketsAndPhysics()
        {
            yield return SceneManager.LoadSceneAsync("Graybox", LoadSceneMode.Single);
            yield return null;

            var camp = GameObject.Find("Camp").transform;
            var receiver = Child(camp, "Receiver");
            var purifier = Child(camp, "Purifier");
            Assert.That(receiver.gameObject.activeInHierarchy, Is.True);
            Assert.That(purifier.gameObject.activeSelf, Is.False, "The purifier is still locked at startup.");

            CheckCollider(receiver, new Vector3(1.55f, .98f, 1.22f));
            CheckCollider(purifier, new Vector3(1.46f, 1.4f, 1.6f));
            CheckSocket(receiver, "Input", new Vector3(0, .70f, 0));
            CheckSocket(purifier, "Input", new Vector3(0, .64f, -.76f));
            CheckSocket(purifier, "Output", new Vector3(0, .64f, .76f));
            CheckOriginals(receiver, "Bin", "Edge-1", "Edge1", "Lip-1", "Lip1", "Ready");
            CheckOriginals(purifier, "Base", "Chamber", "Cap", "Gauge", "Intake", "Discharge");

            var shell = CheckShell(receiver, "ReceiverShell", .63f, .70f);
            var pedestal = CheckShell(purifier, "PurifierBase", .47f, .63f);
            Assert.That(pedestal, Is.SameAs(shell));
            Assert.That(shell.mainTexture, Is.Not.Null);
        }

        static Transform Child(Transform parent, string name)
        {
            var child = parent.Find(name);
            Assert.That(child, Is.Not.Null, $"{parent.name}/{name}");
            return child;
        }

        static void CheckCollider(Transform station, Vector3 size)
        {
            var box = station.GetComponent<BoxCollider>();
            Assert.That(box, Is.Not.Null, station.name);
            Assert.That(station.GetComponentsInChildren<Collider>(true), Has.Length.EqualTo(1), station.name);
            Assert.That(box.enabled && !box.isTrigger, Is.True, station.name);
            Assert.That(box.size, Is.EqualTo(size));
            Assert.That(box.center, Is.EqualTo(Vector3.up * (.5f * size.y)));
            Assert.That(station.lossyScale, Is.EqualTo(Vector3.one));
        }

        static void CheckSocket(Transform station, string name, Vector3 position)
        {
            var socket = Child(station, name);
            Assert.That(socket.gameObject.activeSelf, Is.True);
            Assert.That(Vector3.Distance(socket.localPosition, position), Is.LessThan(.001f), socket.name);
        }

        static void CheckOriginals(Transform station, string hidden, params string[] visible)
        {
            var original = Child(station, hidden);
            Assert.That(original.gameObject.activeSelf, Is.True, hidden);
            var oldRenderer = original.GetComponent<MeshRenderer>();
            Assert.That(oldRenderer.enabled, Is.False, hidden);
            Assert.That(oldRenderer.sharedMaterial, Is.Not.Null, hidden);
            foreach (var name in visible)
            {
                var part = Child(station, name);
                Assert.That(part.gameObject.activeSelf && part.GetComponent<MeshRenderer>().enabled, Is.True, name);
            }
        }

        static Material CheckShell(Transform station, string name, float minTop, float maxTop)
        {
            var shell = Child(station, name);
            var renderers = shell.GetComponentsInChildren<MeshRenderer>(true);
            Assert.That(renderers, Is.Not.Empty, name);
            var material = renderers[0].sharedMaterial;
            Assert.That(material, Is.Not.Null, name);

            // The inactive purifier has no reliable world renderer bounds. Measure its meshes
            // in station space without activating it or requiring read/write access to vertices.
            Bounds bounds = default;
            bool first = true;
            foreach (var renderer in renderers)
            {
                for (var part = renderer.transform; part != station; part = part.parent)
                    Assert.That(part.gameObject.activeSelf, Is.True, part.name);
                Assert.That(renderer.enabled, Is.True, name);
                foreach (var slot in renderer.sharedMaterials) Assert.That(slot, Is.SameAs(material), name);
                var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                Assert.That(mesh, Is.Not.Null, name);
                var local = station.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
                var box = mesh.bounds;
                for (int i = 0; i < 8; ++i)
                {
                    var corner = new Vector3((i & 1) == 0 ? box.min.x : box.max.x,
                        (i & 2) == 0 ? box.min.y : box.max.y, (i & 4) == 0 ? box.min.z : box.max.z);
                    var point = local.MultiplyPoint3x4(corner);
                    if (first) bounds = new Bounds(point, Vector3.zero);
                    else bounds.Encapsulate(point);
                    first = false;
                }
            }

            var footprint = station.GetComponent<BoxCollider>().size;
            const float tolerance = .005f;
            Assert.That(bounds.min.y, Is.EqualTo(0).Within(tolerance), name);
            Assert.That(bounds.max.y, Is.InRange(minTop - tolerance, maxTop + tolerance), name);
            foreach (int axis in new[] { 0, 2 })
            {
                float limit = footprint[axis] * .5f + tolerance;
                Assert.That(bounds.min[axis], Is.GreaterThanOrEqualTo(-limit), name);
                Assert.That(bounds.max[axis], Is.LessThanOrEqualTo(limit), name);
                Assert.That(bounds.size[axis], Is.GreaterThanOrEqualTo(.75f * footprint[axis]), name);
            }
            return material;
        }
    }
}
