namespace Redoubt;

public enum Condition { Intact, Damaged, Broken, Gutted, Ruin }

public static class Buildings
{
    public const int HouseHealth = 150;
    public static Condition State(int health, int maximum) =>
        health <= 0 ? Condition.Ruin :
        health * 3 <= maximum ? Condition.Gutted :
        health * 3 <= maximum * 2 ? Condition.Broken :
        health < maximum ? Condition.Damaged : Condition.Intact;

    public static int CollapseDamage(int maximum) => maximum * 2 / 5;

    public static int Protection(int health) => State(health, HouseHealth) switch
    {
        Condition.Intact => 50,
        Condition.Damaged => 45,
        Condition.Broken => 40,
        Condition.Gutted => 30,
        _ => 20
    };

    public static int Style(Cell cell) => (cell.X * 5 + cell.Y * 11 + cell.X / 4) % 4;
    public static int InitialHealth(Cell cell) => ((cell.X * 11 + cell.Y * 7) % 9) switch
    {
        0 => HouseHealth,
        1 or 2 => 120,
        3 or 4 or 5 or 6 => 82,
        _ => 41
    };
}

public readonly record struct Wreck(Side Side, Kind Kind);
