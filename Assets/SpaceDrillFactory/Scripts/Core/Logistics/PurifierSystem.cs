using System;

namespace SpaceDrill.Core
{
    internal sealed class PurifierSystem
    {
        readonly ItemKind[] cycle;
        readonly int inputCapacity;
        readonly int outputCapacity;
        readonly Item.Container processing = new();
        readonly Item.Container pending = new();
        int cycleIndex;
        int remaining;
        ItemKind selectedKind;

        internal Item.Container Input { get; } = new();
        internal Item.Container Output { get; } = new();
        internal Item ProcessingItem => processing.Head;
        internal Item PendingItem => pending.Head;
        internal string Profile { get; }
        internal string CycleStatus { get; }
        internal string DurationStatus { get; }
        internal int DurationTicks { get; }

        internal PurifierSystem(BalanceCatalog catalog, int hz)
        {
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            if (catalog["simulation.hz"].ReadInt32("ticks_per_second", min: 1) != hz)
                throw new ArgumentException("The purifier profile must use the session tick rate.", nameof(catalog));

            var cycleEntry = catalog["purifier.cycle"];
            var durationEntry = catalog["purifier.duration"];
            Profile = catalog.Profile;
            CycleStatus = cycleEntry.Status;
            DurationStatus = durationEntry.Status;
            var tokens = cycleEntry.ReadSequence();
            cycle = new ItemKind[tokens.Count];
            for (int i = 0; i < cycle.Length; i++)
                cycle[i] = tokens[i] switch
                {
                    "ironOre" => ItemKind.IronOre,
                    "copperOre" => ItemKind.CopperOre,
                    "bioSample" => ItemKind.BioSample,
                    _ => throw new FormatException($"Unknown purifier cycle item '{tokens[i]}'.")
                };

            decimal duration = durationEntry.ReadDecimal("seconds_per_item", max: (decimal)int.MaxValue / hz);
            if (duration <= 0) throw new FormatException("Purifier duration must be positive.");
            DurationTicks = checked((int)decimal.Ceiling(duration * hz));
            inputCapacity = catalog["station.input"].ReadInt32("items", min: 1);
            outputCapacity = catalog["station.output"].ReadInt32("items", min: 1);
        }

        internal bool TryAccept(Item.Container source, long itemId)
        {
            var item = source.Head;
            return item?.Kind == ItemKind.Ice && item.Id == itemId &&
                source.TryMove(item, Input, inputCapacity);
        }

        internal bool TryDeliver(long itemId, Item.Container destination, int capacity)
        {
            var item = Output.Head;
            return item != null && item.Id == itemId && Output.TryMove(item, destination, capacity);
        }

        internal void Start()
        {
            var ice = Input.Head;
            if (pending.Head != null || processing.Head != null || ice?.Kind != ItemKind.Ice ||
                !Input.TryMove(ice, processing, 1))
                return;

            selectedKind = cycle[cycleIndex];
            remaining = DurationTicks;
        }

        internal Item Finish(WorldState world)
        {
            var ready = pending.Head;
            if (ready != null)
            {
                pending.TryMove(ready, Output, outputCapacity);
                return null;
            }

            if (remaining == 0 || --remaining > 0) return null;

            var result = world.CompletePurification(processing, pending, selectedKind);
            cycleIndex = (cycleIndex + 1) % cycle.Length;
            pending.TryMove(result, Output, outputCapacity);
            return result;
        }
    }
}
