using Redoubt;

internal static partial class PlatoonChecks
{
    private static void MixedOrders(Side side)
    {
        var game=Field();
        int leader=Add(game,Kind.Officer,new(10,9),side);
        int soldier=Add(game,Kind.Infantry,new(7,9),side);
        int medic=Add(game,Kind.Medic,new(9,8),side);
        int gun=Add(game,Kind.Field,new(5,9),side);
        int plane=Add(game,Kind.Biplane,new(4,4),side);
        Piece Unit(int id)=>game.Observe(side).Own.Single(p=>p.Id==id);
        Platoon Group()=>game.Observe(side).Platoons.Single();
        var goal=new Cell(11,7);
        Require(game.Enlist(side,[leader,soldier,medic])==null && game.Command(side,[plane],goal)==null &&
            game.Command(side,[gun],goal)==null,"Gemischte Auswahl vorbereiten");
        game.Order(side,[soldier],OrderKind.Hold);
        game.Order(side,[leader,gun],OrderKind.Advance,point:goal);
        Require(Group().Order?.Task==Mission.Position && Unit(leader).Target==null,"Geschütz ändert Zugmarsch");
        int[] all=[leader,soldier,medic,gun,plane];
        game.Order(side,all,OrderKind.Patrol,point:goal,end:new(18,9));
        Require(Group().Order?.Task==Mission.Patrol && Unit(soldier).CanRelease,"Patrouille löst Stellung");
        game.Order(side,all,OrderKind.Capture,0);
        Require(Group().Order?.Task==Mission.Capture && Unit(plane).Target==goal,"Einnahme stört Flugauftrag");
        game.Order(side,all,OrderKind.Retreat);
        Require(Group().Order?.Task==Mission.Retreat && Unit(medic).Assignment?.Kind==OrderKind.Retreat &&
            Unit(soldier).Assignment?.Kind==OrderKind.Hold && Unit(gun).Assignment is FireOrder &&
            Unit(plane).Target==null,"Rückzug übergeht Zugbindung, Feuerauftrag oder Rückflug");
        game.Order(side,[leader,medic,gun],OrderKind.Advance,point:goal);
        Require(Unit(medic).Assignment is MarchOrder && Unit(leader).Assignment is MarchOrder &&
            Unit(soldier).CanRelease,"Teilauswahl erteilt Zugauftrag");
    }

    private static void LocalRepair(Side side)
    {
        var game=Field();
        game.SetAutonomy(side,Autonomy.Support);
        int leader=Add(game,Kind.Officer,new(10,9),side);
        int pioneer=Add(game,Kind.Pioneer,new(7,9),side);
        int nest=Add(game,Kind.Nest,new(5,9),side,10);
        Piece Crew()=>game.Observe(side).Own.Single(p=>p.Id==pioneer);
        Require(game.Enlist(side,[leader,pioneer])==null &&
            game.DirectPlatoon(side,1,Mission.Defend,new(10,9))==null,"Örtliche Verteidigung vorbereiten");
        game.Advance();
        Require(Crew().Repairing==nest,"Keine Reparatur am Posten");
        int attacker=Add(game,Kind.Nest,new(7,8),side.Other());
        game.Advance();
        Require(Crew().Repairing==null && Crew().LastAttack==game.Tick,
            "Automatische Reparatur verdrängt Verteidigung des Postens");
        Require(game.Dismantle(side.Other(),attacker)==null,"Gegnerisches MG-Nest abbauen");
        game.Advance();
        Require(Crew().Repairing==nest,"Nach dem Gefecht fehlt die örtliche Reparatur");
        game.Order(side,[leader],OrderKind.Advance,point:new(23,9));
        Step(game,18);
        Require(Crew().Repairing==null && Crew().Cell.X>7 && Crew().Station!=null,
            "Automatische Reparatur hält Pionier beim Abmarsch zurück");
    }

