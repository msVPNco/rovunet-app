using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Rovunet.Core;
using Rovunet.Platform;

namespace Rovunet.Desktop;

public sealed partial class MainWindow
{
    /// <summary>What the account block shows; built from the panel's own status document.</summary>
    /// <remarks>
    /// Both meters count what is <b>left</b>, not what was used: the card answers
    /// "how much do I still have" and nothing else. Time has no known period start,
    /// so its timeline is a 30-day countdown that empties at expiry.
    /// </remarks>
    sealed record AccountLine(string Title,string State,string Volume,string Time,double? VolumeLeft,double? TimeLeft,string Note,bool Warning);

    AccountLine? AccountSummary(Subscription? sub)
    {
        if(sub==null||sub.StatusBody.Length==0)return null;
        string title=data.Profiles.FirstOrDefault(p=>p.SourceId==sub.Id)?.CollectionName is {} name&&name.Length>0?name:new Uri(sub.Url).Host;
        var receipt=panelReadFailures.Contains(sub.Url)?null:data.StatusReceipts.GetValueOrDefault(sub.Id);
        var elapsed=receipt is {Tick:>0}?Stopwatch.GetElapsedTime(receipt.Tick):TimeSpan.MaxValue;
        if(PanelAccount2.IsV2(sub.StatusBody)){
            PanelAccount2 status;
            try{status=PanelAccount2.Read(sub.StatusBody);}catch(SafeError){return null;}
            bool fresh=PanelAccountStore2.Fresh(status,receipt,accountStatusSession,DateTimeOffset.UtcNow,elapsed);
            bool measured=PanelAccountStore2.MeasurementFresh(status,receipt,elapsed);
            long? limit=status.LimitKind=="unlimited"?null:status.LimitBytes;
            long? confirmed=status.ConfirmedBytes;
            double? volumeLeft=limit is >0&&confirmed is {} used?Math.Clamp((double)(limit.Value-used)/limit.Value,0,1):null;
            string volume=status.LimitKind=="unlimited"?L.Text("MAC_UNLIMITED"):
                limit is {} l&&confirmed is {} c?string.Format(L.Text("ACCOUNT_LEFT"),Bytes(Math.Max(0,l-c)),Bytes(l)):L.Text("MAC_UNKNOWN");
            if(status.Coverage=="partial"||status.Measurement=="accounted_lower_bound"){
                volume=(confirmed is {} lower?"≥ "+Bytes(lower):L.Text("MAC_UNKNOWN"))+" / "+
                    (limit is {} total?Bytes(total):L.Text(status.LimitKind=="unlimited"?"MAC_UNLIMITED":"MAC_UNKNOWN"));
                volumeLeft=null;
            }else if(status.Coverage=="unavailable"&&limit!=null){
                volume=L.Text("MAC_UNKNOWN")+" / "+Bytes(limit.Value);volumeLeft=null;
            }
            var expiresAt=status.ExpiryKind=="none"?null:status.ExpiresAt;
            string time=status.ExpiryKind=="unknown"?L.Text("MAC_UNKNOWN"):ExpiryText(expiresAt);
            var notes=new List<string>();
            if(status.PendingBytes is >0)notes.Add(string.Format(L.Text("ACCOUNT_PENDING"),Bytes(status.PendingBytes.Value)));
            if(status.Coverage=="partial")notes.Add(L.Text("MAC_PARTIAL_COVERAGE"));
            if(!fresh||!measured)notes.Add(L.Text("MAC_STATUS_STALE"));
            bool warning=!fresh||status.State is "expired" or "limit_reached" or "hold" or "archived";
            return new(title,StateText(status.State,fresh),volume,time,volumeLeft,TimeMeter(expiresAt),string.Join(" · ",notes),warning);
        }
        AccountStatus legacy;
        try{legacy=MacLegacyAccountStatus.Read(sub.StatusBody);}catch(SafeError){return null;}
        var view=MacPanelStatus.Evaluate(legacy,receipt,accountStatusSession,DateTimeOffset.UtcNow,elapsed);
        long? cap=legacy.Metering=="not_metered"?null:legacy.LimitBytes;
        long? usedBytes=legacy.UsedBytes;
        double? ratio=cap is >0&&usedBytes is {} u?Math.Clamp((double)(cap.Value-u)/cap.Value,0,1):null;
        string legacyVolume=cap is {} c2&&usedBytes is {} u2?string.Format(L.Text("ACCOUNT_LEFT"),Bytes(Math.Max(0,c2-u2)),Bytes(c2)):L.Text(legacy.Metering=="not_metered"?"MAC_UNLIMITED":"MAC_UNKNOWN");
        if(legacy.Metering=="partial"){
            legacyVolume=(usedBytes is {} n?"≥ "+Bytes(n):L.Text("MAC_UNKNOWN"))+" / "+(cap is {} max?Bytes(max):L.Text("MAC_UNKNOWN"));
            ratio=null;
        }else if(legacy.Metering=="unavailable"){legacyVolume=L.Text("MAC_UNKNOWN");ratio=null;}
        string legacyTime=legacy.ExpiryKnown?ExpiryText(legacy.ExpiresAt):L.Text("MAC_UNKNOWN");
        string legacyNote=view.Trustworthy?"":L.Text("MAC_STATUS_STALE");
        bool legacyWarning=!view.Trustworthy||legacy.State is "expired" or "limit_reached" or "hold" or "archived";
        return new(title,StateText(legacy.State,view.Trustworthy),legacyVolume,legacyTime,ratio,TimeMeter(legacy.ExpiresAt),legacyNote,legacyWarning);
    }

