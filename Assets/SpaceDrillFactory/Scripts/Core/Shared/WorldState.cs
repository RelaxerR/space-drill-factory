using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("SpaceDrill.Tests.EditMode")]

namespace SpaceDrill.Core
{
    public enum ItemKind
    {
        Ice = 1
    }

    internal sealed class IceItem
    {
        public long Id { get; }
        public int BoreId { get; }
        public ItemKind Kind => ItemKind.Ice;
        public Container Owner { get; private set; }

        IceItem(long id, int boreId, Container owner)
        {
            Id = id;
            BoreId = boreId;
            Owner = owner;
        }

        internal sealed class Container
        {
            readonly Queue<IceItem> items = new();
            HashSet<IceItem> reserved;

            public int Count => items.Count;
            public IceItem Head => items.Count == 0 ? null : items.Peek();
            public IEnumerable<IceItem> Items
            {
                get
                {
                    foreach (var item in items) yield return item;
                }
            }

            public IceItem Issue(long id, int boreId)
            {
                var item = new IceItem(id, boreId, this);
                items.Enqueue(item);
                return item;
            }

            bool HasSpace(int capacity) => Count + (reserved?.Count ?? 0) < capacity;

            public bool TryReserve(IceItem item, int capacity)
            {
                if (item == null || !HasSpace(capacity)) return false;
                reserved ??= new HashSet<IceItem>();
                return reserved.Add(item);
            }

            public bool ReleaseReservation(IceItem item) => reserved?.Remove(item) == true;

            bool OwnsHead(IceItem item) => item != null && item.Owner == this && Head == item;

            public bool TryMove(IceItem item, Container destination, int capacity)
            {
                if (!OwnsHead(item) || destination == this || !destination.HasSpace(capacity))
                    return false;

                // Allocate destination space before removing the item from this queue.
                destination.items.Enqueue(item);
                items.Dequeue();
                item.Owner = destination;
                return true;
            }

            public bool TryRemove(IceItem item)
            {
                if (!OwnsHead(item)) return false;
                items.Dequeue();
                item.Owner = null;
                return true;
            }
        }
    }

    public sealed class BoreState
    {
        readonly Balance balance;
        decimal remainder;
        internal decimal Rate { get; set; }

        internal readonly IceItem.Container Output = new();

        public int LayerId { get; }
        public int BoreId { get; }
        public int TargetDepth { get; }
        public int Yield { get; }
        public int OutputCapacity { get; }
        public int Depth { get; private set; }
        public int Issued { get; private set; }
        public int OutputCount => Output.Count;
        public bool Complete => Depth == TargetDepth;
        public bool Blocked => !Complete && NextIssued - Issued > OutputCapacity - OutputCount;

        decimal Work => remainder + Rate;
        int NextDepth => (int)Math.Min(TargetDepth, Depth + decimal.Truncate(Work / balance.Hz));
        int NextIssued => (int)((long)Yield * NextDepth / TargetDepth);

        internal BoreState(Balance balance, int layerId, int boreId)
        {
            this.balance = balance;
            Rate = balance.HandRate;
            LayerId = layerId;
            BoreId = boreId;
            (TargetDepth, Yield, OutputCapacity) = balance.BoreValues(layerId, boreId);
        }

        // The caller checks capacity for the entire batch before advancing.
        internal void Advance()
        {
            Issued = NextIssued;
            Depth = NextDepth;
            remainder = Work % balance.Hz;
        }
    }

    public sealed class WorldState
    {
        readonly Balance balance;
        internal readonly IceItem.Container Backpack = new();

        internal long NextItemId = 1;
        internal ItemTimer Pickup;
        internal ItemTimer Sale;
        internal int SaleBatchCount;
        internal int SaleBatchElapsed;

        public int LayerId { get; } = 1;
        public long Tick { get; internal set; }
        public IReadOnlyList<BoreState> Bores { get; }
        public int CompletedCount { get; internal set; }
        public long Coins { get; internal set; }
        public Shop Shop { get; }
        public RelayNetwork Relays { get; }
        public int BackpackCapacity => Shop.BackpackLevel == 0 ? balance.BackpackCapacity
            : balance.BackpackSizes[Shop.BackpackLevel - 1];
        public int BackpackCount => Backpack.Count;

        internal WorldState(Balance balance)
        {
            this.balance = balance;
            Coins = balance.InitialCoins;
            Shop = new Shop(balance);
            Relays = new RelayNetwork(balance);
            var bores = new BoreState[BoreRing.Count];
            for (int i = 0; i < bores.Length; i++)
                bores[i] = new BoreState(balance, LayerId, i);
            Bores = Array.AsReadOnly(bores);
        }

        internal bool TryPickUp(int boreIndex, IceItem item) =>
            !Relays.BoreTransferActive(boreIndex) &&
            Bores[boreIndex].Output.TryMove(item, Backpack, BackpackCapacity);

        internal bool TrySell(IceItem item, IceItem.Container source, out long coins)
        {
            coins = 0;
            if (Coins > long.MaxValue - balance.IcePrice || !source.TryRemove(item))
                return false;

            coins = balance.IcePrice;
            Coins += coins;
            return true;
        }
    }

    // Work on one item never carries over to a different source or a replacement FIFO head.
    internal struct ItemTimer
    {
        long itemId;
        int elapsed;

        public bool Ready(long currentId, int interval)
        {
            if (currentId != itemId)
            {
                itemId = currentId;
                elapsed = 0;
            }

            if (currentId == 0 || ++elapsed < interval)
                return false;

            elapsed = 0;
            return true;
        }
    }
}
