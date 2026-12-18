using Godot;
using Redoubt;
using System;
using System.IO;
using System.Threading.Tasks;

public partial class Main
{
    internal DuelLink? Connection { get; init; }
    private Duel? duel;
    private bool leaveMenu;
    private string? disconnected;
    private Task? resultCheck;
    private ulong waitingSince;

    private void StartNetwork(DuelLink link)
    {
        duel=new Duel(link.Settings,link.Player);
        session=duel.Session;
        briefing=false;
        session.Submit(new(PlayerAction.Autonomy,(int)InitialAutonomy+1));
    }

    private bool AdvanceNetwork()
    {
        try
        {
            if (!duel!.TryStep(Connection!))
            {
                if (waitingSince==0) waitingSince=Time.GetTicksMsec();
                if (Time.GetTicksMsec()-waitingSince>1500 && messageTime<=0)
                    Notify("Warte auf die Gegenstelle …");
                return false;
            }
            if (waitingSince!=0 && Time.GetTicksMsec()-waitingSince>1500)
                Notify("Verbindung aktiv");
            waitingSince=0;
            if (duel.Feedback is { } feedback) Notify(feedback);
            return true;
        }
        catch (Exception ex)
        {
            EndNetwork(ex);
            return false;
        }
    }

    private void EndNetwork(Exception error)
    {
        Connection!.Dispose();
        disconnected=error is InvalidDataException ? "Ungültige Spieldaten oder abweichende Spielstände" :
            "Die Gegenstelle ist nicht mehr erreichbar.";
        session.Match.Paused=true;
        CloseNetworkPanels();
        ShowActions();
    }

    private void CloseNetworkPanels()
    {
        leaveMenu=false;
        AutonomyOpen=false;
        if (PlannerOpen) ClosePlanner();
        CancelTactical();
    }

    private void CheckResult()
    {
        if (resultCheck is not { IsCompleted:true } task) return;
        resultCheck=null;
        try { task.GetAwaiter().GetResult(); }
        catch (Exception ex) { EndNetwork(ex); return; }
        Connection!.Dispose();
        ShowActions();
    }

    // Unlike local play, an overlay must never stop the other player's clock.
    // Close drafts whose source or queue position changed during a step.
    private void RefreshNetworkPanels(BattleView previous)
    {
        if (planSource is { } old)
        {
            var current=Array.Find(view.Own,p=>p.Id==old.Id);
            if (current==null || current.PlatoonNumber!=old.PlatoonNumber ||
                planIndex!=null && (!view.Training.TryGetValue(old.Id,out var line) ||
                    !previous.Training.TryGetValue(old.Id,out var before) || line!=before))
                ClosePlanner();
            else
            {
                planSource=current;
                quote=view.PreviewPlatoon(current,draft);
            }
        }
        if (orphan is { } group)
        {
            var next=Array.Find(view.Platoons,g=>g.Number==group.Number);
            if (next==null || next.Leader!=null) ClosePlanner();
            else orphan=next;
        }
        if (AutonomyOpen && SelectedTroops().Length==0) forSelection=false;
        if (PlannerOpen || AutonomyOpen) hud.QueueRedraw();
    }

    private void DrawNetworkDialog(Vector2 c)
    {
        string title=disconnected!=null ? "Partie abgebrochen" :
            resultCheck!=null ? "Ergebnis wird geprüft" : "Netzwerkpartie verlassen?";
        Text(title,c.X,c.Y-70,25,Ivory,true);
        Text(disconnected ?? (resultCheck!=null ? "Beide Seiten vergleichen den Endstand." :
            "Die Partie läuft weiter. Verlassen trennt beide Seiten."),c.X,c.Y-13,17,Muted,true);
        Text(disconnected!=null ? "Für eine neue Partie brauchst du eine neue Einladung." :
            Location.Unit(Player),c.X,c.Y+29,16,Brass,true);
    }
}
