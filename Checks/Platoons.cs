using Redoubt;

internal static partial class PlatoonChecks
{
    private const Side Blue = Side.Blue, Gold = Side.Gold;
    private static void Require(bool ok,string detail)
    {
        if (!ok) throw new Exception("Zug · "+detail);
    }

    private static Battle Field(int height=17,int seed=1916,Action<char[][]>? terrain=null)
    {
        var rows = Enumerable.Repeat(new string('.',32),height).Select(s=>s.ToCharArray()).ToArray();
        rows[0][0]='H'; rows[0][31]='Q';
        rows[1][11]='*'; rows[1][18]='*';
        for (int i=1;i<=3;i++)
        {
            rows[i][0]='A';
            rows[i][31]='D';
        }
        terrain?.Invoke(rows);
        var game = new Battle(new Scenario("Test","1916","Test","B","G",rows.Select(r=>new string(r)).ToArray()),seed);
        foreach (var side in new[]{Blue,Gold}) game.SetAutonomy(side,Autonomy.Manual);
        return game;
    }

    private static int Add(Battle game,Kind kind,Cell site,Side side=Blue,int? hp=null)
    {
        game.Add(side,kind,site,0,hp);
        return game.Observe(side).Own.Max(p=>p.Id);
    }

    private static void Step(Battle game,int count)
    {
        for (int i=0;i<count;i++) game.Advance();
    }

    internal static void Run()
    {
        Templates();
        SuccessionChecks();
        DirectTraining();
        Defence();
        CoveredHits();
        Training();
        Membership();
        Numbers();
        Scenarios();
        Reunion();
        Maneuvers();
        foreach (var side in new[]{Blue,Gold})
        {
            MixedOrders(side);
            LocalRepair(side);
            RetreatPriority(side);
            Withdrawal(side);
            AllFoot(side);
            AidOnRetreat(side);
            ReturnToLine(side);
            TemporaryCover(side);
        }
        Casualties();
        Transfers();
        LastSurvivor();
        Planning();
        Medicine();
        Contacts();
        Blast();
        Console.WriteLine("Züge, Wiederanschluss, Ersatz und Versorgung bestanden.");
    }

    private static void Training()
    {
        foreach (var map in Somme.Maps.Concat(Somme.TrenchMaps))
        foreach (var side in new[]{Blue,Gold})
        {
            var game = map.Create();
            BattleView View() => game.Observe(side);
            var site = map.Board.Cells().First(c=>Battle.PlacementError(View(),Kind.Barracks,c)==null &&
                Board.Cardinal(c).All(map.Board.Open));
            int school = Add(game,Kind.Barracks,site,side);
            int supply = View().Supply;
            Require(game.Build(side,Kind.Officer,site)==null && game.Train(side,school,Kind.Medic,5)==null &&
                game.Train(side,school,Kind.Officer,10)==null && View().Supply==supply-100,"Spezialisten bestellen");
            Require(game.CancelTraining(side,school,2,true) && View().Training[school].Count==6,"Storno");
            Step(game,8*Battle.TicksPerSecond);
            var officer = View().Own.Single(p=>p.Kind==Kind.Officer);
            Require(officer.Health==85 && officer.Grade is >=0 and <=2 && View().Supply==supply-100-70+8*Battle.BaseIncome,
                "Ausbildung oder Kosten");
            Step(game,6*Battle.TicksPerSecond);
            Require(View().Own.Any(p=>p.Kind==Kind.Medic && p.Health==80 && p.Stats.Power==0),"Sanitäter fehlt");
            Require(officer.Name==View().Own.Single(p=>p.Id==officer.Id).Name,"Wechselnder Dienstgrad");
            var medic = View().Own.First(p=>p.Kind==Kind.Medic);
            game.Order(side,[medic.Id],OrderKind.Capture,0);
            Require(View().Own.Single(p=>p.Id==medic.Id).Assignment==null,"Sanitäter erobert");
        }
        var grades = Enumerable.Range(1,80).Select(seed=>
        {
            var g = Field(seed:seed);
            int id = Add(g,Kind.Officer,new(4,4));
            return g.Observe(Blue).Own.Single(p=>p.Id==id).Grade;
        });
        Require(grades.Distinct().Count()==3,"Rangvarianten");
    }

