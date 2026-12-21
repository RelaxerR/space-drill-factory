using System;
using NUnit.Framework;
using SpaceDrill.Core;
using UnityEditor;
using UnityEngine;
using static SpaceDrill.Core.PurchaseKind;

namespace SpaceDrill.Tests
{
    public sealed class ShopTests
    {
        static string Profile(int coins) =>
            AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/SpaceDrillFactory/Config/Balance.csv").text
                .Replace(",wallet.initial,0,", $",wallet.initial,{coins},");

        static GameSession Start(int coins) => GameSession.Create(Balance.Parse(Profile(coins)));

        static void Run(GameSession game, int ticks, TickInput input = default)
        {
            for (int i = 0; i < ticks; i++) game.Step(input);
        }

        static Offer Pay(GameSession game, PurchaseKind kind, int slot, int ticks)
        {
            Run(game, ticks, new TickInput(-1, -1, false, kind, slot));
            return game.State.Shop.Get(kind, slot);
        }

        static void Sell(GameSession game, int bore, long id) =>
            game.Step(new TickInput(-1, -1, false, None, bore, id));

        [Test]
        public void StoppingPaymentWithCoinsLeftRestoresMiningAndKeepsTheReservation()
        {
            var game = Start(10);
            var shop = game.State.Shop;
            var bore = game.State.Bores[0];
            Run(game, 2, new TickInput(0, -1, false, Drill, 0));
            Assert.That(bore.Depth, Is.Zero);
            Assert.That(shop.Get(Drill, 0).Paid, Is.EqualTo(1));
            Assert.That(game.State.Coins, Is.EqualTo(9));

            Run(game, 240, new TickInput(0, -1, false));
            Assert.That(bore.Complete, Is.True);
            Assert.That(bore.Issued, Is.EqualTo(8));
            Assert.That(game.State.Coins, Is.EqualTo(9));
            Assert.That(shop.Get(Drill, 0).Paid, Is.EqualTo(1));
            Assert.That(shop.Get(Drill, 1).Price, Is.EqualTo(22));
            var moved = Pay(game, Drill, 1, 2);
            Assert.That(moved.Price, Is.EqualTo(18));
            Assert.That(moved.Paid, Is.EqualTo(2));
            Assert.That(shop.Get(Drill, 0).Paid, Is.Zero);
        }

        [Test]
        public void EmptyWalletAndTimeAwayPreservePaidCoinsWithoutBankingFuturePayments()
        {
            var game = Start(3);
            var shop = game.State.Shop;
            var partial = Pay(game, Drill, 0, 101);
            Assert.That(partial.Paid, Is.EqualTo(3));
            Assert.That(partial.Id, Is.Zero);
            Assert.That(shop.Refund(0), Is.Zero);
            Assert.That(game.State.Coins, Is.Zero);

            Run(game, 30, new TickInput(1, -1, false));
            Run(game, 3, new TickInput(-1, 1, false));
            Run(game, 3, new TickInput(-1, -1, true));
            Assert.That(game.State.Coins, Is.EqualTo(5));
            Assert.That(Pay(game, Drill, 0, 1).Paid, Is.EqualTo(3));
            Assert.That(Pay(game, Drill, 0, 1).Paid, Is.EqualTo(4));
            Assert.That(game.State.Coins, Is.EqualTo(4));
        }

