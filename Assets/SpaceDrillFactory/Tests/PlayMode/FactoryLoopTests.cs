using System.Collections;
using NUnit.Framework;
using SpaceDrill.Core;
using SpaceDrill.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SpaceDrill.Tests
{
    public sealed class FactoryLoopTests
    {
        Transform player, sale, bar, receiver;
        GameBootstrap game;
        WorldState State => game.State;
        float before;

        [UnitySetUp]
        public IEnumerator StartGame()
        {
            before = Time.captureDeltaTime;
            Time.captureDeltaTime = .1f;
            yield return SceneManager.LoadSceneAsync("Graybox", LoadSceneMode.Single);
            yield return null;
            var camp = GameObject.Find("Camp");
            camp.SendMessage("OnApplicationFocus", true);
            player = camp.transform.Find("Scientist");
            sale = camp.transform.Find("SellPad");
            receiver = camp.transform.Find("Receiver");
            bar = camp.transform.Find("Expedition/Instruments");
            game = camp.GetComponent<GameBootstrap>();
        }

        [TearDown]
        public void RestoreTime() => Time.captureDeltaTime = before;

        void Click(string key)
        {
            var button = bar.Find(key).GetComponent<Button>();
            Assert.That(button.isActiveAndEnabled && button.interactable, Is.True, key);
            var click = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            button.OnPointerClick(click);
        }

        IEnumerator Stand(Transform target, int frames)
        {
            player.position = target.position;
            for (int i = 0; i < frames; ++i) yield return null;
        }

        [UnityTest]
        public IEnumerator SecondTapStopsTheDrillPaymentAndResumesHandMining()
        {
            yield return Stand(GameObject.Find("Bore_000").transform, 36);
            yield return Stand(sale, 6);
            Assert.That(State.Coins, Is.EqualTo(10));
            var source = GameObject.Find("Bore_099").transform;
            yield return Stand(source, 2);
            int depth = State.Bores[99].Depth;
            Click("Purchase");
            yield return null;
            Assert.That(State.Coins, Is.EqualTo(9));
            Assert.That(State.Bores[99].Depth, Is.EqualTo(depth));
            Click("Purchase");
            yield return Stand(source, 5);
            Assert.That(game.TargetIndex, Is.EqualTo(99));
            Assert.That(State.Bores[99].Depth, Is.GreaterThan(depth));
            Assert.That(State.Coins, Is.EqualTo(9));
            var pending = State.Shop.Get(PurchaseKind.Drill, 99);
            Assert.That(pending.Price, Is.EqualTo(18));
            Assert.That(pending.Paid, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator AfterSalePreferLastWorkedBoreUntilItsOutputIsEmpty()
        {
            var nearest = GameObject.Find("Bore_000").transform;
            var last = GameObject.Find("Bore_001").transform;
            var pointer = bar.Find("Direction");
            yield return Stand(nearest, 125);
            yield return Stand(sale, 20);
            var bore = State.Bores[1];
            for (int trip = 0; trip < bore.Yield && !bore.Complete; trip++)
            {
                yield return Stand(last, 125);
                if (!bore.Complete) yield return Stand(sale, 20);
            }
            Assert.That(bore.Complete, Is.True);
            Assert.That(bore.OutputCount, Is.Positive);
            Assert.That(State.Bores[0].OutputCount, Is.EqualTo(6));
            for (int remaining = bore.OutputCount; ; remaining = Mathf.Max(0, remaining - 2))
            {
                yield return Stand(sale, 22);
                Assert.That(State.Bores[1].OutputCount, Is.EqualTo(remaining));
                var target = remaining > 0 ? last : nearest;
                var offset = target.position - player.position;
                Assert.That(pointer.gameObject.activeInHierarchy, Is.True);
                float angle = Mathf.Atan2(offset.z, offset.x) * Mathf.Rad2Deg;
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(pointer.localEulerAngles.z, angle)), Is.LessThan(1));
                if (remaining == 0) break;
                yield return Stand(last, 6);
            }
        }

        [UnityTest]
        public IEnumerator FirstEightIceFundACompleteRelayAndOneRefund()
        {
            var initial = GameObject.Find("Bore_000").transform;
            for (int i = 0; i < 4; ++i)
            {
                yield return Stand(initial, i == 0 ? 125 : 6);
                Assert.That(State.BackpackCount, Is.EqualTo(2));
                yield return Stand(sale, 6);
            }
            Assert.That(State.Coins, Is.EqualTo(40));
            var source = GameObject.Find("Bore_099").transform;
            var equipment = game.GetComponent<EquipmentView>();
            yield return Stand(source, 2);
            Click("Purchase");
            yield return Stand(source, 7);
            var partial = State.Shop.Get(PurchaseKind.Drill, 99);
            Assert.That(partial.Paid, Is.InRange(1L, 17L));
            yield return Stand(sale, 6);
            Assert.That(State.Shop.Get(PurchaseKind.Drill, 99).Paid, Is.EqualTo(partial.Paid));
            yield return Stand(source, 14);
            Assert.That(State.Shop.Get(PurchaseKind.Drill, 99).Owned, Is.True);
            var drill = source.Find("DrillSocket/AutoDrill");
            Assert.That(drill.gameObject.activeInHierarchy, Is.True);

            Assert.That(State.Relays.Count, Is.Zero);
            for (int i = 0; i < 2; i++)
            {
                yield return PlaceRelay(source, i, i == 0);
                var slot = equipment.Slot(i);
                yield return Stand(slot, 2);
                Click("Purchase");
                yield return Stand(slot, 13);
                Assert.That(slot.Find("RobotSocket/RobotPenguin/Model").gameObject.activeInHierarchy, Is.True);
                Assert.That(State.Relays.Get(i).Target, Is.Null);
            }

            yield return ConnectRelays(source, equipment);
            Assert.That(State.Relays.BoreTarget(99), Is.EqualTo(new RelayEndpoint(RelayEndpointKind.Robot, 0)));
            Assert.That(State.Relays.Get(0).Target, Is.EqualTo(new RelayEndpoint(RelayEndpointKind.Robot, 1)));
            Assert.That(State.Relays.Get(1).Target, Is.EqualTo(new RelayEndpoint(RelayEndpointKind.Receiver)));
            Assert.That(State.Coins, Is.EqualTo(4));
            yield return Stand(sale, 50);
            Assert.That(State.Coins, Is.GreaterThan(4));
            Assert.That(State.Bores[99].Complete, Is.False, "The relay must sell while the drill is still working.");
            int expected = 4 + State.Bores[99].Yield * Balance.Parse(game.Profile.text).IcePrice;
            for (int i = 0; i < 570 && State.Coins < expected; i++) yield return null;
            Assert.That(State.Coins, Is.EqualTo(expected));
            Assert.That(State.BackpackCount, Is.Zero);
            Assert.That(State.CompletedCount, Is.EqualTo(2));
            Assert.That(State.Relays.Get(0).Count + State.Relays.Get(1).Count, Is.Zero);

            yield return Stand(source, 2);
            Click("Sell");
            yield return Stand(source, 2);
            Assert.That(State.Coins, Is.EqualTo(expected));
            Click("Sell");
            yield return Stand(source, 3);
            Assert.That(State.Coins, Is.EqualTo(expected + 16));
            Assert.That(drill.gameObject.activeInHierarchy, Is.False);
        }

        void SelectWorld(Vector3 position)
        {
            var ground = game.transform.Find("Expedition/RelayGround").GetComponent<RelayGroundInput>();
            Assert.That(ground.isActiveAndEnabled, Is.True);
            ground.OnPointerClick(new PointerEventData(EventSystem.current)
            {
                button = PointerEventData.InputButton.Left,
                position = Camera.main.WorldToScreenPoint(position)
            });
        }

        IEnumerator PlaceRelay(Transform source, int index, bool testOccupied = false)
        {
            var destination = Vector3.Lerp(source.position, receiver.position, (index + 1) / 3f);
            long coins = State.Coins;
            Click("PlaceRelay");
            yield return null;
            if (testOccupied)
            {
                // The center clears the bore collider, but the robot footprint
                // would overlap the pickup area.
                SelectWorld(source.position + (destination - source.position).normalized * 2.1f);
                yield return null;
                Assert.That(bar.Find("ConfirmRelay").GetComponent<Button>().interactable, Is.False);
                Assert.That(bar.Find("Action/Hint").GetComponent<Text>().text, Does.Contain("проходе"));
                Assert.That(State.Relays.Count, Is.Zero);
            }
            SelectWorld(destination);
            yield return null;
            Assert.That(bar.Find("ConfirmRelay").GetComponent<Button>().interactable, Is.True,
                bar.Find("Action/Hint").GetComponent<Text>().text);
            Assert.That(State.Relays.Count, Is.EqualTo(index));
            Click("ConfirmRelay");
            yield return null;
            Assert.That(State.Relays.Count, Is.EqualTo(index + 1));
            var actual = State.Relays.Get(index).Position;
            Assert.That(Vector2.Distance(new Vector2(actual.X, actual.Z), new Vector2(destination.x, destination.z)),
                Is.LessThan(.01f));
            Assert.That(State.Coins, Is.EqualTo(coins));
        }

        IEnumerator SetRoute(Vector3 from, Vector3 to)
        {
            Click("PlanRoute");
            yield return null;
            SelectWorld(from);
            yield return null;
            SelectWorld(to);
            yield return null;
            Assert.That(bar.Find("ConfirmRelay").GetComponent<Button>().interactable, Is.True,
                bar.Find("Action/Hint").GetComponent<Text>().text);
            Click("ConfirmRelay");
            yield return null;
        }

        IEnumerator ConnectRelays(Transform source, EquipmentView equipment)
        {
            var first = equipment.Slot(0);
            var second = equipment.Slot(1);
            yield return SetRoute(second.position + Vector3.up * .6f, receiver.position + Vector3.up * .45f);
            yield return SetRoute(first.position + Vector3.up * .6f, second.position + Vector3.up * .6f);
            yield return WalkTo(first);
            yield return SetRoute(source.position + Vector3.up * .3f, first.position + Vector3.up * .6f);
        }

        IEnumerator WalkTo(Transform target)
        {
            var movement = game.GetComponent<GrayboxMovement>();
            for (int i = 0; i < 50; i++)
            {
                var delta = target.position - player.position;
                var axis = new Vector2(delta.x, delta.z);
                if (axis.magnitude < .9f) yield break;
                movement.Move(axis.normalized, .1f);
                yield return null;
            }
            Assert.Fail($"Could not reach {target.name} from {player.position}");
        }

        [UnityTest]
        public IEnumerator WalkToFirstAutomaticSale() => WalkRoute(false);

        [UnityTest]
        public IEnumerator WalkToFirstAutomaticSaleAfterUpgradingBag() => WalkRoute(true);

        IEnumerator WalkRoute(bool upgrade)
        {
            var initial = GameObject.Find("Bore_000").transform;
            var source = GameObject.Find("Bore_099").transform;
            var equipment = game.GetComponent<EquipmentView>();
            var startTick = State.Tick;
            int trips = upgrade ? 3 : 4;
            for (int i = 0; i < trips; i++)
            {
                yield return WalkTo(initial);
                int load = upgrade && i == 1 ? 4 : 2;
                for (int j = 0; j < 80 && State.BackpackCount < load; j++) yield return null;
                Assert.That(State.BackpackCount, Is.EqualTo(load));
                yield return WalkTo(sale);
                for (int j = 0; j < 10 && State.BackpackCount > 0; j++) yield return null;
                Assert.That(State.BackpackCount, Is.Zero);
                if (upgrade && i == 0)
                {
                    Click("Purchase");
                    for (int j = 0; j < 15 && State.BackpackCapacity < 4; j++) yield return null;
                    Assert.That(State.BackpackCapacity, Is.EqualTo(4));
                }
            }
            Assert.That(State.Coins, Is.EqualTo(upgrade ? 36 : 40));
            yield return WalkTo(source);
            Click("Purchase");
            for (int j = 0; j < 20 && !State.Shop.Get(PurchaseKind.Drill, 99).Owned; j++) yield return null;
            Assert.That(State.Shop.Get(PurchaseKind.Drill, 99).Owned, Is.True);
            for (int i = 0; i < 2; i++)
            {
                yield return PlaceRelay(source, i);
                yield return WalkTo(equipment.Slot(i));
                Click("Purchase");
                for (int j = 0; j < 15 && !State.Shop.Get(PurchaseKind.Robot, i).Owned; j++) yield return null;
            }
            yield return ConnectRelays(source, equipment);
            int left = upgrade ? 0 : 4;
            Assert.That(State.Coins, Is.EqualTo(left));
            for (int j = 0; j < 35 && State.Coins == left; j++) yield return null;
            Assert.That(State.Coins, Is.EqualTo(left + 5));
            float elapsed = (State.Tick - startTick) / (float)Balance.Parse(game.Profile.text).Hz;
            Debug.Log($"First automated sale, {trips} trips: {elapsed:F2} s");
            Assert.That(elapsed, Is.LessThan(120));
        }

        [UnityTest]
        public IEnumerator FarSideIceCanReachTheOnlyReceiverOnFoot()
        {
            var source = GameObject.Find("Bore_050").transform;
            var movement = game.GetComponent<GrayboxMovement>();
            yield return Stand(source, 36);
            Assert.That(State.BackpackCount, Is.EqualTo(2));
            int frames = 0;
            while (!game.AtReceiver && frames < 360)
            {
                movement.Move(Vector2.up, .1f);
                frames++;
                yield return null;
            }
            Debug.Log($"Far side to sale zone: {frames} x 0.1 s");
            Assert.That(game.AtReceiver, Is.True);
            Assert.That(frames, Is.InRange(325, 335));
            for (int i = 0; i < 5; i++) yield return null;
            Assert.That(State.Coins, Is.EqualTo(10));
            Assert.That(State.BackpackCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator BackpackPaymentRequiresANewSelectionForEachLevel()
        {
            var source = GameObject.Find("Bore_000").transform;
            yield return Stand(source, 36);
            yield return Stand(sale, 6);
            Assert.That(State.Coins, Is.EqualTo(10));
            Click("Purchase");
            yield return Stand(sale, 6);
            Assert.That(State.BackpackCapacity, Is.EqualTo(2));
            yield return Stand(source, 4);
            Assert.That(State.Coins, Is.EqualTo(8));
            yield return Stand(sale, 2);
            Click("Purchase");
            yield return Stand(sale, 40);
            Assert.That(State.BackpackCapacity, Is.EqualTo(4));
            Assert.That(State.Coins, Is.EqualTo(6));
            Assert.That(State.Shop.Get(PurchaseKind.Backpack, 1).Paid, Is.Zero);
            Assert.That(bar.Find("Cargo/Value").GetComponent<Text>().text, Is.EqualTo("0/4"));
        }
    }
}
