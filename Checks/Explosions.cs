using Redoubt;

internal static class ExplosionChecks
{
    private const Side Blue = Side.Blue, Gold = Side.Gold;
    private static readonly Cell Center = new(14,8);

    // Keep the first two impacts centred in the damage and collapse fixtures.
    // Separate tests exercise unfiltered scatter with ordinary seeds.
    private static readonly int Centered = Enumerable.Range(0,20000).First(seed =>
    {
        var random = new Random(seed ^ 0x564f);
        return Enumerable.Range(0,4).All(_=>random.Next(5)==2);
    });
    internal static Battle Aligned(this Scenario map) => new(map,Centered);

    private static void Land(Battle game)
    {
        for(int i=0;i<=Battle.WarningTicks;i++) game.Advance();
    }

    private static Scenario Field(bool trench=true)
    {
        string[] rows = Enumerable.Repeat(new string('.',32),18).ToArray();
        rows[0] = "HAAA........................DDDQ";
        rows[2] = "........*............*..........";
        if (trench) rows[8] = "..............L.................";
        return new Scenario("Test","1916","Rauch","Blau","Gold",rows);
    }

    private static void Require(bool ok, string detail)
    {
        if (!ok) throw new Exception("Explosion · "+detail);
    }

    private static int Place(Battle game, Side side, Kind kind, Cell cell)
    {
        game.Add(side,kind,cell,0);
        return game.Observe(side).Own.Single(p=>p.Cell==cell).Id;
    }

