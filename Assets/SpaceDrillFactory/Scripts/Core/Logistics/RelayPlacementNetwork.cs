using System;
using System.Collections.Generic;

namespace SpaceDrill.Core
{
    public sealed partial class RelayNetwork
    {
        // Stable robot indices are never recycled while the layer is active.
        // The limit leaves room for a full-width relay on the current ring.
        public const int PlacementLimit = BoreRing.Count;
        public const float DefaultRange = 4.5f;
        public const float FootprintDiameter = 1.4f;
        const float BoreClearance = 1.6f;
        const float ReceiverClearance = 1.45f;

        struct BoreRoute
        {
            public RelayEndpoint? Target;
            public RelayTransfer Transfer;
            public IceItem InFlightItem;
        }

        readonly List<RelayState> placedRobots = new();
        readonly BoreRoute[] boreRoutes = new BoreRoute[BoreRing.Count];
        RelayPosition[] boreAnchors;
        RelayPosition receiverAnchor;
        Func<RelayPosition, bool> canPlace;

        public bool FreePlacement => boreAnchors != null;
        public float Range { get; private set; } = DefaultRange;
        public int Count => FreePlacement ? placedRobots.Count : 2;
        public RelayIssue LastPlacementIssue { get; private set; }
        public RelayIssue LastRouteIssue { get; private set; }

        public RelayEndpoint? BoreTarget(int bore) => boreRoutes[bore].Target;

        public RelayIssue BoreRouteIssue(WorldState world, int bore) =>
            PathIssue(world, new RelayEndpoint(RelayEndpointKind.Bore, bore));

        internal void ConfigureGeometry(IReadOnlyList<RelayPosition> bores, RelayPosition receiver,
            float range, Func<RelayPosition, bool> canPlace)
        {
            if (bores == null || bores.Count != BoreRing.Count)
                throw new ArgumentException("Each bore needs an anchor.", nameof(bores));
            if (!receiver.IsFinite) throw new ArgumentOutOfRangeException(nameof(receiver));
            if (!(range > 0f) || float.IsInfinity(range))
                throw new ArgumentOutOfRangeException(nameof(range));

            var anchors = new RelayPosition[BoreRing.Count];
            for (int i = 0; i < anchors.Length; i++)
            {
                if (!bores[i].IsFinite) throw new ArgumentException("Invalid bore anchor.", nameof(bores));
                anchors[i] = bores[i];
            }

            boreAnchors = anchors;
            receiverAnchor = receiver;
            Range = range;
            this.canPlace = canPlace;
        }

        public RelayIssue PreviewPlacement(WorldState world, int slot, RelayPosition position)
        {
            if (!FreePlacement || slot < 0 || slot > placedRobots.Count) return RelayIssue.Unplaced;
            if (slot >= PlacementLimit) return RelayIssue.Limit;
            if (slot < placedRobots.Count && Installed(world, slot)) return RelayIssue.Occupied;
            if (!position.IsFinite || (canPlace != null && !canPlace(position)))
                return RelayIssue.BlockedPlacement;

            if (Overlap(position, receiverAnchor, ReceiverClearance)) return RelayIssue.Occupied;
            foreach (var anchor in boreAnchors)
                if (Overlap(position, anchor, BoreClearance)) return RelayIssue.Occupied;
            for (int i = 0; i < placedRobots.Count; ++i)
                if (i != slot && Overlap(position, placedRobots[i].Position, FootprintDiameter))
                    return RelayIssue.Occupied;
            return RelayIssue.None;
        }

        static bool Overlap(RelayPosition first, RelayPosition second, float distance) =>
            first.SquaredDistance(second) < (double)distance * distance;

        internal bool CanPayRobot(int index) => index >= 0 && index < placedRobots.Count &&
            (canPlace == null || canPlace(placedRobots[index].Position));

        internal bool BoreTransferActive(int index) => FreePlacement && index >= 0 &&
            boreRoutes[index].Transfer.Moving;