    private static void RetreatPriority(Side side)
    {
        var game=Field();
        game.SetAutonomy(side,Autonomy.Support);
        int leader=Add(game,Kind.Officer,new(10,9),side);
        int pioneer=Add(game,Kind.Pioneer,new(7,9),side);
        int repair=Add(game,Kind.Pioneer,new(13,9),side);
        int warned=Add(game,Kind.Infantry,new(10,6),side);
        int held=Add(game,Kind.Infantry,new(10,12),side);
        int halted=Add(game,Kind.Medic,new(7,12),side);
        int patrol=Add(game,Kind.Sniper,new(13,12),side);
        int post=Add(game,Kind.Nest,new(5,9),side,100);
        var site=new Cell(14,9);
        int manual=Add(game,Kind.Nest,site,side,100);
        int gun=Add(game,Kind.Field,new(16,6),side.Other());
        Piece Unit(int id)=>game.Observe(side).Own.Single(p=>p.Id==id);
        Require(game.Enlist(side,[leader,pioneer,repair,warned,held,halted,patrol])==null &&
            game.DirectPlatoon(side,1,Mission.Defend,Unit(leader).Cell)==null &&
            game.Command(side,[repair],site)==null && game.Command(side.Other(),[gun],Unit(warned).Cell)==null,
            "Verteidigung mit Reparatur und Beschuss");
        game.Order(side,[held],OrderKind.Hold);
        game.Order(side,[halted],OrderKind.Stop);
        game.Order(side,[patrol],OrderKind.Patrol,point:new(13,12),end:new(18,12));
        game.Advance();
        Require(Unit(pioneer).Repairing==post && Unit(repair).RepairOrder==manual &&
            Unit(warned).Response is { Shell:true },"Örtliche Reaktionen vor dem Rückzug");
        int warning=Unit(warned).WarningUntil;
        game.Order(side,[leader],OrderKind.Retreat);
        Require(Unit(pioneer) is { Repairing:null, Assignment.Kind:OrderKind.Retreat } &&
            Unit(warned) is { Response:null, Assignment.Kind:OrderKind.Retreat } &&
            Unit(warned).WarningUntil==warning,"Automatik verhindert Zugrückzug");
        Require(Unit(repair).RepairOrder==manual && Unit(held).Assignment?.Kind==OrderKind.Hold &&
            Unit(halted).Halted && Unit(patrol).Assignment?.Kind==OrderKind.Patrol,
            "Rückzug verdrängt Einzelauftrag");
    }

    private static void TemporaryCover(Side side)
    {
        var house=Field(terrain:rows=>rows[9][10]='#');
        int command=Add(house,Kind.Officer,new(10,10),side);
        int guard=Add(house,Kind.Infantry,new(13,10),side);
        Require(house.Enlist(side,[command,guard])==null &&
            house.Command(side,[command],new(10,9),occupy:true)==null &&
            house.DirectPlatoon(side,1,Mission.Position,new(23,10))!=null,"Persönlichen Einzug übergangen");
        house.Order(side,[command],OrderKind.Cover);
        Require(house.DirectPlatoon(side,1,Mission.Position,new(23,10))==null,
            "Deckungssuche des Offiziers verhindert neuen Zugauftrag");

        foreach (bool officer in new[]{false,true})
        foreach (bool shell in new[]{false,true})
        {
            var game=Field(terrain:rows=>rows[9][10]='#');
            game.SetAutonomy(side,Autonomy.Protection);
            int leader=Add(game,Kind.Officer,new(officer ? 10 : 13,10),side);
            int soldier=Add(game,Kind.Infantry,new(officer ? 13 : 10,10),side);
            int id=officer ? leader : soldier;
            Piece Unit()=>game.Observe(side).Own.Single(p=>p.Id==id);
            Require(game.Enlist(side,[leader,soldier])==null,"Zug für Deckung");
            if (shell)
            {
                int gun=Add(game,Kind.Field,new(4,10),side.Other());
                Require(game.Command(side.Other(),[gun],Unit().Cell)==null,"Beschuss bei Haus");
                game.Advance();
                game.Dismantle(side.Other(),gun);
            }
            else game.Order(side,[id],OrderKind.Cover);
            game.Advance();
            Require(Unit().Garrisoned,"Haus nicht als Deckung genutzt");
            var goal=new Cell(23,10);
            Require(game.DirectPlatoon(side,1,Mission.Position,goal)==null,"Zugauftrag nach Deckung abgewiesen");
            Step(game,100);
            Require(!Unit().Garrisoned && Unit().Cell.Within(goal,Platoon.Radius),
                $"Haus blockiert Anschluss · {side} · Offizier {officer} · Beschuss {shell}");
        }
    }
}
