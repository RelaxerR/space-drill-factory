using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace SpaceDrill.Core
{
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
        public bool SellsInBatches { get; private set; }
        public int InitialCoins { get; }
        public int IcePrice { get; }

        public float Pitch { get; private set; }
        public IReadOnlyList<int> BackpackCosts { get; private set; } = Array.Empty<int>();
        public IReadOnlyList<int> BackpackSizes { get; private set; } = Array.Empty<int>();
        public int PaymentRate { get; private set; }
        public int PaymentTicks { get; private set; }
        public float RelayRange { get; private set; } = 4.5f;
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

        int? tutorialBore;
        (int Depth, int Yield, int Capacity) tutorial;
        (int Depth, int Yield, int Capacity)? secondLayer;

        internal (int Depth, int Yield, int Capacity) BoreValues(int layer, int bore)
        {
            if (layer == 1 && bore == tutorialBore)
                return tutorial;
            if (layer == 2 && secondLayer.HasValue)
                return secondLayer.Value;
            return (Depth, Yield, BoreCapacity);
        }

        static bool StepFits(int hz, decimal rate, (int Depth, int Yield, int Capacity) bore)
        {
            decimal step = Math.Min(bore.Depth, decimal.Ceiling(rate / hz));
            return decimal.Ceiling(step * bore.Yield / bore.Depth) <= bore.Capacity;
        }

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

            if (!StepFits(hz, handRate, (depth, yield, boreCapacity)))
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

            bool batchSale = values.ContainsKey("manual.sale.duration");
            bool timedPayment = values.ContainsKey("payment.duration");
            if (batchSale && values.ContainsKey("manual.sale") || timedPayment && values.ContainsKey("payment.rate"))
                throw new FormatException("A profile must specify only one sale and one payment timing model.");

            var profileData = new Balance(hz, Number("layer.1.depth"), Number("layer.1.yield"), Number("mining.hand"),
                Number("capacity.bore"), Number("capacity.backpack"), Ticks("manual.pickup"),
                Ticks(batchSale ? "manual.sale.duration" : "manual.sale"), Number("wallet.initial", 0), Number("sale.ice"))
            {
                Pitch = Number("layer.bore.pitch"),
                BackpackCosts = Array.AsReadOnly(new[] { Number("backpack.1.cost"), Number("backpack.2.cost"), Number("backpack.3.cost") }),
                BackpackSizes = Array.AsReadOnly(new[] { Number("backpack.1.capacity"), Number("backpack.2.capacity"), Number("backpack.3.capacity") }),
                SellsInBatches = batchSale,
                PaymentRate = timedPayment ? 0 : Number("payment.rate"),
                PaymentTicks = timedPayment ? Ticks("payment.duration") : 0,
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
            if (values.TryGetValue("relay.range", out string range))
            {
                if (!decimal.TryParse(range, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var metres)
                    || metres <= 0)
                    throw new FormatException("Missing or invalid relay.range");
                profileData.RelayRange = (float)metres;
            }

            if (values.ContainsKey("layer.1.tutorial.bore") || values.ContainsKey("layer.1.tutorial.depth") ||
                values.ContainsKey("layer.1.tutorial.yield") || values.ContainsKey("layer.1.tutorial.capacity"))
            {
                int tutorialIndex = Number("layer.1.tutorial.bore", 0);
                if (tutorialIndex >= BoreRing.Count)
                    throw new FormatException("The tutorial bore is outside the ring.");
                profileData.tutorialBore = tutorialIndex;
                profileData.tutorial = (Number("layer.1.tutorial.depth"), Number("layer.1.tutorial.yield"),
                    Number("layer.1.tutorial.capacity"));
            }
            if (values.ContainsKey("layer.2.depth") || values.ContainsKey("layer.2.yield"))
                profileData.secondLayer = (Number("layer.2.depth"), Number("layer.2.yield"), profileData.BoreCapacity);

            decimal fastest = Math.Max(profileData.HandRate, profileData.DrillRate * profileData.DrillFactor);
            if (!StepFits(hz, fastest, (profileData.Depth, profileData.Yield, profileData.BoreCapacity)) ||
                profileData.tutorialBore.HasValue && !StepFits(hz, fastest, profileData.tutorial) ||
                profileData.secondLayer.HasValue && !StepFits(hz, fastest, profileData.secondLayer.Value))
                throw new FormatException("One mining step must fit an empty output.");
            return profileData;
        }
    }
}
