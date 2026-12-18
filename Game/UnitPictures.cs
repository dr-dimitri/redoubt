using Godot;
using Redoubt;
using System;
using System.Linq;

// The atlas also distinguishes the Australian divisional crews at Pozières.
// The heavy battery represents British support on all five maps.
internal static class UnitPictures
{
    internal const int Tile = 128, Columns = 6, Padding = 8;
    private static readonly Kind[] Units =
        [Kind.Infantry,Kind.Sniper,Kind.Flame,Kind.Pioneer,Kind.Officer,Kind.Medic,
         Kind.Light,Kind.Field,Kind.Heavy,Kind.Nest,Kind.Biplane,Kind.Balloon];
    internal static readonly (Kind Kind, Flag Flag)[] Tiles =
    [
        ..Units.Select(k=>(k,Flag.UnionJack)),
        ..Units.Select(k=>(k,Flag.BlackWhiteRed)),
        ..Enum.GetValues<Flag>().SelectMany(f=>new[] { (Kind.Barracks,f), (Kind.Factory,f), (Kind.Airfield,f) }),
        (Kind.Wire,Flag.UnionJack), (Kind.Sandbags,Flag.UnionJack),
        ..Enum.GetValues<Flag>().Select(f=>(Kind.HQ,f)),
        (Kind.Nest,Flag.AustralianBlueEnsign),(Kind.Light,Flag.AustralianBlueEnsign),
        (Kind.Field,Flag.AustralianBlueEnsign)
    ];

    internal static Vector2I Origin(int index) => new(index%Columns*Tile,index/Columns*Tile);
    internal static Rect2 Region(Kind kind,Flag flag)
    {
        if (kind.Barrier() || flag==Flag.AustralianBlueEnsign && kind is not
            (Kind.HQ or Kind.Barracks or Kind.Factory or Kind.Airfield or Kind.Nest or Kind.Light or Kind.Field))
            flag=Flag.UnionJack;
        int index=Array.IndexOf(Tiles,(kind,flag));
        if (index<0) throw new ArgumentOutOfRangeException(nameof(kind),kind,"Einheitenbild fehlt");
        return new Rect2(Origin(index),Vector2.One*Tile).Grow(-Padding);
    }
}
