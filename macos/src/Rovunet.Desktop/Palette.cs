using Avalonia;
using Avalonia.Media;

namespace Rovunet.Desktop;

// Windows UiShell/PortraitCards tokens; black backdrop follows the owner's third reference.
public sealed class Palette
{
    readonly Dictionary<string,SolidColorBrush> tones=[];
    readonly Dictionary<string,LinearGradientBrush> glass=[];
    public bool Dark {get;private set;}
    public bool Black {get;private set;}
    public Palette(string mode,bool systemDark)=>Update(mode,systemDark);
    public void Update(string mode,bool systemDark){Dark=mode is "dark" or "amoled"||mode=="system"&&systemDark;Black=mode=="amoled";foreach(var pair in tones)pair.Value.Color=Color.Parse(ColorOf(pair.Key));foreach(var pair in glass){var fresh=CreateGlass(pair.Key);for(int i=0;i<2;i++)pair.Value.GradientStops[i].Color=fresh.GradientStops[i].Color;}}
    public IBrush this[string key]=>tones.TryGetValue(key,out var brush)?brush:tones[key]=new SolidColorBrush(Color.Parse(ColorOf(key)));
    public string ColorOf(string key)=>key switch {
        "Bg"=>Black?"#000000":Dark?"#15171D":"#F5F5F7",
        "Card"=>Black?"#222229":Dark?"#30313B":"#E8E6EF",
        "Soft"=>Black?"#171D27":Dark?"#252F3E":"#EDF1F6",
        "Sidebar"=>Black?"#111419":Dark?"#1E2129":"#F2F1F5",
        "Header"=>Black?"#263243":Dark?"#303A49":"#EDF1F8",
        "Collection"=>Black?"#222229":Dark?"#30313B":"#E8E6EF",
        "Selected"=>Black?"#283445":Dark?"#344357":"#E5EBF2",
        "StatusSurface"=>Black?"#253B33":Dark?"#2E403B":"#EDF5F0",
        "Ink"=>Dark?"#F1F2F5":"#282B35",
        "Muted"=>Dark?"#C6CBD4":"#505966",
        "StaleMetric"=>Dark?"#ADB5C8":"#8891A6",
        "Accent"=>Dark?"#C6BDDB":"#74678B",
        "OnAccent"=>Dark?"#292531":"#FFFFFF",
        "ControlOutline"=>Black?"#7E8397":Dark?"#8992AC":"#858AA3",
        "Outline"=>Black?"#465165":Dark?"#526074":"#C1CAD6",
        "Green"=>Dark?"#9AE5BF":"#087849",
        "PowerSurface"=>"#A6EAC4",
        "PendingSurface"=>"#F7DA8A",
        "Pending"=>Dark?"#F7DA8A":"#8B6100",
        "AddSurface"=>Black?"#33343F":Dark?"#494856":"#F9F8FC",
        "DockPower"=>Dark?"#457460":"#257653",
        "DockOnPower"=>"#F3FFF9",
        "DockOutline"=>Dark?"#658676":"#99BCA9",
        "Red"=>Dark?"#FF9BAB":"#AD2645",
        _=>Dark?"#F1F3FC":"#19233A"
    };
    public IBrush Glass(string key)=>glass.TryGetValue(key,out var brush)?brush:glass[key]=CreateGlass(key);
    LinearGradientBrush CreateGlass(string key)
    {
        var color=Color.Parse(ColorOf(key));
        Color Lift(double a)=>Color.FromRgb((byte)(color.R+(255-color.R)*a),(byte)(color.G+(255-color.G)*a),(byte)(color.B+(255-color.B)*a));
        return new LinearGradientBrush{StartPoint=new RelativePoint(0,0,RelativeUnit.Relative),EndPoint=new RelativePoint(.7,1,RelativeUnit.Relative),GradientStops=[new GradientStop(Lift(Dark?.065:.05),0),new GradientStop(color,1)]};
    }
    public IBrush Backdrop=>Black?this["Bg"]:new LinearGradientBrush{StartPoint=new RelativePoint(0,0,RelativeUnit.Relative),EndPoint=new RelativePoint(.8,1,RelativeUnit.Relative),GradientStops=[new GradientStop(Color.Parse(Dark?"#1E2129":"#F2F1F5"),0),new GradientStop(Color.Parse(Dark?"#191B22":"#F5F5F7"),.4),new GradientStop(Color.Parse(Dark?"#15171D":"#F5F5F7"),1)]};
}
