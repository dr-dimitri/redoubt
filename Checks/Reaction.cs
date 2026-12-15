using Redoubt;

internal static class Reaction
{
    private const Side Blue = Side.Blue, Gold = Side.Gold;
    private static readonly Cell Aim = new(20,9);

    private static Scenario Field(char shelter='.', bool atZone=false)
    {
        var grid = Enumerable.Range(0,17).Select(_=>new string('.',200).ToCharArray()).ToArray();
        grid[0][0]='H';
        grid[0][199]='Q';
        for (int x=1;x<=3;x++)
        {
            grid[0][x]='A';
            grid[0][199-x]='D';
        }
        grid[atZone ? Aim.Y : 4][atZone ? Aim.X : 14]=grid[4][27]='*';
        grid[10][20]=shelter;
        return new("Test","1916","Übung","Blau","Gold",grid.Select(r=>new string(r)).ToArray());
    }

    private static void Check(bool ok,string detail)
    {
        if (!ok) throw new Exception("Reaktion · "+detail);
    }

    private static Piece At(Battle game,Side side,Kind kind,Cell cell)
    {
        game.Add(side,kind,cell,0);
        return game.Observe(side).Own.Single(p=>p.Cell==cell);
    }

    private static void Step(Battle game,int count)
    {
        for(int i=0;i<count;i++) game.Advance();
    }

    public static void Run(TextWriter log)
    {
        var map = Field();
        foreach (var (kind,min,max) in new[]{(Kind.Light,4,6),(Kind.Field,4,8),(Kind.Heavy,10,84)})
        {
            foreach (int d in new[]{min-1,min,max,max+1})
            {
                bool valid = d>=min && d<=max;
                var game = map.Create();
                var post = At(game,Blue,kind,new(Aim.X+d,Aim.Y));
                At(game,Blue,Kind.Balloon,new(22,11));
                At(game,Gold,Kind.Barracks,Aim);
                Check((game.Command(Blue,[post.Id],Aim)==null)==valid,$"Direkt {kind} {d}");
                game.Command(Blue,[post.Id],null);
                game.Advance();
                var actor = game.Observe(Blue).Own.Single(p=>p.Id==post.Id);
                Check(actor.LastAim==null,$"Feuer ohne Auftrag {kind} {d}");
                game.Order(Blue,[post.Id],OrderKind.Attack);
                game.Advance();
                actor = game.Observe(Blue).Own.Single(p=>p.Id==post.Id);
                Check((actor.LastAim==Aim)==valid,$"Angriff {kind} {d}");
            }
            Check(!kind.Info().Reaches(new(0,0),new(min-1,1)) &&
                kind.Info().Reaches(new(0,0),new(min,0)),"Diagonale Mindestentfernung");
            var hits = new HashSet<Cell>();
            for(int seed=0;seed<256;seed++)
            {
                var game = new Battle(map,seed);
                var post = At(game,Blue,kind,new(Aim.X-min,9));
                At(game,Blue,Kind.Balloon,new(23,12));
                At(game,Gold,Kind.Barracks,Aim);
                game.Command(Blue,[post.Id],Aim);
                game.Advance();
                game.Dismantle(Blue,post.Id);
                Step(game,Battle.WarningTicks-1);
                Check(game.Observe(Blue).Explosions.Count==0,"Vorzeitiger Einschlag");
                game.Advance();
                var hit = game.Observe(Blue).Explosions.Single();
                Check(Math.Abs(hit.At.X-Aim.X)<=2 && Math.Abs(hit.At.Y-Aim.Y)<=2,"Streuung");
                hits.Add(hit.At);
            }
            Check(kind==Kind.Heavy ? hits.Count==25 : hits.SetEquals([Aim]),$"Streufeld {kind}");
        }

        foreach (char shelter in new[]{'O','#','L'})
        {
            var course = Field(shelter);
            foreach (var side in new[]{Blue,Gold})
            foreach (var kind in Roster.Menu.Where(k=>k.GroundTroop()))
                Cover(course,side,kind,shelter);
        }
        var drills = from location in Somme.Maps from side in Enum.GetValues<Side>() select (location,side);
        Parallel.ForEach(drills, drill => Practice(drill.location,drill.side));
        foreach (var order in new[]{OrderKind.Patrol,OrderKind.Advance,OrderKind.Hold})
            ArriveInCover(order);
        AfterCapture();
        foreach (int gap in new[]{2,3})
        {
            var game = Field('O').Create();
            var actor = At(game,Gold,Kind.Infantry,Aim);
            At(game,Blue,Kind.Infantry,new(20-gap,9));
            Step(game,5);
            var result = game.Observe(Gold).Own.Single(p=>p.Id==actor.Id);
            Check(result.LastAttack==5 && result.Cell==new Cell(20,gap==2 ? 10 : 9),"Wirkung vor Deckung");
        }
        log.WriteLine("Reichweiten, Streuung, Vorwarnung, Deckung, Auftragsfortsetzung und Übungsmodus bestanden.");
    }

