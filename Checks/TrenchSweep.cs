using Redoubt;

internal static partial class TrafficChecks
{
    // Without help from another platoon the last infantry squad must
    // be able to check either end, even on a winding trench line.
    private static void SmallPatrol(Scenario map,Side side)
    {
        var start=new Battle(map,practice:true).Observe(side);
        var game=new Battle(map,1916,true,map.Starts.Where(s=>s.Kind==Kind.HQ));
        var ids=start.Members(2).Take(2).Select(p=>Place(game,side,p.Cell,p.Kind)).ToArray();
        Check(game.Enlist(side,ids)==null,"Kleiner Zug");
        game.Order(side,[ids[0]],OrderKind.Assault);
        TrenchSweep? Sweep()=>game.Observe(side).Platoons.Single().Order?.Sweep;
        while (!game.Finished && game.Tick<800 && Sweep()?.Secured!=true) Step(game,side);
        var soldier=Unit(game,side,ids[1]);
        Check(Sweep()?.Secured==true,$"{map.Name} {side} · Suche mit einem Trupp · {soldier.Cell}>{soldier.Station} · {Sweep()?.Remaining.Length} offen");
    }

    private static void PracticeRetreat(Scenario map,Side side,int steps)
    {
        var game=new Battle(map,practice:true);
        BattleView View()=>game.Observe(side);
        game.Order(side,View().Platoons.Select(g=>g.Leader!.Value),OrderKind.Assault);
        Step(game,side,steps);
        Check(View().Platoons.All(g=>g.Order?.Task==Mission.Assault),"Sturm in "+map.Name);
        string title=$"{map.Name} {(map.TrenchVictory ? "Gräben" : "HQ")} {side} · Schritt {steps}";
        int survivors=ReturnHome(game,side,title,View().Own.Count(p=>p.Kind.GroundTroop()));
        if (steps!=20) return;
        // A second sortie starts in the occupied home line and its reserve.
        Check(game.Release(side,View().Own.Select(p=>p.Id))==survivors,title+" · Freigabe nach Rückzug");
        game.Order(side,View().Own.Where(p=>p.Kind.GroundTroop()).Select(p=>p.Id),OrderKind.Assault);
        Step(game,side,36);
        var front=map.Lines[(int)side];
        Check(View().Platoons.All(g=>g.Order?.Task==Mission.Assault && View().Members(g.Number)
            .Any(p=>Battle.CanAssault(p.Kind) && front.BeyondFront(p.Cell))),title+" · Zweite Angriffswelle");
        ReturnHome(game,side,title+" · Zweite Welle",View().Own.Count(p=>p.Kind.GroundTroop()));
    }

    private static int ReturnHome(Battle game,Side side,string title,int strength)
    {
        BattleView View()=>game.Observe(side);
        var line=game.Map.Lines[(int)side];
        game.RetreatAll(side);
        var returning=View().Own.Where(p=>p.Kind.GroundTroop()).ToArray();
        Check(View().Platoons.All(g=>g.Order?.Task==(g.Leader==null ? null : Mission.Retreat) && g.Screen==null) &&
            returning.All(p=>p.Withdrawing && p.Station==null),title+" · Angriff beim Gesamtrückzug geblieben");
        var seats=returning.Select(p=>p.Target ?? p.Cell).ToArray();
        var home=line.Front.Concat(line.Rear).ToHashSet();
        Check(seats.Distinct().Count()==strength && seats.Count(home.Contains)==Math.Min(strength,home.Count),
            title+" · Reservierung · frei "+string.Join(" ",home.Except(seats))+" · doppelt "+
            string.Join(" ",seats.GroupBy(c=>c).Where(g=>g.Count()>1).Select(g=>g.Key))+" · "+
            string.Join(" ",returning.Where(p=>home.Contains(p.Cell) || p.Passage!=null)
                .Select(p=>$"{p.Kind} {p.Id} {p.Cell}>{p.Target} / {p.StopCell}")));
        // A medic can still be treating a returning casualty after reaching
        // his own post. Wait for the patient and the return to the reserved seat.
        bool Home(Piece p)=>p.Automatic is {AfterRetreat:true,MedicPost:null} && p.Passage==null && p.Target==null &&
            p.Treating==null && (home.Contains(p.Cell) || p.Underground(game.Tick));
        int limit=game.Tick+960;
        while (!game.Finished && game.Tick<limit && !View().Own.Where(p=>p.Kind.GroundTroop()).All(Home))
            Step(game,side,Battle.TicksPerSecond);
        Step(game,side,16);
        var settled=View().Own.Where(p=>p.Kind.GroundTroop()).ToArray();
        Check(settled.Length>0 && settled.All(Home) &&
            settled.Count(p=>home.Contains(p.Cell))==Math.Min(settled.Length,home.Count) &&
            settled.Count(p=>p.Underground(game.Tick))==Math.Max(0,settled.Length-home.Count),
            title+$" · {settled.Length} übrig · {settled.Count(p=>home.Contains(p.Cell))} im Graben · "+string.Join(" ",settled.Where(p=>!Home(p))
                .Select(p=>$"{p.Id} {p.Cell}>{p.Target} {p.Station} {p.Treating} {p.Waiting}")));
        return settled.Length;
    }

