using Redoubt;

internal static class TrainingChecks
{
    // Fixtures for unrelated checks need precise positions and timing.
    // Only the Checks assembly can add deployments outside normal gameplay.
    internal static string? Stage(this Battle game, Side side, Kind kind, Cell cell)
    {
        if (!kind.Trained() && !kind.Artillery() && !kind.Barrier())
            return game.Build(side,kind,cell);
        if (!game.Observe(side).Board.Open(cell) ||
            game.Observe(side).Own.Any(p=>p.Cell==cell))
            return "Ungültiger Testaufbau";
        game.Add(side,kind,cell,game.Tick+kind.Info().BuildTicks);
        return null;
    }

    private static void Require(bool ok, string detail)
    {
        if (!ok) throw new Exception("Kaserne · "+detail);
    }

    public static void Check()
    {
        foreach (var side in Enum.GetValues<Side>())
        {
            var game = Somme.Beaumont.Create();
            BattleView View() => game.Observe(side);
            var site = side == Side.Blue ? new Cell(3,14) : new Cell(game.Map.Board.Width-4,11);
            foreach (var kind in new[]{Kind.Pioneer,Kind.Infantry,Kind.Flame,Kind.Sniper})
                Require(game.Build(side,kind,site)!=null,"Freie Platzierung");
            Require(game.Build(side,Kind.Barracks,site)==null,"Bau");
            int id = View().Own.Single(p=>p.Kind==Kind.Barracks).Id;
            Require(game.Train(side,id,Kind.Pioneer)!=null,"Baustelle bildet aus");
            for (int i=0;i<Kind.Barracks.Info().BuildTicks;i++) game.Advance();
            int balance = View().Supply;
            Require(game.Train(side.Other(),id,Kind.Infantry)!=null && game.Train(side,id,Kind.Nest)!=null &&
                game.Train(side,id,Kind.Flame,0)!=null,"Ungültiger Auftrag");
            Require(game.Train(side,id,Kind.Infantry,10)==null && game.Train(side,id,Kind.Flame,5)==null &&
                game.Train(side,id,Kind.Pioneer,2)==null,"Gemischte Warteschlange");
            var snapshot = View();
            Require(snapshot.Training[id].Count==17 && snapshot.Training[id].Batches.Length==3 &&
                snapshot.Supply==balance-Kind.Infantry.Info().Cost && !game.Observe(side.Other()).Training.ContainsKey(id),
                "Kosten oder verdeckte Aufträge");
            game.Paused=true;
            game.Advance();
            Require(game.Train(side,id,Kind.Flame)!=null && game.Tick==snapshot.Tick,"Pause");
            game.Paused=false;
            int last = id, idle = 0;
            var order = new List<Kind>();
            for(int i=0;i<1150 && View().Training.ContainsKey(id);i++)
            {
                game.Advance();
                var current = View();
                if (current.Training.TryGetValue(id,out var line) && line.ReadyAt==null) idle++;
                foreach(var unit in current.Own.Where(p=>p.Id>last).OrderBy(p=>p.Id))
                {
                    Require(unit.Cell.Distance(site)==1 && unit.Ready(game.Tick),"Austritt");
                    order.Add(unit.Kind);
                    last = unit.Id;
                }
                Require(current.Own.Select(p=>p.Cell).Distinct().Count()==current.Own.Length,"Doppelbelegung");
            }
            Require(idle>0 && order.SequenceEqual(Enumerable.Repeat(Kind.Infantry,10)
                .Concat(Enumerable.Repeat(Kind.Flame,5)).Concat(Enumerable.Repeat(Kind.Pioneer,2))),
                $"{side} Reihenfolge oder Nachschub, {order.Count}/17");
            Require(snapshot.Training[id].Count==17 && !View().Training.ContainsKey(id),"Alte Ansicht");
            Require(game.Build(side,Kind.Sniper,site)==null && game.Train(side,id,Kind.Sniper,4)==null &&
                View().Training[id].Batches.Single()==new Batch(Kind.Sniper,5),"Scharfschützenserie");
            int number = View().Own.Count(p=>p.Kind==Kind.Sniper);
            for (int i=0;i<500 && View().Training.ContainsKey(id);i++) game.Advance();
            Require(View().Own.Count(p=>p.Kind==Kind.Sniper)==number+5,"Scharfschützen fehlen");
            game.Train(side,id,Kind.Pioneer,5);
            game.Train(side,id,Kind.Flame,2);
            Require(game.CancelTraining(side,id,0,false) && View().Training[id].Count==6 &&
                game.CancelTraining(side,id,0,true) && View().Training[id].Current==Kind.Flame,"Storno");
            Require(game.Dismantle(side,id)==null && !View().Training.ContainsKey(id),"Rückbau");
        }
        BlockedDoor();
        Console.WriteLine("Kaserne und gemischte Ausbildung 10 + 5 + 2 bestanden.");
    }

    private static void BlockedDoor()
    {
        const Side side = Side.Blue;
        var game = Somme.Beaumont.Create();
        BattleView View() => game.Observe(side);
        Cell door = new(3,14);
        foreach (var site in new Cell[]{new(3,13),new(1,10)})
            game.Add(side,Kind.Barracks,site,0);
        foreach (var site in new Cell[]{door,new(2,13),new(4,13),new(3,12)})
            game.Add(side,Kind.Wire,site,0);
        var posts = View().Own.Where(p=>p.Kind==Kind.Barracks).ToArray();
        int a=posts[0].Id, b=posts[1].Id;
        Require(game.Build(side,Kind.Infantry,posts[0].Cell)==null &&
            game.Train(side,b,Kind.Pioneer)==null,"Zwei Kasernen");
        int start = View().Supply;
        for (int i=0;i<Kind.Pioneer.Info().BuildTicks;i++) game.Advance();
        Require(View().Training[a].ReadyAt<game.Tick && !View().Training.ContainsKey(b) &&
            View().Own.Any(p=>p.Kind==Kind.Pioneer && p.Cell.Distance(posts[1].Cell)==1),
            "Blockierte Tür behindert zweite Kaserne");
        Require(game.SetRally(side,a,RallyMode.Defend)==null,"Wechsel bei blockierter Tür");
        game.Dismantle(side,View().Own.Single(p=>p.Cell==door).Id);
        game.Advance();
        Require(View().Training.Count==0 && View().Own.Any(p=>p.Kind==Kind.Infantry && p.Cell==door &&
            p.Automatic?.DefendAt==posts[0].Cell) &&
            View().Supply==start+Battle.BaseIncome*Kind.Pioneer.Info().Seconds,"Freigabe der Tür oder doppelte Abbuchung");
    }
}
