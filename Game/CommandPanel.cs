using Godot;
using Redoubt;
using System;
using System.Linq;

public partial class Main
{
    private const float Rail = 176, Bar = 36;
    private const float GroupStep = 42, RowStep = 42, GroupWidth = (Rail-20)/2;
    private bool folded;
    private int firstRow;
    private float scrollDelta;
    private float LeftEdge => folded || Inspecting ? 0 : Rail;
    private float BottomEdge => DeckTop - (Inspecting ? 0 : Bar);
    private Rect2 Sidebar => new(0,Header,Rail,BottomEdge-Header);
    internal Rect2 FoldButton => new(folded ? 0 : Rail-38,Header+5,30,25);
    internal Rect2 GroupButton(int i) => new(8+i%2*(GroupWidth+4),Header+35+i/2*GroupStep,GroupWidth,GroupStep-4);
    internal Rect2 ClearButton(int i) => new(GroupButton(i).End.X-18,GroupButton(i).Position.Y,18,18);
    private float ListTop => GroupButton(Session.GroupCount-1).End.Y+60;
    internal Rect2 RosterSlot(int index) => UnitRow(index-firstRow);
    internal Rect2 UnitRow(int row) => new(8,ListTop+RowStep*row,Rail-17,RowStep-3);
    internal int RowCount => Math.Max(1,(int)((BottomEdge-ListTop-4)/RowStep));
    private Rect2 AllButton => new(Rail-66,ListTop-27,58,22);
    private Rect2 PageButton(int i) => new(GroupButton(i).Position.X,ListTop-55,GroupWidth,21);
    private Piece[] RosterRows() => view.Own.Where(p=>p.Commandable(view.Tick)).OrderBy(p=>p.Id).ToArray();

    private static readonly Color Slate = new("243332"), Hover = new("394e4b"), Trim = new("455452"),
        Active = new("183c42"), Patina = new("9aaea6");
    private readonly Texture2D unitPictures = Workshop.Bake("Units");
    private void Picture(Kind kind,Vector2 center,float size,bool muted=false)
    {
        var rect=new Rect2((center-Vector2.One*(size/2)).Round(),Vector2.One*size);
        canvas.DrawTextureRectRegion(unitPictures,rect,UnitPictures.Region(kind,Location.Ensign(Player)),
            muted ? new Color(1,1,1,.57f) : Colors.White);
    }

    private void Arrow(Vector2 at, int direction, Color tone)
    {
        var tip = at + new Vector2(direction*3,0);
        Line(at+new Vector2(-direction*3,-6),tip,tone,2);
        Line(tip,at+new Vector2(-direction*3,6),tone,2);
    }

    private void Strip(Vector2 at, float width, int health, int max)
    {
        Fill(new(at,new(width,3)),new("0f1919"));
        Fill(new(at,new(width*health/max,3)),health*3<=max ? Enemy : health*2<max ? Brass : Mine);
    }

