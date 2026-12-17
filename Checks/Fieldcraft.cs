using Redoubt;

internal static class Fieldcraft
{
    private static void Require(bool ok, string error)
    {
        if (!ok)
            throw new InvalidOperationException(error);
    }

    private static Battle Field() => new Scenario("Bau", "1916", "Testfeld", "Blau", "Gold",
        ".A.......................D.",
        ".A.......................D.",
        ".A.......................D.",
        "..H.....................Q..",
        "...........................",
        "...........................",
        "..........*.....*..........").Create();

    private static void Step(Battle battle, int ticks)
    {
        for (int i = 0; i < ticks; i++)
            battle.Advance();
    }

    public static void Check()
    {
        foreach (var side in Enum.GetValues<Side>())
        {
            foreach (var post in Roster.Menu.Where(k => k.Outpost()))
                Outpost(side, post);
            Pioneer(side);
        }
        Loss();
        Postures();
        Crater();
    }

    private static void Outpost(Side side, Kind kind)
    {
        var battle = Field();
        var home = battle.Map.Base(side);
        Cell At(int distance) => new(home.X + (side == Side.Blue ? distance : -distance), home.Y);
        BattleView View() => battle.Observe(side);
        if (kind==Kind.Heavy) Step(battle,80*Battle.TicksPerSecond);
        var site = At(5);
        var edge = At(8);
        Require(!View().InTerritory(edge) && battle.Stage(side, kind, site) == null, "Stellung nicht baubar");
        Step(battle, kind.Info().BuildTicks - 1);
        Require(!View().InTerritory(edge), "Baustelle erweitert Gebiet");
        battle.Advance();
        var view = View();
        Require(view.InTerritory(edge) && !view.InTerritory(At(9)), "Falscher Stellungsradius");
        Require(Roster.Menu.All(k => view.CanPlace(k, edge) == (!k.Trained() && !k.Artillery())), "Bauoption an Stellung fehlt");
        Require(!battle.Observe(side.Other()).InTerritory(edge), "Gegnerische Stellung genutzt");
        Require(battle.Build(side, Kind.Biplane, edge) != null, "Flugplatzpflicht umgangen");
        Require(battle.Build(side, Kind.Infantry, edge) != null && battle.Build(side,Kind.Barracks,edge)==null, "Kasernenpflicht an Stellung");
        int id = view.Own.Single(p => p.Kind == kind).Id;
        Require(battle.Dismantle(side, id) == null && !View().InTerritory(edge), "Gebiet nach Rückbau");
        Step(battle, Kind.Barracks.Info().BuildTicks);
        Require(View().Own.Any(p => p.Cell == edge && p.Ready(battle.Tick)), "Auftrag bei Gebietsverlust gelöscht");
    }

    private static void Pioneer(Side side)
    {
        var battle = Field();
        var home = battle.Map.Base(side);
        Cell At(int distance) => new(home.X + (side == Side.Blue ? distance : -distance), home.Y);
        BattleView View() => battle.Observe(side);
        Require(battle.Stage(side, Kind.Pioneer, At(5)) == null, "Pionier fehlt");
        var pioneer = View().Own.Single(p => p.Kind == Kind.Pioneer);
        Step(battle, pioneer.Stats.BuildTicks - 1);
        Require(!View().CanPlace(Kind.Wire, At(8)), "Unfertiger Pionier baut");
        Require(battle.SetPosture(side, [pioneer.Id], Posture.Prone) != null, "Unfertiger Trupp nimmt Befehl an");
        battle.Advance();
        Require(battle.Command(side, [pioneer.Id], At(6)) == null, "Pionier nicht beweglich");
        battle.Advance();
        Require(!View().CanPlace(Kind.Wire, At(9)), "Pionier baut beim Gehen");
        Step(battle, 3);
        var view = View();
        Require(Roster.Menu.All(k => view.CanPlace(k, At(9)) == !k.Mobile()), "Falsche Pionieroptionen");
        Require(!view.CanPlace(Kind.Nest, At(10)) && !view.InTerritory(At(9)), "Falscher Pionierradius");
        Require(battle.Build(side, Kind.Infantry, At(9)) != null, "Pionier rekrutiert Trupp");
        Require(battle.Build(side, Kind.Balloon, At(8)) == null, "Ballon am Pionier fehlt");
        Require(battle.Build(side, Kind.Nest, At(9)) == null, "Pionier kann Stellung nicht bauen");
        Require(battle.Command(side, [pioneer.Id], At(5)) == null, "Pionierrückweg");
        Step(battle, 4);
        Require(!View().CanPlace(Kind.Wire, At(9)), "Verlassener Bauplatz noch aktiv");
        Step(battle, Kind.Nest.Info().BuildTicks);
        Require(View().InTerritory(At(11)), "Stellung nach Abzug der Pioniere wirkungslos");
    }

