using Redoubt;

// Keep the opening, order schedule and targets independent of the level.
// The only information used to pick reinforcements is the player's own roster.
internal static class Interventions
{
    private record Trial(Scenario Map, Side Player, Difficulty Opponent, Autonomy Level, bool All, int Seed)
    {
        internal string Schedule => All ? "Jeder" : "20s";
    }
    private record Result(Trial Trial, string Outcome, int? First, int? FirstOwn, int Changes,
        int Attempts, int Accepted, string Points);

    public static void Run(int seeds,TargetEvaluator? model)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(seeds,1);
        var trials = from map in Somme.TrenchMaps
                     from player in Enum.GetValues<Side>()
                     from opponent in Enum.GetValues<Difficulty>()
                     from level in Enum.GetValues<Autonomy>()
                     from all in new[] { false, true }
                     from seed in Enumerable.Range(1916,seeds)
                     select new Trial(map,player,opponent,level,all,seed);
        var results = trials.AsParallel().AsOrdered().WithDegreeOfParallelism(4).Select(t=>Play(t,model)).ToArray();
        foreach (var r in results)
        {
            var t = r.Trial;
            Console.WriteLine($"{t.Seed} {t.Map.Name} {t.Player} {t.Opponent} {t.Level} {t.Schedule} {r.Outcome} " +
                $"Erste={r.First?.ToString() ?? "-"} Eigene={r.FirstOwn?.ToString() ?? "-"} " +
                $"Besitzwechsel={r.Changes} Aufträge={r.Accepted}/{r.Attempts} {r.Points}");
        }
        foreach (var group in results.GroupBy(r=>(r.Trial.Level,r.Trial.Opponent,r.Trial.Schedule)))
            Console.WriteLine($"Bilanz {group.Key.Level} gegen {group.Key.Opponent} {group.Key.Schedule} " +
                $"S {group.Count(r=>r.Outcome=="Sieg")} U {group.Count(r=>r.Outcome=="Unentschieden")} " +
                $"N {group.Count(r=>r.Outcome=="Niederlage")} Übernahmen {group.Sum(r=>r.Changes)} " +
                $"Aufträge {group.Sum(r=>r.Accepted)}/{group.Sum(r=>r.Attempts)}");
    }

    private static Result Play(Trial t,TargetEvaluator? model)
    {
        var session = new Session(()=>new Battle(t.Map,t.Seed),t.Player,t.Opponent);
        var battle = session.Match;
        if (model!=null) battle.SetTargetEvaluator(t.Player,model);
        var sent = new HashSet<int>();
        int changes = 0, accepted = 0;
        int? first = null, firstOwn = null;
        var view = session.View;
        void Send(Piece unit, int zone)
        {
            sent.Add(unit.Id);
            var feedback = battle.Order(t.Player,[unit.Id],OrderKind.Capture,zone);
            view = session.View;
            var ordered = view.Own.Single(p=>p.Id==unit.Id);
            if (ordered.Assignment is { Kind:OrderKind.Capture } order && order.ReferenceId==zone &&
                ordered.Duty==null && ordered.Response==null && ordered.Automatic==null)
                accepted++;
            else if (ordered!=unit || feedback!="Kein freier Platz an der Kontrollzone")
                throw new InvalidOperationException($"{t} · Schritt {view.Tick} · {unit.Id} · {feedback}");
        }
        while (!view.Finished && view.Tick<900*Battle.TicksPerSecond)
        {
            League.PlayerOpening(battle,t.Player,t.Level);
            if (view.Tick==0 || t.All)
            {
                foreach (var unit in view.Own.Where(p=>p.Kind.GroundTroop() && p.Ready(view.Tick) && !sent.Contains(p.Id))
                             .OrderBy(p=>p.Id))
                    Send(unit,sent.Count%view.Control.Length);
            }
            else if (view.Tick<=7*Interval && view.Tick%Interval==0 &&
                view.Own.Where(p=>p.Kind.GroundTroop() && p.Ready(view.Tick) && !sent.Contains(p.Id))
                    .MaxBy(p=>p.Id) is Piece next)
                Send(next,(view.Tick/Interval-1)%view.Control.Length);

            var previous = view;
            session.Step();
            view = session.View;
            foreach (var unit in previous.Own)
            {
                if (unit.Assignment is not { Kind:OrderKind.Capture } order ||
                    view.Control[order.ReferenceId]==t.Player) continue;
                var now = view.Own.FirstOrDefault(p=>p.Id==unit.Id);
                if (now!=null && (now.Assignment!=order || now.Duty!=null || now.Response!=null))
                    throw new InvalidOperationException($"{t} · Schritt {view.Tick} · Auftrag {order} für {unit.Id} übergangen");
            }
            for (int i=0; i<view.Control.Length; i++)
                if (view.Control[i]!=previous.Control[i])
                {
                    first ??= view.Tick;
                    if (view.Control[i]==t.Player) firstOwn ??= view.Tick;
                    if (previous.Control[i]!=null) changes++;
                }
        }
        if (!view.Finished || accepted==0)
            throw new InvalidOperationException($"{t} · Keine Entscheidung oder kein bestätigter Auftrag");
        var points = view.Points.Select((p,i)=>$"{(char)('A'+i)}={p}/{view.RivalPoints[i]}");
        return new(t,view.Outcome,first,firstOwn,changes,sent.Count,accepted,string.Join(' ',points));
    }

    private const int Interval = 20*Battle.TicksPerSecond;
}