    private static void Membership()
    {
        var g = Field();
        var officer = Add(g,Kind.Officer,new(6,8));
        var ids = Enumerable.Range(0,12).Select(i=>Add(g,i==11 ? Kind.Pioneer : Kind.Infantry,
            new(3+2*(i%6),6+4*(i/6)))).ToArray();
        var extra = Add(g,Kind.Officer,new(2,7));
        BattleView View()=>g.Observe(Blue);
        var before = View();
        Require(g.Enlist(Blue,[officer,..ids])==null && View().Members(1).Count()==13 &&
            before.Platoons.Length==0 && before.Own.All(p=>p.PlatoonNumber==null),"12 + 1 oder alte Ansicht");
        Require(g.Enlist(Blue,[officer,1])!=null && g.Enlist(Blue,[extra,ids[0]])!=null &&
            View().Platoons.Length==1 && View().Members(1).Count()==13,"Überbelegung oder Doppelmitglied");
        g.Order(Blue,[ids[0]],OrderKind.Hold);
        g.Command(Blue,[ids[1]],null);
        g.SetAutonomy(Blue,Autonomy.Independent);
        Require(g.DirectPlatoon(Blue,1,Mission.Position,new(21,8))==null,"Position");
        var job = View().Platoons[0].Order;
        Require(g.DirectPlatoon(Blue,1,Mission.Patrol,new(12,9),new(12,9))!=null &&
            View().Platoons[0].Order==job,"Ungültige Patrouille ersetzt Befehl");
        for (int step=0;step<110;step++)
        {
            g.Advance();
            var members = View().Members(1).ToArray();
            Require(members.Length==13 && TrafficChecks.SeparateStops(members,g.Tick) && members.All(p=>p.Duty==null),
                "Stapel oder Eingriff von Stufe 4");
            Require(members.Where(p=>p.Id==ids[0] || p.Id==ids[1]).All(p=>p.CanRelease &&
                p.Cell==before.Own.Single(o=>o.Id==p.Id).Cell),"V oder S überschrieben");
        }
        Require(View().Own.Single(p=>p.Id==officer).Cell==new Cell(21,8),"Offizier kommt nicht an");
        g.Release(Blue,ids);
        Step(g,150);
        var end = View().Members(1).ToArray();
        Require(end.All(p=>p.Cell.Within(new(21,8),6)),"Verbindung nach J");
        Require(end.All(p=>end.Count(o=>o.Cell.Within(p.Cell,1))==1),"Abstand auf freier Fläche");
        Require(g.Detach(Blue,1,[ids[0]])==null && View().Platoons[0].Strength.Length==11 &&
            g.Enlist(Blue,[extra,ids[0]])==null && g.Disband(Blue,1)==null &&
            View().Members(2).Count()==2,"Herauslösen oder Auflösen");
    }

