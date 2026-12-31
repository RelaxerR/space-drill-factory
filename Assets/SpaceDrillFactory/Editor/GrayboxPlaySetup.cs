using System;
using SpaceDrill.Runtime;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceDrillFactory.Editor
{
    // Temporary bridge for the static kit. Only touch the in-memory Play Mode or build copy.
    public sealed class GrayboxPlaySetup : IProcessSceneWithReport
    {
        const string ScenePath = "Assets/SpaceDrillFactory/Scenes/Graybox.unity";
        const string ProfilePath = "Assets/SpaceDrillFactory/Config/BalanceDraft04.csv";
        public int callbackOrder => 0;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (BuildPipeline.isBuildingPlayer)
                Install(scene, LoadSceneMode.Single);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void WatchPlayMode()
        {
            SceneManager.sceneLoaded -= Install;
            SceneManager.sceneLoaded += Install;
        }

        static void Install(Scene scene, LoadSceneMode mode)
        {
            if (scene.path != ScenePath) return;
            var roots = scene.GetRootGameObjects();
            foreach (var root in roots)
                if (root.GetComponentInChildren<GameBootstrap>(true)) return;

            var camp = Array.Find(roots, root => root.name == "Camp");
            var csv = AssetDatabase.LoadAssetAtPath<TextAsset>(ProfilePath);
            if (!camp || !csv) throw new InvalidOperationException("Graybox requires Camp and Balance.csv");
            CharacterBindings.Install(camp);
            InstallShell(camp.transform.Find("Receiver"), "Bin", "ReceiverShell");
            InstallShell(camp.transform.Find("Purifier"), "Base", "PurifierBase");
            var game = camp.AddComponent<GameBootstrap>();
            game.Profile = csv;
            game.HudKit = HudBindings.LoadKit();
            game.DrillArt = Required<GameObject>("Art/3D/AutoDrill/AutoDrill.prefab");
            game.SlotArt = Required<GameObject>("Art/3D/RelaySlot/RelaySlot.prefab");
            game.IceChips = Required<Sprite>("Art/2D/VFX/KenneyParticlePack/ice-chips.png");
            game.Sparkle = Required<Sprite>("Art/2D/VFX/KenneyParticlePack/event-sparkle.png");
            AudioClip Clip(string key) => Required<AudioClip>($"Audio/SFX/{key}.wav");
            game.Sounds = new FactoryClips
            {
                Start = Clip("AutoDrill_Start"), Loop = Clip("AutoDrill_Loop"), Stop = Clip("AutoDrill_Stop"),
                Payment = Clip("PaymentTick"), Complete = Clip("PurchaseComplete"), Refund = Clip("DrillRefund"),
                Sale = Clip("ResourceSold"), Receive = Clip("CargoReceive"), Release = Clip("CargoRelease"),
                Crack = Clip("IceCrack"), Pickup = Clip("IcePickup"), Drop = Clip("IceDrop")
            };
        }

        static void InstallShell(Transform station, string block, string name)
        {
            var prefab = Required<GameObject>($"Art/3D/FactoryShells/{name}.prefab");
            UnityEngine.Object.Instantiate(prefab, station, false).name = name;
            // The original Bin still supplies the shared navy material to both production views.
            station.Find(block).GetComponent<MeshRenderer>().enabled = false;
        }

        static T Required<T>(string relativePath) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>("Assets/SpaceDrillFactory/" + relativePath);
            if (!asset) throw new InvalidOperationException($"Missing factory asset: {relativePath}");
            return asset;
        }
    }
}
