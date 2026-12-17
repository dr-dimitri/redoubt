using System.Collections.Immutable;

namespace Redoubt;

// Markers and task text stay with the lesson, outside the two observations.
public sealed record ExercisePlan(string Brief, Cell First, Cell? Second=null);
internal sealed record Milestone(int Number,string Title,string Hint) : LessonGoal(Title,Hint)
{
    public override bool Met(BattleView view,int stage) => stage>=Number;
}

public static partial class LessonBook
{
    public const string Drum="trommelfeuer", Line="sperrfeuer", Hide="hinterhalt",
        Mass="infanteriemassenangriff", Race="wettlauf", Route="umweg",
        Leader="fuehrungswechsel", Release="freigabe", Aid="sanitaetsdienst", Passage="feindkontakt",
        Bounds="sprungwechsel";

    private static int Layout(LessonStart start) => start is { Version:2, Id:Mass or Race or Route } ? start.Seed-11000 :
        start.Mode==LessonMode.Challenge
        ? (start.Seed-FirstVariant)%40 : 0;

    private static Lesson Exercise(LessonStart start,string title,Scenario map,ExercisePlan plan,
        IEnumerable<Deployment> units,(string title,string hint)[] steps,
        ImmutableArray<SectionState> sections=default,int seconds=180)
    {
        bool ai=start.Opponent!=null;
        var rules=new BattleRules(ai,!ai && start.Id==Hide,false,start.Id==Race);
        // Only these free-choice layouts have a learning split. The test
        // runner can replay any of them without submitting training samples.
        var set=SampleSet.Regression;
        if (start.Source==RunSource.Simulation &&
            (start.Id is Race or Route || start.Id==Mass && start.Unbound))
            set=(Layout(start)+(start.Version==2 ? 8 : 0)) switch
            {
                <8 => SampleSet.Regression, <32 => SampleSet.Training,
                <36 => SampleSet.Validation, _ => SampleSet.Test
            };
        var goals=steps.Select((g,i)=>(LessonGoal)new Milestone(i+1,g.title,g.hint)).ToImmutableArray();
        return new(start,title,map,rules,
            [new(Side.Blue,map.Base(Side.Blue),Kind.HQ),new(Side.Gold,map.Base(Side.Gold),Kind.HQ),..units],
            sections.IsDefault ? [] : sections,[],goals,seconds*Battle.TicksPerSecond,set) { Plan=plan };
    }

    private static Lesson Fire(LessonStart s)
    {
        var map=Somme.LaBoisselle;
        bool blue=s.Side==Side.Blue;
        bool variable=s.Mode==LessonMode.Challenge;
        if (s.Id==Drum)
        {
            var focus=map.Lines[(int)s.Side.Other()].Front.MinBy(c=>Math.Abs(c.Y-17-Layout(s)%5));
            int x=blue ? 10 : 65;
            var units=new List<Deployment>{ new(s.Side,new(x,18),Kind.Heavy) };
            if (variable)
            {
                units.Add(new(s.Side,new(x,19),Kind.Officer));
                units.Add(new(s.Side,new(x,21),Kind.Heavy));
            }
            return Exercise(s,"Trommelfeuer",map,new("Bestätige die Grabenlinie. Beende den Auftrag erst beim Signal.",focus),units,
            [
                ("Linie bestätigen","Artillerie wählen. Trommelfeuer in der Leiste anklicken. Die Umrandung zeigt die zusammenhängende Linie."),
                ("Signal abwarten","In der Liste steht jetzt Trommelfeuer. Warte auf das Signal im Aufgabenfeld."),
                ("Auftrag beenden","Jetzt S für Halt drücken. Der Eintrag in der Liste verschwindet.")
            ]);
        }
        var a=new Cell(24+(variable ? 1+Layout(s)%3 : 0),30);
        var b=new Cell(44-Layout(s)/4%3,30);
        return Exercise(s,"Sperrfeuer",map,new(s.Mode==LessonMode.Guided
                ? "Bestätige die Linie 1–2. Die Vorschau zeigt auch ausgelassene Felder."
                : "Bestätige 1–2 auf der Minikarte. Verwirf danach eine neue Vorschau.",a,b),
            [new(s.Side,new(blue ? a.X : b.X,29),Kind.Field)],
            s.Mode==LessonMode.Guided
                ? [("Linie bestätigen","Artillerie wählen, I, dann von 1 nach 2 ziehen oder beide Punkte anklicken. Lücken zählen nicht mit.")]
                : [("Minikarte nutzen",""),("Vorschau verwerfen","")]);
    }