        [Test]
        public void FinishingByHandWithNoMoneyAllowsMovingTheReservationToAnEmptyPad()
        {
            var game = Start(15);
            var shop = game.State.Shop;
            Assert.That(Pay(game, Drill, 3, 27).Paid, Is.EqualTo(13));
            Assert.That(Pay(game, Drill, 4, 4).Paid, Is.EqualTo(2));
            Assert.That(game.State.Coins, Is.Zero);
            Run(game, 240, new TickInput(3, -1, false));
            Assert.That(game.State.Bores[3].Complete, Is.True);
            Assert.That(shop.StrandedDrill(game.State), Is.EqualTo(3));

            Run(game, 3, new TickInput(-1, 3, false));
            Run(game, 3, new TickInput(-1, -1, true));
            Assert.That(Pay(game, Drill, 3, 2).Paid, Is.EqualTo(13));
            Assert.That(Pay(game, Drill, 4, 1).Paid, Is.EqualTo(2));
            Assert.That(shop.StrandedDrill(game.State), Is.EqualTo(3));
            Assert.That(shop.Get(Drill, 5).Paid, Is.Zero);

            var moved = Pay(game, Drill, 5, 1);
            Assert.That(moved.Price, Is.EqualTo(18));
            Assert.That(moved.Paid, Is.EqualTo(14));
            Assert.That(shop.Get(Drill, 3).Paid, Is.Zero);
            Assert.That(shop.StrandedDrill(game.State), Is.EqualTo(-1));
            Assert.That(Pay(game, Drill, 5, 8).Owned, Is.True);
            Assert.That(shop.Get(Drill, 6).Price, Is.EqualTo(26));
            Assert.That(game.State.Coins, Is.Zero);
        }

        [Test]
        public void OnlyFirstCoinReservesAnOrdinalAndSaleLeavesOtherQuotesLocked()
        {
            var game = Start(100);
            var shop = game.State.Shop;
            Assert.That(Pay(game, Drill, 99, 1).Paid, Is.Zero);
            Assert.That(Pay(game, Drill, 1, 2).Price, Is.EqualTo(18));
            Assert.That(shop.Get(Drill, 99).Price, Is.EqualTo(22));
            var second = Pay(game, Drill, 99, 1);
            Assert.That(second.Paid, Is.EqualTo(1));
            Assert.That(second.Price, Is.EqualTo(22));
            Assert.That(shop.Get(Drill, 2).Price, Is.EqualTo(26));

            var first = Pay(game, Drill, 1, 34);
            Assert.That(first.Id, Is.Positive);
            Assert.That(shop.Get(Drill, 2).Price, Is.EqualTo(26));
            Assert.That(shop.Refund(1), Is.EqualTo(16));
            Sell(game, 1, first.Id);
            Assert.That(shop.Get(Drill, 2).Price, Is.EqualTo(22));
            Assert.That(shop.Get(Drill, 99).Paid, Is.EqualTo(1));
            second = Pay(game, Drill, 99, 42);
            Assert.That(second.Paid, Is.EqualTo(22));
            Assert.That(shop.Refund(99), Is.EqualTo(19));
            Assert.That(Pay(game, Drill, 99, 20).Id, Is.EqualTo(second.Id));
            Assert.That(game.State.Coins, Is.EqualTo(100 - 18 + 16 - 22));
        }

