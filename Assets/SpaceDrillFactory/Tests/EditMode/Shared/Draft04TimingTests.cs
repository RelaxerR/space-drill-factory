using System;
using System.Linq;
using NUnit.Framework;
using SpaceDrill.Core;
using UnityEditor;
using UnityEngine;

namespace SpaceDrill.Tests
{
    public sealed class Draft04TimingTests
    {
        const string CandidatePath = "Assets/SpaceDrillFactory/Config/BalanceDraft04.csv";
        const int NormalBore = 99;
        static readonly TickInput Sell = new(-1, -1, true);
        static readonly TickInput Mine = new(NormalBore, -1, false);
        static readonly TickInput PickUp = new(-1, NormalBore, false);

        static string Csv => AssetDatabase.LoadAssetAtPath<TextAsset>(CandidatePath).text;
        static TickInput Buy(PurchaseKind kind, int slot) => new(-1, -1, false, kind, slot);

        static GameSession Start(int coins) => GameSession.Create(Balance.Parse(
            Csv.Replace(",wallet.initial,0,", $",wallet.initial,{coins},")));

        static void Play(GameSession game, TickInput input, int ticks)
        {
            for (int i = 0; i < ticks; i++)
                game.Step(input);
        }

        static void FillBackpack(GameSession game, int count)
        {
            for (int i = 0; i < count; i++)
            {
                Play(game, Mine, 30);
                Play(game, PickUp, 3);
            }
            Assert.That(game.State.BackpackCount, Is.EqualTo(count));
        }

        [TestCase(1, 0)]
        [TestCase(2, 0)]
        [TestCase(4, 1)]
        [TestCase(8, 2)]
        [TestCase(10, 3)]
        public void ABackpackBatchSellsInTwelveActiveTicks(int count, int upgrades)
        {
            var game = Start(100);
            for (int i = 0; i < upgrades; i++)
                Play(game, Buy(PurchaseKind.Backpack, i), 24);
            FillBackpack(game, count);
            long before = game.State.Coins;
            long nextId = 1;

            for (int tick = 1; tick <= 12; tick++)
            {
                var sold = game.Step(Sell).Events;
                Assert.That(sold.Count, Is.EqualTo(tick * count / 12 - (tick - 1) * count / 12));
                foreach (var change in sold)
                {
                    Assert.That(change.Kind, Is.EqualTo(GameEventKind.CargoSold));
                    Assert.That(change.ItemId, Is.EqualTo(nextId++));
                    Assert.That(change.Coins, Is.EqualTo(5));
                }
                Assert.That(game.State.Coins - before, Is.EqualTo(5 * (tick * count / 12)));
            }
            Assert.That(game.State.BackpackCount, Is.Zero);
            Assert.That(game.Step(Sell).Events, Is.Empty);
        }

        [Test]
        public void AResumedBatchKeepsItsTimingAndLeavesNewItemsForTheNextBatch()
        {
            var game = Start(0);
            FillBackpack(game, 2);
            Play(game, Sell, 5);
            Assert.That(game.Step(Sell).Events.Single().ItemId, Is.EqualTo(1));
            Play(game, Mine, 30);
            Play(game, PickUp, 3);
            Assert.That(game.State.BackpackCount, Is.EqualTo(2));
            Play(game, Sell, 5);
            Assert.That(game.State.Coins, Is.EqualTo(5));
            Assert.That(game.Step(Sell).Events.Single().ItemId, Is.EqualTo(2));
            Play(game, Sell, 11);
            Assert.That(game.State.BackpackCount, Is.EqualTo(1));
            Assert.That(game.Step(Sell).Events.Single().ItemId, Is.EqualTo(3));
            Assert.That(game.Step(Sell).Events, Is.Empty);
            Assert.That(game.State.Coins, Is.EqualTo(15));
        }

        [Test]
        public void OverflowPausesBatchAndRetriesTheSameHeadAfterWalletSpaceIsRestored()
        {
            var profile = Balance.Parse(Csv);
            var game = GameSession.Create(profile);
            var state = game.State;
            int price = profile.IcePrice;
            FillBackpack(game, 2);
            var items = state.Backpack.Items.ToArray();
            state.Coins = long.MaxValue - 2L * price + 1;

            Play(game, Sell, 5);
            var firstSale = game.Step(Sell).Events.Single();
            Assert.That(firstSale.Kind, Is.EqualTo(GameEventKind.CargoSold));
            Assert.That(firstSale.ItemId, Is.EqualTo(items[0].Id));
            Assert.That(firstSale.ItemKind, Is.EqualTo(ItemKind.Ice));
            Assert.That(firstSale.Coins, Is.EqualTo(price));
            Assert.That(items[0].Owner, Is.Null);
            Play(game, Sell, 5);

            long blockedBalance = long.MaxValue - price + 1;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                Assert.That(game.Step(Sell).Events, Is.Empty);
                Assert.That(state.Coins, Is.EqualTo(blockedBalance));
                Assert.That(state.Backpack.Items, Is.EqualTo(new[] { items[1] }));
                Assert.That(items[1].Owner, Is.SameAs(state.Backpack));
            }

