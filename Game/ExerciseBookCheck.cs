using Godot;
using Redoubt;
using System;
using System.Linq;
using System.Threading.Tasks;
using Side = Redoubt.Side;

public partial class Main
{
    internal Vector2 ExercisePoint(Cell c) => MiniPoint(c);

    internal async Task MeasureMass(bool close)
    {
        // Both views start with fresh formations at tick zero. At zoom 10
        // center the middle platoon with no yaw, as in the original sample.
        if (close)
        {
            yaw=0;
            Center(view.Own.Single(p=>p.Id==21).Cell);
        }
        int VisibleCount() => view.Own.Count(p=>p.Kind.GroundTroop() && OnMap(Marker(p)));
        if (VisibleCount()!=39 || view.Platoons.Length!=3 || EntryCount!=6 || FirstBuilding!=3)
            throw new Exception($"Drei vollständige Züge bei Zoom {camera.Size}");
        int minimum=39, maximum=0;
        var times=new double[120];
        ulong last=Time.GetTicksUsec();
        for (int i=-20;i<times.Length;i++)
        {
            _Process(1d/60);
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            ulong now=Time.GetTicksUsec();
            if (i>=0)
            {
                times[i]=(now-last)/1000d;
                int visible=VisibleCount();
                minimum=Math.Min(minimum,visible);
                maximum=Math.Max(maximum,visible);
            }
            last=now;
        }
        Array.Sort(times);
        GD.Print($"GROSSGEFECHT {Player} {GetWindow().Size}, Zoom {camera.Size:F1}, sichtbar {minimum}–{maximum}/39 Trupps, "+
            $"{view.Own.Length+1} aktiv, Modellentscheidungen 0 · Median {times[60]:F2} ms · P95 {times[113]:F2} ms");
        if (view.Platoons.Any(g=>!view.Members(g.Number).Any(p=>OnMap(Marker(p)))))
            throw new Exception("Zug außerhalb des Bildes");
    }
}

public partial class Lobby
{
    private async Task CheckOverview(Main active,string tag)
    {
        var session=active.Current;
        var original=session.View.Own;
        Require(active.Markers.Select(m=>m.Number).SequenceEqual([1,2,3]) &&
            active.Markers.All(m=>m.Count==13 && m.Selected==0),"Zugnummern "+tag);
        Vector2 center=active.Marker(original.Single(p=>p.Id==4));
        var from=center-Vector2.One*8;
        var to=center+Vector2.One*8;
        foreach (bool down in new[]{true,false})
        {
            var point=down ? from : to;
            using var input=new InputEventMouseButton { ButtonIndex=MouseButton.Left,Pressed=down,Position=point,GlobalPosition=point };
            GetViewport().PushInput(input,true);
        }
        await Drawn();
        Require(active.Markers[0].Selected is >0 and <13,"Teilauswahl per Rahmen");
        var selected=session.Selection.ToArray();
        Press(Key.Key1,meta:true);
        Click(active.SidebarRow(1).GetCenter());
        await Drawn();
        Require(active.Markers[1].Selected==13,"Ganzer Zug");
        await Capture(tag+"-Zug",true);
        Click(active.DirectButton(Key.M).GetCenter());
        Require(active.Advancing,"Zug vorrücken");
        Press(Key.Escape);
        Press(Key.Key1,alt:true);
        await Drawn();
        Require(session.Selection.SetEquals(selected) && active.Markers[0].Selected==selected.Length &&
            original.SequenceEqual(session.View.Own),"Auswahlgruppe und Vorschau");
        await Capture(tag+"-Teil",true);
        Click(active.Marker(original.Single(p=>p.Id==4)));
        Require(session.Selection.SetEquals([4]),"Einzelauswahl");
        Click(active.Marker(original.Single(p=>p.Id==4)),shift:true);
        Require(session.Selection.Count==0,"Messung ohne Auswahl");
    }

