using System.Collections.Immutable;
using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace Redoubt.Inference;

public enum Device { Auto, Cpu, Gpu }

internal sealed record Model(byte[] Graph, string Version)
{
    internal static Model Read(Assembly source)
    {
        byte[] ReadResource(string name)
        {
            using var stream=source.GetManifestResourceStream(name)
                ?? throw new FileNotFoundException(name);
            if (stream.Length>65536) throw new InvalidDataException("Modelldatei zu groß");
            var buffer=new byte[stream.Length];
            stream.ReadExactly(buffer);
            return buffer;
        }
        return Verify(ReadResource("candidate.json"),ReadResource("candidate.onnx"));
    }

    internal static Model Verify(byte[] manifest,byte[] graph)
    {
        using var doc=JsonDocument.Parse(manifest);
        var meta=doc.RootElement;
        string? version=meta.GetProperty("Model").GetString();
        if (version is not {Length:64} || !version.All(Uri.IsHexDigit) ||
            meta.GetProperty("Schema").GetInt32()!=TargetChoice.Version ||
            !meta.GetProperty("Features").EnumerateArray().Select(p=>p.GetString()).SequenceEqual(TargetChoice.Features) ||
            meta.GetProperty("Inputs").GetString()!="options float32 [N,24]" ||
            !meta.GetProperty("Outputs").EnumerateArray().Select(p=>p.GetString()).SequenceEqual(["logit","value"]))
            throw new InvalidDataException("Modellversion oder Merkmale unpassend");
        if (meta.GetProperty("SHA256").GetString()!=Convert.ToHexStringLower(SHA256.HashData(graph)))
            throw new InvalidDataException("Prüfsumme des Modells stimmt nicht");
        return new(graph,version);
    }
}

internal readonly record struct Scores(float[] Logits,float[] Values,double GpuMs=0)
{
    internal Scores Check(int count)
    {
        if (Logits.Length!=count || Values.Length!=count ||
            !Logits.All(float.IsFinite) || !Values.All(float.IsFinite))
            throw new InvalidDataException("Ungültige Modellantwort");
        return this;
    }
}

internal interface IBackend : IDisposable
{
    Scores Run(float[] inputs);
}

// Owned by the menu, used synchronously at simulation ticks. A binding belongs
// to one battle only, even when the new battle reuses the same unit IDs.
public sealed class Policy : IDisposable
{
    private readonly Func<Model> load;
    private readonly Func<Model,IBackend> openCpu;
    private readonly Func<Model,IBackend> openGpu;
    private IBackend? cpu, gpu;
    private Battle? battle;
    private int binding;
    private bool busy;
    private readonly List<IDisposable> retired=[];
    public bool Enabled { get; private set; }
    public Device Preference { get; private set; }
    public bool Active => cpu!=null;
    public string Actual => gpu!=null ? "GPU (Metal)" : cpu!=null ? "CPU" : "Klassisch";
    public string Version { get; private set; }="";
    public string Reason { get; private set; }="";
    public string Status => !Enabled ? "Klassische Zielwahl" : Actual+
        (cpu==null ? "" : $" · Modell {Version[..8]}")+(Reason=="" ? "" : $" · {Reason}");
    public int Reads { get; private set; }
    public int Sessions { get; private set; }
    public int GpuStarts { get; private set; }
    public int Evaluations { get; private set; }
    public int Dispatches { get; private set; }
    public double LoadMs { get; private set; }
    public double EvaluationMs { get; private set; }
    public double GpuMs { get; private set; }
    public bool ReferenceOnly { get; init; }

    public Policy(Assembly source) : this(()=>Model.Read(source),m=>new OnnxCpu(m),
        m=>new MetalNetwork(m)) { }

    internal Policy(Func<Model> load,Func<Model,IBackend> openCpu,Func<Model,IBackend> openGpu)
    {
        this.load=load;
        this.openCpu=openCpu;
        this.openGpu=openGpu;
    }

