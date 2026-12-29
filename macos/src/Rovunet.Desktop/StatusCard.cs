using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Rovunet.Platform;

namespace Rovunet.Desktop;

public sealed partial class MainWindow
{
    TextBlock statusPath=null!,statusTotals=null!;
    Button statusDetails=null!;

    // Keep the text and both actions in one surface at every window width.
    // The controls never move between parents, so resizing preserves focus.
    Border BuildStatus()
    {
        bool home=currentBody==null;
        var dock=new Grid{Name="StatusDock",ColumnDefinitions=new("*,Auto"),RowDefinitions=new("Auto,Auto,Auto"),
            FlowDirection=FlowDirection.LeftToRight};
        var body=new StackPanel{Spacing=3,VerticalAlignment=VerticalAlignment.Center,FlowDirection=L.Direction};
        dock.Children.Add(body);

        var heading=new Grid{ColumnDefinitions=new("Auto,*")};
        statusDetails=IconButton("CONNECTION_DETAILS","M12,2 L21,6 V12 Q21,18 12,22 Q3,18 3,12 V6 Z M12,11 V17 M12,7 V9",ShowConnectionDetails,32);
        statusDetails.Name="StatusDetails";
        statusDetails.Padding=new(4);statusDetails.BorderThickness=new(0);
        ToolTip.SetTip(statusDetails,L.Text("CONNECTION_DETAILS"));
        heading.Children.Add(statusDetails);
        statusText=Label("",17);statusText.FontWeight=FontWeight.SemiBold;
        statusText.VerticalAlignment=VerticalAlignment.Center;
        statusText.TextWrapping=TextWrapping.NoWrap;statusText.TextTrimming=TextTrimming.CharacterEllipsis;
        Grid.SetColumn(statusText,1);heading.Children.Add(statusText);
        body.Children.Add(heading);
        statusPath=Label("",13);statusPath.Name="StatusPath";
        statusPath.TextWrapping=TextWrapping.NoWrap;statusPath.TextTrimming=TextTrimming.CharacterEllipsis;
        statusPath.Margin=new(3,0);
        body.Children.Add(statusPath);
        statusDetail=Label("",12,"Muted");statusDetail.LineHeight=18;
        body.Children.Add(new OverflowMarquee(statusDetail,19){Margin=new(3,0)});
        statusTraffic=Label("",11,"Muted",true);statusTraffic.Name="StatusRates";statusTraffic.Margin=new(3,2,3,0);
        body.Children.Add(statusTraffic);
        statusTotals=Label("",10,"Muted",true);statusTotals.Name="StatusTotals";statusTotals.Margin=new(3,0);
        body.Children.Add(statusTotals);

        var actions=new StackPanel{Spacing=8,VerticalAlignment=VerticalAlignment.Center,Margin=new(10,0,0,0),Name="HomeActions"};
        addAnchor=IconButton("ADD","M12,2 V22 M2,12 H22",ShowAddHub,56);
        addAnchor.Name="AddButton";addAnchor.CornerRadius=new(17);
        addAnchor.BorderBrush=Tone("ControlOutline");addAnchor.BorderThickness=new(1);
        ButtonSurface(addAnchor,Tone("AddSurface"),Tone("Ink"));
        actions.Children.Add(addAnchor);
        heroPower=IconButton("CONNECT","M12,2 V11 M6,5 A9,9 0 1 0 18,5",()=>_=ToggleConnect(),56);
        heroPower.Name="ConnectButton";heroPower.CornerRadius=new(17);
        actions.Children.Add(heroPower);
        if(home){Grid.SetColumn(actions,1);dock.Children.Add(actions);}

        notice=Label(message,12,"Red");notice.MaxLines=2;notice.TextTrimming=TextTrimming.CharacterEllipsis;
        notice.Margin=new(3,5,3,0);notice.MaxHeight=48;
        Grid.SetColumnSpan(notice,2);Grid.SetRow(notice,1);dock.Children.Add(notice);
        recoveryAction=ActionButton("MAC_PROXY_RECOVER_NOW",()=>_=Guard(RecoverSystemProxy));
        recoveryAction.IsVisible=recoveryPending;
        Grid.SetColumnSpan(recoveryAction,2);Grid.SetRow(recoveryAction,2);dock.Children.Add(recoveryAction);
        return statusSurface=new Border{Name="StatusCard",Child=dock,Background=palette.Glass("StatusSurface"),
            BorderThickness=new(1),CornerRadius=new(26),Margin=new(10,4,10,8),Padding=new(10,9),
            VerticalAlignment=VerticalAlignment.Bottom};
    }

    void UpdateStatusCard()
    {
        bool connected=state.State=="connected";
        bool home=currentBody==null;
        statusSurface.BorderBrush=Tone(connected?"DockOutline":"Outline");
        ButtonSurface(statusDetails,Brushes.Transparent,statusText.Foreground!);
        ToolTip.SetTip(statusText,statusText.Text);
        var path=connected?data.Profiles.FirstOrDefault(p=>p.Id==activeId):
            connectingId.Length>0?data.Profiles.FirstOrDefault(p=>p.Id==connectingId):Selected;
        statusPath.IsVisible=home&&path!=null;
        statusPath.Text=path==null?"":PathTitle(path);
        ToolTip.SetTip(statusPath,statusPath.Text);
        statusDetail.Foreground=Tone(connected&&ConnectionVerified()?"Green":"Muted");
        bool measured=connected&&state.TrafficAvailable;
        statusTraffic.Text=measured&&measuredTraffic.Length>0?measuredTraffic:"↑ — B/s   ↓ — B/s";
        ToolTip.SetTip(statusTraffic,measured?statusTraffic.Text:L.Text("MAC_NO_FAKE_METRICS"));
        statusTotals.Text=measured?$"↑ {Bytes(state.UploadedBytes)}   ↓ {Bytes(state.DownloadedBytes)}":"v"+BuildVersion.SemVer;
        statusTotals.IsVisible=home||measured;
    }
}
