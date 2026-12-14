using Godot;
using Redoubt;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Side = Redoubt.Side;

public partial class Main
{
    // Review the same models used during play in a close orthographic view.
    private async Task CaptureGarrison(string output, bool film)
    {
        SetProcess(false);
        hud.Hide();
        camera.Near = 1;
        camera.Far = 19;
        int frames = 0;
        foreach (var (side,x,name) in new[] {
            (Side.Blue,17,"Alliierte"), (Side.Gold,19,"Deutsches-Reich"), (Side.Blue,18,"Scheune") })
        {
            if (film && name == "Scheune")
                continue;
            troops.Reset();
            var site = new Cell(x,12);
            var target = site with { Y = site.Y+3 };
            var initial = session.Match.Observe(side);
            var man = new Piece(41,side,Kind.Infantry,site,Kind.Infantry.Info().Health);
            for (int tick = 0; tick < 30; tick++)
            {
                bool collapsed = tick >= 21;
                int hp = tick < 9 ? 150 : tick < 15 ? 110 : tick < 18 ? 79 : collapsed ? 0 : 42;
                int last = tick is >= 4 and < 13 ? 4 : tick >= 13 ? 13 : -100;
                var unit = man with { Garrisoned = !collapsed, LastAttack = last,
                    Health = collapsed ? man.Health-Buildings.CollapseDamage(man.Stats.Health) : man.Health };
                view = initial with
                {
                    Own = [unit], Contacts = [], Tick = tick,
                    Houses = new Dictionary<Cell,int> { [site]=hp },
                    Impacts = tick == last ? [new(site,target,Kind.Infantry,false)] : []
                };
                for (int i=0; i<6; i++)
                {
                    float t = (6*tick+i)/179f;
                    float drop = Mathf.SmoothStep(.50f,.84f,t);
                    float yaw = (side == Side.Blue ? 1 : -1)*(film ? .46f-.58f*t : .244f);
                    var center = new Vector3(x,view.Ground(site)+.45f-drop*.21f,12.074f);
                    camera.Size = film ? 1.3f-.43f*Mathf.Sin(t*Mathf.Pi) : 1.313f;
                    camera.Position = center+new Vector3(Mathf.Sin(yaw)*8,2.1f+drop*2,Mathf.Cos(yaw)*8);
                    camera.LookAt(center);
                    troops.Update(view,true,1f/24f,1);
                    if (film)
                        await SaveFilmFrame($"{output}/Besetzung-{frames++:D4}.jpg");
                    else if (tick == 4 && i == 1 || i==5 && tick is 2 or 5 or 14 or 29)
                        await SaveFigures(output,$"Besetzung-{name}-{tick}");
                }
            }
        }
        GD.Print($"BESETZUNG OK   {frames} Filmbilder");
    }
}
