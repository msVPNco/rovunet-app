using Rovunet.Core;
using System.Text.Json;

namespace Rovunet.Platform;

public sealed record StatusReceipt(DateTimeOffset Received,DateTimeOffset? ServerDate,string Session="",long Tick=0);

public sealed record DonationItem(string Item,string Donation,DateTimeOffset? Expires,long? Used,DateTimeOffset? Sample,DateTimeOffset? Created=null);
public sealed record DonationReading(DateTimeOffset? Created,long Used,DateTimeOffset Sample);

// Park user-owned customisations in the encrypted store. The shelf is
// outside Profiles and is never enumerated by the engine or selection code.
public sealed record RetiredEdit(Profile Row,bool Pinned,string? Original,string? OriginalName,bool Referenced)
{
    public override string ToString()=>"RetiredEdit(redacted)";
}
public sealed record RefreshReceipt(DateTimeOffset At,DateTimeOffset? Server,string Digest,int Added,int Changed,int Removed,string Reason);

public sealed class AppState
{
    public Dictionary<string,RetiredEdit> RetiredEdits {get;set;}=[];
    public bool RetiredLayer(Profile row){
        if(!ChainProfiles.IsChain(row.Raw)||RetiredEdits.Count==0)return false;
        try{return ChainProfiles.Read(row.Raw).Layers.Any(layer=>RetiredEdits.ContainsKey(layer.Id));}
        catch{return true;}
    }

    public Dictionary<string,DonationItem> DonationPaths {get;set;}=[];
    public Dictionary<string,DonationReading> DonationReadings {get;set;}=[];

