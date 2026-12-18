using Godot;
using Redoubt;
using System;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using RandomNumberGenerator = System.Security.Cryptography.RandomNumberGenerator;

public partial class Lobby
{
    private Button network=null!;
    private readonly Panel pairing=new() { Visible=false };
    private readonly OptionButton interfaces=new();
    private readonly LineEdit address=new() { PlaceholderText="IPv4 oder IPv6", MaxLength=64 };
    private readonly LineEdit ticket=new() { PlaceholderText="Einmalcode eingeben oder einfügen", MaxLength=64, Secret=true };
    private readonly Label connectionStatus=new();
    private readonly Label connectionDetails=new();
    private readonly Control connectionForm=new();
    private readonly LineEdit invitation=new() { Editable=false, SelectAllOnFocus=true };
    private Button accept=null!, cancel=null!, invite=null!, join=null!;
    private DuelLink? link;
    private ulong approvalDeadline;

    private static string GameType(DuelMode mode) => mode switch
    {
        DuelMode.Front=>"Wechselnde Front", DuelMode.Trenches=>"Grabenherrschaft", _=>"HQ-Gefecht"
    };
    private DuelMode SelectedMode => moving ? DuelMode.Front : trenches ? DuelMode.Trenches : DuelMode.Headquarters;

    private void SetupNetwork()
    {
        network=Choice("1 gegen 1",917,697,155,OpenNetwork);
        network.Size=new(155,60);
        network.TooltipText="Über das Netzwerk einladen oder beitreten";
        network.AddThemeStyleboxOverride("normal",Box(new Color("405c52")));
        AddChild(pairing);
        pairing.SetAnchorsAndOffsetsPreset(LayoutPreset.Center);
        pairing.OffsetLeft=-424; pairing.OffsetRight=424;
        pairing.OffsetTop=-281; pairing.OffsetBottom=281;
        pairing.AddThemeStyleboxOverride("panel",Box(ink,1));

        void Place(Control parent,Control item,int x,int y,int width,int height,int size=17)
        {
            parent.AddChild(item);
            item.Position=new(x,y);
            item.Size=new(width,height);
            item.AddThemeFontSizeOverride("font_size",size);
        }
        void Caption(Control parent,string text,int x,int y,int size,Color color)
        {
            var label=new Label { Text=text };
            label.AddThemeColorOverride("font_color",color);
            Place(parent,label,x,y,760,34,size);
        }
        Button ButtonAt(Control parent,string text,int x,int y,int width,Action run,bool primary=false)
        {
            var button=new Button { Text=text,MouseDefaultCursorShape=CursorShape.PointingHand };
            Place(parent,button,x,y,width,46);
            button.AddThemeStyleboxOverride("normal",Box(primary ? accent : new Color("405452")));
            button.AddThemeColorOverride("font_color",primary ? ink : light);
            button.AddThemeColorOverride("font_focus_color",primary ? ink : light);
            button.AddThemeStyleboxOverride("focus",Box(Colors.Transparent,2));
            button.Pressed+=run;
            return button;
        }
        Caption(pairing,"REDOUBT     /     NETZWERK",40,21,14,accent);
        Caption(pairing,"1 gegen 1",39,54,30,light);
        Caption(pairing,$"Direkte Verbindung über TCP {DuelLink.Port}   ·   Nur mit einer vertrauten Person spielen",40,99,16,paper);
        Place(pairing,connectionDetails,40,143,768,58,18);
        connectionDetails.AddThemeColorOverride("font_color",light);
        Place(pairing,connectionForm,40,216,768,194);
        Caption(connectionForm,"Einladen",0,0,20,accent);
        Caption(connectionForm,"Beitreten",380,0,20,accent);
        Caption(connectionForm,"Eigene IP-Adresse wählen",0,40,15,paper);
        Place(connectionForm,interfaces,0,78,339,41,16);
        interfaces.FitToLongestItem=false;
        Place(connectionForm,address,380,37,388,39,16);
        Place(connectionForm,ticket,380,83,388,39,16);
        invite=ButtonAt(connectionForm,"Einladung öffnen",0,138,339,()=>Connect(true),true);
        join=ButtonAt(connectionForm,"Verbindung anfragen",380,138,388,()=>Connect(false));
        Place(pairing,invitation,40,245,768,54,21);
        Place(pairing,connectionStatus,40,418,770,58,16);
        connectionStatus.AddThemeColorOverride("font_color",paper);
        accept=ButtonAt(pairing,"Partie bestätigen",40,482,266,Approve,true);
        cancel=ButtonAt(pairing,"Zurück   Esc",626,482,182,CloseNetwork);
    }