    private static void SearchBranches(Side side)
    {
        Cell At(int x,int y) => new(side==Side.Blue ? x : 30-x,y);
        Battle Start(bool defended)
        {
            var game=Course(side,rows=>
            {
                for (int i=0;i<13;i++)
                {
                    rows[i][At(22,i).X]=i==3 ? 'L' : '~';
                    rows[i][At(7,i).X]=i==6 ? 'L' : '~';
                }
                for (int i=23;i<=29;i++) rows[6][At(i,6).X]='~';
                rows[10][At(28,10).X]='L';
            });
            int officer=Place(game,side,At(15,6),Kind.Officer);
            int[] ids=[officer,Place(game,side,At(16,6)),Place(game,side,At(16,7)),Place(game,side,At(16,5))];
            Check(game.Enlist(side,ids)==null,"Zug zum Durchsuchen bilden");
            game.Order(side,[ids[^1]],OrderKind.Hold);
            if (defended)
            {
                int enemy=Place(game,side.Other(),At(29,6),Kind.Pioneer);
                game.Order(side.Other(),[enemy],OrderKind.Hold);
            }
            game.Order(side,ids,OrderKind.Assault,point:At(22,6));
            return game;
        }
        var battle=Start(true);
        var empty=Start(false);
        BattleView View()=>battle.Observe(side);
        Platoon Group()=>View().Platoons.Single();
        var order=Group().Order;
        Check(order?.Sweep?.Section.Length==20 && View().Members(1).Count(View().BayonetActive)==2,
            "Verbundene Linie, Bajonett und Einzelauftrag");
        battle.Order(side,[Group().Leader!.Value],OrderKind.Assault,point:At(7,6));
        Check(Group().Order==order,"Ungültiges Ziel überschreibt Angriff");
        bool seen=false;
        var inspected=new HashSet<Cell>();
        while (!battle.Finished && battle.Tick<240 && Group().Order?.Sweep?.Secured!=true)
        {
            Step(battle,side);
            foreach (var p in View().Members(1).Where(p=>p.Kind==Kind.Infantry && order!.Sweep!.Section.Contains(p.Cell)))
                inspected.UnionWith(order!.Sweep!.Section.Where(c=>c.Within(p.Cell,2)));
            if (seen) continue;
            Step(empty,side);
            seen=View().Contacts.Any(p=>p.Kind==Kind.Pioneer);
            Check(View().Own.SequenceEqual(empty.Observe(side).Own),"Verborgener Verteidiger beeinflusst Suche");
        }
        Check(seen && inspected.Count==20 && battle.Observe(side.Other()).Own.Length==1 &&
            Group().Order?.Sweep?.Secured==true && View().Members(1).Last().CanRelease,
            $"Zweig nicht gesäubert · {side} · {inspected.Count} · {Group().Status(View())}");
        var posts=View().Members(1).Select(p=>p.Cell).ToArray();
        Step(battle,side,24);
        Check(posts.SequenceEqual(View().Members(1).Select(p=>p.Cell)),
            $"Unruhe nach der Suche · {string.Join(" ",posts)} → {string.Join(" ",View().Members(1).Select(p=>p.Cell))}");
        var gap=order!.Sweep!.Section.First(c=>posts.All(p=>!c.Within(p,1)) && posts.Any(p=>c.Within(p,3)));
        int reinforcement=Place(battle,side.Other(),gap,Kind.Pioneer);
        battle.Order(side.Other(),[reinforcement],OrderKind.Hold);
        Step(battle,side);
        Check(Group().Order?.Sweep is { Secured:false } renewed && renewed.Remaining.Contains(gap),
            "Neuer Verteidiger im bereits gesicherten Graben");
        Step(battle,side,100);
        Check(Group().Order?.Sweep?.Secured==true && battle.Observe(side.Other()).Own.Length==1,
            "Erneute Suche nach Verstärkung");
        battle.Order(side,[Group().Leader!.Value],OrderKind.Retreat);
        Check(View().Members(1).Count(p=>p.Withdrawing)==3 && View().Members(1).Last().CanRelease,
            "Zugrückzug nach der Suche");
        Step(battle,side,200);
        Check(View().Members(1).Count(p=>p.Automatic?.AfterRetreat==true && p.Cell.X==At(7,0).X)==3,
            "Rückweg durch die einzige Leiter");
    }

