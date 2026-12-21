using UnityEngine;

namespace SpaceDrill.Runtime
{
    // References are serialized into the processed scene, without copying the kit to Resources.
    [System.Serializable]
    public sealed class HudAssets
    {
        public Font Font;
        public TextAsset FontLicense;
        public Sprite Counter, LightCounter, Card, Button, Pressed, Base, Handle, Grip, Track, Fill;
        public Sprite Coin, Ice, Bore, Drill, Receiver, Arrow, Overview, Close, Scientist, Pickup, Complete;
    }
}
