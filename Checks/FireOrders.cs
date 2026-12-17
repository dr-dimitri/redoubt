using Redoubt;

internal static class FireOrderChecks
{
    private const Side SideA = Side.Blue, SideB = Side.Gold;
    private static readonly Cell Focus = new(24,9);

    private static Battle Course(int seed=1916)
    {
        string[] rows = Enumerable.Repeat(new string('.',35),20).ToArray();
        rows[0] = "HAAA...........................DDDQ";
        rows[18] = "...........*...........*...........";
        rows[9] = ".....L..................L..........";
        rows[10] = ".....~..................~..........";
        rows[11] = ".....~..................~..........";
        rows[14] = ".....................#.............";
        var map = new Scenario("Test","1916","Linie","Blau","Gold",rows);
        return new Battle(map,seed,true,map.Starts.Where(s=>s.Kind==Kind.HQ));
    }

    private static int Place(Battle game, Cell at, Kind kind=Kind.Heavy, Side side=SideA)
    {
        game.Add(side,kind,at,0);
        return game.Observe(side).Own.Single(p=>p.Cell==at).Id;
    }

    private static int[] Group(Battle game,int count) =>
        Enumerable.Range(0,count).Select(i=>Place(game,new(2,7+i))).ToArray();

    private static void Require(bool ok, string detail)
    {
        if (!ok) throw new Exception("Feuerauftrag · "+detail);
    }

    private static List<Piece> Shots(Battle game, int ticks)
    {
        var shots = new List<Piece>();
        for (int i=0;i<ticks;i++)
        {
            game.Advance();
            shots.AddRange(game.Observe(SideA).Own.Where(p=>p.Kind.Artillery() && p.LastAttack==game.Tick));
        }
        return shots;
    }

    public static void Check()
    {
        foreach (var mode in new[]{OrderKind.Barrage,OrderKind.Assault,OrderKind.FireLine})
        {
            var game = Course();
            int[] ids=Group(game,3);
            game.Order(SideA,ids,mode,point:Focus,end:new(12,6));
            var shots = Shots(game,241);
            Require(shots.Select(p=>p.LastAttack).SequenceEqual([1,41,81,121,161,201,241]) &&
                shots.Take(3).Select(p=>p.Id).Distinct().Count()==3,$"Dreiergruppe {mode}");
            Require(shots.All(p=>p.Assignment is FireOrder order && order.Mode==mode &&
                order.Section.Contains(p.LastAim!.Value)), $"Ziel {mode}");
            if (mode==OrderKind.FireLine)
                Require(shots.Zip(shots.Skip(1)).All(pair=>pair.First.LastAim!=pair.Second.LastAim),
                    "Gruppe wiederholt ein Feld");
        }

        var uneven=Course();
        Require(uneven.Command(SideA,Group(uneven,7),Focus)==null,"Rechtsklick");
        var times=Shots(uneven,241).Select(p=>p.LastAttack).ToArray();
        Require(times.Length==15 && times.Zip(times.Skip(1)).All(pair=>pair.Second-pair.First is 17 or 18),
            "Ungleiche Abstände oder Zeitversatz");

        var mixed=Course();
        int light=Place(mixed,new(20,9),Kind.Light), field=Place(mixed,new(19,9),Kind.Field);
        int heavy=Place(mixed,new(1,9));
        mixed.Order(SideA,[light,field,heavy],OrderKind.Barrage,point:Focus);
        var all=Shots(mixed,120);
        Require(all.Count(p=>p.Id==light)==24 && all.Count(p=>p.Id==field)==12 &&
            all.Count(p=>p.Id==heavy)==1 && all.Select(p=>p.LastAttack).Distinct().Count()==37,
            "Gemischte Gruppe verliert Schüsse oder feuert gleichzeitig");

        var dense=Course();
        int[] members = Enumerable.Range(8,3).SelectMany(y=>new[]{
            Place(dense,new(20,y),Kind.Light),Place(dense,new(18,y),Kind.Field) }).ToArray();
        dense.Order(SideA,members,OrderKind.Barrage,point:Focus);
        var turns=Shots(dense,30);
        Require(turns.Count==27 && turns.DistinctBy(p=>p.LastAttack).Count()==27,
            "Gleichzeitige Schüsse trotz freier Schritte");

        Changes();
        Lines();
        Flight();
        Console.WriteLine("Feueraufträge · Staffelung, Wechsel, Linien und Sicht OK");
    }