    private static void Cover(Scenario map,Side side,Kind kind,char shelter)
    {
        foreach (bool patrol in new[]{true,false})
        {
            var game = map.Create();
            var unit = At(game,side,kind,patrol ? new(19,9) : Aim);
            Piece Current()=>game.Observe(side).Own.Single(p=>p.Id==unit.Id);
            var post = At(game,side.Other(),Kind.Field,new(15,9));
            game.Command(post.Side,[post.Id],Aim);
            if (patrol)
                game.Order(side,[unit.Id],OrderKind.Patrol,point:new(24,9),end:new(18,9));
            game.Advance();
            Check(Current().WarningUntil == game.Tick + Battle.WarningTicks &&
                (patrol ? Current().Response == null : Current().Response is {Shell:true}) &&
                Current().Health==unit.Health && !game.Observe(side.Other()).Contacts.Any(p=>
                    p.Response!=null || p.WarningUntil!=0),"Warnung und Auftragsdaten");
            game.Paused=true;
            Step(game,10);
            Check(game.Tick==1,"Pause");
            game.Paused=false;
            game.Dismantle(side.Other(),post.Id);
            Step(game,Battle.WarningTicks-1);
            if (patrol)
            {
                Check(Current().Cell == new Cell(21,9) && Current().Target == new Cell(24,9) &&
                    Current().Assignment?.Kind == OrderKind.Patrol, "Patrouille durch Deckungssuche übergangen");
                continue;
            }
            Check(Current().Cell==new Cell(20,10) && Current().Garrisoned==(shelter=='#') &&
                Current().Health==unit.Health,$"Deckung vor Einschlag {kind} {shelter}");
            game.Advance();
            Check(Current().Health<unit.Health && Current().Health>unit.Health-14,"Deckungsschutz");
            Step(game,10);
            Check(Current().Cell==new Cell(20,10),"Verbleib");
        }
    }

    private static void ArriveInCover(OrderKind order)
    {
        var game = Field('O').Create();
        Cell start = new(20,8), crater = new(20,10);
        var unit = At(game,Blue,Kind.Infantry,order==OrderKind.Hold ? Aim : start);
        var post = At(game,Gold,Kind.Field,new(15,9));
        game.Command(post.Side,[post.Id],Aim);
        Piece Current()=>game.Observe(Blue).Own.Single(p=>p.Id==unit.Id);
        game.Order(Blue,[unit.Id],order,point:crater,end:start);
        game.Advance();
        game.Dismantle(Gold,post.Id);
        Step(game,Battle.WarningTicks);
        Check(order switch {
            OrderKind.Advance => Current().Cell==crater && Current().Assignment==null,
            OrderKind.Patrol => Current().Cell==Aim && Current().Target==start,
            _ => Current().Cell==Aim && Current().Assignment?.Kind==OrderKind.Hold
        },$"Vorrang des Befehls während der Warnung {order}");
    }

    private static void AfterCapture()
    {
        foreach (bool manual in new[] { false, true })
        {
            var game = Field('O',atZone:true).Create();
            var unit = At(game,Blue,Kind.Infantry,Aim);
            Piece Current()=>game.Observe(Blue).Own.Single(p=>p.Id==unit.Id);
            game.Order(Blue,[unit.Id],OrderKind.Capture,1);
            game.Advance();
            Check(Current().CanRelease && !Current().Directed,"Einnahme bleibt direkter Auftrag");
            var post = At(game,Gold,Kind.Field,new(15,9));
            game.Command(post.Side,[post.Id],Aim);
            Step(game,2);
            game.Dismantle(Gold,post.Id);
            Cell crater = new(20,10);
            Check(Current().Cell==crater && Current().Target==Aim,"Schutz nach abgeschlossener Einnahme");
            if (manual)
                game.SetAutonomy(Blue,Autonomy.Manual);
            Step(game,16);
            Check(Current().Cell==(manual ? crater : Aim) && Current().Target==null,"Rückkehr nach Schutz");
        }
    }

    private static void Practice(Scenario location,Side side)
    {
        var session = new Session(()=>new Battle(location,practice:true),side,Difficulty.Schwer);
        var game = session.Match;
        var view = session.View;
        Check(view.UnlimitedSupply && view.Contacts is [{ Kind:Kind.HQ }] && game.Observe(side.Other()).Own.Length==34,
            "Gegenseite in Übung fehlt");
        var site = location.Board.Cells().First(c=>Battle.PlacementError(view,Kind.Barracks,c)==null);
        Check(game.Build(side,Kind.Barracks,location.Base(side.Other()))!=null &&
            game.Build(side,Kind.Barracks,site)==null,"Baugebiet");
        int depot = session.View.Own.Single(p=>p.Kind==Kind.Barracks).Id;
        Step(game,Kind.Barracks.Info().BuildTicks-1);
        Check(game.Train(side,depot,Kind.Sniper)!=null,"Bauzeit");
        game.Advance();
        Check(game.Train(side,depot,Kind.Sniper,8)==null,"Übungsausbildung");
        for (int i=0;i<600;i++) session.Step();
        Check(!game.Finished && session.View.Own.Count(p=>p.Kind==Kind.Sniper)==14 &&
            session.View.Supply==view.Supply && game.Observe(side.Other()).Own.Length==34,"Unbegrenzter Nachschub");
        session.Restart();
        Check(session.View.UnlimitedSupply && session.View.Own.Length==34,"Neustart");
    }
}
