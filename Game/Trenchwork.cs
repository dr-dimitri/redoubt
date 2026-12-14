using Godot;
using Redoubt;
using System;
using System.Collections.Generic;
using System.Linq;

internal sealed partial class Landscape
{
    private readonly record struct Sample(Vector2 At, Vector2 Tangent, float Radius)
    {
        public Vector3 Across => new(Tangent.Y,0,-Tangent.X);
    }
    private readonly Dictionary<Cell, List<Sample>> segments = [];
    private readonly Dictionary<Cell, List<Sample>> courses = [];
    private readonly record struct Fitting(Cell Cell, Transform3D Transform, Color Color);
    private readonly Dictionary<Cell,List<(Slot Slot, Transform3D Pose, bool Fill)>> parts = [];
    private readonly Dictionary<Cell,MeshInstance3D> shelters = [];
    private Mesh[] doorways = [];
    private readonly HashSet<Cell> ruined = [];

    // Blend half-edges through each cell with a quadratic curve. The height field,
    // revetments, planks and ladders all use this same centreline.
    private static List<Sample> Course(Vector2 c,Vector2[] ends)
    {
        var path = new List<Sample>();
        if (ends.Length==0)
            // A lone pit has no neighbour to supply a tangent. Give
            // the floor and ladder the same short north-south course.
            Curve(c-Vector2.Down*.2f,c,c+Vector2.Down*.2f);
        else if (ends.Length==2)
            Curve(ends[0],c,ends[1]);
        else
            foreach (var end in ends)
                Curve(c,(c+end)/2,end);
        return path;

        void Curve(Vector2 a,Vector2 mid,Vector2 b)
        {
            int count = Mathf.CeilToInt((a.DistanceTo(mid)+mid.DistanceTo(b))*7);
            for (int i=0;i<count;i++)
            {
                float t = (i+.5f)/count;
                var left = a.Lerp(mid,t);
                var right = mid.Lerp(b,t);
                var point = left.Lerp(right,t);
                float radius = .464f + .091f * Mathf.Sin(point.Y * .95f + point.X * .57f)
                    + .058f * Mathf.Cos(point.X * 1.3f - point.Y * .56f);
                path.Add(new(point,(right-left).Normalized(),radius));
            }
        }
    }

    private void PrepareTrenches()
    {
        foreach (var cell in map.Board.Trenches)
        {
            var c = new Vector2(cell.X,cell.Y);
            var ends = map.Board.TrenchLinks(cell).Select(n=>(new Vector2(n.X,n.Y)+c)/2).ToArray();
            var path = courses[cell] = Course(c,ends);
            for (int y=-1;y<=1;y++)
            for (int x=-1;x<=1;x++)
            {
                var key = new Cell(cell.X+x,cell.Y+y);
                if (!segments.TryGetValue(key,out var bucket))
                    segments[key] = bucket = [];
                bucket.AddRange(path);
            }
        }
    }

    // Trace the union of the sampled banks, including forks and enclosed
    // islands. Cache in map coordinates so zoom changes only the projection.
    private readonly Dictionary<Cell,Vector2[][]> outlines = [];
    internal Vector2[][] Outline(Scenario map, Redoubt.Side side, Cell focus)
    {
        if (outlines.TryGetValue(focus,out var cached))
            return cached;
        const int scale = 10;
        var section = map.ObjectiveTrench(focus)
            ? map.Zones.First(z=>z.Contains(focus)).Section
            : Battle.TrenchSection(map,side,focus);
        var field = new Dictionary<Vector2I,float>();
        foreach (var cell in section)
        {
            foreach (var point in courses[cell])
                Add(point.At,point.Radius+.08f);
        }
        void Add(Vector2 center,float radius)
        {
            center *= scale;
            int size = Mathf.CeilToInt(scale*radius)+2;
            var at = (Vector2I)center.Round();
            for (int y=-size;y<=size;y++)
            for (int x=-size;x<=size;x++)
            {
                var key = at+new Vector2I(x,y);
                float d = center.DistanceTo(key)-radius*scale;
                field[key] = Math.Min(d,field.GetValueOrDefault(key,10f));
            }
        }

        // Every crossing is keyed by its grid edge (twice its midpoint).
        var edges = new Dictionary<Vector2I,Vector2I>();
        var vertices = new Dictionary<Vector2I,Vector2>();
        Vector2I[] corners = [Vector2I.Zero,Vector2I.Right,Vector2I.One,Vector2I.Down];
        foreach (var key in field.Keys)
        {
            for (int i=0;i<4;i++)
            {
                var a = key+corners[i];
                var b = key+corners[(i+1)%4];
                float da = field.GetValueOrDefault(a,10f), db = field.GetValueOrDefault(b,10f);
                if (da>=0 || db<0)
                    continue;
                vertices[a+b] = ((Vector2)a).Lerp(b,da/(da-db))/scale;
                for (int j=i+1;j<i+4;j++)
                {
                    var c = key+corners[j%4];
                    var d = key+corners[(j+1)%4];
                    if (field.GetValueOrDefault(d,10f)>=0)
                        continue;
                    edges[a+b] = c+d;
                    break;
                }
            }
        }
        var loops = new List<Vector2[]>();
        while (edges.Count>0)
        {
            var edge = edges.First().Key;
            var path = new List<Vector2> { vertices[edge] };
            while (edges.Remove(edge,out var next))
            {
                path.Add(vertices[next]);
                edge = next;
            }
            loops.Add(path.ToArray());
        }
        var result = loops.ToArray();
        foreach (var cell in section)
            outlines[cell] = result;
        return result;
    }

