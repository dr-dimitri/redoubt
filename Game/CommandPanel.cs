using Godot;
using Redoubt;
using System;
using System.Collections.Generic;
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
    private const float BuildingHeading = 25;
    private int FirstBuilding => view.Platoons.Length;
    private int EntryCount => FirstBuilding+BuildingRows.Count;
    internal Rect2 SidebarRow(int row)
    {
        float gap = firstRow<FirstBuilding && firstRow+row>=FirstBuilding ? BuildingHeading : 0;
        return new(8,ListTop+RowStep*row+gap,Rail-17,RowStep-3);
    }
    internal int RowCount => Math.Max(1,(int)((BottomEdge-ListTop-4-(FirstBuilding>0 ? BuildingHeading : 0))/RowStep));
    private Rect2 AllButton => new(Rail-66,ListTop-55,58,21);
    private Rect2 PageButton(int i) => new(Rail-66+i*31,ListTop-27,27,22);
    private readonly record struct BuildingRow(Kind Kind, Piece? Site, int Number)
    {
        internal string Action => Kind switch
        {
            Kind.HQ => "Gebäude bauen", Kind.Barracks => "Trupps ausbilden", _ => "Geschütze bauen"
        };
    }
    private static readonly Kind[] SidebarBuildings = [Kind.HQ,Kind.Barracks,Kind.Factory];
    private readonly List<BuildingRow> buildingRows = [];
    private readonly List<Piece> matchingSites = [];
    private BattleView? buildingView;

    // Draw, hit testing and tooltips share the same ordering for this snapshot.
    private List<BuildingRow> BuildingRows
    {
        get
        {
            if (ReferenceEquals(buildingView,view)) return buildingRows;
            buildingView=view;
            buildingRows.Clear();
            foreach (var kind in SidebarBuildings)
            {
                matchingSites.Clear();
                foreach (var piece in view.Own)
                    if (piece.Kind==kind) matchingSites.Add(piece);
                if (matchingSites.Count==0 && kind!=Kind.HQ)
                    buildingRows.Add(new(kind,null,0));
                if (matchingSites.Count>1) matchingSites.Sort((a,b)=>a.Id.CompareTo(b.Id));
                for (int i=0; i<matchingSites.Count; i++)
                    buildingRows.Add(new(kind,matchingSites[i],matchingSites.Count==1 ? 0 : i+1));
            }
            return buildingRows;
        }
    }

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

    private string Activity(Piece unit, int tick)
    {
        if (unit.Halted) return "Halt · J";
        if (unit.WaitFor!=null) return unit.Target==null ? "Wartet am Ziel" : "Zum Warteplatz";
        if (unit.Automatic?.Bunker!=null)
            return unit.Underground(tick) ? "Reserve im Bunker" : "Zum Bunker";
        if (unit.Automatic?.Prone==true) return "Hält Stellung · Liegen";
        if (unit.Response?.Visit!=null)
            return unit.Underground(tick) ? $"Bunker · {(unit.Response.Until-tick+3)/4} s" : "Zum Bunker";
        if (unit.Response is {Shell:true}) return "Artillerie!";
        if (unit.PlatoonNumber is int number && view.Platoons.FirstOrDefault(g=>g.Number==number) is { } platoon)
        {
            if (platoon.Guard is { } guard && guard.Includes(unit.Id))
                return guard.Covering.Contains(unit.Id) ? "Sichert Rückzug" : "Setzt sich ab";
            if (platoon.Order?.Task==Mission.Assault && unit.CanFollowPlatoon && unit.Treating==null)
                return platoon.Contact?.Includes(unit)==true ? "MG angreifen" :
                    unit.Id==platoon.Leader ? platoon.Status(view) :
                    unit.Station==unit.Cell ? "Sichert" : "Grabenangriff";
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
            if (unit.Target!=null) return "Hinterhalt · Anmarsch";
            if (ambush.Hidden) return "Hinterhalt · Verborgen";
            if (ambush.ReadyAt is not int ready)
                return "Hinterhalt · Wartet auf Sichtverlust";
            string time = ((ready-tick)/(float)Battle.TicksPerSecond).ToString("0.0",
                System.Globalization.CultureInfo.GetCultureInfo("de-DE"));
            return $"Hinterhalt · Vorbereitung {time} s";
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
                return $"{name} · Warte auf Munition · {view.DeliverySeconds} s";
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
        if (unit.Assignment is RetreatToPost { Post.Bunker:not null }) return "Zum Bunker";
        if (unit.Assignment?.Kind == OrderKind.Retreat) return unit.Waiting ? "Rückweg blockiert" : "Rückzug";
        if (unit.Assignment?.Kind == OrderKind.Attack) return "Angriff";
        if (unit.Flight != null) return unit.Flight.Label;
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
            if (post.AfterRetreat && view.Map.Crater(unit.Cell)) return "Im Trichter";
            if (unit.SupportingRetreat) return unit.Target!=null ? "Zum Zug" : "Beim Zug";
            if (unit.Target!=null) return "Zur Kaserne";
            return unit.Kind==Kind.Pioneer || unit.Kind.SupportRole() ? "Bereitschaft" : "Reserve";
        }
        if (unit.Target != null) return unit.Kind.Mobile() ? "Unterwegs" : "Ziel erfasst";
        return "Bereit";
    }

    private void DrawBuildingRow(BuildingRow entry, Rect2 rect)
    {
        var (kind,site,number)=entry;
        bool selected=site==null ? blueprint==kind : blueprint==null && session.Selection.Contains(site.Id);
        bool over=rect.HasPoint(cursor);
        Fill(rect,over ? Hover : selected ? Active : Slate);
        Frame(rect,selected ? Mine : Trim);
        Picture(kind,rect.Position+new Vector2(21,19),36,site==null && !over && !selected);
        float x=rect.Position.X+42, y=rect.Position.Y, width=rect.End.X-x-6;
        string title=kind==Kind.HQ ? "HQ" : kind.Info().Name;
        if (number>0) title+=$" {number}";
        Text(title,x,y+15,13,selected ? Mine : Ivory,maxWidth:width);
        if (site==null)
        {
            string cost=view.UnlimitedSupply ? "" : $"  ·  {kind.Info().Cost}";
            Text($"+ Bauen{cost}",x,y+31,12,Brass);
        }
        else if (Progress(site) is Production job)
        {
            if (job.Delay is string delay)
                Text(job.TicksLeft==null ? "Nachschub fehlt" : delay,x,y+29,11,Enemy,maxWidth:width);
            else
            {
                string item=site.Ready(view.Tick) ? job.Product.Info().Name : "Im Bau";
                Text(item,x,y+29,11,Muted,maxWidth:width-24);
                Text($"{job.Seconds} s",x+width-11,y+29,11,Mine,true);
            }
            ProgressBar(new(x,y+33),width,job);
        }
        else
            Text(entry.Action,x,y+31,12,Muted);
    }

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
            for (int i=0; i<Session.GroupCount; i++)
            {
                var ids = session.Group(i);
                Piece[] members = ids.Count==0 ? [] : view.Own.Where(p=>ids.Contains(p.Id)).ToArray();
                var rect = GroupButton(i);
                bool selected = ids.Count>0 && session.Selection.SetEquals(ids);
                bool over = rect.HasPoint(cursor);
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
            Text("Mit + speichern",9,ListTop-40,12,Muted);
            Fill(AllButton,AllButton.HasPoint(cursor) ? Hover : Slate);
            Frame(AllButton,Trim);
            Text("Mobil  Q",AllButton.GetCenter().X,ListTop-40,12,Ivory,true);
            Line(new(8,ListTop-31),new(Rail-8,ListTop-31),Trim);
            int entries = EntryCount;
            firstRow = Math.Clamp(firstRow,0,Math.Max(0,entries-RowCount));
            Text(firstRow<FirstBuilding ? "ZÜGE" : "GEBÄUDE",9,ListTop-12,12,Brass);
            if (entries > RowCount)
            {
                for (int i=0; i<2; i++)
                {
                    var page = PageButton(i);
                    Fill(page,page.HasPoint(cursor) ? Hover : Slate);
                    bool enabled=i==0 ? firstRow>0 : firstRow+RowCount<entries;
                    Arrow(page.GetCenter(),i==0 ? -1 : 1,enabled ? Ivory : Hairline);
                }
            }
            for (int row=0; row<RowCount && firstRow+row<entries; row++)
            {
                int index=firstRow+row;
                var rect=SidebarRow(row);
                if (index<FirstBuilding)
                    DrawPlatoon(view.Platoons[index],rect);
                else
                {
                    if (index==FirstBuilding && row>0)
                        Text("GEBÄUDE",9,rect.Position.Y-7,12,Brass);
                    DrawBuildingRow(BuildingRows[index-FirstBuilding],rect);
                }
            }
            if (entries>RowCount)
            {
                float height = SidebarRow(RowCount-1).End.Y-ListTop;
                Fill(new(Rail-6,ListTop,3,height),Slate);
                Fill(new(Rail-6,ListTop+firstRow*height/entries,3,RowCount*height/entries),Brass);
            }
        }
        Fill(FoldButton,FoldButton.HasPoint(cursor) ? Hover : Slate);
        Frame(FoldButton,Hairline);
        Arrow(FoldButton.GetCenter(),folded ? 1 : -1,Brass);
    }

    // Both map and sidebar clicks open a building at its current order.
    private void SelectPiece(Piece? piece,bool extend=false)
    {
        session.Select(piece==null ? [] : [piece.Id],extend);
        collapsedBuilding=null;
        firstBatch=0;
        if (piece!=null && session.Selection.Count==1 && SidebarBuildings.Contains(piece.Kind))
            RevealRow(BuildingIndex(piece.Id));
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
        RevealRow(Array.FindIndex(view.Platoons,g=>view.Members(g.Number).Any(p=>session.Selection.Contains(p.Id))));
    }

    private void RevealRow(int index)
    {
        if (index>=0 && (index<firstRow || index>=firstRow+RowCount))
            ScrollSidebar(index-firstRow);
    }

    private void ScrollSidebar(int delta) =>
        firstRow = Math.Clamp(firstRow+delta,0,Math.Max(0,EntryCount-RowCount));

    private int RowAtCursor()
    {
        for (int row=0; row<RowCount && firstRow+row<EntryCount; row++)
            if (SidebarRow(row).HasPoint(cursor)) return firstRow+row;
        return -1;
    }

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
        if (!right && EntryCount>RowCount)
            for (int i=0; i<2; i++)
                if (PageButton(i).HasPoint(cursor))
                    ScrollSidebar((i==0 ? -1 : 1)*RowCount);
        int index=RowAtCursor();
        if (index<0) return true;
        if (right)
        {
            if (index<FirstBuilding && view.Platoons[index].Leader is int leader) EnlistAt(leader);
            return true;
        }
        if (index<FirstBuilding)
        {
            Choose(null);
            var group=view.Platoons[index];
            bool plan=!click.ShiftPressed && PlatoonButton(SidebarRow(index-firstRow)).HasPoint(cursor);
            PickPlatoon(group.Number,click.ShiftPressed,!plan && click.DoubleClick);
            if (plan)
            {
                if (group.Leader is int id) OpenPlanner(view.Own.Single(p=>p.Id==id));
                else OpenSuccession(group);
            }
        }
        else
        {
            var building=BuildingRows[index-FirstBuilding];
            if (building.Site is Piece site)
            {
                Choose(null);
                SelectPiece(site);
                if (click.DoubleClick) CenterSelection();
            }
            else if (!click.DoubleClick || blueprint!=building.Kind)
                BuildCard(building.Kind);
        }
        return true;
    }
}
