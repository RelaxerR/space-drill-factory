using System.Collections;
using System.Text.RegularExpressions;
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
        public IEnumerator PurchasedDrillsAnimateAndKeepTheirOutputSockets()
        {
            yield return SceneManager.LoadSceneAsync("Graybox", LoadSceneMode.Single);
            yield return null;

            var camp = GameObject.Find("Camp");
            var view = camp.GetComponent<EquipmentView>();
            // Drive the real view in a single frame with a narrow output to exercise a stall.
            string csv = camp.GetComponent<GameBootstrap>().Profile.text;
            var capacity = Balance.Parse(csv).BoreCapacity;
            csv = csv.Replace(",wallet.initial,0,", ",wallet.initial,100,")
                .Replace($",capacity.bore,{capacity},", ",capacity.bore,1,");
            csv = Regex.Replace(csv, @"(,layer\.1\.tutorial\.capacity,)\d+(,)", "${1}1${2}");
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
            for (int i = 0; i < 10000 && !world.Bores[RelayNetwork.SourceBore].Blocked; i++)
                game.Step(default);
            Assert.That(world.Bores[RelayNetwork.SourceBore].Blocked, Is.True);
            view.Render(world, .1f);
            Assert.That(auger.rotation, Is.EqualTo(angle));
            Assert.That(lamp.sharedMaterial, Is.Not.EqualTo(working));

        }
    }
}
