using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Rovunet.Core;

namespace Rovunet.Platform;

// Separate from the strict legacy AccountStatus v1 and feed v1 contracts.
public sealed record PanelAccount2(string ServerId,string AccountId,string PeriodId,long Revision,
    string State,string LimitKind,long? LimitBytes,string ExpiryKind,DateTimeOffset? ExpiresAt,
    long? ConfirmedBytes,long? PendingBytes,string Coverage,string Measurement,
    DateTimeOffset? SampledAt,DateTimeOffset GeneratedAt)
{
    public override string ToString()=>"PanelAccount2(redacted)";
    public string SemanticFingerprint()=>Importer.Fingerprint(JsonSerializer.Serialize(new{
        ServerId,AccountId,PeriodId,State,LimitKind,LimitBytes,ExpiryKind,ExpiresAt,
        ConfirmedBytes,PendingBytes,Coverage,Measurement}));
    public static bool IsV2(string text){try{using var d=JsonDocument.Parse(text);return d.RootElement.TryGetProperty("version",out var v)&&Integer(v)==2;}catch{return false;}}
    public static PanelAccount2 Read(string text)
    {
        try{
            if(text.Length>65536)throw new SafeError("INVALID_STATUS");
            using var d=JsonDocument.Parse(text,new(){MaxDepth=4});var j=d.RootElement;
            string[] keys=["version","server_id","account_id","period_id","revision","account_status","limit_kind","limit_bytes","expiry_kind","expires_at","confirmed_bytes","pending_bytes","coverage","measurement","sampled_at","generated_at"];
            Importer.Keys(j,keys);if(j.EnumerateObject().Count()!=keys.Length||keys.Any(k=>!j.TryGetProperty(k,out _)))throw new SafeError("INVALID_STATUS");
            string Str(string k)=>j.GetProperty(k).GetString()??throw new SafeError("INVALID_STATUS");
            string Id(string k){var value=Str(k);return Regex.IsMatch(value,"\\A[0-9a-f]{32}\\z")?value:throw new SafeError("INVALID_STATUS");}
            string Choice(string k,params string[] allowed){string v=Str(k);return allowed.Contains(v)?v:throw new SafeError("INVALID_STATUS");}
            long? Number(string k)=>j.GetProperty(k).ValueKind==JsonValueKind.Null?null:Integer(j.GetProperty(k));
            DateTimeOffset? Time(string k,bool nullable){
                if(nullable&&j.GetProperty(k).ValueKind==JsonValueKind.Null)return null;
                string value=Str(k);
                if(value.Length>128||!Regex.IsMatch(value,"\\A[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2}(?:\\.[0-9]+)?(?:Z|[+-][0-9]{2}:[0-9]{2})\\z")||!DateTimeOffset.TryParse(value,CultureInfo.InvariantCulture,DateTimeStyles.None,out var parsed))throw new SafeError("INVALID_STATUS");
                return parsed.ToUniversalTime();
            }
            if(Integer(j.GetProperty("version"))!=2)throw new SafeError("INVALID_STATUS");
            long revision=Integer(j.GetProperty("revision"));if(revision<1)throw new SafeError("INVALID_STATUS");
            string state=Choice("account_status","active","expired","limit_reached","hold","archived");
            string limit=Choice("limit_kind","finite","unlimited","unknown"),expiry=Choice("expiry_kind","at","none","unknown");
            long? cap=Number("limit_bytes"),confirmed=Number("confirmed_bytes"),pending=Number("pending_bytes");
            var expires=Time("expires_at",true);
            if(limit=="finite"?cap is null or <=0:cap!=null)throw new SafeError("INVALID_STATUS");
            if(expiry=="at"?expires==null:expires!=null)throw new SafeError("INVALID_STATUS");
            return new(Id("server_id"),Id("account_id"),Id("period_id"),revision,state,limit,cap,expiry,expires,confirmed,pending,
                Choice("coverage","partial","unavailable","not_metered"),Choice("measurement","accounted_lower_bound","none","unknown"),Time("sampled_at",true),Time("generated_at",false)!.Value);
        }catch{throw new SafeError("INVALID_STATUS");}
    }
    // JSON Schema's integer is mathematical, so 1.0 and 1e0 are valid. Never
    // round via Double/Decimal: an int64 above 2^53 must remain exact.
    public static long Integer(JsonElement value)
    {
        if(value.ValueKind!=JsonValueKind.Number)throw new SafeError("INVALID_STATUS");
        string raw=value.GetRawText();var match=Regex.Match(raw,"\\A(-?)([0-9]+)(?:\\.([0-9]+))?(?:[eE]([+-]?[0-9]+))?\\z");
        if(!match.Success)throw new SafeError("INVALID_STATUS");
        string digits=(match.Groups[2].Value+match.Groups[3].Value).TrimStart('0');
        if(digits.Length==0)return 0;
        if(match.Groups[1].Length>0)throw new SafeError("INVALID_STATUS");
        string exp=match.Groups[4].Value,expDigits=exp.TrimStart('+','-').TrimStart('0');
        // A nonzero number with an exponent beyond this bound cannot be int64
        // within the 64-KiB document limit. Avoid allocating an enormous power.
        if(expDigits.Length>6)throw new SafeError("INVALID_STATUS");
        int exponent=expDigits.Length==0?0:int.Parse(expDigits,CultureInfo.InvariantCulture)*(exp.StartsWith('-')?-1:1);
        int scale=exponent-match.Groups[3].Length;
        if(scale>=0){if(scale+digits.Length>19)throw new SafeError("INVALID_STATUS");digits+=new string('0',scale);}
        else{
            if(-scale>=digits.Length)throw new SafeError("INVALID_STATUS");int remove=-scale;
            if(digits.AsSpan(digits.Length-remove).ContainsAnyExcept('0'))throw new SafeError("INVALID_STATUS");digits=digits[..(digits.Length-remove)];
        }
        if(!long.TryParse(digits,NumberStyles.None,CultureInfo.InvariantCulture,out long n))throw new SafeError("INVALID_STATUS");return n;
    }
}