    // Encrypted checkpoints outlive a removed path. A publisher can replace
    // all path IDs in one donation; only a newer creation is a renewal.
    public void ObserveDonation(DonationItem item)
    {
        if(DonationReadings.TryGetValue(item.Donation,out var old)){
            if(old.Created!=null&&(item.Created==null||item.Created<old.Created))throw new SafeError("ROVUNET_FREE_UNVERIFIED");
            if(old.Created==null||item.Created==old.Created){
                if(item.Sample==null||item.Used==null||item.Sample<old.Sample||item.Used<old.Used||
                    item.Sample==old.Sample&&item.Used!=old.Used)throw new SafeError("ROVUNET_FREE_UNVERIFIED");
            }
        }
        if(item is { Sample:{} at,Used:{} count })DonationReadings[item.Donation]=new(item.Created,count,at);
    }
    public Dictionary<string,RefreshReceipt> Refreshes {get;set;}=[];
    public HashSet<string> ScheduledSources {get;set;}=[];
    public HashSet<string> SkipRefreshOnOpen {get;set;}=[];
    public List<Profile> Profiles {get;set;}=[];
    public Dictionary<string,StatusReceipt> StatusReceipts {get;set;}=[];
    public Dictionary<string,PanelAccountCheckpoint> PanelAccounts2 {get;set;}=[];
    public DateTimeOffset? FreeCatalogGeneratedAt {get;set;}
    public string FreeCatalogDigest {get;set;}="";
    public List<Subscription> Subscriptions {get;set;}=[];
    public Dictionary<string,string> OverrideSources {get;set;}=[];
    public Dictionary<string,string> OverrideNames {get;set;}=[];
    public Dictionary<string,TlsCertificateApproval> TlsExceptions {get;set;}=[];
    public Dictionary<string,string> SshKeys {get;set;}=[];
    public Dictionary<string,string> SlipCertificates {get;set;}=[];
    public Dictionary<string,PanelSlipPin> PanelSlipPins {get;set;}=[];
    public Dictionary<string,bool> Expanded {get;set;}=[];
    public Dictionary<string,string> CollectionCountryFilters {get;set;}=[];
    public string WarpCountry {get;set;}="";
    public string CountryFilter {get;set;}="";
    public Dictionary<string,Measurement> Measurements {get;set;}=[];
    public Dictionary<string,Measurement> QuickMeasurements {get;set;}=[];
    public Dictionary<string,string> LastTestKinds {get;set;}=[];
    public Dictionary<string,PathSelectionMode> SelectionModes {get;set;}=[];
    public Dictionary<string,string> PreferredPaths {get;set;}=[];
    public Dictionary<string,DateTimeOffset> LastConnected {get;set;}=[];
    public HashSet<string> Pinned {get;set;}=[];
    public Dictionary<string,GroupUndo> GroupUndo {get;set;}=[];
    public string SelectedId {get;set;}="";
    public string Language {get;set;}="fa";
    public string Theme {get;set;}="system";
    public string ProbeUrl {get;set;}="https://example.com/";
    public bool CloseToTray {get;set;}=true;
    public bool LiveLatency {get;set;}
    public bool ReducedMotion {get;set;}
    public bool ProbeFallbacks {get;set;}
    public int LocalHttpPort {get;set;}
    public int LocalSocksPort {get;set;}
    public bool SystemProxy {get;set;}=true;
    public bool SystemTun {get;set;}
    public bool TunKillSwitch {get;set;}
    public bool BypassLan {get;set;}=true;
    public bool DnsLeakProtection {get;set;}=true;
    public List<string> SplitTunnelApps {get;set;}=[];
    public bool GlobalResolverEnabled {get;set;}
    public string GlobalResolverList {get;set;}="";
    public bool DnsPoolEnabled {get;set;}
    public string DnsPoolList {get;set;}="";
    public bool DnsPoolVerify {get;set;}
    public int SleepTimerMinutes {get;set;}
    public double WindowWidth {get;set;}
    public double WindowHeight {get;set;}
    public int LayoutVersion {get;set;}
    public ScanCheckpoint? Scan {get;set;} // Latest plan (also reads dev.1–4 data).
    public List<ScanCheckpoint> EarlierScans {get;set;}=[];
    public ScanCheckpoint? FindScan(string id,string fingerprint)=>new[]{Scan}.Concat(EarlierScans)
        .FirstOrDefault(s=>s!=null&&s.ProfileId==id&&s.ProfileFingerprint==fingerprint);
    public void SaveScan(ScanCheckpoint? next){
        if(next==null)return;
        if(Scan!=null&&(Scan.ProfileId!=next.ProfileId||Scan.ProfileFingerprint!=next.ProfileFingerprint)){
            EarlierScans.RemoveAll(p=>p.ProfileId==Scan.ProfileId||p.ProfileId==next.ProfileId);
            if(Scan.ProfileId!=next.ProfileId)EarlierScans.Insert(0,Scan);
            int bytes=0;int keep=0;
            foreach(var old in EarlierScans.Take(3)){bytes+=JsonSerializer.SerializeToUtf8Bytes(old).Length;if(bytes>2*1024*1024)break;keep++;}
            if(keep<EarlierScans.Count)EarlierScans.RemoveRange(keep,EarlierScans.Count-keep);
        }
        Scan=next;
    }
    public string ResolverBank {get;set;}="resolvers.txt";
    public int ScanLimit {get;set;}=256;
    public List<DiagnosticEvent> RecentDiagnostics {get;set;}=[];
    public AppState Copy()=>JsonSerializer.Deserialize<AppState>(JsonSerializer.Serialize(this))!;
    public override string ToString()=>"AppState(redacted)";
}

public sealed record Measurement(bool Verified,long ElapsedMs,DateTimeOffset SampledAt,string Stage,int Passes=0,int Attempts=0);
public sealed record GroupUndo(string Id,string Name,string NewGroup);

