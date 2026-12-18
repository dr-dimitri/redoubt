using Redoubt;

internal static partial class TrafficChecks
{
    private static void Check(bool ok,string detail)
    {
        if (!ok) throw new InvalidOperationException("Marsch · "+detail);
    }

    private static Battle Course(Side side,Action<char[][]>? terrain=null)
    {
        var rows=Enumerable.Range(0,13).Select(_=>new string('.',31).ToCharArray()).ToArray();
        rows[0][0]='H';
        rows[0][30]='Q';
        for (int i=1;i<=3;i++) rows[0][i]='A';
        for (int i=27;i<=29;i++) rows[0][i]='D';
        rows[11][4]=rows[11][26]='*';
        terrain?.Invoke(rows);
        var map=new Scenario("Marsch","1916","Übung","Blau","Gold",rows.Select(r=>new string(r)).ToArray());
        var game=new Battle(map,1916,true,map.Starts.Where(s=>s.Kind==Kind.HQ));
        game.SetAutonomy(side,Autonomy.Manual);
        return game;
    }

    private static int Place(Battle game,Side side,Cell at,Kind kind=Kind.Infantry)
    {
        game.Add(side,kind,at,0);
        return game.Observe(side).Own.Single(p=>p.Cell==at).Id;
    }

    private static Piece Unit(Battle game,Side side,int id) => game.Observe(side).Own.Single(p=>p.Id==id);

    // Each squad has its own stopping place. A shared cell is legal
    // only while walking to a distinct, reserved exit.
    internal static bool SeparateStops(IEnumerable<Piece> units,int tick)
    {
        var stops=new HashSet<Cell>();
        var exits=new HashSet<Cell>();
        foreach (var unit in units)
        {
            if (unit.Kind==Kind.Biplane) continue;
            if (unit.Passage is not { } pass)
            {
                if (!stops.Add(unit.Cell)) return false;
            }
            else if (!unit.Kind.GroundTroop() || unit.MoveAt<=tick ||
                pass.Steps.IsEmpty || !exits.Add(pass.Steps[^1])) return false;
        }
        return exits.Count==0 || !units.Any(p=>p.Kind!=Kind.Biplane && exits.Contains(p.Cell));
    }

    private static void Step(Battle game,Side side,int count=1)
    {
        for (int i=0;i<count;i++)
        {
            game.Advance();
            var group=game.Observe(side).Own;
            Check(SeparateStops(group,game.Tick),"Doppelbelegung in Schritt "+game.Tick);
        }
    }

    internal static void Run()
    {
        foreach (var side in Enum.GetValues<Side>())
        {
            foreach (bool reversed in new[]{false,true}) Ladder(side,reversed);
            Passing(side);
            SharedCrossing(side);
            FullPassage(side);
            BlockedExit(side);
            Priority(side);
            Clearing(side);
            Enemy(side);
            MarchCombat(side);
            Tactics(side);
            Bounding(side);
            MarchReview(side);
            Decisions(side);
            House(side);
            Doorway(side);
            Crossroads(side);
            Circle(side);
            GroupMove(side);
            LateHold(side);
            Patrol(side);
            Officer(side);
            IndependentCover(side);
            foreach (var order in new[]{OrderKind.Stop,OrderKind.Hold,OrderKind.Cover})
                Protected(side,order);
        }
        Console.WriteLine("Marsch · Leitern, Durchgang, Platzmachen, Feindkontakt und geschützte Ziele bestanden.");
    }

    private static void Ladder(Side side,bool reversed)
    {
        // The free ladder behind the column must never tempt a follower to
        // turn back while the head is still climbing out of the near one.
        var game=Course(side,rows=>
        {
            for (int y=1;y<=10;y++) rows[y][10]='~';
            rows[1][10]=rows[9][10]='L';
        });
        int[] ids=new int[4];
        foreach (int i in reversed ? new[]{3,2,1,0} : [0,1,2,3])
            ids[i]=Place(game,side,new(10,8-i));
        Cell Goal(int i)=>new(20-i,9);
        for (int i=0;i<ids.Length;i++)
            Check(game.Command(side,[ids[i]],Goal(i))==null,"Kolonne aufstellen");
        var exits=new List<(int Id,int Tick)>();
        for (int t=1;t<=60;t++)
        {
            var before=ids.Select(id=>Unit(game,side,id)).ToArray();
            Step(game,side);
            for (int i=0;i<ids.Length;i++)
            {
                var member=Unit(game,side,ids[i]);
                var from=before[i].Cell;
                if (from==member.Cell) continue;
                Check(before[i].MoveAt<=t && member.MoveAt==t+game.Map.TravelTicks(from,member.Cell),
                    "Schritttempo verändert");
                Check(member.Cell.Y>=from.Y && member.Cell.X>=from.X,$"Umkehr {from} → {member.Cell} bei {t}");
                if (from.X==10 && member.Cell.X!=10) exits.Add((i,t));
            }
        }
        Check(exits.SequenceEqual([(0,5),(1,10),(2,15),(3,20)]) &&
            ids.Select((id,i)=>Unit(game,side,id).Cell==Goal(i)).All(x=>x),
            "Reihenfolge, Tempo oder Ankunft an der Leiter "+string.Join(" ",exits));
    }

