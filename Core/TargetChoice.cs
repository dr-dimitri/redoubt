using System.Collections.Immutable;

namespace Redoubt;

// Only the projected observation crosses this boundary. In particular there
// are no references to a battle, mutable view arrays, random streams or goals
// from the exercise book. Scores have the same order as Options.
public delegate ImmutableArray<float> TargetEvaluator(TargetChoice choice);

public readonly record struct TargetOption(int Zone, Cell Goal, int TravelTicks, ImmutableArray<float> Input);

// Match the public setup only. Exercises and custom scenarios are not league groups.
public readonly record struct OpponentGroup(Scenario Map,Difficulty Profile,Side Side)
{
    public static ImmutableHashSet<OpponentGroup> Parse(IEnumerable<string?> labels)
    {
        var groups=ImmutableHashSet.CreateBuilder<OpponentGroup>();
        var known=from i in Enumerable.Range(0,Somme.Maps.Count)
                  from trench in new[]{false,true}
                  from profile in Enum.GetValues<Difficulty>()
                  from side in Enum.GetValues<Side>()
                  select (Label:$"{i}/{(trench ? "Graben" : "HQ")}/{profile}/{side}",
                          Group:new OpponentGroup((trench ? Somme.TrenchMaps : Somme.Maps)[i],profile,side));
        var lookup=known.ToDictionary(p=>p.Label,p=>p.Group);
        foreach (var name in labels)
            if (name==null || !lookup.TryGetValue(name,out var group) || !groups.Add(group))
                throw new InvalidDataException("Unbekannte oder doppelte Gegnergruppe.");
        return groups.ToImmutable();
    }
}

public sealed record TargetChoice(int Tick, Side Side, bool Delegated, Difficulty Difficulty,
    int Unit, int Reference, ImmutableArray<TargetOption> Options)
{
    // The test runner can replay the allocation before the route review.
    // This diagnostic is neither a model input nor part of the JSON trace.
    internal int RankedZone { get; init; }
    public const int Version=2;
    public static ImmutableArray<string> Original { get; } = [
        "trench","delegated","difficulty","health","score","rival_score","rate","rival_rate",
        "seconds_left","rival_seconds_left","travel","assigned","owned","rival_owned",
        "claim","contested","contacts","inside","same_zone","keep","wait","reference",
        "priority","before_deadline"
    ];
    public static ImmutableArray<string> Features { get; } =
        [..Original,"order_age","progress","stalled"];
    public static ImmutableArray<string> Schema(int version) => version switch
    {
        1=>Original, Version=>Features, _=>throw new InvalidDataException("Unbekanntes Eingabeschema.")
    };

    public int Select(ImmutableArray<float> scores)
    {
        if (scores.IsDefaultOrEmpty || scores.Length!=Options.Length) return -1;
        int best=0;
        for (int i=0;i<scores.Length;i++)
        {
            if (!float.IsFinite(scores[i])) return -1;
            if (scores[i]>scores[best]) best=i;
        }
        return best;
    }
}

internal sealed partial class Strategy
{
    // One entry per free squad in the last planning pass of this side.
    // Commit these observations only if the orders themselves are still valid.
    internal readonly record struct Journey(int Zone,int Start,int Distance,int Best,int Stalled);
    internal Dictionary<int,Journey>? Previous { get; init; }
    internal Dictionary<int,Journey> Journeys { get; } = [];

    private Journey ObserveJourney(Piece unit,int zone)
    {
        if (zone<0) return default;
        var area=view.Map.Zones[zone];
        int distance=area.Contains(unit.Cell) ? 0 : area.Cell.Distance(unit.Cell);
        if (unit.Duty?.Zone!=zone || Previous==null || !Previous.TryGetValue(unit.Id,out var prior)
            || prior.Zone!=zone)
            return new(zone,view.Tick,distance,distance,0);
        return prior with { Best=Math.Min(prior.Best,distance),
            Stalled=distance==0 || distance<prior.Best ? 0 : prior.Stalled+1 };
    }

    private static int Seconds(int score,int rate) =>
        rate==0 ? -1 : (Battle.VictoryScore-score+rate-1)/rate;

    // The arrival step already counts towards capture. An owned section
    // needs no conversion time. A stopped rival clock imposes no deadline.
    private bool BeforeDeadline(int zone,int travel,int rivalLeft)
    {
        if (!view.Map.TrenchVictory) return false;
        if (rivalLeft<0) return true;
        int deadline=rivalLeft*Battle.TicksPerSecond-view.Tick%Battle.TicksPerSecond;
        var capture=view.Captures[zone];
        int progress=capture.Claimant==view.Side ? capture.Ticks : 0;
        int delay=view.Control[zone]==view.Side ? 0 : Battle.CaptureTicks-progress;
        return (delay==0 ? travel : Math.Max(0,travel-1)+delay)<=deadline;
    }

