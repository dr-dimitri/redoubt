namespace Redoubt;

// The numbers are part of the wire format. No side, path, text, script,
// resource, object type or arbitrary method name is accepted.
public enum PlayerAction
{
    Target, Order, Assist, Retreat, CeaseFire, Release, Dismantle,
    Build, Line, Posture, Bayonet, Autonomy, Succession, Train, Recruit,
    Cancel, Rally, Plan, Fill, Enlist, Detach, Defend, Tactic, Recall,
    Replace, Reinforce, Disband, Accept
}

public sealed record PlayerCommand(PlayerAction Action, int Value=0, int Option=0,
    int[]? Units=null, Cell? Point=null, Cell? End=null, PlatoonPlan? Plan=null)
{
    internal int[] Ids => Units ?? [];
    private int Id => Ids[0];
    internal int? EditedQueue => Action==PlayerAction.Cancel || Action==PlayerAction.Plan && Value!=0 ? Id : null;

    // Used for outgoing and incoming commands. Check the exact shape before
    // entering the simulation, including unused fields and enum ranges.
    internal bool Valid(Scenario map)
    {
        if (Value is <0 or >255 || Option is <0 or >255 ||
            Point is Cell p && !map.Board.Contains(p) || End is Cell e && !map.Board.Contains(e) ||
            End!=null && Point==null || Ids.Length>DuelFrame.MaxUnits ||
            Ids.Any(id=>id<0) || Ids.Distinct().Count()!=Ids.Length) return false;
        int cells=End!=null ? 2 : Point!=null ? 1 : 0;
        int count=Ids.Length;
        bool group=Value is >=1 and <=Platoon.PerSide;
        bool flag=Option<=1;
        bool plain=Value==0 && Option==0;
        if ((Action is PlayerAction.Plan or PlayerAction.Fill) != (Plan!=null) || Plan is { Valid:false })
            return false;
        if (Action is not (PlayerAction.Target or PlayerAction.Order or PlayerAction.Assist
            or PlayerAction.Build or PlayerAction.Line) && cells!=0) return false;
        return Action switch
        {
            PlayerAction.Target => count>0 && Value<=1 && Option==0 && cells<=1 && (Value==0 || cells==1),
            PlayerAction.Order => count>0 && (OrderKind)Value switch
            {
                OrderKind.Capture => cells==0 && Option<=map.Zones.Count,
                OrderKind.Patrol or OrderKind.FireLine => cells==2 && Option==0,
                OrderKind.Advance or OrderKind.Barrage or OrderKind.Ambush => cells==1 && Option==0,
                OrderKind.Assault => cells<=1 && Option==0,
                OrderKind.Attack or OrderKind.Retreat or OrderKind.Stop or OrderKind.Hold or OrderKind.Cover =>
                    cells==0 && Option==0,
                _ => false
            },
            PlayerAction.Assist => count>0 && cells==1 && (Kind)Value is Kind.Pioneer or Kind.Medic && Option==0,
            PlayerAction.Retreat => count==0 && plain,
            PlayerAction.CeaseFire => Value==(count==0 ? 0 : 1) && Option==0,
            PlayerAction.Release or PlayerAction.Enlist => count>0 && plain,
            PlayerAction.Dismantle => count==1 && plain,
            PlayerAction.Build => count==0 && cells==1 && Option==0 &&
                (Kind)Value is Kind.Nest or Kind.Balloon or Kind.Factory or Kind.Barracks or Kind.Airfield or Kind.Biplane,
            PlayerAction.Line => count==0 && cells==2 && Option==0 && ((Kind)Value).Barrier(),
            PlayerAction.Posture => count>0 && Option==0 && (Posture)Value is Posture.Auto or Posture.Kneel or Posture.Prone,
            PlayerAction.Bayonet => count>0 && Value<=1 && Option==0,
            PlayerAction.Autonomy => Option==0 && (Value==0 ? count>0 : Enum.IsDefined((Autonomy)(Value-1))),
            PlayerAction.Succession => count==0 && Option==0 && Enum.IsDefined((Succession)Value),
            PlayerAction.Train => count==1 && Option is 1 or 5 or 10 &&
                (((Kind)Value).Trained() || ((Kind)Value).Artillery()),
            PlayerAction.Recruit => count==1 && Option is >=1 and <=Platoon.Limit &&
                PlatoonPlan.Types.Contains((Kind)Value),
            PlayerAction.Cancel => count==1 && flag,
            PlayerAction.Rally => count==1 && Enum.IsDefined((RallyMode)Value) && Option==0,
            PlayerAction.Plan => count==1 && Option==0,
            PlayerAction.Fill => count==1 && plain,
            PlayerAction.Detach => group && count>0 && Option==0,
            PlayerAction.Tactic => group && count==0 && Enum.IsDefined((MarchTactic)Option),
            PlayerAction.Defend or PlayerAction.Recall or PlayerAction.Disband => group && count==0 && Option==0,
            PlayerAction.Replace => group && count==1 && Option==0,
            PlayerAction.Reinforce => group && count==0 && flag,
            PlayerAction.Accept => group && count==1 && Option<=Platoon.PerSide,
            _ => false
        };
    }

    internal string? Execute(Session actor)
    {
        var battle=actor.Match;
        var side=actor.Player;
        switch (Action)
        {
            case PlayerAction.Target: return actor.Command(Point,Value==1);
            case PlayerAction.Order: return actor.Order(Ids,(OrderKind)Value,Option==0 ? null : Option-1,Point,End);
            case PlayerAction.Assist: return actor.Assist((Kind)Value,Point!.Value);
            case PlayerAction.Retreat: return actor.RetreatAll();
            case PlayerAction.CeaseFire: return actor.StopBarrage(Value==1);
            case PlayerAction.Release: return $"Freigegeben   ·   {actor.Release()}";
            case PlayerAction.Dismantle: return actor.DismantleSelected();
            case PlayerAction.Build: return battle.Build(side,(Kind)Value,Point!.Value);
            case PlayerAction.Line: return battle.OrderLine(side,(Kind)Value,Point!.Value,End!.Value);
            case PlayerAction.Posture: return battle.SetPosture(side,Ids,(Posture)Value);
            case PlayerAction.Bayonet: return battle.SetBayonet(side,Ids,Value==1);
            case PlayerAction.Autonomy: return battle.SetAutonomy(side,Value==0 ? null : (Autonomy)(Value-1),
                Units is {Length:>0} ? Units : null);
            case PlayerAction.Succession: battle.SetSuccession(side,(Succession)Value); return null;
            case PlayerAction.Train: return battle.Train(side,Id,(Kind)Value,Option);
            case PlayerAction.Recruit: return battle.TrainForOfficer(side,Id,(Kind)Value,Option);
            case PlayerAction.Cancel: return battle.CancelTraining(side,Id,Value,Option==1) ? null : "Auftrag nicht verfügbar";
            case PlayerAction.Rally: return battle.SetRally(side,Id,(RallyMode)Value);
            case PlayerAction.Plan: return battle.PlanOfficer(side,Id,Plan!,Value==0 ? null : Value-1);
            case PlayerAction.Fill: return battle.FillPlatoon(side,Id,Plan!);
            case PlayerAction.Enlist: return battle.Enlist(side,Ids);
            case PlayerAction.Detach: return battle.Detach(side,Value,Ids);
            case PlayerAction.Defend:
                // The UI can only defend the officer's current position.
                var view=actor.View;
                int? leader=view.Platoons.FirstOrDefault(g=>g.Number==Value)?.Leader;
                var officer=view.Own.FirstOrDefault(p=>p.Id==leader);
                return officer==null ? "Zuerst einen Offizier zuweisen" :
                    battle.DirectPlatoon(side,Value,Mission.Defend,officer.Cell);
            case PlayerAction.Tactic: return battle.SetTactic(side,Value,(MarchTactic)Option);
            case PlayerAction.Recall: return battle.RecallScreen(side,Value);
            case PlayerAction.Replace: return battle.ReplaceOfficer(side,Value,Id);
            case PlayerAction.Reinforce: return battle.Reinforce(side,Value,Option==1);
            case PlayerAction.Disband: return battle.Disband(side,Value);
            case PlayerAction.Accept: return battle.AcceptOffer(side,Value,new(Id,Option==0 ? null : Option));
            default: throw new InvalidDataException();
        }
    }
}

public sealed partial class Session
{
    internal Duel? Network { get; init; }
    public string? Submit(PlayerCommand input) => Network==null ? input.Execute(this) : Network.Queue(input);
}
