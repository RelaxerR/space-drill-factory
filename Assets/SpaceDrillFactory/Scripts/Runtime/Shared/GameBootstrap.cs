using System;
using SpaceDrill.Core;
using UnityEngine;

namespace SpaceDrill.Runtime
{
    public sealed class GameBootstrap : MonoBehaviour
    {
        const float WorkRadius = 1.32f;
        internal const float PickupRadius = 1.48f;
        internal const float SalePadRadius = 1.2f;
        internal const float ReceiverRadius = 1.65f;
        public TextAsset Profile;
        public HudAssets HudKit;
        public GameObject DrillArt, SlotArt;
        public bool FreeRelayPlacement = true;
        public Sprite IceChips, Sparkle;
        public FactoryClips Sounds;

        readonly Transform[] bores = new Transform[BoreRing.Count];
        Transform scientist, receiver, sellPad;
        GrayboxProductionView view;
        GrayboxMovement movement;
        EquipmentView equipment;
        FactoryAudio effects;
        IceBursts bursts;
        DrillMotorAudio motors;
        FactoryInteraction factory;
        RelayPlanning relayPlanning;
        int nearbyBore = -1;
        int lastWorked = -1;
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
            GrayboxLayout.Apply(camp, bores, balance.Pitch);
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
            var localCamera = Root("Main Camera");
            movement.Initialize(scientist, localCamera.GetComponent<Camera>(),
                Root("Overview").GetComponent<Camera>(), balance.Pitch);
            view = gameObject.AddComponent<GrayboxProductionView>();
            view.Initialize(scientist, bores, receiver, ice);
            equipment = gameObject.AddComponent<EquipmentView>();
            equipment.Initialize(bores, ice, (float)balance.DrillFactor, DrillArt, SlotArt, FreeRelayPlacement);
            if (FreeRelayPlacement)
            {
                relayPlanning = new RelayPlanning(State, bores, scientist, receiver, sellPad,
                    localCamera.GetComponent<Camera>(), GrayboxLayout.ShoreRadius(balance.Pitch));
                session.ConfigureRelayGeometry(Array.ConvertAll(bores, bore => RelayPlanning.Position(bore.position)),
                    RelayPlanning.Position(receiver.position), balance.RelayRange, relayPlanning.FitsScene);
            }
            effects = new FactoryAudio(camp, Sounds, scientist, equipment, bores);
            bursts = new IceBursts(camp, localCamera, bores, Child(scientist, "BackpackSocket"),
                Child(receiver, "Input"), IceChips, Sparkle);
            motors = new DrillMotorAudio(camp, Sounds.Start, Sounds.Loop, Sounds.Stop);
            factory = new FactoryInteraction(State, bores, equipment, scientist) { Planning = relayPlanning };
            hud = gameObject.AddComponent<ExpeditionHud>();
            hud.Initialize(balance, movement, HudKit, sellPad, factory);
            enabled = true;
            Present(0);
        }

        static Transform Child(Transform parent, string path)
        {
            var child = parent.Find(path);
            if (!child) throw new InvalidOperationException($"Missing {parent.name}/{path}");
            return child;
        }

        bool Suspended => paused || unfocused || movement.IsOverview || Time.timeScale == 0;

        void OnApplicationPause(bool value) { paused = value; ResetInput(value); }
        void OnApplicationFocus(bool value) { unfocused = !value; ResetInput(!value); }
        void OnDisable() => SetAudioState(true);
        void OnDestroy() => motors?.Cleanup();

        void ResetInput(bool cancel)
        {
            ticks = 0;
            if (cancel)
            {
                factory?.Cancel();
                relayPlanning?.Cancel();
            }
            if (cancel) SetAudioState(true);
        }

        void SetAudioState(bool suspended)
        {
            effects?.SetPaused(suspended);
            motors?.Render(State, bores, scientist, State.Shop.Upgraded ? (float)balance.DrillFactor : 1f, suspended);
        }

