using Godot;
using Redoubt;
using System.Collections.Generic;
using System.Linq;

public partial class Main
{
    internal readonly record struct PlatoonMarker(int Number, int Count, int Selected, int Total,
        Vector2 Center, Rect2 Label);
    internal readonly List<PlatoonMarker> Markers=[];
    private readonly HashSet<int> clustered=[];

    // Group only the dense, visible part of each friendly platoon. This is
    // presentation data. Hit testing still uses the individual world positions.
    private void GroupMarkers()
    {
        Markers.Clear();
        clustered.Clear();
        if (camera.Size<20 || view.Platoons.Length==0) return;
        var reserved=new List<Rect2>();
        for (int i=0;i<Location.Zones.Count;i++)
            reserved.Add(new(MapBadge(i)-Vector2.One*21,Vector2.One*42));
        foreach (var p in view.Own)
            if (p.WarningUntil>view.Tick && !p.Underground(view.Tick))
                reserved.Add(new(Marker(p)+new Vector2(5,-34),new(24,24)));
        foreach (var platoon in view.Platoons)
        {
            var members=view.Members(platoon.Number).ToArray();
            var visible=members.Where(p=>!p.Garrisoned && !p.Underground(view.Tick) && FieldArea.HasPoint(Marker(p))).ToArray();
            if (visible.Length<3) continue;
            var middle=visible.MaxBy(p=>visible.Count(q=>q.Cell.Within(p.Cell,4)))!;
            var nearby=visible.Where(p=>p.Cell.Within(middle.Cell,4)).ToArray();
            if (nearby.Length<3) continue;
            var center=nearby.Aggregate(Vector2.Zero,(sum,p)=>sum+Marker(p))/nearby.Length;
            // Put the label outside the formation, away from objectives,
            // warnings and other labels, even at the edge of the viewport.
            Rect2? label=null;
            foreach (int row in new[]{0,-1,1,-2,2,-3,3})
            {
                foreach (int sign in new[]{-1,1})
                {
                    var box=new Rect2(center+new Vector2(sign*109-59,row*33-14),new Vector2(118,28));
                    if (!FieldArea.Encloses(box.Grow(3)) || reserved.Any(r=>r.Intersects(box.Grow(2)))) continue;
                    label=box;
                    break;
                }
                if (label!=null) break;
            }
            if (label==null) continue;
            reserved.Add(label.Value);
            foreach (var p in nearby) clustered.Add(p.Id);
            Markers.Add(new(platoon.Number,nearby.Length,members.Count(p=>session.Selection.Contains(p.Id)),
                members.Length,center,label.Value));
        }
    }

    private void DrawPlatoons()
    {
        foreach (var mark in Markers)
        {
            bool full=mark.Selected==mark.Total;
            bool some=mark.Selected>0;
            var box=mark.Label;
            var edge=new Vector2(mark.Center.X>box.End.X ? box.End.X : box.Position.X,box.GetCenter().Y);
            Line(mark.Center,edge,Ink,4);
            Line(mark.Center,edge,some ? Ivory : Mine,1.8f);
            Fill(box,full ? Ivory : Ink);
            Frame(box,full ? Ink : some ? Ivory : Mine,some ? 3 : 1);
            string count=some ? $"{mark.Selected}/{mark.Total}" : $"{mark.Count}";
            Text($"{mark.Number}. Zug   ·   {count}",box.GetCenter().X,box.GetCenter().Y+5,15,full ? Ink : Ivory,true);
        }
    }

    private void DrawSelection(Vector2 center,float size)
    {
        var box=new Rect2(center-Vector2.One*size/2,Vector2.One*size);
        Fill(box.Grow(1.5f),Ink);
        Frame(box,Ivory,2);
        Fill(new(center-Vector2.One,Vector2.One*2),Mine);
    }
}
