using SpaceDrill.Core;
using UnityEngine;

namespace SpaceDrill.Runtime
{
    // A burst is one camera-facing sprite. Reuse a fixed pool even when many drills finish together.
    sealed class IceBursts
    {
        const float Lifetime = .32f;
        const int EventSlots = 4;
        const int PoolSize = EventSlots + 4;
        readonly SpriteRenderer[] pool = new SpriteRenderer[PoolSize];
        readonly float[] age = new float[PoolSize];
        readonly Transform[] bores;
        readonly int[] previousDepth = new int[BoreRing.Count];
        readonly float[] cooldown = new float[BoreRing.Count];
        readonly Transform backpack, input;
        readonly Sprite chips, sparkle;
        int cursor;
        int chipCursor = EventSlots;
        float elapsed;

        public IceBursts(Transform host, Transform camera, Transform[] bores, Transform backpack,
            Transform input, Sprite chips, Sprite sparkle)
        {
            this.bores = bores;
            this.backpack = backpack;
            this.input = input;
            this.chips = chips;
            this.sparkle = sparkle;
            var parent = new GameObject("IceBursts").transform;
            parent.SetParent(host, false);
            parent.rotation = camera.rotation;
            for (int i = 0; i < pool.Length; i++)
            {
                var sprite = new GameObject("Burst").AddComponent<SpriteRenderer>();
                sprite.transform.SetParent(parent, false);
                sprite.enabled = false;
                pool[i] = sprite;
            }
        }

        // Reserve four slots for contact chips so drilling cannot evict sale and pickup cues.
        public void Drill(WorldState state)
        {
            for (int i = 0; i < bores.Length; i++)
            {
                var bore = state.Bores[i];
                if (previousDepth[i] == bore.Depth) continue;
                previousDepth[i] = bore.Depth;
                if (bore.Complete || bore.Blocked || elapsed < cooldown[i]) continue;
                var point = bores[i].position;
                if ((point - backpack.position).sqrMagnitude > 9f * 9f) continue;
                cooldown[i] = elapsed + .21f;
                Show(chipCursor, chips, point + Vector3.up * .2f, .92f, new Color(.5f, .94f, 1f));
                chipCursor = chipCursor == pool.Length - 1 ? EventSlots : chipCursor + 1;
            }
        }

        public void Notify(GameEvent change)
        {
            switch (change.Kind)
            {
                case GameEventKind.IceIssued:
                    var bore = bores[change.BoreId];
                    if ((bore.position - backpack.position).sqrMagnitude >= 12f * 12f) return;
                    Show(cursor, chips, bore.Find("Output").position + Vector3.up * .5f, 1.45f, new Color(.1f, .8f, 1f));
                    break;
                case GameEventKind.IcePickedUp:
                    Show(cursor, sparkle, backpack.position + Vector3.up * .48f, .68f, new Color(.65f, .98f, 1f));
                    break;
                case GameEventKind.CargoSold:
                case GameEventKind.RelaySold:
                    Show(cursor, sparkle, input.position + new Vector3(.48f, .46f, 0), .82f, new Color(1f, .76f, .12f));
                    break;
                default: return;
            }
            cursor = (cursor + 1) % EventSlots;
        }

        void Show(int index, Sprite asset, Vector3 point, float width, Color color)
        {
            var sprite = pool[index];
            sprite.sprite = asset;
            sprite.transform.position = point;
            sprite.transform.localScale = Vector3.one * (width / asset.bounds.size.x);
            sprite.color = color;
            sprite.enabled = true;
            age[index] = 0;
        }

        public void Advance(float dt)
        {
            elapsed += dt;
            for (int i = 0; i < pool.Length; i++)
            {
                var sprite = pool[i];
                if (!sprite.enabled) continue;
                age[i] += dt;
                if (age[i] >= Lifetime)
                {
                    sprite.enabled = false;
                    continue;
                }
                sprite.transform.position += Vector3.up * (1.5f * dt);
                var color = sprite.color;
                color.a = 1 - Mathf.SmoothStep(0, 1, age[i] / Lifetime);
                sprite.color = color;
            }
        }

        public void Hide()
        {
            foreach (var sprite in pool) sprite.enabled = false;
        }
    }
}
