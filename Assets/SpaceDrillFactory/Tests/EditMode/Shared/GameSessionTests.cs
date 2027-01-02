using System;
using System.Collections.Generic;
using NUnit.Framework;
using SpaceDrill.Core;

namespace SpaceDrill.Tests
{
    public sealed class GameSessionTests
    {
        static readonly TickInput Sell = new(-1, -1, true);
        static TickInput Mine(int bore) => new(bore, -1, false);
        static TickInput PickUp(int bore) => new(-1, bore, false);

        [Test]
        public void RingRunsClockwiseFromNorthAndClosesWithEqualSpacing()
        {
            Assert.That(BoreRing.Count, Is.EqualTo(100));
            const double spacing = 5;
            double radius = spacing / (2 * Math.Sin(Math.PI / 100));
            for (int i = 0; i < BoreRing.Count; i++)
            {
                var a = BoreRing.Position(i);
                var b = BoreRing.Position((i + 1) % BoreRing.Count);
                double dx = b.X - a.X, dz = b.Z - a.Z;
                double angle = Math.Atan2(a.X, a.Z) * 180 / Math.PI;
                Assert.That(Math.Sqrt(a.X * a.X + a.Z * a.Z), Is.EqualTo(radius).Within(1e-9));
                Assert.That(Math.Sqrt(dx * dx + dz * dz), Is.EqualTo(spacing).Within(1e-9));
                Assert.That((angle + 360) % 360, Is.EqualTo(i * 3.6).Within(1e-9));
            }
        }

        [Test]
        public void DraftFirstBoreTakesTwelveSecondsAndSellsEightDistinctItemsForFortyCoins()
        {
            var game = GameSession.Create(new Balance(20, 12000, 8, 1000, 10, 8, 3, 3, 0, 5));
            var state = game.State;
            var bore = state.Bores[0];
            var issued = new List<long>();
            var pickedUp = new List<long>();
            var sold = new List<long>();
            for (int tick = 1; tick <= 267; tick++)
            {
                var result = game.Step(tick <= 243 ? new TickInput(0, 0, false) : Sell);
                foreach (var e in result.Events)
                {
                    Assert.That(e.Tick, Is.EqualTo(tick));
                    Assert.That(e.BoreId, Is.Zero);
                    switch (e.Kind)
                    {
                        case GameEventKind.IceIssued:
                            issued.Add(e.ItemId);
                            break;
                        case GameEventKind.IcePickedUp:
                            pickedUp.Add(e.ItemId);
                            break;
                        case GameEventKind.CargoSold:
                            Assert.That(e.Coins, Is.EqualTo(5));
                            sold.Add(e.ItemId);
                            break;
                        case GameEventKind.BoreCompleted:
                            Assert.That(tick, Is.EqualTo(240));
                            break;
                    }
                }

                Assert.That(bore.Depth, Is.EqualTo(Math.Min(12000, tick * 50)));
                Assert.That(bore.Issued, Is.EqualTo(Math.Min(8, tick / 30)));
                Assert.That(state.CompletedCount, Is.EqualTo(tick >= 240 ? 1 : 0));
                Assert.That(bore.OutputCount + state.BackpackCount + sold.Count, Is.EqualTo(bore.Issued));
                Assert.That(state.Coins, Is.EqualTo(sold.Count * 5));
                if (tick == 243)
                    Assert.That(state.BackpackCount, Is.EqualTo(8));
            }

            Assert.That(issued, Is.EqualTo(new long[] { 1, 2, 3, 4, 5, 6, 7, 8 }));
            Assert.That(pickedUp, Is.EqualTo(issued));
            Assert.That(sold, Is.EqualTo(issued));
            Assert.That(state.Coins, Is.EqualTo(40));
            Assert.That(game.Step(Sell).Events, Is.Empty);
            Assert.That(state.Coins, Is.EqualTo(40));
        }