    private static Lesson Ambush(LessonStart s)
    {
        bool house=s.Mode==LessonMode.Independent || Layout(s)%2==1;
        var site=house ? new Cell(32,14) : new Cell(41,17);
        int shift=Layout(s)/2%2;
        return Exercise(s,"Hinterhalt",Somme.Longueval,
            new($"Nutze {(house ? "das Haus" : "den Trichter")}. Schätze die Gegensicht ein und beende den Auftrag.",site,
                house ? new(48,14) : new(25,17)),
            [new(s.Side,house ? new(32,15) : site,Kind.Infantry),
             new(s.Side.Other(),house ? new(37-shift,14) : new(36+shift,17),Kind.Officer)],
            [
                ("Gesehen","Infanterie wählen, Umschalt+H und den markierten Trichter anklicken. Gesehen blockiert die Vorbereitung."),
                ("Vorbereitung","Sobald die Sicht endet, beginnt die Vorbereitung von selbst. Achte auf die Anzeige."),
                ("Verborgen","Die Restzeit läuft. Schätze anschließend die Sicht der Gegenseite ein."),
                (s.Opponent==null ? "F3 und zurück" : "Sicht schätzen","Vergleiche Spielfeld und Minikarte mit F3. Mit F3 wieder zurückwechseln."),
                ("Status zurücksetzen","Wähle die Infanterie erneut und beende den Auftrag mit S.")
            ]);
    }

    internal static int MassStrength(LessonStart s) => s.Version<3 ? 10 : Platoon.Limit;

    private static int MarchVariant(LessonStart s) => s.Id==Bounds
        ? (s.Mode==LessonMode.Independent ? 1 : Layout(s)%5)
        : (s.Version==1 ? 0 : s.Mode==LessonMode.Independent ? 1 : Layout(s)%4);

    internal static string MarchName(LessonStart s) => (s.Id,MarchVariant(s)) switch
    {
        (Bounds,0) => "Frühe Sicht", (Bounds,1) => "Doppelposten", (Bounds,2) => "Freier Weg",
        (Bounds,3) => "MG am Wegrand", (Bounds,4) => "Später Kontakt",
        (_,1) => "Pionier am Weg", (_,2) => "MG-Stellung", (_,3) => "Verteidigtes Ziel", _ => "Flankenposten"
    };

    // Keep the lane, defenders, side and F2 level. The guided approach
    // shares its deployment with the first challenge in the book.
    public static LessonStart? OtherBalloonSetup(LessonStart s)
    {
        if (s.Id!=Bounds || MarchVariant(s) is not (0 or 4)) return null;
        int seed=FirstVariant+Layout(s)+(MarchVariant(s)==0 ? 4 : -4);
        return s with { Mode=LessonMode.Challenge,Seed=seed };
    }

    private static List<Deployment> MarchColumn(Side side,Func<int,int,Cell> at)
    {
        var units=new List<Deployment> { new(side,at(0,0),Kind.Officer) };
        for (int i=0;i<MarchReport.Squads;i++)
            units.Add(new(side,at(i%3-1,i<3 ? 2 : i<6 ? -2 : 1),Kind.Infantry));
        return units;
    }