    public void Bind(Battle? next)
    {
        binding++;
        if (battle!=null)
            foreach (var side in Enum.GetValues<Side>()) battle.SetTargetEvaluator(side,null);
        battle=next;
        if (next==null || cpu==null) return;
        int token=binding;
        foreach (var side in Enum.GetValues<Side>())
            next.SetTargetEvaluator(side,choice=>Evaluate(choice,token));
    }

    private void Close(ref IBackend? backend)
    {
        var old=backend;
        backend=null;
        if (old==null) return;
        if (busy) retired.Add(old);
        else old.Dispose();
    }

    public void Configure(bool enabled,Device preference)
    {
        if (Enabled==enabled && Preference==preference) return;
        var current=battle;
        Bind(null);
        Close(ref gpu);
        Close(ref cpu);
        Enabled=enabled;
        Preference=preference;
        Reason=Version="";
        LoadMs=0;
        if (enabled)
        {
            long start=Stopwatch.GetTimestamp();
            try
            {
                Reads++;
                var model=load();
                Version=model.Version;
                Sessions++;
                cpu=openCpu(model);
                // Automatic stays on CPU unless the combined rendering test
                // establishes a benefit for this network on Apple Silicon.
                if (preference==Device.Gpu)
                {
                    try
                    {
                        GpuStarts++;
                        gpu=openGpu(model);
                        MetalNetwork.Compare(cpu,gpu);
                    }
                    catch (Exception)
                    {
                        Close(ref gpu);
                        Reason="GPU nicht verfügbar oder Test fehlgeschlagen";
                    }
                }
            }
            catch (Exception e)
            {
                Close(ref cpu);
                Reason=e.GetBaseException() switch
                {
                    FileNotFoundException f when f.Message.StartsWith("candidate.") => "Kein Modell enthalten",
                    DllNotFoundException or EntryPointNotFoundException or BadImageFormatException or
                        FileNotFoundException => "KI-Bibliothek fehlt oder passt nicht",
                    InvalidDataException data => data.Message,
                    _ => "Modell nicht lesbar oder inkompatibel"
                };
            }
            LoadMs=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }
        Bind(current);
    }

    private ImmutableArray<float> Evaluate(TargetChoice choice,int token)
    {
        if (token!=binding || cpu==null) return Classic();
        long start=Stopwatch.GetTimestamp();
        busy=true;
        try
        {
            int n=choice.Options.Length;
            var input=new float[n*TargetChoice.Features.Length];
            for (int i=0;i<n;i++) choice.Options[i].Input.CopyTo(input,i*TargetChoice.Features.Length);
            Evaluations++;
            Scores scores;
            if (gpu!=null)
            {
                try
                {
                    scores=gpu.Run(input).Check(n);
                    Dispatches++;
                    GpuMs+=scores.GpuMs;
                }
                catch (Exception)
                {
                    if (token!=binding) return Classic();
                    Close(ref gpu);
                    Reason="GPU ausgefallen, CPU übernimmt";
                    scores=cpu.Run(input).Check(n);
                }
            }
            else scores=cpu.Run(input).Check(n);
            return token!=binding || ReferenceOnly ? Classic() : [..scores.Logits];
        }
        catch (Exception)
        {
            if (token==binding)
            {
                Close(ref gpu);
                Close(ref cpu);
                Reason="Modellantwort ungültig oder Berechnung fehlgeschlagen";
            }
            return Classic();
        }
        finally
        {
            busy=false;
            foreach (var old in retired) old.Dispose();
            retired.Clear();
            EvaluationMs+=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }

        ImmutableArray<float> Classic() => [..choice.Options.Select((_,i)=>i==choice.Reference ? 1f : 0f)];
    }

    public void Dispose()
    {
        Bind(null);
        Close(ref gpu);
        Close(ref cpu);
    }
}
