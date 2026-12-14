using Godot;
using Redoubt;
using System;
using System.Collections.Generic;
using System.Linq;

internal sealed partial class Landscape
{
    private readonly record struct Sample(Vector2 At, Vector2 Tangent, float Radius);
    private readonly Dictionary<Cell, List<Sample>> segments = [];
    private readonly Dictionary<Cell, List<Sample>> courses = [];
    private readonly Dictionary<Cell, (System.Range Wood, System.Range Bags, int Rubble)> parts = [];
    private readonly List<(Transform3D Transform,Color Color)> sacks = [];
    private Slot[] wood = [], canvas = [], earth = [];
    private Mesh[] sackMeshes = [];
    private MultiMesh[] sackBatches = [];
    private int sackLevel;
    private readonly HashSet<Cell> ruined = [];

    // Blend half-edges through each cell with a quadratic curve. The height field,
    // revetments, planks and ladders all use this same centreline.
    private void PrepareTrenches(Scenario site)
    {
        foreach (var cell in site.Board.Trenches)
        {
            var c = new Vector2(cell.X, cell.Y);
            var ends = site.Board.TrenchLinks(cell).Select(n => (new Vector2(n.X, n.Y) + c) / 2).ToArray();
            courses[cell] = [];
            if (ends.Length == 2)
                Curve(ends[0], c, ends[1]);
            else
                foreach (var end in ends)
                    Curve(c, (c + end) / 2, end);

            void Curve(Vector2 a, Vector2 mid, Vector2 b)
            {
                int count = Mathf.CeilToInt((a.DistanceTo(mid) + mid.DistanceTo(b)) * 7);
                for (int i = 0; i < count; i++)
                {
                    float t = (i + .5f) / count;
                    var left = a.Lerp(mid, t);
                    var right = mid.Lerp(b, t);
                    var point = left.Lerp(right, t);
                    float radius = .464f + .091f * Mathf.Sin(point.Y * .95f + point.X * .57f)
                        + .058f * Mathf.Cos(point.X * 1.3f - point.Y * .56f);
                    var sample = new Sample(point, (right - left).Normalized(), radius);
                    courses[cell].Add(sample);
                    for (int y = -1; y <= 1; y++)
                    for (int x = -1; x <= 1; x++)
                    {
                        var key = new Cell(cell.X + x, cell.Y + y);
                        if (!segments.TryGetValue(key, out var bucket))
                            segments[key] = bucket = [];
                        bucket.Add(sample);
                    }
                }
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
            if (courses[cell].Count==0)
                Add(new Vector2(cell.X,cell.Y),.5f);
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

    private void Ladder(Vector3 foot, Vector3 outward)
    {
        float yaw = Mathf.Atan2(-outward.Z, outward.X);
        var along = new Vector3(-outward.Z, 0, outward.X);
        for (int sign = -1; sign <= 1; sign += 2)
            Block(foot + sign * .143f * along + .258f * Vector3.Up + outward * .116f,
                new(.044f, .59f, .044f), "bb955f", yaw, -.42f);
        for (int rung = 1; rung <= 5; rung++)
            Block(foot + .091f * rung * Vector3.Up + outward * (.041f * rung - .012f),
                new(.052f, .037f, .301f), "d6b77d", yaw);
    }

    // Timber doorway in the rear wall, with a low earth-covered roof.
    // These parts use the same instance ranges as the surrounding bank.
    private void Dugout(Vector3 center,Vector3 along,Vector3 across,float radius,float yaw)
    {
        var foot = center+across*(radius-.19f);
        void Timber(float x,float y,float z,float w,float h,float depth,string color) =>
            Block(foot+along*x+Vector3.Up*y+across*z,new(w,h,depth),color,yaw);
        Timber(0,.15f,.055f,.48f,.37f,.09f,"181612");
        for (int i=0;i<4;i++)
            Timber(0,.022f-i*.018f,-.2f+i*.066f,.42f,.031f,.062f,"836540");
        foreach (int side in new[]{-1,1})
        {
            Timber(side*.246f,.205f,0,.066f,.436f,.16f,"795635");
            Timber(side*.246f,.23f,-.08f,.021f,.23f,.025f,"c2945a");
        }
        Timber(0,.413f,-.02f,.62f,.09f,.18f,"a17c51");
        for (int i=-4;i<=4;i++)
            Timber(i*.082f,.455f,.19f,.079f,.062f,.6f,"654c32");
        for (int i=0;i<9;i++)
            Stone(foot+along*((i%3-1)*.23f)+across*(.065f+i/3*.20f)+Vector3.Up*.505f,
                new(.34f,.134f,.32f),i%2==0 ? "7b684d" : "776143",yaw,bag:true);
        Timber(0,.413f,-.119f,.187f,.067f,.018f,"dec597");
        Timber(0,.416f,-.131f,.054f,.034f,.009f,"473826");
    }

    private void BuildBanks(Scenario site, Node3D root)
    {
        foreach (var (cell, path) in courses)
        {
            int planks = blocks.Count, bags = sacks.Count;
            bool ladder = site.Board.Ladders.Contains(cell);
            bool twoSided = ladder && site.ObjectiveTrench(cell);
            bool bunker = site.Bunkers.Contains(cell);
            bool fork = site.Board.TrenchLinks(cell).Count() > 2;
            int rear = (cell.X < site.Board.Width / 2 ? -1 : 1) *
                (path.Count == 0 || path[path.Count / 2].Tangent.Y >= 0 ? 1 : -1);
            for (int i = 0; i < path.Count; i++)
            {
                var (at, tangent, radius) = path[i];
                float yaw = Mathf.Atan2(tangent.X, tangent.Y);
                var across = new Vector3(tangent.Y, 0, -tangent.X);
                var center = Point(at.X, site.Grade(at.X, at.Y) - Scenario.TrenchDepth, at.Y);
                Block(center + Vector3.Up * Random(.011f,.023f) + across*Random(-.024f,.024f),
                    new(radius*Random(1.02f,1.17f), .034f, Random(.101f,.116f)),
                    i % 3 == 0 ? "785d43" : "624934", yaw + Random(-.049f, .049f));
                if (fork)
                    continue;
                if (bunker && i==path.Count/2)
                    Dugout(center,new Vector3(tangent.X,0,tangent.Y),across*rear,radius,yaw);
                if (ladder && i == path.Count / 2)
                {
                    Ladder(center - rear * across * (radius - .159f), -rear * across);
                    if (twoSided)
                        Ladder(center + rear * across * (radius - .159f), rear * across);
                }
                for (int side = -1; side <= 1; side += 2)
                {
                    if (bunker && side==rear && Math.Abs(i-path.Count/2)<=2)
                        continue;
                    var bank = center + side * across * (radius - .066f);
                    // The shared objectives have access on both banks.
                    bool opening = ladder && (twoSided || side != rear) && Math.Abs(i - path.Count / 2) <= 1;
                    if (!opening && i % 2 == 0)
                    {
                        // Split boards with uneven ends. Keep the original random
                        // sequence so that ladders and the next cells stay aligned.
                        float height = Random(.34f,.39f);
                        var along = new Vector3(tangent.X,0,tangent.Y);
                        for (int j=-1;j<=1;j++)
                        {
                            float wear = Mathf.Sin(at.X*17+at.Y*28+j*4);
                            var plank = bank+Vector3.Up*(.165f+.011f*wear)+along*(j*.091f);
                            blocks.Add((new Transform3D(Basis.FromEuler(new(0,yaw,-.19f*side))
                                .ScaledLocal(new(.038f,height+.023f*wear,.091f)),plank),
                                new Color("806047").SrgbToLinear()*(.83f+.21f*wear)));
                        }
                        Block(bank + Vector3.Up * .29f - side*across*.018f,
                            new(.038f,.032f,.281f),"6a513e",yaw);
                        Block(bank + Vector3.Up * .183f - side * across * .044f, new(.055f, Random(.37f,.426f), .052f),
                            "48382c", yaw, Random(-.22f,-.09f) * side);
                        var lip = bank + across * (side * .157f) + Vector3.Up * .438f;
                        lip += Vector3.Up * Random(-.023f, .016f) + across * Random(-.042f, .042f);
                        Stone(lip, new(.215f, Random(.115f, .151f), .343f),
                            i % 3 == 0 ? "a69372" : "897754", yaw + Random(-.27f, .27f),bag:true);
                        Stone(lip + across * (.131f * side) - Vector3.Up * .076f,
                            new(.212f, .138f, .361f), "766044", yaw + Random(-.13f, .13f),bag:true);
                    }
                }
            }
            if (fork && ladder)
            {
                // Place a ladder in the widest gap between branches, clear of the junction.
                var bearings = site.Board.TrenchLinks(cell).Select(n => Mathf.Atan2(n.Y - cell.Y, n.X - cell.X))
                    .Order().ToArray();
                var gaps = bearings.Zip(bearings.Skip(1).Append(bearings[0] + Mathf.Tau));
                var (a, b) = gaps.MaxBy(pair => pair.Second - pair.First);
                var outward = new Vector3(Mathf.Cos((a + b) / 2), 0, Mathf.Sin((a + b) / 2));
                var floor = Point(cell.X, site.Elevation(cell), cell.Y);
                Ladder(floor + outward * (path.Average(s => s.Radius) - .13f), outward);
            }
            int rubble = rocks.Count;
            var ground = Point(cell.X, site.Grade(cell.X, cell.Y), cell.Y);
            Stone(ground - Vector3.Up * .308f, new(1.47f, .49f, 1.43f), "65513b");
            for (int i = 0; i < 16; i++)
                Stone(ground + Point(Random(-.48f, .48f), Random(-.17f, -.102f), Random(-.48f, .48f)),
                    new(.41f, .212f, .371f), "846849", Random(0, 3));
            parts[cell] = (planks..blocks.Count, bags..sacks.Count, rubble);
        }
        var shader = GD.Load<Shader>("res://Banks.gdshader");
        var timber = new ShaderMaterial { Shader = shader };
        timber.SetShaderParameter("timber", true);
        timber.SetShaderParameter("surface_map",Workshop.Bake("Timber"));
        var linen = new ShaderMaterial { Shader = shader };
        linen.SetShaderParameter("surface_map",Workshop.Bake("Linen"));
        sackMeshes = Enum.GetValues<FigureMesh.Quality>()
            .Select(level => Workshop.WithMaterial($"Sack{(int)level}", linen)).ToArray();
        canvas = new Slot[sacks.Count];
        Batch(root,sacks,sackMeshes[0],slots:canvas,region:5);
        sackBatches = canvas.Select(s=>s.Batch).Distinct().ToArray();
        wood = new Slot[blocks.Count];
        earth = new Slot[rocks.Count];
        Batch(root, blocks, new BoxMesh { Material = timber }, slots: wood);
        var rubbleSurface = new ShaderMaterial { Shader = GD.Load<Shader>("res://Surface.gdshader") };
        rubbleSurface.SetShaderParameter("rubble",true);
        Batch(root, rocks, new SphereMesh
        {
            RadialSegments = 9, Rings = 5, Material = rubbleSurface
        }, slots: earth);
        foreach (var cell in parts.Keys)
            SetRuined(cell, false);
    }

    private void DetailBags(float span)
    {
        int level = (int)FigureMesh.Detail(span);
        if (sackLevel==level) return;
        foreach (var batch in sackBatches)
            batch.Mesh = sackMeshes[level];
        sackLevel = level;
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
        var (planks, bags, fill) = parts[cell];
        for (int i = planks.Start.Value; i < planks.End.Value; i++)
            wood[i].Set(blocks[i].Transform, !broken);
        for (int i = bags.Start.Value; i < bags.End.Value; i++)
            canvas[i].Set(sacks[i].Transform, !broken);
        for (int i = fill; i < fill + 17; i++)
            earth[i].Set(rocks[i].Transform, broken);
    }
}