    // The early and late approach differ only in the presence of a balloon.
    // No scripted decisions or extra enemy information enter the platoon.
    private static Lesson Leapfrog(LessonStart s)
    {
        int lane=Layout(s)/5, variant=MarchVariant(s);
        int dir=s.Side==Side.Blue ? 1 : -1;
        int flank=lane<4 ? 1 : -1;
        Cell At(int forward,int lateral=0) => new(41+dir*(forward-12),14+lane%4+lateral);
        var units=MarchColumn(s.Side,At);
        void Post(int ahead,int offset,Kind kind=Kind.Infantry) =>
            units.Add(new(s.Side.Other(),At(ahead,flank*offset),kind));
        switch (variant)
        {
            case 0:
            case 4:
                Post(12,1);
                Post(14,-1);
                break;
            case 1:
                Post(9,2);
                Post(11,-2);
                break;
            case 2:
                Post(11,10);
                break;
            case 3:
                Post(10,3,Kind.Nest);
                break;
        }
        if (variant!=4) units.Add(new(s.Side,At(4,5),Kind.Balloon));
        var goal=At(variant is 0 or 4 ? 16 : 21);
        string brief=$"{MarchName(s)} · Bringe den Offizier und mindestens sechs Trupps zu Punkt 1.";
        return Exercise(s,"Überschlagendes Vorgehen",Somme.Serre,new(brief,goal),units,
            [
                ("Zug 1 vorrücken lassen","Lass Flexibel eingestellt. Wähle mit Z + 1 den Zug und klicke mit M auf Punkt 1."),
                ("Gemeinsam ankommen","Öffne Zug. Unter Taktik siehst du, wie der Offizier den Weg beurteilt.")
            ],seconds:90);
    }

    private static Lesson MarchPast(LessonStart s)
    {
        int layout=Layout(s);
        int variant=MarchVariant(s);
        int lane=s.Version==1 ? layout%10 : layout/4;
        int dir=s.Side==Side.Blue ? 1 : -1;
        int x=dir==1 ? 28 : 54, y=14+lane%5;
        Cell At(int forward,int flank=0) => new(x+forward*dir,y+flank);
        var units=MarchColumn(s.Side,At);
        units.Add(variant==1 ? new(s.Side.Other(),At(7,-2),Kind.Pioneer) :
            new(s.Side.Other(),At(6,4),Kind.Infantry));
        int offset=lane/5;
        switch (variant)
        {
            case 0:
                units.Add(new(s.Side.Other(),At(17,-1-offset),Kind.Pioneer));
                break;
            case 1:
                units.Add(new(s.Side.Other(),At(15+offset,4),Kind.Infantry));
                break;
            case 2:
                units.Add(new(s.Side.Other(),At(15,-3+offset),Kind.Nest));
                break;
            case 3:
                units.Add(new(s.Side.Other(),At(18,-1-offset),Kind.Infantry));
                units.Add(new(s.Side.Other(),At(22,2),Kind.Infantry));
                break;
        }
        string brief=s.Version==1 ? "Führe Zug 1 an zwei Gegnern vorbei zu Punkt 1. Bringe mindestens sechs Trupps mit." :
            $"{MarchName(s)} · Führe Zug 1 mit Offizier und mindestens sechs Trupps zu Punkt 1.";
        return Exercise(s,"Feindkontakt auf dem Marsch",Somme.Serre,new(brief,At(23)),units,
            [
                ("Position befehlen","Z + 1 wählt den Zug. Unter Zug kannst du die Taktik wechseln. Mit M Punkt 1 anklicken."),
                ("Gemeinsam ankommen","Lass den Zug vorrücken. Die Sicherung kehrt selbst zurück. Im Zugmenü kannst du sie zurückrufen.")
            ],seconds:90);
    }

