using System.Globalization;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Rovunet.Core;

namespace Rovunet.Platform;

public sealed record SlipBinding(string SourceId,string Origin,string ServerId,string AccountId,string PeriodId,string ItemId,string Domain)
{
    [JsonIgnore] public string Key=>Importer.Fingerprint(JsonSerializer.Serialize(this));
    public override string ToString()=>"SlipBinding(redacted)";
}
public sealed record SlipPublicCertificate(string Pem,string DerSha256,string SpkiSha256,DateTimeOffset NotAfter)
{
    public override string ToString()=>"SlipPublicCertificate(redacted)";
}
public sealed record PanelSlipPin(SlipBinding Binding,string CertificatePem,string DerSha256,DateTimeOffset ReceivedAt,string Method)
{
    public override string ToString()=>"PanelSlipPin(redacted)";
}

// macOS-owned companion adapter. The Windows-linked legacy domain store remains
// readable and is never cleared or promoted across sources on mere URL resemblance.
public static class MacSlipTrust
{
    public const int MaximumBytes=262144;
    static SafeError Invalid()=>new("MAC_SLIP_COMPANION_INVALID");
    public static string Domain(Profile p)=>NormalizeDomain(Importer.Fields(p.Raw)[3]);
    static string NormalizeDomain(string value)
    {
        try{
            if(value.Length is <1 or >253||value.Any(char.IsControl))throw Invalid();
            string domain=new IdnMapping().GetAscii(value.TrimEnd('.')).ToLowerInvariant();
            if(Uri.CheckHostName(domain)!=UriHostNameType.Dns)throw Invalid();
            return domain;
        }catch{throw Invalid();}
    }
    public static Uri? CompanionUri(Uri source)
    {
        _=SubscriptionUrls.Validate(source.AbsoluteUri);
        if(source.Query.Length>0||source.Fragment.Length>0)return null;
        var match=Regex.Match(source.AbsolutePath,"\\A(/(?:v2/)?sub/)([0-9a-f]{32})(?:\\.windows)?\\.json\\z");
        if(!match.Success)return null;
        // Reject escaped aliases and paths normalized by Uri (including ../).
        if(!CanonicalPath(source))return null;
        return new UriBuilder(source){Path=match.Groups[1].Value+match.Groups[2].Value+".trust.json"}.Uri;
    }
    public static bool IsCompanion(Uri uri)=>Regex.IsMatch(uri.AbsolutePath,"\\A/(?:v2/)?sub/[0-9a-f]{32}\\.trust\\.json\\z");
    public static bool RedirectAllowed(Uri from,Uri to)=>MacPanelStatus.SameAuthority(from,to)&&
        IsCompanion(to)&&to.AbsolutePath==from.AbsolutePath&&to.Query.Length==0&&to.Fragment.Length==0&&
        CanonicalPath(to);
    static bool CanonicalPath(Uri uri)
    {
        string original=uri.OriginalString;int authority=original.IndexOf("://",StringComparison.Ordinal)+3;
        int slash=original.IndexOf('/',authority);
        return slash>=0&&original[slash..]==uri.AbsolutePath&&!original[slash..].Contains('%');
    }
    public static SlipBinding Bind(AppState state,Profile profile,string statusBody)
    {
        var saved=state.Profiles.SingleOrDefault(p=>p.Id==profile.Id);
        var source=state.Subscriptions.SingleOrDefault(s=>s.Id==profile.SourceId);
        if(saved==null||saved.Raw!=profile.Raw||saved.SourceId!=profile.SourceId||saved.ItemId!=profile.ItemId||
           source==null||profile.ItemId.Length==0)throw new SafeError("MAC_SLIP_STATUS_REQUIRED");
        var uri=new Uri(source.Url);
        if(CompanionUri(uri)==null)throw new SafeError("MAC_SLIP_COMPANION_UNAVAILABLE");
        string server,account,period,accountState;DateTimeOffset? expiry;
        if(MacPanelStatus.IsV2Feed(uri)){
            var status=PanelAccount2.Read(statusBody);server=status.ServerId;account=status.AccountId;period=status.PeriodId;
            accountState=status.State;expiry=status.ExpiresAt;
        }else{
            var status=MacLegacyAccountStatus.Read(statusBody);server=status.ServerId;account=status.AccountId;period=status.PeriodId;
            accountState=status.State;expiry=status.ExpiresAt;
        }
        if(accountState!="active"||expiry is {} at&&at<=DateTimeOffset.UtcNow)throw new SafeError("MAC_SLIP_ACCOUNT_UNAVAILABLE");
        return new(source.Id,PanelAccountStore2.Authority(uri),server.ToLowerInvariant(),account.ToLowerInvariant(),period.ToLowerInvariant(),profile.ItemId,Domain(profile));
    }
    public static void RequireRecentStatus(string statusBody,DateTimeOffset? httpDate)
    {
        var generated=PanelAccount2.IsV2(statusBody)?PanelAccount2.Read(statusBody).GeneratedAt:MacLegacyAccountStatus.Read(statusBody).GeneratedAt;
        if(httpDate==null||(httpDate.Value-generated).TotalSeconds is <-5 or >900)throw new SafeError("MAC_SLIP_STATUS_REQUIRED");
    }
    public static SlipPublicCertificate Certificate(string pem,DateTimeOffset now,string? digest=null,string? notAfter=null)
    {
        try{
            if(Encoding.UTF8.GetByteCount(pem)>65536)throw Invalid();
            var text=pem.AsSpan().Trim();
            if(!PemEncoding.TryFind(text,out var fields)||text[fields.Label].ToString()!="CERTIFICATE"||
               fields.Location.GetOffsetAndLength(text.Length)!=(0,text.Length))throw Invalid();
            byte[] der=Convert.FromBase64String(text[fields.Base64Data].ToString());
            using var cert=X509CertificateLoader.LoadCertificate(der);
            if(!cert.RawData.AsSpan().SequenceEqual(der))throw Invalid();
            var end=new DateTimeOffset(cert.NotAfter.ToUniversalTime());
            if(now<cert.NotBefore.ToUniversalTime()||now>=end)throw new SafeError("MAC_SLIP_CERT_EXPIRED");
            string hash=Convert.ToHexStringLower(SHA256.HashData(cert.RawData));
            if(digest!=null&&(!Regex.IsMatch(digest,"\\A[0-9a-f]{64}\\z")||digest!=hash))throw Invalid();
            if(notAfter!=null&&(!Regex.IsMatch(notAfter,"\\A[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2}(?:\\.[0-9]+)?Z\\z")||
               !DateTimeOffset.TryParse(notAfter,CultureInfo.InvariantCulture,DateTimeStyles.None,out var declared)||declared!=end))throw Invalid();
            string spki=Convert.ToHexStringLower(SHA256.HashData(cert.PublicKey.ExportSubjectPublicKeyInfo()));
            return new(cert.ExportCertificatePem(),hash,spki,end);
        }catch(SafeError){throw;}catch{throw Invalid();}
    }
    public static SlipPublicCertificate Read(string body,SlipBinding binding,DateTimeOffset now)
    {
        try{
            if(Encoding.UTF8.GetByteCount(body)>MaximumBytes)throw Invalid();
            using var doc=JsonDocument.Parse(body,new(){MaxDepth=5});var root=doc.RootElement;
            Exact(root,["version","server_id","account_id","period_id","items"]);
            if(PanelAccount2.Integer(root.GetProperty("version"))!=1)throw Invalid();
            foreach(var (key,value) in new[]{("server_id",binding.ServerId),("account_id",binding.AccountId),("period_id",binding.PeriodId)})
                if(root.GetProperty(key).GetString()!=value)throw new SafeError("MAC_SLIP_BINDING_CONFLICT");
            var items=root.GetProperty("items");if(items.ValueKind!=JsonValueKind.Array||items.GetArrayLength()>1000)throw Invalid();
            var seen=new HashSet<string>();SlipPublicCertificate? selected=null;
            foreach(var item in items.EnumerateArray()){
                Exact(item,["profile_id","transport","domain","certificate_pem","certificate_sha256","not_after"]);
                string Text(string key)=>item.GetProperty(key).GetString()??throw Invalid();
                string id=Text("profile_id");if(string.IsNullOrWhiteSpace(id)||id.Length>200||!seen.Add(id)||Text("transport")!="slipstream")throw Invalid();
                string domain=NormalizeDomain(Text("domain"));
                var certificate=Certificate(Text("certificate_pem"),now,Text("certificate_sha256"),Text("not_after"));
                if(id==binding.ItemId){if(domain!=binding.Domain)throw new SafeError("MAC_SLIP_BINDING_CONFLICT");selected=certificate;}
            }
            return selected??throw new SafeError("MAC_SLIP_ITEM_MISSING");
        }catch(SafeError){throw;}catch{throw Invalid();}
    }
    static void Exact(JsonElement j,string[] keys)
    {
        Importer.Keys(j,keys);
        if(j.EnumerateObject().Count()!=keys.Length||keys.Any(k=>!j.TryGetProperty(k,out _)))throw Invalid();
    }
    public static string Stored(AppState state,Profile profile,DateTimeOffset now)
    {
        var source=state.Subscriptions.SingleOrDefault(s=>s.Id==profile.SourceId);
        if(source==null)throw new SafeError("MAC_SLIP_STATUS_REQUIRED");
        if(source.StatusBody.Length==0)return "";
        var binding=Bind(state,profile,source.StatusBody);
        if(!state.PanelSlipPins.TryGetValue(binding.Key,out var pin))return "";
        if(pin.Binding!=binding)throw new SafeError("MAC_SLIP_BINDING_CONFLICT");
        return Certificate(pin.CertificatePem,now,pin.DerSha256).Pem;
    }
    public static void Enroll(AppState state,Profile profile,SlipBinding binding,SlipPublicCertificate certificate,DateTimeOffset now,bool explicitRecovery=false)
    {
        // The wire format is Gregorian ISO-8601 regardless of the user's calendar:
        // fa-IR would otherwise write the Persian year and fail its own comparison.
        certificate=Certificate(certificate.Pem,now,certificate.DerSha256,certificate.NotAfter.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'",CultureInfo.InvariantCulture));
        var source=state.Subscriptions.Single(s=>s.Id==profile.SourceId);
        if(Bind(state,profile,source.StatusBody)!=binding)throw new SafeError("MAC_SLIP_BINDING_CONFLICT");
        // All periods for this source/item retain their identity. Renewing a
        // period alone cannot authorize replacement of its certificate.
        var prior=state.PanelSlipPins.Values.Where(p=>p.Binding.SourceId==binding.SourceId&&p.Binding.ItemId==binding.ItemId).ToArray();
        if(!explicitRecovery&&prior.Any(p=>p.Binding.Origin!=binding.Origin||p.Binding.ServerId!=binding.ServerId||p.Binding.AccountId!=binding.AccountId||
            p.Binding.Domain!=binding.Domain||p.DerSha256!=certificate.DerSha256))throw new SafeError("MAC_SLIP_PIN_CHANGED");
        string legacy=state.SlipCertificates.GetValueOrDefault(profile.Id,state.SlipCertificates.GetValueOrDefault(SlipCertificate.Scope(profile),""));
        if(!explicitRecovery&&legacy.Length>0){
            var legacyCert=Certificate(legacy,now);
            if(legacyCert.DerSha256!=certificate.DerSha256)throw new SafeError("MAC_SLIP_PIN_CHANGED");
            bool profilePin=state.SlipCertificates.ContainsKey(profile.Id);
            bool unambiguous=state.Profiles.Where(p=>TransportPlan.UsesSlip(p.Raw)&&Domain(p)==binding.Domain).All(p=>p.SourceId==binding.SourceId);
            if(!profilePin&&!unambiguous)throw new SafeError("MAC_SLIP_MIGRATION_NEEDED");
        }
        if(state.PanelSlipPins.Count>=4096&&!state.PanelSlipPins.ContainsKey(binding.Key))throw new SafeError("MAC_SLIP_MIGRATION_NEEDED");
        state.PanelSlipPins[binding.Key]=new(binding,certificate.Pem,certificate.DerSha256,now,explicitRecovery?"reviewed-file":"https-companion");
        // Keep legacy domain/profile entries for rollback. Never broadcast this
        // source-scoped record back into the legacy domain-wide store.
    }
}
