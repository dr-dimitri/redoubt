using Godot;
using Redoubt;
using System.Collections.Generic;
using Side = Redoubt.Side;

internal sealed partial class Models
{
    private readonly Dictionary<Side,ShaderMaterial> cabinFinishes = [];

    private Mesh Barracks(Side side,FigureMesh.Quality quality,Condition state)
    {
        if (!cabinFinishes.TryGetValue(side,out var finish))
        {
            finish = new ShaderMaterial { Shader = GD.Load<Shader>("res://Cabin.gdshader") };
            finish.SetShaderParameter("timber",Workshop.Bake("Timber"));
            finish.SetShaderParameter("cloth_map",Workshop.Bake("Linen"));
            finish.SetShaderParameter("allied",side==Side.Blue);
            cabinFinishes.Add(side,finish);
        }
        return Workshop.WithMaterial($"Cabin{(int)quality}_{(int)state}",finish);
    }
}