    private static void Priority(Side side)
    {
        var game=Course(side,rows=>
        {
            rows[5][10]=rows[7][10]='~';
            rows[6][10]='L';
        });
        var exit=new Cell(10,6);
        int automatic=Place(game,side,new(10,5)), direct=Place(game,side,new(10,7));
        game.AssignDuty(side,new(automatic,new(15,6),new(DutyKind.Defence)));
        game.Command(side,[direct],new(16,6));
        Step(game,side);
        Check(Unit(game,side,direct).Cell==exit && Unit(game,side,automatic).Cell==new Cell(10,5),
            "Freie Zielwahl vor Einzelauftrag");
        Step(game,side,4);
        Check(Unit(game,side,automatic).Cell==exit,"Kein Nachrücken am selben Spielschritt");
        game.Order(side,[automatic],OrderKind.Stop);
        int late=Place(game,side,new(10,5));
        game.Command(side,[late],new(17,6));
        Step(game,side,12);
        Check(Unit(game,side,automatic).Cell==exit && Unit(game,side,automatic).Halted &&
            Unit(game,side,late).Cell.X>10,"Leiter trotz Halt des Verteidigers passieren");
        game.Command(side,[automatic],new(8,6));
        Step(game,side,45);
        Check(Unit(game,side,late).Cell==new Cell(17,6),"Freigegebene Leiter nicht genutzt");
    }

    private static void Crossroads(Side side)
    {
        var game=Course(side);
        var a=Place(game,side,new(8,6));
        var b=Place(game,side,new(13,6));
        var c=Place(game,side,new(10,2));
        game.Command(side,[a],new(16,6));
        game.Command(side,[b],new(6,6));
        game.Command(side,[c],new(10,9));
        Step(game,side,36);
        Check(Unit(game,side,a).Cell==new Cell(16,6) && Unit(game,side,b).Cell==new Cell(6,6) &&
            Unit(game,side,c).Cell==new Cell(10,9),"Gegenverkehr oder Kreuzung blockiert");
    }

    private static void Clearing(Side side)
    {
        var game=Course(side,rows=>
        {
            rows[5][10]=rows[7][10]='~';
            rows[6][10]='L';
        });
        Cell ladder=new(10,6);
        int front=Place(game,side,new(10,5)), back=Place(game,side,new(10,7));
        game.Command(side,[front],new(15,6));
        Step(game,side);
        game.Order(side,[back],OrderKind.Advance,point:ladder);
        Step(game,side,4);
        Check(Unit(game,side,back).Cell==ladder && Unit(game,side,front).Cell==new Cell(11,6),
            "Vorübergehend belegter Ausstieg als Marschziel abgelehnt");
    }

    private static void Enemy(Side side)
    {
        foreach (bool approaching in new[]{false,true})
        {
            var game=Course(side,rows=>
            {
                rows[5][10]=rows[7][10]='~';
                rows[6][10]='L';
            });
            Cell start=new(10,5), ladder=new(10,6), end=new(17,6);
            int attacker=Place(game,side,start);
            int opponent=Place(game,side.Other(),ladder,Kind.Pioneer);
            game.Command(side,[attacker],end);
            if (approaching) game.Command(side.Other(),[opponent],start);
            Step(game,side);
            var view=game.Observe(side);
            Check(Unit(game,side,attacker).Cell==start &&
                view.Impacts.Any(i=>i.Melee && i.From==start && i.At==ladder) &&
                game.Observe(side.Other()).Own.All(p=>p.Id!=opponent),
                "Feind auf der Leiter muss bekämpft werden");
            Step(game,side);
            Check(Unit(game,side,attacker).Cell==ladder,"Leiter nach Nahkampf frei");
            Step(game,side,36);
            Check(Unit(game,side,attacker).Cell==end,"Marsch nach Feindkontakt abgebrochen");
        }
    }

