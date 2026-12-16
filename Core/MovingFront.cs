namespace Redoubt;

// An immutable public snapshot. The AI sees the next objective at the same
// time as the player. Ties advance the front without awarding a round.
public sealed record MovingFront(int Round = 1, int Elapsed = 0, int Blue = 0, int Gold = 0,
    int BlueWins = 0, int GoldWins = 0)
{
    public const int Duration = 75 * Battle.TicksPerSecond;
    public const int Warning = 15 * Battle.TicksPerSecond;
    private static int Target(int round) => (round % 3) switch { 1 => 1, 2 => 0, _ => 2 };
    public int Active => Target(Round);
    public int Remaining => Duration - Elapsed;
    public int? Next => Remaining <= Warning && Winner==null ? Target(Round+1) : null;
    public Side? Winner => BlueWins==2 ? Side.Blue : GoldWins==2 ? Side.Gold : null;
    public int Held(Side side) => side==Side.Blue ? Blue : Gold;
    public int Wins(Side side) => side==Side.Blue ? BlueWins : GoldWins;

    internal MovingFront Step(Side? owner)
    {
        if (Winner!=null) return this;
        var state = this with { Elapsed=Elapsed+1,
            Blue=Blue+(owner==Side.Blue ? 1 : 0), Gold=Gold+(owner==Side.Gold ? 1 : 0) };
        if (state.Elapsed<Duration) return state;
        state = state with { BlueWins=BlueWins+(state.Blue>state.Gold ? 1 : 0),
            GoldWins=GoldWins+(state.Gold>state.Blue ? 1 : 0) };
        return state.Winner!=null ? state : state with { Round=Round+1, Elapsed=0, Blue=0, Gold=0 };
    }
}

public sealed partial class Battle
{
    private MovingFront? front;
    public static Battle FrontMatch(Scenario map,int seed)
    {
        if (!map.TrenchVictory || map.Zones.Count!=3)
            throw new ArgumentException("Wechselnde Front benötigt drei Gräben.",nameof(map));
        return new Battle(map,seed) { front=new() };
    }
}