    private static void Loss()
    {
        foreach (var kind in new[] { Kind.Pioneer, Kind.Nest })
        {
            var game = Field();
            Cell site = new(7, 3), edge = new(10, 3);
            Require(game.Stage(Side.Blue, kind, site) == null, "Aufbau vor Verlust");
            Step(game, kind.Info().BuildTicks);
            Require(game.Observe(Side.Blue).CanPlace(Kind.Wire, edge), "Baubereich fehlt");
            var force = game.Observe(Side.Gold).Own.Where(p => p.Kind.GroundTroop()).Select(p => p.Id);
            Require(game.Command(Side.Gold, force, site) == null, "Testziel unerreichbar");
            for (int i = 0; i < 250 && game.Observe(Side.Blue).Own.Any(p => p.Kind == kind); i++)
                game.Advance();
            var view = game.Observe(Side.Blue);
            Require(view.Own.All(p => p.Kind != kind) && !view.CanPlace(Kind.Wire, edge),
                "Baubereich nach Verlust noch aktiv");
        }
    }

    private static void Postures()
    {
        var battle = Field();
        var side = Side.Blue;
        var party = battle.Observe(side).Own.Where(p => p.Kind.GroundTroop()).ToArray();
        int[] ids = party.Select(p => p.Id).ToArray();
        bool All(Posture posture) => battle.Observe(side).Own.Where(p => ids.Contains(p.Id))
            .All(p => p.Preference == posture);
        Require(All(Posture.Auto), "Automatik fehlt");
        Require(battle.SetPosture(side, ids, Posture.Kneel) == null && All(Posture.Kneel), "Knien fehlt");
        Require(battle.SetPosture(side.Other(), ids, Posture.Prone) != null && All(Posture.Kneel), "Fremdbefehl");
        battle.Paused = true;
        Require(battle.SetPosture(side, ids, Posture.Auto) != null && All(Posture.Kneel), "Befehl in Pause");
        battle.Paused = false;
        Require(battle.SetPosture(side, ids, Posture.Prone) == null && All(Posture.Prone), "Liegen fehlt");
        Require(battle.SetPosture(side, ids, Posture.Auto) == null && All(Posture.Auto), "Rückkehr zur Automatik");
        var view = battle.Observe(side);
        var sniper = party.Single(p => p.Kind == Kind.Sniper);
        Require(view.Stance(sniper with { LastAttack = view.Tick }) == Posture.Prone &&
            view.Stance(sniper) == Posture.Stand, "Automatischer Haltungswechsel fehlt");
    }

    private static void Crater()
    {
        var battle = new Scenario("Trichter", "1916", "Testfeld", "Blau", "Gold",
            ".H...............Q.",
            "....AO..D..........",
            "...................",
            "...................",
            ".A...*.......*...D.",
            ".A...............D.").Create();
        Cell pit = new(5, 1);
        var side = Side.Blue;
        BattleView View() => battle.Observe(side);
        Piece Unit() => View().Own.Single(p => p.Kind == Kind.Infantry);
        var id = Unit().Id;
        Require(View().Cover(pit) && battle.Build(side, Kind.Nest, pit) != null, "Trichter überbaut");
        Require(battle.Command(side, [id], pit) == null, "Trichter nicht begehbar");
        battle.Advance();
        Require(Unit().Cell == pit && Unit().Health == Unit().Stats.Health - 10, "Trichterdeckung");
        Require(View().Stance(Unit()) == Posture.Kneel && Unit().LastAttack == battle.Tick, "Deckungshaltung");
        Require(battle.SetPosture(side, [id], Posture.Prone) == null &&
            View().Stance(Unit()) == Posture.Prone, "Manuelle Haltung im Trichter");
        Require(battle.SetPosture(side, [id], Posture.Auto) == null, "Automatik");
        var enemy = battle.Observe(side.Other()).Own.Single(p=>p.Kind==Kind.Infantry);
        battle.Order(side.Other(),[enemy.Id],OrderKind.Retreat);
        Require(battle.Command(side, [id], new(3, 1)) == null, "Ausstieg abgelehnt");
        Step(battle, 3);
        Require(Unit().Cell == new Cell(4, 1) && Unit().MoveAt == battle.Tick + 5, "Ausstiegszeit fehlt");
        Require(View().Stance(Unit()) == Posture.Prone, "Reaktion auf Treffer fehlt");
        Step(battle, 4);
        Require(Unit().Cell == new Cell(4, 1), "Ausstieg abgekürzt");
        Step(battle, 1);
        Require(Unit().Cell == new Cell(3, 1), "Einheit festgefahren");
        Step(battle, 3);
        Require(View().Stance(Unit()) == Posture.Stand, "Nach Gefecht nicht aufgestanden");
    }
}
