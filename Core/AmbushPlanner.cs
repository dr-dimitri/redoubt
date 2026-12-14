namespace Redoubt;

// Only the computer keeps this note of its own last order. A replay, a
// restart and the other side each start with independent planning history.
internal sealed record AmbushPlan(int Id, int Zone, Cell Site, int Started)
{
    private const int SetupTicks = 12 * Battle.TicksPerSecond;
    private const int DurationTicks = 32 * Battle.TicksPerSecond;
    internal const int RetryTicks = 48 * Battle.TicksPerSecond;

    private static bool Secure(BattleView view, int zone) =>
        view.Control[zone]==view.Side && !view.Captures[zone].Contested &&
        view.Captures[zone].Claimant==null;

    private static bool CanSpareSquad(BattleView view)
    {
        if (view.Own.Count(p=>p.Kind.Captures() && !p.Kind.SupportRole() &&
                p.Ready(view.Tick) && !p.Underground(view.Tick))<=view.Control.Length)
            return false;
        if (view.Map.TrenchVictory)
        {
            int ours = view.Control.Count(c=>c==view.Side);
            int theirs = view.Control.Count(c=>c==view.Side.Other());
            return (Battle.VictoryScore-view.Score)*theirs <= (Battle.VictoryScore-view.RivalScore)*ours &&
                !view.Captures.Any(c=>c.Claimant==view.Side.Other());
        }

        var home = view.Map.Headquarters(view.Side);
        return !view.Own.Any(p=>p.Kind==Kind.HQ && p.AlertUntil>view.Tick) &&
            !view.Contacts.Any(p=>p.Kind.Captures() && home.Within(p.Cell,9) ||
                p.Kind==Kind.HQ && p.Health*3<=p.Stats.Health);
    }

    private static bool Observed(BattleView view, Cell site) =>
        view.Contacts.Any(p=>p.Sees(site,view.Tick));

    internal bool Keep(BattleView view, Piece unit)
    {
        int age = view.Tick-Started;
        if (age>=DurationTicks || !Secure(view,Zone) || !CanSpareSquad(view))
            return false;
        // Once hidden, nearby contacts are the reason to stay. Before that,
        // allow a bounded time for the journey and uninterrupted preparation.
        return unit.Concealed || age<SetupTicks && !Observed(view,Site) && unit.AlertUntil<=view.Tick;
    }

    internal static AmbushPlan? Choose(BattleView view, Difficulty level, IReadOnlySet<int> busy)
    {
        if (!view.Control.Contains(view.Side) || !CanSpareSquad(view))
            return null;
        var squads = view.Own.Where(p=>p.Kind==Kind.Infantry && p.Ready(view.Tick) &&
            p.PlatoonNumber==null && !p.Directed && !p.CanRelease && !p.Garrisoned &&
            p.Response==null && !busy.Contains(p.Id) && p.AlertUntil<=view.Tick &&
            (p.Duty==null || p.Duty.Kind==DutyKind.Zone && Secure(view,p.Duty.Zone)) &&
            !view.Map.Zones.Any(z=>z.Contains(p.Cell)) &&
            !view.Contacts.Any(e=>e.Kind.GroundTroop() && p.Stats.Reaches(p.Cell,e.Cell))).ToArray();
        if (squads.Length==0)
            return null;

        int steps = level switch { Difficulty.Leicht=>4, Difficulty.Normal=>6, _=>8 };
        var rival = view.Map.Base(view.Side.Other());
        AmbushPlan? best = null;
        int highest = 0;
        for (int i=0;i<view.Control.Length;i++)
        {
            if (!Secure(view,i)) continue;
            var zone = view.Map.Zones[i];
            var nearby = squads.Where(p=>p.Cell.Within(zone.Cell,steps+8)).OrderBy(p=>p.Id).ToArray();
            if (nearby.Length==0) continue;

            // Estimate traffic using public map geometry, never enemy orders.
            var contact = view.Contacts.Where(p=>p.Kind.Captures() && !p.Garrisoned && p.Ready(view.Tick) &&
                p.Cell.Within(zone.Cell,14)).MinBy(p=>(p.Cell.Distance(zone.Cell),p.Id));
            var route = view.Board.Route(contact?.Cell ?? rival,zone.Cell,breaches:view.Breaches);
            var approach = route?.TakeLast(6).ToArray() ?? [];
            var sites = zone.Sites().Concat(approach)
                .SelectMany(c=>Battle.AmbushFields(view.Board,c))
                .Where(c=>(view.Map.Crater(c) || view.Houses.GetValueOrDefault(c)>Buildings.HouseHealth/3) &&
                    !Observed(view,c) && !view.Own.Any(p=>p.Station==c || p.Target==c)).ToHashSet();
            foreach (var unit in nearby)
            {
                if (!sites.Any(c=>unit.Cell.Within(c,steps))) continue;
                foreach (var (site,cost) in Battle.AmbushCosts(view,unit,sites,steps*Board.StepCost))
                {
                    var fields = Battle.AmbushFields(view.Board,site).ToArray();
                    int coverage = 6*fields.Count(zone.Contains) + 4*fields.Count(approach.Contains);
                    int value = coverage*Board.StepCost - cost;
                    if (value<=highest) continue;
                    highest = value;
                    best = new(unit.Id,i,site,view.Tick);
                }
            }
        }
        return best;
    }
}

public sealed partial class Battle
{
    private readonly AmbushPlan?[] ambushPlans = new AmbushPlan?[2];

    internal BattleView PlanAmbush(BattleView view, Difficulty level, IReadOnlySet<int> busy)
    {
        var side = view.Side;
        var last = ambushPlans[(int)side];
        if (last!=null)
        {
            var unit = view.Own.FirstOrDefault(p=>p.Id==last.Id);
            if (unit?.Assignment is AmbushOrder && (unit.Target ?? unit.Cell)==last.Site)
            {
                if (last.Keep(view,unit)) return view;
                ApplyCommand(side,[unit.Id],null);
                return Observe(side);
            }
            if (view.Tick-last.Started<AmbushPlan.RetryTicks) return view;
        }
        if (view.Own.Any(p=>p.Assignment is AmbushOrder) ||
            AmbushPlan.Choose(view,level,busy) is not AmbushPlan choice)
            return view;
        Order(side,[choice.Id],OrderKind.Ambush,point:choice.Site);
        var updated = Observe(side);
        if (updated.Own.Any(p=>p.Id==choice.Id && p.Assignment is AmbushOrder))
            ambushPlans[(int)side] = choice;
        return updated;
    }
}
