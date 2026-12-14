namespace Redoubt;

public sealed partial class Attempt
{
    private int? prediction;
    private int seenAt, changes;
    private bool visible, inspected;
    private Side?[]? owners;
    private static readonly string[] outcomes=["Sieg","Unentschieden","Niederlage"];
    public bool AwaitingPrediction => !Ended && prediction==null && Start.Source!=RunSource.Simulation &&
        (Start.Id is LessonBook.Race or LessonBook.Route || Start.Id==LessonBook.Hide && stage==3);
    public IReadOnlyList<string> Options => Start.Id switch
    {
        LessonBook.Hide => ["Sichtbar","Verborgen"],
        LessonBook.Race => outcomes,
        LessonBook.Route => ["Weg A","Weg B"],
        _ => []
    };
    public bool Predict(int choice)
    {
        if (!AwaitingPrediction || (uint)choice>=Options.Count) return false;
        prediction=choice;
        if (Start.Id!=LessonBook.Hide) stage=1;
        else if (Start.Opponent!=null) stage=4;
        return true;
    }

    internal bool CanInspect => Start.Id!=LessonBook.Hide || prediction!=null && stage==3;
    internal void Inspect(BattleView v)
    {
        if (Start.Id!=LessonBook.Hide) return;
        if (v.Side!=Start.Side)
        {
            visible=v.Contacts.Any(p=>p.Id==2);
            inspected=true;
        }
        else if (inspected) stage=4;
    }

    private void ObserveStatus(BattleView v,Battle game)
    {
        var p=v.Own.FirstOrDefault(u=>u.Id==2);
        if (stage==5)
        {
            Report=$"Gesehen · Vorbereitung · Verborgen · Halt\nPrognose {Options[prediction!.Value]} · Gegensicht {(visible ? "sichtbar" : "verborgen")}";
            if ((prediction==0)!=visible) Fail("Gegensicht falsch eingeschätzt");
            return;
        }
        if (p?.Assignment is not AmbushOrder a)
        {
            if (stage!=0) Fail("Auftrag vor dem Vergleich beendet");
            return;
        }
        if (p.Target!=null) { Status="Unterwegs"; return; }
        if (a.ReadyAt==null)
        {
            if (stage!=1) seenAt=v.Tick;
            stage=1;
            Status="Gesehen";
        }
        else if (!a.Hidden)
        {
            stage=2;
            Status="Vorbereitung";
        }
        else if (stage<3)
        {
            stage=3;
            visible=game.Observe(Start.Side.Other()).Contacts.Any(c=>c.Id==p.Id);
            Status="Verborgen · Gegensicht schätzen";
        }
        else Status=stage==4 ? "Vergleich erfasst · Auftrag beenden" : "Vorhersage gespeichert · F3";
    }

    public int Forecast()
    {
        var states=Lesson.Sections;
        int own=states.Sum(s=>Start.Side==Side.Blue ? s.Blue : s.Gold);
        int other=states.Sum(s=>Start.Side==Side.Blue ? s.Gold : s.Blue);
        int a=states.Count(s=>s.Owner==Start.Side), b=states.Count(s=>s.Owner==Start.Side.Other());
        while (Math.Max(own,other)<Battle.VictoryScore && a+b!=0) { own+=a; other+=b; }
        return 1+other.CompareTo(own);
    }

    private void Standings(BattleView v)
    {
        owners??=Lesson.Sections.Select(s=>s.Owner).ToArray();
        for (int i=0;i<owners.Length;i++)
            if (v.Control[i]!=owners[i]) { owners[i]=v.Control[i]; changes++; }
        Status=$"{v.Score} : {v.RivalScore} · Wechsel {changes}";
        if (!v.Finished) return;
        string Contributions(bool blue,int[] totals)
        {
            int[] initial=Lesson.Sections.Select(s=>blue ? s.Blue : s.Gold).ToArray();
            return $"{initial.Sum()} + {string.Join(" + ",totals.Zip(initial,(a,b)=>a-b))} = {totals.Sum()}";
        }
        Report=$"Prognose {(prediction is int n ? outcomes[n] : "–")} · unverändert {outcomes[Forecast()]} · tatsächlich {v.Outcome} · Wechsel {changes}"+
            $"\nStart + A + B + C   ·   Eigene {Contributions(v.Side==Side.Blue,v.Points)}   ·   Gegner {Contributions(v.Side==Side.Gold,v.RivalPoints)}";
        if (Start.Source==RunSource.Simulation ? v.Outcome=="Sieg" : prediction==Forecast()) stage=2;
        else Fail(Start.Source==RunSource.Simulation ? v.Outcome : "Prognose bei unverändertem Besitz verfehlt");
    }

    public Cell[]? PreviewPath(Cell target)
    {
        var sites=Lesson.Units.Where(u=>!u.Kind.Mobile()).SelectMany(u=>
            (u.Kind==Kind.HQ ? Lesson.Map.Headquarters(u.Side) : Footprint.Site(u.Kind,u.Cell)).Cells()).ToHashSet();
        return Lesson.Map.Board.Route(Lesson.Units[2].Cell,target,sites);
    }

    // Separate battles also isolate movement cooldowns and random streams.
    public int? ArrivalTicks(Cell target)
    {
        var game=Lesson.Create();
        game.Order(Start.Side,[2],OrderKind.Advance,point:target);
        while (game.Tick<Lesson.Limit)
        {
            var p=game.Observe(Start.Side).Own.Single(p=>p.Id==2);
            if (p.Cell==target) return game.Tick;
            if (p.Target==null) return null;
            game.Advance();
        }
        return null;
    }

    private void Arrival(BattleView v)
    {
        var p=v.Own.SingleOrDefault(p=>p.Id==2);
        if (p==null) { Fail("Trupp fehlt"); return; }
        int reached=p.Cell==Plan.First ? 0 : p.Cell==Plan.Second ? 1 : -1;
        Status=$"Schritt {v.Tick} · Wechsel {changes}";
        if (Start.Source==RunSource.Simulation)
        {
            // The classical planner may occupy any site in the zone. Only
            // the human time trial orders the exact centre of the marker.
            if (p.Duty is { Kind:DutyKind.Zone } duty)
            {
                stage=1;
                if (v.Map.Zones[duty.Zone].Contains(p.Cell))
                {
                    stage=2;
                    Report=$"Ziel {(char)('A'+duty.Zone)} · Ankunft in Schritt {v.Tick}";
                }
            }
            return;
        }
        if (reached<0 && p.Directed) return;
        int? a=ArrivalTicks(Plan.First), b=ArrivalTicks(Plan.Second!.Value);
        static string Show(int? n) => n?.ToString() ?? "gesperrt";
        Report=$"Schritte · A {Show(a)} · B {Show(b)} · Wahl {(prediction==null ? "–" : Options[prediction.Value])}"+
            $"\nAnkunft {(reached<0 ? "–" : $"{Options[reached]} in {v.Tick} Schritten")} · Wechsel {changes}";
        if (reached<0) Fail("Ziel unerreichbar oder Marsch unterbrochen");
        else if (prediction!=reached || (prediction==0 ? a : b) > (prediction==0 ? b : a))
            Fail("Schnelleren Weg verfehlt");
        else stage=2;
    }
}
