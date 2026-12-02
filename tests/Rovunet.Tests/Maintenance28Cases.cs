using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using Rovunet.Core;

static class Maintenance28Cases
{
    static void Check(bool value){if(!value)throw new Exception("assertion");}
    static void Reject(Action action,string code){try{action();}catch(SafeError e)when(e.Code==code){return;}throw new Exception("expected rejection");}
    static AgentCommand Read(string json){byte[] bytes=Encoding.UTF8.GetBytes(json);using var stream=new MemoryStream();var header=new byte[4];BinaryPrimitives.WriteInt32LittleEndian(header,bytes.Length);stream.Write(header);stream.Write(bytes);stream.Position=0;return Wire.Read<AgentCommand>(stream,default).GetAwaiter().GetResult();}
    public static string Feed(string version="0.2.0-beta",string digest="",string architecture="x64",long size=2048,bool draft=false,bool prerelease=true)
    {
        digest=digest.Length==0?"sha256:"+new string('a',64):digest;string tag="windows-v"+version,name="Rovunet-Windows-"+version+"-"+architecture+"-Setup.exe";
        return JsonSerializer.Serialize(new[]{new{tag_name=tag,html_url="https://github.com/msVPNco/rovunet-app/releases/tag/"+tag,draft,prerelease,assets=new[]{new{name,size,digest,browser_download_url="https://github.com/msVPNco/rovunet-app/releases/download/"+tag+"/"+name}}}});
    }
    public static IEnumerable<(string,Action)> All()
    {
        foreach(var link in new[]{
            "mierus://fixture:fixture@192.0.2.20?profile=Fixture&port=8443&protocol=UDP",
            "hy2://fixture@192.0.2.20:8443?sni=unrelated.invalid",
            "tuic://00000000-0000-4000-8000-000000000001:fixture@192.0.2.20:443?alpn=h3"
        }){
            var profile=Importer.Single(link);
            yield return("tun-udp-peer-independent-of-tcp-probe-"+profile.Protocol,()=>{
                Check(CollectionActions.TcpTarget(profile)==null);
                Check(TunPlan29.ResolvePeerAddresses(profile,default).GetAwaiter().GetResult().Single().ToString()=="192.0.2.20");
            });
        }
        yield return("tun-reality-uses-server-ip-even-with-unresolvable-sni",()=>{
            string key=Convert.ToBase64String(Enumerable.Repeat((byte)1,32).ToArray()).TrimEnd('=');
            var profile=Importer.Single("vless://00000000-0000-4000-8000-000000000001@[2001:db8::8]:443?security=reality&type=tcp&pbk="+key+"&sni=unrelated.invalid");
            Check(TunPlan29.ResolvePeerAddresses(profile,default).GetAwaiter().GetResult().Single().ToString()=="2001:db8::8");
        });
        yield return("tun-extra-engine-only-on-protected-start",()=>{
            var request=new TunRequest29{Action="start",Session=Guid.NewGuid(),SocksPort=10808,Peers=["192.0.2.1"],ExtraEnginePid=100,ExperimentalAcknowledged=true};
            Reject(()=>TunPlan29.Validate(request),"BROKER_REQUEST_REJECTED");
            request.KillSwitch=true;Check(TunPlan29.Validate(request).Length==1);
            Reject(()=>TunPlan29.Validate(new(){Action="status",ExtraEnginePid=100,Session=Guid.NewGuid()}),"BROKER_REQUEST_REJECTED");
        });
        yield return("network29-valid-bounded-start",()=>Check(TunPlan29.Validate(new(){Session=Guid.NewGuid(),Action="start",SocksPort=10808,Peers=["192.0.2.1","2001:db8::1"],ExperimentalAcknowledged=true}).Length==2));
        yield return("network30-explicit-v2-udp-start",()=>Check(TunPlan29.Validate(new(){Version=2,EnableUdp=true,Session=Guid.NewGuid(),Action="start",SocksPort=10808,Peers=["192.0.2.1"],ExperimentalAcknowledged=true}).Length==1));
        yield return("network30-v1-cannot-silently-enable-udp",()=>Reject(()=>TunPlan29.Validate(new(){EnableUdp=true,Session=Guid.NewGuid(),Action="start",SocksPort=10808,Peers=["192.0.2.1"],ExperimentalAcknowledged=true}),"BROKER_REQUEST_REJECTED"));
        yield return("network30-unknown-version-rejected",()=>Reject(()=>TunPlan29.Validate(new(){Version=99,Session=Guid.NewGuid()}),"BROKER_REQUEST_REJECTED"));
        yield return("network30-status-cannot-change-udp",()=>Reject(()=>TunPlan29.Validate(new(){Version=2,EnableUdp=true,Session=Guid.NewGuid()}),"BROKER_REQUEST_REJECTED"));
        // The desktop's "is the service there?" probe silently failed for every
        // installed service because an empty Session is refused before the broker
        // answers. The probe must stay a frame the broker accepts.
        yield return("network30-availability-probe-passes-the-frame-contract",()=>Check(TunPlan29.Validate(TunPlan29.Probe()).Length==0));
        yield return("network30-empty-session-is-what-made-the-probe-silent",()=>Reject(()=>TunPlan29.Validate(new(){Action="status"}),"BROKER_REQUEST_REJECTED"));
        foreach(string bad in new[]{"0.0.0.0/0","::/0","example.invalid","127.0.0.1","::ffff:192.0.2.1","fe80::1%1","239.1.1.1","0.0.0.0","::"}){
            string value=bad;yield return("network29-peer-reject-"+value,()=>Reject(()=>TunPlan29.Validate(new(){Session=Guid.NewGuid(),Action="start",SocksPort=10808,Peers=[value],ExperimentalAcknowledged=true}),"BROKER_REQUEST_REJECTED"));
        }
        yield return("network29-explicit-experimental-action-required",()=>Reject(()=>TunPlan29.Validate(new(){Session=Guid.NewGuid(),Action="start",SocksPort=10808,Peers=["192.0.2.1"]}),"BROKER_REQUEST_REJECTED"));
        yield return("network29-stop-cannot-supply-routing-settings",()=>Reject(()=>TunPlan29.Validate(new(){Session=Guid.NewGuid(),Action="stop",SocksPort=10808}),"BROKER_REQUEST_REJECTED"));
        yield return("network29-no-shell-or-executable-command",()=>Reject(()=>TunPlan29.Validate(new(){Session=Guid.NewGuid(),Action="exec"}),"BROKER_REQUEST_REJECTED"));
        yield return("network29-null-peers-rejected",()=>Reject(()=>TunPlan29.Validate(new(){Session=Guid.NewGuid(),Peers=null!}),"BROKER_REQUEST_REJECTED"));
        yield return("network29-dns-resolver-addresses-cannot-become-physical-peers",()=>{
            foreach(string reserved in new[]{TunPlan29.Resolver4,TunPlan29.Resolver6})
                Reject(()=>TunPlan29.Validate(new(){Session=Guid.NewGuid(),Action="start",SocksPort=10808,Peers=[reserved],ExperimentalAcknowledged=true}),"BROKER_REQUEST_REJECTED");
            Check(TunPlan29.Validate(new(){Session=Guid.NewGuid(),Action="start",SocksPort=10808,Peers=["1.1.1.1"],ExperimentalAcknowledged=true}).Length==1);
        });
        yield return("network29-duplicate-peer-rejected",()=>Reject(()=>TunPlan29.Validate(new(){Session=Guid.NewGuid(),Action="start",SocksPort=10808,Peers=["192.0.2.1","192.0.2.1"],ExperimentalAcknowledged=true}),"BROKER_REQUEST_REJECTED"));
        yield return("network29-config-has-no-direct-fallback-and-explicit-udp-limit",()=>{using var d=JsonDocument.Parse(TunPlan29.Config(10808));var protocols=d.RootElement.GetProperty("outbounds").EnumerateArray().Select(x=>x.GetProperty("protocol").GetString()).ToArray();Check(!protocols.Contains("freedom")&&protocols.Contains("blackhole")&&protocols.Contains("socks")&&protocols.Contains("dns"));});
        yield return("network29-dynamic-xray-wfp-is-not-kill-switch",()=>Check(!TunPlan29.Config(10808).Contains("autoSystemWfpBlockLeak")&&!TunPlan29.Config(10808).Contains("autoSystemRoutingTable")));
        yield return("tun-engine-owns-both-dns-families-from-start",()=>{
            using var enabled=JsonDocument.Parse(TunPlan29.Config(10808));
            using var disabled=JsonDocument.Parse(TunPlan29.Config(10808,dnsProtection:false));
            var settings=enabled.RootElement.GetProperty("inbounds")[0].GetProperty("settings");
            Check(settings.GetProperty("dns").EnumerateArray().Select(v=>v.GetString()).SequenceEqual([TunPlan29.Resolver4,TunPlan29.Resolver6]));
            Check(!disabled.RootElement.GetProperty("inbounds")[0].GetProperty("settings").TryGetProperty("dns",out _));
            Check(settings.GetProperty("autoOutboundsInterface").GetString()=="");
        });
        yield return("network29-split-apps-allow-list-and-direct-path",()=>{
            using var d=JsonDocument.Parse(TunPlan29.Config(10808,false,["chrome.exe","slack.exe"]));
            Check(d.RootElement.GetProperty("inbounds")[0].GetProperty("settings").GetProperty("autoOutboundsInterface").GetString()=="auto");
            var protocols=d.RootElement.GetProperty("outbounds").EnumerateArray().Select(x=>x.GetProperty("protocol").GetString()).ToArray();
            Check(protocols.Contains("freedom")&&protocols.Contains("blackhole"));
            var rules=d.RootElement.GetProperty("routing").GetProperty("rules").EnumerateArray().ToArray();
                        var targeted=rules.Where(r=>r.TryGetProperty("process",out _)).ToArray();
            Check(targeted.Length==2&&targeted[0].GetProperty("network").GetString()=="udp"&&targeted[0].GetProperty("outboundTag").GetString()=="unsupported-udp");
            var process=targeted[1];
            Check(process.GetProperty("process").EnumerateArray().Select(x=>x.GetString()).SequenceEqual(["chrome.exe","slack.exe"])&&process.GetProperty("outboundTag").GetString()=="selected-tunnel");
            Check(rules.Last().GetProperty("network").GetString()=="tcp,udp"&&rules.Last().GetProperty("outboundTag").GetString()=="direct");
        });
        yield return("network29-split-apps-with-udp-keep-direct-path",()=>{
            using var d=JsonDocument.Parse(TunPlan29.Config(10808,true,["chrome.exe"]));
            var protocols=d.RootElement.GetProperty("outbounds").EnumerateArray().Select(x=>x.GetProperty("protocol").GetString()).ToArray();
            Check(!protocols.Contains("blackhole")&&protocols.Contains("freedom"));
            var rules=d.RootElement.GetProperty("routing").GetProperty("rules").EnumerateArray().ToArray();
            Check(!rules.Any(r=>r.TryGetProperty("process",out _)&&r.TryGetProperty("network",out var network)&&network.GetString()=="udp"));
            Check(rules.Last().GetProperty("outboundTag").GetString()=="direct");
        });
        yield return("network29-kill-switch-and-split-apps-are-exclusive",()=>Reject(()=>TunPlan29.Validate(new(){Session=Guid.NewGuid(),Action="start",SocksPort=10808,Peers=["192.0.2.1"],KillSwitch=true,SplitApps=["chrome.exe"],ExperimentalAcknowledged=true}),"BROKER_REQUEST_REJECTED"));
        var badApps=new[]{"C:\\Apps\\chrome.exe","chrome","a/b.exe","../x.exe","chrome.exe:1","chrome*.exe",new string('a',257)+".exe",".exe"};
        for(int i=0;i<badApps.Length;i++){
            string value=badApps[i];int index=i;yield return("network29-split-app-reject-"+index,()=>Reject(()=>SplitTunnel.Parse(value),"SPLIT_TUNNEL_INVALID"));
        }
        yield return("network29-split-app-list-normalized",()=>Check(SplitTunnel.Parse(" Chrome.exe \n\"slack.exe\"\nchrome.EXE\n\n,firefox.exe").SequenceEqual(["Chrome.exe","slack.exe","firefox.exe"])));
        yield return("network29-split-app-list-bounded",()=>{Reject(()=>SplitTunnel.Parse(string.Join('\n',Enumerable.Range(0,65).Select(i=>"app"+i+".exe"))),"SPLIT_TUNNEL_LIMIT");Check(SplitTunnel.Parse("").Length==0);});
        yield return("network29-kill-switch-needs-dns-protection",()=>{Reject(()=>TunPlan29.Validate(new(){Session=Guid.NewGuid(),Action="start",SocksPort=10808,Peers=["192.0.2.1"],KillSwitch=true,DnsProtection=false,ExperimentalAcknowledged=true}),"BROKER_REQUEST_REJECTED");TunPlan29.Validate(new(){Session=Guid.NewGuid(),Action="start",SocksPort=10808,Peers=["192.0.2.1"],DnsProtection=false,ExperimentalAcknowledged=true});Reject(()=>TunPlan29.Validate(new(){Session=Guid.NewGuid(),Action="stop",DnsProtection=false}),"BROKER_REQUEST_REJECTED");});
        yield return("network29-bypass-lan-default-and-valid",()=>{var request=new TunRequest29{Session=Guid.NewGuid(),Action="start",SocksPort=10808,Peers=["192.0.2.1"],ExperimentalAcknowledged=true};Check(request.BypassLan);TunPlan29.Validate(request);TunPlan29.Validate(new(){Session=Guid.NewGuid(),Action="start",SocksPort=10808,Peers=["192.0.2.1"],BypassLan=false,ExperimentalAcknowledged=true});Reject(()=>TunPlan29.Validate(new(){Session=Guid.NewGuid(),Action="stop",BypassLan=false}),"BROKER_REQUEST_REJECTED");});
        yield return("network29-small-broker-frame-limit-before-allocation",()=>{using var stream=new MemoryStream();var bytes=new byte[4];BinaryPrimitives.WriteInt32LittleEndian(bytes,TunPlan29.MaxFrame+1);stream.Write(bytes);stream.Position=0;Reject(()=>Wire.Read<TunRequest29>(stream,default,TunPlan29.MaxFrame).GetAwaiter().GetResult(),"MESSAGE_TOO_LARGE");});
        yield return("network29-largest-split-app-request-fits-frame",()=>{var request=new TunRequest29{Version=2,Action="start",Session=Guid.NewGuid(),SocksPort=10808,Peers=["2001:db8::1","192.0.2.1","192.0.2.2","192.0.2.3"],SplitApps=Enumerable.Range(0,64).Select(i=>new string((char)('a'+i%26),255)+".exe").ToArray(),ExperimentalAcknowledged=true};TunPlan29.Validate(request);Check(JsonSerializer.SerializeToUtf8Bytes(request).Length<TunPlan29.MaxFrame);});
        using(var stream=typeof(Maintenance28Cases).Assembly.GetManifestResourceStream("Rovunet.ContractFixtures28")!)using(var json=JsonDocument.Parse(stream))foreach(var fixture in json.RootElement.GetProperty("cases").EnumerateArray()){
            string id=fixture.GetProperty("id").GetString()!,raw=fixture.GetProperty("feed").GetRawText(),expect=fixture.GetProperty("expect").GetString()!;
            yield return("maintenance28-contract-"+id,()=>{try{var result=Importer.Read(raw);Check(expect=="accepted"&&result.Count==1&&result[0].CanConnect);}catch(SafeError){Check(expect=="rejected");}});
        }
        yield return("maintenance28-ipc-roundtrip-profile",()=>{using var stream=new MemoryStream();var command=new AgentCommand{Action="connect",Profile=Importer.Single("socks5://127.0.0.1:9#Fixture"),SystemProxy=false};Wire.Write(stream,command,default).GetAwaiter().GetResult();stream.Position=0;var result=Wire.Read<AgentCommand>(stream,default).GetAwaiter().GetResult();Check(result.Action=="connect"&&result.Profile!.Raw==command.Profile.Raw&&!result.SystemProxy);});
        yield return("maintenance28-ipc-duplicate-action-rejected",()=>Reject(()=>Read("{\"Action\":\"status\",\"Action\":\"connect\"}"),"INVALID_MESSAGE"));
        yield return("maintenance28-ipc-unknown-executable-rejected",()=>Reject(()=>Read("{\"Action\":\"status\",\"Executable\":\"cmd.exe\"}"),"INVALID_MESSAGE"));
        yield return("maintenance28-ipc-case-confusion-rejected",()=>Reject(()=>Read("{\"action\":\"status\"}"),"INVALID_MESSAGE"));
        yield return("maintenance28-ipc-unknown-nested-profile-field-rejected",()=>Reject(()=>Read("{\"Action\":\"connect\",\"Profile\":{\"Raw\":\"fixture\",\"Shell\":\"fixture\"}}"),"INVALID_MESSAGE"));
        yield return("maintenance28-ipc-malformed-json-rejected",()=>Reject(()=>Read("{\"Action\":"),"INVALID_MESSAGE"));
        yield return("maintenance28-ipc-oversized-before-allocation",()=>{using var stream=new MemoryStream();var header=new byte[4];BinaryPrimitives.WriteInt32LittleEndian(header,Importer.MaxBytes+1);stream.Write(header);stream.Position=0;Reject(()=>Wire.Read<AgentCommand>(stream,default).GetAwaiter().GetResult(),"MESSAGE_TOO_LARGE");});
        yield return("maintenance28-update-chooses-newer-windows-beta",()=>{var value=AppUpdates28.Select(Feed(),"0.1.2-preview.5")!;Check(value.Version=="0.2.0-beta"&&value.Sha256==new string('a',64)&&value.Prerelease);});
        yield return("maintenance28-update-never-downgrades-local-preview",()=>Check(AppUpdates28.Select(Feed("0.1.1-beta"),"0.1.2-preview.5")==null));
        yield return("maintenance28-update-beta-after-preview-same-version",()=>Check(AppUpdates28.Select(Feed("0.1.2-beta"),"0.1.2-preview.5")!=null));
        yield return("maintenance28-update-semantic-version-order",()=>Check(AppUpdates28.Compare("0.10.0-beta","0.2.9")>0&&AppUpdates28.Compare("0.2.0","0.2.0-rc.9")>0));
        yield return("maintenance28-update-android-latest-ignored",()=>Check(AppUpdates28.Select(Feed().Replace("windows-v","android-v"),"0.1.0")==null));
        yield return("maintenance28-update-draft-ignored",()=>Check(AppUpdates28.Select(Feed(draft:true),"0.1.0")==null));
        yield return("maintenance28-update-preview-not-public-channel",()=>Check(AppUpdates28.Select(Feed("0.3.0-preview.9"),"0.1.0")==null));
        yield return("maintenance28-update-wrong-architecture-ignored",()=>Check(AppUpdates28.Select(Feed(architecture:"arm64"),"0.1.0")==null));
        yield return("maintenance28-update-channel-stable-excludes-beta",()=>Check(AppUpdates28.Select(Feed(),"0.1.0",includeBeta:false)==null));
        yield return("maintenance28-update-missing-digest-rejected",()=>Reject(()=>AppUpdates28.Select(Feed(digest:"sha256:bad"),"0.1.0"),"APP_UPDATE_METADATA_INVALID"));
        yield return("maintenance28-update-size-rejected",()=>Reject(()=>AppUpdates28.Select(Feed(size:AppUpdates28.MaxInstallerBytes+1),"0.1.0"),"APP_UPDATE_METADATA_INVALID"));
        yield return("maintenance28-update-external-url-rejected",()=>Reject(()=>AppUpdates28.Select(Feed().Replace("github.com/msVPNco/rovunet-app","github.com/other/repository"),"0.1.0"),"APP_UPDATE_METADATA_INVALID"));
        yield return("maintenance28-update-duplicate-critical-key-rejected",()=>Reject(()=>AppUpdates28.Select(Feed().Replace("\"draft\":false","\"draft\":false,\"draft\":true"),"0.1.0"),"APP_UPDATE_METADATA_INVALID"));
        yield return("maintenance28-update-redirect-allowlist",()=>Check(AppUpdates28.AllowedRedirect(new("https://release-assets.githubusercontent.com/fixture?token=synthetic"))&&!AppUpdates28.AllowedRedirect(new("http://release-assets.githubusercontent.com/fixture"))&&!AppUpdates28.AllowedRedirect(new("https://release-assets.githubusercontent.com.attacker.invalid/fixture"))&&!AppUpdates28.AllowedRedirect(new("https://user:password@objects.githubusercontent.com/fixture"))));
    }
}