    private static void AttackNest(Side side)
    {
        Cell At(int x,int y) => new(side==Side.Blue ? x : 30-x,y);
        var game=Course(side,rows=>
        {
            for (int y=0;y<13;y++)
            {
                rows[y][At(22,y).X]='L';
                rows[y][At(7,y).X]='L';
            }
        });
        int leader=Place(game,side,At(12,6),Kind.Officer);
        int[] team=[leader,..Enumerable.Range(2,9).Select(y=>Place(game,side,At(13,y),
            y==6 ? Kind.Sniper : Kind.Infantry))];
        Check(game.Enlist(side,team)==null,"Zug für die MG-Stellung");
        var nest=At(18,6);
        Place(game,side.Other(),nest,Kind.Nest);
        game.Order(side,[leader],OrderKind.Assault);
        BattleView View()=>game.Observe(side);
        Platoon Group()=>View().Platoons.Single();
        Step(game,side);
        var contact=Group().Contact;
        Check(contact is { Detail.Length:2 } && contact.At==nest && View().Impacts.Any(i=>i.At==nest),
            "MG-Stellung nicht gezielt angegriffen");
        int stopped=contact!.Detail.Last();
        game.Order(side,[stopped],OrderKind.Stop);
        Step(game,side);
        Check(Group().Contact is { Detail.Length:2 } changed && !changed.Detail.Contains(stopped) &&
            Unit(game,side,stopped).Halted,"Einzelbefehl und Ablösung am MG");
        bool passed=false;
        while (!game.Finished && game.Tick<160 && game.Observe(side.Other()).Own.Length>1)
        {
            if (View().Members(1).Any(p=>Group().Contact?.Includes(p)!=true && p.Kind==Kind.Infantry &&
                p.Cell.Distance(At(22,p.Cell.Y))<=3)) passed=true;
            Step(game,side);
        }
        Step(game,side,140);
        Check(passed && game.Observe(side.Other()).Own.Length==1 && Group().Contact==null &&
            Group().Order?.Sweep?.Secured==true,"Hauptteil oder MG-Angriff steckengeblieben");
        int second=Place(game,side.Other(),At(24,6),Kind.Nest);
        Step(game,side);
        Check(Group().Contact?.Enemy==second,"Zweites MG am gesicherten Graben übergangen");
        game.Order(side,[leader],OrderKind.Retreat);
        Check(Group().Screen==null && View().Members(1).All(p=>p.Id==stopped ? p.Halted : p.Withdrawing),
            "Zugrückzug unter MG-Feuer oder persönlicher Halt");
    }

