using NUnit.Framework;
using SpaceDrill.Core;
using UnityEditor;
using UnityEngine;
using static SpaceDrill.Core.GameEventKind;

namespace SpaceDrill.Tests
{
    public sealed class FactoryEventTests
    {
        const int Source = RelayNetwork.SourceBore;
        Balance balance;
        GameSession game;

        void Start(int coins, int rate = 10)
        {
            string profile = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/SpaceDrillFactory/Config/Balance.csv").text;
            balance = Balance.Parse(profile.Replace(",wallet.initial,0,", $",wallet.initial,{coins},")
                .Replace(",payment.rate,10,", $",payment.rate,{rate},"));
            game = GameSession.Create(balance);
        }

        void Quiet(int ticks, TickInput input = default)
        {
            for (int i = 0; i < ticks; i++)
                Assert.That(game.Step(input).Events, Is.Empty, $"Unexpected event at tick {game.State.Tick}");
        }

        GameEvent Single(TickInput input, GameEventKind kind, long coins = 0, int relay = -1,
            ItemKind? itemKind = null)
        {
            var events = game.Step(input).Events;
            Assert.That(events.Count, Is.EqualTo(1));
            var change = events[0];
            Assert.That(change.Kind, Is.EqualTo(kind));
            Assert.That(change.Coins, Is.EqualTo(coins));
            Assert.That(change.Tick, Is.EqualTo(game.State.Tick));
            Assert.That(change.RelayIndex, Is.EqualTo(relay));
            Assert.That(change.ItemKind, Is.EqualTo(itemKind));
            if (!itemKind.HasValue)
                Assert.That(change.ItemId, Is.Zero);
            return change;
        }

        long MineOne()
        {
            var mine = new TickInput(Source, -1, false);
            Quiet(29, mine);
            return Single(mine, IceIssued, itemKind: ItemKind.Ice).ItemId;
        }

        [Test]
        public void OnlyPartialDebitsTickAndOnlyAValidSaleRefunds()
        {
            Start(18);
            var buy = new TickInput(-1, -1, false, PurchaseKind.Drill, Source);
            for (int i = 0; i < 17; i++)
            {
                Quiet(1, buy);
                Single(buy, PaymentTick, 1);
            }
            Quiet(3);
            Quiet(1, buy);
            Assert.That(Single(buy, PurchaseComplete, 1).BoreId, Is.EqualTo(Source));
            Quiet(2, buy);

            long id = game.State.Shop.Get(PurchaseKind.Drill, Source).Id;
            Quiet(1, new TickInput(-1, -1, false, slot: Source, sellId: id + 1));
            var sell = new TickInput(-1, -1, false, slot: Source, sellId: id);
            Assert.That(Single(sell, DrillRefund, 16).BoreId, Is.EqualTo(Source));
            Quiet(2, sell);
            Assert.That(game.State.Coins, Is.EqualTo(16));
        }

        [Test]
        public void SaleAndUpgradeInOneTickReportTheirSeparateAmounts()
        {
            Start(0, 1000);
            long id = MineOne();
            var pick = new TickInput(-1, Source, false);
            Quiet(balance.PickupTicks - 1, pick);
            Assert.That(Single(pick, IcePickedUp, itemKind: ItemKind.Ice).ItemId, Is.EqualTo(id));
            var buy = new TickInput(-1, -1, true, PurchaseKind.Backpack);
            Quiet(balance.SaleTicks - 1, buy);
            var events = game.Step(buy).Events;
            Assert.That(events.Count, Is.EqualTo(2));
            Assert.That(events[0].Kind, Is.EqualTo(CargoSold));
            Assert.That(events[0].ItemId, Is.EqualTo(id));
            Assert.That(events[0].ItemKind, Is.EqualTo(ItemKind.Ice));
            Assert.That(events[0].Coins, Is.EqualTo(balance.IcePrice));
            Assert.That(events[1].Kind, Is.EqualTo(PurchaseComplete));
            Assert.That(events[1].ItemId, Is.Zero);
            Assert.That(events[1].ItemKind, Is.Null);
            Assert.That(events[1].Coins, Is.EqualTo(4));
            Assert.That(events[1].RelayIndex, Is.EqualTo(-1));
            Quiet(2, buy);
            Assert.That(game.State.BackpackCount, Is.Zero);
            Assert.That(game.State.Coins, Is.EqualTo(balance.IcePrice - 4));
            var next = new TickInput(-1, -1, true, PurchaseKind.Backpack, 1);
            Single(next, PaymentTick, 1);
            Quiet(3, next);
        }

        [Test]
        public void QueuedCargoSignalsEachRobotOnceEvenIfReroutedInFlight()
        {
            Start(18, 1000);
            long id = MineOne();
            Single(new TickInput(-1, -1, false, PurchaseKind.Robot), PurchaseComplete, 8);
            var forward = new TickInput(-1, -1, false, route: RelayDirection.Forward);
            Cargo(forward, CargoReceive, 0);
            Quiet(3, forward); // No destination yet.

            var buy = new TickInput(-1, -1, false, PurchaseKind.Robot, 1);
            var events = game.Step(buy).Events;
            Assert.That(events.Count, Is.EqualTo(2));
            Assert.That(events[0].Kind, Is.EqualTo(PurchaseComplete));
            Assert.That(events[0].ItemId, Is.Zero);
            Assert.That(events[0].ItemKind, Is.Null);
            Assert.That(events[0].RelayIndex, Is.EqualTo(-1));
            Assert.That(events[1].Kind, Is.EqualTo(CargoRelease));
            Assert.That(events[1].ItemKind, Is.EqualTo(ItemKind.Ice));
            Assert.That(events[1].RelayIndex, Is.Zero);
            Assert.That(events[1].ItemId, Is.EqualTo(id));
            Quiet(balance.TransferTicks - 1, new TickInput(-1, -1, false, route: RelayDirection.Off));
            Cargo(default, CargoReceive, 1);
            Quiet(3);
            Cargo(new TickInput(-1, -1, false, slot: 1, route: RelayDirection.Forward), CargoRelease, 1);
            Quiet(balance.TransferTicks - 1, new TickInput(-1, -1, false, slot: 1, route: RelayDirection.Back));
            long beforeSale = game.State.Coins;
            Assert.That(Single(default, RelaySold, balance.IcePrice, itemKind: ItemKind.Ice).ItemId, Is.EqualTo(id));
            Quiet(balance.TransferTicks);
            Assert.That(game.State.Coins, Is.EqualTo(beforeSale + balance.IcePrice));

            void Cargo(TickInput input, GameEventKind kind, int relay)
            {
                var change = Single(input, kind, relay: relay, itemKind: ItemKind.Ice);
                Assert.That(change.ItemId, Is.EqualTo(id));
                Assert.That(change.BoreId, Is.EqualTo(Source));
            }
        }
    }
}
