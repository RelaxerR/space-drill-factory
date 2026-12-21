using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SpaceDrill.Tests
{
    public sealed class GrayboxAssetsTests
    {
        private const string Directory = "Assets/SpaceDrillFactory/Prefabs/Graybox/";

        [TestCase("Scientist")]
        [TestCase("HandDrill")]
        [TestCase("AutoDrill")]
        [TestCase("BorePoint")]
        [TestCase("RobotPenguin")]
        [TestCase("FilterPenguin")]
        [TestCase("Purifier")]
        [TestCase("Rocket")]
        [TestCase("Penguin")]
        public void RequiredPrefabExists(string prefabName)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Directory + prefabName + ".prefab");
            Assert.That(prefab, Is.Not.Null, $"Missing graybox prefab {prefabName}");
            Assert.That(prefab.GetComponentsInChildren<MeshRenderer>(true), Is.Not.Empty);
        }

        [Test]
        public void PortraitAndNumericApplicationVersion()
        {
            Assert.That(PlayerSettings.defaultInterfaceOrientation, Is.EqualTo(UIOrientation.Portrait));
            Assert.That(PlayerSettings.bundleVersion, Does.Match(@"^\d+\.\d+\.\d+$"));
        }
    }
}
