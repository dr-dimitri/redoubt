namespace Redoubt;

public readonly record struct CaptureState(Side? Claimant, int Ticks, bool Contested);

public sealed partial class Battle
{
    public const int CaptureTicks = 10 * TicksPerSecond;
    public const int VictoryScore = 300;
    public const string ProtectedHeadquarters = "In der Grabenherrschaft sind Hauptquartiere geschützt";
    private readonly CaptureState[] captures;
    private readonly int[][] points;

    private void UpdateControl()
    {
        for (int i = 0; i < control.Length; i++)
        {
            var zone = Map.Zones[i];
            bool blue = false, gold = false;
            foreach (var unit in pieces.Values)
            {
                if (!unit.Kind.Captures() || !unit.Ready(Tick) || unit.Underground(Tick) ||
                    !zone.Contains(unit.Cell))
                    continue;
                if (unit.Side == Side.Blue) blue = true;
                else gold = true;
            }
            Side? alone = blue == gold ? null : blue ? Side.Blue : Side.Gold;
            if (!Map.TrenchVictory)
            {
                control[i] = alone;
                continue;
            }

            // A challenge needs ten uninterrupted seconds. The owner keeps
            // income and points until a takeover is actually completed.
            if (alone == null || alone == control[i] || Tick == 0)
                captures[i] = new(null, 0, blue && gold);
            else
            {
                int ticks = captures[i].Claimant == alone ? captures[i].Ticks + 1 : 1;
                if (ticks >= CaptureTicks)
                {
                    control[i] = alone;
                    captures[i] = default;
                }
                else
                    captures[i] = new(alone, ticks, false);
            }
        }

        if (front!=null && Tick>0)
        {
            front=front.Step(control[front.Active]);
            winner=front.Winner;
            Finished=winner!=null;
            return;
        }
        if (!Map.TrenchVictory || !Rules.Score || Tick == 0 || Tick % TicksPerSecond != 0)
            return;
        // Award both sides on the same tick before deciding the outcome.
        for (int i=0; i<control.Length; i++)
            if (control[i] is Side owner)
                points[(int)owner][i]++;
        int blueScore = points[(int)Side.Blue].Sum(), goldScore = points[(int)Side.Gold].Sum();
        if (Math.Max(blueScore,goldScore) >= VictoryScore)
        {
            Finished = true;
            winner = blueScore == goldScore ? null : blueScore > goldScore ? Side.Blue : Side.Gold;
        }
    }
}
