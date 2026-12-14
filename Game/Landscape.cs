using Godot;
using Redoubt;
using System;
using System.Collections.Generic;
using System.Linq;

internal sealed partial class Landscape(Scenario map)
{
    private readonly Random rng = new(map.IsVillage ? 23 : 1);
    private readonly List<(Transform3D Transform, Color Color)> blocks = [];
    private readonly List<(Transform3D Transform, Color Color)> rocks = [];
    private readonly List<(Transform3D Transform, Color Color)> grasses = [];
    private readonly List<(Transform3D Transform, Color Color)> seedHeads = [];
    private readonly List<(Transform3D Transform, Color Color)> leaves = [];
    private readonly List<(Transform3D Transform, Color Color)> branches = [];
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
        DetailBags(span);
    }

    internal void ShadeGround(Vector4 bounds)
    {
        if (bounds==shadedArea) return;
        shadedArea = bounds;
        soil.SetShaderParameter("field_area",bounds);
    }

    internal void BindHeights(ShaderMaterial material)
    {
        var data = new byte[heights.Length * sizeof(float)];
        Buffer.BlockCopy(heights, 0, data, 0, data.Length);
        using var field = Image.CreateFromData(columns + 1, rows + 1, false, Image.Format.Rf, data);
        material.SetShaderParameter("terrain", ImageTexture.CreateFromImage(field));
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
    private void BuildGround(Node3D root, ShaderMaterial soil)
    {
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
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
            root.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = soil });
        }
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

    public void Build(Node3D root)
    {
        PrepareTrenches(map);
        soil = GrainMaterial("res://Ground.gdshader");
        marks.Fill(Colors.Black);
        scorch = ImageTexture.CreateFromImage(marks);
        soil.SetShaderParameter("scorch",scorch);
        soil.SetShaderParameter("soil_scan", GD.Load<Texture2D>("res://Soil.png"));
        soil.SetShaderParameter("meadow_scan", GD.Load<Texture2D>("res://Meadow.png"));
        soil.SetShaderParameter("loam",Workshop.Bake("Loam"));
        soil.SetShaderParameter("chalk", village ? .94f : .45f);
        soil.SetShaderParameter("extent", new Vector2(map.Board.Width, map.Board.Height));
        root.AddChild(Ground);
        BuildGround(Ground,soil);

        for (int y = 0; y < map.Board.Height; y++)
        for (int x = 0; x < map.Board.Width; x++)
        {
            var cell = new Cell(x, y);
            var position = new Vector3(x, map.Elevation(cell), y);
            switch (map.Terrain(cell))
            {
                case 'T': Tree(position); break;
                case '~' or 'L': break;
                case 'O': Crater(position); break;
                case '=': Rubble(position, 3); break;
                default:
                    Rubble(position, 5);
                    Grass(position, cell);
                    break;
            }
        }
        var matte = new ShaderMaterial { Shader = GD.Load<Shader>("res://Surface.gdshader") };
        Batch(root, blocks, new BoxMesh { Material = matte });
        var stone = new ShaderMaterial { Shader = GD.Load<Shader>("res://Surface.gdshader") };
        stone.SetShaderParameter("rubble", true);
        Batch(root, rocks, new SphereMesh { RadialSegments = 7, Rings = 3, Material = stone });
        root.AddChild(Vegetation);
        Vegetation.AddChild(meadow);
        meadow.AddChild(herbs);
        // Generate the same nine blades in the same order. Only four need
        // to survive at tactical zoom. Keep all seed heads in the near set.
        Batch(meadow, grasses, Tuft(4,FarGrassEnd), false, region:6);
        Batch(herbs, grasses, Tuft(5,NearGrassEnd), false, region:6);
        Batch(herbs, seedHeads, SeedHead(), false, region:6);
        Batch(Vegetation, leaves, Foliage());
        Batch(Vegetation, branches, new CylinderMesh
        {
            RadialSegments = 9, Rings = 2, BottomRadius = .58f, TopRadius = .33f, Height = 1,
            Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Bark.gdshader") }
        });
        branches.Clear();
        blocks.Clear();
        rocks.Clear();
        grasses.Clear();
        leaves.Clear();
        seedHeads.Clear();
        BuildBanks(map, root);
    }

    private float Height(float x, float z, Cell cell, out Color surface, out Vector2 tracks)
    {
        int maxX = map.Board.Width - 1, maxZ = map.Board.Height - 1;
        float gx = Math.Clamp(x, 0, maxX), gz = Math.Clamp(z, 0, maxZ);
        float grade = map.Grade(gx, gz);
        char tile = map.Board.Contains(cell) ? map.Terrain(cell) : '.';
        float avenue = village ? z + Scenario.RoadAxis(x)*.515f - 24.25f : 2;
        float street = village ? SideRoad(x,z) : 2;
        float distance = Mathf.Min(Mathf.Abs(avenue),street);
        float road = Mathf.Max(1 - Mathf.SmoothStep(.29f,.72f,distance),tile == '=' ? .29f : 0);
        float rut = 1 - Mathf.SmoothStep(.018f,.108f,
            Mathf.Min(Mathf.Abs(Mathf.Abs(avenue)-.194f),Mathf.Abs(street-.194f)));
        float roughness = Mathf.Sin(14 * x - 5 * z) * Mathf.Cos(12 * z + 4 * x);
        float growth = Growth(x,z);
        float height = grade + (roughness * .017f + (growth-.5f) * .068f +
            Mathf.Sin(z * 8 + x * 5) * .011f) * (1-.76f*road) - .032f*rut;
        float mud = map.ValleyWeight(x, z), pool = 0;
        float spoil = 0;
        height -= Scenario.ValleyDepth * mud;
        for (int j = cell.Y - 1; j <= cell.Y + 1; j++)
        for (int i = cell.X - 1; i <= cell.X + 1; i++)
        {
            var c = new Cell(i, j);
            if (!map.Board.Contains(c))
                continue;
            char t = map.Terrain(c);
            if (t is not ('O' or '#'))
                continue;
            float dx = x - i, dz = z - j;
            float r = Mathf.Sqrt(dx * dx + dz * dz) + .057f * roughness;
            if (t=='O')
                r += (dx*dz*.43f + (dx*dx-dz*dz)*.19f) * Mathf.Sin(i*2.35f+j*3.1f);
            if (r > 1.05f)
                continue;
            float weight = 1 - Mathf.SmoothStep(.31f, .86f, r);
            mud = Math.Max(mud, weight);
            if (t == 'O')
            {
                float radius = Radius(i, j);
                float bottom = 1 - Mathf.SmoothStep(.2f, radius, r);
                float rim = 1 - Mathf.SmoothStep(0, .19f, Mathf.Abs(r - radius));
                height = Mathf.Lerp(height, map.Elevation(c), bottom);
                height += (.079f + .052f * roughness) * rim;
                spoil = Math.Max(spoil,rim);
                if ((i + j * 3) % 4 != 0)
                    pool = Math.Max(pool, 1 - Mathf.SmoothStep(.06f,.205f + .085f*Mathf.Sin(i+j),r));
            }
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
        tracks = new(Mathf.Clamp(avenue,-2,2),spoil);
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
        Mesh mesh, bool shadows = true, Slot[]? slots = null, int region = 12)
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
            root.AddChild(new MultiMeshInstance3D
            {
                Multimesh = batch,
                CastShadow = shadows ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
            });
        }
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

    private void Block(Vector3 at, Vector3 size, string color, float yaw = 0, float tilt = 0)
    {
        var basis = Basis.FromEuler(new Vector3(0, yaw, tilt)).ScaledLocal(size);
        blocks.Add((new Transform3D(basis, at), new Color(color).SrgbToLinear() * Random(.7f, 1.05f)));
    }

    private void Stone(Vector3 at, Vector3 size, string color, float yaw = 0, bool bag = false)
    {
        var basis = Basis.FromEuler(new Vector3(Random(-.11f, .11f), yaw, Random(-.13f, .13f))).ScaledLocal(size);
        (bag ? sacks : rocks).Add((new Transform3D(basis, at), new Color(color).SrgbToLinear() * Random(.68f, 1.12f)));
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

    private SurfaceTool Plants(float fadeEnd=NearGrassEnd, bool seeds=false, bool crown=false)
    {
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Meadow.gdshader") };
        material.SetShaderParameter("seeds",seeds);
        material.SetShaderParameter("fade_end",fadeEnd);
        material.SetShaderParameter("crown",crown);
        material.SetShaderParameter("scorch",scorch);
        material.SetShaderParameter("extent",new Vector2(map.Board.Width,map.Board.Height));
        tool.SetMaterial(material);
        tool.SetNormal(Vector3.Up);
        return tool;
    }

    private Mesh Tuft(int blades, float fadeEnd)
    {
        var grass = Plants(fadeEnd);
        for (int i = 0; i < blades; i++)
        {
            float angle = Random(0, Mathf.Tau);
            var side = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            var bottom = side * Random(.006f, .089f);
            var tip = bottom + side * Random(.013f, .10f) + Vector3.Up * Random(.046f, .115f);
            var width = new Vector3(-side.Z, 0, side.X) * Random(.0014f, .0043f);
            var bend = bottom.Lerp(tip, .54f) + Vector3.Up * .018f + width*Mathf.Sin(3*angle)*1.8f;
            var middle = width*.62f + side*width.Length()*.44f;
            grass.AddVertex(bottom - width);
            grass.AddVertex(bottom + width);
            grass.AddVertex(bend - middle);
            grass.AddVertex(bend - middle);
            grass.AddVertex(bottom + width);
            grass.AddVertex(bend + middle);
            grass.AddVertex(bend - middle);
            grass.AddVertex(bend + middle);
            grass.AddVertex(tip);
        }
        grass.Index();
        return grass.Commit();
    }

    private void Grass(Vector3 p, Cell cell)
    {
        int count = 9 + (int)(15*Growth(p.X,p.Z));
        for (int i = 0; i < count; i++)
        {
            float x = p.X + Random(-.5f, .5f), z = p.Z + Random(-.5f, .5f);
            Height(x, z, cell, out var ground,out _);
            float patch = ground.A;
            if (ground.R > .3f || ground.G > .49f || patch < Random(.09f,.38f))
                continue;
            float scale = Random(.59f, 1.31f) * (.46f + patch);
            float h = FloorAt(new(x, 0, z));
            var basis = Basis.FromEuler(new Vector3(0, Random(0, Mathf.Tau), 0)).ScaledLocal(Vector3.One * scale);
            var color = new Color("c6aa69").Lerp(new Color("6b733e"),patch).SrgbToLinear() * Random(.78f,1.24f);
            var transform = new Transform3D(basis,new Vector3(x,h-.014f,z));
            grasses.Add((transform,color));
            if (patch>.46f && rng.Next(7)==0)
                seedHeads.Add((transform,new Color("c0a463").SrgbToLinear()*Random(.63f,1.22f)));
        }
    }

    private Mesh SeedHead()
    {
        var stems = Plants(seeds:true);
        for (int i=0; i<3; i++)
        {
            var side = Vector3.Right.Rotated(Vector3.Up,Mathf.Tau*i/3);
            var baseAt = side*.026f;
            var stem = Vector3.Up*Random(.112f,.168f) + side*Random(.013f,.058f);
            var width = side.Cross(Vector3.Up)*.0019f;
            stems.AddVertex(baseAt-width);
            stems.AddVertex(baseAt+width);
            stems.AddVertex(baseAt+stem*1.22f);
            for (int k=0; k<7; k++)
            {
                var at = baseAt+stem*(.84f+.042f*k);
                var edge = width.Rotated(Vector3.Up,2.4f*k);
                stems.AddVertex(at-edge);
                stems.AddVertex(at+edge);
                stems.AddVertex(at+edge*2+stem*.098f);
            }
        }
        return stems.Commit();
    }

    private void Twig(Vector3 tip,Vector3 along,bool leafy)
    {
        int forks = rng.Next(2,5);
        for (int i=0; i<forks; i++)
        {
            var dir = along.Rotated(Vector3.Up,Random(-1.3f,1.3f));
            var end = tip + dir*Random(.049f,.17f) + Vector3.Up*Random(-.057f,.17f);
            Branch(tip,end,.017f,"43392e");
            Branch(end,end+dir*.06f+Vector3.Up*Random(.02f,.11f),.009f,"4e4031");
            if (!leafy) continue;
            var basis = Basis.FromEuler(new(Random(-.32f,.32f),Random(0,Mathf.Tau),Random(-.5f,.5f)))
                .ScaledLocal(Vector3.One*Random(.69f,1.39f));
            var tint = new Color(i%2==0 ? "576730" : "848239").SrgbToLinear();
            leaves.Add((new(basis,end),tint*Random(.57f,1.25f)));
        }
    }

    private Mesh Foliage()
    {
        var crown = Plants(crown:true);
        for (int i=0; i<110; i++)
        {
            var dir = Vector3.Right.Rotated(Vector3.Up,Random(0,Mathf.Tau));
            var at = dir*Random(.005f,.156f) + Vector3.Up*Random(-.093f,.106f);
            var width = dir.Cross(Vector3.Up)*Random(.009f,.026f);
            var axis = dir*Random(.023f,.066f)+Vector3.Up*Random(-.043f,.038f);
            crown.SetNormal((Vector3.Up*.076f+at+dir*.078f).Normalized());
            crown.AddVertex(at);
            crown.AddVertex(at+axis*.46f+width);
            crown.AddVertex(at+axis);
            crown.AddVertex(at);
            crown.AddVertex(at+axis);
            crown.AddVertex(at+axis*.46f-width);
        }
        return crown.Commit();
    }

    private static float Radius(int x, int z) => .539f + .086f * Mathf.Cos(x * 13.42f + z * 7.12f);

    private Vector3 Surface(Vector3 p, float lift = 0) => new(p.X, FloorAt(p) + lift, p.Z);

    private void Crater(Vector3 p)
    {
        float radius = Radius((int)p.X, (int)p.Z);
        float scatter = Random(0, Mathf.Tau);
        for (int i = 0; i < 53; i++)
        {
            float a = Random(0, Mathf.Tau);
            float r = radius + Random(-.09f, .25f);
            var at = Surface(p + Point(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r));
            float size = Random(.022f, .094f) * (1 + .38f * Mathf.Cos(a - scatter));
            Stone(at, new(1.38f * size, size * Random(.54f, 1.24f), size), i % 8 == 0 ? "978572" :
                i % 3 == 0 ? "654a36" : "41332a", -a);
            if (i % 9 == 0)
                Block(at, new(Random(.1f, .37f), .023f, Random(.017f, .045f)),
                    i % 2 == 0 ? "463729" : "88664a", a, Random(-.48f, .48f));
        }
    }

    private void Rubble(Vector3 p, int count)
    {
        for (int i = 0; i < count; i++)
        {
            float scale = Random(.016f, .064f);
            Stone(Surface(p + Point(Random(-.48f, .48f), 0, Random(-.48f, .48f)), .006f),
                new(scale, scale * .6f, scale), i % 2 == 0 ? "514239" : "998062", Random(0, 3));
        }
    }

    private void Branch(Vector3 start, Vector3 end, float diameter, string tone)
    {
        var axis = end - start;
        var basis = new Basis(new Quaternion(Vector3.Up, axis.Normalized()))
            .ScaledLocal(new(diameter, axis.Length(), diameter));
        branches.Add((new Transform3D(basis, (start + end) / 2), new Color(tone).SrgbToLinear()));
    }

    private void Tree(Vector3 p)
    {
        bool leafy = village && rng.Next(4) == 0;
        float height = Random(.57f, 1.54f);
        var middle = p + Point(Random(-.13f, .13f), height * .53f, Random(-.13f, .13f));
        var top = middle + Point(Random(-.19f, .19f), height * .47f, Random(-.19f, .19f));
        Branch(p - Vector3.Up * .07f, middle, .194f, "41352e");
        Branch(middle - Vector3.Up * .039f, top, .124f, "514239");
        for (int i = 0; i < 7; i++)
        {
            float yaw = i * 2.4f + Random(-.66f, .66f);
            var along = Point(Mathf.Cos(yaw), 0, Mathf.Sin(yaw));
            Branch(p + Vector3.Up * .15f, Surface(p + along * Random(.22f, .51f)), .073f, "46372c");
            Branch(top - Vector3.Up * .05f + along * .021f,
                top + Vector3.Up * Random(.014f, .174f) + along * .04f, .024f, "937252");
            var start = middle.Lerp(top, Random(-.45f, .87f));
            var tip = start + along * Random(.16f, .48f) + Vector3.Up * Random(.12f, .39f);
            Branch(start, tip, .068f, "44352f");
            var end = tip + along * Random(.045f, .23f) + Vector3.Up * Random(-.13f, .33f);
            Branch(tip, end, .029f, "3d342d");
            Branch(tip, tip + Point(.08f, Random(.12f, .27f), -.045f), .021f, "504237");
            Twig(end,along,leafy);
        }
    }
}
