namespace Redoubt;

public sealed partial class Battle
{
    // One small, reversible decision at a time. Never abandon a fixed
    // order, reserved post or repair to improve spacing.
    private CoverResponse? Initiative(Piece unit)
    {
        if (unit.MoveAt>Tick+1 || unit.Garrisoned || unit.RepairOrder!=null || unit.Repairing!=null ||
            unit.Assignment?.Kind==OrderKind.Hold)
            return null;
        var formation=FormationOf(unit);
        if (formation?.Screen?.Includes(unit)==true || formation?.Bound?.Covering.Contains(unit.Id)==true) return null;

        var attacker = smallArms.GetValueOrDefault(unit.Id);
        if (attacker!=null && unit.Stats.Reaches(unit.Cell,attacker.Cell) &&
            NearbyCover(unit,Tick+1,attacker) is Cell nearby)
            return new(nearby,Tick+1,false);

        if (unit.Joining || unit.Station!=null || unit.Treating!=null || Level(unit) < Autonomy.Support || unit.Target != null ||
            unit.Automatic!=null || unit.Entering)
            return null;
        var enemy = pieces.Values.Where(p=>p.Side!=unit.Side && (p.Kind.GroundTroop() || p.Kind==Kind.Nest) &&
                Spots(unit,p)).MinBy(p=>(!unit.Stats.Reaches(unit.Cell,p.Cell),p.Kind!=Kind.Flame,unit.Cell.Distance(p.Cell),p.Id));
        bool quiet = enemy==null && attacker==null && unit.AlertUntil<=Tick;
        if (quiet && ((unit.Id+Tick)%TicksPerSecond!=0 || Map.Zones.Any(z=>z.Contains(unit.Cell))))
            return null;
        bool engaged = enemy!=null && unit.Stats.Reaches(unit.Cell,enemy.AimFrom(unit));
        bool sniper = unit.Kind==Kind.Sniper && enemy!=null;
        var allies = pieces.Values.Where(p=>p.Side==unit.Side && p.Id!=unit.Id && p.Kind.GroundTroop() &&
            (!quiet || p.Target==null)).ToArray();
        int Crowd(Cell c) => allies.Sum(p=>Crowding(unit.Kind,c,p.Kind,p.Response?.Destination ?? p.Cell));
        bool Protected(Cell c) => Shelter(c) || WreckAnchor(c)!=null || houses.GetValueOrDefault(c,-1)==0;
        int crowd = Crowd(unit.Cell);
        if (quiet ? Protected(unit.Cell) || crowd<3 :
            crowd==0 && (Protected(unit.Cell) || !sniper && !engaged && attacker==null))
            return null;

        int Score(Cell c)
        {
            int separation = sniper ? Math.Min(unit.Stats.Range,c.Distance(enemy!.Cell)) : 0;
            return (Protected(c) ? 7 : 0) + separation - Crowd(c);
        }
        var blocked = pieces.Values.Where(p=>p.Kind!=Kind.Biplane && p.Id!=unit.Id &&
            (p.Side==unit.Side || Spots(unit,p))).OccupiedCells();
        var reserved = Reserved(unit);
        int best = Score(unit.Cell), steps = 0;
        Cell? choice = null;
        int range = sniper ? 2 : 1;
        for (int dy=-range;dy<=range;dy++)
        for (int dx=-range;dx<=range;dx++)
        {
            var c = new Cell(unit.Cell.X+dx,unit.Cell.Y+dy);
            bool house = houses.GetValueOrDefault(c)>0;
            if (unit.Cell.Distance(c)>range || !board.Open(c) && !house || blocked.Contains(c) ||
                reserved.Contains(c) || incoming.Any(s=>s.Impact.Contains(c)) ||
                Map.Zones.Any(z=>z.Contains(unit.Cell) && !z.Contains(c)) ||
                engaged && (!unit.Stats.Reaches(c,enemy!.Cell) || !ClearSight(unit with { Cell=c },enemy)) ||
                sniper && !engaged && !Protected(c) || quiet && Protected(c))
                continue;
            int score = Score(c);
            if (score<=best)
                continue;
            var path = board.Route(unit.Cell,c,blocked,breaches,enterHouse:house);
            if (path==null || path.Length>range)
                continue;
            best = score;
            steps = path.Length;
            choice = c;
        }
        if (choice is not Cell destination)
            return null;
        int until = Tick+1+(steps==2 ? 4+Scenario.CraterExitTicks : 0);
        return new(destination,until,false,true);
    }
}