    private static void Numbers()
    {
        var game=Field(28);
        foreach (var side in new[]{Gold,Blue})
        {
            int y=side==Blue ? 6 : 21;
            int school=Add(game,Kind.Barracks,new(2,y),side);
            int[] officers=Enumerable.Range(0,11).Select(i=>Add(game,Kind.Officer,new(4+2*i,y),side)).ToArray();
            int[] units=Enumerable.Range(0,11).Select(i=>Add(game,Kind.Infantry,new(4+2*i,y+1),side)).ToArray();
            BattleView View()=>game.Observe(side);
            Require(game.TrainForOfficer(side,officers[0],Kind.Pioneer,2)==null,"Erster Zug durch Ausbildung");
            for (int i=1;i<10;i++)
                Require(game.Enlist(side,[officers[i],units[i]])==null,"Zug bilden");
            var before=View();
            Require(before.Platoons.Select(g=>g.Number).SequenceEqual(Enumerable.Range(1,10)) &&
                game.Enlist(side,[officers[10],units[10]])!=null &&
                game.TrainForOfficer(side,officers[10],Kind.Infantry)!=null &&
                View().Own.SequenceEqual(before.Own) && View().Training[school]==before.Training[school] &&
                View().Supply==before.Supply && View().PlacesFor(null,Kind.Infantry)==0,"Elfter Zug");
            Require(game.Enlist(side,[officers[9],units[0]])==null &&
                game.TrainForOfficer(side,officers[9],Kind.Medic)==null,"Bestehenden zehnten Zug erweitern");
        }
        var old=game.Observe(Blue);
        int barracks=old.Training.Keys.Single();
        int leader=old.Own.Last(p=>p.Kind==Kind.Officer).Id;
        int recruit=old.Own.Last(p=>p.Kind==Kind.Infantry).Id;
        Require(game.Disband(Blue,1)==null && game.Enlist(Blue,[leader,recruit])==null,"Nummer erneut vergeben");
        var current=game.Observe(Blue);
        Require(current.Platoons[0].Leader==leader && current.Platoons[9]==old.Platoons[9] &&
            current.Training[barracks].ReadyAt==old.Training[barracks].ReadyAt &&
            current.Training[barracks].Batches[0]==new Batch(Kind.Pioneer,2) &&
            current.Pending(10,Kind.Medic)==1 && old.Pending(1,Kind.Pioneer)==2 &&
            game.Observe(Gold).Pending(1,Kind.Pioneer)==2,"Fremde Bestellungen bei Wiedervergabe");
        Require(game.CancelTraining(Blue,barracks,0,false),"Alte Bestellung kürzen");
        Step(game,Kind.Pioneer.Info().BuildTicks);
        Require(game.Observe(Blue).Own.Single(p=>p.Kind==Kind.Pioneer).PlatoonNumber==null &&
            game.Observe(Gold).Own.Single(p=>p.Kind==Kind.Pioneer).PlatoonNumber==1 &&
            game.Observe(Blue).Platoons[0].Strength.SequenceEqual([Kind.Infantry]),"Lieferung nach Auflösung");

        game=Field();
        int first=Add(game,Kind.Officer,new(8,8),hp:1);
        Add(game,Kind.Barracks,new(2,8));
        Add(game,Kind.Nest,new(8,9),Gold);
        Require(game.TrainForOfficer(Blue,first,Kind.Pioneer)==null,"Ausbildung vor Verlust");
        game.Advance();
        int next=Add(game,Kind.Officer,new(17,8));
        Require(game.TrainForOfficer(Blue,next,Kind.Medic,12)==null &&
            game.Observe(Blue).Pending(1,Kind.Pioneer)==0 && game.Observe(Blue).Pending(1,Kind.Medic)==12,
            "Neue Nummer nach Verlust des letzten Mitglieds");
    }

    private static void Scenarios()
    {
        var cases = from map in Somme.Maps.Concat(Somme.TrenchMaps)
                    from side in Enum.GetValues<Side>()
                    from level in Enum.GetValues<Autonomy>()
                    select (map,side,level);
        Parallel.ForEach(cases, test =>
        {
            var (map,side,level) = test;
            var game = map.Drill(side);
            game.SetAutonomy(side,level);
            BattleView View()=>game.Observe(side);
            var start = View();
            var places = start.Board.Cells().Where(c=>start.Board.Open(c) && !start.Board.Trenches.Contains(c) &&
                !start.Own.Any(p=>p.Occupies(c))).OrderBy(c=>c.Distance(map.Base(side))).Take(10).ToArray();
            int id = Add(game,Kind.Officer,places[0],side);
            for (int i=1;i<places.Length;i++)
                Add(game,i switch {1=>Kind.Pioneer,2=>Kind.Medic,_=>Kind.Infantry},places[i],side);
            var ids = View().Own.Where(p=>p.Kind.GroundTroop()).Select(p=>p.Id).ToArray();
            string context = $"{map.Name} {map.TrenchVictory} {side} {level}";
            Require(ids.Length==13 && game.Enlist(side,ids)==null,context);
            game.Order(side,[id],OrderKind.Capture,0);
            for (int i=0;i<350;i++)
            {
                game.Advance();
                var troops = View().Members(1).ToArray();
                if (troops.Length!=13 || !TrafficChecks.SeparateStops(troops,game.Tick))
                    throw new Exception($"Zug · Stapel {context} · Schritt {game.Tick}");
            }
            var end = View();
            string info = string.Join(" ",end.Members(1).Select(p=>$"{p.Kind}{p.Cell}>{p.Station}{(p.Waiting?"!":"")}"));
            Require(end.Control[0]==side,$"Einnahme {context} {map.Zones[0].Cell} {info}");
            Require(end.Members(1).All(p=>p.Cell.Within(end.Own.Single(o=>o.Id==id).Cell,Platoon.Radius)),
                $"Abstand {context} {info}");
        });
    }

