using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("SpaceDrill.Tests.EditMode")]

namespace SpaceDrill.Core
{
    public enum ItemKind
    {
        Ice = 1,
        IronOre = 2,
        CopperOre = 3,
        BioSample = 4
    }

    internal sealed class Item
    {
        public long Id { get; }
        public int BoreId { get; }
        public ItemKind Kind { get; }
        public Container Owner { get; private set; }

        Item(long id, int boreId, ItemKind kind, Container owner)
        {
            Id = id;
            BoreId = boreId;
            Kind = kind;
            Owner = owner;
        }

        internal sealed class Container
        {
            readonly Queue<Item> items = new();
            HashSet<Item> reserved;

            public int Count => items.Count;
            public Item Head => items.Count == 0 ? null : items.Peek();
            public IEnumerable<Item> Items
            {
                get
                {
                    foreach (var item in items) yield return item;
                }
            }

            public Item Issue(long id, int boreId, ItemKind kind)
            {
                var item = new Item(id, boreId, kind, this);
                items.Enqueue(item);
                return item;
            }

            bool HasSpace(int capacity) => Count + (reserved?.Count ?? 0) < capacity;

            public bool TryReserve(Item item, int capacity)
            {
                if (item == null || !HasSpace(capacity)) return false;
                reserved ??= new HashSet<Item>();
                return reserved.Add(item);
            }

            public bool ReleaseReservation(Item item) => reserved?.Remove(item) == true;

            bool OwnsHead(Item item) => item != null && item.Owner == this && Head == item;

            public bool TryMove(Item item, Container destination, int capacity)
            {
                if (!OwnsHead(item) || destination == this || !destination.HasSpace(capacity))
                    return false;

                // Allocate destination space before removing the item from this queue.
                destination.items.Enqueue(item);
                items.Dequeue();
                item.Owner = destination;
                return true;
            }

            public Item TryTransformIce(Container destination, long id, ItemKind kind)
            {
                var ice = Head;
                if (ice?.Kind != ItemKind.Ice || !OwnsHead(ice) ||
                    destination == this || !destination.HasSpace(1))
                    return null;

                // Create the result in its only container before retiring the input.
                var result = destination.Issue(id, ice.BoreId, kind);
                items.Dequeue();
                ice.Owner = null;
                return result;
            }

            public bool TryRemove(Item item)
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

        internal readonly Item.Container Output = new();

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
        internal readonly Item.Container Backpack = new();

        long nextItemId = 1;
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

        internal Item IssueIce(BoreState bore)
        {
            long followingId = checked(nextItemId + 1);
            var item = bore.Output.Issue(nextItemId, bore.BoreId, ItemKind.Ice);
            nextItemId = followingId;
            return item;
        }

        internal Item CompletePurification(Item.Container processing, Item.Container pending, ItemKind kind)
        {
            long followingId = checked(nextItemId + 1);
            var result = processing.TryTransformIce(pending, nextItemId, kind);
            if (result == null) throw new InvalidOperationException("Invalid purifier completion state.");

            nextItemId = followingId;
            return result;
        }

        internal bool TryPickUp(int boreIndex, Item item) =>
            item?.Kind == ItemKind.Ice && !Relays.BoreTransferActive(boreIndex) &&
            Bores[boreIndex].Output.TryMove(item, Backpack, BackpackCapacity);

        internal bool TrySell(Item item, Item.Container source, out long coins)
        {
            coins = 0;
            if (item?.Kind != ItemKind.Ice || Coins > long.MaxValue - balance.IcePrice || !source.TryRemove(item))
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
