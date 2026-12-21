using System.Collections;
using NUnit.Framework;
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

            for (int index = 0; index < ring.transform.childCount; index++)
            {
                var first = ring.transform.GetChild(index);
                var second = ring.transform.GetChild((index + 1) % ring.transform.childCount);
                Assert.That(first.name, Is.EqualTo($"Bore_{index:000}"));
                Assert.That(Vector3.Distance(first.position, second.position), Is.EqualTo(2f).Within(0.0001f));
            }
        }
    }
}