            // Six ticks towards the four-coin upgrade debit exactly one coin.
            Play(game, Buy(PurchaseKind.Backpack, 0), 6);
            Assert.That(state.Coins, Is.EqualTo(blockedBalance - 1));
            var resumed = game.Step(Sell).Events.Single();
            Assert.That(resumed.Kind, Is.EqualTo(GameEventKind.CargoSold));
            Assert.That(resumed.ItemId, Is.EqualTo(items[1].Id));
            Assert.That(resumed.ItemKind, Is.EqualTo(firstSale.ItemKind));
            Assert.That(resumed.Coins, Is.EqualTo(price));
            Assert.That(items[1].Owner, Is.Null);
            Assert.That(state.BackpackCount, Is.Zero);
            Assert.That(game.Step(Sell).Events, Is.Empty);
            Assert.That(state.Coins, Is.EqualTo(long.MaxValue));
        }

        [TestCase(PurchaseKind.Backpack, 4)]
        [TestCase(PurchaseKind.Drill, 18)]
        [TestCase(PurchaseKind.DrillSpeed, 42)]
        public void ACompletePaymentTakesTwentyFourActiveTicks(PurchaseKind kind, int price)
        {
            var game = Start(price + 1);
            var input = Buy(kind, 0);
            for (int tick = 1; tick <= 24; tick++)
            {
                var result = game.Step(input);
                int paid = tick * price / 24;
                int amount = paid - (tick - 1) * price / 24;
                Assert.That(game.State.Shop.Get(kind, 0).Paid, Is.EqualTo(paid));
                Assert.That(game.State.Coins, Is.EqualTo(price + 1 - paid));
                Assert.That(game.State.Shop.Get(kind, 0).Owned, Is.EqualTo(tick == 24));
                if (amount == 0)
                {
                    Assert.That(result.Events, Is.Empty);
                    continue;
                }
                var change = result.Events.Single();
                Assert.That(change.Coins, Is.EqualTo(amount));
                Assert.That(change.Kind, Is.EqualTo(tick == 24 ? GameEventKind.PurchaseComplete : GameEventKind.PaymentTick));
            }
            Assert.That(game.Step(input).Events, Is.Empty);
        }

        [Test]
        public void LeavingAnOfferFreezesTheIntervalWhileAnEmptyWalletRestartsTheRemainder()
        {
            var input = Buy(PurchaseKind.Drill, 0);
            var leaving = Start(18);
            Play(leaving, input, 12);
            Play(leaving, default, 100);
            Assert.That(leaving.State.Shop.Get(PurchaseKind.Drill, 0).Paid, Is.EqualTo(9));
            Play(leaving, input, 11);
            Assert.That(leaving.State.Shop.Get(PurchaseKind.Drill, 0).Paid, Is.EqualTo(17));
            Assert.That(leaving.Step(input).Events.Single().Kind, Is.EqualTo(GameEventKind.PurchaseComplete));

            var empty = Start(10);
            FillBackpack(empty, 2);
            Play(empty, input, 14);
            Assert.That(empty.State.Coins, Is.Zero);
            Assert.That(empty.State.Shop.Get(PurchaseKind.Drill, 0).Paid, Is.EqualTo(10));
            Play(empty, input, 100);
            Play(empty, Sell, 12);
            Play(empty, input, 23);
            Assert.That(empty.State.Shop.Get(PurchaseKind.Drill, 0).Paid, Is.EqualTo(17));
            Assert.That(empty.Step(input).Events.Single().Kind, Is.EqualTo(GameEventKind.PurchaseComplete));
            Assert.That(empty.State.Coins, Is.EqualTo(2));
        }

