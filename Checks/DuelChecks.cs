using Redoubt;

internal static class DuelChecks
{
    private static void Require(bool ok,string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
    }

    private static void Reject(Action action)
    {
        try { action(); }
        catch (InvalidDataException) { return; }
        throw new InvalidOperationException("Ungültiges Paket angenommen");
    }

    internal static void Run()
    {
        var settings=new DuelSettings(1,DuelMode.Front,Side.Gold);
        Require(settings.Encode().SequenceEqual(new byte[]{2,1,2,1}),"Format der Einladung");
        Reject(()=>DuelSettings.Decode([1,1,2,1]));
        Reject(()=>DuelSettings.Decode([2,1,2,1,4,3,2,1]));
        Require(DuelSettings.Decode(settings.Encode())==settings,"Spielauswahl");
        for (int i=0;i<4;i++)
        {
            var broken=settings.Encode();
            broken[i]=255;
            Reject(()=>DuelSettings.Decode(broken));
        }
        foreach (string value in new[]{"","localhost","https://example.org","127.1","0","0.0.0.0","255.255.255.255","::","ff02::1"})
            Require(!DuelLink.ValidAddress(value),"IP-Filter");
        Require(DuelLink.ValidAddress("192.0.2.1") && DuelLink.ValidAddress("2001:db8::1"),"IPv4 und IPv6");
        Protocol(settings);
        Commitments(settings);
        Timing();
        CheckOwnership(settings);
        CheckLimits(settings);
        CheckTrainingEdits(settings);
        foreach (var mode in Enum.GetValues<DuelMode>())
        for (int location=0;location<2;location++)
            Replay(new(location,mode,location==0 ? Side.Blue : Side.Gold));
    }

    private static void Commitments(DuelSettings settings)
    {
        var offer=DuelCommitment.Offer(settings,new byte[32]);
        byte[] blue=[..Enumerable.Range(0,32).Select(i=>(byte)i)];
        byte[] gold=[..Enumerable.Range(32,32).Select(i=>(byte)i)];
        var first=DuelCommitment.Seed(offer,Side.Blue,blue);
        var second=DuelCommitment.Seed(offer,Side.Gold,gold);
        var game=DuelCommitment.Start(offer,Side.Blue,blue,gold,second);
        Require(Convert.ToHexString(first)=="CE648D86900FB9F2DF6B622FC6AB6027B1CFB8AAFE16D699038441E2BB06E249" &&
            Convert.ToHexString(game)=="1DE71204C6355BEFF3537AE4226C9D136E1E833FFEB076347663725BF5C4C1D1" &&
            game.SequenceEqual(DuelCommitment.Start(offer,Side.Gold,gold,blue,first)),"Gemeinsamer Start");
        Reject(()=>DuelCommitment.Start(offer,Side.Blue,blue,blue,first));
        Reject(()=>DuelCommitment.Start(offer,Side.Gold,gold,gold,first));
        var changed=DuelCommitment.Offer(settings with { Location=0 },new byte[32]);
        Reject(()=>DuelCommitment.Start(changed,Side.Blue,blue,gold,second));
        Reject(()=>DuelCommitment.Start(DuelCommitment.Offer(settings,blue),Side.Blue,blue,gold,second));

        var salt=blue[..16];
        var idle=DuelFrame.Encode(1,0,[])[2..];
        var digest=DuelCommitment.Step(game,Side.Gold,salt,idle);
        Require(Convert.ToHexString(digest)=="AD00A74A20314AA29BA072A3172DAD1B371F7050CCF78B4875A16A9CC6D4E36D",
            "Verbindlicher Leerlauf");
        DuelCommitment.Verify(game,Side.Gold,salt,idle,digest);
        Reject(()=>DuelCommitment.Verify(game,Side.Blue,salt,idle,digest));
        Reject(()=>DuelCommitment.Verify(game,Side.Gold,blue[16..],idle,digest));
        Reject(()=>DuelCommitment.Verify(game,Side.Gold,salt,DuelFrame.Encode(2,0,[])[2..],digest));
        Reject(()=>DuelCommitment.Verify(game,Side.Gold,salt,DuelFrame.Encode(1,0,[new(PlayerAction.Retreat)])[2..],digest));
        var another=DuelCommitment.Start(offer,Side.Blue,gold,gold,second);
        Reject(()=>DuelCommitment.Verify(another,Side.Gold,salt,idle,digest));
    }