    // The local +Z axis of a Blender panel or ladder points into the bank.
    private static Basis Facing(Vector3 outward) => new(Vector3.Up.Cross(outward),Vector3.Up,outward);

    private void Fit(Node3D root,string asset,ShaderMaterial surface,List<Fitting> pieces,bool fill=false)
    {
        var slots = new Slot[pieces.Count];
        Place(root,asset,surface,pieces.Select(p=>(p.Transform,p.Color)).ToList(),0,slots);
        // Keep the original pose, independent of the current level of detail.
        for (int i=0;i<pieces.Count;i++)
        {
            var p = pieces[i];
            parts[p.Cell].Add((slots[i],p.Transform,fill));
            if (fill) slots[i].Set(p.Transform,false);
        }
    }

    private int Rear(Cell cell,Sample sample) =>
        (cell.X < map.Board.Width/2 ? -1 : 1) * (sample.Tangent.Y >= 0 ? 1 : -1);

    private Vector3 Floor(Sample sample) => Point(sample.At.X,
        map.Grade(sample.At.X,sample.At.Y)-Scenario.TrenchDepth,sample.At.Y);

    private List<Fitting> LadderLayout()
    {
        var ladders = new List<Fitting>();
        foreach (var cell in map.Board.Ladders)
        {
            var path = courses[cell];
            var links = map.Board.TrenchLinks(cell).ToArray();
            if (links.Length>2)
            {
                // Place a ladder in the widest gap between branches, clear of the junction.
                var bearings = links.Select(n=>Mathf.Atan2(n.Y-cell.Y,n.X-cell.X)).Order().ToArray();
                var gaps = bearings.Zip(bearings.Skip(1).Append(bearings[0]+Mathf.Tau));
                var (a,b) = gaps.MaxBy(pair=>pair.Second-pair.First);
                var outward = new Vector3(Mathf.Cos((a+b)/2),0,Mathf.Sin((a+b)/2));
                var floor = Point(cell.X,map.Elevation(cell),cell.Y);
                Add(floor,outward,path.Average(s=>s.Radius)-.13f);
            }
            else
            {
                var mid = path[path.Count/2];
                var rear = mid.Across*Rear(cell,mid);
                Add(Floor(mid),-rear,mid.Radius-.159f);
                if (map.ObjectiveTrench(cell))
                    Add(Floor(mid),rear,mid.Radius-.159f);
            }

            void Add(Vector3 floor,Vector3 direction,float offset) =>
                ladders.Add(new(cell,new(Facing(direction),floor+direction*offset),Colors.White));
        }
        return ladders;
    }

    // Test the footprint of a whole panel against the inclined ladder,
    // including panels on adjacent cells at tight bends.
    private static bool InOpening(Vector3 bank,Basis panel,List<Fitting> ladders)
    {
        foreach (var ladder in ladders)
        {
            var delta = bank-ladder.Transform.Origin;
            if (delta.LengthSquared()>1) continue;
            var frame = ladder.Transform.Basis;
            float Extent(Vector3 axis) =>
                .142f*Math.Abs(panel.X.Dot(axis))+.083f*Math.Abs(panel.Z.Dot(axis));
            if (Math.Abs(delta.Dot(frame.X))<.179f+Extent(frame.X) &&
                Math.Abs(delta.Dot(frame.Z)-.115f)<.17f+Extent(frame.Z))
                return true;
        }
        return false;
    }

