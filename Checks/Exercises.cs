using System.Text.Json;
using Redoubt;
using static Redoubt.LessonBook;

internal static partial class ExerciseChecks
{
    private static void Check(bool value,string label)
    {
        if (!value) throw new Exception(label);
    }

    private static Lesson OpenCase(string id,Side side,LessonMode mode=LessonMode.Guided,int n=0,
        bool free=false,Autonomy level=Autonomy.Support,Difficulty? computer=null,
        RunSource source=RunSource.Check) =>
        Open(new(id,source==RunSource.Simulation ? 1 : Entries.Single(e=>e.Id==id).Version,
            side,mode==LessonMode.Challenge ? FirstVariant+n : ReferenceSeed,
            mode,computer,level,Source:source,Unbound:free));

    internal static void Run(TargetEvaluator? model,TextWriter log)
    {
        foreach (var side in Enum.GetValues<Side>())
        {
            Variants(side,log);
            MarchExercise(side);
            BoundingExercise(side);
            DecisionChecks(side,model,log);
            foreach (var item in Entries.Skip(1))
                for (int n=0;n<40;n++)
                {
                    var lesson=OpenCase(item.Id,side,LessonMode.Challenge,n);
                    try { _=new Session(lesson); }
                    catch (Exception e) { throw new Exception($"{item.Id} {side} {n}",e); }
                }
            foreach (var entry in Entries.Skip(1))
            {
                foreach (var mode in Enum.GetValues<LessonMode>())
                {
                    var game=new Session(OpenCase(entry.Id,side,mode));
                    var first=Play(game,false,model);
                    game.Restart();
                    Check(game.Match.Tick==0 && game.Attempt!.Inputs==0 && game.Attempt.Status=="",
                        $"Neustart {entry.Id} {side} {mode}");
                    Check(Play(game,false,model)==first,$"Wiederholung {entry.Id} {side} {mode}");
                    game.Restart();
                    Play(game,true,model);
                    log.WriteLine($"{entry.Id} {side} {mode} · {first.Ticks} · {first.Report.Replace('\n',' ')}");
                }
            }
        }
        log.WriteLine("ÜBUNGSSPIELE OK");
    }

