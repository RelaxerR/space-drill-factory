using System;
using System.Collections.Generic;

namespace SpaceDrill.Core
{
    internal readonly struct IceItem
    {
        public readonly long Id;
        public readonly int BoreId;

        public IceItem(long id, int boreId)
        {
            Id = id;
            BoreId = boreId;
        }
    }

    public sealed class BoreState
    {
        readonly Balance balance;
        decimal remainder;
        internal decimal Rate { get; set; }

        internal readonly Queue<IceItem> Output = new();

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
        readonly Queue<IceItem> backpack = new();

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
        public int BackpackCount => backpack.Count;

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

        internal IceItem BackpackHead => BackpackCount == 0 ? default : backpack.Peek();

        internal bool TryMove(IceItem item, BoreState from)
        {
            if (BackpackCount >= BackpackCapacity || from.OutputCount == 0 ||
                from.Output.Peek().Id != item.Id)
                return false;

            backpack.Enqueue(from.Output.Dequeue());
            return true;
        }

        internal bool TrySell(IceItem item)
        {
            if (BackpackCount == 0 || BackpackHead.Id != item.Id)
                return false;

            long total = checked(Coins + balance.IcePrice);
            backpack.Dequeue();
            Coins = total;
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
