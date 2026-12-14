using Redoubt;

internal static partial class PlatoonChecks
{
    private static void DirectTraining()
    {
        foreach (var side in new[]{Blue,Gold})
        {
            var game = Field();
            int id = Add(game,Kind.Officer,new(15,8),side);
            BattleView View()=>game.Observe(side);
            string? Train(Kind kind,int n=1)=>game.TrainForOfficer(side,id,kind,n);
            Require(Train(Kind.Infantry)!=null && View().Platoons.Length==0,"Zug ohne Kaserne");
            int a = Add(game,Kind.Barracks,new(10,8),side);
            int b = Add(game,Kind.Barracks,new(3,8),side);
            int free = Add(game,Kind.Infantry,new(14,9),side);
            var before = View();
            Require(Train(Kind.Officer)!=null && Train(Kind.Nest)!=null && Train(Kind.Infantry,0)!=null &&
                game.TrainForOfficer(side.Other(),id,Kind.Infantry)!=null && Train(Kind.Medic,11)!=null &&
                View().Platoons.Length==0 && View().Supply==before.Supply,"Ungültige Bestellung verändert den Zug");
            Require(Train(Kind.Infantry,5)==null && Train(Kind.Medic,5)==null &&
                View().Training[a].Current==Kind.Infantry && View().Training[b].Current==Kind.Medic &&
                View().Supply==before.Supply-Kind.Infantry.Info().Cost-Kind.Medic.Info().Cost &&
                View().Platoons.Single().Strength.Length==10 && !View().Missing(View().Platoons.Single()).Any() &&
                Train(Kind.Medic)!=null && game.Enlist(side,[id,free])!=null,"Zug überbucht oder falsche Kaserne");
            Require(game.CancelTraining(side,a,0,false) && game.Enlist(side,[id,free])==null &&
                game.Dismantle(side,b)==null && View().Platoons.Single().Strength.Length==5 &&
                before.Platoons.Length==0 && before.Training.Count==0,"Reservierung nach Storno oder Abriss");
            Require(game.DirectPlatoon(side,1,Mission.Defend,new(15,8))==null,"Verteidigung vor Lieferung");
            Step(game,Kind.Infantry.Info().BuildTicks);
            Require(View().Members(1).Count()==3 && View().Pending(1,Kind.Infantry)==3,"Zulauf zum Zug");
            Require(game.CancelTraining(side,a,0,true) && View().Platoons.Single().Strength.Length==2 &&
                !View().Missing(View().Platoons.Single()).Any(),"Storno nach Teillieferung");
            Require(game.Disband(side,1)==null && Train(Kind.Pioneer)==null && Train(Kind.Pioneer)==null &&
                View().Training[a].Batches.Single().NewSlots==2 && game.CancelTraining(side,a,0,true) &&
                View().Platoons.Length==0 && View().Own.Single(p=>p.Id==id).PlatoonNumber==null,"Leerer Zug nach Storno");
        }

        var g = Field();
        int officer = Add(g,Kind.Officer,new(8,8));
        int unit = Add(g,Kind.Pioneer,new(10,8),hp:1);
        int school = Add(g,Kind.Barracks,new(2,8));
        int foe = Add(g,Kind.Nest,new(11,8),Gold);
        g.Enlist(Blue,[officer,unit]);
        g.Order(Blue,[unit],OrderKind.Hold);
        g.Advance();
        g.Dismantle(Gold,foe);
        Require(g.TrainForOfficer(Blue,officer,Kind.Pioneer,3)==null &&
            g.Observe(Blue).Training[school].Batches.Single().NewSlots==2 &&
            g.CancelTraining(Blue,school,0,true),"Verlust und Neuzugang");
        var end = g.Observe(Blue);
        Require(end.Missing(end.Platoons.Single()).Single()==new Batch(Kind.Pioneer,1,1),
            "Storno löscht Ersatzplatz");
    }