        public RelayIssue PreviewRoute(WorldState world, RelayEndpoint source, RelayEndpoint? target)
        {
            if (source.Kind == RelayEndpointKind.Receiver || !HasEndpoint(world, source))
                return RelayIssue.InvalidSource;
            if (!target.HasValue) return RelayIssue.None;
            var issue = LinkIssue(world, source, target.Value);
            if (issue != RelayIssue.None) return issue;

            // Route building may start at either end of the chain. Reject a loop,
            // but accept an individual leg while the remaining legs are unset.
            var next = target;
            for (int remaining = placedRobots.Count + 1; next.HasValue; --remaining)
            {
                if (next.Value == source || remaining == 0) return RelayIssue.Cycle;
                next = TargetOf(next.Value);
            }
            return RelayIssue.None;
        }

        internal void ApplyCommands(WorldState world, RelayPlacement? placement, RelayLink? link)
        {
            if (placement.HasValue)
            {
                var command = placement.Value;
                LastPlacementIssue = PreviewPlacement(world, command.Slot, command.Position);
                if (LastPlacementIssue == RelayIssue.None)
                {
                    if (command.Slot == placedRobots.Count)
                        placedRobots.Add(new RelayState(balance.TransferTicks));
                    placedRobots[command.Slot].Position = command.Position;
                }
            }

            if (link.HasValue)
            {
                var command = link.Value;
                LastRouteIssue = PreviewRoute(world, command.Source, command.Target);
                if (LastRouteIssue == RelayIssue.None)
                {
                    if (command.Source.Kind == RelayEndpointKind.Bore)
                        boreRoutes[command.Source.Index].Target = command.Target;
                    else placedRobots[command.Source.Index].Target = command.Target;
                }
            }
        }

        bool HasEndpoint(WorldState world, RelayEndpoint node) => node.Kind switch
        {
            RelayEndpointKind.Bore => node.Index >= 0 && node.Index < BoreRing.Count && FreePlacement,
            RelayEndpointKind.Robot => node.Index >= 0 && node.Index < placedRobots.Count &&
                Installed(world, node.Index),
            RelayEndpointKind.Receiver => node.Index == 0 && FreePlacement,
            _ => false
        };

        RelayPosition PositionOf(RelayEndpoint node) => node.Kind switch
        {
            RelayEndpointKind.Bore => boreAnchors[node.Index],
            RelayEndpointKind.Robot => placedRobots[node.Index].Position,
            _ => receiverAnchor
        };

        RelayEndpoint? TargetOf(RelayEndpoint node) => node.Kind switch
        {
            RelayEndpointKind.Bore => boreRoutes[node.Index].Target,
            RelayEndpointKind.Robot => placedRobots[node.Index].Target,
            _ => null
        };

        RelayIssue LinkIssue(WorldState world, RelayEndpoint source, RelayEndpoint target)
        {
            if (target.Kind == RelayEndpointKind.Bore || !HasEndpoint(world, target) ||
                (source.Kind == RelayEndpointKind.Bore && target.Kind != RelayEndpointKind.Robot))
                return RelayIssue.InvalidTarget;
            if (source == target) return RelayIssue.Cycle;
            return PositionOf(source).SquaredDistance(PositionOf(target)) > (double)Range * Range
                ? RelayIssue.TooFar : RelayIssue.None;
        }

        RelayIssue PathIssue(WorldState world, RelayEndpoint start)
        {
            if (!HasEndpoint(world, start) || start.Kind == RelayEndpointKind.Receiver)
                return RelayIssue.InvalidSource;
            var node = start;
            for (int steps = 0; steps <= placedRobots.Count; ++steps)
            {
                var target = TargetOf(node);
                if (!target.HasValue) return RelayIssue.Disconnected;
                var issue = LinkIssue(world, node, target.Value);
                if (issue != RelayIssue.None) return issue;
                node = target.Value;
                if (node.Kind == RelayEndpointKind.Receiver) return RelayIssue.None;
            }
            return RelayIssue.Cycle;
        }

