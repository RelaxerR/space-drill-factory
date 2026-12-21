using System.Collections;
using System.Linq;
using NUnit.Framework;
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
                "PurchaseComplete", "DrillRefund", "CargoReceive", "CargoRelease", "ResourceSold"
            }));
            Assert.That(clips.All(c => c.channels == 1 && c.frequency == 48000), Is.True);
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
    }
}
