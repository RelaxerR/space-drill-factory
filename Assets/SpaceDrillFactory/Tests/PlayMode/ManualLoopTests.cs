using System.Collections;
using NUnit.Framework;
using SpaceDrill.Core;
using SpaceDrill.Runtime;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SpaceDrill.Tests
{
    public sealed class ManualLoopTests
    {
        [UnityTest]
        public IEnumerator NearbyBoreKeepsFocusUntilPlayerLeavesAndApplicationPauseStopsTheClock()
        {
            yield return SceneManager.LoadSceneAsync("Graybox", LoadSceneMode.Single);
            yield return null;
            var camp = GameObject.Find("Camp");
            var game = camp.GetComponent<GameBootstrap>();
            var scientist = camp.transform.Find("Scientist");
            var a = GameObject.Find("Bore_000").transform.position;
            var b = GameObject.Find("Bore_001").transform.position;
            camp.SendMessage("OnApplicationFocus", true);
            scientist.position = a;
            yield return null;
            Assert.That(game.TargetIndex, Is.Zero);
            scientist.position = Vector3.Lerp(a, b, .6f);
            yield return null;
            Assert.That(game.TargetIndex, Is.Zero);
            scientist.position = b;
            yield return null;
            Assert.That(game.TargetIndex, Is.EqualTo(1));

            camp.SendMessage("OnApplicationPause", true);
            long tick = game.State.Tick;
            yield return new WaitForSeconds(.12f);
            Assert.That(game.State.Tick, Is.EqualTo(tick));
            camp.SendMessage("OnApplicationPause", false);
            yield return new WaitForSeconds(.12f);
            Assert.That(game.State.Tick, Is.GreaterThan(tick));
        }

        [UnityTest]
        public IEnumerator WalkFromSpawnInterruptResumeAndSellOnTheRealField()
        {
            yield return SceneManager.LoadSceneAsync("Graybox", LoadSceneMode.Single);
            yield return null;
            var camp = GameObject.Find("Camp");
            var game = camp.GetComponent<GameBootstrap>();
            Assert.That(game, Is.Not.Null);
            var movement = camp.GetComponent<GrayboxMovement>();
            var player = camp.transform.Find("Scientist");
            var pack = player.Find("BackpackSocket");
            var state = game.State;
            var profile = Balance.Parse(game.Profile.text);
            Assert.That(game.TargetIndex, Is.EqualTo(-1));
            Assert.That(state.BackpackCount, Is.Zero);
            Assert.That(GameObject.Find("AutoDrill"), Is.Null);
            var before = Time.captureDeltaTime;
            try
            {
                Time.captureDeltaTime = .1f;
                camp.SendMessage("OnApplicationFocus", true);
                movement.Move(Vector2.up, .42f);
                for (int i = 0; i < 22; i++) yield return null;
                Assert.That(game.TargetIndex, Is.Zero);
                var bore = state.Bores[0];
                Assert.That(bore.Depth, Is.InRange(1, profile.Depth - 1));
                Assert.That(GameObject.Find("Bore_000/Depth"), Is.Not.Null);

                movement.Move(Vector2.down, .6f);
                int partial = bore.Depth;
                yield return null;
                Assert.That(game.TargetIndex, Is.EqualTo(-1));
                Assert.That(bore.Depth, Is.EqualTo(partial));
                movement.Move(Vector2.up, .6f);
                movement.IsOverview = true;
                long tick = state.Tick;
                yield return null;
                Assert.That(state.Tick, Is.EqualTo(tick));
                movement.IsOverview = false;

                Time.captureDeltaTime = 1f / profile.Hz;
                for (int i = 0; i < 600 && !bore.Complete; i++)
                    yield return null;
                Assert.That(bore.Complete, Is.True);
                Assert.That(bore.OutputCount, Is.Positive);
                var pointer = camp.transform.Find("Expedition/Instruments/Direction");
                for (int i = 0; i <= profile.PickupTicks && bore.OutputCount > 0; i++)
                {
                    Assert.That(pointer.gameObject.activeSelf, Is.False, "Wait for the last pickup");
                    Assert.That(GameObject.Find("Camp/Route"), Is.Null);
                    yield return null;
                }
                Assert.That(pointer.gameObject.activeSelf, Is.True);
                Assert.That(GameObject.Find("Camp/Route"), Is.Not.Null);
                Time.captureDeltaTime = .1f;
                Assert.That(state.CompletedCount, Is.EqualTo(1));
                Assert.That(state.BackpackCount, Is.EqualTo(profile.Yield));
                Assert.That(ActiveChildren(pack), Is.EqualTo(state.BackpackCount));

                for (int i = 0; i < 24 && !game.AtReceiver; i++)
                {
                    movement.Move(Vector2.down, .1f);
                    yield return null;
                }
                Assert.That(game.AtReceiver, Is.True);
                for (int i = 0; i < 40; i++) yield return null;
                Assert.That(state.BackpackCount, Is.Zero);
                Assert.That(ActiveChildren(pack), Is.Zero);
                Assert.That(state.Coins, Is.EqualTo(profile.InitialCoins + profile.Yield * profile.IcePrice));
                Assert.That(state.CompletedCount, Is.EqualTo(1));
            }
            finally
            {
                Time.captureDeltaTime = before;
            }
        }

        static int ActiveChildren(Transform parent)
        {
            int count = 0;
            foreach (Transform child in parent)
                if (child.gameObject.activeInHierarchy) count++;
            return count;
        }
    }
}