        [Test]
        public void InterruptedWorkKeepsFractionAndThresholdsOnItsOwnBore()
        {
            var game = GameSession.Create(new Balance(3, 4, 2, 2, 2, 1, 1, 1, 0, 5));
            var bore = game.State.Bores[99];
            game.Step(Mine(99));
            game.Step(Mine(99));
            Assert.That(bore.Depth, Is.EqualTo(1));
            game.Step(Mine(0));
            for (int i = 0; i < 50; i++)
                game.Step(default);
            Assert.That(game.State.Bores[0].Depth, Is.Zero);
            Assert.That(bore.Issued, Is.Zero);

            var first = game.Step(Mine(99));
            Assert.That(bore.Depth, Is.EqualTo(2));
            Assert.That(first.Events[0].Kind, Is.EqualTo(GameEventKind.IceIssued));
            game.Step(default);
            game.Step(Mine(99));
            Assert.That(bore.Issued, Is.EqualTo(1));
            Assert.That(first.Events[0].BoreId, Is.EqualTo(99));
        }

        [Test]
        public void BatchWaitsForAllSlotsAndPickupFreesSpaceBeforeMining()
        {
            var game = GameSession.Create(new Balance(1, 9, 6, 3, 3, 1, 1, 1, 0, 5));
            var bore = game.State.Bores[2];
            var both = new TickInput(2, 2, false);

            Assert.That(game.Step(both).Events.Count, Is.EqualTo(2));
            Assert.That(game.Step(Mine(2)).Events, Is.Empty);
            Assert.That(bore.Blocked, Is.True);
            Assert.That(bore.Depth, Is.EqualTo(3));
            Assert.That(bore.Issued, Is.EqualTo(2));
            Assert.That(bore.OutputCount, Is.EqualTo(2));

            var resumed = game.Step(both);
            Assert.That(resumed.Events[0].Kind, Is.EqualTo(GameEventKind.IcePickedUp));
            Assert.That(bore.Depth, Is.EqualTo(6));
            Assert.That(bore.OutputCount, Is.EqualTo(3));
            Assert.That(game.State.BackpackCount, Is.EqualTo(1));
            Assert.That(game.Step(both).Events, Is.Empty);
            game.Step(Sell);
            game.Step(both);
            Assert.That(bore.Depth, Is.EqualTo(6));
            game.Step(Sell);
            game.Step(both);
            Assert.That(bore.Complete, Is.True);
            Assert.That(bore.Blocked, Is.False);
            Assert.That(bore.Issued, Is.EqualTo(6));
            Assert.That(bore.OutputCount, Is.EqualTo(3));
        }

        [Test]
        public void PickupAndSaleRequireUninterruptedContactWithTheSameItem()
        {
            var game = GameSession.Create(new Balance(1, 1, 1, 1, 1, 1, 2, 2, 7, 5));
            game.Step(Mine(3));
            game.Step(Mine(4));
            game.Step(PickUp(3));
            Assert.That(game.Step(PickUp(4)).Events, Is.Empty);
            var pickup = game.Step(PickUp(4));
            Assert.That(pickup.Events[0].ItemId, Is.EqualTo(2));
            Assert.That(game.State.Bores[3].OutputCount, Is.EqualTo(1));
            Assert.That(game.State.Bores[4].OutputCount, Is.Zero);
            game.Step(Sell);
            game.Step(default);
            Assert.That(game.Step(Sell).Events, Is.Empty);
            var sale = game.Step(Sell);
            Assert.That(sale.Events[0].ItemId, Is.EqualTo(2));
            Assert.That(game.State.Coins, Is.EqualTo(12));
            Assert.That(game.State.CompletedCount, Is.EqualTo(2));
        }

