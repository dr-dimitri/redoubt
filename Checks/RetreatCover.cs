using Redoubt;

internal static partial class PlatoonChecks
{
    private static void ReserveCover(Side side)
    {
        int X(int x)=>side==Blue ? x : 31-x;
        Cell At(int x,int y)=>new(X(x),y);
        Battle Start(Action<char[][]> terrain)
        {
            var map=Field(terrain:terrain).Map;
            var field=new Battle(map,1916,true,map.Starts.Where(p=>p.Kind==Kind.HQ));
            field.SetAutonomy(side,Autonomy.Manual);
            return field;
        }

        void Trench(char[][] rows)
        {
            for (int y=5;y<=10;y++) rows[y][X(10)]=y is 5 or 10 ? 'L' : '~';
        }
        var game=Start(rows=>
        {
            Trench(rows);
            rows[10][X(9)]='#';
            rows[8][X(8)]='O';
        });
        foreach (var c in game.Map.Board.Trenches) Add(game,Kind.Infantry,c,side);
        Kind[] roles=[Kind.Officer,Kind.Pioneer,Kind.Medic,Kind.Infantry,Kind.Sniper,Kind.Pioneer];
        int[] group=[..roles.Select((kind,i)=>Add(game,kind,At(3,4+i),side)),
            Add(game,Kind.Infantry,At(14,11),side)];
        Piece Soldier(int id)=>game.Observe(side).Own.Single(p=>p.Id==id);
        Piece[] Group()=>game.OwnState(side).Own.Where(p=>group.Contains(p.Id)).ToArray();
        game.Order(side,group,OrderKind.Retreat);
        Require(game.Map.Bunkers.Count==1 && Group().Count(p=>p.ReservedBunker!=null)==3 &&
            Soldier(group[3]).Target==At(9,10) && Soldier(group[4]).Target==At(8,8),
            $"Bunkerplätze und Grabennähe vor Laufweg · {side} · "+
            string.Join(" ",Group().Select(p=>$"{p.Kind} {p.Cell}>{p.Target} B{p.ReservedBunker}")));
        void CheckCover()
        {
            var view=game.Observe(side);
            var troops=view.Own.Where(p=>p.Kind.GroundTroop()).ToArray();
            Require(troops.Count(p=>view.Board.Trenches.Contains(p.Cell))==6 &&
                troops.Count(p=>p.Underground(game.Tick))==3 && troops.Count(p=>p.Garrisoned)==1 &&
                troops.Count(p=>p.Cell==At(8,8))==1 && troops.Count(p=>view.Stance(p)==Posture.Prone)==2 &&
                troops.All(p=>p.Target==null && !game.Map.Lines[(int)side].BeyondFront(p.Cell)) &&
                troops.Select(p=>p.Cell).Distinct().Count()==troops.Length,
                $"Rückzug in Deckung · {side} · "+string.Join(" ",troops.Select(p=>
                    $"{p.Kind} {p.Cell}>{p.Target} B{p.ReservedBunker} {view.Stance(p)}")));
        }
        Step(game,120);
        CheckCover();
        game.RetreatAll(side);
        Step(game,120);
        CheckCover();
        int sheltered=Group().First(p=>p.Underground(game.Tick)).Id;
        Require(game.Release(side,[sheltered])==1 && !Soldier(sheltered).Underground(game.Tick),
            "Freigabe im Rückzugsbunker");
        Step(game,80);
        Require(Group().Count(p=>p.Underground(game.Tick))==3,"Freier Bunkerplatz bleibt ungenutzt");
        int guard=game.Observe(side).Own.Single(p=>p.Cell==At(10,5)).Id;
        Require(game.Command(side,[guard],At(12,5))==null,"Grabenplatz für die Reserve räumen");
        Step(game,80);
        Require(Group().Any(p=>p.Cell==At(10,5) && p.Automatic?.Trench==true) &&
            Group().Count(p=>p.Underground(game.Tick))==3 &&
            Group().All(p=>p.Automatic?.Prone!=true),"Reserve rückt aus der Deckung nach");
        Add(game,Kind.Infantry,At(19,6),side.Other());
        game.Advance();
        Require(Group().All(p=>p.ReservedBunker==null),"Rückzugsbunker bei Feindannäherung räumen");

        // A reserve squad is already marching to a house when the owner
        // of the only trench reservation dies in the first exchange.
        var loss=Start(rows=>
        {
            rows[7][X(10)]='L';
            rows[7][X(8)]='#';
            rows[7][X(6)]='O';
        });
        int first=Add(loss,Kind.Infantry,At(15,7),side,1);
        int second=Add(loss,Kind.Pioneer,At(2,12),side);
        Add(loss,Kind.Nest,At(15,6),side.Other());
        Piece Survivor()=>loss.Observe(side).Own.Single(p=>p.Id==second);
        loss.RetreatAll(side);
        Require(Survivor().Entering && Survivor().Target==At(8,7) &&
            loss.Observe(side).Own.Single(p=>p.Id==first).Target==At(10,7),"Ausfall auf dem Anmarsch vorbereiten");
        loss.Advance();
        Require(loss.Observe(side).Own.All(p=>p.Id!=first),"Ausfall auf dem Anmarsch");
        Step(loss,Battle.TicksPerSecond);
        Require(Survivor().Target==At(10,7) && !Survivor().Entering,
            $"Verwaisten Grabenplatz noch unterwegs neu vergeben · {side} · {Survivor().Cell}>{Survivor().Target}");
        Step(loss,80);
        Require(Survivor().Cell==At(10,7) && Survivor().Automatic?.Trench==true,
            "Nachrücken in die frei gewordene Stellung");

        var buried=Start(rows=>
        {
            Trench(rows);
            rows[8][X(7)]='O';
        });
        var door=buried.Map.Bunkers.Single();
        int gun=Add(buried,Kind.Field,At(16,6),side.Other());
        Require(buried.Command(side.Other(),[gun],door)==null,"Bunker beschießen");
        Step(buried,1+Battle.WarningTicks+(Battle.BunkerProtection-1)*Kind.Field.Info().Cooldown);
        buried.StopBarrage(side.Other());
        foreach (var c in buried.Map.Board.Trenches) Add(buried,Kind.Infantry,c,side);
        int medic=Add(buried,Kind.Medic,At(9,6),side);
        Piece Nurse()=>buried.Observe(side).Own.Single(p=>p.Id==medic);
        buried.Order(side,[medic],OrderKind.Retreat);
        Step(buried,10);
        Require(Nurse().Underground(buried.Tick) && buried.Command(side.Other(),[gun],door)==null,
            "Rückzugsbunker vor Einsturz");
        Step(buried,1+Battle.WarningTicks);
        buried.StopBarrage(side.Other());
        Require(buried.Observe(side).Breaches.Contains(door) && Nurse().ReservedBunker==null,
            "Eingestürzten Bunker freigeben");
        Step(buried,50);
        Require(Nurse().Cell==At(7,8) && Nurse().Automatic is { Prone:false, AfterRetreat:true },
            "Nach dem Einsturz im Trichter Schutz suchen");

        // The only approach is through a manned ladder. The next squad
        // must leave the garrison in place and use the next available cover.
        var village=Start(rows=>
        {
            rows[7][X(10)]='L';
            rows[7][X(9)]='#';
            rows[7][X(8)]=rows[6][X(9)]=rows[8][X(9)]='T';
            rows[10][X(8)]='O';
        });
        int sentry=Add(village,Kind.Infantry,At(10,7),side);
        village.Order(side,[sentry],OrderKind.Hold);
        int officer=Add(village,Kind.Officer,At(14,7),side);
        village.Order(side,[officer],OrderKind.Retreat);
        Step(village,60);
        var tenant=village.Observe(side).Own.Single(p=>p.Id==officer);
        Require(tenant.Garrisoned && tenant.Cell==At(9,7) && tenant.CanRelease,
            $"Durch die bewachte Leiter ins Haus · {side} · {tenant.Cell}>{tenant.Target}");
        int engineer=Add(village,Kind.Pioneer,At(3,10),side);
        village.Order(side,[engineer],OrderKind.Retreat);
        Step(village,60);
        Require(village.Observe(side).Own.Single(p=>p.Id==engineer).Cell==At(8,10) &&
            village.Observe(side).Own.Single(p=>p.Id==sentry).Cell==At(10,7),
            "Besetztes Haus überspringen, Wache bleibt im Graben");

        var rubble=Start(rows=>
        {
            rows[7][X(10)]='L';
            rows[7][X(8)]='#';
            rows[7][X(6)]='O';
        });
        var house=At(8,7);
        int battery=Add(rubble,Kind.Field,At(15,7),side.Other());
        Require(rubble.Command(side.Other(),[battery],house)==null,"Leeres Haus beschießen");
        var field=Kind.Field.Info();
        Step(rubble,1+(Buildings.InitialHealth(house)-1)/field.Power*field.Cooldown);
        rubble.StopBarrage(side.Other());
        Add(rubble,Kind.Infantry,At(10,7),side);
        int runner=Add(rubble,Kind.Pioneer,At(2,14),side);
        rubble.Order(side,[runner],OrderKind.Retreat);
        Piece Pioneer()=>rubble.Observe(side).Own.Single(p=>p.Id==runner);
        Require(Pioneer().Entering && Pioneer().Target==house,"Haus vor dem Einsturz ansteuern");
        Step(rubble,Battle.WarningTicks);
        Require(rubble.Observe(side).Ruin(house) && !Pioneer().Entering && Pioneer().Target==At(6,7),
            "Einsturz während des Rückzugs löscht den Auftrag");
        Step(rubble,60);
        Require(Pioneer().Cell==At(6,7) && Pioneer().Withdrawing,"Ausweichziel nach Hauseinsturz");
    }
}