    private static void Timing()
    {
        var timing=new DuelTiming(TimeProvider.System);
        for (int i=0;i<6;i++) timing.Record(TimeSpan.FromSeconds(1.25));
        Require(timing.Slow && timing.StepLimit==TimeSpan.FromSeconds(6.25),"Warnung und Restzeit");
        for (int i=0;i<113;i++) timing.Record(TimeSpan.FromSeconds(.25));
        Require(timing.Slow,"Verzögerung gilt bis zum 120. Schritt");
        timing.Record(TimeSpan.FromSeconds(.25));
        Require(!timing.Slow && timing.StepLimit==TimeSpan.FromSeconds(7.25),"Nur ältester Schritt verfällt");
        for (int i=0;i<5;i++) timing.Record(TimeSpan.Zero);
        Require(!timing.Slow && timing.StepLimit==TimeSpan.FromSeconds(10),"Alte Wartezeiten verfallen");
        for (int i=0;i<11;i++) timing.Record(TimeSpan.FromSeconds(1.25));
        try { timing.Record(TimeSpan.FromSeconds(1.25)); }
        catch (TimeoutException) { return; }
        throw new InvalidOperationException("Gesamte Wartezeit überschritten");
    }

    private static void Protocol(DuelSettings settings)
    {
        var map=settings.Map;
        PlayerCommand[] actions=[
            new(PlayerAction.Target,Units:[1,150],Point:new(5,6)),
            new(PlayerAction.Order,(int)OrderKind.FireLine,Units:[2],Point:new(5,6),End:new(7,8)),
            new(PlayerAction.Assist,(int)Kind.Medic,Units:[2],Point:new(3,4)),
            new(PlayerAction.Retreat), new(PlayerAction.CeaseFire), new(PlayerAction.Release,Units:[1]),
            new(PlayerAction.Dismantle,Units:[2]), new(PlayerAction.Build,(int)Kind.Factory,Point:new(4,3)),
            new(PlayerAction.Line,(int)Kind.Wire,Point:new(1,2),End:new(2,2)),
            new(PlayerAction.Posture,(int)Posture.Prone,Units:[3]), new(PlayerAction.Bayonet,1,Units:[3]),
            new(PlayerAction.Autonomy,4), new(PlayerAction.Succession,2),
            new(PlayerAction.Train,(int)Kind.Officer,10,[1]), new(PlayerAction.Recruit,0,12,[2]),
            new(PlayerAction.Cancel,3,1,[2]), new(PlayerAction.Rally,1,Units:[2]),
            new(PlayerAction.Plan,2,Units:[2],Plan:new([Kind.Medic,Kind.Pioneer],true)),
            new(PlayerAction.Fill,Units:[99],Plan:new([Kind.Infantry])),
            new(PlayerAction.Enlist,Units:[2,3]), new(PlayerAction.Detach,1,Units:[2,3]),
            new(PlayerAction.Defend,1), new(PlayerAction.Tactic,1,3),
            new(PlayerAction.Recall,1), new(PlayerAction.Replace,1,Units:[2]),
            new(PlayerAction.Reinforce,1,1), new(PlayerAction.Disband,1), new(PlayerAction.Accept,1,2,[7])
        ];
        Require(actions.Select(c=>c.Action).SequenceEqual(Enum.GetValues<PlayerAction>()),"Befehl fehlt");
        byte[] reference=[13,0,1,0,0,0,64,0,0,2,1,150,1,5,6];
        Require(DuelFrame.Encode(1,0,[actions[0]]).SequenceEqual(reference),"Plattformunabhängiges Befehlsformat");
        foreach (var c in actions)
        {
            var frame=DuelFrame.Encode(0,123,[c]);
            var copy=DuelFrame.Decode(frame[2..],0,123,map);
            Require(DuelFrame.Encode(0,123,copy).SequenceEqual(frame),"Befehl "+c.Action);
            for (int i=2;i<frame.Length;i++)
                if (i!=14) Reject(()=>DuelFrame.Decode(frame[2..i],0,123,map));
        }
        Reject(()=>DuelFrame.Decode(reference[2..],2,0,map));
        Reject(()=>DuelFrame.Decode(new byte[DuelFrame.MaxBytes+1],0,0,map));
        Reject(()=>DuelFrame.Decode([1,0,0,0,0,0,0,1,255,255,255,255,255],1,0,map));
        Reject(()=>DuelFrame.Decode(DuelFrame.Encode(1,0,Enumerable.Repeat(actions[3],9).ToArray())[2..],1,0,map));
        PlayerCommand[] invalid=[
            new((PlayerAction)62), new(PlayerAction.Target,Units:[1,1]), new(PlayerAction.Defend,1,Point:new(1,1)),
            new(PlayerAction.Target,Units:[-1]), new(PlayerAction.Build,(int)Kind.HQ,Point:new(1,2)),
            new(PlayerAction.Order,255,Units:[0]), new(PlayerAction.Order,(int)OrderKind.Capture,4,[2]),
            new(PlayerAction.Line,(int)Kind.Wire,Point:new(1,2),End:new(255,255)),
            new(PlayerAction.Autonomy,99), new(PlayerAction.Train,0,255,[1]),
            new(PlayerAction.Plan,Units:[2],Plan:new([Kind.HQ])),
            new(PlayerAction.Plan,Units:[2],Plan:new([..Enumerable.Repeat(Kind.Medic,13)])),
            new(PlayerAction.Target,Units:[..Enumerable.Range(0,193)])
        ];
        foreach (var command in invalid)
            Reject(()=>DuelFrame.Decode(DuelFrame.Encode(1,0,[command])[2..],1,0,map));
        var random=new Random(1916);
        for (int i=0;i<2000;i++)
        {
            byte[] data=new byte[random.Next(5,200)];
            random.NextBytes(data);
            data[0]=1; data[1]=data[2]=data[3]=0;
            try { DuelFrame.Decode(data,1,0,map); }
            catch (InvalidDataException) { }
        }
        long idle=Enumerable.Range(0,240).Sum(t=>DuelFrame.Encode(t,0,[]).Length)*2;
        long active=Enumerable.Range(0,240).Sum(t=>DuelFrame.Encode(t,0,t%4==0 ? [actions[0]] : []).Length)*2;
        int extra=480*(DuelCommitment.Size+DuelCommitment.SaltSize);
        Require(idle+extra==26160 && active+extra==27240,"Datenbudget");
        Console.WriteLine($"1 gegen 1 · 60 s beide Richtungen · Leerlauf {idle+extra} B · je 1 Zielbefehl/s {active+extra} B");
    }

