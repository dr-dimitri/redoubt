using Redoubt;
using Redoubt.Inference;
using System.Text;
using static Redoubt.LessonBook;

static void Require(bool ok,string reason)
{
    if (!ok) throw new Exception(reason);
}

static Session Match(Difficulty profile=Difficulty.Normal,bool practice=false) =>
    new(()=>new Battle(Somme.TrenchMaps[0],1916,practice),Side.Blue,profile);

static Session Lesson(string id,LessonMode mode=LessonMode.Challenge,Difficulty? rival=null,int seed=FirstVariant)
    => new(Open(new(id,1,Side.Blue,mode==LessonMode.Challenge ? seed : ReferenceSeed,mode,
        rival,Autonomy.Independent,Source:RunSource.Check)));

static void Step(Session game,int ticks)
{
    for (int i=0;i<ticks;i++) game.Step();
}

static bool Same(BattleView a,BattleView b)
{
    static object Row(Piece p) => (p.Id,p.Cell,p.Target,p.Health,p.Duty,p.Halted,p.Override,p.Assignment?.ToString());
    return a.Tick==b.Tick && a.Supply==b.Supply && a.Score==b.Score && a.RivalScore==b.RivalScore &&
        a.Outcome==b.Outcome && a.Own.Select(Row).SequenceEqual(b.Own.Select(Row)) &&
        a.Contacts.Select(Row).SequenceEqual(b.Contacts.Select(Row));
}

var path=args.FirstOrDefault() ?? throw new Exception("Verzeichnis des Prüfkandidaten angeben");
var bytes=File.ReadAllBytes(Path.Combine(path,"candidate.onnx"));
var manifest=File.ReadAllBytes(Path.Combine(path,"candidate.json"));
var candidate=Model.Verify(manifest,bytes);
// Run generic interruption and failure probes for both roles with the exact
// graph. Exercise the manifest's role restriction separately below.
var model=candidate with { Role=null,ClassicalGroups=[] };
using var cpu=new OnnxCpu(model);
if (args.Contains("--metal"))
{
    using var gpu=new MetalNetwork(model);
    double max=MetalNetwork.Compare(cpu,gpu,model.Width);
    var timing=gpu.Run(new float[3*model.Width]);
    Require(timing.GpuMs>0,"Kein Metal-Zeitstempel");
    Console.WriteLine($"32 Eingaben · größte Abweichung {max:G5} · GPU {timing.GpuMs:F5} ms");
}

using (var single=new Policy(()=>candidate,m=>new OnnxCpu(m),m=>new MetalNetwork(m)))
{
    single.Configure(true,args.Contains("--metal") ? Device.Gpu : Device.Cpu);
    foreach (bool delegated in new[]{false,true})
    {
        var run=delegated ? Lesson(Sections) : Match();
        single.Bind(run.Match);
        int before=single.Evaluations;
        run.Step();
        bool expected=(candidate.Role==null || candidate.Role==(delegated ? "delegated" : "opponent")) &&
            (delegated || !candidate.ClassicalGroups.Contains(new(run.Match.Map,Difficulty.Normal,run.Computer)));
        Require((single.Evaluations>before)==expected && single.Reason=="","Falsche Rollenbindung");
    }
}

var guard=OpponentGroup.Parse(["0/Graben/Normal/Gold"]);
Require(guard.Contains(new(Somme.TrenchMaps[0],Difficulty.Normal,Side.Gold)) &&
    !guard.Contains(new(Somme.TrenchMaps[0],Difficulty.Normal,Side.Blue)) &&
    !guard.Contains(new(Somme.Maps[0],Difficulty.Normal,Side.Gold)) &&
    !guard.Contains(new(Somme.TrenchMaps[1],Difficulty.Normal,Side.Gold)),"Gruppengrenzen");
foreach (string[] invalid in new[]{new[]{"0/Graben/Normal/Gold","0/Graben/Normal/Gold"},new[]{"2/HQ/Schwer/Blue"}})
{
    try { OpponentGroup.Parse(invalid); throw new Exception("Ungültige Gruppe zugelassen"); }
    catch (InvalidDataException) { }
}
using (var guarded=new Policy(()=>model with { Role="opponent",ClassicalGroups=guard },
           m=>new OnnxCpu(m),_=>throw new Exception()))
{
    guarded.Configure(true,Device.Cpu);
    var reference=Match();
    var run=Match();
    guarded.Bind(run.Match);
    Step(run,60);
    Step(reference,60);
    Require(guarded.Evaluations==0 && Same(reference.View,run.View) &&
        Same(reference.Match.Observe(run.Computer),run.Match.Observe(run.Computer)),"Klassische Gruppe");
    var hard=Match(Difficulty.Schwer);
    guarded.Bind(hard.Match);
    Step(hard,10);
    Require(guarded.Evaluations>0,"Rückfall außerhalb der Gruppe");
}

