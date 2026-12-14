using Redoubt;

internal static class PracticeChecks
{
    // Focused movement and training fixtures need clear exits and the three original squads.
    internal static Battle Drill(this Scenario map,Side side) =>
        new(map,1916,true,map.Starts.Where(s=>s.Side==side));

    private static void Check(bool ok,string detail)
    {
        if (!ok) throw new Exception("Übung · "+detail);
    }

    public static void Run()
    {
        foreach (var map in Somme.PracticeMaps)
        foreach (var initial in Enum.GetValues<Side>())
        {
            var regular = new Session(map.Create,initial,Difficulty.Schwer);
            Check(!regular.SwitchSide() && regular.Player==initial && regular.View.Own.Length==4 &&
                !regular.View.UnlimitedSupply,"Seitenwechsel oder Übungszüge im HQ-Gefecht");
            var session = new Session(()=>new Battle(map,practice:true),initial,Difficulty.Schwer);
            var match = session.Match;
            var cells = new HashSet<Cell>();
            foreach (var side in new[] {initial,initial.Other()})
            {
                var view = session.View;
                Check(session.Player==side && view.UnlimitedSupply && view.Own.Length==34 &&
                    view.Platoons.Length==3 && session.Selection.Count==0 && session.Group(0).Count==0,
                    $"Startaufstellung {map.Name} {side}");
                foreach (var unit in view.Own)
                    foreach (var cell in unit.Area.Cells())
                        Check(cells.Add(cell) && view.Board.Open(cell),"Startplatz belegt");
                foreach (var group in view.Platoons)
                {
                    var members = view.Members(group.Number).ToArray();
                    Check(members.Length==11 && members.Single(p=>p.Kind==Kind.Officer).Id==group.Leader &&
                        members.Count(p=>p.Kind==Kind.Infantry)==4 && members.Count(p=>p.Kind==Kind.Flame)==2 &&
                        members.Count(p=>p.Kind==Kind.Sniper)==2 && members.Count(p=>p.Kind==Kind.Pioneer)==1 &&
                        members.Count(p=>p.Kind==Kind.Medic)==1 && !view.Missing(group).Any() &&
                        group.Strength.Length==10 && members.All(p=>p.Ready(0)),"Zugstärke");
                }
                int number = side==initial ? 1 : 2;
                session.Select(view.Members(number).Select(p=>p.Id),false);
                Check(session.StoreGroup(0),"Gruppe speichern");
                match.SetAutonomy(side,side==initial ? Autonomy.Manual : Autonomy.Protection);
                session.Command(map.Zones[number-1].Cell);
                Check(session.SwitchSide(),"Wechsel");
            }
            for (int i=0;i<32;i++) session.Step();
            for (int number=1;number<=2;number++)
            {
                var view = session.View;
                Check(session.RecallGroup(0) && session.Selection.SetEquals(view.Members(number).Select(p=>p.Id)) &&
                    view.Platoons[number-1].Order?.Goal==map.Zones[number-1].Cell &&
                    view.Platoons.Count(g=>g.Order!=null)==1 && view.Own.Length==34,
                    "Auftrag oder gespeicherte Gruppe bei Seitenwechsel");
                if (number==1) session.SwitchSide();
            }
            match.Paused = true;
            Check(!session.SwitchSide(),"Seitenwechsel in Pause");
            session.Restart();
            Check(session.Player==initial && session.View.DefaultAutonomy==Autonomy.Manual &&
                session.Selection.Count==0 && !session.RecallGroup(0) && session.View.Platoons.All(g=>g.Order==null) &&
                session.SwitchSide() && session.View.DefaultAutonomy==Autonomy.Protection &&
                !session.RecallGroup(0),"Neustart und Seitenvorgaben");
        }
        Console.WriteLine("Übungszüge, Befehle und Seitenwechsel auf allen Übungskarten bestanden.");
    }
}