    private static void Circle(Side side)
    {
        var game=Course(side);
        Cell[] corners=[new(10,5),new(11,5),new(11,6),new(10,6)];
        var group=corners.Select(c=>Place(game,side,c)).ToArray();
        for (int i=0;i<group.Length;i++) game.Command(side,[group[i]],corners[(i+1)%group.Length]);
        Step(game,side);
        Check(group.Select((id,i)=>Unit(game,side,id).Cell==corners[(i+1)%group.Length]).All(x=>x),
            "Vier Trupps warten im Kreis aufeinander");
    }

    private static void Doorway(Side side)
    {
        var game=Course(side,rows=>
        {
            rows[6][12]='#';
            rows[5][12]=rows[7][12]=rows[6][13]='T';
        });
        Cell site=new(12,6);
        int owner=Place(game,side,new(5,6)), other=Place(game,side,new(11,6));
        game.Order(side,[owner],OrderKind.Cover);
        Check(game.Command(side,[other],site,occupy:true)==null,"Warten neben der einzigen Tür");
        Step(game,side,36);
        Check(Unit(game,side,owner).Garrisoned && Unit(game,side,other).Waiting &&
            Unit(game,side,other).Cell!=new Cell(11,6),"Warteplatz versperrt den einzigen Hauseingang");
        game.Command(side,[owner],new(5,6));
        Step(game,side,36);
        Check(Unit(game,side,owner).Cell==new Cell(5,6) && Unit(game,side,other).Garrisoned,
            "Auszug und Nachrücken an der einzigen Tür");
    }

    private static void House(Side side)
    {
        var game=Course(side,rows=>rows[6][12]='#');
        var site=new Cell(12,6);
        int owner=Place(game,side,new(5,6));
        int second=Place(game,side,new(14,6));
        int third=Place(game,side,new(12,9));
        game.Order(side,[owner],OrderKind.Cover);
        var first=Unit(game,side,owner);
        Check(first.Entering && first.Target==site && !Battle.AmbushSites(game.Observe(side),[second]).ContainsKey(site),
            "Haus für zwei Aufträge freigegeben");
        game.Order(side,[second],OrderKind.Cover);
        Check(Unit(game,side,second).Target==null,"Deckung im reservierten Haus gewählt");
        Check(game.Observe(side).PlanCommand(new HashSet<int>{second},site).Action==TargetAction.Wait &&
            game.Command(side,[second],site,occupy:true)==null && Unit(game,side,owner)==first,
            "Näheres Mitglied übernimmt reservierten Einzug");
        Step(game,side,45);
        var waiting=Unit(game,side,second);
        Check(Unit(game,side,owner).Garrisoned && waiting is { Entering:false,Target:null,Waiting:true } &&
            waiting.Cell.Distance(site)==1 && waiting.WaitFor==site,"Warten vor dem Haus");
        Check(game.Command(side,[third],site,occupy:true)==null && Unit(game,side,third).Target!=site,
            "Weg in besetztes Haus");
        game.Command(side,[third],null);
        var observer=Place(game,side.Other(),new(15,6),Kind.Balloon);
        Check(game.Observe(side.Other()).Contacts.Single(p=>p.Id==second) is
            { WaitFor:null, Target:null, Waiting:false },"Warteziel verraten");
        game.Dismantle(side.Other(),observer);
        game.Paused=true;
        game.Advance();
        Check(Unit(game,side,second)==waiting,"Warteplatz in Pause verändert");
        game.Paused=false;
        game.Command(side,[owner],new(8,6));
        Step(game,side,20);
        Check(Unit(game,side,second) is { Garrisoned:true,WaitFor:null,Waiting:false } &&
            Unit(game,side,third) is { Halted:true,WaitFor:null },"Nachrücken nach Auszug oder Abbruch");
    }

    private static void GroupMove(Side side)
    {
        var game=Course(side);
        Cell goal=new(18,6);
        int[] group=[.. Enumerable.Range(2,9).Select(y=>Place(game,side,new(5,y)))];
        Check(game.Command(side,group,goal)==null,"Gemeinsamer Marsch");
        Step(game,side);
        var places=group.Select(id=>Unit(game,side,id).Target).ToHashSet();
        Check(places.Count==group.Length && !places.Contains(null) && places.Contains(goal),
            "Gemeinsames Ziel nicht verteilt");
        Step(game,side,82);
        Check(group.All(id=>Unit(game,side,id) is { Target:null } p && places.Contains(p.Cell)),
            "Gruppe schiebt sich am Ziel weiter "+string.Join(" ",places)+" → "+
                string.Join(" ",group.Select(id=>Unit(game,side,id)).Select(p=>$"{p.Cell}/{p.Target}")));
    }