public static class SubscriptionMerge
{
    // Work on a copy; the caller saves encrypted state before installing this result.
    public static AppState Apply(AppState previous,Uri uri,IReadOnlyList<Profile> imported,string requestedName,SubscriptionUsage20? usage,string safeProviderName="",string? stableSource=null,bool confirmedEmpty=false)
    {
        if(imported.Count==0&&!confirmedEmpty)throw new SafeError("NO_SUPPORTED_IMPORT");
        var next=previous.Copy();string source=stableSource??previous.Subscriptions.FirstOrDefault(s=>s.Url==uri.AbsoluteUri)?.Id??Importer.Fingerprint(uri.AbsoluteUri);
        var subscription=next.Subscriptions.FirstOrDefault(s=>s.Id==source);
        string name=requestedName.Trim().Length>0?requestedName.Trim():subscription?.Name.Length>0?subscription.Name:safeProviderName.Length>0?safeProviderName:uri.IdnHost;
        if(name.Length>120||name.Any(char.IsControl))throw new SafeError("CORE_NAME_INVALID");
        if(confirmedEmpty&&subscription==null)throw new SafeError("NO_SUPPORTED_IMPORT");
        var priorRows=next.Profiles.Where(p=>p.SourceId==source).ToList();
        if(priorRows.GroupBy(p=>p.Id).Any(g=>g.Count()>1)||priorRows.Any(row=>next.Profiles.Any(p=>p.Id==row.Id&&p.SourceId!=source)))
            throw new SafeError("LAB_PARTIAL");
        // Preserve historical item keys and migrate an unlabeled URI only on an unambiguous match.
        var groups=priorRows.GroupBy(p=>p.ItemId.Length>0?p.ItemId:Importer.Fingerprint(p.Raw)).ToList();
        if(groups.Any(g=>g.Count()>1))throw new SafeError("LAB_PARTIAL");
        var old=groups.ToDictionary(g=>g.Key,g=>g.Single());
        static string Stable(string raw)=>Importer.Fingerprint(raw.Contains("://")?raw.Split('#')[0]:raw);
        var ambiguous=imported.Where(row=>row.ItemId.Length==0).GroupBy(row=>Stable(row.Raw)).Where(g=>g.Count()>1).Select(g=>g.Key).ToHashSet();
        var seen=new HashSet<string>(StringComparer.Ordinal);
        var fresh=new List<Profile>();
        foreach(var item in imported){
            var p=JsonSerializer.Deserialize<Profile>(JsonSerializer.Serialize(item))!;
            p.SourceId=source;p.CollectionId="sub:"+source;p.CollectionName=name;
            if(p.ItemId.Length==0){
                var match=priorRows.Where(row=>Stable(next.OverrideSources.GetValueOrDefault(row.Id,row.Raw))==Stable(p.Raw)).ToArray();
                if(ambiguous.Contains(Stable(p.Raw))||match.Length>1){
                    var exact=match.Where(r=>next.OverrideSources.GetValueOrDefault(r.Id,r.Raw)==p.Raw).ToArray();
                    if(exact.Length==0&&match.Length>0)throw new SafeError("LAB_PARTIAL");
                    match=exact;
                }
                if(match.Length>1)throw new SafeError("LAB_PARTIAL");
                p.ItemId=match.Length==1?(match[0].ItemId.Length>0?match[0].ItemId:Importer.Fingerprint(match[0].Raw)):ambiguous.Contains(Stable(p.Raw))?Importer.Fingerprint(p.Raw):Stable(p.Raw);
            }
            if(!seen.Add(p.ItemId))throw new SafeError("LAB_PARTIAL");
            if(old.TryGetValue(p.ItemId,out var prior)){
                bool edited=next.OverrideSources.TryGetValue(prior.Id,out var baseline);
                if(!MacProfileEditing.SameFeedEndpoint(baseline??prior.Raw,p)){
                    if(edited)throw new SafeError("OVERRIDE_CONFLICT");
                    p.Id=Guid.NewGuid().ToString("N");
                }else p.Id=prior.Id;
                if(edited){
                    string incoming=p.Raw, incomingName=p.Name;
                    p=MacProfileEditing.MergeSubscription(baseline!,prior,p,next.OverrideNames.GetValueOrDefault(prior.Id));
                    next.OverrideSources[prior.Id]=incoming;next.OverrideNames[prior.Id]=incomingName;
                }
            }
            // A clone, a different feed or a reappearing item must not inherit another row's local identity.
            if(!old.ContainsKey(p.ItemId))p.Id=Guid.NewGuid().ToString("N");
            fresh.Add(p);
        }
        foreach(var row in fresh.Where(row=>priorRows.Any(old=>old.Id==row.Id&&old.Raw!=row.Raw))){
            next.Measurements.Remove(row.Id);next.QuickMeasurements.Remove(row.Id);
        }
        // Preserve the card position and the user's ping order, even when
        // a signed donation catalog shuffles its items on each download.
        if(priorRows.Count==0)next.Profiles.AddRange(fresh);
        else{
            var replacements=fresh.ToDictionary(p=>p.Id);
            var merged=new List<Profile>(next.Profiles.Count+fresh.Count);
            foreach(var row in next.Profiles){
                if(row.SourceId!=source)merged.Add(row);
                else if(replacements.Remove(row.Id,out var current))merged.Add(current);
                if(ReferenceEquals(row,priorRows[^1]))merged.AddRange(replacements.Values);
            }
            next.Profiles=merged;
        }
        if(subscription==null)next.Subscriptions.Add(new(){Id=source,Url=uri.AbsoluteUri,Name=name,Usage=usage});
        else{subscription.Url=uri.AbsoluteUri;subscription.Name=name;subscription.Usage=usage??subscription.Usage;}
        var ids=next.Profiles.Select(p=>p.Id).ToHashSet();
        Retire(next,old.Values.Where(row=>!ids.Contains(row.Id)).ToList());
        if(next.SelectedId.Length>0&&!ids.Contains(next.SelectedId))next.SelectedId="";
        return next;
    }

