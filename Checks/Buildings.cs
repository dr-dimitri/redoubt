using Redoubt;

internal static class BuildingRules
{
    private static void Require(bool ok, string error)
    {
        if (!ok)
            throw new InvalidOperationException(error);
    }

    private static void Advance(Battle game, int steps)
    {
        for (int i = 0; i < steps; i++)
            game.Advance();
    }

    private static Scenario Course(bool trench = false) => new("Dorf", "1916", "Testfeld", "Blau", "Gold",
        ".A......................D.",
        ".A......................D.",
        ".............#............",
        trench ? "..H........L##.........Q.." : "..H.........##.........Q..",
        "..........................",
        "..........................",
        "........*.......*.........",
        ".A......................D.");

    internal static void Check()
    {
        NearImpact();
        ClearSite();
        var open = Somme.Beaumont.Create().Observe(Side.Blue);
        var village = Somme.Pozieres.Create().Observe(Side.Blue);
        Require(open.Houses.Count == 0 && village.Houses.Keys.ToHashSet().SetEquals(
            Somme.Pozieres.Board.Cells().Where(c => Somme.Pozieres.Terrain(c) == '#')),
            "Gebäude und Kartenausschnitt passen nicht zusammen");
        Require(village.Houses.Values.All(hp => hp is > 0 and <= Buildings.HouseHealth) &&
            village.Houses.Values.Distinct().Count() == 4, "Anfangsschäden fehlen");
        foreach (var side in Enum.GetValues<Side>())
        {
            foreach (var kind in new[] { Kind.Light, Kind.Field, Kind.Heavy })
                Houses(side, kind);
            foreach (var kind in Roster.Menu.Where(k => k.Info().Power > 0 && !k.Artillery()))
                Orders(side, kind);
            Rebuild(side);
            Objective(side);
        }
    }

    private static void Houses(Side side, Kind kind)
    {
        var map = Course();
        var game = map.Aligned();
        if (kind==Kind.Heavy) Advance(game,58*Battle.TicksPerSecond);
        BattleView View() => game.Observe(side);
        var before = View();
        int column = kind==Kind.Heavy ? 1 : 7;
        var site = new Cell(side==Side.Blue ? column : 25-column,3);
        if (kind==Kind.Heavy)
            game.Add(side,Kind.Balloon,new(side==Side.Blue ? 6 : 19,4),0);
        var target = side == Side.Blue ? new Cell(12,3) : new Cell(13,3);
        var neighbour = new Cell(side == Side.Blue ? 13 : 12,3);
        Require(game.Stage(side,kind,site) == null, "Stellung fehlt");
        Advance(game,kind.Info().BuildTicks + 25);
        var post = View().Own.Single(p => p.Kind == kind);
        Require(View().Houses[target] == before.Houses[target] && View().Houses[neighbour] == before.Houses[neighbour],
            "Automatischer Angriff auf Dorfhaus");
        Require(game.Command(side,[post.Id],target) == null, "Auftrag auf Haus abgewiesen");
        game.Paused = true;
        game.Advance();
        Require(View().Houses[target] == before.Houses[target], "Schaden in Pause");
        game.Paused = false;
        Advance(game,1+Battle.WarningTicks);
        var hit = View();
        Require(hit.Houses[target] < before.Houses[target] && hit.Houses[neighbour] < before.Houses[neighbour],
            "Direkt- oder Nachbarschaden fehlt");
        Require(hit.Impacts.Any(i => i.At == target && i.Kind == kind), "Einschlag fehlt");
        for (int i = 0; i < 140 && View().Houses[target] > 0; i++)
            game.Advance();
        var after = View();
        Require(after.Houses[target] == 0 && after.Own.Single(p=>p.Id==post.Id).Target==target &&
            game.Command(side,[post.Id],null)==null, "Dauerfeuer auf Ruine");
        Require(after.Houses[target] == game.Observe(side.Other()).Houses[target] &&
            after.Board.Open(target) && after.Board.Route(site,target) != null && after.Cover(target) &&
            !hit.Board.Open(target) && map.Board.Route(site,target) == null, "Falscher Weg durch das Dorf");
        Require(map.Create().Observe(side).Houses[target] == before.Houses[target] && hit.Houses[neighbour] > 0,
            "Schaden zwischen Partien oder Ansichten geteilt");
    }

