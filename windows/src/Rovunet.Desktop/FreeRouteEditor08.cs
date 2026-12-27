using System.Windows;
using System.Windows.Controls;
using Rovunet.Core;

namespace Rovunet.Desktop;
public sealed partial class MainWindow
{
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
        panel.Children.Add(Text("Aether · Psiphon",19));
        panel.Children.Add(Text(L.Text("LOCAL_FREE_QUICK_HINT"),12,Muted));
        var regions=FreeRoutes08.Regions.ToArray();
        var country=new ComboBox{ItemsSource=regions.Select(x=>x.Length==0?L.Text("CORE_AUTO"):x).ToArray(),SelectedIndex=0,Tag="FREE_QUICK_COUNTRY"};
        panel.Children.Add(OutlinedField("COUNTRY",country));
        bool CanStart()=>!busy&&!closing&&client==null&&state.State is not ("connected" or "connecting" or "disconnecting");
        var error=Text(CanStart()?"":L.Text("LOCAL_FREE_DISCONNECT"),12,Red);
        foreach(string kind in new[]{"free-warp","free-psiphon","free-warp-psiphon"}){
            string title=FreeRoutes08.Title(kind);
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
            button.Content=L.Text("CONNECT")+" · "+title;
            System.Windows.Automation.AutomationProperties.SetName(button,L.Text("CONNECT")+" · "+title);
            button.Tag="free-quick:"+kind;
            button.IsEnabled=CanStart();panel.Children.Add(button);
        }
        panel.Children.Add(error);return Card(panel);
    }

    DialogWindow BuildFreeRoute08(string kind,Profile? original=null)
    {
        var page=Dialog(original==null?"ADD":"EDIT_PROFILE");
        page.SetPageTitle(FreeRoutes08.Title(kind));
        var panel=new StackPanel{Margin=new(18)};
        panel.Children.Add(Text(L.Text("LOCAL_FREE_HINT"),14,Muted));
        var regions=kind=="free-warp"?new[]{""}:FreeRoutes08.Regions.ToArray();
        var choice=new ComboBox{ItemsSource=regions.Select(x=>x.Length==0?L.Text("CORE_AUTO"):x).ToArray(),
            SelectedIndex=original==null?0:Array.IndexOf(regions,FreeRoutes08.Region(original.Raw)),IsEnabled=regions.Length>1};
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
