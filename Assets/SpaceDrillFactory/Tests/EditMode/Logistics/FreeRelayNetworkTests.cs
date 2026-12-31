using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SpaceDrill.Core;
using UnityEditor;
using UnityEngine;

namespace SpaceDrill.Tests
{
    public sealed class FreeRelayNetworkTests
    {
        const string BalancePath = "Assets/SpaceDrillFactory/Config/Balance.csv";

        GameSession game;
        Balance balance;
        int issued, sold;
        readonly List<GameEvent> events = new();

        WorldState World => game.State;
        RelayNetwork Relays => World.Relays;
        static RelayEndpoint Bore(int index) => new(RelayEndpointKind.Bore, index);
        static RelayEndpoint Robot(int index) => new(RelayEndpointKind.Robot, index);
        static RelayEndpoint Receiver => new(RelayEndpointKind.Receiver);

        void Create(float receiverX = 10, float receiverZ = 0, int capacity = 3)
        {
            var csv = AssetDatabase.LoadAssetAtPath<TextAsset>(BalancePath).text
                .Replace(",wallet.initial,0,", ",wallet.initial,100,")
                .Replace(",robot.capacity,3,", $",robot.capacity,{capacity},");
            balance = Balance.Parse(csv);
            game = GameSession.Create(balance);
            var bores = new RelayPosition[BoreRing.Count];
            for (int i = 0; i < bores.Length; ++i)
                bores[i] = new RelayPosition(1000 + 5 * i, 0);
            bores[0] = new RelayPosition(0, 0);
            bores[1] = new RelayPosition(0, 4);
            game.ConfigureRelayGeometry(bores, new RelayPosition(receiverX, receiverZ),
                canPlace: position => position.X >= 0 && position.X < 90);
            issued = sold = 0;
            events.Clear();
        }

        void Run(int ticks, TickInput input = default)
        {
            for (int i = 0; i < ticks; ++i)
            {
                foreach (var change in game.Step(input).Events)
                {
                    events.Add(change);
                    if (change.Kind == GameEventKind.IceIssued) issued++;
                    if (change.Kind == GameEventKind.CargoSold || change.Kind == GameEventKind.RelaySold) sold++;
                }

                int held = World.BackpackCount + World.Bores.Sum(bore => bore.OutputCount);
                for (int index = 0; index < Relays.Count; ++index)
                {
                    var relay = Relays.Get(index);
                    Assert.That(relay.Count, Is.LessThanOrEqualTo(balance.RobotCapacity));
                    held += relay.Count;
                }
                Assert.That(issued, Is.EqualTo(held + sold), $"Ownership mismatch at tick {World.Tick}");
            }
        }

        void Buy(int slot, float x, float z)
        {
            var position = new RelayPosition(x, z);
            Assert.That(Relays.PreviewPlacement(World, slot, position), Is.EqualTo(RelayIssue.None));
            Run(1, new TickInput(-1, -1, false, placement: new RelayPlacement(slot, position)));
            Assert.That(Relays.LastPlacementIssue, Is.EqualTo(RelayIssue.None));

            var pay = new TickInput(-1, -1, false, PurchaseKind.Robot, slot);
            for (int tick = 0; tick < 160 && !World.Shop.Get(PurchaseKind.Robot, slot).Owned; ++tick)
                Run(1, pay);
            Assert.That(World.Shop.Get(PurchaseKind.Robot, slot).Owned, Is.True);
        }

        void Route(RelayEndpoint source, RelayEndpoint? target)
        {
            Run(1, new TickInput(-1, -1, false, link: new RelayLink(source, target)));
            Assert.That(Relays.LastRouteIssue, Is.EqualTo(RelayIssue.None));
        }

        [Test]
        public void InvalidPlacementAndUnplacedPurchaseDoNotCreateOffers()
        {
            Create();
            Run(10, new TickInput(-1, -1, false, PurchaseKind.Robot));
            Assert.That(Relays.Count, Is.Zero);
            Assert.That(World.Shop.Get(PurchaseKind.Robot, 0).Paid, Is.Zero);
            Assert.That(World.Coins, Is.EqualTo(100));
            Assert.That(Relays.PreviewPlacement(World, 0, new RelayPosition(float.NaN, 0)),
                Is.EqualTo(RelayIssue.BlockedPlacement));
            Assert.That(Relays.PreviewPlacement(World, 0, new RelayPosition(90, 0)),
                Is.EqualTo(RelayIssue.BlockedPlacement));
            Assert.That(Relays.PreviewPlacement(World, 0, new RelayPosition(0, 0)),
                Is.EqualTo(RelayIssue.Occupied));

            Buy(0, 3, 0);
            Assert.That(Relays.PreviewPlacement(World, 1, new RelayPosition(3, 1)),
                Is.EqualTo(RelayIssue.Occupied));
            Assert.That(Relays.PreviewPlacement(World, 0, new RelayPosition(5, 0)),
                Is.EqualTo(RelayIssue.Occupied));
            Assert.That(Relays.Get(0).Position.X, Is.EqualTo(3));
        }