    public static void Retire(AppState next,IReadOnlyCollection<Profile> retiredRows){
        var removed=retiredRows.Select(row=>row.Id).ToHashSet();
        next.Profiles.RemoveAll(p=>removed.Contains(p.Id));
        if(removed.Contains(next.SelectedId))next.SelectedId="";
        if(removed.Count==0)return;
        var references=new HashSet<string>();
        foreach(var chain in next.Profiles.Where(p=>ChainProfiles.IsChain(p.Raw))){
            try{foreach(var part in ChainProfiles.Read(chain.Raw).Layers)references.Add(part.Id);}
            catch{continue;}
        }
        foreach(var retired in retiredRows){
            bool locked=retired.BlockReason.Length>0;
            if(ProfileEditing.IsNative(retired.Raw)){
                try{locked|=Importer.Fields(retired.Raw)[34]=="0";}catch{locked=true;}
            }
            if(next.Pinned.Contains(retired.Id)||next.OverrideSources.ContainsKey(retired.Id)||locked||references.Contains(retired.Id))
                next.RetiredEdits[retired.Id]=new(retired,next.Pinned.Contains(retired.Id),next.OverrideSources.GetValueOrDefault(retired.Id),
                    next.OverrideNames.GetValueOrDefault(retired.Id),references.Contains(retired.Id));
            next.OverrideSources.Remove(retired.Id);next.OverrideNames.Remove(retired.Id);
            next.DonationPaths.Remove(retired.Id);next.GroupUndo.Remove(retired.Id);
            if(next.Scan?.ProfileId==retired.Id)next.Scan=null;
            next.EarlierScans.RemoveAll(x=>x.ProfileId==retired.Id);
            next.Pinned.Remove(retired.Id);next.SlipCertificates.Remove(retired.Id);next.TlsExceptions.Remove(retired.Id);next.Measurements.Remove(retired.Id);next.QuickMeasurements.Remove(retired.Id);next.LastConnected.Remove(retired.Id);
            foreach(var key in next.PreferredPaths.Where(pair=>pair.Value==retired.Id).Select(pair=>pair.Key).ToArray())next.PreferredPaths.Remove(key);
        }
    }
}

public sealed class ImportFailure(string code,string option) : Exception(code)
{
    public string Code {get;}=code;
    public string Option {get;}=option;
}

