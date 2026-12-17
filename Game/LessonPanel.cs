using Godot;
using Redoubt;
using System;
using System.Linq;

public partial class Main
{
    private bool slow;
    private LessonResult? comparison;
    internal sealed record MarchComparison(LessonResult Player,LessonResult Closed,LessonResult Flexible,
        LessonResult? Objective,LessonResult? Bounding);
    internal MarchComparison? MarchTrials { get; private set; }

    private void CompareMarch(Lesson lesson)
    {
        LessonResult Trial(MarchTactic tactic) => MarchReport.Reference(lesson,tactic);
        bool bounds=lesson.Start.Id==LessonBook.Bounds;
        MarchTrials=new(session.Result!,Trial(MarchTactic.Closed),Trial(MarchTactic.Flexible),
            bounds ? Trial(MarchTactic.Objective) : null,bounds ? Trial(MarchTactic.Bounding) : null);
    }

    private void FocusExercise()
    {
        if (session.Attempt?.Lesson is not { Plan:not null } lesson) return;
        var origin=lesson.Units[2].Cell;
        var (at,size)=lesson.Start.Id switch
        {
            LessonBook.Line => (new Cell(34,28),21),
            LessonBook.Hide => (origin,10),
            LessonBook.Leader => (origin,15),
            LessonBook.Release => (new Cell(origin.X,19),16),
            LessonBook.Aid => (origin,8),
            LessonBook.Route => (origin,23),
            LessonBook.Mass => (new Cell(40,21),29),
            LessonBook.Passage => (new Cell(40,origin.Y),27),
            LessonBook.Bounds => (new Cell((origin.X+lesson.Plan.First.X)/2,origin.Y),24),
            LessonBook.Race => (new Cell(41,19),32),
            _ => (new Cell(37,18),48)
        };
        camera.Size=Math.Min(size,overview);
        focus=new(at.X,0,at.Y);
        Aim();
    }

    private void ExerciseMarkers(bool mini)
    {
        if (session.Attempt?.Lesson is not { Plan: { } plan } lesson || Player!=lesson.Start.Side) return;
        void Pin(Cell cell,string label)
        {
            var p=mini ? MiniPoint(cell) : Screen(cell);
            if (!mini && !OnMap(p)) return;
            if (!mini) Tile(cell,Brass,true);
            var badge=p-Vector2.Down*(mini ? 11 : Math.Max(26,Pixels*.55f));
            Line(p,badge,Brass,2);
            canvas.DrawCircle(badge,mini ? 7 : 12,Brass);
            Text(label,badge.X,badge.Y+(mini ? 4 : 5),mini ? 11 : 15,Ink,true);
        }
        switch (lesson.Start.Id)
        {
            case LessonBook.Line: Pin(plan.First,"1"); Pin(plan.Second!.Value,"2"); break;
            case LessonBook.Passage:
            case LessonBook.Bounds: Pin(plan.First,"1"); break;
            case LessonBook.Hide: Pin(plan.First,"◆"); break;
            case LessonBook.Drum when lesson.Start.Mode==LessonMode.Guided: Pin(plan.First,"◆"); break;
        }
    }

    private void CompareRoutes(Attempt run,Vector2 c)
    {
        var lesson=run.Lesson;
        var origin=lesson.Units[2].Cell;
        for (int i=0;i<2;i++)
        {
            var target=Location.Zones[i].Cell;
            var route=run.PreviewPath(target);
            int dx=target.X-origin.X,dy=target.Y-origin.Y;
            float x=c.X-205+410*i;
            var tint=i==0 ? Mine : Brass;
            Text($"{Letter(i)}    ·    Luftlinie {Math.Sqrt(dx*dx+dy*dy):0.0}    ·    "+
                (route==null ? "gesperrt" : $"{route.Length} Wegfelder"),x,c.Y+2,16,tint,true);
            if (route==null) continue;
            Vector2 Point(Cell p) => new(x-6*(p.Y-origin.Y)*Math.Sign(dy)+3*Math.Abs(dy),c.Y+60+5*(p.X-origin.X-dx*.5f));
            Vector2 previous=Point(origin);
            foreach (var cell in route)
            {
                var next=Point(cell);
                Line(previous,next,tint,2);
                canvas.DrawCircle(next,2.4f,tint);
                previous=next;
            }
        }
    }
    private string recordMessage = "";
    internal Rect2 SlowButton => new(Size.X-(CanSwitch ? 370 : 166),66,149,44);

