namespace Redoubt;

public sealed partial class Battle
{
    private readonly Random coverRoll;

    // As with sight, sample the next cell along the line towards the source.
    // A trunk beside the line or beyond the attacker offers no protection.
    private bool BehindTree(Cell at, Cell from)
    {
        int dx = from.X-at.X, dy = from.Y-at.Y;
        int steps = Math.Max(Math.Abs(dx),Math.Abs(dy));
        if (steps<=1) return false;
        var next = new Cell(at.X+(int)MathF.Round(dx/(float)steps),at.Y+(int)MathF.Round(dy/(float)steps));
        return Map.Terrain(next)=='T';
    }

    private bool NearSandbags(Piece unit, Piece[] units) =>
        units.Any(p=>p.Side==unit.Side && p.Kind==Kind.Sandbags && p.Ready(Tick) && unit.Area.Within(p.Cell,2));

    // Only the direct attack path calls this. The ordinary damage calculation
    // remains shared with area effects, including the terrain modifiers.
    private bool ProtectedFrom(Piece unit, Cell from, Piece[] units)
    {
        if (!unit.Kind.GroundTroop()) return false;
        var at = unit.Cell;
        if (board.Trenches.Contains(at))
            return !breaches.Contains(at) && !at.Within(from,2);
        return unit.Garrisoned || Map.Crater(at) || houses.GetValueOrDefault(at,-1)==0 ||
            wrecks.ContainsKey(at) || BehindTree(at,from) || NearSandbags(unit,units);
    }

    private void ArrangeDefence(Piece officer, Piece[] members, Cell centre, BattleView view,
        HashSet<Cell> occupied, HashSet<Cell> reserved)
    {
        // The order fixes the area. A change of post must not move the circle.
        var zone = Map.Zones.FirstOrDefault(z=>z.Contains(centre));
        var threat = Threats(view).MinBy(p=>(p.Cell.Distance(centre),p.Id));
        var from = threat?.Cell ?? Map.Base(view.Side.Other());
        var barriers = view.Own.Where(p=>p.Kind==Kind.Sandbags && p.Ready(Tick)).ToArray();
        int Exposure(Cell at)
        {
            if (view.Cover(at)) return 0;
            if (board.Trenches.Contains(at)) return 2;
            if (barriers.Any(p=>p.Cell.Within(at,2))) return 0;
            // Without a contact the tree only covers the expected direction.
            return BehindTree(at,from) ? (threat==null ? 1 : 0) : 2;
        }
        var area = Nearby(centre,Platoon.Radius).Where(c=>board.Open(c) || view.StandingHouse(c))
            .ToDictionary(c=>c,Exposure);
        bool Posted(Piece p) => Available(p) && !(p.Treating!=null && p.Cell.Within(officer.Cell,AidRadius));
        var assigned = new List<(Cell Cell,Kind Kind)>();
        foreach (var member in members.Where(p=>!Posted(p)))
        {
            assigned.Add((member.Cell,member.Kind));
            SetStation(member,null,false);
        }

        // Retain settled positions before allocating the other reachable
        // places. Each house has exactly one door order and one occupant.
        foreach (var member in members.Where(Posted).OrderByDescending(p=>p.DefenceHouse)
            .ThenBy(p=>area.GetValueOrDefault(p.Cell,2)).ThenByDescending(p=>p.Id==officer.Id)
            .ThenBy(p=>p.Station is Cell c ? area.GetValueOrDefault(c,2) : 2))
        {
            if (!member.Cell.Within(centre,member.Joining ? 4 : Platoon.Radius))
            {
                Assemble(member,centre,view,reserved);
                continue;
            }
            bool Free(Cell c) => !reserved.Contains(c) && (c==member.Cell || !occupied.Contains(c));
            // Use an otherwise exposed post to retain the objective, without
            // giving up a spaced shelter or sending two squads to the flag.
            bool guard = zone!=null && member.Kind.Captures() &&
                !assigned.Any(p=>p.Kind.Captures() && zone.Contains(p.Cell));
            (bool Crowded,int Exposure,bool Outside,int Cost) Rank(Cell c)
            {
                int crowd = 0;
                foreach (var other in assigned)
                    crowd += Crowding(member.Kind,c,other.Kind,other.Cell);
                int distance = c.Distance(centre);
                int walk = c.Distance(member.Cell);
                int gap = member.Id==officer.Id ? distance : Math.Abs(distance-3);
                return (crowd>=3,area[c],guard && !zone!.Contains(c),8*crowd + 2*gap + walk - (member.Station==c ? 5 : 0));
            }
            bool Reachable(Cell c) => c==member.Cell || board.Route(member.Cell,c,occupied,breaches,
                leaveHouse:member.Garrisoned,enterHouse:view.StandingHouse(c))!=null;
            var best = area.Keys.Where(Free).OrderBy(Rank).FirstOrDefault(Reachable,member.Cell);
            reserved.Add(best);
            assigned.Add((best,member.Kind));
            SetStation(member,best,false);
        }
    }
}