    // Keep the classical order of participants, defence and HQ assignments.
    // Re-evaluate the legal zone alternatives after each reservation.
    private TargetChoice Alternatives(Piece unit,int ranked,int reference,Cell goal,int ticks)
    {
        var options=ImmutableArray.CreateBuilder<TargetOption>();
        var journey=ObserveJourney(unit,unit.Duty?.Zone ?? -1);
        int original=0;
        int ours=view.Control.Count(s=>s==view.Side), theirs=view.Control.Count(s=>s==view.Side.Other());
        int left=view.Map.TrenchVictory ? Seconds(view.Score,ours) : -1;
        int rivalLeft=view.Map.TrenchVictory ? Seconds(view.RivalScore,theirs) : -1;
        for (int i=0;i<assigned.Length;i++)
        {
            if (i==reference)
            {
                original=options.Count;
                Add(i,goal,ticks,true);
            }
            else if (ZoneDestination(unit,i,out int travel) is Cell site)
                Add(i,site,travel,false);
        }
        // Keep the precise destination if the ordinary planner would now
        // move the unit within its section. A pass never issues a stop.
        if (unit.Duty is { Kind:DutyKind.Zone } duty &&
            !options.Any(o=>o.Zone==duty.Zone && o.Goal==(unit.Target ?? unit.Cell)) &&
            Destination(unit,[unit.Target ?? unit.Cell],out int remaining) is Cell current &&
            view.Map.Zones[duty.Zone].Contains(current))
            Add(duty.Zone,current,remaining,false);
        Add(-1,unit.Target ?? unit.Cell,0,false);
        return new(view.Tick,view.Side,delegated,difficulty,unit.Id,original,options.ToImmutable())
            { RankedZone=ranked };

        void Add(int i,Cell site,int travel,bool classic)
        {
            bool wait=i<0;
            var zone=wait ? null : view.Map.Zones[i];
            var owner=wait ? null : view.Control[i];
            var capture=wait ? default : view.Captures[i];
            bool same=!wait && unit.Duty?.Zone==i;
            int contacts=zone==null ? 0 : view.Contacts.Count(p=>p.Kind.Captures() && p.Cell.Within(zone.Cell,5));
            int claim=capture.Claimant==null ? 0 : capture.Claimant==view.Side ? capture.Ticks : -capture.Ticks;
            options.Add(new(i,site,travel,[
                view.Map.TrenchVictory ? 1 : 0, delegated ? 1 : 0, (int)difficulty/2f, (float)unit.Health/unit.Stats.Health,
                (float)view.Score/Battle.VictoryScore, (float)view.RivalScore/Battle.VictoryScore, ours/3f, theirs/3f,
                left<0 ? -1 : (float)left/Battle.VictoryScore, rivalLeft<0 ? -1 : (float)rivalLeft/Battle.VictoryScore,
                travel/300f, wait ? 0 : assigned[i]/10f, owner==view.Side ? 1 : 0, owner==view.Side.Other() ? 1 : 0,
                claim/(float)Battle.CaptureTicks, capture.Contested ? 1 : 0, contacts/10f,
                zone?.Contains(unit.Cell)==true ? 1 : 0, same ? 1 : 0, same && site==(unit.Target ?? unit.Cell) ? 1 : 0,
                wait ? 1 : 0, classic ? 1 : 0, wait ? 0 : Priority(i)/100f,
                !wait && BeforeDeadline(i,travel,rivalLeft) ? 1 : 0,
                unit.Duty?.Kind==DutyKind.Zone ? Math.Min(1,(view.Tick-journey.Start)/120f) : 0,
                (journey.Distance-journey.Best)/(float)Math.Max(1,journey.Distance),
                Math.Min(1,journey.Stalled/3f)
            ]));
        }
    }
}

public sealed partial class Battle
{
    private readonly TargetEvaluator?[] evaluators=new TargetEvaluator?[2];
    private readonly PlanningRoutes?[] planningRoutes=new PlanningRoutes?[2];
    private readonly Dictionary<int,Strategy.Journey>?[] journeys=new Dictionary<int,Strategy.Journey>?[2];
    private int evaluatorRevision;
    internal Action<TargetChoice,int>? RecordTarget { get; set; }

    public void SetTargetEvaluator(Side side,TargetEvaluator? evaluator)
    {
        evaluators[(int)side]=evaluator;
        journeys[(int)side]=null;
        evaluatorRevision++;
    }

    internal void PlanTargets(BattleView view,Difficulty difficulty,bool delegated,IReadOnlySet<int>? busy=null)
    {
        var evaluator=evaluators[(int)view.Side];
        int revision=evaluatorRevision;
        // Computer orders issued earlier in the same pass are already in
        // busy. Use exactly the classical snapshot for both evaluations.
        var before=evaluator!=null && !delegated ? Observe(view.Side) : view;
        var strategy=new Strategy(view,difficulty,delegated,evaluator,RecordTarget,planningRoutes[(int)view.Side])
            { Previous=journeys[(int)view.Side] };
        planningRoutes[(int)view.Side]=strategy.Routes;
        var plan=strategy.Plan(busy);
        if (evaluator!=null)
        {
            // Evaluation can be interrupted by a command, pause or F2 change.
            // Reject the whole allocation before committing any reservation.
            var now=Observe(view.Side);
            if (Paused || Finished || Tick!=view.Tick || revision!=evaluatorRevision ||
                now.DefaultAutonomy!=before.DefaultAutonomy || !now.Own.SequenceEqual(before.Own) ||
                !now.Contacts.SequenceEqual(before.Contacts) || now.Board!=before.Board ||
                !now.Breaches.SetEquals(before.Breaches)) return;
        }
        journeys[(int)view.Side]=strategy.Journeys;
        foreach (var action in plan) AssignDuty(view.Side,action);
    }
}
