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
            Assert.That(b.BackpackCapacity, Is.GreaterThanOrEqualTo(b.Yield));
            Assert.That(b.BoreCapacity, Is.GreaterThanOrEqualTo(b.Yield));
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