    private static void Reunion()
    {
        // Identical orders until the first contact enters the player's view.
        Battle Hidden(bool danger)
        {
            var game = Field();
            int leader = Add(game,Kind.Officer,new(25,8));
            int member = Add(game,Kind.Infantry,new(3,8));
            if (danger) Add(game,Kind.Nest,new(14,8),Gold);
            game.Enlist(Blue,[leader,member]);
            Step(game,3);
            return game;
        }
        var plain = Hidden(false).Observe(Blue);
        var hidden = Hidden(true).Observe(Blue);
        Require(plain.Contacts.SequenceEqual(hidden.Contacts) && plain.Members(1).SequenceEqual(hidden.Members(1)),
            "Verdeckter Kontakt beeinflusst den Anschluss");
        foreach (var kind in new[]{Kind.Nest,Kind.Infantry})
        foreach (int height in new[]{7,19})
        {
            var g = Field(height);
            int y = height/2;
            int officer = Add(g,Kind.Officer,new(24,y));
            int id = Add(g,Kind.Infantry,new(4,y));
            int post = Add(g,kind,new(13,y),Gold);
            Add(g,Kind.Balloon,new(8,y+1));
            g.Enlist(Blue,[officer,id]);
            Piece Member()=>g.Observe(Blue).Own.Single(p=>p.Id==id);
            for (int i=0;i<100;i++)
            {
                g.Advance();
                Require(!kind.Info().Reaches(new(13,y),Member().Cell),"Unsicherer Rückweg");
            }
            if (height==7)
            {
                Require(Member().Waiting && Member().Cell==new Cell(4,y),"Wartet nicht");
                if (kind==Kind.Nest) g.Dismantle(Gold,post);
                else g.Order(Gold,[post],OrderKind.Retreat);
                g.DirectPlatoon(Blue,1,Mission.Position,new(22,y+1));
                Step(g,115);
            }
            Require(!Member().Joining && Member().Cell.Within(g.Observe(Blue).Own.Single(p=>p.Id==officer).Cell,6),
                $"Kein Anschluss {kind} {height} {Member().Cell}");
            Require(g.Observe(Gold).Contacts.All(p=>p.PlatoonNumber==null && p.Station==null &&
                !p.Joining && !p.Waiting),"Private Aufträge sichtbar");
        }
    }

    private static void Maneuvers()
    {
        var game = Field();
        int officer = Add(game,Kind.Officer,new(8,7));
        int soldier = Add(game,Kind.Infantry,new(8,10));
        int medic = Add(game,Kind.Medic,new(6,7));
        int[] team = [officer,soldier,medic];
        game.Enlist(Blue,team);
        BattleView View()=>game.Observe(Blue);
        Cell start = new(8,7), end = new(18,7);
        game.Order(Blue,team,OrderKind.Patrol,point:start,end:end);
        var reached = new List<Cell>();
        for (int i=0;i<150;i++)
        {
            game.Advance();
            var pos = View().Own.Single(p=>p.Id==officer).Cell;
            if ((pos==end || pos==start) && reached.LastOrDefault()!=pos) reached.Add(pos);
        }
        Require(reached.Contains(start) && reached.Contains(end) && reached.Count>=3,"Patrouille kehrt nicht um");
        game.Order(Blue,[officer],OrderKind.Retreat);
        Step(game,175);
        Require(View().Members(1).All(p=>p.Automatic?.AfterRetreat==true),"Rückzugsposten");
        Require(game.Release(Blue,team)==3,"Rückzug freigeben");
        game.Advance();
        Require(View().Platoons.Single().Order==null,"Alter Auftrag nach Rückzug");
        game.DirectPlatoon(Blue,1,Mission.Position,new(12,9));
        game.Command(Blue,[soldier],new(3,14));
        Step(game,150);
        Require(View().Members(1).All(p=>p.Cell.Within(new(12,9),Platoon.Radius)),"Ende eines Einzelauftrags");
    }