        [TestCase(4.49f, RelayIssue.None)]
        [TestCase(4.50f, RelayIssue.None)]
        [TestCase(4.51f, RelayIssue.TooFar)]
        public void RangeBoundaryAppliesToBothBoreAndReceiverEdges(float distance, RelayIssue expected)
        {
            Create(receiverX: distance * 2);
            Buy(0, distance, 0);
            Assert.That(Relays.PreviewRoute(World, Bore(0), Robot(0)), Is.EqualTo(expected));
            Assert.That(Relays.PreviewRoute(World, Robot(0), Receiver), Is.EqualTo(expected));
        }

        [Test]
        public void BadLinkLeavesThePositionAndExistingDirectionIntact()
        {
            Create();
            Buy(0, 3, 0);
            Buy(1, 6, 0);
            Route(Bore(0), Robot(0));
            Route(Robot(0), Robot(1));
            Assert.That(Relays.BoreRouteIssue(World, 0), Is.EqualTo(RelayIssue.Disconnected));
            Route(Robot(1), Receiver);
            Assert.That(Relays.BoreRouteIssue(World, 0), Is.EqualTo(RelayIssue.None));

            Run(1, new TickInput(-1, -1, false, link: new RelayLink(Robot(1), Robot(0))));
            Assert.That(Relays.LastRouteIssue, Is.EqualTo(RelayIssue.Cycle));
            Assert.That(Relays.Get(1).Target, Is.EqualTo(Receiver));
            Assert.That(Relays.PreviewRoute(World, Robot(0), Robot(0)), Is.EqualTo(RelayIssue.Cycle));
            Assert.That(Relays.PreviewRoute(World, Robot(1), Bore(1)), Is.EqualTo(RelayIssue.InvalidTarget));
            Assert.That(Relays.PreviewRoute(World, Robot(1), Robot(2)), Is.EqualTo(RelayIssue.InvalidTarget));
        }

        [Test]
        public void ANewArrowAppliesAfterTheShotInFlightReachesItsOriginalRobot()
        {
            Create(receiverX: 9);
            Buy(0, 3, 0);
            Buy(1, 6, 0);
            Buy(2, 6, 2);
            Assert.That(World.Shop.Get(PurchaseKind.Robot, 2).Price, Is.EqualTo(12));

            Route(Robot(1), Receiver);
            Route(Robot(2), Receiver);
            Route(Robot(0), Robot(1));
            Run(120, new TickInput(0, -1, false));
            Route(Bore(0), Robot(0));
            Run(balance.TransferTicks);
            Assert.That(Relays.Get(0).ActiveTarget, Is.EqualTo(Robot(1)));

            Route(Robot(0), Robot(2));
            Assert.That(Relays.Get(0).ActiveTarget, Is.EqualTo(Robot(1)));
            Assert.That(Relays.Get(0).Target, Is.EqualTo(Robot(2)));
            Run(12 * balance.TransferTicks);
            var receives = events.Where(change => change.Kind == GameEventKind.CargoReceive).ToArray();
            Assert.That(receives.First(change => change.RelayIndex == 1).ItemId, Is.EqualTo(1));
            Assert.That(receives.First(change => change.RelayIndex == 2).ItemId, Is.EqualTo(2));
            var soldIds = events.Where(change => change.Kind == GameEventKind.RelaySold).Select(change => change.ItemId);
            Assert.That(soldIds, Is.EquivalentTo(Enumerable.Range(1, issued).Select(id => (long)id)));
        }

        [Test]
        public void TwoBoresCompeteForTheLastPlaceWithoutLosingTheirHeads()
        {
            Create(receiverX: 6, receiverZ: 2, capacity: 2);
            Buy(0, 3, 2);
            Run(120, new TickInput(0, -1, false));
            Run(120, new TickInput(1, -1, false));
            Route(Bore(0), Robot(0));
            Route(Bore(1), Robot(0));
            int firstStock = World.Bores[0].OutputCount;
            int secondStock = World.Bores[1].OutputCount;

            Route(Robot(0), Receiver);
            Run(balance.TransferTicks);
            Assert.That(Relays.Get(0).Count, Is.EqualTo(2));
            Run(balance.TransferTicks);
            Assert.That(sold, Is.EqualTo(1));
            Route(Robot(0), null);
            Run(balance.TransferTicks);
            Assert.That(Relays.Get(0).Count, Is.EqualTo(1));
            Assert.That(World.Bores[0].OutputCount, Is.EqualTo(firstStock - 2));
            Assert.That(World.Bores[1].OutputCount, Is.EqualTo(secondStock - 1));
            Assert.That(sold, Is.EqualTo(2));
            Assert.That(Relays.Get(0).Blocked, Is.True);

            Run(balance.PickupTicks, new TickInput(-1, 1, false));
            Assert.That(World.BackpackCount, Is.EqualTo(1));
            Route(Robot(0), Receiver);
            Run(32 * balance.TransferTicks);
            Assert.That(sold, Is.EqualTo(issued - 1));
            var receiveIds = events.Where(change => change.Kind == GameEventKind.CargoReceive).Select(change => change.ItemId);
            Assert.That(receiveIds, Is.Unique);
        }
    }
}
