using Godot;
using Redoubt;
using System;
using System.Linq;

internal static class AutonomyText
{
    internal static string Title(this Autonomy level) => level switch
    {
        Autonomy.Manual => "Manuell",
        Autonomy.Protection => "Schutz",
        Autonomy.Support => "Unterstützt",
        Autonomy.Independent => "Eigenständig",
        _ => throw new ArgumentOutOfRangeException(nameof(level))
    };

    internal static string Description(this Autonomy level, bool trenches, bool practice) => level switch
    {
        Autonomy.Manual => "Freie Trupps verteidigen ihren Standort und machen bei Bedarf Platz.",
        Autonomy.Protection => "Freie Trupps suchen bei Gefahr Deckung oder einen Unterstand.",
        Autonomy.Support => "Zusätzlich verteilen, Abstand halten, reparieren und Verwundete aufsuchen.",
        Autonomy.Independent when trenches => "Freie Trupps wählen Gräben und verstärken umkämpfte Abschnitte.",
        Autonomy.Independent when practice => "Freie Trupps verteilen sich auf die Ziele A und B.",
        Autonomy.Independent => "Freie Trupps sichern Ziele und schützen bei Bedarf das eigene HQ.",
        _ => throw new ArgumentOutOfRangeException(nameof(level))
    };
}

public partial class Main
{
    public Autonomy InitialAutonomy { get; init; } = Autonomy.Support;
    internal bool AutonomyOpen { get; private set; }
    private bool forSelection;
    internal Rect2 AutonomyButton => new(229,9,175,44);
    private Vector2 PanelOrigin => Size * .5f - new Vector2(347,269);
    internal Rect2 ScopeButton(bool selection) =>
        new(PanelOrigin + new Vector2(selection ? 352 : 30,83),new(312,41));
    internal Rect2 LevelButton(Autonomy level) =>
        new(PanelOrigin + new Vector2(30,139 + 64*(int)level),new(634,58));
    internal Rect2 InheritButton => new(PanelOrigin+new Vector2(30,410),new(309,40));
    internal Rect2 ReleaseButton => new(PanelOrigin+new Vector2(355,410),new(309,40));
    internal Rect2 SuccessionButton => new(PanelOrigin+new Vector2(291,459),new(373,32));
    private Rect2 CloseAutonomy => new(PanelOrigin+new Vector2(549,23),new(115,34));
    private Piece[] SelectedTroops() => view.Own.Where(p => p.Kind.GroundTroop() && p.Ready(view.Tick) &&
        session.Selection.Contains(p.Id)).ToArray();

    private void AutonomyStatus()
    {
        var troops = SelectedTroops();
        var button = AutonomyButton;
        var pos = button.Position;
        string title = troops.Length==0 ? view.DefaultAutonomy.Title() :
            troops.All(p=>view.Level(p)==view.Level(troops[0])) ? view.Level(troops[0]).Title() : "Gemischt";
        Fill(button,button.HasPoint(cursor) ? Hover : Slate);
        Frame(button,AutonomyOpen ? Brass : Trim);
        int custom = troops.Count(p=>p.Override!=null);
        string scope = custom>0 ? $"EIGENE STUFE   {custom}/{troops.Length}" :
            troops.Length==0 ? "AUTONOMIE" : $"VORGABE   ·   {troops.Length} gewählt";
        Text(scope,pos.X+10,pos.Y+16,11,Brass);
        Text(title,pos.X+10,pos.Y+35,15,Ivory);
        Text("F2",button.End.X-23,pos.Y+28,14,Brass,true);
    }

    private void DrawAutonomy()
    {
        var o = PanelOrigin;
        var troops = SelectedTroops();
        bool any = troops.Length>0;
        Fill(new(Vector2.Zero,Size),new("050f13ac"));
        var pane = new Rect2(o,new(694,538));
        Fill(pane,Ink);
        Frame(pane,Brass,1.7f);
        Text("BEFEHLE   /   BODENTRUPPS",o.X+30,o.Y+28,12,Brass);
        Text("Autonomie",o.X+30,o.Y+62,27,Ivory);
        if (any)
            Text("Tab   Auswahl / Vorgabe",o.X+431,o.Y+56,14,Muted,true);

        void Button(Rect2 area, string title, bool active=false, bool enabled=true)
        {
            Fill(area,!enabled ? Ink : area.HasPoint(cursor) ? Hover : active ? Active : Slate);
            Frame(area,active ? Mine : Trim,active ? 2 : 1);
            Text(title,area.GetCenter().X,area.GetCenter().Y+5,15,!enabled ? Patina : active ? Mine : Ivory,true);
        }
        Button(CloseAutonomy,"Zurück   Esc");
        Button(ScopeButton(false),$"Vorgabe   ·   {view.DefaultAutonomy.Title()}",!forSelection);
        Button(ScopeButton(true),$"Auswahl   ·   {troops.Length}",forSelection,any);
        foreach (var level in Enum.GetValues<Autonomy>())
        {
            var area = LevelButton(level);
            int count = troops.Count(p=>view.Level(p)==level);
            bool active = forSelection ? count==troops.Length : view.DefaultAutonomy==level;
            Fill(area,area.HasPoint(cursor) ? Hover : active ? Active : Slate);
            Frame(area,active ? Mine : Trim,active ? 2 : 1);
            var p = area.Position;
            var center = p + new Vector2(27,29);
            canvas.DrawCircle(center,14,Ink);
            Text(((int)level+1).ToString(),center.X,center.Y+5,14,Brass,true);
            Text(level.Title(),p.X+54,p.Y+22,16,active ? Mine : Ivory);
            if (active)
                Text(forSelection && troops.All(t=>t.Override==null) ? "VORGABE" : "AKTIV",p.X+578,p.Y+22,12,Mine,true);
            else if (forSelection && count>0)
                Text($"{count} von {troops.Length}",p.X+578,p.Y+22,13,Brass,true);
            Text(level.Description(Location.TrenchVictory,Practice),p.X+54,p.Y+44,14,Muted);
        }
        int custom = troops.Count(p=>p.Override!=null);
        int held = troops.Count(p=>p.CanRelease);
        Button(InheritButton,$"0   Vorgabe übernehmen   ·   {custom}",enabled:custom>0);
        Button(ReleaseButton,$"J   Freigeben   ·   {held} von {troops.Length}",enabled:held>0);
        Text("Wenn ein Offizier fällt",o.X+30,o.Y+480,15,Brass);
        Button(SuccessionButton,SuccessionLabel+"   ›",true);
        Text("Einzelbefehle gehen vor. Der Offizier führt den Zug auf jeder F2-Stufe.",o.X+30,o.Y+515,14,Muted);
    }

