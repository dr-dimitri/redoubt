using Godot;
using Redoubt;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class Main
{
    private readonly HashSet<int> collapsedPlatoons = [];
    private readonly record struct RosterEntry(Piece? Unit, Platoon? Group);

    private RosterEntry[] Rows(Piece[]? units=null)
    {
        units ??= RosterRows();
        var rows = new List<RosterEntry>();
        foreach (var group in view.Platoons)
        {
            rows.Add(new(null,group));
            if (!collapsedPlatoons.Contains(group.Number))
                foreach (var unit in units.Where(p=>p.PlatoonNumber==group.Number).OrderBy(p=>p.Kind!=Kind.Officer))
                    rows.Add(new(unit,null));
        }
        foreach (var unit in units.Where(p=>p.PlatoonNumber==null))
            rows.Add(new(unit,null));
        return rows.ToArray();
    }

    private void DrawPlatoon(Platoon group,Rect2 r)
    {
        var members = view.Members(group.Number).ToArray();
        int selected=members.Count(p=>session.Selection.Contains(p.Id));
        var leader = members.FirstOrDefault(p=>p.Id==group.Leader);
        var tint = leader==null ? Enemy : Brass;
        var pos = r.Position;
        Fill(r,r.HasPoint(cursor) ? Hover : Active);
        Frame(r,selected==members.Length ? Mine : Trim);
        Text(collapsedPlatoons.Contains(group.Number) ? "▸" : "▾",pos.X+12,pos.Y+24,14,tint,true);
        Text($"{group.Number}. Zug   {PlatoonCount(members.Length,selected)}",pos.X+24,pos.Y+15,12,tint);
        Text(leader?.Name switch { "Second Lieutenant"=>"2nd Lt", "Oberleutnant"=>"Oblt.",
            "Lieutenant"=>"Lt", "Hauptmann"=>"Hptm.", "Leutnant"=>"Lt.", "Captain"=>"Capt.", _=>"–" },
            r.End.X-22,pos.Y+15,11,Patina,true);
        Text(group.Status(view),pos.X+24,pos.Y+31,12,Ivory);
    }

    private void SelectPlatoon(Platoon group,InputEventMouseButton click)
    {
        if (cursor.X<UnitRow(0).Position.X+24)
        {
            if (!collapsedPlatoons.Add(group.Number)) collapsedPlatoons.Remove(group.Number);
            return;
        }
        PickPlatoon(group.Number,click.ShiftPressed,click.DoubleClick);
    }

    private void PickPlatoon(int number,bool extend,bool center)
    {
        var ids=view.Members(number).Select(p=>p.Id);
        // Add missing members of a partial selection. A second Shift-click
        // removes a complete platoon, just like the individual roster rows.
        if (extend && !ids.All(session.Selection.Contains)) ids=ids.Except(session.Selection);
        session.Select(ids,extend);
        if (center) CenterSelection();
    }

    // Defer a lone Z until release. A digit consumes the chord even if
    // the number is vacant, so selection never issues a capture or build.
    private enum ZKey { Up, Held, Used }
    private ZKey zKey;
    private bool PlatoonShortcut(InputEvent input)
    {
        if (Stopped || input is InputEventMouseButton { Pressed:true })
        {
            zKey=ZKey.Up;
            return false;
        }
        if (input is not InputEventKey { Echo:false } key) return false;
        if (key.Keycode==Key.Z)
        {
            bool capture=!key.Pressed && zKey==ZKey.Held;
            zKey=key.Pressed && !key.CtrlPressed && !key.AltPressed && !key.MetaPressed ? ZKey.Held : ZKey.Up;
            if (capture) CommandKey(key);
            return true;
        }
        if (zKey==ZKey.Up || !key.Pressed || key.Keycode==Key.Shift) return false;
        if (key.Keycode is <Key.Key0 or >Key.Key9 || key.CtrlPressed || key.AltPressed || key.MetaPressed)
        {
            zKey=ZKey.Up;
            return false;
        }
        zKey=ZKey.Used;
        int number=key.Keycode==Key.Key0 ? 10 : (int)key.Keycode-(int)Key.Key0;
        int row=Array.FindIndex(Rows(),r=>r.Group?.Number==number);
        if (row<0)
            Notify($"Zug {number} ist nicht aufgestellt");
        else
        {
            Choose(null);
            PickPlatoon(number,key.ShiftPressed,false);
            if (row<firstRow || row>=firstRow+RowCount) firstRow=row;
        }
        return true;
    }

    internal enum Management { Enlist, Detach, Defend, Tactic, Recall, Commission, Request, Reinforce, Disband }
    private static readonly OrderButton[] administration =
    [
        new(null,"Zug bilden / unterstellen",Key.None,"Einen Offizier und bis zu zwölf Fußtrupps wählen.",Action:Management.Enlist),
        new(null,"Herauslösen",Key.None,"Markierte Mitglieder aus ihrem Zug nehmen. Der Offizier bleibt.",Action:Management.Detach),
        new(null,"Gebiet verteidigen",Key.None,"Im Umkreis von sechs Feldern in Deckung gehen. Freie Häuser werden beim nächsten Auftrag verlassen.",Action:Management.Defend),
        new(null,"Taktik",Key.None,"Klicken, um die Marschtaktik dieses Zugs zu wechseln.",Action:Management.Tactic),
        new(null,"Sicherung zurückrufen",Key.None,"Die Sicherung bricht den Kampf ab und sucht einen sicheren Weg zum Offizier.",Action:Management.Recall),
        new(null,"Offizier zuweisen",Key.None,"Mit einem führungslosen Zug einen freien Offizier markieren.",Action:Management.Commission),
        new(null,"Ersatzoffizier bestellen",Key.None,"Ersatz in einer Kaserne ausbilden und vor Ort übernehmen lassen.",Action:Management.Request),
        new(null,"Verluste ersetzen",Key.None,"Fehlende Trupps einmalig bestellen. Nachschub wird bei Ausbildungsbeginn fällig.",Action:Management.Reinforce),
        new(null,"Zug auflösen",Key.None,"Mitglieder freigeben. Direkte Aufträge und Bestellungen bleiben erhalten.",Action:Management.Disband)
    ];

    private Platoon? FocusedPlatoon()
    {
        var selected = view.Platoons.Where(g=>view.Members(g.Number).Any(p=>session.Selection.Contains(p.Id))).ToArray();
        return selected.Length==1 ? selected[0] : null;
    }

    private bool CanEnlist => view.Own.Any(p=>session.Selection.Contains(p.Id) && p.Kind.GroundTroop() &&
        p.Kind!=Kind.Officer && p.PlatoonNumber==null);

    private void EnlistAt(int officerId) => Manage(Management.Enlist,officerId);

    private void Manage(Management action, int? recipient=null)
    {
        var group = FocusedPlatoon();
        var ids = session.Selection.ToHashSet();
        if (recipient is int leader) ids.Add(leader);
        var selected = view.Own.Where(p=>ids.Contains(p.Id)).ToArray();
        var officer = selected.FirstOrDefault(p=>p.Kind==Kind.Officer && p.PlatoonNumber==null);
        var match = session.Match;
        int n = group?.Number ?? 0;
        var error = action switch
        {
            Management.Enlist => match.Enlist(Player,ids),
            _ when group==null => "Mitglieder genau eines Zugs wählen",
            Management.Detach => match.Detach(Player,n,selected.Where(p=>p.Kind!=Kind.Officer).Select(p=>p.Id)),
            Management.Defend when group.Leader is int id =>
                match.DirectPlatoon(Player,n,Mission.Defend,view.Own.Single(p=>p.Id==id).Cell),
            Management.Defend => "Zuerst einen Offizier zuweisen",
            Management.Tactic => match.SetTactic(Player,n,group.Tactic switch
            {
                MarchTactic.Closed => MarchTactic.Flexible,
                MarchTactic.Flexible => MarchTactic.Objective,
                MarchTactic.Objective => MarchTactic.Bounding,
                _ => MarchTactic.Closed
            }),
            Management.Recall => match.RecallScreen(Player,n),
            Management.Commission when officer!=null && selected.Count(p=>p.Kind==Kind.Officer)==1 =>
                match.ReplaceOfficer(Player,n,officer.Id),
            Management.Commission => "Einen freien Offizier hinzuwählen",
            Management.Request => match.Reinforce(Player,n,true),
            Management.Reinforce => match.Reinforce(Player,n,false),
            Management.Disband => match.Disband(Player,n),
            _ => "Unbekannter Auftrag"
        };
        var label = administration.Single(o=>o.Action==action).Caption;
        RecordInput(view.Tick,label,ids,error ?? "OK",training:action is Management.Request or Management.Reinforce);
        view = session.View;
        if (error==null && action==Management.Tactic)
        {
            expanded=OrderMenu.Platoon;
            label+=" · "+FocusedPlatoon()!.TacticLabel;
        }
        if (error==null && action==Management.Enlist && FocusedPlatoon() is Platoon formed)
        {
            collapsedPlatoons.Remove(formed.Number);
            session.Select(view.Members(formed.Number).Select(p=>p.Id),false);
            firstRow = Array.FindIndex(Rows(),r=>r.Group==formed);
        }
        Notify(error ?? $"{label} · bestätigt");
        routes.Clear();
    }

    private const int StrengthHeight = 178;
    private void DrawStrength()
    {
        var r = MenuArea;
        float x = r.Position.X+14, y = r.End.Y-StrengthHeight;
        Line(new(x,y),new(r.End.X-14,y),Trim);
        if (FocusedPlatoon() is not Platoon group)
        {
            Text("SO BILDEST DU EINEN ZUG",x,y+28,14,Brass);
            Text("Trupps auswählen, dann Umschalt",x,y+55,14,Ivory);
            Text("+ Rechtsklick auf den Offizier.",x,y+76,14,Ivory);
            Text("Oder beim Offizier ausbilden.",x,y+97,14,Ivory);
            Text("M   Position     U   Patrouille",x,y+128,14,Mine);
            Text("Z   Einnahme     T   Rückzug",x,y+150,14,Mine);
            return;
        }
        var missing = view.Missing(group).ToArray();
        var decision=group.Decision;
        Text($"{group.Number}. ZUG  ·  {group.Order?.Label ?? "Sammeln"}",x,y+22,14,Brass);
        Text("Ist    Soll    Bestellt",x+158,y+22,12,Patina);
        foreach (var kind in Recruits.Where(k=>k!=Kind.Officer))
        {
            y+=decision==null ? 22 : 18;
            Text(kind.Info().Name,x,y+22,14,Ivory);
            Text(view.Members(group.Number).Count(p=>p.Kind==kind).ToString(),x+165,y+22,14,Mine,true);
            Text(group.Strength.Count(k=>k==kind).ToString(),x+201,y+22,14,Ivory,true);
            Text(view.Pending(group.Number,kind).ToString(),x+249,y+22,14,Patina,true);
        }
        int cost = view.UnlimitedSupply ? 0 : missing.Sum(b=>b.Kind.Info().Cost*b.Count);
        string officer = group.Leader!=null || group.Replacement!=null ? "" :
            view.Pending(group.Number,Kind.Officer)>0 ? "  ·  Offizier bestellt" :
            view.UnlimitedSupply ? "  ·  Offizier frei" : $"  ·  Offizier {Kind.Officer.Info().Cost}";
        bool split=group.Screen!=null || group.Bound!=null;
        Text($"{missing.Sum(b=>b.Count)} fehlen  ·  {cost} Nachschub{officer}",x,y+(split || decision!=null ? 42 : 51),13,Brass);
        if (group.Screen is { } contact)
        {
            int count=contact.Detail.Length;
            string task=group.Returning!=null ? "Rückkehr" : "Sicherung";
            Text($"Hauptteil {view.Members(group.Number).Count()-count-1} + Offizier    ·    {task} {count}",x,y+61,13,Mine);
        }
        if (group.Bound is { } bound)
        {
            string task=bound.CheckingRoute ? "bereit" : "rückt vor";
            Text($"{bound.MovingName} {task} · {bound.Moving.Length}     {bound.CoverName} sichert · {bound.Covering.Length}",x,y+61,13,Mine);
        }
        if (group.Bound is { CheckingRoute:true })
            Text("Offizier prüft den Marschweg",x,r.End.Y-8,13,Ivory);
        else if (decision!=null)
            Text($"{decision.Choice.Label}  ·  {decision.Reason}",x,r.End.Y-8,13,Ivory,maxWidth:r.Size.X-24);
    }
}