    private static void LateHold(Side side)
    {
        var game=Course(side);
        Cell goal=new(18,6);
        int walker=Place(game,side,new(5,6)), guard=Place(game,side,goal);
        game.Command(side,[walker],goal);
        Step(game,side,3);
        game.Order(side,[guard],OrderKind.Hold);
        Step(game,side,50);
        var waiting=Unit(game,side,walker);
        Check(waiting.WaitFor==goal && waiting.Waiting && waiting.Cell.Distance(goal)==1 &&
            Unit(game,side,guard).Cell==goal,"Neue Stellung auf bisherigem Marschziel");
        game.Command(side,[guard],new(23,6));
        Step(game,side,10);
        Check(Unit(game,side,walker).Cell==goal,"Freigabe der Stellung übersehen");
    }

    private static void Officer(Side side)
    {
        var game=Course(side);
        Cell goal=new(18,6);
        int officer=Place(game,side,new(6,6),Kind.Officer), member=Place(game,side,new(6,3));
        int guard=Place(game,side,goal);
        game.Order(side,[guard],OrderKind.Hold);
        Check(game.Enlist(side,[officer,member])==null,"Zug bilden");
        game.Order(side,[officer],OrderKind.Advance,point:goal);
        Step(game,side,65);
        Check(Unit(game,side,officer).Cell.Distance(goal)==1 && Unit(game,side,guard).Cell==goal,
            "Zug wartet am falschen Ort");
        game.Command(side,[guard],new(23,6));
        Step(game,side,16);
        Check(Unit(game,side,officer).Cell==goal,"Zugziel bei Freigabe vergessen");
    }

    private static void Patrol(Side side)
    {
        var game=Course(side);
        Cell start=new(8,6), end=new(14,6);
        int walker=Place(game,side,start), guard=Place(game,side,end);
        game.Order(side,[guard],OrderKind.Stop);
        game.Order(side,[walker],OrderKind.Patrol,point:start,end:end);
        Step(game,side,26);
        Check(Unit(game,side,walker) is { Waiting:true,Assignment:MarchOrder } p && p.WaitFor==end &&
            p.Cell.Distance(end)==1,"Patrouille am gehaltenen Wendepunkt");
        game.Command(side,[guard],new(20,6));
        Step(game,side,4);
        Check(Unit(game,side,walker).Target==start,"Rückweg der Patrouille vergessen");
    }

    private static void IndependentCover(Side side)
    {
        var game=Course(side,rows=>rows[6][12]='O');
        Cell goal=new(12,6);
        int owner=Place(game,side,goal), other=Place(game,side,new(11,6));
        Step(game,side);
        game.SetAutonomy(side,Autonomy.Independent,[owner]);
        game.Order(side,[owner],OrderKind.Cover);
        game.Command(side,[other],goal);
        Step(game,side);
        Check(Unit(game,side,owner).Cell==goal && Unit(game,side,other).Waiting,
            "Verkehr verdrängt Stufe 4 aus erreichter Deckung");
        Step(game,side,Battle.TicksPerSecond);
        Check(Unit(game,side,owner).Duty!=null,"Erreichte Deckung blockiert Stufe 4");
    }

    private static void Passing(Side side)
    {
        var game=Course(side);
        int guard=Place(game,side,new(10,6));
        int walker=Place(game,side,new(9,6));
        game.Command(side,[walker],new(15,6));
        Step(game,side);
        var passing=Unit(game,side,walker);
        Check(Unit(game,side,guard).Cell==new Cell(10,6) && passing.Cell==new Cell(10,6) &&
            passing.Passage?.Steps[^1]==new Cell(11,6),"Gemeinsames Feld beim Passieren");
        Step(game,side,25);
        Check(Unit(game,side,guard).Cell==new Cell(10,6) && Unit(game,side,walker).Cell==new Cell(15,6),
            "Durchmarsch verschiebt den Posten");
    }

