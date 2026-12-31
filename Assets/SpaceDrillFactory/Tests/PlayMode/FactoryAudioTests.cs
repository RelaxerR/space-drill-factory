using System.Collections;
using System.Linq;
using NUnit.Framework;
using SpaceDrill.Core;
using SpaceDrill.Runtime;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SpaceDrill.Tests
{
    public sealed class FactoryAudioTests
    {
        [UnityTest]
        public IEnumerator ProcessedSceneContainsAllFactorySoundsWithoutIdlePlayback()
        {
            yield return SceneManager.LoadSceneAsync("Graybox", LoadSceneMode.Single);
            yield return null;
            var camp = GameObject.Find("Camp");
            var sources = camp.GetComponentsInChildren<AudioSource>(true);
            var clips = sources.Select(s => s.clip).Distinct().ToArray();
            Assert.That(clips.Select(c => c.name), Is.EquivalentTo(new[]
            {
                "AutoDrill_Start", "AutoDrill_Loop", "AutoDrill_Stop", "PaymentTick",
                "PurchaseComplete", "DrillRefund", "CargoReceive", "CargoRelease", "ResourceSold",
                "IceCrack", "IcePickup", "IceDrop"
            }));
            Assert.That(clips.All(c => c.channels == 1 && c.frequency == 48000), Is.True);
            Assert.That(sources.Count(s => s.clip.name == "IceCrack"), Is.EqualTo(1));
            Assert.That(sources.Count(s => s.clip.name == "IcePickup"), Is.EqualTo(2));
            Assert.That(sources.Count(s => s.clip.name == "IceDrop"), Is.EqualTo(1));
            Assert.That(sources.All(s => !s.playOnAwake && !s.isPlaying), Is.True);
            Assert.That(sources.Count(s => s.loop), Is.EqualTo(2));
            Assert.That(sources.All(s => s.loop == (s.clip.name == "AutoDrill_Loop")), Is.True);
            var movement = camp.GetComponent<GrayboxMovement>();
            movement.IsOverview = true;
            yield return null;
            movement.IsOverview = false;
            yield return null;
            Assert.That(sources.All(s => !s.isPlaying), Is.True);
            Assert.That(camp.GetComponentsInChildren<AudioSource>(true), Has.Length.EqualTo(sources.Length));
        }

        [UnityTest]
        public IEnumerator ManualDeliveryTriggersIceAndSaleCuesAndMapPausesThem()
        {
            yield return SceneManager.LoadSceneAsync("Graybox", LoadSceneMode.Single);
            yield return null;
            var camp = GameObject.Find("Camp");
            var player = camp.transform.Find("Scientist");
            var state = camp.GetComponent<GameBootstrap>().State;
            var movement = camp.GetComponent<GrayboxMovement>();
            var sources = camp.transform.Find("FactoryAudio").GetComponentsInChildren<AudioSource>();
            // DSP playback can be disabled in batch mode. Gains are set only when a voice is used.
            float Gain(string name) => sources.Where(s => s.clip.name == name).Max(s => s.volume);
            float before = Time.captureDeltaTime;
            try
            {
                Time.captureDeltaTime = .05f;
                camp.SendMessage("OnApplicationFocus", true);
                player.position = GameObject.Find("Bore_000").transform.position;
                for (int i = 0; i < 50 && state.Bores[0].Issued == 0; i++) yield return null;
                Assert.That(state.Bores[0].Issued, Is.EqualTo(1));
                Assert.That(Gain("IceCrack"), Is.InRange(.01f, .8f));
                Assert.That(Gain("IcePickup"), Is.Zero);
                for (int i = 0; i < 10 && state.BackpackCount == 0; i++) yield return null;
                Assert.That(state.BackpackCount, Is.EqualTo(1));
                Assert.That(Gain("IcePickup"), Is.InRange(.01f, .8f));
                Assert.That(Gain("IceDrop"), Is.Zero);
                movement.IsOverview = true;
                long pausedAt = state.Tick;
                yield return null;
                Assert.That(state.Tick, Is.EqualTo(pausedAt));
                Assert.That(sources.All(s => !s.isPlaying), Is.True);
                movement.IsOverview = false;
                player.position = camp.transform.Find("SellPad").position;
                for (int i = 0; i < 10 && state.BackpackCount > 0; i++) yield return null;
                Assert.That(state.Coins, Is.EqualTo(5));
                Assert.That(Gain("IceDrop"), Is.InRange(.01f, .8f));
                Assert.That(Gain("ResourceSold"), Is.GreaterThan(0f));
            }
            finally
            {
                Time.captureDeltaTime = before;
                movement.IsOverview = false;
            }
        }

        [UnityTest]
        public IEnumerator NearestIssuanceWinsAcrossTicksAndPauseDiscardsPendingIce()
        {
            yield return SceneManager.LoadSceneAsync("Graybox", LoadSceneMode.Single);
            yield return null;
            var camp = GameObject.Find("Camp");
            var host = new GameObject("MixTest");
            try
            {
                var player = camp.transform.Find("Scientist");
                var ring = GameObject.Find("Ring").transform;
                var bores = Enumerable.Range(0, BoreRing.Count).Select(i => ring.Find($"Bore_{i:000}")).ToArray();
                player.position = bores[0].position;
                var audio = new FactoryAudio(host.transform, camp.GetComponent<GameBootstrap>().Sounds,
                    player, camp.GetComponent<EquipmentView>(), bores);
                var crack = host.transform.Find("FactoryAudio/IceCrack").GetComponent<AudioSource>();
                var session = GameSession.Create(new Balance(1, 1, 1, 1, 1, 1, 1, 1, 0, 5));
                GameEvent Issue(int bore) => session.Step(new TickInput(bore, -1, false)).Events
                    .Single(e => e.Kind == GameEventKind.IceIssued);

                audio.Notify(Issue(50));
                audio.Flush();
                Assert.That(crack.volume, Is.Zero);
                var nearby = Issue(0);
                audio.Notify(nearby);
                audio.SetPaused(true);
                audio.Notify(nearby);
                audio.SetPaused(false);
                audio.Flush();
                Assert.That(crack.volume, Is.Zero);

                audio.Notify(Issue(2));
                audio.Notify(Issue(1));
                audio.Notify(Issue(98));
                Assert.That(crack.volume, Is.Zero);
                audio.Flush();
                float distance = Vector3.Distance(bores[1].position, player.position);
                Assert.That(crack.volume, Is.EqualTo(.68f * Mathf.InverseLerp(15f, 2f, distance)).Within(.001f));
            }
            finally
            {
                Object.Destroy(host);
            }
        }
    }
}
