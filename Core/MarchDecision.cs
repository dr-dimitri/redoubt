using System.Text.Json.Serialization;

namespace Redoubt;

public enum MarchAction { Advance, Fight, Cover, Bypass, Screen, Bounding, Regroup }

public readonly record struct BoundEstimate(int Threats,bool GuardedGoal,int Sheltered,int DelayTicks,bool Engaged=false);

// A decision is a snapshot, separate from the orders that carry it out.
// No unit IDs, hidden orders, random source or mutable path data enter the rating.
public readonly record struct MarchSituation(MarchTactic Tactic, int Fit, int Losses, int Health,
    int Firepower, Kind Enemy, int EnemyHealth, bool EnemyCover, int Threats, bool Exposed,
    int Distance, bool Urgent)
{
    public int ExtraSteps { get; init; }
    public int DelayTicks { get; init; }
    public int Guards { get; init; }
    public int Sheltered { get; init; }
    public int GuardRisk { get; init; }
    public int ReturnTicks { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public BoundEstimate? Bound { get; init; }
    internal static int GuardLimit(int fit) => fit>=8 ? 2 : fit>=6 ? 1 : 0;
    public int MaxGuards => GuardLimit(Fit);
    public int MaxDetour => Tactic==MarchTactic.Objective || Urgent ? 7 : 3;
}

public readonly record struct MarchOption(MarchAction Action, int Cost)
{
    public string Label => Action switch
    {
        MarchAction.Advance => "Weitermarsch",
        MarchAction.Bypass => "Umgehen",
        MarchAction.Screen => "Binden",
        MarchAction.Bounding => "Überschlagend",
        MarchAction.Regroup => "Sammeln",
        MarchAction.Cover => "Deckung",
        _ => "Gemeinsam kämpfen"
    };
}

public sealed record MarchDecision(MarchSituation Situation, MarchOption Choice,
    MarchOption? Alternative, string Reason)
{
    internal static int Power(Kind kind,int health)
    {
        var stats=kind.Info();
        return stats.Power*Battle.TicksPerSecond*health/(stats.Cooldown*100);
    }

    // Hard exclusions never enter the comparison as a merely expensive option.
    // Use the ordinary combat stop, with a preference for cover under pressure.
    internal static MarchDecision Together(MarchSituation s,string reason)
    {
        int enemy=Power(s.Enemy,s.EnemyHealth);
        bool protect=s.Exposed && (s.Threats>1 || s.Enemy is Kind.Nest or Kind.Flame or Kind.Sniper ||
            s.EnemyCover || enemy>=s.Firepower || s.Health<75);
        int priority=(s.Tactic==MarchTactic.Objective ? 6 : 0)+(s.Urgent ? 8 : 0);
        int rifle=Power(Kind.Infantry,100);
        int advantage=Math.Clamp(s.Firepower/rifle-6,0,4);
        int cost=10+enemy+(s.EnemyCover ? 3 : 0)+priority-advantage;
        return new(s,new(protect ? MarchAction.Cover : MarchAction.Fight,cost),null,reason);
    }

    // Compare relative costs, not predicted seconds. One point for each extra
    // movement tick. Keeping the platoon intact wins ties with a screen.
    internal static MarchDecision Compare(MarchSituation s)
    {
        var together=Together(s,"");
        int cost=s.DelayTicks;
        string reason=s.Urgent ? "Einnahme eilt" : s.ExtraSteps>3 ? "Auftrag hat Vorrang" : "Weg außerhalb der Reichweite";
        const string delay="Umweg zu langsam";
        string stay=delay;
        if (s.Exposed)
        {
            int losses=4*s.Losses, health=(100-s.Health)/4;
            int distance=s.Distance<=Platoon.Radius+2 ? 6 : 0;
            int cover=s.EnemyCover ? 10 : 0;
            int separation=s.ReturnTicks/2;
            int reserve=2*Math.Max(0,8-s.Fit);
            cost+=3*s.Guards+reserve+losses+health+distance+cover+separation+s.GuardRisk-2*s.Sheltered;
            if (!s.Urgent) reason=s.Sheltered>0 ? "Sicherung in Deckung" : "Flanke mit freiem Rückweg";
            if (cost>=together.Choice.Cost) stay=new (int Cost,string Reason)[] {
                (losses,"Verluste im Zug"), (health,"Zug angeschlagen"), (cover,"Gegner in Deckung"),
                (distance,"Ziel in der Nähe"), (separation,"Rückweg zu lang"), (s.DelayTicks,delay),
                (s.GuardRisk,"Sicherung gefährdet"), (reserve+3*s.Guards,"Zu wenig Reserve")
            }.MaxBy(p=>p.Cost).Reason;
        }
        var pass=new MarchOption(s.Exposed ? MarchAction.Screen : MarchAction.Bypass,cost);
        return cost<together.Choice.Cost || !s.Exposed && cost==together.Choice.Cost
            ? new(s,pass,together.Choice,reason)
            : together with { Alternative=pass, Reason=stay };
    }

    // Only compare a feasible bound with the best existing option.
    // More time spent waiting for the formation weighs against a tight deadline.
    internal MarchDecision CompareBound(BoundEstimate estimate)
    {
        var s=Situation with { Bound=estimate };
        int delay=estimate.DelayTicks/2;
        int priority=(s.Tactic==MarchTactic.Objective ? 10 : 0)+(s.Urgent ? 18 : 0);
        int strength=4*s.Losses+(100-s.Health)/4+2*Math.Max(0,6-s.Fit);
        int protection=Math.Min(4,2*estimate.Sheltered);
        int danger=(estimate.GuardedGoal ? 6 : 0)+4*Math.Min(2,estimate.Threats-1);
        int contact=estimate.Engaged ? 10 : 0;
        var bound=new MarchOption(MarchAction.Bounding,Math.Max(1,12+delay+priority+strength+contact-protection-danger));
        if (bound.Cost<Choice.Cost)
        {
            string reason=estimate.GuardedGoal ? "Verteidigtes Ziel" :
                estimate.Threats>1 ? "Mehrere Gegner" : "Marschweg bedroht";
            return new(s,bound,Choice,reason);
        }
        if (Alternative is { } other && other.Cost<=bound.Cost) return this with { Situation=s };
        string stay=estimate.Engaged ? "Zug im Gefecht" : strength>delay && strength>priority ? "Zug angeschlagen" :
            s.Urgent ? "Einnahme eilt" : "Sprung zu langsam";
        return new(s,Choice,bound,stay);
    }
}