    private static void SharedCrossing(Side side)
    {
        var game=Course(side);
        Cell centre=new(10,6);
        int guard=Place(game,side,centre);
        int east=Place(game,side,new(9,6),Kind.Officer);
        int south=Place(game,side,new(10,5),Kind.Pioneer);
        game.Order(side,[guard],OrderKind.Hold);
        game.Command(side,[east],new(14,6));
        game.Command(side,[south],new(10,9));
        Step(game,side);
        Check(game.Observe(side).Own.Count(p=>p.Cell==centre)==3 &&
            Unit(game,side,east).Passage?.Steps[^1]==new Cell(11,6) &&
            Unit(game,side,south).Passage?.Steps[^1]==new Cell(10,7),
            "Zwei Marschwege kreuzen auf einem gehaltenen Feld");
        int observer=Place(game,side.Other(),new(15,6),Kind.Balloon);
        var seen=game.Observe(side.Other()).Contacts.Where(p=>p.Cell==centre).ToArray();
        Check(seen.Length==3 && seen.All(p=>p.Passage==null && p.Target==null),
            "Durchgang verrät Ziele oder reservierte Schritte");
        game.Dismantle(side.Other(),observer);
        game.Order(side,[east],OrderKind.Stop);
        Check(Battle.HoldsPlace(Unit(game,side,east),new(11,6)) && !Battle.HoldsPlace(Unit(game,side,east),centre),
            "Halt sichert den Ausgang statt des Durchgangs");
        game.Command(side,[south],new(15,7));
        Step(game,side,35);
        Check(Unit(game,side,guard).Cell==centre && Unit(game,side,east) is { Halted:true, Passage:null } stopped &&
            stopped.Cell==new Cell(11,6) && Unit(game,side,south).Cell==new Cell(15,7),
            "Halt und Zielwechsel räumen das gemeinsame Feld");
    }

    private static void BlockedExit(Side side)
    {
        var game=Course(side);
        Cell start=new(9,6), crossing=new(10,6), end=new(11,6);
        int walker=Place(game,side,start), guard=Place(game,side,crossing);
        game.Order(side,[guard],OrderKind.Stop);
        game.Command(side,[walker],end);
        int late=Place(game,side,end);
        Step(game,side,8);
        Check(Unit(game,side,walker).Cell==start && Unit(game,side,guard).Cell==crossing &&
            Unit(game,side,late).Cell==end,"Durchgang ohne freien Ausgang");
        game.Command(side,[late],new(14,6));
        Step(game,side,16);
        Check(Unit(game,side,walker).Cell==end && Unit(game,side,guard).Cell==crossing,
            "Durchgang nach Freigabe des Ausgangs");
    }

    private static void FullPassage(Side side)
    {
        int X(int x)=>side==Side.Blue ? x : 30-x;
        var game=Course(side);
        Cell exit=new(X(5),3);
        int first=Place(game,side,new(X(3),3)), second=Place(game,side,new(X(4),3),Kind.Pioneer);
        int medic=Place(game,side,new(X(2),3),Kind.Medic);
        game.Order(side,[first,second],OrderKind.Stop);
        game.Command(side,[medic],new(X(7),3));
        Step(game,side);
        Check(Unit(game,side,medic).Passage is { Steps.Length:2 } pass && pass.Steps[^1]==exit &&
            Battle.PlacementError(game.Observe(side),Kind.Sandbags,exit)==Battle.OccupiedSite,
            "Ausgang hinter zwei Posten bleibt frei");
        game.Order(side,[medic],OrderKind.Stop);
        Step(game,side,20);
        Check(Unit(game,side,medic) is { Halted:true, Passage:null } stopped && stopped.Cell==exit &&
            Unit(game,side,first).Cell==new Cell(X(3),3) && Unit(game,side,second).Cell==new Cell(X(4),3),
            "Halt nach mehreren belegten Feldern");
    }

    private static void Protected(Side side,OrderKind order)
    {
        var game=Course(side,rows=>rows[6][12]='O');
        Cell goal=new(12,6);
        int owner=Place(game,side,order==OrderKind.Cover ? new(12,3) : goal);
        int a=Place(game,side,new(7,6)), b=Place(game,side,new(18,6));
        game.Order(side,[owner],order);
        var view=game.Observe(side);
        var preview=Battle.PreviewWalk(view,Unit(game,side,a),goal);
        Check(preview is {Waiting:true,Path.Length:>0} && preview.Path[^1].Distance(goal)==1 &&
            view.Own.SequenceEqual(game.Observe(side).Own),"Vorschau des Warteplatzes für "+order);
        game.Command(side,[a],goal);
        game.Order(side,[b],OrderKind.Advance,point:goal);
        Check(Unit(game,side,a).Target==preview!.Path[^1] && Unit(game,side,b).Target is Cell other &&
            other!=preview.Path[^1] && other.Distance(goal)==1,"Warteplätze nicht reserviert");
        Step(game,side,40);
        var first=Unit(game,side,a);
        var second=Unit(game,side,b);
        Check(first.Cell==preview.Path[^1] && second.Cell.Distance(goal)==1 &&
            Unit(game,side,owner).Cell==goal,"Geschütztes Ziel verfehlt");
        Step(game,side,20);
        Check(Unit(game,side,a).Cell==first.Cell && Unit(game,side,b).Cell==second.Cell &&
            Unit(game,side,owner).Cell==goal,"Unruhiger Warteplatz");
    }
}
