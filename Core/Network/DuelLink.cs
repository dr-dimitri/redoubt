using System.Buffers.Binary;
using System.Buffers.Text;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Redoubt;

// A single invitation owns exactly one listener and at most one connection.
// No discovery, saved credentials, DNS, reconnection or optional plaintext mode.
public sealed class DuelLink : IDisposable
{
    public const int Port = 41916;
    public const int CodeLength = 43;
    private const int SecretSize = 16;
    private readonly TimeProvider clock;
    private readonly DuelTiming timing;
    private readonly byte[] challenge=new byte[34];
    private byte[] game=null!;
    private readonly CancellationTokenSource lifetime = new();
    private TcpListener? listener;
    private TcpClient? client;
    private NetworkStream? transport;
    private SslStream? tls;
    internal Func<Socket,NetworkStream> OpenStream { get; init; } = socket=>new(socket);
    private bool used;
    private bool confirming, confirmed;
    public string Code { get; private set; } = "";
    public IPAddress RemoteAddress => ((IPEndPoint)client!.Client.RemoteEndPoint!).Address;
    public DuelSettings Settings { get; private set; } = null!;
    public Side Player { get; private set; }
    internal int LocalPort => ((IPEndPoint)listener!.LocalEndpoint).Port;
    public bool ApprovalExpired => timing.Remaining<=TimeSpan.Zero;
    public bool Slow => timing.Slow;

    public DuelLink() : this(TimeProvider.System) { }
    internal DuelLink(TimeProvider clock)
    {
        this.clock=clock;
        timing=new(clock);
    }

    public Duel CreateDuel() => confirmed
        ? new(Settings,Player,BinaryPrimitives.ReadInt32LittleEndian(game))
        : throw new InvalidOperationException();

    public static bool ValidAddress(string address) =>
        IPAddress.TryParse(address,out var ip) && IsUnicast(ip) &&
        (ip.AddressFamily==AddressFamily.InterNetworkV6 || ip.ToString()==address);

    private static bool IsUnicast(IPAddress ip) => ip.AddressFamily==AddressFamily.InterNetwork
        ? ip.GetAddressBytes()[0] is >0 and <224
        : !ip.IsIPv4MappedToIPv6 && !ip.IsIPv6Multicast && !ip.Equals(IPAddress.IPv6Any);

    private void Begin()
    {
        if (used) throw new InvalidOperationException();
        used=true;
        lifetime.Token.ThrowIfCancellationRequested();
    }

    public Task InviteAsync(IPAddress local, DuelSettings settings) =>
        InviteAsync(local,settings,Port,DuelTiming.InviteLimit);

    internal async Task InviteAsync(IPAddress local,DuelSettings settings,int port,TimeSpan limit)
    {
        Begin();
        if (!IsUnicast(local)) throw new ArgumentException(nameof(local));
        using var key=ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request=new CertificateRequest("CN=Redoubt",key,HashAlgorithmName.SHA256);
        var now=DateTimeOffset.UtcNow;
        using var certificate=request.CreateSelfSigned(now.AddMinutes(-1),now.AddMinutes(5));
        // Schannel needs a temporary key container on Windows. Do not use
        // PersistKeySet. Disposing this certificate removes its private key.
        using var windowsCertificate=OperatingSystem.IsWindows() ? ForSchannel(certificate) : null;
        byte[] ticket=RandomNumberGenerator.GetBytes(2*SecretSize);
        certificate.GetCertHash(HashAlgorithmName.SHA256).AsSpan(0,SecretSize).CopyTo(ticket);
        try
        {
            listener=new TcpListener(local,port);
            listener.Start(1);
            Code=Base64Url.EncodeToString(ticket);
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            timeout.CancelAfter(limit);
            try { client=await listener.AcceptTcpClientAsync(timeout.Token).ConfigureAwait(false); }
            finally { listener.Stop(); }
            timeout.CancelAfter(DuelTiming.ExchangeLimit);
            await Authenticate(ticket,windowsCertificate ?? certificate,timeout.Token).ConfigureAwait(false);
            Settings=settings;
            Player=settings.Host;
            await tls!.WriteAsync(settings.Encode(),timeout.Token).ConfigureAwait(false);
            timing.Offered();
        }
        catch
        {
            Dispose();
            throw;
        }
        finally
        {
            Code="";
            CryptographicOperations.ZeroMemory(ticket);
        }
    }