    private void BuildBanks(Node3D root)
    {
        List<Fitting> sacks = [], deck = [], walls = [], fill = [];
        var ladders = LadderLayout();
        var surface = Models.FieldMaterial();
        doorways = Enum.GetValues<FigureMesh.Quality>()
            .Select(level => Workshop.WithMaterial($"Shelter{(int)level}",surface)).ToArray();
        foreach (var (cell, path) in courses)
        {
            parts[cell] = [];
            void Bag(Vector3 at, Vector3 size, string colour, float yaw)
            {
                var (pose,tint) = Scatter(at,size,colour,yaw);
                sacks.Add(new(cell,pose,tint));
            }

            bool bunker = map.Bunkers.Contains(cell);
            bool fork = map.Board.TrenchLinks(cell).Count() > 2;
            int rear = Rear(cell,path[path.Count/2]);
            for (int i = 0; i < path.Count; i++)
            {
                var sample = path[i];
                var tangent = sample.Tangent;
                float yaw = Mathf.Atan2(tangent.X,tangent.Y);
                var across = sample.Across;
                var center = Floor(sample);
                var floor = center + Vector3.Up*Random(.011f,.023f) + across*Random(-.024f,.024f);
                var slat = new Basis(Vector3.Up,yaw+Random(-.049f,.049f))
                    .ScaledLocal(new(sample.Radius*Random(1.02f,1.17f)/.52f,1,Random(.92f,1.04f)));
                var stain = new Color(i%3==0 ? "956e4e" : "846343").SrgbToLinear()*Random(.78f,1.09f);
                deck.Add(new(cell,new(slat,floor),stain));
                if (fork)
                    continue;
                if (bunker && i==path.Count/2)
                {
                    var foot = center+across*rear*(sample.Radius-.19f);
                    var door = new MeshInstance3D { Mesh = doorways[sceneryLevel], Position = foot,
                        Basis = Facing(-rear*across) };
                    shelters.Add(cell,door);
                    root.AddChild(door);
                    var along = new Vector3(tangent.X,0,tangent.Y);
                    for (int j=0;j<9;j++)
                        Bag(foot+along*((j%3-1)*.23f)+across*rear*(.065f+j/3*.20f)+Vector3.Up*.505f,
                            new(.34f,.134f,.32f),j%2==0 ? "7b684d" : "776143",yaw);
                }
                if (i%2!=0) continue;
                // Pair consecutive samples. On the inside of a bend the
                // distance between board ends is shorter than on the outside.
                var next = path[Math.Min(i+1,path.Count-1)];
                var normal = (across+next.Across).Normalized();
                float turn = Mathf.Atan2(-normal.Z,normal.X);
                for (int side=-1;side<=1;side+=2)
                {
                    if (bunker && side==rear && Math.Abs(i-path.Count/2)<=2)
                        continue;
                    var a = center + side*across*(sample.Radius-.066f);
                    var b = Floor(next) + side*next.Across*(next.Radius-.066f);
                    var bank = (a+b)*.5f;
                    float width = i+1==path.Count ? .52f : Mathf.Clamp(a.DistanceTo(b)/.14f,.46f,1.56f);
                    var basis = Facing(side*normal).ScaledLocal(new(width,Random(.94f,1.085f),1));
                    if (InOpening(bank,basis,ladders)) continue;
                    float tint = Random(.78f,1.12f);
                    walls.Add(new(cell,new(basis,bank),new(tint,tint,tint)));
                    var lip = bank + normal*(side*.157f) + Vector3.Up*.438f;
                    lip += Vector3.Up*Random(-.023f,.016f) + normal*Random(-.036f,.036f);
                    float length = .343f*Mathf.Clamp(width,.68f,1.3f);
                    Bag(lip,new(.215f,Random(.115f,.151f),length),
                        i%3==0 ? "a69372" : "897754",turn+Random(-.21f,.21f));
                    Bag(lip + normal*(.131f*side) - Vector3.Up*.076f,
                        new(.212f,.138f,length+.018f),"766044",turn+Random(-.13f,.13f));
                }
            }
            var ground = Point(cell.X,map.Grade(cell.X,cell.Y),cell.Y);
            fill.Add(new(cell,new(new Basis(Vector3.Up,Random(0,Mathf.Tau)),ground),Colors.White));
        }
        var shader = GD.Load<Shader>("res://Banks.gdshader");
        var timber = new ShaderMaterial { Shader = shader };
        timber.SetShaderParameter("timber",true);
        timber.SetShaderParameter("surface_map",Workshop.Bake("Planks"));
        var linen = new ShaderMaterial { Shader = shader };
        linen.SetShaderParameter("surface_map",Workshop.Bake("Linen"));
        Fit(root,"Sack",linen,sacks);
        Fit(root,"Duckboard",timber,deck);
        Fit(root,"Revetment",timber,walls);
        Fit(root,"Ladder",timber,ladders);
        Fit(root,"Breach",surface,fill,fill:true);
    }

    private void UpdateBanks(IReadOnlySet<Cell> breaches)
    {
        if (ruined.SetEquals(breaches))
            return;
        ruined.SymmetricExceptWith(breaches);
        foreach (var cell in ruined)
            SetRuined(cell, breaches.Contains(cell));
        ruined.Clear();
        ruined.UnionWith(breaches);
    }

    private void SetRuined(Cell cell, bool broken)
    {
        if (shelters.TryGetValue(cell,out var shelter))
            shelter.Visible = !broken;
        foreach (var (slot,pose,fill) in parts[cell])
            slot.Set(pose,fill==broken);
    }
}