    private static Lesson Platoons(LessonStart s)
    {
        int layout=Layout(s), back=s.Side==Side.Blue ? -1 : 1;
        var map=Somme.SerreSections;
        var units=new List<Deployment>();
        for (int i=0;i<3;i++)
        {
            int x=41+back*(7+layout/4);
            int y=(s.Version==2 ? 11 : 16)+i*3+layout%4;
            units.Add(new(s.Side,new(x,y),Kind.Officer));
            for (int j=0;j<MassStrength(s);j++)
                units.Add(new(s.Side,new(x+back*(1+j%4),y+j/4-1),Kind.Infantry));
        }
        if (s.Opponent!=null)
            units.Add(new(s.Side.Other(),new(41-back*12,18),Kind.Infantry));
        return Exercise(s,"Infanteriemassenangriff",map,
            new((s.Unbound ? "Ohne Zugbindung" : "Drei Züge")+" · Halte B für 30 Sekunden. Erreiche erst danach C.",
                map.Zones[1].Cell,map.Zones[2].Cell),units,
            [
                ("B einnehmen",s.Unbound ? "Wähle Trupps oder eine Auswahlgruppe und klicke mit rechts oben auf B."
                    : "Zug mit Z + Ziffer oder per Klick auf den Offizier wählen. Dann Rechtsklick oben auf B."),
                ("30 s halten","B muss durchgehend dir gehören. Ein persönlicher Auftrag hat Vorrang vor dem Zugauftrag."),
                ("C erreichen","Schicke nach Ablauf der Haltezeit einen Trupp aus der Startaufstellung nach C.")
            ],seconds:300);
    }

    private static Lesson Score(LessonStart s)
    {
        var map=Somme.SerreSections;
        int n=Layout(s);
        bool variable=s.Mode==LessonMode.Challenge;
        bool two=s.Mode==LessonMode.Independent || variable && n%2==1;
        int own=variable ? 264+n%11 : 288, other=variable ? 266+n%13 : 280;
        if (s.Version==2) (own,other)=(252+n%11,255+n%13);
        SectionState State(bool ours,int a,int b) => new(ours ? s.Side : s.Side.Other(),
            s.Side==Side.Blue ? a : b,s.Side==Side.Blue ? b : a);
        var units=new List<Deployment>{ new(s.Side,new(41+(s.Side==Side.Blue ? -5 : 5),17+n/8),Kind.Infantry) };
        if (variable)
        {
            units.Add(new(s.Side,map.Zones[2].Cell,Kind.Infantry));
            if (s.Opponent!=null)
                units.Add(new(s.Side.Other(),new(41+(s.Side==Side.Blue ? 9 : -9),21),Kind.Infantry));
        }
        return Exercise(s,"Wettlauf um 300",map,
            new($"Bei gleichem Besitz · {own} (+{(two ? 2 : 1)}/s) gegen {other} (+{(two ? 1 : 2)}/s). Wer gewinnt?",map.Zones[1].Cell),units,
            [
                ("Prognose abgeben","Ein Punkt pro eigenem Abschnitt und Sekunde. Beide Seiten erhalten ihre Punkte gleichzeitig."),
                ("Endstand prüfen","Beobachte A, B und C. Bis zum vollständigen Wechsel punktet der bisherige Besitzer.")
            ],[State(true,own,0),State(two,0,other/2),State(false,0,other-other/2)],60);
    }

    private static readonly Scenario northClosed=Somme.Longueval.ClosePassage(new(36,13));
    private static readonly Scenario southClosed=Somme.Longueval.ClosePassage(new(40,23));

    private static Lesson Detour(LessonStart s)
    {
        int n=Layout(s);
        var map=n%2==0 ? northClosed : southClosed;
        var start=new Cell(n<8 ? 38 : 38+(n/4-1)*(n%4<2 ? -1 : 1),18);
        if (s.Version==2) start=new(38+(n/4+1)*(n%4<2 ? -1 : 1),19);
        var units=new List<Deployment>{ new(s.Side,start,Kind.Infantry) };
        if (s.Version==1 && n is 2 or 5)
            foreach (var site in Board.Cardinal(map.Zones[0].Cell))
                units.Add(new(s.Side,site,Kind.Sandbags));
        return Exercise(s,"Der längere Weg",map,
            new("Welcher Weg ist schneller? Die Auswahl startet den Marsch.",map.Zones[0].Cell,map.Zones[1].Cell),units,
            [
                ("Weg schätzen","Vergleiche die Wege A und B bei gleicher Luftlinie. Die Vorschau berücksichtigt das Gelände."),
                ("Ankunft messen","Lass den Marsch auslaufen. Beide Zeiten stammen aus getrennten Läufen ab demselben Startfeld.")
            ]);
    }