foreach (bool fail in new[]{true,false})
{
    int calls=0;
    using var split=new Policy(()=>model with { Role="opponent" },m=>new Fake(x=>
    {
        bool own=m.Role=="delegated";
        Require(x[1]==(own ? 1 : 0),"Rollen vermischt");
        calls|=own ? 2 : 1;
        if (fail && !own) throw new InvalidOperationException();
        return new(new float[x.Length/m.Width],new float[x.Length/m.Width]);
    }),_=>throw new Exception(),()=>model with { Role="delegated" });
    var run=Match();
    run.Match.SetAutonomy(run.Player,Autonomy.Independent);
    split.Configure(true,Device.Cpu);
    split.Bind(run.Match);
    Step(run,10);
    Require(calls==3 && split.Active && (split.Reason!="")==fail,"Getrennte Sitzungen");
    int n=split.Evaluations;
    split.Configure(false,Device.Cpu);
    Step(run,20);
    Require(!split.Active && split.Evaluations==n,"Gemeinsamer Ausschalter");
}

using var off=new Policy(()=>throw new Exception("Modellzugriff"),_=>throw new Exception(),_=>throw new Exception());
off.Configure(false,Device.Gpu);
foreach (var profile in Enum.GetValues<Difficulty>())
foreach (var level in Enum.GetValues<Autonomy>())
{
    var a=Match(profile);
    var b=Match(profile);
    off.Bind(b.Match);
    foreach (var run in new[]{a,b})
    {
        run.Match.SetAutonomy(run.Player,level);
        run.Match.SetAutonomy(run.Player,level==Autonomy.Manual ? Autonomy.Independent : Autonomy.Manual,
            [run.View.Own.First(p=>p.Kind.GroundTroop()).Id]);
    }
    while (!a.Ended && a.Match.Tick<7200)
    {
        a.Step();
        b.Step();
        Require(Same(a.View,b.View) && Same(a.Match.Observe(a.Computer),b.Match.Observe(b.Computer)),
            $"Verlauf {profile} {level} {a.Match.Tick}");
    }
    Require(a.Ended && b.Ended,"Offener Verlauf");
}
foreach (var mode in Enum.GetValues<LessonMode>())
foreach (var rival in mode==LessonMode.Challenge ? new Difficulty?[]{null,Difficulty.Normal} : [null])
{
    var exercise=Lesson(Sections,mode,rival);
    off.Bind(exercise.Match);
    Step(exercise,5);
    Require(exercise.Match.Rules.Computer==(rival!=null) && exercise.SwitchSide()==(rival==null),"Gegnerwahl");
    exercise.Restart();
    off.Bind(exercise.Match);
    Step(exercise,5);
}
var practice=Match(practice:true);
off.Bind(practice.Match);
Step(practice,5);
Require(!practice.Match.Rules.Computer && practice.SwitchSide(),"Freie Übung");
Step(practice,5);
Require(off.Reads+off.GpuStarts+off.Sessions+off.Evaluations==0,"Zugriff bei Aus");

foreach (var failure in new[]{"fehlt","Prüfsumme","Schema","Bibliothek","NaN","Ausfall"})
{
    Model Load() => failure switch
    {
        "fehlt"=>throw new FileNotFoundException("candidate.onnx"),
        "Prüfsumme"=>Model.Verify(manifest,[..bytes,0]),
        "Schema"=>Model.Verify(Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(manifest)
            .Replace("trench","unknown")),bytes),
        _=>model
    };
    using var runtime=new Policy(Load,_=>failure=="Bibliothek" ? throw new DllNotFoundException() :
        new Fake(x=>failure=="NaN" ? new(new float[x.Length/model.Width],Enumerable.Repeat(float.NaN,x.Length/model.Width).ToArray())
            : throw new InvalidOperationException()),_=>throw new Exception());
    var a=Match();
    var b=Match();
    runtime.Configure(true,Device.Auto);
    runtime.Bind(b.Match);
    foreach (var run in new[]{a,b})
    {
        run.Match.SetAutonomy(run.Player,Autonomy.Independent);
        run.Order([run.View.Own.First(p=>p.Kind.GroundTroop()).Id],OrderKind.Stop);
        Step(run,20);
    }
    Require(runtime.Actual=="Klassisch" && runtime.Reason!="" && runtime.Evaluations<=1 &&
        Same(a.View,b.View) && Same(a.Match.Observe(a.Computer),b.Match.Observe(b.Computer)),failure);
}

