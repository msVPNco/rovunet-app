using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using Rovunet.Core;

namespace Rovunet.Desktop;

public sealed partial class MainWindow
{
    sealed class AccountQuotaTile
    {
        internal readonly Border Root;
        internal readonly TextBlock Used,Remaining,Time,Note,Percent;
        readonly ProgressBar meter,timeMeter;
        readonly Grid numbers;
        internal AccountQuotaTile(Func<bool>? motion = null)
        {
            bool Enabled()=>motion?.Invoke()??SystemParameters.ClientAreaAnimation;
            TextBlock Label(Brush color)=>new(){FontSize=12,LineHeight=18,LineStackingStrategy=LineStackingStrategy.BlockLineHeight,Foreground=color,TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.None};
            var body=new Grid();body.RowDefinitions.Add(new(){Height=new(18)});body.RowDefinitions.Add(new(){Height=new(18)});body.RowDefinitions.Add(new(){Height=new(5)});body.RowDefinitions.Add(new(){Height=new(3)});
            Used=Label(Tone("Ink"));Used.FontWeight=FontWeights.SemiBold;
            body.Children.Add(new MarqueeLine(Used,18,L.Direction,Enabled));
            numbers=new Grid{Height=18};var detail=new StackPanel{Orientation=Orientation.Horizontal,FlowDirection=L.Direction};
            Remaining=Label(Muted);Time=Label(Muted);Note=Label(Muted);Percent=Label(Muted);Percent.FlowDirection=FlowDirection.LeftToRight;
            foreach(var label in new[]{Remaining,Time,Note,Percent}){label.Margin=new(0,0,9,0);detail.Children.Add(label);}
            numbers.Children.Add(new MarqueeLine(detail,18,L.Direction,Enabled));Grid.SetRow(numbers,1);body.Children.Add(numbers);
            meter=Bar(4,Accent);Grid.SetRow(meter,2);body.Children.Add(meter);
            // The time meter is a 30-day countdown: panels state no period start, so it never claims an elapsed fraction.
            timeMeter=Bar(3,Accent);Grid.SetRow(timeMeter,3);body.Children.Add(timeMeter);
            Root=new Border{Child=body,Padding=new(0),Height=48,Margin=new(0,2,0,1),Background=Brushes.Transparent,ToolTip=L.Text("QUOTA_UNIT_HINT"),Tag="ACCOUNT_QUOTA"};
        }
        static ProgressBar Bar(double height,Brush accent)=>new(){Minimum=0,Maximum=100,Height=height,Background=Tone("Outline"),Foreground=accent,VerticalAlignment=VerticalAlignment.Center,Template=(ControlTemplate)XamlReader.Parse("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ProgressBar'><Grid x:Name='PART_Track' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'><Border Background='{TemplateBinding Background}' CornerRadius='3' Opacity='.18'/><Border x:Name='PART_Indicator' HorizontalAlignment='Left' Background='{TemplateBinding Foreground}' CornerRadius='3'/></Grid></ControlTemplate>")};
        internal void Update(StatusView? view)
        {
            var data=AccountUsage.From(view);string Number(long value)=>AccountUsage.Gigabytes(value).ToString("0.##",CultureInfo.CurrentCulture);
            string TimeText()=>data.Expired?L.Text("ACCOUNT_EXPIRED"):view?.Status is {ExpiryKnown:false}?L.Text("UNKNOWN"):data.TimeLeft is {} left?left.TotalDays>=1?string.Format(L.Text("TIME_DAYS_LEFT"),(int)Math.Floor(left.TotalDays)):left.TotalHours>=1?string.Format(L.Text("TIME_HOURS_LEFT"),(int)Math.Floor(left.TotalHours)):string.Format(L.Text("TIME_MINUTES_LEFT"),Math.Max(0,(int)Math.Ceiling(left.TotalMinutes))):view?.Status?.ExpiresAt==null?L.Text("UNLIMITED_TIME"):L.Text("ACCOUNT_STALE");
            Time.Text=TimeText();Time.Foreground=data.Expired?Red:Muted;
            numbers.Visibility=data.HasQuota||data.Unlimited||view?.Status?.ExpiryKnown==true?Visibility.Visible:Visibility.Collapsed;
            // Both meters count what is left; a spent quota must read as an empty bar, never a full one.
            meter.Value=0;Percent.Text="";meter.Visibility=Percent.Visibility=Visibility.Collapsed;
            if(data.HasQuota){
                double left=Math.Clamp(100-data.UsedPercent!.Value,0,100);
                Used.Text=string.Format(L.Text("QUOTA_LEFT"),Number(data.Remaining!.Value));
                Remaining.Text="";
                meter.Value=left;Percent.Text=left.ToString("0.#",CultureInfo.CurrentCulture)+"%";meter.Visibility=Percent.Visibility=Visibility.Visible;
            }
            else if(data.Unlimited){Used.Text=L.Text("UNLIMITED_TRAFFIC");Remaining.Text="";}
            else{Used.Text=view?.Status?.LimitBytes is >0?string.Format(L.Text("QUOTA_TOTAL_USAGE_UNKNOWN"),Number(view.Status.LimitBytes.Value)):L.Text(view?.Status?.Metering is "partial" or "unavailable"?"ACCOUNT_INCOMPLETE":"ACCOUNT_UNKNOWN");Remaining.Text="";}
            Note.Visibility=data.Current?Visibility.Collapsed:Visibility.Visible;Note.Text=view?.Status==null?"":L.Text(view.Fresh?"ACCOUNT_INCOMPLETE":"QUOTA_CACHED");numbers.Opacity=data.Current?1:.65;
            if(view?.Status is {BodyVersion:2} private2){
                // Confirmed is a lower bound, not a complete all-engine total.
                Remaining.Text="";
                if(private2.UsedBytes is {} confirmed&&private2.LimitBytes is {} limit){
                    long leftBytes=Math.Max(0,limit-confirmed);double left=Math.Clamp((double)leftBytes/limit*100,0,100);
                    Used.Text=string.Format(L.Text("QUOTA_LEFT"),Number(leftBytes));
                    meter.Value=left;Percent.Text=left.ToString("0.#",CultureInfo.CurrentCulture)+"%";meter.Visibility=Percent.Visibility=Visibility.Visible;
                }
                else if(private2.UsedBytes is {} confirmedOnly)Used.Text=(private2.LimitKind=="unlimited"?L.Text("UNLIMITED_TRAFFIC")+" · ":"")+string.Format(L.Text("QUOTA_CONFIRMED"),Number(confirmedOnly));
                else if(private2.LimitKind=="unlimited")Used.Text=L.Text("UNLIMITED_TRAFFIC");
                if(private2.PendingBytes is {} pending){Note.Text+=(Note.Text.Length>0?" · ":"")+string.Format(L.Text("QUOTA_PENDING"),Number(pending));Note.Visibility=Visibility.Visible;}
                if(private2.UsedBytes.HasValue||private2.PendingBytes.HasValue||private2.LimitBytes.HasValue)numbers.Visibility=Visibility.Visible;
                string? stateNote=private2.State switch{"hold"=>L.Text("ACCOUNT_HOLD"),"archived"=>L.Text("ACCOUNT_ARCHIVED"),"limit_reached"=>L.Text("ACCOUNT_LIMIT"),_=>null};
                if(stateNote!=null){Note.Text=stateNote+(Note.Text.Length>0?" · "+Note.Text:"");Note.Visibility=numbers.Visibility=Visibility.Visible;}
            }
            // The time meter is the same 30-day countdown the macOS card shows.
            bool expiryKnown=view?.Status is {ExpiryKnown:true}||data.TimeLeft!=null;
            timeMeter.Visibility=expiryKnown?Visibility.Visible:Visibility.Collapsed;
            timeMeter.Value=data.Expired?0:data.TimeLeft is {} span?Math.Clamp(span.TotalDays/30,0,1)*100:100;
            // Cached values remain visibly labelled; never present incomplete data as unlimited.
            Root.Height=48;Used.Height=18;Used.LineHeight=18;Root.Padding=new(0);Used.FontSize=12;
            Used.Foreground=data.Current?Tone("Ink"):Muted;meter.Foreground=!data.Current?Muted:view?.Severity switch{Severity.Critical=>Red,Severity.Warning=>Amber,_=>Green};timeMeter.Foreground=meter.Foreground;
            if(view?.Status is {State:"limit_reached",BodyVersion:1})Time.Text=L.Text("ACCOUNT_LIMIT");
        }
    }
    void UpdateAccountQuota(GroupView group)
    {
        if(group.Quota==null)return;string id=group.Members[0].SourceId;
        bool publicFeed=PublicFeed.IsKnown(data.Subscriptions.FirstOrDefault(s=>s.Id==id)?.Url??"");
        group.Quota.Root.Visibility=id.Length==0||publicFeed&&!statuses.ContainsKey(id)?Visibility.Collapsed:Visibility.Visible;
        statuses.TryGetValue(id,out var snapshot);group.Quota.Update(snapshot?.Evaluate());
    }
}
