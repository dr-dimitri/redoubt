using Godot;
using Redoubt;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class Lobby
{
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
        Press(Key.O);
        Press(Key.Y);
        Press(Key.Key1);
        await Frame();
        await Capture("Ausbildung-Zug");
        Press(Key.Escape);
        active._Process(22);
        Press(Key.Q);
        void Menu() => Click(active.ListButton(Main.UnitList.Platoon).GetCenter());
        Menu();
        Click(active.Entry(0).GetCenter());
        if (match.View.Platoons.Length!=1 || match.View.Members(1).Count()!=6)
            throw new Exception("Zugbildung per Menü");
        Click(active.UnitRow(0).GetCenter());
        Press(Key.Z);
        active._Process(3);
        if (match.View.Platoons[0].Order?.Task!=Mission.Capture)
            throw new Exception("Zugauftrag per Z");
        Menu();
        await Frame();
        await Capture("Zug");
        Click(active.Entry(6).GetCenter());
        if (match.View.Platoons.Length!=0 || match.View.Own.Any(p=>p.PlatoonNumber!=null))
            throw new Exception("Zug auflösen");
        GD.Print("ZUGMENÜ OK");
    }

    private async Task CheckForwardBarracks(Main active)
    {
        var match = active.Current;
        var unit = match.View.Own.Single(p=>p.Kind==Kind.Infantry);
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
