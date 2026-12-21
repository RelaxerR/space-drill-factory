using System.Collections.Generic;
using NUnit.Framework;
using SpaceDrill.Core;
using UnityEditor;
using UnityEngine;

namespace SpaceDrill.Tests
{
    public sealed class RelayNetworkTests
    {
        const int Source = 99;
        Balance balance;
        GameSession game;
        List<long> issued, sold, picked, manualSales;
        Dictionary<long, int> origins;
        WorldState World => game.State;
        BoreState Bore => World.Bores[Source];
        RelayState First => World.Relays.Get(0);
        RelayState Second => World.Relays.Get(1);

        void Create(bool narrow = false)
        {
            string csv = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/SpaceDrillFactory/Config/Balance.csv").text;
            csv = csv.Replace(",wallet.initial,0,", ",wallet.initial,100,");
            // The unmodified output fits the entire yield. Force a real upstream stall.
            if (narrow)
                csv = csv.Replace(",capacity.bore,10,", ",capacity.bore,1,")
                    .Replace(",robot.capacity,3,", ",robot.capacity,2,");
            balance = Balance.Parse(csv);
            game = GameSession.Create(balance);
            issued = new List<long>();
            sold = new List<long>();
            picked = new List<long>();
            manualSales = new List<long>();
            origins = new Dictionary<long, int>();
        }

        void Run(int ticks, TickInput input = default)
        {
            for (int i = 0; i < ticks; i++)
            {
                foreach (var e in game.Step(input).Events)
                {
                    if (e.Kind == GameEventKind.IceIssued)
                    {
                        issued.Add(e.ItemId);
                        origins.Add(e.ItemId, e.BoreId);
                    }
                    if (e.Kind == GameEventKind.IcePickedUp) picked.Add(e.ItemId);
                    if (e.Kind == GameEventKind.CargoSold) manualSales.Add(e.ItemId);
                    if (e.Kind == GameEventKind.RelaySold)
                    {
                        Assert.That(e.BoreId, Is.EqualTo(origins[e.ItemId]));
                        Assert.That(e.Coins, Is.EqualTo(balance.IcePrice));
                        sold.Add(e.ItemId);
                    }
                }
                Assert.That(First.Count, Is.LessThanOrEqualTo(balance.RobotCapacity));
                Assert.That(Second.Count, Is.LessThanOrEqualTo(balance.RobotCapacity));
                int waiting = Bore.OutputCount + World.Bores[98].OutputCount + World.Bores[0].OutputCount;
                Assert.That(waiting + First.Count + Second.Count + World.BackpackCount + sold.Count + manualSales.Count,
                    Is.EqualTo(issued.Count), $"Lost or duplicated cargo at tick {World.Tick}");
            }
        }

        void Buy(PurchaseKind kind, int slot)
        {
            var payment = new TickInput(-1, -1, false, kind, slot);
            for (int i = 0; i < 100 && !World.Shop.Get(kind, slot).Owned; i++)
                Run(1, payment);
            Assert.That(World.Shop.Get(kind, slot).Owned, Is.True);
        }

        void Route(int slot, RelayDirection direction) =>
            Run(1, new TickInput(-1, -1, false, slot: slot, route: direction));

        [Test]
        public void PaidNeighboursDeliverTheWholeDrillYieldWithoutPlayerInput()
        {
            Create();
            Route(0, RelayDirection.Forward);
            Assert.That(First.Direction, Is.EqualTo(RelayDirection.Off));
            Buy(PurchaseKind.Robot, 0);
            Route(0, RelayDirection.Forward);
            Assert.That(First.Broken, Is.True);
            Buy(PurchaseKind.Robot, 1);
            Assert.That(Second.Broken, Is.True);
            Route(1, RelayDirection.Forward);
            Assert.That(First.Broken || Second.Broken, Is.False);
            Buy(PurchaseKind.Drill, Source);
            long before = World.Coins;

            Run(20 * balance.Hz);

            Assert.That(issued.Count, Is.EqualTo(balance.Yield));
            Assert.That(sold, Is.EqualTo(issued));
            Assert.That(World.Coins, Is.EqualTo(before + balance.Yield * balance.IcePrice));
            Assert.That(picked, Is.Empty);
        }

        [Test]
        public void DepletedSourcesSwitchAcrossSeamWithoutRetargetingInFlightIce()
        {
            Create();
            Buy(PurchaseKind.Robot, 0);
            Buy(PurchaseKind.Robot, 1);
            foreach (int index in new[] { 99, 98, 0 })
                Run(12 * balance.Hz, new TickInput(index, -1, false));

            Assert.That(World.Relays.SourceIndex, Is.EqualTo(99));
            Route(1, RelayDirection.Forward);
            Route(0, RelayDirection.Forward);
            Run(balance.Yield * balance.TransferTicks);
            Assert.That(World.Relays.SourceIndex, Is.EqualTo(98));
            Run(2 * (balance.Yield + 1) * balance.TransferTicks);

            Assert.That(World.Relays.SourceIndex, Is.Zero);
            Assert.That(sold.Count, Is.EqualTo(3 * balance.Yield));
            Assert.That(sold, Is.EqualTo(issued));
        }

