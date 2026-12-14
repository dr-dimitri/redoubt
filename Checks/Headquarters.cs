using Redoubt;

internal static class HeadquartersChecks
{
    public static void Run()
    {
        foreach (var map in Somme.Maps.Concat(Somme.TrenchMaps))
        foreach (var side in Enum.GetValues<Side>())
        {
            void Require(bool ok, string error)
            {
                if (!ok) throw new InvalidOperationException($"{map.Name} · HQ {side} · {error}");
            }
            var flag = side==Side.Gold ? Flag.BlackWhiteRed :
                map.Name==Somme.Pozieres.Name ? Flag.AustralianBlueEnsign : Flag.UnionJack;
            Require(map.Ensign(side)==flag,"Flagge");
            var area = map.Headquarters(side);
            var view = map.Create().Observe(side);
            var hq = view.Own.Single(p=>p.Kind==Kind.HQ);
            var cells = area.Cells().ToArray();
            Require(hq.Area==area && cells.Distinct().Count()==4 &&
                view.Own.OccupiedCells().Count==view.Own.Length+3,"Grundfläche oder Startaufstellung");
            var suggested = Battle.AirfieldNearHQ(view);
            Require(suggested.HasValue && !area.Contains(suggested.Value),"Bauplatz belegt");

            // Block every barracks exit except a non-anchor HQ tile. The
            // finished squad must wait until a real exit becomes available.
            var test = new Battle(map,practiceSide:side);
            var site = Board.Cardinal(area.Opposite).First(c=>
                Battle.PlacementError(test.Observe(side),Kind.Barracks,c)==null);
            test.Add(side,Kind.Barracks,site,0);
            var school = test.Observe(side).Own.Single(p=>p.Kind==Kind.Barracks);
            foreach (var door in Board.Cardinal(site))
                if (map.Board.Open(door) && !test.Observe(side).Own.Any(p=>p.Occupies(door)))
                    test.Add(side,Kind.Sandbags,door,0);
            Require(test.Train(side,school.Id,Kind.Infantry)==null,"Ausbildung");
            for (int i=0;i<Kind.Infantry.Info().BuildTicks;i++) test.Advance();
            var blocked = test.Observe(side);
            Require(blocked.Training.ContainsKey(school.Id),"Ausgang führt durch HQ");
            var gate = blocked.Own.First(p=>p.Kind==Kind.Sandbags);
            Require(test.Dismantle(side,gate.Id)==null,"Ausgang öffnen");
            test.Advance();
            Require(!test.Observe(side).Training.ContainsKey(school.Id) &&
                !test.Observe(side).Own.Any(p=>p.Kind.Mobile() && area.Contains(p.Cell)),"Ausgang bleibt blockiert");

            var other = side.Other();
            var post = map.Board.Cells().First(c=>c.Distance(area.Anchor)==10 &&
                map.Board.Open(c) && !map.Starts.Any(p=>p.Cell==c));
            var heavy = new Piece(0,other,Kind.Heavy,post,1);
            foreach (var tile in cells)
            {
                Require(hq.Occupies(tile) && hq.Nearest(tile)==tile && view.InTerritory(tile) &&
                    Battle.PlacementError(view with { UnlimitedSupply=true },Kind.Barracks,tile)==Battle.OccupiedSite,
                    $"Baurecht bei {tile}");
                Require(!Battle.CanBombard(heavy,map,tile),"Schutz vor schwerer Artillerie");
            }
            if (map.TrenchVictory) continue; // Protection() covers both orders and area damage.
            var beside = Board.Cardinal(area.Opposite).First(c=>!area.Contains(c));
            foreach (var tile in cells.Append(beside))
            {
                var game = map.Create();
                game.Add(other,Kind.Field,post,0);
                var field = game.Observe(other).Own.Single(p=>p.Cell==post);
                Require(game.Command(other,[field.Id],tile)==null,$"Zielfeld {tile}");
                for (int i=0;i<=Battle.WarningTicks;i++) game.Advance();
                var remaining = game.Observe(side).Own.Single(p=>p.Id==hq.Id);
                int expected = tile==beside ? field.Stats.Power/2 : field.Stats.Power;
                Require(hq.Health-remaining.Health==expected,
                    $"Schaden bei {tile} muss genau einmal zählen");
            }
        }
        Console.WriteLine("2×2-Hauptquartiere auf beiden Karten und in beiden Spielarten geprüft.");
    }
}
