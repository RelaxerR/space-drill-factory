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
        BoreCompleted
    }

    public readonly struct GameEvent
    {
        public long Tick { get; }
        public GameEventKind Kind { get; }
        public int BoreId { get; }
        public long ItemId { get; }
        public int Coins { get; }

        internal GameEvent(long tick, GameEventKind kind, int boreId, long itemId = 0, int coins = 0)
        {
            Tick = tick;
            Kind = kind;
            BoreId = boreId;
            ItemId = itemId;
            Coins = coins;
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