    private static void Orders(Side side, Kind kind)
    {
        var game = Course().Create();
        BattleView View() => game.Observe(side);
        bool blue = side == Side.Blue;
        var site = new Cell(blue ? 7 : 18,3);
        var target = new Cell(blue ? 12 : 13,3);
        var neighbour = new Cell(blue ? 13 : 12,3);
        int start = View().Houses[target], adjacent = View().Houses[neighbour];
        void Build(Kind type, Cell cell)
        {
            Require(game.Stage(side,type,cell) == null, $"Bau {type} bei {cell}");
            Advance(game,type.Info().BuildTicks);
        }
        if (kind == Kind.Biplane)
            Build(Kind.Airfield, site);
        if (kind == Kind.Nest)
        {
            Build(Kind.Nest,site);
            var fixedPost = View().Own.Single(p => p.Kind == Kind.Nest);
            Require(game.Command(side,[fixedPost.Id],target) != null, "Reichweite ignoriert");
            site = new(blue ? 8 : 17,3);
        }
        Build(kind,site);
        var attacker = View().Own.Last(p => p.Kind == kind);
        Require(game.Command(side,[attacker.Id],target) == null, $"Hausziel abgewiesen {kind}");
        for (int i = 0; i < 185 && View().Houses[target] > 0; i++)
        {
            game.Advance();
            var actor = View().Own.Single(p => p.Id == attacker.Id);
            if (View().Houses[target] < start && actor.Firing(View().Tick))
                Require(actor.Cell.Within(target,attacker.Stats.Range), $"Ziel zu weit {kind}");
        }
        var end = View();
        Require(end.Houses[target] == 0 && end.Houses[neighbour] == adjacent &&
            end.Own.Single(p => p.Id == attacker.Id).Target == null, $"Hausauftrag {kind} {side}");
        if (kind == Kind.Biplane)
        {
            Advance(game,100);
            Require(View().Own.Single(p => p.Id == attacker.Id).Flight?.Phase == FlightPhase.Parked,
                "Rückkehr nach Hausauftrag fehlt");
        }
        if (kind != Kind.Infantry)
            return;
        Require(game.Command(side,[attacker.Id],target) == null, "Ruine gesperrt");
        Advance(game,14);
        var sheltered = View().Own.Single(p => p.Id == attacker.Id);
        Require(sheltered.Cell == target && View().Stance(sheltered) == Posture.Kneel, "Deckung in der Ruine fehlt");
        var enemy = game.Observe(side.Other()).Own.Single(p => p.Kind == Kind.Infantry);
        Require(game.Command(side.Other(),[enemy.Id],target) == null, "Gegenauftrag fehlt");
        for (int i = 0; i < 90 && View().Own.Single(p => p.Id == attacker.Id).Health == sheltered.Health; i++)
            game.Advance();
        Require(View().Own.Single(p => p.Id == attacker.Id).Health == sheltered.Health-10,
            "Schaden in der Ruine wurde nicht vermindert");
    }

    private static void NearImpact()
    {
        const Side side = Side.Blue;
        var game = Course(trench:true).Create();
        var before = game.Observe(side);
        Require(game.Stage(side,Kind.Light,new(7,3)) == null, "Aufbau im Testfeld fehlgeschlagen");
        Advance(game,Kind.Light.Info().BuildTicks);
        var post = game.Observe(side).Own.Single(p => p.Kind == Kind.Light);
        Require(game.Command(side,[post.Id],new(11,3)) == null, "Befehl auf den Graben abgewiesen");
        Advance(game,1+Battle.WarningTicks);
        var after = game.Observe(side);
        Require(after.Houses[new(12,3)] < before.Houses[new(12,3)] &&
            after.Houses[new(13,3)] == before.Houses[new(13,3)], "Schaden durch nahen Einschlag");
    }

