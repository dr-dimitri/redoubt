using Godot;
using Redoubt;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class Main
{
    internal int PlannedSquads => draft.Roster.Length;

    internal void CheckPresetStorage()
    {
        const string path="user://zugvorlagen-test.cfg";
        if (!Sounds.IsTest) throw new Exception("Testlauf erwartet");
        var saved=new PlatoonPreset("Eigener Zug",draft.Roster);
        var book=new PlatoonBook { Mode=Succession.Automatic };
        book.Presets.Add(saved);
        if (!book.Save(path)) throw new Exception("Zugvorlage speichern");
        var loaded=new PlatoonBook();
        loaded.Load(path);
        DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(path));
        if (loaded.Mode!=book.Mode || loaded.Presets.Last().Name!=saved.Name ||
            !loaded.Presets.Last().Roster.SequenceEqual(saved.Roster)) throw new Exception("Zugvorlage laden");
    }

    internal void EnterPresetName(string text)
    {
        if (!planName.Visible || !planName.HasFocus()) throw new Exception("Namensfeld ohne Fokus");
        planName.Text=text;
    }

    internal BuildMenuLayout CheckBuildMenu(Kind kind)
    {
        if (BuildingMenu is not BuildMenuLayout menu || menu.Site.Kind!=kind ||
            !FieldArea.Encloses(menu.Bounds) || menu.Bounds.Intersects(MiniMap) ||
            OnMap(menu.Bounds.GetCenter()) || OnMap(menu.Bounds.Position))
            throw new Exception($"Baumenü für {kind} fehlt oder überlappt bei {Size}");
        for (int i=0;i<menu.Rows;i++)
        {
            var row=menu.Row(i);
            if (!menu.Bounds.Encloses(row) || menu.Close.Intersects(row) ||
                i>0 && menu.Row(i-1).Intersects(row))
                throw new Exception($"Baumenü {kind} · Zeile {i}");
            for (int q=0;q<menu.Buttons;q++)
                if (!row.Encloses(menu.Button(i,q)) || q>0 && menu.Button(i,q-1).Intersects(menu.Button(i,q)))
                    throw new Exception($"Baumenü {kind} · Menge {q} in Zeile {i}");
        }
        return menu;
    }

    internal Rect2 RecruitButton(int i,int q)
    {
        if (TrainingOfficer()!=null) return OfficerButton(i,q);
        if (TrainingPost is not Piece post) throw new Exception("Kein Produktionsgebäude gewählt");
        return CheckBuildMenu(post.Kind).Button(i,q);
    }

    // Let two production lines run for five ticks. Extra rendered frames
    // between ticks must not rebuild the sidebar.
    internal async Task CheckProductionFrames()
    {
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        int draws=0, menus=0, start=view.Tick;
        void Count() => draws++;
        void CountMenu() => menus++;
        bool input=IsProcessingUnhandledInput();
        SetProcessUnhandledInput(false);
        groups.Draw+=Count;
        cards.Draw+=CountMenu;
        try
        {
            for (int i=0; i<80; i++)
            {
                // Keep the display awake without sending mouse events to the HUD.
                Motion?.Invoke();
                _Process(Session.StepSeconds/16);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            }
        }
        finally
        {
            groups.Draw-=Count;
            cards.Draw-=CountMenu;
            SetProcessUnhandledInput(input);
        }
        if (draws!=5 || menus>draws || view.Tick-start!=5)
            throw new Exception($"Produktionsanzeige · {draws} Leiste, {menus} Menü in {view.Tick-start} Schritten");
        GD.Print($"PRODUKTIONSANZEIGE OK · {draws} Leiste, {menus} Menü in 80 Bildern");
    }
}

