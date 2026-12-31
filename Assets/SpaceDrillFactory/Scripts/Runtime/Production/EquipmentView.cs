using System;
using System.Collections.Generic;
using SpaceDrill.Core;
using UnityEngine;

namespace SpaceDrill.Runtime
{
    /// <summary>Displays the purchased machines and their cargo in Graybox.</summary>
    public sealed class EquipmentView : MonoBehaviour
    {
        sealed class Drill
        {
            public Transform Socket, Model, Auger, Deposit;
            public MeshRenderer Lamp;
        }

        sealed class Station
        {
            public Transform Slot, Robot, Cargo, Plus, Deposit, Axis;
            public Quaternion Forward = Quaternion.identity;
            public MeshRenderer Rim, Left, Right;
            public LineRenderer Route;
            public readonly List<Transform> Cubes = new();
        }

        readonly Station[] stations = new Station[2];
        readonly List<Station> deployed = new();
        readonly Dictionary<int, LineRenderer> boreLinks = new();
        Transform relayTemplate;
        GameObject relayArt;
        LineRenderer rangePreview, footprintPreview, linkPreview;
        bool freePlacement;
        Drill[] drills;
        Transform drillTemplate, coin, input, bar, sourceTag;
        GameObject ice;
        Material navy, gold, orange, mint, aqua;
        float upgradeFactor;
        int markedSource = -1;

        public Transform Slot(int index) => freePlacement
            ? index >= 0 && index < deployed.Count ? deployed[index].Slot : null
            : stations[index].Slot;

        public void Initialize(Transform[] bores, GameObject iceTemplate, float drillFactor,
            GameObject drillArt, GameObject slotArt, bool placeRelays = false)
        {
            freePlacement = placeRelays;
            ice = iceTemplate;
            upgradeFactor = drillFactor;
            input = transform.Find("Receiver/Input");
            bar = transform.Find("Receiver/Ready");
            coin = transform.Find("SellPad/Symbol");
            mint = bar.GetComponent<MeshRenderer>().sharedMaterial;
            navy = transform.Find("Receiver/Bin").GetComponent<MeshRenderer>().sharedMaterial;
            orange = coin.Find("Coin").GetComponent<MeshRenderer>().sharedMaterial;
            gold = coin.Find("Face").GetComponent<MeshRenderer>().sharedMaterial;
            aqua = ice.transform.Find("Cube").GetComponent<MeshRenderer>().sharedMaterial;

            drills = new Drill[bores.Length];
            for (int i = 0; i < bores.Length; i++)
                drills[i] = new Drill { Socket = bores[i].Find("DrillSocket") };

            var source = bores[RelayNetwork.SourceBore];
            drillTemplate = source.Find("DrillSocket/AutoDrill");
            // All clones inherit this before activation, even when bought under the player.
            drillTemplate.GetComponent<BoxCollider>().isTrigger = true;
            // Dress the inactive template once. Every purchase keeps the actor's
            // collider and Output socket, as well as the status lamp on the lid.
            var lamp = drillTemplate.Find("Lamp").GetComponent<MeshRenderer>();
            foreach (var part in drillTemplate.GetComponentsInChildren<MeshRenderer>(true))
                part.enabled = part == lamp;
            var model = Instantiate(drillArt, drillTemplate, false).transform;
            model.name = "Model";
            // The motor obscures the screw from above. Its rotating index follows the real auger.
            Stripe(model.Find("Auger"), navy, new Vector3(0, 1.78f, .1f),
                new Vector3(.075f, .02f, .2f));

            // Slots share the same scene name. Order the dressed relays from the source,
            // excluding the filter and the empty demonstration platform.
            var slots = new List<Transform>();
            foreach (Transform slot in transform)
                if (slot.Find("RobotSocket/RobotPenguin")) slots.Add(slot);
            if (freePlacement)
            {
                relayTemplate = slots[0];
                relayArt = slotArt;
                rangePreview = RouteLine("RelayRange", .045f);
                footprintPreview = RouteLine("RelayFootprint", .11f);
                linkPreview = RouteLine("RelayPreview", .075f);
                return;
            }
            if (slots.Count != stations.Length)
                throw new InvalidOperationException("Graybox requires two RobotPenguin positions.");
            slots.Sort((a, b) => (a.position - source.position).sqrMagnitude.CompareTo(
                (b.position - source.position).sqrMagnitude));
            for (int i = 0; i < slots.Count; i++)
                stations[i] = Prepare(slots[i], slotArt);

            // Continue the line across the unused processing stations to the receiver.
            sourceTag = Mark(source.position, aqua);
            sourceTag.name = "RelaySource";
            // The receiver remains next to the sell pad when the relay column
            // moves west. Keep the arrows close to the last robot, out of spawn.
            var route = Vector3.ProjectOnPlane(input.position - Slot(1).position, Vector3.up).normalized;
            stations[1].Forward = Quaternion.LookRotation(Slot(1).InverseTransformDirection(route));
            for (int i = 0; i < 2; i++)
            {
                var arrow = Mark(Slot(1).position + route * (1.25f + i * .85f), mint);
                arrow.rotation = Quaternion.LookRotation(-route);
                arrow.localScale = Vector3.one * .8f;
            }
        }

