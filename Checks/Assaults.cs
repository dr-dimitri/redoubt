using Redoubt;

internal static partial class TrafficChecks
{
    internal static void Assaults(bool details=false)
    {
        int[] times=details ? [1,8,14,20,27,40,65,160,205,255,325] : [20,255];
        var variants=(from map in Somme.PracticeMaps.Concat(Somme.TrenchMaps)
                      from side in Enum.GetValues<Side>()
                      select (map,side)).ToArray();
        foreach (var side in Enum.GetValues<Side>())
        {
            SearchBranches(side);
            AttackNest(side);
            OfficerLoss(side,true);
            OfficerLoss(side,false);
        }
        variants.AsParallel().WithDegreeOfParallelism(4).ForAll(c=>SmallPatrol(c.map,c.side));
        var practice=from entry in variants from step in times select (entry.map,entry.side,step);
        practice.AsParallel().WithDegreeOfParallelism(4).ForAll(c=>PracticeRetreat(c.map,c.side,c.step));
        var combined=from map in Somme.Maps
                     from side in Enum.GetValues<Side>()
                     from tactic in Enum.GetValues<MarchTactic>()
                     from interrupt in new[]{false,true}
                     select (map,side,tactic,interrupt);
        var reports=combined.AsParallel().AsOrdered().WithDegreeOfParallelism(4)
            .Select(c=>StormAndReturn(c.map,c.side,c.tactic,c.interrupt)).ToArray();
        if (details) foreach (var report in reports) Console.WriteLine(report);
        Console.WriteLine($"Grabenangriff · Suche und MG-Angriff auf beiden Seiten, {practice.Count()+reports.Length} "+
            $"Gesamtrückzüge und {variants.Length} zweite Angriffswellen bestanden.");
        var cases=from map in Somme.Maps.Concat(Somme.TrenchMaps)
                  from side in Enum.GetValues<Side>()
                  from dense in new[]{false,true}
                  from defended in new[]{false,true}
                  select (map,side,dense,defended);
        var results=cases.AsParallel().AsOrdered().WithDegreeOfParallelism(4)
            .Select(c=>Assault(c.map,c.side,c.dense,c.defended)).ToArray();
        if (details) foreach (var result in results) Console.WriteLine(result);
        Console.WriteLine($"Grabenangriff · {results.Length} gemeinsame Angriffe mit 32 bis 64 Trupps bestanden.");
    }

    private static string Assault(Scenario map,Side side,bool dense,bool defended)
    {
        // Fill every row of the home front or assemble densely behind it.
        // Leave the normal movement, visibility and combat rules enabled.
        var game=new Battle(map,1916,true,map.Starts.Where(s=>s.Kind==Kind.HQ));
        var home=map.Lines[(int)side];
        var enemy=map.Lines[(int)side.Other()];
        var focus=enemy.Front.Single(c=>c.Y==map.Board.Height/2);
        var section=Battle.TrenchSection(map,side,focus);
        var starts=home.Front.OrderBy(c=>c.Y).ToArray();
        if (dense)
        {
            var centre=home.Behind(starts[starts.Length/2],4);
            starts=map.Board.Cells().Where(c=>map.Board.Open(c) && !map.Headquarters(side).Contains(c) &&
                !home.BeyondFront(c) && !map.Board.Trenches.Contains(c)).OrderBy(c=>c.Distance(centre))
                .Take(Math.Min(section.Length,64)).ToArray();
        }
        foreach (var cell in starts)
            game.Add(side,Kind.Infantry,cell,0);
        Piece[] Defenders()=>game.Observe(side.Other()).Own.Where(p=>p.Kind==Kind.Infantry).ToArray();
        if (defended)
        {
            foreach (var cell in enemy.Front.Where(c=>c.Y%8==4))
                game.Add(side.Other(),Kind.Infantry,cell,0);
            game.Order(side.Other(),Defenders().Select(p=>p.Id),OrderKind.Hold);
        }
        var posts=Defenders().ToDictionary(p=>p.Id,p=>p.Cell);

        Piece[] Group()=>game.Observe(side).Own.Where(p=>p.Kind==Kind.Infantry).ToArray();
        var title=$"{map.Name} {(map.TrenchVictory ? "Gräben" : "HQ")} {side} "+
            $"{(dense ? "Block" : "Front")} {(defended ? "verteidigt" : "frei")}";
        game.Order(side,Group().Select(p=>p.Id),OrderKind.Assault,point:focus);
        var before=Group().ToDictionary(p=>p.Id);
        Check(before.Count>=32 && before.Values.All(p=>p.Assignment is TrenchOrder && p.Target is Cell end &&
            section.Contains(end)) && before.Values.DistinctBy(p=>p.Target).Count()==before.Count,
            title+" · fehlende oder doppelte Sturmziele");
        var last=before.Values.ToDictionary(p=>p.Id,p=>p.Cell);
        while (game.Tick<480 && before.Values.Any(p=>p.Assignment!=null))
        {
            game.Advance();
            var group=Group();
            if (defended)
                Check(Defenders().All(p=>posts[p.Id]==p.Cell && group.All(a=>a.Cell!=p.Cell)),
                    title+" · Verteidiger verdrängt");
            Check(SeparateStops(group,game.Tick),title+" · Doppelbelegung");
            foreach (var p in group)
            {
                var old=before[p.Id];
                if (old.Cell==p.Cell) continue;
                Check(old.MoveAt<=game.Tick && p.MoveAt==game.Tick+map.TravelTicks(old.Cell,p.Cell) &&
                    map.Board.Adjacent(old.Cell,p.Cell) && (!map.Board.Trenches.Contains(old.Cell) ||
                    map.Board.Trenches.Contains(p.Cell) || map.Board.Ladders.Contains(old.Cell)),
                    title+" · unerlaubter Schritt");
                Check(last[p.Id]!=p.Cell || section.Contains(old.Cell),
                    $"{title} · Trupp {p.Id} kehrt bei Schritt {game.Tick} nach {p.Cell} zurück");
                last[p.Id]=old.Cell;
            }
            before=group.ToDictionary(p=>p.Id);
        }
        int losses=starts.Length-before.Count;
        Check(defended ? posts.Count==4 && Defenders().Length==0 && before.Count>0 : losses==0,
            title+" · Gegner nicht bekämpft oder unerwartete Verluste");
        Check(before.Values.All(p=>p.Assignment==null && p.Target==null && p.Passage==null && section.Contains(p.Cell)),
            title+" · Angriff steckengeblieben");
        int arrival=game.Tick;
        Step(game,side,20);
        Check(Group().Length==before.Count && Group().All(p=>before[p.Id].Cell==p.Cell),
            title+" · Unruhe nach Ankunft");
        return $"{title} · {before.Count}/{starts.Length} im Graben · Verluste {losses} · Schritt {arrival}";
    }
}