    private static void HoldDefence()
    {
        // Southern edge of Beaumont-Hamel. The only route around the tree
        // at (32,29) leaves the circle. Also exercise crossing paths and a
        // long detour whose two ends see different neighbours along the way.
        var centre = new Cell(37,29);
        void AtEdge(params Cell[] starts)
        {
            var game = new Battle(Somme.Beaumont,practiceSide:Blue);
            var units = starts.Select((c,i)=>Add(game,i switch
                { 0=>Kind.Sniper, 1=>Kind.Flame, _=>Kind.Infantry },c)).ToList();
            units.Add(Add(game,Kind.Officer,centre));
            Require(game.Enlist(Blue,units)==null && game.DirectPlatoon(Blue,1,Mission.Defend,centre)==null,
                "Verteidigung am Kartenrand");
            Piece[] Group()=>game.Observe(Blue).Members(1).ToArray();
            Step(game,100);
            var settled = Group();
            Require(settled.Count(p=>game.Map.Crater(p.Cell))==4,"Freie Trichter am Kartenrand");
            Require(Battle.FormationRoute(game.Observe(Blue),settled[0],new(31,29))==null,
                "Umweg aus dem Verteidigungskreis");
            // Compare every tick, as two snapshots can hide a round trip.
            for (int i=0;i<80;i++)
            {
                game.Advance();
                var now = Group();
                Require(now.All(p=>p.Station==p.Cell && !p.Joining && !p.Waiting) &&
                    now.Select(p=>p.Cell).SequenceEqual(settled.Select(p=>p.Cell)),
                    $"Pendelnde Verteidiger am Kartenrand in Schritt {game.Tick} · "+
                    string.Join(" ",now.Select(p=>$"{p.Id}{p.Cell}>{p.Station}")));
            }
        }
        AtEdge(new(40,26),new(34,29),new(39,27),new(36,28),new(41,29),new(37,30),new(37,28),new(34,31));
        AtEdge(new(39,29),new(33,28),new(40,31),new(38,25),new(34,25),new(34,28),new(38,26),new(38,31),new(36,29));
        AtEdge(new(33,29),new(34,31),new(37,30),new(33,31),new(35,30),new(41,30),new(38,27),new(41,27),new(40,30));

        // Two spaced squads, one available crater. The other squad should
        // stay where it started, even if a different formation looks nicer.
        var field = Field(terrain:rows=>{ rows[8][10]='O'; rows[8][15]='O'; });
        int officer = Add(field,Kind.Officer,new(10,8));
        int a = Add(field,Kind.Infantry,new(10,3));
        int b = Add(field,Kind.Infantry,new(10,13));
        Require(field.Enlist(Blue,[officer,a,b])==null && field.DirectPlatoon(Blue,1,Mission.Defend,new(10,8))==null,
            "Letzter freier Trichter");
        var before = field.Observe(Blue);
        field.Advance();
        var last = new Cell(15,8);
        var owner = field.Observe(Blue).Members(1).Single(p=>p.Station==last);
        var other = before.Members(1).Single(p=>p.Id!=officer && p.Id!=owner.Id);
        for (int i=0;i<80;i++)
        {
            var view = field.Observe(Blue);
            var held = view.Members(1).Single(p=>p.Id==other.Id);
            Require(held.Station==other.Cell && held.Cell==other.Cell && view.Stance(held)==Posture.Kneel &&
                !held.CanRelease && view.Members(1).Single(p=>p.Station==last).Id==owner.Id,
                "Freier Trupp verlässt den Platz oder übernimmt vergebenen Trichter");
            field.Advance();
        }
        Require(field.Observe(Blue).Members(1).Single(p=>p.Id==owner.Id).Cell==last,"Trichter nicht erreicht");
        Require(field.Command(Blue,[owner.Id],new(20,8))==null,"Einzelbefehl zum Verlassen");
        Step(field,30);
        Require(field.Observe(Blue).Members(1).Single(p=>p.Id==other.Id).Cell==last,
            "Neu frei gewordener Trichter bleibt leer");
        Require(field.DirectPlatoon(Blue,1,Mission.Position,new(22,8))==null,"Folgeauftrag");
        Step(field,85);
        Require(field.Observe(Blue).Members(1).All(p=>p.Cell.Within(new(22,8),Platoon.Radius)),
            "Verteidiger übergeht Folgeauftrag");
    }

