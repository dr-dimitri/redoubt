using System.Diagnostics;

namespace Redoubt;

// Each self-play game runs synchronously on one worker. Boards, on the
// other hand, may be shared by many simultaneous games.
internal sealed class SimulationProfile : IDisposable
{
    [ThreadStatic] private static SimulationProfile? current;
    internal static SimulationProfile? Current => current;
    private readonly SimulationProfile? previous = current;
    internal readonly Counter Paths = new(), Views = new(), Visibility = new();

    internal SimulationProfile() => current = this;
    public void Dispose() => current = previous;

    internal sealed class Counter
    {
        private long ticks;
        public int Calls { get; private set; }
        public double Milliseconds => ticks * 1000.0 / Stopwatch.Frequency;
        public Measurement Measure() => new(this, Stopwatch.GetTimestamp());

        internal readonly struct Measurement(Counter counter, long start) : IDisposable
        {
            public void Dispose()
            {
                counter.ticks += Stopwatch.GetTimestamp() - start;
                counter.Calls++;
            }
        }
    }
}
