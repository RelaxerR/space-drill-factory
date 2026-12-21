using System;

namespace SpaceDrill.Core
{
    public static class BoreRing
    {
        public const int Count = 100;

        // Clockwise from +Z. Spacing is the chord between adjacent bores, including 99–0.
        public static (double X, double Z) Position(int boreIndex, double spacing = 5)
        {
            if (boreIndex < 0 || boreIndex >= Count)
                throw new ArgumentOutOfRangeException(nameof(boreIndex));
            if (!(spacing > 0) || double.IsInfinity(spacing))
                throw new ArgumentOutOfRangeException(nameof(spacing));

            double radius = spacing / (2 * Math.Sin(Math.PI / Count));
            double angle = 2 * Math.PI * boreIndex / Count;
            return (radius * Math.Sin(angle), radius * Math.Cos(angle));
        }
    }
}
