using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;
using Rovunet.Desktop;
using Rovunet.Core;
using Rovunet.Platform;

static class FreeFixture
{
    internal static async Task Run(Action<bool,string> check)
    {
        const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Static;
        var type=typeof(PublicFeed).Assembly.GetType("Rovunet.Desktop.RovunetFreeCatalog",true)!;
        var signing=new Ed25519PrivateKeyParameters(RandomNumberGenerator.GetBytes(32),0);
        byte[] key=RandomNumberGenerator.GetBytes(32);
        var overrides=new Dictionary<string,string>{
            ["OverridePublicKey"]=Convert.ToBase64String(signing.GeneratePublicKey().GetEncoded()),
            ["OverrideAesKey"]=Convert.ToBase64String(key),["OverrideKeyId"]="fixture",
            ["OverrideAddress"]="https://raw.githubusercontent.com/msvpnco/test/fixture/catalog.json"
        };
        foreach(var (name,value) in overrides)type.GetField(name,flags)!.SetValue(null,value);
        try{
            var fetch=type.GetMethod("Fetch",flags)!;
            var saved=new AppState();
            var source=new Uri("https://example.invalid/fixture");
            foreach(string mode in new[]{"valid","forty-nine","renew-mixed","old-untimed","legacy","legacy-early","legacy-future","legacy-missing-clock","legacy-metered","legacy-untimed","legacy-signature","exhausted","dated","expired","zero","unknown","undated-server","no-server-clock","empty","signature","hash","aad","key","partial","usage-mismatch","usage-later","usage-negative","missing-expiry","count","pages","download","duplicate"}){
                bool legacy=mode.StartsWith("legacy",StringComparison.Ordinal);
                string donation=new('a',32);
                var files=new Dictionary<string,string>();
                var entries=new JsonArray();
                var now=DateTimeOffset.Parse("2026-02-02T00:00:00Z");
                for(int i=1;i<=2&&mode!="empty";i++){
                    string created=mode=="renew-mixed"&&i==2?"2026-01-21T00:00:00Z":mode=="old-untimed"?"2025-01-01T00:00:00Z":mode=="expired"?"2026-01-01T00:00:00Z":"2026-02-01T00:00:00Z";
                    string? expires=legacy&&mode!="legacy-untimed"?"2026-03-03T00:00:00Z":mode switch{"expired"=>"2026-01-31T00:00:00Z","dated" or "no-server-clock"=>"2026-03-03T00:00:00Z",_=>null};
                    string id=(mode=="duplicate"?1:i).ToString("x32");
                    string aad=$"rovunet-free-v2|{id}|{donation}|{created}|{expires}|fixture";
                    byte[] nonce=RandomNumberGenerator.GetBytes(12);
                    string link=$"vless://00000000-0000-4000-8000-000000000001@mock.invalid:{400+i}?security=tls#CA";
                    byte[] input=JsonSerializer.SerializeToUtf8Bytes(new{id="route",link});
                    byte[] encrypted=new byte[input.Length+16];
                    using(var cipher=new AesGcm(mode=="key"?RandomNumberGenerator.GetBytes(32):key,16))
                        cipher.Encrypt(nonce,input,encrypted.AsSpan(0,input.Length),encrypted.AsSpan(input.Length),Encoding.UTF8.GetBytes(mode=="aad"?aad+"!":aad));
                    string envelope=JsonSerializer.Serialize(new{version=2,algorithm="AES-256-GCM",id,donation_id=donation,created_at=created,expires_at=expires,key_id="fixture",quota_gib=50,nonce=Convert.ToBase64String(nonce),ciphertext=Convert.ToBase64String(encrypted)});
                    string path="configs/"+id+".json";
                    files[path]=mode=="hash"&&i==2?envelope+" ":envelope;
                    var entry=JsonSerializer.SerializeToNode(new{id,donation_id=donation,created_at=created,expires_at=expires,key_id="fixture",quota_gib=50,path,sha256=Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(envelope)))})!.AsObject();
                    if(mode!="unknown"&&(!legacy||mode=="legacy-metered")){
                        entry["used_bytes"]=mode switch{"forty-nine"=>49L<<30,"exhausted"=>50L<<30,"usage-negative"=>-1,"zero"=>0,"usage-mismatch"=>i,_=>5L<<30};
                        if(mode!="partial")entry["usage_at"]=mode=="usage-later"?"2026-02-02T02:00:00Z":"2026-02-01T02:00:00Z";
                    }
                    if(mode=="missing-expiry")entry.Remove("expires_at");
                    entries.Add(entry);
                }
                // Gregorian 2026-02-01 is 1404-11-12. Preserve the signed spelling.
                string generation=mode switch{"legacy-early"=>"1404-11-11T00:15:00Z","legacy-future"=>"1404-11-15T00:15:00Z",
                    _=>legacy?"1404-11-12T00:15:00Z":"2026-02-02T00:00:00Z"};
                string body=JsonSerializer.Serialize(new{version=2,generated_at=generation,entries,count=mode=="count"?3:entries.Count,has_more=mode=="pages"})+"\n";
                byte[] bytes=Encoding.UTF8.GetBytes(body);
                var signer=new Ed25519Signer();signer.Init(true,signing);signer.BlockUpdate(bytes,0,bytes.Length);
                files["catalog.sig"]=Convert.ToBase64String(signer.GenerateSignature());
                files["catalog.json"]=mode is "signature" or "legacy-signature"?body.Replace("{","{ "):body;
                Task<SubscriptionClient.Payload> Download(Uri uri,CancellationToken ct,int port){
                    if(mode=="download"&&uri.AbsolutePath.EndsWith("2.json"))throw new SafeError("FETCH_TIMEOUT");
                    return Task.FromResult(new SubscriptionClient.Payload(files[uri.AbsolutePath.Split("/fixture/")[1]],mode is "no-server-clock" or "legacy-missing-clock" or "undated-server"?null:now,""));
                }
                SubscriptionClient.Payload? result=null;
                try{result=await (Task<SubscriptionClient.Payload>)fetch.Invoke(null,[(Func<Uri,CancellationToken,int,Task<SubscriptionClient.Payload>>)Download,CancellationToken.None,0])!;}
                catch(Exception e)when(e is SafeError or KeyNotFoundException or JsonException){}
                int expected=mode switch{"forty-nine" or "legacy" or "valid" or "old-untimed" or "dated" or "zero" or "unknown" or "undated-server"=>2,"expired" or "exhausted" or "empty"=>0,_=>-1};
                int count=result?.Body.Split('\n',StringSplitOptions.RemoveEmptyEntries).Length??-1;
                check(count==expected,"signed-free-"+mode);
                if(mode=="legacy")check(result?.FreeGeneratedAt==DateTimeOffset.Parse("2026-02-01T00:15:00Z"),"signed-calendar-agrees-with-creation");
                if(result!=null&&mode is "old-untimed" or "valid" or "exhausted" or "dated" or "expired"){
                    var bundle=(DonationItem[])result.GetType().GetProperty("FreeItems",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(result)!;
                    var parsed=result.Body.Split('\n',StringSplitOptions.RemoveEmptyEntries).Select(link=>Importer.Single(link)).ToList();
                    for(int i=0;i<parsed.Count;i++)parsed[i].ItemId=bundle[i].Item;
                    saved=SubscriptionMerge.Apply(saved,source,parsed,"fixture",null,confirmedEmpty:count==0);
                    foreach(var row in saved.Profiles)saved.DonationPaths[row.Id]=bundle.Single(i=>i.Item==row.ItemId);
                    check(saved.Subscriptions.Count==1&&saved.Profiles.Count==count&&saved.DonationPaths.Count==count,"ownership-lifecycle-"+mode);
                }
                if(count==2){
                    var items=(DonationItem[])result!.GetType().GetProperty("FreeItems",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(result)!;
                    check(items.Length==2&&items.DistinctBy(x=>x.Donation).Count()==1&&items.All(i=>i.Used==(mode is "unknown" or "legacy"?null:mode=="zero"?0L:mode=="forty-nine"?49L<<30:5L<<30)),"one-shared-budget-"+mode);
                }
            }
        }finally{foreach(string name in overrides.Keys)type.GetField(name,flags)!.SetValue(null,null);}
    }
}
