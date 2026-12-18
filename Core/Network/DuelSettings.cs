namespace Redoubt;

public enum DuelMode { Headquarters, Trenches, Front }

// The offer contains only choices the host is entitled to make.
public sealed record DuelSettings(int Location,DuelMode Mode,Side Host)
{
    internal const int Length=4;
    internal const byte Version=2;
    public Scenario Map => (Mode==DuelMode.Headquarters ? Somme.Maps : Somme.TrenchMaps)[Location];

    internal byte[] Encode() => [Version,(byte)Location,(byte)Mode,(byte)Host];

    internal static DuelSettings Decode(ReadOnlySpan<byte> data)
    {
        if (data.Length!=Length || data[0]!=Version || data[1]>=Somme.Maps.Count ||
            data[1]>=Somme.TrenchMaps.Count || !Enum.IsDefined((DuelMode)data[2]) ||
            !Enum.IsDefined((Side)data[3])) throw new InvalidDataException();
        return new(data[1],(DuelMode)data[2],(Side)data[3]);
    }
}

public sealed partial class Battle
{
    internal static Battle TwoPlayers(DuelSettings settings,int seed)
    {
        var battle=new Battle(settings.Map,seed,BattleRules.Regular with { Computer=false },settings.Map.Starts);
        if (settings.Mode==DuelMode.Front) battle.front=new();
        return battle;
    }
}
