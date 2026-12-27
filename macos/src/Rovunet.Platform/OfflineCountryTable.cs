using System.Buffers.Binary;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Rovunet.Core;

namespace Rovunet.Platform;

/// <summary>IPFire Location ranges shipped with Tor. No resolver or Tor process is involved.</summary>
public sealed class OfflineCountryTable
{
    readonly byte[] bytes;
    readonly int first;
    readonly bool ipv6;
    OfflineCountryTable(byte[] rows,bool v6)
    {
        bytes=rows;ipv6=v6;
        while(first<rows.Length && rows[first]=='#'){
            int end=Array.IndexOf(rows,(byte)'\n',first);
            first=end<0?rows.Length:end+1;
        }
    }

    // Only read fixed package-relative files. Check the same bytes we will search.
    // The two families are independent, so a missing optional file only loses its own labels.
    public static OfflineCountryTable Load(string root,AddressFamily family)
    {
        bool v6=family==AddressFamily.InterNetworkV6;
        string file=v6?"data/geoip6":"data/geoip";
        try{
            using var manifest=File.OpenRead(Path.Combine(root,"engine-manifest.json"));
            if(manifest.Length>1024*1024)return new([],v6);
            using var json=JsonDocument.Parse(manifest);
            string? expected=json.RootElement.GetProperty("files").GetProperty(file).GetString();
            using var stream=File.OpenRead(Path.Combine(root,file));
            if(stream.Length is <=0 or >48*1024*1024)return new([],v6);
            var buffer=new byte[(int)stream.Length];
            stream.ReadExactly(buffer);
            if(stream.ReadByte()<0 && Convert.ToHexString(SHA256.HashData(buffer)).Equals(expected,StringComparison.OrdinalIgnoreCase))
                return new(buffer,v6);
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException or KeyNotFoundException or InvalidOperationException or ArgumentException){}
        return new([],v6);
    }

    public static IPAddress? PublicAddress(IPAddress address)
    {
        if(address.IsIPv4MappedToIPv6)address=address.MapToIPv4();
        Span<byte> octets=stackalloc byte[16];
        if(!address.TryWriteBytes(octets,out int length))return null;
        if(length==4){
            // Includes link-local, private, carrier NAT, benchmark/fake IP and documentation ranges.
            if(octets[0] is 0 or 10 or 127 or >=224 ||
               octets[..4] is [100,>=64 and <=127,_,_] or [169,254,_,_] or [172,>=16 and <=31,_,_]
                   or [192,168,_,_] or [192,0,0 or 2,_] or [198,18 or 19,_,_] or [198,51,100,_] or [203,0,113,_])return null;
        }else if((octets[0]&0xe0)!=0x20 || octets is [0x20,1,0x0d,0xb8,..] or [0x3f,0xff,<=0x0f,..] or [0x20,2,..])return null;
        return address;
    }

    static UInt128 Number(IPAddress ip)
    {
        Span<byte> bytes=stackalloc byte[16];
        ip.TryWriteBytes(bytes,out int n);
        return n==4?BinaryPrimitives.ReadUInt32BigEndian(bytes):BinaryPrimitives.ReadUInt128BigEndian(bytes);
    }
    bool ReadBound(ReadOnlySpan<byte> token,out UInt128 value)
    {
        value=0;
        if(ipv6){
            if(!IPAddress.TryParse(token,out var address)||address.AddressFamily!=AddressFamily.InterNetworkV6)return false;
            value=Number(address);
        }else{
            if(!uint.TryParse(token,NumberStyles.None,CultureInfo.InvariantCulture,out uint address))return false;
            value=address;
        }
        return true;
    }

    // Search sorted inclusive ranges by byte offset. Avoid materializing hundreds
    // of thousands of strings or IPAddress objects at launch.
    public string Lookup(IPAddress address)
    {
        if(PublicAddress(address) is not {} ip || ipv6!=(ip.AddressFamily==AddressFamily.InterNetworkV6))return "";
        UInt128 key=Number(ip);
        ReadOnlySpan<byte> rows=bytes;
        int lo=first,hi=rows.Length;
        while(lo<hi){
            int mid=lo+(hi-lo)/2;
            int start=lo+rows[lo..mid].LastIndexOf((byte)'\n')+1;
            var row=rows[start..hi];
            int newline=row.IndexOf((byte)'\n');
            if(newline>=0)row=row[..newline];
            row=row.TrimEnd((byte)'\r');
            int comma=row.IndexOf((byte)',');
            if(row.Length is <6 or >128 || comma<1 || comma>=row.Length-4 || row[^3]!=',' ||
               !ReadBound(row[..comma],out var lower)||!ReadBound(row[(comma+1)..^3],out var upper)||lower>upper)return "";
            if(key<lower)hi=start;
            else if(key>upper)lo=newline<0?hi:start+newline+1;
            else {
                string iso=Encoding.ASCII.GetString(row[^2..]);
                return CountryTag.Knows(iso)?iso.ToUpperInvariant():"";
            }
        }
        return "";
    }
}