    private static void CheckOwnership(DuelSettings settings)
    {
        var duel=new Duel(settings,Side.Gold,1916);
        var session=duel.Session;
        var match=session.Match;
        Require(!match.Rules.Computer && !session.SwitchSide(),"Seitenbindung");
        session.Step();
        Require(match.Tick==0,"Einseitiger Spielschritt");
        for (int i=0;i<DuelFrame.MaxCommands;i++)
            Require(session.Submit(new(PlayerAction.Autonomy,2))==null,"Befehlsbudget");
        Require(session.Submit(new(PlayerAction.Retreat))!=null,"Befehlsflut");
        duel.Seal();
        ulong before=match.Checksum();
        int id=session.View.Own.First(p=>p.Kind==Kind.Infantry).Id;
        var forged=DuelFrame.Encode(0,before,[new(PlayerAction.Autonomy,4),new(PlayerAction.Dismantle,Units:[id])]);
        Reject(()=>duel.Complete(forged[2..]));
        Reject(()=>duel.Complete(DuelFrame.Encode(0,before+1,[])[2..]));
        Require(match.Checksum()==before && match.Tick==0,"Teilweise ausgeführtes Paket");
        var turn=DuelFrame.Encode(0,before,[]);
        duel.Complete(turn[2..]);
        duel.Seal();
        Reject(()=>duel.Complete(turn[2..]));
        Require(match.Tick==1,"Wiederholtes Paket");
    }

    private static void CheckLimits(DuelSettings settings)
    {
        var battle=Battle.TwoPlayers(settings,1916);
        var side=Side.Blue;
        battle.Add(side,Kind.Barracks,new(1,2),0);
        int id=battle.Observe(side).Own.Single(p=>p.Kind==Kind.Barracks).Id;
        Require(battle.Train(side,id,Kind.Infantry,177)==null,"Warteschlange");
        var plan=new PlatoonPlan([..Enumerable.Repeat(Kind.Infantry,12)]);
        Require(battle.CheckCapacity(side,new(PlayerAction.Plan,Units:[id],Plan:plan))!=null,"Zugvormerkung");
        Require(battle.Train(side,id,Kind.Infantry,12)==null &&
            battle.CheckCapacity(side,new(PlayerAction.Train,0,1,[id]))!=null,"Ausbildungslimit");
    }

