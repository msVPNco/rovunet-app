using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;

namespace Rovunet.Platform;

// RFC1928 data test. Only use the loopback relay returned by the SOCKS server,
// never treat a server-controlled address as a direct external network path.
public static class SocksDatagram11
{
    public static async Task<byte[]> Exchange(int socksPort, IPAddress destination, int port, byte[] payload, CancellationToken stop)
    {
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(stop);
        limit.CancelAfter(TimeSpan.FromSeconds(9));
        var ct=limit.Token;
        if(destination.AddressFamily!=AddressFamily.InterNetwork || port is <1 or >65535)throw new IOException("Invalid test destination");
        using var tcp=new TcpClient(AddressFamily.InterNetwork);
        await tcp.ConnectAsync(IPAddress.Loopback,socksPort,ct);
        using var udp=new UdpClient(new IPEndPoint(IPAddress.Loopback,0));
        var stream=tcp.GetStream();
        await stream.WriteAsync(new byte[]{5,1,0},ct);
        byte[] method=new byte[2];await stream.ReadExactlyAsync(method,ct);
        if(method[0]!=5||method[1]!=0)throw new IOException("SOCKS method rejected");
        byte[] request=[5,3,0,1,127,0,0,1,0,0];
        BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(8),(ushort)((IPEndPoint)udp.Client.LocalEndPoint!).Port);
        await stream.WriteAsync(request,ct);
        byte[] head=new byte[4];await stream.ReadExactlyAsync(head,ct);
        if(head[0]!=5||head[1]!=0||head[2]!=0||head[3]!=1)throw new IOException("UDP associate rejected");
        byte[] relay=new byte[6];await stream.ReadExactlyAsync(relay,ct);
        var ip=new IPAddress(relay.AsSpan(0,4));int relayPort=BinaryPrimitives.ReadUInt16BigEndian(relay.AsSpan(4,2));
        if((!IPAddress.IsLoopback(ip)&&!ip.Equals(IPAddress.Any))||relayPort==0)throw new IOException("Untrusted relay");
        udp.Connect(IPAddress.Loopback,relayPort);
        var datagram=new byte[10+payload.Length];datagram[3]=1;
        destination.GetAddressBytes().CopyTo(datagram,4);
        BinaryPrimitives.WriteUInt16BigEndian(datagram.AsSpan(8,2),(ushort)port);
        payload.CopyTo(datagram,10);
        await udp.SendAsync(datagram,ct);
        var received=(await udp.ReceiveAsync(ct)).Buffer;
        if(received.Length<10||received[0]!=0||received[1]!=0||received[2]!=0||received[3]!=1||
           !received.AsSpan(4,4).SequenceEqual(destination.GetAddressBytes())||BinaryPrimitives.ReadUInt16BigEndian(received.AsSpan(8,2))!=port)
            throw new IOException("Invalid UDP relay response");
        return received[10..];
    }
    public static byte[] DnsQuery()
    {
        byte[] q=[0,0,1,0,0,1,0,0,0,0,0,0,7,101,120,97,109,112,108,101,3,99,111,109,0,0,1,0,1];
        RandomNumberGenerator.Fill(q.AsSpan(0,2));return q;
    }
    public static bool DnsAnswer(byte[] q,byte[] a)=>a.Length>q.Length&&a.AsSpan(0,2).SequenceEqual(q.AsSpan(0,2))&&(a[2]&0x82)==0x80&&(a[3]&15)==0&&BinaryPrimitives.ReadUInt16BigEndian(a.AsSpan(6,2))>0&&a.AsSpan(12,q.Length-12).SequenceEqual(q.AsSpan(12));
    public static byte[] StunQuery()
    {
        var q=new byte[20];q[1]=1;BinaryPrimitives.WriteUInt32BigEndian(q.AsSpan(4),0x2112A442);RandomNumberGenerator.Fill(q.AsSpan(8));return q;
    }
    public static bool StunAnswer(byte[] q,byte[] a)=>a.Length>=28&&a[0]==1&&a[1]==1&&a.AsSpan(4,16).SequenceEqual(q.AsSpan(4,16));
    public static async Task<bool> VerifyDns(int port,CancellationToken stop)
    {
        foreach(string host in new[]{"1.1.1.1","8.8.8.8"})
        {
            try{var q=DnsQuery();if(DnsAnswer(q,await Exchange(port,IPAddress.Parse(host),53,q,stop)))return true;}
            catch(OperationCanceledException)when(stop.IsCancellationRequested){throw;}
            catch{}
        }
        return false;
    }
}