    private string Activity(Piece unit, int tick, bool compact = false)
    {
        if (unit.Halted) return "Halt · J";
        if (unit.WaitFor!=null) return unit.Target==null ? "Wartet am Ziel" : "Zum Warteplatz";
        if (unit.Response?.Visit!=null)
            return unit.Underground(tick) ? $"Bunker · {(unit.Response.Until-tick+3)/4} s" : "Zum Bunker";
        if (unit.Response is {Shell:true}) return "Artillerie!";
        if (unit.PlatoonNumber is int number && view.Platoons.FirstOrDefault(g=>g.Number==number) is { } platoon)
        {
            if (platoon.Screen is { } screen && screen.Includes(unit))
                return platoon.Returning==null ? "Gegner binden" : unit.Waiting ? "Rückweg blockiert" : "Schließt auf";
            if (unit.Id==platoon.Leader && platoon.Decision?.Choice.Action==MarchAction.Regroup)
                return "Wartet auf Sicherung";
            if (platoon.Bound is { } bound)
            {
                if (bound.Covering.Contains(unit.Id)) return $"{bound.CoverName} · Sichert";
                if (bound.Moving.Contains(unit.Id))
                    return unit.Waiting ? "Weg blockiert" : unit.Cell==unit.Station ?
                        $"{bound.MovingName} · Bereit" : $"{bound.MovingName} · Rückt vor";
            }
        }
        if (unit.Assignment is AmbushOrder ambush)
        {
            if (unit.Target!=null) return compact ? "Zum Hinterhalt" : "Hinterhalt · Anmarsch";
            if (ambush.Hidden) return compact ? "Verborgen" : "Hinterhalt · Verborgen";
            if (ambush.ReadyAt is not int ready)
                return compact ? "Gesehen" : "Hinterhalt · Wartet auf Sichtverlust";
            string time = ((ready-tick)/(float)Battle.TicksPerSecond).ToString("0.0",
                System.Globalization.CultureInfo.GetCultureInfo("de-DE"));
            return compact ? $"Hinterhalt · {time} s" : $"Hinterhalt · Vorbereitung {time} s";
        }
        if (unit.Assignment is AfterAmbush result && tick-result.TriggeredAt < 2*Battle.TicksPerSecond)
            return "Hinterhalt ausgelöst";
        if (unit.RollFrom!=null) return "Ausfahrt";
        if (unit.InTransit(tick)) return unit.Assignment is GunMove {Automatic:true} ? "Zur Stellung" : "Fährt";
        if (unit.Assignment is GunMove) return "Wartet auf Fahrweg";
        if (unit.Assignment is FireOrder order)
        {
            var name = order.Mode switch
            {
                OrderKind.FireLine => "Sperrfeuer", OrderKind.Assault => "Trommelfeuer", _ => "Dauerfeuer"
            };
            if (!view.HasAmmunition(unit))
                return compact ? $"Munition in {view.DeliverySeconds} s" :
                    $"{name} · Warte auf Munition · {view.DeliverySeconds} s";
            int seconds = Mathf.CeilToInt((unit.NextShot-tick)/(float)Battle.TicksPerSecond);
            return seconds>0 ? $"{name} {seconds} s" : name;
        }
        if (unit.Assignment?.Kind==OrderKind.Assault) return "Grabenangriff";
        if (unit.Response is {Maneuver:true}) return "Weicht aus";
        if (unit.Assignment is MarchOrder route)
        {
            if (route.Second == null)
                return unit.Firing(tick) ? "Im Gefecht" : "Rückt vor";
            return unit.Target == route.First ? "Patrouille → 1" : "Patrouille → 2";
        }
        if (unit.Treating!=null && unit.Station==null) return "Versorgt";
        if (unit.Assignment?.Kind == OrderKind.Hold)
            return unit.Garrisoned ? "Hält Haus" : unit.Directed ? "Hält Stellung" :
                unit.Target!=null ? "Kehrt zurück" : "Gesichert";
        if (unit.Assignment?.Kind == OrderKind.Cover) return "Sucht Schutz";
        if (unit.Assignment is {Kind: OrderKind.Capture} job) return $"Zone {(char)('A'+job.ReferenceId)}";
        if (unit.Assignment?.Kind == OrderKind.Retreat) return "Rückzug";
        if (unit.Assignment?.Kind == OrderKind.Attack) return "Angriff";
        if (unit.Flight != null) return compact && unit.Flight.Phase==FlightPhase.Taxi ? "Rollt zum Start" : unit.Flight.Label;
        if (unit.Waiting) return "Weg blockiert";
        if (unit.Treating!=null) return "Zum Patienten";
        if (unit.Joining) return "Zum Zug";
        if (unit.Station==unit.Cell && unit.PlatoonNumber is int n &&
            view.Platoons.Any(g=>g.Number==n && g.Order?.Task==Mission.Defend))
        {
            if (unit.Garrisoned) return "Im Haus";
            if (view.Map.Crater(unit.Cell)) return "Im Trichter";
            if (view.Ruin(unit.Cell)) return "In Ruine";
            return view.Cover(unit.Cell) ? "Im Graben" : "Verteidigt";
        }
        if (unit.Station!=null) return unit.Cell==unit.Station ? "Vor Ort" :
            unit.PlatoonNumber==null ? "Zurück" : "Im Zug";
        if (unit.Repairing != null) return "Reparatur";
        if (unit.Entering) return "Einzug";
        if (unit.Garrisoned) return "Im Haus";
        if (unit.Duty is { } duty) return duty.Kind==DutyKind.Zone ? $"Auto · {Letter(duty.Zone)}" : "Auto · HQ";
        if (unit.Firing(tick)) return "Im Gefecht";
        if (unit.Automatic is { } post)
        {
            if (post.DefendAt!=null) return unit.Target!=null ? "Verteilt sich" : "Verteidigt";
            if (post.Trench) return unit.Target!=null ? "Zum Graben" : "Im Graben";
            if (unit.Target!=null) return "Zur Kaserne";
            return unit.Kind==Kind.Pioneer || unit.Kind.SupportRole() ? "Bereitschaft" : "Reserve";
        }
        if (unit.Target != null) return unit.Kind.Mobile() ? "Unterwegs" : "Ziel erfasst";
        return "Bereit";
    }