        Station Prepare(Transform slot, GameObject slotArt)
        {
            var robot = slot.Find("RobotSocket/RobotPenguin");
            var cargo = robot.Find("CargoSocket");
            var sample = cargo.Find("IceCube");
            if (sample) sample.gameObject.SetActive(false);
            robot.GetComponent<BoxCollider>().isTrigger = true;
            robot.gameObject.SetActive(false);
            // Keep the original RobotSocket, including the robot and its live cargo.
            slot.Find("Base").GetComponent<MeshRenderer>().enabled = false;
            slot.Find("Socket").GetComponent<MeshRenderer>().enabled = false;
            var model = Instantiate(slotArt, slot, false).transform;
            model.name = "Model";
            var station = new Station
            {
                Slot = slot, Robot = robot, Cargo = cargo,
                Plus = Instantiate(transform.Find("BuyPad/Symbol"), slot, false),
                Axis = model.Find("Axis"),
                Rim = Stripe(slot, gold, new Vector3(1.04f, .015f, 0),
                    new Vector3(.83f, .025f, .8f)).GetComponent<MeshRenderer>(),
                Left = slot.Find("Axis-1").GetComponent<MeshRenderer>(),
                Right = slot.Find("Axis1").GetComponent<MeshRenderer>()
            };
            station.Plus.localPosition = Vector3.up * .05f;
            station.Plus.localScale = Vector3.one * .75f;
            foreach (var stroke in station.Plus.GetComponentsInChildren<MeshRenderer>(true))
                stroke.sharedMaterial = gold;
            // Keep the two arms of the platform arrow readable beside a loaded robot.
            Stripe(slot, navy, new Vector3(1.04f, .035f, 0), new Vector3(.73f, .05f, .7f));
            slot.gameObject.SetActive(true);
            return station;
        }

        public void Render(WorldState state, float dt) => Render(state, dt, null);