foreach (bool unavailable in new[]{true,false})
{
    using var runtime=new Policy(()=>model,m=>new OnnxCpu(m),_=>unavailable ?
        throw new PlatformNotSupportedException() : new Fake(x=>x.Length==32*model.Width ? cpu.Run(x) : throw new Exception()));
    runtime.Configure(true,Device.Gpu);
    var game=Match();
    runtime.Bind(game.Match);
    Step(game,10);
    Require(runtime.Actual=="CPU" && runtime.Reason!="" && runtime.Evaluations>0 && runtime.Sessions==1,
        "Kein CPU-Rückfall");
}

// Inject events while an evaluator owns the old observation. The simulation
// thread stays synchronous. No sleep, dispatch race or frame timer is involved.
foreach (var action in new[]{"Pause","F2","Halt","Aus","Neustart","Variante"})
{
    var game=Lesson(Sections);
    var old=game.Match;
    Action? interrupt=null;
    int disposed=0;
    bool early=false;
    using var runtime=new Policy(()=>model,_=>new Fake(x=>
    {
        var once=interrupt;
        interrupt=null;
        once?.Invoke();
        early|=disposed!=0;
        return new(new float[x.Length/model.Width],new float[x.Length/model.Width]);
    },()=>disposed++),_=>throw new Exception());
    runtime.Configure(true,Device.Cpu);
    runtime.Bind(old);
    interrupt=()=>
    {
        switch (action)
        {
            case "Pause": old.Paused=true; old.Paused=false; break;
            case "F2":
                old.SetAutonomy(Side.Blue,Autonomy.Manual);
                old.SetAutonomy(Side.Blue,Autonomy.Independent);
                break;
            case "Halt": game.Order([2],OrderKind.Stop); break;
            case "Aus": runtime.Configure(false,Device.Cpu); runtime.Configure(true,Device.Cpu); break;
            case "Neustart": game.Restart(); runtime.Bind(game.Match); break;
            case "Variante": game=Lesson(Sections,seed:FirstVariant+2); runtime.Bind(game.Match); break;
        }
    };
    game.Step();
    Require(!early && interrupt==null && old.Observe(Side.Blue).Own.Single(p=>p.Id==2).Duty==null &&
        game.View.Own.Single(p=>p.Id==2).Duty==null && (action!="Aus" || disposed==1) &&
        (action!="Halt" || game.View.Own.Single(p=>p.Id==2).Halted) &&
        (game.Match==old || game.Match.Tick==0),"Veraltete Antwort · "+action);
}
using var active=new Policy(()=>model,m=>new OnnxCpu(m),m=>new MetalNetwork(m));
active.Configure(true,args.Contains("--metal") ? Device.Gpu : Device.Cpu);
foreach (var level in Enum.GetValues<Autonomy>())
{
    var run=Lesson(Sections);
    run.Match.SetAutonomy(run.Player,level);
    active.Bind(run.Match);
    int before=active.Evaluations;
    run.Step();
    Require((level==Autonomy.Independent)==(active.Evaluations>before),"Autonomiestufe");
}
var orders=Lesson(Release);
active.Bind(orders.Match);
Step(orders,4);
orders.Select([2,3,4],false);
var moving=orders.View.Own.Single(p=>p.Id==4);
active.Configure(false,Device.Cpu);
active.Configure(true,Device.Auto);
Require(orders.View.Own.Single(p=>p.Id==2).Halted && orders.View.Own.Single(p=>p.Id==3).CanRelease &&
    orders.Release()==2 && orders.View.Own.Single(p=>p.Id==4)==moving && moving.Directed,"J bei laufendem Auftrag");
foreach (var profile in Enum.GetValues<Difficulty>())
{
    var run=Match(profile);
    active.Bind(run.Match);
    int period=profile switch {Difficulty.Leicht=>16,Difficulty.Normal=>8,_=>4};
    run.Step();
    int calls=active.Evaluations;
    Step(run,period-1);
    Require(calls==active.Evaluations,"Zu frühe Planung");
    run.Step();
    Require(active.Evaluations>calls,"Planung ausgeblieben");
}
Require(active.Actual=="CPU" && active.Reason=="","Automatik");
Console.WriteLine("KI-Prüfungen bestanden · Verlauf, F2, Heft, Befehle, Wechsel, Geräte und Fehlerfälle");

sealed class Fake(Func<float[],Scores> run,Action? closed=null) : IBackend
{
    public Scores Run(float[] input) => run(input);
    public void Dispose() => closed?.Invoke();
}
