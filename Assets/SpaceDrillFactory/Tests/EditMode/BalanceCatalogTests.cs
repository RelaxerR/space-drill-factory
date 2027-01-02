using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SpaceDrill.Core;
using UnityEditor;
using UnityEngine;

namespace SpaceDrill.Tests
{
    public sealed class BalanceCatalogTests
    {
        const string Draft04Path = "Assets/SpaceDrillFactory/Config/BalanceDraft04.csv";
        const string Header = "profile,key,value,unit,constraint,source,status";
        const string ValidRow = "draft04,key,1,items,int>0,QA,draft";

        static string Draft04 => AssetDatabase.LoadAssetAtPath<TextAsset>(Draft04Path).text;

        [Test]
        public void ReadsEveryDraft04FieldFromTheCheckedInAsset()
        {
            string csv = Draft04;
            var catalog = BalanceCatalog.Parse(csv);
            Assert.That(catalog.Profile, Is.EqualTo("draft04"));

            using var reader = new StringReader(csv);
            Assert.That(reader.ReadLine(), Is.EqualTo(Header));
            var keys = new HashSet<string>(StringComparer.Ordinal);
            for (var line = reader.ReadLine(); line != null; line = reader.ReadLine())
            {
                // The checked-in fixture uses plain fields. Escaped fields have separate tests.
                var expected = line.Split(',');
                Assert.That(expected, Has.Length.EqualTo(7));
                Assert.That(keys.Add(expected[1]), Is.True, expected[1]);

                var entry = catalog[expected[1]];
                Assert.That(new[] { entry.Profile, entry.Key, entry.Value, entry.Unit,
                    entry.Constraint, entry.Source, entry.Status }, Is.EqualTo(expected), entry.Key);
            }

            Assert.That(keys.Count, Is.EqualTo(72));
            Assert.That(catalog.Entries.Keys, Is.EquivalentTo(keys));
            Assert.That(catalog["manual.sale.duration"].Value, Is.EqualTo("0.60"));
            Assert.That(catalog["layer.bores"].Status, Is.EqualTo("rule"));
        }

        [Test]
        public void ReadsDraftPurifierAndRecipesWithUnitsAndMetadata()
        {
            var catalog = BalanceCatalog.Parse(Draft04);
            Assert.That(catalog["purifier.cost"].ReadInt32("coins", min: 1), Is.EqualTo(44));
            Assert.That(catalog["purifier.duration"].ReadDecimal("seconds_per_item", min: 0.01m),
                Is.EqualTo(0.9m));
            Assert.That(catalog["purifier.cycle"].ReadSequence(),
                Is.EqualTo(new[] { "ironOre", "copperOre", "bioSample" }));

            var recipes = catalog["refiner.recipes"];
            Assert.That(recipes.Unit, Is.EqualTo("item_mapping_list"));
            Assert.That(recipes.Source, Is.EqualTo("Author decision 2026-12-21"));
            Assert.That(recipes.Status, Is.EqualTo("draft"));
            Assert.That(recipes.ReadMappings(), Is.EqualTo(new[] { ("ironOre", "iron"), ("copperOre", "copper") }));
            Assert.That(catalog["lab.recipe"].ReadMappings(), Is.EqualTo(new[] { ("bioSample", "researchResult") }));
        }

        [Test]
        public void KeepsCatalogAndTypedCollectionsReadOnly()
        {
            var catalog = BalanceCatalog.Parse(Draft04);
            var entries = (IDictionary<string, BalanceEntry>)catalog.Entries;
            Assert.Throws<NotSupportedException>(() => entries.Remove("sale.ice"));

            var cycle = (IList<string>)catalog["purifier.cycle"].ReadSequence();
            Assert.Throws<NotSupportedException>(() => cycle[0] = "changed");
            var recipes = (IList<(string Input, string Output)>)catalog["refiner.recipes"].ReadMappings();
            Assert.Throws<NotSupportedException>(() => recipes[0] = ("changed", "changed"));
        }

