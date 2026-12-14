using Godot;
using Redoubt;
using System;
using System.Collections.Generic;
using System.Linq;

internal sealed partial class Landscape
{
    // One sculpt per shape, shared by every map. Decode using positions,
    // since the glTF importer may reorder vertices when indexing the grid.
    private sealed class Bowl
    {
        private const int Half = 16, Width = Half*2+1;
        private readonly Vector4[] profile = new Vector4[Width*Width];

        public Bowl(int style)
        {
            using var arrays = Workshop.Get($"Bowl{style}").SurfaceGetArrays(0);
            var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var colours = arrays[(int)Mesh.ArrayType.Color].AsColorArray();
            var filled = new bool[profile.Length];
            for (int i=0; i<vertices.Length; i++)
            {
                var p = vertices[i];
                int x = Mathf.RoundToInt((p.X+1)*Half), z = Mathf.RoundToInt((p.Z+1)*Half);
                if (x<0 || z<0 || x>=Width || z>=Width || filled[z*Width+x])
                    throw new InvalidOperationException($"Ungültiges Trichterraster {style} bei {p}");
                var c = colours[i];
                profile[z*Width+x] = new(p.Y,c.R,c.G,c.B);
                filled[z*Width+x] = true;
            }
            if (filled.Contains(false) || profile[profile.Length/2].X>-.999f)
                throw new InvalidOperationException($"Unvollständige Trichterform {style}");
        }

        public Vector4 Sample(Vector3 local)
        {
            float x = (local.X+1)*Half, z = (local.Z+1)*Half;
            if (x<0 || z<0 || x>=Width-1 || z>=Width-1) return default;
            int k = (int)z*Width+(int)x;
            float u = x-(int)x, v = z-(int)z;
            return profile[k].Lerp(profile[k+1],u).Lerp(
                profile[k+Width].Lerp(profile[k+Width+1],u),v);
        }
    }

    private readonly record struct Crater(int Style, Transform3D Rim, Basis ToLocal)
    {
        public Vector4 Sample(float dx,float dz) => Bowls[Style].Sample(ToLocal*new Vector3(dx,0,dz));
    }

    private static readonly Bowl[] Bowls = [new(0),new(1),new(2)];
    private readonly Dictionary<Cell,Crater> craters = [];
    private readonly List<(string Prefix, Mesh[] Meshes, List<MultiMesh> Batches)> scenery = [];
    private int sceneryLevel;

    private void PrepareCraters()
    {
        foreach (var cell in map.Board.Cells().Where(map.Crater))
        {
            // Derive shape and orientation from location. Changes to the
            // vegetation or game mode must not move any of the rims.
            var random = new Random(cell.X*7919+cell.Y*31);
            int style = random.Next(Bowls.Length);
            float scale = .87f+.22f*random.NextSingle();
            var rotation = new Basis(Vector3.Up,random.NextSingle()*Mathf.Tau);
            var basis = rotation.ScaledLocal(new(scale,1,scale));
            var center = new Vector3(cell.X,map.Grade(cell.X,cell.Y),cell.Y);
            craters[cell] = new(style, new(basis,center),basis.Inverse());
        }
    }

    private void BuildScenery(Node3D root)
    {
        var clay = GrainMaterial("res://Rim.gdshader");
        BindHeights(clay);
        clay.SetShaderParameter("loam",Workshop.Bake("Loam"));
        clay.SetShaderParameter("soil_scan",GD.Load<Texture2D>("res://Soil.png"));
        clay.SetShaderParameter("chalk",village || map.Landmark!=null ? 1f : .57f);
        foreach (var group in craters.Values.GroupBy(c=>c.Style))
            Place(root,$"Rim{group.Key}L",clay,group.Select(c=>(c.Rim,Colors.White)).ToList(),.52f);
        if (map.Landmark is { Center: var center })
        {
            var origin = new Vector3(center.X,map.Elevation(center),center.Y);
            Place(root,"LochnagarL",clay,[(new Transform3D(Basis.Identity,origin),Colors.White)],2.5f);
        }

        var bark = new ShaderMaterial { Shader = GD.Load<Shader>("res://Bark.gdshader") };
        bark.SetShaderParameter("bark",Workshop.Bake("Bark"));
        var trees = new List<(int Style, Transform3D Transform, Color Color)>();
        foreach (var cell in map.Board.Cells().Where(c=>map.Terrain(c)=='T'))
        {
            var random = new Random(cell.X*761+cell.Y*373);
            int style = map.HasTracks && random.Next(4)!=0 ? 4 : random.Next(village ? 4 : 3);
            float width = .81f+random.NextSingle()*.29f;
            float height = .79f+random.NextSingle()*.34f;
            // The canopy stays inside one tile and below the unit badges.
            if (map.HasTracks && style!=4) { height *= .49f; width *= .55f; }
            var basis = new Basis(Vector3.Up,random.NextSingle()*Mathf.Tau)
                .ScaledLocal(new(width,height,width));
            var origin = new Vector3(cell.X,map.Elevation(cell),cell.Y);
            float tint = .75f+.41f*random.NextSingle();
            trees.Add((style,new(basis,origin),new Color(tint,tint,tint)));
        }
        foreach (var group in trees.GroupBy(t=>t.Style))
            Place(Vegetation,$"Tree{group.Key}L",bark,group.Select(t=>(t.Transform,t.Color)).ToList(),.025f);
    }

    private void Place(Node3D root,string prefix,ShaderMaterial surface,
        List<(Transform3D Transform, Color Color)> items,float margin,Slot[]? slots = null)
    {
        var meshes = Enum.GetValues<FigureMesh.Quality>()
            .Select(level=>Workshop.WithMaterial(prefix+(int)level,surface)).ToArray();
        var batches = new List<MultiMesh>();
        Batch(root,items,meshes[0],slots:slots,region:slots==null ? 8 : 5,levels:batches,margin:margin);
        scenery.Add((prefix,meshes,batches));
    }

    private void DetailScenery(float span)
    {
        int level = (int)FigureMesh.Detail(span);
        if (level==sceneryLevel) return;
        foreach (var (_,meshes,batches) in scenery)
        foreach (var batch in batches)
            batch.Mesh = meshes[level];
        foreach (var shelter in shelters.Values)
            shelter.Mesh = doorways[level];
        sceneryLevel = level;
    }
}
