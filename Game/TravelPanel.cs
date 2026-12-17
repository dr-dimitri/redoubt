using Godot;
using Redoubt;
using System;
using System.Linq;

public partial class Main
{
    private (BattleView View,int Id,Cell Destination,int? Zone)? walkKey;
    private Rect2 travelHint;
    internal TravelPreview? Walk { get; private set; }

    private void DrawTravelPreview()
    {
        travelHint=default;
        if (Stopped || drag!=null || blueprint!=null || Targeting || expanded!=null ||
            session.Selection.Count==0 || HoveredPlatoon!=null) return;
        int? zone=ZoneAt(cursor);
        var target=zone is int i ? Location.Zones[i].Cell : MiniMap.HasPoint(cursor) ? MiniCell() : hover;
        if (!view.Board.Contains(target)) return;
        var selected=view.Own.Where(p=>session.Selection.Contains(p.Id) && p.Commandable(view.Tick) &&
            (zone!=null ? p.Kind.Captures() : p.Kind.GroundTroop())).ToArray();
        if (selected.Length==0) return;
        if (zone==null && OnMap(cursor))
        {
            if (AtCursor(view.Contacts)!=null) return;
            if (AtCursor(view.Own)!=null)
            {
                target=RightPoint();
                if (view.PlanCommand(session.Selection,target,altDown).Action!=TargetAction.Wait) return;
            }
        }
        // Bound pathfinding to one representative even for a mass attack.
        int? leader=null;
        if (Commands.Platoon is { Direct:true } group)
            leader=zone!=null ? group.Officer.Id : view.PlanCommand(session.Selection,target,altDown).Group?.Leader;
        var unit=selected.FirstOrDefault(p=>p.Id==leader) ?? selected.MinBy(p=>p.Cell.Distance(target))!;
        if (walkKey is not { } last || !ReferenceEquals(last.View,view) || last.Id!=unit.Id ||
            last.Destination!=target || last.Zone!=zone)
        {
            Walk=Battle.PreviewWalk(view,unit,target,zone);
            walkKey=(view,unit.Id,target,zone);
        }
        var anchor=FieldArea.HasPoint(cursor) ? cursor : Screen(target);
        var text="Kein Weg";
        bool rough=false;
        if (Walk is { } walk)
        {
            var from=unit.Cell;
            foreach (var cell in walk.Path)
            {
                bool slowStep=Location.TravelTicks(from,cell)>=(from.X!=cell.X && from.Y!=cell.Y ? 5 : 4)
                    || view.Board.Trenches.Contains(cell) || Location.Crater(from);
                rough|=slowStep;
                var a=Screen(from);
                var b=Screen(cell);
                Line(a,b,Ink,4);
                canvas.DrawDashedLine(a,b,slowStep ? Brass : Mine,2.4f,Math.Min(6,a.DistanceTo(b)*.6f));
                from=cell;
            }
            string who=selected.Length==1 ? "" : unit.Id==leader ? "Offizier   ·   " : "Vorderer Trupp   ·   ";
            string goal=walk.Waiting ? "Warteplatz" : zone is int z ? Letter(z) : "Ankunft";
            text=$"{who}{goal} in ca. {Math.Ceiling(walk.Ticks*Session.StepSeconds)} s";
        }
        const string terrain="Gold   ·   langsamer";
        float w=26+Math.Max(interfaceFont.GetStringSize(text,fontSize:15).X,
            rough ? interfaceFont.GetStringSize(terrain,fontSize:13).X : 0);
        float h=rough ? 52 : 30;
        float margin=zone!=null ? 46 : 20;
        float x=Mathf.Clamp(anchor.X+margin+w<Size.X-8 ? anchor.X+margin : anchor.X-margin-w,
            LeftEdge+6,Size.X-w-8);
        float y=Mathf.Clamp(anchor.Y-h-15,Header+8,BottomEdge-h-8);
        if (zone!=null) y=Mathf.Clamp(anchor.Y-h*.5f,Header+8,BottomEdge-h-8);
        var box=new Rect2(x,y,w,h);
        travelHint=box;
        Fill(box,Ink);
        Frame(box,Walk==null ? Enemy : Mine);
        Text(text,x+13,y+20,15,Ivory);
        if (rough) Text(terrain,x+13,y+41,13,Brass);
    }
}
