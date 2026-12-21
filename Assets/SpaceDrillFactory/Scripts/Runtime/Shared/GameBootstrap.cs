using System;
using SpaceDrill.Core;
using UnityEngine;

namespace SpaceDrill.Runtime
{
    public sealed class GameBootstrap : MonoBehaviour
    {
        const float WorkRadius = 1.32f;
        const float PickupRadius = 1.48f;
        public TextAsset Profile;
        public HudAssets HudKit;

        readonly Transform[] bores = new Transform[BoreRing.Count];
        Transform scientist, receiver, sellPad;
        GrayboxProductionView view;
        GrayboxMovement movement;
        ExpeditionHud hud;
        GameSession session;
        Balance balance;
        double ticks;
        bool paused, unfocused;

        public WorldState State => session.State;
        public int TargetIndex { get; private set; } = -1;
        public bool AtReceiver { get; private set; }

        void Start()
        {
            enabled = false;
            balance = Balance.Parse(Profile.text);
            session = GameSession.Create(balance);

            var roots = gameObject.scene.GetRootGameObjects();
            Transform Root(string key) => Array.Find(roots, go => go.name == key)?.transform
                ?? throw new InvalidOperationException($"Missing Graybox root: {key}");
            var ring = Root("Ring");
            for (int i = 0; i < bores.Length; i++)
                bores[i] = Child(ring, $"Bore_{i:000}");

            var camp = Root("Camp");
            scientist = Child(camp, "Scientist");
            receiver = Child(camp, "Receiver");
            sellPad = Child(camp, "SellPad");
            foreach (Transform prop in camp)
                if (prop != scientist && prop != receiver && prop != sellPad)
                    prop.gameObject.SetActive(false);

            // Remove the static demonstration inventory before presenting the empty session.
            var ice = Child(scientist, "BackpackSocket/IceCube").gameObject;
            ice.SetActive(false);
            Child(bores[99], "Output/IceCube").gameObject.SetActive(false);
            Child(bores[99], "DrillSocket/AutoDrill").gameObject.SetActive(false);
            scientist.position = bores[0].position - Vector3.forward * 2.5f;
            scientist.rotation = Quaternion.Euler(0, 155, 0);
            camp.GetComponent<CharacterPresentation>().Initialize(scientist);

            // Keep the snow, bore collars and ice distinct in the kit's gamma lighting.
            RenderSettings.ambientLight = new Color(.44f, .54f, .65f);
            Root("Sun").GetComponent<Light>().intensity = .6f;

            movement = gameObject.AddComponent<GrayboxMovement>();
            movement.Initialize(scientist, Root("Main Camera").GetComponent<Camera>(),
                Root("Overview").GetComponent<Camera>());
            view = gameObject.AddComponent<GrayboxProductionView>();
            view.Initialize(scientist, bores, receiver, ice, balance.Depth);
            hud = gameObject.AddComponent<ExpeditionHud>();
            hud.Initialize(balance, movement, HudKit, sellPad);
            enabled = true;
            Present(0);
        }

        static Transform Child(Transform parent, string path)
        {
            var child = parent.Find(path);
            if (!child) throw new InvalidOperationException($"Missing {parent.name}/{path}");
            return child;
        }

        void OnApplicationPause(bool value) { paused = value; ticks = 0; }
        void OnApplicationFocus(bool value) { unfocused = !value; ticks = 0; }

        void Update()
        {
            if (paused || unfocused || movement.IsOverview || Time.timeScale == 0)
            {
                ticks = 0;
                Present(0);
                return;
            }

            ticks += (double)Time.deltaTime * balance.Hz;
            while (ticks >= 1)
            {
                ticks--;
                SelectTarget();
                int source = Nearest(PickupRadius, true);
                var result = session.Step(new TickInput(TargetIndex, source, AtReceiver));
                foreach (var change in result.Events)
                    hud.Notify(change);
            }
            Present(Time.deltaTime);
        }

        void Present(float dt)
        {
            SelectTarget();
            bool pickingUp = TargetIndex < 0 && State.BackpackCount < balance.BackpackCapacity &&
                Nearest(PickupRadius, true) >= 0;
            bool selling = State.BackpackCount > 0;
            int next = selling || TargetIndex >= 0 ? -1 : Nearest(float.PositiveInfinity, false);
            if (!selling && State.CompletedCount == BoreRing.Count)
                next = Nearest(float.PositiveInfinity, true);
            var destination = selling ? sellPad : next >= 0 ? bores[next] : null;
            var direction = destination ? destination.position - scientist.position : Vector3.zero;
            view.Render(State, TargetIndex, AtReceiver, dt);
            view.Guide(scientist.position, TargetIndex < 0 && !AtReceiver && !pickingUp ? direction : Vector3.zero);
            hud.Refresh(State, TargetIndex, AtReceiver, pickingUp, direction, dt);
        }

        void SelectTarget()
        {
            AtReceiver = DistanceSquared(sellPad) <= 1.2f * 1.2f || DistanceSquared(receiver) <= 1.65f * 1.65f;
            if (TargetIndex < 0 || DistanceSquared(bores[TargetIndex]) > WorkRadius * WorkRadius ||
                State.Bores[TargetIndex].Complete)
                TargetIndex = Nearest(WorkRadius, false);
        }

        int Nearest(float radius, bool pickup)
        {
            int best = -1;
            float limit = radius * radius;
            for (int i = 0; i < bores.Length; i++)
            {
                var bore = State.Bores[i];
                if (pickup ? bore.OutputCount == 0 : bore.Complete) continue;
                float distance = DistanceSquared(bores[i]);
                if (distance >= limit) continue;
                best = i;
                limit = distance;
            }
            return best;
        }

        float DistanceSquared(Transform target)
        {
            var offset = target.position - scientist.position;
            return offset.x * offset.x + offset.z * offset.z;
        }
    }
}