        void Update()
        {
            if (Suspended)
            {
                ticks = 0;
                SetAudioState(true);
                bursts.Hide();
                Present(0);
                return;
            }

            effects.SetPaused(false);
            bursts.Advance(Time.deltaTime);
            ticks += (double)Time.deltaTime * balance.Hz;
            long before = State.Tick;
            while (ticks >= 1)
            {
                ticks--;
                SelectTarget();
                int source = Nearest(PickupRadius, true);
                var manual = TargetIndex >= 0 ? State.Bores[TargetIndex] : null;
                int depth = manual?.Depth ?? 0;
                var result = session.Step(factory.Read(source, AtReceiver));
                if (manual != null && manual.Depth > depth) lastWorked = TargetIndex;
                foreach (var change in result.Events)
                {
                    hud.Notify(change);
                    effects.Notify(change);
                    bursts.Notify(change);
                }
            }
            if (State.Tick != before) bursts.Drill(State);
            effects.Flush();
            SetAudioState(false);
            Present(Time.deltaTime);
        }

        void Present(float dt)
        {
            SelectTarget();
            relayPlanning?.Unlock();
            relayPlanning?.Refresh();
            movement.PlanningRange = relayPlanning != null && relayPlanning.Editing != RelayPlanning.Mode.None
                ? relayPlanning.Range : 0f;
            bool pickingUp = TargetIndex < 0 && State.BackpackCount < State.BackpackCapacity &&
                Nearest(PickupRadius, true) >= 0;
            bool full = State.BackpackCount >= State.BackpackCapacity;
            int stock = lastWorked >= 0 && State.Bores[lastWorked].OutputCount > 0
                ? lastWorked : Nearest(float.PositiveInfinity, true);
            int next = InterruptedOrNearest();
            bool selling = full || (State.BackpackCount > 0 && TargetIndex < 0 && stock < 0);
            var destination = selling ? sellPad : stock >= 0 ? bores[stock] : next >= 0 ? bores[next] : null;
            string hint = !selling && stock >= 0 ? "Заберите лёд" : null;
            bool interrupted = next >= 0 && State.Bores[next].Depth > 0;
            if (!selling && stock < 0 && next >= 0 && !interrupted && TargetIndex < 0)
            {
                var guide = factory.Guide(out hint);
                if (guide) destination = guide;
            }
            var direction = destination ? destination.position - scientist.position : Vector3.zero;
            equipment.Render(State, dt, relayPlanning);
            view.Render(State, TargetIndex, AtReceiver, dt);
            view.Guide(scientist.position, !movement.Planning && (TargetIndex < 0 || full) && !AtReceiver && !pickingUp ? direction : Vector3.zero);
            hud.Refresh(State, TargetIndex, AtReceiver, pickingUp, direction, dt, hint);
        }

        int InterruptedOrNearest()
        {
            if (lastWorked >= 0 && !State.Bores[lastWorked].Complete &&
                !State.Shop.Get(PurchaseKind.Drill, lastWorked).Owned)
                return lastWorked;

            int best = -1;
            float limit = float.PositiveInfinity;
            for (int i = 0; i < bores.Length; ++i)
            {
                var bore = State.Bores[i];
                if (bore.Depth == 0 || bore.Complete || State.Shop.Get(PurchaseKind.Drill, i).Owned) continue;
                float distance = DistanceSquared(bores[i]);
                if (distance >= limit) continue;
                best = i;
                limit = distance;
            }
            return best >= 0 ? best : Nearest(float.PositiveInfinity, false);
        }

        void SelectTarget()
        {
            AtReceiver = DistanceSquared(sellPad) <= SalePadRadius * SalePadRadius ||
                DistanceSquared(receiver) <= ReceiverRadius * ReceiverRadius;
            if (nearbyBore < 0 || DistanceSquared(bores[nearbyBore]) > WorkRadius * WorkRadius ||
                (State.Bores[nearbyBore].Complete && !State.Shop.Get(PurchaseKind.Drill, nearbyBore).Owned))
                nearbyBore = Nearest(WorkRadius, false, true);
            factory.Select(nearbyBore, AtReceiver);
            TargetIndex = factory.HandActive ? factory.Slot : -1;
        }

        int Nearest(float radius, bool pickup, bool interact = false)
        {
            int best = -1;
            float limit = radius * radius;
            for (int i = 0; i < bores.Length; i++)
            {
                var bore = State.Bores[i];
                if (pickup ? bore.OutputCount == 0 :
                    (State.Shop.Get(PurchaseKind.Drill, i).Owned ? !interact : bore.Complete)) continue;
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
