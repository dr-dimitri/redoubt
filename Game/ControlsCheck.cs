using Godot;
using Redoubt;
using System;
using System.Linq;
using System.Threading.Tasks;
using Side = Redoubt.Side;

public partial class Main
{
    internal (Vector3,float) CameraState => (focus,camera.Size);
    internal bool Advancing => plotting==OrderKind.Advance;
    internal bool PlottingAmbush => plotting==OrderKind.Ambush;
    internal bool CommandsOpen => expanded!=null;
    internal Rect2 MenuFor(OrderKind? kind) =>
        ListButton(Commands.Sections.First(s=>s.Entries.Any(o=>o.Kind==kind)).Id);
    internal Rect2 OrderRect(OrderKind? kind)
    {
        if (expanded!=null)
        {
            int index=Array.FindIndex(OpenList,o=>o.Kind==kind);
            if (index>=0) return Entry(index);
        }
        return BarOrders().FirstOrDefault(b=>b.Order.Kind==kind && b.Order!=cease).Rect;
    }
    internal Rect2 Special(string caption) => BarOrders().Single(b=>b.Order.Caption==caption).Rect;
    internal bool ActiveOrder(Key key) => Highlighted(BarOrders().Single(b=>b.Order.Key==key).Order);
    internal int AttackOptions => Commands.All.Count(o=>o.Kind==OrderKind.Attack);
    internal void CheckMissionButtons(int expected)
    {
        var commands=Commands;
        var missions=BarOrders().Select(b=>b.Order).Where(o=>CommandedPlatoon(o)!=null).ToArray();
        if (missions.Length!=5 || missions.Any(o=>Recipients(o)!=expected) ||
            commands.Section(OrderMenu.Platoon).Entries.Any(o=>o.Action==Management.Defend) ||
            commands.Section(OrderMenu.Platoon).Entries.Count(o=>o.Kind==OrderKind.Capture)!=1)
            throw new Exception($"Zugbefehle oder Empfänger für {expected} Mitglieder");
    }
    internal Rect2 ManagementEntry(Management action)
    {
        int index=Array.FindIndex(OpenList,o=>o.Action==action);
        if (index<0) throw new Exception($"Fehlender Zugbefehl {action}");
        return Entry(index);
    }
    internal string CursorLabel => CursorCommand().Text;
    internal void CheckSection(OrderMenu section,params string[] labels)
    {
        var actual=Commands.Section(section).Buttons.Select(Caption).ToArray();
        if (!actual.SequenceEqual(labels))
            throw new Exception($"Direktbefehle {string.Join(", ",actual)} statt {string.Join(", ",labels)}");
        CheckOrderLayout();
    }

    internal void CheckOrderLayout()
    {
        foreach (var group in Commands.Sections)
        {
            var header=OrderLayout[(int)group.Id].Header;
            if (group.Buttons.Length+group.Entries.Length>0 &&
                (!OrderBar.Encloses(header) || header.Size.X<interfaceFont.GetStringSize(SectionTitle(group.Id),fontSize:12).X+10))
                throw new Exception($"Überschrift {group.Id} abgeschnitten bei {Size}");
            foreach (var order in group.Buttons.Concat(group.Entries))
            {
                bool skill=order.Helper!=null || order==blade || order==cease ||
                    order.Kind is OrderKind.Ambush or OrderKind.Assault or OrderKind.Barrage or OrderKind.FireLine;
                var expected=order.Action!=null || CommandedPlatoon(order)!=null ? OrderMenu.Platoon :
                    skill ? OrderMenu.Skills : OrderMenu.General;
                if (group.Id!=expected)
                    throw new Exception($"{order.Caption} in {group.Id} statt {expected}");
            }
        }
        foreach (var (rect,order) in BarOrders())
        {
            if (order.Key==Key.C) continue;
            var text=MeasureCommand(order,rect.Size.X,Recipients(order));
            float width=interfaceFont.GetStringSize(text.Label,fontSize:text.Font).X;
            if (width>text.Width)
                throw new Exception($"Befehl {text.Label} abgeschnitten · {width} von {text.Width} bei {Size} · "+
                    string.Join(", ",Commands.Units.Select(p=>p.Kind).Distinct()));
        }
        var buttons=BarOrders().Select(b=>b.Rect).Concat(OrderMenus.Where(ShowList).Select(ListButton)).Append(BarrageStop)
            .OrderBy(r=>r.Position.X).ToArray();
        if (buttons.Any(r=>!OrderBar.Encloses(r) || MiniMap.Intersects(r)) ||
            buttons.Zip(buttons.Skip(1)).Any(pair=>pair.First.Intersects(pair.Second)))
            throw new Exception($"Befehle überlappen bei {Size}");
    }
    internal bool MenuFits(OrderMenu menu) => expanded==menu && ShowList(menu) && FieldArea.Encloses(MenuArea) &&
        OpenList.Select((_,i)=>Entry(i)).All(r=>MenuArea.Encloses(r)) &&
        (!OpenList.Any(o=>o.Kind==OrderKind.Capture) ||
            Enumerable.Range(0,Location.Zones.Count).All(i=>OrderRect(OrderKind.Capture).Encloses(ZoneButton(i))));

