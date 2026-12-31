using System;
using System.Collections.Generic;
using System.Numerics;

namespace SpaceDrill.Core
{
    public enum PurchaseKind { None, Drill, Robot, Filter, DrillSpeed, Backpack }

    public readonly struct Offer
    {
        public long Price { get; }
        public long Paid { get; }
        public long Id { get; }
        public bool Owned => Id > 0;

        internal Offer(long price, long paid, long id)
        {
            Price = price;
            Paid = paid;
            Id = id;
        }
    }

    public sealed class Shop
    {
        struct Slot
        {
            public long Price, Paid, Id, Refund;
            public int Remainder;
            public long PaymentTotal;
            public int PaymentElapsed;
        }

        sealed class Category
        {
            public readonly Slot[] Slots;
            public readonly long[] Prices;
            public int ReservedOrOwned;

            public Category(IReadOnlyList<int> levelCosts)
            {
                // Each upgrade has a fixed quote, independent of equipment ordinals.
                Slots = new Slot[levelCosts.Count];
                Prices = Array.Empty<long>();
                for (int i = 0; i < Slots.Length; i++)
                    Slots[i].Price = levelCosts[i];
            }

            public Category(int count, int basePrice, decimal growth)
            {
                Slots = new Slot[count];
                Prices = new long[count];

                // Keep the power exact. Round only the final quote for each ordinal.
                var (factor, scale) = Fraction(growth);
                BigInteger numerator = basePrice, denominator = 1;
                for (int i = 0; i < count; i++)
                {
                    // Conversion rejects a profile whose prices cannot fit the wallet.
                    Prices[i] = (long)((numerator + denominator - 1) / denominator);
                    numerator *= factor;
                    denominator *= scale;
                }
            }

            public bool Contains(int index) => index >= 0 && index < Slots.Length;
        }

        readonly Balance balance;
        readonly Category drills, filters, upgrade, backpack;
        Category robots;
        long lastId;

        public bool Upgraded => upgrade.Slots[0].Id > 0;
        public bool BackpackMaxed => BackpackLevel == backpack.Slots.Length;
        public int BackpackLevel { get; private set; }

        public Shop(Balance balance)
        {
            this.balance = balance ?? throw new ArgumentNullException(nameof(balance));
            drills = new Category(BoreRing.Count, balance.DrillBase, balance.DrillGrowth);
            robots = new Category(2, balance.RobotBase, balance.RobotGrowth);
            filters = new Category(2, balance.FilterBase, balance.FilterGrowth);
            upgrade = new Category(1, balance.DrillUpgradeCost, 1m);
            backpack = new Category(balance.BackpackCosts);
        }

        internal void EnableFreeRobotOffers() =>
            robots = new Category(RelayNetwork.PlacementLimit, balance.RobotBase, balance.RobotGrowth);

        static (BigInteger, BigInteger) Fraction(decimal value)
        {
            BigInteger scale = 1;
            while (value != decimal.Truncate(value))
            {
                value *= 10;
                scale *= 10;
            }
            return ((BigInteger)value, scale);
        }

        Category Find(PurchaseKind kind) => kind switch
        {
            PurchaseKind.Drill => drills,
            PurchaseKind.Robot => robots,
            PurchaseKind.Filter => filters,
            PurchaseKind.DrillSpeed => upgrade,
            PurchaseKind.Backpack => backpack,
            _ => null
        };

        public Offer Get(PurchaseKind kind, int index)
        {
            var category = Find(kind) ?? throw new ArgumentOutOfRangeException(nameof(kind));
            if (!category.Contains(index)) throw new ArgumentOutOfRangeException(nameof(index));

            var slot = category.Slots[index];
            long price = slot.Price > 0 ? slot.Price : category.Prices[category.ReservedOrOwned];
            return new Offer(price, slot.Paid, slot.Id);
        }

        public long Refund(int boreIndex)
        {
            if (!drills.Contains(boreIndex)) throw new ArgumentOutOfRangeException(nameof(boreIndex));
            return drills.Slots[boreIndex].Refund;
        }

        public int StrandedDrill(WorldState world)
        {
            for (int i = 0; i < drills.Slots.Length; i++)
            {
                ref var slot = ref drills.Slots[i];
                if (slot.Paid > 0 && slot.Id == 0 && world.Bores[i].Complete)
                    return i;
            }
            return -1;
        }

        internal void Step(WorldState world, PurchaseKind kind, int index)
        {
            var category = Find(kind);
            if (category == null || !category.Contains(index) ||
                (kind == PurchaseKind.Backpack && index != BackpackLevel) ||
                (kind == PurchaseKind.Drill && world.Bores[index].Complete))
                return;

            ref var slot = ref category.Slots[index];
            if (slot.Id > 0) return;

            if (kind == PurchaseKind.Drill && slot.Paid == 0)
            {
                int source = StrandedDrill(world);
                if (source >= 0)
                {
                    // Move the same reservation, including its fractional payment progress.
                    slot = drills.Slots[source];
                    drills.Slots[source] = default;
                }
            }
            if (world.Coins <= 0)
            {
                slot.PaymentTotal = 0;
                slot.PaymentElapsed = 0;
                return;
            }

            long price = slot.Price > 0 ? slot.Price : category.Prices[category.ReservedOrOwned];
            long amount = balance.PaymentTicks > 0
                ? TimedPayment(ref slot, price - slot.Paid, world.Coins)
                : RatePayment(ref slot, price - slot.Paid, world.Coins);
            if (amount == 0) return;

            if (slot.Price == 0)
            {
                slot.Price = price;
                category.ReservedOrOwned++;
            }

            world.Coins -= amount;
            slot.Paid += amount;
            if (slot.Paid < slot.Price) return;

            slot.Id = checked(++lastId);
            if (kind == PurchaseKind.Backpack)
                BackpackLevel++;
            if (kind == PurchaseKind.Drill)
            {
                var (factor, scale) = Fraction(balance.DrillRefund);
                slot.Refund = (long)(slot.Paid * factor / scale);
            }
        }

        long TimedPayment(ref Slot slot, long remaining, long coins)
        {
            // Until the first debit, another transaction can change the quote.
            // Start a fresh interval when returning to a different quote.
            if (slot.PaymentTotal == 0 || (slot.Paid == 0 && slot.PaymentTotal != remaining))
            {
                slot.PaymentTotal = remaining;
                slot.PaymentElapsed = 0;
            }

            long total = slot.PaymentTotal;
            long target = FixedDuration.TotalThrough(total, ++slot.PaymentElapsed, balance.PaymentTicks);
            long amount = Math.Min(coins, target - (total - remaining));

            if (amount == coins || amount == remaining)
            {
                slot.PaymentTotal = 0;
                slot.PaymentElapsed = 0;
            }
            return amount;
        }

        long RatePayment(ref Slot slot, long remaining, long coins)
        {
            long work = (long)slot.Remainder + balance.PaymentRate;
            slot.Remainder = (int)(work % balance.Hz);
            return Math.Min(remaining, Math.Min(coins, work / balance.Hz));
        }

        internal bool Sell(WorldState world, int index, long expectedId)
        {
            if (!drills.Contains(index) || expectedId <= 0 || drills.Slots[index].Id != expectedId)
                return false;

            world.Coins = checked(world.Coins + drills.Slots[index].Refund);
            drills.Slots[index] = default;
            drills.ReservedOrOwned--;
            return true;
        }
    }
}
