namespace Rovunet.Core;

// Which profiles may be probed through one private shared Xray core (helperPort=0).
// This is the exact single-profile runtime builder used by the isolated Agent, so
// admission here never relaxes import, TLS, admission or routing policy.
public static class SharedProbePolicy18
{
    public static bool Supports(Profile p)
    {
        try{
            if(!p.CanConnect||ChainProfiles.IsChain(p.Raw)||FreeRoutes08.Handles(p.Raw)||ProfileEditing.IsDns(p))return false;
            var parsed=Importer.Single(p.Raw);
            if(!parsed.CanConnect||parsed.OvpnConfig.Length>0)return false;
            if(!(parsed.Protocol.StartsWith("VLESS ",StringComparison.Ordinal) || parsed.Protocol is "VMess" or "Trojan" or "Shadowsocks" or "SOCKS5" or "socks5"))return false;
            if(FreeRoutes08.Handles(parsed.Raw)||AlternativeProfiles.Handles(parsed.Raw)||TransportPlan.UsesHelper(parsed.Raw)||TransportPlan.UsesNaive(parsed.Raw)||TransportPlan.UsesSlip(parsed.Raw))return false;
            // The shared core calls exactly this builder with helperPort=0; admit only what it builds.
            _=CoreLinks.Runtime(parsed,1,1);
            return true;
        }catch(Exception){return false;}
    }
}

// Concurrency-safety classification for the isolated-Agent lane of the online test.
// It never skips or changes verification; it only says which routes may overlap.
// Unknown shapes stay sequential.
//
// What the keys mean (Review 26 R2):
// * donor:<FreeDonation> — a real shared resource. Every Free route of one donation
//   draws on the same account, and the provider runtime additionally holds
//   %LOCALAPPDATA%\Rovunet\FreeProviders\<kind>\<region>\session.lock (FileShare.None,
//   RuntimeFree08.StartFree08) per engine kind+region. Free routes stay on the
//   sequential lane; the donor key still serializes them if they share a queue.
// * engine:<engine>:<fingerprint> — the helper-engine instance a route starts.
//   The instance belongs to one route, not to the whole engine: each isolated probe
//   runs its own probeOnly Agent process (no network-owner mutex, Agent Program.cs),
//   and that process starts its own helper (rovunet-extra / -awg / -trust /
//   -transports) with an OS-assigned loopback port, random credentials and a private
//   temp home (Runtime.cs; native/*/main.go: os.MkdirTemp, "tun": false, no fixed
//   port or named mutex). Two different profiles therefore use different processes
//   and may overlap; two probes of the same raw route (same fingerprint) share the
//   instance key and are serialized. The helper never runs inside the shared core.
public static class ProbeLane18
{
    public const int ParallelLimit=3;
    // Helper engines that run as a child process of an isolated probe Agent.
    // AmneziaWG ("awg") and AnyTLS/TUIC/Mieru ("extra") run one helper per route in
    // the isolated Agent. SSH/Naive/Slip and DNS-tunnel transports deliberately stay
    // on the sequential lane (their trust/certificate prompts must never overlap).
    public static string[] Engines(Profile p)
    {
        try{
            if(ChainProfiles.IsChain(p.Raw)||FreeRoutes08.Handles(p.Raw)||ProfileEditing.IsDns(p)||TransportPlan.UsesSlip(p.Raw))return [];
            return p.Protocol switch{
                "AmneziaWG" => ["awg"],
                "AnyTLS" or "TUIC" or "Mieru" => ["extra"],
                _ => []
            };
        }catch{return[];}
    }
    public static bool Parallel(Profile p)=>Engines(p).Length>0;
    // Every exclusive resource a route occupies. Used by every ProbeQueue26.Run call
    // of the collection test (first pass, fallback, retry) and the smart connect.
    public static string[] Resources(Profile p)
    {
        var keys=new List<string>();
        if(!string.IsNullOrEmpty(p.FreeDonation))keys.Add("donor:"+p.FreeDonation);
        var engines=Engines(p);
        if(engines.Length>0){
            string fingerprint;
            try{fingerprint=Importer.Fingerprint(Importer.Single(p.Raw).Raw);}catch{return keys.ToArray();}
            foreach(var engine in engines)keys.Add("engine:"+engine+":"+fingerprint);
        }
        return keys.ToArray();
    }
}
