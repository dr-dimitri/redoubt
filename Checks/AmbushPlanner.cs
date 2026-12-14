using Redoubt;

internal static class AmbushPlannerChecks
{
    private static void Require(bool ok, string detail)
    {
        if (!ok) throw new Exception("KI-Hinterhalt · "+detail);
    }

    // Start on a planning tick shared by all three profiles. Only the
    // second objective is held. The original starting squads stay home.
    private static Battle Ready(Scenario map, Side side, int seed = 1916)
    {
        var game = new Battle(map,seed);
        game.Add(side,Kind.Sniper,map.Zones[1].Cell,0);
        while (game.Tick<(map.TrenchVictory ? 48 : 15)) game.Advance();
        Cell start = (map.IsVillage,map.TrenchVictory) switch
        {
            (false,false) => new(44,16),
            (false,true) => new(38,14),
            (true,true) => new(40,14),
            _ => side==Side.Blue ? new(49,17) : new(39,18)
        };
        game.Add(side,Kind.Infantry,start,0);
        return game;
    }

    public static void Run()
    {
        foreach (var side in Enum.GetValues<Side>())
        foreach (var map in Somme.Maps.Concat(Somme.TrenchMaps))
        foreach (var level in Enum.GetValues<Difficulty>())
        foreach (int seed in new[]{1916,1917})
        {
            var game = Ready(map,side,seed);
            string label = $"{map.Name} Gräben={map.TrenchVictory} {side} {level} {seed}";
            var start = game.Observe(side);
            int id = start.Own.Last().Id;
            var sites = Battle.AmbushSites(start,[id]);
            BattlePlanner.Play(game,side,level);
            BattleView View() => game.Observe(side);
            Piece Guard() => View().Own.Single(p=>p.Id==id);
            Require(Guard().Assignment is AmbushOrder && Guard().Target is Cell goal &&
                sites.ContainsKey(goal) && View().Own.Count(p=>p.Assignment is AmbushOrder)==1,
                $"Kein gültiger Auftrag {label} {Guard().Target}");
            var site = Guard().Target!.Value;
            for (int tick=0;tick<48 && !Guard().Concealed;tick++)
            {
                game.Advance();
                BattlePlanner.Play(game,side,level);
            }
            Require(Guard().Concealed && Guard().Cell==site &&
                !BattlePlanner.Orders(View(),level).Any(a=>a.Id==id) &&
                game.Observe(side.Other()).Contacts.All(p=>p.Id!=id),$"Vorbereitung abgebrochen {label}");
            if (map.TrenchVictory && map.IsVillage)
                Require(Guard().Garrisoned,"Haus nicht betreten");
            var occupied = View().Own.OccupiedCells();
            var next = Battle.AmbushFields(map.Board,site).First(c=>map.Board.Open(c) && !occupied.Contains(c));
            game.Add(side.Other(),Kind.Pioneer,next,0);
            game.Advance();
            Require(Guard().Assignment is AfterAmbush && !Guard().Concealed,$"Auslösung fehlt {label}");
        }
        Opening();
        Limits();
        Replan();
        Console.WriteLine("KI-Hinterhalt · 48 Aufstellungen, sechs Eröffnungen, Sicht, Abbruch und Neuplanung bestanden.");
    }

    // No extra pieces, preset control or player commands. Let the computer
    // earn a zone, train reserves and issue the order in a regular session.
    private static void Opening()
    {
        foreach (var player in Enum.GetValues<Side>())
        foreach (var level in Enum.GetValues<Difficulty>())
        {
            var session = new Session(Somme.TrenchMaps[0].Create,player,level);
            var game = session.Match;
            var side = session.Computer;
            var view = game.Observe(side);
            while (!game.Finished && game.Tick<90*Battle.TicksPerSecond && !view.Own.Any(p=>p.Concealed))
            {
                session.Step();
                view = game.Observe(side);
                Require(view.Own.Count(p=>p.Assignment is AmbushOrder)<=1,"Mehrere Hinterhalte gleichzeitig");
            }
            Require(view.Own.Any(p=>p.Concealed) && view.Control.Contains(side) &&
                session.View.Own.All(p=>p.Assignment is not AmbushOrder),$"Eröffnung {side} {level}");
        }
    }

