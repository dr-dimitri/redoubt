using System.Buffers.Binary;

namespace Redoubt;

public enum DuelMode { Headquarters, Trenches, Front }

public sealed record DuelSettings(int Location,DuelMode Mode,Side Host,int Seed)
{
    internal const int Length=8;
    private const byte Version=1;
    public Scenario Map => (Mode==DuelMode.Headquarters ? Somme.Maps : Somme.TrenchMaps)[Location];

    internal byte[] Encode()
    {
        byte[] data=[Version,(byte)Location,(byte)Mode,(byte)Host,0,0,0,0];
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(4),Seed);
        return data;
    }

    internal static DuelSettings Decode(ReadOnlySpan<byte> data)
    {
        if (data.Length!=Length || data[0]!=Version || data[1]>=Somme.Maps.Count ||
            data[1]>=Somme.TrenchMaps.Count || !Enum.IsDefined((DuelMode)data[2]) ||
            !Enum.IsDefined((Side)data[3])) throw new InvalidDataException();
        return new(data[1],(DuelMode)data[2],(Side)data[3],BinaryPrimitives.ReadInt32LittleEndian(data[4..]));
    }
}

public sealed partial class Battle
{
    internal static Battle TwoPlayers(DuelSettings settings)
    {
        var battle=new Battle(settings.Map,settings.Seed,BattleRules.Regular with { Computer=false },settings.Map.Starts);
        if (settings.Mode==DuelMode.Front) battle.front=new();
        return battle;
    }
}