    static string StateText(string state,bool fresh)=>L.Text(fresh?"MAC_ACCOUNT_"+state.ToUpperInvariant():"MAC_UNKNOWN");

    /// <summary>
    /// A 30-day countdown: full while a month or more remains, empty at expiry.
    /// Panels do not state a period start, so the meter never pretends to show a
    /// true elapsed fraction.
    /// </summary>
    static double? TimeMeter(DateTimeOffset? expiresAt)
    {
        if(expiresAt==null)return null;
        var left=expiresAt.Value-DateTimeOffset.UtcNow;
        return Math.Clamp(left.TotalDays/30,0,1);
    }

    static string ExpiryText(DateTimeOffset? expiresAt)
    {
        if(expiresAt==null)return L.Text("MAC_NO_EXPIRY");
        var left=expiresAt.Value-DateTimeOffset.UtcNow;
        if(left<=TimeSpan.Zero)return L.Text("MAC_ACCOUNT_EXPIRED");
        if(left.TotalDays>=1)return string.Format(L.Text("ACCOUNT_DAYS"),(int)Math.Ceiling(left.TotalDays));
        if(left.TotalHours>=1)return string.Format(L.Text("ACCOUNT_HOURS"),(int)Math.Ceiling(left.TotalHours));
        return string.Format(L.Text("ACCOUNT_MINUTES"),Math.Max(1,(int)Math.Ceiling(left.TotalMinutes)));
    }

    /// <summary>Account details within the collection that owns the subscription.</summary>
    Control? AccountDetails(Subscription? subscription)
    {
        var line=AccountSummary(subscription);
        if(line==null)return null;
        var body=new StackPanel{Spacing=6};
        var head=new Grid{ColumnDefinitions=new("*,Auto")};
        head.Children.Add(Label(line.Title,14,"Muted"));
        var badge=Label(line.State,12,line.Warning?"Red":"Green",true);badge.HorizontalAlignment=HorizontalAlignment.Right;Grid.SetColumn(badge,1);head.Children.Add(badge);
        body.Children.Add(head);
        body.Children.Add(new OverflowMarquee(Label(line.Volume,20),26));
        if(line.VolumeLeft is {} volume)body.Children.Add(Meter(volume,"AccountVolumeMeter","Green"));
        var time=new StackPanel{Spacing=3};
        time.Children.Add(Label(line.Time,12,"Muted",true));
        if(line.Note.Length>0){var note=Label(line.Note,11,line.Warning?"Red":"Muted",true);time.Children.Add(note);}
        body.Children.Add(time);
        if(line.TimeLeft is {} timeLeft)body.Children.Add(Meter(timeLeft,"AccountTimeMeter",line.Warning?"Red":"Accent"));
        body.Name="AccountDetails";body.Margin=new(14,2,14,6);return body;
    }

    /// <summary>A remaining-value bar: full means untouched, empty means nothing left.</summary>
    ProgressBar Meter(double fraction,string name,string tone)=>new(){Value=fraction*100,Maximum=100,Minimum=0,Height=6,Name=name,Foreground=Tone(tone)};
}
