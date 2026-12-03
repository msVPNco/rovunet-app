using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using ShapePath=Avalonia.Controls.Shapes.Path;

namespace Rovunet.Desktop;
public sealed partial class MainWindow
{
    /// <summary>Country whose flag stands for a UI language.</summary>
    static readonly Dictionary<string,string> FlagCountries=new()
    {
        ["en"]="GB",["ru"]="RU",["zh-CN"]="CN",["ar"]="SA",["tr"]="TR",["my"]="MM",["ur"]="PK",
        ["hi"]="IN",["bn"]="BD",["es"]="ES",["fr"]="FR",["pt"]="PT",["vi"]="VN",["id"]="ID",["th"]="TH"
    };

    Control Flag(string code)
    {
        // Iran keeps the Lion and Sun drawing used everywhere else in the app.
        if(code=="fa")return new Image{Source=IranFlagDrawing.Source,Width=30,Height=20,Stretch=Stretch.Uniform,Name="IranLionSunFlag"};
        var country=FlagCountries.GetValueOrDefault(code,"");
        if(country.Length==2)return new TextBlock{Text=RegionalIndicators(country),FontSize=15,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Name="Flag"+country};
        var canvas=new Canvas{Width=30,Height=20,ClipToBounds=true};
        void Rect(string color,double x,double y,double width,double height){var r=new Border{Width=width,Height=height,Background=Brush.Parse(color)};Canvas.SetLeft(r,x);Canvas.SetTop(r,y);canvas.Children.Add(r);}
        void Shape(string color,string data)=>canvas.Children.Add(new ShapePath{Data=Geometry.Parse(data),Fill=Brush.Parse(color)});
        Rect("#DE2910",0,0,30,20);Shape("#FFDE00","M5,2 L6,4 L8,4 L6.5,5.5 L7,8 L5,6.5 L3,8 L3.5,5.5 L2,4 L4,4 Z");foreach(var (x,y) in new[]{(10d,2d),(12d,4d),(12d,7d),(10d,9d)})Rect("#FFDE00",x,y,1.5,1.5);
        return canvas;
    }

    /// <summary>Two regional-indicator symbols, the Unicode way of writing a flag.</summary>
    static string RegionalIndicators(string country)
    {
        const int first=0x1F1E6;
        return string.Concat(country.ToUpperInvariant().Select(c=>char.ConvertFromUtf32(first+(c-'A'))));
    }
}