public static class MacImport
{
    public static List<Profile> Read(string body)
    {
        // Strict shared import: an unsupported item cannot disappear silently.
        string decoded=SubscriptionUsage20.ConfigBody(body).Trim();
        if(!decoded.Contains("://")&&!decoded.StartsWith('{')&&!decoded.StartsWith('[')){try{decoded=Importer.Decode(decoded);}catch{}}
        if(!decoded.Contains('\n')||decoded.StartsWith("[Interface]",StringComparison.OrdinalIgnoreCase)||ProfileEditing.IsNative(decoded)){
            var extension=MacProtocols.Extended(decoded);if(extension!=null)return [MacProtocols.Single(decoded)];
        }
        var feedLines=decoded.Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).Where(line=>!line.StartsWith('#')).ToArray();
        // Strict option scanning belongs to one link or one native document.
        // A mixed feed skips entries this client cannot build, per line.
        bool mixedFeed=feedLines.Length>1&&feedLines.All(line=>line.Contains("://",StringComparison.Ordinal));
        if(!mixedFeed)foreach(string line in feedLines){
            if(line.StartsWith("vmess://",StringComparison.OrdinalIgnoreCase)){
                try{using var json=JsonDocument.Parse(Importer.Decode(line[8..].Split('#')[0]));foreach(string option in new[]{"cs","fm"})if(json.RootElement.TryGetProperty(option,out _))throw new ImportFailure("MAC_OPTION_NOT_READY",option);}catch(ImportFailure){throw;}catch{}
            }
            if(decoded.StartsWith("[Interface]",StringComparison.OrdinalIgnoreCase)&&line.Contains('=')){
                string option=line.Split('=')[0].Trim();
                if(new[]{"jc","jmin","jmax","s1","s2","s3","s4","h1","h2","h3","h4","i1","i2","i3","i4","i5"}.Contains(option.ToLowerInvariant()))throw new ImportFailure("MAC_OPTION_NOT_READY","AmneziaWG."+option);
            }
            if(Uri.TryCreate(line,UriKind.Absolute,out var uri)){
                if(uri.Scheme=="mieru")throw new ImportFailure("MAC_OPTION_NOT_READY","mieru");
                if(uri.Scheme=="ss"){
                    string cipher=uri.UserInfo.Split(':')[0];try{cipher=Importer.Decode(cipher).Split(':')[0];}catch{}if(cipher.StartsWith("2022-",StringComparison.Ordinal))throw new ImportFailure("MAC_OPTION_NOT_READY","method="+cipher);
                }
                var keys=uri.Query.TrimStart('?').Split('&',StringSplitOptions.RemoveEmptyEntries).Select(p=>Uri.UnescapeDataString(p.Split('=')[0])).ToArray();
                string[] pending=uri.Scheme is "hy2" or "hysteria2"?["mport","hop-interval"]:uri.Scheme is "vmess" or "trojan"?["cs","fm"]:[];
                foreach(string option in pending)if(keys.Contains(option))throw new ImportFailure("MAC_OPTION_NOT_READY",option);
                if(uri.Scheme=="ss"&&line.Contains("2022-",StringComparison.Ordinal))throw new ImportFailure("MAC_OPTION_NOT_READY","Shadowsocks 2022");
            }
        }
        var links=feedLines;
        // A feed mixes usable links with entries this client cannot build (a panel's
        // server-side WireGuard key, for example). Skip those per line, as Android
        // does, and fail only when nothing usable is left.
        if(mixedFeed){
            var profiles=new List<Profile>();Exception? first=null;
            foreach(string line in links){try{profiles.AddRange(Read(line));}catch(Exception error)when(error is SafeError or ImportFailure){first??=error;}}
            if(profiles.Count==0){if(first is ImportFailure failure)throw failure;throw first as SafeError??new SafeError("INVALID_IMPORT");}
            return profiles;
        }
        try{
            // One link is judged strictly: a blocked profile (OpenVPN without its
            // engine, for example) is still a readable profile and stays visible.
            if(links.Length==1)return Importer.Read(links[0]);
            var compatible=Importer.ReadCompatible(string.Join('\n',decoded.Split('\n').Where(l=>!l.TrimStart().StartsWith('#'))));
            if(compatible.Profiles.Count==0)throw new SafeError("INVALID_IMPORT");
            return compatible.Profiles;
        }catch(SafeError e){
            string options=string.Join(", ",decoded.Split('\n').Where(l=>Uri.TryCreate(l,UriKind.Absolute,out _)).Select(l=>new Uri(l)).SelectMany(u=>u.Query.TrimStart('?').Split('&',StringSplitOptions.RemoveEmptyEntries)).Select(p=>Uri.UnescapeDataString(p.Split('=')[0])).Where(p=>p.Length<=40&&p.All(c=>char.IsAsciiLetterOrDigit(c)||c is '-' or '_')).Distinct().Take(12));
            throw new ImportFailure(e.Code,options);
        }
    }
}
