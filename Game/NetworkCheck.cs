#if DEBUG
using Godot;
using Redoubt;
using System;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Side = Redoubt.Side;

// Only the editor and debug exports can run this loopback test.
public partial class Lobby
{
    private async Task CheckNetwork()
    {
        async Task Until(Func<bool> done,string phase)
        {
            ulong start=Time.GetTicksMsec();
            while (!done())
            {
                if (Time.GetTicksMsec()-start>15000) throw new Exception("Zeitüberschreitung · "+phase);
                await Frame();
            }
        }

        try
        {
            await Frame();
            if (OS.GetCmdlineUserArgs().Contains("--migrationstest"))
            {
                Require(sounds.Levels[(int)Sound.Master]==23 &&
                    !FileAccess.FileExists("user://nicht-uebernehmen.txt"),"Übernahme in den App-Container");
                GD.Print("MIGRATION OK");
            }
            foreach (bool hosting in new[]{true,false})
            {
                SetMode(hosting ? 0 : 1);
                Click(network.GetGlobalRect().GetCenter());
                await Frame();
                Require(pairing.Visible && link==null,"Unbeabsichtigte Verbindung");
                using var other=new DuelLink();
                if (hosting)
                {
                    interfaces.Clear();
                    interfaces.AddItem("127.0.0.1");
                    invite.Disabled=false;
                    Click(invite.GetGlobalRect().GetCenter());
                    Require(invitation.Text.Length==DuelLink.CodeLength,"Einladung fehlt");
                    await other.JoinAsync("127.0.0.1",invitation.Text);
                }
                else
                {
                    var waiting=other.InviteAsync(IPAddress.Loopback,new(1,DuelMode.Front,Side.Blue));
                    address.Text="127.0.0.1";
                    ticket.Text=other.Code;
                    Click(join.GetGlobalRect().GetCenter());
                    await waiting;
                }
                await Until(()=>accept.Visible,"Freigabe");
                Require(game==null && ticket.Text=="" && invitation.Text=="127.0.0.1","Gegenstelle bestätigen");
                var agreed=other.ConfirmAsync();
                await Frame();
                Require(game==null && !agreed.IsCompleted,"Beitritt ohne Bestätigung");
                Click(accept.GetGlobalRect().GetCenter());
                await agreed;
                await Until(()=>game!=null,"Start");
                var active=game!;
                var opponent=other.CreateDuel();
                Require(active.Current.Match.Seed==opponent.Session.Match.Seed,"Gemeinsamer Startwert");
                Require(active.Player==other.Player.Other() && active.Location==other.Settings.Map &&
                    active.FrontMode==!hosting && !active.Current.Match.Paused,"Netzwerkspiel gestartet");
                Press(Key.Q);
                Press(Key.Z);
                Press(Key.R);
                Press(Key.F3);
                Require(!active.ConfirmingRestart && active.Player!=other.Player,"Neustart oder Seitenwechsel");
                Press(Key.F2);
                for (int tick=1;tick<=18;tick++)
                {
                    if (tick==3) { Press(Key.Escape); Press(Key.F1); }
                    if (tick==5) { Press(Key.Escape); Press(Key.Escape); }
                    if (tick==7) Press(Key.Escape);
                    bool advanced=false;
                    await Until(()=>(advanced=advanced || opponent.TryStep(other)) &&
                        active.Current.Match.Tick==tick,"Schritt "+tick);
                    Require(!active.Current.Match.Paused && active.Current.View.Supply==
                        opponent.Session.Match.Observe(active.Player).Supply,"Gleichschritt");
                    if (tick==1)
                        Require(active.Current.View.Own.Any(p=>p.Assignment!=null || p.Target!=null),"Einnahme per Z");
                }
                other.Dispose();
                await Until(()=>active.Current.Match.Paused,"Verbindungsabbruch");
                await Frame();
                Click(active.DialogButton("Zur Auswahl"));
                await Until(()=>game==null,"Rückkehr");
                await Frame();
                Require(!pairing.Visible && link==null,"Automatischer Neuaufbau");
            }
            GD.Print("NETZWERK OK");
            GetTree().Quit();
        }
        catch (Exception ex)
        {
            GD.PrintErr(ex);
            GetTree().Quit(1);
        }
    }
}
#endif
