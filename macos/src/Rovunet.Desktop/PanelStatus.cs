using System.Diagnostics;
using Rovunet.Core;
using Rovunet.Platform;

namespace Rovunet.Desktop;

public sealed partial class MainWindow
{
    readonly string accountStatusSession=Guid.NewGuid().ToString("N");
    readonly HashSet<string> panelReadFailures=[];
    async Task<SubscriptionClient.Payload?> ReadPanelStatus(Uri source,CancellationToken cancellation)
    {
        var alias=MacPanelStatus.StatusUri(source);
        if(alias==null)return null;
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(TimeSpan.FromSeconds(3));
        try{
            var payload=await subscriptionFetcher(alias,state.HttpPort,deadline.Token);
            if(payload.CrossOrigin)throw new SafeError("FETCH_REDIRECT_FAILED");
            if(MacPanelStatus.IsV2Feed(source))_=PanelAccount2.Read(payload.Body);else _=MacLegacyAccountStatus.Read(payload.Body);
            panelReadFailures.Remove(source.AbsoluteUri);
            return payload;
        }catch(SafeError e) when(e.Code=="STATUS_NOT_FOUND"){
            panelReadFailures.Add(source.AbsoluteUri);
            cancellation.ThrowIfCancellationRequested();return null;
        }catch(SafeError e) when(MacPanelStatus.IsV2Feed(source)&&e.Code is "FETCH_BAD_GATEWAY" or "FETCH_STATUS_UNAVAILABLE"){
            panelReadFailures.Add(source.AbsoluteUri);cancellation.ThrowIfCancellationRequested();return null;
        }catch(OperationCanceledException) when(!cancellation.IsCancellationRequested){throw new SafeError("FETCH_TIMEOUT");
        }catch{panelReadFailures.Add(source.AbsoluteUri);throw;
        }
    }

    void StorePanelStatus(AppState next,Uri source,SubscriptionClient.Payload? payload)
    {
        var sub=next.Subscriptions.Single(s=>s.Url==source.AbsoluteUri);
        if(payload==null){next.StatusReceipts.Remove(sub.Id);return;}
        if(MacPanelStatus.IsV2Feed(source)){
            var v2=PanelAccount2.Read(payload.Body);
            try{PanelAccountStore2.Accept(next,source,sub.Id,v2);}catch{panelReadFailures.Add(source.AbsoluteUri);throw;}
            sub.StatusBody=payload.Body;next.StatusReceipts[sub.Id]=new(DateTimeOffset.UtcNow,payload.Date,accountStatusSession,Stopwatch.GetTimestamp());return;
        }
        var status=MacLegacyAccountStatus.Read(payload.Body);
        if(sub.StatusBody.Length>0){
            AccountStatus? previous=null;
            try{previous=MacLegacyAccountStatus.Read(sub.StatusBody);}catch(SafeError){}
            if(previous==null||status.GeneratedAt<previous.GeneratedAt||
                previous.PeriodId==status.PeriodId&&status.UsedBytes<previous.UsedBytes||
                !status.Accepts(previous)){
                throw new SafeError("MAC_PANEL_STATUS_CONFLICT");
            }
        }
        sub.StatusBody=payload.Body;
        next.StatusReceipts[sub.Id]=new(DateTimeOffset.UtcNow,payload.Date,accountStatusSession,Stopwatch.GetTimestamp());
    }

