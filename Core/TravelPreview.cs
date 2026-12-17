namespace Redoubt;

public sealed record TravelPreview(Cell[] Path, int Ticks, bool Waiting);

public sealed partial class Battle
{
    internal static int ArrivalTicks(BattleView view,Piece unit,Cell[] path)
    {
        if (path.Length==0) return 0;
        int ticks=Math.Max(1,unit.MoveAt-view.Tick);
        for (int i=0;i<path.Length-1;i++)
            ticks+=view.Map.TravelTicks(i==0 ? unit.Cell : path[i-1],path[i]);
        return ticks;
    }

    // Only the player's snapshot is available. Previewing a move never
    // reserves a destination or discloses a hidden unit blocking the way.
    public static TravelPreview? PreviewWalk(BattleView view,Piece unit,Cell target,int? zone=null)
    {
        if (unit.Side!=view.Side || !unit.Commandable(view.Tick) || !unit.Kind.GroundTroop() ||
            !view.Board.Contains(target)) return null;
        Cell[]? path;
        bool waiting=false;
        if (zone is int index)
        {
            if (!unit.Kind.Captures() || (uint)index>=view.Control.Length) return null;
            path=ZoneRoute(unit,view,index,Reservations(view.Own,unit));
            waiting=path is {Length:>0} && !view.Map.Zones[index].Contains(path[^1]);
        }
        else if (ProtectedGoal(view.Own,unit,target))
        {
            path=WaitingRoute(view,unit,target);
            waiting=true;
        }
        else
        {
            var occupied=TravelObstacles(view,unit with { Automatic=null, WaitFor=null });
            bool enter=view.StandingHouse(target);
            path=view.Board.Route(unit.Cell,target,occupied,view.Breaches,
                leaveHouse:unit.Garrisoned,enterHouse:enter,firstStep:Blocked(unit,view))
                ?? view.Board.Route(unit.Cell,target,FixedSites(view),view.Breaches,
                    leaveHouse:unit.Garrisoned,enterHouse:enter);
        }
        if (path==null) return null;
        return new(path,ArrivalTicks(view,unit,path),waiting);
    }
}
