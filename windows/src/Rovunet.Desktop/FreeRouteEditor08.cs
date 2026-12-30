using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Rovunet.Core;

namespace Rovunet.Desktop;
public sealed partial class MainWindow
{
    const string PsiphonDisplay08="Aether · Psiphon";
    static readonly string[] AvailableAetherRoutes08=["free-warp","free-psiphon","free-warp-psiphon"];
    static string AetherDisplay08(string kind)=>kind=="free-psiphon"?PsiphonDisplay08:FreeRoutes08.Title(kind);

    sealed record FreeCountryOption(string Code,string Label,ImageSource? Flag)
    {
        public override string ToString()=>Label;
    }

    ComboBox FreeCountryPicker08(string[] regions,int selectedIndex)
    {
        var line=new FrameworkElementFactory(typeof(StackPanel));
        line.SetValue(StackPanel.OrientationProperty,Orientation.Horizontal);
        line.SetValue(FlowDirectionProperty,FlowDirection.LeftToRight);
        var flag=new FrameworkElementFactory(typeof(Image));
        flag.SetBinding(Image.SourceProperty,new Binding(nameof(FreeCountryOption.Flag)));
        flag.SetValue(WidthProperty,21d);flag.SetValue(HeightProperty,14d);
        flag.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);
        flag.SetValue(MarginProperty,new Thickness(0,0,6,0));
        line.AppendChild(flag);
        var label=new FrameworkElementFactory(typeof(TextBlock));
        label.SetBinding(TextBlock.TextProperty,new Binding(nameof(FreeCountryOption.Label)));
        label.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);
        line.AppendChild(label);
        var template=new DataTemplate(typeof(FreeCountryOption)){VisualTree=line};
        var auto=new DataTrigger{Binding=new Binding(nameof(FreeCountryOption.Flag)),Value=null};
        flag.Name="CountryFlag";
        auto.Setters.Add(new Setter(VisibilityProperty,Visibility.Collapsed,"CountryFlag"));
        template.Triggers.Add(auto);
        return new ComboBox{
            ItemsSource=regions.Select(code=>new FreeCountryOption(code,code.Length==0?L.Text("CORE_AUTO"):code,
                FlagImageForCountry(code)?.Source)).ToArray(),
            ItemTemplate=template,SelectedIndex=selectedIndex,Tag="FREE_QUICK_COUNTRY"
        };
    }

    Profile SaveFreeProfile08(string kind,string region)
    {
        string raw=FreeRoutes08.Create(kind,region);
        var prior=data.Profiles.ToList();string old=data.SelectedId;
        var profile=data.Profiles.FirstOrDefault(x=>x.Raw==raw)??Importer.Single(raw);
        if(!data.Profiles.Contains(profile))data.Profiles.Add(profile);
        data.SelectedId=profile.Id;
        try{Save();}catch{data.Profiles=prior;data.SelectedId=old;throw;}
        BuildCards();
        return profile;
    }

    FrameworkElement BuildFreeQuick08(DialogWindow page)
    {
        var panel=new StackPanel();
        panel.Children.Add(Text("Aether",19));
        panel.Children.Add(Text(L.Text("LOCAL_FREE_QUICK_HINT"),12,Muted));
        var regions=FreeRoutes08.Regions.ToArray();
        var country=FreeCountryPicker08(regions,0);
        panel.Children.Add(OutlinedField("COUNTRY",country));
        bool CanStart()=>!busy&&!closing&&client==null&&state.State is not ("connected" or "connecting" or "disconnecting");
        var error=Text(CanStart()?"":L.Text("LOCAL_FREE_DISCONNECT"),12,Red);
        foreach(string kind in AvailableAetherRoutes08){
            var button=Button("CONNECT",()=>{
                if(!CanStart()){error.Text=L.Text("LOCAL_FREE_DISCONNECT");return;}
                try{
                    if(country.SelectedIndex<0)throw new SafeError("INVALID_IMPORT");
                    SaveFreeProfile08(kind,kind=="free-warp"?"":regions[country.SelectedIndex]);
                    page.Close();
                    CancelRouting28();
                    _=Run(Connect);
                }catch(SafeError e){error.Text=L.Text(e.Code);}catch{error.Text=L.Text("PRIVATE_STORE_FAILED");}
            },true);
            button.Content=L.Text("CONNECT")+" · "+AetherDisplay08(kind);
            System.Windows.Automation.AutomationProperties.SetName(button,button.Content.ToString());
            button.Tag="free-quick:"+kind;
            button.IsEnabled=CanStart();panel.Children.Add(button);
        }
        panel.Children.Add(error);return Card(panel);
    }

    DialogWindow BuildFreeRoute08(string kind,Profile? original=null)
    {
        var page=Dialog(original==null?"ADD":"EDIT_PROFILE");
        page.SetPageTitle(AetherDisplay08(kind));
        var panel=new StackPanel{Margin=new(18)};
        panel.Children.Add(Text(L.Text("LOCAL_FREE_HINT"),14,Muted));
        var regions=kind=="free-warp"?new[]{""}:FreeRoutes08.Regions.ToArray();
        var choice=FreeCountryPicker08(regions,original==null?0:Array.IndexOf(regions,FreeRoutes08.Region(original.Raw)));
        choice.IsEnabled=regions.Length>1;
        panel.Children.Add(OutlinedField("COUNTRY",choice));
        var error=Text("",13,Red);panel.Children.Add(error);
        void Apply(){
            try{
                if(choice.SelectedIndex<0)throw new SafeError("INVALID_IMPORT");
                string raw=FreeRoutes08.Create(kind,regions[choice.SelectedIndex]);
                if(original!=null)SaveEdited(original,raw);
                else{
                    SaveFreeProfile08(kind,regions[choice.SelectedIndex]);Notify(L.Text("SAVE"));
                }
                page.DialogResult=true;
            }catch(SafeError e){error.Text=L.Text(e.Code);}catch{error.Text=L.Text("PRIVATE_STORE_FAILED");}
        }
        page.SetPageAction(Button("SAVE",Apply,true));
        panel.Children.Add(Button(original==null?"ADD":"SAVE",Apply,true));
        page.Content=panel;return page;
    }
}