    private static void Defence()
    {
        HoldDefence();
        var g = Field(terrain:rows=>
        {
            rows[5][10]='#';
            rows[8][6]='#';
            rows[8][15]='T';
            rows[13][10]='O';
        });
        var centre = new Cell(10,8);
        int officer = Add(g,Kind.Officer,centre);
        int manual = Add(g,Kind.Infantry,new(7,8));
        int first = Add(g,Kind.Infantry,new(11,9));
        int second = Add(g,Kind.Pioneer,new(9,9));
        int held = Add(g,Kind.Infantry,new(12,11));
        Piece[] Group()=>g.Observe(Blue).Members(1).ToArray();
        Require(g.Enlist(Blue,[officer,manual,first,second,held])==null &&
            g.Command(Blue,[manual],new(6,8),occupy:true)==null,"Manueller Einzug");
        g.Order(Blue,[held],OrderKind.Hold);
        Require(g.DirectPlatoon(Blue,1,Mission.Defend,centre)==null,"Verteidigung");
        Step(g,75);
        var posts = Group();
        string states = string.Join(" ",posts.Select(p=>$"{p.Kind}{p.Cell}>{p.Station}"));
        Require(posts.Single(p=>p.Id==held) is { CanRelease:true, Cell: { X:12,Y:11 } } &&
            posts.Single(p=>p.Id==manual) is { Garrisoned:true,DefenceHouse:false } &&
            posts.Count(p=>p.DefenceHouse && p.Garrisoned)==1 &&
            posts.Any(p=>p.Cell==new Cell(10,13)) && posts.Any(p=>p.Cell==new Cell(14,8)),
            "Haus, Baum, Trichter und Einzelbefehle "+states);
        Step(g,32);
        Require(Group().Select(p=>p.Cell).SequenceEqual(posts.Select(p=>p.Cell)),"Unruhige Verteidigung");
        Require(g.DirectPlatoon(Blue,1,Mission.Position,new(22,8))==null,"Ausmarsch aus dem Haus");
        Step(g,120);
        Require(Group().Single(p=>p.Garrisoned).Id==manual && Group().All(p=>!p.DefenceHouse) &&
            Group().Single(p=>p.Id==officer).Cell==new Cell(22,8),"Automatische und manuelle Belegung verwechselt");

        var medic = Field(terrain:rows=>{ rows[8][8]='O'; rows[8][11]='#'; });
        int doctor = Add(medic,Kind.Medic,new(10,8));
        int command = Add(medic,Kind.Officer,new(8,8));
        medic.Enlist(Blue,[doctor,command]);
        medic.DirectPlatoon(Blue,1,Mission.Defend,new(8,8));
        medic.SetAutonomy(Blue,Autonomy.Support);
        Step(medic,10);
        Require(medic.Observe(Blue).Own.Single(p=>p.Id==doctor).DefenceHouse,"Sanitäter ohne Deckung");
        int hurt = Add(medic,Kind.Pioneer,new(10,10),hp:85);
        medic.Order(Blue,[hurt],OrderKind.Hold);
        Step(medic,45);
        Require(medic.Observe(Blue).Own.Single(p=>p.Id==hurt).Health==Kind.Pioneer.Info().Health &&
            medic.Observe(Blue).Own.Single(p=>p.Id==doctor).DefenceHouse,"Versorgung aus der Verteidigungsstellung");

        var map = Somme.Beaumont;
        var zone = map.Zones[0].Cell;
        var game = new Battle(map,practiceSide:Blue);
        int leader = Add(game,Kind.Officer,zone);
        var open = map.Board.Cells().Where(c=>c.Within(zone,4) && c!=zone && map.Terrain(c)=='.')
            .OrderBy(c=>c.Distance(zone)).Take(10);
        var ids = open.Select(c=>Add(game,Kind.Infantry,c)).ToArray();
        Require(game.Enlist(Blue,[leader,..ids])==null && game.DirectPlatoon(Blue,1,Mission.Defend,zone)==null,
            "Beaumont-Hamel, Gebiet A");
        Step(game,110);
        var positions = game.Observe(Blue).Members(1).Select(p=>p.Cell).ToArray();
        int craters = positions.Count(map.Crater);
        Require(game.Observe(Blue).Control[0]==Blue,"Verteidigung gibt Gebiet A auf");
        Require(positions.Length==11 && positions.All(c=>c.Within(zone,Platoon.Radius) &&
            positions.Count(p=>Math.Abs(c.X-p.X)<=1 && Math.Abs(c.Y-p.Y)<=1)==1) &&
            craters>=7 && positions.Any(c=>map.Crater(c) && !c.Within(zone,4)),
            $"Deckung und Abstand, Gebiet A · {craters} Trichter · {string.Join(" ",positions)}");
        Step(game,40);
        Require(game.Observe(Blue).Members(1).Select(p=>p.Cell).SequenceEqual(positions),"Zug wandert aus Gebiet A");
        Console.WriteLine($"Gebiet A · {craters} Trichter · 11 getrennte Positionen");
    }