    private async Task CheckMarchReview(Lesson lesson,string tag)
    {
        var approach=LessonBook.Open(lesson.Start with { Mode=LessonMode.Challenge,
            Seed=LessonBook.FirstVariant+3,Source=RunSource.Check });
        Launch(approach);
        await Frame();
        var active=game ?? throw new Exception("Marsch zum verteidigten Ziel");
        active.SetProcess(false);
        var session=active.Current;
        Press(Key.Enter);
        Click(active.SidebarRow(0).GetCenter());
        Press(Key.M);
        Click(active.Screen(approach.Plan!.First));
        Platoon Group() => session.View.Platoons.Single();
        for (int i=0;i<100 && Group().Decision?.Choice.Action!=MarchAction.Regroup;i++)
            active._Process(Session.StepSeconds);
        Require(Group() is { Returning:not null,Bound:null,Decision.Choice.Action:MarchAction.Regroup },
            "Sicherung vor verteidigtem Ziel sammeln");
        Click(active.ListButton(Main.OrderMenu.Platoon).GetCenter());
        var button=active.ManagementEntry(Main.Management.Tactic).GetCenter();
        using (var hover=new InputEventMouseMotion { Position=button,GlobalPosition=button })
            GetViewport().PushInput(hover,true);
        await Drawn();
        Require(active.DeckText.Contains("wartet kurz auf die Sicherung"),"Sammeln im Zugmenü · "+active.DeckText);
        await Capture(tag+"-Sammeln");
        for (int i=0;i<32 && Group().Bound==null;i++) active._Process(Session.StepSeconds);
        await Drawn();
        Require(Group() is { Tactic:MarchTactic.Flexible,Screen:null,Bound.Number:1 } &&
            active.DeckText.Contains("Sprung 1"),"Sprung nach Rückkehr");
        await Capture(tag+"-Wechsel");
        Press(Key.Escape);
        active._Process(approach.Limit*Session.StepSeconds);
        await Frame();
        Require(session.Result is { State:AttemptState.Solved,Inputs:1,
            March: { Screens:1,Returned:1,Detours:1,Bounds:>0 } },"Lagewechsel in der Wertung");
        await Capture(tag+"-Lage");
        Click(active.DialogButton("Zur Auswahl"));
        await Frame();
        Require(game==null && book,"Übungsheft nach Lagewechsel");
    }

