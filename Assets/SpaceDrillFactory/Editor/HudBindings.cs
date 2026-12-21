using System;
using SpaceDrill.Runtime;
using UnityEditor;
using UnityEngine;

namespace SpaceDrillFactory.Editor
{
    static class HudBindings
    {
        const string Root = "Assets/SpaceDrillFactory/Art/2D/UI/";

        static T Load<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(Root + path);
            if (!asset) throw new InvalidOperationException($"Missing HUD asset: {Root}{path}");
            return asset;
        }

        static Sprite Component(string name) => Load<Sprite>($"Components/{name}.png");
        static Sprite Icon(string name) => Load<Sprite>($"Icons/{name}.png");

        public static HudAssets LoadKit() => new()
        {
            Font = Load<Font>("Fonts/Nunito-Bold.ttf"),
            FontLicense = Load<TextAsset>("Fonts/Nunito-OFL.txt"),
            Counter = Component("counter-navy"), LightCounter = Component("counter-light"),
            Card = Component("card-navy"), Button = Component("button-primary-normal"),
            Pressed = Component("button-primary-pressed"), Base = Component("joystick-base"),
            Handle = Component("joystick-handle-normal"), Grip = Component("joystick-handle-pressed"),
            Track = Component("progress-track"), Fill = Component("progress-fill"),
            Coin = Icon("Resources/resource-coin"), Ice = Icon("Resources/resource-ice"),
            Bore = Icon("Bore/bore-empty"), Drill = Icon("Equipment/equipment-hand-drill"),
            Receiver = Icon("Equipment/equipment-receiver"), Arrow = Icon("Routing/route-arrow"),
            Overview = Icon("Bore/view-overview"), Close = Icon("Common/state-close"),
            Scientist = Icon("Bore/marker-scientist"), Pickup = Icon("Inventory/inventory-backpack"),
            Complete = Icon("Bore/bore-complete"),
            AutoDrill = Icon("Equipment/equipment-auto-drill"), Robot = Icon("Robots/robot-relay"),
            Sell = Icon("Purchases/purchase-sell"), Upgrade = Icon("Purchases/upgrade-auto-speed"),
            Deposit = Icon("Purchases/purchase-deposit"), Broken = Icon("Routing/route-broken"),
            Cycle = Icon("Routing/route-cycle"), Queue = Icon("Inventory/inventory-queue")
        };
    }
}