        internal void Render(WorldState state, float dt, RelayPlanning planning)
        {
            // Tag the outer edge of the current source, clear of its output pile.
            if (!freePlacement && markedSource != state.Relays.SourceIndex)
            {
                markedSource = state.Relays.SourceIndex;
                var source = drills[markedSource].Socket;
                var position = source.position - source.forward * 2f;
                sourceTag.SetPositionAndRotation(new Vector3(position.x, 0, position.z),
                    Quaternion.FromToRotation(Vector3.back, source.forward));
            }

            float turn = dt * 540f * (state.Shop.Upgraded ? upgradeFactor : 1f);
            for (int i = 0; i < drills.Length; i++)
            {
                var offer = state.Shop.Get(PurchaseKind.Drill, i);
                var drill = drills[i];
                ShowDeposit(drill.Socket, ref drill.Deposit, offer);
                if (!offer.Owned)
                {
                    if (drill.Model && drill.Model.gameObject.activeSelf)
                        drill.Model.gameObject.SetActive(false);
                    continue;
                }

                if (!drill.Model)
                {
                    drill.Model = i == RelayNetwork.SourceBore ? drillTemplate
                        : Instantiate(drillTemplate, drill.Socket, false);
                    drill.Model.name = "AutoDrill";
                    drill.Auger = drill.Model.Find("Model/Auger");
                    drill.Lamp = drill.Model.Find("Lamp").GetComponent<MeshRenderer>();
                }
                if (!drill.Model.gameObject.activeSelf) drill.Model.gameObject.SetActive(true);
                var bore = state.Bores[i];
                Tint(drill.Lamp, bore.Complete ? mint : bore.Blocked ? orange : aqua);
                if (!bore.Complete && !bore.Blocked && turn > 0)
                    drill.Auger.Rotate(0, turn, 0);
            }

            if (freePlacement)
            {
                RenderFreeRelays(state, planning);
                return;
            }

            // Resolve both poses before sampling a destination socket for a flying cube.
            for (int i = 0; i < stations.Length; i++)
                Pose(stations[i], state.Shop.Get(PurchaseKind.Robot, i), state.Relays.Get(i));
            for (int i = 0; i < stations.Length; i++)
            {
                var relay = state.Relays.Get(i);
                var next = i == 0 || relay.ActiveDirection == RelayDirection.Back
                    ? new RelayEndpoint(RelayEndpointKind.Robot, 1 - i)
                    : new RelayEndpoint(RelayEndpointKind.Receiver);
                ShowCargo(stations[i], relay, CargoDestination(next, state.Relays, stations));
            }
        }

        void Pose(Station station, Offer offer, RelayState relay)
        {
            ShowDeposit(station.Slot, ref station.Deposit, offer);
            station.Plus.gameObject.SetActive(offer.Paid == 0);
            station.Robot.gameObject.SetActive(offer.Owned);
            var facing = relay.Moving ? relay.ActiveDirection : relay.Direction;
            station.Robot.localRotation = facing == RelayDirection.Back
                ? Quaternion.Euler(0, 180, 0) : station.Forward;

            // A cross means no route. Pointing orange arrows distinguish a broken
            // forward link from a cycle (two arrows pointing towards each other).
            bool off = offer.Owned && relay.Direction == RelayDirection.Off;
            var heading = relay.Direction == RelayDirection.Back ? Quaternion.Euler(0, 180, 0)
                : off ? Quaternion.identity : station.Forward;
            // The platform shows the selected route even while the robot finishes
            // a delivery in its previous direction. The side badge stays visible under cargo.
            station.Axis.gameObject.SetActive(!off);
            station.Axis.localRotation = heading;
            var tint = !offer.Owned ? gold : relay.Broken || relay.Cycle ? orange : mint;
            Tint(station.Rim, relay.Blocked ? gold : tint);
            Arm(station.Left, -1);
            Arm(station.Right, 1);

            void Arm(MeshRenderer arm, int side)
            {
                Tint(arm, tint);
                arm.transform.localPosition = new Vector3(1.04f, .085f, 0)
                    + heading * Vector3.right * (off ? 0 : side * .135f);
                arm.transform.localRotation = heading * Quaternion.Euler(0, side * 42, 0);
                arm.transform.localScale = new Vector3(off ? .62f : .48f, .035f, .12f);
            }
        }