    private async Task CheckExercises()
    {
        try
        {
            await CheckStartSize();
            if (OS.GetCmdlineUserArgs().Contains("--macbook")) await TestWindow(true);
            if (OS.GetCmdlineUserArgs().Contains("--klein")) await TestWindow();
            void Pick(Button b) => Click(b.GetGlobalRect().GetCenter());
            Pick(exercise);
            Pick(practiceModes[1]);
            Pick(autonomy[(int)Autonomy.Support]);
            foreach (var entry in LessonBook.Entries.Skip(1))
            {
                Pick(nextLesson);
                foreach (var player in Enum.GetValues<Side>())
                {
                    bool mini=entry.Id==LessonBook.Line && player==Side.Gold;
                    Pick(lessonModes[mini ? 1 : 0]);
                    if (entry.Id==LessonBook.Mass && unbound) Pick(comparison);
                    Pick(sides[(int)player]);
                    await Frame();
                    var lesson=SelectedLesson;
                    string tag=entry.Id+"-"+side;
                    if (lesson.Start.Id!=entry.Id || player!=side) throw new Exception("Heftseite "+tag);
                    if (player==Side.Blue) await Capture(tag+"-Menü");
                    Pick(start);
                    await Frame();
                    var active=game ?? throw new Exception("Start "+tag);
                    active.SetProcess(false);
                    var session=active.Current;
                    var run=session.Attempt!;
                    void Check(bool ok,string detail)
                    {
                        if (!ok) throw new Exception($"{tag} {detail} · {session.View.Tick} · {run.Status} · {run.Failure}");
                    }
                    void Unit(int id,bool add=false)
                    {
                        Click(active.Marker(session.View.Own.Single(p=>p.Id==id)),shift:add);
                        Check(session.Selection.Contains(id),"Auswahl "+id);
                    }
                    Check(session.Match.Paused && session.View.Tick==0,"Einweisung");
                    if (player==Side.Blue) await Capture(tag+"-Start");
                    var a=lesson.Plan!.First;
                    if (entry.Id==LessonBook.Race) Click(active.DialogButton("Niederlage"));
                    else if (entry.Id==LessonBook.Route) Click(active.DialogButton("Weg B"));
                    else Press(Key.Enter);
                    Check(!session.Match.Paused,"Beginn");
                    await Frame();
                    if (player==Side.Blue) await Capture(tag+"-Spiel");
                    switch (entry.Id)
                    {
                        case LessonBook.Bounds:
                        {
                            Click(active.SidebarRow(0).GetCenter());
                            Press(Key.M);
                            Click(active.Screen(a));
                            active._Process(Session.StepSeconds);
                            var group=session.View.Platoons.Single();
                            Check(group is { Tactic:MarchTactic.Flexible,Bound.Number:1,
                                Decision.Choice.Action:MarchAction.Bounding },"Erster selbstständiger Sprung");
                            Click(active.ListButton(Main.OrderMenu.Platoon).GetCenter());
                            var hit=active.ManagementEntry(Main.Management.Tactic).GetCenter();
                            using (var hover=new InputEventMouseMotion { Position=hit,GlobalPosition=hit })
                                GetViewport().PushInput(hover,true);
                            await Drawn();
                            Check(active.DeckText.Contains("Sprung 1"),"Beginn · "+active.DeckText);
                            await Capture(tag+"-Beginn");
                            for (int i=0;i<32 && session.View.Platoons.Single().Bound?.Number==1;i++)
                                active._Process(Session.StepSeconds);
                            await Drawn();
                            Check(session.View.Platoons.Single().Bound is { Number:2 } next &&
                                next.Moving.SequenceEqual(group.Bound!.Covering) && active.DeckText.Contains("Sprung 2"),
                                "Ablösung · "+active.DeckText);
                            await Capture(tag+"-Wechsel");
                            Press(Key.Escape);
                            break;
                        }
                        case LessonBook.Passage:
                            Click(active.SidebarRow(0).GetCenter());
                            Click(active.ListButton(Main.OrderMenu.Platoon).GetCenter());
                            foreach (var option in new[]{MarchTactic.Objective,MarchTactic.Bounding,MarchTactic.Closed,MarchTactic.Flexible})
                            {
                                Click(active.ManagementEntry(Main.Management.Tactic).GetCenter());
                                Check(session.View.Platoons.Single().Tactic==option,"Taktik wechseln");
                            }
                            Press(Key.Escape);
                            Press(Key.M);
                            Click(active.Screen(a));
                            Check(session.View.Platoons.Single().Order?.Goal==a,"Position bestätigen");
                            for (int i=0;i<32 && session.View.Platoons.Single().Contact==null;i++)
                                active._Process(Session.StepSeconds);
                            var decision=session.View.Platoons.Single().Decision;
                            Check(session.View.Platoons.Single().Contact is { Bypass:false } &&
                                decision is { Choice.Action:MarchAction.Screen, Alternative:not null },"Sicherung");
                            Click(active.ListButton(Main.OrderMenu.Platoon).GetCenter());
                            var tactic=active.ManagementEntry(Main.Management.Tactic).GetCenter();
                            using (var hover=new InputEventMouseMotion { Position=tactic, GlobalPosition=tactic })
                                GetViewport().PushInput(hover,true);
                            await Drawn();
                            Check(active.DeckText.Contains($"Binden {decision!.Choice.Cost}") &&
                                active.DeckText.Contains($"{decision.Alternative!.Value.Label} {decision.Alternative.Value.Cost}"),
                                "Abwägung im Zugmenü · "+active.DeckText);
                            await Capture(tag+"-Sicherung");
                            if (player==Side.Gold)
                            {
                                Click(active.ManagementEntry(Main.Management.Recall).GetCenter());
                                Check(session.View.Platoons.Single().Returning!=null,"Sicherung zurückrufen");
                            }
                            else Press(Key.Escape);
                            break;
                        case LessonBook.Drum:
                            Unit(2);
                            Click(active.OrderRect(OrderKind.Assault).GetCenter());
                            Click(active.Screen(a));
                            active._Process(5);
                            Check(run.Completed==2,"Signal");
                            await Capture(tag+"-Signal");
                            Press(Key.S);
                            break;
                        case LessonBook.Line:
                            Unit(2);
                            Press(Key.I);
                            var end=lesson.Plan.Second!.Value;
                            Click(mini ? active.ExercisePoint(end) : active.Screen(a));
                            Click(mini ? active.ExercisePoint(a) : active.Screen(end));
                            if (mini)
                            {
                                active._Process(.25);
                                Press(Key.I);
                                Click(active.ExercisePoint(a));
                                Click(active.ExercisePoint(a)); // Invalid end keeps the current order.
                                if (OS.GetCmdlineUserArgs().Contains("--klein")) Press(Key.Escape);
                                else Click(active.ExercisePoint(end),MouseButton.Right);
                            }
                            break;
                        case LessonBook.Hide:
                            Unit(2);
                            Press(Key.H,shift:true);
                            Click(active.Screen(a));
                            active._Process(12);
                            Check(run.AwaitingPrediction,"Sichtwechsel");
                            await Frame();
                            Click(active.DialogButton("Verborgen"));
                            Press(Key.F3);
                            Check(session.Player!=side && !session.View.Contacts.Any(p=>p.Id==2),"Gegensicht");
                            await Capture(tag+"-Wechsel");
                            Press(Key.F3);
                            Unit(2);
                            Press(Key.S);
                            break;
                        case LessonBook.Mass:
                            await active.MeasureMass(false);
                            Press(Key.R);
                            await Frame();
                            run=session.Attempt!;
                            Press(Key.Enter);
                            await Drawn();
                            await CheckOverview(active,tag);
                            await active.MeasureMass(true);
                            Check(active.Markers.Count==0,"Einzeldarstellung");
                            Click(active.SidebarRow(0).GetCenter());
                            Check(session.Selection.Count==13,"Zugzeile");
                            await Capture(tag+"-Großgefecht");
                            Click(active.ZoneBadge(1),MouseButton.Right);
                            active._Process(62);
                            Check(run.Completed==2,"Haltezeit");
                            Click(active.SidebarRow(1).GetCenter());
                            Click(active.ZoneBadge(2),MouseButton.Right);
                            break;
                        case LessonBook.Leader:
                            if (player==Side.Blue)
                            {
                                // The officer starts outside sight. A personal
                                // march must finish before he can be offered.
                                Unit(6);
                                var origin=session.View.Own.Single(p=>p.Id==6).Cell;
                                session.Command(origin with { X=origin.X+4 });
                                for (int i=0;i<48 && session.View.Platoons.Single().Offer==null;i++)
                                    active._Process(Session.StepSeconds);
                                Check(session.View.Platoons.Single().Offer==new OfficerOffer(6,null),"Freie Führung in Sicht");
                                // The situation can change between the once-per-second
                                // checks. Opening a paused dialog must use the live orders.
                                session.Match.Order(player,[6],OrderKind.Stop);
                                Click(Main.PlatoonButton(active.SidebarRow(0)).GetCenter());
                                Check(active.PlannerOpen && session.View.Platoons.Single().Offer==null,
                                    "Gehaltenen Offizier vor dem Öffnen aus dem Vorschlag nehmen");
                                Press(Key.Escape);
                                session.Match.Release(player,[6]);
                                Click(Main.PlatoonButton(active.SidebarRow(0)).GetCenter());
                                Check(active.PlannerOpen && session.View.Platoons.Single().Offer==new OfficerOffer(6,null),
                                    "Neuen Vorschlag nach Freigabe ohne weiteren Spielschritt öffnen");
                                await Capture(tag+"-Übernahme");
                                Click(active.AcceptLeadership.GetCenter());
                            }
                            else
                            {
                                Click(active.SidebarRow(0).GetCenter());
                                Unit(6,true);
                                Click(active.ListButton(Main.OrderMenu.Platoon).GetCenter());
                                Click(active.ManagementEntry(Main.Management.Commission).GetCenter());
                            }
                            Check(session.View.Platoons.Single().Replacement==6,"Zuweisung");
                            break;
                        case LessonBook.Release:
                            Unit(2);
                            Press(Key.S);
                            Unit(3);
                            if (player==Side.Blue) Click(active.DirectButton(Key.V).GetCenter());
                            else Press(Key.V);
                            Unit(4);
                            Click(active.Screen(new(a.X+(side==Side.Blue ? 6 : -6),22)),MouseButton.Right);
                            Unit(2,true);
                            Unit(3,true);
                            Press(Key.F2);
                            Press(Key.Tab);
                            Press(Key.Key4);
                            var moving=session.View.Own.Single(p=>p.Id==4);
                            Check(session.View.Own.Count(p=>p.CanRelease)==2,"Zwei gebundene Trupps");
                            await Capture(tag+"-Freigeben");
                            if (player==Side.Blue) Click(active.DirectButton(Key.J).GetCenter());
                            else Press(Key.J);
                            Check(session.View.Own.All(p=>!p.CanRelease) && session.View.Own.Contains(moving),"Marsch nach Freigabe");
                            break;
                        case LessonBook.Aid:
                            Unit(2);
                            foreach (int id in new[]{4,3,5})
                            {
                                Piece Patient() => session.View.Own.Single(p=>p.Id==id);
                                if (Patient().Health>=Patient().Stats.Health) continue;
                                var at=active.Marker(Patient());
                                CheckPointer(active,at,"Versorgen");
                                if (id==4)
                                {
                                    if (player==Side.Blue) await Capture(tag+"-Versorgen");
                                    Click(active.Special("Versorgen").GetCenter());
                                    Click(at,MouseButton.Right);
                                    Check(session.View.Own.Single(p=>p.Id==2).PatientOrder==null,"Abbruch per Rechtsklick");
                                    Click(active.Special("Versorgen").GetCenter());
                                    Click(at);
                                }
                                else Click(at,MouseButton.Right);
                                Check(session.View.Own.Single(p=>p.Id==2).PatientOrder==id,"Direktauftrag");
                                for (int i=0;i<100 && !session.Ended && Patient().Health<Patient().Stats.Health;i++)
                                    active._Process(.25);
                            }
                            break;
                    }
                    active._Process(lesson.Limit*Session.StepSeconds);
                    await Frame();
                    await Capture(tag+"-Ende");
                    Check(run.State==AttemptState.Solved,"Auswertung");
                    if (entry.Id==LessonBook.Bounds)
                    {
                        Check(run.March is { Handoffs:>=2,CompletedBounds:>=2 } own &&
                            own.AutomaticBounds==own.Bounds && active.MarchTrials is { } rows &&
                            rows.Player==session.Result &&
                            rows.Closed is { Inputs:1,March: { Tactic:"Geschlossen",Bounds:0 } } &&
                            rows.Flexible is { Inputs:1,State:AttemptState.Solved } && rows.Flexible.March==own &&
                            rows.Objective is { Inputs:1,State:AttemptState.Solved,
                                March: { Tactic:"Auftragsorientiert",AutomaticBounds:>=3 } } &&
                            rows.Bounding is { Inputs:1,State:AttemptState.Solved,
                                March: { Tactic:"Überschlagend",AutomaticBounds:0,Handoffs:>=2 } },"Vier Vergleichszüge");
                    }
                    if (entry.Id==LessonBook.Passage)
                    {
                        Check(run.March is { Sent:1,Returned:1,AtGoal:>=6,OrderTicks:>0 } &&
                            active.MarchTrials is { } pair && pair.Player==session.Result &&
                            pair.Closed is { State:AttemptState.Solved, March: { Tactic:"Geschlossen",Sent:0 } } &&
                            pair.Flexible is { State:AttemptState.Solved, March: { Tactic:"Flexibel",Returned:1 } } &&
                            pair.Closed.Start==lesson.Start && pair.Flexible.Start==lesson.Start,"Zugvergleich");
                    }
                    if (entry.Id==LessonBook.Mass)
                    {
                        Click(active.DialogButton("Ohne Züge"));
                        await Frame();
                        session=active.Current;
                        Check(session.View.Platoons.Length==0 && session.View.Own.Count(p=>p.Kind.GroundTroop())==39,"Vergleich");
                        Press(Key.Enter);
                        await Drawn();
                        Check(active.Markers.Count==0,"Keine erfundenen Zugnummern");
                        await Capture(tag+"-Frei");
                        Unit(3);
                        Click(active.ZoneBadge(1),MouseButton.Right);
                        active._Process(55);
                        Unit(16);
                        Click(active.ZoneBadge(2),MouseButton.Right);
                        active._Process(30);
                        await Frame();
                        Check(session.Result is { State:AttemptState.Solved, Counts.Single:2 },"Vergleich ohne Züge");
                        await Capture(tag+"-Vergleich");
                    }
                    Click(active.DialogButton("Neu starten"));
                    await Frame();
                    Check(session.View.Tick==0 && session.Match.Paused && session.Attempt!=run,"Neustart");
                    if (entry.Id is LessonBook.Passage or LessonBook.Bounds)
                    {
                        Check(active.MarchTrials==null && session.Attempt!.March==null,"Vergleich zurückgesetzt");
                        Press(Key.Enter);
                        active._Process(lesson.Limit*Session.StepSeconds);
                        await Frame();
                        Check(session.Result is { State:AttemptState.Failed,March.OrderTicks:null } &&
                            active.MarchTrials!=null,"Vergleich bei Zeitablauf ohne Befehl");
                        if (player==Side.Blue) await Capture(tag+"-Zeit");
                    }
                    if (entry.Id==LessonBook.Bounds)
                    {
                        Click(active.DialogButton("Ohne Ballon"));
                        await Frame();
                        session=active.Current;
                        Check(active.MarchTrials==null && session.Attempt!.Lesson.Plan!.First==a &&
                            !session.View.Own.Any(p=>p.Kind==Kind.Balloon),"Später Kontakt");
                        Press(Key.Enter);
                        Click(active.SidebarRow(0).GetCenter());
                        Press(Key.M);
                        Click(active.Screen(a));
                        active._Process(Session.StepSeconds);
                        Check(session.View.Platoons.Single().Bound==null,"Sprung vor Sichtkontakt");
                        active._Process(lesson.Limit*Session.StepSeconds);
                        await Frame();
                        Check(session.Result is { State:AttemptState.Solved,Inputs:1,
                            March: { Detours:>0,AutomaticBounds:>0,Handoffs:0 } },"Kurzer Sprung ohne Ablösung");
                        await Capture(tag+"-Spät");
                        Click(active.DialogButton("Mit Ballon"));
                        await Frame();
                        Check(active.MarchTrials==null && active.Current.View.Own.Any(p=>p.Kind==Kind.Balloon),
                            "Frühe Sicht wiederhergestellt");
                    }
                    if (entry.Id==LessonBook.Passage)
                    {
                        Click(active.DialogButton("Neu starten"));
                        await Frame();
                        Press(Key.Enter);
                        Click(active.SidebarRow(0).GetCenter());
                        Click(active.ListButton(Main.OrderMenu.Platoon).GetCenter());
                        for (int i=0;i<2;i++) Click(active.ManagementEntry(Main.Management.Tactic).GetCenter());
                        Press(Key.Escape);
                        Press(Key.M);
                        Click(active.Screen(a));
                        active._Process(Session.StepSeconds);
                        var first=session.View.Platoons.Single().Bound;
                        Check(first is { Number:1,Moving.Length:4,Covering.Length:4 },"Erster Sprung");
                        Click(active.ListButton(Main.OrderMenu.Platoon).GetCenter());
                        var button=active.ManagementEntry(Main.Management.Tactic).GetCenter();
                        using (var hover=new InputEventMouseMotion { Position=button,GlobalPosition=button })
                            GetViewport().PushInput(hover,true);
                        await Drawn();
                        Check(active.DeckText.Contains("A rückt vor, B sichert"),"Sprung im Zugmenü · "+active.DeckText);
                        await Capture(tag+"-Sprung");
                        Press(Key.Escape);
                        active._Process(lesson.Limit*Session.StepSeconds);
                        await Frame();
                        Check(session.Result is { State:AttemptState.Solved,March: { Tactic:"Überschlagend",
                            Bounds:>1,Handoffs:>0,Sent:0 } },"Überschlagender Marsch im Vergleich");
                        if (player==Side.Blue) await Capture(tag+"-Sprünge");

                        // The same flank post now protects the requested position.
                        // Leave the officer on the default tactic throughout.
                        Click(active.DialogButton("Neu starten"));
                        await Frame();
                        Press(Key.Enter);
                        Click(active.SidebarRow(0).GetCenter());
                        var post=lesson.Units.Single(p=>p.Side!=player && p.Kind==Kind.Infantry).Cell;
                        Press(Key.M);
                        Click(active.Screen(post with { X=post.X+(player==Side.Blue ? 3 : -3) }));
                        for (int i=0;i<32 && session.View.Platoons.Single().Bound==null;i++)
                            active._Process(Session.StepSeconds);
                        var automatic=session.View.Platoons.Single();
                        Check(automatic is { Tactic:MarchTactic.Flexible,Bound.Number:1,Contact:null,
                            Decision: { Choice.Action:MarchAction.Bounding,Reason:"Verteidigtes Ziel" } },
                            "Automatischer Sprung · "+automatic.Decision);
                        Click(active.ListButton(Main.OrderMenu.Platoon).GetCenter());
                        button=active.ManagementEntry(Main.Management.Tactic).GetCenter();
                        using (var hover=new InputEventMouseMotion { Position=button,GlobalPosition=button })
                            GetViewport().PushInput(hover,true);
                        await Drawn();
                        Check(active.DeckText.Contains("Sprung 1") &&
                            active.DeckText.Contains($"Überschlagend {automatic.Decision!.Choice.Cost}"),
                            "Automatische Entscheidung im Zugmenü · "+active.DeckText);
                        await Capture(tag+"-Offizier");
                        Press(Key.Escape);
                        Press(Key.M);
                        Click(active.Screen(a));
                        active._Process(lesson.Limit*Session.StepSeconds);
                        await Frame();
                        Check(session.Result?.March is { Tactic:"Flexibel",Bounds:>=1 },"Automatischer Sprung in der Wertung");
                    }
                    Click(active.DialogButton("Zur Auswahl"));
                    await Frame();
                    Check(game==null && book,"Übungsheft");
                    if (entry.Id==LessonBook.Passage) await CheckMarchReview(lesson,tag);
                    GD.Print($"ÜBUNG OK {tag}");
                }
            }
            GD.Print("ÜBUNGSSPIELE OK");
            GetTree().Quit();
        }
        catch (Exception e)
        {
            GD.PrintErr(e);
            GetTree().Quit(1);
        }
    }
}