    private void ToggleAutonomy()
    {
        if (!AutonomyOpen)
        {
            Choose(null);
            StopCamera();
            forSelection = SelectedTroops().Length > 0;
            playtest?.Record(view.Tick,"F2",session.Selection,forSelection ? "Auswahl" : "Vorgabe");
        }
        AutonomyOpen = !AutonomyOpen;
        hud.QueueRedraw();
    }

    private void ApplyLevel(Autonomy? level)
    {
        bool selected = forSelection || level == null;
        var ids = SelectedTroops().Where(p=>level!=null || p.Override!=null).Select(p=>p.Id).ToArray();
        if (selected && ids.Length == 0) return;
        var error = session.Submit(new(PlayerAction.Autonomy,level==null ? 0 : (int)level+1,Units:selected ? ids : null));
        if (error==null && session.Attempt is { } run &&
            (selected ? SelectedTroops().Any(p=>p.Override!=level) : view.DefaultAutonomy!=level))
            run.Assist();
        view = session.View;
        routes.Clear();
        Notify(error ?? (selected ? $"Auswahl   ·   {ids.Length}" : "Vorgabe") +
            "   ·   " + (level?.Title() ?? $"Wie Vorgabe ({view.DefaultAutonomy.Title()})"));
        RecordInput(view.Tick,level==null ? "0" : selected ? "Override" : "Default",
            selected ? ids : [],message,rejected:error!=null);
        ToggleAutonomy();
    }

    private void ReleaseSelection()
    {
        expanded=null;
        if (duel!=null)
        {
            Notify(session.Submit(new(PlayerAction.Release,Units:[..session.Selection])) ?? "Freigabe vorgemerkt");
            if (AutonomyOpen) ToggleAutonomy();
            return;
        }
        int count = session.Release();
        view = session.View;
        routes.Clear();
        Notify(count==0 ? "Kein angehaltener Trupp gewählt" : $"Freigegeben   ·   {count}");
        RecordInput(view.Tick,"J",session.Selection,message,rejected:count==0);
        if (AutonomyOpen && count>0)
            ToggleAutonomy();
        hud.QueueRedraw();
    }

    private bool AutonomyInput(InputEvent input)
    {
        if (input is InputEventKey { Pressed:true, Echo:false, MetaPressed:false, AltPressed:false, CtrlPressed:false } key)
        {
            if (key.Keycode==Key.F2 || AutonomyOpen && key.Keycode is Key.Escape or Key.Space)
            {
                ToggleAutonomy();
                return true;
            }
            if (key.Keycode==Key.J)
            {
                ReleaseSelection();
                return true;
            }
            if (!AutonomyOpen) return false;
            if (key.Keycode==Key.Tab && SelectedTroops().Length>0)
                forSelection = !forSelection;
            else if (key.Keycode is >=Key.Key1 and <=Key.Key4)
                ApplyLevel((Autonomy)((int)key.Keycode-(int)Key.Key1));
            else if (key.Keycode==Key.Key0)
                ApplyLevel(null);
            hud.QueueRedraw();
            return true;
        }
        if (!AutonomyOpen) return false;
        if (input is InputEventMouseMotion motion)
        {
            cursor = motion.Position;
            hud.QueueRedraw();
        }
        if (input is InputEventMouseButton { Pressed:true } click)
        {
            cursor = click.Position;
            if (click.ButtonIndex==MouseButton.Right)
                ToggleAutonomy();
            else if (click.ButtonIndex==MouseButton.Left)
            {
                if (CloseAutonomy.HasPoint(cursor) || AutonomyButton.HasPoint(cursor)) ToggleAutonomy();
                else if (ScopeButton(false).HasPoint(cursor)) forSelection = false;
                else if (ScopeButton(true).HasPoint(cursor)) forSelection = SelectedTroops().Length>0;
                else if (InheritButton.HasPoint(cursor)) ApplyLevel(null);
                else if (ReleaseButton.HasPoint(cursor)) ReleaseSelection();
                else if (SuccessionButton.HasPoint(cursor)) CycleSuccession();
                else
                    foreach (var level in Enum.GetValues<Autonomy>())
                        if (LevelButton(level).HasPoint(cursor))
                            ApplyLevel(level);
            }
            hud.QueueRedraw();
        }
        return true;
    }
}