    string PanelUsageText(Subscription? sub)
    {
        if(sub==null||sub.StatusBody.Length==0)return sub!=null&&MacPanelStatus.IsV2Feed(new Uri(sub.Url))?L.Text("MAC_UNKNOWN")+" · "+L.Text("MAC_STATUS_STALE"):UsageText(sub?.Usage);
        if(PanelAccount2.IsV2(sub.StatusBody)){
            try{
                var status2=PanelAccount2.Read(sub.StatusBody);var receipt2=panelReadFailures.Contains(sub.Url)?null:data.StatusReceipts.GetValueOrDefault(sub.Id);
                var elapsed2=receipt2 is {Tick:>0}?Stopwatch.GetElapsedTime(receipt2.Tick):TimeSpan.MaxValue;
                return FormatPanelUsage2(status2,PanelAccountStore2.Fresh(status2,receipt2,accountStatusSession,DateTimeOffset.UtcNow,elapsed2),PanelAccountStore2.MeasurementFresh(status2,receipt2,elapsed2));
            }catch(SafeError){return L.Text("MAC_UNKNOWN");}
        }
        AccountStatus status;
        try{status=MacLegacyAccountStatus.Read(sub.StatusBody);}catch(SafeError){return L.Text("MAC_UNKNOWN");}
        var received=data.StatusReceipts.GetValueOrDefault(sub.Id);
        var elapsed=received is {Tick:>0}?Stopwatch.GetElapsedTime(received.Tick):TimeSpan.MaxValue;
        var view=MacPanelStatus.Evaluate(status,received,accountStatusSession,DateTimeOffset.UtcNow,elapsed);
        return FormatPanelUsage(status,view);
    }

    string FormatPanelUsage2(PanelAccount2 status,bool fresh,bool measurementFresh)
    {
        // Remaining only — except when the panel reports a lower bound: then the
        // figure is shown as "≥ used / limit" and is never called remaining.
        bool lowerBound=status.Measurement=="accounted_lower_bound"||status.Coverage=="partial";
        string confirmed=status.ConfirmedBytes is {} n?Bytes(n):L.Text("MAC_UNKNOWN");
        if(lowerBound&&status.ConfirmedBytes!=null)confirmed="≥ "+confirmed;
        string limit=status.LimitKind=="unlimited"?L.Text("MAC_UNLIMITED"):status.LimitBytes is {} l?Bytes(l):L.Text("MAC_UNKNOWN");
        string volume=lowerBound?confirmed+" / "+limit:
            status.LimitKind=="unlimited"?L.Text("MAC_UNLIMITED"):
            status.LimitBytes is {} cap&&status.ConfirmedBytes is {} used?L.Text("MAC_USAGE_REMAINING")+" "+Bytes(Math.Max(0,cap-used)):
            L.Text("MAC_UNKNOWN");
        string expiry=status.ExpiryKind=="unknown"?L.Text("MAC_UNKNOWN"):ExpiryText(status.ExpiresAt);
        return L.Text(fresh?"MAC_ACCOUNT_"+status.State.ToUpperInvariant():"MAC_UNKNOWN")+" · "+volume+" · "+expiry+
            (status.PendingBytes is >0?" · "+string.Format(L.Text("ACCOUNT_PENDING"),Bytes(status.PendingBytes.Value)):"")+
            (status.Coverage=="partial"?" · "+L.Text("MAC_PARTIAL_COVERAGE"):status.Coverage=="unavailable"?" · "+L.Text("MAC_UNKNOWN"):"")+
            (fresh&&measurementFresh?"":" · "+L.Text("MAC_STATUS_STALE"));
    }

    string FormatPanelUsage(AccountStatus status,StatusView view)
    {
        string used=status.UsedBytes is {} bytes?Bytes(bytes):L.Text("MAC_UNKNOWN");
        if(status.Metering=="partial")used="≥ "+used;
        if(status.Metering=="unavailable")used=L.Text("MAC_UNKNOWN");
        string limit=status.LimitBytes is {} cap?Bytes(cap):L.Text(status.Metering=="not_metered"?"MAC_UNLIMITED":"MAC_UNKNOWN");
        string volume=status.Metering=="complete"&&status.LimitBytes is {} total&&status.UsedBytes is {} spent?
            L.Text("MAC_USAGE_REMAINING")+" "+Bytes(Math.Max(0,total-spent)):used+" / "+limit;
        return L.Text("MAC_ACCOUNT_"+status.State.ToUpperInvariant())+" · "+volume+(view.Trustworthy?"":" · "+L.Text("MAC_STATUS_STALE"));
    }
}