    private static void Casualties()
    {
        var holding = Field();
        var area = holding.Map.Zones[0].Cell;
        int guard = Add(holding,Kind.Infantry,area);
        int leader = Add(holding,Kind.Officer,new(11,4),hp:1);
        holding.Enlist(Blue,[leader,guard]);
        holding.DirectPlatoon(Blue,1,Mission.Capture,zone:0);
        Add(holding,Kind.Nest,new(11,5),Gold);
        holding.Advance();
        Require(holding.Observe(Blue).Platoons.Single().Leader==null && holding.Observe(Blue).Control[0]==Blue,
            "Einnahme im Verlustschritt");

        var g = Field();
        int officer = Add(g,Kind.Officer,new(9,8),hp:1);
        int soldier = Add(g,Kind.Infantry,new(10,8),hp:1);
        int second = Add(g,Kind.Pioneer,new(10,10));
        int school = Add(g,Kind.Barracks,new(3,8));
        g.Enlist(Blue,[officer,soldier,second]);
        g.DirectPlatoon(Blue,1,Mission.Defend,new(9,8));
        int enemy = Add(g,Kind.Nest,new(8,8),Gold);
        g.Advance();
        Require(g.Observe(Blue).Platoons.Single().Leader==null,"Führung nach Verlust");
        Step(g,4);
        g.Dismantle(Gold,enemy);
        var v = g.Observe(Blue);
        Require(v.Members(1).Count()==1 && v.Missing(v.Platoons[0]).Single().Kind==Kind.Infantry,"Soll nach Verlust");
        Require(g.Reinforce(Blue,1,true)==null && g.Reinforce(Blue,1,true)!=null,"Ersatz doppelt");
        Require(g.CancelTraining(Blue,school,0,true) && g.Reinforce(Blue,1,true)==null,"Ersatzstorno");
        Require(g.Reinforce(Blue,1,false)==null && g.Reinforce(Blue,1,false)!=null,"Verstärkung doppelt");
        Step(g,120);
        var after = g.Observe(Blue);
        Require(after.Platoons.Single() is {Leader:not null,Order.Task:Mission.Defend} &&
            after.Members(1).Count()==3,"Ersatz übernimmt Auftrag");
    }