    private void LessonActions(Attempt run)
    {
        var start = run.Lesson.Start;
        void Repeat(LessonStart request)
        {
            session.Abort();
            session = new Session(LessonBook.Open(request));
            ResetAttempt();
            briefing = true;
            session.Match.Paused = true;
            ShowActions();
        }
        if (start.Id==LessonBook.Mass || start.Id==LessonBook.Aid && start.Mode==LessonMode.Independent)
        {
            var other=start.Id==LessonBook.Mass ? start with { Unbound=!start.Unbound } :
                start with { Level=start.Level==Autonomy.Manual ? Autonomy.Support : Autonomy.Manual };
            string label=start.Id==LessonBook.Mass ? other.Unbound ? "Ohne Züge" : "Mit Zügen" : $"F2 Stufe {(int)other.Level+1}";
            ActionButton(label,()=>{ comparison=run.Ended ? session.Result : null; Repeat(other); });
        }
        if (start.Part>0)
            ActionButton("Gesamtaufgabe",()=>Repeat(start with {Part=0}));
        else if (run.Current>0 && run.Lesson.Plan==null)
            ActionButton($"Nur Ziel {run.Current+1}",()=>Repeat(start with {Part=run.Current}));
        if (run.Ended && LessonBook.OtherBalloonSetup(start) is { } paired)
            ActionButton(run.Lesson.Units.Any(p=>p.Kind==Kind.Balloon) ? "Ohne Ballon" : "Mit Ballon",()=>Repeat(paired));
        if (start.Mode==LessonMode.Challenge)
            ActionButton("Neue Lage",()=>{
                int seed=LessonBook.NextVariant(start.Seed);
                comparison=null;
                if (start.Id==LessonBook.Route) NewLayout?.Invoke(seed);
                else Repeat(start with {Seed=seed,Part=0});
            });
    }

    internal readonly record struct Guidance(string Text,int? Unit=null,int? Zone=null);
    internal Guidance Guide { get; private set; }

    private Guidance SectionGuide()
    {
        if (session.Attempt is not { Ended:false } run || run.Lesson.Start is not
            { Id:LessonBook.Sections,Mode:LessonMode.Guided } start || start.Side!=Player)
            return default;

        int zone=((SectionGoal)run.Lesson.Goals[run.Current]).Zone;
        var troops=view.Own.Where(p=>p.Commandable(view.Tick) && p.Kind.Captures()).ToArray();
        bool Assigned(Piece p,int i) =>
            p.Assignment is { Kind:OrderKind.Capture } order && order.ReferenceId==i || p.Duty?.Zone==i;
        bool OnWay(int i) => troops.Any(p=>Assigned(p,i) && (p.Target!=null || Location.Zones[i].Contains(p.Cell)));
        string Progress(int i) => view.Captures[i] switch
        {
            { Contested:true } => $"{Letter(i)} umkämpft",
            { Claimant:Redoubt.Side side } capture when side==Player => $"Einnahme {Letter(i)} · noch {Remaining(capture)} s",
            _ => OnWay(i) ? $"Unterwegs zu {Letter(i)}" : ""
        };

        string status=Progress(zone);
        bool early=OnWay(zone) || view.Captures[zone].Claimant==Player;
        if (early)
        {
            if (run.Current+1>=run.Lesson.Goals.Length)
                return new($"{status}   ·   Abwarten");
            zone=((SectionGoal)run.Lesson.Goals[run.Current+1]).Zone;
            string next=view.Control[zone]==Player ? $"{Letter(zone)} gesichert" : Progress(zone);
            if (next!="") return new($"{status}   ·   {next}   ·   Abwarten");
        }

        // Do not suggest reassigning the first squad while it takes B.
        bool Busy(Piece p) => Location.Zones.Where((z,i)=>view.Control[i]!=Player &&
            (Assigned(p,i) && p.Target!=null || z.Contains(p.Cell))).Any();
        bool Guards(Piece p) => Location.Zones.Where((z,i)=>view.Control[i]==Player && z.Contains(p.Cell)).Any();
        var available=troops.Where(p=>!Busy(p)).OrderBy(Guards)
            .ThenBy(p=>p.Cell.Distance(Location.Zones[zone].Cell)).ToArray();
        if (early && available.Length==0) return new($"{status}   ·   Abwarten");
        var candidate=available.FirstOrDefault() ?? troops.FirstOrDefault();
        if (candidate==null) return new("Auf einsatzbereite Infanterie warten");
        string prefix=status=="" ? "" : status+"   ·   ";
        bool selected=troops.Any(p=>session.Selection.Contains(p.Id));
        if (selected && (!early || troops.Where(p=>session.Selection.Contains(p.Id)).All(p=>!Busy(p))))
            return new($"{prefix}Rechtsklick oder Ctrl-Klick auf die Raute {Letter(zone)} oben.",Zone:zone);
        string where=folded ? "Infanterie auf der Karte" : "markierte Infanterie links";
        return new($"{prefix}Linksklick auf die {where} für {Letter(zone)}.",candidate.Id);
    }

