using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace SpaceDrill.Core
{
    // The prototype uses the first layer and the active equipment profile.
    public sealed class Balance
    {
        public int Hz { get; }
        public int Depth { get; }
        public int Yield { get; }
        public int HandRate { get; }
        public int BoreCapacity { get; }
        public int BackpackCapacity { get; }
        public int PickupTicks { get; }
        public int SaleTicks { get; }
        public int InitialCoins { get; }
        public int IcePrice { get; }

        public float Pitch { get; private set; }
        public IReadOnlyList<int> BackpackCosts { get; private set; } = Array.Empty<int>();
        public IReadOnlyList<int> BackpackSizes { get; private set; } = Array.Empty<int>();
        public int PaymentRate { get; private set; }
        public int DrillBase { get; private set; }
        public int RobotBase { get; private set; }
        public int FilterBase { get; private set; }
        public decimal DrillGrowth { get; private set; }
        public decimal RobotGrowth { get; private set; }
        public decimal FilterGrowth { get; private set; }
        public decimal DrillRefund { get; private set; }
        public int DrillUpgradeCost { get; private set; }
        public decimal DrillFactor { get; private set; }
        public int DrillRate { get; private set; }
        public int RobotCapacity { get; private set; }
        public int TransferTicks { get; private set; }

        // Manual-only test fixtures have no payment rate and cannot buy machines.
        public Balance(int hz, int depth, int yield, int handRate, int boreCapacity,
            int backpackCapacity, int pickupTicks, int saleTicks, int initialCoins, int icePrice)
        {
            if (hz <= 0) throw new ArgumentOutOfRangeException(nameof(hz));
            if (depth <= 0) throw new ArgumentOutOfRangeException(nameof(depth));
            if (yield <= 0) throw new ArgumentOutOfRangeException(nameof(yield));
            if (handRate <= 0) throw new ArgumentOutOfRangeException(nameof(handRate));
            if (backpackCapacity <= 0) throw new ArgumentOutOfRangeException(nameof(backpackCapacity));
            if (pickupTicks <= 0) throw new ArgumentOutOfRangeException(nameof(pickupTicks));
            if (saleTicks <= 0) throw new ArgumentOutOfRangeException(nameof(saleTicks));
            if (initialCoins < 0) throw new ArgumentOutOfRangeException(nameof(initialCoins));
            if (icePrice <= 0) throw new ArgumentOutOfRangeException(nameof(icePrice));

            long maxStep = Math.Min(depth, (handRate + (long)hz - 1) / hz);
            if ((maxStep * yield + depth - 1) / depth > boreCapacity)
                throw new ArgumentOutOfRangeException(nameof(boreCapacity), "One tick must fit an empty output.");

            Hz = hz;
            Depth = depth;
            Yield = yield;
            HandRate = handRate;
            BoreCapacity = boreCapacity;
            BackpackCapacity = backpackCapacity;
            PickupTicks = pickupTicks;
            SaleTicks = saleTicks;
            InitialCoins = initialCoins;
            IcePrice = icePrice;
        }

        public static Balance Parse(string csv)
        {
            using var reader = new StringReader(csv);
            if (reader.ReadLine()?.TrimStart('\uFEFF') != "profile,key,value,unit,constraint,source,status")
                throw new FormatException("Invalid Balance.csv header.");

            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            string profile = null;
            while (reader.ReadLine() is string row)
            {
                if (string.IsNullOrWhiteSpace(row)) continue;
                var cells = row.Split(',');
                if (cells.Length < 3 || cells[0].Length == 0 || cells[1].Length == 0)
                    throw new FormatException($"Invalid balance row: {row}");
                profile ??= cells[0];
                if (profile != cells[0] || !values.TryAdd(cells[1], cells[2]))
                    throw new FormatException($"Mixed profiles or duplicate key: {cells[1]}");
            }

            int Number(string key, int min = 1)
            {
                if (!values.TryGetValue(key, out var raw) ||
                    !int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out int n) || n < min)
                    throw new FormatException($"Missing or invalid {key}");
                return n;
            }

            decimal Ratio(string key, bool refund = false)
            {
                if (!values.TryGetValue(key, out var raw) ||
                    !decimal.TryParse(raw, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var n)
                    || (refund ? n <= 0 || n >= 1 : n <= 1))
                    throw new FormatException($"Missing or invalid {key}");
                return n;
            }

            int hz = Number("simulation.hz");
            int Ticks(string key)
            {
                if (!values.TryGetValue(key, out var raw) ||
                    !decimal.TryParse(raw, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var s)
                    || s <= 0 || s > int.MaxValue / (decimal)hz)
                    throw new FormatException($"Missing or invalid {key}");
                return (int)decimal.Ceiling(s * hz);
            }

            if (Number("layer.bores") != BoreRing.Count)
                throw new FormatException("layer.bores does not match the ring.");

            var profileData = new Balance(hz, Number("layer.1.depth"), Number("layer.1.yield"), Number("mining.hand"),
                Number("capacity.bore"), Number("capacity.backpack"), Ticks("manual.pickup"),
                Ticks("manual.sale"), Number("wallet.initial", 0), Number("sale.ice"))
            {
                Pitch = Number("layer.bore.pitch"),
                BackpackCosts = Array.AsReadOnly(new[] { Number("backpack.1.cost"), Number("backpack.2.cost"), Number("backpack.3.cost") }),
                BackpackSizes = Array.AsReadOnly(new[] { Number("backpack.1.capacity"), Number("backpack.2.capacity"), Number("backpack.3.capacity") }),
                PaymentRate = Number("payment.rate"),
                DrillBase = Number("drill.base"),
                RobotBase = Number("robot.base"),
                FilterBase = Number("filter.base"),
                DrillGrowth = Ratio("drill.growth"),
                RobotGrowth = Ratio("robot.growth"),
                FilterGrowth = Ratio("filter.growth"),
                DrillRefund = Ratio("drill.refund", true),
                DrillUpgradeCost = Number("speed.drill.1.cost"),
                DrillFactor = Ratio("speed.drill.1.factor"),
                DrillRate = Number("mining.drill"),
                RobotCapacity = Number("robot.capacity", 2),
                TransferTicks = Ticks("robot.transfer")
            };
            int previous = profileData.BackpackCapacity;
            foreach (int size in profileData.BackpackSizes)
            {
                if (size <= previous) throw new FormatException("Backpack upgrades must increase capacity.");
                previous = size;
            }
            decimal fastest = profileData.DrillRate * profileData.DrillFactor;
            decimal step = Math.Min(profileData.Depth, decimal.Ceiling(fastest / hz));
            if (decimal.Ceiling(step * profileData.Yield / profileData.Depth) > profileData.BoreCapacity)
                throw new FormatException("One upgraded drill step must fit an empty output.");
            return profileData;
        }
    }
}