    private static Lesson Relief(LessonStart s)
    {
        int d=s.Side==Side.Blue ? 1 : -1;
        int x=41-11*d;
        bool ready=s.Mode==LessonMode.Guided;
        return Exercise(s,"Führungswechsel",Somme.SerreSections,
            new(ready ? "Weise dem Zug einen freien Offizier zu. Warte die Übergabe ab."
                : s.Mode==LessonMode.Challenge ? "Bestelle Ersatz, storniere und bestelle erneut. Halte den Zug zusammen."
                : "Bestelle einen Ersatzoffizier. Erhalte Zugauftrag und persönlichen Halt.",new(x+6*d,19)),
            [new(s.Side,new(x,19),Kind.Officer),new(s.Side,new(x,20),Kind.Infantry),
             new(s.Side,new(x,18),Kind.Infantry),new(s.Side,new(x+d,19),Kind.Infantry),
             new(s.Side,new(x-d*(ready ? 8 : 3+Layout(s)%3),19),ready ? Kind.Officer : Kind.Barracks)],
            [
                ("Ersatz zuweisen","Zugzeile wählen, mit Umschalt den freien Offizier hinzufügen. Im Menü Zug den Offizier zuweisen."),
                ("Übergabe prüfen","Eine Zuweisung ist noch keine Übernahme. Warte, bis der Offizier den Zug erreicht hat.")
            ]);
    }

    private static Lesson Orders(LessonStart s)
    {
        int x=s.Side==Side.Blue ? 10 : 65;
        bool patrol=s.Mode==LessonMode.Challenge;
        var units=new List<Deployment>();
        for (int i=0;i<3;i++) units.Add(new(s.Side,new(x,15+3*i),Kind.Infantry));
        if (patrol) units.Add(new(s.Side,new(x,24),Kind.Officer));
        return Exercise(s,"Halt und Freigabe",Somme.LaBoisselle,
            new(patrol ? "Mit 0 zur Vorgabe. Vorschau für die Patrouille abbrechen, dann F2 Stufe 4 und J."
                : "Gib von oben nach unten Halt, Stellung und Marsch. Dann F2 Stufe 4 und J.",new(x,15)),
            units,
            [
                ("Drei Aufträge", "Wähle die Trupps einzeln. Oben S, Mitte V, unten ein entferntes Marschziel per Rechtsklick."),
                ("Stufe 4", "Prüfe Halt, Stellung und Ziel in der Liste. F2 öffnen, mit Tab zur Vorgabe, dann 4."),
                ("Gemeinsam freigeben","Alle drei auswählen und J drücken. Halt und Stellung enden, der Marsch läuft weiter.")
            ]);
    }

    private static Lesson Medics(LessonStart s)
    {
        bool extra=s.Mode==LessonMode.Challenge;
        s=s with { Level=s.Mode==LessonMode.Guided || !extra && s.Level==Autonomy.Manual
            ? Autonomy.Manual : Autonomy.Support };
        var units=new List<Deployment>{
            new(s.Side,new(54,18),Kind.Medic),new(s.Side,new(54,17),Kind.Infantry),
            new(s.Side,new(52,18),Kind.Infantry),new(s.Side,extra ? new(53,21) : new(55,20),Kind.Infantry)
        };
        if (extra)
        {
            units.Add(new(s.Side,new(52,16),Kind.Medic));
            foreach (var site in Board.Cardinal(units[3].Cell))
                units.Add(new(s.Side,site,Kind.Sandbags));
        }
        return Exercise(s,"Sanitätsdienst",Somme.Longueval,
            new(extra ? "Versorge alle drei Trupps. Der blockierte Zugang öffnet nach fünf Sekunden."
                : $"F2 Stufe {(int)s.Level+1} · Versorge alle drei Verwundeten. Vergleiche die Eingriffe.",new(54,18)),units,
            [
                ("Behandlung starten","Sanitäter wählen und einen Verwundeten rechts anklicken. Direkt neben dem Sanitäter genügt auch Warten."),
                ("Alle versorgen","Prüfe die laufende Behandlung in der Liste. Gib für entfernte Trupps direkte Aufträge.")
            ]);
    }
}