        [Test]
        public void ManualPickupOfLastItemBeforeInstallationLeavesRelayReadyForActiveNeighbour()
        {
            Create();
            Run(12 * balance.Hz, new TickInput(Source, -1, false));
            for (int trip = 0; trip < 4; trip++)
            {
                Run(balance.PickupTicks * 2, new TickInput(-1, Source, false));
                Assert.That(World.BackpackCount, Is.EqualTo(2));
                Run(balance.SaleTicks * 2, new TickInput(-1, -1, true));
                Assert.That(World.BackpackCount, Is.Zero);
            }
            Assert.That(manualSales, Is.EqualTo(issued));
            Assert.That(World.Relays.SourceIndex, Is.EqualTo(98));
            Buy(PurchaseKind.Robot, 0);
            Buy(PurchaseKind.Robot, 1);
            Route(0, RelayDirection.Forward);
            Route(1, RelayDirection.Forward);
            Buy(PurchaseKind.Drill, 0);
            Assert.That(World.Relays.SourceIndex, Is.Zero);
            Run(12 * balance.Hz);
            Assert.That(sold, Is.EqualTo(issued.GetRange(balance.Yield, balance.Yield)));
        }

        [Test]
        public void ChangingBothLinksInFlightKeepsOldDestinationsThenStopsUntilCycleIsFixed()
        {
            Create();
            Buy(PurchaseKind.Robot, 0);
            Buy(PurchaseKind.Robot, 1);
            Run(12 * balance.Hz, new TickInput(Source, -1, false));
            Assert.That(Bore.OutputCount, Is.EqualTo(balance.Yield));
            Route(1, RelayDirection.Forward);
            Route(0, RelayDirection.Forward);
            Assert.That(First.Progress, Is.Zero);
            Route(0, RelayDirection.Off);
            Assert.That(First.Progress, Is.GreaterThan(0f));
            Assert.That(First.ActiveDirection, Is.EqualTo(RelayDirection.Forward));
            Run(balance.TransferTicks - 1);
            Assert.That(First.Count, Is.Zero);
            Assert.That(Second.Count, Is.EqualTo(1));
            Assert.That(Second.Moving, Is.True);
            Assert.That(First.Broken, Is.True);

            Route(0, RelayDirection.Forward);
            Route(1, RelayDirection.Back);
            Assert.That(First.Cycle && Second.Cycle, Is.True);
            Assert.That(Second.ActiveDirection, Is.EqualTo(RelayDirection.Forward));
            Run(balance.TransferTicks - 3);
            Assert.That(sold, Is.Empty);
            Run(1);
            Assert.That(sold, Is.EqualTo(new[] { issued[0] }));
            Run(3 * balance.TransferTicks);
            Assert.That(Second.Count, Is.EqualTo(1));
            Assert.That(Second.Blocked, Is.True);
            Assert.That(sold.Count, Is.EqualTo(1));

            Route(1, RelayDirection.Forward);
            Assert.That(First.Cycle || Second.Cycle, Is.False);
            Run((balance.Yield + 1) * balance.TransferTicks);
            Assert.That(sold, Is.EqualTo(issued));
        }

        [Test]
        public void FullQueuesStopDrillAndAllowManualPickupBeforeRouteResumesInFifoOrder()
        {
            Create(narrow: true);
            Buy(PurchaseKind.Robot, 0);
            Buy(PurchaseKind.Robot, 1);
            Route(0, RelayDirection.Forward);
            Buy(PurchaseKind.Drill, Source);
            Run(12 * balance.Hz);
            Assert.That(First.Count, Is.EqualTo(balance.RobotCapacity));
            Assert.That(Second.Count, Is.EqualTo(balance.RobotCapacity));
            Assert.That(First.Blocked && Second.Blocked && Bore.Blocked, Is.True);
            int depth = Bore.Depth;
            Run(balance.Hz);
            Assert.That(Bore.Depth, Is.EqualTo(depth));

            long head = issued[issued.Count - 1];
            Run(balance.PickupTicks, new TickInput(-1, Source, false));
            Assert.That(picked, Is.EqualTo(new[] { head }));
            Run(2 * balance.Hz);
            Assert.That(Bore.Depth, Is.GreaterThan(depth));
            Assert.That(Bore.Blocked, Is.True);

            Route(1, RelayDirection.Forward);
            Run(12 * balance.Hz);
            Assert.That(Bore.Complete, Is.True);
            Assert.That(World.BackpackCount, Is.EqualTo(1));
            issued.Remove(head);
            Assert.That(sold, Is.EqualTo(issued));
        }
    }
}
