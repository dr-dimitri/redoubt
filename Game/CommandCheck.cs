using Godot;
using Redoubt;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class Lobby
{
    private Vector2 InfantryOrder(Main active,OrderKind? kind,int? zone=null)
    {
        if (zone!=null || !active.OrderRect(kind).HasArea())
            Click(active.ListButton(Main.OrderMenu.More).GetCenter());
        return zone is int index ? active.ZoneButton(index).GetCenter() : active.OrderRect(kind).GetCenter();
    }

    private async Task CheckCommandPanel(Main active, Piece[] units, bool capture)
    {
        var match = active.Current;
        var ids = units.Select(p => p.Id).ToArray();
        Vector2 Group(int slot) => active.GroupButton(slot).GetCenter();
        Vector2 Row(int index) => active.UnitRow(index).GetCenter();
        Vector2 Action(OrderKind? kind) => InfantryOrder(active,kind);
        void Check(bool ok,string detail)
        {
            if (!ok)
                throw new Exception($"Gruppenfenster {active.Location.Name} {match.Player} · {detail}");
        }

        Click(Row(0));
        Click(Row(1),shift:true);
        Click(Group(0));
        Click(Row(2));
        Click(Group(1));
        Press(Key.Q);
        Press(Key.Key3,meta:true);
        Check(match.Group(0).SetEquals(ids[..2]) && match.Group(1).SetEquals(ids[2..]) &&
            match.Group(2).SetEquals(ids),"Speichern");
        Click(Group(0));
        Check(match.Selection.SetEquals(ids[..2]),"Mausauswahl");
        Click(Group(1),shift:true);
        Check(match.Selection.SetEquals(ids),"Gruppen kombinieren");
        Press(Key.Key2,alt:true);
        Check(match.Selection.SetEquals(ids[2..]),"Tastenauswahl");
        Click(Group(4));
        Click(Row(0));
        Click(Group(4),MouseButton.Right);
        Check(match.Group(4).SetEquals([ids[0]]),"Ersetzen");
        Click(active.ClearButton(4).GetCenter());
        Check(match.Group(4).Count == 0 && match.Selection.SetEquals([ids[0]]),"Auflösen");
        Click(active.FoldButton.GetCenter());
        Press(Key.Key3,alt:true);
        Check(match.Selection.SetEquals(ids),"Auswahl bei ausgeblendeter Liste");
        if (capture) await Capture($"{active.Location.Name}-OhneListe");
        Click(active.FoldButton.GetCenter());

        Click(Action(OrderKind.Attack));
        Check(match.View.Own.All(p=>p.Target==null),"Verdecktes Ziel");
        Click(Action(OrderKind.Retreat));
        Check(match.View.Own.Any(p=>p.Assignment?.Kind==OrderKind.Retreat),"Rückzug");
        Click(Action(OrderKind.Stop));
        Check(match.View.Own.All(p=>p.Target==null && p.Assignment==null),"Halt");
        Press(Key.T);
        Press(Key.Space);
        Press(Key.S);
        Check(match.Match.Paused && match.View.Own.Any(p=>p.Assignment!=null),"Auftrag in Pause");
        Press(Key.Space);
        Press(Key.S);
        Check(match.View.Own.All(p=>p.Target==null),"Halt nach Pause");

        // Make contact through normal play. The HQ marker alone must not count.
        Click(Group(0));
        Click(active.Screen(active.Location.Base(match.Computer)),MouseButton.Right);
        for (int tick=0; tick<400 && !match.View.Contacts.Any(p=>match.View.Visible(p.Cell)); tick++)
            active._Process(.25);
        Click(Action(OrderKind.Attack));
        Check(match.View.Own.Any(p=>p.Assignment?.Kind==OrderKind.Attack),"Feind angreifen");
        Press(Key.S);
        Press(Key.F);
        Check(match.View.Own.Any(p=>p.Assignment?.Kind==OrderKind.Attack),"Angriff per Taste");
        Click(Action(null));
        Press(Key.F);
        if (capture)
        {
            for (int i=0; i<8; i++)
                active._Process(.06);
            await Capture($"{active.Location.Name}-Angriff");
        }
        Click(Group(0),twice:true);
        Press(Key.C);
        RestartGame();
        Check(match.Selection.Count==0 && Enumerable.Range(0,Session.GroupCount).All(i=>match.Group(i).Count==0),
            "Neustart");
        // Fill more rows than fit and scroll independently of world zoom.
        var home = active.Location.Base(match.Player);
        var cells = active.Location.Board.Cells().OrderBy(c=>c.Distance(home));
        var site = cells.First(c=>Battle.PlacementError(match.View,Kind.Barracks,c)==null);
        Check(match.Match.Build(match.Player,Kind.Barracks,site)==null,"Kaserne");
        active._Process(Kind.Barracks.Info().Seconds);
        int post = match.View.Own.Single(p=>p.Kind==Kind.Barracks).Id;
        int recruits = Math.Max(12,active.RowCount+1-ids.Length);
        Check(match.Match.Train(match.Player,post,Kind.Infantry,recruits)==null,"Verstärkung");
        active._Process(recruits*Kind.Infantry.Info().Seconds);
        var at = active.Screen(home);
        Click(Row(0),MouseButton.WheelDown);
        Click(Row(0));
        Check(match.Selection.SetEquals([ids[1]]) && active.Screen(home).IsEqualApprox(at),"Liste scrollen");
        Click(Row(0),MouseButton.WheelUp);
        if (capture)
        {
            Click(Row(0));
            Click(Row(1),shift:true);
            Click(Group(0));
            Click(Row(2));
            Click(Group(1));
            Click(Row(3));
            Click(Row(4),shift:true);
            Click(Row(5),shift:true);
            Click(Group(2));
            Press(Key.Q);
            Click(Group(3));
            Press(Key.H);
            Click(Group(0));
            Click(Action(OrderKind.Retreat));
            for (int i=0; i<14; i++)
                active._Process(.08);
            await Capture($"{active.Location.Name}-Gruppen");
        }
        RestartGame();
        GD.Print($"GRUPPEN OK {active.Location.Name} {match.Player}");
    }
}