    private static void Changes()
    {
        var session=new Session(()=>Course(),SideA,Difficulty.Normal);
        var ids=Group(session.Match,3);
        session.Select(ids[..2],false);
        var goal=new Cell(3,8);
        Require(session.View.PlanCommand(session.Selection,goal).Action==TargetAction.Relocate,
            "Rechtsklick verlegt Artillerie");
        session.Match.Relocate(SideA,[ids[1]],goal);
        session.Order([ids[0],ids[2]],OrderKind.Barrage,point:Focus);
        var moving=session.View.Own.Single(p=>p.Id==ids[1]);
        Require(moving.Assignment is GunMove && session.StopBarrage(selectedOnly:true)=="Feuer eingestellt   ·   1 Stellung" &&
            session.View.Own.Single(p=>p.Id==ids[0]).Assignment==null && session.View.Own.Contains(moving) &&
            session.View.Own.Single(p=>p.Id==ids[2]).Assignment is FireOrder &&
            session.StopBarrage()=="Feuer eingestellt   ·   1 Stellung","Teilstopp lässt Fahrt und fremde Auswahl unangetastet");

        var game=Course();
        var group=Group(game,3);
        game.Order(SideA,group,OrderKind.Barrage,point:Focus);
        Shots(game,15);
        game.Order(SideA,group,OrderKind.FireLine,point:Focus,end:new(24,7));
        Require(Shots(game,26).Single().LastAttack==41,"Zielwechsel hat Staffelung zurückgesetzt");
        Require(game.StopBarrage(SideA,new HashSet<int>{group[2]})=="Feuer eingestellt   ·   1 Stellung",
            "Teilstopp zählt nur markierte Feueraufträge");
        Require(Shots(game,80).Single().LastAttack==121,"Vorzeitige Freigabe nach Teilstopp");
        Require(Shots(game,60).Single().LastAttack==181,"Lücke nach Teilstopp");
        Require(game.StopBarrage(SideA)=="Feuer eingestellt   ·   2 Stellungen" &&
            game.StopBarrage(SideA)=="Kein Feuerauftrag aktiv","Rückmeldung zum Artilleriestopp");
        Require(Shots(game,130).Count==0,"Feuer nach Stopp");

        var lost=Course();
        var posts=Group(lost,3);
        lost.Order(SideA,posts,OrderKind.Barrage,point:Focus);
        lost.Advance();
        Require(lost.Dismantle(SideA,posts[1])==null && Shots(lost,60).Single().LastAttack==61,
            "Gruppe nach Rückbau");
        var split=Course();
        posts=Group(split,3);
        split.Order(SideA,posts,OrderKind.Barrage,point:Focus);
        split.Advance();
        split.Order(SideA,[posts[2]],OrderKind.Barrage,point:new(22,9));
        Require(Shots(split,1).Single().Id==posts[2],"Wartezeit eines alten Auftrags übernommen");

        var sides=Course();
        int[] other=[Place(sides,new(30,8),side:SideB),Place(sides,new(30,11),side:SideB)];
        sides.Order(SideA,Group(sides,3),OrderKind.FireLine,point:new(16,6),end:new(16,10));
        sides.Order(SideB,other,OrderKind.FireLine,point:new(14,12),end:new(14,16));
        sides.Advance();
        sides.StopBarrage(SideA);
        Require(Shots(sides,60).Count==0 && sides.Observe(SideB).Own.Where(p=>other.Contains(p.Id))
            .Select(p=>p.LastAttack).Order().SequenceEqual([1,61]),"Stopp auf der falschen Seite");
    }

