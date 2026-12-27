using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Rovunet.Core;
using Rovunet.Platform;
int checks=0;
void Check(bool valid,string label){if(!valid)throw new Exception(label);checks++;Console.WriteLine("PASS "+label);}
void Reject(Action action,string label){try{action();throw new Exception("accepted "+label);}catch(SafeError){Check(true,label);}}
const string a="aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",b="bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb",p="11111111111111111111111111111111",q="22222222222222222222222222222222";
var clock=DateTimeOffset.Parse("2026-11-14T00:00:00Z");
string Body(long rev=1,string period=p,long? confirmed=10,long? pending=4,string state="active",DateTimeOffset? generated=null)=>JsonSerializer.Serialize(new{version=2,server_id=a,account_id=b,period_id=period,revision=rev,account_status=state,limit_kind="finite",limit_bytes=100,expiry_kind="at",expires_at=clock.AddDays(2),confirmed_bytes=confirmed,pending_bytes=pending,coverage="partial",measurement="accounted_lower_bound",sampled_at=clock,generated_at=generated??clock});
string Change(string body,string key,JsonNode? value){var node=JsonNode.Parse(body)!.AsObject();node[key]=value;return node.ToJsonString();}
PanelAccount2 Read(string text)=>PanelAccount2.Read(text);
var legacyPartial=JsonSerializer.Serialize(new{version=1,server_id=a,account_id=b,period_id=p,revision=176,account_status="active",expires_at=(string?)null,limit_bytes=(long?)null,used_bytes=26606875317L,metering_status="partial",sampled_at=(string?)null,generated_at="2026-11-14T12:15:09Z"});
Reject(()=>AccountStatus.Read(legacyPartial),"shared-status1-parser-remains-unchanged");
var legacyUnknown=MacLegacyAccountStatus.Read(legacyPartial);
Check(legacyUnknown.LimitBytes==null&&legacyUnknown.UsedBytes==26606875317L&&legacyUnknown.Metering=="partial"&&legacyUnknown.SampledAt==null,"legacy-partial-preserves-null-limit-measured-lower-bound-and-null-sample");
foreach(var (key,value) in new (string,JsonNode?)[]{("used_bytes",JsonValue.Create(-1)),("used_bytes",null),("revision",JsonValue.Create(0)),("version",JsonValue.Create(2)),("extra",JsonValue.Create(1)),("limit_bytes",JsonValue.Create(0)),("metering_status",JsonValue.Create("not_metered")),("generated_at",JsonValue.Create("no-time")),("account_id",JsonValue.Create("bad"))})
Reject(()=>MacLegacyAccountStatus.Read(Change(legacyPartial,key,value)),"legacy-unknown-limit-reject-invalid-"+key+"-"+value);
Reject(()=>MacLegacyAccountStatus.Read(legacyPartial.Replace("\"version\":1","\"version\":1,\"version\":1")),"legacy-unknown-limit-duplicate-key-rejected");
var missingLedger=Change(Change(legacyPartial,"metering_status","unavailable"),"used_bytes",null);
Check(MacLegacyAccountStatus.Read(missingLedger) is {UsedBytes:null,LimitBytes:null,Metering:"unavailable"},"missing-ledger-is-neither-zero-nor-unlimited");
Check(MacLegacyAccountStatus.Read(Change(missingLedger,"limit_bytes",500)) is {UsedBytes:null,LimitBytes:500},"missing-ledger-keeps-finite-cap");
Reject(()=>MacLegacyAccountStatus.Read(Change(missingLedger,"account_status","limit_reached")),"missing-ledger-not-exhausted");
var basic=Read(Body());Check(basic.ConfirmedBytes==10&&basic.PendingBytes==4&&basic.LimitBytes==100,"independent-confirmed-pending-and-limit");
foreach(var (wire,number) in new[]{("1.0",1L),("1e0",1L),("100e-2",1L),("9007199254740993",9007199254740993L),("9223372036854775807.0",long.MaxValue),("9.223372036854775807e18",long.MaxValue),("0e9999999999999999999999999",0L),("-0",0L)}){
 using var d=JsonDocument.Parse(wire);Check(PanelAccount2.Integer(d.RootElement)==number,"exact-mathematical-int64-"+wire);
}
foreach(string wire in new[]{"1.1","0.1","1e-2","9223372036854775808","1e100000","-1","true","\"1\""})Reject(()=>{using var d=JsonDocument.Parse(wire);_=PanelAccount2.Integer(d.RootElement);},"reject-non-int64-"+wire);
var unknown=Read(Change(Change(Change(Body(confirmed:null,pending:null,state:"hold"),"limit_kind","unknown"),"limit_bytes",null),"sampled_at",null));
Check(unknown.ConfirmedBytes==null&&unknown.PendingBytes==null&&unknown.LimitKind=="unknown"&&unknown.LimitBytes==null&&unknown.State=="hold","unknown-is-neither-zero-nor-unlimited");
foreach(string state in new[]{"active","expired","limit_reached","hold","archived"})Check(Read(Change(Body(),"account_status",state)).State==state,"state-"+state);
foreach(string key in new[]{"server_id","account_id","period_id"})Reject(()=>Read(Change(Body(),key,a.ToUpperInvariant())),"reject-uppercase-identity-"+key);
Reject(()=>Read(Change(Body(),"limit_bytes",null)),"finite-needs-positive-limit");Reject(()=>Read(Change(Body(),"limit_bytes",0)),"finite-zero-rejected");
Reject(()=>Read(Change(Body(),"expiry_kind","none")),"none-expiry-requires-null");
Reject(()=>Read(Change(Body(),"revision",0)),"revision-positive");Reject(()=>Read(Change(Body(),"extra",true)),"unknown-property-rejected");
Reject(()=>Read(Body().Replace("\"version\":2","\"version\":2,\"version\":2")),"duplicate-key-rejected");
var missing=JsonNode.Parse(Body())!.AsObject();missing.Remove("pending_bytes");Reject(()=>Read(missing.ToJsonString()),"missing-required-property-rejected");
Reject(()=>AccountStatus.Read(Body()),"status2-not-reinterpreted-as-legacy-status1");Reject(()=>Read(Change(Body(),"version",1)),"legacy-status1-not-reinterpreted-as-status2");
foreach(string suffix in new[]{".json",".windows.json"}){
 var uri=new Uri("https://panel.invalid:9443/v2/sub/"+a+suffix);
 Check(MacPanelStatus.StatusUri(uri)?.AbsoluteUri==uri.AbsoluteUri[..^5]+".status.json","canonical-feed-status-map-"+suffix);
 Check(MacPanelStatus.StatusUri(new Uri(uri.AbsoluteUri[..^5]+".status.json"))==null,"private-status-not-treated-as-feed-"+suffix);
}
foreach(string path in new[]{a+".json?q=1",a.ToUpperInvariant()+".json","short.json","%61"+a[1..]+".json",a+".other.json","x/../"+a+".json"})Check(MacPanelStatus.StatusUri(new Uri("https://panel.invalid/v2/sub/"+path))==null,"noncanonical-v2-path-rejected-"+path);
Check(MacPanelStatus.StatusUri(new Uri("https://panel.invalid/sub/legacy_token.json?k=one"))?.Query=="?k=one","legacy-mapping-preserved");
var item=MacProtocols.Single("vless://00000000-0000-4000-8000-000000000001@server.example.invalid:443?type=ws&security=tls&path=%2Fdemo#Fixture");item.ItemId="stable-item";
var uriA=new Uri("https://panel.invalid/v2/sub/"+a+".json");var uriB=new Uri("https://panel.invalid/v2/sub/"+b+".windows.json");
AppState Apply(AppState before,Uri uri,string body){var status=Read(body);string? source=PanelAccountStore2.ExistingSource(before,uri,status);var next=SubscriptionMerge.Apply(before,uri,[item],"Fixture",null,stableSource:source);var sub=next.Subscriptions.Single(s=>s.Url==uri.AbsoluteUri);PanelAccountStore2.Accept(next,uri,sub.Id,status);sub.StatusBody=body;return next;}
var state1=Apply(new(),uriA,Body());string sourceId=state1.Subscriptions.Single().Id,id=state1.Profiles.Single().Id;
var withoutLedger=state1.Copy();withoutLedger.PanelAccounts2.Clear();
Reject(()=>Apply(withoutLedger,uriA,Body(1,confirmed:9)),"cached-v2-body-retains-semantic-checkpoint-if-ledger-needs-migration");
var legacyState=SubscriptionMerge.Apply(new(),uriA,[item],"Legacy",null);
legacyState.Subscriptions.Single().StatusBody=JsonSerializer.Serialize(new{version=1,server_id=a,account_id=b,period_id=p,revision=5,account_status="active",expires_at=clock.AddDays(2),limit_bytes=100,used_bytes=30,metering_status="complete",sampled_at=clock,generated_at=clock});
Reject(()=>Apply(legacyState,uriA,Body(4)),"legacy-to-v2-cannot-reset-current-period-revision");
var migrated=Apply(legacyState,uriA,Body(5));Check(migrated.PanelAccounts2.Single().Value.Periods[p].ConfirmedHighwater==10,"legacy-used-not-reclassified-as-v2-confirmed");
var legacyRenewed=Apply(legacyState,uriA,Body(1,q,0,0,generated:clock.AddSeconds(1)));
Check(legacyRenewed.PanelAccounts2.Single().Value.Periods.ContainsKey(p),"legacy-current-period-checkpoint-retained-on-renew");
Reject(()=>Apply(legacyRenewed,uriA,Body(6,generated:clock.AddSeconds(2))),"legacy-retired-period-cannot-reappear-after-renew");
state1.Pinned.Add(id);state1.SelectedId=id;state1.PreferredPaths["sub:"+sourceId]=id;state1.OverrideSources[id]=item.Raw;state1.OverrideNames[id]=item.Name;
var rotated=Apply(state1,uriB,Body(2,confirmed:20));
Check(rotated.Subscriptions.Count==1&&rotated.Subscriptions.Single().Id==sourceId&&rotated.Profiles.Single().Id==id,"rotation-and-windows-alias-preserve-one-source-and-item");
Check(rotated.Pinned.Contains(id)&&rotated.SelectedId==id&&rotated.OverrideSources.ContainsKey(id)&&rotated.PreferredPaths["sub:"+sourceId]==id,"rotation-preserves-pins-overrides-manual-choice");
Reject(()=>Apply(rotated,uriA,Body()),"old-revision-rejected-after-token-rotation");
Reject(()=>Apply(rotated,uriB,Body(3,confirmed:19)),"confirmed-highwater-cannot-regress");
Reject(()=>Apply(rotated,uriB,Body(2,confirmed:21)),"equal-revision-semantic-change-rejected");
var timestamp=Apply(rotated,uriB,Body(2,confirmed:20,generated:clock.AddSeconds(1)));
Check(timestamp.PanelAccounts2.Single().Value.Periods[p].Revision==2,"timestamp-only-refresh-keeps-revision");
Reject(()=>Apply(timestamp,uriB,Body(2,confirmed:20)),"late-timestamp-response-rejected");
var unknownLater=Apply(timestamp,uriB,Body(3,confirmed:null,pending:null,state:"hold",generated:clock.AddSeconds(2)));
Reject(()=>Apply(unknownLater,uriB,Body(4,confirmed:19,generated:clock.AddSeconds(3))),"null-does-not-reset-confirmed-highwater");
var renewed=Apply(unknownLater,uriB,Body(1,q,confirmed:0,pending:0,generated:clock.AddSeconds(4)));
Check(renewed.PanelAccounts2.Single().Value.Periods.Count==2&&renewed.PanelAccounts2.Single().Value.Periods[q].ConfirmedHighwater==0,"new-period-has-independent-revision-and-highwater");
Reject(()=>Apply(renewed,uriB,Body(100,confirmed:99,generated:clock.AddSeconds(5))),"retired-period-replay-rejected");
Reject(()=>Apply(renewed,uriB,Change(Body(2,q,generated:clock.AddSeconds(5)),"account_id",a)),"same-source-identity-mismatch-rejected");
var separate=Apply(renewed,new Uri("https://other.invalid/v2/sub/"+a+".json"),Body());Check(separate.Subscriptions.Count==2&&separate.PanelAccounts2.Count==2,"unrelated-authority-does-not-share-identity-or-trust");
var directory=Directory.CreateTempSubdirectory();try{
 var store=new PrivateStore(directory.FullName,new Vault());store.Load<AppState>();store.Save(renewed);var restored=new PrivateStore(directory.FullName,new Vault()).Load<AppState>();
 Check(restored.PanelAccounts2.Single().Value.Periods.Count==2,"encrypted-persistence-retains-all-period-checkpoints");
 Reject(()=>Apply(restored,uriA,Body(100,generated:clock.AddSeconds(10))),"restart-does-not-reset-period-replay-protection");
}finally{directory.Delete(true);}
var receipt=new StatusReceipt(clock,clock,"session",1);
Check(PanelAccountStore2.Fresh(basic,receipt,"session",clock,TimeSpan.Zero),"HTTP-Date-generation-freshness");
Check(!PanelAccountStore2.Fresh(basic,receipt,"new-session",clock,TimeSpan.Zero),"restart-cannot-reuse-freshness");
Check(!PanelAccountStore2.Fresh(basic,receipt,"session",clock.AddSeconds(30),TimeSpan.Zero),"clock-jump-invalidates-freshness");
Check(!PanelAccountStore2.MeasurementFresh(basic with{SampledAt=null},receipt,TimeSpan.Zero)&&!PanelAccountStore2.MeasurementFresh(basic with{SampledAt=clock.AddHours(-1)},receipt,TimeSpan.Zero),"generated-and-HTTP-Date-do-not-invent-fresh-sample");
var cards=new AppState{Profiles=[item,MacProtocols.Single(item.Raw.Replace("#Fixture","#Two")),MacProtocols.Single(item.Raw.Replace("#Fixture","#Three"))]};for(int i=0;i<3;i++){cards.Profiles[i].CollectionId="card-"+i;cards.Expanded["card-"+i]=true;}
CollectionViewState.Normalize(cards);Check(cards.Expanded.Values.Count(v=>v)==1,"migrate-multiple-expanded-cards");CollectionViewState.Toggle(cards,"card-1");Check(cards.Expanded.Count==1&&cards.Expanded.GetValueOrDefault("card-1"),"opening-second-closes-first");CollectionViewState.Toggle(cards,"card-1");Check(cards.Expanded.Count==0,"all-closed-is-allowed");cards.SelectedId=cards.Profiles[2].Id;CollectionViewState.Normalize(cards);Check(cards.Expanded.Count==0,"selection-does-not-expand-card");
var exported=ProfileSharing.Document(new[]{item});Check(MacImport.Read(exported).Single().Raw==item.Raw,"shareable-file-export-roundtrip");Check(ProfileSharing.Document(new[]{item},true)==item.Raw,"single-QR-retains-original-sharing-text");
var fields=Importer.Fields(ManualProfiles.Native("ssh","Locked","server.example.invalid",22,"fixture","test"));fields[34]="0";var locked=MacProtocols.Single("rovunet://"+Convert.ToBase64String(Encoding.UTF8.GetBytes(string.Join('|',fields))));
Check(!ProfileSharing.Allowed(new[]{locked}),"sharing-bit-zero-detected");Reject(()=>ProfileSharing.Document(new[]{locked}),"restricted-profile-cannot-export");Reject(()=>ProfileSharing.Document(new[]{locked},true),"restricted-profile-cannot-create-QR");
Console.WriteLine($"Panel2/state/sharing: {checks} checks passed");
sealed class Vault:ISecretVault {public byte[] GetOrCreateKey()=>new byte[32];}