    private static void Variants(Side side,TextWriter log)
    {
        foreach (var board in new[]{Somme.Longueval,Somme.Serre,Somme.SerreSections})
        {
            Check(board.HasTracks && board.Profile!=null && board.Ensign(side)==
                (side==Side.Blue ? Flag.UnionJack : Flag.BlackWhiteRed),"Wegnetz, Höhenprofil und Flagge");
            var occupied=board.Headquarters(side).Cells().Concat(board.Headquarters(side.Other()).Cells()).ToHashSet();
            foreach (var c in board.Starts.Where(p=>p.Side==side && p.Kind.Captures()))
                foreach (var zone in board.Zones)
                    Check(board.Board.Route(c.Cell,zone.Cell,occupied)!=null && board.Board.Route(zone.Cell,c.Cell,occupied)!=null,
                        $"{board.Name} {side} · Hin- und Rückweg {c.Cell}");
        }
        var sections=Somme.SerreSections.Zones;
        Check(Somme.Serre.Zones.Count==2 && !Somme.Serre.TrenchVictory &&
            Somme.SerreSections.TrenchVictory && sections.Count==3 && sections.SelectMany(z=>z.Section).Distinct().Count()==21 &&
            sections.All(z=>z.Section.Count(Somme.SerreSections.Board.Ladders.Contains)==3),"Serre · getrennte Ziele");
        var map=Somme.Longueval;
        Check(map.Crater(new(41,17)) && map.Terrain(new(32,14))=='#' && map.Terrain(new(32,15))=='r',"Dorf und Trichter");
        var paths=new List<(int? A,int? B)>();
        for (int n=0;n<3;n++)
        {
            var game=new Session(OpenCase(Route,side,LessonMode.Challenge,n));
            var run=game.Attempt!;
            var a=map.Zones[0].Cell;
            var b=map.Zones[1].Cell;
            paths.Add((run.ArrivalTicks(a),run.ArrivalTicks(b)));
            Check((run.PreviewPath(a)==null)==(n==2),"Vorschau der Sperre");
            if (n!=2) { Play(game,false); continue; }
            run.Predict(1);
            game.Step();
            var active=game.View.Own.Single(p=>p.Id==2);
            game.Command(a);
            Check(active==game.View.Own.Single(p=>p.Id==2),"Umweg löscht gültigen Auftrag");
            Steps(game,100);
            Check(run.State==AttemptState.Solved,"Alternative gesperrt");
        }
        Check(paths[0].A>paths[0].B && paths[1].A<paths[1].B && paths[2].A==null,"Umkehr "+string.Join(" ",paths));
        log.WriteLine($"Wege {side} · {string.Join(" ",paths)}");
        var mass=OpenCase(Mass,side,LessonMode.Independent);
        var free=OpenCase(Mass,side,LessonMode.Independent,free:true);
        Check(mass.Units.SequenceEqual(free.Units) && mass.RecordKey!=free.RecordKey,"Vergleich");
        var grouped=mass.Create().Observe(side);
        var fixedSites=grouped.Own.Where(p=>!p.Kind.Mobile()).OccupiedCells();
        foreach (var group in grouped.Platoons)
        {
            var members=grouped.Members(group.Number).ToArray();
            Check(members.Length==13 && members.Count(p=>p.Kind==Kind.Infantry)==12 &&
                members.All(p=>grouped.Map.Zones.All(z=>grouped.Board.Route(p.Cell,z.Cell,fixedSites)!=null)),"Zug und Wege");
        }
        Check(Play(new(free),false).Counts.Single==2,"Freie Einzelbefehle");
        var turnover=new Session(free with {
            Sections=[new(),new(side),new()],
            Units=[..mass.Units,new(side.Other(),mass.Map.Zones[1].Cell,Kind.Infantry)]
        });
        Steps(turnover,39);
        Check(turnover.Attempt!.Completed==1,"B in eigenem Besitz");
        turnover.Step();
        Check(turnover.Attempt.Completed==0 && turnover.View.Control[1]==side.Other(),"Haltezeit bei Verlust zurücksetzen");
        var rival=turnover.Match.Observe(side.Other()).Own.Single(p=>p.Kind==Kind.Infantry);
        turnover.Match.Order(rival.Side,[rival.Id],OrderKind.Advance,point:new(side==Side.Blue ? 53 : 29,19));
        Steps(turnover,55);
        turnover.Order([3],OrderKind.Capture,1);
        for (int i=0;i<200 && turnover.View.Control[1]!=side;i++) turnover.Step();
        Check(turnover.View.Control[1]==side,"B zurückholen");
        Steps(turnover,119);
        Check(turnover.Attempt.Completed==1,"30 Sekunden ab neuem Besitz");
        turnover.Step();
        Check(turnover.Attempt.Completed==2,"Haltezeit nach Wiederholung");
        var control=new Session(mass);
        control.Order([2],OrderKind.Capture,1);
        control.Order([3,4],OrderKind.Hold);
        control.Order([5],OrderKind.Stop);
        control.Order([],OrderKind.Hold);
        control.Attempt!.Input(true);
        control.Attempt.Input();
        Check(control.Result!.Counts==new InputCounts(1,1,1,1,1,1) && control.Result.Inputs==6,"Zählweise");
        var wrongMode=new Session(OpenCase(Drum,side));
        wrongMode.Order([2],OrderKind.Barrage,point:wrongMode.Attempt!.Lesson.Plan!.First);
        wrongMode.Step();
        Check(wrongMode.Attempt.State==AttemptState.Failed,"Modus trotz gleichem Feld");
        var mixed=new Session(OpenCase(Drum,side,LessonMode.Challenge));
        mixed.Order([4],OrderKind.Stop);
        mixed.Step();
        Check(mixed.Attempt!.Completed==0 && !mixed.Ended,"Fremder Stopp");
        mixed.Order([2,3],OrderKind.Assault,point:mixed.Attempt.Lesson.Plan!.First);
        Steps(mixed,20);
        mixed.StopBarrage();
        mixed.Step();
        Check(mixed.Attempt.State==AttemptState.Solved,"Gemeinsamer Stopp");
        var protectedOrder=new Session(OpenCase(Release,side,LessonMode.Challenge));
        var march=protectedOrder.View.Own.Single(p=>p.Id==4);
        protectedOrder.Order([4],OrderKind.Advance,point:new(-1,-1));
        Check(protectedOrder.View.Own.Single(p=>p.Id==4)==march,"Ungültiges Ziel überschreibt Patrouille");
        protectedOrder.Match.SetAutonomy(side,null,[3]);
        protectedOrder.Match.SetAutonomy(side,Autonomy.Independent);
        protectedOrder.Select([2,3,4,5],false);
        Check(protectedOrder.Release()==2,"Gemeinsame Freigabe");
        protectedOrder.Step();
        Check(protectedOrder.Attempt!.State==AttemptState.Solved,"Unveränderte Patrouille");
        var routeControl=OpenCase(Aid,side,LessonMode.Independent,level:Autonomy.Manual);
        Check(Play(new(routeControl),false).Inputs>0,"Manueller Vergleich");
        var aid=new Session(OpenCase(Aid,side,LessonMode.Challenge));
        aid.Select([2],false);
        aid.Command(aid.View.Own.Single(p=>p.Id==5).Cell);
        Check(aid.View.Own.Single(p=>p.Id==2).PatientOrder==null,"Blockierter Zugang");
        Steps(aid,21);
        Check(!aid.View.Own.Any(p=>p.Kind==Kind.Sandbags),"Zugang frei");
        foreach (var difficulty in Enum.GetValues<Difficulty>())
            Play(new(OpenCase(Hide,side,LessonMode.Challenge,1,computer:difficulty)),false);
        var hide=new Session(OpenCase(Hide,side));
        hide.Order([2],OrderKind.Ambush,point:hide.Attempt!.Lesson.Plan!.First);
        Steps(hide,3);
        hide.Order([2],OrderKind.Stop);
        hide.Step();
        Check(hide.Attempt.State==AttemptState.Failed,"Abbruch");
        var race=new Session(OpenCase(Race,side,LessonMode.Challenge));
        race.Attempt!.Predict(race.Attempt.Forecast());
        Steps(race,23);
        Check(race.View.Control[2]!=side && race.View.Captures[2].Ticks==39,"Laufende Übernahme");
        race.Step();
        Check(race.View.Control[2]==side && race.View.Points[2]==1 && race.View.RivalPoints[2]==138,"Wertung beim Wechsel");
        Steps(race,180);
        Check(race.Attempt.State==AttemptState.Solved && race.View.Outcome=="Sieg" && race.Attempt.Forecast()==2,"Prognose erhalten");
        var draw=OpenCase(Race,side) with { Sections=[new(Side.Blue,298),new(Side.Gold,0,296),new(Side.Gold)] };
        var simultaneous=new Session(draw);
        simultaneous.Attempt!.Predict(1);
        Steps(simultaneous,8);
        Check(simultaneous.View.Outcome=="Unentschieden" && simultaneous.Attempt.State==AttemptState.Solved,"Gleichzeitige Wertung");
    }