    private static void Limits()
    {
        const Side side = Side.Blue;
        var game = Ready(Somme.Beaumont,side);
        var view = game.Observe(side);
        var unit = view.Own.Last();
        var site = new Cell(44,17);
        var busy = new HashSet<int>();
        AmbushPlan? Plan(BattleView v) => AmbushPlan.Choose(v,Difficulty.Schwer,busy);
        BattleView Replace(Piece p) => view with { Own=[..view.Own.SkipLast(1),p] };
        var plan = Plan(view);
        Require(plan?.Site==site,"Referenzziel");
        Require(Plan(view with { Control=[null,null] })==null &&
            Plan(view with { Own=[unit,view.Own.First(p=>p.Kind==Kind.Sniper)] })==null,
            "Zone oder Reserve fehlt");
        Require(Plan(Replace(unit with { PlatoonNumber=1 }))==null &&
            Plan(Replace(unit with { Assignment=new(OrderKind.Hold) }))==null &&
            Plan(Replace(unit with { Duty=new(DutyKind.Headquarters) }))==null &&
            Plan(Replace(unit with { Duty=new(DutyKind.Zone,0) }))==null &&
            Plan(Replace(unit with { Response=new(null,view.Tick+3,true) }))==null,
            "Gebundener Trupp abgezogen");
        busy.Add(unit.Id);
        Require(Plan(view)==null,"Doppelvergabe");
        busy.Clear();
        var friend = new Piece(90,side,Kind.Infantry,new(45,17),140) { Target=site, Assignment=new(OrderKind.Cover) };
        Require(Plan(view with { Own=[..view.Own,friend] })==null,"Reserviertes Feld");
        var blocked = Board.Cardinal(site).Select((c,i)=>new Piece(90+i,side,Kind.Wire,c,95));
        Require(Plan(view with { Own=[..view.Own.SkipLast(1),
            unit with { Cell=new(44,15) },..blocked] })==null,"Geschlossener Weg");
        game.Add(side.Other(),Kind.Balloon,new(44,9),0);
        var unseen = game.Observe(side);
        Require(view.Contacts.SequenceEqual(unseen.Contacts) && Plan(unseen)==plan,"Unsichtbarer Kontakt");
        game.Add(side.Other(),Kind.Balloon,new(45,16),0);
        Require(Plan(game.Observe(side))==null,"Sichtbar beobachteter Platz");

        var trenches = Ready(Somme.TrenchMaps[0],side).Observe(side);
        Require(Plan(trenches)!=null &&
            Plan(trenches with { Captures=[default,new(null,0,true),default] })==null &&
            Plan(trenches with { Control=[side.Other(),side,null], RivalPoints=[298,0,0] })==null,
            "Umkämpfter Abschnitt oder drohende Punktniederlage");
    }

    private static void Replan()
    {
        const Side side = Side.Blue;
        foreach (string cause in new[]{"Zeit","HQ","Beobachtung","Besitzwechsel"})
        {
            var game = Ready(Somme.Beaumont,side);
            void Plan() => BattlePlanner.Play(game,side,Difficulty.Schwer);
            int id = game.Observe(side).Own.Last().Id;
            Piece Unit() => game.Observe(side).Own.Single(p=>p.Id==id);
            int start = game.Tick;
            Plan();
            if (cause=="Beobachtung") game.Add(side.Other(),Kind.Balloon,new(44,9),0);
            int wait = cause=="Zeit" ? 32 : cause=="Beobachtung" ? 12 : 5;
            while (game.Tick-start<wait*Battle.TicksPerSecond)
            {
                game.Advance();
                if (game.Tick-start<wait*Battle.TicksPerSecond) Plan();
            }
            Require(Unit().Assignment is AmbushOrder && Unit().Concealed==(cause!="Beobachtung"),
                $"Verfrühter Abbruch {cause}");
            if (cause=="HQ") game.Add(side.Other(),Kind.Infantry,new(5,11),0);
            if (cause=="Besitzwechsel")
            {
                game.Add(side.Other(),Kind.Pioneer,new(43,20),0);
                for (int i=0;i<Battle.TicksPerSecond;i++) game.Advance();
            }
            Plan();
            Require(Unit().Assignment is not AmbushOrder && Unit().Duty!=null,$"Auftrag blieb bestehen {cause}");
            for (int i=0;i<8;i++) { game.Advance(); Plan(); }
            Require(!game.Observe(side).Own.Any(p=>p.Assignment is AmbushOrder),$"Sofortiger Neustart {cause}");
        }
    }
}