        [TestCase(false, 22)]
        [TestCase(true, 18)]
        public void AChangedUnreservedQuoteRestartsItsInterval(bool sellOtherDrill, int price)
        {
            var game = Start(100);
            var unreserved = Buy(PurchaseKind.Drill, 1);
            var other = Buy(PurchaseKind.Drill, 0);
            if (sellOtherDrill)
                Play(game, other, 24);

            game.Step(unreserved);
            Assert.That(game.State.Shop.Get(PurchaseKind.Drill, 1).Paid, Is.Zero);
            if (sellOtherDrill)
            {
                long id = game.State.Shop.Get(PurchaseKind.Drill, 0).Id;
                game.Step(new TickInput(-1, -1, false, sellId: id));
            }
            else
            {
                Play(game, other, 2);
            }
            Assert.That(game.State.Shop.Get(PurchaseKind.Drill, 1).Price, Is.EqualTo(price));

            game.Step(unreserved);
            Assert.That(game.State.Shop.Get(PurchaseKind.Drill, 1).Paid, Is.Zero);
            Play(game, unreserved, 22);
            Assert.That(game.State.Shop.Get(PurchaseKind.Drill, 1).Paid, Is.EqualTo(price - 1));
            Assert.That(game.State.Shop.Get(PurchaseKind.Drill, 1).Owned, Is.False);
            game.Step(unreserved);
            Assert.That(game.State.Shop.Get(PurchaseKind.Drill, 1).Owned, Is.True);
        }

        [Test]
        public void TutorialIsUnchangedAndAnOrdinaryBoreResumesAfterItsOutputFills()
        {
            var game = Start(0);
            var tutorial = game.State.Bores[0];
            var ordinary = game.State.Bores[NormalBore];
            Assert.That((tutorial.TargetDepth, tutorial.Yield, tutorial.OutputCapacity), Is.EqualTo((12000, 8, 10)));
            Assert.That((ordinary.TargetDepth, ordinary.Yield, ordinary.OutputCapacity), Is.EqualTo((72000, 48, 12)));
            Play(game, new TickInput(0, -1, false), 239);
            Assert.That(tutorial.Complete, Is.False);
            game.Step(new TickInput(0, -1, false));
            Assert.That(tutorial.Complete, Is.True);
            Assert.That(tutorial.OutputCount, Is.EqualTo(8));

            Play(game, Mine, 390);
            Assert.That(ordinary.Blocked, Is.True);
            Assert.That(ordinary.OutputCount, Is.EqualTo(12));
            int stoppedAt = ordinary.Depth;
            Play(game, Mine, 20);
            Assert.That(ordinary.Depth, Is.EqualTo(stoppedAt));
            Play(game, new TickInput(NormalBore, NormalBore, false), 3);
            Assert.That(ordinary.Issued, Is.EqualTo(13));
            Assert.That(ordinary.OutputCount, Is.EqualTo(12));
            Assert.That(game.State.BackpackCount, Is.EqualTo(1));
        }

        [Test]
        public void UnblockedOrdinaryBoreRunsForSeventyTwoSecondsByHandOrFortyEightWithADrill()
        {
            string wideOutput = Csv.Replace(",capacity.bore,12,", ",capacity.bore,48,");
            var hand = GameSession.Create(Balance.Parse(wideOutput));
            Play(hand, Mine, 1439);
            Assert.That(hand.State.Bores[NormalBore].Complete, Is.False);
            hand.Step(Mine);
            Assert.That(hand.State.Bores[NormalBore].OutputCount, Is.EqualTo(48));

            var auto = GameSession.Create(Balance.Parse(wideOutput.Replace(",wallet.initial,0,", ",wallet.initial,18,")));
            Play(auto, Buy(PurchaseKind.Drill, NormalBore), 24);
            Assert.That(auto.State.Bores[NormalBore].Depth, Is.EqualTo(75));
            Play(auto, default, 958);
            Assert.That(auto.State.Bores[NormalBore].Complete, Is.False);
            auto.Step(default);
            Assert.That(auto.State.Bores[NormalBore].OutputCount, Is.EqualTo(48));
        }

        [Test]
        public void RejectsIncompleteBoreOverridesAndConflictingTimingKeys()
        {
            Assert.That(Balance.Parse(Csv).RelayRange, Is.EqualTo(4.5f));
            Assert.Throws<FormatException>(() => Balance.Parse(Csv.Replace("layer.1.tutorial.depth,", "unused,")));
            Assert.Throws<FormatException>(() => Balance.Parse(Csv.Replace(",layer.1.tutorial.bore,0,", ",layer.1.tutorial.bore,100,")));
            Assert.Throws<FormatException>(() => Balance.Parse(Csv + "draft04,manual.sale,0.15,seconds_per_item,>0,legacy,draft\n"));
            Assert.Throws<FormatException>(() => Balance.Parse(Csv + "draft04,payment.rate,10,coins_per_second,>0,legacy,draft\n"));
        }
    }
}