    private void OpenNetwork()
    {
        panel.Hide();
        pairing.Show();
        interfaces.Clear();
        try
        {
            var local=NetworkInterface.GetAllNetworkInterfaces()
                .Where(n=>n.OperationalStatus==OperationalStatus.Up)
                .SelectMany(n=>n.GetIPProperties().UnicastAddresses).Select(a=>a.Address)
                .Where(ip=>!IPAddress.IsLoopback(ip) && DuelLink.ValidAddress(ip.ToString()))
                .Distinct().OrderBy(ip=>ip.AddressFamily!=AddressFamily.InterNetwork);
            foreach (var ip in local) interfaces.AddItem(ip.ToString());
        }
        catch (NetworkInformationException) { }
        invite.Disabled=interfaces.ItemCount==0;
        ResetNetwork(invite.Disabled ? "Keine Netzwerkschnittstelle zum Einladen gefunden." :
            "Öffne eine Einladung für zwei Minuten oder gib IP-Adresse und Einmalcode ein.");
        cancel.GrabFocus();
    }

    private void ResetNetwork(string status)
    {
        link?.Dispose();
        link=null;
        approvalDeadline=0;
        address.Text="";
        ticket.Text="";
        invitation.Text="";
        invitation.Hide();
        accept.Hide();
        connectionForm.Show();
        cancel.Text="Zurück   Esc";
        connectionDetails.Text=$"Deine Einladung   ·   {Map.Name}   /   {GameType(SelectedMode)}\nDu spielst für {Map.Unit(side)}.";
        connectionStatus.Text=status;
    }

    private void CloseNetwork()
    {
        ResetNetwork("");
        pairing.Hide();
        panel.Show();
        network.GrabFocus();
    }

    private async void Connect(bool host)
    {
        if (link!=null || !pairing.Visible) return;
        string ip=host ? interfaces.GetItemText(interfaces.Selected) : address.Text.Trim();
        if (!DuelLink.ValidAddress(ip) || !host && ticket.Text.Trim().Length!=DuelLink.CodeLength)
        {
            connectionStatus.Text="Prüfe die IP-Adresse und den vollständigen Einmalcode mit 43 Zeichen.";
            return;
        }
        var attempt=link=new DuelLink();
        connectionForm.Hide();
        cancel.Text="Abbrechen   Esc";
        cancel.GrabFocus();
        try
        {
            if (host)
            {
                var opening=attempt.InviteAsync(IPAddress.Parse(ip),
                    new(location,SelectedMode,side,RandomNumberGenerator.GetInt32(int.MaxValue)));
                invitation.Text=attempt.Code;
                invitation.Show();
                connectionDetails.Text=$"Deine IP-Adresse   ·   {ip}\nEinmalcode   ·   Zum Kopieren markieren";
                connectionStatus.Text="Warte bis zu zwei Minuten auf einen Gast.\nTeile den Code nur über einen vertraulichen Weg mit deinem Gegenüber.";
                await opening;
            }
            else
            {
                connectionDetails.Text=$"Anfrage an {ip}";
                connectionStatus.Text="Einladung und Zertifikat werden geprüft …";
                var joining=attempt.JoinAsync(ip,ticket.Text.Trim());
                ticket.Text="";
                await joining;
            }
            if (link!=attempt) return;
            invitation.Text="";
            invitation.Hide();
            var setup=attempt.Settings;
            connectionDetails.Text=$"{setup.Map.Name}   /   {GameType(setup.Mode)}\nDu spielst für {setup.Map.Unit(attempt.Player)}.";
            connectionStatus.Text="Prüfe die Gegenstelle. Erst wenn beide bestätigen, beginnt die Partie.\nDie Spielzeit läuft auch bei offenen Menüs weiter.";
            invitation.Text=attempt.RemoteAddress.ToString();
            invitation.Show();
            accept.Show();
            approvalDeadline=Time.GetTicksMsec()+120_000;
            WakeDisplay();
        }
        catch (Exception)
        {
            if (link==attempt) ResetNetwork("Einladung abgelaufen oder Verbindung fehlgeschlagen.\nPrüfe IP, Port, Code und Spielversion und erstelle eine neue Einladung.");
        }
    }

    private async void Approve()
    {
        if (link is not { } attempt || !accept.Visible || Time.GetTicksMsec()>=approvalDeadline) return;
        approvalDeadline=0;
        accept.Hide();
        cancel.GrabFocus();
        connectionStatus.Text="Warte auf die Bestätigung der anderen Seite …";
        try { await attempt.ConfirmAsync(); }
        catch (Exception)
        {
            if (link==attempt) ResetNetwork("Die Gegenstelle hat die Partie nicht bestätigt. Verbindung geschlossen.");
            return;
        }
        if (link!=attempt) return;
        link=null;
        invitation.Text="";
        address.Text="";
        pairing.Hide();
        Launch(null,connection:attempt);
    }
}
