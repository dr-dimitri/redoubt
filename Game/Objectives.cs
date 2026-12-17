using Godot;
using Redoubt;
using System;
using System.Linq;

public partial class Main
{
    private int[] lastCapture = [];
    private const int CaptureNoticeTicks = 4 * Battle.TicksPerSecond;

    internal Vector2 ZoneBadge(int i) =>
        new(Size.X*.5f + (i-(Location.Zones.Count-1)*.5f)*(Location.TrenchVictory ? 78 : 46),
            Location.TrenchVictory ? 20 : 30);

    private static int Remaining(CaptureState capture) =>
        Mathf.CeilToInt((Battle.CaptureTicks-capture.Ticks)*Session.StepSeconds);

    internal string Countdown(int i)
    {
        if (!Location.TrenchVictory || view.Captures[i] is not { Contested:false, Claimant:Redoubt.Side taking } capture)
            return "";
        return $"{(taking==Player ? "Du" : "Gegner")} {Remaining(capture)} s";
    }

    private void HeaderObjective(int i)
    {
        var at=ZoneBadge(i);
        ZoneMarker(i,at,Location.TrenchVictory ? 16 : 20);
        if (!Location.TrenchVictory) return;
        if (Guide.Zone==i)
        {
            Arrow(at-Vector2.Right*28,1,Brass);
            Arrow(at+Vector2.Right*28,-1,Brass);
        }
        Text(Countdown(i),at.X,55,13,view.Captures[i].Claimant==Player ? Mine : Enemy,true);
    }

    private (Vector2 Edge,Vector2 Badge) MarkerPosition(Zone zone)
    {
        var center = Screen(zone.Cell);
        if (zone.Section.IsEmpty)
            return (center,center-Vector2.Down*Math.Max(26,Pixels*1.05f));
        if (Pixels<32)
        {
            // Put the badge beside the section, clear of the next objective.
            var axis = Screen(zone.Section[^1])-Screen(zone.Section[0]);
            var normal = new Vector2(-axis.Y,axis.X).Normalized();
            float radius = zone.Section.Max(c=>(Screen(c)-center).Dot(normal));
            return (center,center+normal*(radius+26));
        }
        var edge = zone.Section.Select(Screen).MinBy(p=>p.Y);
        return (edge,edge-Vector2.Down*Math.Max(25,Pixels*.66f));
    }

    internal Vector2 MapBadge(int i) => MarkerPosition(Location.Zones[i]).Badge;

    private Vector2 MiniPoint(Cell cell) => MiniMap.Position +
        new Vector2(cell.X+.5f,cell.Y+.5f) * MiniMap.Size / new Vector2(Location.Board.Width,Location.Board.Height);

    internal Vector2 MiniBadge(int i)
    {
        var spot = MiniPoint(Location.Zones[i].Cell);
        // Keep the starting formation clear. Pin the labels to the far side
        // of the trenches so they never jump when selection or orders change.
        if (Location.TrenchVictory)
        {
            float side=Player==Redoubt.Side.Blue ? 1 : -1;
            float offset=Math.Max(14,12+(MiniMap.GetCenter().X-spot.X)*side);
            return spot+Vector2.Right*(side*offset);
        }
        // Keep the centre of the minimap clear for ordinary camera trips.
        return spot + Vector2.Right * (spot.X < MiniMap.GetCenter().X ? -13 : 13);
    }

    private int? ZoneAt(Vector2 point)
    {
        for (int i=0; i<Location.Zones.Count; i++)
            if (point.DistanceSquaredTo(ZoneBadge(i)) <= 22*22 ||
                Location.TrenchVictory && new Rect2(ZoneBadge(i).X-38,38,76,21).HasPoint(point) ||
                blueprint==null && plotting==null && expanded==null &&
                (MiniMap.HasPoint(point) && point.DistanceSquaredTo(MiniBadge(i)) <= 8*8 ||
                 OnMap(point) && point.DistanceSquaredTo(MapBadge(i)) <= 17*17))
                return i;
        return null;
    }

    private static string Letter(int index) => ((char)('A'+index)).ToString();

    private string ZoneStatus(int i)
    {
        string owner = view.Control[i] == null ? "Neutral" : view.Control[i] == Player ? "Eigener Besitz" : "In Gegnerhand";
        var capture = view.Captures[i];
        if (capture.Contested) return owner + "   ·   Umkämpft";
        if (capture.Claimant == null) return owner;
        int remaining = Remaining(capture);
        string who = capture.Claimant == Player ? "Eigene Einnahme" : "Gegner übernimmt";
        return $"{owner}   ·   {who} in {remaining} s";
    }

