using Godot;
using Redoubt;
using System.Collections.Generic;
using System.Linq;

public partial class Main
{
    private bool shiftDown,altDown;
    private Piece? SingleMedic => Commands.Units.FirstOrDefault(p=>p.Kind==Kind.Medic) is Piece medic &&
        Commands.Units.All(p=>p==medic || p.Kind.Artillery()) ? medic : null;

    private IEnumerable<Piece> SupportTargets(Kind role)
    {
        if (role==Kind.Pioneer) return view.Own.Where(p=>p.Damaged(view.Tick));
        var medic=Commands.Units.FirstOrDefault(p=>p.Kind==Kind.Medic);
        return medic==null ? [] : view.Own.Where(p=>view.CanTreat(medic,p));
    }

    private Cell SupportPoint(Kind role) => AtCursor(SupportTargets(role))?.Cell ?? hover;

    // Model, garrison badge and terrain can project to different cells. Use
    // the same hit test for the pointer as for a right click or Ctrl-click.
    private Cell RightPoint()
    {
        Piece? friendly=null;
        if (SingleMedic is Piece medic) friendly=AtCursor(view.Own.Where(p=>p.PatientOf(medic,view.Tick)));
        else if (Commands.Units.Any(p=>p.Kind==Kind.Pioneer)) friendly=AtCursor(SupportTargets(Kind.Pioneer));
        if (friendly==null && Commands.Units.Any(p=>p.Flight!=null))
            friendly=AtCursor(view.Own.Where(p=>p.Kind==Kind.Airfield && p.Ready(view.Tick)));
        return friendly?.Cell ?? AtCursor(view.Contacts)?.Nearest(hover) ??
            (CanAttackHouses || Commands.Ground.Length>0 ? HouseAtCursor() : null) ?? hover;
    }

    private (string Text,TargetAction? Action,OrderKind? Icon) CursorCommand()
    {
        if (Stopped || Inspecting || Tactical || AutonomyOpen || drag!=null || blueprint!=null ||
            expanded!=null || Commands.Units.Length==0 || !OnMap(cursor)) return default;
        if (assisting is Kind role)
        {
            var at=SupportPoint(role);
            if (!SupportTargets(role).Any(p=>p.Cell==at)) return ("Ziel wählen",TargetAction.Invalid,null);
            return role==Kind.Medic ? ("Versorgen",TargetAction.Treat,null) : ("Reparieren",TargetAction.Repair,null);
        }
        // Target modes have their own validity overlays. Right-click cancels.
        if (plotting!=null) return default;
        if (shiftDown && AtCursor(view.Own) is {Kind:Kind.Officer})
            return CanEnlist ? ("Unterstellen",null,OrderKind.Hold) : ("Trupp wählen",TargetAction.Invalid,null);
        if (ZoneAt(cursor) is int z)
            return Commands.Units.Any(p=>p.Kind.Captures()) ? ($"{Letter(z)} einnehmen",null,OrderKind.Capture)
                : ("Kein Einnahmetrupp",TargetAction.Invalid,null);
        var point=RightPoint();
        if (!view.Board.Contains(point)) return default;
        if (!altDown && session.Attempt?.Lesson.Start.Id==LessonBook.Route)
            return ("Vorrücken",null,OrderKind.Advance);
        var plan=view.PlanCommand(session.Selection,point,altDown);
        bool relocate=plan.Guns.Length>0 && Battle.GunDestinationError(view,session.Selection,point)==null;
        if (plan.Action==TargetAction.Relocate && !relocate)
            return ("Kein Stellplatz",TargetAction.Invalid,null);
        if (plan.Action==TargetAction.Invalid && relocate)
            return ("Verlegen",TargetAction.Relocate,null);
        if (plan.Action==TargetAction.Occupied)
            return ("Besetzt",TargetAction.Invalid,null);
        string label=plan.Action switch
        {
            TargetAction.Repair=>"Reparieren", TargetAction.Treat=>"Versorgen", TargetAction.Recall=>"Rückflug",
            TargetAction.Position=>"Position", TargetAction.Occupy=>"Besetzen", TargetAction.Attack=>"Angreifen",
            TargetAction.Relocate=>"Verlegen", TargetAction.Move=>"Bewegen", TargetAction.Wait=>"Daneben warten",
            _=>"Kein Ziel"
        };
        if (relocate && plan.Participants.Length>0) label+=" + Verlegen";
        return (label,plan.Action,null);
    }

    private void SupportIcon(Kind role,Vector2 center,Color tint)
    {
        if (role==Kind.Medic)
        {
            Line(center+Vector2.Up*8,center+Vector2.Down*8,tint,5);
            Line(center+Vector2.Left*8,center+Vector2.Right*8,tint,5);
        }
        else
        {
            Line(center+new Vector2(-8,8),center+new Vector2(3,-3),tint,4);
            canvas.DrawArc(center+new Vector2(4,-4),5,0,Mathf.Pi*1.5f,18,tint,3,true);
        }
    }

    private void DrawCommandCursor()
    {
        var (label,action,icon)=CursorCommand();
        if (string.IsNullOrEmpty(label)) return;
        var tint=action switch
        {
            TargetAction.Attack or TargetAction.Invalid=>Enemy,
            TargetAction.Treat or TargetAction.Repair=>ShelterTint,
            TargetAction.Relocate or TargetAction.Position=>Brass, _=>Mine
        };
        float width=39+interfaceFont.GetStringSize(label,fontSize:13).X;
        // Leave the pointer hotspot and the travel time above it unobstructed.
        float x=cursor.X+width+22<Size.X ? cursor.X+16 : cursor.X-width-16;
        float y=Mathf.Clamp(cursor.Y+18,Header+5,BottomEdge-32);
        var box=new Rect2(x,y,width,27);
        if (travelHint.Intersects(box))
        {
            y=travelHint.Position.Y>Header+37 ? travelHint.Position.Y-32 : travelHint.End.Y+5;
            box.Position=new Vector2(x,y);
        }
        Fill(box,Ink);
        Frame(box,tint);
        var center=new Vector2(x+16,y+13);
        void Stroke(float a,float b,float c,float d,float w=2) =>
            Line(center+new Vector2(a,b),center+new Vector2(c,d),tint,w);
        switch (action)
        {
            case TargetAction.Treat or TargetAction.Repair:
                SupportIcon(action==TargetAction.Treat ? Kind.Medic : Kind.Pioneer,center,tint);
                break;
            case TargetAction.Occupy:
                Stroke(-10,0,0,-9); Stroke(0,-9,10,0); Stroke(-7,-2,-7,8);
                Stroke(-7,8,7,8); Stroke(7,8,7,-2); Stroke(0,8,0,1,4);
                break;
            case TargetAction.Relocate:
                Stroke(-9,2,5,2,3); Stroke(0,1,10,-7,3);
                canvas.DrawCircle(center+new Vector2(-3,4),5,tint,false,2,true);
                break;
            case TargetAction.Invalid:
                canvas.DrawCircle(center,9,tint,false,2,true); Stroke(-6,6,6,-6);
                break;
            default:
                OrderIcon(icon ?? action switch
                {
                    TargetAction.Attack=>OrderKind.Attack, TargetAction.Recall=>OrderKind.Retreat,
                    TargetAction.Position=>OrderKind.Hold, _=>OrderKind.Advance
                },center,tint);
                break;
        }
        Text(label,x+31,y+18,13,Ivory);
    }
}