        void StartPlacedTransfers(WorldState world, Action<GameEventKind, IceItem, int, long> emit)
        {
            for (int i = 0; i < placedRobots.Count; ++i)
            {
                var relay = placedRobots[i];
                var source = new RelayEndpoint(RelayEndpointKind.Robot, i);
                relay.RouteIssue = Installed(world, i) ? PathIssue(world, source) : RelayIssue.Unplaced;
                relay.Broken = relay.RouteIssue != RelayIssue.None;
                relay.Cycle = relay.RouteIssue == RelayIssue.Cycle;
                var item = relay.Cargo.Head;
                if (relay.RouteIssue != RelayIssue.None || relay.Moving || item == null ||
                    !Reserve(relay.Target.Value, item))
                    continue;

                relay.InFlightItem = item;
                relay.Transfer.Start(relay.Target.Value, balance.TransferTicks);
                emit(GameEventKind.CargoRelease, item, i, 0);
            }

            for (int i = 0; i < boreRoutes.Length; ++i)
            {
                ref var bore = ref boreRoutes[i];
                var item = world.Bores[i].Output.Head;
                if (!bore.Target.HasValue || bore.Transfer.Moving || item == null ||
                    PathIssue(world, new RelayEndpoint(RelayEndpointKind.Bore, i)) != RelayIssue.None ||
                    !Reserve(bore.Target.Value, item))
                    continue;

                bore.InFlightItem = item;
                bore.Transfer.Start(bore.Target.Value, balance.TransferTicks);
            }
        }

        bool Reserve(RelayEndpoint target, IceItem item) => target.Kind != RelayEndpointKind.Robot ||
            placedRobots[target.Index].Cargo.TryReserve(item, balance.RobotCapacity);

        void FinishPlacedTransfers(WorldState world, Action<GameEventKind, IceItem, int, long> emit)
        {
            for (int i = 0; i < placedRobots.Count; ++i)
            {
                var relay = placedRobots[i];
                var target = relay.Transfer.Advance();
                if (!target.HasValue) continue;

                var item = relay.InFlightItem;
                relay.InFlightItem = null;
                Deliver(world, new RelayEndpoint(RelayEndpointKind.Robot, i), target.Value, relay.Cargo, item, emit);
            }

            for (int i = 0; i < boreRoutes.Length; ++i)
            {
                ref var bore = ref boreRoutes[i];
                var target = bore.Transfer.Advance();
                if (!target.HasValue) continue;

                var item = bore.InFlightItem;
                bore.InFlightItem = null;
                Deliver(world, new RelayEndpoint(RelayEndpointKind.Bore, i), target.Value, world.Bores[i].Output, item, emit);
            }
        }

        void Deliver(WorldState world, RelayEndpoint source, RelayEndpoint target, IceItem.Container cargo,
            IceItem item, Action<GameEventKind, IceItem, int, long> emit)
        {
            IceItem.Container destination = null;
            if (target.Kind == RelayEndpointKind.Robot)
            {
                if (target.Index < 0 || target.Index >= placedRobots.Count) return;
                destination = placedRobots[target.Index].Cargo;
                if (!destination.ReleaseReservation(item)) return;
            }

            // Complete against the address reserved at dispatch, even after editing the arrow.
            if (!HasEndpoint(world, source) || LinkIssue(world, source, target) != RelayIssue.None)
                return;

            if (destination != null)
            {
                if (cargo.TryMove(item, destination, balance.RobotCapacity))
                    emit(GameEventKind.CargoReceive, item, target.Index, 0);
            }
            else if (world.TrySell(item, cargo, out long coins))
                emit(GameEventKind.RelaySold, item, -1, coins);
        }
    }
}
