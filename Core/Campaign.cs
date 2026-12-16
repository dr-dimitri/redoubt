namespace Redoubt;

public enum Chapter { LaBoisselle, Beaumont, Longueval, Serre, Pozieres }

public sealed record CampaignMission(Chapter Id, Scenario Map, string Objective, int Limit,
    int Fast, string Bonus)
{
    public bool Opponent => Id is not (Chapter.LaBoisselle or Chapter.Longueval);
    public string SpeedGoal => $"In höchstens {Fast} s gewinnen";
    public static IReadOnlyList<CampaignMission> All { get; } =
    [
        new(Chapter.LaBoisselle,Somme.LaBoisselle,"Erreiche A innerhalb von 90 Sekunden.",90,45,"Vor A auch B erreichen"),
        new(Chapter.Beaumont,Somme.TrenchMaps[0],"Halte zwei Gräben gleichzeitig für 15 Sekunden.",240,90,"Dabei B halten"),
        new(Chapter.Longueval,Somme.Longueval,"Führe zwei Starttrupps jeweils über A nach B.",150,75,"Alle drei durch A führen"),
        new(Chapter.Serre,Somme.SerreSections,"Halte mit deinen drei Zügen B für 30 Sekunden.",300,105,"Am Ende auch A oder C halten"),
        new(Chapter.Pozieres,Somme.TrenchMaps[1],"Gewinne die Grabenherrschaft mit 300 Punkten.",0,210,"Am Ende alle drei Gräben halten")
    ];

    public Battle Create(Side side,int seed)
    {
        var rules=BattleRules.Regular with { Computer=Opponent, Score=Id==Chapter.Pozieres };
        var starts=Map.Starts.Where(p=>p.Kind==Kind.HQ || Id!=Chapter.Serre && (Opponent || p.Side==side));
        var match=new Battle(Map,seed,rules,starts);
        match.BeginCampaign(this,side);
        return match;
    }
}

public sealed class CampaignRun(CampaignMission mission,Side player)
{
    public CampaignMission Mission { get; } = mission;
    public Side Player { get; } = player;
    public int Held { get; private set; }
    public bool Bonus { get; private set; }
    public bool Fast { get; private set; }
    public int Stars { get; private set; }
    private readonly HashSet<int> convoy = [], passed = [], arrived = [];
    public string Status => Mission.Id switch
    {
        Chapter.LaBoisselle => Bonus ? "B erreicht   ·   Weiter nach A" : "Ziel A   ·   Bonus über B",
        Chapter.Longueval => $"Über A   {passed.Count}/3     ·     In B   {arrived.Count}/2",
        Chapter.Beaumont => $"Zwei Gräben   {Held/Battle.TicksPerSecond}/15 s",
        Chapter.Serre => $"Graben B   {Held/Battle.TicksPerSecond}/30 s",
        _ => "300 Punkte"
    };

    internal void Register(IEnumerable<Piece> units)
    {
        convoy.UnionWith(units.Where(p=>p.Side==Player && p.Kind.Captures()).Select(p=>p.Id));
    }

    internal bool Evaluate(int tick,Side?[] control,IEnumerable<Piece> units,bool finalVictory)
    {
        int count=control.Count(c=>c==Player);
        bool success;
        switch (Mission.Id)
        {
            case Chapter.LaBoisselle:
                success=control[0]==Player;
                if (!success && control[1]==Player) Bonus=true;
                break;
            case Chapter.Longueval:
                foreach (var p in units.Where(p=>convoy.Contains(p.Id)))
                {
                    if (Mission.Map.Zones[0].Contains(p.Cell)) passed.Add(p.Id);
                    if (passed.Contains(p.Id) && Mission.Map.Zones[1].Contains(p.Cell)) arrived.Add(p.Id);
                }
                Bonus=passed.Count==3;
                success=arrived.Count>=2;
                break;
            case Chapter.Beaumont:
                Held=count>=2 ? Held+1 : 0;
                Bonus=control[1]==Player;
                success=Held>=15*Battle.TicksPerSecond;
                break;
            case Chapter.Serre:
                Held=control[1]==Player ? Held+1 : 0;
                Bonus=count>=2;
                success=Held>=30*Battle.TicksPerSecond;
                break;
            default:
                Bonus=count==3;
                success=finalVictory;
                break;
        }
        Fast=tick<=Mission.Fast*Battle.TicksPerSecond;
        Stars=success ? 1+(Fast ? 1 : 0)+(Bonus ? 1 : 0) : 0;
        return success || Mission.Limit>0 && tick>=Mission.Limit*Battle.TicksPerSecond;
    }
}

public sealed partial class Battle
{
    public CampaignRun? Campaign { get; private set; }

    internal void BeginCampaign(CampaignMission mission,Side player)
    {
        if (mission.Id==Chapter.Serre) DeployPlatoons();
        Campaign=new(mission,player);
        Campaign.Register(pieces.Values);
    }

    private void UpdateCampaign()
    {
        if (Campaign is not { } run) return;
        if (!run.Evaluate(Tick,control,pieces.Values,Finished && winner==run.Player)) return;
        Finished=true;
        winner=run.Stars>0 ? run.Player : run.Player.Other();
    }
}