    private static void CheckTrainingEdits(DuelSettings settings)
    {
        var duel=new Duel(settings,Side.Blue,1916);
        var session=duel.Session;
        var battle=session.Match;
        var site=settings.Map.Board.Cells().First(c=>Battle.PlacementError(session.View,Kind.Barracks,c)==null);
        battle.Add(Side.Blue,Kind.Barracks,site,0);
        int id=session.View.Own.Single(p=>p.Kind==Kind.Barracks).Id;
        var plan=new PlatoonPlan([Kind.Pioneer]);
        Require(battle.Train(Side.Blue,id,Kind.Infantry)==null &&
            battle.Train(Side.Blue,id,Kind.Medic)==null &&
            battle.Train(Side.Blue,id,Kind.Officer)==null &&
            battle.PlanOfficer(Side.Blue,id,plan)==null,"Ausbildung vorbereiten");
        void Complete() => duel.Complete(DuelFrame.Encode(battle.Tick,battle.Checksum(),[])[2..]);
        int due=session.View.Training[id].ReadyAt!.Value;
        while (battle.Tick<due-1) { duel.Seal(); Complete(); }
        duel.Seal();
        var cancel=new PlayerCommand(PlayerAction.Cancel,Units:[id]);
        Require(session.Submit(cancel)==null,"Stornierung während der Übertragung");
        Complete();
        Require(session.View.Training[id].Current==Kind.Medic,"Erster Auftrag abgeschlossen");
        duel.Seal(); Complete();
        Require(session.View.Training[id].Current==Kind.Medic,"Nachgerückter Auftrag storniert");
        Require(session.Submit(cancel)==null &&
            session.Submit(new(PlayerAction.Plan,2,Units:[id],Plan:new([Kind.Medic])))==null,"Planänderung");
        duel.Seal(); Complete();
        var remaining=session.View.Training[id].Batches;
        Require(remaining.Length==2 && remaining[0].Plan==null && remaining[1].Plan==plan,
            "Planänderung traf den falschen Offizier");
    }

    private static void Replay(DuelSettings settings)
    {
        var blue=new Duel(settings,Side.Blue,1916);
        var gold=new Duel(settings,Side.Gold,1916);
        var map=settings.Map;
        var left=blue.Session;
        var right=gold.Session;
        var site=Battle.AirfieldNearHQ(left.View)!.Value;
        var school=map.Board.Cells().First(c=>Battle.PlacementError(right.View,Kind.Barracks,c)==null);
        for (int tick=0;tick<240;tick++)
        {
            if (tick==0)
            {
                left.Submit(new(PlayerAction.Build,(int)Kind.Airfield,Point:site));
                right.Submit(new(PlayerAction.Build,(int)Kind.Barracks,Point:school));
                foreach (var s in new[]{left,right})
                {
                    s.Select(s.View.Own.Where(p=>p.Kind.GroundTroop()).Select(p=>p.Id),false);
                    s.Order(s.Selection,OrderKind.Capture,1);
                    s.Selection.Clear();
                }
            }
            if (tick==36)
            {
                left.Submit(new(PlayerAction.Build,(int)Kind.Biplane,Point:site));
                int id=right.View.Own.Single(p=>p.Kind==Kind.Barracks).Id;
                right.Submit(new(PlayerAction.Plan,Units:[id],Plan:new([Kind.Infantry,Kind.Medic])));
            }
            if (tick==80)
            {
                left.Select([left.View.Own.Single(p=>p.Kind==Kind.Biplane).Id],false);
                left.Command(map.Zones[0].Cell);
                right.Submit(new(PlayerAction.Autonomy,4));
            }
            if (tick==170) right.RetreatAll();
            byte[] a=blue.Seal(), b=gold.Seal();
            blue.Complete(b[2..]);
            gold.Complete(a[2..]);
            Require(left.Match.Checksum()==right.Match.Checksum(),"Unterschiedliche Simulation");
        }
        Require(left.Match.Tick==240 && right.View.Own.Any(p=>p.Kind==Kind.Officer),"Ausbildung im Gleichschritt");
        // The same reference states must hold across OS, language and CPU.
        ulong[] reference=[0x08E7EC1B74C7FAD1,0x01BB06D651DBD2B4,0x1257D15C4F5A755C,
            0xB3E834D4588B1BDA,0x5447B66F51E4D64A,0x932B702D2926E5F6];
        Console.WriteLine($"1 gegen 1 · {map.Name} {settings.Mode} · {left.Match.Checksum():X16}");
        Require(left.Match.Checksum()==reference[2*(int)settings.Mode+settings.Location],"Referenzspiel weicht ab");
    }
}
