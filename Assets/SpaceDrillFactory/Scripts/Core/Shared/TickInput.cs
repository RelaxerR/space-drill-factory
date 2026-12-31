using System;

namespace SpaceDrill.Core
{
    public readonly struct TickInput
    {
        // Store index + 1 so a default input is idle, including at bore zero.
        readonly int bore;
        readonly int pickup;

        public int BoreIndex => bore - 1;
        public int PickupIndex => pickup - 1;
        public bool AtReceiver { get; }

        public PurchaseKind Purchase { get; }
        public int Slot { get; }
        public long SellId { get; }
        public RelayDirection? Route { get; }
        public RelayPlacement? Placement { get; }
        public RelayLink? Link { get; }

        public TickInput(int boreIndex, int pickupIndex, bool atReceiver,
            PurchaseKind purchase = PurchaseKind.None, int slot = 0, long sellId = 0,
            RelayDirection? route = null, RelayPlacement? placement = null, RelayLink? link = null)
        {
            if (boreIndex < -1 || boreIndex >= BoreRing.Count)
                throw new ArgumentOutOfRangeException(nameof(boreIndex));
            if (pickupIndex < -1 || pickupIndex >= BoreRing.Count)
                throw new ArgumentOutOfRangeException(nameof(pickupIndex));

            bore = boreIndex + 1;
            pickup = pickupIndex + 1;
            AtReceiver = atReceiver;
            Purchase = purchase;
            Slot = slot;
            SellId = sellId;
            Route = route;
            Placement = placement;
            Link = link;
        }
    }
}
