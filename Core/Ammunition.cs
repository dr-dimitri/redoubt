namespace Redoubt;

public sealed partial class Battle
{
    public const int StartingAmmunition = 24;
    public const int MaxAmmunition = 32;
    public const int BaseAmmunitionDelivery = 8;
    public const int DeliveryTicks = 30 * TicksPerSecond;
    private readonly int[] ammunition = [StartingAmmunition, StartingAmmunition];

    internal static int AmmunitionDelivery(Side side, Side?[] owners) =>
        BaseAmmunitionDelivery + owners.Count(owner=>owner==side);

    private void DeliverAmmunition()
    {
        foreach (var side in Enum.GetValues<Side>())
        {
            int i = (int)side;
            ammunition[i] = Math.Min(MaxAmmunition,ammunition[i]+AmmunitionDelivery(side,control));
        }

        RegroupFireOrders(afterDelivery:true);
    }

    private bool SpendAmmunition(Piece gun)
    {
        if (Rules.UnlimitedSupply) return true;
        int side = (int)gun.Side;
        if (ammunition[side]<gun.Stats.AmmunitionCost) return false;
        ammunition[side] -= gun.Stats.AmmunitionCost;
        return true;
    }
}

public partial record BattleView
{
    public int Ammunition { get; init; }
    public int AmmunitionDelivery => Battle.AmmunitionDelivery(Side,Control);
    public int DeliverySeconds => (Battle.DeliveryTicks-Tick%Battle.DeliveryTicks+Battle.TicksPerSecond-1)
        / Battle.TicksPerSecond;
    public bool HasAmmunition(Piece gun) => UnlimitedSupply || Ammunition>=gun.Stats.AmmunitionCost;

    // Estimate at sustained fire, without future deliveries. Include other
    // active orders sharing the reserve, counting each selected gun just once.
    public int? ReserveSeconds(IReadOnlySet<int> selection)
    {
        if (UnlimitedSupply) return null;
        double perSecond = 0;
        foreach (var gun in Own)
            if (gun.Kind.Artillery() && gun.Ready(Tick) && HasAmmunition(gun) &&
                (gun.Assignment is FireOrder || selection.Contains(gun.Id)))
                perSecond += (double)gun.Stats.AmmunitionCost*Battle.TicksPerSecond/gun.Stats.Cooldown;
        return perSecond>0 ? (int)Math.Ceiling(Ammunition/perSecond) : 0;
    }
}