    private void DrawLessonStrip(Attempt run)
    {
        var lesson = run.Lesson;
        bool own = run.Ended || Player==lesson.Start.Side;
        Line(new(0,59),new(Size.X,59),Hairline);
        string title=lesson.Start.Id switch {
            LessonBook.Passage => "Feindkontakt", LessonBook.Bounds => "Sprungwechsel", _ => lesson.Title
        };
        Text(title,22,82,title.Length>19 ? 14 : 16,Brass,false,193);
        Text($"Noch {Math.Ceiling((lesson.Limit-view.Tick)*Session.StepSeconds)} s",22,104,16,Ivory);
        string hint = Guide.Text ?? run.Hint(Player);
        if (hint!="" && lesson.Start.Id==LessonBook.Passage && run.Current==1 &&
            view.Platoons.Any(g=>g.Leader==2 && g.Screen==null && (g.Bound!=null || g.Tactic==MarchTactic.Bounding)))
            hint="A und B wechseln sich ab. Erst wenn die vordere Gruppe und der Offizier bereit sind, folgt die nächste.";
        if (hint!="" && lesson.Start.Id==LessonBook.Bounds && run.Current==1 &&
            view.Platoons.FirstOrDefault(g=>g.Leader==2) is { } group)
            hint=group.Bound switch
            {
                { CheckingRoute:true } => "Die Gruppen warten kurz. Bleibt der Weg frei, marschieren sie gemeinsam weiter.",
                { Number:1 } when group.Decision!=null =>
                    $"{group.Decision.Reason} · Der Offizier lässt in Sprüngen vorrücken. Öffne Zug und zeige auf Taktik.",
                { } b => $"Sprung {b.Number} · {b.MovingName} rückt vor, {b.CoverName} sichert. Erst nach Ankunft wechseln die Gruppen.",
                _ when run.March?.Bounds>0 => "Der Zug setzt den Auftrag gemeinsam fort. Das Ziel bleibt Punkt 1.",
                _ => hint
            };
        string goal = run.Ended ? $"{run.Completed} von {run.Required} erreicht" :
            $"Ziel {run.Completed+1} von {run.Required}    ·    {lesson.Goals[run.Current].Title}";
        if (run.Status!="" && !run.Ended) goal+="    ·    "+run.Status;
        Text(own ? goal : "Perspektive der Gegenseite",229,82,16,
            run.Lesson.Start.Id==LessonBook.Drum && run.Completed==2 ? Brass : Ivory,false,SlowButton.Position.X-245);
        Text(!own ? "Mit F3 zurück zur Aufgabe" : hint.Length>0 ? hint :
            lesson.Plan?.Brief ?? $"{lesson.Assignment}    ·    {lesson.Profile}",229,104,15,Muted,false,SlowButton.Position.X-245);
        Fill(SlowButton,SlowButton.HasPoint(cursor) ? Hover : Slate);
        Frame(SlowButton,slow ? Brass : Hairline);
        Text(slow ? "Tempo   × 0,5" : "Zeitlupe   × 0,5",SlowButton.GetCenter().X,93,15,slow ? Brass : Ivory,true);
    }

