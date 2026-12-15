using System.Collections.Immutable;
using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Redoubt;

// One request per bounded block. The coordinator publishes a block only
// after all its games and (for training) its optimiser update have finished.
internal static class SelfPlay
{
    private static readonly JsonSerializerOptions json=new() { Converters={new JsonStringEnumConverter()} };
    private sealed record Job(int Pair,Side Side,int Seed,int PolicySeed,int Map,bool Trenches,
        Difficulty Profile,Difficulty RivalProfile,bool Delegated,string Model,string Rival,bool Explore,
        SampleSet Set,string? Lesson,int Version,bool Unbound,bool NoOpponent);

    private sealed record Block(Job[] Games,Dictionary<string,Network> Models,int Workers,
        int MaxTicks,long BytesPerGame,int MemoryMiB);

    // The development worker uses the same two affine layers and tanh as
    // the trainer. No runtime, model files or dependencies enter the game.
    private sealed record Network(int Version,string[] Features,float[][] Hidden,float[] Bias,
        float[][] Heads,float[] Offset)
    {
        public void Validate()
        {
            if (Version!=TargetChoice.Version || !TargetChoice.Features.SequenceEqual(Features) ||
                Hidden.Length!=16 || Bias.Length!=16 || Hidden.Any(row=>row.Length!=Features.Length) ||
                Heads.Length!=2 || Offset.Length!=2 || Heads.Any(row=>row.Length!=16) ||
                Hidden.Concat(Heads).Append(Bias).Append(Offset).SelectMany(row=>row).Any(x=>!float.IsFinite(x)))
                throw new InvalidDataException("Ungültiges Netz oder Eingabeschema.");
        }

        public (float Logit,float Value) Predict(TargetOption option)
        {
            Span<float> hidden=stackalloc float[16];
            for (int i=0;i<hidden.Length;i++)
                hidden[i]=MathF.Tanh(Dot(option.Input.AsSpan(),Hidden[i],Bias[i]));
            return (Dot(hidden,Heads[0],Offset[0]),MathF.Tanh(Dot(hidden,Heads[1],Offset[1])));
        }

        private static float Dot(ReadOnlySpan<float> input,float[] weights,float bias)
        {
            for (int i=0;i<input.Length;i++) bias+=input[i]*weights[i];
            return bias;
        }
    }

    // The regression series use the same frozen scorer as collect, without sampling.
    internal static TargetEvaluator LoadEvaluator(string path)
    {
        var bytes=File.ReadAllBytes(path);
        var network=JsonSerializer.Deserialize<Network>(bytes,json) ??
            throw new InvalidDataException("Leere Gewichte.");
        network.Validate();
        Console.WriteLine($"Gewichte SHA-256 {Convert.ToHexStringLower(SHA256.HashData(bytes))}");
        return choice=>
        {
            ImmutableArray<float> scores=[..choice.Options.Select(o=>network.Predict(o).Logit)];
            if (choice.Select(scores)<0)
                throw new InvalidDataException($"Ungültige Bewertung für {choice.Unit} bei Schritt {choice.Tick}");
            return scores;
        };
    }

    private sealed class Trace(Block block,Job job,Stream log,FileStream file)
    {
        private readonly Random random=new(job.PolicySeed);
        private float[]? probabilities;
        private float value;
        public int Count, ModelDecisions, RivalDecisions, Alternatives, Deviations, Waits;
        public double InferenceMs, WriteMs;

        private string Actor(Side side) => side==job.Side ? job.Model : job.Rival;

        public ImmutableArray<float> Evaluate(TargetChoice choice)
        {
            long start=Stopwatch.GetTimestamp();
            var actor=Actor(choice.Side);
            var model=block.Models[actor];
            var scores=new float[choice.Options.Length];
            value=0;
            for (int i=0;i<scores.Length;i++)
            {
                var (logit,estimate)=model.Predict(choice.Options[i]);
                scores[i]=logit;
                value+=estimate/scores.Length;
            }
            float maximum=scores.Max();
            probabilities=scores.Select(x=>MathF.Exp(x-maximum)).ToArray();
            float total=probabilities.Sum();
            for (int i=0;i<scores.Length;i++) probabilities[i]/=total;
            if (job.Explore && actor=="current")
            {
                double draw=random.NextDouble();
                int selected=0;
                while (selected<scores.Length-1 && (draw-=probabilities[selected])>0) selected++;
                Array.Clear(scores);
                scores[selected]=1;
            }
            InferenceMs+=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            return [..scores];
        }