        void ShowCargo(Station station, RelayState relay, Vector3 target)
        {
            var cubes = station.Cubes;
            while (cubes.Count < relay.Count)
            {
                var cube = Instantiate(ice, station.Cargo, false);
                cube.GetComponent<BoxCollider>().enabled = false;
                cubes.Add(cube.transform);
            }
            for (int i = 0; i < cubes.Count; i++)
            {
                cubes[i].gameObject.SetActive(i < relay.Count);
                if (i < relay.Count)
                    cubes[i].localPosition = Vector3.up * (.36f * (relay.Count - 1 - i));
            }
            // The head is still in Count until delivery. Animate that cube once,
            // leaving the rest of the stack in place during the transfer.
            if (!relay.Moving) return;
            float t = relay.Progress;
            cubes[0].position = Vector3.Lerp(cubes[0].position, target, t)
                + Vector3.up * (5f * t * (1f - t));
        }

        void RenderFreeRelays(WorldState state, RelayPlanning planning)
        {
            if (planning == null) return;
            while (deployed.Count < state.Relays.Count)
            {
                var slot = Instantiate(relayTemplate, transform, false);
                slot.name = $"PlacedRelay_{deployed.Count + 1}";
                slot.localRotation = Quaternion.identity;
                var station = Prepare(slot, relayArt);
                station.Route = RouteLine($"RobotLink_{deployed.Count + 1}", .10f);
                deployed.Add(station);
            }

            for (int i = 0; i < deployed.Count; i++)
            {
                var station = deployed[i];
                if (i >= state.Relays.Count)
                {
                    station.Slot.gameObject.SetActive(false);
                    station.Route.enabled = false;
                    continue;
                }

                var relay = state.Relays.Get(i);
                var offer = state.Shop.Get(PurchaseKind.Robot, i);
                var origin = RelayPlanning.World(relay.Position);
                station.Slot.gameObject.SetActive(true);
                station.Slot.position = origin;
                ShowDeposit(station.Slot, ref station.Deposit, offer);
                station.Plus.gameObject.SetActive(!offer.Owned && offer.Paid == 0);
                station.Robot.gameObject.SetActive(offer.Owned);
                station.Axis.gameObject.SetActive(false);
                station.Rim.enabled = station.Left.enabled = station.Right.enabled = false;
                var next = relay.ActiveTarget ?? relay.Target;
                if (next.HasValue)
                {
                    Vector3 heading = Vector3.ProjectOnPlane(planning.World(next.Value) - origin, Vector3.up);
                    if (heading.sqrMagnitude > .01f)
                        station.Robot.rotation = Quaternion.LookRotation(heading);
                }

                station.Route.enabled = offer.Owned && relay.Target.HasValue;
                if (station.Route.enabled)
                    Arrow(station.Route, origin, planning.World(relay.Target.Value),
                        relay.RouteIssue != RelayIssue.None ? orange : relay.Blocked ? gold : mint);
            }

            for (int i = 0; i < state.Relays.Count; i++)
            {
                var relay = state.Relays.Get(i);
                var destination = relay.ActiveTarget;
                ShowCargo(deployed[i], relay, destination.HasValue
                    ? CargoDestination(destination.Value, state.Relays, deployed)
                    : input.position);
            }

            foreach (var line in boreLinks.Values) line.enabled = false;
            for (int i = 0; i < drills.Length; i++)
            {
                var target = state.Relays.BoreTarget(i);
                if (!target.HasValue) continue;
                if (!boreLinks.TryGetValue(i, out var line))
                    boreLinks.Add(i, line = RouteLine($"BoreLink_{i + 1}", .10f));
                line.enabled = true;
                Vector3 source = planning.World(new RelayEndpoint(RelayEndpointKind.Bore, i));
                var tint = state.Relays.BoreRouteIssue(state, i) == RelayIssue.None ? mint : orange;
                Arrow(line, source, planning.World(target.Value), tint);
            }

            rangePreview.enabled = planning.Point.HasValue || planning.Source.HasValue;
            footprintPreview.enabled = planning.Point.HasValue;
            linkPreview.enabled = planning.Source.HasValue && planning.Target.HasValue;
            var previewTint = planning.Valid ? aqua : orange;
            if (planning.Point.HasValue)
            {
                Vector3 point = RelayPlanning.World(planning.Point.Value);
                Circle(rangePreview, point, planning.Range, previewTint);
                Circle(footprintPreview, point, RelayPlanning.Footprint, previewTint);
            }
            else if (planning.Source.HasValue)
            {
                Vector3 source = planning.World(planning.Source.Value);
                Circle(rangePreview, source, planning.Range, aqua);
                if (linkPreview.enabled)
                    Arrow(linkPreview, source, planning.World(planning.Target.Value), previewTint);
            }
        }

