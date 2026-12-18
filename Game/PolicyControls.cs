using Godot;
using Redoubt.Inference;
using System;
using System.Linq;

internal sealed class PolicyControls
{
    internal const string Hint="Gelernte Zielwahl für Gegner und freie eigene Trupps auf F2-Stufe 4.";
    internal readonly Button Toggle=new() { Position=new(0,0), Size=new(159,40) };
    internal readonly OptionButton DeviceMenu=new() { Position=new(166,0), Size=new(133,40) };
    internal readonly Label Status=new() { Position=new(0,42), Size=new(508,24), ClipText=true };
    internal readonly Control Root=new() { Size=new(508,67), MouseFilter=Control.MouseFilterEnum.Ignore };
    private readonly Policy policy;
    private readonly string? path;
    private string warning="";

    internal PolicyControls(Policy policy,string? path,bool pause=false)
    {
        this.policy=policy;
        this.path=path;
        if (pause)
        {
            var background=new Panel { Position=new(-14,-10),Size=new(754,90) };
            background.AddThemeStyleboxOverride("panel",Lobby.Box(new("182322")));
            Root.AddChild(background);
            Root.AddChild(new Label { Text="F2 regelt die Autonomie. Nur freie eigene\nTrupps auf Stufe 4 nutzen die Zielwahl.",Position=new(318,-1) });
            Status.Size=new(726,24);
        }
        foreach (var b in new Button[]{Toggle,DeviceMenu})
        {
            b.AddThemeFontSizeOverride("font_size",15);
            b.MouseDefaultCursorShape=Control.CursorShape.PointingHand;
            Root.AddChild(b);
        }
        Status.MouseFilter=Control.MouseFilterEnum.Pass;
        Status.AddThemeColorOverride("font_color",new Color("e1d3b1"));
        Status.AddThemeFontSizeOverride("font_size",14);
        Root.AddChild(Status);
        Toggle.TooltipText=Hint;
        Toggle.Pressed+=()=>Set(!policy.Enabled,policy.Preference);
        DeviceMenu.AddItem("Automatisch");
        DeviceMenu.AddItem("CPU");
        DeviceMenu.AddItem("GPU");
        DeviceMenu.TooltipText="Automatisch verwendet die CPU. GPU benötigt Apple Silicon und Metal.";
        DeviceMenu.ItemSelected+=index=>Set(policy.Enabled,(Device)index);
        Refresh();
    }

    internal static void Load(Policy policy,string path)
    {
        using var config=new ConfigFile();
        if (config.Load(path)!=Error.Ok) return;
        int choice=config.GetValue("KI","Gerät",0).AsInt32();
        policy.Configure(config.GetValue("KI","Aktiv",false).AsBool(),
            Enum.IsDefined((Device)choice) ? (Device)choice : Device.Auto);
    }

    private void Set(bool enabled,Device device)
    {
        policy.Configure(enabled,device);
        if (path!=null)
        {
            using var config=new ConfigFile();
            config.SetValue("KI","Aktiv",enabled);
            config.SetValue("KI","Gerät",(int)device);
            warning=config.Save(path)==Error.Ok ? "" : " · Speichern fehlgeschlagen";
        }
        Refresh();
    }

    internal void Refresh()
    {
        Toggle.Text="Gelernte KI   "+(policy.Enabled ? "Ein" : "Aus");
        Toggle.AddThemeStyleboxOverride("normal",Lobby.Box(new Color(policy.Enabled ? "406651" : "374746")));
        DeviceMenu.Disabled=!policy.Enabled;
        DeviceMenu.Select((int)policy.Preference);
        Status.Text=policy.Status+warning;
        Status.TooltipText=Status.Text;
    }
}

public partial class Lobby
{
    private Policy policy=null!;
    private PolicyControls policyMenu=null!;
    private string? preferences;

    private void SetupPolicy()
    {
        var args=OS.GetCmdlineUserArgs();
        policy=new Policy(typeof(Lobby).Assembly) { ReferenceOnly=args.Contains("--benchmark") && args.Contains("--referenz") };
        if (args.Contains("--benchmark"))
        {
            var name=args.FirstOrDefault(a=>a.StartsWith("--ki="))?.Split('=')[1] ?? "aus";
            policy.Configure(name!="aus",name switch
            {
                "aus" or "auto"=>Device.Auto, "cpu"=>Device.Cpu, "gpu"=>Device.Gpu,
                _=>throw new ArgumentException("Unbekannte Gerätewahl")
            });
        }
        else if (args.Contains("--ki-test")) preferences="user://ki-test.cfg";
        else if (!args.Any(a=>a is "--bedienung" or "--spiele" or "--abnahme" or "--pakettest" or "--la-boisselle" or "--uebungskarten"
            or "--beendentest" or "--anzeigetest" or "--sommetest"))
        {
            preferences="user://ki.cfg";
            PolicyControls.Load(policy,preferences);
        }
        policyMenu=new(policy,preferences);
        panel.AddChild(policyMenu.Root);
        policyMenu.Root.Position=new(682,12);
    }

    public override void _ExitTree()
    {
        var pending=link;
        link=null;
        pending?.Dispose();
        policy.Dispose();
    }
}

public partial class Main
{
    internal Policy Policy { get; init; } = null!;
    internal string? Preferences { get; init; }
    internal PolicyControls PausePolicy { get; private set; }=null!;

    private void SetupPolicy()
    {
        if (Connection==null) Policy.Bind(session.Match);
        PausePolicy=new(Policy,Preferences,true);
        var root=PausePolicy.Root;
        hud.AddChild(root);
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center);
        root.OffsetLeft=-363;
        root.OffsetRight=363;
        root.OffsetTop=Exercise!=null ? 229 : 189;
        root.OffsetBottom=root.OffsetTop+67;
        actions.VisibilityChanged+=()=>root.Visible=Connection==null && actions.Visible && !session.Ended;
    }
}