    private void DrawMarchComparison(Vector2 c,MarchComparison trials)
    {
        var player=trials.Player;
        bool bounds=trials.Bounding!=null;
        void CellText(string value,int x,int y,Color tone,int size=16) => Text(value,c.X+x,c.Y+y,size,tone,true);
        const int head=-48;
        Text("Zugführung",c.X-414,c.Y+head,15,Muted);
        int task=bounds ? -211 : -226, duration=bounds ? -120 : -105, losses=bounds ? -34 : 0;
        int strength=bounds ? 61 : 113, atGoal=bounds ? 158 : 231;
        CellText("Auftrag",task,head,Muted,15);
        CellText("Dauer",duration,head,Muted,15);
        CellText("Verluste",losses,head,Muted,15);
        CellText("Kampfkraft",strength,head,Muted,15);
        CellText("Am Ziel",atGoal,head,Muted,15);
        if (bounds) CellText("Sprünge",251,head,Muted,15);
        CellText(bounds ? "Wechsel" : "Zurück / abgestellt",350,head,Muted,15);
        void Trial(LessonResult result,int y,bool own=false)
        {
            var m=result.March!;
            var tone=own ? Brass : Ivory;
            Text(own ? "Dein Zug" : m.Tactic,c.X-414,c.Y+y,16,tone);
            bool solved=result.State==AttemptState.Solved;
            CellText(solved ? "Erfüllt" : "Verfehlt",task,y,solved ? tone : Enemy);
            CellText(m.OrderTicks is int ticks ? LessonRecords.Time(ticks) : "–",duration,y,tone);
            CellText(result.Losses.ToString(),losses,y,tone);
            CellText($"{m.Strength:P1}",strength,y,tone);
            CellText($"{m.AtGoal}/8",atGoal,y,tone);
            if (bounds) CellText($"{m.CompletedBounds}/{m.Bounds}",251,y,tone);
            CellText(bounds ? m.Handoffs.ToString() : m.ReturnLabel,350,y,tone);
        }
        var own=player.March!;
        string record=player.Assisted ? "Mit Hilfe" : recordMessage;
        Fill(new(c+new Vector2(-426,bounds ? -39 : -37),new(852,bounds ? 22 : 29)),Slate);
        Trial(player,bounds ? -22 : -17,true);
        Trial(trials.Closed,bounds ? 0 : 12);
        Trial(trials.Flexible,bounds ? 22 : 39);
        if (trials is { Objective:{ } objective,Bounding:{ } ordered })
        {
            Trial(objective,44);
            Trial(ordered,66);
            Line(c+new Vector2(-411,74),c+new Vector2(411,74),Hairline);
            string choice=own.FirstBoundReason==null ? own.Maneuvers() :
                $"Automatische Sprünge {own.AutomaticBounds} · zuerst {own.FirstBoundReason}";
            CellText($"{own.Tactic}  ·  {choice}  ·  Eingriffe {player.Inputs}  ·  Spielzeit {LessonRecords.Time(player.Ticks)}"+
                (record=="" ? "" : $"  ·  {record}"),0,94,Brass,14);
            CellText("Sprünge abgeschlossen / begonnen   ·   Dauer ab Marschbefehl   ·   Vier Vergleichszüge mit je einem Befehl",0,115,Muted,14);
            return;
        }
        Line(c+new Vector2(-411,52),c+new Vector2(411,52),Hairline);
        string info=$"{own.Tactic}   ·   {own.Maneuvers()}   ·   Eingriffe {player.Inputs}";
        CellText($"{info}   ·   Spielzeit {LessonRecords.Time(player.Ticks)}"+(record=="" ? "" : "   ·   "+record),
            0,77,Brass,own.Bounds>0 && own.Screens+own.Detours>0 ? 13 : 15);
        CellText("Dauer ab dem ersten Befehl zu Punkt 1. Beide Vergleichszüge starten sofort und erhalten nur diesen Befehl.",0,104,Muted,15);
    }