    private static void Steps(Session game,int ticks)
    {
        for (int i=0;i<ticks && !game.Ended;i++) game.Step();
    }

    // Each policy sees all forty deployments from the same starting state.
    internal static void CompareTactics(bool trace,bool bounds)
    {
        if (!trace)
            Console.WriteLine("Taktik,Seite,F2,Lage,Erfolg,Schritte,Verluste,AmZiel,Umwege,Sicherungen,Abgestellt,Zurück,"+
                "Startwert,Auftragssekunden,Lebenspunkte,KampfkraftProzent,Szenario,Sprünge,Wechsel"+
                (bounds ? ",Automatisch,Abgeschlossen,Sprungschritte,ErsterSprunggrund" : ""));
        foreach (var side in Enum.GetValues<Side>())
        foreach (var level in Enum.GetValues<Autonomy>())
        for (int layout=0;layout<40;layout++)
        {
            var lesson=OpenCase(bounds ? Bounds : Passage,side,LessonMode.Challenge,layout,level:level);
            bool solved=false;
            foreach (var tactic in Enum.GetValues<MarchTactic>())
            {
                MarchDecision? previous=null;
                MarchContact? pending=null;
                void Record(BattleView view)
                {
                    var group=view.Platoons.SingleOrDefault();
                    if (group!=null && tactic is MarchTactic.Flexible or MarchTactic.Objective)
                    {
                        Check((group.Bound!=null)==(group.Decision?.Choice.Action==MarchAction.Bounding) &&
                            (group.Bound==null || group is { Screen:null,Contact:null,Decision.Situation.Bound:not null }) &&
                            group.Tactic==tactic,"Sprung und Entscheidung stimmen nicht überein");
                    }
                    if (pending!=null && group?.Leader is int leader)
                    {
                        var officer=view.Own.Single(p=>p.Id==leader);
                        foreach (var p in view.Members(group.Number).Where(pending.Includes))
                            Check(group.Screen?.Includes(p)==true || p.Cell.Within(officer.Cell,Platoon.Radius),
                                "Sicherung zu früh zur Formation gezählt");
                        Check(group.Screen==null || group.Screen.Started==pending.Started,"Zweite Sicherung vor der Rückkehr");
                    }
                    pending=group?.Screen;
                    if (trace && group?.Decision is { } decision && (decision!=previous || group.Bound?.Started==view.Tick))
                        Console.WriteLine(JsonSerializer.Serialize(new {
                            Side=side, F2=(int)level+1, Layout=layout, lesson.Start.Seed, view.Tick, group.Number,
                            Exercise=lesson.Start.Id,Bound=group.Bound?.Number,
                            decision.Situation, decision.Choice, decision.Alternative, decision.Reason
                        },json));
                    previous=group?.Decision;
                }
                var result=MarchReport.Reference(lesson,tactic,Record);
                var m=result.March!;
                Check(m.OrderTicks==result.Ticks && m.Returned<=m.Sent && m.Health<=MarchReport.FullHealth &&
                    (tactic is not (MarchTactic.Closed or MarchTactic.Bounding) || m.Detours+m.Screens+m.Sent==0) &&
                    (m.Bounds>0 ? m.Handoffs<m.Bounds : m.Handoffs==0) &&
                    m.Handoffs<=m.CompletedBounds && m.CompletedBounds<=m.Bounds && m.BoundTicks>=m.Bounds &&
                    m.BoundTicks<=result.Ticks && m.AutomaticBounds==(tactic==MarchTactic.Bounding ? 0 : m.Bounds) &&
                    (m.FirstBoundReason!=null)==(m.AutomaticBounds>0) &&
                    (tactic!=MarchTactic.Closed || m.Bounds==0) && (tactic!=MarchTactic.Bounding || m.Handoffs>0),
                    "Ungültige Marschwertung · "+tactic);
                if (bounds && tactic is MarchTactic.Flexible or MarchTactic.Objective)
                {
                    bool appropriate=(layout%5) switch
                    {
                        0 or 1 => m.Handoffs>0,
                        2 => m.Bounds+m.Detours+m.Screens==0,
                        3 => m.Bounds==0 && m.Detours>0,
                        _ => m.Bounds>0 && m.Detours>0
                    };
                    Check(appropriate && result.State==AttemptState.Solved,
                        $"Sprungwechsel · {lesson.Start} · {tactic} · {result.State} · {m}");
                }
                if (result.State==AttemptState.Solved)
                {
                    Check(m.AtGoal>=6 && m.Sent-m.Returned<=result.Losses,"Fehlende Trupps am Ziel oder auf dem Rückweg");
                    if (tactic is MarchTactic.Closed or MarchTactic.Flexible) solved=true;
                }
                if (!trace)
                {
                    string times=FormattableString.Invariant(
                        $"{lesson.Start.Seed},{m.OrderTicks*Session.StepSeconds:0.##},{m.Health},{m.Strength*100:0.00}");
                    Console.WriteLine($"{tactic},{side},{(int)level+1},{layout},{result.State},{result.Ticks},{result.Losses},"+
                        $"{m.AtGoal},{m.Detours},{m.Screens},{m.Sent},{m.Returned},{times},{MarchName(lesson.Start)},{m.Bounds},{m.Handoffs}"+
                        (bounds ? $",{m.AutomaticBounds},{m.CompletedBounds},{m.BoundTicks},{m.FirstBoundReason}" : ""));
                }
            }
            Check(solved,$"Weder geschlossen noch flexibel gelöst · {side} · {level} · {lesson.Start.Seed}");
        }
    }