public partial class Lobby
{
    private async Task CheckBuildings(Main active,bool capture)
    {
        var match=active.Current;
        Vector2 Row(int index) => active.SidebarRow(index).GetCenter();
        Piece Site(Kind kind) => match.View.Own.Single(p=>p.Kind==kind);
        Cell Ground(Kind kind) => active.Location.Board.Cells().OrderBy(c=>c.Distance(active.Location.Base(match.Player)))
            .First(c=>Battle.PlacementError(match.View,kind,c)==null);

        Click(Row(0));
        Require(match.Selection.SetEquals([Site(Kind.HQ).Id]),"HQ aus der Seitenleiste");
        Click(active.FoldButton.GetCenter());
        var folded=active.CheckBuildMenu(Kind.HQ);
        Require(folded.Anchor==null && !folded.Bounds.Intersects(active.FoldButton),"Baumenü bei eingeklappter Leiste");
        Click(active.FoldButton.GetCenter());
        Click(active.CheckBuildMenu(Kind.HQ).Close.GetCenter());
        Require(active.BuildingMenu==null && !match.Match.Paused,"Baumenü schließen");
        Click(Row(0));
        var card=active.CheckBuildMenu(Kind.HQ).Row(0).GetCenter();
        Click(card);
        Click(card,twice:true);
        Require(active.BuildingMenu==null && !match.View.Own.Any(p=>p.Kind==Kind.Barracks),
            "Doppelklick auf Baukarte platziert nichts unter dem Menü");
        Click(active.Screen(Ground(Kind.Barracks)));
        Click(Row(2));
        Click(Row(2),twice:true);
        Click(active.Screen(Ground(Kind.Factory)));
        Require(match.View.Own.Count(p=>p.Kind==Kind.Factory)==1,"Bauvorschau nach Doppelklick");
        var barracks=Site(Kind.Barracks);
        active._Process(4);
        Click(Row(1));
        Press(Key.Key1);
        Require(active.BuildingMenu==null && match.View.Training.Count==0 && active.Progress(barracks) is { Seconds:4,Fraction:.5f },
            "Baustelle ohne Produktion");
        active._Process(8);
        var factory=Site(Kind.Factory);
        Click(Row(2));
        var menu=active.CheckBuildMenu(Kind.Factory);
        var camera=active.CameraState;
        Click(menu.Row(0).GetCenter(),MouseButton.WheelUp);
        active.AdvanceCamera(.055f);
        Click(menu.Button(1,1).GetCenter(),MouseButton.Right);
        Click(menu.Row(1).GetCenter());
        Click(active.MiniMap.End+new Vector2(115,-10));
        Require(match.Selection.SetEquals([factory.Id]) && active.CameraState==camera && match.View.Training.Count==0,
            "Keine Kartenbewegung und keine Bestellung neben den Mengen oder im alten Baubereich");
        Click(active.RecruitButton(2,0).GetCenter());
        Require(active.Progress(factory) is { Product:Kind.Heavy,TicksLeft:null,Fraction:0 },
            "Warten auf Nachschub");
        if (capture) await Capture($"{active.Location.Name}-Waffenfabrik");
        Click(menu.Close.GetCenter());
        Require(active.BuildingMenu==null && match.Selection.SetEquals([factory.Id]),"Nur das Baumenü schließen");
        Click(active.BatchRect(0).GetCenter(),MouseButton.Right);
        Require(active.Progress(factory)==null,"Storno bei geschlossenem Baumenü");
        active._Process(12);
        Click(Row(2));
        Click(active.RecruitButton(0,0).GetCenter());
        Click(Row(1));
        Click(active.RecruitButton(0,1).GetCenter());
        Click(Row(0));
        if (capture) await active.CheckProductionFrames();
        else active._Process(1.25);
        Require(match.Selection.SetEquals([Site(Kind.HQ).Id]) &&
            active.Progress(barracks) is { Product:Kind.Infantry,Seconds:3,Fraction:.3125f } &&
            active.Progress(factory) is { Product:Kind.Light,Seconds:6 } && match.View.Training[barracks.Id].Count==5,
            "Zwei unabhängige Fortschrittsanzeigen bei gewähltem HQ");
        Press(Key.Space);
        var paused=active.Progress(factory);
        active._Process(5);
        Require(active.Progress(factory)==paused,"Produktion in Pause");
        Press(Key.Space);
        if (capture) await Capture($"{active.Location.Name}-Produktion");
        active._Process(2.75);
        Require(active.Progress(barracks) is { Seconds:4,Fraction:0 } && match.View.Training[barracks.Id].Count==4,
            "Nächste Einheit startet mit leerem Balken");
        Click(Row(1));
        Click(active.BatchRect(0).GetCenter()+Vector2.Right*36);
        Require(active.Progress(barracks)==null,"Balken nach Storno");
        active._Process(3);
        Require(active.Progress(factory)==null && match.View.Own.Any(p=>p.Kind==Kind.Light),"Geschütz ausgeliefert");
        int supply=match.View.Supply;
        Press(Key.Key1,ctrl:true);
        Press(Key.O,meta:true);
        Press(Key.P,alt:true);
        Require(match.View.Training.Count==0 && match.View.Supply==supply,"Keine Bestellung über Systemkürzel");
        Press(Key.Backspace,meta:true);
        Require(match.Selection.SetEquals([barracks.Id]) && Site(Kind.Barracks).Id==barracks.Id,
            "Kein Abriss mit Cmd + Rückschritt");
        Press(Key.Delete);
        active._Process(Kind.Barracks.Info().Cost/Battle.BaseIncome);
        Click(Row(1));
        Click(active.Screen(Ground(Kind.Barracks)));
        Require(Site(Kind.Barracks).Id!=barracks.Id,"Neubau über freie Kasernenzeile");
        active._Process(8);
        var rebuilt=Site(Kind.Barracks);
        Click(Row(1),twice:true);
        for (int i=0;i<=active.BatchSlots;i++) Press(i%2==0 ? Key.Key1 : Key.Key2);
        Click(Row(2));
        for (int i=0;i<=active.BatchSlots;i++) Press(i%2==0 ? Key.Key6 : Key.Key7);
        await Drawn();
        Require(match.View.Training[rebuilt.Id].Batches.Length==active.BatchSlots+1 &&
            match.View.Training[factory.Id].Batches.Length==active.BatchSlots+1,"Zwei mehrseitige Warteschlangen");
        Click(active.Marker(rebuilt));
        await Drawn();
        Require(match.Selection.SetEquals([rebuilt.Id]),"Kaserne auf der Karte nach Fabrikauswahl");
        Click(active.BatchRect(0).GetCenter(),MouseButton.Right);
        Require(match.View.Training[rebuilt.Id].Current==Kind.Sniper &&
            match.View.Training[factory.Id].Batches.Length==active.BatchSlots+1,
            "Storno am Anfang der neu gewählten Warteschlange");
        await CheckPlans(active,rebuilt,capture);
        GD.Print($"GEBÄUDE UND PRODUKTION OK {active.Location.Name} {match.Player}");
    }