        public void Record(TargetChoice choice,int selected)
        {
            long start=Stopwatch.GetTimestamp();
            string actor=Actor(choice.Side);
            if (selected<0 || choice.Options.Any(o=>o.Input.Length!=TargetChoice.Features.Length))
                throw new InvalidDataException("Ungültige Bewertung.");
            bool model=actor!="classic";
            if (choice.Side==job.Side)
            {
                if (model) ModelDecisions++;
                if (choice.Options.Any(o=>o.Zone>=0 && o.Zone!=choice.Options[choice.Reference].Zone))
                    Alternatives++;
                if (selected!=choice.Reference) Deviations++;
                if (choice.Options[selected].Zone<0) Waits++;
            }
            else if (model) RivalDecisions++;
            Count++;
            JsonSerializer.Serialize(log,new { Choice=choice, Actor=actor, Selected=selected,
                Probabilities=model ? probabilities : null, Value=model ? (float?)value : null },json);
            log.WriteByte((byte)'\n');
            WriteMs+=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            if (file.Position>block.BytesPerGame)
                throw new IOException("Speicherplatz für die Partie überschritten.");
        }
    }

    private sealed class Behaviour(IncrementalHash trajectory)
    {
        private readonly Dictionary<int,int> last=[];
        private readonly HashSet<int> arrived=[];
        public int Changes { get; private set; }
        public int IdleTicks { get; private set; }
        public int FreeTicks { get; private set; }
        public int? FirstArrival { get; private set; }
        public int Reached => arrived.Count;

        public void Count(BattleView view)
        {
            // Fingerprint positions, health, destinations and points after
            // every regular step. Never feed this audit trail to the actor.
            Span<int> state=stackalloc int[9];
            state[0]=view.Tick;
            state[1]=view.Score;
            state[2]=view.RivalScore;
            state[3]=view.Supply;
            trajectory.AppendData(System.Runtime.InteropServices.MemoryMarshal.AsBytes(state[..4]));
            foreach (var p in view.Own)
            {
                state[1]=p.Id;
                state[2]=p.Cell.X;
                state[3]=p.Cell.Y;
                state[4]=p.Health;
                state[5]=p.Target?.X ?? -1;
                state[6]=p.Target?.Y ?? -1;
                state[7]=p.Duty?.Zone ?? -1;
                state[8]=(int)p.Kind;
                trajectory.AppendData(System.Runtime.InteropServices.MemoryMarshal.AsBytes(state));
                if (!p.Kind.GroundTroop() || p.Kind.SupportRole() || !p.Ready(view.Tick) || p.Directed ||
                    p.PlatoonNumber!=null || p.Response!=null || p.CanRelease || p.Garrisoned || p.Repairing!=null)
                    continue;
                FreeTicks++;
                if (p.Duty is {Kind:DutyKind.Zone} duty)
                {
                    if (last.TryGetValue(p.Id,out int previous) && previous!=duty.Zone) Changes++;
                    last[p.Id]=duty.Zone;
                    if (view.Map.Zones[duty.Zone].Contains(p.Cell))
                    {
                        FirstArrival??=view.Tick;
                        arrived.Add(p.Id);
                    }
                }
                else if (p.Target==null && p.Duty==null) IdleTicks++;
            }
        }
    }

