namespace SpaceDrill.Core
{
    internal static class FixedDuration
    {
        // floor(total * steps / duration), split to keep valid long totals in range.
        public static long TotalThrough(long total, int steps, int duration) =>
            (total / duration) * steps + (total % duration) * steps / duration;
    }
}