    private static void Transfers()
    {
        var session = new Session(()=>Field(),Blue,Difficulty.Normal);
        var game = session.Match;
        foreach (var side in new[]{Blue,Gold})
        {
            int x = side==Blue ? 6 : 25;
            int id = Add(game,Kind.Officer,new(x,8),side,1);
            var team = Enumerable.Range(0,10).Select(i=>Add(game,Kind.Infantry,
                new(x-4+2*(i%5),5+6*(i/5)),side)).ToArray();
            Require(game.Enlist(side,[id,..team])==null && game.Observe(side).Members(1).Count()==11,
                "Zugnummern beider Seiten");
        }
        var leader = session.View.Platoons.Single().Leader!.Value;
        session.Select([leader],false);
        session.Command(new(15,9));
        game.Paused = true;
        Require(game.Disband(Blue,1)!=null && game.DirectPlatoon(Blue,1,Mission.Defend,new(6,8))!=null,"Pause");
        game.Paused = false;
        int enemy = Add(game,Kind.Nest,new(5,8),Gold);
        int school = Add(game,Kind.Barracks,new(1,8));
        game.Advance();
        game.Dismantle(Gold,enemy);
        var before = session.View;
        Require(before.Platoons.Single() is {Leader:null,Order.Task:Mission.Position} &&
            before.Members(1).Count()==10 && before.Members(1).All(p=>!p.Joining && p.Station==null),
            "Führungsverlust auf dem Marsch");
        int direct = before.Members(1).First().Id;
        game.Order(Blue,[direct],OrderKind.Hold);
        game.SetAutonomy(Blue,Autonomy.Independent);
        Require(game.Reinforce(Blue,1,true)==null,"Bestellung");
        game.Dismantle(Blue,school);
        Require(session.View.Pending(1,Kind.Officer)==0,"Verlorene Kaserne");
        int next = Add(game,Kind.Officer,new(15,12));
        Require(game.ReplaceOfficer(Blue,1,next)==null && game.Reinforce(Blue,1,true)!=null,"Freier Ersatz");
        game.Advance();
        Require(session.View.Platoons.Single() is {Leader:null,Replacement:not null},"Übernahme aus der Ferne");
        Step(game,70);
        Require(session.View.Platoons.Single().Leader==next && session.View.Members(1).Single(p=>p.Id==direct).CanRelease &&
            session.View.Members(1).All(p=>p.Duty==null),"Übernahme nach Ankunft oder Einzelbefehl");
        session.Restart();
        Require(session.View.Platoons.Length==0 && session.Selection.Count==0,"Zug überlebt Neustart");

        game = Field();
        int officer = Add(game,Kind.Officer,new(12,9),hp:1);
        int soldier = Add(game,Kind.Infantry,new(10,9));
        int post = Add(game,Kind.Barracks,new(2,7));
        game.Enlist(Blue,[officer,soldier]);
        int rival = Add(game,Kind.Nest,new(13,9),Gold);
        game.Advance();
        game.Dismantle(Gold,rival);
        var doors = Board.Cardinal(new(2,7)).Select(c=>Add(game,Kind.Sandbags,c)).ToArray();
        Require(game.Reinforce(Blue,1,true)==null,"Bestellung bei blockiertem Ausgang");
        Step(game,Kind.Officer.Info().BuildTicks+1);
        Require(game.Observe(Blue).Training[post].Count==1 && game.Disband(Blue,1)==null,"Warten am Ausgang");
        game.Dismantle(Blue,doors[0]);
        Step(game,2);
        Require(game.Observe(Blue).Own.Single(p=>p.Kind==Kind.Officer).PlatoonNumber==null,"Verwaister Auftrag");
    }

    private static void LastSurvivor()
    {
        foreach (var side in new[]{Blue,Gold})
        {
            var game=Field();
            int leader=Add(game,Kind.Officer,new(9,8),side,1);
            int soldier=Add(game,Kind.Infantry,new(10,8),side,1);
            int replacement=Add(game,Kind.Officer,new(21,8),side);
            Add(game,Kind.Barracks,new(19,5),side);
            Require(game.Enlist(side,[leader,soldier])==null &&
                game.DirectPlatoon(side,1,Mission.Defend,new(9,8))==null,"Verteidigung vor Führungswechsel");
            int enemy=Add(game,Kind.Nest,new(8,8),side.Other());
            game.Advance();
            Require(game.ReplaceOfficer(side,1,replacement)==null,"Ersatz auf dem Weg zum letzten Trupp");
            Step(game,4);
            game.Dismantle(side.Other(),enemy);
            var view=game.Observe(side);
            Require(view.Members(1).Single().Id==replacement,"Nur der Ersatzoffizier überlebt");
            Require(view.Platoons.Single() is {Leader:var id,Replacement:null,Order.Task:Mission.Defend} &&
                id==replacement && game.TrainForOfficer(side,replacement,Kind.Infantry)==null &&
                game.Observe(side).Platoons.Single().Strength.Length==1,
                "Letzter Überlebender kann den Zug wieder aufstellen");
        }
    }

