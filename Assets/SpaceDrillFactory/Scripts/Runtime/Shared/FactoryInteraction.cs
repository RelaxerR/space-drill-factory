using SpaceDrill.Core;
using UnityEngine;

namespace SpaceDrill.Runtime
{
    // A purchase is selected deliberately. Staying on its pad then pays at the configured rate.
    public sealed class FactoryInteraction
    {
        readonly WorldState state;
        readonly Transform[] bores;
        readonly EquipmentView equipment;
        readonly Transform player;
        long sellId;
        RelayDirection? route;

        public int Slot { get; private set; } = -1;
        public PurchaseKind Kind { get; private set; }
        public PurchaseKind Payment { get; private set; }
        public bool ConfirmSale { get; private set; }
        public bool AtDrill => Kind == PurchaseKind.Drill;
        public bool AtRobot => Kind == PurchaseKind.Robot;
        internal RelayPlanning Planning { get; set; }
        public Offer Current => state.Shop.Get(Kind, Slot);
        public bool Paying => Payment != PurchaseKind.None;
        public bool HandActive => AtDrill && !Current.Owned &&
            (state.Coins == 0 || !Paying);

        public FactoryInteraction(WorldState world, Transform[] ring, EquipmentView view, Transform scientist)
        {
            state = world;
            bores = ring;
            equipment = view;
            player = scientist;
        }

        public void Cancel()
        {
            sellId = 0;
            ConfirmSale = false;
            route = null;
            Payment = PurchaseKind.None;
        }

        public void Select(int bore, bool atReceiver)
        {
            var kind = bore >= 0 ? PurchaseKind.Drill : PurchaseKind.None;
            int next = bore;
            float nearest = 1f;
            int robotCount = state.Relays.FreePlacement ? state.Relays.Count : 2;
            for (int i = 0; i < robotCount; i++)
            {
                Vector3 position = state.Relays.FreePlacement
                    ? RelayPlanning.World(state.Relays.Get(i).Position)
                    : equipment.Slot(i).position;
                float d = (position - player.position).sqrMagnitude;
                if (d >= nearest) continue;
                nearest = d;
                next = i;
                kind = PurchaseKind.Robot;
            }

            if (atReceiver)
            {
                kind = PurchaseKind.Backpack;
                next = state.Shop.BackpackLevel;
            }

            if (kind != Kind || next != Slot)
            {
                Cancel();
                Kind = kind;
                Slot = next;
                if ((AtDrill || AtRobot) && Current.Paid > 0 && !Current.Owned)
                    Payment = Kind;
            }
            if (Paying && state.Shop.Get(Payment, Payment == PurchaseKind.DrillSpeed ? 0 : Slot).Owned)
                Payment = PurchaseKind.None;
        }

        public void Pay(PurchaseKind kind)
        {
            ConfirmSale = false;
            if (kind == PurchaseKind.Backpack && state.Shop.BackpackMaxed) return;
            if ((kind == Kind && kind != PurchaseKind.None && !Current.Owned) ||
                kind == PurchaseKind.DrillSpeed && AtDrill && Current.Owned && !state.Shop.Upgraded)
                Payment = Payment == kind ? PurchaseKind.None : kind;
        }

        public void Sell()
        {
            if (!AtDrill || !Current.Owned) return;
            Payment = PurchaseKind.None;
            if (ConfirmSale) sellId = Current.Id;
            ConfirmSale = !ConfirmSale;
        }

        public void Route(RelayDirection direction)
        {
            if (AtRobot && Current.Owned) route = direction;
        }

        public TickInput Read(int pickup, bool receiver)
        {
            RelayPlacement? placement = null;
            RelayLink? link = null;
            Planning?.Read(out placement, out link);
            var payment = Planning != null && Planning.Editing != RelayPlanning.Mode.None
                ? PurchaseKind.None : Payment;
            var input = new TickInput(HandActive ? Slot : -1, pickup, receiver, payment,
                payment == PurchaseKind.DrillSpeed ? 0 : Slot, sellId, route, placement, link);
            sellId = 0;
            route = null;
            return input;
        }

        public Transform Guide(out string hint)
        {
            hint = null;
            if (Planning?.Available == true)
            {
                for (int i = 0; i < state.Relays.Count; i++)
                {
                    var offer = state.Shop.Get(PurchaseKind.Robot, i);
                    if (offer.Owned || state.Coins < offer.Price - offer.Paid) continue;
                    hint = $"Купите робота {i + 1}";
                    return equipment.Slot(i);
                }
                return null;
            }
            var source = state.Relays.SourceIndex;
            var drill = state.Shop.Get(PurchaseKind.Drill, source);
            bool hasIce = state.Bores[source].OutputCount > 0;
            if (!drill.Owned && !hasIce && !state.Bores[source].Complete &&
                state.Coins >= drill.Price - drill.Paid)
            {
                hint = $"Автобур • скважина {source + 1}";
                return bores[source];
            }

            if (!drill.Owned && !hasIce) return null;
            for (int i = 0; i < 2; i++)
            {
                var robot = state.Shop.Get(PurchaseKind.Robot, i);
                if (!robot.Owned && state.Coins < robot.Price - robot.Paid) return null;
                if (robot.Owned && state.Relays.Get(i).Direction == RelayDirection.Forward) continue;
                hint = robot.Owned ? $"Направьте робота {i + 1}" : $"Купите робота {i + 1}";
                return equipment.Slot(i);
            }
            return null;
        }
    }
}
