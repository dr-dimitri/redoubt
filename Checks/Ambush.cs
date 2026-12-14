using Redoubt;

internal static class AmbushChecks
{
    private static readonly Cell Crater = new(12,8), House = new(16,8);
    private static readonly Scenario Field = Course();

    private static Scenario Course()
    {
        var rows = Enumerable.Range(0,17).Select(_=>new string('.',33).ToCharArray()).ToArray();
        for (int i=0;i<4;i++)
        {
            rows[0][i] = i==0 ? 'H' : 'A';
            rows[0][32-i] = i==0 ? 'Q' : 'D';
        }
        rows[15][10] = rows[15][22] = '*';
        rows[8][7] = '~'; // no ladder
        rows[8][12] = rows[9][16] = 'O';
        rows[8][16] = rows[8][17] = '#';
        return new("Test","1916","Übung","Blau","Gold",rows.Select(r=>new string(r)).ToArray());
    }

    private static Battle Game(int seed=1916) =>
        new(Field,seed,true,Field.Starts.Where(s=>s.Kind==Kind.HQ));

    private static int Place(Battle game, Side side, Cell at, Kind kind=Kind.Infantry)
    {
        game.Add(side,kind,at,0);
        return game.Observe(side).Own.Single(p=>p.Cell==at).Id;
    }

    private static Piece Unit(Battle game, Side side, int id) => game.Observe(side).Own.Single(p=>p.Id==id);

    private static void Require(bool ok, string detail)
    {
        if (!ok) throw new Exception("Hinterhalt · "+detail);
    }

    private static void Step(Battle game, int ticks)
    {
        for (int i=0;i<ticks;i++) game.Advance();
    }

    public static void Run()
    {
        foreach (var side in Enum.GetValues<Side>())
        {
            Orders(side);
            Visibility(side);
            Damage(side);
            foreach (var map in Somme.Maps.Concat(Somme.TrenchMaps))
            {
                Platoon(map,side);
                Match(map,side);
            }
        }
        var outcomes = Enumerable.Range(0,500).Select(Shot).ToArray();
        int hits = outcomes.Count(hit=>hit);
        Require(hits is >=430 and <=470 && Enumerable.Range(0,500).Select(Shot).SequenceEqual(outcomes),
            $"Treffer oder Reproduzierbarkeit {hits}/500");
        Console.WriteLine($"Hinterhalt · Befehle, Tarnung, Sichtwechsel und Schaden OK · {hits}/500");
    }

    private static void Orders(Side side)
    {
        var game = Game();
        int far=Place(game,side,new(9,8)), near=Place(game,side,new(11,8));
        int other=Place(game,side,new(12,9),Kind.Pioneer), trapped=Place(game,side,new(7,8));
        int[] group=[far,near,other];
        game.Order(side,group,OrderKind.Hold);
        var before = game.Observe(side);
        foreach (var cell in new Cell[] {new(7,8),new(2,2),new(-1,0),Field.Base(side)})
            game.Order(side,group,OrderKind.Ambush,point:cell);
        game.Order(side,[other],OrderKind.Ambush,point:Crater);
        game.Order(side,[trapped],OrderKind.Ambush,point:Crater);
        Require(before.Own.SequenceEqual(game.Observe(side).Own),"Ungültige Eingabe hat Auftrag geändert");
        var sites = Battle.AmbushSites(before,group);
        Require(sites[Crater]==near && sites.ContainsKey(House) && sites.ContainsKey(new(17,8)) &&
            sites.Count==4,"Vorschau für Trichter und beide Hauszustände");
        game.Order(side,group,OrderKind.Ambush,point:Crater);
        Require(Unit(game,side,near).Target==Crater && Unit(game,side,far).CanRelease &&
            Unit(game,side,other).CanRelease && !Battle.AmbushSites(game.Observe(side),[far]).ContainsKey(Crater),
            "Auswahl oder Reservierung");
        game.Advance();
        var arrived = Unit(game,side,near);
        Require(arrived.Cell==Crater && arrived.Target==null && arrived.Assignment is AmbushOrder { ReadyAt:13 },
            "Vorbereitung ab Ankunft");
        game.Paused=true;
        game.Order(side,[near],OrderKind.Stop);
        Step(game,12);
        game.Paused=false;
        Require(Unit(game,side,near)==arrived && game.Tick==1,"Pause");
        Step(game,11);
        Require(!Unit(game,side,near).Concealed,"Vor Ablauf von drei Sekunden versteckt");
        game.Advance();
        Require(Unit(game,side,near).Concealed && !arrived.Concealed && game.Release(side,[near])==0,
            "Tarnung, alte Ansicht oder Freigabe");
        game.Order(side,[near],OrderKind.Stop);
        Require(Unit(game,side,near).Halted && !game.Observe(side).BayonetActive(Unit(game,side,near)),
            "Halt oder automatische Einstellung");
        game.SetBayonet(side,[near],true);
        game.Order(side,[near],OrderKind.Ambush,point:Crater);
        Step(game,12);
        game.Command(side,[near],new(13,8));
        var cancelled = Unit(game,side,near);
        Require(cancelled.Assignment==null && cancelled.ManualBayonet && cancelled.Target==new Cell(13,8),
            "Gegenbefehl oder manuelle Einstellung");
    }

