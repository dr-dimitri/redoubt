using Redoubt;

internal static class LaBoisselleChecks
{
    private static void Check(bool ok,string detail)
    {
        if (!ok) throw new Exception("La Boisselle · "+detail);
    }

    internal static void Run()
    {
        var map = Somme.LaBoisselle;
        var board = map.Board;
        var crater = map.Landmark ?? throw new Exception("Lochnagar fehlt");
        Check(Somme.PracticeMaps.SequenceEqual([Somme.Beaumont,Somme.Pozieres,map,Somme.Longueval,Somme.Serre]) &&
            Somme.Maps.SequenceEqual([Somme.Beaumont,Somme.Pozieres]) &&
            Somme.TrenchMaps.Select(m=>m.Name).SequenceEqual(Somme.Maps.Select(m=>m.Name)) &&
            Somme.Maps.Concat(Somme.TrenchMaps).All(m=>m.Landmark==null),"Kartenauswahl");
        var rim = crater.Footprint().Where(c=>!crater.Basin(c)).ToArray();
        Check(crater.Footprint().All(c=>board.Open(c)!=crater.Basin(c) && !map.Crater(c) &&
            map.RoughGround.Contains(c)) && rim.All(c=>map.Elevation(c)>map.Elevation(crater.Center)) &&
            rim.Where(c=>crater.Radius(c.X,c.Y)<4.6f).All(c=>map.Elevation(c)>map.Elevation(crater.Center)+.95f),
            "Kessel und Kreiderand");
        var west = new Cell(36,20);
        var east = new Cell(48,20);
        Check(board.Route(west,crater.Center)==null && rim.All(c=>board.Route(west,c)!=null),
            "Zugang zum Großkrater");
        foreach (var side in Enum.GetValues<Side>())
        {
            var route = side==Side.Blue ? board.Route(west,east) : board.Route(east,west);
            Check(route!=null && route.Any(c=>Math.Abs(c.Y-crater.Center.Y)>=4) &&
                route.Any(crater.Contains) && !route.Any(crater.Basin),
                $"Umweg {side}");
            var line = board.Trenches.Where(c=>Battle.EnemyTrench(map,side,c)).ToHashSet();
            Check(line.Count==board.Height && line.Overlaps(board.Ladders) &&
                line.All(c=>line.SetEquals(Battle.TrenchSection(map,side,c))),$"Grabenverlauf {side}");
            CheckLesson(map,side);
        }
        Console.WriteLine("La Boisselle · Gelände, Gräben, Linienwahl und Übungsstart bestanden.");
    }

    // Only the checks supply this layout. No hints, damage or scripted orders on the map.
    private static void CheckLesson(Scenario map,Side side)
    {
        var lesson = new Lesson(new("la-boisselle-test",1,side,1916,LessonMode.Independent,Source:RunSource.Check),
            "Kartentest",map,BattleRules.FreePractice,[..map.Starts],[],[],[new SectionGoal(0,"A","")],500);
        var session = new Session(lesson);
        var view = session.View;
        var pieces = view.Own.Where(p=>p.Kind.GroundTroop()).ToArray();
        var blocked = view.Own.Concat(session.Match.Observe(side.Other()).Own).OccupiedCells();
        Check(view.Breaches.Count==0 && view.Houses.Any(h=>view.Ruin(h.Key) && view.Board.Open(h.Key)) &&
            view.Houses.Any(h=>view.StandingHouse(h.Key) && !view.Board.Open(h.Key)),"Ortsrand");
        var crater = map.Landmark!;
        foreach (var invalid in new[]{ new Deployment(side,crater.Center,Kind.Infantry),
            new Deployment(side,crater.Center with { X=crater.Center.X+4 },Kind.Barracks) })
        {
            try { _ = new Session(lesson with { Units=lesson.Units.Add(invalid) }); }
            catch (ArgumentException) { continue; }
            throw new Exception($"Ungültiger Start im Großkrater angenommen: {invalid}");
        }
        Check(session.Attempt!=null && lesson.Set==SampleSet.Regression && pieces.Length==3 &&
            pieces.All(p=>p.PlatoonNumber==null && !p.Directed && p.Assignment==null &&
                map.Zones.All(z=>view.Board.Route(p.Cell,z.Cell,blocked)!=null)),$"Freie Startplätze {side}");

        var start = new Cell(24,30);
        var end = new Cell(44,30);
        var line = Battle.FireLine(start,end);
        Check(line.Length==21 && line.All(c=>map.Terrain(c)=='.' && view.Board.Open(c) && !blocked.Contains(c)) &&
            line.SequenceEqual(Battle.FireLine(end,start).Reverse()),"Freie Rasterlinie");
        var marker = new Cell(side==Side.Blue ? start.X : end.X,29);
        var example = new Session(lesson with { Units=lesson.Units.Add(new(side,marker,Kind.Field)) });
        var item = example.View.Own.Single(p=>p.Cell==marker);
        var subset = line.Where(c=>Battle.CanBombard(item,map,c)).ToArray();
        Check(subset.Length>=2 && subset.Length<line.Length &&
            Battle.FireLine(subset[0],subset[^1]).SequenceEqual(subset),$"Teilweise ausgelassene Felder {side}");

        int[] ids = pieces.Select(p=>p.Id).ToArray();
        session.Order([ids[0]],OrderKind.Stop);
        session.Order([ids[1]],OrderKind.Hold);
        var target = pieces[2].Cell with { X=side==Side.Blue ? 15 : 60 };
        session.Select([ids[2]],false);
        session.Command(target);
        session.Match.SetAutonomy(side,Autonomy.Independent);
        Piece Marcher() => session.View.Own.Single(p=>p.Id==ids[2]);
        Check(session.Match.Release(side,ids)==2 && Marcher().Target==target,$"Freigabe {side}");
        for (int step=0;step<40 && Marcher().Cell!=target;step++) session.Step();
        Check(Marcher().Cell==target,$"Bewegungsziel {side}");
    }
}
