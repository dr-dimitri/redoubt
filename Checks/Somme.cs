using Redoubt;

internal static class SommeChecks
{
    private static void Check(bool ok,string feature)
    {
        if (!ok) throw new Exception("Somme · "+feature);
    }

    public static void Run()
    {
        var clock=new MovingFront();
        for (int i=0;i<MovingFront.Duration;i++)
        {
            Check(clock.Active==1 && clock.Next==(i>=240 ? 0 : null),"Vorankündigung");
            clock=clock.Step(i<150 ? Side.Gold : Side.Blue);
        }
        Check(clock.Round==2 && clock.Active==0 && clock.GoldWins+clock.BlueWins==0,"Gleichstand");
        for (int i=0;i<MovingFront.Duration*2;i++)
        {
            Check(clock.Winner==null,"vorzeitiger Sieg");
            clock=clock.Step(Side.Gold);
        }
        Check(clock.Winner==Side.Gold && clock.Active==2 && clock.Next==null,"zwei Siege");

        foreach (var map in Somme.TrenchMaps)
        {
            var match=Battle.FrontMatch(map,1916);
            match.SetAutonomy(Side.Blue,Autonomy.Manual);
            var view=match.Observe(Side.Blue);
            var unit=view.Own.First(p=>p.Kind==Kind.Infantry);
            var path=Battle.PreviewWalk(view,unit,map.Zones[1].Cell,1)!;
            Check(path.Ticks>0 && path.Path.Length>0 && map.Zones[1].Contains(path.Path[^1]) &&
                view.Own.SequenceEqual(match.Observe(Side.Blue).Own),"unverbindliche Vorschau");
            Check(Battle.PreviewWalk(view,unit,new(-1,-1))==null,"Kartenrand");
            match.Order(Side.Blue,[unit.Id],OrderKind.Capture,1);
            for (int t=1;t<=path.Ticks;t++)
            {
                match.Advance();
                var here=match.Observe(Side.Blue).Own.Single(p=>p.Id==unit.Id);
                Check(map.Zones[1].Contains(here.Cell)==(t==path.Ticks),"Ankunftszeit "+map.Name);
            }
            match.Paused=true;
            var frozen=match.Observe(Side.Blue).Front;
            match.Advance();
            Check(match.Observe(Side.Blue).Front==frozen,"Pause");
            match.Paused=false;
            match.Order(Side.Blue,view.Own.Where(p=>p.Kind!=Kind.HQ && p.Id!=unit.Id).Select(p=>p.Id),OrderKind.Capture,0);
            while (!match.Finished && match.Tick<600) match.Advance();
            Check(match.Observe(Side.Blue) is { Outcome:"Sieg",Score:0,Front.BlueWins:2 } &&
                match.Observe(Side.Gold).Outcome=="Niederlage","Front ohne 300-Punkte-Wertung");
        }

        foreach (var side in Enum.GetValues<Side>())
        foreach (var m in CampaignMission.All)
        {
            var session=new Session(()=>m.Create(side,1916),side,Difficulty.Leicht);
            var match=session.Match;
            var run=match.Campaign!;
            var units=session.View.Own.Where(p=>p.Kind.Captures()).ToArray();
            Check(!match.Rules.SwitchSides && match.Rules.Computer==m.Opponent && run.Stars==0,"Start "+m.Id);
            if (m.Id==Chapter.Serre)
            {
                Check(session.View.Platoons.Length==3 && session.View.Own.Count(p=>p.Kind.GroundTroop())==33,"Serre");
                session.Step();
                Check(match.Observe(side.Other()).Platoons.All(p=>p.Order!=null),"Gegenzüge");
            }
            if (!m.Opponent)
            {
                match.SetAutonomy(side,Autonomy.Manual);
                int zone=m.Id==Chapter.LaBoisselle ? 1 : 0;
                void MoveTo(int i) => match.Order(side,units.Select(p=>p.Id),OrderKind.Capture,i);
                MoveTo(zone);
                while (match.Tick<260 && !session.Ended &&
                    !run.Bonus) session.Step();
                Check(run.Bonus && !session.Ended,"Zwischenziel "+m.Id+" "+side);
                MoveTo(1-zone);
                while (!session.Ended) session.Step();
                Check(run.Stars>=2 && session.View.Outcome=="Sieg","Streckenziel "+m.Id+" "+side);
                Console.WriteLine($"{m.Id} {side} {match.Tick*.25} s · {run.Stars} Sterne");
            }
            else
            {
                // Use a fresh run for the isolated scoring boundaries below.
                match.SetAutonomy(side,Autonomy.Independent);
                if (m.Id==Chapter.Serre)
                    foreach (var group in session.View.Platoons)
                        match.DirectPlatoon(side,group.Number,Mission.Capture,zone:1);
                while (!session.Ended && match.Tick<1400)
                {
                    if (m.Id!=Chapter.Serre) League.PlayerOpening(match,side);
                    session.Step();
                }
                Console.WriteLine($"{m.Id} {side} {match.Tick*.25} s · {run.Stars} Sterne · {session.View.Outcome}");
                Check(run.Stars>0 && session.View.Outcome=="Sieg","Kampagne "+m.Id+" "+side);
                run=new CampaignRun(m,side);
                Side?[] control=[side,side,side];
                for (int i=1;i<=120 && run.Stars==0;i++) run.Evaluate(i,control,units,m.Id==Chapter.Pozieres);
                Check(run.Stars==3,"drei Sterne "+m.Id);
            }
            session.Restart();
            Check(session.Match.Campaign is { Stars:0,Held:0,Bonus:false } && !session.Ended,"Neustart");
            if (m.Limit>0)
                Check(session.Match.Campaign!.Evaluate(m.Limit*4,new Side?[m.Map.Zones.Count],units,false) &&
                    session.Match.Campaign.Stars==0,"Zeitlimit");
        }
        Console.WriteLine("SOMME OK · Front, Kampagne, Wege");
    }
}
