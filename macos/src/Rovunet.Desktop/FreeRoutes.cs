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
    static readonly string[] WarpRegions=(from a in "ABCDEFGHIJKLMNOPQRSTUVWXYZ"
        from b in "ABCDEFGHIJKLMNOPQRSTUVWXYZ" let code=$"{a}{b}"
        where CountryTag.Knows(code) select code).ToArray();

    Grid SourceHeader(string title,string key,Button action)
    {
        var row=new Grid{ColumnDefinitions=new("Auto,*,Auto"),ColumnSpacing=10,FlowDirection=L.Direction};
        var (color,path)=key switch{
            "warp"=>("#ED782C","M2,15 C2,12 4,10 7,10 C8,2 20,3 20,12 C26,12 26,20 21,20 L4,20 M1,17 L13,17 M6,14 L16,14"),
            "tor"=>("#9361C5","M12,1 L12,4 C11,7 3,9 3,15 A9,8 0 0 0 21,15 C21,10 14,7 12,4 M12,6 C6,12 5,18 12,22 C18,18 18,12 12,6 M12,10 V20 M13,4 L18,1"),
            "mahsa"=>("#278673","M2,20 L5,4 L12,15 L19,4 L22,20 M9,20 H15"),
            _=>("#557BC2","M2,10 H22 M5,9 L8,3 L12,5 L16,3 L19,9 M2,15 A4,4 0 1 0 10,15 A4,4 0 1 0 2,15 M14,15 A4,4 0 1 0 22,15 A4,4 0 1 0 14,15 M10,15 H14")
        };
        var mark=VectorIcon(path,21);
        mark.Stroke=Brushes.White;
        row.Children.Add(new Border{Width=38,Height=38,CornerRadius=new(13),Background=Brush.Parse(color),Child=mark});
        var labels=new StackPanel{Spacing=0,VerticalAlignment=VerticalAlignment.Center};
        var name=Label(title,16);name.FontWeight=FontWeight.SemiBold;name.Margin=new(0);
        labels.Children.Add(name);
        if(key is "warp" or "tor"){
            var detail=Label(key=="warp"?"MASQUE   ·   SOCKS5":"Snowflake",12,"Muted");
            detail.Margin=new(0,2,0,0);labels.Children.Add(detail);
        }
        Grid.SetColumn(labels,1);row.Children.Add(labels);
        Grid.SetColumn(action,2);row.Children.Add(action);
        return row;
    }

    Border FreeRoute(bool warp)
    {
        string title=warp?"Aether · WARP":"Tor";
        var candidate=warp?MacProtocols.Single(MacProtocols.Warp):MacProfileEditing.Native("snowflake","Tor","");
        bool added=data.Profiles.Any(x=>x.SourceId.Length==0&&x.Raw==candidate.Raw);
        string key=added?"MAC_FREE_OPEN":"MAC_FREE_ADD";
        var action=ActionButton(key,()=>{
            if(busy)throw new SafeError("MAC_OPERATION_BUSY");
            Commit(next=>{
                var existing=next.Profiles.FirstOrDefault(x=>x.SourceId.Length==0&&x.Raw==candidate.Raw);
                if(existing==null)next.Profiles.Insert(0,candidate);
                if(activeId.Length==0)next.SelectedId=(existing??candidate).Id;
            });
            GoHome();
            homeScroll.Offset=default;
            var target=data.Profiles.FirstOrDefault(x=>x.SourceId.Length==0&&x.Raw==candidate.Raw);
            if(target!=null&&collectionConnections.TryGetValue(CollectionViewState.Key(target),out var button))
                Avalonia.Threading.Dispatcher.UIThread.Post(()=>button.BringIntoView(),Avalonia.Threading.DispatcherPriority.Loaded);
        });
        action.Name=warp?"WarpImport":"TorImport";
        AutomationProperties.SetName(action,L.Text(key)+" "+title);
        action.FontSize=12;action.MinHeight=36;action.Padding=new(10,4);action.CornerRadius=new(12);
        var content=new StackPanel{Spacing=8};
        content.Children.Add(SourceHeader(title,warp?"warp":"tor",action));
        var card=Card(content,20,new(0,4));card.Padding=new(14,12);
        return card;
    }

    Control WarpPicker()
    {
        var stack=new StackPanel{Spacing=8};
        var picker=new StackPanel{IsVisible=false,Spacing=5,Name="WarpPicker"};
        var search=new TextBox{Name="WarpSearch",PlaceholderText=L.Text("SEARCH")+" · "+L.Text("COUNTRY_FILTER"),MinHeight=36,CornerRadius=new(10),Background=Tone("Soft"),Foreground=Tone("Ink"),PlaceholderForeground=Tone("Muted"),CaretBrush=Tone("Ink")};
        var results=new ListBox{Name="WarpCountries",MaxHeight=168,Background=Brushes.Transparent,Foreground=Tone("Ink")};
        var bar=new Grid{ColumnDefinitions=new("*,Auto"),ColumnSpacing=6};
        string Text(string code)=>code.Length==0?L.Text("CORE_AUTO"):CountryChipText(code);
        var select=ActionButton("COUNTRY_FILTER",()=>{
            picker.IsVisible=!picker.IsVisible;
            if(picker.IsVisible){search.Text="";search.Focus();}
        });
        select.Name="WarpSelect";select.HorizontalAlignment=HorizontalAlignment.Stretch;
        select.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        select.MinHeight=40;select.Margin=new(0);select.CornerRadius=new(12);select.Padding=new(10,4);
        var label=Label("",14);label.TextWrapping=TextWrapping.NoWrap;label.TextTrimming=TextTrimming.CharacterEllipsis;
        var line=new Grid{ColumnDefinitions=new("*,Auto"),ColumnSpacing=6};
        var arrow=VectorIcon("M2,5 L10,13 L18,5",13);
        arrow.Height=8;Grid.SetColumn(arrow,1);line.Children.Add(label);line.Children.Add(arrow);
        select.Content=line;select.Background=palette.Glass("Soft");
        bar.Children.Add(select);
        Button reset=null!;
        reset=ActionButton("MAC_WARP_RESET_AUTO",()=>Choose(""));
        reset.Name="WarpAuto";reset.Margin=new(0);reset.MinHeight=40;reset.CornerRadius=new(12);
        Grid.SetColumn(reset,1);bar.Children.Add(reset);
        void Paint(){
            label.Text=L.Text("COUNTRY_FILTER")+"   ·   "+Text(data.WarpCountry);
            AutomationProperties.SetName(select,label.Text);
            reset.IsVisible=data.WarpCountry!="";
        }
        void Choose(string code){
            RequireIdle();
            Commit(d=>d.WarpCountry=code);
            picker.IsVisible=false;Paint();select.Focus();
        }
        string[] visible=[];
        var ordered=new Lazy<string[]>(()=>new[]{"US","DE","NL","GB","CA","FR","FI","TR","PL","JP"}
            .Concat(WarpRegions.OrderBy(CountryName,StringComparer.CurrentCultureIgnoreCase)).Distinct().ToArray());
        void Filter(){
            string term=search.Text?.Trim()??"";
            results.SelectedIndex=-1;
            visible=ordered.Value.Prepend("").Where(c=>term==""||Text(c).Contains(term,StringComparison.CurrentCultureIgnoreCase)||
                (c.Length==2&&CountryHint.Name(c,"en").Contains(term,StringComparison.OrdinalIgnoreCase))).ToArray();
            results.ItemsSource=visible.Select(Text).ToArray();
        }
        results.SelectionChanged+=(_,_)=>{
            int index=results.SelectedIndex;
            if(index>=0&&index<visible.Length){
                try{Choose(visible[index]);}catch(Exception e){Display(e);}
            }
        };
        search.TextChanged+=(_,_)=>Filter();
        picker.PropertyChanged+=(_,e)=>{if(e.Property==IsVisibleProperty&&picker.IsVisible)Filter();};
        picker.Children.Add(search);picker.Children.Add(results);
        stack.Children.Add(bar);stack.Children.Add(picker);Paint();
        return stack;
    }
}
