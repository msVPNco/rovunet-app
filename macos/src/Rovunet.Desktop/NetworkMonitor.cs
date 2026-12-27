using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Rovunet.Core;
using Rovunet.Platform;

namespace Rovunet.Desktop;

public sealed partial class MainWindow
{
    readonly Dictionary<string,TextBlock> readings=[];
    readonly Dictionary<int,Button> ranges=[];
    TextBlock chartEmpty=null!;
    Button quickAction=null!,preciseAction=null!;
    Border statusSurface=null!;
    Control Statistic(string key,string tone="Ink",bool large=false)
    {
        var value=Label("—",large?23:15,tone,true);value.FontWeight=FontWeight.SemiBold;
        readings[key]=value;
        return new Border{Child=new StackPanel{Spacing=3,Children={Label(L.Text(key),12,"Muted"),value}},
            Padding=new(12,7),Background=Tone("Soft"),CornerRadius=new(15)};
    }
    static Grid Pair(Control left,Control right){
        var g=new Grid{ColumnDefinitions=new("*,*"),ColumnSpacing=10};
        g.Children.Add(left);Grid.SetColumn(right,1);g.Children.Add(right);return g;
    }
    Grid LineItem(string key,TextBlock value){
        var g=new Grid{ColumnDefinitions=new("Auto,*"),ColumnSpacing=12,Margin=new(0,2)};
        g.Children.Add(Label(L.Text(key),13,"Muted"));
        value.HorizontalAlignment=HorizontalAlignment.Right;
        value.TextTrimming=TextTrimming.CharacterEllipsis;value.TextWrapping=TextWrapping.NoWrap;
        Grid.SetColumn(value,1);g.Children.Add(value);return g;
    }
    List<Profile> MonitorScope()
    {
        string? key=collectionStop!=null?collectionTestKey:data.Expanded.FirstOrDefault(e=>e.Value).Key;
        if(key==null&&(Selected??data.Profiles.FirstOrDefault()) is {} profile)key=CollectionViewState.Key(profile);
        return key==null?[]:CollectionProbeMembers(key,data.Profiles.Where(p=>CollectionViewState.Key(p)==key));
    }
    void PopulateMonitor(StackPanel list)
    {
        readings.Clear();ranges.Clear();
        list.Children.Add(Pair(Statistic("LAB_DOWN","Green",true),Statistic("LAB_UP","Accent",true)));
        list.Children.Add(Pair(Statistic("LAB_RECEIVED"),Statistic("LAB_SENT")));
        list.Children.Add(Pair(Statistic("LAB_LATENCY"),Statistic("LAB_JITTER")));
    }
    void AddQueue(StackPanel list)
    {
        var body=new StackPanel{Spacing=3};
        body.Children.Add(Label(L.Text("LAB_QUEUE"),16,"Accent"));
        body.Children.Add(LineItem("LAB_ACTIVE",widePath));
        body.Children.Add(LineItem("LAB_CHOICE",readings["LAB_CHOICE"]=Label("",13)));
        body.Children.Add(LineItem("LAB_SCOPE",wideTraffic));
        body.Children.Add(wideState);
        quickAction=ActionButton("MAC_PING_SHORT",()=>{
            if(collectionStop!=null)StopCollectionTest();
            else _=TestCollection(MonitorScope(),tcp:true,phased:true);
        });
        preciseAction=ActionButton("MAC_PRECISE_HTTPS",()=>_=TestCollection(MonitorScope(),phased:true));
        foreach(var b in new[]{quickAction,preciseAction}){FrameAction(b);b.MinHeight=36;b.Padding=new(8,3);b.HorizontalAlignment=HorizontalAlignment.Stretch;b.FontSize=13;}
        body.Children.Add(Pair(quickAction,preciseAction));
        list.Children.Add(Card(body));
    }
    void UpdateMonitor(){
        if(readings.Count==0)return;
        var last=trafficHistory.LastOrDefault();
        bool available=state.State=="connected"&&state.TrafficAvailable;
        readings["LAB_DOWN"].Text=available&&trafficHistory.Count>0?Bytes((long)last.Down)+"/s":"—";
        readings["LAB_UP"].Text=available&&trafficHistory.Count>0?Bytes((long)last.Up)+"/s":"—";
        readings["LAB_SENT"].Text=available?Bytes(state.UploadedBytes):"—";
        readings["LAB_RECEIVED"].Text=available?Bytes(state.DownloadedBytes):"—";
        readings["LAB_LATENCY"].Text=ConnectionVerified()&&state.State=="connected"&&data.Measurements.GetValueOrDefault(activeId) is {Verified:true} m&&Recent(m)?m.ElapsedMs+" ms":"—";
        readings["LAB_JITTER"].Text=state.State=="connected"&&latency.TryGetValue(activeId,out var h)&&h.Jitter is {} j?$"{j:0.#} ms / {h.Loss:0.#}%":"—";
        var choice=Selected;
        readings["LAB_CHOICE"].Text=choice?.Name??"—";
        wideState.Text=statusText.Text;wideState.Foreground=statusText.Foreground;
        widePath.Text=data.Profiles.FirstOrDefault(p=>p.Id==activeId)?.Name??"—";
        var scope=MonitorScope();
        wideTraffic.Text=collectionStop!=null?collectionTestCompleted+" / "+collectionTestTotal:scope.Count+" / "+data.Profiles.Count;
        quickAction.Content=L.Text(collectionStop!=null?"STOP_TEST":"MAC_PING_SHORT");
        AutomationProperties.SetName(quickAction,(string)quickAction.Content);
        quickAction.IsEnabled=collectionStop!=null||scope.Count>0&&!busy;
        preciseAction.IsEnabled=scope.Count>0&&!busy&&collectionStop==null;
        statusSurface.Background=Tone(state.State=="connected"?"StatusSurface":"Header");
    }
}
