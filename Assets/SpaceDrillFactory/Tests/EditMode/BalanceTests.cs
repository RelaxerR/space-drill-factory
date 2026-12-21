using System;
using NUnit.Framework;
using SpaceDrill.Core;
using UnityEditor;
using UnityEngine;

namespace SpaceDrill.Tests
{
    public sealed class BalanceTests
    {
        string Csv => AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/SpaceDrillFactory/Config/Balance.csv").text;

        [Test]
        public void ActiveTableDefinesPlayableManualLoop()
        {
            var b = Balance.Parse(Csv);
            Assert.That(b.Pitch, Is.EqualTo(5));
            Assert.That(b.BackpackCapacity, Is.EqualTo(2));
            Assert.That(b.BackpackSizes, Is.EqualTo(new[] { 4, 8, 10 }));
            Assert.That(b.Yield, Is.EqualTo(8));
            Assert.That(b.BoreCapacity, Is.GreaterThanOrEqualTo(b.Yield));
            var larger = Balance.Parse(Csv.Replace(",capacity.backpack,2,", ",capacity.backpack,3,"));
            Assert.That(larger.BackpackCapacity, Is.EqualTo(3));
            Assert.That(larger.BoreCapacity, Is.EqualTo(b.BoreCapacity));
            Assert.That(larger.Yield, Is.EqualTo(b.Yield));
            Assert.That(b.IcePrice, Is.Positive);
            Assert.That(b.PickupTicks, Is.Positive);
            Assert.That(b.SaleTicks, Is.Positive);
        }

        [Test]
        public void RejectsMissingDuplicateOrMalformedManualSettings()
        {
            string csv = Csv;
            Assert.Throws<FormatException>(() => Balance.Parse(csv.Replace(",manual.pickup,", ",unknown,")));
            Assert.Throws<FormatException>(() => Balance.Parse(csv.Replace(",manual.pickup,", ",manual.sale,")));
            Assert.Throws<FormatException>(() => Balance.Parse(csv.Replace(",sale.ice,", ",sale.ice,-1,")));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Balance(1, 3, 8, 3, 7, 1, 1, 1, 0, 5));
        }
    }
}
