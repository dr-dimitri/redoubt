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
        const int covered = 0, provisional = 1, exposed = 2;
        int Exposure(Cell at)
        {
            if (view.Cover(at)) return covered;
            if (board.Trenches.Contains(at)) return exposed;
            if (barriers.Any(p=>p.Cell.Within(at,2))) return covered;
            // Without a contact the tree only covers the expected direction.
            return BehindTree(at,from) ? (threat==null ? provisional : covered) : exposed;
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

        bool Free(Piece p, Cell c) => !reserved.Contains(c) && (c==p.Cell || !occupied.Contains(c));
        bool Reachable(Piece p, Cell c) => c==p.Cell || board.Route(p.Cell,c,occupied,breaches,
            leaveHouse:p.Garrisoned,enterHouse:view.StandingHouse(c),allowed:area.ContainsKey)!=null;
        int Crowd(Piece p, Cell c)
        {
            int crowd = 0;
            foreach (var other in assigned)
                crowd += Crowding(p.Kind,c,other.Kind,other.Cell);
            return crowd;
        }
        void Assign(Piece p, Cell c)
        {
            reserved.Add(c);
            assigned.Add((c,p.Kind));
            SetStation(p,c,false);
        }

        // Reserve confirmed cover first. A provisional post behind a tree
        // can still be exchanged for a newly available crater.
        var pending = new List<Piece>();
        foreach (var member in members.Where(Posted))
        {
            if (!member.Joining && member.Cell.Within(centre,Platoon.Radius) &&
                member.Station is Cell post && area.GetValueOrDefault(post,exposed)==covered &&
                Free(member,post) && Crowd(member,post)<3 && Reachable(member,post))
                Assign(member,post);
            else
                pending.Add(member);
        }

        foreach (var member in pending.OrderByDescending(p=>p.DefenceHouse)
            .ThenBy(p=>area.GetValueOrDefault(p.Cell,exposed))
            .ThenBy(p=>p.Station is Cell c ? area.GetValueOrDefault(c,exposed) : exposed)
            .ThenByDescending(p=>p.Id==officer.Id))
        {
            if (!member.Cell.Within(centre,member.Joining ? 4 : Platoon.Radius))
            {
                Assemble(member,centre,view,reserved);
                continue;
            }
            bool guard = zone!=null && member.Kind.Captures() &&
                !assigned.Any(p=>p.Kind.Captures() && zone.Contains(p.Cell));
            // Without cover, hold the current tile. Only move across open
            // ground to restore spacing or keep the objective occupied.
            (int Exposure,bool Outside,bool Move,int Cost) Rank((Cell Cell,int Crowd) place)
            {
                var (c,crowd) = place;
                int gap = Math.Abs(c.Distance(centre)-(member.Id==officer.Id ? 0 : 3));
                int cost = c==member.Station ? 0 :
                    c.Distance(member.Cell)+8*crowd+(area[c]==exposed ? 0 : 2*gap);
                return (area[c],guard && !zone!.Contains(c),c!=member.Cell,cost);
            }
            var best = area.Keys.Where(c=>Free(member,c)).Select(c=>(Cell:c,Crowd:Crowd(member,c)))
                .Where(p=>p.Crowd<3).OrderBy(Rank).Select(p=>p.Cell)
                .FirstOrDefault(c=>Reachable(member,c),member.Cell);
            Assign(member,best);
        }
    }
}