public sealed class PanelPeriodCheckpoint
{
    public long Revision {get;set;}
    public long? ConfirmedHighwater {get;set;}
    public string SemanticFingerprint {get;set;}="";
    public DateTimeOffset GeneratedAt {get;set;}
}
public sealed class PanelAccountCheckpoint
{
    public string SourceId {get;set;}="";
    public string Authority {get;set;}="";
    public string ServerId {get;set;}="";
    public string AccountId {get;set;}="";
    public string CurrentPeriodId {get;set;}="";
    public Dictionary<string,PanelPeriodCheckpoint> Periods {get;set;}=[];
}

public static class PanelAccountStore2
{
    public static string Authority(Uri uri)=>uri.Scheme.ToLowerInvariant()+"://"+uri.IdnHost.ToLowerInvariant()+":"+uri.Port;
    static string Key(Uri uri,PanelAccount2 status)=>Importer.Fingerprint(Authority(uri)+"/"+status.ServerId+"/"+status.AccountId);
    static void Conflict()=>throw new SafeError("MAC_PANEL_STATUS_CONFLICT");
    public static string? ExistingSource(AppState state,Uri uri,PanelAccount2 status)
    {
        if(state.PanelAccounts2.TryGetValue(Key(uri,status),out var checkpoint)){
            if(checkpoint.Authority!=Authority(uri)||checkpoint.ServerId!=status.ServerId||checkpoint.AccountId!=status.AccountId)Conflict();
            return checkpoint.SourceId;
        }
        // An upgrade can bind to a previously verified legacy identity. URL
        // resemblance or a provider header alone is never an identity witness.
        var matches=state.Subscriptions.Where(s=>MacPanelStatus.SameAuthority(uri,new Uri(s.Url))&&SameIdentity(s.StatusBody,status)).ToArray();
        if(matches.Length>1)Conflict();return matches.SingleOrDefault()?.Id;
    }
    static bool SameIdentity(string body,PanelAccount2 next){
        try{if(PanelAccount2.IsV2(body)){var old=PanelAccount2.Read(body);return old.ServerId==next.ServerId&&old.AccountId==next.AccountId;}
            var legacy=MacLegacyAccountStatus.Read(body);return legacy.ServerId.Equals(next.ServerId,StringComparison.OrdinalIgnoreCase)&&legacy.AccountId.Equals(next.AccountId,StringComparison.OrdinalIgnoreCase);
        }catch(SafeError){return false;}
    }
    // The caller owns a copy and persists the complete state atomically. Keep
    // historical period checkpoints; rotation and aliases never reset them.
    public static void Accept(AppState state,Uri uri,string sourceId,PanelAccount2 status)
    {
        string key=Key(uri,status);string authority=Authority(uri);
        var bound=state.PanelAccounts2.Values.FirstOrDefault(p=>p.SourceId==sourceId);
        if(bound!=null&&(bound.Authority!=authority||bound.ServerId!=status.ServerId||bound.AccountId!=status.AccountId))Conflict();
        var sub=state.Subscriptions.Single(s=>s.Id==sourceId);
        if(sub.StatusBody.Length>0&&!SameIdentity(sub.StatusBody,status))Conflict();
        if(!state.PanelAccounts2.TryGetValue(key,out var checkpoint)){
            checkpoint=new(){SourceId=sourceId,Authority=authority,ServerId=status.ServerId,AccountId=status.AccountId};
            if(sub.StatusBody.Length>0){
                if(PanelAccount2.IsV2(sub.StatusBody)){
                    var cached=PanelAccount2.Read(sub.StatusBody);checkpoint.CurrentPeriodId=cached.PeriodId;
                    checkpoint.Periods[cached.PeriodId]=new(){Revision=cached.Revision,ConfirmedHighwater=cached.ConfirmedBytes,SemanticFingerprint=cached.SemanticFingerprint(),GeneratedAt=cached.GeneratedAt};
                }else{
                    var legacy=MacLegacyAccountStatus.Read(sub.StatusBody);checkpoint.CurrentPeriodId=legacy.PeriodId.ToLowerInvariant();
                    // Legacy used_bytes cannot be reclassified as confirmed or
                    // pending. Retain its revision/period witness without inventing a count.
                    checkpoint.Periods[checkpoint.CurrentPeriodId]=new(){Revision=legacy.Revision,SemanticFingerprint="legacy:"+Importer.Fingerprint(sub.StatusBody),GeneratedAt=legacy.GeneratedAt};
                }
            }
        }
        if(checkpoint.SourceId!=sourceId)Conflict();
        var current=checkpoint.Periods.GetValueOrDefault(checkpoint.CurrentPeriodId);
        bool samePeriod=checkpoint.CurrentPeriodId==status.PeriodId;
        if(!samePeriod&&current!=null&&(checkpoint.Periods.ContainsKey(status.PeriodId)||status.GeneratedAt<current.GeneratedAt))Conflict();
        var previous=checkpoint.Periods.GetValueOrDefault(status.PeriodId);string semantic=status.SemanticFingerprint();
        if(previous!=null&&(status.Revision<previous.Revision||status.Revision==previous.Revision&&!previous.SemanticFingerprint.StartsWith("legacy:",StringComparison.Ordinal)&&semantic!=previous.SemanticFingerprint||
            status.GeneratedAt<previous.GeneratedAt||
            status.ConfirmedBytes is {} count&&previous.ConfirmedHighwater is {} high&&count<high))Conflict();
        if(previous==null&&checkpoint.Periods.Count>=4096)Conflict();
        checkpoint.Periods[status.PeriodId]=new(){Revision=status.Revision,ConfirmedHighwater=status.ConfirmedBytes??previous?.ConfirmedHighwater,
            SemanticFingerprint=semantic,GeneratedAt=previous!=null&&previous.GeneratedAt>status.GeneratedAt?previous.GeneratedAt:status.GeneratedAt};
        checkpoint.CurrentPeriodId=status.PeriodId;state.PanelAccounts2[key]=checkpoint;
    }
    public static bool Fresh(PanelAccount2 status,StatusReceipt? receipt,string session,DateTimeOffset now,TimeSpan elapsed)
    {
        if(receipt is not {ServerDate:not null,Tick:>0}||receipt.Session!=session||elapsed<TimeSpan.Zero||elapsed>TimeSpan.FromMinutes(15)||Math.Abs(((now-receipt.Received)-elapsed).TotalSeconds)>5)return false;
        var serverNow=receipt.ServerDate.Value+elapsed;
        return (serverNow-status.GeneratedAt).TotalSeconds is >=-5 and <=900;
    }
    public static bool MeasurementFresh(PanelAccount2 status,StatusReceipt? receipt,TimeSpan elapsed)=>
        status.Coverage=="not_metered"&&status.Measurement=="none"||
        status.Coverage=="partial"&&status.Measurement=="accounted_lower_bound"&&receipt?.ServerDate is {} date&&status.SampledAt is {} sample&&
        (date+elapsed-sample).TotalSeconds is >=-5 and <=900;
}
