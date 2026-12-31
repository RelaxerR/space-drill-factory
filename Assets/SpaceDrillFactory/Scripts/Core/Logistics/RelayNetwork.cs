using System;
using System.Collections.Generic;

namespace SpaceDrill.Core
{
    public enum RelayDirection { Off, Forward, Back }

    public sealed class RelayState
    {
        internal readonly Queue<IceItem> Cargo = new();
        readonly int transferTicks;
        int remaining;

        public int Count => Cargo.Count;
        public RelayDirection Direction { get; internal set; }
        public RelayDirection ActiveDirection { get; private set; }
        public bool Moving => ActiveDirection != RelayDirection.Off || Transfer.Moving;
        public bool Blocked => Count > 0 && !Moving;
        public bool Cycle { get; internal set; }
        public bool Broken { get; internal set; }
        public float Progress => Transfer.Moving ? Transfer.Progress(transferTicks)
            : Moving ? 1f - (float)remaining / transferTicks : 0f;

        public RelayPosition Position { get; internal set; }
        public RelayEndpoint? Target { get; internal set; }
        public RelayEndpoint? ActiveTarget => Transfer.Target;
        public RelayIssue RouteIssue { get; internal set; }
        internal RelayTransfer Transfer;
        internal int IncomingReservations;

        internal RelayState(int transferTicks) => this.transferTicks = transferTicks;

        // Only this transfer can dequeue the head. Reconfiguration leaves it in place.
        internal bool Start()
        {
            if (Moving || Count == 0) return false;
            ActiveDirection = Direction;
            remaining = transferTicks;
            return true;
        }

        internal bool Finish()
        {
            if (!Moving || --remaining > 0) return false;
            ActiveDirection = RelayDirection.Off;
            return true;
        }
    }

    // Fixed layout: nearby bore -> 0 -> 1 -> receiver. A return link can only
    // form a cycle or a dead end, so no new transfer starts on that link.
    public sealed partial class RelayNetwork
    {
        public const int SourceBore = BoreRing.Count - 1;
        public int SourceIndex { get; private set; } = SourceBore;

        readonly Balance balance;
        readonly RelayState first;
        readonly RelayState second;

        public RelayNetwork(Balance balance)
        {
            this.balance = balance ?? throw new ArgumentNullException(nameof(balance));
            first = new RelayState(balance.TransferTicks);
            second = new RelayState(balance.TransferTicks);
        }

        public RelayState Get(int index) => FreePlacement ? placedRobots[index] : index switch
        {
            0 => first,
            1 => second,
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };

        static bool Installed(WorldState world, int slot) => world.Shop.Get(PurchaseKind.Robot, slot).Owned;

        static int Priority(WorldState world, int index)
        {
            var bore = world.Bores[index];
            if (bore.OutputCount > 0) return 3;
            if (bore.Complete) return 0;
            return world.Shop.Get(PurchaseKind.Drill, index).Owned ? 2 : 1;
        }

        void SelectSource(WorldState world)
        {
            // Keep 99 until depleted. After that an idle neighbour must not
            // strand cargo at the other neighbour across the ring seam.
            var current = world.Bores[SourceIndex];
            if (current.OutputCount > 0 || (SourceIndex == SourceBore && !current.Complete)) return;
            int left = Priority(world, SourceBore - 1);
            int right = Priority(world, 0);
            if (left > right) SourceIndex = SourceBore - 1;
            else if (right > left) SourceIndex = 0;
            else if (left > 0 && SourceIndex == SourceBore) SourceIndex = SourceBore - 1;
        }

        internal void Configure(WorldState world, int slot, RelayDirection direction)
        {
            if (slot < 0 || slot > 1 || !Installed(world, slot)) return;
            if (direction == RelayDirection.Off || direction == RelayDirection.Forward ||
                (slot == 1 && direction == RelayDirection.Back))
                Get(slot).Direction = direction;
        }

        internal void Finish(WorldState world, Action<GameEventKind, IceItem, int> emit)
        {
            if (FreePlacement)
            {
                FinishPlacedTransfers(world, emit);
                return;
            }

            if (second.Finish())
            {
                long total = checked(world.Coins + balance.IcePrice);
                var item = second.Cargo.Dequeue();
                world.Coins = total;
                emit(GameEventKind.RelaySold, item, -1);
            }

            // The first relay is the only writer to the second queue. Its active
            // transfer reserves the free place until delivery, even if rerouted.
            if (first.Finish() && Installed(world, 1))
            {
                var item = first.Cargo.Dequeue();
                second.Cargo.Enqueue(item);
                emit(GameEventKind.CargoReceive, item, 1);
            }
        }

        internal void Start(WorldState world, Action<GameEventKind, IceItem, int> emit)
        {
            if (FreePlacement)
            {
                StartPlacedTransfers(world, emit);
                return;
            }

            SelectSource(world);
            bool hasFirst = Installed(world, 0);
            bool hasSecond = Installed(world, 1);
            bool toSecond = hasFirst && first.Direction == RelayDirection.Forward;
            bool toReceiver = hasSecond && second.Direction == RelayDirection.Forward;
            bool cycle = toSecond && hasSecond && second.Direction == RelayDirection.Back;
            first.Cycle = second.Cycle = cycle;
            first.Broken = hasFirst && !cycle && (!toSecond || !toReceiver);
            second.Broken = hasSecond && !cycle && !toReceiver;

            // Release follows the start of the flight. Ownership stays in the FIFO until delivery.
            if (toReceiver && second.Start())
                emit(GameEventKind.CargoRelease, second.Cargo.Peek(), 1);
            if (!toSecond || cycle) return;

            var source = world.Bores[SourceIndex];
            if (first.Count < balance.RobotCapacity && source.OutputCount > 0)
            {
                var item = source.Output.Dequeue();
                first.Cargo.Enqueue(item);
                emit(GameEventKind.CargoReceive, item, 0);
                if (source.Complete && source.OutputCount == 0) SelectSource(world);
            }

            // An installed but unconfigured receiver can still buffer cargo.
            if (hasSecond && second.Count < balance.RobotCapacity && first.Start())
                emit(GameEventKind.CargoRelease, first.Cargo.Peek(), 0);
        }
    }
}
