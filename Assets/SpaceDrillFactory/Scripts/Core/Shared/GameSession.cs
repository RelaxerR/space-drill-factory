using System;
using System.Collections.Generic;

namespace SpaceDrill.Core
{
    public sealed class GameSession
    {
        readonly Balance balance;
        List<GameEvent> events;
        readonly Action<GameEventKind, IceItem, int> onRelayEvent;

        public WorldState State { get; }

        GameSession(Balance balance)
        {
            this.balance = balance;
            State = new WorldState(balance);
            onRelayEvent = (kind, item, relay) => Emit(kind, item.BoreId, item.Id,
                kind == GameEventKind.RelaySold ? balance.IcePrice : 0, relay);
        }

        public static GameSession Create(Balance balance)
        {
            if (balance == null)
                throw new ArgumentNullException(nameof(balance));
            return new GameSession(balance);
        }

        public void ConfigureRelayGeometry(IReadOnlyList<RelayPosition> bores, RelayPosition receiver,
            float range = RelayNetwork.DefaultRange, Func<RelayPosition, bool> canPlace = null)
        {
            if (State.Tick != 0) throw new InvalidOperationException("Set up relay geometry before stepping.");
            State.Relays.ConfigureGeometry(bores, receiver, range, canPlace);
            State.Shop.EnableFreeRobotOffers();
        }

        // One fixed foreground tick. Idle frames and pauses are handled by the caller.
        public StepResult Step(TickInput input)
        {
            State.Tick++;
            events = null;
            if (State.Relays.FreePlacement)
                State.Relays.ApplyCommands(State, input.Placement, input.Link);
            else if (input.Route.HasValue)
                State.Relays.Configure(State, input.Slot, input.Route.Value);
            State.Relays.Finish(State, onRelayEvent);
            PickUp(input.PickupIndex);
            Sell(input.AtReceiver);
            // Snapshot before the debit. The last coin still consumes this tick.
            bool payingDrill = input.Purchase == PurchaseKind.Drill && State.Coins > 0;
            Trade(input);

            decimal rate = balance.DrillRate * (State.Shop.Upgraded ? balance.DrillFactor : 1m);
            for (int i = 0; i < State.Bores.Count; ++i)
            {
                var bore = State.Bores[i];
                var drill = State.Shop.Get(PurchaseKind.Drill, i);
                bore.Rate = drill.Owned ? rate : balance.HandRate;
                // A paused reservation holds its quote, not the player's hands.
                if (drill.Owned || (input.BoreIndex == i && !(payingDrill && input.Slot == i)))
                    Mine(bore);
            }
            State.Relays.Start(State, onRelayEvent);

            return new StepResult(events);
        }

        void Trade(TickInput input)
        {
            // Isolate the shop transaction from any cargo sold earlier in this tick.
            long before = State.Coins;
            if (input.SellId > 0)
            {
                if (State.Shop.Sell(State, input.Slot, input.SellId))
                    Emit(GameEventKind.DrillRefund, input.Slot, coins: State.Coins - before);
                return;
            }

            if (State.Relays.FreePlacement && input.Purchase == PurchaseKind.Robot &&
                !State.Relays.CanPayRobot(input.Slot))
                return;
            State.Shop.Step(State, input.Purchase, input.Slot);
            long paid = before - State.Coins;
            if (paid <= 0) return;
            bool completed = State.Shop.Get(input.Purchase, input.Slot).Owned;
            int bore = input.Purchase == PurchaseKind.Drill ? input.Slot : -1;
            Emit(completed ? GameEventKind.PurchaseComplete : GameEventKind.PaymentTick, bore, coins: paid);
        }

        void PickUp(int index)
        {
            BoreState bore = index < 0 ? null : State.Bores[index];
            IceItem item = bore != null && !State.Relays.BoreTransferActive(index) &&
                bore.OutputCount > 0 && State.BackpackCount < State.BackpackCapacity
                ? bore.Output.Peek() : default;

            if (State.Pickup.Ready(item.Id, balance.PickupTicks) && State.TryMove(item, bore))
                Emit(GameEventKind.IcePickedUp, item.BoreId, item.Id);
        }

        void Sell(bool atReceiver)
        {
            if (balance.SellsInBatches)
            {
                if (atReceiver && State.BackpackCount > 0)
                    SellBatch();
                return;
            }

            IceItem item = atReceiver ? State.BackpackHead : default;
            if (State.Sale.Ready(item.Id, balance.SaleTicks) && State.TrySell(item))
                Emit(GameEventKind.CargoSold, item.BoreId, item.Id, balance.IcePrice);
        }

        void SellBatch()
        {
            // New pickups join the tail of the FIFO and wait for the next batch.
            if (State.SaleBatchCount == 0)
                State.SaleBatchCount = State.BackpackCount;

            int elapsed = State.SaleBatchElapsed;
            int duration = balance.SaleTicks;
            int count = State.SaleBatchCount;
            long due = FixedDuration.TotalThrough(count, elapsed + 1, duration) -
                FixedDuration.TotalThrough(count, elapsed, duration);
            if (due > (long.MaxValue - State.Coins) / balance.IcePrice)
                throw new OverflowException("The scheduled sale cannot fit in the wallet.");

            for (long i = 0; i < due; i++)
            {
                IceItem item = State.BackpackHead;
                if (State.TrySell(item))
                    Emit(GameEventKind.CargoSold, item.BoreId, item.Id, balance.IcePrice);
            }

            State.SaleBatchElapsed = elapsed + 1;
            if (State.SaleBatchElapsed == duration)
            {
                State.SaleBatchElapsed = 0;
                State.SaleBatchCount = 0;
            }
        }

        void Mine(BoreState bore)
        {
            if (bore.Complete || bore.Blocked)
                return;

            int previous = bore.Issued;
            bore.Advance();
            for (int i = previous; i < bore.Issued; i++)
            {
                var item = new IceItem(State.NextItemId++, bore.BoreId);
                bore.Output.Enqueue(item);
                Emit(GameEventKind.IceIssued, bore.BoreId, item.Id);
            }

            if (bore.Complete)
            {
                State.CompletedCount++;
                Emit(GameEventKind.BoreCompleted, bore.BoreId);
            }
        }

        void Emit(GameEventKind kind, int boreId, long itemId = 0, long coins = 0, int relayIndex = -1)
        {
            events ??= new List<GameEvent>();
            events.Add(new GameEvent(State.Tick, kind, boreId, itemId, coins, relayIndex));
        }
    }
}
