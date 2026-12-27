using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Rovunet.Core;
using Rovunet.Platform;

namespace Rovunet.Desktop;

public sealed partial class MainWindow
{
    readonly Dictionary<string,Action> refreshMetrics=[];
    readonly Dictionary<string,LatencyWindow> latency=[];
    readonly Dictionary<string,TextBlock> progressLabels=[];
    readonly Dictionary<string,Button> testActions=[];
    void StartPhase(){
        foreach(var (key,button) in testActions){
            bool current=key==collectionTestKey;
            button.IsEnabled=current;
            if(!current)continue;
            button.Content=VectorIcon("M6,6 H18 V18 H6 Z",19,"Red");
            ToolTip.SetTip(button,L.Text("STOP_TEST"));
            Avalonia.Automation.AutomationProperties.SetName(button,L.Text("STOP_TEST"));
        }
        RefreshProgress();
    }
    readonly HashSet<string> freshQuick=[];
    readonly Dictionary<(string Id,bool Quick),Measurement> lastGood=[];
    bool Fresh(string id,Measurement m)=>Recent(m)&&(QuickPing.IsQuickStage(m.Stage)?freshQuick:freshMeasurements).Contains(id);
    void MarkSample(string id,Measurement m){
        bool quick=QuickPing.IsQuickStage(m.Stage);
        (quick?freshQuick:freshMeasurements).Add(id);
        if(m.Passes>0)lastGood[(id,quick)]=m;
    }
    void ForgetSample(string id){
        freshQuick.Remove(id);freshMeasurements.Remove(id);latency.Remove(id);
        lastGood.Remove((id,true));lastGood.Remove((id,false));
    }
    long networkEpoch;
    static bool Recent(Measurement sample) => DateTimeOffset.UtcNow-sample.SampledAt is var age &&
        age>=TimeSpan.Zero && age<TimeSpan.FromMinutes(5);
    void Track(string id,Measurement measurement,string target){
        var key=measurement.Stage+"|"+target;
        if(!latency.TryGetValue(id,out var series)||series.Scope!=key)
            latency[id]=series=new(key);
        series.Add(measurement.Passes>0?measurement.ElapsedMs:null);
    }
    void ResetPathEvidence(){
        networkEpoch++;countryPeers.Clear();collectionStop?.Cancel();freshMeasurements.Clear();freshQuick.Clear();latency.Clear();lastGood.Clear();
        data.QuickMeasurements.Clear();data.Measurements.Clear();
    }
    void RefreshProgress(){
        if(!progressLabels.TryGetValue(collectionTestKey,out var collectionProgress))return;
        collectionProgress.IsVisible=true;
        wideTraffic.Text=collectionTestCompleted+" / "+collectionTestTotal;
        collectionProgress.Text=L.Text(collectionTestPhase)+" · "+collectionTestCompleted+" / "+collectionTestTotal;
    }
    void BindMetrics(Grid row,Profile p)
    {
        var box=new StackPanel{Spacing=2,VerticalAlignment=VerticalAlignment.Center,FlowDirection=FlowDirection.LeftToRight};
        Grid.SetColumn(box,1);row.Children.Add(box);
        var primary=Label("",11,"Muted",true);
        var secondary=Label("",10,"Muted",true);
        primary.FontWeight=FontWeight.SemiBold;
        foreach(var label in new[]{primary,secondary}){
            label.Height=label==primary?18:16;
            label.TextWrapping=TextWrapping.NoWrap;label.TextTrimming=TextTrimming.CharacterEllipsis;
        }
        var chip=new Border{Child=primary,CornerRadius=new(7),Padding=new(4,0)};
        box.Children.Add(chip);box.Children.Add(secondary);
        void Refresh(){
            var q=data.QuickMeasurements.GetValueOrDefault(p.Id);
            var h=data.Measurements.GetValueOrDefault(p.Id);
            var m=DisplayedMeasurement(p)??q??h;
            bool running=testingProfiles.Contains(p.Id);
            bool fresh=m!=null&&Fresh(p.Id,m);
            box.IsVisible=running||m!=null;
            row.ColumnDefinitions[1].Width=new(box.IsVisible?92:0);
            string tone=running?"Accent":!fresh?"StaleMetric":m!.Passes>0?"Green":QuickPing.IsQuickStage(m.Stage)?"Muted":"Red";
            primary.Text=running?L.Text("TESTING"):m==null?"":MeasurementText(m);
            primary.Foreground=Tone(tone);
            var color=((ISolidColorBrush)Tone(tone)).Color;
            chip.Background=new SolidColorBrush(Color.FromArgb(26,color.R,color.G,color.B));
            var other=m==q?h:q;
            secondary.Text=other!=null?MeasurementText(other):m?.SampledAt.ToLocalTime().ToString("HH:mm:ss",CultureInfo.InvariantCulture)??"";
            if(other==null&&m is { Passes:0 }&&lastGood.TryGetValue((p.Id,QuickPing.IsQuickStage(m.Stage)),out var old))
                secondary.Text=old.ElapsedMs+" ms · "+old.SampledAt.ToLocalTime().ToString("HH:mm");
            secondary.Foreground=other!=null&&other.Passes>0&&Fresh(p.Id,other)&&
                (other!=h||activeId!=p.Id||ConnectionVerified())?Tone("Green"):Tone("StaleMetric");
            ToolTip.SetTip(box,m==null?null:MeasurementText(m)+" · "+m.SampledAt.ToLocalTime().ToString("g")+
                (other==null?"":"\n"+MeasurementText(other)+" · "+other.SampledAt.ToLocalTime().ToString("g")));
        }
        refreshMetrics[p.Id]=Refresh;Refresh();
    }
}
