using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SpaceDrill.Tests
{
    public sealed class CharacterPresentationTests
    {
        [UnityTest]
        public IEnumerator GrayboxUsesTheRigWithoutChangingPhysicsOrGrantingRobots()
        {
            yield return SceneManager.LoadSceneAsync("Graybox", LoadSceneMode.Single);
            yield return null;

            var camp = GameObject.Find("Camp").transform;
            var actor = camp.Find("Scientist");
            var model = actor.Find("Model");
            Assert.That(model.GetComponent<SkinnedMeshRenderer>().enabled, Is.True);
            Assert.That(actor.GetComponent<CapsuleCollider>().enabled, Is.True);
            Assert.That(actor.GetComponent<Rigidbody>().isKinematic, Is.True);
            Assert.That(actor.GetComponentsInChildren<Collider>().Length, Is.EqualTo(1));
            Assert.That(actor.Find("Suit").GetComponent<MeshRenderer>().enabled, Is.False);

            var drill = actor.Find("ToolSocket/HandDrill");
            Assert.That(drill.Find("Auger").GetComponent<MeshRenderer>().enabled, Is.True);
            foreach (var side in new[] { "L", "R" })
            {
                var hand = model.Find($"Hips/Spine/UpperArm_{side}/Forearm_{side}/Hand_{side}/Grip_{side}");
                var handle = drill.Find($"Handle/Grip_{side}");
                Assert.That(Vector3.Distance(hand.position, handle.position), Is.LessThan(.025f));
            }

            var pack = model.Find("Hips/Spine/Backpack/BackpackSocket");
            Assert.That(Vector3.Distance(actor.Find("BackpackSocket").position, pack.position), Is.LessThan(.001f));
            Assert.That(pack.childCount, Is.EqualTo(8));

            int relays = 0, filters = 0;
            foreach (Transform slot in camp)
            {
                var relay = slot.Find("RobotSocket/RobotPenguin/Model");
                var filter = slot.Find("RobotSocket/FilterPenguin/Model");
                if (!relay && !filter) continue;
                var robot = relay ? relay : filter;
                Assert.That(robot.gameObject.activeInHierarchy, Is.False);
                Assert.That(robot.Find("Body").GetComponent<MeshRenderer>().enabled, Is.True);
                Assert.That(robot.parent.GetComponent<BoxCollider>().enabled, Is.True);
                Assert.That(Vector3.Distance(robot.Find("CargoSocket").position,
                    robot.parent.Find("CargoSocket").position), Is.LessThan(.001f));
                if (relay) relays++;
                if (filter) filters++;
            }
            Assert.That(relays, Is.EqualTo(2));
            Assert.That(filters, Is.EqualTo(1));
        }
    }
}