    private void DrawLessonDialog(Attempt run)
    {
        var lesson = run.Lesson;
        var start = lesson.Start;
        var c = Size/2;
        Fill(new(Vector2.Zero,Size),new("07100f70"));
        var rect = new Rect2(c-new Vector2(478,205),new(956,410));
        Fill(rect,Ink);
        Frame(rect,Brass,1.5f);
        Frame(rect.Grow(-7),Hairline);
        void Row(string s,float y,int size,Color tone) => Text(s,c.X,c.Y+y,size,tone,true);
        Row($"{Location.Name}   /   {Location.Date}   /   {lesson.ModeName}   /   Startwert {start.Seed}",-163,15,Brass);
        string title = run.State switch {
            _ when run.AwaitingPrediction && start.Id==LessonBook.Hide => "Deine Einschätzung",
            AttemptState.Solved => "Aufgabe gelöst",
            AttemptState.Failed when run.Failure!="" => "Aufgabe verfehlt",
            AttemptState.Failed => view.Finished ? "Partie beendet" : "Zeit abgelaufen",
            _ => briefing ? lesson.Title : "Pause"
        };
        Row(title,-122,28,Ivory);
        Row(run.Failure!="" && MarchTrials!=null ? run.Failure :
            $"{Location.Unit(start.Side)}     ·     {lesson.Profile}     ·     Startstufe   {start.Level.Title()}",-93,16,Muted);
        Line(c+new Vector2(-411,-73),c+new Vector2(411,-73),Hairline);
        if (run.AwaitingPrediction && start.Id==LessonBook.Hide)
        {
            Row("Was sieht die Gegenseite auf Karte und Minikarte?",-15,21,Ivory);
            Row(start.Opponent==null ? "Speichere deine Einschätzung vor F3." :
                "Die Gegensicht wird in der Auswertung aufgelöst.",34,17,Brass);
            return;
        }
        if (briefing)
        {
            Row(lesson.Plan?.Brief ?? lesson.Assignment,-34,lesson.Plan==null ? 22 : 19,Ivory);
            if (start.Id==LessonBook.Route) { CompareRoutes(run,c); return; }
            int seconds=lesson.Limit/Battle.TicksPerSecond;
            Row(start.Id==LessonBook.Bounds ? $"Du hast {seconds} Sekunden. Ob der Zug in Sprüngen vorrückt, entscheidet der Offizier." :
                start.Id==LessonBook.Passage ? $"Du hast {seconds} Sekunden. Eine Sicherung muss bis dahin wieder beim Zug sein." :
                $"Erreiche alle angezeigten Ziele in {seconds} Spielsekunden.",2,17,Ivory);
            Row(lesson.Start.Mode==LessonMode.Guided ? run.Hint(Player) :
                "Die Anzeige oben zeigt den Fortschritt und die verbleibende Zeit.",40,16,Brass);
            Row(start.Id==LessonBook.Bounds ? "Am Ende vergleichst du alle vier Taktiken. Auch ein Marsch ohne Sprünge kann gelingen." :
                start.Id==LessonBook.Passage ? "Am Ende siehst du, wie ein geschlossener und ein flexibel geführter Zug dieselbe Lage lösen." :
                "Leertaste   Pause     ·     R   Gleiche Lage     ·     F1   Tasten",91,15,Muted);
            return;
        }
        if (!run.Ended && Player!=start.Side)
        {
            Row("Perspektive der Gegenseite",0,20,Ivory);
            Row("Nach dem Fortsetzen bringt dich F3 zurück zur Aufgabe.",40,16,Brass);
            return;
        }
        if (run.Ended && MarchTrials is { } trials)
        {
            DrawMarchComparison(c,trials);
            return;
        }
        if (lesson.Plan!=null)
        {
            Row(run.Failure!="" ? run.Failure : $"{run.Completed} von {run.Required} Zielen erreicht", -43,19,
                run.Failure!="" ? Enemy : Brass);
            int y=-13;
            foreach (string line in (run.Report!="" ? run.Report : run.Status).Split('\n'))
            {
                Row(line,y,16,Ivory);
                y+=24;
            }
            Row($"{LessonRecords.Time(view.Tick)} Spielzeit   ·   Verluste {run.Losses}   ·   Eingriffe {run.Inputs}   ·   {recordMessage}",52,16,Muted);
            if (comparison is { } earlier && run.Ended)
            {
                var current=session.Result!;
                var free=start.Unbound ? current : earlier;
                var bound=start.Unbound ? earlier : current;
                int total=free.Counts.Single;
                string delta=start.Id!=LessonBook.Mass ? "" :
                    bound.State!=AttemptState.Solved || free.State!=AttemptState.Solved || free.Assisted || bound.Assisted
                    ? " · Nicht vergleichbar" : total==0 ? " · Kein Prozentwert" :
                    $" · Einzelbefehle gespart {1-bound.Counts.Single/(double)total:P0}";
                Row($"Vorher {earlier.Completed}/{earlier.Required} · {LessonRecords.Time(earlier.Ticks)} · Eingriffe {earlier.Inputs} · Einzeln {earlier.Counts.Single}{delta}",88,16,Brass);
            }
            else Row(run.Ended ? "R   Gleiche Lage" : lesson.Goals[run.Current].Title,88,16,Brass);
            return;
        }
        for (int i=0;i<run.Required;i++)
        {
            bool met = i<run.Completed;
            string state = met ? "Erreicht" : run.Ended ? "Verfehlt" : "Offen";
            Row($"{state}     ·     {lesson.Goals[start.Part+i].Title}",-39+i*28,18,met ? Mine : Ivory);
        }
        Row($"{LessonRecords.Time(view.Tick)} Spielzeit     ·     Truppverluste   {run.Losses}     ·     Eingriffe   {run.Inputs}",
            37,17,Ivory);
        string help = run.Assisted ? "Mit Hilfe oder geänderter Vorgabe   ·   Keine Bestzeit" :
            start.Part!=0 ? "Teilaufgabe   ·   Keine Bestzeit" :
            lesson.Start.Mode==LessonMode.Guided ? "Mit Hinweisen" : "Ohne Hinweise";
        Row(recordMessage=="" ? help : $"{help}     ·     {recordMessage}",85,16,Brass);
    }
}
