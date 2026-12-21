using System;
using System.Collections.Generic;

namespace SpaceDrill.Core
{
    public sealed class GameSession
    {
        readonly Balance balance;
        List<GameEvent> events;

        public WorldState State { get; }

        GameSession(Balance balance)
        {
            this.balance = balance;
            State = new WorldState(balance);
        }

        public static GameSession Create(Balance balance)
        {
            if (balance == null)
                throw new ArgumentNullException(nameof(balance));
            return new GameSession(balance);
        }

        // One fixed foreground tick. Idle frames and pauses are handled by the caller.
        public StepResult Step(TickInput input)
        {
            State.Tick++;
            events = null;
            PickUp(input.PickupIndex);
            Sell(input.AtReceiver);
            if (input.BoreIndex >= 0)
                Mine(State.Bores[input.BoreIndex]);

            return new StepResult(events);
        }

        void PickUp(int index)
        {
            BoreState bore = index < 0 ? null : State.Bores[index];
            IceItem item = bore != null && bore.OutputCount > 0 && State.BackpackCount < balance.BackpackCapacity
                ? bore.Output.Peek() : default;

            if (State.Pickup.Ready(item.Id, balance.PickupTicks) && State.TryMove(item, bore))
                Emit(GameEventKind.IcePickedUp, item.BoreId, item.Id);
        }

        void Sell(bool atReceiver)
        {
            IceItem item = atReceiver ? State.BackpackHead : default;
            if (State.Sale.Ready(item.Id, balance.SaleTicks) && State.TrySell(item))
                Emit(GameEventKind.CargoSold, item.BoreId, item.Id, balance.IcePrice);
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

        void Emit(GameEventKind kind, int boreId, long itemId = 0, int coins = 0)
        {
            events ??= new List<GameEvent>();
            events.Add(new GameEvent(State.Tick, kind, boreId, itemId, coins));
        }
    }
}