    private void ZoneMarker(int i, Vector2 center, float size)
    {
        var tint = ZoneColor(i);
        if (view.Front?.Active==i)
            canvas.DrawArc(center,size+5,0,Mathf.Tau,40,Ivory,2,true);
        Diamond(center,size,tint);
        Text(Letter(i),center.X,center.Y+5,15,tint,true);
        // A dot for our side, a cross for the opponent. Readable without hue.
        var symbol = center+new Vector2(0,size-5);
        if (view.Control[i]==Player)
            canvas.DrawCircle(symbol,2.4f,tint);
        else if (view.Control[i]!=null)
        {
            Line(symbol+new Vector2(-2,-2),symbol+new Vector2(2,2),tint,1.8f);
            Line(symbol+new Vector2(2,-2),symbol+new Vector2(-2,2),tint,1.8f);
        }
        var capture = view.Captures[i];
        if (capture.Contested)
        {
            var badge = center+new Vector2(12,-12);
            canvas.DrawCircle(badge,8,Ink);
            Text("!",badge.X,badge.Y+5,14,Brass,true);
        }
        else if (capture.Claimant != null)
        {
            float progress = (float)capture.Ticks/Battle.CaptureTicks;
            canvas.DrawArc(center,size+2,-Mathf.Pi/2,Mathf.Tau*progress-Mathf.Pi/2,40,
                capture.Claimant==Player ? Mine : Enemy,3,true);
        }
    }

    private void DrawScores(float middle)
    {
        void Score(float left, string title, int points, Color tint)
        {
            Text(title,left,25,13,tint);
            Text(view.Finished ? $"{points} Pkt." : $"{points} / {Battle.VictoryScore}",left+83,25,13,Ivory);
            Fill(new(left,35,149,7),Trim);
            Fill(new(left,35,149*Math.Min(1,points/(float)Battle.VictoryScore),7),tint);
        }
        Score(middle-278,$"Du   +{view.Control.Count(c=>c==Player)}/s",view.Score,Mine);
        Score(middle+129,$"Gegner   +{view.Control.Count(c=>c==Player.Other())}/s",view.RivalScore,Enemy);
    }

    private void DrawCaptureNotice()
    {
        int recent = lastCapture.Count(t=>t>0 && view.Tick-t<CaptureNoticeTicks);
        if (recent==0) return;
        float left = FieldArea.GetCenter().X-recent*104;
        for (int i=0; i<lastCapture.Length; i++)
        {
            if (lastCapture[i]==0 || view.Tick-lastCapture[i]>=CaptureNoticeTicks) continue;
            bool held = view.Control[i]==Player;
            var box = new Rect2(left+3,Header+10,202,32);
            Fill(box,Ink);
            Frame(box,held ? Mine : Enemy);
            Text(held ? $"Graben {Letter(i)} erobert" : $"Gegner hält Graben {Letter(i)}",
                box.GetCenter().X,box.GetCenter().Y+5,15,held ? Mine : Enemy,true);
            left += 208;
        }
    }

    private void DrawResultByTrench(Vector2 center)
    {
        for (int i=0; i<view.Points.Length; i++)
        {
            float x = center.X+(i-(view.Points.Length-1)*.5f)*198;
            float y = center.Y+16;
            Fill(new(x-94,y-21,188,42),Slate);
            Text(Letter(i),x-71,y+6,17,Brass,true);
            Text(view.Points[i].ToString(),x-31,y+6,17,Mine,true);
            Text("zu",x+10,y+6,14,Muted,true);
            Text(view.RivalPoints[i].ToString(),x+55,y+6,17,Enemy,true);
        }
    }

    private void DrawObjectives()
    {
        for (int i=0; i<Location.Zones.Count; i++)
        {
            var zone = Location.Zones[i];
            var at = Screen(zone.Cell);
            var tint = ZoneColor(i);
            if (!Location.TrenchVictory)
            {
                Ellipse(at,Pixels*1.28f,new Color(tint,.85f),2);
                ZoneMarker(i,MapBadge(i),17);
                continue;
            }

            // Follow the irregular banks, including breached cells. Reuse
            // the same contour as the trench renderer in every camera angle.
            if (!FieldArea.Grow(Pixels*5+70).HasPoint(at)) continue;
            foreach (var loop in landscape.Outline(Location,Player,zone.Cell))
            {
                var outline = loop.Select(p=>camera.UnprojectPosition(new Vector3(p.X,Location.Grade(p.X,p.Y)+.04f,p.Y))).ToArray();
                canvas.DrawPolyline(outline,new Color(Ink,.64f),4,true);
                canvas.DrawPolyline(outline,new Color(tint,.92f),1.8f,true);
            }
            var (edge,marker) = MarkerPosition(zone);
            Line(edge,marker,tint,1.6f);
            ZoneMarker(i,marker,17);
            if (Pixels < 32 || !FieldArea.HasPoint(marker)) continue;
            string detail = ZoneStatus(i);
            var label = new Rect2(marker+new Vector2(26,-13),
                new Vector2(interfaceFont.GetStringSize(detail,fontSize:14).X+22,26));
            if (label.End.X > Size.X-10)
                label.Position -= Vector2.Right*(label.Size.X+52);
            Fill(label,Ink);
            Frame(label,tint);
            Text(detail,label.Position.X+11,label.Position.Y+18,14,Ivory);
        }
    }
}