    private int[] Memberships(int id) => Enumerable.Range(0,Session.GroupCount)
        .Where(i=>session.Group(i).Contains(id)).Select(i=>i+1).ToArray();

    private void DrawGroups()
    {
        if (!folded)
        {
            Fill(Sidebar,Ink);
            Fill(new(Rail-1,Header,1,Sidebar.Size.Y),Hairline);
            var pole = new Vector2(11,Header+9);
            Line(pole,pole+new Vector2(0,17),Brass,2);
            canvas.DrawColoredPolygon([pole,pole+new Vector2(16,0),pole+new Vector2(12,5),
                pole+new Vector2(16,10),pole+new Vector2(0,10)],Brass);
            Text("GRUPPEN",34,Header+22,13,Ivory);
            var units = RosterRows();
            int preview = -1;
            for (int i=0; i<Session.GroupCount; i++)
            {
                var ids = session.Group(i);
                var members = units.Where(p=>ids.Contains(p.Id)).ToArray();
                var rect = GroupButton(i);
                bool selected = ids.Count>0 && session.Selection.SetEquals(ids);
                bool over = rect.HasPoint(cursor);
                if (over && ids.Count>0)
                    preview = i;
                var x = rect.Position.X;
                var y = rect.Position.Y;
                Fill(rect,over ? Hover : selected ? Active : members.Length==0 ? new("1d292a") : Slate);
                Frame(rect,over ? Brass : selected ? Mine : Trim,selected ? 2 : 1);
                var tone = selected ? Mine : members.Length==0 ? Patina : Brass;
                Text($"{i+1}",x+10,y+23,14,tone,true);
                Line(new(x+19,y+6),new(x+19,y+29),Trim);
                if (members.Length==0)
                {
                    var color = over ? Brass : session.Selection.Count>0 ? Muted : Trim;
                    Line(new(x+42,y+19),new(x+56,y+19),color,2);
                    Line(new(x+49,y+12),new(x+49,y+26),color,2);
                    continue;
                }
                if (members.FirstOrDefault(p=>p.Kind!=members[0].Kind) is Piece other)
                {
                    Picture(other.Kind,new(x+41,y+13),21);
                    Picture(members[0].Kind,new(x+31,y+20),21);
                }
                else
                    Picture(members[0].Kind,new(x+35,y+17),26);
                Text(members.Length.ToString(),x+58,y+27,13,Ivory,true);
                var clear = ClearButton(i);
                var c = clear.GetCenter();
                var cross = clear.HasPoint(cursor) ? Enemy : Patina;
                Line(c-new Vector2(4,4),c+new Vector2(4,4),cross,1.6f);
                Line(c-new Vector2(4,-4),c+new Vector2(4,-4),cross,1.6f);
                Strip(new(x+5,y+32),rect.Size.X-10,members.Sum(p=>p.Health),members.Sum(p=>p.Stats.Health));
            }
            var rows = Rows(units);
            firstRow = Math.Clamp(firstRow,0,Math.Max(0,rows.Length-RowCount));
            if (rows.Length > RowCount)
            {
                for (int i=0; i<2; i++)
                {
                    var page = PageButton(i);
                    Fill(page,page.HasPoint(cursor) ? Hover : Slate);
                    Text(i==0 ? "Zurück" : "Weiter",page.GetCenter().X,page.GetCenter().Y+4,12,
                        (i==0 ? firstRow>0 : firstRow+RowCount<rows.Length) ? Ivory : Hairline,true);
                }
            }
            else
                Text("Auswahl mit + speichern",Rail/2,ListTop-40,11,Muted,true);
            Line(new(8,ListTop-31),new(Rail-8,ListTop-31),Trim);
            Text($"EINHEITEN  {units.Length}",9,ListTop-12,12,Brass);
            Fill(AllButton,AllButton.HasPoint(cursor) ? Hover : Slate);
            Frame(AllButton,Trim);
            Text("Mobil  Q",AllButton.GetCenter().X,ListTop-12,12,Ivory,true);
            // The rows have a three-point gap. Group their backgrounds and
            // atlas regions, but keep badges and text above each portrait.
            int count = Math.Min(RowCount,rows.Length-firstRow);
            for (int row=0; row<count; row++)
            {
                if (rows[firstRow+row].Unit is not Piece unit) continue;
                var rect = UnitRow(row);
                bool selected = session.Selection.Contains(unit.Id);
                Fill(rect,rect.HasPoint(cursor) ? Hover : selected ? Active : Slate);
                if (selected) Fill(new(rect.Position,new Vector2(3,rect.Size.Y)),Mine);
                if (Guide.Unit==unit.Id) Frame(rect,Brass,3);
                if (preview>=0 && session.Group(preview).Contains(unit.Id)) Frame(rect,Brass);
            }
            for (int row=0; row<count; row++)
                if (rows[firstRow+row].Unit is Piece unit)
                    Picture(unit.Kind,UnitRow(row).Position+new Vector2(21,19),34);
            for (int row=0; row<count; row++)
            {
                var entry = rows[firstRow+row];
                var rect = UnitRow(row);
                if (entry.Group is Platoon group)
                {
                    DrawPlatoon(group,rect);
                    continue;
                }
                var unit = entry.Unit!;
                bool selected = session.Selection.Contains(unit.Id);
                float y = rect.Position.Y;
                var tone = selected ? Mine : Muted;
                float textX=rect.Position.X+41, right=rect.End.X-4;
                var slots = Memberships(unit.Id);
                int badges = Math.Min(3,slots.Length);
                string name=unit.Name;
                if (name=="Second Lieutenant" && badges>0) name="2nd Lt";
                while (badges>1 && interfaceFont.GetStringSize(name,fontSize:11).X>right-textX-badges*13)
                    badges--;
                float left=right-badges*13;
                for (int i=0; i<badges; i++)
                {
                    float x=left+i*13+7;
                    Fill(new(x-6,y+3,12,14),Ink);
                    Text(i==badges-1 && slots.Length>badges ? "+" : slots[i].ToString(),x,y+14,11,Brass,true);
                }
                if (view.BayonetActive(unit))
                {
                    canvas.DrawCircle(new(textX-9,y+8),8,Ink);
                    Text("X",textX-9,y+12,11,unit.ManualBayonet ? Mine : Brass,true);
                }
                if (unit.Override is Autonomy level)
                {
                    canvas.DrawCircle(new(textX-9,y+31),8,Ink);
                    Text(((int)level+1).ToString(),textX-9,y+35,11,Brass,true);
                }
                int font=interfaceFont.GetStringSize(name,fontSize:12).X>left-textX ? 11 : 12;
                Text(name,textX,y+14,font,Ivory,maxWidth:left-textX);
                string activity=Activity(unit,view.Tick,compact:true);
                var status = unit.Assignment switch
                {
                    FireOrder when !view.HasAmmunition(unit) => Enemy,
                    AmbushOrder { Hidden:true } => ShelterTint,
                    AmbushOrder when unit.Target!=null => new Color("ffa365"),
                    AmbushOrder => new Color("f5d875"),
                    AfterAmbush result when view.Tick-result.TriggeredAt < 2*Battle.TicksPerSecond => Enemy,
                    _ => unit.Assignment != null || unit.Halted ? Brass :
                        unit.Automatic != null || unit.Duty != null ? ShelterTint : tone
                };
                Text(activity,textX,y+29,11,status,maxWidth:right-textX);
            }
            for (int row=0; row<count; row++)
            {
                if (rows[firstRow+row].Unit is not Piece unit) continue;
                var rect = UnitRow(row);
                Strip(rect.Position+new Vector2(41,33),rect.Size.X-45,unit.Health,unit.Stats.Health);
            }
            if (rows.Length>RowCount)
            {
                float height = RowCount*RowStep-3;
                Fill(new(Rail-6,ListTop,3,height),Slate);
                Fill(new(Rail-6,ListTop+firstRow*height/rows.Length,3,RowCount*height/rows.Length),Brass);
            }
        }
        Fill(FoldButton,FoldButton.HasPoint(cursor) ? Hover : Slate);
        Frame(FoldButton,Hairline);
        Arrow(FoldButton.GetCenter(),folded ? 1 : -1,Brass);
    }