    private async Task CheckPlans(Main active,Piece school,bool capture)
    {
        var match=active.Current;
        TrainingLine Line()=>match.View.Training[school.Id];
        int tick=match.View.Tick, count=Line().Count;
        Click(active.CheckBuildMenu(Kind.Barracks).Plan.GetCenter());
        Press(Key.Key1);
        active._Process(1);
        Require(active.PlannerOpen && match.View.Tick==tick && Line().Count==count,"Zugplanung hält das Spiel an");
        if (capture) await Capture($"{active.Location.Name}-Zugvorlage");
        Click(active.PresetButton.GetCenter());
        Click(active.NewRoster.GetCenter());
        Click(active.PlanSubmit.GetCenter());
        Require(active.PlannerOpen && Line().Count==count,"Leere Aufstellung nicht als Einzelauftrag ausführen");
        Click(active.AdjustButton(1,true).GetCenter());
        Click(active.AdjustButton(1,true).GetCenter());
        Click(active.AdjustButton(3,true).GetCenter());
        Click(active.PlanFill.GetCenter());
        Click(active.AdjustButton(2,true).GetCenter());
        Click(active.AdjustButton(2,true).GetCenter());
        Click(active.PlanFree.GetCenter());
        Click(active.PlanSave.GetCenter());
        await Frame();
        active.EnterPresetName("Grabenzug");
        Click(active.NameSave.GetCenter());
        active.CheckPresetStorage();
        Click(active.PlanSubmit.GetCenter());
        Require(!active.PlannerOpen && Line().Batches.Last().Plan is { TakeFree:true } plan &&
            plan.Roster.Length==12 && plan.Roster.Count(k=>k==Kind.Infantry)==7 &&
            plan.Roster.Count(k=>k==Kind.Pioneer)==2,"Spezialisten ersetzen Infanterie im Plan");
        int? deadline=Line().ReadyAt;
        Click(active.BatchRect(active.BatchSlots-1).GetCenter());
        Click(active.PresetButton.GetCenter());
        Click(active.PresetRow(0).GetCenter());
        Click(active.PlanSubmit.GetCenter());
        Require(Line().ReadyAt==deadline && Line().Batches.Last().Plan is { TakeFree:true,Roster.Length:0 },
            "Auftrag auf freie Infanterie umstellen");
        Click(active.BatchRect(active.BatchSlots-1).GetCenter());
        Click(active.PresetButton.GetCenter());
        Click(active.PresetRow(PlatoonBook.FirstCustom).GetCenter());
        Click(active.PlanSubmit.GetCenter());
        Require(Line().Batches.Last().Plan?.Roster.Count(k=>k==Kind.Pioneer)==2,"Gespeicherte Vorlage abrufen");
        Click(active.BatchRect(active.BatchSlots-1).GetCenter(),MouseButton.Right);
        Require(Line().Count==count,"Zugplan per Rechtsklick stornieren");
        Press(Key.F2);
        Require(match.View.Succession==Succession.Suggest,"Anschluss vorschlagen als Vorgabe");
        foreach (var mode in new[]{Succession.Hold,Succession.Automatic,Succession.Suggest})
        {
            Click(active.SuccessionButton.GetCenter());
            Require(match.View.Succession==mode,"Führungswechsel in F2");
        }
        Press(Key.Escape);
        GD.Print("ZUGVORLAGEN OK");
    }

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
            Click(active.SidebarRow(i).GetCenter(),shift:true);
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
        Vector2 Free(Kind kind) => active.Marker(match.View.Own.Single(p=>p.Kind==kind && p.PlatoonNumber==null));
        await Frame();
        Click(Free(Kind.Officer));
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
        Require(active.BuildingMenu==null,"Zugauftrag ohne Gebäudeauswahl");
        var fourth=active.SidebarRow(3).GetCenter();
        Click(Main.PlatoonButton(active.SidebarRow(3)).GetCenter());
        Require(active.PlannerOpen,"Auffüllen über die Zugzeile");
        Press(Key.Escape);
        Click(Free(Kind.Medic));
        Click(fourth,MouseButton.Right,shift:true);
        if (match.View.Members(group.Number).Count()!=2)
            throw new Exception("Zuweisung über Zugzeile");
        Click(fourth,twice:true);
        Click(Free(Kind.Infantry));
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
        Click(fourth,twice:true);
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
        Click(fourth,twice:true);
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
        Click(fourth,twice:true);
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

