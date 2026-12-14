using Godot;
using Redoubt;
using System.Collections.Generic;
using Side = Redoubt.Side;

// Static structures and aircraft share one vertex-coloured mesh for each type and side.
internal sealed partial class Models
{
    // Matches the centre of the envelope in art/works.py and Field.gdshader.
    internal const float Altitude = 2.37f;
    private readonly Dictionary<(Kind?, Side, FigureMesh.Quality, int, Condition, bool), Mesh> cache = [];
    private readonly ShaderMaterial finish = FieldMaterial();
    private readonly ShaderMaterial gold = FieldMaterial(german:true);
    private readonly ShaderMaterial garrison = FieldMaterial(open:true);

    internal static ShaderMaterial FieldMaterial(bool german=false,bool open=false)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Field.gdshader") };
        material.SetShaderParameter("gold_team",german);
        material.SetShaderParameter("open_windows",open);
        material.SetShaderParameter("wood_map",Workshop.Bake("Timber"));
        material.SetShaderParameter("cloth_map",Workshop.Bake("Linen"));
        return material;
    }

    // A null kind selects an unowned village house. Variant is the facade
    // style for houses and the bit mask of connected edges for barriers.
    public Mesh Get(Kind? type, Side side, FigureMesh.Quality quality, int variant = 0,
        Condition damage = Condition.Intact, bool occupied = false)
    {
        var team = type?.Barrier() == true || type == null ? Side.Blue : side;
        var key = (type,team,quality,variant,damage,occupied);
        if (cache.TryGetValue(key, out var existing))
            return existing;
        if (type==Kind.Barracks)
            return cache[key] = Barracks(side,quality,damage);
        // A single surface per LOD. Window glass is folded away by the vertex
        // shader, keeping the opening aligned with Garrison.Window.
        int level = (int)quality;
        string asset = type switch
        {
            null => $"House{variant}L{level}_{(int)damage}",
            Kind.HQ => $"Staff{level}_{(int)damage}",
            Kind.Factory => $"Factory{level}_{(int)damage}",
            Kind.Airfield => $"Hangar{level}_{(int)damage}",
            Kind.Biplane => $"Biplane{side}{level}",
            Kind.Light or Kind.Field or Kind.Heavy or Kind.Nest =>
                damage==Condition.Ruin ? $"OutpostRuin{level}" : $"{type}{level}",
            Kind.Balloon => damage==Condition.Ruin ? $"BalloonRuin{level}" : $"Balloon{side}{level}",
            Kind.Wire or Kind.Sandbags =>
                damage==Condition.Ruin ? $"{type}Ruin{level}" : $"{type}{variant}L{level}",
            _ => throw new System.ArgumentException($"Unbekanntes Modell {type}")
        };
        return cache[key] = Workshop.WithMaterial(asset,occupied ? garrison :
            team==Side.Gold ? gold : finish);
    }
}
