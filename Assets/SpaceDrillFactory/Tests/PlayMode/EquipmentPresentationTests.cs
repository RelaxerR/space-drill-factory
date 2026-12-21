using System.Collections;
using NUnit.Framework;
using SpaceDrill.Core;
using SpaceDrill.Runtime;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SpaceDrill.Tests
{
    public sealed class EquipmentPresentationTests
    {
        [UnityTest]
        public IEnumerator PurchasedModelsFollowDrillingAndRelayStateWithoutMovingSockets()
        {
            yield return SceneManager.LoadSceneAsync("Graybox", LoadSceneMode.Single);
            yield return null;

            var camp = GameObject.Find("Camp");
            var view = camp.GetComponent<EquipmentView>();
            // Drive the real view in a single frame with a narrow output to exercise a stall.
            string csv = camp.GetComponent<GameBootstrap>().Profile.text
                .Replace(",wallet.initial,0,", ",wallet.initial,100,")
                .Replace(",capacity.bore,10,", ",capacity.bore,1,");
            var game = GameSession.Create(Balance.Parse(csv));
            var world = game.State;
            void Buy(PurchaseKind kind, int index)
            {
                var input = new TickInput(-1, -1, false, kind, index);
                for (int i = 0; i < 100 && !world.Shop.Get(kind, index).Owned; i++)
                    game.Step(input);
                Assert.That(world.Shop.Get(kind, index).Owned, Is.True);
                view.Render(world, 0);
            }

            var source = GameObject.Find("Bore_099").transform;
            var drill = source.Find("DrillSocket/AutoDrill");
            var model = drill.Find("Model");
            var auger = model.Find("Auger");
            var motor = model.Find("Motor");
            var lamp = drill.Find("Lamp").GetComponent<MeshRenderer>();
            Assert.That(model.gameObject.activeInHierarchy, Is.False);
            Assert.That(auger.GetComponent<MeshFilter>().sharedMesh.name, Is.EqualTo("AutoDrillAuger"));
            Assert.That(drill.Find("Auger/Shaft").GetComponent<MeshRenderer>().enabled, Is.False);
            Assert.That(drill.GetComponent<BoxCollider>().isTrigger, Is.True);

            Buy(PurchaseKind.Drill, RelayNetwork.SourceBore);
            Assert.That(model.gameObject.activeInHierarchy, Is.True);
            var working = lamp.sharedMaterial;
            var motorPose = motor.rotation;
            var angle = auger.rotation;
            view.Render(world, .1f);
            Assert.That(Quaternion.Angle(angle, auger.rotation), Is.EqualTo(54f).Within(.01f));
            Assert.That(motor.rotation, Is.EqualTo(motorPose));
            Assert.That(Vector3.Distance(model.Find("Output").position, source.Find("Output").position),
                Is.LessThan(.001f));
            angle = auger.rotation;
            view.Render(world, 0);
            Assert.That(auger.rotation, Is.EqualTo(angle));

            Buy(PurchaseKind.Drill, 1);
            var clone = GameObject.Find("Bore_001").transform.Find("DrillSocket/AutoDrill/Model");
            Assert.That(clone.Find("Tripod").gameObject.activeInHierarchy, Is.True);
            Assert.That(world.Bores[RelayNetwork.SourceBore].Blocked, Is.True);
            view.Render(world, .1f);
            Assert.That(auger.rotation, Is.EqualTo(angle));
            Assert.That(lamp.sharedMaterial, Is.Not.EqualTo(working));

            Buy(PurchaseKind.Robot, 0);
            Buy(PurchaseKind.Robot, 1);
            var slot = view.Slot(1);
            var axis = slot.Find("Model/Axis");
            var mount = slot.Find("RobotSocket");
            var position = mount.position;
            Assert.That(axis.gameObject.activeSelf, Is.False);
            Assert.That(slot.Find("Base").GetComponent<MeshRenderer>().enabled, Is.False);
            Assert.That(Vector3.Distance(position, slot.Find("Model/RobotSocket").position), Is.LessThan(.001f));
            game.Step(new TickInput(-1, -1, false, slot: 0, route: RelayDirection.Forward));
            game.Step(new TickInput(-1, -1, false, slot: 1, route: RelayDirection.Forward));
            view.Render(world, .1f);
            Assert.That(lamp.sharedMaterial, Is.EqualTo(working));
            Assert.That(axis.gameObject.activeInHierarchy, Is.True);
            var route = camp.transform.Find("Receiver/Input").position - slot.position;
            Assert.That(Vector3.Dot(axis.forward, Vector3.ProjectOnPlane(route, Vector3.up).normalized),
                Is.GreaterThan(.999f));
            game.Step(new TickInput(-1, -1, false, slot: 1, route: RelayDirection.Back));
            view.Render(world, .1f);
            Assert.That(world.Relays.Get(1).Cycle, Is.True);
            Assert.That(Vector3.Dot(axis.forward, -slot.forward), Is.GreaterThan(.999f));
            Assert.That(mount.position, Is.EqualTo(position));
        }
    }
}