    private static void Planning()
    {
        foreach (var map in Somme.Maps.Concat(Somme.TrenchMaps))
        foreach (var side in new[]{Blue,Gold})
        foreach (var level in Enum.GetValues<Difficulty>())
        foreach (int seed in new[]{1916,1917})
        {
            var game = new Battle(map,seed);
            var v = game.Observe(side);
            var recruit = v.Own.First(p=>p.Kind==Kind.Infantry);
            var open = v.Board.Cells().Where(c=>v.Board.Open(c) && !v.Own.Any(p=>p.Occupies(c)))
                .OrderBy(c=>c.Distance(recruit.Cell)).Take(2).ToArray();
            Add(game,Kind.Officer,open[0],side);
            Add(game,Kind.Medic,open[1],side);
            for (int i=0;i<64 && !game.Observe(side).Members(1).Any(p=>p.Kind==Kind.Medic);i++)
            {
                BattlePlanner.Play(game,side,level);
                game.Advance();
            }
            var view = game.Observe(side);
            Require(view.Platoons.Single().Order?.Task==Mission.Capture &&
                view.Members(1).Any(p=>p.Kind==Kind.Medic) &&
                !BattlePlanner.Orders(view,level).Any(a=>view.Members(1).Any(p=>p.Id==a.Id)),
                $"Gegnerplanung {map.Name} {map.TrenchVictory} {side} {level} {seed} {view.Platoons.Single().Order} " +
                string.Join(",",view.Members(1).Select(p=>$"{p.Kind}{p.Id}"))+" / "+
                string.Join(",",BattlePlanner.Orders(view,level).Select(a=>a.Id)));
            var secret = game.Observe(side.Other()).Own.First(p=>p.Kind==Kind.Infantry);
            game.Order(side.Other(),[secret.Id],OrderKind.Hold);
            var after = game.Observe(side);
            Require(BattlePlanner.Orders(view,level).SequenceEqual(BattlePlanner.Orders(after,level)) &&
                BattlePlanner.Purchase(view,level)==BattlePlanner.Purchase(after,level),"Verdeckter Befehl");
        }
    }

    private static void Contacts()
    {
        bool changed = false;
        foreach (var side in new[]{Blue,Gold})
        for (int seed=1916;seed<1932;seed++)
        {
            var map = Somme.TrenchMaps.First();
            var game = new Battle(map,seed);
            game.SetAutonomy(side,Autonomy.Manual);
            game.SetAutonomy(side.Other(),Autonomy.Manual);
            var site = map.Zones[1].Cell;
            int medic = Add(game,Kind.Medic,site,side);
            Piece Unit()=>game.Observe(side).Own.Single(p=>p.Id==medic);
            int balloon = Add(game,Kind.Balloon,site with { X=site.X+3 },side.Other());
            game.Advance();
            bool first = game.Ignored(Unit());
            game.Dismantle(side.Other(),balloon);
            game.Advance();
            Require(!game.Ignored(Unit()),"Sichtkontakt endet nicht");
            var adjacent = map.Zones[1].Sites().First(c=>c.Within(site,1) && c!=site);
            int rival = Add(game,Kind.Officer,adjacent,side.Other());
            game.Advance();
            bool ignored = game.Ignored(Unit());
            changed |= ignored!=first;
            Require((Unit().Health==Unit().Stats.Health)==ignored,"Direkte Zielwahl");
            Require(game.Observe(side).Captures[1].Claimant==side.Other(),"Sanitäter blockiert die Einnahme");
            Require(game.Observe(side.Other()).Own.Single(p=>p.Id==rival).Health==Kind.Officer.Info().Health,
                "Sanitäter greift an");
        }
        Require(changed,"Neuer Kontakt ohne neue Entscheidung");
    }

    private static void Blast()
    {
        foreach (var side in new[]{Blue,Gold})
        {
            var game = Field();
            int medic = Add(game,Kind.Medic,new(14,7),side);
            int soldier = Add(game,Kind.Infantry,new(14,9),side);
            int post = Add(game,Kind.Field,new(8,8));
            game.Command(Blue,[post],new(14,8));
            Step(game,Battle.WarningTicks+1);
            int Loss(int id)
            {
                var unit = game.Observe(side).Own.Single(p=>p.Id==id);
                return unit.Stats.Health-unit.Health;
            }
            Require(Loss(medic)>0 && Loss(medic)==Loss(soldier),"Flächenschaden");
        }
    }

