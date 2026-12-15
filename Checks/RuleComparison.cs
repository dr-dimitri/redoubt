using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text.Json;
using Redoubt;

// Keep the opponent and the order of the two planners fixed. Only the
// observed side changes between the two runs of a case.
internal static class RuleComparison
{
    private record Trial(Scenario Map, Difficulty Profile, int Seed, Side Side, bool Delegated, bool Revised);

    internal static void Run(string[] args)
    {
        if (args.Length!=3 || !int.TryParse(args[1],out int start) || start<20000 ||
            start%20 is not (16 or 18) || !int.TryParse(args[2],out int count) || count<=0 || count%2!=0)
            throw new ArgumentException("--regelvergleich Startwert (Rest 16 oder 18 bei Division durch 20) gerade_Anzahl");
        var trials=from n in Enumerable.Range(0,count)
                   let seed=checked(start+n/2*20+n%2)
                   from map in Somme.Maps.Concat(Somme.TrenchMaps)
                   from profile in Enum.GetValues<Difficulty>()
                   from side in Enum.GetValues<Side>()
                   from delegated in new[]{ false,true }
                   from revised in new[]{ false,true }
                   select new Trial(map,profile,seed,side,delegated,revised);
        foreach (var row in trials.AsParallel().AsOrdered().WithDegreeOfParallelism(8).Select(Play))
            Console.WriteLine(row);
    }

    internal static ImmutableArray<float> Previous(TargetChoice choice)
    {
        // The ordinary site precedes an optional extra site in the same zone.
        return [..choice.Options.Select(o=>o.Zone==choice.RankedZone ? 1f : 0f)];
    }

    private static string Play(Trial t)
    {
        var match=new Battle(t.Map,t.Seed);
        var feedback=new SelfPlay.Feedback();
        using var trace=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var behaviour=new SelfPlay.Behaviour(trace,feedback);
        match.SetTargetEvaluator(t.Side.Other(),Previous);
        if (!t.Revised) match.SetTargetEvaluator(t.Side,Previous);
        match.RecordTarget=(choice,index)=>
        {
            if ((choice.Side!=t.Side || !t.Revised) && choice.Options[index].Zone!=choice.RankedZone)
                throw new InvalidOperationException($"Ursprüngliches Ziel fehlt {t}");
            if (choice.Side==t.Side) feedback.Observe(choice,index);
        };
        while (!match.Finished && match.Tick<14400)
        {
            if (t.Delegated)
            {
                League.PlayerOpening(match,t.Side);
                BattlePlanner.Play(match,t.Side.Other(),t.Profile);
            }
            else
            {
                BattlePlanner.Play(match,Side.Blue,t.Profile);
                BattlePlanner.Play(match,Side.Gold,t.Profile);
            }
            match.Advance();
            behaviour.Count(match,t.Side);
        }
        if (!match.Finished) throw new InvalidOperationException($"Offene Partie {t}");
        return JsonSerializer.Serialize(new
        {
            t.Seed, t.Map.Name, t.Map.TrenchVictory, Profile=t.Profile.ToString(), Side=t.Side.ToString(),
            t.Delegated, t.Revised, match.Observe(t.Side).Outcome, match.Tick, Behaviour=behaviour,
            Feedback=feedback, Trajectory=Convert.ToHexString(trace.GetHashAndReset())
        });
    }
}