    private static LessonResult Play(Session game,bool mistake,TargetEvaluator? model=null)
    {
        var run=game.Attempt!;
        var lesson=run.Lesson;
        var start=lesson.Start;
        var side=start.Side;
        bool guided=start.Mode==LessonMode.Guided, challenge=start.Mode==LessonMode.Challenge;
        string label=$"{start.Id} {side} {start.Mode} Fehler={mistake}";
        var a=lesson.Plan!.First;
        var b=lesson.Plan.Second;
        var match=game.Match;
        if (model!=null) match.SetTargetEvaluator(side,model);
        void Require(bool ok,string info) => Check(ok,$"{label} · {info} · {game.View.Tick} · {run.Status} · {run.Failure} · {run.Report}");
        switch (start.Id)
        {
            case Passage:
            case Bounds:
                game.Order([2],OrderKind.Advance,point:mistake ? new(a.X,a.Y+1) : a);
                break;
            case Drum:
                Require(game.View.Breaches.Contains(a)==!guided,"Linie");
                run.PreviewStarted();
                run.PreviewCancelled();
                game.Step();
                Require(run.Completed==0,"Vorschau zählt");
                var other=game.View.Own.FirstOrDefault(p=>p.Id==4)?.Assignment;
                game.Order(challenge ? [2,3] : [2],OrderKind.Assault,point:a);
                Steps(game,mistake ? 2 : 22);
                game.Order([2],OrderKind.Stop);
                Require(game.View.Own.FirstOrDefault(p=>p.Id==4)?.Assignment==other,"Fremdauftrag");
                break;
            case Line:
                game.Order([2],OrderKind.FireLine,point:b,end:mistake ? a with { Y=a.Y+1 } : a,mini:!guided);
                game.Step();
                if (guided || mistake) break;
                Require(!game.Ended && run.Completed==1,"Bestätigung");
                var fire=game.View.Own.Single(p=>p.Id==2).Assignment;
                game.Order([2],OrderKind.FireLine,point:a,end:a);
                run.PreviewStarted();
                Require(game.View.Own.Single(p=>p.Id==2).Assignment==fire && !run.Ended,"Ungültiges Ende");
                run.PreviewCancelled();
                break;
            case Hide:
                Require(!game.SwitchSide(),"Perspektive vor Einschätzung");
                game.Order([2],OrderKind.Ambush,point:a);
                Steps(game,60);
                Require(run.AwaitingPrediction && run.Predict(mistake ? 0 : 1),"Verborgen");
                if (start.Opponent==null)
                    Require(game.SwitchSide() && !game.View.Contacts.Any(p=>p.Id==2) && game.SwitchSide(),"Gegensicht");
                else Require(!game.SwitchSide(),"Gegnerprofil");
                game.Order([2],OrderKind.Stop);
                break;
            case Mass:
                Require(game.View.Platoons.Length==(start.Unbound ? 0 : 3),"Startstärke");
                if (mistake) break;
                game.Order(start.Unbound ? [3] : [2],OrderKind.Capture,1);
                for (int t=0;t<320 && run.Completed<2;t++) game.Step();
                Require(run.Completed==2,"Halten");
                game.Order(start.Unbound ? [16] : [15],OrderKind.Capture,2);
                break;
            case Race:
                game.Step();
                Require(game.View.Tick==0 && run.Predict(mistake ? (run.Forecast()+1)%3 : run.Forecast()) && !run.Predict(1),"Prognose");
                break;
            case Route:
                int ta=run.ArrivalTicks(a) ?? int.MaxValue, tb=run.ArrivalTicks(b!.Value) ?? int.MaxValue;
                Require(ta!=tb && run.Predict(ta<tb ^ mistake ? 0 : 1),"Wahl");
                match.Paused=true;
                game.Step();
                match.Paused=false;
                Require(game.View.Tick==0,"Pause");
                Steps(game,lesson.Limit);
                if (!mistake) Require(game.View.Tick==Math.Min(ta,tb),"Wegzeit");
                break;
            case Leader:
                if (mistake) { match.Disband(side,1); break; }
                if (guided)
                    Require(match.ReplaceOfficer(side,1,6)==null && game.View.Platoons.Single().Leader==null,"Zuweisung");
                else
                {
                    Require(match.Reinforce(side,1,true)==null && match.Reinforce(side,1,true)!=null,"Bestellung");
                    game.Step();
                    if (challenge)
                    {
                        Require(match.CancelTraining(side,6,0,true),"Storno");
                        game.Step();
                        Require(match.Reinforce(side,1,true)==null,"Erneut bestellen");
                    }
                }
                break;
            case Release:
                if (!challenge)
                {
                    game.Order([2],OrderKind.Stop);
                    game.Order([3],OrderKind.Hold);
                    game.Order([4],OrderKind.Advance,point:new(36,21));
                }
                else
                {
                    match.SetAutonomy(side,null,[3]);
                    run.PreviewStarted();
                    run.PreviewCancelled();
                }
                match.SetAutonomy(side,Autonomy.Independent);
                game.Select(mistake ? [2] : challenge ? [2,3,4,5] : [2,3,4],false);
                game.Release();
                break;
            case Aid:
                if (mistake) { game.Order(challenge ? [2,6] : [2],OrderKind.Stop); break; }
                if (start.Level==Autonomy.Manual)
                {
                    game.Select([2],false);
                    foreach (int id in new[]{4,3,5})
                    {
                        Piece Patient() => game.View.Own.Single(p=>p.Id==id);
                        var patient=Patient();
                        if (patient.Health==patient.Stats.Health) continue;
                        game.Command(patient.Cell);
                        while (!game.Ended && Patient().Health<patient.Stats.Health) game.StepLesson();
                    }
                }
                break;
        }
        Steps(game,lesson.Limit);
        Require(run.State==(mistake ? AttemptState.Failed : AttemptState.Solved),"Ergebnis "+run.State);
        if (start.Id==Race && guided)
            Require(game.View.Tick==40 && game.View.Score==298 && game.View.RivalScore==300,"Beispiel");
        return game.Result!;
    }
}
