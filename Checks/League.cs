using Redoubt;

// Compare the actual real-time simulation. Each pair plays both sides
// with identical seeds, independently of the older time-limited test field.
internal static class League
{
    // A null opponent uses the fixed player opening and level four.
    private record Pair(Scenario Map, Difficulty Profile, Difficulty? Opponent, Side Side, int Seed)
    {
        public string Description => $"{Profile}/{Opponent?.ToString() ?? "Eigenständig"}";
    }
    private record Result(Pair Pair, string Outcome, int Tick, int Difference, int Changes);

    public static void Run(int seeds, string series, TargetEvaluator? model,IReadOnlySet<OpponentGroup>? groups)
    {
        if (seeds < 1) throw new ArgumentOutOfRangeException(nameof(seeds));
        bool mirrored = series=="--spiegel", player = series=="--autonomie";
        var profiles = Enum.GetValues<Difficulty>();
        var games = from map in Somme.Maps.Concat(Somme.TrenchMaps)
                    where series=="--liga" || map.TrenchVictory
                    from profile in profiles
                    from other in profiles
                    where mirrored || player ? profile==other : other<profile
                    from side in Enum.GetValues<Side>()
                    where !mirrored || model!=null || side==Side.Blue
                    from seed in Enumerable.Range(1916,seeds)
                    select new Pair(map,profile,player ? null : other,side,seed);

        var results = games.AsParallel().AsOrdered().WithDegreeOfParallelism(4).Select(p=>
            Play(p,p.Opponent!=null && groups?.Contains(new(p.Map,p.Profile,p.Side))==true ? null : model)).ToArray();
        foreach (var result in results)
        {
            var p = result.Pair;
            Console.WriteLine($"{p.Seed} {p.Map.Name} {(p.Map.TrenchVictory ? "Gräben" : "HQ")} " +
                $"{p.Side} {p.Description} {result.Outcome} T={result.Tick} " +
                $"Differenz={result.Difference} Wechsel={result.Changes}");
        }
        foreach (var set in results.GroupBy(r=>(mirrored ? r.Pair.Map.Name : r.Pair.Map.TrenchVictory ? "Gräben" : "HQ",
            r.Pair.Description)))
        {
            var (name,description) = set.Key;
            Console.WriteLine($"Bilanz {name} {description}   " +
                $"S {set.Count(r=>r.Outcome=="Sieg")}   U {set.Count(r=>r.Outcome=="Unentschieden")}   " +
                $"N {set.Count(r=>r.Outcome=="Niederlage")}   offen {set.Count(r=>r.Outcome=="offen")}   " +
                $"Ø Differenz {set.Average(r=>r.Difference):F1}   Ø Sekunden {set.Average(r=>r.Tick)/Battle.TicksPerSecond:F1}");
        }
        if (results.Any(r=>r.Outcome=="offen"))
            throw new InvalidOperationException("Partien ohne Entscheidung innerhalb von 15 Minuten");
    }

    private static Result Play(Pair pair,TargetEvaluator? model)
    {
        var match = new Battle(pair.Map,pair.Seed);
        // The autonomy series reports the computer's outcome. Only its
        // opponent uses the fixed player opening and delegated target choice.
        if (model!=null) match.SetTargetEvaluator(pair.Opponent==null ? pair.Side.Other() : pair.Side,model);
        int changes = 0;
        var last = new Dictionary<int,Duty>();
        while (!match.Finished && match.Tick < 900*Battle.TicksPerSecond)
        {
            if (pair.Opponent is Difficulty other)
            {
                // Fixed order independent of the profile being evaluated.
                BattlePlanner.Play(match,Side.Blue,pair.Side==Side.Blue ? pair.Profile : other);
                BattlePlanner.Play(match,Side.Gold,pair.Side==Side.Gold ? pair.Profile : other);
            }
            else
            {
                PlayerOpening(match,pair.Side.Other());
                BattlePlanner.Play(match,pair.Side,pair.Profile);
            }
            match.Advance();
            if (match.Tick % Battle.TicksPerSecond != 0) continue;
            foreach (var unit in match.Observe(pair.Side).Own)
                if (unit.Duty is Duty duty)
                {
                    if (last.TryGetValue(unit.Id,out var prior) && prior != duty) changes++;
                    last[unit.Id] = duty;
                }
        }
        var end = match.Observe(pair.Side);
        int Health(IEnumerable<Piece> units) => units.SingleOrDefault(p=>p.Kind==Kind.HQ)?.Health ?? 0;
        int difference = pair.Map.TrenchVictory ? end.Score-end.RivalScore : Health(end.Own)-Health(end.Contacts);
        return new(pair,end.Finished ? end.Outcome : "offen",match.Tick,difference,changes);
    }

    // Same player-managed economy for both the autonomous and directed series.
    internal static void PlayerOpening(Battle match, Side side, Autonomy level = Autonomy.Independent)
    {
        if (match.Tick==0)
        {
            match.SetAutonomy(side,level);
            var view = match.Observe(side);
            var home = match.Map.Base(side);
            var site = view.Board.Cells().Where(c=>Battle.PlacementError(view,Kind.Barracks,c)==null)
                .MinBy(c=>c.Distance(home with { Y=home.Y+2 }));
            if (match.Build(side,Kind.Barracks,site) is string failure)
                throw new InvalidOperationException(failure);
        }
        if (match.Tick!=Kind.Barracks.Info().BuildTicks)
            return;
        var post = match.Observe(side).Own.Single(p=>p.Kind==Kind.Barracks);
        foreach (var kind in new[] { Kind.Infantry,Kind.Sniper,Kind.Infantry,Kind.Flame })
            if (match.Train(side,post.Id,kind,kind==Kind.Infantry ? 5 : 3) is string error)
                throw new InvalidOperationException(error);
    }
}
