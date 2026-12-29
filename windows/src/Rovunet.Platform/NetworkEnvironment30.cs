using System.Net.NetworkInformation;
using Rovunet.Core;

namespace Rovunet.Platform;

public static class NetworkEnvironment30
{
    public static string Read()=>Fingerprint(Capture());
    public static string Fingerprint(NetworkAttachment30[] snapshot,string? ownedId=null)=>
        NetworkEpoch30.Fingerprint(snapshot.Where(a=>ownedId==null||!StringComparer.OrdinalIgnoreCase.Equals(a.Id,ownedId)));
    public static NetworkAttachment30[] Capture()=>NetworkInterface.GetAllNetworkInterfaces().Select(adapter=>
    {
        if(adapter.NetworkInterfaceType==NetworkInterfaceType.Loopback||!(adapter.Supports(NetworkInterfaceComponent.IPv4)||adapter.Supports(NetworkInterfaceComponent.IPv6)))
            return new NetworkAttachment30(adapter.Id,adapter.Name,true,"",[],[]);
        var properties=adapter.GetIPProperties();
        return new NetworkAttachment30(adapter.Id,adapter.Name,false,adapter.OperationalStatus.ToString(),
            properties.UnicastAddresses.Select(a=>a.Address+"/"+a.PrefixLength).ToArray(),
            properties.GatewayAddresses.Select(a=>a.Address.ToString()).ToArray());
    }).ToArray();
}