    private static object Play(Block block,Job job,int number)
    {
        var clock=Stopwatch.StartNew();
        string path=$"{number:D4}.jsonl.gz";
        try
        {
            if (job.Explore && job.Set!=SampleSet.Training)
                throw new ArgumentException("Exploration nur im Training.");
            Session? exercise=null;
            if (job.Lesson!=null)
            {
                var start=new LessonStart(job.Lesson,job.Version,job.Side,job.Seed,LessonMode.Challenge,
                    job.NoOpponent ? null : job.RivalProfile,Autonomy.Independent,Source:RunSource.Simulation,
                    Unbound:job.Unbound);
                var lesson=LessonBook.Open(start);
                if (lesson.Set!=job.Set || !job.Delegated)
                    throw new ArgumentException("Falsche Teilmenge oder Rolle.");
                exercise=new Session(lesson);
            }
            else if (job.Seed<20000 || job.Set!=((job.Seed%20) switch
                { <16=>SampleSet.Training, <18=>SampleSet.Validation, _=>SampleSet.Test }))
                throw new ArgumentException("Reservierter Startwert oder falsche Teilmenge.");

            var match=exercise?.Match ?? new Battle((job.Trenches ? Somme.TrenchMaps : Somme.Maps)[job.Map],job.Seed);
            using var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write);
            using var log=new GZipStream(file,CompressionLevel.Fastest,true);
            var trace=new Trace(block,job,log,file);
            match.RecordTarget=trace.Record;
            if (job.Model!="classic") match.SetTargetEvaluator(job.Side,trace.Evaluate);
            if (job.Rival!="classic") match.SetTargetEvaluator(job.Side.Other(),trace.Evaluate);
            using var trajectory=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var behaviour=new Behaviour(trajectory);
            int limit=exercise?.Attempt!.Lesson.Limit ?? block.MaxTicks;
            while (!(exercise?.Ended ?? match.Finished) && match.Tick<limit)
            {
                if (exercise!=null) exercise.Step();
                else
                {
                    if (job.Delegated)
                    {
                        League.PlayerOpening(match,job.Side);
                        BattlePlanner.Play(match,job.Side.Other(),job.RivalProfile);
                    }
                    else
                    {
                        BattlePlanner.Play(match,Side.Blue,job.Side==Side.Blue ? job.Profile : job.RivalProfile);
                        BattlePlanner.Play(match,Side.Gold,job.Side==Side.Gold ? job.Profile : job.RivalProfile);
                    }
                    match.Advance();
                }
                behaviour.Count(match.Observe(job.Side));
                if (match.Tick%128==0 && Math.Max(Environment.WorkingSet,GC.GetTotalMemory(false))>
                    (long)block.MemoryMiB*1024*1024)
                    throw new InvalidOperationException("Speichergrenze des Simulationslaufs überschritten.");
            }
            var end=match.Observe(job.Side);
            int Health(IEnumerable<Piece> units) => units.SingleOrDefault(p=>p.Kind==Kind.HQ)?.Health ?? 0;
            int own=match.Map.TrenchVictory ? end.Score : Health(end.Own);
            int rival=match.Map.TrenchVictory ? end.RivalScore : Health(end.Contacts);
            bool completed=exercise?.Ended ?? match.Finished;
            // This terminal label is never part of a decision. Exercises without
            // a regular outcome use only observed possession or arrival time.
            double reward=end.Outcome switch
            {
                "Sieg"=>1, "Niederlage"=>-1, "Unentschieden"=>0,
                _ when job.Lesson==LessonBook.Route=>behaviour.FirstArrival is int at ? 1.0-at/(double)limit : -1,
                _=> (end.Control.Count(c=>c==job.Side)-end.Control.Count(c=>c==job.Side.Other()))/(double)end.Control.Length
            };
            var result=new { Status=completed ? "done" : "timeout", Job=job, match.Map.Name, match.Tick,
                Trajectory=Convert.ToHexString(trajectory.GetHashAndReset()), match.Map.TrenchVictory,
                Early=end.EarlySpecialists, end.Outcome, Own=own, Rival=rival, Exercise=exercise?.Result?.State,
                Reward=completed ? (double?)reward : null, Behaviour=behaviour, trace.Count,trace.ModelDecisions,
                trace.RivalDecisions,trace.Alternatives,trace.Deviations,trace.Waits };
            JsonSerializer.Serialize(log,new { Result=result },json);
            log.Dispose();
            if (file.Position>block.BytesPerGame) throw new IOException("Partie überschreitet Platzgrenze.");
            return new { Result=result, File=path, Bytes=file.Position, trace.InferenceMs, trace.WriteMs,
                TotalMs=clock.Elapsed.TotalMilliseconds };
        }
        catch (Exception e)
        {
            return new { Result=new { Status="error",Job=job,Error=e.Message } };
        }
    }

    internal static void Run()
    {
        var block=JsonSerializer.Deserialize<Block>(Console.In.ReadToEnd(),json)!;
        if (block.Workers is <1 or >16 || block.Games.Length>256 || block.MaxTicks<1)
            throw new ArgumentException("Blockgröße, Zeitgrenze oder Parallelität ungültig.");
        foreach (var model in block.Models.Values) model.Validate();
        var results=new object[block.Games.Length];
        Parallel.For(0,results.Length,new ParallelOptions { MaxDegreeOfParallelism=block.Workers },
            i=>results[i]=Play(block,block.Games[i],i));
        using var process=Process.GetCurrentProcess();
        Console.WriteLine(JsonSerializer.Serialize(new { TargetChoice.Version,TargetChoice.Features,Games=results,
            PeakBytes=process.PeakWorkingSet64 },json));
    }
}
