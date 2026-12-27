using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Rovunet.Platform;

static class LocalHttps
{
    // One ephemeral CA in this handler only. No Keychain write and no validation callback.
    public static async Task Exercise(int proxy,Action<bool,string> check)
    {
        using var limit=new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var ct=limit.Token;
        var now=DateTimeOffset.UtcNow;
        using var rootKey=RSA.Create(2048);
        var ca=new CertificateRequest("CN=Loopback fixture root",rootKey,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
        ca.CertificateExtensions.Add(new X509BasicConstraintsExtension(true,false,0,true));
        ca.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign,true));
        using var root=ca.CreateSelfSigned(now.AddDays(-1),now.AddDays(1));
        using var leafKey=RSA.Create(2048);
        var leaf=new CertificateRequest("CN=localhost",leafKey,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
        var names=new SubjectAlternativeNameBuilder();names.AddIpAddress(IPAddress.Loopback);
        leaf.CertificateExtensions.Add(names.Build());
        leaf.CertificateExtensions.Add(new X509BasicConstraintsExtension(false,false,0,true));
        leaf.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection(){new Oid("1.3.6.1.5.5.7.3.1")},false));
        using var signed=leaf.Create(root,now.AddHours(-1),now.AddHours(1),RandomNumberGenerator.GetBytes(16).AsSpan());
        using var cert=signed.CopyWithPrivateKey(leafKey);
        using var server=new TcpListener(IPAddress.Loopback,0);server.Start();
        int port=((IPEndPoint)server.LocalEndpoint).Port;
        var bytes=RandomNumberGenerator.GetBytes(128*1024);
        var response=Task.Run(async()=>{
            using var peer=await server.AcceptTcpClientAsync(ct);
            using var ssl=new SslStream(peer.GetStream(),false);
            await ssl.AuthenticateAsServerAsync(new SslServerAuthenticationOptions{ServerCertificate=cert},ct);
            using var reader=new StreamReader(ssl,Encoding.ASCII,leaveOpen:true);
            string? method=await reader.ReadLineAsync(ct);
            if(method!="GET /check HTTP/1.1")throw new IOException("unexpected test route");
            while((await reader.ReadLineAsync(ct)) is {Length:>0}){}
            await ssl.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Length: {bytes.Length}\r\nConnection: close\r\n\r\n"),ct);
            await ssl.WriteAsync(bytes,ct);
        });
        using var handler=MacTunHttp.Handler(proxy,false,"",TimeSpan.FromSeconds(5));
        Uri url=new($"https://127.0.0.1:{port}/check");
        check(handler.UseProxy&&handler.Proxy?.GetProxy(url)?.Port==proxy&&!handler.Proxy.IsBypassed(url),"HTTPS-no-loopback-proxy-bypass");
        handler.SslOptions.CertificateChainPolicy=new X509ChainPolicy{
            TrustMode=X509ChainTrustMode.CustomRootTrust,CustomTrustStore={root},
            DisableCertificateDownloads=true,RevocationMode=X509RevocationMode.NoCheck
        };
        using var http=new HttpClient(handler);
        var body=await http.GetByteArrayAsync(url,ct);
        await response;
        check(body.Length==bytes.Length&&SHA256.HashData(body).SequenceEqual(SHA256.HashData(bytes)),"VLESS-loopback-HTTPS-128KiB-exact-body");
    }
}