        Vector3 CargoDestination(RelayEndpoint target, RelayNetwork network, IReadOnlyList<Station> locations)
        {
            if (target.Kind != RelayEndpointKind.Robot || target.Index >= locations.Count)
                return input.position;
            var recipient = network.Get(target.Index);
            int waiting = recipient.Count - (recipient.Moving ? 1 : 0);
            return locations[target.Index].Cargo.position + Vector3.up * (.36f * waiting);
        }

        LineRenderer RouteLine(string key, float width)
        {
            var line = new GameObject(key).AddComponent<LineRenderer>();
            line.transform.SetParent(transform, false);
            line.widthMultiplier = width;
            line.alignment = LineAlignment.View;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.sharedMaterial = aqua;
            line.enabled = false;
            return line;
        }

        static void Circle(LineRenderer line, Vector3 center, float radius, Material material)
        {
            const int segments = 64;
            line.positionCount = segments;
            line.loop = true;
            line.sharedMaterial = material;
            center.y = .105f;
            for (int i = 0; i < segments; i++)
            {
                float angle = i * (2f * Mathf.PI / segments);
                line.SetPosition(i, center + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius);
            }
        }

        static void Arrow(LineRenderer line, Vector3 from, Vector3 to, Material material)
        {
            from.y = to.y = .13f;
            Vector3 forward = (to - from).normalized;
            var side = Vector3.Cross(forward, Vector3.up);
            var tip = Vector3.Lerp(from, to, .70f);
            var baseOfTip = tip - forward * .43f;
            line.positionCount = 6;
            line.sharedMaterial = material;
            line.SetPosition(0, Vector3.Lerp(from, to, .22f));
            line.SetPosition(1, tip);
            line.SetPosition(2, baseOfTip + side * .23f);
            line.SetPosition(3, tip);
            line.SetPosition(4, baseOfTip - side * .23f);
            line.SetPosition(5, tip);
        }

        void ShowDeposit(Transform parent, ref Transform symbol, Offer offer)
        {
            bool show = !offer.Owned && offer.Paid > 0;
            if (show && !symbol)
            {
                symbol = Instantiate(coin, parent, false);
                symbol.name = "Deposit";
                symbol.localPosition = Vector3.up * .25f;
                symbol.rotation = Quaternion.Euler(-28, 0, 0);
                symbol.localScale = Vector3.one * .75f;
            }
            if (symbol) symbol.gameObject.SetActive(show);
        }

        Transform Mark(Vector3 position, Material tint)
        {
            var marker = new GameObject("RelayRoute").transform;
            marker.SetParent(transform, false);
            marker.position = new Vector3(position.x, 0, position.z);
            Stripe(marker, navy, Vector3.up * .035f, new Vector3(.73f, .05f, .7f));
            for (int side = -1; side <= 1; side += 2)
                Stripe(marker, tint, new Vector3(side * .135f, .085f, 0),
                    new Vector3(.48f, .035f, .12f)).localRotation = Quaternion.Euler(0, -42 * side, 0);
            return marker;
        }

        Transform Stripe(Transform parent, Material tint, Vector3 position, Vector3 size)
        {
            var stripe = Instantiate(bar, parent, false);
            stripe.localPosition = position;
            stripe.localScale = size;
            stripe.GetComponent<MeshRenderer>().sharedMaterial = tint;
            return stripe;
        }

        static void Tint(MeshRenderer part, Material tint)
        {
            if (part.sharedMaterial != tint) part.sharedMaterial = tint;
        }
    }
}
