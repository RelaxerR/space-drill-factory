using System;

namespace SpaceDrill.Core
{
    public enum RelayEndpointKind { Bore, Robot, Receiver }

    public enum RelayIssue
    {
        None, Unplaced, Occupied, TooFar, InvalidSource, InvalidTarget, Cycle, Disconnected,
        BlockedPlacement, Limit
    }

    public readonly struct RelayPosition
    {
        public float X { get; }
        public float Z { get; }

        public RelayPosition(float x, float z)
        {
            X = x;
            Z = z;
        }

        internal bool IsFinite => !float.IsNaN(X) && !float.IsInfinity(X) &&
            !float.IsNaN(Z) && !float.IsInfinity(Z);

        internal double SquaredDistance(RelayPosition other)
        {
            double x = (double)X - other.X;
            double z = (double)Z - other.Z;
            return x * x + z * z;
        }
    }

    public readonly struct RelayEndpoint : IEquatable<RelayEndpoint>
    {
        public RelayEndpointKind Kind { get; }
        public int Index { get; }

        public RelayEndpoint(RelayEndpointKind kind, int index = 0)
        {
            Kind = kind;
            Index = index;
        }

        public bool Equals(RelayEndpoint other) => Kind == other.Kind && Index == other.Index;
        public override bool Equals(object value) => value is RelayEndpoint other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Kind, Index);
        public static bool operator ==(RelayEndpoint left, RelayEndpoint right) => left.Equals(right);
        public static bool operator !=(RelayEndpoint left, RelayEndpoint right) => !left.Equals(right);
    }

    public readonly struct RelayPlacement
    {
        public int Slot { get; }
        public RelayPosition Position { get; }

        public RelayPlacement(int slot, RelayPosition position)
        {
            Slot = slot;
            Position = position;
        }
    }

    public readonly struct RelayLink
    {
        public RelayEndpoint Source { get; }
        public RelayEndpoint? Target { get; }

        public RelayLink(RelayEndpoint source, RelayEndpoint? target)
        {
            Source = source;
            Target = target;
        }
    }

    internal struct RelayTransfer
    {
        public RelayEndpoint? Target { get; private set; }
        int remaining;

        public bool Moving => Target.HasValue;
        public float Progress(int ticks) => 1f - (float)remaining / ticks;

        public void Start(RelayEndpoint target, int ticks)
        {
            Target = target;
            remaining = ticks;
        }

        public RelayEndpoint? Advance()
        {
            if (!Moving || --remaining > 0) return null;
            var target = Target;
            Target = null;
            return target;
        }
    }
}