    private void SelectMobile()
    {
        Choose(null);
        session.Select(view.Own.Where(p=>p.Kind.Mobile() && p.Ready(view.Tick)).Select(p=>p.Id),false);
    }

    private void CenterSelection()
    {
        StopCamera();
        var members = view.Own.Where(p=>session.Selection.Contains(p.Id)).ToArray();
        if (members.Length == 0)
            return;
        var a = new Cell(members.Min(p=>p.Cell.X),members.Min(p=>p.Cell.Y));
        var b = new Cell(members.Max(p=>p.Cell.X),members.Max(p=>p.Cell.Y));
        float w = b.X-a.X+3, h = b.Y-a.Y+4;
        camera.Size = Mathf.Min(overview,Mathf.Max(Mathf.Min(10,camera.Size),FitSize(w,h)));
        focus = new((a.X+b.X)*.5f,0,(a.Y+b.Y)*.5f);
        Aim();
    }

    private void UseGroup(int slot, bool save, bool extend, bool center)
    {
        Choose(null);
        if (save)
        {
            Notify(session.StoreGroup(slot) ? $"Gruppe {slot+1} gespeichert" : "Erst einsatzbereite Einheiten wählen");
            return;
        }
        if (!session.RecallGroup(slot,extend))
        {
            Notify($"Gruppe {slot+1} ist frei");
            return;
        }
        if (center)
            CenterSelection();
        int at = Array.FindIndex(Rows(),r=>r.Unit!=null ? session.Selection.Contains(r.Unit.Id) :
            view.Members(r.Group!.Number).Any(p=>session.Selection.Contains(p.Id)));
        if (at>=0 && (at<firstRow || at>=firstRow+RowCount))
            firstRow = at;
    }