        [Test]
        public void PickupAndSaleRejectStaleItemsAndKeepCargoWhenCapacityIsExceeded()
        {
            var game = GameSession.Create(new Balance(1, 1, 2, 1, 2, 1, 1, 1, 0, 5));
            var state = game.State;
            var output = state.Bores[0].Output;
            var issued = game.Step(Mine(0)).Events;
            var first = output.Head;
            Assert.That(first.Owner, Is.SameAs(output));
            Assert.That(first.Kind, Is.EqualTo(ItemKind.Ice));
            Assert.That(issued[0].Kind, Is.EqualTo(GameEventKind.IceIssued));
            Assert.That(issued[0].ItemId, Is.EqualTo(first.Id));
            Assert.That(issued[0].ItemKind, Is.EqualTo(first.Kind));
            Assert.That(issued[2].Kind, Is.EqualTo(GameEventKind.BoreCompleted));
            Assert.That(issued[2].ItemId, Is.Zero);
            Assert.That(issued[2].ItemKind, Is.Null);

            var pickup = game.Step(PickUp(0)).Events[0];
            Assert.That(pickup.Kind, Is.EqualTo(GameEventKind.IcePickedUp));
            Assert.That(pickup.ItemId, Is.EqualTo(first.Id));
            Assert.That(pickup.ItemKind, Is.EqualTo(first.Kind));
            Assert.That(first.Owner, Is.SameAs(state.Backpack));
            var second = output.Head;

            Assert.That(state.TryPickUp(0, first), Is.False);
            Assert.That(state.TrySell(first, output, out _), Is.False);
            Assert.That(game.Step(PickUp(0)).Events, Is.Empty);
            Assert.That(second.Owner, Is.SameAs(output));
            Assert.That(output.Head, Is.SameAs(second));
            Assert.That(state.Backpack.Head, Is.SameAs(first));

            state.Coins = long.MaxValue - 4;
            Assert.That(game.Step(Sell).Events, Is.Empty);
            Assert.That(state.Coins, Is.EqualTo(long.MaxValue - 4));
            Assert.That(state.Backpack.Head, Is.SameAs(first));
            Assert.That(first.Owner, Is.SameAs(state.Backpack));

            state.Coins = 0;
            var sale = game.Step(Sell).Events[0];
            Assert.That(sale.Kind, Is.EqualTo(GameEventKind.CargoSold));
            Assert.That(sale.ItemId, Is.EqualTo(first.Id));
            Assert.That(sale.ItemKind, Is.EqualTo(first.Kind));
            Assert.That(sale.Coins, Is.EqualTo(5));
            Assert.That(first.Owner, Is.Null);
            Assert.That(game.Step(PickUp(0)).Events[0].ItemId, Is.EqualTo(second.Id));
            Assert.That(state.TrySell(first, state.Backpack, out _), Is.False);
            Assert.That(state.Coins, Is.EqualTo(5));
            Assert.That(state.Backpack.Head, Is.SameAs(second));
            Assert.That(game.Step(Sell).Events[0].ItemId, Is.EqualTo(second.Id));
            Assert.That(game.Step(Sell).Events, Is.Empty);
            Assert.That(state.Coins, Is.EqualTo(10));
        }

        [Test]
        public void AllHundredCompletionsAreUniqueAndLargeProductsUseWideArithmetic()
        {
            var game = GameSession.Create(new Balance(1, int.MaxValue, 3, int.MaxValue, 3, 1, 1, 1, 1, int.MaxValue));
            var state = game.State;
            Assert.That(state.Bores.Count, Is.EqualTo(100));
            for (int i = 99; i >= 0; i--)
            {
                var bore = state.Bores[i];
                Assert.That(bore.LayerId, Is.EqualTo(1));
                Assert.That(bore.BoreId, Is.EqualTo(i));
                Assert.That(bore.Complete, Is.False);
                var events = game.Step(Mine(i)).Events;
                Assert.That(events.Count, Is.EqualTo(4));
                Assert.That(events[3].Kind, Is.EqualTo(GameEventKind.BoreCompleted));
                Assert.That(game.Step(Mine(i)).Events, Is.Empty);
                Assert.That(state.CompletedCount, Is.EqualTo(100 - i));
            }

            game.Step(PickUp(0));
            game.Step(Sell);
            Assert.That(state.Coins, Is.EqualTo((long)int.MaxValue + 1));
            Assert.That(state.CompletedCount, Is.EqualTo(100));
        }
    }
}