    private static X509Certificate2 ForSchannel(X509Certificate2 certificate)
    {
        byte[] pfx=certificate.Export(X509ContentType.Pkcs12);
        try { return X509CertificateLoader.LoadPkcs12(pfx,null,X509KeyStorageFlags.UserKeySet); }
        finally { CryptographicOperations.ZeroMemory(pfx); }
    }

    public Task JoinAsync(string address,string code) => JoinAsync(address,code,Port);

    internal async Task JoinAsync(string address,string code,int port)
    {
        Begin();
        if (!ValidAddress(address) || code.Length!=CodeLength ||
            !Base64Url.IsValid(code,out int length) || length!=2*SecretSize)
            throw new ArgumentException("IP-Adresse oder Einmalcode ungültig");
        byte[] ticket=Base64Url.DecodeFromChars(code);
        try
        {
            var ip=IPAddress.Parse(address);
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            timeout.CancelAfter(DuelTiming.ExchangeLimit);
            client=new TcpClient(ip.AddressFamily);
            await client.ConnectAsync(ip,port,timeout.Token).ConfigureAwait(false);
            await Authenticate(ticket,null,timeout.Token).ConfigureAwait(false);
            byte[] data=new byte[DuelSettings.Length];
            await tls!.ReadExactlyAsync(data,timeout.Token).ConfigureAwait(false);
            Settings=DuelSettings.Decode(data);
            Player=Settings.Host.Other();
            timing.Offered();
        }
        catch
        {
            Dispose();
            throw;
        }
        finally { CryptographicOperations.ZeroMemory(ticket); }
    }

