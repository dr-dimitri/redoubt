using Redoubt;

internal static class Balloons
{
    private static readonly Cell Mooring = new(7, 2), EnemySite = new(10, 2);

    private static Battle Course(bool mirror = false)
    {
        string[] field = [
            "......................",
            "......................",
            "..H............Q......",
            "......................",
            "......................",
            "......................",
            ".....*.....*..........",
            ".A...............D....",
            ".A...............D....",
            ".A...............D...."
        ];
        if (mirror)
            field = field.Select(row => new string(row.Select(c => c switch
                { 'A' => 'D', 'D' => 'A', 'H' => 'Q', 'Q' => 'H', _ => c }).ToArray())).ToArray();
        return new Scenario("Ballon", "1916", "Testfeld", "Blau", "Gold", field).Create();
    }

    private static void Require(bool ok, string error)
    {
        if (!ok)
            throw new InvalidOperationException(error);
    }

    private static void Step(Battle game, int ticks)
    {
        for (int i = 0; i < ticks; i++)
            game.Advance();
    }

    public static void Check()
    {
        foreach (var side in Enum.GetValues<Side>())
        {
            Visibility(side);
            foreach (var kind in Roster.Menu.Where(k => k.Info().Power > 0))
                Combat(side, kind);
        }
        AreaDamage();
        MixedOrders();
    }

    private static void Visibility(Side owner)
    {
        var battle = Course(owner == Side.Gold);
        BattleView View() => battle.Observe(owner);
        Cell edge = new(Mooring.X + Kind.Balloon.Info().Sight, Mooring.Y);
        Require(!View().Visible(edge) && battle.Build(owner, Kind.Balloon, Mooring) == null, "Bau des Ballons");
        Step(battle, Kind.Balloon.Info().BuildTicks - 1);
        Require(!View().Visible(edge) && !View().Contacts.Any(p => p.Kind.GroundTroop()), "Vorzeitige Sicht");
        battle.Advance();
        var seen = View();
        Require(seen.Visible(edge) && !seen.Visible(new(edge.X + 1, edge.Y)) &&
            seen.Contacts.Any(p => p.Kind.GroundTroop()), "Falscher Sichtbereich");
        Require(!seen.InTerritory(new(8, 2)) && seen.Income == Battle.BaseIncome, "Ballon erweitert Bau oder Nachschub");
        var balloon = seen.Own.Single(p => p.Kind == Kind.Balloon);
        Require(battle.Command(owner, [balloon.Id], EnemySite) != null && !balloon.Kind.Mobile(), "Ballon ist mobil");
        Require(battle.Dismantle(owner, balloon.Id) == null && !View().Visible(edge), "Ballonsicht nach Rückbau");
        Require(seen.Visible(edge) && !View().Contacts.Any(p => p.Kind.GroundTroop()), "Falsche Sicht im Zustand");
    }

    private static void Combat(Side owner, Kind kind)
    {
        var game = Course(owner == Side.Gold);
        var opponent = owner.Other();
        Require(game.Build(owner, Kind.Balloon, Mooring) == null, "Startplatz");
        Step(game, Kind.Balloon.Info().BuildTicks);
        if (kind == Kind.Biplane)
        {
            Require(game.Build(opponent, Kind.Airfield, EnemySite) == null, "Flugplatz fehlt");
            Step(game, Kind.Airfield.Info().BuildTicks);
        }
        if (kind==Kind.Heavy) Step(game,58*Battle.TicksPerSecond);
        Require(game.Stage(opponent, kind, EnemySite) == null, $"Angreifer {kind} fehlt");
        Step(game, kind.Info().BuildTicks);
        bool eligible = kind is Kind.Infantry or Kind.Nest or Kind.Biplane;
        var actor = game.Observe(opponent).Own.Single(p => p.Kind == kind && p.ReadyAt > 0);
        bool accepted = game.Command(opponent, [actor.Id], Mooring) == null;
        Require(accepted == eligible, $"Falscher Zielbefehl für {kind}");
        bool lost = false;
        for (int t = 0; t < 80; t++)
        {
            game.Advance();
            var view = game.Observe(owner);
            var balloon = view.Own.SingleOrDefault(p => p.Kind == Kind.Balloon);
            if (balloon == null)
            {
                Require(view.Impacts.Any(i => i.Destroyed && i.Airborne && i.Victim == Kind.Balloon),
                    "Kein Absturz");
                Require(!view.Visible(new(18, 2)), "Sicht nach Absturz");
                lost = true;
                break;
            }
            if (!eligible)
                Require(balloon.Health == balloon.Stats.Health, $"Unzulässiger Schaden durch {kind}");
        }
        Require(lost == eligible, $"Falsches Ergebnis für {kind} gegen {owner}");
    }

    private static void AreaDamage()
    {
        var game = Course();
        Require(game.Build(Side.Blue, Kind.Balloon, Mooring) == null &&
            game.Stage(Side.Blue, Kind.Wire, new(6, 2)) == null &&
            game.Stage(Side.Gold, Kind.Field, EnemySite) == null, "Flächenschaden");
        Step(game,Kind.Field.Info().BuildTicks);
        var gun = game.Observe(Side.Gold).Own.Single(p=>p.Kind==Kind.Field);
        game.Command(Side.Gold,[gun.Id],new(6,2));
        Step(game,1+Battle.WarningTicks);
        var view = game.Observe(Side.Blue);
        Require(view.Own.Single(p => p.Kind == Kind.Wire).Health < Kind.Wire.Info().Health &&
            view.Own.Single(p => p.Kind == Kind.Balloon).Health == Kind.Balloon.Info().Health,
            "Bodentreffer beschädigt Ballon");
    }

    private static void MixedOrders()
    {
        var game = Course();
        Require(game.Build(Side.Blue, Kind.Balloon, Mooring) == null &&
            game.Stage(Side.Gold, Kind.Sniper, EnemySite) == null, "Gemischter Auftrag");
        Step(game, 33);
        var units = game.Observe(Side.Gold).Own;
        int infantry = units.First(p => p.Kind == Kind.Infantry).Id;
        int sniper = units.First(p => p.Kind == Kind.Sniper).Id;
        var old = new Cell(12, 6);
        Require(game.Command(Side.Gold, [sniper], old) == null &&
            game.Command(Side.Gold, [infantry, sniper], Mooring) == null, "Gemischte Gruppe");
        var after = game.Observe(Side.Gold);
        Require(after.Own.Single(p => p.Id == infantry).Target == Mooring &&
            after.Own.Single(p => p.Id == sniper).Target == old, "Alten Befehl überschrieben");
    }
}