    private static void OfficerLoss(Side side,bool retreat)
    {
        Cell At(int x,int y) => new(side==Side.Blue ? x : 30-x,y);
        var game=Course(side,rows=>
        {
            for (int y=0;y<13;y++) rows[y][At(22,y).X]=rows[y][At(7,y).X]='L';
        });
        game.Add(side,Kind.Officer,At(13,6),0,1);
        BattleView View()=>game.Observe(side);
        int leader=View().Own.Single(p=>p.Kind==Kind.Officer).Id;
        int soldier=Place(game,side,At(11,6));
        int nest=Place(game,side.Other(),At(14,6),Kind.Nest);
        Check(game.Enlist(side,[leader,soldier])==null,"Führung vorbereiten");
        game.Order(side,[leader],OrderKind.Assault);
        Step(game,side);
        Check(View().Platoons.Single() is {Leader:null,Order.Task:Mission.Assault,Screen:null},
            "Führungsverlust am MG");
        game.Dismantle(side.Other(),nest);
        if (retreat) ReturnHome(game,side,"Rückzug ohne Offizier",1);
        var at=Unit(game,side,soldier).Cell;
        int next=Place(game,side,new(at.X,at.Y+1),Kind.Officer);
        Check(game.ReplaceOfficer(side,1,next)==null,"Ersatzoffizier zuweisen");
        Step(game,side,180);
        var group=View().Platoons.Single();
        Check(group.Leader==next && (retreat ? group.Order==null && Unit(game,side,soldier).Cell==at :
            group.Order?.Sweep?.Secured==true),"Falscher Auftrag bei der Übernahme");
    }

    private static string StormAndReturn(Scenario map,Side side,MarchTactic tactic,bool interrupt)
    {
        var title=$"{map.Name} {side} {tactic} {(interrupt ? "Abbruch" : "Suche")}";
        // The three full platoons from free practice against a fixed defence.
        var start=new Battle(map,practice:true).Observe(side);
        var game=new Battle(map,1916,true,map.Starts.Where(s=>s.Kind==Kind.HQ));
        foreach (var group in start.Platoons)
        {
            var ids=start.Members(group.Number).Select(p=>Place(game,side,p.Cell,p.Kind)).ToArray();
            Check(game.Enlist(side,ids)==null && game.SetTactic(side,group.Number,tactic)==null,title);
        }
        var enemy=map.Lines[(int)side.Other()];
        foreach (var cell in enemy.Front.Where(c=>c.Y==1 || c.Y==map.Board.Height-2))
        {
            int id=Place(game,side.Other(),cell);
            game.Order(side.Other(),[id],OrderKind.Hold);
        }
        var centre=enemy.Front.MinBy(c=>Math.Abs(c.Y-map.Board.Height/2));
        var nest=map.Board.Cells().Where(c=>map.Board.Open(c) && !map.Board.Trenches.Contains(c))
            .MinBy(c=>c.Distance(enemy.Behind(centre,-2)));
        Place(game,side.Other(),nest,Kind.Nest);
        BattleView View()=>game.Observe(side);
        game.Order(side,View().Platoons.Select(g=>g.Leader!.Value),OrderKind.Assault);
        Check(View().Platoons.All(g=>g.Order?.Task==Mission.Assault),title+" · Auftrag");
        bool Done() => interrupt ? View().Platoons.Any(g=>g.Contact!=null) :
            View().Platoons.All(g=>g.Order?.Sweep?.Secured==true);
        while (!game.Finished && game.Tick<560 && !Done()) Step(game,side);
        var before=View();
        Check(Done() && (interrupt || game.Observe(side.Other()).Own.Length==1),title+" · "+
            string.Join(" ",before.Platoons.Select(g=>$"{g.Status(before)} {g.Order?.Sweep?.Remaining.Length}"))+" · "+
            string.Join(" ",before.Own.Where(p=>p.Kind.GroundTroop()).Select(p=>$"{p.Id}:{p.Cell}>{p.Station}")));
        int turn=game.Tick;
        int survivors=ReturnHome(game,side,title,before.Own.Count(p=>p.Kind.GroundTroop()));
        return $"{title} · Rückzug bei Schritt {turn} · {survivors} zurück bei {game.Tick}";
    }
}