    private static void CoveredHits()
    {
        var map = Field(terrain:rows=>
        {
            rows[4][12]='O';
            rows[8][12]='L';
            rows[8][13]='O';
            rows[12][13]='T';
            rows[12][8]='#';
        }).Map;
        var trench = new Cell(12,8);
        for (int seed=0;seed<25;seed++)
        {
            var game = new Battle(map,seed);
            game.SetAutonomy(Blue,Autonomy.Manual);
            int primary = Add(game,Kind.Pioneer,trench);
            int nearby = Add(game,Kind.Pioneer,new(13,8));
            int post = Add(game,Kind.Field,new(18,8),Gold);
            int Damage(int id) => Kind.Pioneer.Info().Health-game.Observe(Blue).Own.Single(p=>p.Id==id).Health;
            Require(game.Command(Gold,[post],trench)==null,"Flächenschaden vorbereiten");
            Step(game,Battle.WarningTicks+1);
            Require(game.Observe(Blue).Breaches.Contains(trench) && Damage(primary)==29 && Damage(nearby)==12,
                "Flächenschaden oder Deckung im benachbarten Trichter");
            game.Dismantle(Gold,post);
            Step(game,48);
            Add(game,Kind.Nest,new(9,8),Gold);
            game.Advance();
            Require(Damage(primary)==38,"Fehlschuss im verschütteten Graben");
        }
        foreach (var side in new[]{Blue,Gold})
        {
            int Misses(Cell at, Cell from, bool enter=false)
            {
                int misses = 0;
                for (int seed=0;seed<100;seed++)
                {
                    var game = new Battle(map,seed);
                    game.SetAutonomy(side,Autonomy.Manual);
                    int id = Add(game,Kind.Pioneer,enter ? at with {Y=at.Y+1} : at,side);
                    if (enter) Require(game.Command(side,[id],at,occupy:true)==null,"Hauseinzug");
                    int enemy = Add(game,Kind.Nest,from,side.Other());
                    game.Advance();
                    var unit = game.Observe(side).Own.Single(p=>p.Id==id);
                    var actor = game.Observe(side.Other()).Own.Single(p=>p.Id==enemy);
                    Require(actor.FireAt>game.Tick && actor.LastAttack==game.Tick && unit.Cell==at,"Angriff ausgefallen");
                    if (unit.Health==unit.Stats.Health) misses++;
                    else if (map.Crater(at)) Require(unit.Health==unit.Stats.Health-8,"Trichterschutz");
                    else if (map.Board.Trenches.Contains(at)) Require(unit.Health==unit.Stats.Health-7,"Grabenschutz");
                }
                return misses;
            }
            int rate = Misses(new(12,4),new(15,4));
            Require(rate is >=15 and <=25 && Misses(new(12,8),new(14,9))==rate &&
                Misses(new(12,12),new(15,12))==rate && Misses(new(8,12),new(11,12),true)==rate,
                $"Schutz je direktem Treffer · {side} · {rate}");
            Require(Misses(new(12,8),new(14,8))==0 && Misses(new(12,12),new(9,12))==0 &&
                Misses(new(12,12),new(12,9))==0 && Misses(new(17,4),new(20,4))==0,
                "Schutz ohne Deckung, hinter dem Angreifer oder bei zwei Feldern im Graben");
        }
    }
}
