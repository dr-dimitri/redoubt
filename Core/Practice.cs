namespace Redoubt;

public sealed partial class Battle
{
    private static readonly Kind[] practicePlatoon =
    [
        Kind.Officer, Kind.Infantry, Kind.Infantry, Kind.Infantry, Kind.Infantry, Kind.Infantry, Kind.Infantry,
        Kind.Flame, Kind.Flame, Kind.Sniper, Kind.Sniper, Kind.Pioneer, Kind.Medic
    ];

    private void DeployPlatoons()
    {
        var occupied = pieces.Values.OccupiedCells();
        foreach (var side in Enum.GetValues<Side>())
        {
            var line = Map.Lines[(int)side];
            var home = Map.Headquarters(side);
            int back = Math.Sign(home.Anchor.X-Map.Base(side.Other()).X);
            // Spread three groups along the Somme front, leaving the HQ free for construction.
            for (int i=0;i<3;i++)
            {
                int row = (2*i+1)*board.Height/6;
                var front = line.Front.MinBy(c=>(Math.Abs(c.Y-row),c.Y));
                var centre = new Cell(front.X+3*back,row);
                // An open clearing can still be cut off by trees, as at Serre.
                bool Free(Cell c) => board.Open(c) && !occupied.Contains(c) && !line.BeyondFront(c) &&
                    !board.Trenches.Contains(c) && !home.Within(c,2) && board.Route(c,front)!=null;
                var leader = Nearby(centre,Platoon.Radius).Where(Free)
                    .OrderBy(c=>home.Within(c,BaseRadius)).ThenBy(c=>c.Distance(centre))
                    .First(c=>Nearby(c,4).Count(Free)>=practicePlatoon.Length);
                var sites = Nearby(leader,4).Where(Free).ToList();
                int first = nextId;
                foreach (var kind in practicePlatoon)
                {
                    int Cost(Cell c)
                    {
                        int crowd = pieces.Values.Where(p=>p.Id>=first).Sum(p=>Crowding(kind,c,p.Kind,p.Cell));
                        return 8*crowd + Math.Abs(c.Distance(leader)-3) + (home.Within(c,BaseRadius) ? 5 : 0);
                    }
                    var cell = kind==Kind.Officer ? leader : sites.MinBy(c=>(Cost(c),Map.Crater(c)));
                    sites.Remove(cell);
                    occupied.Add(cell);
                    Add(side,kind,cell,0);
                }
                if (Enlist(side,Enumerable.Range(first,practicePlatoon.Length)) is string error)
                    throw new InvalidOperationException(error);
            }
        }
        UpdateControl();
    }
}