    private static void Medicine()
    {
        var g = Field();
        int a = Add(g,Kind.Infantry,new(10,6),hp:60);
        int b = Add(g,Kind.Infantry,new(10,8),hp:110);
        int first = Add(g,Kind.Medic,new(10,7));
        Add(g,Kind.Medic,new(9,6));
        Add(g,Kind.Medic,new(9,8));
        Piece Get(int id)=>g.Observe(Blue).Own.Single(p=>p.Id==id);
        Step(g,4);
        Require(Get(a).Health==66 && Get(b).Health==116,"Heilrate oder Doppelbehandlung");
        g.Command(Blue,[first],null);
        Step(g,12);
        Require(Get(first).Treating==null,"Halt ignoriert");
        int remote = Add(g,Kind.Officer,new(21,7),hp:10);
        g.SetAutonomy(Blue,Autonomy.Support,g.Observe(Blue).Own.Where(p=>p.Kind==Kind.Medic).Select(p=>p.Id));
        Step(g,65);
        Require(Get(a).Health==140 && Get(b).Health==140 && Get(remote).Health==10,$"Grenzen der Versorgung {Get(a).Health} {Get(b).Health} {Get(remote).Health}");
        var session=new Session(()=>g,Blue,Difficulty.Normal);
        session.Select([first],false);
        Require(session.View.PlanCommand(session.Selection,Get(remote).Cell).Action==TargetAction.Treat,
            "Sanitäter erkennt den Verwundeten");
        session.Select([first,a],false);
        var before=session.View.Own;
        Require(session.Assist(Kind.Medic,Get(a).Cell)!=null && session.View.Own.SequenceEqual(before),
            "Gesunder Trupp löst keinen Marsch aus");
        Require(session.Assist(Kind.Medic,Get(remote).Cell)==null && Get(first).PatientOrder==remote &&
            session.Selection.SetEquals([first,a]) && before.Contains(Get(a)),"Versorgung mit gemischter Auswahl");
        Require(g.Command(Blue,[first],Get(remote).Cell)==null,"Direkte Versorgung");
        Step(g,100);
        Require(Get(remote).Health==85 && Get(first).PatientOrder==null,"Direktes Ziel nicht geheilt");
        var local = Field();
        var home = new Cell(8,9);
        int helper = Add(local,Kind.Medic,home);
        int moving = Add(local,Kind.Infantry,new(12,9),hp:40);
        local.SetAutonomy(Blue,Autonomy.Support,[helper]);
        local.Advance();
        Require(local.Observe(Blue).Own.Single(p=>p.Id==helper).Treating==moving,"Lokale Suche");
        local.Command(Blue,[moving],new(25,9));
        for (int i=0;i<60;i++)
        {
            local.Advance();
            Require(local.Observe(Blue).Own.Single(p=>p.Id==helper).Cell.Within(home,Battle.AidRadius),
                "Sanitäter folgt dem Patienten über die Karte");
        }
        Require(local.Observe(Blue).Own.Single(p=>p.Id==helper).Cell==home,"Keine Rückkehr");
        int casualty = Add(local,Kind.Pioneer,new(10,9),hp:1);
        local.Command(Blue,[helper],new(10,9));
        Add(local,Kind.Nest,new(13,9),Gold);
        local.Advance();
        Require(local.Observe(Blue).Own.All(p=>p.Id!=casualty && p.PatientOrder==null && p.Treating==null),
            "Patient nach Tod noch belegt");
        foreach (var map in Somme.Maps.Concat(Somme.TrenchMaps))
        foreach (var side in new[]{Blue,Gold})
        {
            var site = map.Zones[0].Cell;
            var seen = new HashSet<bool>();
            for (int seed=0;seed<12;seed++)
            {
                var game = new Battle(map,seed);
                game.SetAutonomy(side,Autonomy.Manual);
                int medic = Add(game,Kind.Medic,site,side);
                Add(game,Kind.Balloon,site with { X=site.X+3 },side.Other());
                var enemy = map.Lines[(int)side.Other()].Front.First();
                bool? ignored = null;
                for (int i=0;i<6;i++)
                {
                    game.Advance();
                    var unit = game.Observe(side).Own.Single(p=>p.Id==medic);
                    bool roll = game.Ignored(unit);
                    Require(ignored==null || ignored==roll,"Kontakt wird neu gewürfelt");
                    Require(!game.Ignored(unit with { Cell=enemy }) &&
                        !game.Ignored(unit with { Cell=map.Base(side.Other()) }),"Feindliche Linie");
                    Require(game.Observe(side).Captures[0].Claimant==null && game.Observe(side).Control[0]==null,
                        "Zonenwertung durch Sanitäter");
                    ignored = roll;
                    seen.Add(roll);
                }
            }
            Require(seen.Count==2,"Fehlende Kontaktvariante");
        }
    }
}
