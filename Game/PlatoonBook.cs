using Godot;
using Redoubt;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

internal sealed record PlatoonPreset(string Name,ImmutableArray<Kind> Roster);

internal sealed class PlatoonBook
{
    private const string FileName="user://zugvorlagen.cfg";
    private const string Section="Züge";
    internal readonly List<PlatoonPreset> Presets =
    [
        new("Ohne Vorlage",[]),
        new("Schützenzug",[..Enumerable.Repeat(Kind.Infantry,8),Kind.Sniper,Kind.Sniper,Kind.Pioneer,Kind.Medic]),
        new("Sturmzug",[..Enumerable.Repeat(Kind.Infantry,8),Kind.Pioneer,Kind.Medic,Kind.Flame,Kind.Flame]),
        new("Pionierzug",[..Enumerable.Repeat(Kind.Infantry,7),Kind.Sniper,Kind.Pioneer,Kind.Pioneer,Kind.Pioneer,Kind.Medic])
    ];
    internal const int FirstCustom=4;
    internal Succession Mode=Succession.Suggest;

    internal void Load(string path=FileName)
    {
        using var config=new ConfigFile();
        if (config.Load(path)!=Error.Ok) return;
        var mode=(Succession)config.GetValue(Section,"Führung",0).AsInt32();
        if (Enum.IsDefined(mode)) Mode=mode;
        foreach (var key in config.GetSections().Where(k=>k.StartsWith("Vorlage ")))
        {
            string name=config.GetValue(key,"Name","").AsString().Trim();
            if (name.Length is 0 or >24 || name.Any(char.IsControl) ||
                Presets.Any(p=>p.Name.Equals(name,StringComparison.OrdinalIgnoreCase))) continue;
            var value=config.GetValue(key,"Trupps",Array.Empty<int>());
            if (value.VariantType!=Variant.Type.PackedInt32Array) continue;
            var plan=new PlatoonPlan([..value.AsInt32Array().Select(i=>(Kind)i)]);
            if (plan.Valid && !plan.Roster.IsEmpty) Presets.Add(new(name,plan.Roster));
        }
    }

    internal bool Save(string path=FileName)
    {
        using var config=new ConfigFile();
        config.SetValue(Section,"Führung",(int)Mode);
        for (int i=FirstCustom;i<Presets.Count;i++)
        {
            string key=$"Vorlage {i}";
            config.SetValue(key,"Name",Presets[i].Name);
            config.SetValue(key,"Trupps",Presets[i].Roster.Select(k=>(int)k).ToArray());
        }
        return config.Save(path)==Error.Ok;
    }
}
