using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace SpaceDrill.Core
{
    // The manual loop consumes only the first layer of the active profile.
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

            return new Balance(hz, Number("layer.1.depth"), Number("layer.1.yield"), Number("mining.hand"),
                Number("capacity.bore"), Number("capacity.backpack"), Ticks("manual.pickup"),
                Ticks("manual.sale"), Number("wallet.initial", 0), Number("sale.ice"));
        }
    }
}