    internal void CheckPanelLayout()
    {
        if (FieldArea.Position.X>176 || Size.Y-FieldArea.End.Y>130 ||
            !Sidebar.Encloses(SidebarRow(RowCount-1)) || MiniMap.Intersects(OfficerCard(0)) ||
            OfficerCard(PlatoonRecruits.Length).End.X>Size.X)
            throw new Exception($"Leisten überlappen oder verdecken die Karte bei {Size}");
        for (int i=0;i<PlatoonRecruits.Length;i++)
        for (int q=0;q<Quantities.Length;q++)
            if (!OfficerCard(i).Encloses(OfficerButton(i,q)) || OfficerCard(i).Intersects(MiniMap))
                throw new Exception($"Ausbildung außerhalb der Karte für {PlatoonRecruits[i]}");
        GD.Print($"LEISTEN {Size} · Spielfeld {FieldArea.Size} · {RowCount} Zeilen");
    }

    internal void CheckUnitPictures()
    {
        using var atlas=unitPictures.GetImage();
        foreach (var flag in Enum.GetValues<Flag>())
        foreach (var kind in Enum.GetValues<Kind>())
        {
            var region=(Rect2I)UnitPictures.Region(kind,flag);
            using var picture=atlas.GetRegion(region);
            if (!picture.GetUsedRect().HasArea())
                throw new Exception($"Leeres Einheitenbild für {kind} / {flag}");
        }
    }
}

// --bedienung uses the exported game's viewport, clock and real command paths.
public partial class Lobby
{
    private void CheckPointer(Main active,Vector2 point,string expected,bool alt=false)
    {
        using var motion=new InputEventMouseMotion { Position=point, GlobalPosition=point, AltPressed=alt };
        GetViewport().PushInput(motion,true);
        Require(active.CursorLabel==expected,$"Zeiger bei {point} · {active.CursorLabel} statt {expected}");
    }

    private static void Require(bool ok,string detail)
    {
        if (!ok) throw new Exception($"Bedienung · {detail}");
    }