    private static void Lines()
    {
        var begin=new Cell(11,14);
        var end=new Cell(17,2);
        var cells=Battle.FireLine(begin,end);
        Require(cells.Length==13 && cells[0]==begin && cells[^1]==end &&
            Battle.FireLine(end,begin).SequenceEqual(cells.Reverse()),"Diagonale oder Gegenrichtung");
        var partial=Course();
        int light=Place(partial,new(8,9),Kind.Light), far=Place(partial,new(2,6),Kind.Light);
        Piece Get(int id)=>partial.Observe(SideA).Own.Single(p=>p.Id==id);
        partial.Order(SideA,[light,far],OrderKind.Hold);
        partial.Order(SideA,[light,far],OrderKind.FireLine,point:new(8,9),end:Focus);
        var active=Get(light);
        Require(Get(far).Assignment?.Kind==OrderKind.Hold && active.Assignment is FireOrder order &&
            order.Section[0]==new Cell(12,9) && order.Section[^1]==new Cell(8+active.Stats.Range,9),
            "Teilreichweite oder unbeteiligter Auftrag");
        foreach (Cell invalid in new Cell[]{new(-1,9),new(8,9),new(9,9)})
        {
            partial.Order(SideA,[light],OrderKind.FireLine,point:new(8,9),end:invalid);
            Require(Get(light)==active,"Ungültiger Gegenbefehl");
        }
        var game=Course();
        int id=Place(game,new(1,10));
        game.Order(SideA,[id],OrderKind.FireLine,point:new(33,0),end:new(34,0));
        var single=Shots(game,121);
        Require(single.Count==2 && single.All(p=>p.LastAim==new Cell(33,0)),"Geschütztes HQ oder einzelnes Feld");

        var village=Course();
        var house=new Cell(21,14);
        int squad=Place(village,new(21,13),Kind.Infantry);
        int post=Place(village,new(1,14));
        village.Command(SideA,[squad],house,occupy:true);
        village.Advance();
        Require(village.Observe(SideA).FriendlyHouse(house),"Hausbesetzung");
        village.Order(SideA,[post],OrderKind.FireLine,point:new(20,14),end:new(22,14));
        village.Order(SideA,[post],OrderKind.Barrage,point:house);
        Require(village.Observe(SideA).Own.Single(p=>p.Id==post).Assignment is FireOrder fire &&
            fire.Section.SequenceEqual([new Cell(20,14),new Cell(22,14)]),"Eigene Besatzung bei Zielwahl übergangen");

        Cell?[] Draw(int seed)
        {
            var battle=Course(seed);
            int gun=Place(battle,new(17,9),Kind.Field);
            battle.Order(SideA,[gun],OrderKind.FireLine,point:new(21,8),end:new(21,11));
            return Shots(battle,160).Select(p=>p.LastAim).ToArray();
        }
        var path=Draw(1916);
        Require(path.Length==16 && path.Distinct().Count()==4 && path.SequenceEqual(Draw(1916)) &&
            !path.SequenceEqual(Draw(1917)) && path.Zip(path.Skip(1)).All(pair=>pair.First!=pair.Second),
            "Zufall, Wiederholung oder Reproduzierbarkeit");
    }

    private static void Flight()
    {
        var game=Course();
        int post=Place(game,new(1,9));
        Place(game,new(25,11),Kind.Barracks,SideB);
        game.Command(SideA,[post],Focus);
        game.Advance();
        var launch=game.Observe(SideA);
        var first=launch.Shots(0).Single();
        Require(launch.FiringGuns().Single()==new Cell(1,9) && !game.Observe(SideB).FiringGuns().Any(),
            "Abschuss nur bei der eigenen Stellung hören");
        Require(first.Position.X==1 && first.Direction.Y>0 && !game.Observe(SideB).Shots(0).Any(),
            "Start oder Sichtschutz");
        game.Paused=true;
        game.Advance();
        Require(game.Observe(SideA).Shots(0).Single()==first,"Flug während Pause");
        game.Paused=false;
        Require(game.StopBarrage(SideA)=="Feuer eingestellt   ·   1 Stellung","Einzahl beim Artilleriestopp");
        game.Dismantle(SideA,post);
        Shots(game,Battle.WarningTicks-1);
        var before=game.Observe(SideA);
        var other=game.Observe(SideB);
        var final=before.Shots(1).Single();
        Require(final.Direction.Y<0 && other.Shots(1).Single()==final,"Sicht vor Einschlag");
        game.Advance();
        var after=game.Observe(SideA);
        var defender=game.Observe(SideB);
        var impact=defender.Explosions.Single();
        Require(!after.Shots(0).Any() && impact.At.X==final.Position.X &&
            impact.At.Y==final.Position.Z,"Flugbahn muss am tatsächlichen Einschlag enden");
        Require(!after.Visible(impact.At) && after.Explosions.Count==0 && after.Impacts.Length==0 &&
            after.BlastSounds(before).Single()==impact.At,"Eigener Einschlag hörbar ohne Sicht oder Treffermeldung");
        Require(defender.BlastSounds(other).Single()==impact.At,"Sichtbarer Einschlag einmal hörbar");
        game.Advance();
        Require(!game.Observe(SideA).BlastSounds(after).Any(),"Kein nachträglicher Einschlag");

        var observed=Course();
        int gun=Place(observed,new(1,9));
        Place(observed,new(25,11),Kind.Barracks);
        observed.Command(SideA,[gun],Focus);
        Shots(observed,Battle.WarningTicks);
        var friendly=observed.Observe(SideA);
        var enemy=observed.Observe(SideB);
        observed.Advance();
        var visible=observed.Observe(SideA);
        Require(visible.BlastSounds(friendly).Single()==visible.Explosions.Single().At,
            "Kein doppelter Ton bei eigenem sichtbarem Einschlag");
        Require(!observed.Observe(SideB).BlastSounds(enemy).Any(),"Verdeckter gegnerischer Einschlag bleibt stumm");
    }
}