    private static void Visibility(Side side)
    {
        var game = Game();
        int id = Place(game,side,Crater);
        var rival = side.Other();
        int observer = Place(game,rival,new(12,4),Kind.Balloon);
        game.Order(side,[id],OrderKind.Ambush,point:Crater);
        Step(game,15);
        var contact = game.Observe(rival).Contacts.Single(p=>p.Id==id);
        Require(contact.Assignment==null && !contact.ManualBayonet && !Unit(game,side,id).Concealed,
            "Beobachteter Trupp oder private Auftragsdaten");
        game.Dismantle(rival,observer);
        Step(game,10);
        observer = Place(game,rival,new(12,4),Kind.Balloon);
        Step(game,2);
        game.Dismantle(rival,observer);
        Step(game,12);
        Require(!Unit(game,side,id).Concealed,"Unterbrochene Vorbereitung lief weiter");
        game.Advance();
        var waiting = Unit(game,side,id);
        Require(waiting.Concealed && game.Observe(side).BayonetActive(waiting),"Tarnung nach Sichtverlust");
        int enemy = Place(game,rival,new(10,8));
        Place(game,rival,new(12,7),Kind.Nest);
        var hidden = game.Observe(rival);
        Require(hidden.Visible(Crater) && hidden.Contacts.All(p=>p.Id!=id) &&
            Battle.AmbushSites(hidden,[enemy]).ContainsKey(Crater),"Versteck durch Vorschau verraten");
        var empty = Game();
        Step(empty,game.Tick);
        Place(empty,side,new(2,14));
        // Keep the IDs of all visible pieces identical in both positions.
        for (int i=0;i<2;i++)
            empty.Dismantle(rival,Place(empty,rival,new(12,4),Kind.Balloon));
        Place(empty,rival,new(10,8));
        Place(empty,rival,new(12,7),Kind.Nest);
        var plain = empty.Observe(rival);
        Require(hidden.Own.SequenceEqual(plain.Own) && hidden.Contacts.SequenceEqual(plain.Contacts),
            "Versteck verändert gegnerische Ansicht");
        foreach (var level in Enum.GetValues<Difficulty>())
            Require(BattlePlanner.Orders(plain,level).SequenceEqual(BattlePlanner.Orders(hidden,level)) &&
                BattlePlanner.Purchase(plain,level)==BattlePlanner.Purchase(hidden,level),"KI sieht Versteck");
        game.Order(rival,[enemy],OrderKind.Attack);
        Step(game,5);
        Require(Unit(game,side,id)==waiting && Unit(game,rival,enemy).Health==Kind.Infantry.Info().Health &&
            game.Observe(side).Throws.Count==0,"Feuer, Granate oder Gebäude als Auslöser");
        game.Order(rival,[enemy],OrderKind.Advance,point:new(14,8));
        game.Advance();
        var after = game.Observe(side);
        Require(after.Impacts.Any(i=>i.Melee && i.From==Crater && i.At==new Cell(11,8)) && Unit(game,side,id).CanRelease &&
            !after.BayonetActive(Unit(game,side,id)) && game.Observe(rival).Contacts.Any(p=>p.Id==id) &&
            game.Observe(rival).Own.All(p=>p.Id!=enemy),"Nachbarfeld, Nahkampf oder Aufdeckung");
        Require(hidden.Contacts.All(p=>p.Id!=id),"Alte Ansicht verändert");
    }

