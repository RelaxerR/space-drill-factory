using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SpaceDrill.Core;
using UnityEditor;
using UnityEngine;

namespace SpaceDrill.Tests
{
    public sealed class PurifierSystemTests
    {
        const int BoreIndex = 99;
        const string ProfilePath = "Assets/SpaceDrillFactory/Config/BalanceDraft04.csv";

        static string Profile => AssetDatabase.LoadAssetAtPath<TextAsset>(ProfilePath).text;

        [Test]
        public void ConvertsDraft04CycleOncePerInputAndWaitsWithOwnedResultWhenOutputIsFull()
        {
            string csv = Profile;
            var game = GameSession.Create(Balance.Parse(csv));
            game.ConfigurePurifier(BalanceCatalog.Parse(csv));
            var purifier = game.Purifier;
            Assert.That(purifier.Profile, Is.EqualTo("draft04"));
            Assert.That(purifier.CycleStatus, Is.EqualTo("draft"));
            Assert.That(purifier.DurationStatus, Is.EqualTo("draft"));
            Assert.That(purifier.DurationTicks, Is.EqualTo(18));

            Mine(game, 120);
            var source = game.State.Bores[BoreIndex].Output;
            var inputs = source.Items.ToArray();
            Assert.That(inputs.Length, Is.EqualTo(4));
            var ids = new HashSet<long>(inputs.Select(item => item.Id));
            var sink = new Item.Container();

            Assert.That(game.TryFeedPurifier(BoreIndex, inputs[1].Id), Is.False);
            Feed(0);
            Feed(1);
            Assert.That(game.TryFeedPurifier(BoreIndex, inputs[2].Id), Is.False);
            Assert.That(source.Head, Is.SameAs(inputs[2]));

            Quiet(1);
            Assert.That(purifier.ProcessingItem, Is.SameAs(inputs[0]));
            Feed(2);
            Quiet(17);
            Assert.That(inputs[0].Kind, Is.EqualTo(ItemKind.Ice));
            Assert.That(purifier.Output.Count, Is.Zero);
            var iron = Complete(0, ItemKind.IronOre);
            Assert.That(purifier.Output.Head.Id, Is.EqualTo(iron.ItemId));
            Feed(3);
            Quiet(17);
            var copper = Complete(1, ItemKind.CopperOre);
            var waiting = purifier.PendingItem;
            Assert.That(waiting.Id, Is.EqualTo(copper.ItemId));
            Assert.That(waiting.Owner, Is.Not.SameAs(purifier.Output));
            Assert.That(purifier.Output.Head.Id, Is.EqualTo(iron.ItemId));

            Quiet(54);
            Assert.That(purifier.PendingItem, Is.SameAs(waiting));
            Assert.That(purifier.ProcessingItem, Is.Null);
            Assert.That(purifier.Input.Items, Is.EqualTo(inputs.Skip(2)));
            Deliver(iron);
            Assert.That(purifier.TryDeliver(iron.ItemId, sink, 4), Is.False);
            Quiet(1);
            Assert.That(purifier.PendingItem, Is.Null);
            Assert.That(purifier.Output.Head, Is.SameAs(waiting));
            Deliver(copper);

            Quiet(17);
            Deliver(Complete(2, ItemKind.BioSample));
            Quiet(17);
            Deliver(Complete(3, ItemKind.IronOre));

            Quiet(36);
            Assert.That(purifier.Input.Count, Is.Zero);
            Assert.That(purifier.Output.Count, Is.Zero);
            Assert.That(purifier.TryAccept(sink, iron.ItemId), Is.False);
            Assert.That(sink.Head.Id, Is.EqualTo(iron.ItemId));
            Assert.That(sink.Count, Is.EqualTo(4));
            Assert.That(ids.Count, Is.EqualTo(8));
            Assert.That(game.State.Coins, Is.Zero);
            CheckOwnership();

            void Feed(int index)
            {
                Assert.That(game.TryFeedPurifier(BoreIndex, inputs[index].Id), Is.True);
                Assert.That(inputs[index].Owner, Is.SameAs(purifier.Input));
                CheckOwnership();
            }

            void Quiet(int ticks)
            {
                for (int i = 0; i < ticks; i++)
                {
                    Assert.That(game.Step(default).Events, Is.Empty);
                    CheckOwnership();
                }
            }

            GameEvent Complete(int index, ItemKind kind)
            {
                var change = game.Step(default).Events.Single();
                Assert.That(change.Kind, Is.EqualTo(GameEventKind.PurifierCompleted));
                Assert.That(change.BoreId, Is.EqualTo(BoreIndex));
                Assert.That(change.ItemKind, Is.EqualTo(kind));
                Assert.That(change.Coins, Is.Zero);
                Assert.That(ids.Add(change.ItemId), Is.True);
                Assert.That(inputs[index].Owner, Is.Null);
                CheckOwnership();
                return change;
            }

            void Deliver(GameEvent change)
            {
                var item = purifier.Output.Head;
                Assert.That(item.Id, Is.EqualTo(change.ItemId));
                Assert.That(game.State.TrySell(item, purifier.Output, out long coins), Is.False);
                Assert.That(coins, Is.Zero);
                Assert.That(item.Owner, Is.SameAs(purifier.Output));
                Assert.That(purifier.TryDeliver(item.Id, sink, sink.Count), Is.False);
                Assert.That(purifier.TryDeliver(item.Id, sink, 4), Is.True);
                Assert.That(item.Owner, Is.SameAs(sink));
                CheckOwnership();
            }

            void CheckOwnership()
            {
                var containers = new[] { source, purifier.Input, purifier.Output, sink,
                    purifier.ProcessingItem?.Owner, purifier.PendingItem?.Owner};
                var all = containers.Where(container => container != null)
                    .SelectMany(container => container.Items).ToArray();
                Assert.That(all.Length, Is.EqualTo(inputs.Length));
                Assert.That(all.Select(item => item.Id), Is.Unique);
                foreach (var container in containers.Where(container => container != null))
                    foreach (var item in container.Items)
                        Assert.That(item.Owner, Is.SameAs(container));
            }
        }

        [Test]
        public void ReadsCycleOrderAndRoundsDurationUpToTheNextFixedStep()
        {
            string csv = Profile;
            var game = GameSession.Create(Balance.Parse(csv));
            game.ConfigurePurifier(BalanceCatalog.Parse(csv
                .Replace("ironOre|copperOre|bioSample", "bioSample|ironOre|copperOre")
                .Replace(",purifier.duration,0.9,", ",purifier.duration,0.91,")));
            Assert.That(game.Purifier.DurationTicks, Is.EqualTo(19));
            Mine(game, 30);
            var ice = game.State.Bores[BoreIndex].Output.Head;
            Assert.That(game.TryFeedPurifier(BoreIndex, ice.Id), Is.True);
            Assert.That(game.Step(default).Events, Is.Empty); // Start at the end of this step.
            for (int i = 0; i < 18; i++)
                Assert.That(game.Step(default).Events, Is.Empty);
            Assert.That(game.Step(default).Events.Single().ItemKind, Is.EqualTo(ItemKind.BioSample));
        }

        static void Mine(GameSession game, int ticks)
        {
            var input = new TickInput(BoreIndex, -1, false);
            for (int i = 0; i < ticks; i++)
                game.Step(input);
        }
    }
}
