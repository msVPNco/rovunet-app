using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace Rovunet.Platform;

// A small authenticated reply for UDP dialects without an exposed handshake
// receipt. Only the provided loopback proxy is contacted; never direct-retry.
public static class ProxyProtocolReply
{
    public static async Task<bool> Verify(int localHttpPort,CancellationToken token)
    {
        if(localHttpPort is <1 or >65535)return false;
        using var tcp=new TcpClient();await tcp.ConnectAsync(IPAddress.Loopback,localHttpPort,token);var stream=tcp.GetStream();
        await stream.WriteAsync(Encoding.ASCII.GetBytes("CONNECT 1.1.1.1:53 HTTP/1.1\r\nHost: 1.1.1.1:53\r\n\r\n"),token);
        var header=new List<byte>();var one=new byte[1];
        while(header.Count<8192){await stream.ReadExactlyAsync(one,token);header.Add(one[0]);if(header.Count>=4&&header[^4]==13&&header[^3]==10&&header[^2]==13&&header[^1]==10)break;}
        if(header.Count<4||header[^4]!=13||header[^3]!=10||header[^2]!=13||header[^1]!=10)return false;
        string status=Encoding.ASCII.GetString(header.ToArray()).Split("\r\n")[0];
        if(!status.StartsWith("HTTP/1.",StringComparison.Ordinal)||status.Split(' ',StringSplitOptions.RemoveEmptyEntries).ElementAtOrDefault(1)!="200")return false;
        byte[] query=[0,0,1,0,0,1,0,0,0,0,0,0,7,(byte)'e',(byte)'x',(byte)'a',(byte)'m',(byte)'p',(byte)'l',(byte)'e',3,(byte)'c',(byte)'o',(byte)'m',0,0,1,0,1];RandomNumberGenerator.Fill(query.AsSpan(0,2));
        var frame=new byte[query.Length+2];frame[0]=(byte)(query.Length>>8);frame[1]=(byte)query.Length;query.CopyTo(frame,2);await stream.WriteAsync(frame,token);
        var length=new byte[2];await stream.ReadExactlyAsync(length,token);int count=length[0]*256+length[1];if(count<query.Length||count>4096)return false;
        var response=new byte[count];await stream.ReadExactlyAsync(response,token);
        return response[0]==query[0]&&response[1]==query[1]&&(response[2]&128)!=0&&(response[3]&15)==0&&response[4]==0&&response[5]==1&&response.AsSpan(12,query.Length-12).SequenceEqual(query.AsSpan(12));
    }
}