    private async Task Drawn() => await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);

    private async Task LeaveMatch(Main active)
    {
        if (!active.Current.Match.Paused && !active.Current.Ended) Press(Key.Space);
        // A pause rebuilds the HBox. Frame() can fire before Godot has
        // assigned separate rectangles to the new buttons.
        await Frame();
        await Drawn();
        var back=active.DialogButton("Zur Auswahl");
        if (!active.Current.Ended && active.Current.View.Tick>0)
            Require(back.DistanceTo(active.DialogButton("Ton   F4"))>=125,"Getrennte Pausenknöpfe");
        Click(back);
        await Frame();
        await Drawn(); // The lobby uses a different canvas size from the game.
        Require(game==null,$"Rückkehr · {back} · Ton {soundShade.Visible}");
    }

    private async Task CheckControls()
    {
        try
        {
            await CheckStartSize();
            bool small=OS.GetCmdlineUserArgs().Contains("--klein");
            if (small) await TestWindow();
            await Capture("Einstieg");
            Click(network.GetGlobalRect().GetCenter());
            await Frame();
            Require(pairing.Visible && link==null && !accept.Visible,"Netzwerk ohne automatische Verbindung");
            interfaces.Clear();
            interfaces.AddItem("192.0.2.1");
            await Capture("Netzwerk");
            Click(join.GetGlobalRect().GetCenter());
            Require(link==null && !accept.Visible,"Kein Beitritt ohne Code");
            Press(Key.Escape);
            Require(!pairing.Visible && link==null && panel.Visible,"Netzwerkmenü verlassen");
            places[0].GrabFocus();
            await CheckIntro(!small);
            Press(Key.F1);
            Require(reference.Visible && !allKeys,"Erste Handgriffe");
            await Capture("Kurzhilfe");
            Click(SwitchKeys.GetCenter());
            Require(allKeys,"Alle Tasten per Maus");
            await Capture("Alle-Tasten");
            Press(Key.Escape);
            Click(places[1].GetGlobalRect().GetCenter());
            Click(sides[1].GetGlobalRect().GetCenter());
            Click(modes[1].GetGlobalRect().GetCenter());
            Click(levels[0].GetGlobalRect().GetCenter());
            Click(autonomy[0].GetGlobalRect().GetCenter());
            await CheckIntro(false);
            foreach (int mode in new[]{1,0})
            {
                Click(modes[mode].GetGlobalRect().GetCenter());
                Click(start.GetGlobalRect().GetCenter());
                await Frame();
                var active=game!;
                active.SetProcess(false);
                Press(Key.Enter);
                Require(active.Location.TrenchVictory==(mode==1) && active.Current.View.DefaultAutonomy==Autonomy.Manual,
                    $"Normales Gefecht · Modus {mode} · Grabenherrschaft {active.Location.TrenchVictory} · {active.Current.View.DefaultAutonomy}");
                await CheckMenu(active,mode==1);
                await CheckRestartDialog(active,mode==1);
                await LeaveMatch(active);
            }
            GD.Print("BEDIENUNG OK");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PrintErr(error);
            GetTree().Quit(1);
        }
    }

    private async Task CheckIntro(bool keyboard)
    {
        var settings=(Map,side,practice,book,trenches,difficulty,defaultAutonomy);
        bool first=!repeatIntro;
        var clock=System.Diagnostics.Stopwatch.StartNew();
        if (keyboard)
        {
            Press(Key.Up);
            Require(learn.HasFocus(),"Steuerung lernen per Pfeil hoch");
            Press(Key.Enter);
        }
        else Click(learn.GetGlobalRect().GetCenter());
        await Frame();
        var active=game ?? throw new Exception("Steuerung lernen fehlt");
        active.SetProcess(false);
        var session=active.Current;
        var run=session.Attempt!;
        active._Process(5);
        Require(run.Lesson.Start is {Id:LessonBook.Sections,Mode:LessonMode.Guided,Level:Autonomy.Support,Opponent:null}
            && session.Player==side && session.Match.Paused && session.View.Tick==0,"Einweisung");
        if (keyboard) Press(Key.Enter);
        else Click(active.DialogButton("Losspielen"));
        await Drawn();
        var units=session.View.Own.Where(p=>p.Kind==Kind.Infantry).ToArray();
        Require(active.Guide.Unit==units[0].Id && active.Guide.Text.Contains("Linksklick"),"Gold markierter Trupp");
        Click(active.Marker(units[0]));
        await Drawn();
        Require(active.Guide.Zone==1 && active.Guide.Text.Contains("Ctrl-Klick"),"Raute B");
        Click(active.ZoneBadge(1),MouseButton.Right);
        await Drawn();
        Require(run.Inputs==1 && active.DeckText.Contains("1 von 1 bestätigt") &&
            active.Guide.Text.Contains("Unterwegs zu B") && session.View.Own.Any(p=>p.Assignment?.ReferenceId==1),
            "Erster Auftrag "+active.DeckText+" / "+active.Guide.Text);
        clock.Stop();
        if (first) active.CheckUnitPictures();
        if (first) GD.Print($"EINSTIEG automatisiert · {GetWindow().Size} · {(keyboard ? "Tastatur" : "Maus")} · "+
            $"{clock.Elapsed.TotalSeconds:F2} s bis Bestätigung · direkter Start, 0 falsche Menüwechsel");
        await Capture("Unterwegs-"+side);
        active._Process(5);
        Click(active.Marker(units[1]));
        await Drawn();
        Require(active.Guide.Zone==0,"Früher zweiter Auftrag");
        Click(active.ZoneBadge(0),ctrl:true);
        Click(active.SlowButton.GetCenter());
        bool progress=false, second=false;
        while (!session.Ended)
        {
            active._Process(.5);
            if (!progress && session.View.Captures[1].Claimant==side)
            {
                await Drawn();
                Require(active.Countdown(1)=="Du 10 s" && active.Guide.Text.Contains("noch 10 s"),"Beginn Einnahme");
                await Capture("Einnahme-"+side,true);
                progress=true;
            }
            if (!second && run.Completed==1)
            {
                await Drawn();
                Require(active.Guide.Zone==null && active.Guide.Text.Contains("A") &&
                    !active.Guide.Text.Contains("Rechtsklick"),"A bereits unterwegs");
                second=true;
            }
        }
        Require(progress && second && run is {State:AttemptState.Solved,Inputs:2,Assisted:true} && !run.Comparable,"Wertung ohne Wiederholung");
        await Frame();
        await Drawn(); // Wait for the new result buttons to be laid out, as in LeaveMatch.
        Click(active.DialogButton("Nur Ziel 2"));
        await Frame();
        Press(Key.Enter);
        await Drawn();
        session=active.Current;
        await Capture("Teilaufgabe-"+side);
        Require(session.Attempt!.Required==1 && active.Guide.Unit==units[1].Id,
            $"Nur Ziel 2 · {session.Attempt.Required} Ziel(e) · {active.Guide} · erwartet {units[1].Id}");
        Press(Key.F3);
        await Drawn();
        Require(session.Player!=side && active.Guide==default,"F3 verrät Hinweise");
        Press(Key.F3);
        Press(Key.R);
        await Drawn();
        Require(session.Match.Tick==0 && !active.ConfirmingRestart && active.Guide.Unit==units[1].Id,"Teilaufgabe neu");
        await LeaveMatch(active);
        Require(settings==(Map,side,practice,book,trenches,difficulty,defaultAutonomy) &&
            independent.Visible && learn.HasFocus(),"Reguläre Einstellungen");
        if (!first) return;
        await Capture("Wiederholen");
        Click(independent.GetGlobalRect().GetCenter());
        await Frame();
        Require(game!.Current.Attempt!.Lesson.Start.Mode==LessonMode.Independent && game.Guide==default,"Selbstständig");
        await LeaveMatch(game);
        Press(Key.Enter);
        await Frame();
        active=game!;
        active.SetProcess(false);
        Press(Key.Enter);
        await CheckObjectiveInput(active);
        await CheckMenu(active,false);
        await LeaveMatch(active);
    }

    private async Task CheckObjectiveInput(Main active)
    {
        var session=active.Current;
        var run=session.Attempt!;
        foreach (var target in new Func<int,Vector2>[] {active.ZoneBadge,active.MapBadge,active.MiniBadge})
        foreach (bool ctrl in new[]{false,true})
        {
            int zone=ctrl ? 2 : 1;
            var at=target(zone);
            int before=run.Inputs;
            Click(at,ctrl ? MouseButton.Left : MouseButton.Right,ctrl:ctrl);
            await Drawn();
            Require(active.DeckText.Contains("zuerst einen Trupp") && run.Inputs==before+1,
                "Ohne Auswahl "+at+" "+active.DeckText);
        }
        active._Process(2.75);
        await Drawn();
        Require(active.DeckText.Contains("zuerst einen Trupp"),"Meldung zu kurz");
        active._Process(.25);
        await Drawn();
        Require(active.DeckText.Contains("Zentrieren"),"Hinweis fehlt nach 3 s");
        Click(active.Marker(session.View.Own.First(p=>p.Kind==Kind.Infantry)));
        int count=run.Inputs;
        foreach (var target in new Func<int,Vector2>[] {active.ZoneBadge,active.MapBadge,active.MiniBadge})
        foreach (bool ctrl in new[]{false,true})
        foreach (int zone in new[]{0,1,2})
        {
            Click(target(zone),ctrl ? MouseButton.Left : MouseButton.Right,ctrl:ctrl);
            await Drawn();
            Require(active.DeckText.Contains($"Graben {(char)('A'+zone)}") && active.DeckText.Contains("1 von 1 bestätigt") &&
                run.Inputs==++count && session.View.Own.Single(p=>session.Selection.Contains(p.Id)).Assignment is
                {Kind:OrderKind.Capture} job && job.ReferenceId==zone,"Zielauftrag "+target(zone)+" "+active.DeckText);
        }
        Click(active.ZoneBadge(0));
        Require(active.CameraState.Item2<=10 && run.Inputs==count,"Linksklick zentriert");
        Press(Key.S);
        await Drawn();
        Require(active.Guide.Zone==1,"Hinweis nach Abbruch");
        Press(Key.R);
        await Drawn();
        Require(!active.ConfirmingRestart && active.Guide.Unit!=null,"Schneller Neustart");
    }

    private async Task CheckMenu(Main active,bool toggle)
    {
        active.CheckPanelLayout();
        var match=active.Current;
        var troop=match.View.Own.First(p=>p.Kind==Kind.Infantry);
        Click(active.Marker(troop));
        int id=match.Selection.Single();
        if (match.Attempt==null)
        {
            var referenceMatch=active.Location.Create();
            foreach (var (key,kind) in new[]{ (Key.D,OrderKind.Cover), (Key.V,OrderKind.Hold) })
            {
                referenceMatch.Order(match.Player,[id],kind);
                var expected=referenceMatch.Observe(match.Player).Own.Single(p=>p.Id==id);
                Click(active.DirectButton(key).GetCenter());
                Require(match.View.Own.Contains(expected),"Direktbefehl "+key);
                Press(key);
                Require(match.View.Own.Contains(expected),"Tastenkürzel "+key);
            }
            if (!active.Location.TrenchVictory) Require(active.Countdown(0)=="","Countdown im HQ-Gefecht");
        }
        void Open() => Click(active.ListButton(Main.OrderMenu.General).GetCenter());
        void Check()
        {
            Require(active.MenuFits(Main.OrderMenu.General) && match.Selection.SetEquals([id]),"Befehlsliste neben Seitenleiste");
        }
        Open();
        Check();
        await Capture("Befehle-"+(match.Attempt!=null ? "Heft" : active.Location.TrenchVictory ? "Graben" : "HQ"));
        Click(active.FoldButton.GetCenter());
        Check();
        if (toggle && TestSize("--randlos")==null &&
            (GetWindow().Mode==Window.ModeEnum.Windowed || TestSize("--vollbild")==null))
        {
            var initial=GetWindow().Mode;
            var size=GetWindow().Size;
            Press(Key.F11);
            if (initial==Window.ModeEnum.Fullscreen) await WaitFor(Window.ModeEnum.Windowed);
            else await WaitFor(Window.ModeEnum.Fullscreen);
            Check();
            var point=active.ZoneButton(0).GetCenter();
            using var move=new InputEventMouseMotion {Position=point,GlobalPosition=point};
            GetViewport().PushInput(move,true);
            await Drawn();
            Require(active.DeckText.Contains("Ziel einnehmen"),"Maushinweis nach F11");
            Click(point);
            Require(!active.CommandsOpen && match.View.Own.Single(p=>p.Id==id).Assignment?.Kind==OrderKind.Capture,
                "Klick nach F11");
            Open();
            Press(Key.F11);
            await WaitFor(initial,size);
            Check();
        }
        Click(active.FoldButton.GetCenter());
        Check();
        Press(Key.Escape);
        Require(!active.CommandsOpen && !match.Match.Paused,"Esc zuerst Menü");
        Open();
        Click(active.SidebarRow(0).GetCenter());
        Require(!active.CommandsOpen && match.Selection.SetEquals([match.View.Own.Single(p=>p.Kind==Kind.HQ).Id]),
            "Wechsel zum HQ im geöffneten Menü");
        Click(active.Marker(troop));
        Open();
        Click(active.OrderRect(OrderKind.Patrol).GetCenter());
        Require(!active.CommandsOpen && !active.Advancing && match.Selection.Count==1,"Patrouille über Mehr");
        Press(Key.Escape);
        Open();
        var before=match.View.Own;
        Click(active.ZoneButton(0).GetCenter(),MouseButton.Right);
        Require(!active.CommandsOpen && before.SequenceEqual(match.View.Own),"Rechtsklick durch Menü");
        Open();
        Click(active.ZoneButton(0).GetCenter());
        Require(!active.CommandsOpen && match.View.Own.Any(p=>p.Assignment is {Kind:OrderKind.Capture,ReferenceId:0}),
            "Zielbuchstabe im Menü");
        Click(active.DirectButton(Key.M).GetCenter());
        Require(active.Advancing,"M Zielwahl");
        Press(Key.Escape);
        Require(!active.Advancing && !match.Match.Paused,"M verwerfen");
        Press(Key.M);
        Click(active.FieldArea.GetCenter(),MouseButton.Right);
        Require(!active.Advancing,"M Rechtsklick");
        if (!toggle) return;
        var order=match.View.Own;
        var units=match.Selection.ToArray();
        Click(active.DirectButton(Key.M).GetCenter());
        Click(active.KeyButton.GetCenter());
        Require(reference.Visible && allKeys && match.Match.Paused,"Merken der Hilfeansicht");
        Press(Key.Tab);
        Press(Key.R);
        Press(Key.S);
        Click(active.ZoneBadge(0),MouseButton.Right);
        active._Process(5);
        Click(CloseKeys.GetCenter());
        Require(!reference.Visible && !allKeys && !match.Match.Paused && active.Advancing &&
            match.Selection.SetEquals(units) && order.SequenceEqual(match.View.Own),"Hilfe während Zielwahl");
        Click(active.Screen(active.Location.Zones[0].Cell));
        Require(!active.Advancing && match.View.Own.Any(p=>p.Assignment?.Kind==OrderKind.Advance),"M Ziel");
    }

    private async Task CheckRestartDialog(Main active,bool mouse)
    {
        var session=active.Current;
        Press(Key.Q);
        Press(Key.Key1,meta:true);
        Click(active.DirectButton(Key.V).GetCenter());
        active._Process(1);
        var match=session.Match;
        int tick=match.Tick;
        var units=session.View.Own;
        var selected=session.Selection.ToArray();
        var camera=active.CameraState;
        void Unchanged(bool paused)
        {
            Require(!active.ConfirmingRestart && session.Match==match && match.Tick==tick && match.Paused==paused &&
                selected.Length>0 && session.Selection.SetEquals(selected) && session.Group(0).SetEquals(selected) &&
                session.View.Own.SequenceEqual(units) && active.CameraState==camera,"Stand nach Abbruch");
        }
        Press(Key.R,meta:true);
        Press(Key.R,alt:true);
        Press(Key.R,ctrl:true);
        Press(Key.R,shift:true);
        Unchanged(false);
        Press(Key.R);
        Press(Key.R);
        Press(Key.F1);
        active._Process(5);
        Require(active.ConfirmingRestart && !reference.Visible && match.Paused,"R und Wiederholung");
        await Capture("Neustart");
        Press(Key.Enter);
        Unchanged(false);
        Press(Key.R);
        Press(Key.Escape);
        Unchanged(false);
        Press(Key.Space);
        await Frame();
        Press(Key.F1);
        Press(Key.Space);
        Press(Key.Escape);
        Unchanged(true);
        Click(active.DialogButton("Neu starten"));
        Require(active.ConfirmingRestart,"Pause · Neu starten");
        Click(active.RestartChoice(false).GetCenter());
        Unchanged(true);
        await Frame();
        if (mouse)
        {
            Click(active.DialogButton("Neu starten"));
            Click(active.RestartChoice(true).GetCenter());
        }
        else
        {
            Press(Key.Space);
            RestartGame();
        }
        Require(session.Match!=match && !active.ConfirmingRestart && session.View.Tick==0 &&
            session.Group(0).Count==0 && session.Selection.Count==0,"Neustart bestätigt");
    }
}
