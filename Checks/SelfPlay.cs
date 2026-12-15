using System.Collections.Immutable;
using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.InteropServices;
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
        int MaxTicks,long BytesPerGame,int MemoryMiB,string Directory=".",bool LongFirst=false,bool Binary=false,
        bool Study=false)
    {
        // The training transport uses the learner's schema. Diagnostic logs
        // retain all observations even when replaying an older reference.
        public int Schema => Binary || Games.Any(j=>j.Explore) ? Models["current"].Version :
            Study || Models.Values.Any(m=>m.Version==TargetChoice.Version) ? TargetChoice.Version : 1;
    }

    // Schema 1 uses the original prefix, including for the frozen #30 baseline.
    private sealed record Network(int Version,string[] Features,float[][] Hidden,float[] Bias,
        float[][] Heads,float[] Offset,float[][]? Middle=null,float[]? MiddleBias=null)
    {
        public void Validate()
        {
            if (!TargetChoice.Schema(Version).SequenceEqual(Features) ||
                Hidden.Length!=(Middle==null ? 16 : 64) || Bias.Length!=Hidden.Length ||
                Hidden.Any(row=>row.Length!=Features.Length) ||
                (Middle==null ? MiddleBias!=null : Middle.Length!=32 || MiddleBias?.Length!=32 ||
                    Middle.Any(row=>row.Length!=64)) ||
                Heads.Length!=2 || Offset.Length!=2 || Heads.Any(row=>row.Length!=(Middle==null ? 16 : 32)) ||
                Hidden.Concat(Middle ?? []).Concat(Heads).Append(Bias).Append(MiddleBias ?? []).Append(Offset)
                    .SelectMany(row=>row).Any(x=>!float.IsFinite(x)))
                throw new InvalidDataException("Ungültiges Netz oder Eingabeschema.");
        }

        public (float Logit,float Value) Predict(TargetOption option)
        {
            Span<float> hidden=stackalloc float[Hidden.Length];
            for (int i=0;i<hidden.Length;i++)
                hidden[i]=MathF.Tanh(Dot(option.Input.AsSpan(),Hidden[i],Bias[i]));
            if (Middle!=null)
            {
                Span<float> intermediate=stackalloc float[32];
                for (int i=0;i<intermediate.Length;i++)
                    intermediate[i]=MathF.Tanh(Dot(hidden,Middle[i],MiddleBias![i]));
                return (Dot(intermediate,Heads[0],Offset[0]),MathF.Tanh(Dot(intermediate,Heads[1],Offset[1])));
            }
            return (Dot(hidden,Heads[0],Offset[0]),MathF.Tanh(Dot(hidden,Heads[1],Offset[1])));
        }

        private static float Dot(ReadOnlySpan<float> input,float[] weights,float bias)
        {
            for (int i=0;i<weights.Length;i++) bias+=input[i]*weights[i];
            return bias;
        }
    }

    // The regression series use the same frozen scorer as collect, without sampling.
    internal static TargetEvaluator LoadEvaluator(string path,string? manifest,out IReadOnlySet<OpponentGroup>? groups)
    {
        var bytes=File.ReadAllBytes(path);
        var network=JsonSerializer.Deserialize<Network>(bytes,json) ??
            throw new InvalidDataException("Leere Gewichte.");
        network.Validate();
        string hash=Convert.ToHexStringLower(SHA256.HashData(bytes));
        groups=null;
        if (manifest!=null)
        {
            using var doc=JsonDocument.Parse(File.ReadAllBytes(manifest));
            var meta=doc.RootElement;
            if (meta.GetProperty("WeightsSHA256").GetString()!=hash)
                throw new InvalidDataException("Gewichte und Manifest passen nicht zusammen.");
            groups=OpponentGroup.Parse(meta.GetProperty("ClassicalGroups").EnumerateArray().Select(p=>p.GetString()));
            if (groups.Count>0 && meta.GetProperty("Configuration").GetProperty("design").GetProperty("Role")
                .GetString()!="opponent") throw new InvalidDataException("Falsche Rolle für Rückfallgruppen.");
        }
        Console.WriteLine($"Gewichte SHA-256 {hash}");
        return choice=>
        {
            ImmutableArray<float> scores=[..choice.Options.Select(o=>network.Predict(o).Logit)];
            if (choice.Select(scores)<0)
                throw new InvalidDataException($"Ungültige Bewertung für {choice.Unit} bei Schritt {choice.Tick}");
            return scores;
        };
    }

    // Extra audit counters never cross the boundary to a player or model.
    internal sealed class Feedback
    {
        public int Avoidable { get; private set; }
        public int Timely { get; private set; }
        public int Stuck { get; private set; }
        public int LongIdle { get; private set; }
        public int Choices { get; private set; }
        private readonly Dictionary<int,(int Tick,int Duration)> idle=[];

        public void Idle(int id,int tick)
        {
            int duration=idle.TryGetValue(id,out var prior) && prior.Tick==tick-1 ? prior.Duration+1 : 1;
            idle[id]=(tick,duration);
            if (duration>20) LongIdle++;
        }

        public void Observe(TargetChoice choice,int selected)
        {
            Choices++;
            var next=choice.Options[selected];
            foreach (var old in choice.Options)
            {
                if (old.Input[18]==0) continue; // same_zone
                bool stalled=old.Input[26]>=1;
                if (next.Zone<0 || next.Zone==old.Zone)
                {
                    if (stalled) Stuck++;
                }
                else if (stalled || next.Input[12]>0 && next.Input[14]<0 ||
                    old.Input[23]==0 && next.Input[23]>0) Timely++;
                else if (old.Input[17]==0) Avoidable++;
                return;
            }
        }
    }

    private sealed class Trace(Block block,Job job,Stream log,FileStream file,IncrementalHash decisions,Feedback? feedback)
    {
        private readonly Random random=new(job.PolicySeed);
        private readonly int width=TargetChoice.Schema(block.Schema).Length;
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
                feedback?.Observe(choice,selected);
                if (model) ModelDecisions++;
                if (choice.Options.Any(o=>o.Zone>=0 && o.Zone!=choice.Options[choice.Reference].Zone))
                    Alternatives++;
                if (selected!=choice.Reference) Deviations++;
                if (choice.Options[selected].Zone<0) Waits++;
            }
            else if (model) RivalDecisions++;
            Count++;
            // Same fingerprint for both formats, including non-learning actors.
            Span<int> key = stackalloc int[] { choice.Tick,(int)choice.Side,choice.Unit,choice.Reference,
                selected,choice.Options.Length,(int)choice.Difficulty,choice.Delegated ? 1 : 0 };
            decisions.AppendData(MemoryMarshal.AsBytes(key));
            foreach (var option in choice.Options)
            {
                key[0]=option.Zone;
                key[1]=option.Goal.X;
                key[2]=option.Goal.Y;
                key[3]=option.TravelTicks;
                decisions.AppendData(MemoryMarshal.AsBytes(key[..4]));
                decisions.AppendData(MemoryMarshal.AsBytes(option.Input.AsSpan()[..width]));
            }
            if (!block.Binary)
            {
                if (width!=TargetChoice.Features.Length)
                    choice=choice with { Options=[..choice.Options.Select(o=>o with { Input=o.Input[..width] })] };
                JsonSerializer.Serialize(log,new { Choice=choice, Actor=actor, Selected=selected,
                    Probabilities=model ? probabilities : null, Value=model ? (float?)value : null },json);
                log.WriteByte((byte)'\n');
            }
            else if (actor=="current")
                WriteSample(choice,selected);
            WriteMs+=(Stopwatch.GetTimestamp()-start)*1000.0/Stopwatch.Frequency;
            if (file.Position>block.BytesPerGame)
                throw new IOException("Speicherplatz für die Partie überschritten.");
        }

        // RDB1: fixed-width little-endian records, see binary_batches in learn.py.
        // Three zones, the previous destination and waiting. Padding is removed
        // at the original batch boundary so PyTorch sees exactly the same shape.
        private void WriteSample(TargetChoice choice,int selected)
        {
            const int capacity=5;
            if (choice.Options.Length>capacity)
                throw new InvalidDataException("Zu viele Alternativen für RDB1.");
            Span<float> row=stackalloc float[4+capacity+capacity*width];
            row.Clear();
            var header=MemoryMarshal.Cast<float,int>(row);
            header[0]=choice.Side==job.Side ? 1 : 0;
            header[1]=choice.Options.Length;
            header[2]=selected;
            row[3]=value;
            probabilities.AsSpan().CopyTo(row[4..]);
            for (int i=0;i<choice.Options.Length;i++)
                choice.Options[i].Input.AsSpan()[..width].CopyTo(row[(4+capacity+i*width)..]);
            log.Write(MemoryMarshal.AsBytes(row));
        }
    }

    internal sealed class Behaviour(IncrementalHash trajectory,Feedback? feedback)
    {
        private readonly Dictionary<int,int> last=[];
        private readonly HashSet<int> arrived=[];
        public int Changes { get; private set; }
        public int IdleTicks { get; private set; }
        public int FreeTicks { get; private set; }
        public int? FirstArrival { get; private set; }
        public int Reached => arrived.Count;

        public void Count(Battle match, Side side)
        {
            // Fingerprint positions, health, destinations and points after
            // every regular step. Never feed this audit trail to the actor.
            Span<int> state=stackalloc int[9];
            var view=match.OwnState(side);
            state[0]=match.Tick;
            state[1]=view.Score;
            state[2]=view.RivalScore;
            state[3]=view.Supply;
            trajectory.AppendData(MemoryMarshal.AsBytes(state[..4]));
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
                trajectory.AppendData(MemoryMarshal.AsBytes(state));
                if (!p.Kind.GroundTroop() || p.Kind.SupportRole() || !p.Ready(match.Tick) || p.Directed ||
                    p.PlatoonNumber!=null || p.Response!=null || p.CanRelease || p.Garrisoned || p.Repairing!=null)
                    continue;
                FreeTicks++;
                if (p.Duty is {Kind:DutyKind.Zone} duty)
                {
                    if (last.TryGetValue(p.Id,out int previous) && previous!=duty.Zone) Changes++;
                    last[p.Id]=duty.Zone;
                    if (match.Map.Zones[duty.Zone].Contains(p.Cell))
                    {
                        FirstArrival??=match.Tick;
                        arrived.Add(p.Id);
                    }
                }
                else if (p.Target==null && p.Duty==null)
                {
                    IdleTicks++;
                    feedback?.Idle(p.Id,match.Tick);
                }
            }
        }
    }

    private static object Play(Block block,Job job,int number)
    {
        long allocated=GC.GetAllocatedBytesForCurrentThread();
        using var profile=new SimulationProfile();
        var clock=Stopwatch.StartNew();
        string path=$"{number:D4}"+(block.Binary ? ".bin" : ".jsonl.gz");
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
            var writing=Stopwatch.GetTimestamp();
            using var file=new FileStream(Path.Combine(block.Directory,path),FileMode.CreateNew,FileAccess.Write);
            using var gzip=block.Binary ? null : new GZipStream(file,CompressionLevel.Fastest,true);
            Stream log=gzip ?? (Stream)file;
            if (block.Binary) log.Write("RDB1"u8);
            using var decisions=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            Feedback? feedback=block.Study ? new() : null;
            var trace=new Trace(block,job,log,file,decisions,feedback) { WriteMs=Stopwatch.GetElapsedTime(writing).TotalMilliseconds };
            match.RecordTarget=trace.Record;
            if (job.Model!="classic") match.SetTargetEvaluator(job.Side,trace.Evaluate);
            if (job.Rival!="classic") match.SetTargetEvaluator(job.Side.Other(),trace.Evaluate);
            using var trajectory=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var behaviour=new Behaviour(trajectory,feedback);
            var audit=new SimulationProfile.Counter();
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
                using (audit.Measure()) behaviour.Count(match,job.Side);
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
            writing=Stopwatch.GetTimestamp();
            JsonSerializer.Serialize(log,new { Result=result },json);
            gzip?.Dispose();
            file.Flush();
            string decisionHash=Convert.ToHexString(decisions.GetHashAndReset());
            trace.WriteMs+=Stopwatch.GetElapsedTime(writing).TotalMilliseconds;
            if (file.Position>block.BytesPerGame) throw new IOException("Partie überschreitet Platzgrenze.");
            double total=clock.Elapsed.TotalMilliseconds;
            return new { Result=result, Feedback=feedback, File=path, Bytes=file.Position, block.Binary, DecisionSHA256=decisionHash,
                trace.InferenceMs, trace.WriteMs, SimulationMs=total-trace.WriteMs-trace.InferenceMs-audit.Milliseconds,
                profile.Paths, profile.Views, profile.Visibility, AuditMs=audit.Milliseconds,
                AllocatedBytes=GC.GetAllocatedBytesForCurrentThread()-allocated,
                TotalMs=total };
        }
        catch (Exception e)
        {
            return new { Result=new { Status="error",Job=job,Error=e.Message } };
        }
    }

    // On macOS PeakWorkingSet64 returns zero and Python's RUSAGE_CHILDREN
    // only includes exited processes. Read the resident peak before each commit.
    [StructLayout(LayoutKind.Explicit,Size=144)] // Darwin LP64, sys/resource.h
    private struct Usage
    {
        [FieldOffset(32)] public long MaxRss;
    }

    [DllImport("libc")]
    private static extern int getrusage(int who,out Usage usage);

    private static long PeakBytes()
    {
        if (OperatingSystem.IsMacOS() && getrusage(0,out var usage)==0)
            return usage.MaxRss;
        using var process=Process.GetCurrentProcess();
        return Math.Max(Environment.WorkingSet,process.PeakWorkingSet64);
    }

    internal static void Run(bool stream)
    {
        if (!stream)
        {
            Execute(Console.In.ReadToEnd());
            return;
        }
        Console.WriteLine(JsonSerializer.Serialize(new { Version=1,Features=TargetChoice.Original,
            Extended=new { TargetChoice.Version,TargetChoice.Features } },json));
        while (Console.ReadLine() is string line) Execute(line);
    }

    private static void Execute(string request)
    {
        var block=JsonSerializer.Deserialize<Block>(request,json)!;
        if (block.Workers is <1 or >16 || block.Games.Length>256 || block.MaxTicks<1)
            throw new ArgumentException("Blockgröße, Zeitgrenze oder Parallelität ungültig.");
        if (block.Binary && (!BitConverter.IsLittleEndian || block.Games.Any(j=>!j.Explore || j.Model!="current")))
            throw new ArgumentException("Binärübergabe nur für das lokale Training.");
        foreach (var model in block.Models.Values) model.Validate();
        var results=new object[block.Games.Length];
        var start=Stopwatch.GetTimestamp();
        var order=Enumerable.Range(0,results.Length);
        if (block.LongFirst)
            order=order.OrderBy(i=>block.Games[i].Trenches).ThenBy(i=>block.Games[i].Delegated);
        // Claim one game at a time. Return every result and file at its
        // original index regardless of scheduling or completion order.
        Parallel.ForEach(System.Collections.Concurrent.Partitioner.Create(order,
            System.Collections.Concurrent.EnumerablePartitionerOptions.NoBuffering),
            new ParallelOptions { MaxDegreeOfParallelism=block.Workers },
            i=>results[i]=Play(block,block.Games[i],i));
        int version=block.Schema;
        Console.WriteLine(JsonSerializer.Serialize(new { Version=version,Features=TargetChoice.Schema(version),Games=results,
            PlaySeconds=Stopwatch.GetElapsedTime(start).TotalSeconds, PeakBytes=PeakBytes() },json));
    }
}
