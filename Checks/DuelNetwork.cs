using System.Net;
using System.Net.Sockets;
using System.Security.Authentication;
using Redoubt;

internal static class DuelNetwork
{
    private sealed class Meter(Socket socket) : NetworkStream(socket)
    {
        internal long Sent { get; private set; }

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> data,CancellationToken cancel=default)
        {
            Sent+=data.Length;
            return base.WriteAsync(data,cancel);
        }
    }

    private static void Require(bool ok,string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
    }

    private static async Task Rejected(Task task)
    {
        try { await task.WaitAsync(TimeSpan.FromSeconds(12)); }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or SocketException
            or ObjectDisposedException or AuthenticationException or InvalidDataException) { return; }
        throw new InvalidOperationException("Verbindung unerwartet angenommen");
    }

    internal static async Task Run()
    {
        var settings=new DuelSettings(1,DuelMode.Front,Side.Gold,1916);
        var loop=IPAddress.Loopback;
        Meter aMeter=null!,bMeter=null!;
        using var host=new DuelLink { OpenStream=s=>aMeter=new(s) };
        using var guest=new DuelLink { OpenStream=s=>bMeter=new(s) };
        var invitation=host.InviteAsync(loop,settings,0,TimeSpan.FromSeconds(15));
        if (invitation.IsCompleted) await invitation;
        var code=host.Code;
        int port=host.LocalPort;
        var joining=guest.JoinAsync(loop.ToString(),code,port);
        await Task.WhenAll(invitation,joining);
        Require(host.Code=="" && guest.Settings==settings && guest.Player==Side.Blue,"Einladung");
        var first=host.ConfirmAsync();
        Require(!first.IsCompleted,"Einseitiger Start");
        await Task.WhenAll(first,guest.ConfirmAsync());
        long Total() => aMeter.Sent+bMeter.Sent;
        Console.WriteLine($"Verbindungsaufbau · {Total()} B über TCP");
        foreach (bool active in new[]{false,true})
        {
            long start=Total();
            for (int tick=0;tick<240;tick++)
            {
                byte[] frame=DuelFrame.Encode(tick,0,active && tick%4==0 ?
                    [new(PlayerAction.Target,Units:[1,150],Point:new(5,6))] : []);
                var packets=await Task.WhenAll(host.ExchangeAsync(frame),guest.ExchangeAsync(frame));
                Require(packets.All(bytes=>bytes.SequenceEqual(frame.Skip(2))),"TLS-Rundlauf");
            }
            Console.WriteLine($"60 s mit TLS · {(active ? "aktiv" : "Leerlauf")} · {Total()-start} B über TCP");
        }
        using var extra=new DuelLink();
        await Rejected(extra.JoinAsync(loop.ToString(),code,port));
        await PlayToEnd(host,guest);
        guest.Dispose();
        await Rejected(host.ExchangeAsync([4,0,0,0,0,0]));

        foreach (int i in new[]{0,30})
        {
            using var a=new DuelLink();
            using var b=new DuelLink();
            var waiting=a.InviteAsync(loop,settings,0,TimeSpan.FromSeconds(15));
            string changed=a.Code[..i]+(a.Code[i]=='A' ? 'B' : 'A')+a.Code[(i+1)..];
            await Task.WhenAll(Rejected(waiting),Rejected(b.JoinAsync(loop.ToString(),changed,a.LocalPort)));
            Require(a.Code=="","Einladung nach falschem Code noch gültig");
        }
        // An authenticated peer still has a hard limit on message sizes.
        using var sender=new DuelLink();
        using var receiver=new DuelLink();
        var local=Socket.OSSupportsIPv6 ? IPAddress.IPv6Loopback : loop;
        var offer=sender.InviteAsync(local,settings,0,TimeSpan.FromSeconds(15));
        await Task.WhenAll(offer,receiver.JoinAsync(local.ToString(),sender.Code,sender.LocalPort));
        await Task.WhenAll(sender.ConfirmAsync(),receiver.ConfirmAsync());
        var invalid=sender.ExchangeAsync([255,255]);
        await Rejected(receiver.ExchangeAsync([4,0,0,0,0,0]));
        try { await invalid; } catch (IOException) { }
        using var expired=new DuelLink();
        await Rejected(expired.InviteAsync(loop,settings,0,TimeSpan.FromMilliseconds(50)));
        using var cancelled=new DuelLink();
        var pending=cancelled.InviteAsync(loop,settings,0,TimeSpan.FromMinutes(1));
        cancelled.Dispose();
        await Rejected(pending);
        Console.WriteLine("Netzwerk · TLS, Einmalcode, Zertifikat, Zustimmung, Ablauf und Abbruch geprüft");
    }

    private static async Task PlayToEnd(DuelLink host,DuelLink guest)
    {
        var a=new Duel(host.Settings,host.Player);
        var b=new Duel(guest.Settings,guest.Player);
        var troops=b.Session.View.Own.Where(p=>p.Kind.GroundTroop()).Select(p=>p.Id).ToArray();
        for (int tick=0;tick<1300 && !a.Session.Ended;tick++)
        {
            if (tick==0 || tick==300)
                b.Session.Order(troops,OrderKind.Capture,tick==0 ? 1 : 0);
            var exchange=await Task.WhenAll(host.ExchangeAsync(a.Seal()),guest.ExchangeAsync(b.Seal()));
            a.Complete(exchange[0]);
            b.Complete(exchange[1]);
        }
        Require(a.Session.View.Outcome=="Niederlage" && b.Session.View.Outcome=="Sieg","Netzwerk-Sieg");
        await Task.WhenAll(a.ConfirmResultAsync(host),b.ConfirmResultAsync(guest));
    }
}
