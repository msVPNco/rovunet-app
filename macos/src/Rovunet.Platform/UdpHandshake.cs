using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Rovunet.Core;

namespace Rovunet.Platform;

public static class UdpHandshake
{
    public static readonly TimeSpan Budget=TimeSpan.FromSeconds(4);
    public static JsonObject Settings(Profile profile)
    {
        string raw=profile.Raw;
        if(ProfileEditing.IsNative(raw)){
            var fields=Importer.Fields(raw);
            if(fields[1]!="xray")throw new SafeError("HANDSHAKE_UNAVAILABLE");
            raw=Importer.Decode(fields[84]);
        }
        var parsed=MacProtocols.Extended(raw)??CoreLinks.Parse(raw);var outbound=parsed.Outbound;var settings=outbound["settings"]!.AsObject();
        if(parsed.Protocol=="AmneziaWG")return (JsonObject)settings.DeepClone();
        if(parsed.Protocol is "TUIC" or "Mieru")return (JsonObject)settings.DeepClone();
        if(outbound["protocol"]?.ToString()=="wireguard"){
            var peer=settings["peers"]![0]!;var endpoint=new Uri("udp://"+peer["endpoint"]!.ToString());
            var result=new JsonObject{["name"]="proxy",["type"]="wireguard",["server"]=endpoint.Host.Trim('[',']'),["port"]=endpoint.Port,["private-key"]=settings["secretKey"]!.DeepClone(),["public-key"]=peer["publicKey"]!.DeepClone(),["allowed-ips"]=peer["allowedIPs"]!.DeepClone(),["mtu"]=settings["mtu"]!.DeepClone(),["udp"]=true};
            foreach(var address in settings["address"]!.AsArray()){string value=address!.ToString(),key=value.Contains(':')?"ipv6":"ip";if(result.ContainsKey(key))throw new SafeError("HANDSHAKE_UNAVAILABLE");result[key]=value;}
            if(peer["preSharedKey"] is {} psk)result["pre-shared-key"]=psk.DeepClone();
            if(peer["keepAlive"] is {} keep)result["persistent-keepalive"]=keep.DeepClone();
            if(settings["remoteDNS"] is {} dns){result["dns"]=dns.DeepClone();result["remote-dns-resolve"]=true;}
            return result;
        }
        if(parsed.Protocol=="Hysteria2"){
            var stream=outbound["streamSettings"]!;var tls=stream["tlsSettings"]!;
            if(tls["allowInsecure"]?.ToString()=="true"||tls["cipherSuites"] is not null)throw new SafeError("HANDSHAKE_UNAVAILABLE");
            var result=new JsonObject{["name"]="proxy",["type"]="hysteria2",["server"]=settings["address"]!.DeepClone(),["port"]=settings["port"]!.DeepClone(),["password"]=stream["hysteriaSettings"]!["auth"]!.DeepClone(),["sni"]=tls["serverName"]!.DeepClone(),["alpn"]=tls["alpn"]!.DeepClone(),["skip-cert-verify"]=false,["udp"]=true};
            if(stream["finalmask"] is JsonObject masks){
                if(masks.Any(p=>p.Key!="udp"))throw new SafeError("HANDSHAKE_UNAVAILABLE");
                foreach(var mask in masks["udp"]!.AsArray()){
                    switch(mask!["type"]!.ToString()){
                        case "salamander":if(result.ContainsKey("obfs"))throw new SafeError("HANDSHAKE_UNAVAILABLE");result["obfs"]="salamander";result["obfs-password"]=mask["settings"]!["password"]!.DeepClone();break;
                        case "udphop":if(result.ContainsKey("ports"))throw new SafeError("HANDSHAKE_UNAVAILABLE");result["ports"]=mask["settings"]!["remotePorts"]!.DeepClone();result["hop-interval"]=mask["settings"]!["interval"]+"s";break;
                        default:throw new SafeError("HANDSHAKE_UNAVAILABLE");
                    }
                }
            }
            return result;
        }
        throw new SafeError("HANDSHAKE_UNAVAILABLE");
    }
    public static string Request(Profile profile)
    {
        var settings=Settings(profile);string protocol=settings["type"]!.ToString();
        return new JsonObject{["inbounds"]=new JsonArray(new JsonObject{["listen"]="127.0.0.1",["port"]=1080,["protocol"]="socks",["settings"]=new JsonObject{["auth"]="noauth"}}),["outbounds"]=new JsonArray(new JsonObject{["protocol"]=protocol,["settings"]=settings},new JsonObject{["protocol"]="freedom"})}.ToJsonString();
    }
    public static async Task<Measurement> Run(Profile profile,CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();string request;
        try{request=Request(profile);}catch{return new(false,0,DateTimeOffset.UtcNow,"ping-unavailable",0,0);}
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(cancellation);deadline.CancelAfter(Budget);Process? process=null;
        try{
            process=EngineProcess.Start(new ProcessStartInfo(EnginePaths.Require("rovunet-extra")){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,ArgumentList={"--handshake"}})??throw new SafeError("CORE_START_FAILED");
            _=process.StandardError.BaseStream.CopyToAsync(Stream.Null);
            await process.StandardInput.WriteAsync(request.AsMemory(),deadline.Token);process.StandardInput.Close();
            string text=await process.StandardOutput.ReadToEndAsync(deadline.Token);await process.WaitForExitAsync(deadline.Token);
            if(text.Length>4096)throw new SafeError("INVALID_MESSAGE");using var json=JsonDocument.Parse(text);var root=json.RootElement;
            string stage=root.GetProperty("stage").GetString()??"";if(stage is not("udp-handshake" or "udp-protocol-reply"))throw new SafeError("INVALID_MESSAGE");
            bool success=process.ExitCode==0&&root.GetProperty("success").GetBoolean();string code=root.GetProperty("code").GetString()??"";
            if(code=="HANDSHAKE_UNAVAILABLE")return new(false,0,DateTimeOffset.UtcNow,"ping-unavailable",0,0);
            if(!success)stage=code switch{"TLS_VERIFY_FAILED"=>"udp-tls-failed","AUTH_REJECTED"=>"udp-auth-failed","HANDSHAKE_TIMEOUT"=>"udp-handshake-timeout",_=>"udp-handshake-failed"};
            return new(false,root.GetProperty("milliseconds").GetInt64(),DateTimeOffset.UtcNow,stage,success?1:0,1);
        }catch(OperationCanceledException)when(cancellation.IsCancellationRequested){throw;}
        catch(OperationCanceledException){return new(false,(long)Budget.TotalMilliseconds,DateTimeOffset.UtcNow,"udp-handshake-timeout",0,1);}
        catch(SafeError e)when(e.Code is "MAC_ENGINE_MISSING" or "ENGINE_HASH_MISMATCH" or "ENGINE_ARCH_MISMATCH"){return new(false,0,DateTimeOffset.UtcNow,"ping-unavailable",0,0);}
        catch{return new(false,0,DateTimeOffset.UtcNow,"udp-handshake-failed",0,1);}
        finally{if(process!=null){try{if(!process.HasExited){process.Kill(true);await process.WaitForExitAsync();}}catch{}process.Dispose();}}
    }
}
