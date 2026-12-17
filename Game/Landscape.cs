using Godot;
using Redoubt;
using System;
using System.Collections.Generic;
using System.Linq;

internal sealed partial class Landscape(Scenario map)
{
    private readonly Random rng = new(map.IsVillage ? 23 : 1);
    private readonly List<(Transform3D Transform, Color Color)> rocks = [];
    private readonly List<(Transform3D Transform, Color Color)> grasses = [];
    private readonly List<(Transform3D Transform, Color Color)> seedHeads = [];
    private ImageTexture? heightField;
    internal readonly Node3D Ground = new();
    internal readonly Node3D Vegetation = new();
    private readonly ImageTexture grain = Grain();
    private ShaderMaterial soil = null!;
    private Vector4 shadedArea = new(0,0,1,1);
    private readonly Node3D meadow = new();
    private readonly Node3D herbs = new();
    internal const float NearGrassEnd = 10, FarGrassEnd = 25;
    private readonly bool village = map.IsVillage;
    private const int Subdivisions = 8;
    private readonly int columns = (map.Board.Width + 12) * Subdivisions;
    private readonly int rows = (map.Board.Height + 12) * Subdivisions;
    private float[] heights = [];
    private float low, high;
    internal float VerticalRadius { get; private set; }

    // Godot distance thresholds don't track zoom on an orthographic camera.
    // The shader tapers the last few pixels before the whole batch is hidden.
    internal void Detail(float span)
    {
        meadow.Visible = span < FarGrassEnd;
        herbs.Visible = span < NearGrassEnd;
        DetailScenery(span);
    }

    internal void ShadeGround(Vector4 bounds)
    {
        if (bounds==shadedArea) return;
        shadedArea = bounds;
        soil.SetShaderParameter("field_area",bounds);
    }

    internal void BindHeights(ShaderMaterial material)
    {
        if (heightField == null)
        {
            var data = new byte[heights.Length * sizeof(float)];
            Buffer.BlockCopy(heights, 0, data, 0, data.Length);
            using var field = Image.CreateFromData(columns + 1, rows + 1, false, Image.Format.Rf, data);
            heightField = ImageTexture.CreateFromImage(field);
        }
        material.SetShaderParameter("terrain", heightField);
        material.SetShaderParameter("grid", new Vector2(Subdivisions, 6 * Subdivisions + .5f));
    }

    public float FloorAt(Vector3 point)
    {
        float x = Mathf.Clamp((point.X + 6) * Subdivisions, 0, columns - 1);
        float z = Mathf.Clamp((point.Z + 6) * Subdivisions, 0, rows - 1);
        int start = (int)z * (columns + 1) + (int)x;
        int end = start + columns + 1;
        float u = x - (int)x, v = z - (int)z;
        // Interpolate within the same triangle as the rendered ground.
        return u > v ? heights[start] * (1 - u) + heights[start + 1] * (u - v) + heights[end + 1] * v
            : heights[start] * (1 - v) + heights[end] * (v - u) + heights[end + 1] * u;
    }

    // The projected terrain is no longer a plane. Camera and construction
    // use the continuous grade. For a ground click find the front face of
    // the local relief first, including the near bank of a depression.
    internal Vector3 Intersect(Vector3 origin, Vector3 direction, bool detail)
    {
        float near = (high-origin.Y)/direction.Y, far = (low-origin.Y)/direction.Y;
        if (detail)
        {
            const float stride = .5f/Subdivisions;
            while (near+stride < far && origin.Y+direction.Y*(near+stride) >
                FloorAt(origin+direction*(near+stride)))
                near += stride;
            far = Math.Min(near+stride,far);
        }
        for (int i=0; i<17; i++)
        {
            float t = (near+far)*.5f;
            var p = origin+direction*t;
            if (p.Y > (detail ? FloorAt(p) : map.Grade(p.X,p.Z)))
                near = t;
            else
                far = t;
        }
        return origin+direction*((near+far)*.5f);
    }

    private float Random(float min, float max) => rng.NextSingle() * (max - min) + min;
    private static Vector3 Point(float x, float y, float z) => new(x, y, z);

