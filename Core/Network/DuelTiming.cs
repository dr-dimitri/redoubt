namespace Redoubt;

// Only time spent in the exchange counts. A slow frame on the local game
// thread after a completed read does not consume the next step's budget.
internal sealed class DuelTiming(TimeProvider clock)
{
    internal static readonly TimeSpan InviteLimit=TimeSpan.FromMinutes(2);
    internal static readonly TimeSpan ExchangeLimit=TimeSpan.FromSeconds(10);
    private static readonly TimeSpan Allowance=TimeSpan.FromSeconds(Session.StepSeconds);
    private static readonly TimeSpan Budget=TimeSpan.FromSeconds(12);
    private const int Window=30*Battle.TicksPerSecond;
    private readonly Queue<TimeSpan> delays=new();
    private TimeSpan spent;
    private long? offered;

    internal void Offered() => offered=clock.GetTimestamp();
    internal TimeSpan Remaining => offered is long start ? InviteLimit-clock.GetElapsedTime(start) : TimeSpan.Zero;
    internal bool Slow => spent>=Budget/2;

    internal TimeSpan StepLimit
    {
        get
        {
            var available=Budget-spent+Allowance;
            return available<ExchangeLimit ? available : ExchangeLimit;
        }
    }

    internal void Record(TimeSpan duration)
    {
        if (duration>=StepLimit) throw new TimeoutException();
        var delay=duration>Allowance ? duration-Allowance : TimeSpan.Zero;
        delays.Enqueue(delay);
        spent+=delay;
        // Keep only the history that still counts towards the next step.
        if (delays.Count==Window) spent-=delays.Dequeue();
    }
}
