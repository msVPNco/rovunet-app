using System.Net;
using System.Text.RegularExpressions;

namespace Rovunet.Platform;

public static class WarpEvidence
{
    // Match only the loopback listener event emitted by Aether 2.5.0.
    public static int Listener(string line)
    {
        if(line.Length>512)return 0;
        var match=Regex.Match(line,@"^\[[^\]]*\bINFO\s+aether::socks\]\s+\[\+\] socks5 server listening on 127\.0\.0\.1:([1-9][0-9]{0,4})$");
        return match.Success&&ushort.TryParse(match.Groups[1].Value,out var port)?port:0;
    }

    public static bool ValidChoice(string? code)=>code!=null&&(code.Length==0||
        code.Length==2&&code.All(c=>c is >= 'A' and <= 'Z')&&Rovunet.Core.CountryTag.Knows(code));

    public static bool IsWarp(HttpStatusCode code,string trace,string country="")
    {
        if(code!=HttpStatusCode.OK||trace.Length>16384)return false;
        if(!ValidChoice(country))return false;
        var rows=trace.Split('\n',StringSplitOptions.TrimEntries);
        if(country.Length>0){
            var locations=rows.Where(s=>s.StartsWith("loc=",StringComparison.Ordinal)).ToArray();
            if(locations.Length!=1||locations[0]!="loc="+country)return false;
        }
        var flags=rows
            .Where(s=>s.StartsWith("warp=",StringComparison.Ordinal)).ToArray();
        return flags is ["warp=on" or "warp=plus"];
    }
}
