using System.Collections.Immutable;
using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace Redoubt.Inference;

public enum Device { Auto, Cpu, Gpu }

internal sealed record Model(byte[] Graph,string Version,int Schema,string? Role,
    ImmutableHashSet<OpponentGroup> ClassicalGroups)
{
    public int Width => TargetChoice.Schema(Schema).Length;

    internal static Model Read(Assembly source,string prefix)
    {
        byte[] ReadResource(string name)
        {
            using var stream=source.GetManifestResourceStream(prefix+name)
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
        int schema=meta.GetProperty("Schema").GetInt32();
        var features=TargetChoice.Schema(schema);
        string? role=meta.GetProperty("Configuration").TryGetProperty("design",out var design)
            ? design.GetProperty("Role").GetString() : null;
        if (version is not {Length:64} || !version.All(Uri.IsHexDigit) ||
            role is not (null or "opponent" or "delegated") ||
            !meta.GetProperty("Features").EnumerateArray().Select(p=>p.GetString()).SequenceEqual(features) ||
            meta.GetProperty("Inputs").GetString()!=$"options float32 [N,{features.Length}]" ||
            !meta.GetProperty("Outputs").EnumerateArray().Select(p=>p.GetString()).SequenceEqual(["logit","value"]))
            throw new InvalidDataException("Modellversion oder Merkmale unpassend");
        if (meta.GetProperty("SHA256").GetString()!=Convert.ToHexStringLower(SHA256.HashData(graph)))
            throw new InvalidDataException("Prüfsumme des Modells stimmt nicht");
        var groups=meta.TryGetProperty("ClassicalGroups",out var labels)
            ? OpponentGroup.Parse(labels.EnumerateArray().Select(p=>p.GetString())) : [];
        if (role!="opponent" && groups.Count>0)
            throw new InvalidDataException("Rückfallgruppen nur für den Computergegner.");
        return new(graph,version,schema,role,groups);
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
    private sealed class Slot(Func<Model> load,string? expected)
    {
        internal readonly Func<Model> Load=load;
        internal readonly string? Expected=expected;
        internal string? Role=expected;
        internal IBackend? Cpu,Gpu;
        internal int Width;
        internal ImmutableHashSet<OpponentGroup> ClassicalGroups=[];
        internal string Version="",Reason="";
        internal string DeviceName => Gpu!=null ? "GPU (Metal)" : Cpu!=null ? "CPU" : "Klassisch";
        internal string Label => Role switch { "opponent"=>"Gegner", "delegated"=>"Stufe 4", _=>"Modell" };
    }

    private readonly Func<Slot[]> sources;
    private Slot[] slots=[];
    private readonly Func<Model,IBackend> openCpu;
    private readonly Func<Model,IBackend> openGpu;
    private Battle? battle;
    private int binding;
    private bool busy;
    private readonly List<IDisposable> retired=[];
    public bool Enabled { get; private set; }
    public Device Preference { get; private set; }
    public bool Active => slots.Any(s=>s.Cpu!=null);
    public string Actual => Active ? string.Join(" / ",slots.Where(s=>s.Cpu!=null)
        .Select(s=>s.DeviceName).Distinct()) : "Klassisch";
    public string Version => string.Join("/",slots.Where(s=>s.Cpu!=null).Select(s=>s.Version));
    public string Reason => string.Join(" · ",slots.Where(s=>s.Reason!="").Select(s=>s.Reason));
    public string Status => !Enabled ? "Klassische Zielwahl" : string.Join(" · ",slots.Select(s=>
        s.Label+" "+s.DeviceName+(s.Cpu==null ? "" : $" {s.Version[..8]}")+
        (s.Reason=="" ? "" : $" · {s.Reason}")));
    public int Reads { get; private set; }
    public int Sessions { get; private set; }
    public int GpuStarts { get; private set; }
    public int Evaluations { get; private set; }
    public int Dispatches { get; private set; }
    public double LoadMs { get; private set; }
    public double EvaluationMs { get; private set; }
    public double GpuMs { get; private set; }
    public bool ReferenceOnly { get; init; }

    public Policy(Assembly source)
    {
        sources=()=>
        {
            var names=source.GetManifestResourceNames();
            var roles=new[]{"opponent","delegated"}.Where(role=>names.Contains(role+".candidate.json"))
                .Select(role=>new Slot(()=>Model.Read(source,role+"."),role)).ToArray();
            return roles.Length==0 ? [new(()=>Model.Read(source,""),null)] : roles;
        };
        openCpu=m=>new OnnxCpu(m);
        openGpu=m=>new MetalNetwork(m);
    }

    internal Policy(Func<Model> load,Func<Model,IBackend> openCpu,Func<Model,IBackend> openGpu,
        Func<Model>? delegated=null)
    {
        sources=()=>delegated==null ? [new(load,null)] : [new(load,"opponent"),new(delegated,"delegated")];
        this.openCpu=openCpu;
        this.openGpu=openGpu;
    }

    public void Bind(Battle? next)
    {
        binding++;
        if (battle!=null)
            foreach (var side in Enum.GetValues<Side>()) battle.SetTargetEvaluator(side,null);
        battle=next;
        if (next==null || !Active) return;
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

    private void CloseAll()
    {
        foreach (var slot in slots)
        {
            Close(ref slot.Gpu);
            Close(ref slot.Cpu);
        }
        slots=[];
    }

    public void Configure(bool enabled,Device preference)
    {
        if (Enabled==enabled && Preference==preference) return;
        var current=battle;
        Bind(null);
        CloseAll();
        Enabled=enabled;
        Preference=preference;
        LoadMs=0;
        if (enabled)
        {
            long start=Stopwatch.GetTimestamp();
            slots=sources();
            foreach (var slot in slots)
            try
            {
                Reads++;
                var model=slot.Load();
                if (slot.Expected!=null && slot.Expected!=model.Role)
                    throw new InvalidDataException("Modell für die falsche Rolle");
                slot.Role=model.Role;
                slot.ClassicalGroups=model.ClassicalGroups;
                slot.Width=model.Width;
                slot.Version=model.Version;
                Sessions++;
                slot.Cpu=openCpu(model);
                // Automatic stays on CPU unless the combined rendering test
                // establishes a benefit for this network on Apple Silicon.
                if (preference==Device.Gpu)
                {
                    try
                    {
                        GpuStarts++;
                        slot.Gpu=openGpu(model);
                        MetalNetwork.Compare(slot.Cpu,slot.Gpu,model.Width);
                    }
                    catch (Exception)
                    {
                        Close(ref slot.Gpu);
                        slot.Reason="GPU nicht verfügbar oder Test fehlgeschlagen";
                    }
                }
            }
            catch (Exception e)
            {
                Close(ref slot.Cpu);
                slot.Reason=e.GetBaseException() switch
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
        string role=choice.Delegated ? "delegated" : "opponent";
        var slot=slots.FirstOrDefault(s=>s.Role==null || s.Role==role);
        if (token!=binding || slot?.Cpu==null || battle==null ||
            !choice.Delegated && slot.ClassicalGroups.Contains(new(battle.Map,choice.Difficulty,choice.Side)))
            return Classic();
        long start=Stopwatch.GetTimestamp();
        busy=true;
        try
        {
            int n=choice.Options.Length;
            var input=new float[n*slot.Width];
            for (int i=0;i<n;i++) choice.Options[i].Input.AsSpan()[..slot.Width].CopyTo(input.AsSpan(i*slot.Width));
            Evaluations++;
            Scores scores;
            if (slot.Gpu!=null)
            {
                try
                {
                    scores=slot.Gpu.Run(input).Check(n);
                    Dispatches++;
                    GpuMs+=scores.GpuMs;
                }
                catch (Exception)
                {
                    if (token!=binding) return Classic();
                    Close(ref slot.Gpu);
                    slot.Reason="GPU ausgefallen, CPU übernimmt";
                    scores=slot.Cpu.Run(input).Check(n);
                }
            }
            else scores=slot.Cpu.Run(input).Check(n);
            return token!=binding || ReferenceOnly ? Classic() : [..scores.Logits];
        }
        catch (Exception)
        {
            if (token==binding)
            {
                Close(ref slot.Gpu);
                Close(ref slot.Cpu);
                slot.Reason="Modellantwort ungültig oder Berechnung fehlgeschlagen";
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
        CloseAll();
    }
}