        // Fill the sidebar with real buildings and scroll without zooming the field.
        for (int i=0;i<active.RowCount;i++)
        {
            var cell=match.View.Board.Cells().First(c=>Battle.PlacementError(match.View,Kind.Barracks,c)==null);
            Require(match.Match.Build(match.Player,Kind.Barracks,cell)==null,"Weitere Kaserne");
        }
        active._Process(8);
        var at=active.CameraState;
        var last=match.View.Own.Where(p=>p.Kind==Kind.Barracks).MaxBy(p=>p.Id)!;
        var bottom=active.SidebarRow(active.RowCount-1).GetCenter();
        for (int i=0;i<15;i++) Click(bottom,MouseButton.WheelDown);
        Click(active.SidebarRow(active.RowCount-2).GetCenter());
        Click(active.RecruitButton(0,0).GetCenter());
        Require(match.Selection.SetEquals([last.Id]) && match.View.Training.ContainsKey(last.Id) &&
            active.CameraState==at,"Letzte Kaserne nach Scrollen");
        Press(Key.F3);
        Click(active.SidebarRow(3).GetCenter());
        Require(match.Selection.SetEquals([match.View.Own.Single(p=>p.Kind==Kind.HQ).Id]) &&
            match.View.Training.Count==0,"Gebäude und Warteschlangen nach Seitenwechsel");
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
        Press(Key.O);
        active._Process(2);
        int? ready=match.View.Training[post.Id].ReadyAt;
        Click(active.BatchRect(0).GetCenter());
        Click(active.PlanFree.GetCenter());
        Click(active.PlanSubmit.GetCenter());
        Require(match.View.Training[post.Id].ReadyAt==ready,"Laufenden Offizier ohne Zeitverlust ändern");
        active._Process(6);
        var platoon=match.View.Platoons.Single(p=>p.Number==4);
        int taken=match.View.Members(4).Count(p=>p.Kind==Kind.Infantry);
        Require(taken>0 && platoon.Strength.Length==taken && match.View.Training.Count==0,
            "Offizier übernimmt nur freie Infanterie bei Abschluss");
        Click(Main.PlatoonButton(active.SidebarRow(3)).GetCenter());
        await Capture("Zug-auffüllen");
        Click(active.PlanSubmit.GetCenter());
        Require(match.View.Training[post.Id].Count==12-taken && match.View.Pending(4,Kind.Sniper)==2 &&
            match.View.Pending(4,Kind.Pioneer)==1 && match.View.Pending(4,Kind.Medic)==1,
            "Übernommene Infanterie beim Auffüllen des Schützenzugs anrechnen");
        Click(Main.PlatoonButton(active.SidebarRow(3)).GetCenter());
        Click(active.PresetButton.GetCenter());
        Click(active.NewRoster.GetCenter());
        foreach (int row in new[]{0,1})
        {
            Click(active.AdjustButton(row,true).GetCenter());
            Click(active.AdjustButton(row,false).GetCenter());
        }
        Require(active.PlannedSquads==0 && match.View.Members(4).Count()==taken+1 &&
            match.View.Training[post.Id].Count==12-taken,
            "Eigene Vorlage trotz vorhandener und bestellter Trupps korrigieren");
        Press(Key.Escape);
        GD.Print("KASERNE IM NIEMANDSLAND OK");
    }
}
