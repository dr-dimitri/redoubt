namespace Redoubt;

public sealed partial class Battle
{
    // In the authored deployments 0/1 are the two HQs, 2 is the
    // principal participant. Extra participants follow in deployment order.
    internal void PrepareExercise(Lesson lesson)
    {
        static void Check(string? error)
        {
            if (error!=null) throw new InvalidOperationException(error);
        }
        var s=lesson.Start;
        var plan=lesson.Plan!;
        var side=s.Side;
        bool variable=s.Mode==LessonMode.Challenge;
        switch (s.Id)
        {
            case LessonBook.Passage:
            case LessonBook.Bounds:
                Check(Enlist(side,Enumerable.Range(2,1+MarchReport.Squads)));
                Order(side.Other(),pieces.Values.Where(p=>p.Side!=side && p.Kind.GroundTroop())
                    .Select(p=>p.Id),OrderKind.Hold);
                break;
            case LessonBook.Drum:
                if (s.Mode!=LessonMode.Guided) breaches.Add(plan.First);
                if (variable)
                    Order(side,[4],OrderKind.Barrage,point:plan.First);
                break;
            case LessonBook.Hide:
                Order(side,[2],OrderKind.Hold);
                Order(side.Other(),[3],OrderKind.Hold);
                break;
            case LessonBook.Mass when !s.Unbound:
                int size=1+LessonBook.MassStrength(s);
                for (int i=0;i<3;i++)
                    Check(Enlist(side,Enumerable.Range(2+i*size,size)));
                break;
            case LessonBook.Race when variable:
                captures[2]=new(side,(4+s.Seed%4)*TicksPerSecond,false);
                break;
            case LessonBook.Leader:
                Check(Enlist(side,[2,3,4,5]));
                Check(DirectPlatoon(side,1,Mission.Position,plan.First));
                Order(side,[3],OrderKind.Stop);
                pieces.Remove(2,out var leader);
                LostMember(leader!);
                break;
            case LessonBook.Release when variable:
                Check(SetAutonomy(side,Autonomy.Manual,[3]));
                Order(side,[2],OrderKind.Stop);
                Order(side,[3],OrderKind.Hold);
                int x=side==Side.Blue ? 17 : 58;
                Order(side,[4],OrderKind.Patrol,point:new(x,21),end:new(x,25));
                break;
            case LessonBook.Aid:
                for (int id=3;id<=5;id++)
                {
                    var p=pieces[id];
                    pieces[id]=p with { Health=InitialHealth(s,id,p.Stats.Health) };
                    Order(side,[id],OrderKind.Stop);
                }
                break;
        }
    }

    internal static int InitialHealth(LessonStart start,int id,int maximum) =>
        maximum/2+6*(id-4)-(start.Mode==LessonMode.Challenge ? start.Seed%17+6 : 0);
}