    // One half of the out-of-band ticket pins the fresh certificate. The other
    // half is an independent 128-bit secret. Limit exposure of the TLS server
    // to unauthenticated callers and require a separate proof *inside* TLS:
    // relaying the first response cannot authorize a different connection.
    private async Task Authenticate(byte[] ticket,X509Certificate2? certificate,CancellationToken cancel)
    {
        bool host=certificate!=null;
        client!.NoDelay=true;
        var stream=transport=OpenStream(client.Client);
        // A v1 peer must fail before either side waits for a different offer format.
        challenge[0]=DuelSettings.Version;
        if (host)
        {
            RandomNumberGenerator.Fill(challenge.AsSpan(2));
            await stream.WriteAsync(challenge.AsMemory(2),cancel).ConfigureAwait(false);
        }
        else await stream.ReadExactlyAsync(challenge.AsMemory(2),cancel).ConfigureAwait(false);

        async Task Proof(Stream channel,byte stage)
        {
            challenge[1]=stage;
            byte[] mac=HMACSHA256.HashData(ticket.AsSpan(SecretSize),challenge);
            if (host)
            {
                byte[] response=new byte[mac.Length];
                await channel.ReadExactlyAsync(response,cancel).ConfigureAwait(false);
                if (!CryptographicOperations.FixedTimeEquals(mac,response)) throw new AuthenticationException();
            }
            else await channel.WriteAsync(mac,cancel).ConfigureAwait(false);
        }

        await Proof(stream,1).ConfigureAwait(false);
        tls=new SslStream(stream);
        const SslProtocols protocols=SslProtocols.Tls12 | SslProtocols.Tls13;
        if (host)
            await tls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
            {
                ServerCertificate=certificate, EnabledSslProtocols=protocols,
                AllowRenegotiation=false, AllowTlsResume=false
            },cancel).ConfigureAwait(false);
        else
            await tls.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
            {
                TargetHost="Redoubt", EnabledSslProtocols=protocols, AllowRenegotiation=false, AllowTlsResume=false,
                CertificateChainPolicy=new() { DisableCertificateDownloads=true, RevocationMode=X509RevocationMode.NoCheck },
                RemoteCertificateValidationCallback=(_,cert,_,_)=>cert!=null &&
                    CryptographicOperations.FixedTimeEquals(ticket.AsSpan(0,SecretSize),
                        cert.GetCertHash(HashAlgorithmName.SHA256).AsSpan(0,SecretSize))
            },cancel).ConfigureAwait(false);
        if (!tls.IsEncrypted || !tls.IsSigned || tls.NegotiatedCipherSuite is not
            (TlsCipherSuite.TLS_ECDHE_ECDSA_WITH_AES_128_GCM_SHA256 or
             TlsCipherSuite.TLS_ECDHE_ECDSA_WITH_AES_256_GCM_SHA384 or
             TlsCipherSuite.TLS_ECDHE_ECDSA_WITH_CHACHA20_POLY1305_SHA256 or
             TlsCipherSuite.TLS_AES_128_GCM_SHA256 or TlsCipherSuite.TLS_AES_256_GCM_SHA384 or
             TlsCipherSuite.TLS_CHACHA20_POLY1305_SHA256))
            throw new AuthenticationException();
        await Proof(tls,2).ConfigureAwait(false);
    }

    public async Task ConfirmAsync()
    {
        if (Settings==null || confirming) throw new InvalidOperationException();
        confirming=true;
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        try
        {
            var remaining=timing.Remaining;
            if (remaining<=TimeSpan.Zero) throw new TimeoutException();
            timeout.CancelAfter(remaining);
            await tls!.WriteAsync(new byte[]{1},timeout.Token).ConfigureAwait(false);
            byte[] consent=new byte[1];
            await tls.ReadExactlyAsync(consent,timeout.Token).ConfigureAwait(false);
            if (consent[0]!=1) throw new InvalidDataException();
            if (ApprovalExpired) throw new TimeoutException();

            timeout.CancelAfter(DuelTiming.ExchangeLimit);
            var offer=DuelCommitment.Offer(Settings,challenge.AsSpan(2));
            byte[] local=RandomNumberGenerator.GetBytes(DuelCommitment.Size);
            byte[] commitment=await CommitAsync(DuelCommitment.Seed(offer,Player,local),timeout.Token).ConfigureAwait(false);
            await tls.WriteAsync(local,timeout.Token).ConfigureAwait(false);
            byte[] remote=new byte[DuelCommitment.Size];
            await tls.ReadExactlyAsync(remote,timeout.Token).ConfigureAwait(false);
            game=DuelCommitment.Start(offer,Player,local,remote,commitment);
            confirmed=true;
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private async Task<byte[]> CommitAsync(byte[] digest,CancellationToken cancel)
    {
        await tls!.WriteAsync(digest,cancel).ConfigureAwait(false);
        byte[] commitment=new byte[DuelCommitment.Size];
        await tls.ReadExactlyAsync(commitment,cancel).ConfigureAwait(false);
        return commitment;
    }

    // Both phases share one deadline, including the reveal's length and body.
    internal async Task<byte[]> ExchangeAsync(byte[] outgoing)
    {
        if (!confirmed) throw new InvalidOperationException();
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        var start=clock.GetTimestamp();
        timeout.CancelAfter(timing.StepLimit);
        try
        {
            const int salt=DuelCommitment.SaltSize;
            var reveal=new byte[salt+outgoing.Length];
            RandomNumberGenerator.Fill(reveal.AsSpan(0,salt));
            outgoing.CopyTo(reveal,salt);
            var digest=DuelCommitment.Step(game,Player,reveal.AsSpan(0,salt),reveal.AsSpan(salt+2));
            var commitment=await CommitAsync(digest,timeout.Token).ConfigureAwait(false);
            await tls!.WriteAsync(reveal,timeout.Token).ConfigureAwait(false);
            byte[] header=new byte[salt+2];
            await tls.ReadExactlyAsync(header,timeout.Token).ConfigureAwait(false);
            int size=BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(salt));
            if (size is <4 or >DuelFrame.MaxBytes) throw new InvalidDataException();
            var data=new byte[size];
            await tls.ReadExactlyAsync(data,timeout.Token).ConfigureAwait(false);
            DuelCommitment.Verify(game,Player.Other(),header.AsSpan(0,salt),data,commitment);
            timing.Record(clock.GetElapsedTime(start));
            return data;
        }
        catch (OperationCanceledException ex) when (!lifetime.IsCancellationRequested)
        {
            Dispose();
            throw new TimeoutException("Wartezeit im Netzwerkspiel überschritten",ex);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        lifetime.Cancel();
        listener?.Stop();
        client?.Dispose();
        tls?.Dispose();
        transport?.Dispose();
        Code="";
    }
}
