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
            Assert.That(Vector3.Distance(a, b), Is.EqualTo(5f).Within(.001f));
            camp.SendMessage("OnApplicationFocus", true);
            scientist.position = a;
            yield return null;
            Assert.That(game.TargetIndex, Is.Zero);
            scientist.position = Vector3.Lerp(a, b, .24f);
            yield return null;
            Assert.That(game.TargetIndex, Is.Zero);
            scientist.position = Vector3.Lerp(a, b, .5f);
            yield return null;
            Assert.That(game.TargetIndex, Is.EqualTo(-1));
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
        public IEnumerator WalkFromSpawnInterruptResumeAndCarryAllEightItemsInFourTrips()
        {
            yield return SceneManager.LoadSceneAsync("Graybox", LoadSceneMode.Single);
            yield return null;
            var camp = GameObject.Find("Camp");
            var game = camp.GetComponent<GameBootstrap>();
            Assert.That(game, Is.Not.Null);
            var movement = camp.GetComponent<GrayboxMovement>();
            var player = camp.transform.Find("Scientist");
            var pack = player.Find("BackpackSocket");
            var source = GameObject.Find("Bore_000").transform;
            var receiver = camp.transform.Find("SellPad");
            var pointer = camp.transform.Find("Expedition/Instruments/Direction");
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
                for (int i = 0; i < 100 && state.BackpackCount < 2; i++)
                    yield return null;
                Assert.That(state.BackpackCount, Is.EqualTo(2));
                Assert.That(bore.Complete, Is.False);
                Assert.That(game.TargetIndex, Is.Zero);
                AssertPointsTo(pointer, player, receiver);
                Assert.That(GameObject.Find("Camp/Route"), Is.Not.Null);
                for (int i = 0; i < 600 && !bore.Complete; i++)
                    yield return null;
                Assert.That(bore.Complete, Is.True);
                Assert.That(bore.Issued, Is.EqualTo(8));

                Time.captureDeltaTime = .1f;
                for (int trip = 1; trip <= 4; trip++)
                {
                    int remaining = 8 - 2 * trip;
                    Assert.That(bore.OutputCount, Is.EqualTo(remaining));
                    Assert.That(state.BackpackCount, Is.EqualTo(2));
                    Assert.That(ActiveChildren(pack), Is.EqualTo(2));
                    AssertPointsTo(pointer, player, receiver);
                    Assert.That(GameObject.Find("Camp/Route"), Is.Not.Null);

                    for (int i = 0; i < 24 && !game.AtReceiver; i++)
                    {
                        movement.Move(Vector2.down, .1f);
                        yield return null;
                    }
                    Assert.That(game.AtReceiver, Is.True);
                    for (int i = 0; i < 40; i++) yield return null;
                    Assert.That(state.BackpackCount, Is.Zero);
                    Assert.That(ActiveChildren(pack), Is.Zero);
                    Assert.That(bore.OutputCount, Is.EqualTo(remaining));
                    Assert.That(state.Coins, Is.EqualTo(trip * 10));
                    Assert.That(state.CompletedCount, Is.EqualTo(1));
                    if (remaining == 0) break;

                    AssertPointsTo(pointer, player, source);
                    for (int i = 0; i < 24 && state.BackpackCount == 0; i++)
                    {
                        movement.Move(Vector2.up, .1f);
                        yield return null;
                    }
                    Assert.That(state.BackpackCount, Is.EqualTo(1));
                    Assert.That(bore.OutputCount, Is.EqualTo(remaining - 1));
                    for (int i = 0; i <= profile.PickupTicks && state.BackpackCount < 2; i++)
                    {
                        Assert.That(pointer.gameObject.activeSelf, Is.False, "Wait for the last pickup");
                        Assert.That(GameObject.Find("Camp/Route"), Is.Null);
                        yield return null;
                    }
                }
                Assert.That(state.Coins, Is.EqualTo(profile.InitialCoins + profile.Yield * profile.IcePrice));
            }
            finally
            {
                Time.captureDeltaTime = before;
            }
        }

        static void AssertPointsTo(Transform pointer, Transform player, Transform destination)
        {
            Assert.That(pointer.gameObject.activeInHierarchy, Is.True);
            Vector3 offset = destination.position - player.position;
            float angle = Mathf.Atan2(offset.z, offset.x) * Mathf.Rad2Deg;
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(pointer.localEulerAngles.z, angle)), Is.LessThan(1f),
                $"Expected a route to {destination.name}");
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