    public static void Check()
    {
        var map = Field();
        var variants = new HashSet<int>();
        for (int seed=0;seed<32;seed++)
        {
            int Sample()
            {
                var match = new Battle(map,seed);
                int post = Place(match,Blue,Kind.Field,new(14,4));
                Place(match,Gold,Kind.Barracks,new(14,9));
                Require(match.Command(Blue,[post],Center)==null,"Test für Explosionsvarianten");
                Land(match);
                var hit = match.Observe(Blue).Explosions.Single();
                Require(hit==match.Observe(Gold).Explosions.Single(),"Verschiedene Varianten bei Seitenwechsel");
                return hit.Variant;
            }
            int variant = Sample();
            Require(variant==Sample(),"Nicht reproduzierbare Explosionsvariante");
            variants.Add(variant);
        }
        Require(variants.SetEquals([0,1,2,3]),"Nicht alle vier Explosionsvarianten erreichbar");
        foreach (var (kind,width) in new[]{(Kind.Light,2),(Kind.Field,3),(Kind.Heavy,4)})
        foreach (int dir in new[]{1,-1})
        {
            var game = map.Aligned();
            int id = Place(game,Blue,kind,new(14-(kind==Kind.Heavy ? 10 : 4)*dir,8-3*dir));
            for (int x=11;x<=17;x++)
            for (int y=5;y<=11;y++)
                Place(game,(x+y)%2==0 ? Blue : Gold,Kind.Barracks,new(x,y));
            Require(game.Command(Blue,[id],Center)==null,"Graben als Ziel");
            Land(game);
            var view = game.Observe(Blue);
            var hits = view.Own.Concat(game.Observe(Gold).Own)
                .Where(p=>p.Kind==Kind.Barracks && p.Health<p.Stats.Health).ToArray();
            int low = dir>0 ? -(width-1)/2 : -width/2;
            Require(hits.Length==width*width && hits.Select(p=>p.Side).Distinct().Count()==2 &&
                hits.All(p=>p.Health==p.Stats.Health-(p.Cell==Center ? (kind==Kind.Heavy ? 2 : 1)*kind.Info().Power : kind.Info().Power/2) &&
                    p.Cell.X-14>=low && p.Cell.X-14<low+width &&
                    p.Cell.Y-8>=low && p.Cell.Y-8<low+width),$"{kind} {dir} Fläche");
            Require(view.Explosions.Single().Width==width,"Rauchgröße");
        }
        foreach (var side in new[]{Blue,Gold})
        {
            var game = map.Create();
            int post = Place(game,side,Kind.Field,new(14,4));
            int a = Place(game,side,Kind.Infantry,new(12,8));
            int b = Place(game,side.Other(),Kind.Infantry,new(15,8));
            bool Contact(Side viewer,int id) => game.Observe(viewer).Contacts.Any(p=>p.Id==id);
            Require(Contact(side,b) && Contact(side.Other(),a),"Sicht vorher");
            game.Command(side,[post],Center);
            game.Advance();
            game.Dismantle(side,post);
            for(int i=0;i<Battle.WarningTicks;i++) game.Advance();
            var cloud = game.Observe(side).Explosions.Single();
            Require(!Contact(side,b) && !Contact(side.Other(),a) &&
                cloud.X(2)>cloud.X(0) && cloud.Radius(2)>cloud.Radius(0) &&
                cloud.Opacity(2)<cloud.Opacity(0),"Wind und Sichtschutz");
            int observer = Place(game,side,Kind.Light,new(13,8));
            int supply = game.Observe(side).Supply;
            Require(!Contact(side,b) && game.Build(side,Kind.Nest,new(15,8))==Battle.OccupiedSite &&
                game.Observe(side).Supply==supply,"Bau auf verdecktem Trupp");
            game.Dismantle(side,observer);
            for (int i=0;i<10;i++)
            {
                game.Advance();
                Require(game.Observe(side).Impacts.Length==0,"Ziel durch dichten Rauch erfasst");
            }
            for (int i=10;i<Explosion.Lifetime*Battle.TicksPerSecond;i++) game.Advance();
            Require(Contact(side,b) && Contact(side.Other(),a) &&
                game.Observe(side).Explosions.Count==0,"Rauch verzogen");
        }

        map = Field(false);
        int bursts=0;
        for (int seed=0;seed<100;seed++)
        {
            var game = new Battle(map,seed);
            var at = new Cell(14,10);
            Place(game,Gold,Kind.Flame,at);
            Place(game,Gold,Kind.Barracks,new(15,10));
            Place(game,Blue,Kind.Barracks,new(14,11));
            Place(game,Blue,Kind.Barracks,new(13,10));
            Place(game,Blue,Kind.Balloon,new(11,6));
            for (int y=7;y<=12;y++)
                game.Command(Blue,[Place(game,Blue,Kind.Field,new(10,y))],new(14,10));
            game.Advance();
            var initial = game.Observe(Blue).Impacts;
            for(int i=0;i<Battle.WarningTicks;i++) game.Advance();
            var view = game.Observe(Blue);
            Require(!game.Observe(Gold).Own.Any(p=>p.Cell==at),"Verlust");
            int extra = view.Explosions.Count(e=>e.Kind==Kind.Flame);
            Require(extra<=1,"Mehrfache Explosion");
            bursts+=extra;
            foreach (var p in view.Own.Concat(game.Observe(Gold).Own).Where(p=>p.Kind==Kind.Barracks))
            {
                int shell = view.Explosions.Count(e=>e.Kind==Kind.Field && e.Contains(p.Cell));
                int direct = initial.Count(e=>!e.Destroyed && e.Kind==Kind.Flame && e.At==p.Cell);
                Require(p.Stats.Health-p.Health==direct*2*Kind.Flame.Info().Power+shell*(Kind.Field.Info().Power/2)+
                    (p.Cell.X>=14 ? extra*40 : 0),"Flächenschaden bei Verlust");
            }
        }
        Require(bursts is >=75 and <=85,$"Auslösung {bursts}/100");
        // Six overlapping splashes leave the second squad with 36 HP.
        // Only the first loss can trigger its death in this tick.
        bool cascade = false;
        for (int seed=0;seed<20;seed++)
        {
            var game = new Battle(map,seed);
            Place(game,Gold,Kind.Flame,new(14,10));
            Place(game,Gold,Kind.Flame,new(15,10));
            Place(game,Blue,Kind.Balloon,new(11,6));
            for (int y=7;y<=12;y++) game.Command(Blue,[Place(game,Blue,Kind.Field,new(10,y))],new(14,10));
            Land(game);
            var view = game.Observe(Blue);
            var losses = view.Explosions.Where(e=>e.Kind==Kind.Flame).ToArray();
            Require(losses.Length<=2 && losses.Select(e=>e.At).Distinct().Count()==losses.Length &&
                (losses.Length==0)==game.Observe(Gold).Own.Any(p=>p.Cell==new Cell(15,10)),
                "Kettenreaktion oder doppelter Verlust");
            cascade |= losses.Length==2;
        }
        Require(cascade,"Keine Kettenreaktion");
        var siege = map.Create();
        int depot = Place(siege,Blue,Kind.Barracks,new(13,8));
        siege.Train(Blue,depot,Kind.Pioneer,5);
        Place(siege,Gold,Kind.Balloon,new(17,8));
        for (int y=5;y<=11;y++)
        for (int x=18;x<=19;x++) siege.Command(Gold,[Place(siege,Gold,Kind.Field,new(x,y))],new(13,8));
        Land(siege);
        var end = siege.Observe(Blue);
        Require(end.Training.Count==0 && end.Ruin(new(13,8)) && end.Own.All(p=>p.Id!=depot),
            "Auftrag der zerstörten Kaserne");
        Console.WriteLine($"Flächenschaden, Verluste ({bursts}/100), Sicht und Rauch bestanden.");
    }
}