    private static bool Shot(int seed)
    {
        var game=Game(seed);
        int id=Place(game,Side.Blue,new(15,8));
        game.Order(Side.Blue,[id],OrderKind.Ambush,point:House);
        Step(game,13);
        var squad=Unit(game,Side.Blue,id);
        Require(squad.Garrisoned && squad.Concealed && !squad.Entering,"Einzug oder Tarnung im Haus");
        int target=Place(game,Side.Gold,new(16,9)); // covered neighbour
        int second=Place(game,Side.Gold,new(15,7));
        Require(game.Observe(Side.Gold).Occupant(House)==null,"Besatzung verraten");
        game.Advance();
        var view = game.Observe(Side.Blue);
        var impact = view.Impacts.Single(i=>i.From==House);
        var guard = Unit(game,Side.Blue,id);
        Require(guard.Assignment is AfterAmbush && guard.CanRelease && guard.Garrisoned &&
            !impact.Melee && view.Throws.Count==0 && guard.GrenadeAt==0 &&
            Unit(game,Side.Gold,second).Health==Kind.Infantry.Info().Health,
            "Hauswand, mehrere Ziele oder Granate");
        bool hit = !game.Observe(Side.Gold).Own.Any(p=>p.Id==target);
        Require(hit==impact.Victim.HasValue && (hit || Unit(game,Side.Gold,target).Health==Kind.Infantry.Info().Health),
            "Kein eindeutiges Schussergebnis");
        Step(game,3);
        Require(Unit(game,Side.Blue,id).Assignment==guard.Assignment && !Unit(game,Side.Blue,id).Concealed,
            "Erneute Tarnung");
        return hit;
    }

    private static void Damage(Side side)
    {
        foreach (var site in new[]{Crater,House})
        {
            var game=Game();
            int id=Place(game,side,site with { X=site.X-1 });
            game.Order(side,[id],OrderKind.Ambush,point:site);
            Step(game,13);
            Require(Unit(game,side,id).Concealed,"Vor dem Einschlag noch sichtbar");
            int post=Place(game,side.Other(),site with { Y=1 },Kind.Field);
            game.Order(side.Other(),[post],OrderKind.Barrage,point:site);
            Step(game,Battle.WarningTicks+1);
            var victim=Unit(game,side,id);
            Require(!victim.Concealed && victim.CanRelease && victim.Health<victim.Stats.Health,
                "Flächenschaden hebt Tarnung nicht auf");
            if (site!=House) continue;
            game.StopBarrage(side.Other());
            game.Order(side,[id],OrderKind.Ambush,point:site);
            Step(game,12);
            Require(Unit(game,side,id) is { Garrisoned:true, Concealed:true },"Vorhandene Hausbesatzung");
            game.Order(side.Other(),[post],OrderKind.Barrage,point:site);
            Step(game,Battle.WarningTicks+1);
            Require(!Unit(game,side,id).Garrisoned && game.Observe(side).Ruin(site) &&
                !Unit(game,side,id).Concealed && Unit(game,side,id).CanRelease &&
                !Battle.AmbushSites(game.Observe(side),[id]).ContainsKey(site),"Ruine blieb gültig");
        }
    }

    private static void Match(Scenario map, Side side)
    {
        var session = new Session(map.Create,side,Difficulty.Schwer);
        var id = session.View.Own.Single(p=>p.Kind==Kind.Infantry).Id;
        var site = Battle.AmbushSites(session.View,[id]).Keys.MinBy(c=>c.Distance(map.Base(side)));
        session.Match.SetAutonomy(side,Autonomy.Independent);
        session.Match.Order(side,[id],OrderKind.Ambush,point:site);
        for (int i=0;i<240 && !Unit(session.Match,side,id).Concealed;i++)
            session.Step();
        var guard = Unit(session.Match,side,id);
        Require(guard.Cell==site && guard.Concealed && guard.Duty==null && guard.Response==null,
            $"Gefecht {map.Name} Gräben={map.TrenchVictory} {side}");
    }

    private static void Platoon(Scenario map,Side side)
    {
        var match=new Session(()=>new Battle(map,practice:true),side,Difficulty.Schwer);
        var game=match.Match;
        var ids=match.View.Members(1).Select(p=>p.Id).ToArray();
        var sites=Battle.AmbushSites(match.View,ids);
        var site=sites.Keys.Where(map.Crater).MinBy(c=>c.Distance(map.Base(side)));
        int id=sites[site];
        game.Order(side,ids,OrderKind.Ambush,point:site);
        game.Order(side,ids,OrderKind.Capture,0);
        foreach (var level in Enum.GetValues<Autonomy>())
        {
            game.SetAutonomy(side,level);
            Step(game,4);
            Require(Unit(game,side,id) is { Directed:true, Assignment:AmbushOrder, Duty:null, Response:null },
                $"Zug oder Autonomie {map.Name} {side} {level}");
        }
        Require(match.SwitchSide() && match.View.Contacts.All(p=>p.Assignment==null) && match.SwitchSide() &&
            Unit(game,side,id).Assignment is AmbushOrder,"Seitenwechsel");
        match.Restart();
        Require(match.View.Own.All(p=>p.Assignment==null),"Neustart");
    }
}
