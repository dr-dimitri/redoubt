using Godot;
using Redoubt;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class Lobby
{
    private async Task CheckLine(Main active, bool capture)
    {
        var match = active.Current;
        var view = match.View;
        var home = view.Map.Base(view.Side);
        var path = view.Board.Cells().Where(c=>c.Within(home,Battle.BaseRadius))
            .OrderBy(c=>c.Distance(home))
            .Select(c=>Battle.ConstructionPath(c,new(c.X+2,c.Y+3)))
            .First(cells=>cells.All(c=>Battle.SectionError(view,Kind.Sandbags,c)==null));
        if (capture) ScrollMap(active,path[2],MouseButton.WheelUp,14);
        Press(Key.Key4);
        Click(active.Screen(path[0]));
        Press(Key.Escape);
        if (match.View.Supply!=view.Supply || match.View.Lines.Count!=0 || match.Match.Paused)
            throw new Exception("Abbruch der Baulinie");
        Press(Key.Key4);
        var from=active.Screen(path[0]);
        var to=active.Screen(path[^1]);
        using var down=new InputEventMouseButton { ButtonIndex=MouseButton.Left, Pressed=true, Position=from, GlobalPosition=from };
        GetViewport().PushInput(down,true);
        using var drag=new InputEventMouseMotion { Position=to, GlobalPosition=to,
            Relative=to-from, ButtonMask=MouseButtonMask.Left };
        GetViewport().PushInput(drag,true);
        await Frame();
        if (capture) await Capture($"{active.Location.Name}-Baulinie");
        using var up=new InputEventMouseButton { ButtonIndex=MouseButton.Left, Position=to, GlobalPosition=to };
        GetViewport().PushInput(up,true);
        if (match.View.Supply!=view.Supply-Kind.Sandbags.Info().Cost ||
            match.View.Lines.SingleOrDefault()?.Pending.SequenceEqual(path.Skip(1))!=true)
            throw new Exception("Abschnitte oder Preis nach Ziehen der Baulinie");
        active._Process(Kind.Sandbags.Info().Seconds*path.Length);
        if (match.View.Own.Count(p=>p.Kind==Kind.Sandbags && p.Ready(match.View.Tick))!=path.Length)
            throw new Exception("Unvollständige Baulinie");
        GD.Print($"BAULINIE OK {active.Location.Name} {match.Player}");
    }

    private async Task CheckTraining(Main active, Cell site, bool capture)
    {
        var match = active.Current;
        Press(Key.N);
        Click(active.Screen(site));
        active._Process(Kind.Barracks.Info().Seconds);
        int id = match.View.Own.Single(p=>p.Kind==Kind.Barracks && p.Cell==site).Id;
        Click(active.Screen(site));
        int supply = match.View.Supply;
        RallyMode? Mode() => match.View.Own.Single(p=>p.Id==id).Rally;
        if (Mode()!=RallyMode.Trench)
            throw new Exception("Kaserne am HQ ohne Grabenverteilung");
        Click(active.RallyButton(RallyMode.Defend).GetCenter());
        Press(Key.Escape);
        Click(active.Screen(site));
        if (Mode()!=RallyMode.Defend || !match.Selection.SetEquals([id]))
            throw new Exception("Kasernenwahl nach erneuter Auswahl verloren");
        Press(Key.G);
        if (Mode()!=RallyMode.Trench || match.View.Supply!=supply || match.View.Training.ContainsKey(id))
            throw new Exception("Ausrücken per G");
        void Add(int row, int column) => Click(active.RecruitButton(row,column).GetCenter());
        Add(0,2);
        Add(1,1);
        Add(2,1);
        Add(3,0);
        Add(3,0);
        if (!match.View.Training.TryGetValue(id,out var line) || !line.Batches.SequenceEqual(
            [new Batch(Kind.Infantry,10),new Batch(Kind.Sniper,5),new Batch(Kind.Flame,5),new Batch(Kind.Pioneer,2)]) ||
            match.View.Supply!=supply-Kind.Infantry.Info().Cost)
            throw new Exception("Ausbildung über die Kasernenleiste fehlgeschlagen");
        active._Process(1.5);
        if (capture)
        {
            Press(Key.C);
            ScrollMap(active,site,MouseButton.WheelUp,10);
            active._Process(0);
            await Frame();
            await Capture($"{active.Location.Name}-Kaserne");
        }
        Click(active.BatchRect(3).GetCenter(),MouseButton.Right);
        if (match.View.Training[id].Count!=21)
            throw new Exception("Einzelstorno");
        Click(active.BatchRect(1).GetCenter()+Vector2.Right*36);
        if (match.View.Training[id].Count!=16)
            throw new Exception("Sammelstorno");
        Press(Key.Escape);
        Press(Key.Key2);
        if (match.View.Training[id].Count!=16) throw new Exception("Bestellung ohne eigene Auswahl");
        Click(active.Screen(site));
        Press(Key.Key2);
        if (match.View.Training[id].Batches[^1]!=new Batch(Kind.Sniper,1))
            throw new Exception("Scharfschütze über Kurztaste");
        Press(Key.Escape);
        GD.Print($"KASERNE OK {active.Location.Name} {match.Player}");
    }

    private async Task CheckPlatoon(Main active, Cell site)
    {
        var match = active.Current;
        Press(Key.H);
        Press(Key.N);
        Click(active.Screen(site));
        active._Process(8);
        Click(active.Screen(site));
        PickByNumber(Key.Key2);
        Require(match.Selection.SetEquals(match.View.Members(2).Select(p=>p.Id)) && match.View.Training.Count==0,
            "Z + 2 in der Kaserne");
        Click(active.Screen(site));
        Press(Key.O);
        Press(Key.Y);
        Press(Key.Key1);
        await Frame();
        await Capture("Ausbildung-Zug");
        Press(Key.Escape);
        active._Process(22);
        Press(Key.Q);
        for (int i=0;i<3;i++)
            Click(active.UnitRow(i).GetCenter(),shift:true);
        void Menu() => Click(active.ListButton(Main.OrderMenu.Platoon).GetCenter());
        Menu();
        Click(active.ManagementEntry(Main.Management.Enlist).GetCenter());
        if (match.View.Platoons.Length!=4 || match.View.Members(4).Count()!=3)
            throw new Exception("Zugbildung per Menü");
        Press(Key.Z);
        active._Process(3);
        if (match.View.Platoons[3].Order?.Task!=Mission.Capture)
            throw new Exception("Zugauftrag per Z");
        Menu();
        await Frame();
        await Capture("Zug");
        Click(active.ManagementEntry(Main.Management.Disband).GetCenter());
        if (match.View.Platoons.Length!=3 || match.View.Own.Count(p=>p.Kind.GroundTroop() && p.PlatoonNumber==null)!=3)
            throw new Exception("Zug auflösen");
        // Pick the free officer, order directly, then add an existing squad
        // through the platoon header and another through the map.
        int leader = match.View.Own.Single(p=>p.Kind==Kind.Officer && p.PlatoonNumber==null).Id;
        Rect2 Row(int index) => active.RosterSlot(3+index);
        await Frame();
        Click(Row(0).GetCenter());
        int barracks=match.View.Own.Single(p=>p.Kind==Kind.Barracks).Id;
        Click(active.RecruitButton(0,2).GetCenter());
        Require(match.View.Pending(4,Kind.Infantry)==12 && match.Match.CancelTraining(match.Player,barracks,0,true),
            "Zwölf Trupps beim Offizier bestellen und stornieren");
        active._Process(Session.StepSeconds);
        Press(Key.Key1);
        Click(active.RecruitButton(3,1).GetCenter());
        var group = match.View.Platoons.Last();
        if (!match.Selection.SetEquals([leader]) || group.Leader!=leader ||
            match.View.Pending(group.Number,Kind.Infantry)!=1 || match.View.Pending(group.Number,Kind.Pioneer)!=5)
            throw new Exception("Ausbildung beim Offizier");
        await Frame();
        await Capture("Offiziersauftrag");
        Click(active.SwitchDeck.GetCenter());
        Click(active.SwitchDeck.GetCenter());
        Click(active.UnitRow(0).GetCenter(),MouseButton.WheelDown);
        Click(Row(2).GetCenter());
        Click(Row(0).GetCenter(),MouseButton.Right,shift:true);
        if (match.View.Members(group.Number).Count()!=2)
            throw new Exception("Zuweisung über Zugzeile");
        Click(Row(1).GetCenter(),twice:true);
        Click(Row(3).GetCenter());
        var officer = match.View.Own.Single(p=>p.Id==leader);
        Click(active.Screen(officer.Cell),MouseButton.Right,shift:true);
        if (match.View.Members(group.Number).Count()!=3)
            throw new Exception("Zuweisung auf der Karte");
        active.CheckSection(Main.OrderMenu.Platoon,"Position","Verteidigen","Patrouille","Einnehmen","Rückzug");
        Click(active.Special("Gebiet verteidigen").GetCenter());
        active._Process(32);
        if (match.View.Platoons.Last().Order?.Task!=Mission.Defend ||
            match.View.Members(group.Number).Count()!=9 || !match.Selection.SetEquals(match.View.Members(group.Number).Select(p=>p.Id)))
            throw new Exception("Zugverteidigung mit Nachschub");
        Click(Row(1).GetCenter(),twice:true);
        await Frame();
        await Capture("Verteidigung");

        // Four remaining slots, then the original full platoon case in area A.
        Click(active.RecruitButton(0,1).GetCenter());
        var zone = active.Location.Zones[0].Cell;
        match.Command(zone);
        active._Process(110);
        Click(active.Special("Gebiet verteidigen").GetCenter());
        active._Process(30);
        var defenders = match.View.Members(group.Number).ToArray();
        int craters = defenders.Count(p=>active.Location.Crater(p.Cell));
        if (defenders.Length!=13 || defenders.Select(p=>p.Cell).Distinct().Count()!=13 ||
            match.View.Platoons.Last().Order is not { Task:Mission.Defend } defence || defence.Goal!=zone ||
            match.View.Control[0]!=match.Player || craters<7)
            throw new Exception($"Gebiet A · {craters} Trichter · "+string.Join(" ",defenders.Select(p=>$"{p.Kind}{p.Cell}>{p.Station}")));
        Click(Row(0).GetCenter(),twice:true);
        Click(Row(1).GetCenter());
        await Frame();
        await Capture("Verteidigung-A");
        var edge = new Cell(37,29);
        match.Command(edge);
        active._Process(80);
        // A single subordinate has no direct defence button. The explicit
        // platoon menu must still address the entire formation.
        match.Select([defenders.First(p=>p.Kind!=Kind.Officer).Id],false);
        Menu();
        Click(active.ManagementEntry(Main.Management.Defend).GetCenter());
        active._Process(30);
        var posts = match.View.Members(group.Number).ToDictionary(p=>p.Id,p=>p.Cell);
        if (match.View.Platoons.Last().Order is not { Task:Mission.Defend } order || order.Goal!=edge ||
            posts.Count!=13 || posts.Values.Count(active.Location.Crater)!=4)
            throw new Exception("Stellungen am südlichen Kartenrand");
        for (int tick=0;tick<20*Battle.TicksPerSecond;tick++)
        {
            active._Process(Session.StepSeconds);
            if (match.View.Members(group.Number).Any(p=>p.Cell!=posts[p.Id] || p.Station!=p.Cell))
                throw new Exception($"Wechsel der Verteidigungsstellung nach {tick} Schritten");
        }
        Click(Row(0).GetCenter(),twice:true);
        Click(Row(1).GetCenter());
        await Frame();
        await Capture("Verteidigung-Kartenrand");
        GD.Print($"ZUGMENÜ OK · Gebiet A · {craters} Trichter · Kartenrand 20 s stabil");

        Require(match.Match.Train(match.Player,barracks,Kind.Officer,6)==null,"Weitere Offiziere");
        active._Process(55);
        foreach (var free in match.View.Own.Where(p=>p.Kind==Kind.Officer && p.PlatoonNumber==null))
            Require(match.Match.TrainForOfficer(match.Player,free.Id,Kind.Infantry)==null,"Züge 5 bis 10");
        active._Process(28);
        var before=match.View;
        PickByNumber(Key.Key0);
        Require(match.Selection.Count==2 && match.Selection.SetEquals(before.Members(10).Select(p=>p.Id)) &&
            before.Platoons.SequenceEqual(match.View.Platoons) && match.View.Training.Count==0,
            "Z + 0 wählt den zehnten Zug ohne Einnahmebefehl");
        GD.Print("ZUGAUSWAHL OK · Z + 0");
    }

    private async Task CheckForwardBarracks(Main active)
    {
        var match = active.Current;
        var unit = match.View.Members(1).First(p=>p.Kind==Kind.Infantry);
        match.Match.Detach(match.Player,1,[unit.Id]);
        match.Match.Order(match.Player,[unit.Id],OrderKind.Capture,0);
        active._Process(55);
        var zone = active.Location.Zones[0].Cell;
        var site = new Cell(zone.X-2,zone.Y+1);
        Press(Key.N);
        Click(active.Screen(site));
        active._Process(Kind.Barracks.Info().Seconds);
        var post = match.View.Own.Single(p=>p.Kind==Kind.Barracks);
        if (post.Cell!=site || post.Rally!=RallyMode.Defend)
            throw new Exception("Kaserne im Niemandsland ohne örtliche Verteidigung");
        Click(active.Screen(site));
        Click(active.RecruitButton(0,1).GetCenter());
        active._Process(Kind.Infantry.Info().Seconds*5+10);
        var recruits = match.View.Own.Where(p=>p.Id>post.Id).ToArray();
        if (recruits.Length!=5 || recruits.Any(p=>p.Automatic?.DefendAt!=site ||
            p.Target!=null || p.Cell.Distance(site) is <2 or >6))
            throw new Exception("Neue Trupps verteidigen die vorgeschobene Kaserne nicht");
        Press(Key.C);
        ScrollMap(active,site,MouseButton.WheelUp,10);
        active._Process(0);
        await Frame();
        await Capture("Kaserne-Niemandsland");
        Press(Key.Key2);
        Click(active.RallyButton(RallyMode.Trench).GetCenter());
        active._Process(Kind.Sniper.Info().Seconds);
        if (match.View.Own.MaxBy(p=>p.Id) is not { Kind:Kind.Sniper, Automatic.Trench:true } ||
            match.View.Own.Count(p=>p.Automatic?.DefendAt==site)!=5)
            throw new Exception("Kasernenwechsel bei laufender Ausbildung");
        GD.Print("KASERNE IM NIEMANDSLAND OK");
    }
}