        [Test]
        public void DraftDrillAndTwoRobotsLeaveFourCoinsAndFilterHasItsOwnPrices()
        {
            var game = Start(40);
            var shop = game.State.Shop;
            var drill = Pay(game, Drill, 0, 36);
            var robot = Pay(game, Robot, 0, 16);
            var other = Pay(game, Robot, 1, 20);
            Assert.That(new[] { drill.Id, robot.Id, other.Id }, Is.Unique);
            Assert.That(new[] { drill.Id, robot.Id, other.Id }, Is.All.Positive);
            Assert.That(robot.Price, Is.EqualTo(8));
            Assert.That(other.Price, Is.EqualTo(10));
            Assert.That(game.State.Coins, Is.EqualTo(4));
            Assert.That(Pay(game, Filter, 0, 2).Price, Is.EqualTo(26));
            Assert.That(shop.Get(Filter, 1).Price, Is.EqualTo(33));
            Assert.That(shop.Get(Drill, 1).Price, Is.EqualTo(22));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SaleReleasesSlotOnceWithoutChangingBoreOrSellingAReplacement(bool complete)
        {
            var game = Start(80);
            var shop = game.State.Shop;
            var first = Pay(game, Drill, 0, 36);
            Run(game, complete ? 160 : 30);
            var bore = game.State.Bores[0];
            Assert.That(bore.Complete, Is.EqualTo(complete));
            Assert.That(bore.OutputCount, Is.Positive);
            var before = (bore.Depth, bore.Issued, bore.OutputCount);
            Sell(game, 0, first.Id);
            Sell(game, 0, first.Id);
            Assert.That((bore.Depth, bore.Issued, bore.OutputCount), Is.EqualTo(before));
            Assert.That(shop.Refund(0), Is.Zero);
            Assert.That(shop.Get(Drill, 0).Owned, Is.False);
            Assert.That(shop.Get(Drill, 1).Price, Is.EqualTo(18));
            Assert.That(game.State.Coins, Is.EqualTo(78));

            var next = Pay(game, Drill, 0, 36);
            Assert.That(next.Owned, Is.EqualTo(!complete));
            Assert.That(next.Id, Is.Not.EqualTo(first.Id));
            Sell(game, 0, first.Id);
            Assert.That(shop.Get(Drill, 0).Id, Is.EqualTo(next.Id));
            Assert.That(game.State.Coins, Is.EqualTo(complete ? 78 : 60));
        }

        [Test]
        public void SingleUpgradeSurvivesSellingLastDrillAndDoesNotChangePricesOrRefunds()
        {
            var game = Start(100);
            var shop = game.State.Shop;
            var drill = Pay(game, Drill, 0, 36);
            Assert.That(game.State.Bores[0].Depth, Is.EqualTo(75));
            Assert.That(Pay(game, DrillSpeed, 0, 83).Owned, Is.False);
            Assert.That(shop.Upgraded, Is.False);
            int before = game.State.Bores[0].Depth;
            Assert.That(before, Is.EqualTo(84 * 75));
            Assert.That(Pay(game, DrillSpeed, 0, 20).Owned, Is.True);
            Assert.That(game.State.Bores[0].Depth - before, Is.EqualTo(2250));
            Assert.That(shop.Get(Drill, 1).Price, Is.EqualTo(22));
            Assert.That(shop.Refund(0), Is.EqualTo(16));
            Sell(game, 0, drill.Id);
            Assert.That(shop.Upgraded, Is.True);
            Assert.That(shop.Get(Drill, 1).Price, Is.EqualTo(18));
            Assert.That(game.State.Coins, Is.EqualTo(56));
            Pay(game, Drill, 1, 36);
            Run(game, 19);
            Assert.That(game.State.Bores[1].Depth, Is.EqualTo(2250));
            Assert.That(game.State.Bores[0].Depth, Is.EqualTo(before + 2250));
        }

        [Test]
        public void BackpackLevelsRequireSeparateOrderedPurchasesAndKeepCarriedIce()
        {
            var game = Start(60);
            var world = game.State;
            var shop = world.Shop;
            var pickup = new TickInput(-1, 1, false);
            Run(game, 120, new TickInput(1, -1, false));
            Run(game, 12, pickup);
            Assert.That(world.BackpackCapacity, Is.EqualTo(2));
            Assert.That(world.BackpackCount, Is.EqualTo(2));
            Assert.That(Pay(game, Backpack, 1, 32).Paid, Is.Zero);

            var partial = Pay(game, Backpack, 0, 4);
            Assert.That(partial.Price, Is.EqualTo(4));
            Assert.That(partial.Paid, Is.EqualTo(2));
            Run(game, 6, pickup);
            Assert.That(shop.BackpackLevel, Is.Zero);
            Assert.That(world.BackpackCapacity, Is.EqualTo(2));
            Assert.That(world.BackpackCount, Is.EqualTo(2));
            Assert.That(shop.Get(Backpack, 0).Paid, Is.EqualTo(2));

            var first = Pay(game, Backpack, 0, 4);
            Assert.That(first.Owned, Is.True);
            Assert.That(world.BackpackCount, Is.EqualTo(2));
            Assert.That(world.BackpackCapacity, Is.EqualTo(4));
            Assert.That(Pay(game, Backpack, 0, 64).Id, Is.EqualTo(first.Id));
            Assert.That(shop.BackpackLevel, Is.EqualTo(1));
            Assert.That(shop.Get(Backpack, 1).Paid, Is.Zero);
            Assert.That(world.Coins, Is.EqualTo(56));
            Run(game, 6, pickup);
            Assert.That(world.BackpackCount, Is.EqualTo(4));

            Assert.That(Pay(game, Backpack, 2, 64).Paid, Is.Zero);
            Assert.That(Pay(game, Backpack, 1, 32).Paid, Is.EqualTo(16));
            Assert.That(world.BackpackCapacity, Is.EqualTo(8));
            Assert.That(Pay(game, Backpack, 2, 80).Paid, Is.EqualTo(32));
            Assert.That(world.BackpackCapacity, Is.EqualTo(10));
            Assert.That(shop.BackpackLevel, Is.EqualTo(3));
            Assert.That(world.BackpackCount, Is.EqualTo(4));
            Assert.That(world.Coins, Is.EqualTo(8));
        }

        [Test]
        public void BackpackUpgradeDoesNotExpandOrEmptyAFullRobotBuffer()
        {
            var game = Start(12);
            int source = RelayNetwork.SourceBore;
            Run(game, 240, new TickInput(source, -1, false));
            Pay(game, Robot, 0, 16);
            Run(game, 5, new TickInput(-1, -1, false, route: RelayDirection.Forward));
            var robot = game.State.Relays.Get(0);
            Assert.That(robot.Count, Is.EqualTo(3));
            Assert.That(Pay(game, Backpack, 0, 8).Owned, Is.True);
            Assert.That(game.State.BackpackCapacity, Is.EqualTo(4));
            Assert.That(robot.Count, Is.EqualTo(3));
            Assert.That(game.State.Bores[source].OutputCount, Is.EqualTo(5));
        }

        [Test]
        public void FastPaymentIsCappedByPriceAndWallet()
        {
            var csv = Profile(23).Replace(",payment.rate,10,", ",payment.rate,2147483647,");
            var game = GameSession.Create(Balance.Parse(csv));
            Assert.That(Pay(game, Drill, 0, 1).Paid, Is.EqualTo(18));
            Assert.That(Pay(game, Drill, 1, 1).Paid, Is.EqualTo(5));
            Assert.That(game.State.Coins, Is.Zero);
        }

        [Test]
        public void EveryBoreCanReserveWithoutIndexingPastLastPrice()
        {
            var game = Start(150);
            for (int i = 0; i < BoreRing.Count; i++)
                Assert.That(Pay(game, Drill, i, 2).Paid, Is.EqualTo(1));

            var shop = game.State.Shop;
            Assert.That(shop.Get(Drill, 99).Price, Is.EqualTo(1242269618));
            var first = Pay(game, Drill, 0, 34);
            Sell(game, 0, first.Id);
            Assert.That(shop.Get(Drill, 0).Price, Is.EqualTo(shop.Get(Drill, 99).Price));
            Assert.That(game.State.Coins, Is.EqualTo(49));
        }

        [Test]
        public void PricesRejectOverflowAndRoundTinyPositiveGrowthUp()
        {
            var csv = Profile(18);
            var tiny = csv.Replace(",drill.growth,1.2,", ",drill.growth,1.0000000000000000000000000001,");
            var game = GameSession.Create(Balance.Parse(tiny));
            Pay(game, Drill, 0, 2);
            Assert.That(game.State.Shop.Get(Drill, 1).Price, Is.EqualTo(19));
            var huge = csv.Replace(",drill.growth,1.2,", ",drill.growth,2,");
            Assert.Throws<OverflowException>(() => GameSession.Create(Balance.Parse(huge)));
        }
    }
}