    // Keep one height field for gameplay and rendering. Meshes share the
    // samples at their edges, including normals from the neighbouring tile.
    // Godot can then cull each patch before shading its triangles.
    private List<ArrayMesh> BuildGround(Node3D root, ShaderMaterial soil)
    {
        // Keep the managed mesh wrappers alive until both views own each
        // tile. Looking them up on the nodes can race Godot's GC handles.
        var tiles = new List<ArrayMesh>();
        int stride = columns+1;
        heights = new float[stride*(rows+1)];
        var surfaces = new Color[heights.Length];
        var tracks = new Vector2[heights.Length];
        for (int j = 0; j <= rows; j++)
        for (int i = 0; i <= columns; i++)
        {
            float x = i / (float)Subdivisions - 6;
            float z = j / (float)Subdivisions - 6;
            var cell = new Cell(Mathf.RoundToInt(x), Mathf.RoundToInt(z));
            int index = j*stride+i;
            heights[index] = Height(x,z,cell,out surfaces[index],out tracks[index]);
        }
        low = heights.Min()-.1f;
        high = heights.Max()+.1f;
        float centre = map.Grade((map.Board.Width-1)*.5f,(map.Board.Height-1)*.5f);
        VerticalRadius = Math.Max(high-centre,centre-low);
        const int span = 12*Subdivisions;
        for (int z=0; z<rows; z+=span)
        for (int x=0; x<columns; x+=span)
        {
            int width = Math.Min(span,columns-x), height = Math.Min(span,rows-z);
            int count = (width+1)*(height+1);
            var vertices = new Vector3[count];
            var normals = new Vector3[count];
            var groundZ = new float[count];
            var colors = new Color[count];
            var uv = new Vector2[count];
            var faces = new int[width*height*6];
            int index = 0;
            for (int j=0; j<=height; j++)
            for (int i=0; i<=width; i++)
            {
                int u = x+i, v = z+j;
                int sample = v*stride+u, k = j*(width+1)+i;
                vertices[k] = new(u/(float)Subdivisions-6,heights[sample],v/(float)Subdivisions-6);
                groundZ[k] = vertices[k].Z;
                colors[k] = surfaces[sample];
                uv[k] = tracks[sample];
                float dx = u==0 || u==columns ? 0 : heights[sample-1]-heights[sample+1];
                float dz = v==0 || v==rows ? 0 : heights[sample-stride]-heights[sample+stride];
                normals[k] = new Vector3(dx,2f/Subdivisions,dz).Normalized();
                if (i==0 || j==0) continue;
                // Same diagonal as FloorAt() for the troops and their rings.
                int top = k-width-1;
                faces[index++] = top-1;
                faces[index++] = top;
                faces[index++] = k;
                faces[index++] = top-1;
                faces[index++] = k;
                faces[index++] = k-1;
            }
            using var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = vertices;
            arrays[(int)Mesh.ArrayType.Normal] = normals;
            arrays[(int)Mesh.ArrayType.Color] = colors;
            arrays[(int)Mesh.ArrayType.TexUV] = uv;
            arrays[(int)Mesh.ArrayType.Index] = faces;
            var mesh = new ArrayMesh();
            arrays[(int)Mesh.ArrayType.Custom0] = groundZ;
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays,flags:ScalarAttribute);
            root.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = soil });
            tiles.Add(mesh);
        }
        return tiles;
    }

    // Keep this repeating field independent of the scenery and simulation.
    private static ImageTexture Grain()
    {
        const int side = 512;
        var noise = new byte[side*side];
        new Random(1916).NextBytes(noise);
        using var field = Image.CreateFromData(side,side,false,Image.Format.R8,noise);
        return ImageTexture.CreateFromImage(field);
    }

    internal ShaderMaterial GrainMaterial(string shader)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>(shader) };
        material.SetShaderParameter("grain_grid",grain);
        return material;
    }

    public void Build(Node3D root, Camera3D camera)
    {
        PrepareTrenches();
        PrepareCraters();
        soil = GrainMaterial("res://Ground.gdshader");
        marks.Fill(Colors.Black);
        scorch = ImageTexture.CreateFromImage(marks);
        soil.SetShaderParameter("scorch",scorch);
        soil.SetShaderParameter("soil_scan", GD.Load<Texture2D>("res://Soil.png"));
        soil.SetShaderParameter("meadow_scan", GD.Load<Texture2D>("res://Meadow.png"));
        soil.SetShaderParameter("loam",Workshop.Bake("Loam"));
        soil.SetShaderParameter("sward",Workshop.Bake("Sward"));
        soil.SetShaderParameter("chalk", village || map.Landmark!=null ? .94f : .45f);
        soil.SetShaderParameter("extent", new Vector2(map.Board.Width, map.Board.Height));
        root.AddChild(Ground);
        var tiles = BuildGround(Ground,soil);
        BuildRelief(camera,tiles);

        for (int y = 0; y < map.Board.Height; y++)
        for (int x = 0; x < map.Board.Width; x++)
        {
            var cell = new Cell(x, y);
            if (map.Landmark?.Contains(cell)==true) continue;
            var position = new Vector3(x, map.Elevation(cell), y);
            switch (map.Terrain(cell))
            {
                case 'T' or 'O' or '~' or 'L': break;
                case '=' or 'p' or 'r': Rubble(position, 3); break;
                default:
                    Rubble(position, 5);
                    Grass(position, cell);
                    break;
            }
        }
        var stone = new ShaderMaterial { Shader = GD.Load<Shader>("res://Surface.gdshader") };
        stone.SetShaderParameter("rubble", true);
        Batch(root, rocks, Workshop.WithMaterial("Flint",stone));
        root.AddChild(Vegetation);
        Vegetation.AddChild(meadow);
        meadow.AddChild(herbs);
        Batch(meadow, grasses, Plants("Turf",FarGrassEnd), false, region:6);
        Batch(herbs, grasses, Plants("Blades",NearGrassEnd), false, region:6);
        Batch(herbs, seedHeads, Plants("Ears",NearGrassEnd), false, region:6);
        BuildScenery(root);
        rocks.Clear();
        grasses.Clear();
        seedHeads.Clear();
        BuildBanks(root);
    }

    private float Height(float x, float z, Cell cell, out Color surface, out Vector2 tracks)
    {
        int maxX = map.Board.Width - 1, maxZ = map.Board.Height - 1;
        float gx = Math.Clamp(x, 0, maxX), gz = Math.Clamp(z, 0, maxZ);
        float grade = map.Grade(gx, gz);
        char tile = map.Board.Contains(cell) ? map.Terrain(cell) : '.';
        float avenue = map.HasTracks ? TrackDistance(x,z,cell) : village ? z + Scenario.RoadAxis(x)*.515f - 24.25f : 2;
        float street = village && !map.HasTracks ? SideRoad(x,z) : 2;
        float distance = Mathf.Min(Mathf.Abs(avenue),street);
        float road = Mathf.Max(1 - Mathf.SmoothStep(.29f,.72f,distance),tile == '=' ? .29f : 0);
        float rut = 1 - Mathf.SmoothStep(.018f,.108f,
            Mathf.Min(Mathf.Abs(Mathf.Abs(avenue)-.194f),Mathf.Abs(street-.194f)));
        float roughness = Mathf.Sin(14 * x - 5 * z) * Mathf.Cos(12 * z + 4 * x);
        float growth = Growth(x,z);
        if (map.HasTracks && village)
            growth = Mathf.Lerp(growth,1,.46f*Mathf.SmoothStep(43,51,x)*(1-road));
        float height = grade + (roughness * .017f + (growth-.5f) * .068f +
            Mathf.Sin(z * 8 + x * 5) * .011f) * (1-.76f*road) - .032f*rut;
        float mud = map.ValleyWeight(x, z), pool = 0;
        float spoil = 0;
        height -= Scenario.ValleyDepth * mud;
        if (map.Landmark is { } crater)
        {
            float radius = crater.Radius(x,z)+.09f*roughness+.16f*(growth-.5f);
            float bare = 1-Mathf.SmoothStep(5.05f,5.88f,radius);
            growth *= 1-bare;
            mud = Math.Max(mud,bare);
            spoil = 1.24f*(1-Mathf.SmoothStep(.49f,1.52f,Math.Abs(radius-4.32f)));
        }
        for (int j = cell.Y - 1; j <= cell.Y + 1; j++)
        for (int i = cell.X - 1; i <= cell.X + 1; i++)
        {
            var c = new Cell(i, j);
            if (!map.Board.Contains(c))
                continue;
            char t = map.Terrain(c);
            if (t is not ('O' or '#' or 'r')) continue;
            float dx = x - i, dz = z - j;
            if (t is '#' or 'r')
            {
                float r = Mathf.Sqrt(dx*dx+dz*dz) + .057f*roughness;
                mud = Math.Max(mud,1-Mathf.SmoothStep(.31f,.86f,r));
                continue;
            }
            var stamp = craters[c].Sample(dx,dz);
            height = Mathf.Lerp(height,map.Elevation(c),Math.Max(-stamp.X,0)) +
                Scenario.CraterDepth*Math.Max(stamp.X,0);
            mud = Math.Max(mud,stamp.Y);
            spoil = Math.Max(spoil,stamp.Z);
            if ((i + j*3)%4!=0) pool = Math.Max(pool,stamp.W);
        }
        if (segments.TryGetValue(cell, out var samples))
        {
            float edge = float.MaxValue;
            var point = new Vector2(x, z);
            foreach (var sample in samples)
                edge = Math.Min(edge, point.DistanceTo(sample.At) - sample.Radius);
            float rim = edge + .024f * roughness;
            mud = Math.Max(mud, 1 - Mathf.SmoothStep(.07f, .52f, rim));
            float lip = .104f * (1 - Mathf.SmoothStep(.01f, .23f, Mathf.Abs(rim - .093f)));
            spoil = Math.Max(spoil,1 - Mathf.SmoothStep(.085f,.49f,Mathf.Abs(rim-.143f)));
            float cut = 1 - Mathf.SmoothStep(-.116f, .095f, rim);
            height = Mathf.Lerp(height + lip, grade - Scenario.TrenchDepth, cut);
        }
        // Keep the centre of every playable tile on the simulation surface.
        // Level the foundations without moving the street or the neighbours.
        if (map.Board.Contains(cell))
        {
            float offset = Math.Max(Math.Abs(x-cell.X),Math.Abs(z-cell.Y));
            bool foundation = tile is '#' or 'H' or 'Q';
            float blend = foundation ? Mathf.SmoothStep(.35f,.5f,offset) : Mathf.SmoothStep(0,.27f,offset);
            if (blend<1) height = Mathf.Lerp(map.Elevation(cell),height,blend);
        }
        surface = new Color(road, mud, pool, growth);
        tracks = new(distance,spoil);
        return height;
    }

    private readonly record struct Slot(MultiMesh Batch, int Index)
    {
        public void Set(Transform3D transform, bool visible)
        {
            if (!visible)
                transform = new(Basis.Identity.Scaled(Vector3.One * .001f), transform.Origin - Vector3.Up * 2);
            Batch.SetInstanceTransform(Index, transform);
        }
    }

    // Godot culls a MultiMesh as a whole. Group nearby props so a close
    // view doesn't submit grass, rubble and trench walls across the map.
    private static void Batch(Node3D root, List<(Transform3D Transform, Color Color)> instances,
        Mesh mesh, bool shadows = true, Slot[]? slots = null, int region = 12,
        List<MultiMesh>? levels = null, float margin = 0)
    {
        var groups = Enumerable.Range(0, instances.Count).GroupBy(i =>
        {
            var p = instances[i].Transform.Origin;
            return ((int)p.X / region, (int)p.Z / region);
        });
        foreach (var group in groups)
        {
            var batch = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseColors = true,
                Mesh = mesh,
                InstanceCount = group.Count()
            };
            int index = 0;
            foreach (int i in group)
            {
                batch.SetInstanceTransform(index, instances[i].Transform);
                batch.SetInstanceColor(index, instances[i].Color);
                if (slots != null)
                    slots[i] = new(batch, index);
                index++;
            }
            levels?.Add(batch);
            root.AddChild(new MultiMeshInstance3D
            {
                Multimesh = batch, ExtraCullMargin = margin,
                CastShadow = shadows ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
            });
        }
    }

    // Follow the same cells that carry the reduced walking time, including
    // diagonal junctions. The older village keeps its continuous road axis.
    private static readonly Cell[] TrackDirections=[new(1,0),new(0,1),new(1,1),new(1,-1)];

    private float TrackDistance(float x,float z,Cell nearest)
    {
        float distance = 2;
        var point = new Vector2(x,z);
        for (int j=nearest.Y-1;j<=nearest.Y+1;j++)
        for (int i=nearest.X-1;i<=nearest.X+1;i++)
        {
            var c = new Cell(i,j);
            if (!map.Board.Contains(c) || map.Terrain(c)!='p') continue;
            var at = new Vector2(i,j);
            distance = Math.Min(distance,at.DistanceTo(point));
            foreach (var offset in TrackDirections)
            {
                var d=new Cell(i+offset.X,j+offset.Y);
                if (map.Board.Contains(d) && map.Terrain(d)=='p')
                    distance = Math.Min(distance,Geometry2D.GetClosestPointToSegment(point,at,new(d.X,d.Y)).DistanceTo(point));
            }
        }
        return distance;
    }

    private static float SideRoad(float x, float z)
    {
        float distance = 2;
        if (z > 3.65f && z < 13.15f)
            distance = Mathf.Min(distance, Mathf.Abs(x - 37));
        if (z > 9.7f)
            distance = Mathf.Min(distance, Mathf.Abs(x - 45));
        return distance;
    }

    private (Transform3D Transform, Color Color) Scatter(Vector3 at, Vector3 size, string color, float yaw)
    {
        var basis = Basis.FromEuler(new Vector3(Random(-.11f, .11f), yaw, Random(-.13f, .13f))).ScaledLocal(size);
        return (new Transform3D(basis, at), new Color(color).SrgbToLinear() * Random(.68f, 1.12f));
    }

    // Broad swathes of dry grass, bare patches and pockets of greener growth.
    // The same weights drive the surface material and placement of real blades.
    private float Growth(float x, float z)
    {
        float u = x + .93f*Mathf.Sin(z*.71f + x*.45f);
        float v = z + .59f*Mathf.Cos(x*1.67f - z*.37f);
        return Mathf.Clamp((village ? .42f : .53f) +
            .21f*Mathf.Cos(u*.77f + v*.59f) + .13f*Mathf.Sin(v*1.87f - u*.55f) +
            .14f*Mathf.Cos(u*3.4f + v*1.8f)*Mathf.Sin(v*4.7f - u*2.4f),0,1);
    }

    private Mesh Plants(string name, float fadeEnd)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Meadow.gdshader") };
        material.SetShaderParameter("seeds",name=="Ears");
        material.SetShaderParameter("fade_end",fadeEnd);
        material.SetShaderParameter("scorch",scorch);
        material.SetShaderParameter("extent",new Vector2(map.Board.Width,map.Board.Height));
        return Workshop.WithMaterial(name,material);
    }

    private void Grass(Vector3 p, Cell cell)
    {
        int count = 12 + (int)(21*Growth(p.X,p.Z));
        for (int i = 0; i < count; i++)
        {
            float x = p.X + Random(-.5f, .5f), z = p.Z + Random(-.5f, .5f);
            Height(x, z, cell, out var ground,out _);
            float patch = ground.A;
            if (ground.R > .3f || ground.G > .49f || patch < Random(.09f,.38f))
                continue;
            // All three Blender meshes use the same centimetres as the figures.
            // Keep the entire footprint off steep banks and sink the roots slightly.
            var foot = new Vector3(x,0,z);
            float h = FloorAt(foot);
            float drop = 0;
            for (int j=-1;j<=1;j++)
            for (int k=-1;k<=1;k++)
                drop = Math.Max(drop,Math.Abs(h-FloorAt(new(x+j*.04f,0,z+k*.04f))));
            if (drop>.025f) continue;
            float size = Random(.65f,1) * (.58f+.42f*patch);
            float height = Math.Min(size, 1-(drop-.003f)/(19*Troops.Centimetre));
            float width = Random(.78f,1.04f);
            var basis = new Basis(Vector3.Up,Random(0,Mathf.Tau))
                .ScaledLocal(new Vector3(width,height,width)*Troops.Centimetre);
            var color = new Color("c6aa69").Lerp(new Color("657633"),patch).SrgbToLinear()*Random(.77f,1.28f);
            var transform = new Transform3D(basis,new Vector3(x,h-.003f,z));
            grasses.Add((transform,color));
            if (patch>.46f && rng.Next(6)==0)
                seedHeads.Add((transform,new Color("c0a463").SrgbToLinear()*Random(.63f,1.22f)));
        }
    }

    private Vector3 Surface(Vector3 p, float lift = 0) => new(p.X, FloorAt(p) + lift, p.Z);

    private void Rubble(Vector3 p, int count)
    {
        for (int i = 0; i < count; i++)
        {
            float scale = Random(.013f, .047f);
            rocks.Add(Scatter(Surface(p + Point(Random(-.48f, .48f), 0, Random(-.48f, .48f))),
                new(scale, scale * .68f, scale), i % 2 == 0 ? "75644c" : "ab9475", Random(0, 3)));
        }
    }
}