    private static void ClearSite()
    {
        var game = new Scenario("Neubau", "1916", "Testfeld", "Blau", "Gold",
            ".A......................D.",
            ".A......................D.",
            "..........................",
            "..H..#.................Q..",
            "..........................",
            "..........................",
            "........*.......*.........",
            ".A......................D.").Create();
        var site = new Cell(5,3);
        const Side side = Side.Blue;
        BattleView View() => game.Observe(side);
        var unit = View().Own.Single(p => p.Kind == Kind.Infantry);
        Require(game.Build(side,Kind.Nest,site) != null && game.Command(side,[unit.Id],site) == null,
            "Intaktes Haus überbaut");
        Advance(game,80);
        var path = View().Board.Route(new(4,3),new(6,3));
        Require(path is { Length: 2 } && path[0] == site &&
            game.Map.Board.Route(new(4,3),new(6,3)) is { Length: > 2 }, "Durchgang durch die Ruine fehlt");
        Require(View().Ruin(site) && game.Stage(side,Kind.Sniper,site) == null && View().Ruin(site),
            "Ausbildung hat die Ruine beseitigt");
        var crew = View().Own.Single(p => p.Kind == Kind.Sniper && p.Cell==site);
        Require(game.Build(side,Kind.Nest,site) != null && View().Ruin(site) && game.Dismantle(side,crew.Id) == null,
            "Belegtes Feld geräumt");
        Require(game.Build(side,Kind.Nest,site) == null && !View().Houses.ContainsKey(site) && !View().Cover(site),
            "Trümmer beim Neubau nicht beseitigt");
        Require(game.Dismantle(side,View().Own.Single(p => p.Kind == Kind.Nest).Id) == null &&
            View().Board.Open(site) && !View().Ruin(site), "Alte Ruine nach Rückbau");
    }

    private static void Rebuild(Side side)
    {
        var game = Course().Create();
        BattleView View() => game.Observe(side);
        var cell = new Cell(side == Side.Blue ? 7 : 18,3);
        Require(game.Build(side,Kind.Airfield,cell) == null, "Flugplatz fehlt");
        Advance(game,Kind.Airfield.Info().BuildTicks);
        var enemy = game.Observe(side.Other()).Own.Single(p => p.Kind == Kind.Infantry);
        Require(game.Command(side.Other(),[enemy.Id],cell) == null, "Testziel nicht erreichbar");
        for (int i = 0; i < 300 && !View().Wrecks.ContainsKey(cell); i++)
            game.Advance();
        var ruins = View();
        Require(ruins.Cover(cell) && ruins.Wrecks.TryGetValue(cell,out var wreck) && wreck == new Wreck(side,Kind.Airfield),
            "Ruine des Flugplatzes fehlt");
        // The shorter diagonal approach lets the attacker occupy the wreck
        // within four ticks. Construction must stay blocked until it moves.
        Advance(game,4);
        Require(game.Observe(side.Other()).Own.Single(p=>p.Id==enemy.Id).Cell==cell &&
            game.Build(side,Kind.Nest,cell)==Battle.OccupiedSite, "Belegte Ruine überbaut");
        Require(game.Command(side.Other(),[enemy.Id],cell with { Y = 4 }) == null, "Abzug von der Ruine");
        Advance(game,4);
        Require(View().Wrecks.ContainsKey(cell) && game.OrderLine(side,Kind.Sandbags,cell,cell with { X=cell.X+(side==Side.Blue ? -1 : 1) }) == null, "Neubau gesperrt");
        Require(!View().Wrecks.ContainsKey(cell) && ruins.Wrecks.ContainsKey(cell), "Ruine beim Neubau");
        int id = View().Own.Single(p => p.Kind == Kind.Sandbags).Id;
        Require(game.Dismantle(side,id) == null && !View().Wrecks.ContainsKey(cell), "Trümmer bei Abbruch");
    }

    private static void Objective(Side side)
    {
        var game = new Scenario("HQ", "1916", "Testfeld", "Blau", "Gold",
            side == Side.Blue ? ".H..D......Q." : ".H......A..Q.",
            ".............",
            ".............",
            "...*.....*...",
            ".............",
            ".............",
            side == Side.Blue ? ".A..........." : "...........D.",
            ".A.........D.",
            ".A.........D.").Create();
        Cell cell = game.Map.Base(side);
        var states = new HashSet<Condition>();
        for (int i = 0; i < 800 && !game.Finished; i++)
        {
            var hq = game.Observe(side).Own.Single(p => p.Kind == Kind.HQ);
            states.Add(Buildings.State(hq.Health,hq.Stats.Health));
            game.Advance();
        }
        foreach (var viewer in Enum.GetValues<Side>())
        {
            var final = game.Observe(viewer);
            Require(final.Finished && final.Wrecks.TryGetValue(cell,out var wreck) && wreck.Kind == Kind.HQ &&
                states.Count == 4 && final.Outcome == (viewer == side ? "Niederlage" : "Sieg"), "HQ-Schadensstufe fehlt");
        }
        Require(game.Map.Create().Observe(side).Wrecks.Count == 0, "HQ-Ruine nach Neustart");
    }
}