        [Test]
        public void PreservesEscapedFieldsAndEmbeddedCrlf()
        {
            var catalog = BalanceCatalog.Parse("\uFEFF" + Header + "\r\n" +
                "draft04,\"key,with comma\",\"0.60\",seconds,>0,\"QA, \"\"sample\"\"\r\n next line\",draft\r\n" +
                "draft04,extra,1,items,int>0,QA,\"rule\"");
            var entry = catalog["key,with comma"];
            Assert.That(entry.Value, Is.EqualTo("0.60"));
            Assert.That(entry.Source, Is.EqualTo("QA, \"sample\"\r\n next line"));
            Assert.That(entry.ReadDecimal("seconds"), Is.EqualTo(0.60m));
            Assert.That(catalog["extra"].Status, Is.EqualTo("rule"));
        }

        [TestCase("")]
        [TestCase("draft04,key,1,items,int>0,draft")]
        [TestCase("draft04,key,1,items,int>0,QA,draft,extra")]
        [TestCase(",key,1,items,int>0,QA,draft")]
        [TestCase("draft04,,1,items,int>0,QA,draft")]
        [TestCase("draft04,key,,items,int>0,QA,draft")]
        [TestCase("draft04,key,1,,int>0,QA,draft")]
        [TestCase("draft04,key,1,items,,QA,draft")]
        [TestCase("draft04,key,1,items,int>0, ,draft")]
        [TestCase("draft04,key,1,items,int>0,QA,")]
        [TestCase("draft04,key,1,items,int>0,QA,approved")]
        [TestCase(ValidRow + "\ndraft04,\"key\",2,items,int>0,QA,draft")]
        [TestCase(ValidRow + "\ndraft03,other,2,items,int>0,QA,draft")]
        [TestCase("draft04,key,a\"b,items,int>0,QA,draft")]
        [TestCase("draft04,key,\"a\"b,items,int>0,QA,draft")]
        [TestCase("draft04,key,1,items,int>0,QA,\"draft")]
        public void RejectsInvalidRecord(string rows)
        {
            Assert.Throws<FormatException>(() => BalanceCatalog.Parse(Header + "\n" + rows));
        }

        [TestCase("key,profile,value,unit,constraint,source,status")]
        [TestCase("\"" + Header + "\"")]
        public void RequiresTheSevenHeaderColumnsInOrder(string header)
        {
            Assert.Throws<FormatException>(() => BalanceCatalog.Parse(header + "\n" + ValidRow));
        }

        [TestCase("1.2")]
        [TestCase("2147483648")]
        [TestCase("0")]
        public void RejectsInvalidOrOutOfRangeIntegers(string value)
        {
            var entry = Entry(value, "items");
            Assert.Throws<FormatException>(() => entry.ReadInt32("items", min: 1));
        }

        [Test]
        public void RejectsWrongUnitsAndInvalidDecimals()
        {
            Assert.Throws<FormatException>(() => Entry("1", "items").ReadInt32("coins"));
            Assert.Throws<FormatException>(() => Entry("NaN", "seconds").ReadDecimal("seconds"));
            Assert.Throws<FormatException>(() => Entry("\"1,5\"", "seconds").ReadDecimal("seconds"));
            Assert.Throws<FormatException>(() => Entry("2", "seconds").ReadDecimal("seconds", max: 1m));
        }

        [Test]
        public void RejectsMalformedSequencesAndMappings()
        {
            Assert.Throws<FormatException>(() => Entry("a||b", "item_sequence").ReadSequence());
            Assert.Throws<FormatException>(() => Entry("a>b|a>c", "item_mapping_list").ReadMappings());
            Assert.Throws<FormatException>(() => Entry("a>>b", "item_mapping_list").ReadMappings());
            Assert.Throws<FormatException>(() => Entry("a>", "item_mapping").ReadMappings());
            Assert.Throws<FormatException>(() => Entry("a>b|c>d", "item_mapping").ReadMappings());
        }

        static BalanceEntry Entry(string value, string unit) =>
            BalanceCatalog.Parse($"{Header}\ndraft04,test,{value},{unit},constraint,QA,draft")["test"];
    }
}