    private void ScrollUnits(int delta) =>
        firstRow = Math.Clamp(firstRow+delta,0,Math.Max(0,Rows().Length-RowCount));

    private bool InSidebar(Vector2 point) => !MenuArea.HasPoint(point) &&
        (FoldButton.HasPoint(point) || !folded && Sidebar.HasPoint(point));

    private bool PanelClick(InputEventMouseButton click, bool right)
    {
        if (FoldButton.HasPoint(cursor))
        {
            folded = !folded;
            ResizeCamera();
            return true;
        }
        if (!InSidebar(cursor))
            return false;
        for (int i=0; i<Session.GroupCount; i++)
        {
            if (!GroupButton(i).HasPoint(cursor))
                continue;
            bool empty = session.Group(i).Count == 0;
            if (click.DoubleClick && empty)
                return true;
            if (!empty && ClearButton(i).HasPoint(cursor))
            {
                session.ClearGroup(i);
                Notify($"Gruppe {i+1} aufgelöst   ·   Einheiten bleiben erhalten");
            }
            else
                UseGroup(i,empty || right || click.MetaPressed,click.ShiftPressed,click.DoubleClick);
            return true;
        }
        if (right && !click.ShiftPressed)
            return true;
        if (!right && AllButton.HasPoint(cursor))
            SelectMobile();
        var rows = Rows();
        if (!right && rows.Length>RowCount)
            for (int i=0; i<2; i++)
                if (PageButton(i).HasPoint(cursor))
                    ScrollUnits((i==0 ? -1 : 1)*RowCount);
        for (int row=0; row<RowCount && firstRow+row<rows.Length; row++)
        {
            if (!UnitRow(row).HasPoint(cursor))
                continue;
            var entry = rows[firstRow+row];
            if (right)
            {
                if (entry.Group?.Leader is int leader) EnlistAt(leader);
                else if (entry.Unit is {Kind:Kind.Officer} officer) EnlistAt(officer.Id);
                return true;
            }
            Choose(null);
            if (entry.Group is Platoon group)
            {
                SelectPlatoon(group,click);
                break;
            }
            session.Select([entry.Unit!.Id],click.ShiftPressed);
            if (click.DoubleClick)
                CenterSelection();
            break;
        }
        return true;
    }
}
