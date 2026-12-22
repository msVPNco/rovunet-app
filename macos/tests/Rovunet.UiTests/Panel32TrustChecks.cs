using System.Globalization;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Text.Json.Nodes;
using Rovunet.Core;
using Rovunet.Platform;

static class Panel32TrustChecks
{
    public static void Run(Action<bool,string> check)
    {
        var now=DateTimeOffset.UtcNow;
        string Make(DateTimeOffset start,DateTimeOffset end){using var key=ECDsa.Create(ECCurve.NamedCurves.nistP256);var request=new CertificateRequest("CN=slip.fixture.invalid",key,HashAlgorithmName.SHA256);using var cert=request.CreateSelfSigned(start,end);return cert.ExportCertificatePem();}
        string pem=Make(now.AddDays(-1),now.AddDays(2));var certificate=MacSlipTrust.Certificate(pem,now);
        void Reject(Action f,string label){bool rejected=false;try{f();}catch(SafeError){rejected=true;}check(rejected,"panel32-trust-reject-"+label);}
        const string token="aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",account="bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb",period="11111111111111111111111111111111";
        var uri=new Uri("https://panel.fixture.invalid/sub/"+token+".json");
        string Status(string currentPeriod=period,string state="active")=>JsonSerializer.Serialize(new{version=1,server_id=token,account_id=account,period_id=currentPeriod,revision=2,account_status=state,expires_at=(string?)null,limit_bytes=(long?)null,used_bytes=(long?)null,metering_status="not_metered",sampled_at=(string?)null,generated_at=now});
        var profile=MacProtocols.Single(ManualProfiles.Dns("slipstream","Synthetic","t.fixture.invalid","1.1.1.1:53","udp","","","22","",""));profile.ItemId="slipstream-socks";
        var state=SubscriptionMerge.Apply(new(),uri,[profile],"Synthetic",null);profile=state.Profiles.Single();state.Subscriptions.Single().StatusBody=Status();
        var binding=MacSlipTrust.Bind(state,profile,Status());
        string Body(SlipPublicCertificate c)=>JsonSerializer.Serialize(new{version=1,server_id=token,account_id=account,period_id=period,items=new[]{new{profile_id=profile.ItemId,transport="slipstream",domain=binding.Domain,certificate_pem=c.Pem,certificate_sha256=c.DerSha256,not_after=c.NotAfter.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'",CultureInfo.InvariantCulture)}}});
        string body=Body(certificate);
        check(certificate.DerSha256!=certificate.SpkiSha256,"panel32-trust-DER-and-SPKI-distinct");
        check(MacSlipTrust.Read(body,binding,now).Pem==certificate.Pem,"panel32-trust-positive-companion");
        foreach(string prefix in new[]{"/sub/","/v2/sub/"})foreach(string alias in new[]{".json",".windows.json"}){
            var input=new Uri("https://panel.fixture.invalid"+prefix+token+alias);
            check(MacSlipTrust.CompanionUri(input)?.AbsoluteUri=="https://panel.fixture.invalid"+prefix+token+".trust.json","panel32-trust-map-"+prefix+alias);
        }
        foreach(string suffix in new[]{".windows.trust.json",".json?nonce=1",".json#fragment",".json/",".other.json"}){
            bool blocked;try{blocked=MacSlipTrust.CompanionUri(new Uri("https://panel.fixture.invalid/sub/"+token+suffix))==null;}catch(SafeError){blocked=true;}
            check(blocked,"panel32-trust-reject-source-"+suffix);
        }
        var companion=MacSlipTrust.CompanionUri(uri)!;
        foreach(string destination in new[]{"https://other.fixture.invalid"+companion.AbsolutePath,"http://panel.fixture.invalid"+companion.AbsolutePath,"https://panel.fixture.invalid:8443"+companion.AbsolutePath,"https://panel.fixture.invalid/other.json","https://panel.fixture.invalid"+companion.AbsolutePath+"?nonce=1"})
            check(!MacSlipTrust.RedirectAllowed(companion,new Uri(destination)),"panel32-trust-cross-origin-or-path-redirect-blocked");
        check(MacSlipTrust.RedirectAllowed(companion,companion),"panel32-trust-canonical-same-origin-redirect-policy");
        foreach(var changed in new[]{binding with{ServerId=account},binding with{AccountId=token},binding with{PeriodId=account},binding with{ItemId="other"},binding with{Domain="other.fixture.invalid"}})
            Reject(()=>MacSlipTrust.Read(body,changed,now),"wrong-account-period-item-domain");
        var digest=JsonNode.Parse(body)!;digest["items"]![0]!["certificate_sha256"]=certificate.SpkiSha256;
        Reject(()=>MacSlipTrust.Read(digest.ToJsonString(),binding,now),"SPKI-supplied-as-DER");
        digest["items"]![0]!["certificate_sha256"]=new string('0',64);Reject(()=>MacSlipTrust.Read(digest.ToJsonString(),binding,now),"digest-mismatch");
        var expiry=JsonNode.Parse(body)!;expiry["items"]![0]!["not_after"]=now.ToString("O");Reject(()=>MacSlipTrust.Read(expiry.ToJsonString(),binding,now),"not-after-mismatch");
        Reject(()=>MacSlipTrust.Certificate(Make(now.AddDays(-3),now.AddDays(-1)),now),"expired");
        Reject(()=>MacSlipTrust.Certificate(Make(now.AddDays(1),now.AddDays(3)),now),"not-yet-valid");
        foreach(string malformed in new[]{pem+pem,"junk\n"+pem,pem+"\n-----BEGIN PRIVATE KEY-----\nAA==\n-----END PRIVATE KEY-----",pem+" trailing"})
            Reject(()=>MacSlipTrust.Certificate(malformed,now),"mixed-or-multiple-PEM");
        Reject(()=>MacSlipTrust.Read(body.Replace("\"version\":1","\"version\":1,\"version\":1"),binding,now),"duplicate-root-key");
        var duplicate=JsonNode.Parse(body)!;duplicate["items"]!.AsArray().Add(duplicate["items"]![0]!.DeepClone());Reject(()=>MacSlipTrust.Read(duplicate.ToJsonString(),binding,now),"duplicate-item");
        Reject(()=>MacSlipTrust.Read(new string(' ',MacSlipTrust.MaximumBytes)+body,binding,now),"oversized-body");
        MacSlipTrust.Enroll(state,profile,binding,certificate,now);
        check(MacSlipTrust.Stored(state,profile,now)==certificate.Pem&&state.SlipCertificates.Count==0,"panel32-trust-full-tuple-persisted-without-domain-broadcast");
        var restored=state.Copy();check(MacSlipTrust.Stored(restored,restored.Profiles.Single(),now)==certificate.Pem,"panel32-trust-serialization-restart-keeps-binding");
        var changedCertificate=MacSlipTrust.Certificate(Make(now.AddDays(-1),now.AddDays(3)),now);
        string before=JsonSerializer.Serialize(state);
        Reject(()=>MacSlipTrust.Enroll(state,profile,binding,changedCertificate,now),"changed-pin-on-normal-refresh");
        check(JsonSerializer.Serialize(state)==before,"panel32-trust-failed-refresh-keeps-entire-state");
        var renewed=state.Copy();renewed.Subscriptions.Single().StatusBody=Status(account);var renewal=MacSlipTrust.Bind(renewed,profile,Status(account));
        MacSlipTrust.Enroll(renewed,profile,renewal,certificate,now);
        check(renewed.PanelSlipPins.Count==2&&MacSlipTrust.Stored(renewed,profile,now)==certificate.Pem,"panel32-trust-renew-same-certificate-retains-old-period");
        Reject(()=>MacSlipTrust.Enroll(renewed,profile,renewal,changedCertificate,now),"renewal-not-rotation-permission");
        MacSlipTrust.Enroll(renewed,profile,renewal,changedCertificate,now,explicitRecovery:true);
        check(MacSlipTrust.Stored(renewed,profile,now)==changedCertificate.Pem&&renewed.PanelSlipPins[binding.Key].DerSha256==certificate.DerSha256,"panel32-trust-explicit-recovery-does-not-delete-old-history");
        var missing=state.Copy();missing.Subscriptions.Single().StatusBody="";Reject(()=>MacSlipTrust.Bind(missing,profile,"{}"),"missing-status");
        var hold=state.Copy();hold.Subscriptions.Single().StatusBody=Status(state:"archived");Reject(()=>MacSlipTrust.Stored(hold,profile,now),"inactive-account-not-admitted");
        Reject(()=>MacSlipTrust.RequireRecentStatus(Status(),null),"missing-HTTP-Date");
        Reject(()=>MacSlipTrust.RequireRecentStatus(Status(),now.AddHours(1)),"old-generated-time-not-freshened-by-Date");
        var old=SubscriptionMerge.Apply(new(),uri,[profile],"Synthetic",null);var oldProfile=old.Profiles.Single();old.Subscriptions.Single().StatusBody=Status();
        old.SlipCertificates[SlipCertificate.Scope(oldProfile)]=pem;
        var oldBinding=MacSlipTrust.Bind(old,oldProfile,Status());MacSlipTrust.Enroll(old,oldProfile,oldBinding,certificate,now);
        check(old.SlipCertificates.Count==1&&old.PanelSlipPins.Count==1,"panel32-trust-unambiguous-legacy-migration-keeps-old-entry");
        var two=SubscriptionMerge.Apply(new(),uri,[profile],"One",null);var first=two.Profiles.Single();two.Subscriptions.Single().StatusBody=Status();
        two=SubscriptionMerge.Apply(two,new Uri("https://other.fixture.invalid/sub/"+account+".json"),[profile],"Two",null);
        two.SlipCertificates[SlipCertificate.Scope(first)]=pem;
        Reject(()=>MacSlipTrust.Enroll(two,first,MacSlipTrust.Bind(two,first,Status()),certificate,now),"ambiguous-old-domain-two-accounts");
        check(two.PanelSlipPins.Count==0&&two.SlipCertificates.Count==1,"panel32-trust-ambiguous-migration-preserves-old-data");
        var other=two.Profiles.Single(p=>p.SourceId!=first.SourceId);two.Subscriptions.Single(s=>s.Id==other.SourceId).StatusBody=Status();
        check(MacSlipTrust.Stored(two,other,now)=="","panel32-trust-never-reuses-domain-pin-in-another-source");
    }
}
