using System;
using System.Collections.Generic;

namespace SpaceDrill.Core
{
    public enum GameEventKind
    {
        IceIssued,
        IcePickedUp,
        CargoSold,
        RelaySold,
        BoreCompleted,
        PaymentTick,
        PurchaseComplete,
        DrillRefund,
        CargoReceive,
        CargoRelease,
        PurifierCompleted
    }

    public readonly struct GameEvent
    {
        public long Tick { get; }
        public GameEventKind Kind { get; }
        public int BoreId { get; }
        public long ItemId { get; }
        public ItemKind? ItemKind { get; }
        // Actual transaction amount, including only the last debit on purchase completion.
        public long Coins { get; }
        readonly int relay;
        public int RelayIndex => relay - 1;

        internal GameEvent(long tick, GameEventKind kind, int boreId, Item item = null, long coins = 0,
            int relayIndex = -1)
        {
            Tick = tick;
            Kind = kind;
            BoreId = boreId;
            ItemId = item?.Id ?? 0;
            ItemKind = item?.Kind;
            Coins = coins;
            relay = relayIndex + 1;
        }
    }

    public readonly struct StepResult
    {
        readonly IReadOnlyList<GameEvent> events;

        public IReadOnlyList<GameEvent> Events => events ?? Array.Empty<GameEvent>();

        internal StepResult(List<GameEvent> events)
        {
            this.events = events?.AsReadOnly();
        }
    }
}
